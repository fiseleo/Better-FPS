using System;
using System.Collections.Generic;
using System.Reflection;
using BetterFPS.Domain;
using BetterFPS.Infrastructure;
using Game;
using Game.Rendering;
using Game.Settings;
using Game.Simulation;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.Scripting;

namespace BetterFPS.Systems
{
    public sealed partial class BetterFpsRenderControllerSystem : GameSystemBase
    {
        private static readonly string[] ShaderTierKeywords =
        {
            "COLOSSAL_QUALITY_TIER_HIGH",
            "COLOSSAL_QUALITY_TIER_MED",
            "COLOSSAL_QUALITY_TIER_LOW"
        };

        // Cached reflection handles for internal HDRP VolumeComponent fields (verified against CS2 1.7 HDRP runtime)
        private static readonly FieldInfo FogBudgetField =
            typeof(Fog).GetField("m_VolumetricFogBudget", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo SsaoFullResField =
            typeof(ScreenSpaceAmbientOcclusion).GetField("m_FullResolution", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo SsaoStepCountField =
            typeof(ScreenSpaceAmbientOcclusion).GetField("m_StepCount", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo SsrRayMaxField =
            typeof(ScreenSpaceReflection).GetField("m_RayMaxIterations", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo MotionBlurSampleCountField =
            typeof(MotionBlur).GetField("m_SampleCount", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly PropertyInfo TerrainInstancesProp =
            typeof(TerrainSurface).GetProperty("instances", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo WaterInstancesField =
            typeof(WaterSurface).GetField("instances", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        private BetterFpsSettings _settings;
        private CameraUpdateSystem _cameraUpdateSystem;
        private RenderingSystem _renderingSystem;
        private SimulationSystem _simulationSystem;
        private TerrainSystem _terrainSystem;
        private VegetationRenderSystem _vegetationRenderSystem;

        private Volume _overrideVolume;
        private HDShadowSettings _shadowSettings;
        private Fog _fog;
        private VolumetricClouds _volumetricClouds;
        private VisualEnvironment _visualEnvironment;
        private CloudLayer _cloudLayer;
        private ScreenSpaceAmbientOcclusion _ssao;
        private ScreenSpaceReflection _ssr;
        private DepthOfField _dof;
        private MotionBlur _motionBlur;
        private TerrainRendering _terrainRendering;
        private WaterRendering _waterRendering;

        // Cached original engine state for clean restore on disable / dispose
        private bool _hasCapturedOriginalCascades;
        private float[][] _originalCascadeDistances;
        private bool _hasCapturedOriginalRendering;
        private int _origShadowBias;
        private bool _origLodCrossFade;
        private int _origMaxLightCount;
        private int _origVSyncCount;
        private bool _hasCapturedOriginalQuality;
        private bool _origShadowsEnabled;
        private int _origShadowResolution;
        private MSAASamples _origOutlinesMsaa;
        private bool _origGraphicsVSync;
        private bool _appliedGraphicsVSyncFalse;
        private bool _origVegetationEnabled;
        private bool _hadAppliedOverrides;
        private PerformancePreset _cachedPresetEnum = (PerformancePreset)(-1);
        private string _cachedPresetName = string.Empty;
        private ShaderQualityTier _cachedShaderTierEnum = (ShaderQualityTier)(-1);
        private string _cachedShaderTierName = string.Empty;
        private int _appliedShaderTier = -1;
        private float _appliedShadowDistanceScale = -1f;
        private int _appliedShadowCascades = -1;
        private int _appliedShadowBias = -1;
        private bool _appliedLodCrossFade;
        private int _appliedMaxLightCount = -1;
        private int _appliedVSync = -1;
        private bool _appliedTerrainCastShadows = true;
        private bool _appliedWaterFlow = true;
        private int _appliedShadowResolution = -1;
        private bool _appliedShadowsEnabled = true;
        private bool _appliedOutlinesDisabled;
        private bool _appliedPostFxActive;
        private float _nextSlowRefreshTime;
        private float3 _lastCameraPos;
        private bool _hasLastCameraPos;

        public void Initialize(BetterFpsSettings settings)
        {
            _settings = settings;
            _nextSlowRefreshTime = 0f;
            if (_settings != null)
            {
                SyncStaticSettings(_settings);
                RefreshTemporalConsumerFlags();
            }
        }

        public void MarkDirty()
        {
            _nextSlowRefreshTime = 0f;
            _appliedShaderTier = -1;
            _appliedShadowDistanceScale = -1f;
            _appliedShadowCascades = -1;
            _appliedShadowBias = -1;
            _appliedMaxLightCount = -1;
            _appliedVSync = -1;
            _appliedShadowResolution = -1;
        }

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();
            _cameraUpdateSystem = World.GetOrCreateSystemManaged<CameraUpdateSystem>();
            _renderingSystem = World.GetOrCreateSystemManaged<RenderingSystem>();
            _simulationSystem = World.GetOrCreateSystemManaged<SimulationSystem>();
            _terrainSystem = World.GetExistingSystemManaged<TerrainSystem>();
            _vegetationRenderSystem = World.GetExistingSystemManaged<VegetationRenderSystem>();

            try
            {
                _overrideVolume = VolumeHelper.CreateVolume("BetterFPSOverrideVolume", 200);
                if (_overrideVolume != null)
                {
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _shadowSettings);
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _fog);
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _volumetricClouds);
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _visualEnvironment);
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _cloudLayer);
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _ssao);
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _ssr);
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _dof);
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _motionBlur);
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _terrainRendering);
                    VolumeHelper.GetOrCreateVolumeComponent(_overrideVolume, ref _waterRendering);
                    _overrideVolume.enabled = false;
                }
            }
            catch (Exception ex)
            {
                ModDiagnostics.Error("Failed creating BetterFPS HDRP override volume", ex);
            }
        }

        [Preserve]
        protected override void OnDestroy()
        {
            RestoreOriginalEngineState();
            if (_overrideVolume != null)
            {
                try
                {
                    VolumeHelper.DestroyVolume(_overrideVolume);
                }
                catch
                {
                }
                _overrideVolume = null;
            }
            base.OnDestroy();
        }

        [Preserve]
        protected override void OnUpdate()
        {
            if (_settings == null)
                return;

            BetterFpsRuntimeState.ModEnabled = _settings.EnableMod;
            if (!_settings.EnableMod)
            {
                if (_hadAppliedOverrides)
                {
                    RestoreOriginalEngineState();
                }
                return;
            }

            CaptureOriginalEngineState();
            SyncStaticSettings(_settings);

            // Update camera telemetry (cheap, zero alloc)
            float dt = UnityEngine.Time.unscaledDeltaTime;
            if (_cameraUpdateSystem != null)
            {
                BetterFpsRuntimeState.CameraZoom = _cameraUpdateSystem.zoom;
                float3 camPos = _cameraUpdateSystem.position;
                if (_hasLastCameraPos && dt > 0.0001f)
                {
                    float dist = math.distance(camPos, _lastCameraPos);
                    float rawSpeed = dist / dt;
                    BetterFpsRuntimeState.CameraSpeed += (rawSpeed - BetterFpsRuntimeState.CameraSpeed) * 0.25f;
                }
                _lastCameraPos = camPos;
                _hasLastCameraPos = true;

                if (_cameraUpdateSystem.activeViewer != null)
                {
                    BetterFpsRuntimeState.CameraHeightNormalized = math.saturate(_cameraUpdateSystem.CameraHeightMetric);
                }
            }

            if (_simulationSystem != null)
            {
                BetterFpsRuntimeState.SimulationSelectedSpeed = _simulationSystem.selectedSpeed;
            }
            if (_terrainSystem != null)
            {
                BetterFpsRuntimeState.IsTerrainUpdating = _terrainSystem.heightMapRenderRequired;
            }

            // Throttle heavier settings/volume writes to ~2 Hz (or when dirty)
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (now >= _nextSlowRefreshTime)
            {
                _nextSlowRefreshTime = now + 0.5f;
                RefreshTemporalConsumerFlags();
                ApplyPipelineOverrides();
            }
        }

        private void SyncStaticSettings(BetterFpsSettings s)
        {
            ProfilerMode mode = s.EnableLiveProfiler ? ProfilerMode.Full : s.ActiveProfilerMode;
            if (!s.EnableLiveProfiler && mode == ProfilerMode.Full)
                mode = ProfilerMode.Standard;
            BetterFpsRuntimeState.ActiveProfilerMode = mode;
            BetterFpsRuntimeState.ProfilerEnabled = mode == ProfilerMode.Full;
            BetterFpsRuntimeState.ActiveMemoryMode = s.MemoryMode;
            BetterFpsRuntimeState.EnableAdaptiveIncrementalGc = s.EnableAdaptiveIncrementalGc;
            BetterFpsRuntimeState.ProfilerSpikeThresholdMs = s.ProfilerSpikeThresholdMs;
            BetterFpsRuntimeState.ThrottleVisualSystems = s.ThrottleNonCriticalVisualSystems;
            BetterFpsRuntimeState.FixShadowCullingResolutionBug = s.FixShadowCullingResolutionBug;
            BetterFpsRuntimeState.AltitudeShadowCullingBoost = s.AltitudeShadowCullingBoost;
            BetterFpsRuntimeState.SmartDisableMotionVectors = s.SmartDisableMotionVectors;
            BetterFpsRuntimeState.UserLodScaleMultiplier = s.LodScaleMultiplier;
            BetterFpsRuntimeState.ZoomOutLodTaper = s.ZoomOutLodTaper;
            BetterFpsRuntimeState.CameraMotionLodDip = s.CameraMotionLodDip;
            BetterFpsRuntimeState.GovernorMinLod = s.GovernorMinLod;
            BetterFpsRuntimeState.GovernorEnabled = s.EnableAdaptiveGovernor;
            BetterFpsRuntimeState.TargetFps = s.TargetFps;
            BetterFpsRuntimeState.PauseWaterGpuSimWhenPaused = s.PauseWaterGpuSimWhenPaused;
            BetterFpsRuntimeState.DecoupleSimForHighFps = s.DecoupleSimForHighFps;
            BetterFpsRuntimeState.SimPacerMaxInterval = s.SimPacerMaxInterval;
            BetterFpsRuntimeState.EnableLateGameSimThrottler = s.EnableLateGameSimThrottler;
            BetterFpsRuntimeState.LateGameSimStride = CoprimeThrottlePolicy.NormalizeCoprimeStride(s.LateGameSimStride);
            BetterFpsRuntimeState.EnableHalfRateAuxRender = s.EnableHalfRateAuxRender;
            BetterFpsRuntimeState.EnableAvx2SimKernels = s.EnableAvx2SimKernels;
            BetterFpsRuntimeState.EnableVanillaUiThrottling = s.EnableVanillaUiThrottling;
            BetterFpsRuntimeState.JobWorkerReserveThreads = MathUtil.Clamp(s.JobWorkerReserveThreads, 0, 4);
            if (s.ActivePreset != _cachedPresetEnum)
            {
                _cachedPresetEnum = s.ActivePreset;
                _cachedPresetName = s.ActivePreset.ToString();
            }
            if (s.ShaderQualityTier != _cachedShaderTierEnum)
            {
                _cachedShaderTierEnum = s.ShaderQualityTier;
                _cachedShaderTierName = s.ShaderQualityTier.ToString();
            }
            BetterFpsRuntimeState.ActivePresetLabel = _cachedPresetName;
            BetterFpsRuntimeState.ActiveShaderTierLabel = _cachedShaderTierName;

            int waterInterval = s.WaterGpuSimInterval + BetterFpsRuntimeState.GovernorWaterIntervalDelta;
            BetterFpsRuntimeState.EffectiveWaterGpuSimInterval = MathUtil.Clamp(waterInterval, 1, 8);

            float cullMult = s.ShadowCullingMultiplier * BetterFpsRuntimeState.GovernorShadowCullingBoost;
            BetterFpsRuntimeState.EffectiveShadowCullingMultiplier = MathUtil.Clamp(cullMult, 1.0f, 6.0f);
        }

        private void CaptureOriginalEngineState()
        {
            if (!_hasCapturedOriginalRendering && _renderingSystem != null)
            {
                _origShadowBias = _renderingSystem.shadowBias;
                _origLodCrossFade = _renderingSystem.lodCrossFade;
                _origMaxLightCount = _renderingSystem.maxLightCount;
                _origVSyncCount = QualitySettings.vSyncCount;
                _hasCapturedOriginalRendering = true;
            }

            if (!_hasCapturedOriginalQuality)
            {
                var graphics = SharedSettings.instance?.graphics;
                if (graphics != null)
                {
                    var shadows = graphics.GetQualitySetting<ShadowsQualitySettings>();
                    if (shadows != null)
                    {
                        _origShadowsEnabled = shadows.enabled;
                        _origShadowResolution = shadows.directionalShadowResolution;
                    }
                    var aa = graphics.GetQualitySetting<AntiAliasingQualitySettings>();
                    if (aa != null)
                    {
                        _origOutlinesMsaa = aa.outlinesMSAA;
                    }
                    if (_vegetationRenderSystem != null)
                    {
                        _origVegetationEnabled = _vegetationRenderSystem.Enabled;
                    }
                    _origGraphicsVSync = graphics.vSync;
                    _hasCapturedOriginalQuality = true;
                }
            }

            if (!_hasCapturedOriginalCascades && _cameraUpdateSystem != null)
            {
                ShadowCascadeValues[][] groups = GetCascadeGroups();
                _originalCascadeDistances = new float[groups.Length][];
                for (int g = 0; g < groups.Length; g++)
                {
                    ShadowCascadeValues[] arr = groups[g];
                    if (arr == null) continue;
                    _originalCascadeDistances[g] = new float[arr.Length];
                    for (int i = 0; i < arr.Length; i++)
                    {
                        _originalCascadeDistances[g][i] = arr[i].m_Distance;
                    }
                }
                _hasCapturedOriginalCascades = true;
            }
        }

        private void RefreshTemporalConsumerFlags()
        {
            var graphics = SharedSettings.instance?.graphics;
            bool isUpscaler = false;
            bool isTaa = false;
            bool isMotionBlur = false;
            bool isVolReproj = false;
            float shadowRes = 2048f;

            if (graphics != null)
            {
                isUpscaler = graphics.isUpscalerActive;

                var aa = graphics.GetQualitySetting<AntiAliasingQualitySettings>();
                if (aa != null)
                {
                    isTaa = aa.antiAliasingMethod == AntiAliasingQualitySettings.AntialiasingMethod.TAA;
                }

                var mb = graphics.GetQualitySetting<MotionBlurQualitySettings>();
                if (mb != null)
                {
                    bool modDisablesMb = _settings.OverridePostProcessing && _settings.DisableMotionBlur;
                    isMotionBlur = mb.enabled && !modDisablesMb;
                }

                var vol = graphics.GetQualitySetting<VolumetricsQualitySettings>();
                if (vol != null)
                {
                    bool modDisablesFog = _settings.OverridePostProcessing && _settings.VolumetricFogBudget <= 0.001f;
                    isVolReproj = vol.enabled && !modDisablesFog && vol.denoisingMode == FogDenoisingMode.Reprojection;
                }

                var shadows = graphics.GetQualitySetting<ShadowsQualitySettings>();
                if (shadows != null && shadows.directionalShadowResolution > 0)
                {
                    shadowRes = shadows.directionalShadowResolution;
                }
            }

            BetterFpsRuntimeState.IsUpscalerActive = isUpscaler;
            BetterFpsRuntimeState.IsTaaActive = isTaa;
            BetterFpsRuntimeState.IsMotionBlurActive = isMotionBlur;
            BetterFpsRuntimeState.IsVolumetricReprojectionActive = isVolReproj;
            BetterFpsRuntimeState.EffectiveShadowResolution = shadowRes;
        }

        private void ApplyPipelineOverrides()
        {
            _hadAppliedOverrides = true;

            // 1) RenderingSystem properties (dirty-checked)
            if (_renderingSystem != null)
            {
                int targetBias = MathUtil.Clamp(
                    _settings.ShadowLodBias + BetterFpsRuntimeState.GovernorShadowBiasDelta, 0, 3);
                if (targetBias != _appliedShadowBias)
                {
                    _renderingSystem.shadowBias = targetBias;
                    _appliedShadowBias = targetBias;
                    BetterFpsRuntimeState.EffectiveShadowBias = targetBias;
                }

                bool targetCrossFade = _settings.ForceDisableLodCrossFade ? false : _origLodCrossFade;
                if (targetCrossFade != _appliedLodCrossFade)
                {
                    _renderingSystem.lodCrossFade = targetCrossFade;
                    _appliedLodCrossFade = targetCrossFade;
                    BetterFpsRuntimeState.LodCrossFadeDisabled = !targetCrossFade;
                }

                int targetLights = MathUtil.Clamp(
                    (int)Math.Round(_settings.MaxLightCountOverride * BetterFpsRuntimeState.GovernorLightCountScale),
                    512, 8192);
                if (targetLights != _appliedMaxLightCount)
                {
                    _renderingSystem.maxLightCount = targetLights;
                    _appliedMaxLightCount = targetLights;
                }
            }

            // 2) VSync override (also update SharedSettings.graphics.vSync so benchmarks respect VSync Off)
            if (_settings.DisableVSync)
            {
                if (_appliedVSync != 0)
                {
                    QualitySettings.vSyncCount = 0;
                    _appliedVSync = 0;
                }
                var gfx = SharedSettings.instance?.graphics;
                if (gfx != null && gfx.vSync)
                {
                    gfx.vSync = false;
                    _appliedGraphicsVSyncFalse = true;
                }
            }
            else if (_appliedVSync == 0 && _hasCapturedOriginalRendering)
            {
                QualitySettings.vSyncCount = _origVSyncCount;
                _appliedVSync = _origVSyncCount;
                if (_appliedGraphicsVSyncFalse)
                {
                    var gfx = SharedSettings.instance?.graphics;
                    if (gfx != null) gfx.vSync = _origGraphicsVSync;
                    _appliedGraphicsVSyncFalse = false;
                }
            }

            // 3) Shader Quality Tier (PC-hidden ExtraQualitySettings keywords)
            ApplyShaderTier(_settings.ShaderQualityTier);

            // 4) CameraUpdateSystem shadow cascade distance scaling
            float effShadowDist = MathUtil.Clamp(
                _settings.ShadowDistanceScale * BetterFpsRuntimeState.GovernorShadowDistanceScale,
                Math.Min(_settings.GovernorMinShadowDistanceScale, _settings.ShadowDistanceScale),
                1.0f);
            BetterFpsRuntimeState.EffectiveShadowDistanceScale = effShadowDist;

            if (Math.Abs(effShadowDist - _appliedShadowDistanceScale) > 0.01f)
            {
                ApplyShadowCascadeDistances(effShadowDist);
                _appliedShadowDistanceScale = effShadowDist;
            }

            // 5) Terrain cast shadows & water flow & foliage VFX
            bool wantTerrainShadows = !_settings.DisableTerrainCastShadows;
            if (wantTerrainShadows != _appliedTerrainCastShadows)
            {
                ApplyTerrainCastShadows(wantTerrainShadows);
                _appliedTerrainCastShadows = wantTerrainShadows;
            }

            bool wantWaterFlow = !_settings.DisableWaterFlow;
            if (wantWaterFlow != _appliedWaterFlow)
            {
                ApplyWaterFlow(wantWaterFlow);
                _appliedWaterFlow = wantWaterFlow;
            }

            // NEVER enable VegetationRenderSystem (it defaults to false in CS2 1.7 and spawns
            // unfinished FoliageVFX grass across roads!). Only ensure it stays off when requested.
            if (_vegetationRenderSystem != null && _settings.DisableFoliageVfx && _vegetationRenderSystem.Enabled)
            {
                _vegetationRenderSystem.Enabled = false;
            }

            // 5b) Dirty-checked ShadowsQualitySettings (disable / resolution override) and Outlines MSAA
            ApplyQualitySettingOverrides();

            // 6) HDRP Volume Overrides (Shadows cascades + PostFX)
            if (_overrideVolume != null)
            {
                _overrideVolume.enabled = true;

                if (_shadowSettings != null)
                {
                    int cascades = MathUtil.Clamp(_settings.CascadeShadowSplitCount, 1, 4);
                    if (cascades != _appliedShadowCascades)
                    {
                        _shadowSettings.cascadeShadowSplitCount.Override(cascades);
                        _appliedShadowCascades = cascades;
                        BetterFpsRuntimeState.EffectiveShadowCascades = cascades;
                    }
                }

                ApplyPostFxVolume();
            }
        }

        private void ApplyShaderTier(ShaderQualityTier tier)
        {
            int idx = -1;
            if (tier == ShaderQualityTier.High) idx = 0;
            else if (tier == ShaderQualityTier.Medium) idx = 1;
            else if (tier == ShaderQualityTier.Low) idx = 2;

            if (idx == _appliedShaderTier)
                return;

            if (idx < 0)
            {
                // Restore High (PC default)
                Shader.EnableKeyword(ShaderTierKeywords[0]);
                Shader.DisableKeyword(ShaderTierKeywords[1]);
                Shader.DisableKeyword(ShaderTierKeywords[2]);
            }
            else
            {
                for (int i = 0; i < ShaderTierKeywords.Length; i++)
                {
                    if (i == idx) Shader.EnableKeyword(ShaderTierKeywords[i]);
                    else Shader.DisableKeyword(ShaderTierKeywords[i]);
                }
            }
            _appliedShaderTier = idx;
        }

        private void ApplyShadowCascadeDistances(float scale)
        {
            if (!_hasCapturedOriginalCascades || _cameraUpdateSystem == null || _originalCascadeDistances == null)
                return;

            ShadowCascadeValues[][] groups = GetCascadeGroups();
            for (int g = 0; g < groups.Length; g++)
            {
                ShadowCascadeValues[] arr = groups[g];
                float[] orig = _originalCascadeDistances[g];
                if (arr == null || orig == null) continue;
                for (int i = 0; i < arr.Length && i < orig.Length; i++)
                {
                    arr[i].m_Distance = orig[i] * scale;
                }
            }
        }

        private void ApplyTerrainCastShadows(bool castShadows)
        {
            try
            {
                if (TerrainInstancesProp?.GetValue(null) is System.Collections.IEnumerable instances)
                {
                    foreach (object obj in instances)
                    {
                        if (obj is TerrainSurface instance && instance != null)
                            instance.castShadows = castShadows;
                    }
                }
            }
            catch
            {
            }
        }

        private void ApplyWaterFlow(bool waterFlow)
        {
            try
            {
                if (WaterInstancesField?.GetValue(null) is System.Collections.IEnumerable instances)
                {
                    foreach (object obj in instances)
                    {
                        if (obj is WaterSurface instance && instance != null)
                            instance.waterFlow = waterFlow;
                    }
                }
            }
            catch
            {
            }
        }

        private void ApplyQualitySettingOverrides()
        {
            var graphics = SharedSettings.instance?.graphics;
            if (graphics == null) return;

            var shadows = graphics.GetQualitySetting<ShadowsQualitySettings>();
            if (shadows != null)
            {
                bool wantShadows = !_settings.DisableShadows;
                int wantRes = _settings.ShadowResolutionOverride > 0
                    ? MathUtil.Clamp(_settings.ShadowResolutionOverride, 512, 4096)
                    : _origShadowResolution;

                if (wantShadows != _appliedShadowsEnabled || (wantRes > 0 && wantRes != _appliedShadowResolution))
                {
                    shadows.enabled = wantShadows;
                    if (wantRes > 0)
                        shadows.directionalShadowResolution = wantRes;
                    shadows.Apply();
                    _appliedShadowsEnabled = wantShadows;
                    _appliedShadowResolution = wantRes;
                    BetterFpsRuntimeState.DisableShadowsActive = !wantShadows;
                    if (wantRes > 0)
                        BetterFpsRuntimeState.EffectiveShadowResolution = wantRes;
                }
            }

            var aa = graphics.GetQualitySetting<AntiAliasingQualitySettings>();
            if (aa != null)
            {
                if (_settings.DisableOutlinesMsaa && !_appliedOutlinesDisabled)
                {
                    aa.outlinesMSAA = MSAASamples.None;
                    aa.Apply();
                    _appliedOutlinesDisabled = true;
                }
                else if (!_settings.DisableOutlinesMsaa && _appliedOutlinesDisabled && _hasCapturedOriginalQuality)
                {
                    aa.outlinesMSAA = _origOutlinesMsaa;
                    aa.Apply();
                    _appliedOutlinesDisabled = false;
                }
            }
        }

        private void ApplyPostFxVolume()
        {
            bool active = _settings.OverridePostProcessing;
            float pfxScale = BetterFpsRuntimeState.GovernorPostFxScale;

            if (!active)
            {
                if (_appliedPostFxActive)
                {
                    ClearPostFxOverrides();
                    _appliedPostFxActive = false;
                }
                return;
            }

            _appliedPostFxActive = true;

            // Fog & Volumetrics (keep floor >= 0.18 when enabled to avoid noisy/flickering fog voxels)
            if (_fog != null)
            {
                bool fogOn = _settings.VolumetricFogBudget > 0.005f;
                float fogBudget = fogOn
                    ? MathUtil.Clamp(_settings.VolumetricFogBudget * pfxScale, 0.18f, 1f)
                    : 0f;
                _fog.enableVolumetricFog.Override(fogOn);
                SetInternalFloatParam(_fog, FogBudgetField, fogBudget, true);
                if (fogOn && fogBudget <= 0.35f)
                {
                    _fog.denoisingMode.Override(FogDenoisingMode.Gaussian);
                }
                else
                {
                    _fog.denoisingMode.overrideState = false;
                }
            }

            // Volumetric & Distant Clouds
            bool disableClouds = _settings.DisableVolumetricClouds;
            BetterFpsRuntimeState.VolumetricCloudsDisabled = disableClouds;
            if (_volumetricClouds != null)
            {
                if (disableClouds)
                    _volumetricClouds.enable.Override(false);
                else
                    _volumetricClouds.enable.overrideState = false;

                if (disableClouds || _settings.DisableVolumetricCloudShadows)
                    _volumetricClouds.shadows.Override(false);
                else
                    _volumetricClouds.shadows.overrideState = false;
            }
            if (_visualEnvironment != null)
            {
                if (disableClouds)
                    _visualEnvironment.cloudType.Override(0);
                else
                    _visualEnvironment.cloudType.overrideState = false;
            }
            if (_cloudLayer != null)
            {
                if (disableClouds || _settings.DisableVolumetricCloudShadows)
                    _cloudLayer.layerA.castShadows.Override(false);
                else
                    _cloudLayer.layerA.castShadows.overrideState = false;
            }

            // SSAO (override quality=3/Custom so HDRP actually honors m_FullResolution & m_StepCount!)
            bool disableSsao = _settings.DisableSsao;
            BetterFpsRuntimeState.SsaoDisabled = disableSsao;
            if (_ssao != null)
            {
                if (disableSsao)
                {
                    _ssao.intensity.Override(0f);
                    _ssao.quality.overrideState = false;
                }
                else
                {
                    _ssao.intensity.overrideState = false;
                    _ssao.quality.Override(3);
                    SetInternalBoolParam(_ssao, SsaoFullResField, !_settings.SsaoHalfResolution, true);
                    int steps = MathUtil.Clamp((int)Math.Round(_settings.SsaoStepCount * pfxScale), 2, 16);
                    SetInternalIntParam(_ssao, SsaoStepCountField, steps, true);
                }
            }

            // SSR (override quality=3/Custom so HDRP actually honors m_RayMaxIterations!)
            bool disableSsr = _settings.DisableSsr;
            BetterFpsRuntimeState.SsrDisabled = disableSsr;
            if (_ssr != null)
            {
                if (disableSsr)
                {
                    _ssr.enabled.Override(false);
                    _ssr.enabledTransparent.Override(false);
                    _ssr.quality.overrideState = false;
                }
                else
                {
                    _ssr.enabled.overrideState = false;
                    _ssr.quality.Override(3);
                    int raySteps = MathUtil.Clamp((int)Math.Round(_settings.SsrMaxRaySteps * pfxScale), 4, 64);
                    SetInternalIntParam(_ssr, SsrRayMaxField, raySteps, true);
                    if (_settings.DisableTransparentSsr)
                        _ssr.enabledTransparent.Override(false);
                    else
                        _ssr.enabledTransparent.overrideState = false;
                }
            }

            // Depth of Field
            if (_dof != null)
            {
                if (_settings.DisableDepthOfField)
                    _dof.focusMode.Override(DepthOfFieldMode.Off);
                else
                    _dof.focusMode.overrideState = false;
            }

            // Motion Blur (override quality=3/Custom when active so m_SampleCount applies)
            if (_motionBlur != null)
            {
                if (_settings.DisableMotionBlur)
                {
                    _motionBlur.intensity.Override(0f);
                    _motionBlur.quality.Override(3);
                    SetInternalIntParam(_motionBlur, MotionBlurSampleCountField, 2, true);
                }
                else
                {
                    _motionBlur.intensity.overrideState = false;
                    _motionBlur.quality.overrideState = false;
                    SetInternalIntParam(_motionBlur, MotionBlurSampleCountField, 8, false);
                }
            }

            // Terrain Tessellation (ONLY override when explicitly enabled — prevents grass clipping through roads!)
            if (_terrainRendering != null)
            {
                if (_settings.OverrideTerrainTessellation)
                {
                    _terrainRendering.finalTessellation.Override(MathUtil.Clamp(_settings.TerrainFinalTessellation, 2, 5));
                    _terrainRendering.targetPatchSize.Override(MathUtil.Clamp(_settings.TerrainTargetPatchSize, 12, 64));
                }
                else
                {
                    _terrainRendering.finalTessellation.overrideState = false;
                    _terrainRendering.targetPatchSize.overrideState = false;
                }
            }

            // Water Tessellation
            if (_waterRendering != null)
            {
                float tess = MathUtil.Clamp(_settings.WaterMaxTessellation * pfxScale, 0f, 10f);
                _waterRendering.maxTessellationFactor.Override(tess);
            }
        }

        private void ClearPostFxOverrides()
        {
            if (_fog != null)
            {
                _fog.enableVolumetricFog.overrideState = false;
                _fog.denoisingMode.overrideState = false;
                SetInternalFloatParam(_fog, FogBudgetField, 0f, false);
            }
            if (_volumetricClouds != null)
            {
                _volumetricClouds.enable.overrideState = false;
                _volumetricClouds.shadows.overrideState = false;
            }
            if (_visualEnvironment != null) _visualEnvironment.cloudType.overrideState = false;
            if (_cloudLayer != null) _cloudLayer.layerA.castShadows.overrideState = false;
            if (_ssao != null)
            {
                _ssao.intensity.overrideState = false;
                _ssao.quality.overrideState = false;
                SetInternalBoolParam(_ssao, SsaoFullResField, false, false);
                SetInternalIntParam(_ssao, SsaoStepCountField, 6, false);
            }
            if (_ssr != null)
            {
                _ssr.enabled.overrideState = false;
                _ssr.quality.overrideState = false;
                SetInternalIntParam(_ssr, SsrRayMaxField, 32, false);
                _ssr.enabledTransparent.overrideState = false;
            }
            if (_dof != null) _dof.focusMode.overrideState = false;
            if (_motionBlur != null)
            {
                _motionBlur.intensity.overrideState = false;
                _motionBlur.quality.overrideState = false;
                SetInternalIntParam(_motionBlur, MotionBlurSampleCountField, 8, false);
            }
            if (_terrainRendering != null)
            {
                _terrainRendering.finalTessellation.overrideState = false;
                _terrainRendering.targetPatchSize.overrideState = false;
            }
            if (_waterRendering != null) _waterRendering.maxTessellationFactor.overrideState = false;
            BetterFpsRuntimeState.VolumetricCloudsDisabled = false;
            BetterFpsRuntimeState.SsaoDisabled = false;
            BetterFpsRuntimeState.SsrDisabled = false;
        }

        private void RestoreOriginalEngineState()
        {
            if (_hasCapturedOriginalRendering && _renderingSystem != null)
            {
                _renderingSystem.shadowBias = _origShadowBias;
                _renderingSystem.lodCrossFade = _origLodCrossFade;
                _renderingSystem.maxLightCount = _origMaxLightCount;
                QualitySettings.vSyncCount = _origVSyncCount;
            }

            if (_hasCapturedOriginalCascades)
            {
                ApplyShadowCascadeDistances(1.0f);
            }

            var graphics = SharedSettings.instance?.graphics;
            if (graphics != null && _hasCapturedOriginalQuality)
            {
                if (_appliedGraphicsVSyncFalse)
                {
                    graphics.vSync = _origGraphicsVSync;
                    _appliedGraphicsVSyncFalse = false;
                }
            }
            var shadows = graphics?.GetQualitySetting<ShadowsQualitySettings>();
            if (shadows != null)
            {
                if (_hasCapturedOriginalQuality)
                {
                    shadows.enabled = _origShadowsEnabled;
                    if (_origShadowResolution > 0)
                        shadows.directionalShadowResolution = _origShadowResolution;
                    shadows.Apply();
                }
                ApplyTerrainCastShadows(shadows.terrainCastShadows);
            }

            var aa = graphics?.GetQualitySetting<AntiAliasingQualitySettings>();
            if (aa != null && _hasCapturedOriginalQuality && _appliedOutlinesDisabled)
            {
                aa.outlinesMSAA = _origOutlinesMsaa;
                aa.Apply();
                _appliedOutlinesDisabled = false;
            }

            var water = graphics?.GetQualitySetting<WaterQualitySettings>();
            if (water != null)
            {
                ApplyWaterFlow(water.waterflow);
            }

            if (_vegetationRenderSystem != null && _hasCapturedOriginalQuality)
            {
                _vegetationRenderSystem.Enabled = _origVegetationEnabled;
            }

            if (_shadowSettings != null)
            {
                _shadowSettings.cascadeShadowSplitCount.overrideState = false;
            }
            ClearPostFxOverrides();

            if (_overrideVolume != null)
            {
                _overrideVolume.enabled = false;
            }

            ApplyShaderTier(ShaderQualityTier.High);
            BetterFpsRuntimeState.ResetDynamicOutputs();
            BetterFpsRuntimeState.DisableShadowsActive = false;
            _hadAppliedOverrides = false;
            _appliedShaderTier = -1;
            _appliedShadowDistanceScale = -1f;
            _appliedShadowCascades = -1;
            _appliedShadowBias = -1;
            _appliedMaxLightCount = -1;
            _appliedVSync = -1;
            _appliedShadowResolution = -1;
            _appliedShadowsEnabled = true;
            _appliedWaterFlow = true;
            _appliedPostFxActive = false;
        }

        private ShadowCascadeValues[][] GetCascadeGroups()
        {
            return new[]
            {
                _cameraUpdateSystem.ShadowCascadeLevelsA,
                _cameraUpdateSystem.ShadowCascadeLevelsB,
                _cameraUpdateSystem.ShadowCascadeLevelsC,
                _cameraUpdateSystem.ShadowCascadeLevelsD,
                _cameraUpdateSystem.ShadowCascadeLevelsE,
                _cameraUpdateSystem.ShadowCascadeLevelsF
            };
        }

        private static void SetInternalFloatParam(object owner, FieldInfo field, float value, bool overrideState)
        {
            if (owner == null || field == null) return;
            var param = field.GetValue(owner) as VolumeParameter<float>;
            if (param == null) return;
            param.overrideState = overrideState;
            if (overrideState) param.value = value;
        }

        private static void SetInternalIntParam(object owner, FieldInfo field, int value, bool overrideState)
        {
            if (owner == null || field == null) return;
            var param = field.GetValue(owner) as VolumeParameter<int>;
            if (param == null) return;
            param.overrideState = overrideState;
            if (overrideState) param.value = value;
        }

        private static void SetInternalBoolParam(object owner, FieldInfo field, bool value, bool overrideState)
        {
            if (owner == null || field == null) return;
            var param = field.GetValue(owner) as VolumeParameter<bool>;
            if (param == null) return;
            param.overrideState = overrideState;
            if (overrideState) param.value = value;
        }
    }
}
