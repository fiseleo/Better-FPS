using System;
using System.Reflection;
using BetterFPS.Infrastructure;
using BetterFPS.Systems;
using Game.Prefabs;
using Game.Simulation;
using HarmonyLib;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace BetterFPS.Patches
{
    /// <summary>
    /// Accelerates 5 vanilla CS2 dense-grid simulation systems asynchronously on Unity Job
    /// worker threads using native 256-bit AVX2 + FMA3 kernels. Strictly vanilla-only:
    /// never touches or intercepts any third-party mod system.
    /// </summary>
    public static unsafe class Avx2VanillaSimPatches
    {
        public static int PatchedSystemCount { get; private set; }

        private static readonly PropertyInfo DependencyProp =
            AccessTools.Property(typeof(ComponentSystemBase), "Dependency");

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

        private struct Avx2TrafficAmbienceJob : IJob
        {
            public NativeArray<TrafficAmbienceCell> TrafficMap;

            public void Execute()
            {
                float* ptr = (float*)TrafficMap.GetUnsafePtr();
                NativeAvx2Bridge.RunTrafficAmbienceSwap(ptr, TrafficMap.Length);
            }
        }

        public static void Apply(Harmony harmony)
        {
            PatchedSystemCount = 0;
            if (harmony == null)
                return;

            int count = 0;
            count += TryPatch(harmony, typeof(NoisePollutionSystem), nameof(PrefixNoisePollution),
                NoiseMapField != null && NoiseWriteDepsField != null && NoiseReadDepsField != null);
            count += TryPatch(harmony, typeof(GroundPollutionSystem), nameof(PrefixGroundPollution),
                GroundMapField != null && GroundWriteDepsField != null && GroundReadDepsField != null &&
                GroundSimField != null && GroundParamQueryField != null && DependencyProp != null);
            count += TryPatch(harmony, typeof(AirPollutionSystem), nameof(PrefixAirPollution),
                AirMapField != null && AirWriteDepsField != null && AirReadDepsField != null &&
                AirWindSysField != null && AirSimField != null && AirParamQueryField != null && DependencyProp != null);
            count += TryPatch(harmony, typeof(WindSimulationSystem), nameof(PrefixWindSimulation),
                WindTerrainSysField != null && WindOddField != null && WindDepsField != null &&
                WindCellsField != null && DependencyProp != null);
            count += TryPatch(harmony, typeof(TrafficAmbienceSystem), nameof(PrefixTrafficAmbience),
                TrafficMapField != null && TrafficWriteDepsField != null && TrafficReadDepsField != null && DependencyProp != null);

            PatchedSystemCount = count;
            ModDiagnostics.Info("Avx2VanillaSimPatches installed on " + count + "/5 vanilla CS2 simulation systems.");
        }

        private static int TryPatch(Harmony harmony, Type systemType, string prefixName, bool fieldsOk)
        {
            if (!fieldsOk)
            {
                ModDiagnostics.Warn("AVX2 patch skipped for " + systemType.Name + " (missing reflection fields).");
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

            bool prevOdd = (bool)WindOddField.GetValue(__instance);
            // Only intercept the UpdatePressureJob half-step (when vanilla flips m_Odd false -> true).
            if (prevOdd)
                return true;

            int3 res = WindSimulationSystem.kResolution;
            var cells = (NativeArray<WindSimulationSystem.WindCell>)WindCellsField.GetValue(__instance);
            if (!cells.IsCreated || cells.Length != res.x * res.y * res.z || res.x < 2 || res.y < 2 || res.z < 2)
                return true;

            var prevDeps = (JobHandle)WindDepsField.GetValue(__instance);
            var curDep = (JobHandle)DependencyProp.GetValue(__instance);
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
