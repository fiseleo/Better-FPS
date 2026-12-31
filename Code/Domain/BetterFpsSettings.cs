using System;
using BetterFPS.Domain;
using BetterFPS.Infrastructure;
using Colossal.IO.AssetDatabase;
using Game.Modding;
using Game.Settings;
using Game.UI.Widgets;

namespace BetterFPS
{
    [FileLocation("BetterFPS")]
    [SettingsUITabOrder(
        TabGeneral,
        TabRendering,
        TabShadows,
        TabGovernor,
        TabMemorySim,
        TabProfiler)]
    public sealed class BetterFpsSettings : ModSetting
    {
        public const string TabGeneral = "General";
        public const string TabRendering = "Rendering";
        public const string TabShadows = "Shadows";
        public const string TabGovernor = "Governor";
        public const string TabMemorySim = "MemoryAndSimulation";
        public const string TabProfiler = "Profiler";

        private bool _applyingPreset;

        public static Action OnApplyRecommendedDlssRequested;
        public static Action OnApplyHq100FpsRequested;
        public static Action OnApply100FpsTurboRequested;
        public static Action OnExportProfilerReportRequested;
        public static Action OnResetProfilerRequested;

        // ===== GENERAL =====
        [SettingsUISection(TabGeneral, "General")]
        [SettingsUIDropdown(typeof(BetterFpsSettings), nameof(GetLanguageOptions))]
        [SettingsUISetter(typeof(BetterFpsSettings), nameof(OnCurrentLocaleSet))]
        public string CurrentLocale { get; set; }

        [SettingsUISection(TabGeneral, "General")]
        public bool EnableMod { get; set; }

        [SettingsUISection(TabGeneral, "General")]
        [SettingsUISetter(typeof(BetterFpsSettings), nameof(OnActivePresetSet))]
        public PerformancePreset ActivePreset { get; set; }

        [SettingsUISection(TabGeneral, "General")]
        public bool ShowHudOverlay { get; set; }

        [SettingsUISection(TabGeneral, "General")]
        public bool DisableVSync { get; set; }

        [SettingsUISection(TabGeneral, "General")]
        public UpscalerQualityChoice PreferredUpscalerQuality { get; set; }

        [SettingsUISection(TabGeneral, "General")]
        [SettingsUIButton]
        public bool ApplyRecommendedDlssButton
        {
            set { OnApplyRecommendedDlssRequested?.Invoke(); }
        }

        [SettingsUISection(TabGeneral, "General")]
        [SettingsUIButton]
        public bool ApplyHq100FpsButton
        {
            set { OnApplyHq100FpsRequested?.Invoke(); }
        }

        [SettingsUISection(TabGeneral, "General")]
        [SettingsUIButton]
        public bool Apply100FpsTurboButton
        {
            set { OnApply100FpsTurboRequested?.Invoke(); }
        }

        // ===== RENDERING =====
        [SettingsUISection(TabRendering, "Rendering")]
        public ShaderQualityTier ShaderQualityTier { get; set; }

        [SettingsUISection(TabRendering, "Rendering")]
        public bool ForceDisableLodCrossFade { get; set; }

        [SettingsUISection(TabRendering, "Rendering")]
        [SettingsUISlider(min = 0.25f, max = 1.25f, step = 0.01f, unit = "percentage", scalarMultiplier = 100f)]
        public float LodScaleMultiplier { get; set; }

        [SettingsUISection(TabRendering, "Rendering")]
        [SettingsUISlider(min = 0.0f, max = 0.60f, step = 0.02f, unit = "percentage", scalarMultiplier = 100f)]
        public float ZoomOutLodTaper { get; set; }

        [SettingsUISection(TabRendering, "Rendering")]
        [SettingsUISlider(min = 0.0f, max = 0.40f, step = 0.02f, unit = "percentage", scalarMultiplier = 100f)]
        public float CameraMotionLodDip { get; set; }

        [SettingsUISection(TabRendering, "Rendering")]
        [SettingsUISlider(min = 512f, max = 8192f, step = 256f, unit = "integer")]
        public int MaxLightCountOverride { get; set; }

        [SettingsUISection(TabRendering, "Rendering")]
        public bool SmartDisableMotionVectors { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool OverridePostProcessing { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool DisableVolumetricClouds { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool DisableVolumetricCloudShadows { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        [SettingsUISlider(min = 0.0f, max = 1.0f, step = 0.02f, unit = "percentage", scalarMultiplier = 100f)]
        public float VolumetricFogBudget { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool DisableSsao { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool SsaoHalfResolution { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        [SettingsUISlider(min = 2f, max = 16f, step = 1f, unit = "integer")]
        public int SsaoStepCount { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool DisableSsr { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        [SettingsUISlider(min = 4f, max = 64f, step = 4f, unit = "integer")]
        public int SsrMaxRaySteps { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool DisableTransparentSsr { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool DisableDepthOfField { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool DisableMotionBlur { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool OverrideTerrainTessellation { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        [SettingsUISlider(min = 2f, max = 5f, step = 1f, unit = "integer")]
        public int TerrainFinalTessellation { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        [SettingsUISlider(min = 12f, max = 64f, step = 4f, unit = "integer")]
        public int TerrainTargetPatchSize { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool DisableWaterFlow { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        [SettingsUISlider(min = 0.0f, max = 10.0f, step = 0.5f, unit = "floatSingleFraction")]
        public float WaterMaxTessellation { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool DisableFoliageVfx { get; set; }

        [SettingsUISection(TabRendering, "PostFX")]
        public bool DisableOutlinesMsaa { get; set; }

        // ===== SHADOWS =====
        [SettingsUISection(TabShadows, "Shadows")]
        public bool DisableShadows { get; set; }

        [SettingsUISection(TabShadows, "Shadows")]
        [SettingsUISlider(min = 0f, max = 4096f, step = 512f, unit = "integer")]
        public int ShadowResolutionOverride { get; set; }

        [SettingsUISection(TabShadows, "Shadows")]
        [SettingsUISlider(min = 1f, max = 4f, step = 1f, unit = "integer")]
        public int CascadeShadowSplitCount { get; set; }

        [SettingsUISection(TabShadows, "Shadows")]
        [SettingsUISlider(min = 0.20f, max = 1.00f, step = 0.02f, unit = "percentage", scalarMultiplier = 100f)]
        public float ShadowDistanceScale { get; set; }

        [SettingsUISection(TabShadows, "Shadows")]
        [SettingsUISlider(min = 0f, max = 3f, step = 1f, unit = "integer")]
        public int ShadowLodBias { get; set; }

        [SettingsUISection(TabShadows, "Shadows")]
        public bool FixShadowCullingResolutionBug { get; set; }

        [SettingsUISection(TabShadows, "Shadows")]
        [SettingsUISlider(min = 1.0f, max = 4.0f, step = 0.05f, unit = "floatSingleFraction")]
        public float ShadowCullingMultiplier { get; set; }

        [SettingsUISection(TabShadows, "Shadows")]
        [SettingsUISlider(min = 0.0f, max = 2.0f, step = 0.05f, unit = "floatSingleFraction")]
        public float AltitudeShadowCullingBoost { get; set; }

        [SettingsUISection(TabShadows, "Shadows")]
        public bool DisableTerrainCastShadows { get; set; }

        // ===== GOVERNOR =====
        [SettingsUISection(TabGovernor, "Governor")]
        public bool EnableAdaptiveGovernor { get; set; }

        [SettingsUISection(TabGovernor, "Governor")]
        [SettingsUISlider(min = 30f, max = 165f, step = 5f, unit = "integer")]
        public int TargetFps { get; set; }

        [SettingsUISection(TabGovernor, "Governor")]
        [SettingsUISlider(min = 0.12f, max = 0.70f, step = 0.01f, unit = "percentage", scalarMultiplier = 100f)]
        public float GovernorMinLod { get; set; }

        [SettingsUISection(TabGovernor, "Governor")]
        [SettingsUISlider(min = 0.20f, max = 0.70f, step = 0.01f, unit = "percentage", scalarMultiplier = 100f)]
        public float GovernorMinShadowDistanceScale { get; set; }

        [SettingsUISection(TabGovernor, "Governor")]
        public bool GovernorAllowSimPreferenceSwitch { get; set; }

        // ===== MEMORY & SIMULATION =====
        [SettingsUISection(TabMemorySim, "Memory")]
        public MemoryOptimizationMode MemoryMode { get; set; }

        [SettingsUISection(TabMemorySim, "Memory")]
        public bool EnableVramMeshGuard { get; set; }

        [SettingsUISection(TabMemorySim, "Memory")]
        public bool StrictMeshMemoryBudget { get; set; }

        [SettingsUISection(TabMemorySim, "Memory")]
        [SettingsUISlider(min = 256f, max = 3072f, step = 64f, unit = "dataMegabytes")]
        public int MeshMemoryBudgetMb { get; set; }

        [SettingsUISection(TabMemorySim, "Memory")]
        public bool EnableIncrementalGcTuning { get; set; }

        [SettingsUISection(TabMemorySim, "Memory")]
        [SettingsUISlider(min = 0.5f, max = 4.0f, step = 0.25f, unit = "floatSingleFraction")]
        public float IncrementalGcTimeSliceMs { get; set; }

        [SettingsUISection(TabMemorySim, "Memory")]
        public bool EnableAdaptiveIncrementalGc { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        public bool EnableLateGameSimThrottler { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        [SettingsUISlider(min = 1f, max = 5f, step = 2f, unit = "integer")]
        public int LateGameSimStride { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        public bool EnableHalfRateAuxRender { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        public bool EnableAvx2SimKernels { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        public bool EnableVanillaUiThrottling { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        [SettingsUISlider(min = 0f, max = 4f, step = 1f, unit = "integer")]
        public int JobWorkerReserveThreads { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        public bool DecoupleSimForHighFps { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        [SettingsUISlider(min = 1f, max = 6f, step = 1f, unit = "integer")]
        public int SimPacerMaxInterval { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        [SettingsUISlider(min = 1f, max = 8f, step = 1f, unit = "integer")]
        public int WaterGpuSimInterval { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        public bool PauseWaterGpuSimWhenPaused { get; set; }

        [SettingsUISection(TabMemorySim, "Simulation")]
        public bool ThrottleNonCriticalVisualSystems { get; set; }

        // ===== PROFILER =====
        [SettingsUISection(TabProfiler, "Profiler")]
        [SettingsUISetter(typeof(BetterFpsSettings), nameof(OnProfilerModeSet))]
        public ProfilerMode ActiveProfilerMode { get; set; }

        [SettingsUISection(TabProfiler, "Profiler")]
        [SettingsUISetter(typeof(BetterFpsSettings), nameof(OnEnableLiveProfilerSet))]
        public bool EnableLiveProfiler { get; set; }

        [SettingsUISection(TabProfiler, "Profiler")]
        [SettingsUISlider(min = 2.0f, max = 20.0f, step = 0.5f, unit = "floatSingleFraction")]
        public float ProfilerSpikeThresholdMs { get; set; }

        [SettingsUISection(TabProfiler, "Profiler")]
        [SettingsUIButton]
        public bool ExportProfilerReportButton
        {
            set { OnExportProfilerReportRequested?.Invoke(); }
        }

        [SettingsUISection(TabProfiler, "Profiler")]
        [SettingsUIButton]
        public bool ResetProfilerButton
        {
            set { OnResetProfilerRequested?.Invoke(); }
        }

        public BetterFpsSettings(IMod mod) : base(mod)
        {
            SetDefaults();
        }

        public override void SetDefaults()
        {
            CurrentLocale = ResolveDefaultLocale();
            EnableMod = true;
            ShowHudOverlay = true;
            ActiveProfilerMode = ProfilerMode.Standard;
            EnableLiveProfiler = false;
            ProfilerSpikeThresholdMs = 5.0f;

            int vramMb = 12288;
            try
            {
                int detected = UnityEngine.SystemInfo.graphicsMemorySize;
                if (detected > 512) vramMb = detected;
            }
            catch
            {
            }
            MeshMemoryBudgetMb = MemoryGuardCore.GetRecommendedMeshBudgetMb(vramMb);

            ApplyPreset(PerformancePreset.HighQuality100Fps);
        }

        public void ApplyPreset(PerformancePreset preset)
        {
            if (preset == PerformancePreset.Custom)
            {
                ActivePreset = PerformancePreset.Custom;
                return;
            }

            _applyingPreset = true;
            try
            {
                PresetProfile p = PresetCatalog.GetPreset(preset);
                ActivePreset = p.Preset;
                ShaderQualityTier = p.ShaderQualityTier;
                ForceDisableLodCrossFade = p.ForceDisableLodCrossFade;
                LodScaleMultiplier = p.LodScaleMultiplier;
                ZoomOutLodTaper = p.ZoomOutLodTaper;
                CameraMotionLodDip = p.CameraMotionLodDip;
                MaxLightCountOverride = p.MaxLightCountOverride;
                SmartDisableMotionVectors = p.SmartDisableMotionVectors;
                OverridePostProcessing = p.OverridePostProcessing;
                DisableVolumetricClouds = p.DisableVolumetricClouds;
                DisableVolumetricCloudShadows = p.DisableVolumetricCloudShadows;
                VolumetricFogBudget = p.VolumetricFogBudget;
                DisableSsao = p.DisableSsao;
                SsaoHalfResolution = p.SsaoHalfResolution;
                SsaoStepCount = p.SsaoStepCount;
                DisableSsr = p.DisableSsr;
                SsrMaxRaySteps = p.SsrMaxRaySteps;
                DisableTransparentSsr = p.DisableTransparentSsr;
                DisableDepthOfField = p.DisableDepthOfField;
                DisableMotionBlur = p.DisableMotionBlur;
                OverrideTerrainTessellation = p.OverrideTerrainTessellation;
                TerrainFinalTessellation = p.TerrainFinalTessellation;
                TerrainTargetPatchSize = p.TerrainTargetPatchSize;
                DisableWaterFlow = p.DisableWaterFlow;
                WaterMaxTessellation = p.WaterMaxTessellation;
                DisableFoliageVfx = p.DisableFoliageVfx;
                DisableOutlinesMsaa = p.DisableOutlinesMsaa;
                DisableShadows = p.DisableShadows;
                ShadowResolutionOverride = p.ShadowResolutionOverride;
                CascadeShadowSplitCount = p.CascadeShadowSplitCount;
                ShadowDistanceScale = p.ShadowDistanceScale;
                ShadowLodBias = p.ShadowLodBias;
                FixShadowCullingResolutionBug = p.FixShadowCullingResolutionBug;
                ShadowCullingMultiplier = p.ShadowCullingMultiplier;
                AltitudeShadowCullingBoost = p.AltitudeShadowCullingBoost;
                DisableTerrainCastShadows = p.DisableTerrainCastShadows;
                DecoupleSimForHighFps = p.DecoupleSimForHighFps;
                SimPacerMaxInterval = p.SimPacerMaxInterval;
                EnableLateGameSimThrottler = p.EnableLateGameSimThrottler;
                LateGameSimStride = p.LateGameSimStride;
                EnableHalfRateAuxRender = p.EnableHalfRateAuxRender;
                EnableAvx2SimKernels = p.EnableAvx2SimKernels;
                EnableVanillaUiThrottling = p.EnableVanillaUiThrottling;
                JobWorkerReserveThreads = p.JobWorkerReserveThreads;
                WaterGpuSimInterval = p.WaterGpuSimInterval;
                PauseWaterGpuSimWhenPaused = p.PauseWaterGpuSimWhenPaused;
                ThrottleNonCriticalVisualSystems = p.ThrottleNonCriticalVisualSystems;
                DisableVSync = p.DisableVSync;
                PreferredUpscalerQuality = p.PreferredUpscalerQuality;
                EnableAdaptiveGovernor = p.EnableAdaptiveGovernor;
                TargetFps = p.TargetFps;
                GovernorMinLod = p.GovernorMinLod;
                GovernorMinShadowDistanceScale = p.GovernorMinShadowDistanceScale;
                GovernorAllowSimPreferenceSwitch = p.GovernorAllowSimPreferenceSwitch;
                EnableVramMeshGuard = p.EnableVramMeshGuard;
                StrictMeshMemoryBudget = p.StrictMeshMemoryBudget;
                EnableIncrementalGcTuning = p.EnableIncrementalGcTuning;
                IncrementalGcTimeSliceMs = p.IncrementalGcTimeSliceMs;
                MemoryMode = p.MemoryMode;
                EnableAdaptiveIncrementalGc = p.EnableAdaptiveIncrementalGc;
            }
            finally
            {
                _applyingPreset = false;
            }
        }

        public void OnCurrentLocaleSet(string value)
        {
            CurrentLocale = LocalizationCatalog.NormalizeLocale(value);
            Mod.SetCurrentLocale(CurrentLocale);
        }

        private static string ResolveDefaultLocale()
        {
            try
            {
                string activeLocale = Game.SceneFlow.GameManager.instance?.localizationManager?.activeLocaleId;
                return LocalizationCatalog.NormalizeLocale(activeLocale);
            }
            catch
            {
                return "en-US";
            }
        }

        public void OnActivePresetSet(PerformancePreset value)
        {
            if (_applyingPreset) return;
            ApplyPreset(value);
        }

        public void OnProfilerModeSet(ProfilerMode value)
        {
            ActiveProfilerMode = value;
            EnableLiveProfiler = value == ProfilerMode.Full;
        }

        public void OnEnableLiveProfilerSet(bool value)
        {
            EnableLiveProfiler = value;
            if (value)
                ActiveProfilerMode = ProfilerMode.Full;
            else if (ActiveProfilerMode == ProfilerMode.Full)
                ActiveProfilerMode = ProfilerMode.Standard;
        }

        public DropdownItem<string>[] GetLanguageOptions()
        {
            return new[]
            {
                new DropdownItem<string> { value = "zh-HANT", displayName = "繁體中文" },
                new DropdownItem<string> { value = "en-US", displayName = "English" }
            };
        }
    }
}
