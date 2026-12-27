using System;
using System.Collections.Generic;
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
        private readonly GcCollectionTracker _gcTracker = new GcCollectionTracker();
        private readonly ManagedAllocationTracker _allocTracker = new ManagedAllocationTracker();
        private readonly DualSpikeTrackerCore _spikeTracker = new DualSpikeTrackerCore();
        private readonly AdaptiveIncrementalGcCore _adaptiveGc = new AdaptiveIncrementalGcCore();

        private long _frameNumber;
        private double _gameplayStartSec;
        private double _nextMemoryCheckSec;
        private bool _wasInActiveGameplay;

        // Saved original Unity VT / AsyncUpload / Mipmap settings for clean restore
        private bool _hasSavedRamSettings;
        private int _origVtProcCpuCacheMb;
        private int _appliedVtProcCpuCacheMb;
        private int _origUploadTimeSlice;
        private bool _origUploadPersistent;
        private int _origUploadBufferSize;
        private int _appliedUploadTimeSlice;
        private bool _appliedUploadPersistent;
        private int _appliedUploadBufferSize;
        private bool _origDiscardUnusedMips;
        private bool _appliedDiscardUnusedMips;

        // UI image cache cleanup cooldown & delayed reclaimed-RAM measurement
        private double _lastUiCacheClearSec = -1000.0;
        private bool _pendingUiReclaimMeasure;
        private double _uiReclaimMeasureAtSec;
        private double _uiReclaimBeforeProcMb;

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
            _gcTracker.Reset();
            _allocTracker.Reset();
            _spikeTracker.Reset();
            _adaptiveGc.Reset();
            _frameNumber = 0;
            SystemProfilerService.Reset();
            BetterFpsRuntimeState.WaterGpuSkippedCount = 0;
            BetterFpsRuntimeState.SimTicksSkippedCount = 0;
            BetterFpsRuntimeState.LateGameSimSkippedCount = 0;
            BetterFpsRuntimeState.AuxRenderSkippedCount = 0;
            BetterFpsRuntimeState.VanillaUiSkippedCount = 0;
            BetterFpsRuntimeState.DualTotalSpikes = 0;
            BetterFpsRuntimeState.DualAbsSpikes = 0;
            BetterFpsRuntimeState.DualRelSpikes = 0;
            BetterFpsRuntimeState.DualGcCorrelatedSpikes = 0;
            BetterFpsRuntimeState.AdaptiveGcCalls = 0;
            BetterFpsRuntimeState.AdaptiveGcTotalBudgetMs = 0.0;
            BetterFpsRuntimeState.AdaptiveGcActualExecMs = 0.0;
            BetterFpsRuntimeState.AdaptiveGcAutoDisabled = false;
            BetterFpsRuntimeState.ManagedTotalAllocMb = 0.0;
            BetterFpsRuntimeState.GcEventTotalCount = 0;
            BetterFpsRuntimeState.GcSpikeTotalFrameMs = 0.0;
            BetterFpsRuntimeState.GcSpikeMaxFrameMs = 0.0;
            BetterFpsRuntimeState.LastSpikeSummary = string.Empty;
            System.Threading.Interlocked.Exchange(ref BetterFpsRuntimeState.Avx2KernelCallsCount, 0);
            System.Threading.Interlocked.Exchange(ref BetterFpsRuntimeState.Avx2CellsProcessedCount, 0);
            System.Threading.Interlocked.Exchange(ref BetterFpsRuntimeState.Avx2TotalKernelTicks, 0);
            System.Threading.Interlocked.Exchange(ref BetterFpsRuntimeState.Avx2FrameStatsCallsCount, 0);
            System.Threading.Interlocked.Exchange(ref BetterFpsRuntimeState.Avx2FrameStatsTotalTicks, 0);
            BetterFpsRuntimeState.LastActionMessage = "Stats reset";
        }

        public List<FrameSpikeRecord> GetTopSpikes(int maxCount)
        {
            return _spikeTracker.BuildTopSpikes(maxCount);
        }

        public string ExportCurrentReport()
        {
            try
            {
                string logsDir = Path.Combine(Application.persistentDataPath, "Logs");
                FrameStatsSummary frameSummary = _frameStats.GetSummary(UnityEngine.Time.realtimeSinceStartupAsDouble, true);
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
                    BetterFpsRuntimeState.JobWorkerReserveThreads,
                    _spikeTracker.BuildTopSpikes(15),
                    _spikeTracker.TotalSpikes,
                    _spikeTracker.AbsoluteSpikes,
                    _spikeTracker.RelativeSpikes,
                    _spikeTracker.GcCorrelatedSpikes,
                    _gcTracker.IsNonGenerational,
                    BetterFpsRuntimeState.ActiveProfilerMode.ToString(),
                    BetterFpsRuntimeState.ActiveMemoryMode.ToString(),
                    _adaptiveGc.CallsExecuted,
                    _adaptiveGc.TotalBudgetMs,
                    _adaptiveGc.AutoDisabled,
                    BetterFpsRuntimeState.VtCpuCacheOrigMb,
                    BetterFpsRuntimeState.VtCpuCacheAppliedMb,
                    BetterFpsRuntimeState.AsyncUploadTimeSliceOrig,
                    BetterFpsRuntimeState.AsyncUploadTimeSliceApplied,
                    BetterFpsRuntimeState.AsyncUploadPersistentApplied,
                    BetterFpsRuntimeState.DiscardUnusedMipsApplied,
                    BetterFpsRuntimeState.UiCacheCleanCount,
                    BetterFpsRuntimeState.UiCacheReclaimedMb,
                    BetterFpsRuntimeState.ActualGcSliceMs,
                    BetterFpsRuntimeState.OrigGcSliceMs,
                    BetterFpsRuntimeState.IncrementalGcTuningEnabled,
                    BetterFpsRuntimeState.GcEventTotalCount,
                    BetterFpsRuntimeState.GcSpikeTotalFrameMs,
                    BetterFpsRuntimeState.GcSpikeMaxFrameMs,
                    BetterFpsRuntimeState.ManagedHeapMb,
                    BetterFpsRuntimeState.ManagedPeakHeapMb,
                    BetterFpsRuntimeState.ManagedAllocRateMbPerSec,
                    BetterFpsRuntimeState.AdaptiveGcActualExecMs);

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
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            if (activeGameplay && !_wasInActiveGameplay)
            {
                ResetStats();
                _gameplayStartSec = now;
                ModDiagnostics.Info("Auto-reset profiler stats after save load.");
            }
            _wasInActiveGameplay = activeGameplay;

            _frameNumber++;
            GcCollectionDelta gcDelta = _gcTracker.Sample();
            BetterFpsRuntimeState.GcNonGenerational = gcDelta.IsNonGenerational;
            SystemProfilerService.ConsumeFrameWorst(
                out string worstPhase, out double worstPhaseMs,
                out string worstSys, out string worstSysAsm, out bool worstSysIsMod, out double worstSysMs);

            SampleFrameTiming(out float cpuMainMs, out float cpuGameMs, out float cpuRenderMs, out float gpuMs, out float deltaMs);

            _frameStats.Push(cpuMainMs, cpuGameMs, cpuRenderMs, gpuMs, deltaMs);
            BetterFpsRuntimeState.LatestCpuMainMs = cpuMainMs;
            FrameStatsSummary summary = _frameStats.GetSummary(now, false);
            BetterFpsRuntimeState.LatestFrameSummary = summary;
            BetterFpsRuntimeState.RollingMedianFrameMs = summary.MedianFrameMs;
            BetterFpsRuntimeState.RollingP99FrameMs = summary.P99FrameMs;

            if (activeGameplay && (now - _gameplayStartSec) >= 3.0)
            {
                if (gcDelta.AnyOccurred)
                {
                    _allocTracker.RecordGcFrame(gcDelta.EffectiveEvents, deltaMs);
                    BetterFpsRuntimeState.GcEventTotalCount = _allocTracker.GcEventCount;
                    BetterFpsRuntimeState.GcSpikeTotalFrameMs = _allocTracker.GcFrameTotalMs;
                    BetterFpsRuntimeState.GcSpikeMaxFrameMs = _allocTracker.GcFrameMaxMs;
                }

                // Use 0-lag Time.unscaledDeltaTime * 1000 so GC deltas & worst Phase/System align on the exact same frame.
                float effFrameMs = deltaMs;
                if (_spikeTracker.Observe(
                    _frameNumber, now - _gameplayStartSec, effFrameMs,
                    cpuMainMs, cpuGameMs, cpuRenderMs, gpuMs,
                    summary.MedianFrameMs, in gcDelta,
                    worstPhase, worstPhaseMs, worstSys, worstSysAsm, worstSysIsMod, worstSysMs))
                {
                    BetterFpsRuntimeState.DualTotalSpikes = _spikeTracker.TotalSpikes;
                    BetterFpsRuntimeState.DualAbsSpikes = _spikeTracker.AbsoluteSpikes;
                    BetterFpsRuntimeState.DualRelSpikes = _spikeTracker.RelativeSpikes;
                    BetterFpsRuntimeState.DualGcCorrelatedSpikes = _spikeTracker.GcCorrelatedSpikes;
                    string gcTag = gcDelta.AnyOccurred ? " GC" : string.Empty;
                    string who = !string.IsNullOrEmpty(worstSys) ? worstSys : worstPhase;
                    BetterFpsRuntimeState.LastSpikeSummary = string.Format(
                        System.Globalization.CultureInfo.InvariantCulture,
                        "{0:F1}ms ({1}{2})", effFrameMs, string.IsNullOrEmpty(who) ? "?" : who, gcTag);
                }
            }

            if (!_settings.EnableMod)
            {
                RestoreSimulationAndMemoryState();
                return;
            }

            // Periodically rebalance staggered offsets in Full mode based on measured EMA costs
            SystemProfilerService.MaybeRebalanceWeightedOffsets(now);

            // Conservative adaptive incremental GC on spare-headroom frames (auto-disables if P99 regresses)
            if (activeGameplay && _settings.EnableAdaptiveIncrementalGc)
            {
                bool isPaused = _simulationSystem != null && _simulationSystem.selectedSpeed <= 0.0001f;
                float targetMs = 1000f / MathUtil.Clamp(_settings.TargetFps, 30f, 240f);
                bool highRam = BetterFpsRuntimeState.RamTotalMb > 0.0 &&
                    (BetterFpsRuntimeState.RamUsedMb / BetterFpsRuntimeState.RamTotalMb) >= 0.85;
                float budgetMs = _adaptiveGc.EvaluateBudgetMs(targetMs, Math.Max(cpuMainMs, gpuMs), isPaused, highRam);
                if (budgetMs > 0f)
                {
                    try
                    {
                        if (GarbageCollector.isIncremental)
                        {
                            ulong budgetNs = (ulong)Math.Round(budgetMs * 1_000_000.0);
                            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                            GarbageCollector.CollectIncremental(budgetNs);
                            long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
                            double execMs = (t1 - t0) * (1000.0 / System.Diagnostics.Stopwatch.Frequency);
                            BetterFpsRuntimeState.AdaptiveGcActualExecMs += Math.Max(0.0, execMs);
                            _adaptiveGc.RecordExecution(budgetMs);
                        }
                    }
                    catch
                    {
                    }
                }

                bool tripped = _adaptiveGc.EvaluateP99Watchdog(summary.P99FrameMs, now);
                if (tripped)
                {
                    ModDiagnostics.Warn("Adaptive incremental GC auto-disabled after P99 regression detected.");
                }
                BetterFpsRuntimeState.AdaptiveGcCalls = _adaptiveGc.CallsExecuted;
                BetterFpsRuntimeState.AdaptiveGcTotalBudgetMs = _adaptiveGc.TotalBudgetMs;
                BetterFpsRuntimeState.AdaptiveGcAutoDisabled = _adaptiveGc.AutoDisabled;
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
            if (now >= _nextMemoryCheckSec)
            {
                _nextMemoryCheckSec = now + 0.5;
                UpdateMemoryAndGcGuard(now, activeGameplay);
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

        private void UpdateMemoryAndGcGuard(double nowSec, bool activeGameplay)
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
            long managedBytes = GC.GetTotalMemory(false);
            double managedMb = managedBytes / (1024.0 * 1024.0);
            _allocTracker.SampleHeap(managedBytes, nowSec);
            BetterFpsRuntimeState.ManagedHeapMb = _allocTracker.CurrentHeapMb;
            BetterFpsRuntimeState.ManagedPeakHeapMb = _allocTracker.PeakHeapMb;
            BetterFpsRuntimeState.ManagedAllocRateMbPerSec = _allocTracker.AllocRateMbPerSec;
            BetterFpsRuntimeState.ManagedTotalAllocMb = _allocTracker.TotalPositiveAllocMb;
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

            // Unity incremental GC time slice tuning (always capture/report actual engine slice)
            try
            {
                if (!_hasSavedGcSlice)
                {
                    _origGcSliceNs = UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds;
                    _appliedGcSliceNs = _origGcSliceNs;
                    _hasSavedGcSlice = true;
                }

                if (_settings.EnableIncrementalGcTuning)
                {
                    ulong targetNs = (ulong)Math.Round(MathUtil.Clamp(_settings.IncrementalGcTimeSliceMs, 0.5f, 4.0f) * 1_000_000.0);
                    if (targetNs != _appliedGcSliceNs)
                    {
                        UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds = targetNs;
                        _appliedGcSliceNs = targetNs;
                    }
                }
                else if (_appliedGcSliceNs != _origGcSliceNs)
                {
                    UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds = _origGcSliceNs;
                    _appliedGcSliceNs = _origGcSliceNs;
                }

                ulong actualNs = UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds;
                BetterFpsRuntimeState.OrigGcSliceMs = (float)(_origGcSliceNs / 1_000_000.0);
                BetterFpsRuntimeState.ActualGcSliceMs = (float)(actualNs / 1_000_000.0);
                BetterFpsRuntimeState.IncrementalGcSliceMs = BetterFpsRuntimeState.ActualGcSliceMs;
                BetterFpsRuntimeState.IncrementalGcTuningEnabled = _settings.EnableIncrementalGcTuning;
            }
            catch
            {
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

            // Three-tier RAM management (Performance / Balanced / LowMemory)
            ApplyRamManagement(nowSec, activeGameplay);
        }

        private void CaptureOriginalRamSettings()
        {
            if (_hasSavedRamSettings)
                return;

            // Only query Procedural VT cache (CS2 uses VTProceduralCPU) and guard against garbage return values.
            try
            {
#pragma warning disable CS0618
                int rawProc = UnityEngine.Rendering.VirtualTexturing.Procedural.GetCPUCacheSize();
#pragma warning restore CS0618
                if (rawProc >= RamPressurePolicy.MinValidVtCpuCacheMb && rawProc <= RamPressurePolicy.MaxValidVtCpuCacheMb)
                {
                    _origVtProcCpuCacheMb = rawProc;
                }
                else
                {
                    _origVtProcCpuCacheMb = 0;
                    ModDiagnostics.Info("Skipped VT CPU cache management: out-of-range reported size (" + rawProc + " MB).");
                }
            }
            catch
            {
                _origVtProcCpuCacheMb = 0;
            }
            try
            {
                _origUploadTimeSlice = QualitySettings.asyncUploadTimeSlice;
                _origUploadPersistent = QualitySettings.asyncUploadPersistentBuffer;
                _origUploadBufferSize = QualitySettings.asyncUploadBufferSize;
                _origDiscardUnusedMips = Texture.streamingTextureDiscardUnusedMips;
            }
            catch
            {
            }

            _appliedVtProcCpuCacheMb = _origVtProcCpuCacheMb;
            _appliedUploadTimeSlice = _origUploadTimeSlice;
            _appliedUploadPersistent = _origUploadPersistent;
            _appliedUploadBufferSize = _origUploadBufferSize;
            _appliedDiscardUnusedMips = _origDiscardUnusedMips;
            _hasSavedRamSettings = true;

            BetterFpsRuntimeState.VtCpuCacheOrigMb = _origVtProcCpuCacheMb;
            BetterFpsRuntimeState.VtCpuCacheAppliedMb = _origVtProcCpuCacheMb;
            BetterFpsRuntimeState.AsyncUploadTimeSliceOrig = _origUploadTimeSlice;
            BetterFpsRuntimeState.AsyncUploadTimeSliceApplied = _origUploadTimeSlice;
            BetterFpsRuntimeState.AsyncUploadPersistentApplied = _origUploadPersistent;
            BetterFpsRuntimeState.AsyncUploadBufferSizeApplied = _origUploadBufferSize;
            BetterFpsRuntimeState.DiscardUnusedMipsApplied = _origDiscardUnusedMips;
        }

        private void ApplyRamManagement(double nowSec, bool activeGameplay)
        {
            CaptureOriginalRamSettings();

            // Finish measuring reclaimed RAM from a previous UI image cache clear
            if (_pendingUiReclaimMeasure && nowSec >= _uiReclaimMeasureAtSec)
            {
                _pendingUiReclaimMeasure = false;
                double delta = _uiReclaimBeforeProcMb - BetterFpsRuntimeState.ProcessRamMb;
                if (delta > 0.0)
                {
                    BetterFpsRuntimeState.UiCacheReclaimedMb += delta;
                }
                ModDiagnostics.Info(string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "UI unused image cache cleanup delta: {0:F1} MB (total reclaimed: {1:F1} MB)",
                    delta, BetterFpsRuntimeState.UiCacheReclaimedMb));
            }

            bool isPaused = _simulationSystem != null && _simulationSystem.selectedSpeed <= 0.0001f;
            double elapsedSinceLoadSec = activeGameplay ? Math.Max(0.0, nowSec - _gameplayStartSec) : 0.0;

            RamTuningDecision decision = RamPressurePolicy.Evaluate(
                _settings.MemoryMode,
                BetterFpsRuntimeState.RamUsedMb,
                BetterFpsRuntimeState.RamTotalMb,
                _origVtProcCpuCacheMb,
                _origUploadTimeSlice,
                _origUploadPersistent,
                _origUploadBufferSize,
                isPaused,
                elapsedSinceLoadSec,
                nowSec,
                _lastUiCacheClearSec);

            // Shrink-only VT CPU Cache (never increases above original game setting; strictly validated range)
            if (_origVtProcCpuCacheMb >= RamPressurePolicy.MinValidVtCpuCacheMb)
            {
                int targetProc = decision.TargetVtCpuCacheMb;
                if (targetProc >= RamPressurePolicy.MinValidVtCpuCacheMb &&
                    targetProc <= _origVtProcCpuCacheMb &&
                    targetProc != _appliedVtProcCpuCacheMb)
                {
                    try
                    {
#pragma warning disable CS0618
                        UnityEngine.Rendering.VirtualTexturing.Procedural.SetCPUCacheSize(targetProc);
#pragma warning restore CS0618
                        _appliedVtProcCpuCacheMb = targetProc;
                    }
                    catch
                    {
                    }
                }
            }
            BetterFpsRuntimeState.VtCpuCacheAppliedMb = _appliedVtProcCpuCacheMb;

            // Async Upload & Mipmap discard (conservative defaults in Balanced; aggressive strictly in LowMemory)
            try
            {
                if (decision.AsyncUploadTimeSlice != _appliedUploadTimeSlice && decision.AsyncUploadTimeSlice > 0)
                {
                    QualitySettings.asyncUploadTimeSlice = decision.AsyncUploadTimeSlice;
                    _appliedUploadTimeSlice = decision.AsyncUploadTimeSlice;
                }
                if (decision.AsyncUploadPersistentBuffer != _appliedUploadPersistent)
                {
                    QualitySettings.asyncUploadPersistentBuffer = decision.AsyncUploadPersistentBuffer;
                    _appliedUploadPersistent = decision.AsyncUploadPersistentBuffer;
                }
                if (decision.AsyncUploadBufferSize != _appliedUploadBufferSize && decision.AsyncUploadBufferSize > 0)
                {
                    QualitySettings.asyncUploadBufferSize = decision.AsyncUploadBufferSize;
                    _appliedUploadBufferSize = decision.AsyncUploadBufferSize;
                }
                if (decision.DiscardUnusedMips != _appliedDiscardUnusedMips)
                {
                    Texture.streamingTextureDiscardUnusedMips = decision.DiscardUnusedMips;
                    _appliedDiscardUnusedMips = decision.DiscardUnusedMips;
                }
            }
            catch
            {
            }

            BetterFpsRuntimeState.AsyncUploadTimeSliceApplied = _appliedUploadTimeSlice;
            BetterFpsRuntimeState.AsyncUploadPersistentApplied = _appliedUploadPersistent;
            BetterFpsRuntimeState.AsyncUploadBufferSizeApplied = _appliedUploadBufferSize;
            BetterFpsRuntimeState.DiscardUnusedMipsApplied = _appliedDiscardUnusedMips;

            // Safe Coherent UI unused image cache cleanup (direct Colossal.UI reference, zero View cache nuke)
            if (decision.ClearUiImageCache)
            {
                try
                {
                    Colossal.UI.UISystem defaultUi = Colossal.UI.UIManager.defaultUISystem;
                    if (defaultUi != null)
                    {
                        _uiReclaimBeforeProcMb = BetterFpsRuntimeState.ProcessRamMb;
                        defaultUi.ClearCachedUnusedImages();
                        _lastUiCacheClearSec = nowSec;
                        _pendingUiReclaimMeasure = true;
                        _uiReclaimMeasureAtSec = nowSec + 2.0;
                        BetterFpsRuntimeState.UiCacheCleanCount++;
                    }
                }
                catch
                {
                }
            }
        }

        private void RestoreSimulationAndMemoryState()
        {
            if (_hasSavedRamSettings)
            {
                try
                {
                    if (_origVtProcCpuCacheMb >= RamPressurePolicy.MinValidVtCpuCacheMb && _appliedVtProcCpuCacheMb != _origVtProcCpuCacheMb)
                    {
#pragma warning disable CS0618
                        UnityEngine.Rendering.VirtualTexturing.Procedural.SetCPUCacheSize(_origVtProcCpuCacheMb);
#pragma warning restore CS0618
                        _appliedVtProcCpuCacheMb = _origVtProcCpuCacheMb;
                    }
                    if (_origUploadTimeSlice > 0 && _appliedUploadTimeSlice != _origUploadTimeSlice)
                    {
                        QualitySettings.asyncUploadTimeSlice = _origUploadTimeSlice;
                        _appliedUploadTimeSlice = _origUploadTimeSlice;
                    }
                    if (_appliedUploadPersistent != _origUploadPersistent)
                    {
                        QualitySettings.asyncUploadPersistentBuffer = _origUploadPersistent;
                        _appliedUploadPersistent = _origUploadPersistent;
                    }
                    if (_origUploadBufferSize > 0 && _appliedUploadBufferSize != _origUploadBufferSize)
                    {
                        QualitySettings.asyncUploadBufferSize = _origUploadBufferSize;
                        _appliedUploadBufferSize = _origUploadBufferSize;
                    }
                    if (_appliedDiscardUnusedMips != _origDiscardUnusedMips)
                    {
                        Texture.streamingTextureDiscardUnusedMips = _origDiscardUnusedMips;
                        _appliedDiscardUnusedMips = _origDiscardUnusedMips;
                    }
                }
                catch
                {
                }
                BetterFpsRuntimeState.VtCpuCacheAppliedMb = _appliedVtProcCpuCacheMb;
                BetterFpsRuntimeState.AsyncUploadTimeSliceApplied = _appliedUploadTimeSlice;
                BetterFpsRuntimeState.AsyncUploadPersistentApplied = _appliedUploadPersistent;
                BetterFpsRuntimeState.AsyncUploadBufferSizeApplied = _appliedUploadBufferSize;
                BetterFpsRuntimeState.DiscardUnusedMipsApplied = _appliedDiscardUnusedMips;
            }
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
