using System;
using System.Collections.Generic;
using System.Diagnostics;
using BetterFPS.Domain;
using BetterFPS.Systems;
using Game;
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

        private sealed class ThrottleEntry
        {
            public readonly ThrottleCategory Category;
            public long Counter;

            public ThrottleEntry(ThrottleCategory category)
            {
                Category = category;
            }
        }

        private static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;
        private static readonly object MapLock = new object();

        // Pre-resolved slots keyed by live system instance (zero allocations after warm-up).
        private static readonly Dictionary<ComponentSystemBase, int> InstanceSlots =
            new Dictionary<ComponentSystemBase, int>(256);

        private static readonly Dictionary<ComponentSystemBase, ThrottleEntry> ThrottleCache =
            new Dictionary<ComponentSystemBase, ThrottleEntry>(256);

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

        public static readonly SystemProfilerAggregator Aggregator = new SystemProfilerAggregator();

        public static void Reset()
        {
            Aggregator.Reset();
        }

        public static void ClearInstanceCaches()
        {
            lock (MapLock)
            {
                InstanceSlots.Clear();
                ThrottleCache.Clear();
            }
        }

        /// <summary>
        /// Replacement target injected into Game.UpdateSystem.Update(...) by Harmony transpiler.
        /// Supports low-overhead profiling, half-rate aux render/audio, and coprime late-game sim throttling.
        /// </summary>
        public static void InvokeTracked(ComponentSystemBase system, SystemUpdatePhase phase)
        {
            if (system == null)
                return;

            bool modEnabled = BetterFpsRuntimeState.ModEnabled;
            bool profile = modEnabled && BetterFpsRuntimeState.ProfilerEnabled;
            bool anyThrottle = modEnabled && (
                BetterFpsRuntimeState.ThrottleVisualSystems ||
                BetterFpsRuntimeState.EnableHalfRateAuxRender ||
                BetterFpsRuntimeState.EnableLateGameSimThrottler ||
                BetterFpsRuntimeState.EnableVanillaUiThrottling);

            if (!profile && !anyThrottle)
            {
                system.Update();
                return;
            }

            if (anyThrottle && ShouldSkipThrottledSystem(system))
            {
                return;
            }

            if (!profile)
            {
                system.Update();
                return;
            }

            int slotIndex = GetOrRegisterSlot(system, phase);
            long start = Stopwatch.GetTimestamp();
            try
            {
                system.Update();
            }
            finally
            {
                long elapsedTicks = Stopwatch.GetTimestamp() - start;
                double ms = elapsedTicks * TicksToMs;
                Aggregator.Record(slotIndex, ms, BetterFpsRuntimeState.ProfilerSpikeThresholdMs);
            }
        }

        private static bool ShouldSkipThrottledSystem(ComponentSystemBase system)
        {
            ThrottleEntry entry;
            lock (MapLock)
            {
                if (!ThrottleCache.TryGetValue(system, out entry))
                {
                    Type type = system.GetType();
                    string asmName = type.Assembly.GetName().Name ?? string.Empty;

                    // Strictly vanilla-only guarantee: NEVER throttle or alter third-party mod systems.
                    if (SystemProfilerAggregator.ClassifyIsModSystem(asmName))
                    {
                        entry = new ThrottleEntry(ThrottleCategory.None);
                        ThrottleCache[system] = entry;
                        return false;
                    }

                    string fullName = type.FullName ?? string.Empty;
                    ThrottleCategory cat = ThrottleCategory.None;

                    if (LateGameSimTier1Names.Contains(fullName))
                        cat = ThrottleCategory.LateSimTier1;
                    else if (LateGameSimTier2Names.Contains(fullName))
                        cat = ThrottleCategory.LateSimTier2;
                    else if (SafeVanillaUiThrottleNames.Contains(fullName))
                        cat = ThrottleCategory.VanillaUi;
                    else if (HalfRateAuxRenderNames.Contains(fullName))
                        cat = ThrottleCategory.AuxRender;
                    else if (SafeVisualThrottleNames.Contains(fullName))
                        cat = ThrottleCategory.Visual;

                    entry = new ThrottleEntry(cat);
                    ThrottleCache[system] = entry;
                }
            }

            switch (entry.Category)
            {
                case ThrottleCategory.None:
                    return false;

                case ThrottleCategory.LateSimTier1:
                    if (!BetterFpsRuntimeState.EnableLateGameSimThrottler)
                        return false;
                    {
                        int stride = CoprimeThrottlePolicy.NormalizeCoprimeStride(BetterFpsRuntimeState.LateGameSimStride);
                        if (stride <= 1) return false;
                        long idx = ++entry.Counter;
                        if (CoprimeThrottlePolicy.ShouldSkipInvocation(idx, stride))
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
                        long idx = ++entry.Counter;
                        if (CoprimeThrottlePolicy.ShouldSkipInvocation(idx, stride))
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
                        long idx = ++entry.Counter;
                        if ((idx % interval) != 0)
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
                        long idx = ++entry.Counter;
                        return (idx % interval) != 0;
                    }

                case ThrottleCategory.VanillaUi:
                    if (!BetterFpsRuntimeState.EnableVanillaUiThrottling)
                        return false;
                    {
                        // Target ~25-35 Hz passive UI updates at 80-120+ FPS, or half-rate below 80 FPS.
                        int interval = (BetterFpsRuntimeState.LatestCpuMainMs > 0f && BetterFpsRuntimeState.LatestCpuMainMs <= 12.5f) ? 3 : 2;
                        long idx = ++entry.Counter;
                        if ((idx % interval) != 0)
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

        private static int GetOrRegisterSlot(ComponentSystemBase system, SystemUpdatePhase phase)
        {
            lock (MapLock)
            {
                if (InstanceSlots.TryGetValue(system, out int existing))
                    return existing;

                Type type = system.GetType();
                string fullName = type.FullName ?? type.Name;
                string asmName = type.Assembly.GetName().Name ?? string.Empty;
                int slot = Aggregator.RegisterKey(fullName, asmName, phase.ToString());
                InstanceSlots[system] = slot;
                return slot;
            }
        }
    }
}
