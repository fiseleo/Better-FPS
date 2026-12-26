using System;
using System.Reflection;
using BetterFPS.Infrastructure;
using BetterFPS.Systems;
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
    /// </summary>
    public static unsafe class Avx2VanillaSimPatches
    {
        public const int TotalTargetSystems = 8;
        public static int PatchedSystemCount { get; private set; }

        // Dependency is declared on Unity.Entities.SystemBase (NOT ComponentSystemBase!).
        private static readonly PropertyInfo DependencyProp =
            AccessTools.Property(typeof(SystemBase), "Dependency");

        // NoisePollutionSystem
        private static readonly FieldInfo NoiseMapField =
            AccessTools.Field(typeof(NoisePollutionSystem), "m_Map");
        private static readonly FieldInfo NoiseWriteDepsField =
            AccessTools.Field(typeof(NoisePollutionSystem), "m_WriteDependencies");
        private static readonly FieldInfo NoiseReadDepsField =
            AccessTools.Field(typeof(NoisePollutionSystem), "m_ReadDependencies");

        // GroundPollutionSystem
        private static readonly FieldInfo GroundMapField =
            AccessTools.Field(typeof(GroundPollutionSystem), "m_Map");
        private static readonly FieldInfo GroundWriteDepsField =
            AccessTools.Field(typeof(GroundPollutionSystem), "m_WriteDependencies");
        private static readonly FieldInfo GroundReadDepsField =
            AccessTools.Field(typeof(GroundPollutionSystem), "m_ReadDependencies");
        private static readonly FieldInfo GroundSimField =
            AccessTools.Field(typeof(GroundPollutionSystem), "m_SimulationSystem");
        private static readonly FieldInfo GroundParamQueryField =
            AccessTools.Field(typeof(GroundPollutionSystem), "m_PollutionParameterGroup");

        // AirPollutionSystem
        private static readonly FieldInfo AirMapField =
            AccessTools.Field(typeof(AirPollutionSystem), "m_Map");
        private static readonly FieldInfo AirWriteDepsField =
            AccessTools.Field(typeof(AirPollutionSystem), "m_WriteDependencies");
        private static readonly FieldInfo AirReadDepsField =
            AccessTools.Field(typeof(AirPollutionSystem), "m_ReadDependencies");
        private static readonly FieldInfo AirWindSysField =
            AccessTools.Field(typeof(AirPollutionSystem), "m_WindSystem");
        private static readonly FieldInfo AirSimField =
            AccessTools.Field(typeof(AirPollutionSystem), "m_SimulationSystem");
        private static readonly FieldInfo AirParamQueryField =
            AccessTools.Field(typeof(AirPollutionSystem), "m_PollutionParameterQuery");

        // WindSimulationSystem
        private static readonly FieldInfo WindTerrainSysField =
            AccessTools.Field(typeof(WindSimulationSystem), "m_TerrainSystem");
        private static readonly FieldInfo WindWaterSysField =
            AccessTools.Field(typeof(WindSimulationSystem), "m_WaterSystem");
        private static readonly FieldInfo WindOddField =
            AccessTools.Field(typeof(WindSimulationSystem), "m_Odd");
        private static readonly FieldInfo WindDepsField =
            AccessTools.Field(typeof(WindSimulationSystem), "m_Deps");
        private static readonly FieldInfo WindCellsField =
            AccessTools.Field(typeof(WindSimulationSystem), "m_Cells");

        // TrafficAmbienceSystem
        private static readonly FieldInfo TrafficMapField =
            AccessTools.Field(typeof(TrafficAmbienceSystem), "m_Map");
        private static readonly FieldInfo TrafficWriteDepsField =
            AccessTools.Field(typeof(TrafficAmbienceSystem), "m_WriteDependencies");
        private static readonly FieldInfo TrafficReadDepsField =
            AccessTools.Field(typeof(TrafficAmbienceSystem), "m_ReadDependencies");

        // ZoneAmbienceSystem
        private static readonly FieldInfo ZoneMapField =
            AccessTools.Field(typeof(ZoneAmbienceSystem), "m_Map");
        private static readonly FieldInfo ZoneWriteDepsField =
            AccessTools.Field(typeof(ZoneAmbienceSystem), "m_WriteDependencies");
        private static readonly FieldInfo ZoneReadDepsField =
            AccessTools.Field(typeof(ZoneAmbienceSystem), "m_ReadDependencies");

        // GroundWaterSystem
        private static readonly FieldInfo GwMapField =
            AccessTools.Field(typeof(GroundWaterSystem), "m_Map");
        private static readonly FieldInfo GwWriteDepsField =
            AccessTools.Field(typeof(GroundWaterSystem), "m_WriteDependencies");
        private static readonly FieldInfo GwReadDepsField =
            AccessTools.Field(typeof(GroundWaterSystem), "m_ReadDependencies");
        private static readonly FieldInfo GwParamQueryField =
            AccessTools.Field(typeof(GroundWaterSystem), "m_ParameterQuery");

        // WindTextureSystem
        private static readonly FieldInfo WtWindSysField =
            AccessTools.Field(typeof(WindTextureSystem), "m_WindSystem");
        private static readonly FieldInfo WtTextureField =
            AccessTools.Field(typeof(WindTextureSystem), "m_WindTexture");
        private static readonly FieldInfo WtUpdateHandleField =
            AccessTools.Field(typeof(WindTextureSystem), "m_UpdateHandle");
        private static readonly FieldInfo WtRequireUpdateField =
            AccessTools.Field(typeof(WindTextureSystem), "m_RequireUpdate");
        private static readonly FieldInfo WtRequireApplyField =
            AccessTools.Field(typeof(WindTextureSystem), "m_RequireApply");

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
            [ReadOnly] [DeallocateOnJobCompletion]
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

        public static void Apply(Harmony harmony)
        {
            PatchedSystemCount = 0;
            BetterFpsRuntimeState.Avx2PatchedSystemsCount = 0;
            BetterFpsRuntimeState.Avx2TotalSystemsCount = TotalTargetSystems;
            if (harmony == null)
                return;

            int count = 0;
            count += TryPatch(harmony, typeof(NoisePollutionSystem), nameof(PrefixNoisePollution),
                FindMissing(
                    ("m_Map", NoiseMapField), ("m_WriteDependencies", NoiseWriteDepsField), ("m_ReadDependencies", NoiseReadDepsField)));
            count += TryPatch(harmony, typeof(GroundPollutionSystem), nameof(PrefixGroundPollution),
                FindMissing(
                    ("m_Map", GroundMapField), ("m_WriteDependencies", GroundWriteDepsField), ("m_ReadDependencies", GroundReadDepsField),
                    ("m_SimulationSystem", GroundSimField), ("m_PollutionParameterGroup", GroundParamQueryField), ("SystemBase.Dependency", DependencyProp)));
            count += TryPatch(harmony, typeof(AirPollutionSystem), nameof(PrefixAirPollution),
                FindMissing(
                    ("m_Map", AirMapField), ("m_WriteDependencies", AirWriteDepsField), ("m_ReadDependencies", AirReadDepsField),
                    ("m_WindSystem", AirWindSysField), ("m_SimulationSystem", AirSimField), ("m_PollutionParameterQuery", AirParamQueryField), ("SystemBase.Dependency", DependencyProp)));
            count += TryPatch(harmony, typeof(WindSimulationSystem), nameof(PrefixWindSimulation),
                FindMissing(
                    ("m_TerrainSystem", WindTerrainSysField), ("m_WaterSystem", WindWaterSysField),
                    ("m_Odd", WindOddField), ("m_Deps", WindDepsField),
                    ("m_Cells", WindCellsField), ("SystemBase.Dependency", DependencyProp)));
            count += TryPatch(harmony, typeof(TrafficAmbienceSystem), nameof(PrefixTrafficAmbience),
                FindMissing(
                    ("m_Map", TrafficMapField), ("m_WriteDependencies", TrafficWriteDepsField), ("m_ReadDependencies", TrafficReadDepsField), ("SystemBase.Dependency", DependencyProp)));
            count += TryPatch(harmony, typeof(ZoneAmbienceSystem), nameof(PrefixZoneAmbience),
                FindMissing(
                    ("m_Map", ZoneMapField), ("m_WriteDependencies", ZoneWriteDepsField), ("m_ReadDependencies", ZoneReadDepsField), ("SystemBase.Dependency", DependencyProp)));
            count += TryPatch(harmony, typeof(GroundWaterSystem), nameof(PrefixGroundWater),
                FindMissing(
                    ("m_Map", GwMapField), ("m_WriteDependencies", GwWriteDepsField), ("m_ReadDependencies", GwReadDepsField),
                    ("m_ParameterQuery", GwParamQueryField), ("SystemBase.Dependency", DependencyProp)));
            count += TryPatch(harmony, typeof(WindTextureSystem), nameof(PrefixWindTexture),
                FindMissing(
                    ("m_WindSystem", WtWindSysField), ("m_WindTexture", WtTextureField), ("m_UpdateHandle", WtUpdateHandleField),
                    ("m_RequireUpdate", WtRequireUpdateField), ("m_RequireApply", WtRequireApplyField)));

            PatchedSystemCount = count;
            BetterFpsRuntimeState.Avx2PatchedSystemsCount = count;
            ModDiagnostics.Info("Avx2VanillaSimPatches installed on " + count + "/" + TotalTargetSystems + " vanilla CS2 systems.");
        }

        private static string FindMissing(params (string Name, MemberInfo Member)[] members)
        {
            string missing = null;
            for (int i = 0; i < members.Length; i++)
            {
                if (members[i].Member == null)
                {
                    missing = missing == null ? members[i].Name : missing + ", " + members[i].Name;
                }
            }
            return missing;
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
            ModDiagnostics.Info("Patched vanilla " + systemType.Name + ".OnUpdate for AVX2+FMA3 execution.");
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
            var map = (NativeArray<NoisePollution>)NoiseMapField.GetValue(__instance);
            if (!map.IsCreated || map.Length != size * size || size < 16 || size > 1024 || (size & 15) != 0)
                return true;

            var writeDeps = (JobHandle)NoiseWriteDepsField.GetValue(__instance);
            var readDeps = (JobHandle)NoiseReadDepsField.GetValue(__instance);
            var job = new Avx2NoisePollutionJob { PollutionMap = map, Size = size };
            JobHandle handle = job.Schedule(JobHandle.CombineDependencies(readDeps, writeDeps));
            NoiseWriteDepsField.SetValue(__instance, handle);
            return false;
        }

        private static bool PrefixGroundPollution(GroundPollutionSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            var map = (NativeArray<GroundPollution>)GroundMapField.GetValue(__instance);
            if (!map.IsCreated || map.Length <= 0)
                return true;

            var sim = GroundSimField.GetValue(__instance) as SimulationSystem;
            var paramQuery = (EntityQuery)GroundParamQueryField.GetValue(__instance);
            if (sim == null || !paramQuery.TryGetSingleton(out PollutionParameterData parameters))
                return true;

            var writeDeps = (JobHandle)GroundWriteDepsField.GetValue(__instance);
            var readDeps = (JobHandle)GroundReadDepsField.GetValue(__instance);
            var curDep = (JobHandle)DependencyProp.GetValue(__instance);

            uint seed = MixSeed(sim.frameIndex, (uint)Environment.TickCount);
            float fadeAmount = (float)parameters.m_GroundFade / (float)GroundPollutionSystem.kUpdatesPerDay;

            var job = new Avx2GroundPollutionJob
            {
                PollutionMap = map,
                FadeAmount = fadeAmount,
                Seed = seed
            };
            JobHandle handle = job.Schedule(JobHandle.CombineDependencies(writeDeps, readDeps, curDep));
            GroundWriteDepsField.SetValue(__instance, handle);
            DependencyProp.SetValue(__instance, JobHandle.CombineDependencies(readDeps, handle));
            return false;
        }

        private static bool PrefixAirPollution(AirPollutionSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            int pollSize = AirPollutionSystem.kTextureSize;
            int windSize = WindSystem.kTextureSize;
            var map = (NativeArray<AirPollution>)AirMapField.GetValue(__instance);
            if (!map.IsCreated || map.Length != pollSize * pollSize || pollSize < 16 || pollSize > 1024 || (pollSize & 15) != 0)
                return true;

            var windSys = AirWindSysField.GetValue(__instance) as WindSystem;
            var sim = AirSimField.GetValue(__instance) as SimulationSystem;
            var paramQuery = (EntityQuery)AirParamQueryField.GetValue(__instance);
            if (windSys == null || sim == null || !paramQuery.TryGetSingleton(out PollutionParameterData parameters))
                return true;

            NativeArray<Wind> windMap = windSys.GetMap(true, out JobHandle windDeps);
            if (!windMap.IsCreated || windMap.Length != windSize * windSize || windSize < 4 || windSize > 1024)
                return true;

            var writeDeps = (JobHandle)AirWriteDepsField.GetValue(__instance);
            var readDeps = (JobHandle)AirReadDepsField.GetValue(__instance);
            var curDep = (JobHandle)DependencyProp.GetValue(__instance);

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
            AirWriteDepsField.SetValue(__instance, handle);
            DependencyProp.SetValue(__instance, JobHandle.CombineDependencies(readDeps, handle));
            return false;
        }

        private static bool PrefixWindSimulation(WindSimulationSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            var terrainSys = WindTerrainSysField.GetValue(__instance) as TerrainSystem;
            if (terrainSys == null || terrainSys.heightmap == null)
                return true;

            int3 res = WindSimulationSystem.kResolution;
            var cells = (NativeArray<WindSimulationSystem.WindCell>)WindCellsField.GetValue(__instance);
            if (!cells.IsCreated || cells.Length != res.x * res.y * res.z || res.x < 2 || res.y < 2 || res.z < 2)
                return true;

            bool prevOdd = (bool)WindOddField.GetValue(__instance);
            var prevDeps = (JobHandle)WindDepsField.GetValue(__instance);
            var curDep = (JobHandle)DependencyProp.GetValue(__instance);

            if (!prevOdd)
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
                JobHandle handle = job.Schedule(res.z, 2, JobHandle.CombineDependencies(prevDeps, curDep));
                WindOddField.SetValue(__instance, true);
                WindDepsField.SetValue(__instance, handle);
                DependencyProp.SetValue(__instance, handle);
                return false;
            }

            // UpdateWindVelocityJob half-step (vanilla flips m_Odd true -> false)
            // Deduplicates 178,605 redundant height samples down to 4,096 (43.6x reduction) + AVX2/FMA3!
            var waterSys = WindWaterSysField.GetValue(__instance) as WaterSystem;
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
            var heights2D = new NativeArray<float>(grid2D, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            bool scheduled = false;
            try
            {
                var prepJob = new Avx2WindHeightPrepJob
                {
                    TerrainData = terrainData,
                    WaterData = waterData,
                    Heights2D = heights2D,
                    Count = grid2D
                };
                JobHandle prepHandle = prepJob.Schedule(JobHandle.CombineDependencies(waterDeps, curDep));
                waterSys.AddSurfaceReader(prepHandle);
                terrainSys.AddCPUHeightReader(prepHandle);

                var velJob = new Avx2WindVelocityJob
                {
                    Cells = cells,
                    Heights2D = heights2D,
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
                JobHandle velHandle = velJob.Schedule(res.z - 1, 2, JobHandle.CombineDependencies(prevDeps, prepHandle));
                scheduled = true;

                WindOddField.SetValue(__instance, false);
                WindDepsField.SetValue(__instance, velHandle);
                DependencyProp.SetValue(__instance, velHandle);
                return false;
            }
            catch (Exception ex)
            {
                if (!scheduled && heights2D.IsCreated)
                    heights2D.Dispose();
                ModDiagnostics.Warn("Avx2WindVelocity fallback to vanilla: " + ex.Message);
                return true;
            }
        }

        private static bool PrefixTrafficAmbience(TrafficAmbienceSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            var map = (NativeArray<TrafficAmbienceCell>)TrafficMapField.GetValue(__instance);
            if (!map.IsCreated || map.Length <= 0)
                return true;

            var writeDeps = (JobHandle)TrafficWriteDepsField.GetValue(__instance);
            var readDeps = (JobHandle)TrafficReadDepsField.GetValue(__instance);
            var curDep = (JobHandle)DependencyProp.GetValue(__instance);

            var job = new Avx2TrafficAmbienceJob { TrafficMap = map };
            JobHandle handle = job.Schedule(JobHandle.CombineDependencies(writeDeps, readDeps, curDep));
            TrafficWriteDepsField.SetValue(__instance, handle);
            DependencyProp.SetValue(__instance, JobHandle.CombineDependencies(readDeps, handle));
            return false;
        }

        private static bool PrefixZoneAmbience(ZoneAmbienceSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null || UnsafeUtility.SizeOf<ZoneAmbienceCell>() != 160)
                return true;

            var map = (NativeArray<ZoneAmbienceCell>)ZoneMapField.GetValue(__instance);
            if (!map.IsCreated || map.Length <= 0)
                return true;

            var writeDeps = (JobHandle)ZoneWriteDepsField.GetValue(__instance);
            var readDeps = (JobHandle)ZoneReadDepsField.GetValue(__instance);
            var curDep = (JobHandle)DependencyProp.GetValue(__instance);

            var job = new Avx2ZoneAmbienceJob { ZoneMap = map };
            JobHandle handle = job.Schedule(JobHandle.CombineDependencies(writeDeps, readDeps, curDep));
            ZoneWriteDepsField.SetValue(__instance, handle);
            DependencyProp.SetValue(__instance, JobHandle.CombineDependencies(readDeps, handle));
            return false;
        }

        private static bool PrefixGroundWater(GroundWaterSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null || UnsafeUtility.SizeOf<GroundWater>() != 6)
                return true;

            int size = GroundWaterSystem.kTextureSize;
            var map = (NativeArray<GroundWater>)GwMapField.GetValue(__instance);
            if (!map.IsCreated || map.Length != size * size || size < 16 || size > 1024 || (size & 15) != 0)
                return true;

            var paramQuery = (EntityQuery)GwParamQueryField.GetValue(__instance);
            if (!paramQuery.TryGetSingleton(out WaterPipeParameterData parameters))
                return true;

            var writeDeps = (JobHandle)GwWriteDepsField.GetValue(__instance);
            var readDeps = (JobHandle)GwReadDepsField.GetValue(__instance);
            var curDep = (JobHandle)DependencyProp.GetValue(__instance);

            var job = new Avx2GroundWaterJob
            {
                GroundWaterMap = map,
                Size = size,
                Replenish = parameters.m_GroundwaterReplenish,
                Purification = parameters.m_GroundwaterPurification
            };
            JobHandle handle = job.Schedule(JobHandle.CombineDependencies(writeDeps, readDeps, curDep));
            GwWriteDepsField.SetValue(__instance, handle);
            DependencyProp.SetValue(__instance, JobHandle.CombineDependencies(readDeps, handle));
            return false;
        }

        private static bool PrefixWindTexture(WindTextureSystem __instance)
        {
            if (!ShouldRunAvx2() || __instance == null)
                return true;

            bool requireUpdate = (bool)WtRequireUpdateField.GetValue(__instance);
            if (!requireUpdate)
                return false;

            var windSys = WtWindSysField.GetValue(__instance) as WindSystem;
            var windTex = WtTextureField.GetValue(__instance) as Texture2D;
            if (windSys == null || windTex == null)
                return true;

            NativeArray<Wind> windMap = windSys.GetMap(true, out JobHandle deps);
            NativeArray<float2> texData = windTex.GetRawTextureData<float2>();
            if (!windMap.IsCreated || !texData.IsCreated || windMap.Length <= 0 || windMap.Length != texData.Length)
                return true;

            WtRequireUpdateField.SetValue(__instance, false);
            WtRequireApplyField.SetValue(__instance, true);

            var job = new Avx2WindTextureCopyJob
            {
                WindMap = windMap,
                WindTexture = texData
            };
            JobHandle handle = job.Schedule(deps);
            WtUpdateHandleField.SetValue(__instance, handle);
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
