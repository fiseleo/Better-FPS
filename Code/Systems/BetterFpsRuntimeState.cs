using BetterFPS.Domain;

namespace BetterFPS.Systems
{
    /// <summary>
    /// Shared lock-free runtime state between ECS systems, Harmony patches, and the UI bridge.
    /// Avoids settings/reflection lookups on hot per-frame and per-system paths.
    /// </summary>
    public static class BetterFpsRuntimeState
    {
        // Master & global state
        public static volatile bool ModEnabled;
        public static volatile bool ProfilerEnabled;
        public static ProfilerMode ActiveProfilerMode = ProfilerMode.Standard;
        public static MemoryOptimizationMode ActiveMemoryMode = MemoryOptimizationMode.Balanced;
        public static volatile bool EnableAdaptiveIncrementalGc;
        public static volatile bool ThrottleVisualSystems;
        public static float ProfilerSpikeThresholdMs = 5.0f;

        // Cached camera & simulation state
        public static float CameraHeightNormalized;
        public static float CameraZoom = 300f;
        public static float CameraSpeed;
        public static float SimulationSelectedSpeed = 1f;
        public static volatile bool IsTerrainUpdating;

        // Shadow culling hook inputs
        public static volatile bool FixShadowCullingResolutionBug = true;
        public static float EffectiveShadowResolution = 4096f;
        public static float EffectiveShadowCullingMultiplier = 1.6f;
        public static float AltitudeShadowCullingBoost = 0.65f;
        public static int EffectiveShadowCascades = 3;
        public static float EffectiveShadowDistanceScale = 0.60f;
        public static int EffectiveShadowBias = 1;

        // Motion vectors safety cache (safe-default ON until RefreshTemporalConsumerFlags confirms)
        public static volatile bool SmartDisableMotionVectors = true;
        public static volatile bool IsUpscalerActive = true;
        public static volatile bool IsTaaActive;
        public static volatile bool IsMotionBlurActive;
        public static volatile bool IsVolumetricReprojectionActive;
        public static volatile bool EffectiveMotionVectorsEnabled = true;

        // LOD curve hook inputs
        public static float UserLodScaleMultiplier = 0.88f;
        public static float ZoomOutLodTaper = 0.25f;
        public static float CameraMotionLodDip = 0.12f;
        public static float GovernorLodScale = 1.0f;
        public static float GovernorMinLod = 0.35f;
        public static float EffectiveLodScale = 0.88f;

        // Water GPU sim hook inputs
        public static volatile bool PauseWaterGpuSimWhenPaused = true;
        public static int EffectiveWaterGpuSimInterval = 4;
        public static long WaterGpuFrameCounter;
        public static long WaterGpuSkippedCount;

        // Simulation pacer & late-game mega-city throttler state
        public static volatile bool DecoupleSimForHighFps = true;
        public static int SimPacerMaxInterval = 4;
        public static int SimPacerCurrentInterval = 1;
        public static long SimTicksSkippedCount;
        public static float LatestCpuMainMs;
        public static volatile bool EnableLateGameSimThrottler = true;
        public static int LateGameSimStride = 3;
        public static volatile bool EnableHalfRateAuxRender = true;
        public static volatile bool EnableAvx2SimKernels = true;
        public static volatile bool EnableVanillaUiThrottling = true;
        public static int JobWorkerReserveThreads = 2;
        public static int ActiveJobWorkerCount;
        public static int DefaultJobWorkerCount;
        public static int MaxJobWorkerCount;
        public static long LateGameSimSkippedCount;
        public static long AuxRenderSkippedCount;
        public static long VanillaUiSkippedCount;

        // Native CPU AVX2 + FMA3 engine telemetry
        public static volatile bool Avx2Available;
        public static string Avx2StatusText = "Uninitialized";
        public static string CpuIsaText = "Unknown";
        public static int Avx2PatchedSystemsCount;
        public static int Avx2TotalSystemsCount = 8;
        public static long Avx2KernelCallsCount;
        public static long Avx2CellsProcessedCount;
        public static long Avx2TotalKernelTicks;
        public static long Avx2FrameStatsCallsCount;
        public static long Avx2FrameStatsTotalTicks;

        // Pipeline status for UI
        public static volatile bool LodCrossFadeDisabled;
        public static volatile bool VolumetricCloudsDisabled;
        public static volatile bool SsaoDisabled;
        public static volatile bool SsrDisabled;
        public static volatile bool DisableShadowsActive;
        public static string ActiveShaderTierLabel = "Medium";
        public static string ActivePresetLabel = "HighQuality100Fps";
        public static string LastExportedReportPath = string.Empty;
        public static string LastActionMessage = string.Empty;

        // Governor outputs
        public static volatile bool GovernorEnabled = true;
        public static int TargetFps = 60;
        public static float GovernorShadowDistanceScale = 1.0f;
        public static float GovernorShadowCullingBoost = 1.0f;
        public static int GovernorShadowBiasDelta;
        public static float GovernorPostFxScale = 1.0f;
        public static float GovernorLightCountScale = 1.0f;
        public static int GovernorWaterIntervalDelta;
        public static volatile bool GovernorRequestFrameRateSimPref;
        public static int GovernorOverStreak;
        public static int GovernorUnderStreak;
        public static BottleneckKind CurrentBottleneck = BottleneckKind.None;

        // Memory guard & frame summary
        public static double MeshUsedMb;
        public static double MeshBudgetMb = 1024.0;
        public static double RamUsedMb;
        public static double RamTotalMb = 24576.0;
        public static double ProcessRamMb;
        public static double UnityAllocMb;
        public static double VramTotalMb = 12288.0;
        public static volatile bool MemoryHighRamPressure;
        public static volatile bool MemoryHighMeshPressure;
        public static volatile bool MemoryUnloadPulsing;
        public static int MemoryUnloadPulseCount;
        public static float IncrementalGcSliceMs = 3.0f;
        public static float OrigGcSliceMs = 3.0f;
        public static float ActualGcSliceMs = 3.0f;
        public static volatile bool IncrementalGcTuningEnabled;
        public static double ManagedHeapMb;
        public static double ManagedPeakHeapMb;
        public static double ManagedAllocRateMbPerSec;
        public static double ManagedTotalAllocMb;
        public static long GcEventTotalCount;
        public static double GcSpikeTotalFrameMs;
        public static double GcSpikeMaxFrameMs;
        public static double AdaptiveGcActualExecMs;
        public static FrameStatsSummary LatestFrameSummary;

        // v1.0.5 Frame Stability (Dual Spikes + Adaptive GC) & RAM Telemetry
        public static long DualTotalSpikes;
        public static long DualAbsSpikes;
        public static long DualRelSpikes;
        public static long DualGcCorrelatedSpikes;
        public static volatile bool GcNonGenerational;
        public static long AdaptiveGcCalls;
        public static double AdaptiveGcTotalBudgetMs;
        public static volatile bool AdaptiveGcAutoDisabled;
        public static float RollingMedianFrameMs;
        public static float RollingP99FrameMs;
        public static int VtCpuCacheOrigMb;
        public static int VtCpuCacheAppliedMb;
        public static int AsyncUploadTimeSliceOrig;
        public static int AsyncUploadTimeSliceApplied;
        public static volatile bool AsyncUploadPersistentApplied = true;
        public static int AsyncUploadBufferSizeApplied;
        public static volatile bool DiscardUnusedMipsApplied;
        public static int UiCacheCleanCount;
        public static double UiCacheReclaimedMb;
        public static string LastSpikeSummary = string.Empty;

        // Patch status telemetry
        public static int UpdateSystemTranspiledCount;
        public static volatile bool PatchesInstalled;

        public static void ResetDynamicOutputs()
        {
            GovernorLodScale = 1.0f;
            GovernorShadowDistanceScale = 1.0f;
            GovernorShadowCullingBoost = 1.0f;
            GovernorShadowBiasDelta = 0;
            GovernorPostFxScale = 1.0f;
            GovernorLightCountScale = 1.0f;
            GovernorWaterIntervalDelta = 0;
            GovernorRequestFrameRateSimPref = false;
            GovernorOverStreak = 0;
            GovernorUnderStreak = 0;
            CurrentBottleneck = BottleneckKind.None;
            MemoryUnloadPulsing = false;
            SimPacerCurrentInterval = 1;
        }
    }
}
