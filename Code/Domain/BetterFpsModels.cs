using System;
using System.Collections.Generic;

namespace BetterFPS.Domain
{
    public enum PerformancePreset
    {
        Custom = 0,
        Quality = 1,
        Balanced = 2,
        Performance = 3,
        UltraFps = 4,
        Target100Fps = 5,
        HighQuality100Fps = 6
    }

    public enum UpscalerQualityChoice
    {
        Quality = 0,
        Balanced = 1,
        Performance = 2,
        UltraPerformance = 3
    }

    public enum ShaderQualityTier
    {
        EngineDefault = 0,
        High = 1,
        Medium = 2,
        Low = 3
    }

    public enum BottleneckKind
    {
        None = 0,
        Balanced = 1,
        GpuBound = 2,
        CpuGameBound = 3,
        CpuRenderBound = 4
    }

    public enum SimPreferenceOverride
    {
        KeepEngine = 0,
        FrameRate = 1,
        Balanced = 2,
        SimulationSpeed = 3
    }

    public enum ProfilerMode
    {
        Lite = 0,
        Standard = 1,
        Full = 2
    }

    public enum MemoryOptimizationMode
    {
        Performance = 0,
        Balanced = 1,
        LowMemory = 2
    }

    public sealed class PresetProfile
    {
        public PerformancePreset Preset { get; set; }
        public ShaderQualityTier ShaderQualityTier { get; set; }
        public bool ForceDisableLodCrossFade { get; set; }
        public float LodScaleMultiplier { get; set; }
        public float ZoomOutLodTaper { get; set; }
        public float CameraMotionLodDip { get; set; }
        public int MaxLightCountOverride { get; set; }
        public bool SmartDisableMotionVectors { get; set; }
        public bool OverridePostProcessing { get; set; }
        public bool DisableVolumetricClouds { get; set; }
        public bool DisableVolumetricCloudShadows { get; set; }
        public float VolumetricFogBudget { get; set; }
        public bool DisableSsao { get; set; }
        public bool SsaoHalfResolution { get; set; }
        public int SsaoStepCount { get; set; }
        public bool DisableSsr { get; set; }
        public int SsrMaxRaySteps { get; set; }
        public bool DisableTransparentSsr { get; set; }
        public bool DisableDepthOfField { get; set; }
        public bool DisableMotionBlur { get; set; }
        public bool OverrideTerrainTessellation { get; set; }
        public int TerrainFinalTessellation { get; set; }
        public int TerrainTargetPatchSize { get; set; }
        public bool DisableWaterFlow { get; set; }
        public float WaterMaxTessellation { get; set; }
        public bool DisableFoliageVfx { get; set; }
        public bool DisableOutlinesMsaa { get; set; }
        public int ShadowResolutionOverride { get; set; }
        public bool DisableShadows { get; set; }
        public int CascadeShadowSplitCount { get; set; }
        public float ShadowDistanceScale { get; set; }
        public int ShadowLodBias { get; set; }
        public bool FixShadowCullingResolutionBug { get; set; }
        public float ShadowCullingMultiplier { get; set; }
        public float AltitudeShadowCullingBoost { get; set; }
        public bool DisableTerrainCastShadows { get; set; }
        public bool DecoupleSimForHighFps { get; set; }
        public int SimPacerMaxInterval { get; set; }
        public bool EnableLateGameSimThrottler { get; set; }
        public int LateGameSimStride { get; set; }
        public bool EnableHalfRateAuxRender { get; set; }
        public bool EnableAvx2SimKernels { get; set; }
        public bool EnableVanillaUiThrottling { get; set; }
        public int JobWorkerReserveThreads { get; set; }
        public int WaterGpuSimInterval { get; set; }
        public bool PauseWaterGpuSimWhenPaused { get; set; }
        public bool ThrottleNonCriticalVisualSystems { get; set; }
        public bool DisableVSync { get; set; }
        public UpscalerQualityChoice PreferredUpscalerQuality { get; set; }
        public bool EnableAdaptiveGovernor { get; set; }
        public int TargetFps { get; set; }
        public float GovernorMinLod { get; set; }
        public float GovernorMinShadowDistanceScale { get; set; }
        public bool GovernorAllowSimPreferenceSwitch { get; set; }
        public bool EnableVramMeshGuard { get; set; }
        public bool StrictMeshMemoryBudget { get; set; }
        public bool EnableIncrementalGcTuning { get; set; }
        public float IncrementalGcTimeSliceMs { get; set; }
        public MemoryOptimizationMode MemoryMode { get; set; }
        public bool EnableAdaptiveIncrementalGc { get; set; }
    }

    public static class PresetCatalog
    {
        public static PresetProfile GetPreset(PerformancePreset preset)
        {
            switch (preset)
            {
                case PerformancePreset.Quality:
                    return new PresetProfile
                    {
                        Preset = PerformancePreset.Quality,
                        ShaderQualityTier = ShaderQualityTier.High,
                        ForceDisableLodCrossFade = true,
                        LodScaleMultiplier = 1.0f,
                        ZoomOutLodTaper = 0.12f,
                        CameraMotionLodDip = 0.05f,
                        MaxLightCountOverride = 6144,
                        SmartDisableMotionVectors = true,
                        OverridePostProcessing = false,
                        DisableVolumetricClouds = false,
                        DisableVolumetricCloudShadows = false,
                        VolumetricFogBudget = 0.50f,
                        DisableSsao = false,
                        SsaoHalfResolution = false,
                        SsaoStepCount = 12,
                        DisableSsr = false,
                        SsrMaxRaySteps = 48,
                        DisableTransparentSsr = false,
                        DisableDepthOfField = false,
                        DisableMotionBlur = true,
                        OverrideTerrainTessellation = false,
                        TerrainFinalTessellation = 4,
                        TerrainTargetPatchSize = 12,
                        DisableWaterFlow = false,
                        WaterMaxTessellation = 8.0f,
                        DisableFoliageVfx = false,
                        DisableOutlinesMsaa = false,
                        ShadowResolutionOverride = 0,
                        DisableShadows = false,
                        CascadeShadowSplitCount = 4,
                        ShadowDistanceScale = 0.85f,
                        ShadowLodBias = 0,
                        FixShadowCullingResolutionBug = true,
                        ShadowCullingMultiplier = 1.15f,
                        AltitudeShadowCullingBoost = 0.35f,
                        DisableTerrainCastShadows = false,
                        DecoupleSimForHighFps = false,
                        SimPacerMaxInterval = 1,
                        EnableLateGameSimThrottler = false,
                        LateGameSimStride = 1,
                        EnableHalfRateAuxRender = false,
                        EnableAvx2SimKernels = true,
                        EnableVanillaUiThrottling = false,
                        JobWorkerReserveThreads = 0,
                        WaterGpuSimInterval = 1,
                        PauseWaterGpuSimWhenPaused = true,
                        ThrottleNonCriticalVisualSystems = false,
                        DisableVSync = true,
                        PreferredUpscalerQuality = UpscalerQualityChoice.Quality,
                        EnableAdaptiveGovernor = false,
                        TargetFps = 60,
                        GovernorMinLod = 0.45f,
                        GovernorMinShadowDistanceScale = 0.45f,
                        GovernorAllowSimPreferenceSwitch = false,
                        EnableVramMeshGuard = true,
                        StrictMeshMemoryBudget = false,
                        EnableIncrementalGcTuning = true,
                        IncrementalGcTimeSliceMs = 2.0f,
                        MemoryMode = MemoryOptimizationMode.Performance,
                        EnableAdaptiveIncrementalGc = false
                    };

                case PerformancePreset.Balanced:
                    return new PresetProfile
                    {
                        Preset = PerformancePreset.Balanced,
                        ShaderQualityTier = ShaderQualityTier.Medium,
                        ForceDisableLodCrossFade = true,
                        LodScaleMultiplier = 0.88f,
                        ZoomOutLodTaper = 0.25f,
                        CameraMotionLodDip = 0.12f,
                        MaxLightCountOverride = 4096,
                        SmartDisableMotionVectors = true,
                        OverridePostProcessing = true,
                        DisableVolumetricClouds = false,
                        DisableVolumetricCloudShadows = true,
                        VolumetricFogBudget = 0.33f,
                        DisableSsao = false,
                        SsaoHalfResolution = true,
                        SsaoStepCount = 6,
                        DisableSsr = false,
                        SsrMaxRaySteps = 28,
                        DisableTransparentSsr = true,
                        DisableDepthOfField = true,
                        DisableMotionBlur = true,
                        OverrideTerrainTessellation = false,
                        TerrainFinalTessellation = 4,
                        TerrainTargetPatchSize = 12,
                        DisableWaterFlow = false,
                        WaterMaxTessellation = 5.0f,
                        DisableFoliageVfx = false,
                        DisableOutlinesMsaa = false,
                        ShadowResolutionOverride = 2048,
                        DisableShadows = false,
                        CascadeShadowSplitCount = 4,
                        ShadowDistanceScale = 0.60f,
                        ShadowLodBias = 1,
                        FixShadowCullingResolutionBug = true,
                        ShadowCullingMultiplier = 1.60f,
                        AltitudeShadowCullingBoost = 0.65f,
                        DisableTerrainCastShadows = true,
                        DecoupleSimForHighFps = false,
                        SimPacerMaxInterval = 2,
                        EnableLateGameSimThrottler = true,
                        LateGameSimStride = 3,
                        EnableHalfRateAuxRender = true,
                        EnableAvx2SimKernels = true,
                        EnableVanillaUiThrottling = true,
                        JobWorkerReserveThreads = 1,
                        WaterGpuSimInterval = 2,
                        PauseWaterGpuSimWhenPaused = true,
                        ThrottleNonCriticalVisualSystems = true,
                        DisableVSync = true,
                        PreferredUpscalerQuality = UpscalerQualityChoice.Quality,
                        EnableAdaptiveGovernor = true,
                        TargetFps = 60,
                        GovernorMinLod = 0.35f,
                        GovernorMinShadowDistanceScale = 0.35f,
                        GovernorAllowSimPreferenceSwitch = true,
                        EnableVramMeshGuard = true,
                        StrictMeshMemoryBudget = true,
                        EnableIncrementalGcTuning = true,
                        IncrementalGcTimeSliceMs = 1.5f,
                        MemoryMode = MemoryOptimizationMode.Balanced,
                        EnableAdaptiveIncrementalGc = false
                    };

                case PerformancePreset.Performance:
                    return new PresetProfile
                    {
                        Preset = PerformancePreset.Performance,
                        ShaderQualityTier = ShaderQualityTier.Medium,
                        ForceDisableLodCrossFade = true,
                        LodScaleMultiplier = 0.72f,
                        ZoomOutLodTaper = 0.38f,
                        CameraMotionLodDip = 0.18f,
                        MaxLightCountOverride = 2048,
                        SmartDisableMotionVectors = true,
                        OverridePostProcessing = true,
                        DisableVolumetricClouds = true,
                        DisableVolumetricCloudShadows = true,
                        VolumetricFogBudget = 0.166f,
                        DisableSsao = false,
                        SsaoHalfResolution = true,
                        SsaoStepCount = 4,
                        DisableSsr = true,
                        SsrMaxRaySteps = 16,
                        DisableTransparentSsr = true,
                        DisableDepthOfField = true,
                        DisableMotionBlur = true,
                        OverrideTerrainTessellation = false,
                        TerrainFinalTessellation = 4,
                        TerrainTargetPatchSize = 12,
                        DisableWaterFlow = true,
                        WaterMaxTessellation = 3.0f,
                        DisableFoliageVfx = false,
                        DisableOutlinesMsaa = true,
                        ShadowResolutionOverride = 2048,
                        DisableShadows = false,
                        CascadeShadowSplitCount = 4,
                        ShadowDistanceScale = 0.42f,
                        ShadowLodBias = 2,
                        FixShadowCullingResolutionBug = true,
                        ShadowCullingMultiplier = 2.25f,
                        AltitudeShadowCullingBoost = 1.0f,
                        DisableTerrainCastShadows = true,
                        DecoupleSimForHighFps = true,
                        SimPacerMaxInterval = 2,
                        EnableLateGameSimThrottler = true,
                        LateGameSimStride = 3,
                        EnableHalfRateAuxRender = true,
                        EnableAvx2SimKernels = true,
                        EnableVanillaUiThrottling = true,
                        JobWorkerReserveThreads = 2,
                        WaterGpuSimInterval = 3,
                        PauseWaterGpuSimWhenPaused = true,
                        ThrottleNonCriticalVisualSystems = true,
                        DisableVSync = true,
                        PreferredUpscalerQuality = UpscalerQualityChoice.Balanced,
                        EnableAdaptiveGovernor = true,
                        TargetFps = 60,
                        GovernorMinLod = 0.25f,
                        GovernorMinShadowDistanceScale = 0.25f,
                        GovernorAllowSimPreferenceSwitch = true,
                        EnableVramMeshGuard = true,
                        StrictMeshMemoryBudget = true,
                        EnableIncrementalGcTuning = true,
                        IncrementalGcTimeSliceMs = 1.0f,
                        MemoryMode = MemoryOptimizationMode.Balanced,
                        EnableAdaptiveIncrementalGc = false
                    };

                case PerformancePreset.UltraFps:
                    return new PresetProfile
                    {
                        Preset = PerformancePreset.UltraFps,
                        ShaderQualityTier = ShaderQualityTier.Low,
                        ForceDisableLodCrossFade = true,
                        LodScaleMultiplier = 0.55f,
                        ZoomOutLodTaper = 0.45f,
                        CameraMotionLodDip = 0.22f,
                        MaxLightCountOverride = 1024,
                        SmartDisableMotionVectors = true,
                        OverridePostProcessing = true,
                        DisableVolumetricClouds = true,
                        DisableVolumetricCloudShadows = true,
                        VolumetricFogBudget = 0.0f,
                        DisableSsao = true,
                        SsaoHalfResolution = true,
                        SsaoStepCount = 2,
                        DisableSsr = true,
                        SsrMaxRaySteps = 8,
                        DisableTransparentSsr = true,
                        DisableDepthOfField = true,
                        DisableMotionBlur = true,
                        OverrideTerrainTessellation = true,
                        TerrainFinalTessellation = 2,
                        TerrainTargetPatchSize = 48,
                        DisableWaterFlow = true,
                        WaterMaxTessellation = 1.5f,
                        DisableFoliageVfx = true,
                        DisableOutlinesMsaa = true,
                        ShadowResolutionOverride = 1024,
                        DisableShadows = false,
                        CascadeShadowSplitCount = 2,
                        ShadowDistanceScale = 0.28f,
                        ShadowLodBias = 3,
                        FixShadowCullingResolutionBug = true,
                        ShadowCullingMultiplier = 3.0f,
                        AltitudeShadowCullingBoost = 1.4f,
                        DisableTerrainCastShadows = true,
                        DecoupleSimForHighFps = true,
                        SimPacerMaxInterval = 4,
                        EnableLateGameSimThrottler = true,
                        LateGameSimStride = 5,
                        EnableHalfRateAuxRender = true,
                        EnableAvx2SimKernels = true,
                        EnableVanillaUiThrottling = true,
                        JobWorkerReserveThreads = 2,
                        WaterGpuSimInterval = 4,
                        PauseWaterGpuSimWhenPaused = true,
                        ThrottleNonCriticalVisualSystems = true,
                        DisableVSync = true,
                        PreferredUpscalerQuality = UpscalerQualityChoice.Performance,
                        EnableAdaptiveGovernor = true,
                        TargetFps = 90,
                        GovernorMinLod = 0.20f,
                        GovernorMinShadowDistanceScale = 0.20f,
                        GovernorAllowSimPreferenceSwitch = true,
                        EnableVramMeshGuard = true,
                        StrictMeshMemoryBudget = true,
                        EnableIncrementalGcTuning = true,
                        IncrementalGcTimeSliceMs = 0.75f,
                        MemoryMode = MemoryOptimizationMode.Balanced,
                        EnableAdaptiveIncrementalGc = false
                    };

                case PerformancePreset.Target100Fps:
                    return new PresetProfile
                    {
                        Preset = PerformancePreset.Target100Fps,
                        ShaderQualityTier = ShaderQualityTier.Low,
                        ForceDisableLodCrossFade = true,
                        LodScaleMultiplier = 0.48f,
                        ZoomOutLodTaper = 0.45f,
                        CameraMotionLodDip = 0.25f,
                        MaxLightCountOverride = 1024,
                        SmartDisableMotionVectors = true,
                        OverridePostProcessing = true,
                        DisableVolumetricClouds = true,
                        DisableVolumetricCloudShadows = true,
                        VolumetricFogBudget = 0.0f,
                        DisableSsao = true,
                        SsaoHalfResolution = true,
                        SsaoStepCount = 2,
                        DisableSsr = true,
                        SsrMaxRaySteps = 4,
                        DisableTransparentSsr = true,
                        DisableDepthOfField = true,
                        DisableMotionBlur = true,
                        OverrideTerrainTessellation = true,
                        TerrainFinalTessellation = 2,
                        TerrainTargetPatchSize = 48,
                        DisableWaterFlow = true,
                        WaterMaxTessellation = 0.0f,
                        DisableFoliageVfx = true,
                        DisableOutlinesMsaa = true,
                        ShadowResolutionOverride = 1024,
                        DisableShadows = false,
                        CascadeShadowSplitCount = 2,
                        ShadowDistanceScale = 0.25f,
                        ShadowLodBias = 3,
                        FixShadowCullingResolutionBug = true,
                        ShadowCullingMultiplier = 3.0f,
                        AltitudeShadowCullingBoost = 1.5f,
                        DisableTerrainCastShadows = true,
                        DecoupleSimForHighFps = true,
                        SimPacerMaxInterval = 4,
                        EnableLateGameSimThrottler = true,
                        LateGameSimStride = 5,
                        EnableHalfRateAuxRender = true,
                        EnableAvx2SimKernels = true,
                        EnableVanillaUiThrottling = true,
                        JobWorkerReserveThreads = 2,
                        WaterGpuSimInterval = 4,
                        PauseWaterGpuSimWhenPaused = true,
                        ThrottleNonCriticalVisualSystems = true,
                        DisableVSync = true,
                        PreferredUpscalerQuality = UpscalerQualityChoice.Performance,
                        EnableAdaptiveGovernor = true,
                        TargetFps = 110,
                        GovernorMinLod = 0.16f,
                        GovernorMinShadowDistanceScale = 0.20f,
                        GovernorAllowSimPreferenceSwitch = true,
                        EnableVramMeshGuard = true,
                        StrictMeshMemoryBudget = true,
                        EnableIncrementalGcTuning = true,
                        IncrementalGcTimeSliceMs = 0.75f,
                        MemoryMode = MemoryOptimizationMode.Balanced,
                        EnableAdaptiveIncrementalGc = false
                    };

                case PerformancePreset.HighQuality100Fps:
                    return new PresetProfile
                    {
                        Preset = PerformancePreset.HighQuality100Fps,
                        ShaderQualityTier = ShaderQualityTier.EngineDefault,
                        ForceDisableLodCrossFade = false,
                        LodScaleMultiplier = 0.88f,
                        ZoomOutLodTaper = 0.20f,
                        CameraMotionLodDip = 0.10f,
                        MaxLightCountOverride = 4096,
                        SmartDisableMotionVectors = true,
                        OverridePostProcessing = true,
                        DisableVolumetricClouds = false,
                        DisableVolumetricCloudShadows = true,
                        VolumetricFogBudget = 0.25f,
                        DisableSsao = false,
                        SsaoHalfResolution = true,
                        SsaoStepCount = 6,
                        DisableSsr = false,
                        SsrMaxRaySteps = 18,
                        DisableTransparentSsr = true,
                        DisableDepthOfField = true,
                        DisableMotionBlur = true,
                        OverrideTerrainTessellation = false,
                        TerrainFinalTessellation = 4,
                        TerrainTargetPatchSize = 12,
                        DisableWaterFlow = false,
                        WaterMaxTessellation = 4.0f,
                        DisableFoliageVfx = false,
                        DisableOutlinesMsaa = true,
                        ShadowResolutionOverride = 2048,
                        DisableShadows = false,
                        CascadeShadowSplitCount = 4,
                        ShadowDistanceScale = 0.75f,
                        ShadowLodBias = 1,
                        FixShadowCullingResolutionBug = true,
                        ShadowCullingMultiplier = 1.35f,
                        AltitudeShadowCullingBoost = 0.50f,
                        DisableTerrainCastShadows = true,
                        DecoupleSimForHighFps = true,
                        SimPacerMaxInterval = 4,
                        EnableLateGameSimThrottler = true,
                        LateGameSimStride = 3,
                        EnableHalfRateAuxRender = true,
                        EnableAvx2SimKernels = true,
                        EnableVanillaUiThrottling = true,
                        JobWorkerReserveThreads = 2,
                        WaterGpuSimInterval = 3,
                        PauseWaterGpuSimWhenPaused = true,
                        ThrottleNonCriticalVisualSystems = true,
                        DisableVSync = true,
                        PreferredUpscalerQuality = UpscalerQualityChoice.Balanced,
                        EnableAdaptiveGovernor = true,
                        TargetFps = 105,
                        GovernorMinLod = 0.55f,
                        GovernorMinShadowDistanceScale = 0.55f,
                        GovernorAllowSimPreferenceSwitch = true,
                        EnableVramMeshGuard = true,
                        StrictMeshMemoryBudget = true,
                        EnableIncrementalGcTuning = false,
                        IncrementalGcTimeSliceMs = 3.0f,
                        MemoryMode = MemoryOptimizationMode.Balanced,
                        EnableAdaptiveIncrementalGc = false
                    };

                default:
                    return GetPreset(PerformancePreset.HighQuality100Fps);
            }
        }
    }

    public static class MathUtil
    {
        public static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }

    public static class ShadowCullingMath
    {
        public static void ComputeCorrectedShadowCulling(
            float actualShadowResolution,
            float baseHeightThreshold,
            float baseVolumeThreshold,
            float multiplier,
            float cameraHeightNormalized,
            float altitudeBoost,
            out float outResolution,
            out float outHeightThreshold,
            out float outVolumeThreshold)
        {
            outResolution = actualShadowResolution > 0f
                ? MathUtil.Clamp(actualShadowResolution, 512f, 8192f)
                : 2048f;

            float safeMult = MathUtil.Clamp(multiplier, 0.5f, 8.0f);
            float safeAlt = MathUtil.Clamp(cameraHeightNormalized, 0f, 1f);
            float safeBoost = MathUtil.Clamp(altitudeBoost, 0f, 4.0f);
            float combined = safeMult * (1f + safeAlt * safeBoost);

            outHeightThreshold = Math.Max(0.25f, baseHeightThreshold) * combined;
            outVolumeThreshold = Math.Max(0.25f, baseVolumeThreshold) * combined;
        }
    }

    public static class MotionVectorPolicy
    {
        public static bool ShouldEnableMotionVectors(
            bool smartDisableEnabled,
            bool isUpscalerActive,
            bool isTaaActive,
            bool isMotionBlurEnabled,
            bool isVolumetricReprojectionActive)
        {
            if (!smartDisableEnabled)
                return true;

            if (isUpscalerActive || isTaaActive || isMotionBlurEnabled || isVolumetricReprojectionActive)
                return true;

            return false;
        }
    }

    public static class LodCurveMath
    {
        public static float ComputeEffectiveLod(
            float vanillaLod,
            float userMultiplier,
            float governorLodScale,
            float cameraZoom,
            float cameraSpeedMetersPerSec,
            float zoomTaperStrength,
            float motionDipStrength,
            float minLod)
        {
            float clampedMin = MathUtil.Clamp(minLod, 0.10f, 0.90f);
            float zoomNorm = MathUtil.Clamp((cameraZoom - 120f) / 1600f, 0f, 1f);
            float zoomFactor = 1f - zoomNorm * MathUtil.Clamp(zoomTaperStrength, 0f, 0.70f);

            float speedNorm = MathUtil.Clamp((cameraSpeedMetersPerSec - 15f) / 180f, 0f, 1f);
            float motionFactor = 1f - speedNorm * MathUtil.Clamp(motionDipStrength, 0f, 0.50f);

            float combined = vanillaLod
                * MathUtil.Clamp(userMultiplier, 0.20f, 1.50f)
                * MathUtil.Clamp(governorLodScale, 0.20f, 1.0f)
                * zoomFactor
                * motionFactor;

            return MathUtil.Clamp(combined, clampedMin, 1.0f);
        }
    }

    /// <summary>
    /// Ensures background ECS system throttling uses strides coprime to 16 (1, 3, or 5)
    /// so 16-bucketed simulation systems visit every bucket evenly with zero starvation.
    /// </summary>
    public static class CoprimeThrottlePolicy
    {
        public static int NormalizeCoprimeStride(int requested)
        {
            if (requested <= 1) return 1;
            if (requested <= 3) return 3;
            return 5;
        }

        public static bool ShouldSkipInvocation(long invocationIndex, int stride)
        {
            int safe = NormalizeCoprimeStride(stride);
            if (safe <= 1) return false;
            return (invocationIndex % safe) != 0;
        }
    }

    /// <summary>
    /// Avoids multiplicative double-throttling on vanilla systems already paced by compatible
    /// simulation mods (such as Big City Performance's CountPace patch).
    /// </summary>
    public static class ExternalThrottleCompatPolicy
    {
        public const string BigCityPerformanceHarmonyId = "TevBenji.BigCityPerformance";

        public static bool ShouldYieldLateSimThrottle(string systemFullName, bool bigCityCountPaceActive)
        {
            if (!bigCityCountPaceActive || string.IsNullOrEmpty(systemFullName))
                return false;

            return string.Equals(systemFullName, "Game.Simulation.CountHouseholdDataSystem", StringComparison.Ordinal)
                || string.Equals(systemFullName, "Game.Simulation.CountCompanyDataSystem", StringComparison.Ordinal)
                || string.Equals(systemFullName, "Game.Simulation.CountResidentialPropertySystem", StringComparison.Ordinal);
        }
    }

    public static class JobWorkerPolicy
    {
        public static int ComputeTargetWorkerCount(int defaultWorkers, int maxWorkers, int reserveThreads)
        {
            if (defaultWorkers <= 0 || maxWorkers <= 0)
                return defaultWorkers;
            int safeReserve = MathUtil.Clamp(reserveThreads, 0, 4);
            if (safeReserve <= 0)
                return defaultWorkers;
            int floor = Math.Min(4, maxWorkers);
            return MathUtil.Clamp(defaultWorkers - safeReserve, floor, maxWorkers);
        }
    }

    /// <summary>
    /// Assigns throttled vanilla systems across modulo buckets using initial phase offsets
    /// weighted by static cost (Lite/Standard) or measured EMA cost (Full LPT rebalancing).
    /// Avoids bucket 0 when specified so auxiliary/UI systems do not collide with Water GPU ticks.
    /// </summary>
    public static class WeightedStaggerPlanner
    {
        public static int AssignBucket(double[] bucketLoads, double weight, int avoidBucket)
        {
            if (bucketLoads == null || bucketLoads.Length == 0)
                return 0;
            return AssignBucket(bucketLoads, bucketLoads.Length, weight, avoidBucket);
        }

        public static int AssignBucket(double[] bucketLoads, int bucketCount, double weight, int avoidBucket)
        {
            if (bucketLoads == null || bucketCount <= 0)
                return 0;

            int len = Math.Min(bucketCount, bucketLoads.Length);
            if (len == 1)
            {
                bucketLoads[0] += Math.Max(0.0, weight);
                return 0;
            }

            int bestIdx = -1;
            double bestLoad = double.MaxValue;
            for (int i = 0; i < len; i++)
            {
                double load = bucketLoads[i];
                if (bestIdx < 0 || load < bestLoad - 1e-9 || (Math.Abs(load - bestLoad) <= 1e-9 && bestIdx == avoidBucket && i != avoidBucket))
                {
                    bestLoad = load;
                    bestIdx = i;
                }
            }

            if (bestIdx < 0)
                bestIdx = 0;
            bucketLoads[bestIdx] += Math.Max(0.0, weight);
            return bestIdx;
        }

        public static void RebalanceOffsetsInPlace(
            double[] weights,
            int count,
            int stride,
            int avoidBucket,
            int[] outOffsets,
            int[] orderScratch,
            double[] loadsScratch)
        {
            if (count <= 0 || outOffsets == null || weights == null)
                return;

            if (stride <= 1 || orderScratch == null || loadsScratch == null)
            {
                for (int i = 0; i < count; i++) outOffsets[i] = 0;
                return;
            }

            int safeStride = Math.Min(stride, loadsScratch.Length);
            for (int i = 0; i < safeStride; i++) loadsScratch[i] = 0.0;
            for (int i = 0; i < count; i++) orderScratch[i] = i;

            for (int i = 1; i < count; i++)
            {
                int keyIdx = orderScratch[i];
                double keyW = weights[keyIdx];
                int j = i - 1;
                while (j >= 0 && weights[orderScratch[j]] < keyW)
                {
                    orderScratch[j + 1] = orderScratch[j];
                    j--;
                }
                orderScratch[j + 1] = keyIdx;
            }

            for (int i = 0; i < count; i++)
            {
                int item = orderScratch[i];
                outOffsets[item] = AssignBucket(loadsScratch, safeStride, weights[item], avoidBucket);
            }
        }

        public static int[] RebalanceOffsets(double[] weights, int stride, int avoidBucket)
        {
            int count = weights != null ? weights.Length : 0;
            var offsets = new int[count];
            if (count == 0 || stride <= 1)
                return offsets;

            var order = new int[count];
            var loads = new double[stride];
            RebalanceOffsetsInPlace(weights, count, stride, avoidBucket, offsets, order, loads);
            return offsets;
        }

        public static bool ShouldSkip(long invocationIndex, int phaseOffset, int stride)
        {
            if (stride <= 1) return false;
            int normOffset = phaseOffset >= 0 ? (phaseOffset % stride) : 0;
            return ((invocationIndex + normOffset) % stride) != 0;
        }
    }

    public struct GcCollectionDelta
    {
        public int Gen0Delta;
        public int Gen1Delta;
        public int Gen2Delta;
        public int EffectiveEvents;
        public bool AnyOccurred;
        public bool IsNonGenerational;
    }

    /// <summary>
    /// Tracks GC.CollectionCount deltas safely on both generational .NET runtimes
    /// and Unity Mono's non-generational Boehm collector (which mirrors gen0 into gen1/gen2).
    /// </summary>
    public sealed class GcCollectionTracker
    {
        private bool _initialized;
        private int _lastGen0;
        private int _lastGen1;
        private int _lastGen2;
        private int _maxGeneration;
        private bool _nonGenerationalDetected;

        public bool IsNonGenerational => _nonGenerationalDetected;

        public void Reset()
        {
            _initialized = false;
            _lastGen0 = 0;
            _lastGen1 = 0;
            _lastGen2 = 0;
            _nonGenerationalDetected = false;
        }

        public GcCollectionDelta Sample()
        {
            int maxGen = 0;
            int g0 = 0;
            int g1 = 0;
            int g2 = 0;
            try
            {
                maxGen = GC.MaxGeneration;
                g0 = GC.CollectionCount(0);
                if (maxGen >= 1) g1 = GC.CollectionCount(1);
                if (maxGen >= 2) g2 = GC.CollectionCount(2);
            }
            catch
            {
                return default(GcCollectionDelta);
            }
            return SampleValues(maxGen, g0, g1, g2);
        }

        public GcCollectionDelta SampleValues(int maxGeneration, int gen0, int gen1, int gen2)
        {
            _maxGeneration = maxGeneration;
            if (!_initialized)
            {
                _initialized = true;
                _lastGen0 = gen0;
                _lastGen1 = gen1;
                _lastGen2 = gen2;
                if (maxGeneration == 0 || (gen0 > 0 && gen0 == gen1 && gen1 == gen2))
                {
                    _nonGenerationalDetected = true;
                }
                return new GcCollectionDelta { IsNonGenerational = _nonGenerationalDetected };
            }

            int d0 = gen0 >= _lastGen0 ? gen0 - _lastGen0 : 0;
            int d1 = gen1 >= _lastGen1 ? gen1 - _lastGen1 : 0;
            int d2 = gen2 >= _lastGen2 ? gen2 - _lastGen2 : 0;

            _lastGen0 = gen0;
            _lastGen1 = gen1;
            _lastGen2 = gen2;

            if (maxGeneration == 0)
            {
                _nonGenerationalDetected = true;
            }
            else if (gen0 > 0 && gen0 == gen1 && gen1 == gen2 && d0 > 0 && d0 == d1 && d1 == d2)
            {
                _nonGenerationalDetected = true;
            }
            else if (d0 > d1 || d1 > d2)
            {
                _nonGenerationalDetected = false;
            }

            int effective = _nonGenerationalDetected
                ? Math.Max(d0, Math.Max(d1, d2))
                : d0 + d1 + d2;

            return new GcCollectionDelta
            {
                Gen0Delta = d0,
                Gen1Delta = d1,
                Gen2Delta = d2,
                EffectiveEvents = effective,
                AnyOccurred = effective > 0,
                IsNonGenerational = _nonGenerationalDetected
            };
        }
    }

    public sealed class FrameSpikeRecord
    {
        public long FrameNumber;
        public double ElapsedSec;
        public float FrameMs;
        public float CpuMainMs;
        public float CpuGameMs;
        public float CpuRenderMs;
        public float GpuMs;
        public float RollingMedianMs;
        public bool IsAbsolute;
        public bool IsRelative;
        public bool GcOccurred;
        public bool GcNonGenerational;
        public int GcGen0Delta;
        public int GcGen1Delta;
        public int GcGen2Delta;
        public string TopPhaseName;
        public double TopPhaseMs;
        public string TopSystemName;
        public string TopSystemAssembly;
        public bool TopSystemIsMod;
        public double TopSystemMs;
    }

    /// <summary>
    /// Dual spike detector combining an absolute frame-time threshold (default 33.3 ms)
    /// and a relative median-based threshold (default max(28 ms, 2.2x rolling median)).
    /// Zero allocations on normal (non-spike) frames.
    /// </summary>
    public sealed class DualSpikeTrackerCore
    {
        public const int RecentCapacity = 32;
        public const int TopCapacity = 15;

        private readonly FrameSpikeRecord[] _recent = new FrameSpikeRecord[RecentCapacity];
        private readonly List<FrameSpikeRecord> _top = new List<FrameSpikeRecord>(TopCapacity + 1);
        private int _recentWrite;
        private int _recentCount;

        public long TotalSpikes { get; private set; }
        public long AbsoluteSpikes { get; private set; }
        public long RelativeSpikes { get; private set; }
        public long GcCorrelatedSpikes { get; private set; }

        public float AbsoluteThresholdMs { get; set; } = 33.3f;
        public float RelativeFloorMs { get; set; } = 28.0f;
        public float RelativeMultiplier { get; set; } = 2.2f;

        public void Reset()
        {
            Array.Clear(_recent, 0, _recent.Length);
            _top.Clear();
            _recentWrite = 0;
            _recentCount = 0;
            TotalSpikes = 0;
            AbsoluteSpikes = 0;
            RelativeSpikes = 0;
            GcCorrelatedSpikes = 0;
        }

        public bool Observe(
            long frameNumber,
            double elapsedSec,
            float frameMs,
            float cpuMainMs,
            float cpuGameMs,
            float cpuRenderMs,
            float gpuMs,
            float rollingMedianMs,
            in GcCollectionDelta gcDelta,
            string topPhaseName,
            double topPhaseMs,
            string topSystemName,
            string topSystemAssembly,
            bool topSystemIsMod,
            double topSystemMs)
        {
            if (frameMs <= 0f || float.IsNaN(frameMs) || float.IsInfinity(frameMs))
                return false;

            bool isAbs = frameMs >= AbsoluteThresholdMs;
            float relThreshold = rollingMedianMs > 1.0f
                ? Math.Max(RelativeFloorMs, rollingMedianMs * RelativeMultiplier)
                : AbsoluteThresholdMs;
            bool isRel = rollingMedianMs > 1.0f && frameMs >= relThreshold;

            if (!isAbs && !isRel)
                return false;

            TotalSpikes++;
            if (isAbs) AbsoluteSpikes++;
            if (isRel) RelativeSpikes++;
            if (gcDelta.AnyOccurred) GcCorrelatedSpikes++;

            var rec = new FrameSpikeRecord
            {
                FrameNumber = frameNumber,
                ElapsedSec = elapsedSec,
                FrameMs = frameMs,
                CpuMainMs = cpuMainMs,
                CpuGameMs = cpuGameMs,
                CpuRenderMs = cpuRenderMs,
                GpuMs = gpuMs,
                RollingMedianMs = rollingMedianMs,
                IsAbsolute = isAbs,
                IsRelative = isRel,
                GcOccurred = gcDelta.AnyOccurred,
                GcNonGenerational = gcDelta.IsNonGenerational,
                GcGen0Delta = gcDelta.Gen0Delta,
                GcGen1Delta = gcDelta.Gen1Delta,
                GcGen2Delta = gcDelta.Gen2Delta,
                TopPhaseName = topPhaseName ?? string.Empty,
                TopPhaseMs = topPhaseMs,
                TopSystemName = topSystemName ?? string.Empty,
                TopSystemAssembly = topSystemAssembly ?? string.Empty,
                TopSystemIsMod = topSystemIsMod,
                TopSystemMs = topSystemMs
            };

            _recent[_recentWrite] = rec;
            _recentWrite++;
            if (_recentWrite >= RecentCapacity) _recentWrite = 0;
            if (_recentCount < RecentCapacity) _recentCount++;

            if (_top.Count < TopCapacity)
            {
                _top.Add(rec);
                _top.Sort(CompareFrameMsDesc);
            }
            else if (rec.FrameMs > _top[_top.Count - 1].FrameMs)
            {
                _top[_top.Count - 1] = rec;
                _top.Sort(CompareFrameMsDesc);
            }

            return true;
        }

        public List<FrameSpikeRecord> BuildTopSpikes(int maxCount)
        {
            int n = Math.Min(_top.Count, Math.Max(0, maxCount));
            var result = new List<FrameSpikeRecord>(n);
            for (int i = 0; i < n; i++) result.Add(_top[i]);
            return result;
        }

        public List<FrameSpikeRecord> BuildRecentSpikes(int maxCount)
        {
            int n = Math.Min(_recentCount, Math.Max(0, maxCount));
            var result = new List<FrameSpikeRecord>(n);
            for (int i = 0; i < n; i++)
            {
                int idx = _recentWrite - 1 - i;
                while (idx < 0) idx += RecentCapacity;
                if (_recent[idx] != null)
                    result.Add(_recent[idx]);
            }
            return result;
        }

        public FrameSpikeRecord GetLatestSpike()
        {
            if (_recentCount == 0) return null;
            int idx = _recentWrite - 1;
            if (idx < 0) idx += RecentCapacity;
            return _recent[idx];
        }

        private static int CompareFrameMsDesc(FrameSpikeRecord a, FrameSpikeRecord b)
        {
            return b.FrameMs.CompareTo(a.FrameMs);
        }
    }

    /// <summary>
    /// Conservative headroom-based incremental GC budgeter with a P99 regression watchdog.
    /// Automatically disables itself if P99 worsens by >15% and >+3.0 ms across 3 consecutive 5s windows.
    /// </summary>
    public sealed class AdaptiveIncrementalGcCore
    {
        private const double WindowSec = 5.0;
        private const int RegressionLimit = 3;

        private bool _hasBaseline;
        private float _baselineP99Ms;
        private double _nextWatchdogSec;
        private int _regressionWindows;
        private int _callsInCurrentWindow;

        public bool AutoDisabled { get; private set; }
        public float BaselineP99Ms => _baselineP99Ms;
        public long CallsExecuted { get; private set; }
        public double TotalBudgetMs { get; private set; }
        public int CallsInCurrentWindow => _callsInCurrentWindow;

        public void Reset()
        {
            _hasBaseline = false;
            _baselineP99Ms = 0f;
            _nextWatchdogSec = 0.0;
            _regressionWindows = 0;
            _callsInCurrentWindow = 0;
            AutoDisabled = false;
            CallsExecuted = 0;
            TotalBudgetMs = 0.0;
        }

        public float EvaluateBudgetMs(float targetFrameMs, float lastFrameMs, bool isPaused, bool highRamPressure)
        {
            if (AutoDisabled)
                return 0f;

            if (isPaused && highRamPressure)
                return 2.0f;

            if (targetFrameMs <= 1.0f || lastFrameMs <= 0.0f)
                return 0f;

            float headroom = targetFrameMs - lastFrameMs;
            if (headroom < 1.0f) return 0f;
            if (headroom < 2.0f) return 0.15f;
            if (headroom < 3.0f) return 0.30f;
            if (headroom < 5.0f) return 0.50f;
            return 0.75f;
        }

        public void RecordExecution(float budgetMs)
        {
            if (budgetMs <= 0f) return;
            CallsExecuted++;
            _callsInCurrentWindow++;
            TotalBudgetMs += budgetMs;
        }

        public bool EvaluateP99Watchdog(float currentP99Ms, double nowSec)
        {
            if (AutoDisabled || currentP99Ms <= 0.1f)
                return false;

            if (!_hasBaseline)
            {
                _baselineP99Ms = currentP99Ms;
                _nextWatchdogSec = nowSec + WindowSec;
                _hasBaseline = true;
                _callsInCurrentWindow = 0;
                return false;
            }

            if (nowSec < _nextWatchdogSec)
                return false;

            bool ranInWindow = _callsInCurrentWindow > 0;
            _callsInCurrentWindow = 0;
            return EvaluateWindowInternal(currentP99Ms, nowSec, ranInWindow);
        }

        public bool EvaluateP99Watchdog(float currentP99Ms, double nowSec, bool ranGcRecently)
        {
            if (AutoDisabled || currentP99Ms <= 0.1f)
                return false;

            if (!_hasBaseline)
            {
                _baselineP99Ms = currentP99Ms;
                _nextWatchdogSec = nowSec + WindowSec;
                _hasBaseline = true;
                _callsInCurrentWindow = 0;
                return false;
            }

            if (nowSec < _nextWatchdogSec)
                return false;

            _callsInCurrentWindow = 0;
            return EvaluateWindowInternal(currentP99Ms, nowSec, ranGcRecently);
        }

        private bool EvaluateWindowInternal(float currentP99Ms, double nowSec, bool ranGcRecently)
        {
            _nextWatchdogSec = nowSec + WindowSec;
            if (!ranGcRecently)
            {
                _regressionWindows = Math.Max(0, _regressionWindows - 1);
                return false;
            }

            bool worsened = currentP99Ms > _baselineP99Ms * 1.15f && (currentP99Ms - _baselineP99Ms) > 3.0f;
            if (worsened)
            {
                _regressionWindows++;
                if (_regressionWindows >= RegressionLimit)
                {
                    AutoDisabled = true;
                    return true;
                }
            }
            else
            {
                _regressionWindows = Math.Max(0, _regressionWindows - 1);
                if (currentP99Ms < _baselineP99Ms)
                {
                    _baselineP99Ms = currentP99Ms;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// Tracks managed heap footprint, positive allocation rate (MB/s), and GC-correlated frame pauses
    /// with zero heap allocations.
    /// </summary>
    public sealed class ManagedAllocationTracker
    {
        private bool _hasSample;
        private double _lastHeapMb;
        private double _lastSampleSec;

        public double CurrentHeapMb { get; private set; }
        public double PeakHeapMb { get; private set; }
        public double AllocRateMbPerSec { get; private set; }
        public double TotalPositiveAllocMb { get; private set; }
        public long GcEventCount { get; private set; }
        public double GcFrameTotalMs { get; private set; }
        public double GcFrameMaxMs { get; private set; }

        public void Reset()
        {
            _hasSample = false;
            _lastHeapMb = 0.0;
            _lastSampleSec = 0.0;
            CurrentHeapMb = 0.0;
            PeakHeapMb = 0.0;
            AllocRateMbPerSec = 0.0;
            TotalPositiveAllocMb = 0.0;
            GcEventCount = 0;
            GcFrameTotalMs = 0.0;
            GcFrameMaxMs = 0.0;
        }

        public void SampleHeap(long managedBytes, double nowSec)
        {
            if (managedBytes < 0)
                return;

            double heapMb = managedBytes / (1024.0 * 1024.0);
            CurrentHeapMb = heapMb;
            if (heapMb > PeakHeapMb)
                PeakHeapMb = heapMb;

            if (!_hasSample)
            {
                _hasSample = true;
                _lastHeapMb = heapMb;
                _lastSampleSec = nowSec;
                return;
            }

            double dt = nowSec - _lastSampleSec;
            if (dt < 0.1)
                return;

            double deltaMb = heapMb - _lastHeapMb;
            if (deltaMb > 0.0)
            {
                TotalPositiveAllocMb += deltaMb;
                double instRate = deltaMb / dt;
                AllocRateMbPerSec = AllocRateMbPerSec > 0.0
                    ? (AllocRateMbPerSec * 0.65) + (instRate * 0.35)
                    : instRate;
            }
            else
            {
                // Heap dropped due to GC sweep: decay rate gently instead of going negative.
                AllocRateMbPerSec *= 0.85;
            }

            _lastHeapMb = heapMb;
            _lastSampleSec = nowSec;
        }

        public void RecordGcFrame(int effectiveEvents, double frameMs)
        {
            if (effectiveEvents <= 0)
                return;

            GcEventCount += effectiveEvents;
            if (frameMs > 0.0 && !double.IsNaN(frameMs) && !double.IsInfinity(frameMs))
            {
                GcFrameTotalMs += frameMs;
                if (frameMs > GcFrameMaxMs)
                    GcFrameMaxMs = frameMs;
            }
        }
    }

    public struct RamTuningDecision
    {
        public int TargetVtCpuCacheMb;
        public bool DiscardUnusedMips;
        public int AsyncUploadTimeSlice;
        public bool AsyncUploadPersistentBuffer;
        public int AsyncUploadBufferSize;
        public bool ClearUiImageCache;
    }

    /// <summary>
    /// Three-tier RAM optimization policy (Performance / Balanced / LowMemory).
    /// Strictly shrink-only for VT CPU cache (never increases beyond the game's original value)
    /// and never calls EmptyWorkingSet.
    /// </summary>
    public static class RamPressurePolicy
    {
        public const double UiCacheCooldownSec = 180.0;
        public const int MinValidVtCpuCacheMb = 16;
        public const int MaxValidVtCpuCacheMb = 4096;
        public const double UiCacheMinElapsedAfterLoadSec = 30.0;

        public static int ComputeTargetVtCpuCacheMb(int origMb, MemoryOptimizationMode mode, double ramRatio)
        {
            if (origMb < MinValidVtCpuCacheMb || origMb > MaxValidVtCpuCacheMb)
                return 0;
            if (origMb <= 64)
                return origMb;

            switch (mode)
            {
                case MemoryOptimizationMode.Performance:
                    return origMb;

                case MemoryOptimizationMode.Balanced:
                    return (origMb > 128 && ramRatio >= 0.85)
                        ? Math.Max(64, origMb / 2)
                        : origMb;

                case MemoryOptimizationMode.LowMemory:
                    return ramRatio >= 0.85
                        ? 64
                        : Math.Max(64, origMb / 2);

                default:
                    return origMb;
            }
        }

        public static bool ShouldClearUiImageCache(
            MemoryOptimizationMode mode,
            double ramRatio,
            bool isPaused,
            double elapsedSinceLoadSec,
            double nowSec,
            double lastClearSec)
        {
            if (mode == MemoryOptimizationMode.Performance || !isPaused)
                return false;

            if (elapsedSinceLoadSec < UiCacheMinElapsedAfterLoadSec)
                return false;

            if ((nowSec - lastClearSec) < UiCacheCooldownSec)
                return false;

            return ramRatio >= 0.88;
        }

        public static RamTuningDecision Evaluate(
            MemoryOptimizationMode mode,
            double ramUsedMb,
            double ramTotalMb,
            int origVtCpuCacheMb,
            int origUploadTimeSlice,
            bool origPersistentBuffer,
            int origUploadBufferSize,
            bool isPaused,
            double elapsedSinceLoadSec,
            double nowSec,
            double lastUiClearSec)
        {
            double ratio = ramTotalMb > 0.0 ? MathUtil.Clamp(ramUsedMb / ramTotalMb, 0.0, 1.0) : 0.0;
            int safeOrigSlice = origUploadTimeSlice > 0 ? origUploadTimeSlice : 2;
            int safeOrigBuf = origUploadBufferSize > 0 ? origUploadBufferSize : 16;

            int targetSlice;
            bool targetPersist;
            int targetBuf;
            bool discardMips;

            switch (mode)
            {
                case MemoryOptimizationMode.Performance:
                    targetSlice = safeOrigSlice;
                    targetPersist = origPersistentBuffer;
                    targetBuf = safeOrigBuf;
                    discardMips = false;
                    break;

                case MemoryOptimizationMode.LowMemory:
                    targetSlice = Math.Max(1, Math.Min(safeOrigSlice, 2));
                    targetPersist = false;
                    targetBuf = MathUtil.Clamp(Math.Min(safeOrigBuf, 32), Math.Min(16, safeOrigBuf), Math.Max(16, safeOrigBuf));
                    discardMips = true;
                    break;

                default: // Balanced (24GB recommended): never discard unused mips to avoid 90% RAM reload stutter
                    targetSlice = Math.Max(1, Math.Min(safeOrigSlice, 2));
                    targetPersist = origPersistentBuffer;
                    targetBuf = Math.Min(safeOrigBuf, 64);
                    discardMips = false;
                    break;
            }

            return new RamTuningDecision
            {
                TargetVtCpuCacheMb = ComputeTargetVtCpuCacheMb(origVtCpuCacheMb, mode, ratio),
                DiscardUnusedMips = discardMips,
                AsyncUploadTimeSlice = targetSlice,
                AsyncUploadPersistentBuffer = targetPersist,
                AsyncUploadBufferSize = targetBuf,
                ClearUiImageCache = ShouldClearUiImageCache(mode, ratio, isPaused, elapsedSinceLoadSec, nowSec, lastUiClearSec)
            };
        }
    }

    public struct SimPacerInput
    {
        public bool Enabled;
        public float TargetFps;
        public float CpuMainMs;
        public float SelectedSpeed;
        public int MaxInterval;
    }

    public struct SimPacerDecision
    {
        public bool SkipThisFrame;
        public bool CapToSingleTick;
        public int CurrentInterval;
    }

    /// <summary>
    /// Decouples heavy SimulationSystem ticks from the render frame rate so 100+ FPS
    /// (<= 10 ms/frame) remains reachable even when simulation ticks exceed 10 ms on 6-core CPUs.
    /// </summary>
    public sealed class SimulationPacerCore
    {
        private const float EmaAlpha = 0.20f;
        private const int EscalateFrames = 4;
        private const int RecoverFrames = 20;

        private bool _initialized;
        private float _emaCpuMain;
        private int _overStreak;
        private int _underStreak;
        private int _currentInterval = 1;
        private long _frameCounter;

        public void Reset()
        {
            _initialized = false;
            _emaCpuMain = 0f;
            _overStreak = 0;
            _underStreak = 0;
            _currentInterval = 1;
            _frameCounter = 0;
        }

        public SimPacerDecision Step(in SimPacerInput input)
        {
            if (!input.Enabled || input.SelectedSpeed <= 0.0001f)
            {
                _currentInterval = 1;
                _overStreak = 0;
                _underStreak = 0;
                return new SimPacerDecision { SkipThisFrame = false, CapToSingleTick = false, CurrentInterval = 1 };
            }

            int maxInterval = MathUtil.Clamp(input.MaxInterval, 1, 6);
            if (_currentInterval > maxInterval)
                _currentInterval = maxInterval;

            float cpuMs = Math.Max(0f, input.CpuMainMs);
            if (!_initialized)
            {
                _emaCpuMain = cpuMs;
                _initialized = true;
            }
            else if (cpuMs > 0f)
            {
                _emaCpuMain += (cpuMs - _emaCpuMain) * EmaAlpha;
            }

            float targetFps = MathUtil.Clamp(input.TargetFps, 30f, 240f);
            float targetMs = 1000f / targetFps;

            if (_emaCpuMain > targetMs * 0.95f)
            {
                _overStreak++;
                _underStreak = 0;
                if (_overStreak >= EscalateFrames && _currentInterval < maxInterval)
                {
                    _currentInterval++;
                    _overStreak = 0;
                }
            }
            else if (_emaCpuMain > 0f && _emaCpuMain < targetMs * 0.75f)
            {
                _underStreak++;
                _overStreak = 0;
                if (_underStreak >= RecoverFrames && _currentInterval > 1)
                {
                    _currentInterval--;
                    _underStreak = 0;
                }
            }
            else
            {
                _overStreak = Math.Max(0, _overStreak - 1);
                _underStreak = Math.Max(0, _underStreak - 1);
            }

            if (_currentInterval > 1)
            {
                long f = ++_frameCounter;
                bool skip = (f % _currentInterval) != 0;
                return new SimPacerDecision
                {
                    SkipThisFrame = skip,
                    CapToSingleTick = !skip,
                    CurrentInterval = _currentInterval
                };
            }

            bool cap = _emaCpuMain > targetMs * 0.85f && input.SelectedSpeed > 1.01f;
            return new SimPacerDecision
            {
                SkipThisFrame = false,
                CapToSingleTick = cap,
                CurrentInterval = 1
            };
        }
    }

    public struct GovernorInput
    {
        public float TargetFps;
        public float CpuMainMs;
        public float CpuGameMs;
        public float CpuRenderMs;
        public float GpuMs;
        public float MinLodScale;
        public float MinShadowDistanceScale;
        public bool Enabled;
    }

    public struct GovernorOutput
    {
        public BottleneckKind Bottleneck;
        public float SmoothedCpuMainMs;
        public float SmoothedCpuGameMs;
        public float SmoothedCpuRenderMs;
        public float SmoothedGpuMs;
        public float LodScale;
        public float ShadowDistanceScale;
        public float ShadowCullingBoost;
        public int ShadowBiasDelta;
        public float PostFxScale;
        public float LightCountScale;
        public int WaterIntervalDelta;
        public bool RequestFrameRateSimPreference;
        public int OverBudgetStreak;
        public int UnderBudgetStreak;
    }

    public sealed class AdaptiveFpsGovernorCore
    {
        private const float EmaAlpha = 0.15f;
        private const int OverBudgetTriggerFrames = 6;
        private const int UnderBudgetRecoverFrames = 24;
        private const float OverBudgetRatio = 1.05f;
        private const float UnderBudgetRatio = 0.86f;

        private bool _initialized;
        private float _emaCpuMain;
        private float _emaCpuGame;
        private float _emaCpuRender;
        private float _emaGpu;

        private int _overBudgetFrames;
        private int _underBudgetFrames;

        private float _lodScale = 1.0f;
        private float _shadowDistanceScale = 1.0f;
        private float _shadowCullingBoost = 1.0f;
        private float _shadowBiasDeltaFloat = 0f;
        private float _postFxScale = 1.0f;
        private float _lightCountScale = 1.0f;
        private float _waterIntervalDeltaFloat = 0f;
        private bool _requestFrameRateSimPref;
        private BottleneckKind _lastBottleneck = BottleneckKind.None;

        public void Reset()
        {
            _initialized = false;
            _emaCpuMain = 0f;
            _emaCpuGame = 0f;
            _emaCpuRender = 0f;
            _emaGpu = 0f;
            _overBudgetFrames = 0;
            _underBudgetFrames = 0;
            _lodScale = 1.0f;
            _shadowDistanceScale = 1.0f;
            _shadowCullingBoost = 1.0f;
            _shadowBiasDeltaFloat = 0f;
            _postFxScale = 1.0f;
            _lightCountScale = 1.0f;
            _waterIntervalDeltaFloat = 0f;
            _requestFrameRateSimPref = false;
            _lastBottleneck = BottleneckKind.None;
        }

        public GovernorOutput Step(in GovernorInput input)
        {
            if (!input.Enabled)
            {
                Reset();
                return CurrentOutput();
            }

            float targetFps = MathUtil.Clamp(input.TargetFps, 20f, 240f);
            float targetMs = 1000f / targetFps;

            float cpuMain = Math.Max(0f, input.CpuMainMs);
            float cpuGame = Math.Max(0f, input.CpuGameMs);
            float cpuRender = Math.Max(0f, input.CpuRenderMs);
            float gpu = Math.Max(0f, input.GpuMs);

            if (cpuMain <= 0f && (cpuGame > 0f || cpuRender > 0f))
            {
                cpuMain = cpuGame + cpuRender;
            }

            if (!_initialized)
            {
                _emaCpuMain = cpuMain;
                _emaCpuGame = cpuGame;
                _emaCpuRender = cpuRender;
                _emaGpu = gpu;
                _initialized = true;
            }
            else
            {
                _emaCpuMain += (cpuMain - _emaCpuMain) * EmaAlpha;
                _emaCpuGame += (cpuGame - _emaCpuGame) * EmaAlpha;
                _emaCpuRender += (cpuRender - _emaCpuRender) * EmaAlpha;
                _emaGpu += (gpu - _emaGpu) * EmaAlpha;
            }

            float minLod = MathUtil.Clamp(input.MinLodScale, 0.20f, 1.0f);
            float minShadow = MathUtil.Clamp(input.MinShadowDistanceScale, 0.20f, 1.0f);

            BottleneckKind kind = ClassifyBottleneck(_emaCpuMain, _emaCpuGame, _emaCpuRender, _emaGpu);
            _lastBottleneck = kind;

            float bottleneckMs = Math.Max(_emaCpuMain, _emaGpu);
            if (bottleneckMs > targetMs * OverBudgetRatio)
            {
                _overBudgetFrames++;
                _underBudgetFrames = 0;

                if (_overBudgetFrames >= OverBudgetTriggerFrames)
                {
                    float severity = MathUtil.Clamp((bottleneckMs / targetMs) - 1.0f, 0.05f, 1.0f);
                    ApplyTightening(kind, severity, minLod, minShadow);
                    _overBudgetFrames = 0;
                }
            }
            else if (bottleneckMs > 0f && bottleneckMs < targetMs * UnderBudgetRatio)
            {
                _underBudgetFrames++;
                _overBudgetFrames = 0;

                if (_underBudgetFrames >= UnderBudgetRecoverFrames)
                {
                    ApplyRecovery();
                    _underBudgetFrames = 0;
                }
            }
            else
            {
                _overBudgetFrames = Math.Max(0, _overBudgetFrames - 1);
                _underBudgetFrames = Math.Max(0, _underBudgetFrames - 1);
            }

            return CurrentOutput();
        }

        public static BottleneckKind ClassifyBottleneck(float cpuMainMs, float cpuGameMs, float cpuRenderMs, float gpuMs)
        {
            if (cpuMainMs <= 0.01f && gpuMs <= 0.01f)
                return BottleneckKind.None;

            if (gpuMs > cpuMainMs * 1.08f)
                return BottleneckKind.GpuBound;

            if (cpuRenderMs >= 9.0f && cpuMainMs >= gpuMs * 0.92f)
                return BottleneckKind.CpuRenderBound;

            if (cpuMainMs >= gpuMs * 0.95f && cpuGameMs > cpuRenderMs * 1.25f)
                return BottleneckKind.CpuGameBound;

            return BottleneckKind.Balanced;
        }

        private void ApplyTightening(BottleneckKind kind, float severity, float minLod, float minShadow)
        {
            float step = 0.04f + severity * 0.06f;

            switch (kind)
            {
                case BottleneckKind.GpuBound:
                    _lodScale = MathUtil.Clamp(_lodScale - step * 0.70f, minLod, 1.0f);
                    _shadowDistanceScale = MathUtil.Clamp(_shadowDistanceScale - step * 0.90f, minShadow, 1.0f);
                    _postFxScale = MathUtil.Clamp(_postFxScale - step * 0.80f, 0.65f, 1.0f);
                    break;

                case BottleneckKind.CpuRenderBound:
                    _shadowBiasDeltaFloat = MathUtil.Clamp(_shadowBiasDeltaFloat + 0.35f + severity * 0.35f, 0f, 1.0f);
                    _shadowCullingBoost = MathUtil.Clamp(_shadowCullingBoost + step * 1.5f, 1.0f, 1.5f);
                    _shadowDistanceScale = MathUtil.Clamp(_shadowDistanceScale - step * 0.75f, minShadow, 1.0f);
                    _lightCountScale = MathUtil.Clamp(_lightCountScale - step * 1.1f, 0.50f, 1.0f);
                    _lodScale = MathUtil.Clamp(_lodScale - step * 0.60f, minLod, 1.0f);
                    break;

                case BottleneckKind.CpuGameBound:
                    _requestFrameRateSimPref = true;
                    _waterIntervalDeltaFloat = MathUtil.Clamp(_waterIntervalDeltaFloat + 0.5f + severity * 0.5f, 0f, 3.0f);
                    _lodScale = MathUtil.Clamp(_lodScale - step * 0.35f, minLod, 1.0f);
                    _shadowBiasDeltaFloat = MathUtil.Clamp(_shadowBiasDeltaFloat + 0.25f, 0f, 1.0f);
                    break;

                default:
                    _lodScale = MathUtil.Clamp(_lodScale - step * 0.5f, minLod, 1.0f);
                    _shadowDistanceScale = MathUtil.Clamp(_shadowDistanceScale - step * 0.5f, minShadow, 1.0f);
                    _postFxScale = MathUtil.Clamp(_postFxScale - step * 0.45f, 0.65f, 1.0f);
                    _shadowCullingBoost = MathUtil.Clamp(_shadowCullingBoost + step * 0.75f, 1.0f, 1.5f);
                    break;
            }
        }

        private void ApplyRecovery()
        {
            _lodScale = MathUtil.Clamp(_lodScale + 0.03f, 0.20f, 1.0f);
            _shadowDistanceScale = MathUtil.Clamp(_shadowDistanceScale + 0.03f, 0.20f, 1.0f);
            _postFxScale = MathUtil.Clamp(_postFxScale + 0.04f, 0.65f, 1.0f);
            _lightCountScale = MathUtil.Clamp(_lightCountScale + 0.05f, 0.50f, 1.0f);
            _shadowCullingBoost = MathUtil.Clamp(_shadowCullingBoost - 0.08f, 1.0f, 1.5f);
            _shadowBiasDeltaFloat = MathUtil.Clamp(_shadowBiasDeltaFloat - 0.25f, 0f, 1.0f);
            _waterIntervalDeltaFloat = MathUtil.Clamp(_waterIntervalDeltaFloat - 0.25f, 0f, 3.0f);

            if (_lodScale >= 0.98f && _shadowDistanceScale >= 0.98f && _waterIntervalDeltaFloat <= 0.01f)
            {
                _requestFrameRateSimPref = false;
            }
        }

        private GovernorOutput CurrentOutput()
        {
            return new GovernorOutput
            {
                Bottleneck = _lastBottleneck,
                SmoothedCpuMainMs = _emaCpuMain,
                SmoothedCpuGameMs = _emaCpuGame,
                SmoothedCpuRenderMs = _emaCpuRender,
                SmoothedGpuMs = _emaGpu,
                LodScale = _lodScale,
                ShadowDistanceScale = _shadowDistanceScale,
                ShadowCullingBoost = _shadowCullingBoost,
                ShadowBiasDelta = (int)Math.Round(_shadowBiasDeltaFloat),
                PostFxScale = _postFxScale,
                LightCountScale = _lightCountScale,
                WaterIntervalDelta = (int)Math.Round(_waterIntervalDeltaFloat),
                RequestFrameRateSimPreference = _requestFrameRateSimPref,
                OverBudgetStreak = _overBudgetFrames,
                UnderBudgetStreak = _underBudgetFrames
            };
        }
    }

    public struct MemoryGuardDecision
    {
        public bool ShouldPulseMeshUnload;
        public bool HighRamPressure;
        public bool HighMeshPressure;
        public int PulseCount;
    }

    public sealed class MemoryGuardCore
    {
        private const double OverBudgetDurationSec = 3.0;
        private const double PulseDurationSec = 2.0;
        private const double CooldownSec = 15.0;

        private double _overBudgetSinceSec = -1.0;
        private double _pulseStartedAtSec = -1.0;
        private double _lastPulseEndedAtSec = -1000.0;
        private bool _pulsing;
        private int _pulseCount;

        public void Reset()
        {
            _overBudgetSinceSec = -1.0;
            _pulseStartedAtSec = -1.0;
            _lastPulseEndedAtSec = -1000.0;
            _pulsing = false;
            _pulseCount = 0;
        }

        public static int GetRecommendedMeshBudgetMb(int vramMb)
        {
            if (vramMb <= 6144) return 512;
            if (vramMb <= 8192) return 768;
            if (vramMb <= 12288) return 1024;
            if (vramMb <= 16384) return 1536;
            return 2048;
        }

        public MemoryGuardDecision EvaluatePressure(
            double meshUsedMb,
            double meshBudgetMb,
            double systemRamUsedMb,
            double systemRamTotalMb,
            double elapsedSeconds)
        {
            bool highRam = systemRamTotalMb > 0.0 && (systemRamUsedMb / systemRamTotalMb) >= 0.85;
            bool meshOver = meshBudgetMb > 0.0 && meshUsedMb > meshBudgetMb * 1.12;
            bool meshRecovered = meshBudgetMb > 0.0 && meshUsedMb <= meshBudgetMb * 0.95;

            if (_pulsing)
            {
                if (meshRecovered || (elapsedSeconds - _pulseStartedAtSec) >= PulseDurationSec)
                {
                    _pulsing = false;
                    _lastPulseEndedAtSec = elapsedSeconds;
                    _overBudgetSinceSec = -1.0;
                }
            }
            else if (meshOver)
            {
                if (_overBudgetSinceSec < 0.0)
                {
                    _overBudgetSinceSec = elapsedSeconds;
                }

                bool sustained = (elapsedSeconds - _overBudgetSinceSec) >= OverBudgetDurationSec;
                bool cooldownOk = (elapsedSeconds - _lastPulseEndedAtSec) >= CooldownSec;
                if (sustained && cooldownOk)
                {
                    _pulsing = true;
                    _pulseStartedAtSec = elapsedSeconds;
                    _pulseCount++;
                }
            }
            else
            {
                _overBudgetSinceSec = -1.0;
            }

            return new MemoryGuardDecision
            {
                ShouldPulseMeshUnload = _pulsing,
                HighRamPressure = highRam,
                HighMeshPressure = meshOver,
                PulseCount = _pulseCount
            };
        }
    }

    public sealed class SystemProfileEntry
    {
        public string FullTypeName { get; set; }
        public string ShortName { get; set; }
        public string AssemblyName { get; set; }
        public string PhaseName { get; set; }
        public bool IsModSystem { get; set; }
        public int SampleCount { get; set; }
        public double AvgMs { get; set; }
        public double P95Ms { get; set; }
        public double MaxMs { get; set; }
        public int SpikeCount { get; set; }
        public double LastMs { get; set; }
    }

    public sealed class PhaseProfileSummary
    {
        public string PhaseName { get; set; }
        public double TotalAvgMs { get; set; }
        public int SystemCount { get; set; }
    }

    public sealed class ProfilerSnapshot
    {
        public List<SystemProfileEntry> TopVanilla { get; set; }
        public List<SystemProfileEntry> TopMods { get; set; }
        public List<SystemProfileEntry> TopLoadSystems { get; set; }
        public List<PhaseProfileSummary> PhaseTotals { get; set; }
        public List<PhaseProfileSummary> LoadPhaseTotals { get; set; }
        public int TotalSpikes { get; set; }
        public int TrackedSystemCount { get; set; }
    }

    public sealed class SystemProfilerAggregator
    {
        private const int SampleCapacity = 120;

        private sealed class Slot
        {
            public string FullTypeName;
            public string ShortName;
            public string AssemblyName;
            public string PhaseName;
            public bool IsModSystem;
            public readonly double[] Samples = new double[SampleCapacity];
            public int WriteIndex;
            public int Count;
            public double MaxMs;
            public double LastMs;
            public int SpikeCount;
        }

        private const int MaxIndexedPhases = 128;

        private readonly object _sync = new object();
        private readonly List<Slot> _slots = new List<Slot>(256);
        private readonly Slot[] _indexedPhaseSlots = new Slot[MaxIndexedPhases];
        private int _maxIndexedPhase = -1;
        private readonly double[] _sortBuffer = new double[SampleCapacity];
        private int _totalSpikes;

        public static bool ClassifyIsModSystem(string assemblyName)
        {
            if (string.IsNullOrEmpty(assemblyName))
                return false;

            if (string.Equals(assemblyName, "Game", StringComparison.OrdinalIgnoreCase))
                return false;
            if (assemblyName.StartsWith("Colossal.", StringComparison.OrdinalIgnoreCase))
                return false;
            if (assemblyName.StartsWith("Unity.", StringComparison.OrdinalIgnoreCase))
                return false;
            if (assemblyName.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase))
                return false;
            if (string.Equals(assemblyName, "mscorlib", StringComparison.OrdinalIgnoreCase))
                return false;
            if (assemblyName.StartsWith("System", StringComparison.OrdinalIgnoreCase))
                return false;

            return true;
        }

        public static bool IsLoadPhase(string phaseName)
        {
            if (string.IsNullOrEmpty(phaseName))
                return false;

            return string.Equals(phaseName, "Deserialize", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phaseName, "PrefabReferences", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phaseName, "PrefabUpdate", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phaseName, "LoadSimulation", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phaseName, "ApplyPrefabs", StringComparison.OrdinalIgnoreCase);
        }

        public static string FormatShortTypeName(string fullTypeName)
        {
            if (string.IsNullOrEmpty(fullTypeName))
                return string.Empty;

            int genOpen = fullTypeName.IndexOf("[[", StringComparison.Ordinal);
            if (genOpen > 0)
            {
                string basePart = fullTypeName.Substring(0, genOpen);
                int tick = basePart.IndexOf('`');
                if (tick >= 0)
                    basePart = basePart.Substring(0, tick);

                string shortBase = ExtractSimpleName(basePart);
                int genClose = FindMatchingDoubleBracket(fullTypeName, genOpen);
                if (genClose > genOpen + 2)
                {
                    // Keep each argument's outer [...] wrapper so SplitGenericArgs handles single-arg generics cleanly.
                    string argsContent = fullTypeName.Substring(genOpen + 1, genClose - genOpen);
                    List<string> args = SplitGenericArgs(argsContent);
                    var formattedArgs = new string[args.Count];
                    for (int i = 0; i < args.Count; i++)
                    {
                        string argType = ExtractAssemblyQualifiedTypeName(args[i]);
                        formattedArgs[i] = FormatShortTypeName(argType);
                    }
                    return shortBase + "<" + string.Join(", ", formattedArgs) + ">";
                }
                return shortBase;
            }

            string clean = ExtractAssemblyQualifiedTypeName(fullTypeName);
            return ExtractSimpleName(clean);
        }

        private static string ExtractSimpleName(string typeName)
        {
            if (string.IsNullOrEmpty(typeName))
                return string.Empty;

            int dot = typeName.LastIndexOf('.');
            string name = (dot >= 0 && dot + 1 < typeName.Length) ? typeName.Substring(dot + 1) : typeName;
            int tick = name.IndexOf('`');
            if (tick > 0)
                name = name.Substring(0, tick);
            return name.Replace('+', '.');
        }

        private static string ExtractAssemblyQualifiedTypeName(string entry)
        {
            if (string.IsNullOrEmpty(entry))
                return string.Empty;

            int depth = 0;
            for (int i = 0; i < entry.Length; i++)
            {
                char c = entry[i];
                if (c == '[') depth++;
                else if (c == ']' && depth > 0) depth--;
                else if (c == ',' && depth == 0)
                    return entry.Substring(0, i).Trim();
            }
            return entry.Trim();
        }

        private static int FindMatchingDoubleBracket(string s, int openIdx)
        {
            int depth = 0;
            for (int i = openIdx; i < s.Length; i++)
            {
                if (s[i] == '[') depth++;
                else if (s[i] == ']')
                {
                    depth--;
                    if (depth == 0)
                        return i - 1 >= openIdx + 2 && s[i - 1] == ']' ? i - 1 : i;
                }
            }
            return -1;
        }

        private static List<string> SplitGenericArgs(string content)
        {
            var result = new List<string>(2);
            int i = 0;
            while (i < content.Length)
            {
                while (i < content.Length && (content[i] == ' ' || content[i] == ','))
                    i++;
                if (i >= content.Length)
                    break;

                if (content[i] == '[')
                {
                    int start = i + 1;
                    int depth = 1;
                    i++;
                    while (i < content.Length && depth > 0)
                    {
                        if (content[i] == '[') depth++;
                        else if (content[i] == ']') depth--;
                        i++;
                    }
                    int len = (i - 1) - start;
                    if (len > 0)
                        result.Add(content.Substring(start, len));
                }
                else
                {
                    int start = i;
                    int depth = 0;
                    while (i < content.Length)
                    {
                        if (content[i] == '[') depth++;
                        else if (content[i] == ']' && depth > 0) depth--;
                        else if (content[i] == ',' && depth == 0) break;
                        i++;
                    }
                    if (i > start)
                        result.Add(content.Substring(start, i - start).Trim());
                }
            }
            return result;
        }

        public int RegisterKey(string fullTypeName, string assemblyName, string phaseName)
        {
            lock (_sync)
            {
                string shortName = FormatShortTypeName(fullTypeName);

                var slot = new Slot
                {
                    FullTypeName = fullTypeName ?? string.Empty,
                    ShortName = shortName ?? string.Empty,
                    AssemblyName = assemblyName ?? string.Empty,
                    PhaseName = phaseName ?? string.Empty,
                    IsModSystem = ClassifyIsModSystem(assemblyName)
                };
                int index = _slots.Count;
                _slots.Add(slot);
                return index;
            }
        }

        private readonly Dictionary<string, Slot> _phaseSlots = new Dictionary<string, Slot>(StringComparer.Ordinal);

        /// <summary>
        /// Lock-free, zero-allocation hot path for Standard/Full phase timing keyed by enum integer ID.
        /// </summary>
        public void RecordPhaseById(int phaseId, string phaseName, double durationMs)
        {
            if (phaseId < 0 || phaseId >= MaxIndexedPhases || durationMs < 0.0 || double.IsNaN(durationMs) || double.IsInfinity(durationMs))
                return;

            Slot slot = _indexedPhaseSlots[phaseId];
            if (slot == null)
            {
                lock (_sync)
                {
                    slot = _indexedPhaseSlots[phaseId];
                    if (slot == null)
                    {
                        string safeName = string.IsNullOrEmpty(phaseName) ? ("Phase_" + phaseId) : phaseName;
                        slot = new Slot
                        {
                            FullTypeName = safeName,
                            ShortName = safeName,
                            AssemblyName = "Game",
                            PhaseName = safeName,
                            IsModSystem = false
                        };
                        _indexedPhaseSlots[phaseId] = slot;
                        if (phaseId > _maxIndexedPhase)
                            _maxIndexedPhase = phaseId;
                    }
                }
            }

            int idx = slot.WriteIndex;
            slot.Samples[idx] = durationMs;
            idx++;
            if (idx >= SampleCapacity)
                idx = 0;
            slot.WriteIndex = idx;
            if (slot.Count < SampleCapacity)
                slot.Count++;
            slot.LastMs = durationMs;
            if (durationMs > slot.MaxMs)
                slot.MaxMs = durationMs;
        }

        public void RecordPhaseOnly(string phaseName, double durationMs)
        {
            if (string.IsNullOrEmpty(phaseName) || durationMs < 0.0 || double.IsNaN(durationMs) || double.IsInfinity(durationMs))
                return;

            lock (_sync)
            {
                if (!_phaseSlots.TryGetValue(phaseName, out Slot slot))
                {
                    slot = new Slot
                    {
                        FullTypeName = phaseName,
                        ShortName = phaseName,
                        AssemblyName = "Game",
                        PhaseName = phaseName,
                        IsModSystem = false
                    };
                    _phaseSlots[phaseName] = slot;
                }
                slot.Samples[slot.WriteIndex] = durationMs;
                slot.WriteIndex++;
                if (slot.WriteIndex >= SampleCapacity)
                    slot.WriteIndex = 0;
                if (slot.Count < SampleCapacity)
                    slot.Count++;
                slot.LastMs = durationMs;
                if (durationMs > slot.MaxMs)
                    slot.MaxMs = durationMs;
            }
        }

        public void Record(int keyIndex, double durationMs, double spikeThresholdMs)
        {
            if (durationMs < 0.0 || double.IsNaN(durationMs) || double.IsInfinity(durationMs))
                return;

            lock (_sync)
            {
                if (keyIndex < 0 || keyIndex >= _slots.Count)
                    return;

                Slot slot = _slots[keyIndex];
                slot.Samples[slot.WriteIndex] = durationMs;
                slot.WriteIndex++;
                if (slot.WriteIndex >= SampleCapacity)
                    slot.WriteIndex = 0;
                if (slot.Count < SampleCapacity)
                    slot.Count++;

                slot.LastMs = durationMs;
                if (durationMs > slot.MaxMs)
                    slot.MaxMs = durationMs;

                if (spikeThresholdMs > 0.0 && durationMs >= spikeThresholdMs)
                {
                    slot.SpikeCount++;
                    _totalSpikes++;
                }
            }
        }

        public void Reset()
        {
            lock (_sync)
            {
                for (int i = 0; i < _slots.Count; i++)
                {
                    Slot slot = _slots[i];
                    Array.Clear(slot.Samples, 0, slot.Samples.Length);
                    slot.WriteIndex = 0;
                    slot.Count = 0;
                    slot.MaxMs = 0.0;
                    slot.LastMs = 0.0;
                    slot.SpikeCount = 0;
                }
                for (int i = 0; i <= _maxIndexedPhase; i++)
                {
                    Slot slot = _indexedPhaseSlots[i];
                    if (slot == null) continue;
                    Array.Clear(slot.Samples, 0, slot.Samples.Length);
                    slot.WriteIndex = 0;
                    slot.Count = 0;
                    slot.MaxMs = 0.0;
                    slot.LastMs = 0.0;
                    slot.SpikeCount = 0;
                }
                foreach (var kv in _phaseSlots)
                {
                    Slot slot = kv.Value;
                    Array.Clear(slot.Samples, 0, slot.Samples.Length);
                    slot.WriteIndex = 0;
                    slot.Count = 0;
                    slot.MaxMs = 0.0;
                    slot.LastMs = 0.0;
                    slot.SpikeCount = 0;
                }
                _totalSpikes = 0;
            }
        }

        public ProfilerSnapshot BuildSnapshot(int maxVanilla, int maxMods, int maxLoad = 15)
        {
            lock (_sync)
            {
                var vanilla = new List<SystemProfileEntry>(64);
                var mods = new List<SystemProfileEntry>(32);
                var loadSystems = new List<SystemProfileEntry>(32);
                var phaseMap = new Dictionary<string, PhaseProfileSummary>(StringComparer.Ordinal);
                var loadPhaseMap = new Dictionary<string, PhaseProfileSummary>(StringComparer.Ordinal);
                int tracked = 0;

                for (int i = 0; i < _slots.Count; i++)
                {
                    Slot slot = _slots[i];
                    if (slot.Count == 0)
                        continue;

                    tracked++;
                    double sum = 0.0;
                    for (int s = 0; s < slot.Count; s++)
                    {
                        double v = slot.Samples[s];
                        sum += v;
                        _sortBuffer[s] = v;
                    }
                    double avg = sum / slot.Count;
                    Array.Sort(_sortBuffer, 0, slot.Count);
                    int p95Idx = (int)Math.Ceiling(slot.Count * 0.95) - 1;
                    if (p95Idx < 0) p95Idx = 0;
                    if (p95Idx >= slot.Count) p95Idx = slot.Count - 1;
                    double p95 = _sortBuffer[p95Idx];

                    var entry = new SystemProfileEntry
                    {
                        FullTypeName = slot.FullTypeName,
                        ShortName = slot.ShortName,
                        AssemblyName = slot.AssemblyName,
                        PhaseName = slot.PhaseName,
                        IsModSystem = slot.IsModSystem,
                        SampleCount = slot.Count,
                        AvgMs = avg,
                        P95Ms = p95,
                        MaxMs = slot.MaxMs,
                        SpikeCount = slot.SpikeCount,
                        LastMs = slot.LastMs
                    };

                    if (IsLoadPhase(slot.PhaseName))
                    {
                        loadSystems.Add(entry);
                        if (!loadPhaseMap.TryGetValue(slot.PhaseName, out PhaseProfileSummary loadSummary))
                        {
                            loadSummary = new PhaseProfileSummary { PhaseName = slot.PhaseName };
                            loadPhaseMap[slot.PhaseName] = loadSummary;
                        }
                        loadSummary.TotalAvgMs += avg;
                        loadSummary.SystemCount++;
                        continue;
                    }

                    if (slot.IsModSystem)
                        mods.Add(entry);
                    else
                        vanilla.Add(entry);

                    if (!phaseMap.TryGetValue(slot.PhaseName, out PhaseProfileSummary summary))
                    {
                        summary = new PhaseProfileSummary { PhaseName = slot.PhaseName };
                        phaseMap[slot.PhaseName] = summary;
                    }
                    summary.TotalAvgMs += avg;
                    summary.SystemCount++;
                }

                vanilla.Sort(CompareByAvgDesc);
                mods.Sort(CompareByAvgDesc);
                loadSystems.Sort(CompareByAvgDesc);

                if (maxVanilla > 0 && vanilla.Count > maxVanilla)
                    vanilla.RemoveRange(maxVanilla, vanilla.Count - maxVanilla);
                if (maxMods > 0 && mods.Count > maxMods)
                    mods.RemoveRange(maxMods, mods.Count - maxMods);
                if (maxLoad > 0 && loadSystems.Count > maxLoad)
                    loadSystems.RemoveRange(maxLoad, loadSystems.Count - maxLoad);

                if (phaseMap.Count == 0)
                {
                    for (int i = 0; i <= _maxIndexedPhase; i++)
                    {
                        Slot ps = _indexedPhaseSlots[i];
                        if (ps == null || ps.Count == 0) continue;
                        double psum = 0.0;
                        for (int s = 0; s < ps.Count; s++) psum += ps.Samples[s];
                        double pavg = psum / ps.Count;
                        var pTarget = IsLoadPhase(ps.PhaseName) ? loadPhaseMap : phaseMap;
                        pTarget[ps.PhaseName] = new PhaseProfileSummary
                        {
                            PhaseName = ps.PhaseName,
                            TotalAvgMs = pavg,
                            SystemCount = 0
                        };
                    }

                    foreach (var kv in _phaseSlots)
                    {
                        Slot ps = kv.Value;
                        if (ps.Count == 0) continue;
                        var pTarget = IsLoadPhase(ps.PhaseName) ? loadPhaseMap : phaseMap;
                        if (pTarget.ContainsKey(ps.PhaseName)) continue;
                        double psum = 0.0;
                        for (int s = 0; s < ps.Count; s++) psum += ps.Samples[s];
                        double pavg = psum / ps.Count;
                        pTarget[ps.PhaseName] = new PhaseProfileSummary
                        {
                            PhaseName = ps.PhaseName,
                            TotalAvgMs = pavg,
                            SystemCount = 0
                        };
                    }
                }

                var phases = new List<PhaseProfileSummary>(phaseMap.Values);
                phases.Sort(ComparePhaseDesc);
                var loadPhases = new List<PhaseProfileSummary>(loadPhaseMap.Values);
                loadPhases.Sort(ComparePhaseDesc);

                return new ProfilerSnapshot
                {
                    TopVanilla = vanilla,
                    TopMods = mods,
                    TopLoadSystems = loadSystems,
                    PhaseTotals = phases,
                    LoadPhaseTotals = loadPhases,
                    TotalSpikes = _totalSpikes,
                    TrackedSystemCount = tracked
                };
            }
        }

        private static int CompareByAvgDesc(SystemProfileEntry a, SystemProfileEntry b)
        {
            int c = b.AvgMs.CompareTo(a.AvgMs);
            if (c != 0) return c;
            return b.P95Ms.CompareTo(a.P95Ms);
        }

        private static int ComparePhaseDesc(PhaseProfileSummary a, PhaseProfileSummary b)
        {
            return b.TotalAvgMs.CompareTo(a.TotalAvgMs);
        }
    }

    public struct FrameStatsSummary
    {
        public int SampleCount;
        public float AvgFps;
        public float OnePercentLowFps;
        public float MedianFrameMs;
        public float P99FrameMs;
        public float AvgCpuMainMs;
        public float AvgCpuGameMs;
        public float AvgCpuRenderMs;
        public float AvgGpuMs;
        public float GpuBoundPercent;
        public int SpikeCount;
    }

    public sealed class FrameStatsRingBuffer
    {
        public delegate bool TryReduceFrameStatsDelegate(
            float[] cpuMain,
            float[] cpuGame,
            float[] cpuRender,
            float[] gpu,
            float[] delta,
            int count,
            out float sumMain,
            out float sumGame,
            out float sumRender,
            out float sumGpu,
            out float sumDelta,
            out int gpuBound);

        public static TryReduceFrameStatsDelegate NativeReducer;

        private const int Capacity = 240;
        private const double SortIntervalSec = 0.25;

        private readonly float[] _cpuMain = new float[Capacity];
        private readonly float[] _cpuGame = new float[Capacity];
        private readonly float[] _cpuRender = new float[Capacity];
        private readonly float[] _gpu = new float[Capacity];
        private readonly float[] _frameDelta = new float[Capacity];
        private readonly float[] _sortBuffer = new float[Capacity];

        private double _sumMain;
        private double _sumGame;
        private double _sumRender;
        private double _sumGpu;
        private double _sumDelta;
        private int _gpuBoundCount;

        private double _lastSortTimeSec = -10.0;
        private float _cachedMedianMs;
        private float _cachedP99Ms;
        private int _sortCountSinceReset;

        private int _writeIndex;
        private int _count;
        private int _totalSpikes;

        public float CachedMedianFrameMs => _cachedMedianMs;
        public float CachedP99FrameMs => _cachedP99Ms;
        public int SortCount => _sortCountSinceReset;

        public void Reset()
        {
            _writeIndex = 0;
            _count = 0;
            _totalSpikes = 0;
            _sumMain = 0.0;
            _sumGame = 0.0;
            _sumRender = 0.0;
            _sumGpu = 0.0;
            _sumDelta = 0.0;
            _gpuBoundCount = 0;
            _lastSortTimeSec = -10.0;
            _cachedMedianMs = 0f;
            _cachedP99Ms = 0f;
            _sortCountSinceReset = 0;
        }

        public void Push(float cpuMainMs, float cpuGameMs, float cpuRenderMs, float gpuMs, float deltaMs)
        {
            if (deltaMs <= 0f || float.IsNaN(deltaMs) || float.IsInfinity(deltaMs))
                return;

            float safeMain = Math.Max(0f, cpuMainMs);
            float safeGame = Math.Max(0f, cpuGameMs);
            float safeRender = Math.Max(0f, cpuRenderMs);
            float safeGpu = Math.Max(0f, gpuMs);

            if (_count == Capacity)
            {
                _sumMain -= _cpuMain[_writeIndex];
                _sumGame -= _cpuGame[_writeIndex];
                _sumRender -= _cpuRender[_writeIndex];
                _sumGpu -= _gpu[_writeIndex];
                _sumDelta -= _frameDelta[_writeIndex];
                if (_gpu[_writeIndex] > _cpuMain[_writeIndex])
                    _gpuBoundCount--;
            }

            _cpuMain[_writeIndex] = safeMain;
            _cpuGame[_writeIndex] = safeGame;
            _cpuRender[_writeIndex] = safeRender;
            _gpu[_writeIndex] = safeGpu;
            _frameDelta[_writeIndex] = deltaMs;

            _sumMain += safeMain;
            _sumGame += safeGame;
            _sumRender += safeRender;
            _sumGpu += safeGpu;
            _sumDelta += deltaMs;
            if (safeGpu > safeMain)
                _gpuBoundCount++;

            _writeIndex++;
            if (_writeIndex >= Capacity)
                _writeIndex = 0;
            if (_count < Capacity)
                _count++;

            if (deltaMs >= 50f)
                _totalSpikes++;
        }

        public FrameStatsSummary GetSummary()
        {
            return GetSummary(0.0, true);
        }

        public FrameStatsSummary GetSummary(double nowSec, bool forceSort)
        {
            if (_count == 0)
            {
                return default(FrameStatsSummary);
            }

            bool needSort = forceSort || _cachedP99Ms <= 0f || (nowSec - _lastSortTimeSec) >= SortIntervalSec;
            double sumMain = _sumMain;
            double sumGame = _sumGame;
            double sumRender = _sumRender;
            double sumGpu = _sumGpu;
            double sumDelta = _sumDelta;
            int gpuBound = _gpuBoundCount;

            if (needSort)
            {
                TryReduceFrameStatsDelegate reducer = NativeReducer;
                if (reducer != null && _count >= 16 &&
                    reducer(_cpuMain, _cpuGame, _cpuRender, _gpu, _frameDelta, _count,
                        out float nMain, out float nGame, out float nRender, out float nGpu, out float nDelta, out int nGpuBound))
                {
                    sumMain = nMain;
                    sumGame = nGame;
                    sumRender = nRender;
                    sumGpu = nGpu;
                    sumDelta = nDelta;
                    gpuBound = nGpuBound;
                    _sumMain = nMain;
                    _sumGame = nGame;
                    _sumRender = nRender;
                    _sumGpu = nGpu;
                    _sumDelta = nDelta;
                    _gpuBoundCount = nGpuBound;
                }

                Array.Copy(_frameDelta, 0, _sortBuffer, 0, _count);
                Array.Sort(_sortBuffer, 0, _count);

                int p50Idx = _count / 2;
                int p99Idx = (int)Math.Floor(_count * 0.99);
                if (p99Idx < 0) p99Idx = 0;
                if (p99Idx >= _count) p99Idx = _count - 1;

                _cachedMedianMs = _sortBuffer[p50Idx];
                _cachedP99Ms = _sortBuffer[p99Idx];
                _lastSortTimeSec = nowSec;
                _sortCountSinceReset++;
            }

            if (sumDelta < 0.0) sumDelta = 0.0;
            if (sumMain < 0.0) sumMain = 0.0;
            if (sumGame < 0.0) sumGame = 0.0;
            if (sumRender < 0.0) sumRender = 0.0;
            if (sumGpu < 0.0) sumGpu = 0.0;
            if (gpuBound < 0) gpuBound = 0;

            float avgDelta = (float)(sumDelta / _count);
            float p99Delta = _cachedP99Ms > 0.001f ? _cachedP99Ms : avgDelta;

            return new FrameStatsSummary
            {
                SampleCount = _count,
                AvgFps = avgDelta > 0.001f ? 1000f / avgDelta : 0f,
                OnePercentLowFps = p99Delta > 0.001f ? 1000f / p99Delta : 0f,
                MedianFrameMs = _cachedMedianMs,
                P99FrameMs = p99Delta,
                AvgCpuMainMs = (float)(sumMain / _count),
                AvgCpuGameMs = (float)(sumGame / _count),
                AvgCpuRenderMs = (float)(sumRender / _count),
                AvgGpuMs = (float)(sumGpu / _count),
                GpuBoundPercent = (100f * gpuBound) / _count,
                SpikeCount = _totalSpikes
            };
        }
    }
}
