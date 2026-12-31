using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using BetterFPS.Domain;
using BetterFPS.Infrastructure;
using BetterFPS.Systems;
using Game;
using HarmonyLib;
using Unity.Entities;

namespace BetterFPS.Patches
{
    public static class SystemProfilerService
    {
        private enum ThrottleCategory : byte
        {
            None = 0,
            Visual = 1,
            AuxRender = 2,
            LateSimTier1 = 3,
            LateSimTier2 = 4,
            VanillaUi = 5
        }

        private sealed class SystemTrackEntry
        {
            public readonly ThrottleCategory Category;
            public readonly string FullName;
            public readonly string ShortName;
            public readonly string AssemblyName;
            public readonly bool IsModSystem;
            public readonly double StaticWeight;
            public string PhaseName;
            public int SlotIndex = -1;
            public int PhaseOffset;
            public int LastStride = 1;
            public long Counter;
            public double EmaMs;
            public bool HasMeasuredMs;

            public SystemTrackEntry(
                ThrottleCategory category,
                string fullName,
                string shortName,
                string assemblyName,
                bool isModSystem,
                string phaseName,
                double staticWeight)
            {
                Category = category;
                FullName = fullName;
                ShortName = shortName;
                AssemblyName = assemblyName;
                IsModSystem = isModSystem;
                PhaseName = phaseName;
                StaticWeight = staticWeight;
            }
        }

        private static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;

        // Unified main-thread cache (no lock on hot InvokeTracked path).
        private static readonly Dictionary<ComponentSystemBase, SystemTrackEntry> Entries =
            new Dictionary<ComponentSystemBase, SystemTrackEntry>(384);

        // Category registries for LPT weighted rebalancing (Full mode).
        private static readonly List<SystemTrackEntry> VanillaUiEntries = new List<SystemTrackEntry>(48);
        private static readonly List<SystemTrackEntry> AuxRenderEntries = new List<SystemTrackEntry>(16);
        private static readonly List<SystemTrackEntry> VisualEntries = new List<SystemTrackEntry>(8);
        private static readonly List<SystemTrackEntry> LateSim1Entries = new List<SystemTrackEntry>(32);
        private static readonly List<SystemTrackEntry> LateSim2Entries = new List<SystemTrackEntry>(12);

        // Per-category active stride tracking & zero-alloc scratch buffers for dynamic LPT rebalancing.
        private static int _activeVanillaUiStride;
        private static int _activeAuxRenderStride;
        private static int _activeVisualStride;
        private static int _activeLateSim1Stride;
        private static int _activeLateSim2Stride;
        private const int MaxRebalanceGroupSize = 64;
        private static readonly double[] RebalanceWeights = new double[MaxRebalanceGroupSize];
        private static readonly int[] RebalanceOffsets = new int[MaxRebalanceGroupSize];
        private static readonly int[] RebalanceOrder = new int[MaxRebalanceGroupSize];
        private static readonly double[] RebalanceLoads = new double[16];

        // Pre-cached SystemUpdatePhase names & load flags (eliminates enum.ToString() allocations on EndPhase).
        private static readonly string[] PhaseNameCache;
        private static readonly bool[] PhaseIsLoadCache;

        static SystemProfilerService()
        {
            Array values = Enum.GetValues(typeof(SystemUpdatePhase));
            int maxId = 64;
            foreach (object v in values)
            {
                int id = (int)v;
                if (id > maxId) maxId = id;
            }
            int size = maxId + 1;
            PhaseNameCache = new string[size];
            PhaseIsLoadCache = new bool[size];
            foreach (object v in values)
            {
                int id = (int)v;
                if (id >= 0 && id < size)
                {
                    string name = v.ToString();
                    PhaseNameCache[id] = name;
                    PhaseIsLoadCache[id] = SystemProfilerAggregator.IsLoadPhase(name);
                }
            }
        }

        private static string GetCachedPhaseName(SystemUpdatePhase phase)
        {
            int id = (int)phase;
            if (id >= 0 && id < PhaseNameCache.Length)
            {
                string cached = PhaseNameCache[id];
                if (cached != null) return cached;
            }
            return phase.ToString();
        }

        private static bool IsCachedLoadPhase(SystemUpdatePhase phase)
        {
            int id = (int)phase;
            if (id >= 0 && id < PhaseIsLoadCache.Length)
                return PhaseIsLoadCache[id];
            return false;
        }

        // Lightweight phase timing stack (UpdateSystem.Update may nest on MainLoop -> subphases).
        private const int MaxPhaseDepth = 8;
        private static readonly long[] PhaseStartStack = new long[MaxPhaseDepth];
        private static readonly SystemUpdatePhase[] PhaseIdStack = new SystemUpdatePhase[MaxPhaseDepth];
        private static int _phaseDepth;

        // Per-frame worst phase & system for DualSpikeTrackerCore (consumed once per frame).
        private static string _frameTopPhaseName = string.Empty;
        private static double _frameTopPhaseMs;
        private static string _frameTopSysName = string.Empty;
        private static string _frameTopSysAsm = string.Empty;
        private static bool _frameTopSysIsMod;
        private static double _frameTopSysMs;
        private static double _nextRebalanceTimeSec = 10.0;
        private static bool _checkedBigCityCompat;
        private static bool _bigCityCountPaceActive;

        private static readonly HashSet<string> SafeVisualThrottleNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Game.Rendering.WindTextureSystem",
            "Game.Rendering.CityBoundaryMeshSystem",
            "Game.Rendering.NotificationIconBufferSystem"
        };

        private static readonly HashSet<string> HalfRateAuxRenderNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Game.Audio.SFXCullingSystem",
            "Game.Audio.AudioGroupingSystem",
            "Game.Rendering.WindTextureSystem",
            "Game.Rendering.CityBoundaryMeshSystem",
            "Game.Rendering.NotificationIconLocationSystem",
            "Game.Rendering.NotificationIconBufferSystem",
            "Game.Rendering.ObjectColorSystem",
            "Game.Rendering.NetColorSystem",
            "Game.Rendering.AreaColorSystem"
        };

        private static readonly HashSet<string> LateGameSimTier1Names = new HashSet<string>(StringComparer.Ordinal)
        {
            "Game.Simulation.PetAISystem",
            "Game.Simulation.WildlifeAISystem",
            "Game.Simulation.HouseholdPetBehaviorSystem",
            "Game.Simulation.LeisureDistrictStatisticsSystem",
            "Game.Simulation.CityLeisureStatisticsSystem",
            "Game.Simulation.CountVehicleDataSystem",
            "Game.Simulation.CountHouseholdDataSystem",
            "Game.Simulation.CountCompanyDataSystem",
            "Game.Simulation.CountWorkplacesSystem",
            "Game.Simulation.CountStudyPositionsSystem",
            "Game.Simulation.CountResidentialPropertySystem",
            "Game.Simulation.CountCityStoredResourceSystem",
            "Game.Simulation.CityProductionCapacityCalculationSystem",
            "Game.Simulation.WealthStatisticsSystem",
            "Game.Simulation.BrandPopularitySystem",
            "Game.Simulation.OutsideConnectionDelaySystem",
            "Game.Simulation.WeatherHazardSystem",
            "Game.Simulation.PollutionSensitivitySystem",
            "Game.Simulation.NetEdgeDensitySystem",
            "Game.Simulation.TreeGrowthSystem",
            "Game.Simulation.WindSimulationSystem",
            "Game.Simulation.SnowSystem"
        };

        private static readonly HashSet<string> LateGameSimTier2Names = new HashSet<string>(StringComparer.Ordinal)
        {
            "Game.Simulation.NoisePollutionSystem",
            "Game.Simulation.AirPollutionSystem",
            "Game.Simulation.GroundPollutionSystem",
            "Game.Simulation.CitizenHappinessSystem",
            "Game.Simulation.AvailabilityInfoToGridSystem",
            "Game.Simulation.NetDeteriorationSystem"
        };

        // Strictly passive, non-interactive vanilla HUD/infoview data systems (NEVER touches tools, toolbar, camera, selection, menus, or mods).
        private static readonly HashSet<string> SafeVanillaUiThrottleNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Game.UI.InGame.BikesInfoviewUISystem",
            "Game.UI.InGame.CompanyInfoviewUISystem",
            "Game.UI.InGame.EducationInfoviewUISystem",
            "Game.UI.InGame.ElectricityInfoviewUISystem",
            "Game.UI.InGame.FireAndRescueInfoviewUISystem",
            "Game.UI.InGame.GarbageInfoviewUISystem",
            "Game.UI.InGame.HealthcareInfoviewUISystem",
            "Game.UI.InGame.LandValueInfoviewUISystem",
            "Game.UI.InGame.LeisureInfoviewUISystem",
            "Game.UI.InGame.LevelInfoviewUISystem",
            "Game.UI.InGame.NaturalResourcesInfoviewUISystem",
            "Game.UI.InGame.OutsideConnectionsInfoviewUISystem",
            "Game.UI.InGame.PoliceInfoviewUISystem",
            "Game.UI.InGame.PollutionInfoviewUISystem",
            "Game.UI.InGame.PopulationInfoviewUISystem",
            "Game.UI.InGame.PostInfoviewUISystem",
            "Game.UI.InGame.RoadsInfoviewUISystem",
            "Game.UI.InGame.TelecomInfoviewUISystem",
            "Game.UI.InGame.TourismInfoviewUISystem",
            "Game.UI.InGame.TrafficInfoviewUISystem",
            "Game.UI.InGame.TransportInfoviewUISystem",
            "Game.UI.InGame.WaterInfoviewUISystem",
            "Game.UI.InGame.WealthInfoviewUISystem",
            "Game.UI.InGame.WorkplacesInfoviewUISystem",
            "Game.UI.InGame.AchievementsUISystem",
            "Game.UI.InGame.ChirperUISystem",
            "Game.UI.InGame.CityInfoUISystem",
            "Game.UI.InGame.ClimateUISystem",
            "Game.UI.InGame.EventJournalUISystem",
            "Game.UI.InGame.LeisureDistrictEconomyUISystem",
            "Game.UI.InGame.LeisureDistrictRatingUISystem",
            "Game.UI.InGame.LeisureDistrictStatisticsUISystem",
            "Game.UI.InGame.LeisureTypeLevelUISystem",
            "Game.UI.InGame.LifePathUISystem",
            "Game.UI.InGame.MilestoneUISystem",
            "Game.UI.InGame.ProductionCompanyUISystem",
            "Game.UI.InGame.SignatureBuildingUISystem",
            "Game.UI.InGame.StatisticsUISystem",
            "Game.UI.InGame.TransportationOverviewUISystem",
            "Game.UI.InGame.GameTutorialsUISystem"
        };

        // Static weights for Lite/Standard mode staggered scheduling (heavier known systems distributed first).
        private static readonly Dictionary<string, double> StaticWeights = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            { "Game.Simulation.WindSimulationSystem", 4.0 },
            { "Game.Simulation.AirPollutionSystem", 3.0 },
            { "Game.Simulation.GroundPollutionSystem", 2.5 },
            { "Game.Simulation.NoisePollutionSystem", 2.5 },
            { "Game.Simulation.CitizenHappinessSystem", 2.5 },
            { "Game.Simulation.CountHouseholdDataSystem", 2.5 },
            { "Game.Simulation.AvailabilityInfoToGridSystem", 2.2 },
            { "Game.UI.InGame.CityInfoUISystem", 2.5 },
            { "Game.UI.InGame.TrafficInfoviewUISystem", 2.5 },
            { "Game.UI.InGame.TransportInfoviewUISystem", 2.5 },
            { "Game.UI.InGame.TransportationOverviewUISystem", 2.5 },
            { "Game.UI.InGame.PopulationInfoviewUISystem", 2.2 },
            { "Game.UI.InGame.ElectricityInfoviewUISystem", 2.2 },
            { "Game.UI.InGame.WaterInfoviewUISystem", 2.2 },
            { "Game.UI.InGame.StatisticsUISystem", 2.5 },
            { "Game.UI.InGame.GameTutorialsUISystem", 2.0 },
            { "Game.Rendering.ObjectColorSystem", 2.2 },
            { "Game.Rendering.NetColorSystem", 2.2 },
            { "Game.Rendering.AreaColorSystem", 2.0 },
            { "Game.Audio.SFXCullingSystem", 2.0 }
        };

        public static readonly SystemProfilerAggregator Aggregator = new SystemProfilerAggregator();

        public static void Reset()
        {
            Aggregator.Reset();
            _phaseDepth = 0;
            _frameTopPhaseName = string.Empty;
            _frameTopPhaseMs = 0.0;
            _frameTopSysName = string.Empty;
            _frameTopSysAsm = string.Empty;
            _frameTopSysIsMod = false;
            _frameTopSysMs = 0.0;
        }

        public static void ClearInstanceCaches()
        {
            Entries.Clear();
            VanillaUiEntries.Clear();
            AuxRenderEntries.Clear();
            VisualEntries.Clear();
            LateSim1Entries.Clear();
            LateSim2Entries.Clear();
            _activeVanillaUiStride = 0;
            _activeAuxRenderStride = 0;
            _activeVisualStride = 0;
            _activeLateSim1Stride = 0;
            _activeLateSim2Stride = 0;
            _phaseDepth = 0;
            _nextRebalanceTimeSec = 10.0;
            _checkedBigCityCompat = false;
            _bigCityCountPaceActive = false;
        }

        public static void BeginPhase(SystemUpdatePhase phase)
        {
            if (!BetterFpsRuntimeState.ModEnabled || BetterFpsRuntimeState.ActiveProfilerMode == ProfilerMode.Lite)
                return;

            if (_phaseDepth < MaxPhaseDepth)
            {
                PhaseIdStack[_phaseDepth] = phase;
                PhaseStartStack[_phaseDepth] = Stopwatch.GetTimestamp();
            }
            _phaseDepth++;
        }

        public static void EndPhase(SystemUpdatePhase phase)
        {
            if (_phaseDepth <= 0)
                return;

            _phaseDepth--;
            if (_phaseDepth >= MaxPhaseDepth)
                return;

            if (!BetterFpsRuntimeState.ModEnabled || BetterFpsRuntimeState.ActiveProfilerMode == ProfilerMode.Lite)
                return;

            long elapsed = Stopwatch.GetTimestamp() - PhaseStartStack[_phaseDepth];
            double ms = elapsed * TicksToMs;
            if (ms < 0.0 || double.IsNaN(ms) || double.IsInfinity(ms))
                return;

            SystemUpdatePhase p = PhaseIdStack[_phaseDepth];
            string phaseName = GetCachedPhaseName(p);
            Aggregator.RecordPhaseById((int)p, phaseName, ms);

            if (ms > _frameTopPhaseMs && !IsCachedLoadPhase(p))
            {
                _frameTopPhaseMs = ms;
                _frameTopPhaseName = phaseName;
            }
        }

        public static void ConsumeFrameWorst(
            out string phaseName,
            out double phaseMs,
            out string sysName,
            out string sysAsm,
            out bool sysIsMod,
            out double sysMs)
        {
            phaseName = _frameTopPhaseName;
            phaseMs = _frameTopPhaseMs;
            sysName = _frameTopSysName;
            sysAsm = _frameTopSysAsm;
            sysIsMod = _frameTopSysIsMod;
            sysMs = _frameTopSysMs;

            _frameTopPhaseName = string.Empty;
            _frameTopPhaseMs = 0.0;
            _frameTopSysName = string.Empty;
            _frameTopSysAsm = string.Empty;
            _frameTopSysIsMod = false;
            _frameTopSysMs = 0.0;
        }

        /// <summary>
        /// Periodically rebalances staggered phase offsets using measured EMA costs in Full mode.
        /// Called at low frequency from BetterFpsGovernorSystem (not per-system).
        /// </summary>
        public static void MaybeRebalanceWeightedOffsets(double nowSec)
        {
            if (nowSec < _nextRebalanceTimeSec)
                return;

            _nextRebalanceTimeSec = nowSec + 10.0;
            if (BetterFpsRuntimeState.ActiveProfilerMode != ProfilerMode.Full)
                return;

            RebalanceGroup(VanillaUiEntries, _activeVanillaUiStride > 1 ? _activeVanillaUiStride : 3, avoidBucketWhenGe3: 0);
            RebalanceGroup(AuxRenderEntries, _activeAuxRenderStride > 1 ? _activeAuxRenderStride : 3, avoidBucketWhenGe3: 0);
            RebalanceGroup(VisualEntries, _activeVisualStride > 1 ? _activeVisualStride : 4, avoidBucketWhenGe3: 0);
            int simStride = CoprimeThrottlePolicy.NormalizeCoprimeStride(BetterFpsRuntimeState.LateGameSimStride);
            RebalanceGroup(LateSim1Entries, _activeLateSim1Stride > 1 ? _activeLateSim1Stride : simStride, avoidBucketWhenGe3: -1);
            RebalanceGroup(LateSim2Entries, _activeLateSim2Stride > 1 ? _activeLateSim2Stride : simStride, avoidBucketWhenGe3: -1);
        }

        private static void EnsureGroupStagger(
            List<SystemTrackEntry> group,
            ref int activeStride,
            int targetStride,
            int avoidBucketWhenGe3)
        {
            if (targetStride == activeStride)
                return;

            activeStride = targetStride;
            RebalanceGroup(group, targetStride, avoidBucketWhenGe3);
        }

        private static void RebalanceGroup(List<SystemTrackEntry> group, int stride, int avoidBucketWhenGe3)
        {
            int count = group.Count;
            if (count <= 0)
                return;

            if (stride <= 1)
            {
                for (int i = 0; i < count; i++)
                {
                    group[i].PhaseOffset = 0;
                    group[i].LastStride = stride;
                }
                return;
            }

            int effectiveAvoid = stride >= 3 ? avoidBucketWhenGe3 : -1;
            int n = Math.Min(count, MaxRebalanceGroupSize);
            for (int i = 0; i < n; i++)
            {
                SystemTrackEntry e = group[i];
                RebalanceWeights[i] = (e.HasMeasuredMs && e.EmaMs > 0.0001) ? e.EmaMs : e.StaticWeight;
            }

            WeightedStaggerPlanner.RebalanceOffsetsInPlace(
                RebalanceWeights, n, stride, effectiveAvoid, RebalanceOffsets, RebalanceOrder, RebalanceLoads);

            for (int i = 0; i < n; i++)
            {
                group[i].PhaseOffset = RebalanceOffsets[i];
                group[i].LastStride = stride;
            }
            for (int i = n; i < count; i++)
            {
                group[i].PhaseOffset = i % stride;
                group[i].LastStride = stride;
            }
        }

        /// <summary>
        /// Replacement target injected into Game.UpdateSystem.Update(...) by Harmony transpiler.
        /// Single lock-free dictionary lookup on the main thread for both throttling and profiling.
        /// </summary>
        public static void InvokeTracked(ComponentSystemBase system, SystemUpdatePhase phase)
        {
            if (system == null)
                return;

            bool modEnabled = BetterFpsRuntimeState.ModEnabled;
            if (!modEnabled)
            {
                system.Update();
                return;
            }

            bool profileFull = BetterFpsRuntimeState.ActiveProfilerMode == ProfilerMode.Full || BetterFpsRuntimeState.ProfilerEnabled;
            bool anyThrottle =
                BetterFpsRuntimeState.ThrottleVisualSystems ||
                BetterFpsRuntimeState.EnableHalfRateAuxRender ||
                BetterFpsRuntimeState.EnableLateGameSimThrottler ||
                BetterFpsRuntimeState.EnableVanillaUiThrottling;

            if (!profileFull && !anyThrottle)
            {
                system.Update();
                return;
            }

            SystemTrackEntry entry = GetOrCreateEntry(system, phase);

            if (anyThrottle && entry.Category != ThrottleCategory.None && ShouldSkipEntry(entry))
            {
                return;
            }

            if (!profileFull)
            {
                system.Update();
                return;
            }

            if (entry.SlotIndex < 0)
            {
                entry.SlotIndex = Aggregator.RegisterKey(entry.FullName, entry.AssemblyName, entry.PhaseName);
            }

            long start = Stopwatch.GetTimestamp();
            try
            {
                system.Update();
            }
            finally
            {
                long elapsedTicks = Stopwatch.GetTimestamp() - start;
                double ms = elapsedTicks * TicksToMs;
                if (ms >= 0.0 && !double.IsNaN(ms) && !double.IsInfinity(ms))
                {
                    if (!entry.HasMeasuredMs)
                    {
                        entry.EmaMs = ms;
                        entry.HasMeasuredMs = true;
                    }
                    else
                    {
                        entry.EmaMs += (ms - entry.EmaMs) * 0.15;
                    }

                    if (ms > _frameTopSysMs && !SystemProfilerAggregator.IsLoadPhase(entry.PhaseName))
                    {
                        _frameTopSysMs = ms;
                        _frameTopSysName = entry.ShortName;
                        _frameTopSysAsm = entry.AssemblyName;
                        _frameTopSysIsMod = entry.IsModSystem;
                    }

                    Aggregator.Record(entry.SlotIndex, ms, BetterFpsRuntimeState.ProfilerSpikeThresholdMs);
                }
            }
        }

        private static SystemTrackEntry GetOrCreateEntry(ComponentSystemBase system, SystemUpdatePhase phase)
        {
            if (Entries.TryGetValue(system, out SystemTrackEntry existing))
                return existing;

            Type type = system.GetType();
            string fullName = type.FullName ?? type.Name;
            string asmName = type.Assembly.GetName().Name ?? string.Empty;
            bool isMod = SystemProfilerAggregator.ClassifyIsModSystem(asmName);
            string shortName = SystemProfilerAggregator.FormatShortTypeName(fullName);
            string phaseName = GetCachedPhaseName(phase);

            double weight = 1.0;
            if (!StaticWeights.TryGetValue(fullName, out weight))
                weight = 1.0;

            ThrottleCategory cat = ThrottleCategory.None;
            // Strictly vanilla-only guarantee: NEVER throttle or alter third-party mod systems.
            if (!isMod)
            {
                if (LateGameSimTier1Names.Contains(fullName))
                {
                    if (!ExternalThrottleCompatPolicy.ShouldYieldLateSimThrottle(fullName, true) ||
                        !IsBigCityCountPaceActive(type))
                    {
                        cat = ThrottleCategory.LateSimTier1;
                    }
                }
                else if (LateGameSimTier2Names.Contains(fullName))
                    cat = ThrottleCategory.LateSimTier2;
                else if (SafeVanillaUiThrottleNames.Contains(fullName))
                    cat = ThrottleCategory.VanillaUi;
                else if (HalfRateAuxRenderNames.Contains(fullName))
                    cat = ThrottleCategory.AuxRender;
                else if (SafeVisualThrottleNames.Contains(fullName))
                    cat = ThrottleCategory.Visual;
            }

            var entry = new SystemTrackEntry(cat, fullName, shortName, asmName, isMod, phaseName, weight);

            switch (cat)
            {
                case ThrottleCategory.VanillaUi:
                    VanillaUiEntries.Add(entry);
                    _activeVanillaUiStride = 0;
                    break;
                case ThrottleCategory.AuxRender:
                    AuxRenderEntries.Add(entry);
                    _activeAuxRenderStride = 0;
                    break;
                case ThrottleCategory.Visual:
                    VisualEntries.Add(entry);
                    _activeVisualStride = 0;
                    break;
                case ThrottleCategory.LateSimTier1:
                    LateSim1Entries.Add(entry);
                    _activeLateSim1Stride = 0;
                    break;
                case ThrottleCategory.LateSimTier2:
                    LateSim2Entries.Add(entry);
                    _activeLateSim2Stride = 0;
                    break;
            }

            Entries[system] = entry;
            return entry;
        }

        private static bool IsBigCityCountPaceActive(Type systemType)
        {
            if (_checkedBigCityCompat)
                return _bigCityCountPaceActive;

            _checkedBigCityCompat = true;
            try
            {
                MethodInfo onUpdate = AccessTools.DeclaredMethod(systemType, "OnUpdate");
                HarmonyLib.Patches patches = onUpdate != null ? Harmony.GetPatchInfo(onUpdate) : null;
                if (patches?.Prefixes != null)
                {
                    for (int i = 0; i < patches.Prefixes.Count; i++)
                    {
                        if (string.Equals(
                            patches.Prefixes[i].owner,
                            ExternalThrottleCompatPolicy.BigCityPerformanceHarmonyId,
                            StringComparison.Ordinal))
                        {
                            _bigCityCountPaceActive = true;
                            ModDiagnostics.Info("Detected Big City Performance CountPace; yielding Better FPS throttling on Count* systems.");
                            break;
                        }
                    }
                }
            }
            catch
            {
            }

            return _bigCityCountPaceActive;
        }

        private static bool ShouldSkipEntry(SystemTrackEntry entry)
        {
            switch (entry.Category)
            {
                case ThrottleCategory.LateSimTier1:
                    if (!BetterFpsRuntimeState.EnableLateGameSimThrottler)
                        return false;
                    {
                        int stride = CoprimeThrottlePolicy.NormalizeCoprimeStride(BetterFpsRuntimeState.LateGameSimStride);
                        if (stride <= 1) return false;
                        EnsureGroupStagger(LateSim1Entries, ref _activeLateSim1Stride, stride, avoidBucketWhenGe3: -1);
                        long idx = ++entry.Counter;
                        if (WeightedStaggerPlanner.ShouldSkip(idx, entry.PhaseOffset, stride))
                        {
                            BetterFpsRuntimeState.LateGameSimSkippedCount++;
                            return true;
                        }
                        return false;
                    }

                case ThrottleCategory.LateSimTier2:
                    if (!BetterFpsRuntimeState.EnableLateGameSimThrottler)
                        return false;
                    if (BetterFpsRuntimeState.SimPacerCurrentInterval <= 1 &&
                        BetterFpsRuntimeState.CurrentBottleneck != BottleneckKind.CpuGameBound)
                    {
                        return false;
                    }
                    {
                        int stride = CoprimeThrottlePolicy.NormalizeCoprimeStride(BetterFpsRuntimeState.LateGameSimStride);
                        if (stride <= 1) return false;
                        EnsureGroupStagger(LateSim2Entries, ref _activeLateSim2Stride, stride, avoidBucketWhenGe3: -1);
                        long idx = ++entry.Counter;
                        if (WeightedStaggerPlanner.ShouldSkip(idx, entry.PhaseOffset, stride))
                        {
                            BetterFpsRuntimeState.LateGameSimSkippedCount++;
                            return true;
                        }
                        return false;
                    }

                case ThrottleCategory.AuxRender:
                    if (!BetterFpsRuntimeState.EnableHalfRateAuxRender && !BetterFpsRuntimeState.ThrottleVisualSystems)
                        return false;
                    {
                        int interval = BetterFpsRuntimeState.CurrentBottleneck == BottleneckKind.CpuGameBound ? 3 : 2;
                        EnsureGroupStagger(AuxRenderEntries, ref _activeAuxRenderStride, interval, avoidBucketWhenGe3: 0);
                        long idx = ++entry.Counter;
                        if (WeightedStaggerPlanner.ShouldSkip(idx, entry.PhaseOffset, interval))
                        {
                            BetterFpsRuntimeState.AuxRenderSkippedCount++;
                            return true;
                        }
                        return false;
                    }

                case ThrottleCategory.Visual:
                    if (!BetterFpsRuntimeState.ThrottleVisualSystems)
                        return false;
                    {
                        int interval = BetterFpsRuntimeState.CurrentBottleneck == BottleneckKind.CpuGameBound ? 4 : 2;
                        EnsureGroupStagger(VisualEntries, ref _activeVisualStride, interval, avoidBucketWhenGe3: 0);
                        long idx = ++entry.Counter;
                        return WeightedStaggerPlanner.ShouldSkip(idx, entry.PhaseOffset, interval);
                    }

                case ThrottleCategory.VanillaUi:
                    if (!BetterFpsRuntimeState.EnableVanillaUiThrottling)
                        return false;
                    {
                        // Target ~25-35 Hz passive UI updates at 80-120+ FPS, or half-rate below 80 FPS.
                        int interval = (BetterFpsRuntimeState.LatestCpuMainMs > 0f && BetterFpsRuntimeState.LatestCpuMainMs <= 12.5f) ? 3 : 2;
                        EnsureGroupStagger(VanillaUiEntries, ref _activeVanillaUiStride, interval, avoidBucketWhenGe3: 0);
                        long idx = ++entry.Counter;
                        if (WeightedStaggerPlanner.ShouldSkip(idx, entry.PhaseOffset, interval))
                        {
                            BetterFpsRuntimeState.VanillaUiSkippedCount++;
                            return true;
                        }
                        return false;
                    }

                default:
                    return false;
            }
        }
    }
}
