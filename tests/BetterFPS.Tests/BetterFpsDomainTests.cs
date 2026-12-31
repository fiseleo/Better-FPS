using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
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
            Assert.True(p.EnableVanillaUiThrottling);
            Assert.Equal(2, p.JobWorkerReserveThreads);
            Assert.True(p.DecoupleSimForHighFps);
            // Codex P0-1: preserve native CS2 boot.config 3 ms incremental GC slice
            Assert.False(p.EnableIncrementalGcTuning);
            Assert.Equal(3.0f, p.IncrementalGcTimeSliceMs);
        }

        [Fact]
        public void JobWorkerPolicy_ReservesThreadsSafelyAndRespectsFloor()
        {
            // Ryzen 5 5600X (12 logical threads): reserve 2 -> 10 workers
            Assert.Equal(10, JobWorkerPolicy.ComputeTargetWorkerCount(11, 12, 1));
            Assert.Equal(9, JobWorkerPolicy.ComputeTargetWorkerCount(11, 12, 2));
            // Reserve 0 restores default
            Assert.Equal(11, JobWorkerPolicy.ComputeTargetWorkerCount(11, 12, 0));
            // Low-core CPU respects floor of 4
            Assert.Equal(4, JobWorkerPolicy.ComputeTargetWorkerCount(5, 6, 4));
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
        public void ProfilerAggregator_FormatsGenericSystemNamesCleanly()
        {
            Assert.Equal(
                "ReadSystem<AirPollution>",
                SystemProfilerAggregator.FormatShortTypeName(
                    "Game.Serialization.ReadSystem`1[[Game.Simulation.AirPollution, Game, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null]]"));

            Assert.Equal(
                "GenericPair<AirPollution, GroundPollution>",
                SystemProfilerAggregator.FormatShortTypeName(
                    "Game.Test.GenericPair`2[[Game.Simulation.AirPollution, Game, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null],[Game.Simulation.GroundPollution, Game, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null]]"));

            Assert.Equal(
                "Outer<Inner<Wind>>",
                SystemProfilerAggregator.FormatShortTypeName(
                    "Game.Test.Outer`1[[Game.Test.Inner`1[[Game.Simulation.Wind, Game, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null]], Game, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null]]"));

            Assert.Equal(
                "BatchRendererSystem",
                SystemProfilerAggregator.FormatShortTypeName("Game.Rendering.BatchRendererSystem"));

            Assert.Equal(
                "Outer.Nested",
                SystemProfilerAggregator.FormatShortTypeName("Game.Rendering.Outer+Nested"));
        }

        [Fact]
        public void ProfilerAggregator_SeparatesLoadPhasesFromRuntimeTopLists()
        {
            Assert.True(SystemProfilerAggregator.IsLoadPhase("Deserialize"));
            Assert.True(SystemProfilerAggregator.IsLoadPhase("PrefabReferences"));
            Assert.True(SystemProfilerAggregator.IsLoadPhase("PrefabUpdate"));
            Assert.False(SystemProfilerAggregator.IsLoadPhase("GameSimulation"));
            Assert.False(SystemProfilerAggregator.IsLoadPhase("MainLoop"));
            Assert.False(SystemProfilerAggregator.IsLoadPhase("UIUpdate"));

            var agg = new SystemProfilerAggregator();
            int loadKey = agg.RegisterKey("Game.Serialization.SerializerSystem", "Game", "Deserialize");
            int loadModKey = agg.RegisterKey("AssetIconLibrary.IconReplacerSystem", "AssetIconLibrary", "PrefabReferences");
            int genericLoadKey = agg.RegisterKey(
                "Game.Serialization.ReadSystem`1[[Game.Simulation.AirPollution, Game, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null]]",
                "Game", "Deserialize");
            int simKey = agg.RegisterKey("Game.Simulation.AirPollutionSystem", "Game", "GameSimulation");
            int modKey = agg.RegisterKey("WorldEngine.ImportSystem", "WorldEngine", "UIUpdate");

            agg.Record(loadKey, 500.0, 5.0);
            agg.Record(loadModKey, 6.0, 5.0);
            agg.Record(genericLoadKey, 42.0, 5.0);
            agg.Record(simKey, 1.8, 5.0);
            agg.Record(modKey, 0.5, 5.0);

            ProfilerSnapshot snap = agg.BuildSnapshot(10, 10, 10);

            Assert.Single(snap.TopVanilla);
            Assert.Equal("AirPollutionSystem", snap.TopVanilla[0].ShortName);
            Assert.Single(snap.TopMods);
            Assert.Equal("ImportSystem", snap.TopMods[0].ShortName);
            Assert.Equal(2, snap.PhaseTotals.Count);
            Assert.DoesNotContain(snap.PhaseTotals, p => SystemProfilerAggregator.IsLoadPhase(p.PhaseName));

            Assert.Equal(3, snap.TopLoadSystems.Count);
            Assert.Equal("SerializerSystem", snap.TopLoadSystems[0].ShortName);
            Assert.Equal("ReadSystem<AirPollution>", snap.TopLoadSystems[1].ShortName);
            Assert.Equal("IconReplacerSystem", snap.TopLoadSystems[2].ShortName);
            Assert.Equal(2, snap.LoadPhaseTotals.Count);
        }

        [Fact]
        public void NativeAvx2_DetectsAvx2AndFma3OnHostCpu()
        {
            uint caps = NativeAvx2TestHost.GetCpuCaps();
            Assert.Equal(7u, caps & 7u);
        }

        [Fact]
        public unsafe void NativeAvx2_NoisePollutionStep_IsBitExactWithVanilla()
        {
            const int size = 256;
            var rng = new Random(12345);
            var nativeMap = new short[size * size * 2];
            var refMap = new short[size * size * 2];

            for (int i = 0; i < size * size; i++)
            {
                short p = (short)rng.Next(-500, 10000);
                short t = (short)rng.Next(-200, 32767);
                nativeMap[i * 2] = p;
                nativeMap[i * 2 + 1] = t;
                refMap[i * 2] = p;
                refMap[i * 2 + 1] = t;
            }
            // Test borders, corners, max values, and negative values explicitly
            int[] special = { 0, size - 1, (size - 1) * size, size * size - 1, size * 10 + 17 };
            short[] specialVals = { 32767, -32767, 15, -15, 7 };
            for (int k = 0; k < special.Length; k++)
            {
                nativeMap[special[k] * 2 + 1] = specialVals[k];
                refMap[special[k] * 2 + 1] = specialVals[k];
            }

            // Vanilla C# NoisePollutionSwapJob + NoisePollutionClearJob
            var refOut = new short[size * size * 2];
            for (int i = 0; i < size * size; i++)
            {
                int x = i % size;
                int y = i / size;
                short c = refMap[i * 2 + 1];
                short l = (short)(x > 0 ? refMap[(i - 1) * 2 + 1] : 0);
                short r = (short)(x < size - 1 ? refMap[(i + 1) * 2 + 1] : 0);
                short u = (short)(y > 0 ? refMap[(i - size) * 2 + 1] : 0);
                short d = (short)(y < size - 1 ? refMap[(i + size) * 2 + 1] : 0);
                short ul = (short)(x > 0 && y > 0 ? refMap[(i - 1 - size) * 2 + 1] : 0);
                short ur = (short)(x < size - 1 && y > 0 ? refMap[(i + 1 - size) * 2 + 1] : 0);
                short dl = (short)(x > 0 && y < size - 1 ? refMap[(i - 1 + size) * 2 + 1] : 0);
                short dr = (short)(x < size - 1 && y < size - 1 ? refMap[(i + 1 + size) * 2 + 1] : 0);
                refOut[i * 2] = (short)(c / 4 + (l + r + u + d) / 8 + (ul + ur + dl + dr) / 16);
                refOut[i * 2 + 1] = 0;
            }

            int processed;
            fixed (short* pMap = nativeMap)
            {
                processed = NativeAvx2TestHost.NoisePollutionStep(pMap, size);
            }

            Assert.Equal(size * size, processed);
            for (int i = 0; i < nativeMap.Length; i++)
            {
                Assert.Equal(refOut[i], nativeMap[i]);
            }
        }

        [Fact]
        public unsafe void NativeAvx2_GroundPollutionFade_MatchesVanillaDistributionAndClamps()
        {
            const int count = 65536;
            const float fade = 2.35f;
            var map = new short[count];
            var orig = new short[count];
            var rng = new Random(777);
            for (int i = 0; i < count; i++)
            {
                short v = (i % 17 == 0) ? (short)0 : (i % 31 == 0 ? (short)-5 : (i % 23 == 0 ? (short)1 : (short)rng.Next(10, 5000)));
                map[i] = v;
                orig[i] = v;
            }

            int processed;
            fixed (short* pMap = map)
            {
                processed = NativeAvx2TestHost.GroundPollutionFade(pMap, count, fade, 0x12345678u);
            }

            Assert.Equal(count, processed);
            long sumDelta = 0;
            int sampled = 0;
            for (int i = 0; i < count; i++)
            {
                if (orig[i] <= 0)
                {
                    Assert.Equal(orig[i], map[i]);
                }
                else if (orig[i] >= 10)
                {
                    int delta = orig[i] - map[i];
                    Assert.True(delta == 2 || delta == 3, $"Unexpected delta {delta} at index {i}");
                    sumDelta += delta;
                    sampled++;
                }
                else
                {
                    Assert.Equal(0, map[i]);
                }
            }
            double meanFade = (double)sumDelta / sampled;
            Assert.InRange(meanFade, fade - 0.03, fade + 0.03);
        }

        [Fact]
        public unsafe void NativeAvx2_AirPollutionStep_MatchesVanillaAdvectionAndDiffusion()
        {
            const int pollSize = 256;
            const int windSize = 64;
            const float mapSize = 14336f;
            const float advSpeed = 40f;
            var rng = new Random(2026);

            var pollNative = new short[pollSize * pollSize];
            var pollRef = new short[pollSize * pollSize];
            var scratch = new short[pollSize * pollSize];
            var wind = new float[windSize * windSize * 2];

            for (int i = 0; i < pollNative.Length; i++)
            {
                short v = (short)rng.Next(0, 20000);
                pollNative[i] = v;
                pollRef[i] = v;
            }
            // Also verify edge index 65535 doesn't OOB
            pollNative[pollNative.Length - 1] = 25000;
            pollRef[pollRef.Length - 1] = 25000;

            for (int i = 0; i < windSize * windSize; i++)
            {
                wind[i * 2] = (float)(rng.NextDouble() * 4.0 - 2.0);
                wind[i * 2 + 1] = (float)(rng.NextDouble() * 4.0 - 2.0);
            }

            // Reference vanilla AirPollutionMoveJob with fade = 0
            var refScratch = new short[pollSize * pollSize];
            float cellSize = mapSize / pollSize;
            for (int i = 0; i < pollSize * pollSize; i++)
            {
                int ix = i % pollSize;
                int iy = i / pollSize;
                float cx = -0.5f * mapSize + (ix + 0.5f) * cellSize;
                float cz = -0.5f * mapSize + (iy + 0.5f) * cellSize;

                float wfx = (0.5f + cx / mapSize) * windSize;
                float wfz = (0.5f + cz / mapSize) * windSize;
                int wcx = MathUtil.Clamp((int)MathF.Floor(wfx), 0, windSize - 1);
                int wcz = MathUtil.Clamp((int)MathF.Floor(wfz), 0, windSize - 1);
                int wnx = Math.Min(windSize - 1, wcx + 1);
                int wnz = Math.Min(windSize - 1, wcz + 1);
                float tx = wfx - wcx;
                float tz = wfz - wcz;

                float vx00 = wind[(wcx + windSize * wcz) * 2];
                float vx10 = wind[(wnx + windSize * wcz) * 2];
                float vx01 = wind[(wcx + windSize * wnz) * 2];
                float vx11 = wind[(wnx + windSize * wnz) * 2];
                float wvx = Lerp(Lerp(vx00, vx10, tx), Lerp(vx01, vx11, tx), tz);

                float vy00 = wind[(wcx + windSize * wcz) * 2 + 1];
                float vy10 = wind[(wnx + windSize * wcz) * 2 + 1];
                float vy01 = wind[(wcx + windSize * wnz) * 2 + 1];
                float vy11 = wind[(wnx + windSize * wnz) * 2 + 1];
                float wvy = Lerp(Lerp(vy00, vy10, tx), Lerp(vy01, vy11, tx), tz);

                float ax = cx - advSpeed * wvx;
                float az = cz - advSpeed * wvy;

                float pfx = (0.5f + ax / mapSize) * pollSize - 0.5f;
                float pfz = (0.5f + az / mapSize) * pollSize - 0.5f;
                int pcx = MathUtil.Clamp((int)MathF.Floor(pfx), 0, pollSize - 2);
                int pcz = MathUtil.Clamp((int)MathF.Floor(pfz), 0, pollSize - 2);
                float ptx = pfx - pcx;
                float ptz = pfz - pcz;

                short p00 = pollRef[pcx + pollSize * pcz];
                short p10 = pollRef[pcx + 1 + pollSize * pcz];
                short p01 = pollRef[pcx + pollSize * (pcz + 1)];
                short p11 = pollRef[pcx + 1 + pollSize * (pcz + 1)];
                float sampled = Lerp(Lerp(p00, p10, ptx), Lerp(p01, p11, ptx), ptz);
                // Matches AVX2 _mm_packs_epi32 saturation instead of C# unchecked short wraparound on edge extrapolation.
                refScratch[i] = (short)MathUtil.Clamp((int)MathF.Round(sampled), short.MinValue, short.MaxValue);
            }

            var refOut = new short[pollSize * pollSize];
            for (int y = 0; y < pollSize; y++)
            {
                for (int x = 0; x < pollSize; x++)
                {
                    int idx = y * pollSize + x;
                    int p = refScratch[idx];
                    p += x > 0 ? (refScratch[idx - 1] >> 3) : 0;
                    p += x < pollSize - 1 ? (refScratch[idx + 1] >> 3) : 0;
                    p += y > 0 ? (refScratch[idx - pollSize] >> 3) : 0;
                    p += y < pollSize - 1 ? (refScratch[idx + pollSize] >> 3) : 0;
                    p -= refScratch[idx] >> 1;
                    refOut[idx] = (short)MathUtil.Clamp(p, 0, 32767);
                }
            }

            int processed;
            fixed (short* pPoll = pollNative)
            fixed (float* pWind = wind)
            fixed (short* pScratch = scratch)
            {
                processed = NativeAvx2TestHost.AirPollutionStep(
                    pPoll, pWind, pollSize, windSize, mapSize, advSpeed, 0f, 0xBEEFu, pScratch);
            }

            Assert.Equal(pollSize * pollSize, processed);
            int maxDiff = 0;
            long totalDiff = 0;
            string firstBad = "";
            for (int i = 0; i < pollNative.Length; i++)
            {
                int diff = Math.Abs(pollNative[i] - refOut[i]);
                totalDiff += diff;
                if (diff > maxDiff)
                {
                    maxDiff = diff;
                    firstBad = $"idx={i} (x={i % pollSize}, y={i / pollSize}) native={pollNative[i]} ref={refOut[i]} refScratch={refScratch[i]}";
                }
            }
            double meanDiff = (double)totalDiff / pollNative.Length;
            Assert.True(maxDiff <= 2, $"AirPollution maxDiff={maxDiff} exceeded 2 rounding units. Worst: {firstBad}");
            Assert.True(meanDiff < 0.05, $"AirPollution meanDiff={meanDiff:F5} too high.");

            // Also verify non-zero stochastic fade stays strictly in [0, 32767]
            fixed (short* pPoll = pollNative)
            fixed (float* pWind = wind)
            fixed (short* pScratch = scratch)
            {
                NativeAvx2TestHost.AirPollutionStep(
                    pPoll, pWind, pollSize, windSize, mapSize, advSpeed, 3.7f, 0xCAFEBABEu, pScratch);
            }
            for (int i = 0; i < pollNative.Length; i++)
            {
                Assert.InRange((int)pollNative[i], 0, 32767);
            }
        }

        [Fact]
        public unsafe void NativeAvx2_WindPressureSlice_MatchesVanillaAll65536Cells()
        {
            const int rx = 64, ry = 64, rz = 16;
            const int count = rx * ry * rz;
            const float wx = 1.8f, wy = -0.7f;
            var rng = new Random(99);
            var nativeCells = new float[count * 4];
            var refCells = new float[count * 4];
            for (int i = 0; i < nativeCells.Length; i++)
            {
                float v = (float)(rng.NextDouble() * 10.0 - 5.0);
                nativeCells[i] = v;
                refCells[i] = v;
            }

            // Vanilla C# UpdatePressureJob
            float wLen = MathF.Sqrt(wx * wx + wy * wy);
            float nwx = wx / wLen;
            float nwy = wy / wLen;
            for (int index = 0; index < count; index++)
            {
                int x = index % rx;
                int y = (index / rx) % ry;
                int z = index / (rx * ry);
                bool b0x = x == 0, b0y = y == 0, b0z = z == 0;
                bool b1x = x >= rx - 1, b1y = y >= ry - 1, b1z = z >= rz - 1;
                if (!b1x && !b1y && !b1z)
                {
                    float p = refCells[index * 4];
                    p -= refCells[index * 4 + 1] + refCells[index * 4 + 2] + refCells[index * 4 + 3];
                    if (!b0x) p += refCells[(index - 1) * 4 + 1];
                    if (!b0y) p += refCells[(index - rx) * 4 + 2];
                    if (!b0z) p += refCells[(index - rx * ry) * 4 + 3];
                    refCells[index * 4] = p;
                }
                if (b0x || b0y || b1x || b1y)
                {
                    float dx = x - rx / 2;
                    float dy = y - ry / 2;
                    float len = MathF.Sqrt(dx * dx + dy * dy);
                    float dot = (dx / len) * nwx + (dy / len) * nwy;
                    float zPow = MathF.Pow((1f + z) / (1f + rz), 1f / 7f);
                    float step = 0.1f * (2f - dot);
                    float target = (40f - 20f * (1f + dot)) * wLen * zPow;
                    float p = refCells[index * 4];
                    refCells[index * 4] = target > p ? MathF.Min(target, p + step) : MathF.Max(target, p - step);
                }
            }

            int processed;
            fixed (float* pCells = nativeCells)
            {
                processed = NativeAvx2TestHost.WindPressureSlice(pCells, rx, ry, rz, 0, rz, wx, wy);
            }

            Assert.Equal(count, processed);
            float maxErr = 0f;
            for (int i = 0; i < count; i++)
            {
                Assert.False(float.IsNaN(nativeCells[i * 4]));
                float err = MathF.Abs(nativeCells[i * 4] - refCells[i * 4]);
                if (err > maxErr) maxErr = err;
                // Velocities must NEVER be mutated
                Assert.Equal(refCells[i * 4 + 1], nativeCells[i * 4 + 1]);
                Assert.Equal(refCells[i * 4 + 2], nativeCells[i * 4 + 2]);
                Assert.Equal(refCells[i * 4 + 3], nativeCells[i * 4 + 3]);
            }
            Assert.True(maxErr < 1e-4f, $"WindPressure maxErr={maxErr}");
        }

        [Fact]
        public unsafe void NativeAvx2_TrafficAmbienceSwap_IsBitExactWithVanilla()
        {
            const int count = 4099; // non-multiple of 4 to also verify scalar tail
            var rng = new Random(555);
            var cells = new float[count * 2];
            var origAcc = new float[count];
            for (int i = 0; i < count; i++)
            {
                float a = (float)(rng.NextDouble() * 100.0);
                origAcc[i] = a;
                cells[i * 2] = a;
                cells[i * 2 + 1] = -999f;
            }

            int processed;
            fixed (float* pCells = cells)
            {
                processed = NativeAvx2TestHost.TrafficAmbienceSwap(pCells, count);
            }

            Assert.Equal(count, processed);
            for (int i = 0; i < count; i++)
            {
                Assert.Equal(0f, cells[i * 2]);
                Assert.Equal(origAcc[i], cells[i * 2 + 1]);
            }
        }

        [Fact]
        public unsafe void NativeAvx2_FrameStatsReduction_MatchesManagedExact()
        {
            const int count = 240;
            var rng = new Random(314);
            var main = new float[count];
            var game = new float[count];
            var render = new float[count];
            var gpu = new float[count];
            var delta = new float[count];
            double refMain = 0, refGame = 0, refRender = 0, refGpu = 0, refDelta = 0;
            int refGb = 0;

            for (int i = 0; i < count; i++)
            {
                main[i] = (float)(rng.NextDouble() * 20.0 + 1.0);
                game[i] = main[i] * 0.7f;
                render[i] = main[i] * 0.3f;
                gpu[i] = (float)(rng.NextDouble() * 25.0 + 1.0);
                delta[i] = MathF.Max(main[i], gpu[i]);
                refMain += main[i];
                refGame += game[i];
                refRender += render[i];
                refGpu += gpu[i];
                refDelta += delta[i];
                if (gpu[i] > main[i]) refGb++;
            }

            float* sums = stackalloc float[5];
            int gb = 0;
            int processed;
            fixed (float* pMain = main)
            fixed (float* pGame = game)
            fixed (float* pRender = render)
            fixed (float* pGpu = gpu)
            fixed (float* pDelta = delta)
            {
                processed = NativeAvx2TestHost.FrameStatsReduce(pMain, pGame, pRender, pGpu, pDelta, count, sums, &gb);
            }

            Assert.Equal(count, processed);
            Assert.Equal(refGb, gb);
            Assert.True(Math.Abs(sums[0] - refMain) < 1e-2);
            Assert.True(Math.Abs(sums[1] - refGame) < 1e-2);
            Assert.True(Math.Abs(sums[2] - refRender) < 1e-2);
            Assert.True(Math.Abs(sums[3] - refGpu) < 1e-2);
            Assert.True(Math.Abs(sums[4] - refDelta) < 1e-2);
        }

        [Fact]
        public unsafe void NativeAvx2_ZoneAmbienceSwap_IsBitExactWithVanilla()
        {
            const int count = 4096;
            const int floatsPerCell = 40; // 20 acc + 20 value
            var rng = new Random(404);
            var cells = new float[count * floatsPerCell];
            var origAcc = new float[count * 20];
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < 20; k++)
                {
                    float a = (float)(rng.NextDouble() * 500.0 - 100.0);
                    origAcc[i * 20 + k] = a;
                    cells[i * floatsPerCell + k] = a;
                    cells[i * floatsPerCell + 20 + k] = -777f;
                }
            }

            int processed;
            fixed (float* pCells = cells)
            {
                processed = NativeAvx2TestHost.ZoneAmbienceSwap(pCells, count);
            }

            Assert.Equal(count, processed);
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < 20; k++)
                {
                    Assert.Equal(0f, cells[i * floatsPerCell + k]);
                    Assert.Equal(origAcc[i * 20 + k], cells[i * floatsPerCell + 20 + k]);
                }
            }
        }

        [Fact]
        public unsafe void NativeAvx2_CopyFloat2_IsBitExactWithVanilla()
        {
            const int count = 4099; // exercises 4x unrolled 32-float, 8-float, and scalar tail
            var rng = new Random(808);
            var src = new float[count * 2];
            var dst = new float[count * 2];
            for (int i = 0; i < src.Length; i++)
            {
                src[i] = (float)(rng.NextDouble() * 1000.0 - 500.0);
                dst[i] = float.NaN;
            }

            int processed;
            fixed (float* pSrc = src)
            fixed (float* pDst = dst)
            {
                processed = NativeAvx2TestHost.CopyFloat2(pSrc, pDst, count);
            }

            Assert.Equal(count, processed);
            for (int i = 0; i < src.Length; i++)
            {
                Assert.Equal(src[i], dst[i]);
            }
        }

        [Fact]
        public unsafe void NativeAvx2_GroundWaterStep_IsBitExactWithVanilla()
        {
            const int size = 256;
            const int count = size * size;
            const float replenish = 0.004f;
            const int purification = 2;
            var rng = new Random(2027);

            var nativeMap = new short[count * 3];
            var refMap = new short[count * 3];
            var tmpNative = new int[count * 2];
            var tmpRef = new int[count * 2];

            // Build realistic dry + wet aquifer clusters (including borders and heavily polluted cells)
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int idx = y * size + x;
                    bool wet = ((x >= 10 && x <= 70 && y >= 15 && y <= 85) ||
                                (x >= 180 && x <= 255 && y >= 190 && y <= 255) ||
                                (x == 0 && y == 0) || (x == 255 && y == 255) || (x == 128 && y == 128));
                    short maxV = wet ? (short)rng.Next(2000, 10001) : (short)0;
                    short amt = wet ? (short)rng.Next(0, maxV + 1) : (short)0;
                    short pol = (wet && amt > 0 && rng.Next(3) == 0) ? (short)rng.Next(0, amt + 1) : (short)0;

                    nativeMap[idx * 3] = amt;
                    nativeMap[idx * 3 + 1] = pol;
                    nativeMap[idx * 3 + 2] = maxV;
                    refMap[idx * 3] = amt;
                    refMap[idx * 3 + 1] = pol;
                    refMap[idx * 3 + 2] = maxV;
                }
            }

            // Exact vanilla GroundWaterTickJob reference
            static void RefPoll(short[] m, int i1, int i2, int[] t)
            {
                int a1 = m[i1 * 3], p1 = m[i1 * 3 + 1];
                int a2 = m[i2 * 3], p2 = m[i2 * 3 + 1];
                int num = p1 + p2;
                int num2 = a1 + a2;
                int target = num2 > 0 ? (a1 * num / num2) : 0;
                int d = MathUtil.Clamp((target - p1) / 4, -(a2 - p2) / 4, (a1 - p1) / 4);
                t[i1 * 2 + 1] += d;
                t[i2 * 2 + 1] -= d;
            }
            static void RefFlow(short[] m, int i1, int i2, int[] t)
            {
                int a1 = m[i1 * 3], p1 = m[i1 * 3 + 1], m1 = m[i1 * 3 + 2];
                int a2 = m[i2 * 3], p2 = m[i2 * 3 + 1], m2 = m[i2 * 3 + 2];
                int t1x = t[i1 * 2], t1y = t[i1 * 2 + 1];
                int t2x = t[i2 * 2], t2y = t[i2 * 2 + 1];
                float num = (a1 + t1x != 0) ? (1f * (float)(p1 + t1y) / (float)(a1 + t1x)) : 0f;
                float num2 = (a2 + t2x != 0) ? (1f * (float)(p2 + t2y) / (float)(a2 + t2x)) : 0f;
                int num3 = a1 - m1;
                int num4 = MathUtil.Clamp((a2 - m2 - num3) / 4, -a1 / 4, a2 / 4);
                t[i1 * 2] += num4;
                t[i2 * 2] -= num4;
                int num5 = 0;
                if (num4 > 0) num5 = (int)((float)num4 * num2);
                else if (num4 < 0) num5 = (int)((float)num4 * num);
                t[i1 * 2 + 1] += num5;
                t[i2 * 2 + 1] -= num5;
            }

            for (int i = 0; i < count; i++)
            {
                int x = i % size, y = i / size;
                if (x < size - 1) RefPoll(refMap, i, i + 1, tmpRef);
                if (y < size - 1) RefPoll(refMap, i, i + size, tmpRef);
            }
            for (int i = 0; i < count; i++)
            {
                int x = i % size, y = i / size;
                if (x < size - 1) RefFlow(refMap, i, i + 1, tmpRef);
                if (y < size - 1) RefFlow(refMap, i, i + size, tmpRef);
            }
            for (int i = 0; i < count; i++)
            {
                short a = refMap[i * 3], p = refMap[i * 3 + 1], m = refMap[i * 3 + 2];
                short newA = (short)Math.Min(a + tmpRef[i * 2] + (int)MathF.Ceiling(replenish * (float)m), (int)m);
                short newP = (short)MathUtil.Clamp(p + tmpRef[i * 2 + 1] - purification, 0, newA);
                refMap[i * 3] = newA;
                refMap[i * 3 + 1] = newP;
            }

            int processed;
            fixed (short* pMap = nativeMap)
            fixed (int* pTmp = tmpNative)
            {
                processed = NativeAvx2TestHost.GroundWaterStep(pMap, size, replenish, purification, pTmp);
            }

            Assert.Equal(count, processed);
            for (int i = 0; i < count * 3; i++)
            {
                Assert.Equal(refMap[i], nativeMap[i]);
            }
        }

        [Fact]
        public unsafe void NativeAvx2_WindVelocitySlice_MatchesVanillaAll65536Cells()
        {
            const int rx = 64, ry = 64, rz = 16;
            const int count = rx * ry * rz;
            const float minY = 0f, maxY = 1024f, layerH = 64f;
            const float airSlow = 0.995f, terrainSlow = 0.99f, vertSlow = 0.9f, change = 0.02f;

            var rng = new Random(1337);
            var nativeCells = new float[count * 4];
            var refCells = new float[count * 4];
            var heights2D = new float[rx * ry];

            for (int i = 0; i < nativeCells.Length; i++)
            {
                float v = (float)(rng.NextDouble() * 20.0 - 10.0);
                nativeCells[i] = v;
                refCells[i] = v;
            }
            for (int i = 0; i < heights2D.Length; i++)
            {
                heights2D[i] = (float)(rng.NextDouble() * 400.0);
            }

            // Vanilla UpdateWindVelocityJob reference across all Z slices 0..rz-2
            for (int z = 0; z < rz - 1; z++)
            {
                float cellY = minY + (maxY - minY) * (((float)z + 0.5f) / (float)rz);
                for (int y = 0; y < ry - 1; y++)
                {
                    for (int x = 0; x < rx - 1; x++)
                    {
                        int idx = x + y * rx + z * rx * ry;
                        int idxY1 = idx + rx;
                        int idxX1 = idx + 1;
                        int idxZ1 = idx + rx * ry;

                        float h0 = heights2D[x + y * rx];
                        float hY1 = heights2D[x + (y + 1) * rx];
                        float hX1 = heights2D[(x + 1) + y * rx];

                        float num5 = MathUtil.Clamp((0.5f * (layerH + h0 + hY1) - cellY) / layerH, 0f, 1f);
                        float num6 = MathUtil.Clamp((0.5f * (layerH + h0 + hX1) - cellY) / layerH, 0f, 1f);

                        float p = refCells[idx * 4];
                        float pX1 = refCells[idxX1 * 4];
                        float pY1 = refCells[idxY1 * 4];
                        float pZ1 = refCells[idxZ1 * 4];

                        refCells[idx * 4 + 1] = refCells[idx * 4 + 1] * (airSlow + (terrainSlow - airSlow) * num6) + change * (1f - num6) * (p - pX1);
                        refCells[idx * 4 + 2] = refCells[idx * 4 + 2] * (airSlow + (terrainSlow - airSlow) * num5) + change * (1f - num5) * (p - pY1);
                        refCells[idx * 4 + 3] = refCells[idx * 4 + 3] * vertSlow + change * (p - pZ1);
                    }
                }
            }

            int processed;
            fixed (float* pCells = nativeCells)
            fixed (float* pHeights = heights2D)
            {
                processed = NativeAvx2TestHost.WindVelocitySlice(
                    pCells, pHeights, rx, ry, rz, 0, rz - 1,
                    minY, maxY, layerH, airSlow, terrainSlow, vertSlow, change);
            }

            Assert.Equal(rx * ry * (rz - 1), processed);
            float maxErr = 0f;
            for (int i = 0; i < count; i++)
            {
                // Pressure must NEVER be mutated
                Assert.Equal(refCells[i * 4], nativeCells[i * 4]);
                for (int c = 1; c < 4; c++)
                {
                    Assert.False(float.IsNaN(nativeCells[i * 4 + c]));
                    float err = MathF.Abs(nativeCells[i * 4 + c] - refCells[i * 4 + c]);
                    if (err > maxErr) maxErr = err;
                }
            }
            Assert.True(maxErr < 1e-4f, $"WindVelocity maxErr={maxErr}");
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static unsafe class NativeAvx2TestHost
        {
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            private static extern IntPtr LoadLibraryW(string path);

            [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
            private static extern IntPtr GetProcAddress(IntPtr module, string name);

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate uint GetCapsDel();

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate int NoiseDel(short* map, int size);

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate int GroundDel(short* map, int count, float fade, uint seed);

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate int AirDel(short* poll, float* wind, int ps, int ws, float ms, float adv, float fade, uint seed, short* scratch);

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate int WindDel(float* cells, int rx, int ry, int rz, int zs, int ze, float wx, float wy);

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate int TrafficDel(float* cells, int count);

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate int FrameDel(float* m, float* g, float* r, float* gpu, float* d, int count, float* sums, int* gb);

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate int ZoneAmbDel(float* cells, int count);

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate int CopyFloat2Del(float* src, float* dst, int count);

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate int GroundWaterDel(short* map, int size, float replenish, int purification, int* tmpXy);

            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            public delegate int WindVelDel(float* cells, float* h2d, int rx, int ry, int rz, int zs, int ze, float minY, float maxY, float lh, float airS, float terS, float vS, float cf);

            private static readonly IntPtr Module;
            public static readonly GetCapsDel GetCpuCaps;
            public static readonly NoiseDel NoisePollutionStep;
            public static readonly GroundDel GroundPollutionFade;
            public static readonly AirDel AirPollutionStep;
            public static readonly WindDel WindPressureSlice;
            public static readonly WindVelDel WindVelocitySlice;
            public static readonly TrafficDel TrafficAmbienceSwap;
            public static readonly FrameDel FrameStatsReduce;
            public static readonly ZoneAmbDel ZoneAmbienceSwap;
            public static readonly CopyFloat2Del CopyFloat2;
            public static readonly GroundWaterDel GroundWaterStep;

            static NativeAvx2TestHost()
            {
                string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
                string dllPath = Path.Combine(root, "Native", "BetterFPS_Avx2.dll");
                Assert.True(File.Exists(dllPath), "Missing native AVX2 DLL at " + dllPath);
                Module = LoadLibraryW(dllPath);
                Assert.NotEqual(IntPtr.Zero, Module);

                GetCpuCaps = Bind<GetCapsDel>("bfps_get_cpu_caps");
                NoisePollutionStep = Bind<NoiseDel>("bfps_noise_pollution_step_avx2");
                GroundPollutionFade = Bind<GroundDel>("bfps_ground_pollution_fade_avx2");
                AirPollutionStep = Bind<AirDel>("bfps_air_pollution_step_avx2");
                WindPressureSlice = Bind<WindDel>("bfps_wind_pressure_slice_avx2");
                WindVelocitySlice = Bind<WindVelDel>("bfps_wind_velocity_slice_avx2");
                TrafficAmbienceSwap = Bind<TrafficDel>("bfps_traffic_ambience_swap_avx2");
                FrameStatsReduce = Bind<FrameDel>("bfps_frame_stats_avx2");
                ZoneAmbienceSwap = Bind<ZoneAmbDel>("bfps_zone_ambience_swap_avx2");
                CopyFloat2 = Bind<CopyFloat2Del>("bfps_copy_float2_avx2");
                GroundWaterStep = Bind<GroundWaterDel>("bfps_ground_water_step_avx2");
            }

            private static T Bind<T>(string name) where T : class
            {
                IntPtr p = GetProcAddress(Module, name);
                Assert.NotEqual(IntPtr.Zero, p);
                return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
            }
        }

        [Fact]
        public void WeightedStaggerPlanner_SpreadsHeavySystemsAndAvoidsBucketZero()
        {
            var weights = new[] { 1.0, 4.0, 1.0, 3.0, 2.5, 1.0 };
            int[] offsets = WeightedStaggerPlanner.RebalanceOffsets(weights, 3, avoidBucket: 0);

            Assert.Equal(weights.Length, offsets.Length);
            // Heaviest (4.0, index 1) and 2nd heaviest (3.0, index 3) must be placed in distinct non-zero buckets
            Assert.NotEqual(0, offsets[1]);
            Assert.NotEqual(0, offsets[3]);
            Assert.NotEqual(offsets[1], offsets[3]);

            // 40 uniform systems with stride 3 distribute 13/13/14
            var loads = new double[3];
            var counts = new int[3];
            for (int i = 0; i < 40; i++)
            {
                counts[WeightedStaggerPlanner.AssignBucket(loads, 1.0, avoidBucket: 0)]++;
            }
            Assert.InRange(counts[0], 13, 14);
            Assert.InRange(counts[1], 13, 14);
            Assert.InRange(counts[2], 13, 14);
            Assert.Equal(40, counts[0] + counts[1] + counts[2]);

            Assert.False(WeightedStaggerPlanner.ShouldSkip(2, 1, 3)); // (2+1)%3 == 0
            Assert.True(WeightedStaggerPlanner.ShouldSkip(2, 0, 3));
        }

        [Fact]
        public void GcCollectionTracker_HandlesBoehmNonGenerationalAndGenerational()
        {
            // Non-generational Boehm runtime mirrors gen0 into gen1 and gen2
            var boehm = new GcCollectionTracker();
            boehm.SampleValues(2, 10, 10, 10);
            Assert.True(boehm.IsNonGenerational);
            GcCollectionDelta d1 = boehm.SampleValues(2, 11, 11, 11);
            Assert.True(d1.AnyOccurred);
            Assert.True(d1.IsNonGenerational);
            Assert.Equal(1, d1.EffectiveEvents); // NOT 3!

            // True generational collector
            var gen = new GcCollectionTracker();
            gen.SampleValues(2, 10, 3, 1);
            Assert.False(gen.IsNonGenerational);
            GcCollectionDelta d2 = gen.SampleValues(2, 12, 4, 1);
            Assert.True(d2.AnyOccurred);
            Assert.False(d2.IsNonGenerational);
            Assert.Equal(3, d2.EffectiveEvents);
        }

        [Fact]
        public void DualSpikeTrackerCore_TracksAbsoluteRelativeAndGcCorrelation()
        {
            var tracker = new DualSpikeTrackerCore();
            var noGc = new GcCollectionDelta { AnyOccurred = false };
            var withGc = new GcCollectionDelta { AnyOccurred = true, IsNonGenerational = true, Gen0Delta = 1, Gen1Delta = 1, Gen2Delta = 1, EffectiveEvents = 1 };

            // Normal frame -> ignored
            Assert.False(tracker.Observe(1, 0.1, 10.0f, 8f, 6f, 2f, 7f, 10.0f, in noGc, "MainLoop", 8, "", "", false, 0));
            // Relative-only spike: 30ms with 10ms median (>= max(28, 22), < 33.3)
            Assert.True(tracker.Observe(2, 0.2, 30.0f, 28f, 24f, 4f, 12f, 10.0f, in noGc, "GameSimulation", 22, "WindSimulationSystem", "Game", false, 1.9));
            // Abs+Rel spike with GC
            Assert.True(tracker.Observe(3, 0.3, 45.0f, 45f, 38f, 7f, 18f, 10.0f, in withGc, "MainLoop", 40, "UIUpdateSystem", "Game", false, 10.0));

            Assert.Equal(2, tracker.TotalSpikes);
            Assert.Equal(1, tracker.AbsoluteSpikes);
            Assert.Equal(2, tracker.RelativeSpikes);
            Assert.Equal(1, tracker.GcCorrelatedSpikes);

            List<FrameSpikeRecord> top = tracker.BuildTopSpikes(5);
            Assert.Equal(2, top.Count);
            Assert.Equal(45.0f, top[0].FrameMs);
            Assert.True(top[0].GcOccurred);
            Assert.Equal("UIUpdateSystem", top[0].TopSystemName);
        }

        [Fact]
        public void AdaptiveIncrementalGcCore_RespectsHeadroomAndAutoDisablesOnP99Regression()
        {
            var gc = new AdaptiveIncrementalGcCore();
            Assert.Equal(0f, gc.EvaluateBudgetMs(10f, 9.5f, false, false));      // <1ms headroom
            Assert.Equal(0.15f, gc.EvaluateBudgetMs(10f, 8.5f, false, false));   // 1..2ms
            Assert.Equal(0.30f, gc.EvaluateBudgetMs(10f, 7.5f, false, false));   // 2..3ms
            Assert.Equal(0.50f, gc.EvaluateBudgetMs(10f, 6.0f, false, false));   // 3..5ms
            Assert.Equal(0.75f, gc.EvaluateBudgetMs(10f, 4.0f, false, false));   // >=5ms
            Assert.Equal(2.0f, gc.EvaluateBudgetMs(10f, 15.0f, true, true));     // paused + high RAM

            // Watchdog captures 15ms baseline, trips after 3 consecutive >15% & >+3ms windows
            Assert.False(gc.EvaluateP99Watchdog(15.0f, 0.0, true));
            Assert.False(gc.EvaluateP99Watchdog(22.0f, 5.1, true));
            Assert.False(gc.EvaluateP99Watchdog(22.0f, 10.2, true));
            Assert.True(gc.EvaluateP99Watchdog(22.0f, 15.3, true));
            Assert.True(gc.AutoDisabled);
            Assert.Equal(0f, gc.EvaluateBudgetMs(10f, 2.0f, true, true));
        }

        [Fact]
        public void RamPressurePolicy_NeverIncreasesVtCacheAndEnforcesTierLimits()
        {
            // CRITICAL: out-of-range / garbage VT values (like observed 1,869,377,347 MB) must be ignored
            Assert.Equal(0, RamPressurePolicy.ComputeTargetVtCpuCacheMb(1869377347, MemoryOptimizationMode.Balanced, 0.90));
            Assert.Equal(0, RamPressurePolicy.ComputeTargetVtCpuCacheMb(8192, MemoryOptimizationMode.LowMemory, 0.90));
            Assert.Equal(0, RamPressurePolicy.ComputeTargetVtCpuCacheMb(8, MemoryOptimizationMode.Balanced, 0.90));
            Assert.Equal(0, RamPressurePolicy.ComputeTargetVtCpuCacheMb(0, MemoryOptimizationMode.Balanced, 0.90));
            Assert.Equal(0, RamPressurePolicy.ComputeTargetVtCpuCacheMb(-1, MemoryOptimizationMode.Balanced, 0.90));

            // CRITICAL: 64 MB original VT cache must NEVER be inflated
            Assert.Equal(64, RamPressurePolicy.ComputeTargetVtCpuCacheMb(64, MemoryOptimizationMode.Performance, 0.50));
            Assert.Equal(64, RamPressurePolicy.ComputeTargetVtCpuCacheMb(64, MemoryOptimizationMode.Balanced, 0.90));
            Assert.Equal(64, RamPressurePolicy.ComputeTargetVtCpuCacheMb(64, MemoryOptimizationMode.LowMemory, 0.92));

            // Larger VT cache shrinks cleanly under pressure
            Assert.Equal(512, RamPressurePolicy.ComputeTargetVtCpuCacheMb(512, MemoryOptimizationMode.Performance, 0.95));
            Assert.Equal(256, RamPressurePolicy.ComputeTargetVtCpuCacheMb(512, MemoryOptimizationMode.Balanced, 0.90));
            Assert.Equal(64, RamPressurePolicy.ComputeTargetVtCpuCacheMb(512, MemoryOptimizationMode.LowMemory, 0.90));

            // Balanced keeps persistent upload buffer & skips mip discard below 90%
            RamTuningDecision bal = RamPressurePolicy.Evaluate(
                MemoryOptimizationMode.Balanced, 20000, 24476, 64, 4, true, 64, true, 60.0, 200.0, 0.0);
            Assert.True(bal.AsyncUploadPersistentBuffer);
            Assert.False(bal.DiscardUnusedMips);
            Assert.Equal(2, bal.AsyncUploadTimeSlice);
            Assert.False(bal.ClearUiImageCache); // 81.7% < 88%

            // UI cache cleanup must NOT fire during post-load streaming (<30s), even when paused & RAM >= 88%
            Assert.False(RamPressurePolicy.ShouldClearUiImageCache(MemoryOptimizationMode.Balanced, 0.89, true, 2.0, 200.0, 0.0));
            // UI cache cleanup allowed when paused, >=30s after load, RAM >= 88%, and cooldown >= 180s
            Assert.True(RamPressurePolicy.ShouldClearUiImageCache(MemoryOptimizationMode.Balanced, 0.89, true, 35.0, 200.0, 0.0));
            Assert.False(RamPressurePolicy.ShouldClearUiImageCache(MemoryOptimizationMode.Balanced, 0.89, true, 35.0, 200.0, 100.0));
            Assert.False(RamPressurePolicy.ShouldClearUiImageCache(MemoryOptimizationMode.Balanced, 0.89, false, 60.0, 200.0, 0.0));

            // LowMemory disables persistent buffer and enables mip discard
            RamTuningDecision low = RamPressurePolicy.Evaluate(
                MemoryOptimizationMode.LowMemory, 20000, 24476, 64, 4, true, 64, true, 60.0, 200.0, 0.0);
            Assert.False(low.AsyncUploadPersistentBuffer);
            Assert.True(low.DiscardUnusedMips);
            Assert.Equal(32, low.AsyncUploadBufferSize);

            // Codex P0-4: Balanced must NEVER enable DiscardUnusedMips even at 95% OS RAM
            RamTuningDecision balHigh = RamPressurePolicy.Evaluate(
                MemoryOptimizationMode.Balanced, 23300, 24476, 128, 4, true, 64, true, 60.0, 200.0, 0.0);
            Assert.False(balHigh.DiscardUnusedMips);
        }

        [Fact]
        public void WeightedStaggerPlanner_RebalancesInPlaceForDynamicIntervals()
        {
            var weights = new[] { 1.0, 4.0, 2.0, 3.0, 1.5, 1.0 };
            var offsets = new int[weights.Length];
            var order = new int[weights.Length];
            var loads = new double[8];

            // Stride 3 -> valid [0..2], heaviest 2 placed in distinct non-zero buckets
            WeightedStaggerPlanner.RebalanceOffsetsInPlace(weights, weights.Length, 3, 0, offsets, order, loads);
            for (int i = 0; i < weights.Length; i++) Assert.InRange(offsets[i], 0, 2);
            Assert.NotEqual(0, offsets[1]);
            Assert.NotEqual(0, offsets[3]);
            Assert.NotEqual(offsets[1], offsets[3]);

            // Dynamic switch to stride 2 -> valid [0..1] with no bucket-0 exclusion starving half
            WeightedStaggerPlanner.RebalanceOffsetsInPlace(weights, weights.Length, 2, -1, offsets, order, loads);
            int c0 = 0, c1 = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                Assert.InRange(offsets[i], 0, 1);
                if (offsets[i] == 0) c0++; else c1++;
            }
            Assert.True(c0 > 0 && c1 > 0);
            // Offset normalization inside ShouldSkip prevents stride drift
            Assert.False(WeightedStaggerPlanner.ShouldSkip(0, 4, 2)); // (0 + 4%2) % 2 == 0
        }

        [Fact]
        public void AdaptiveIncrementalGcCore_ResetsWindowExecutionFlagAutomatically()
        {
            var gc = new AdaptiveIncrementalGcCore();
            Assert.False(gc.EvaluateP99Watchdog(15.0f, 0.0));
            gc.RecordExecution(0.5f);
            Assert.Equal(1, gc.CallsInCurrentWindow);

            // First 5s window sees the call and counts 1 regression
            Assert.False(gc.EvaluateP99Watchdog(25.0f, 5.1));
            Assert.Equal(0, gc.CallsInCurrentWindow);

            // Next 3 windows have NO GC executions -> must NOT trip watchdog!
            Assert.False(gc.EvaluateP99Watchdog(25.0f, 10.2));
            Assert.False(gc.EvaluateP99Watchdog(25.0f, 15.3));
            Assert.False(gc.EvaluateP99Watchdog(25.0f, 20.4));
            Assert.False(gc.AutoDisabled);
        }

        [Fact]
        public void ManagedAllocationTracker_ComputesPositiveRateAndGcFrameStats()
        {
            var t = new ManagedAllocationTracker();
            t.SampleHeap(100L * 1024 * 1024, 1.0);
            t.SampleHeap(110L * 1024 * 1024, 2.0); // +10 MB/s
            Assert.Equal(110.0, t.PeakHeapMb, 2);
            Assert.Equal(10.0, t.AllocRateMbPerSec, 2);
            Assert.Equal(10.0, t.TotalPositiveAllocMb, 2);

            // GC sweep drops heap -> rate stays positive (decayed), peak preserved
            t.SampleHeap(80L * 1024 * 1024, 3.0);
            Assert.Equal(110.0, t.PeakHeapMb, 2);
            Assert.True(t.AllocRateMbPerSec > 0.0);
            Assert.Equal(10.0, t.TotalPositiveAllocMb, 2);

            t.RecordGcFrame(1, 48.5);
            t.RecordGcFrame(1, 69.2);
            Assert.Equal(2, t.GcEventCount);
            Assert.Equal(117.7, t.GcFrameTotalMs, 2);
            Assert.Equal(69.2, t.GcFrameMaxMs, 2);
        }

        [Fact]
        public void SystemProfilerAggregator_RecordsIndexedPhasesLockFreeAndResets()
        {
            var agg = new SystemProfilerAggregator();
            agg.RecordPhaseById(5, "MainLoop", 12.5);
            agg.RecordPhaseById(5, "MainLoop", 17.5);
            agg.RecordPhaseById(7, "GameSimulation", 4.0);

            ProfilerSnapshot snap = agg.BuildSnapshot(10, 10);
            Assert.Equal(2, snap.PhaseTotals.Count);
            Assert.Equal("MainLoop", snap.PhaseTotals[0].PhaseName);
            Assert.Equal(15.0, snap.PhaseTotals[0].TotalAvgMs, 3);
            Assert.Equal("GameSimulation", snap.PhaseTotals[1].PhaseName);

            agg.Reset();
            ProfilerSnapshot afterReset = agg.BuildSnapshot(10, 10);
            Assert.Empty(afterReset.PhaseTotals);
        }

        [Fact]
        public void FrameStatsRingBuffer_DefersSortingToFourHzAndComputesMedian()
        {
            var buf = new FrameStatsRingBuffer();
            for (int i = 0; i < 40; i++)
            {
                buf.Push(8f, 6f, 2f, 7f, 10f);
            }
            buf.Push(30f, 25f, 5f, 10f, 30f);

            FrameStatsSummary s1 = buf.GetSummary(1.0, false);
            int sortsAfterFirst = buf.SortCount;
            Assert.Equal(1, sortsAfterFirst);
            Assert.Equal(10f, s1.MedianFrameMs);

            // Within 250 ms -> must NOT re-sort
            FrameStatsSummary s2 = buf.GetSummary(1.10, false);
            Assert.Equal(sortsAfterFirst, buf.SortCount);
            Assert.Equal(s1.P99FrameMs, s2.P99FrameMs);

            // After 250 ms -> sorts again
            FrameStatsSummary s3 = buf.GetSummary(1.30, false);
            Assert.Equal(sortsAfterFirst + 1, buf.SortCount);
            Assert.Equal(30f, s3.P99FrameMs);
        }

        [Fact]
        public void ExternalThrottleCompatPolicy_YieldsCountSystemsOnlyWhenBigCityCountPaceActive()
        {
            Assert.False(ExternalThrottleCompatPolicy.ShouldYieldLateSimThrottle("Game.Simulation.CountHouseholdDataSystem", false));
            Assert.False(ExternalThrottleCompatPolicy.ShouldYieldLateSimThrottle("Game.Simulation.WindSimulationSystem", true));

            Assert.True(ExternalThrottleCompatPolicy.ShouldYieldLateSimThrottle("Game.Simulation.CountHouseholdDataSystem", true));
            Assert.True(ExternalThrottleCompatPolicy.ShouldYieldLateSimThrottle("Game.Simulation.CountCompanyDataSystem", true));
            Assert.True(ExternalThrottleCompatPolicy.ShouldYieldLateSimThrottle("Game.Simulation.CountResidentialPropertySystem", true));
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
