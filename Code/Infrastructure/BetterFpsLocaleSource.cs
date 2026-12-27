using System.Collections.Generic;
using BetterFPS.Domain;
using Colossal;

namespace BetterFPS.Infrastructure
{
    public sealed class BetterFpsLocaleSource : IDictionarySource
    {
        private readonly Dictionary<string, string> _entries = new Dictionary<string, string>();

        public BetterFpsLocaleSource(BetterFpsSettings settings)
        {
            string locale = LocalizationCatalog.NormalizeLocale(settings?.CurrentLocale);
            string T(string k, string f) => LocalizationCatalog.GetText(locale, k, f);

            _entries[settings.GetSettingsLocaleID()] = T("settings.title", "Better FPS");

            _entries[settings.GetOptionTabLocaleID(BetterFpsSettings.TabGeneral)] = T("tab.general", "General");
            _entries[settings.GetOptionTabLocaleID(BetterFpsSettings.TabRendering)] = T("tab.rendering", "Rendering");
            _entries[settings.GetOptionTabLocaleID(BetterFpsSettings.TabShadows)] = T("tab.shadows", "Shadows");
            _entries[settings.GetOptionTabLocaleID(BetterFpsSettings.TabGovernor)] = T("tab.governor", "Adaptive Governor");
            _entries[settings.GetOptionTabLocaleID(BetterFpsSettings.TabMemorySim)] = T("tab.memory_sim", "Memory & Sim");
            _entries[settings.GetOptionTabLocaleID(BetterFpsSettings.TabProfiler)] = T("tab.profiler", "Profiler");

            _entries[settings.GetOptionGroupLocaleID("General")] = T("group.general", "General");
            _entries[settings.GetOptionGroupLocaleID("Rendering")] = T("group.rendering", "Engine Rendering");
            _entries[settings.GetOptionGroupLocaleID("PostFX")] = T("group.postfx", "HDRP Post-FX");
            _entries[settings.GetOptionGroupLocaleID("Shadows")] = T("group.shadows", "Shadow Pipeline");
            _entries[settings.GetOptionGroupLocaleID("Governor")] = T("group.governor", "Adaptive FPS Governor");
            _entries[settings.GetOptionGroupLocaleID("Memory")] = T("group.memory", "VRAM & GC Guard");
            _entries[settings.GetOptionGroupLocaleID("Simulation")] = T("group.simulation", "GPU & Visual Throttling");
            _entries[settings.GetOptionGroupLocaleID("Profiler")] = T("group.profiler", "Live System Profiler");

            // Enum labels
            _entries[settings.GetEnumValueLocaleID(PerformancePreset.Custom)] = T("enum.preset.custom", "Custom");
            _entries[settings.GetEnumValueLocaleID(PerformancePreset.Quality)] = T("enum.preset.quality", "Quality");
            _entries[settings.GetEnumValueLocaleID(PerformancePreset.Balanced)] = T("enum.preset.balanced", "Balanced");
            _entries[settings.GetEnumValueLocaleID(PerformancePreset.Performance)] = T("enum.preset.performance", "Performance");
            _entries[settings.GetEnumValueLocaleID(PerformancePreset.UltraFps)] = T("enum.preset.ultra", "Ultra FPS");
            _entries[settings.GetEnumValueLocaleID(PerformancePreset.Target100Fps)] = T("enum.preset.target100", "100+ FPS");
            _entries[settings.GetEnumValueLocaleID(PerformancePreset.HighQuality100Fps)] = T("enum.preset.hq100", "HQ 100 FPS");

            _entries[settings.GetEnumValueLocaleID(UpscalerQualityChoice.Quality)] = T("enum.upscaler.quality", "Quality");
            _entries[settings.GetEnumValueLocaleID(UpscalerQualityChoice.Balanced)] = T("enum.upscaler.balanced", "Balanced");
            _entries[settings.GetEnumValueLocaleID(UpscalerQualityChoice.Performance)] = T("enum.upscaler.performance", "Performance");
            _entries[settings.GetEnumValueLocaleID(UpscalerQualityChoice.UltraPerformance)] = T("enum.upscaler.ultra", "Ultra Performance");

            _entries[settings.GetEnumValueLocaleID(ShaderQualityTier.EngineDefault)] = T("enum.shader.default", "Engine Default");
            _entries[settings.GetEnumValueLocaleID(ShaderQualityTier.High)] = T("enum.shader.high", "High");
            _entries[settings.GetEnumValueLocaleID(ShaderQualityTier.Medium)] = T("enum.shader.medium", "Medium");
            _entries[settings.GetEnumValueLocaleID(ShaderQualityTier.Low)] = T("enum.shader.low", "Low");

            _entries[settings.GetEnumValueLocaleID(ProfilerMode.Lite)] = T("enum.profmode.lite", "Lite");
            _entries[settings.GetEnumValueLocaleID(ProfilerMode.Standard)] = T("enum.profmode.standard", "Standard");
            _entries[settings.GetEnumValueLocaleID(ProfilerMode.Full)] = T("enum.profmode.full", "Full");

            _entries[settings.GetEnumValueLocaleID(MemoryOptimizationMode.Performance)] = T("enum.memmode.performance", "Performance");
            _entries[settings.GetEnumValueLocaleID(MemoryOptimizationMode.Balanced)] = T("enum.memmode.balanced", "Balanced");
            _entries[settings.GetEnumValueLocaleID(MemoryOptimizationMode.LowMemory)] = T("enum.memmode.low", "Low Memory");

            // General
            AddOpt(settings, nameof(BetterFpsSettings.CurrentLocale), T, "option.language");
            AddOpt(settings, nameof(BetterFpsSettings.EnableMod), T, "option.enable_mod");
            AddOpt(settings, nameof(BetterFpsSettings.ActivePreset), T, "option.active_preset");
            AddOpt(settings, nameof(BetterFpsSettings.ShowHudOverlay), T, "option.show_hud");
            AddOpt(settings, nameof(BetterFpsSettings.DisableVSync), T, "option.disable_vsync");
            AddOpt(settings, nameof(BetterFpsSettings.PreferredUpscalerQuality), T, "option.upscaler_quality");
            AddOpt(settings, nameof(BetterFpsSettings.ApplyRecommendedDlssButton), T, "option.apply_dlss");
            AddOpt(settings, nameof(BetterFpsSettings.ApplyHq100FpsButton), T, "option.apply_hq100");
            AddOpt(settings, nameof(BetterFpsSettings.Apply100FpsTurboButton), T, "option.apply_100fps_turbo");

            // Rendering
            AddOpt(settings, nameof(BetterFpsSettings.ShaderQualityTier), T, "option.shader_tier");
            AddOpt(settings, nameof(BetterFpsSettings.ForceDisableLodCrossFade), T, "option.disable_crossfade");
            AddOpt(settings, nameof(BetterFpsSettings.LodScaleMultiplier), T, "option.lod_scale");
            AddOpt(settings, nameof(BetterFpsSettings.ZoomOutLodTaper), T, "option.zoom_lod_taper");
            AddOpt(settings, nameof(BetterFpsSettings.CameraMotionLodDip), T, "option.motion_lod_dip");
            AddOpt(settings, nameof(BetterFpsSettings.MaxLightCountOverride), T, "option.max_lights");
            AddOpt(settings, nameof(BetterFpsSettings.SmartDisableMotionVectors), T, "option.smart_motion_vectors");
            AddOpt(settings, nameof(BetterFpsSettings.OverridePostProcessing), T, "option.override_postfx");
            AddOpt(settings, nameof(BetterFpsSettings.DisableVolumetricClouds), T, "option.disable_clouds");
            AddOpt(settings, nameof(BetterFpsSettings.DisableVolumetricCloudShadows), T, "option.disable_cloud_shadows");
            AddOpt(settings, nameof(BetterFpsSettings.VolumetricFogBudget), T, "option.fog_budget");
            AddOpt(settings, nameof(BetterFpsSettings.DisableSsao), T, "option.disable_ssao");
            AddOpt(settings, nameof(BetterFpsSettings.SsaoHalfResolution), T, "option.ssao_half_res");
            AddOpt(settings, nameof(BetterFpsSettings.SsaoStepCount), T, "option.ssao_steps");
            AddOpt(settings, nameof(BetterFpsSettings.DisableSsr), T, "option.disable_ssr");
            AddOpt(settings, nameof(BetterFpsSettings.SsrMaxRaySteps), T, "option.ssr_steps");
            AddOpt(settings, nameof(BetterFpsSettings.DisableTransparentSsr), T, "option.disable_transparent_ssr");
            AddOpt(settings, nameof(BetterFpsSettings.DisableDepthOfField), T, "option.disable_dof");
            AddOpt(settings, nameof(BetterFpsSettings.DisableMotionBlur), T, "option.disable_motion_blur");
            AddOpt(settings, nameof(BetterFpsSettings.OverrideTerrainTessellation), T, "option.override_terrain_tess");
            AddOpt(settings, nameof(BetterFpsSettings.TerrainFinalTessellation), T, "option.terrain_tess");
            AddOpt(settings, nameof(BetterFpsSettings.TerrainTargetPatchSize), T, "option.terrain_patch");
            AddOpt(settings, nameof(BetterFpsSettings.DisableWaterFlow), T, "option.disable_water_flow");
            AddOpt(settings, nameof(BetterFpsSettings.WaterMaxTessellation), T, "option.water_tess");
            AddOpt(settings, nameof(BetterFpsSettings.DisableFoliageVfx), T, "option.disable_foliage_vfx");
            AddOpt(settings, nameof(BetterFpsSettings.DisableOutlinesMsaa), T, "option.disable_outlines_msaa");

            // Shadows
            AddOpt(settings, nameof(BetterFpsSettings.DisableShadows), T, "option.disable_shadows");
            AddOpt(settings, nameof(BetterFpsSettings.ShadowResolutionOverride), T, "option.shadow_res_override");
            AddOpt(settings, nameof(BetterFpsSettings.CascadeShadowSplitCount), T, "option.shadow_cascades");
            AddOpt(settings, nameof(BetterFpsSettings.ShadowDistanceScale), T, "option.shadow_distance");
            AddOpt(settings, nameof(BetterFpsSettings.ShadowLodBias), T, "option.shadow_bias");
            AddOpt(settings, nameof(BetterFpsSettings.FixShadowCullingResolutionBug), T, "option.fix_shadow_res_bug");
            AddOpt(settings, nameof(BetterFpsSettings.ShadowCullingMultiplier), T, "option.shadow_cull_mult");
            AddOpt(settings, nameof(BetterFpsSettings.AltitudeShadowCullingBoost), T, "option.shadow_alt_boost");
            AddOpt(settings, nameof(BetterFpsSettings.DisableTerrainCastShadows), T, "option.disable_terrain_shadow");

            // Governor
            AddOpt(settings, nameof(BetterFpsSettings.EnableAdaptiveGovernor), T, "option.gov_enable");
            AddOpt(settings, nameof(BetterFpsSettings.TargetFps), T, "option.gov_target_fps");
            AddOpt(settings, nameof(BetterFpsSettings.GovernorMinLod), T, "option.gov_min_lod");
            AddOpt(settings, nameof(BetterFpsSettings.GovernorMinShadowDistanceScale), T, "option.gov_min_shadow");
            AddOpt(settings, nameof(BetterFpsSettings.GovernorAllowSimPreferenceSwitch), T, "option.gov_sim_pref");

            // Memory & Sim
            AddOpt(settings, nameof(BetterFpsSettings.MemoryMode), T, "option.memory_mode");
            AddOpt(settings, nameof(BetterFpsSettings.EnableVramMeshGuard), T, "option.vram_guard");
            AddOpt(settings, nameof(BetterFpsSettings.StrictMeshMemoryBudget), T, "option.strict_mesh_budget");
            AddOpt(settings, nameof(BetterFpsSettings.MeshMemoryBudgetMb), T, "option.mesh_budget_mb");
            AddOpt(settings, nameof(BetterFpsSettings.EnableIncrementalGcTuning), T, "option.gc_tuning");
            AddOpt(settings, nameof(BetterFpsSettings.IncrementalGcTimeSliceMs), T, "option.gc_slice_ms");
            AddOpt(settings, nameof(BetterFpsSettings.EnableAdaptiveIncrementalGc), T, "option.adaptive_gc");
            AddOpt(settings, nameof(BetterFpsSettings.EnableLateGameSimThrottler), T, "option.late_game_sim_throttle");
            AddOpt(settings, nameof(BetterFpsSettings.LateGameSimStride), T, "option.late_game_sim_stride");
            AddOpt(settings, nameof(BetterFpsSettings.EnableHalfRateAuxRender), T, "option.half_rate_aux_render");
            AddOpt(settings, nameof(BetterFpsSettings.EnableAvx2SimKernels), T, "option.enable_avx2");
            AddOpt(settings, nameof(BetterFpsSettings.EnableVanillaUiThrottling), T, "option.vanilla_ui_throttle");
            AddOpt(settings, nameof(BetterFpsSettings.JobWorkerReserveThreads), T, "option.job_worker_reserve");
            AddOpt(settings, nameof(BetterFpsSettings.DecoupleSimForHighFps), T, "option.decouple_sim");
            AddOpt(settings, nameof(BetterFpsSettings.SimPacerMaxInterval), T, "option.sim_pacer_max");
            AddOpt(settings, nameof(BetterFpsSettings.WaterGpuSimInterval), T, "option.water_interval");
            AddOpt(settings, nameof(BetterFpsSettings.PauseWaterGpuSimWhenPaused), T, "option.water_pause_skip");
            AddOpt(settings, nameof(BetterFpsSettings.ThrottleNonCriticalVisualSystems), T, "option.throttle_visual");

            // Profiler
            AddOpt(settings, nameof(BetterFpsSettings.ActiveProfilerMode), T, "option.profiler_mode");
            AddOpt(settings, nameof(BetterFpsSettings.EnableLiveProfiler), T, "option.profiler_enable");
            AddOpt(settings, nameof(BetterFpsSettings.ProfilerSpikeThresholdMs), T, "option.profiler_spike_ms");
            AddOpt(settings, nameof(BetterFpsSettings.ExportProfilerReportButton), T, "option.profiler_export");
            AddOpt(settings, nameof(BetterFpsSettings.ResetProfilerButton), T, "option.profiler_reset");
        }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
        {
            return _entries;
        }

        public void Unload()
        {
        }

        private void AddOpt(BetterFpsSettings s, string prop, System.Func<string, string, string> t, string keyPrefix)
        {
            _entries[s.GetOptionLabelLocaleID(prop)] = t(keyPrefix + ".label", prop);
            _entries[s.GetOptionDescLocaleID(prop)] = t(keyPrefix + ".desc", prop);
        }
    }
}
