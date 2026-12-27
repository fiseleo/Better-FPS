using System;
using System.Reflection;
using BetterFPS.Infrastructure;
using BetterFPS.Systems;
using Colossal.Serialization.Entities;
using Game.Prefabs;
using Game.Rendering;
using Game.Simulation;
using HarmonyLib;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace BetterFPS.Patches
{
    /// <summary>
    /// Accelerates 8 vanilla CS2 dense-grid simulation/render systems asynchronously on Unity Job
    /// worker threads using native 256-bit AVX2 + FMA3 kernels. Strictly vanilla-only:
    /// never touches or intercepts any third-party mod system.
    ///
    /// v1.0.5: Zero-boxing hot path using CellMapAccess&lt;T&gt; FieldRefAccess, typed SystemBase.Dependency
    /// delegates, and a persistent reusable 2D terrain+water height buffer for WindSimulationSystem.
    /// </summary>
    public static unsafe class Avx2VanillaSimPatches
    {
        public const int TotalTargetSystems = 8;
        public static int PatchedSystemCount { get; private set; }

        // Open-instance delegates for protected Unity.Entities.SystemBase.Dependency (zero boxing).
        private static readonly PropertyInfo DependencyProp =
            AccessTools.Property(typeof(SystemBase), "Dependency");
        private static readonly Func<SystemBase, JobHandle> GetDependencyDel = CreateDependencyGetter();
        private static readonly Action<SystemBase, JobHandle> SetDependencyDel = CreateDependencySetter();

        /// <summary>
        /// Strongly typed zero-boxing access to CellMapSystem&lt;T&gt; inherited fields.
        /// </summary>
        private static class CellMapAccess<T> where T : struct, ISerializable
        {
            public static readonly AccessTools.FieldRef<CellMapSystem<T>, NativeArray<T>> MapRef =
                SafeFieldRef<CellMapSystem<T>, NativeArray<T>>("m_Map");
            public static readonly AccessTools.FieldRef<CellMapSystem<T>, JobHandle> WriteDepsRef =
                SafeFieldRef<CellMapSystem<T>, JobHandle>("m_WriteDependencies");
            public static readonly AccessTools.FieldRef<CellMapSystem<T>, JobHandle> ReadDepsRef =
                SafeFieldRef<CellMapSystem<T>, JobHandle>("m_ReadDependencies");

            public static bool IsReady => MapRef != null && WriteDepsRef != null && ReadDepsRef != null;

            public static string FindMissing()
            {
                string m = null;
                if (MapRef == null) m = AppendMissing(m, "CellMapSystem.m_Map");
                if (WriteDepsRef == null) m = AppendMissing(m, "CellMapSystem.m_WriteDependencies");
                if (ReadDepsRef == null) m = AppendMissing(m, "CellMapSystem.m_ReadDependencies");
                return m;
            }
        }

        // GroundPollutionSystem
        private static readonly AccessTools.FieldRef<GroundPollutionSystem, SimulationSystem> GroundSimRef =
            SafeFieldRef<GroundPollutionSystem, SimulationSystem>("m_SimulationSystem");
        private static readonly AccessTools.FieldRef<GroundPollutionSystem, EntityQuery> GroundParamQueryRef =
            SafeFieldRef<GroundPollutionSystem, EntityQuery>("m_PollutionParameterGroup");

        // AirPollutionSystem
        private static readonly AccessTools.FieldRef<AirPollutionSystem, WindSystem> AirWindSysRef =
            SafeFieldRef<AirPollutionSystem, WindSystem>("m_WindSystem");
        private static readonly AccessTools.FieldRef<AirPollutionSystem, SimulationSystem> AirSimRef =
            SafeFieldRef<AirPollutionSystem, SimulationSystem>("m_SimulationSystem");
        private static readonly AccessTools.FieldRef<AirPollutionSystem, EntityQuery> AirParamQueryRef =
            SafeFieldRef<AirPollutionSystem, EntityQuery>("m_PollutionParameterQuery");

        // WindSimulationSystem
        private static readonly AccessTools.FieldRef<WindSimulationSystem, TerrainSystem> WindTerrainSysRef =
            SafeFieldRef<WindSimulationSystem, TerrainSystem>("m_TerrainSystem");
        private static readonly AccessTools.FieldRef<WindSimulationSystem, WaterSystem> WindWaterSysRef =
            SafeFieldRef<WindSimulationSystem, WaterSystem>("m_WaterSystem");
        private static readonly AccessTools.FieldRef<WindSimulationSystem, bool> WindOddRef =
            SafeFieldRef<WindSimulationSystem, bool>("m_Odd");
        private static readonly AccessTools.FieldRef<WindSimulationSystem, JobHandle> WindDepsRef =
            SafeFieldRef<WindSimulationSystem, JobHandle>("m_Deps");
        private static readonly AccessTools.FieldRef<WindSimulationSystem, NativeArray<WindSimulationSystem.WindCell>> WindCellsRef =
            SafeFieldRef<WindSimulationSystem, NativeArray<WindSimulationSystem.WindCell>>("m_Cells");

        // GroundWaterSystem
        private static readonly AccessTools.FieldRef<GroundWaterSystem, EntityQuery> GwParamQueryRef =
            SafeFieldRef<GroundWaterSystem, EntityQuery>("m_ParameterQuery");

        // WindTextureSystem
        private static readonly AccessTools.FieldRef<WindTextureSystem, WindSystem> WtWindSysRef =
            SafeFieldRef<WindTextureSystem, WindSystem>("m_WindSystem");
        private static readonly AccessTools.FieldRef<WindTextureSystem, Texture2D> WtTextureRef =
            SafeFieldRef<WindTextureSystem, Texture2D>("m_WindTexture");
        private static readonly AccessTools.FieldRef<WindTextureSystem, JobHandle> WtUpdateHandleRef =
            SafeFieldRef<WindTextureSystem, JobHandle>("m_UpdateHandle");
        private static readonly AccessTools.FieldRef<WindTextureSystem, bool> WtRequireUpdateRef =
            SafeFieldRef<WindTextureSystem, bool>("m_RequireUpdate");
        private static readonly AccessTools.FieldRef<WindTextureSystem, bool> WtRequireApplyRef =
            SafeFieldRef<WindTextureSystem, bool>("m_RequireApply");

        // Persistent reusable height buffer for WindSimulationSystem.UpdateWindVelocityJob (Phase 1: still resampled every step).
        private static NativeArray<float> _windHeightsBuffer;
        private static int _windHeightsLength;
        private static JobHandle _windHeightsLastHandle;

        private static Func<SystemBase, JobHandle> CreateDependencyGetter()
        {
            try
            {
                MethodInfo mi = DependencyProp?.GetGetMethod(true);
                if (mi == null) return null;
                return (Func<SystemBase, JobHandle>)Delegate.CreateDelegate(typeof(Func<SystemBase, JobHandle>), mi);
            }
            catch
            {
                return null;
            }
        }

        private static Action<SystemBase, JobHandle> CreateDependencySetter()
        {
            try
            {
                MethodInfo mi = DependencyProp?.GetSetMethod(true);
                if (mi == null) return null;
                return (Action<SystemBase, JobHandle>)Delegate.CreateDelegate(typeof(Action<SystemBase, JobHandle>), mi);
            }
            catch
            {
                return null;
            }
        }

        private static AccessTools.FieldRef<T, TField> SafeFieldRef<T, TField>(string fieldName) where T : class
        {
            try
            {
                return AccessTools.FieldRefAccess<T, TField>(fieldName);
            }
            catch
            {
                return null;
            }
        }

        private static string AppendMissing(string existing, string item)
        {
            return existing == null ? item : existing + ", " + item;
        }

        private struct Avx2NoisePollutionJob : IJob
        {
            public NativeArray<NoisePollution> PollutionMap;
            public int Size;

            public void Execute()
            {
                short* ptr = (short*)PollutionMap.GetUnsafePtr();
                NativeAvx2Bridge.RunNoisePollutionStep(ptr, Size);
            }
        }

        private struct Avx2GroundPollutionJob : IJob
        {
            public NativeArray<GroundPollution> PollutionMap;
            public float FadeAmount;
            public uint Seed;

            public void Execute()
            {
                short* ptr = (short*)PollutionMap.GetUnsafePtr();
                NativeAvx2Bridge.RunGroundPollutionFade(ptr, PollutionMap.Length, FadeAmount, Seed);
            }
        }

        private struct Avx2AirPollutionJob : IJob
        {
            public NativeArray<AirPollution> PollutionMap;
            [ReadOnly] public NativeArray<Wind> WindMap;
            public int PollSize;
            public int WindSize;
            public float MapSize;
            public float AdvectionSpeed;
            public float FadeAmount;
            public uint Seed;

            public void Execute()
            {
                int count = PollSize * PollSize;
                var scratch = new NativeArray<short>(count, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                try
                {
                    short* pollPtr = (short*)PollutionMap.GetUnsafePtr();
                    float* windPtr = (float*)WindMap.GetUnsafeReadOnlyPtr();
                    short* scratchPtr = (short*)scratch.GetUnsafePtr();
                    NativeAvx2Bridge.RunAirPollutionStep(
                        pollPtr, windPtr, PollSize, WindSize,
                        MapSize, AdvectionSpeed, FadeAmount, Seed, scratchPtr);
                }
                finally
                {
                    scratch.Dispose();
                }
            }
        }

        private struct Avx2WindPressureJob : IJobParallelFor
        {
            [NativeDisableParallelForRestriction]
            public NativeArray<WindSimulationSystem.WindCell> Cells;
            public int ResX;
            public int ResY;
            public int ResZ;
            public float WindX;
            public float WindY;

            public void Execute(int zIndex)
            {
                float* ptr = (float*)Cells.GetUnsafePtr();
                NativeAvx2Bridge.RunWindPressureSlice(ptr, ResX, ResY, ResZ, zIndex, zIndex + 1, WindX, WindY);
            }
        }

        private struct Avx2WindHeightPrepJob : IJob
        {
            [ReadOnly] public TerrainHeightData TerrainData;
            [ReadOnly] public WaterSurfaceData<SurfaceWater> WaterData;
            [WriteOnly] public NativeArray<float> Heights2D;
            public int Count;

            public void Execute()
            {
                for (int i = 0; i < Count; i++)
                {
                    float3 pos = WindSimulationSystem.GetCellCenter(i);
                    Heights2D[i] = WaterUtils.SampleHeight(ref WaterData, ref TerrainData, pos);
                }
            }
        }

        private struct Avx2WindVelocityJob : IJobParallelFor
        {
            [NativeDisableParallelForRestriction]
            public NativeArray<WindSimulationSystem.WindCell> Cells;
            [ReadOnly]
            public NativeArray<float> Heights2D;
            public int ResX;
            public int ResY;
            public int ResZ;
            public float TerrainMinY;
            public float TerrainMaxY;
            public float LayerHeight;
            public float AirSlowdown;
            public float TerrainSlowdown;
            public float VerticalSlowdown;
            public float ChangeFactor;

            public void Execute(int zIndex)
            {
                float* cellsPtr = (float*)Cells.GetUnsafePtr();
                float* heightsPtr = (float*)Heights2D.GetUnsafeReadOnlyPtr();
                NativeAvx2Bridge.RunWindVelocitySlice(
                    cellsPtr, heightsPtr, ResX, ResY, ResZ, zIndex, zIndex + 1,
                    TerrainMinY, TerrainMaxY, LayerHeight,
                    AirSlowdown, TerrainSlowdown, VerticalSlowdown, ChangeFactor);
            }
        }

        private struct Avx2TrafficAmbienceJob : IJob
        {
            public NativeArray<TrafficAmbienceCell> TrafficMap;

            public void Execute()
            {
                float* ptr = (float*)TrafficMap.GetUnsafePtr();
                NativeAvx2Bridge.RunTrafficAmbienceSwap(ptr, TrafficMap.Length);
            }
        }

        private struct Avx2ZoneAmbienceJob : IJob
        {
            public NativeArray<ZoneAmbienceCell> ZoneMap;

            public void Execute()
            {
                float* ptr = (float*)ZoneMap.GetUnsafePtr();
                NativeAvx2Bridge.RunZoneAmbienceSwap(ptr, ZoneMap.Length);
            }
        }

        private struct Avx2GroundWaterJob : IJob
        {
            public NativeArray<GroundWater> GroundWaterMap;
            public int Size;
            public float Replenish;
            public int Purification;

            public void Execute()
            {
                int tmpInts = Size * Size * 2;
                var tmp = new NativeArray<int>(tmpInts, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                try
                {
                    short* mapPtr = (short*)GroundWaterMap.GetUnsafePtr();
                    int* tmpPtr = (int*)tmp.GetUnsafePtr();
                    NativeAvx2Bridge.RunGroundWaterStep(mapPtr, Size, Replenish, Purification, tmpPtr);
                }
                finally
                {
                    tmp.Dispose();
                }
            }
        }

        private struct Avx2WindTextureCopyJob : IJob
        {
            [ReadOnly] public NativeArray<Wind> WindMap;
            public NativeArray<float2> WindTexture;

            public void Execute()
            {
                float* srcPtr = (float*)WindMap.GetUnsafeReadOnlyPtr();
                float* dstPtr = (float*)WindTexture.GetUnsafePtr();
                NativeAvx2Bridge.RunCopyFloat2(srcPtr, dstPtr, WindMap.Length);
            }
        }

        public static void DisposePersistentBuffers()
        {
            try
            {
                _windHeightsLastHandle.Complete();
                _windHeightsLastHandle = default(JobHandle);
                if (_windHeightsBuffer.IsCreated)
                {
                    _windHeightsBuffer.Dispose();
                }
                _windHeightsLength = 0;
            }
            catch (Exception ex)
            {
                ModDiagnostics.Warn("DisposePersistentBuffers warning: " + ex.Message);
            }
        }

        public static void Apply(Harmony harmony)
        {
            PatchedSystemCount = 0;
            BetterFpsRuntimeState.Avx2PatchedSystemsCount = 0;
            BetterFpsRuntimeState.Avx2TotalSystemsCount = TotalTargetSystems;
            if (harmony == null)
                return;

            string depMissing = null;
            if (GetDependencyDel == null) depMissing = AppendMissing(depMissing, "SystemBase.get_Dependency");
            if (SetDependencyDel == null) depMissing = AppendMissing(depMissing, "SystemBase.set_Dependency");

            int count = 0;
            count += TryPatch(harmony, typeof(NoisePollutionSystem), nameof(PrefixNoisePollution),
                CellMapAccess<NoisePollution>.FindMissing());

            string groundMissing = CellMapAccess<GroundPollution>.FindMissing();
            if (GroundSimRef == null) groundMissing = AppendMissing(groundMissing, "m_SimulationSystem");
            if (GroundParamQueryRef == null) groundMissing = AppendMissing(groundMissing, "m_PollutionParameterGroup");
            if (depMissing != null) groundMissing = AppendMissing(groundMissing, depMissing);
            count += TryPatch(harmony, typeof(GroundPollutionSystem), nameof(PrefixGroundPollution), groundMissing);

            string airMissing = CellMapAccess<AirPollution>.FindMissing();
            if (AirWindSysRef == null) airMissing = AppendMissing(airMissing, "m_WindSystem");
            if (AirSimRef == null) airMissing = AppendMissing(airMissing, "m_SimulationSystem");
            if (AirParamQueryRef == null) airMissing = AppendMissing(airMissing, "m_PollutionParameterQuery");
            if (depMissing != null) airMissing = AppendMissing(airMissing, depMissing);
            count += TryPatch(harmony, typeof(AirPollutionSystem), nameof(PrefixAirPollution), airMissing);

            string windMissing = null;
            if (WindTerrainSysRef == null) windMissing = AppendMissing(windMissing, "m_TerrainSystem");
            if (WindWaterSysRef == null) windMissing = AppendMissing(windMissing, "m_WaterSystem");
            if (WindOddRef == null) windMissing = AppendMissing(windMissing, "m_Odd");
            if (WindDepsRef == null) windMissing = AppendMissing(windMissing, "m_Deps");
            if (WindCellsRef == null) windMissing = AppendMissing(windMissing, "m_Cells");
            if (depMissing != null) windMissing = AppendMissing(windMissing, depMissing);
            count += TryPatch(harmony, typeof(WindSimulationSystem), nameof(PrefixWindSimulation), windMissing);

            string trafficMissing = CellMapAccess<TrafficAmbienceCell>.FindMissing();
            if (depMissing != null) trafficMissing = AppendMissing(trafficMissing, depMissing);
            count += TryPatch(harmony, typeof(TrafficAmbienceSystem), nameof(PrefixTrafficAmbience), trafficMissing);

            string zoneMissing = CellMapAccess<ZoneAmbienceCell>.FindMissing();
            if (depMissing != null) zoneMissing = AppendMissing(zoneMissing, depMissing);
            count += TryPatch(harmony, typeof(ZoneAmbienceSystem), nameof(PrefixZoneAmbience), zoneMissing);

            string gwMissing = CellMapAccess<GroundWater>.FindMissing();
            if (GwParamQueryRef == null) gwMissing = AppendMissing(gwMissing, "m_ParameterQuery");
            if (depMissing != null) gwMissing = AppendMissing(gwMissing, depMissing);
            count += TryPatch(harmony, typeof(GroundWaterSystem), nameof(PrefixGroundWater), gwMissing);

            string wtMissing = null;
            if (WtWindSysRef == null) wtMissing = AppendMissing(wtMissing, "m_WindSystem");
            if (WtTextureRef == null) wtMissing = AppendMissing(wtMissing, "m_WindTexture");
            if (WtUpdateHandleRef == null) wtMissing = AppendMissing(wtMissing, "m_UpdateHandle");
            if (WtRequireUpdateRef == null) wtMissing = AppendMissing(wtMissing, "m_RequireUpdate");
            if (WtRequireApplyRef == null) wtMissing = AppendMissing(wtMissing, "m_RequireApply");
            count += TryPatch(harmony, typeof(WindTextureSystem), nameof(PrefixWindTexture), wtMissing);

            PatchedSystemCount = count;
            BetterFpsRuntimeState.Avx2PatchedSystemsCount = count;
            ModDiagnostics.Info("Avx2VanillaSimPatches (zero-boxing FieldRef) installed on " + count + "/" + TotalTargetSystems + " vanilla CS2 systems.");
        }

        private static int TryPatch(Harmony harmony, Type systemType, string prefixName, string missingFields)
        {
            if (missingFields != null)
            {
                ModDiagnostics.Warn("AVX2 patch skipped for " + systemType.Name + " (missing: " + missingFields + ").");
                return 0;
            }
            MethodInfo onUpdate = AccessTools.Method(systemType, "OnUpdate", Type.EmptyTypes);
            if (onUpdate == null)
            {
                ModDiagnostics.Warn("AVX2 patch skipped for " + systemType.Name + " (OnUpdate not found).");
                return 0;
            }
            harmony.Patch(onUpdate, prefix: new HarmonyMethod(typeof(Avx2VanillaSimPatches), prefixName));
            ModDiagnostics.Info("Patched vanilla " + systemType.Name + ".OnUpdate for zero-boxing AVX2+FMA3 execution.");
            return 1;
        }

        private static bool ShouldRunAvx2()
        {
            return BetterFpsRuntimeState.ModEnabled
                && BetterFpsRuntimeState.EnableAvx2SimKernels
                && NativeAvx2Bridge.IsAvailable;
        }

        private static bool PrefixNoisePollution(NoisePollutionSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            int size = NoisePollutionSystem.kTextureSize;
            NativeArray<NoisePollution> map = CellMapAccess<NoisePollution>.MapRef(__instance);
            if (!map.IsCreated || map.Length != size * size || size < 16 || size > 1024 || (size & 15) != 0)
                return true;

            ref JobHandle writeDeps = ref CellMapAccess<NoisePollution>.WriteDepsRef(__instance);
            JobHandle readDeps = CellMapAccess<NoisePollution>.ReadDepsRef(__instance);
            var job = new Avx2NoisePollutionJob { PollutionMap = map, Size = size };
            writeDeps = job.Schedule(JobHandle.CombineDependencies(readDeps, writeDeps));
            return false;
        }

        private static bool PrefixGroundPollution(GroundPollutionSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            NativeArray<GroundPollution> map = CellMapAccess<GroundPollution>.MapRef(__instance);
            if (!map.IsCreated || map.Length <= 0)
                return true;

            SimulationSystem sim = GroundSimRef(__instance);
            ref EntityQuery paramQuery = ref GroundParamQueryRef(__instance);
            if (sim == null || !paramQuery.TryGetSingleton(out PollutionParameterData parameters))
                return true;

            ref JobHandle writeDeps = ref CellMapAccess<GroundPollution>.WriteDepsRef(__instance);
            JobHandle readDeps = CellMapAccess<GroundPollution>.ReadDepsRef(__instance);
            JobHandle curDep = GetDependencyDel(__instance);

            uint seed = MixSeed(sim.frameIndex, (uint)Environment.TickCount);
            float fadeAmount = (float)parameters.m_GroundFade / (float)GroundPollutionSystem.kUpdatesPerDay;

            var job = new Avx2GroundPollutionJob
            {
                PollutionMap = map,
                FadeAmount = fadeAmount,
                Seed = seed
            };
            JobHandle handle = job.Schedule(JobHandle.CombineDependencies(writeDeps, readDeps, curDep));
            writeDeps = handle;
            SetDependencyDel(__instance, JobHandle.CombineDependencies(readDeps, handle));
            return false;
        }

        private static bool PrefixAirPollution(AirPollutionSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            int pollSize = AirPollutionSystem.kTextureSize;
            int windSize = WindSystem.kTextureSize;
            NativeArray<AirPollution> map = CellMapAccess<AirPollution>.MapRef(__instance);
            if (!map.IsCreated || map.Length != pollSize * pollSize || pollSize < 16 || pollSize > 1024 || (pollSize & 15) != 0)
                return true;

            WindSystem windSys = AirWindSysRef(__instance);
            SimulationSystem sim = AirSimRef(__instance);
            ref EntityQuery paramQuery = ref AirParamQueryRef(__instance);
            if (windSys == null || sim == null || !paramQuery.TryGetSingleton(out PollutionParameterData parameters))
                return true;

            NativeArray<Wind> windMap = windSys.GetMap(true, out JobHandle windDeps);
            if (!windMap.IsCreated || windMap.Length != windSize * windSize || windSize < 4 || windSize > 1024)
                return true;

            ref JobHandle writeDeps = ref CellMapAccess<AirPollution>.WriteDepsRef(__instance);
            JobHandle readDeps = CellMapAccess<AirPollution>.ReadDepsRef(__instance);
            JobHandle curDep = GetDependencyDel(__instance);

            uint seed = MixSeed(sim.frameIndex, (uint)Environment.TickCount ^ 0x517CC1B7u);
            float fadeAmount = (float)parameters.m_AirFade / (float)AirPollutionSystem.kUpdatesPerDay;

            var job = new Avx2AirPollutionJob
            {
                PollutionMap = map,
                WindMap = windMap,
                PollSize = pollSize,
                WindSize = windSize,
                MapSize = CellMapSystem<AirPollution>.kMapSize,
                AdvectionSpeed = parameters.m_WindAdvectionSpeed,
                FadeAmount = fadeAmount,
                Seed = seed
            };
            JobHandle combined = JobHandle.CombineDependencies(
                JobHandle.CombineDependencies(windDeps, writeDeps),
                JobHandle.CombineDependencies(readDeps, curDep));
            JobHandle handle = job.Schedule(combined);
            windSys.AddReader(handle);
            writeDeps = handle;
            SetDependencyDel(__instance, JobHandle.CombineDependencies(readDeps, handle));
            return false;
        }

        private static bool PrefixWindSimulation(WindSimulationSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            TerrainSystem terrainSys = WindTerrainSysRef(__instance);
            if (terrainSys == null || terrainSys.heightmap == null)
                return true;

            int3 res = WindSimulationSystem.kResolution;
            NativeArray<WindSimulationSystem.WindCell> cells = WindCellsRef(__instance);
            if (!cells.IsCreated || cells.Length != res.x * res.y * res.z || res.x < 2 || res.y < 2 || res.z < 2)
                return true;

            ref bool oddRef = ref WindOddRef(__instance);
            ref JobHandle depsRef = ref WindDepsRef(__instance);
            JobHandle curDep = GetDependencyDel(__instance);

            if (!oddRef)
            {
                // UpdatePressureJob half-step (vanilla flips m_Odd false -> true)
                float2 wind = __instance.constantWind / 10f;
                var job = new Avx2WindPressureJob
                {
                    Cells = cells,
                    ResX = res.x,
                    ResY = res.y,
                    ResZ = res.z,
                    WindX = wind.x,
                    WindY = wind.y
                };
                JobHandle handle = job.Schedule(res.z, 2, JobHandle.CombineDependencies(depsRef, curDep));
                oddRef = true;
                depsRef = handle;
                SetDependencyDel(__instance, handle);
                return false;
            }

            // UpdateWindVelocityJob half-step (vanilla flips m_Odd true -> false)
            // Phase 1 persistent buffer reuse eliminates repeated Allocator.TempJob allocations
            // while keeping per-step height sampling for 100% flood/dam/river accuracy.
            WaterSystem waterSys = WindWaterSysRef(__instance);
            if (waterSys == null)
                return true;

            TerrainHeightData terrainData = terrainSys.GetHeightData();
            if (!terrainData.isCreated || terrainData.scale.y <= 0f)
                return true;

            WaterSurfaceData<SurfaceWater> waterData = waterSys.GetSurfaceData(out JobHandle waterDeps);
            if (!waterData.isCreated)
                return true;

            float minY = TerrainUtils.ToWorldSpace(ref terrainData, 0f);
            float maxY = TerrainUtils.ToWorldSpace(ref terrainData, 65535f);
            float layerHeight = 65535f / (terrainData.scale.y * (float)res.z);
            if (layerHeight <= 1e-6f)
                return true;

            int grid2D = res.x * res.y;
            if (!_windHeightsBuffer.IsCreated || _windHeightsLength != grid2D)
            {
                DisposePersistentBuffers();
                _windHeightsBuffer = new NativeArray<float>(grid2D, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                _windHeightsLength = grid2D;
            }

            try
            {
                JobHandle prepInputDep = JobHandle.CombineDependencies(waterDeps, curDep, _windHeightsLastHandle);
                var prepJob = new Avx2WindHeightPrepJob
                {
                    TerrainData = terrainData,
                    WaterData = waterData,
                    Heights2D = _windHeightsBuffer,
                    Count = grid2D
                };
                JobHandle prepHandle = prepJob.Schedule(prepInputDep);
                waterSys.AddSurfaceReader(prepHandle);
                terrainSys.AddCPUHeightReader(prepHandle);

                var velJob = new Avx2WindVelocityJob
                {
                    Cells = cells,
                    Heights2D = _windHeightsBuffer,
                    ResX = res.x,
                    ResY = res.y,
                    ResZ = res.z,
                    TerrainMinY = minY,
                    TerrainMaxY = maxY,
                    LayerHeight = layerHeight,
                    AirSlowdown = WindSimulationSystem.kAirSlowdown,
                    TerrainSlowdown = WindSimulationSystem.kTerrainSlowdown,
                    VerticalSlowdown = WindSimulationSystem.kVerticalSlowdown,
                    ChangeFactor = WindSimulationSystem.kChangeFactor
                };
                JobHandle velHandle = velJob.Schedule(res.z - 1, 2, JobHandle.CombineDependencies(depsRef, prepHandle));

                _windHeightsLastHandle = velHandle;
                oddRef = false;
                depsRef = velHandle;
                SetDependencyDel(__instance, velHandle);
                return false;
            }
            catch (Exception ex)
            {
                ModDiagnostics.Warn("Avx2WindVelocity fallback to vanilla: " + ex.Message);
                return true;
            }
        }

        private static bool PrefixTrafficAmbience(TrafficAmbienceSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            NativeArray<TrafficAmbienceCell> map = CellMapAccess<TrafficAmbienceCell>.MapRef(__instance);
            if (!map.IsCreated || map.Length <= 0)
                return true;

            ref JobHandle writeDeps = ref CellMapAccess<TrafficAmbienceCell>.WriteDepsRef(__instance);
            JobHandle readDeps = CellMapAccess<TrafficAmbienceCell>.ReadDepsRef(__instance);
            JobHandle curDep = GetDependencyDel(__instance);

            var job = new Avx2TrafficAmbienceJob { TrafficMap = map };
            JobHandle handle = job.Schedule(JobHandle.CombineDependencies(writeDeps, readDeps, curDep));
            writeDeps = handle;
            SetDependencyDel(__instance, JobHandle.CombineDependencies(readDeps, handle));
            return false;
        }

        private static bool PrefixZoneAmbience(ZoneAmbienceSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null || UnsafeUtility.SizeOf<ZoneAmbienceCell>() != 160)
                return true;

            NativeArray<ZoneAmbienceCell> map = CellMapAccess<ZoneAmbienceCell>.MapRef(__instance);
            if (!map.IsCreated || map.Length <= 0)
                return true;

            ref JobHandle writeDeps = ref CellMapAccess<ZoneAmbienceCell>.WriteDepsRef(__instance);
            JobHandle readDeps = CellMapAccess<ZoneAmbienceCell>.ReadDepsRef(__instance);
            JobHandle curDep = GetDependencyDel(__instance);

            var job = new Avx2ZoneAmbienceJob { ZoneMap = map };
            JobHandle handle = job.Schedule(JobHandle.CombineDependencies(writeDeps, readDeps, curDep));
            writeDeps = handle;
            SetDependencyDel(__instance, JobHandle.CombineDependencies(readDeps, handle));
            return false;
        }

        private static bool PrefixGroundWater(GroundWaterSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null || UnsafeUtility.SizeOf<GroundWater>() != 6)
                return true;

            int size = GroundWaterSystem.kTextureSize;
            NativeArray<GroundWater> map = CellMapAccess<GroundWater>.MapRef(__instance);
            if (!map.IsCreated || map.Length != size * size || size < 16 || size > 1024 || (size & 15) != 0)
                return true;

            ref EntityQuery paramQuery = ref GwParamQueryRef(__instance);
            if (!paramQuery.TryGetSingleton(out WaterPipeParameterData parameters))
                return true;

            ref JobHandle writeDeps = ref CellMapAccess<GroundWater>.WriteDepsRef(__instance);
            JobHandle readDeps = CellMapAccess<GroundWater>.ReadDepsRef(__instance);
            JobHandle curDep = GetDependencyDel(__instance);

            var job = new Avx2GroundWaterJob
            {
                GroundWaterMap = map,
                Size = size,
                Replenish = parameters.m_GroundwaterReplenish,
                Purification = parameters.m_GroundwaterPurification
            };
            JobHandle handle = job.Schedule(JobHandle.CombineDependencies(writeDeps, readDeps, curDep));
            writeDeps = handle;
            SetDependencyDel(__instance, JobHandle.CombineDependencies(readDeps, handle));
            return false;
        }

        private static bool PrefixWindTexture(WindTextureSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            ref bool requireUpdateRef = ref WtRequireUpdateRef(__instance);
            if (!requireUpdateRef)
                return false;

            WindSystem windSys = WtWindSysRef(__instance);
            Texture2D windTex = WtTextureRef(__instance);
            if (windSys == null || windTex == null)
                return true;

            NativeArray<Wind> windMap = windSys.GetMap(true, out JobHandle deps);
            NativeArray<float2> texData = windTex.GetRawTextureData<float2>();
            if (!windMap.IsCreated || !texData.IsCreated || windMap.Length <= 0 || windMap.Length != texData.Length)
                return true;

            requireUpdateRef = false;
            WtRequireApplyRef(__instance) = true;

            var job = new Avx2WindTextureCopyJob
            {
                WindMap = windMap,
                WindTexture = texData
            };
            JobHandle handle = job.Schedule(deps);
            WtUpdateHandleRef(__instance) = handle;
            windSys.AddReader(handle);
            return false;
        }

        private static uint MixSeed(uint a, uint b)
        {
            uint x = a * 0x9E3779B9u ^ (b + 0x85EBCA6Bu);
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return x == 0u ? 0xA5A5A5A5u : x;
        }
    }
}
