using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BetterFPS.Domain;
using Xunit;

namespace BetterFPS.Tests
{
    public class BetterFpsDomainTests
    {
        [Fact]
        public void ShadowCullingMath_FixesHardcoded2048AndAppliesAltitudeBoost()
        {
            ShadowCullingMath.ComputeCorrectedShadowCulling(
                actualShadowResolution: 4096f,
                baseHeightThreshold: 1.0f,
                baseVolumeThreshold: 1.0f,
                multiplier: 2.0f,
                cameraHeightNormalized: 0.5f,
                altitudeBoost: 1.0f,
                out float outRes,
                out float outH,
                out float outV);

            Assert.Equal(4096f, outRes);
            Assert.Equal(3.0f, outH, 3);
            Assert.Equal(3.0f, outV, 3);
        }

        [Fact]
        public void ShadowCullingMath_FallsBackTo2048WhenInvalid()
        {
            ShadowCullingMath.ComputeCorrectedShadowCulling(0f, 0.1f, 0.1f, 1.0f, 0f, 0f,
                out float res, out float h, out float v);

            Assert.Equal(2048f, res);
            Assert.Equal(0.25f, h, 3);
            Assert.Equal(0.25f, v, 3);
        }

        [Theory]
        [InlineData(false, false, false, false, false, true)]
        [InlineData(true, false, false, false, false, false)]
        [InlineData(true, true, false, false, false, true)]
        [InlineData(true, false, true, false, false, true)]
        [InlineData(true, false, false, true, false, true)]
        [InlineData(true, false, false, false, true, true)]
        public void MotionVectorPolicy_ProtectsAllTemporalConsumers(
            bool smartDisable, bool upscaler, bool taa, bool motionBlur, bool volReproj, bool expected)
        {
            bool actual = MotionVectorPolicy.ShouldEnableMotionVectors(
                smartDisable, upscaler, taa, motionBlur, volReproj);
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void LodCurveMath_TapersOnZoomAndMotionAndClampsFloor()
        {
            float baseLod = LodCurveMath.ComputeEffectiveLod(0.7f, 1.0f, 1.0f, 100f, 0f, 0.3f, 0.2f, 0.25f);
            float zoomedLod = LodCurveMath.ComputeEffectiveLod(0.7f, 1.0f, 1.0f, 1720f, 0f, 0.3f, 0.2f, 0.25f);
            float movingLod = LodCurveMath.ComputeEffectiveLod(0.7f, 1.0f, 1.0f, 1720f, 200f, 0.3f, 0.2f, 0.25f);
            float clampedLod = LodCurveMath.ComputeEffectiveLod(0.7f, 0.2f, 0.2f, 2000f, 300f, 0.5f, 0.4f, 0.35f);
            float extremeLod = LodCurveMath.ComputeEffectiveLod(0.7f, 0.2f, 0.2f, 2000f, 300f, 0.5f, 0.4f, 0.10f);

            Assert.Equal(0.7f, baseLod, 3);
            Assert.True(zoomedLod < baseLod);
            Assert.True(movingLod < zoomedLod);
            Assert.Equal(0.35f, clampedLod, 3);
            Assert.Equal(0.10f, extremeLod, 3);
        }

        [Fact]
        public void SimulationPacer_EscalatesSkipsAndRecoversSmoothly()
        {
            var pacer = new SimulationPacerCore();
            var paused = new SimPacerInput { Enabled = true, TargetFps = 100f, CpuMainMs = 25f, SelectedSpeed = 0f, MaxInterval = 4 };
            Assert.False(pacer.Step(in paused).SkipThisFrame);

            var heavy = new SimPacerInput { Enabled = true, TargetFps = 100f, CpuMainMs = 20f, SelectedSpeed = 3f, MaxInterval = 4 };
            int skipped = 0;
            SimPacerDecision last = default;
            for (int i = 0; i < 16; i++)
            {
                last = pacer.Step(in heavy);
                if (last.SkipThisFrame) skipped++;
            }
            Assert.True(last.CurrentInterval >= 2);
            Assert.True(skipped > 0);

            var light = new SimPacerInput { Enabled = true, TargetFps = 100f, CpuMainMs = 4f, SelectedSpeed = 1f, MaxInterval = 4 };
            for (int i = 0; i < 120; i++)
            {
                last = pacer.Step(in light);
            }
            Assert.Equal(1, last.CurrentInterval);
            Assert.False(last.SkipThisFrame);
        }

        [Fact]
        public void Target100FpsPreset_TargetsAbove100AndDisablesHeavyPasses()
        {
            PresetProfile p = PresetCatalog.GetPreset(PerformancePreset.Target100Fps);
            Assert.True(p.TargetFps >= 100);
            Assert.True(p.DecoupleSimForHighFps);
            Assert.True(p.DisableVolumetricClouds);
            Assert.True(p.DisableSsao);
            Assert.True(p.DisableSsr);
            Assert.True(p.DisableVSync);
            Assert.True(p.ForceDisableLodCrossFade);
            Assert.Equal(UpscalerQualityChoice.Performance, p.PreferredUpscalerQuality);
        }

        [Fact]
        public void CoprimeThrottlePolicy_AlwaysVisitsAll16BucketsEvenly()
        {
            Assert.Equal(1, CoprimeThrottlePolicy.NormalizeCoprimeStride(0));
            Assert.Equal(1, CoprimeThrottlePolicy.NormalizeCoprimeStride(1));
            Assert.Equal(3, CoprimeThrottlePolicy.NormalizeCoprimeStride(2));
            Assert.Equal(3, CoprimeThrottlePolicy.NormalizeCoprimeStride(3));
            Assert.Equal(5, CoprimeThrottlePolicy.NormalizeCoprimeStride(4));
            Assert.Equal(5, CoprimeThrottlePolicy.NormalizeCoprimeStride(6));

            foreach (int stride in new[] { 3, 5 })
            {
                var hits = new int[16];
                int total = 16 * stride;
                for (int i = 1; i <= total; i++)
                {
                    if (!CoprimeThrottlePolicy.ShouldSkipInvocation(i, stride))
                    {
                        hits[i % 16]++;
                    }
                }
                for (int b = 0; b < 16; b++)
                {
                    Assert.Equal(1, hits[b]);
                }
            }
        }

        [Fact]
        public void HighQuality100FpsPreset_PreservesVisualQualityAndEnablesLateGameGuards()
        {
            PresetProfile p = PresetCatalog.GetPreset(PerformancePreset.HighQuality100Fps);
            Assert.True(p.TargetFps >= 100);
            Assert.Equal(ShaderQualityTier.EngineDefault, p.ShaderQualityTier);
            Assert.False(p.ForceDisableLodCrossFade);
            Assert.False(p.OverrideTerrainTessellation);
            Assert.False(p.DisableVolumetricClouds);
            Assert.False(p.DisableSsao);
            Assert.False(p.DisableSsr);
            Assert.False(p.DisableShadows);
            Assert.True(p.VolumetricFogBudget >= 0.18f);
            Assert.True(p.LodScaleMultiplier >= 0.80f);
            Assert.True(p.GovernorMinLod >= 0.50f);
            Assert.Equal(2048, p.ShadowResolutionOverride);
            Assert.Equal(4, p.CascadeShadowSplitCount);
            Assert.Equal(UpscalerQualityChoice.Balanced, p.PreferredUpscalerQuality);
            Assert.True(p.EnableLateGameSimThrottler);
            Assert.Equal(3, CoprimeThrottlePolicy.NormalizeCoprimeStride(p.LateGameSimStride));
            Assert.True(p.EnableHalfRateAuxRender);
            Assert.True(p.DecoupleSimForHighFps);
        }

        [Fact]
        public void Governor_ClampsVisualCapsToPreventArtifacts()
        {
            var gov = new AdaptiveFpsGovernorCore();
            var gpuHeavy = new GovernorInput
            {
                Enabled = true, TargetFps = 120f,
                CpuMainMs = 8f, CpuGameMs = 5f, CpuRenderMs = 3f, GpuMs = 30f,
                MinLodScale = 0.55f, MinShadowDistanceScale = 0.55f
            };
            GovernorOutput o = default;
            for (int i = 0; i < 180; i++) o = gov.Step(in gpuHeavy);
            Assert.True(o.PostFxScale >= 0.65f);
            Assert.True(o.LodScale >= 0.55f);

            gov.Reset();
            var renderHeavy = new GovernorInput
            {
                Enabled = true, TargetFps = 120f,
                CpuMainMs = 28f, CpuGameMs = 14f, CpuRenderMs = 14f, GpuMs = 15f,
                MinLodScale = 0.55f, MinShadowDistanceScale = 0.55f
            };
            for (int i = 0; i < 180; i++) o = gov.Step(in renderHeavy);
            Assert.True(o.ShadowBiasDelta <= 1);
            Assert.True(o.ShadowCullingBoost <= 1.501f);
        }

        [Fact]
        public void Governor_GpuBound_ReducesLodShadowAndPostFxWithHysteresis()
        {
            var gov = new AdaptiveFpsGovernorCore();
            var input = new GovernorInput
            {
                Enabled = true,
                TargetFps = 60f,
                CpuMainMs = 12f,
                CpuGameMs = 7f,
                CpuRenderMs = 5f,
                GpuMs = 28f,
                MinLodScale = 0.35f,
                MinShadowDistanceScale = 0.30f
            };

            // Before hysteresis threshold (5 frames), scales stay at 1.0
            GovernorOutput o = default;
            for (int i = 0; i < 5; i++) o = gov.Step(in input);
            Assert.Equal(BottleneckKind.GpuBound, o.Bottleneck);
            Assert.Equal(1.0f, o.LodScale, 3);

            // On frame 6, tightening triggers
            o = gov.Step(in input);
            Assert.True(o.LodScale < 1.0f);
            Assert.True(o.ShadowDistanceScale < 1.0f);
            Assert.True(o.PostFxScale < 1.0f);
            Assert.False(o.RequestFrameRateSimPreference);
        }

        [Fact]
        public void Governor_CpuGameBound_RequestsFrameRateSimPreferenceAndWaterInterval()
        {
            var gov = new AdaptiveFpsGovernorCore();
            var input = new GovernorInput
            {
                Enabled = true,
                TargetFps = 60f,
                CpuMainMs = 30f,
                CpuGameMs = 22f,
                CpuRenderMs = 8f,
                GpuMs = 18f,
                MinLodScale = 0.35f,
                MinShadowDistanceScale = 0.30f
            };

            GovernorOutput o = default;
            for (int i = 0; i < 12; i++) o = gov.Step(in input);
            Assert.Equal(BottleneckKind.CpuGameBound, o.Bottleneck);
            Assert.True(o.RequestFrameRateSimPreference);
            Assert.True(o.WaterIntervalDelta >= 1);
        }

        [Fact]
        public void Governor_CpuRenderBound_RaisesShadowBiasAndCullingBoost()
        {
            var gov = new AdaptiveFpsGovernorCore();
            var input = new GovernorInput
            {
                Enabled = true,
                TargetFps = 60f,
                CpuMainMs = 25f,
                CpuGameMs = 13f,
                CpuRenderMs = 12f,
                GpuMs = 20f,
                MinLodScale = 0.35f,
                MinShadowDistanceScale = 0.30f
            };

            GovernorOutput o = default;
            for (int i = 0; i < 12; i++) o = gov.Step(in input);
            Assert.Equal(BottleneckKind.CpuRenderBound, o.Bottleneck);
            Assert.True(o.ShadowBiasDelta >= 1);
            Assert.True(o.ShadowCullingBoost > 1.0f);
            Assert.True(o.LightCountScale < 1.0f);
        }

        [Fact]
        public void Governor_RecoversSmoothlyWhenUnderBudget()
        {
            var gov = new AdaptiveFpsGovernorCore();
            var heavy = new GovernorInput
            {
                Enabled = true, TargetFps = 60f,
                CpuMainMs = 12f, CpuGameMs = 7f, CpuRenderMs = 5f, GpuMs = 30f,
                MinLodScale = 0.35f, MinShadowDistanceScale = 0.30f
            };
            GovernorOutput afterHeavy = default;
            for (int i = 0; i < 12; i++) afterHeavy = gov.Step(in heavy);
            Assert.True(afterHeavy.LodScale < 0.95f);

            var light = new GovernorInput
            {
                Enabled = true, TargetFps = 60f,
                CpuMainMs = 8f, CpuGameMs = 5f, CpuRenderMs = 3f, GpuMs = 9f,
                MinLodScale = 0.35f, MinShadowDistanceScale = 0.30f
            };
            GovernorOutput afterLight = default;
            for (int i = 0; i < 60; i++) afterLight = gov.Step(in light);
            Assert.True(afterLight.LodScale > afterHeavy.LodScale);
        }

        [Fact]
        public void MemoryGuard_PulsesOnlyAfterSustainedOverrunAndRespectsCooldown()
        {
            Assert.Equal(512, MemoryGuardCore.GetRecommendedMeshBudgetMb(6144));
            Assert.Equal(768, MemoryGuardCore.GetRecommendedMeshBudgetMb(8192));
            Assert.Equal(1024, MemoryGuardCore.GetRecommendedMeshBudgetMb(12288));
            Assert.Equal(1536, MemoryGuardCore.GetRecommendedMeshBudgetMb(16384));
            Assert.Equal(2048, MemoryGuardCore.GetRecommendedMeshBudgetMb(24576));

            var guard = new MemoryGuardCore();
            var d1 = guard.EvaluatePressure(1200, 1000, 20000, 24000, 1.0);
            Assert.False(d1.ShouldPulseMeshUnload);
            Assert.True(d1.HighMeshPressure);

            var d2 = guard.EvaluatePressure(1200, 1000, 20000, 24000, 4.5);
            Assert.True(d2.ShouldPulseMeshUnload);
            Assert.Equal(1, d2.PulseCount);

            // Pulse stops after 2s
            var d3 = guard.EvaluatePressure(1200, 1000, 20000, 24000, 7.0);
            Assert.False(d3.ShouldPulseMeshUnload);

            // Still in cooldown at t=12
            var d4 = guard.EvaluatePressure(1200, 1000, 20000, 24000, 12.0);
            Assert.False(d4.ShouldPulseMeshUnload);
            Assert.Equal(1, d4.PulseCount);
        }

        [Fact]
        public void ProfilerAggregator_SeparatesModsAndVanillaAndComputesP95()
        {
            Assert.False(SystemProfilerAggregator.ClassifyIsModSystem("Game"));
            Assert.False(SystemProfilerAggregator.ClassifyIsModSystem("Colossal.UI"));
            Assert.False(SystemProfilerAggregator.ClassifyIsModSystem("Unity.Entities"));
            Assert.True(SystemProfilerAggregator.ClassifyIsModSystem("MultiSkyLinesII"));

            var agg = new SystemProfilerAggregator();
            int vanillaKey = agg.RegisterKey("Game.Rendering.BatchRendererSystem", "Game", "Rendering");
            int modKey = agg.RegisterKey("MultiSkyLinesII.NativeUiBridge", "MultiSkyLinesII", "UIUpdate");

            for (int i = 1; i <= 20; i++)
            {
                agg.Record(vanillaKey, 0.5, 5.0);
                agg.Record(modKey, i == 20 ? 18.0 : 2.0, 5.0);
            }

            ProfilerSnapshot snap = agg.BuildSnapshot(10, 10);
            Assert.Single(snap.TopVanilla);
            Assert.Single(snap.TopMods);
            Assert.Equal("NativeUiBridge", snap.TopMods[0].ShortName);
            Assert.Equal(1, snap.TopMods[0].SpikeCount);
            Assert.True(snap.TopMods[0].P95Ms >= 2.0);
            Assert.Equal(18.0, snap.TopMods[0].MaxMs, 3);
        }

        [Fact]
        public void FrameStatsRingBuffer_ComputesFpsLowAndGpuBoundPercent()
        {
            var buf = new FrameStatsRingBuffer();
            for (int i = 0; i < 99; i++)
            {
                buf.Push(15f, 10f, 5f, 20f, 20f); // 50 FPS, GPU bound
            }
            buf.Push(15f, 10f, 5f, 20f, 100f); // 10 FPS spike

            FrameStatsSummary s = buf.GetSummary();
            Assert.Equal(100, s.SampleCount);
            Assert.Equal(100f, s.GpuBoundPercent, 1);
            Assert.Equal(1, s.SpikeCount);
            Assert.True(s.OnePercentLowFps <= 15f);
            Assert.True(s.AvgFps > 40f);
        }

        [Fact]
        public void LocalizationFiles_HaveExactKeyParity()
        {
            string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
            string enPath = Path.Combine(root, "Localization", "en-US.json");
            string zhPath = Path.Combine(root, "Localization", "zh-HANT.json");

            Assert.True(File.Exists(enPath), "Missing en-US.json at " + enPath);
            Assert.True(File.Exists(zhPath), "Missing zh-HANT.json at " + zhPath);

            HashSet<string> enKeys = ReadKeys(enPath);
            HashSet<string> zhKeys = ReadKeys(zhPath);

            Assert.Equal(enKeys.Count, zhKeys.Count);
            Assert.True(enKeys.SetEquals(zhKeys), "Localization key mismatch between en-US.json and zh-HANT.json");
        }

        private static HashSet<string> ReadKeys(string path)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonElement el in doc.RootElement.GetProperty("entries").EnumerateArray())
            {
                set.Add(el.GetProperty("key").GetString());
            }
            return set;
        }
    }
}
