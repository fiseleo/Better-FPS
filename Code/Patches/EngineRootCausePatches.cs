using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BetterFPS.Domain;
using BetterFPS.Infrastructure;
using BetterFPS.Systems;
using Game;
using Game.Rendering;
using Game.SceneFlow;
using Game.Simulation;
using HarmonyLib;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine.Rendering;

namespace BetterFPS.Patches
{
    public static class EngineRootCausePatches
    {
        public const string HarmonyId = "com.fiseleo.betterfps";
        private static Harmony _harmony;

        private static readonly SimulationPacerCore SimPacer = new SimulationPacerCore();

        private static readonly AccessTools.FieldRef<SimulationSystem, float> SimSelectedSpeedRef =
            SafeFieldRef<SimulationSystem, float>("m_SelectedSpeed");
        private static readonly AccessTools.FieldRef<SimulationSystem, float> SimLastSpeedRef =
            SafeFieldRef<SimulationSystem, float>("m_LastSpeed");
        private static readonly AccessTools.FieldRef<SimulationSystem, float> SimTimerRef =
            SafeFieldRef<SimulationSystem, float>("m_Timer");
        private static readonly AccessTools.FieldRef<SimulationSystem, bool> SimIsLoadingRef =
            SafeFieldRef<SimulationSystem, bool>("m_IsLoading");
        private static readonly AccessTools.FieldRef<SimulationSystem, float> SimSmoothSpeedRef =
            SafeFieldRef<SimulationSystem, float>("<smoothSpeed>k__BackingField");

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

        private struct SimPaceState
        {
            public bool Modified;
            public bool Skipped;
            public float OrigSelectedSpeed;
            public float OrigLastSpeed;
            public float OrigTimer;
            public float OrigSmoothSpeed;
        }

        private static readonly MethodInfo TargetSystemUpdateMethod =
            AccessTools.Method(typeof(ComponentSystemBase), nameof(ComponentSystemBase.Update), Type.EmptyTypes);

        private static readonly MethodInfo ReplacementInvokeTrackedMethod =
            AccessTools.Method(typeof(SystemProfilerService), nameof(SystemProfilerService.InvokeTracked),
                new[] { typeof(ComponentSystemBase), typeof(SystemUpdatePhase) });

        public static void ApplyAll()
        {
            if (_harmony != null)
                return;

            _harmony = new Harmony(HarmonyId);
            int transpiledCount = 0;

            try
            {
                // 1) Transpile BOTH UpdateSystem.Update overloads
                MethodInfo u1 = AccessTools.Method(typeof(UpdateSystem), nameof(UpdateSystem.Update),
                    new[] { typeof(SystemUpdatePhase) });
                MethodInfo u2 = AccessTools.Method(typeof(UpdateSystem), nameof(UpdateSystem.Update),
                    new[] { typeof(SystemUpdatePhase), typeof(uint), typeof(int) });

                var transpiler = new HarmonyMethod(typeof(EngineRootCausePatches), nameof(TranspileUpdateSystem));
                var phasePrefix = new HarmonyMethod(typeof(EngineRootCausePatches), nameof(PrefixUpdateSystemPhase));
                var phasePostfix = new HarmonyMethod(typeof(EngineRootCausePatches), nameof(PostfixUpdateSystemPhase));
                if (u1 != null)
                {
                    _harmony.Patch(u1, prefix: phasePrefix, postfix: phasePostfix, transpiler: transpiler);
                    transpiledCount++;
                    ModDiagnostics.Info("Patched UpdateSystem.Update(SystemUpdatePhase)");
                }
                if (u2 != null)
                {
                    _harmony.Patch(u2, prefix: phasePrefix, postfix: phasePostfix, transpiler: transpiler);
                    transpiledCount++;
                    ModDiagnostics.Info("Patched UpdateSystem.Update(SystemUpdatePhase, uint, int)");
                }

                // 2) RenderingSystem.GetShadowCullingData Postfix (fixes hardcoded 2048f bug + altitude culling)
                MethodInfo getShadowCulling = AccessTools.Method(typeof(RenderingSystem), nameof(RenderingSystem.GetShadowCullingData), Type.EmptyTypes);
                if (getShadowCulling != null)
                {
                    _harmony.Patch(getShadowCulling,
                        postfix: new HarmonyMethod(typeof(EngineRootCausePatches), nameof(PostfixGetShadowCullingData)));
                    ModDiagnostics.Info("Patched RenderingSystem.GetShadowCullingData");
                }
                else
                {
                    ModDiagnostics.Warn("Could not find RenderingSystem.GetShadowCullingData");
                }

                // 3) RenderingSystem.GetMotionVectorsEnabled Postfix (safe motion vector gating)
                MethodInfo getMotionVectors = AccessTools.Method(typeof(RenderingSystem), "GetMotionVectorsEnabled", Type.EmptyTypes);
                if (getMotionVectors != null)
                {
                    _harmony.Patch(getMotionVectors,
                        postfix: new HarmonyMethod(typeof(EngineRootCausePatches), nameof(PostfixGetMotionVectorsEnabled)));
                    ModDiagnostics.Info("Patched RenderingSystem.GetMotionVectorsEnabled");
                }
                else
                {
                    ModDiagnostics.Warn("Could not find RenderingSystem.GetMotionVectorsEnabled");
                }

                // 4) BatchDataSystem.GetLevelOfDetail Postfix (zoom taper + motion dip + governor scale)
                MethodInfo getLod = AccessTools.Method(typeof(BatchDataSystem), nameof(BatchDataSystem.GetLevelOfDetail),
                    new[] { typeof(float), typeof(IGameCameraController) });
                if (getLod != null)
                {
                    _harmony.Patch(getLod,
                        postfix: new HarmonyMethod(typeof(EngineRootCausePatches), nameof(PostfixGetLevelOfDetail)));
                    ModDiagnostics.Info("Patched BatchDataSystem.GetLevelOfDetail");
                }
                else
                {
                    ModDiagnostics.Warn("Could not find BatchDataSystem.GetLevelOfDetail");
                }

                // 5) WaterSystem.OnSimulateGPU Prefix (skip when paused or on throttled frames)
                MethodInfo waterSim = AccessTools.Method(typeof(WaterSystem), nameof(WaterSystem.OnSimulateGPU),
                    new[] { typeof(CommandBuffer) });
                if (waterSim != null)
                {
                    _harmony.Patch(waterSim,
                        prefix: new HarmonyMethod(typeof(EngineRootCausePatches), nameof(PrefixWaterOnSimulateGpu)));
                    ModDiagnostics.Info("Patched WaterSystem.OnSimulateGPU");
                }
                else
                {
                    ModDiagnostics.Warn("Could not find WaterSystem.OnSimulateGPU");
                }

                // 6) SimulationSystem.OnUpdate Prefix/Postfix (decoupled sim pacing for 100+ FPS, zero-boxing FieldRef)
                MethodInfo simUpdate = AccessTools.Method(typeof(SimulationSystem), "OnUpdate", Type.EmptyTypes);
                if (simUpdate != null && SimSelectedSpeedRef != null && SimTimerRef != null)
                {
                    _harmony.Patch(simUpdate,
                        prefix: new HarmonyMethod(typeof(EngineRootCausePatches), nameof(PrefixSimulationOnUpdate)),
                        postfix: new HarmonyMethod(typeof(EngineRootCausePatches), nameof(PostfixSimulationOnUpdate)));
                    ModDiagnostics.Info("Patched SimulationSystem.OnUpdate for zero-boxing frame-budgeted pacing");
                }
                else
                {
                    ModDiagnostics.Warn("Could not patch SimulationSystem.OnUpdate (missing method/fields)");
                }

                // 7) Vanilla-only AVX2 + FMA3 native simulation kernels (5 dense-grid systems)
                Avx2VanillaSimPatches.Apply(_harmony);

                BetterFpsRuntimeState.UpdateSystemTranspiledCount = transpiledCount;
                BetterFpsRuntimeState.PatchesInstalled = true;
            }
            catch (Exception ex)
            {
                ModDiagnostics.Error("Failed applying BetterFPS Harmony patches", ex);
            }
        }

        public static void RemoveAll()
        {
            try
            {
                if (_harmony != null)
                {
                    _harmony.UnpatchAll(HarmonyId);
                    _harmony = null;
                }
                Avx2VanillaSimPatches.DisposePersistentBuffers();
                BetterFpsRuntimeState.PatchesInstalled = false;
                BetterFpsRuntimeState.UpdateSystemTranspiledCount = 0;
                SimPacer.Reset();
                SystemProfilerService.ClearInstanceCaches();
            }
            catch (Exception ex)
            {
                ModDiagnostics.Error("Failed removing BetterFPS Harmony patches", ex);
            }
        }

        private static void PrefixUpdateSystemPhase(SystemUpdatePhase phase)
        {
            SystemProfilerService.BeginPhase(phase);
        }

        private static void PostfixUpdateSystemPhase(SystemUpdatePhase phase)
        {
            SystemProfilerService.EndPhase(phase);
        }

        private static IEnumerable<CodeInstruction> TranspileUpdateSystem(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var list = new List<CodeInstruction>(instructions);
            if (TargetSystemUpdateMethod == null || ReplacementInvokeTrackedMethod == null)
            {
                ModDiagnostics.Warn("TranspileUpdateSystem skipped: missing target/replacement method info.");
                return list;
            }

            int replacements = 0;
            var output = new List<CodeInstruction>(list.Count + 4);
            for (int i = 0; i < list.Count; i++)
            {
                CodeInstruction inst = list[i];
                if ((inst.opcode == OpCodes.Callvirt || inst.opcode == OpCodes.Call) &&
                    inst.operand is MethodInfo mi &&
                    mi == TargetSystemUpdateMethod)
                {
                    // Stack before callvirt: [system]
                    // Push arg 1 (SystemUpdatePhase phase) -> [system, phase]
                    var ldPhase = new CodeInstruction(OpCodes.Ldarg_1);
                    var callWrapper = new CodeInstruction(OpCodes.Call, ReplacementInvokeTrackedMethod);
                    if (inst.labels != null && inst.labels.Count > 0)
                    {
                        ldPhase.labels.AddRange(inst.labels);
                    }
                    if (inst.blocks != null && inst.blocks.Count > 0)
                    {
                        ldPhase.blocks.AddRange(inst.blocks);
                    }
                    output.Add(ldPhase);
                    output.Add(callWrapper);
                    replacements++;
                }
                else
                {
                    output.Add(inst);
                }
            }

            ModDiagnostics.Info("TranspileUpdateSystem(" + (original?.Name ?? "?") + ") replaced " + replacements + " ComponentSystemBase.Update calls.");
            return replacements > 0 ? output : list;
        }

        private static void PostfixGetShadowCullingData(ref float3 __result)
        {
            if (!BetterFpsRuntimeState.ModEnabled)
                return;

            float res = BetterFpsRuntimeState.FixShadowCullingResolutionBug
                ? BetterFpsRuntimeState.EffectiveShadowResolution
                : __result.x;

            ShadowCullingMath.ComputeCorrectedShadowCulling(
                res,
                __result.y,
                __result.z,
                BetterFpsRuntimeState.EffectiveShadowCullingMultiplier,
                BetterFpsRuntimeState.CameraHeightNormalized,
                BetterFpsRuntimeState.AltitudeShadowCullingBoost,
                out float outRes,
                out float outHeight,
                out float outVolume);

            __result = new float3(outRes, outHeight, outVolume);
        }

        private static void PostfixGetMotionVectorsEnabled(ref bool __result)
        {
            if (!BetterFpsRuntimeState.ModEnabled)
                return;

            bool allow = MotionVectorPolicy.ShouldEnableMotionVectors(
                BetterFpsRuntimeState.SmartDisableMotionVectors,
                BetterFpsRuntimeState.IsUpscalerActive,
                BetterFpsRuntimeState.IsTaaActive,
                BetterFpsRuntimeState.IsMotionBlurActive,
                BetterFpsRuntimeState.IsVolumetricReprojectionActive);

            __result = __result && allow;
            BetterFpsRuntimeState.EffectiveMotionVectorsEnabled = __result;
        }

        private static void PostfixGetLevelOfDetail(ref float __result)
        {
            if (!BetterFpsRuntimeState.ModEnabled)
                return;

            float effective = LodCurveMath.ComputeEffectiveLod(
                __result,
                BetterFpsRuntimeState.UserLodScaleMultiplier,
                BetterFpsRuntimeState.GovernorLodScale,
                BetterFpsRuntimeState.CameraZoom,
                BetterFpsRuntimeState.CameraSpeed,
                BetterFpsRuntimeState.ZoomOutLodTaper,
                BetterFpsRuntimeState.CameraMotionLodDip,
                BetterFpsRuntimeState.GovernorMinLod);

            __result = effective;
            BetterFpsRuntimeState.EffectiveLodScale = effective;
        }

        private static bool PrefixWaterOnSimulateGpu()
        {
            if (!BetterFpsRuntimeState.ModEnabled)
                return true;

            if (BetterFpsRuntimeState.PauseWaterGpuSimWhenPaused &&
                BetterFpsRuntimeState.SimulationSelectedSpeed <= 0.0001f &&
                !BetterFpsRuntimeState.IsTerrainUpdating)
            {
                BetterFpsRuntimeState.WaterGpuSkippedCount++;
                return false;
            }

            int interval = BetterFpsRuntimeState.EffectiveWaterGpuSimInterval;
            if (interval <= 1)
                return true;

            long frame = ++BetterFpsRuntimeState.WaterGpuFrameCounter;
            if ((frame % interval) != 0)
            {
                BetterFpsRuntimeState.WaterGpuSkippedCount++;
                return false;
            }

            return true;
        }

        private static void PrefixSimulationOnUpdate(SimulationSystem __instance, out SimPaceState __state)
        {
            __state = default(SimPaceState);
            if (!BetterFpsRuntimeState.ModEnabled || !BetterFpsRuntimeState.DecoupleSimForHighFps)
            {
                BetterFpsRuntimeState.SimPacerCurrentInterval = 1;
                return;
            }

            if (__instance == null || (GameManager.instance != null && GameManager.instance.isGameLoading))
                return;

            if (SimIsLoadingRef != null && SimIsLoadingRef(__instance))
                return;

            ref float selectedSpeedRef = ref SimSelectedSpeedRef(__instance);
            float origSpeed = selectedSpeedRef;
            if (origSpeed <= 0.0001f)
            {
                BetterFpsRuntimeState.SimPacerCurrentInterval = 1;
                return;
            }

            var input = new SimPacerInput
            {
                Enabled = true,
                TargetFps = BetterFpsRuntimeState.TargetFps,
                CpuMainMs = BetterFpsRuntimeState.LatestCpuMainMs,
                SelectedSpeed = origSpeed,
                MaxInterval = BetterFpsRuntimeState.SimPacerMaxInterval
            };
            SimPacerDecision decision = SimPacer.Step(in input);
            BetterFpsRuntimeState.SimPacerCurrentInterval = decision.CurrentInterval;

            if (!decision.SkipThisFrame && !decision.CapToSingleTick)
                return;

            ref float timerRef = ref SimTimerRef(__instance);
            float origTimer = timerRef;
            float origLast = SimLastSpeedRef != null ? SimLastSpeedRef(__instance) : origSpeed;
            float origSmooth = SimSmoothSpeedRef != null ? SimSmoothSpeedRef(__instance) : origSpeed;

            __state.Modified = true;
            __state.Skipped = decision.SkipThisFrame;
            __state.OrigSelectedSpeed = origSpeed;
            __state.OrigLastSpeed = origLast;
            __state.OrigTimer = origTimer;
            __state.OrigSmoothSpeed = origSmooth;

            if (decision.SkipThisFrame)
            {
                // Transiently zero timer & keep speed > 1E-5 so num==0 (skips GameSimulation ticks)
                // without freezing RenderingSystem interpolation once restored in Postfix.
                timerRef = 0f;
                selectedSpeedRef = 0.00002f;
                BetterFpsRuntimeState.SimTicksSkippedCount++;
            }
            else if (decision.CapToSingleTick)
            {
                timerRef = Math.Min(origTimer, 1f / 60f);
                if (origSpeed > 1.0f)
                {
                    selectedSpeedRef = 1.0f;
                }
            }
        }

        private static void PostfixSimulationOnUpdate(SimulationSystem __instance, ref SimPaceState __state)
        {
            if (!__state.Modified || __instance == null)
                return;

            SimSelectedSpeedRef(__instance) = __state.OrigSelectedSpeed;
            if (SimLastSpeedRef != null)
                SimLastSpeedRef(__instance) = __state.OrigLastSpeed;

            if (SimSmoothSpeedRef != null)
                SimSmoothSpeedRef(__instance) = __state.OrigSmoothSpeed;

            if (__state.Skipped)
            {
                // Preserve accumulated timer gently (capped at 1/60s so next active tick won't burst)
                float nextTimer = __state.OrigTimer + (UnityEngine.Time.deltaTime * __state.OrigSelectedSpeed);
                if (nextTimer > 1f / 60f) nextTimer = 1f / 60f;
                SimTimerRef(__instance) = nextTimer;
            }
        }
    }
}
