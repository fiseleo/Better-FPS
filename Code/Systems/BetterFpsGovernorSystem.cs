using System;
using System.IO;
using BetterFPS.Domain;
using BetterFPS.Infrastructure;
using BetterFPS.Patches;
using Game;
using Game.Rendering;
using Game.SceneFlow;
using Game.Settings;
using Game.Simulation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.Scripting;

namespace BetterFPS.Systems
{
    public sealed partial class BetterFpsGovernorSystem : GameSystemBase
    {
        private BetterFpsSettings _settings;
        private SimulationSystem _simulationSystem;
        private BatchMeshSystem _batchMeshSystem;
        private CameraUpdateSystem _cameraUpdateSystem;

        private readonly FrameTiming[] _frameTimings = new FrameTiming[1];
        private readonly FrameStatsRingBuffer _frameStats = new FrameStatsRingBuffer();
        private readonly AdaptiveFpsGovernorCore _governor = new AdaptiveFpsGovernorCore();
        private readonly MemoryGuardCore _memoryGuard = new MemoryGuardCore();

        private bool _hasSavedSimPref;
        private SimulationSystem.PerformancePreference _origSimPref;
        private bool _simPrefOverridden;

        private bool _hasSavedMeshBudget;
        private ulong _origMeshBudgetBytes;
        private bool _origStrictMeshBudget;
        private ulong _appliedMeshBudgetBytes;
        private bool _appliedStrictMeshBudget;

        private bool _hasSavedGcSlice;
        private ulong _origGcSliceNs;
        private ulong _appliedGcSliceNs;

        private bool _hasSavedJobWorkers;
        private int _defaultJobWorkers;
        private int _maxJobWorkers;
        private int _appliedJobWorkers;
        private bool _jobWorkersModified;

        private double _nextMemoryCheckSec;
        private bool _wasInActiveGameplay;

        public void Initialize(BetterFpsSettings settings)
        {
            _settings = settings;
            BetterFpsRuntimeState.VramTotalMb = SystemInfo.graphicsMemorySize > 0 ? SystemInfo.graphicsMemorySize : 12288;
            BetterFpsRuntimeState.RamTotalMb = SystemInfo.systemMemorySize > 0 ? SystemInfo.systemMemorySize : 24576;
        }

        public void ResetStats()
        {
            _frameStats.Reset();
            _governor.Reset();
            _memoryGuard.Reset();
            SystemProfilerService.Reset();
            BetterFpsRuntimeState.WaterGpuSkippedCount = 0;
            BetterFpsRuntimeState.SimTicksSkippedCount = 0;
            BetterFpsRuntimeState.LateGameSimSkippedCount = 0;
            BetterFpsRuntimeState.AuxRenderSkippedCount = 0;
            BetterFpsRuntimeState.VanillaUiSkippedCount = 0;
            System.Threading.Interlocked.Exchange(ref BetterFpsRuntimeState.Avx2KernelCallsCount, 0);
            System.Threading.Interlocked.Exchange(ref BetterFpsRuntimeState.Avx2CellsProcessedCount, 0);
            System.Threading.Interlocked.Exchange(ref BetterFpsRuntimeState.Avx2TotalKernelTicks, 0);
            System.Threading.Interlocked.Exchange(ref BetterFpsRuntimeState.Avx2FrameStatsCallsCount, 0);
            System.Threading.Interlocked.Exchange(ref BetterFpsRuntimeState.Avx2FrameStatsTotalTicks, 0);
            BetterFpsRuntimeState.LastActionMessage = "Stats reset";
        }

        public string ExportCurrentReport()
        {
            try
            {
                string logsDir = Path.Combine(Application.persistentDataPath, "Logs");
                FrameStatsSummary frameSummary = _frameStats.GetSummary();
                BottleneckKind effectiveBottleneck = BetterFpsRuntimeState.CurrentBottleneck;
                if (effectiveBottleneck == BottleneckKind.None && frameSummary.SampleCount > 0)
                {
                    effectiveBottleneck = AdaptiveFpsGovernorCore.ClassifyBottleneck(
                        frameSummary.AvgCpuMainMs,
                        frameSummary.AvgCpuGameMs,
                        frameSummary.AvgCpuRenderMs,
                        frameSummary.AvgGpuMs);
                }

                var govOut = new GovernorOutput
                {
                    Bottleneck = effectiveBottleneck,
                    LodScale = BetterFpsRuntimeState.GovernorLodScale,
                    ShadowDistanceScale = BetterFpsRuntimeState.GovernorShadowDistanceScale,
                    ShadowBiasDelta = BetterFpsRuntimeState.GovernorShadowBiasDelta,
                    PostFxScale = BetterFpsRuntimeState.GovernorPostFxScale
                };
                ProfilerSnapshot snapshot = SystemProfilerService.Aggregator.BuildSnapshot(25, 25, 15);

                long avxCalls = System.Threading.Interlocked.Read(ref BetterFpsRuntimeState.Avx2KernelCallsCount);
                long avxCells = System.Threading.Interlocked.Read(ref BetterFpsRuntimeState.Avx2CellsProcessedCount);
                long avxTicks = System.Threading.Interlocked.Read(ref BetterFpsRuntimeState.Avx2TotalKernelTicks);
                double avxAvgUs = avxCalls > 0 ? NativeAvx2Bridge.TicksToMicroseconds(avxTicks) / avxCalls : 0.0;
                long avxStatCalls = System.Threading.Interlocked.Read(ref BetterFpsRuntimeState.Avx2FrameStatsCallsCount);
                long avxStatTicks = System.Threading.Interlocked.Read(ref BetterFpsRuntimeState.Avx2FrameStatsTotalTicks);
                double avxStatAvgUs = avxStatCalls > 0 ? NativeAvx2Bridge.TicksToMicroseconds(avxStatTicks) / avxStatCalls : 0.0;

                string path = ReportExporter.ExportReport(
                    logsDir,
                    frameSummary,
                    govOut,
                    snapshot,
                    BetterFpsRuntimeState.MeshUsedMb,
                    BetterFpsRuntimeState.MeshBudgetMb,
                    BetterFpsRuntimeState.RamUsedMb,
                    BetterFpsRuntimeState.RamTotalMb,
                    BetterFpsRuntimeState.ProcessRamMb,
                    BetterFpsRuntimeState.UnityAllocMb,
                    BetterFpsRuntimeState.EffectiveMotionVectorsEnabled,
                    (int)BetterFpsRuntimeState.EffectiveShadowResolution,
                    BetterFpsRuntimeState.EffectiveShadowCascades,
                    BetterFpsRuntimeState.EffectiveShadowDistanceScale,
                    BetterFpsRuntimeState.EffectiveShadowBias,
                    BetterFpsRuntimeState.EffectiveWaterGpuSimInterval,
                    BetterFpsRuntimeState.ActivePresetLabel,
                    BetterFpsRuntimeState.ActiveShaderTierLabel,
                    BetterFpsRuntimeState.CpuIsaText,
                    BetterFpsRuntimeState.Avx2Available && BetterFpsRuntimeState.EnableAvx2SimKernels,
                    BetterFpsRuntimeState.Avx2StatusText,
                    BetterFpsRuntimeState.Avx2PatchedSystemsCount,
                    BetterFpsRuntimeState.Avx2TotalSystemsCount,
                    avxCalls,
                    avxCells,
                    avxAvgUs,
                    avxStatCalls,
                    avxStatAvgUs,
                    BetterFpsRuntimeState.VanillaUiSkippedCount,
                    BetterFpsRuntimeState.ActiveJobWorkerCount,
                    BetterFpsRuntimeState.DefaultJobWorkerCount,
                    BetterFpsRuntimeState.JobWorkerReserveThreads);

                BetterFpsRuntimeState.LastExportedReportPath = path;
                BetterFpsRuntimeState.LastActionMessage = "Exported: " + Path.GetFileName(path);
                return path;
            }
            catch (Exception ex)
            {
                ModDiagnostics.Error("Failed exporting BetterFPS report", ex);
                BetterFpsRuntimeState.LastActionMessage = "Export failed: " + ex.Message;
                return null;
            }
        }

        public void ApplyRecommendedDlssAndDisableVsync()
        {
            UpscalerQualityChoice q = _settings != null ? _settings.PreferredUpscalerQuality : UpscalerQualityChoice.Performance;
            ApplyRecommendedUpscaler(q);
        }

        public void ApplyHighQuality100Fps()
        {
            if (_settings != null)
            {
                _settings.EnableMod = true;
                _settings.ApplyPreset(PerformancePreset.HighQuality100Fps);
                _settings.ApplyAndSave();
                BetterFpsRuntimeState.ModEnabled = true;
            }
            ApplyRecommendedUpscaler(UpscalerQualityChoice.Balanced);
            World.GetExistingSystemManaged<BetterFpsRenderControllerSystem>()?.MarkDirty();
            BetterFpsRuntimeState.LastActionMessage = "HQ 100 FPS (DLSS Balanced) active";
        }

        public void Apply100FpsTurbo()
        {
            if (_settings != null)
            {
                _settings.EnableMod = true;
                _settings.ApplyPreset(PerformancePreset.Target100Fps);
                _settings.ApplyAndSave();
                BetterFpsRuntimeState.ModEnabled = true;
            }
            ApplyRecommendedUpscaler(UpscalerQualityChoice.Performance);
            World.GetExistingSystemManaged<BetterFpsRenderControllerSystem>()?.MarkDirty();
            BetterFpsRuntimeState.LastActionMessage = "100+ FPS Turbo active";
        }

        public void ApplyRecommendedUpscaler(UpscalerQualityChoice qualityChoice)
        {
            try
            {
                var graphics = SharedSettings.instance?.graphics;
                if (graphics == null)
                {
                    BetterFpsRuntimeState.LastActionMessage = "Graphics settings unavailable";
                    return;
                }

                Game.Settings.GraphicsSettings.Upscaler best = UpscalerManager.GetDefaultUpscaler();
                Game.Settings.GraphicsSettings.UpscalerQuality q = MapUpscalerQuality(qualityChoice);
                graphics.upscaler = best;
                graphics.upscalerQuality = q;
                graphics.vSync = false;
                QualitySettings.vSyncCount = 0;

                Camera cam = _cameraUpdateSystem?.activeCamera ?? Camera.main;
                if (cam != null)
                {
                    UpscalerManager.Apply(cam, best, q);
                }

                graphics.ApplyAndSave();
                if (_settings != null)
                {
                    _settings.DisableVSync = true;
                }

                BetterFpsRuntimeState.LastActionMessage = "Applied " + best + " (" + q + ") + VSync Off";
                ModDiagnostics.Info("Applied recommended upscaler: " + best + " " + q + ", VSync Off");
            }
            catch (Exception ex)
            {
                ModDiagnostics.Error("Failed applying recommended upscaler", ex);
                BetterFpsRuntimeState.LastActionMessage = "Upscaler apply failed";
            }
        }

        private static Game.Settings.GraphicsSettings.UpscalerQuality MapUpscalerQuality(UpscalerQualityChoice choice)
        {
            switch (choice)
            {
                case UpscalerQualityChoice.Quality: return Game.Settings.GraphicsSettings.UpscalerQuality.Quality;
                case UpscalerQualityChoice.Balanced: return Game.Settings.GraphicsSettings.UpscalerQuality.Balanced;
                case UpscalerQualityChoice.Performance: return Game.Settings.GraphicsSettings.UpscalerQuality.Performance;
                case UpscalerQualityChoice.UltraPerformance: return Game.Settings.GraphicsSettings.UpscalerQuality.UltraPerformance;
                default: return Game.Settings.GraphicsSettings.UpscalerQuality.Performance;
            }
        }

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();
            _simulationSystem = World.GetOrCreateSystemManaged<SimulationSystem>();
            _batchMeshSystem = World.GetOrCreateSystemManaged<BatchMeshSystem>();
            _cameraUpdateSystem = World.GetOrCreateSystemManaged<CameraUpdateSystem>();
        }

        [Preserve]
        protected override void OnDestroy()
        {
            RestoreSimulationAndMemoryState();
            base.OnDestroy();
        }

        [Preserve]
        protected override void OnUpdate()
        {
            if (_settings == null)
                return;

            // Only run heavy governor/guards during active gameplay (still sample frame stats in menus)
            bool inGame = GameManager.instance != null && GameManager.instance.gameMode == GameMode.Game;
            bool isLoading = GameManager.instance != null && GameManager.instance.isGameLoading;
            bool activeGameplay = inGame && !isLoading;
            if (activeGameplay && !_wasInActiveGameplay)
            {
                ResetStats();
                ModDiagnostics.Info("Auto-reset profiler stats after save load.");
            }
            _wasInActiveGameplay = activeGameplay;

            SampleFrameTiming(out float cpuMainMs, out float cpuGameMs, out float cpuRenderMs, out float gpuMs, out float deltaMs);

            _frameStats.Push(cpuMainMs, cpuGameMs, cpuRenderMs, gpuMs, deltaMs);
            BetterFpsRuntimeState.LatestCpuMainMs = cpuMainMs;
            FrameStatsSummary summary = _frameStats.GetSummary();
            BetterFpsRuntimeState.LatestFrameSummary = summary;

            if (!_settings.EnableMod)
            {
                RestoreSimulationAndMemoryState();
                return;
            }

            // Governor step
            bool govActive = activeGameplay && _settings.EnableAdaptiveGovernor;
            var input = new GovernorInput
            {
                Enabled = govActive,
                TargetFps = _settings.TargetFps,
                CpuMainMs = cpuMainMs,
                CpuGameMs = cpuGameMs,
                CpuRenderMs = cpuRenderMs,
                GpuMs = gpuMs,
                MinLodScale = _settings.GovernorMinLod,
                MinShadowDistanceScale = _settings.GovernorMinShadowDistanceScale
            };

            GovernorOutput output = _governor.Step(in input);
            BottleneckKind resolvedBottleneck = output.Bottleneck;
            if (resolvedBottleneck == BottleneckKind.None && summary.SampleCount > 0)
            {
                resolvedBottleneck = AdaptiveFpsGovernorCore.ClassifyBottleneck(
                    summary.AvgCpuMainMs,
                    summary.AvgCpuGameMs,
                    summary.AvgCpuRenderMs,
                    summary.AvgGpuMs);
            }
            BetterFpsRuntimeState.CurrentBottleneck = resolvedBottleneck;
            BetterFpsRuntimeState.GovernorLodScale = output.LodScale;
            BetterFpsRuntimeState.GovernorShadowDistanceScale = output.ShadowDistanceScale;
            BetterFpsRuntimeState.GovernorShadowCullingBoost = output.ShadowCullingBoost;
            BetterFpsRuntimeState.GovernorShadowBiasDelta = output.ShadowBiasDelta;
            BetterFpsRuntimeState.GovernorPostFxScale = output.PostFxScale;
            BetterFpsRuntimeState.GovernorLightCountScale = output.LightCountScale;
            BetterFpsRuntimeState.GovernorWaterIntervalDelta = output.WaterIntervalDelta;
            BetterFpsRuntimeState.GovernorRequestFrameRateSimPref = output.RequestFrameRateSimPreference;
            BetterFpsRuntimeState.GovernorOverStreak = output.OverBudgetStreak;
            BetterFpsRuntimeState.GovernorUnderStreak = output.UnderBudgetStreak;

            // Simulation preference control
            ApplySimulationPreference(govActive && _settings.GovernorAllowSimPreferenceSwitch && output.RequestFrameRateSimPreference);

            // Memory & GC guard (2 Hz)
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            if (now >= _nextMemoryCheckSec)
            {
                _nextMemoryCheckSec = now + 0.5;
                UpdateMemoryAndGcGuard(now);
            }
        }

        private void SampleFrameTiming(
            out float cpuMainMs,
            out float cpuGameMs,
            out float cpuRenderMs,
            out float gpuMs,
            out float deltaMs)
        {
            deltaMs = Math.Max(0.1f, UnityEngine.Time.unscaledDeltaTime * 1000f);
            cpuMainMs = 0f;
            cpuRenderMs = 0f;
            gpuMs = 0f;
            bool gotTiming = false;

            try
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1u, _frameTimings) != 0)
                {
                    cpuMainMs = (float)_frameTimings[0].cpuMainThreadFrameTime;
                    cpuRenderMs = (float)_frameTimings[0].cpuRenderThreadFrameTime;
                    gpuMs = (float)_frameTimings[0].gpuFrameTime;
                    gotTiming = cpuMainMs > 0f || cpuRenderMs > 0f || gpuMs > 0f;
                }
            }
            catch
            {
            }

            if (!gotTiming)
            {
                try
                {
                    object pipeline = RenderPipelineManager.currentPipeline;
                    if (pipeline != null)
                    {
                        var debugProp = pipeline.GetType().GetProperty("debugDisplaySettings",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        object debugSettings = debugProp?.GetValue(pipeline);
                        var frameTimingProp = debugSettings?.GetType().GetProperty("debugFrameTiming",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        object frameTiming = frameTimingProp?.GetValue(debugSettings);
                        var histField = frameTiming?.GetType().GetField("m_FrameHistory",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        object history = histField?.GetValue(frameTiming);
                        if (history != null)
                        {
                            var avgProp = history.GetType().GetProperty("SampleAverage",
                                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                            object sample = avgProp?.GetValue(history);
                            if (sample != null)
                            {
                                var st = sample.GetType();
                                var mainField = st.GetField("MainThreadCPUFrameTime", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                                var renderField = st.GetField("RenderThreadCPUFrameTime", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                                var gpuField = st.GetField("GPUFrameTime", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                                if (mainField != null) cpuMainMs = Convert.ToSingle(mainField.GetValue(sample));
                                if (renderField != null) cpuRenderMs = Convert.ToSingle(renderField.GetValue(sample));
                                if (gpuField != null) gpuMs = Convert.ToSingle(gpuField.GetValue(sample));
                                gotTiming = cpuMainMs > 0f || cpuRenderMs > 0f || gpuMs > 0f;
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            if (!gotTiming || float.IsNaN(cpuMainMs) || float.IsInfinity(cpuMainMs) || cpuMainMs < 0.1f)
            {
                cpuMainMs = deltaMs;
                cpuRenderMs = 0f;
            }
            if (float.IsNaN(cpuRenderMs) || float.IsInfinity(cpuRenderMs) || cpuRenderMs < 0f)
                cpuRenderMs = 0f;
            if (float.IsNaN(gpuMs) || float.IsInfinity(gpuMs) || gpuMs < 0f)
                gpuMs = 0f;
            if (cpuRenderMs > cpuMainMs)
                cpuRenderMs = cpuMainMs;

            cpuGameMs = cpuMainMs - cpuRenderMs;
            if (cpuGameMs <= 0f)
            {
                cpuGameMs = cpuMainMs;
                cpuRenderMs = 0f;
            }
        }

        private void ApplySimulationPreference(bool wantFrameRate)
        {
            if (_simulationSystem == null)
                return;

            if (wantFrameRate)
            {
                if (!_hasSavedSimPref)
                {
                    _origSimPref = _simulationSystem.performancePreference;
                    _hasSavedSimPref = true;
                }
                if (_simulationSystem.performancePreference != SimulationSystem.PerformancePreference.FrameRate)
                {
                    _simulationSystem.performancePreference = SimulationSystem.PerformancePreference.FrameRate;
                }
                _simPrefOverridden = true;
            }
            else if (_simPrefOverridden && _hasSavedSimPref)
            {
                _simulationSystem.performancePreference = _origSimPref;
                _simPrefOverridden = false;
            }
        }

        private void UpdateMemoryAndGcGuard(double nowSec)
        {
            // Managed + Unity native memory approximation + real Windows OS / process RAM
            double unityAllocMb = 0.0;
            try
            {
                unityAllocMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024.0 * 1024.0);
            }
            catch
            {
            }
            double managedMb = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
            double unityHeapMb = Math.Max(unityAllocMb, managedMb);
            BetterFpsRuntimeState.UnityAllocMb = unityHeapMb;

            if (WindowsMemoryInfo.TryReadMemoryMb(
                out double procWsMb,
                out double _,
                out double sysUsedMb,
                out double sysTotalMb))
            {
                if (procWsMb > 0.0) BetterFpsRuntimeState.ProcessRamMb = procWsMb;
                if (sysUsedMb > 0.0) BetterFpsRuntimeState.RamUsedMb = sysUsedMb;
                if (sysTotalMb > 0.0) BetterFpsRuntimeState.RamTotalMb = sysTotalMb;
            }
            else
            {
                BetterFpsRuntimeState.RamUsedMb = unityHeapMb;
                BetterFpsRuntimeState.ProcessRamMb = unityHeapMb;
            }

            // BatchMeshSystem VRAM mesh guard
            if (_batchMeshSystem != null)
            {
                if (!_hasSavedMeshBudget)
                {
                    _origMeshBudgetBytes = _batchMeshSystem.memoryBudget;
                    _origStrictMeshBudget = _batchMeshSystem.strictMemoryBudget;
                    _hasSavedMeshBudget = true;
                }

                double meshUsedMb = _batchMeshSystem.totalSizeInMemory / (1024.0 * 1024.0);
                double budgetMb = _settings.MeshMemoryBudgetMb;
                BetterFpsRuntimeState.MeshUsedMb = meshUsedMb;
                BetterFpsRuntimeState.MeshBudgetMb = budgetMb;

                if (_settings.EnableVramMeshGuard)
                {
                    ulong budgetBytes = (ulong)MathUtil.Clamp(_settings.MeshMemoryBudgetMb, 256, 4096) * 1048576uL;
                    if (budgetBytes != _appliedMeshBudgetBytes)
                    {
                        _batchMeshSystem.memoryBudget = budgetBytes;
                        _appliedMeshBudgetBytes = budgetBytes;
                    }
                    if (_settings.StrictMeshMemoryBudget != _appliedStrictMeshBudget)
                    {
                        _batchMeshSystem.strictMemoryBudget = _settings.StrictMeshMemoryBudget;
                        _appliedStrictMeshBudget = _settings.StrictMeshMemoryBudget;
                    }

                    MemoryGuardDecision decision = _memoryGuard.EvaluatePressure(
                        meshUsedMb, budgetMb,
                        BetterFpsRuntimeState.RamUsedMb, BetterFpsRuntimeState.RamTotalMb,
                        nowSec);

                    _batchMeshSystem.forceMeshUnloading = decision.ShouldPulseMeshUnload;
                    BetterFpsRuntimeState.MemoryHighRamPressure = decision.HighRamPressure;
                    BetterFpsRuntimeState.MemoryHighMeshPressure = decision.HighMeshPressure;
                    BetterFpsRuntimeState.MemoryUnloadPulsing = decision.ShouldPulseMeshUnload;
                    BetterFpsRuntimeState.MemoryUnloadPulseCount = decision.PulseCount;
                }
                else
                {
                    _batchMeshSystem.forceMeshUnloading = false;
                    BetterFpsRuntimeState.MemoryUnloadPulsing = false;
                }
            }

            // Unity incremental GC time slice tuning
            if (_settings.EnableIncrementalGcTuning)
            {
                try
                {
                    if (!_hasSavedGcSlice)
                    {
                        _origGcSliceNs = UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds;
                        _hasSavedGcSlice = true;
                    }
                    ulong targetNs = (ulong)Math.Round(MathUtil.Clamp(_settings.IncrementalGcTimeSliceMs, 0.5f, 4.0f) * 1_000_000.0);
                    if (targetNs != _appliedGcSliceNs)
                    {
                        UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds = targetNs;
                        _appliedGcSliceNs = targetNs;
                    }
                    BetterFpsRuntimeState.IncrementalGcSliceMs = _settings.IncrementalGcTimeSliceMs;
                }
                catch
                {
                }
            }
            else if (_hasSavedGcSlice)
            {
                try
                {
                    UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds = _origGcSliceNs;
                    _appliedGcSliceNs = _origGcSliceNs;
                }
                catch
                {
                }
            }

            // Unity JobWorker thread reservation tuning (reduces SMT/L2 contention with Main + Render threads)
            try
            {
                if (!_hasSavedJobWorkers)
                {
                    _defaultJobWorkers = Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount;
                    _maxJobWorkers = Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerMaximumCount;
                    _appliedJobWorkers = _defaultJobWorkers;
                    _hasSavedJobWorkers = true;
                    BetterFpsRuntimeState.DefaultJobWorkerCount = _defaultJobWorkers;
                    BetterFpsRuntimeState.MaxJobWorkerCount = _maxJobWorkers;
                }

                int reserve = MathUtil.Clamp(_settings.JobWorkerReserveThreads, 0, 4);
                int targetWorkers = JobWorkerPolicy.ComputeTargetWorkerCount(_defaultJobWorkers, _maxJobWorkers, reserve);
                if (targetWorkers != _appliedJobWorkers)
                {
                    if (reserve <= 0 || targetWorkers >= _defaultJobWorkers)
                    {
                        Unity.Jobs.LowLevel.Unsafe.JobsUtility.ResetJobWorkerCount();
                        _jobWorkersModified = false;
                        _appliedJobWorkers = Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount;
                    }
                    else
                    {
                        Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount = targetWorkers;
                        _jobWorkersModified = true;
                        _appliedJobWorkers = targetWorkers;
                    }
                }
                BetterFpsRuntimeState.ActiveJobWorkerCount = Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount;
            }
            catch
            {
            }
        }

        private void RestoreSimulationAndMemoryState()
        {
            if (_jobWorkersModified)
            {
                try
                {
                    Unity.Jobs.LowLevel.Unsafe.JobsUtility.ResetJobWorkerCount();
                    _jobWorkersModified = false;
                    _appliedJobWorkers = _defaultJobWorkers;
                    BetterFpsRuntimeState.ActiveJobWorkerCount = Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount;
                }
                catch
                {
                }
            }

            if (_simPrefOverridden && _hasSavedSimPref && _simulationSystem != null)
            {
                _simulationSystem.performancePreference = _origSimPref;
                _simPrefOverridden = false;
            }

            if (_hasSavedMeshBudget && _batchMeshSystem != null)
            {
                _batchMeshSystem.memoryBudget = _origMeshBudgetBytes;
                _batchMeshSystem.strictMemoryBudget = _origStrictMeshBudget;
                _batchMeshSystem.forceMeshUnloading = false;
                _appliedMeshBudgetBytes = _origMeshBudgetBytes;
                _appliedStrictMeshBudget = _origStrictMeshBudget;
            }

            if (_hasSavedGcSlice)
            {
                try
                {
                    UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds = _origGcSliceNs;
                    _appliedGcSliceNs = _origGcSliceNs;
                }
                catch
                {
                }
            }
        }
    }
}
