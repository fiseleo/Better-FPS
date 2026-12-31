using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BetterFPS.Domain;
using BetterFPS.Infrastructure;
using BetterFPS.Patches;
using BetterFPS.Systems;
using Colossal.UI.Binding;
using Game.SceneFlow;
using Game.UI;
using UnityEngine;
using UnityEngine.Scripting;

namespace BetterFPS.Presentation
{
    public sealed partial class BetterFpsUiBridgeSystem : UISystemBase
    {
        private const string Group = "bfps";

        private BetterFpsSettings _settings;
        private BetterFpsGovernorSystem _governorSystem;
        private BetterFpsRenderControllerSystem _renderSystem;

        private ValueBinding<bool> _visibleBinding;
        private ValueBinding<bool> _panelOpenBinding;
        private ValueBinding<string> _payloadBinding;

        private bool _panelOpen;
        private float _nextPublishTime;
        private readonly StringBuilder _sb = new StringBuilder(2048);

        public void Initialize(
            BetterFpsSettings settings,
            BetterFpsGovernorSystem governorSystem,
            BetterFpsRenderControllerSystem renderSystem)
        {
            _settings = settings;
            _governorSystem = governorSystem;
            _renderSystem = renderSystem;
        }

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();

            _visibleBinding = new ValueBinding<bool>(Group, "visible", true);
            _panelOpenBinding = new ValueBinding<bool>(Group, "panelOpen", false);
            _payloadBinding = new ValueBinding<string>(Group, "payload", "{}", ValueWriters.Nullable(new StringWriter()));

            AddBinding(_visibleBinding);
            AddBinding(_panelOpenBinding);
            AddBinding(_payloadBinding);

            AddBinding(new TriggerBinding(Group, "togglePanel", OnTogglePanel));
            AddBinding(new TriggerBinding(Group, "toggleProfiler", OnToggleProfiler));
            AddBinding(new TriggerBinding(Group, "resetProfiler", OnResetProfiler));
            AddBinding(new TriggerBinding<string>(Group, "applyPreset", OnApplyPreset));
            AddBinding(new TriggerBinding(Group, "toggleGovernor", OnToggleGovernor));
            AddBinding(new TriggerBinding(Group, "toggleMasterEnable", OnToggleMasterEnable));
            AddBinding(new TriggerBinding(Group, "exportReport", OnExportReport));
            AddBinding(new TriggerBinding(Group, "applyRecommendedDlss", OnApplyRecommendedDlss));
            AddBinding(new TriggerBinding(Group, "applyHq100Fps", OnApplyHq100Fps));
            AddBinding(new TriggerBinding(Group, "apply100FpsTurbo", OnApply100FpsTurbo));
        }

        [Preserve]
        protected override void OnUpdate()
        {
            base.OnUpdate();

            bool inGameplay = GameManager.instance != null && GameManager.instance.gameMode == Game.GameMode.Game;
            bool showHud = inGameplay && (_settings == null || _settings.ShowHudOverlay);
            _visibleBinding?.Update(showHud);

            if (!showHud)
            {
                if (_panelOpen)
                {
                    _panelOpen = false;
                    _panelOpenBinding?.Update(false);
                }
                return;
            }

            float now = UnityEngine.Time.realtimeSinceStartup;
            if (now >= _nextPublishTime)
            {
                _nextPublishTime = now + 0.5f;
                PublishSnapshot();
            }
        }

        private void OnTogglePanel()
        {
            _panelOpen = !_panelOpen;
            _panelOpenBinding?.Update(_panelOpen);
            PublishSnapshot();
        }

        private void OnToggleProfiler()
        {
            if (_settings == null) return;
            // Cycle: Lite -> Standard -> Full -> Lite
            ProfilerMode next = _settings.ActiveProfilerMode == ProfilerMode.Lite
                ? ProfilerMode.Standard
                : (_settings.ActiveProfilerMode == ProfilerMode.Standard ? ProfilerMode.Full : ProfilerMode.Lite);
            _settings.ActiveProfilerMode = next;
            _settings.EnableLiveProfiler = next == ProfilerMode.Full;
            BetterFpsRuntimeState.ActiveProfilerMode = next;
            BetterFpsRuntimeState.ProfilerEnabled = next == ProfilerMode.Full;
            _settings.ApplyAndSave();
            PublishSnapshot();
        }

        private void OnResetProfiler()
        {
            _governorSystem?.ResetStats();
            PublishSnapshot();
        }

        private void OnApplyPreset(string presetName)
        {
            if (_settings == null || string.IsNullOrWhiteSpace(presetName)) return;
            if (Enum.TryParse(presetName, ignoreCase: true, out PerformancePreset parsed))
            {
                _settings.ApplyPreset(parsed);
                _settings.ApplyAndSave();
                _renderSystem?.MarkDirty();
                BetterFpsRuntimeState.LastActionMessage = "Preset: " + parsed;
                PublishSnapshot();
            }
        }

        private void OnToggleGovernor()
        {
            if (_settings == null) return;
            _settings.EnableAdaptiveGovernor = !_settings.EnableAdaptiveGovernor;
            BetterFpsRuntimeState.GovernorEnabled = _settings.EnableAdaptiveGovernor;
            _settings.ApplyAndSave();
            PublishSnapshot();
        }

        private void OnToggleMasterEnable()
        {
            if (_settings == null) return;
            _settings.EnableMod = !_settings.EnableMod;
            BetterFpsRuntimeState.ModEnabled = _settings.EnableMod;
            _settings.ApplyAndSave();
            _renderSystem?.MarkDirty();
            PublishSnapshot();
        }

        private void OnExportReport()
        {
            _governorSystem?.ExportCurrentReport();
            PublishSnapshot();
        }

        private void OnApplyRecommendedDlss()
        {
            _governorSystem?.ApplyRecommendedDlssAndDisableVsync();
            PublishSnapshot();
        }

        private void OnApplyHq100Fps()
        {
            _governorSystem?.ApplyHighQuality100Fps();
            PublishSnapshot();
        }

        private void OnApply100FpsTurbo()
        {
            _governorSystem?.Apply100FpsTurbo();
            PublishSnapshot();
        }

        private void PublishSnapshot()
        {
            _sb.Length = 0;
            FrameStatsSummary fs = BetterFpsRuntimeState.LatestFrameSummary;
            string locale = _settings != null
                ? LocalizationCatalog.NormalizeLocale(_settings.CurrentLocale)
                : LocalizationCatalog.NormalizeLocale(Mod.CurrentLocale);

            _sb.Append('{');
            AppendBool("enabled", BetterFpsRuntimeState.ModEnabled, true);
            AppendBool("profiler", BetterFpsRuntimeState.ProfilerEnabled, true);
            AppendStr("profMode", FormatProfilerMode(BetterFpsRuntimeState.ActiveProfilerMode), true);
            AppendStr("memMode", FormatMemoryMode(BetterFpsRuntimeState.ActiveMemoryMode), true);
            AppendBool("governor", BetterFpsRuntimeState.GovernorEnabled, true);
            AppendStr("locale", locale, true);
            AppendStr("preset", BetterFpsRuntimeState.ActivePresetLabel, true);
            AppendStr("bottleneck", FormatBottleneck(BetterFpsRuntimeState.CurrentBottleneck), true);
            AppendNum("fps", fs.AvgFps, true);
            AppendNum("low1", fs.OnePercentLowFps, true);
            AppendNum("cpuGame", fs.AvgCpuGameMs, true);
            AppendNum("cpuRender", fs.AvgCpuRenderMs, true);
            AppendNum("cpuMain", fs.AvgCpuMainMs, true);
            AppendNum("gpu", fs.AvgGpuMs, true);
            AppendNum("gpuBound", fs.GpuBoundPercent, true);
            AppendInt("spikes", fs.SpikeCount, true);
            AppendInt("targetFps", BetterFpsRuntimeState.TargetFps, true);
            AppendBool("patchOk", BetterFpsRuntimeState.PatchesInstalled, true);
            AppendStr("msg", BetterFpsRuntimeState.LastActionMessage, true);

            // Pipeline & Memory summary (always tiny)
            AppendStr("shaderTier", BetterFpsRuntimeState.ActiveShaderTierLabel, true);
            AppendInt("cascades", BetterFpsRuntimeState.EffectiveShadowCascades, true);
            AppendNum("shadowDist", BetterFpsRuntimeState.EffectiveShadowDistanceScale, true);
            AppendInt("shadowBias", BetterFpsRuntimeState.EffectiveShadowBias, true);
            AppendInt("shadowRes", (int)BetterFpsRuntimeState.EffectiveShadowResolution, true);
            AppendBool("shadowFix", BetterFpsRuntimeState.FixShadowCullingResolutionBug, true);
            AppendBool("mv", BetterFpsRuntimeState.EffectiveMotionVectorsEnabled, true);
            AppendBool("cfOff", BetterFpsRuntimeState.LodCrossFadeDisabled, true);
            AppendInt("waterInt", BetterFpsRuntimeState.EffectiveWaterGpuSimInterval, true);
            AppendInt("waterSkip", (int)Math.Min(int.MaxValue, BetterFpsRuntimeState.WaterGpuSkippedCount), true);
            AppendInt("simPace", BetterFpsRuntimeState.SimPacerCurrentInterval, true);
            AppendInt("simSkip", (int)Math.Min(int.MaxValue, BetterFpsRuntimeState.SimTicksSkippedCount), true);
            AppendInt("lgStride", BetterFpsRuntimeState.LateGameSimStride, true);
            AppendInt("lgSkip", (int)Math.Min(int.MaxValue, BetterFpsRuntimeState.LateGameSimSkippedCount), true);
            AppendInt("auxSkip", (int)Math.Min(int.MaxValue, BetterFpsRuntimeState.AuxRenderSkippedCount), true);
            AppendInt("uiSkip", (int)Math.Min(int.MaxValue, BetterFpsRuntimeState.VanillaUiSkippedCount), true);
            AppendInt("jwActive", BetterFpsRuntimeState.ActiveJobWorkerCount, true);
            AppendInt("jwDef", BetterFpsRuntimeState.DefaultJobWorkerCount, true);
            AppendBool("cloudsOff", BetterFpsRuntimeState.VolumetricCloudsDisabled, true);
            AppendBool("ssaoOff", BetterFpsRuntimeState.SsaoDisabled, true);
            AppendBool("ssrOff", BetterFpsRuntimeState.SsrDisabled, true);
            AppendBool("shdOff", BetterFpsRuntimeState.DisableShadowsActive, true);
            AppendNum("lodEff", BetterFpsRuntimeState.EffectiveLodScale, true);
            AppendNum("govLod", BetterFpsRuntimeState.GovernorLodScale, true);
            AppendNum("govShadow", BetterFpsRuntimeState.GovernorShadowDistanceScale, true);
            AppendNum("govPost", BetterFpsRuntimeState.GovernorPostFxScale, true);
            AppendBool("govSimFr", BetterFpsRuntimeState.GovernorRequestFrameRateSimPref, true);
            AppendNum("meshUsed", BetterFpsRuntimeState.MeshUsedMb, true);
            AppendNum("meshBudget", BetterFpsRuntimeState.MeshBudgetMb, true);
            AppendNum("ramUsed", BetterFpsRuntimeState.RamUsedMb, true);
            AppendNum("ramTotal", BetterFpsRuntimeState.RamTotalMb, true);
            AppendNum("procRam", BetterFpsRuntimeState.ProcessRamMb, true);
            AppendNum("unityRam", BetterFpsRuntimeState.UnityAllocMb, true);
            AppendBool("avx2On", BetterFpsRuntimeState.Avx2Available && BetterFpsRuntimeState.EnableAvx2SimKernels, true);
            AppendStr("cpuIsa", BetterFpsRuntimeState.CpuIsaText, true);
            long avxCalls = System.Threading.Interlocked.Read(ref BetterFpsRuntimeState.Avx2KernelCallsCount);
            long avxTicks = System.Threading.Interlocked.Read(ref BetterFpsRuntimeState.Avx2TotalKernelTicks);
            double avxUs = avxCalls > 0 ? NativeAvx2Bridge.TicksToMicroseconds(avxTicks) / avxCalls : 0.0;
            long avxStatCalls = System.Threading.Interlocked.Read(ref BetterFpsRuntimeState.Avx2FrameStatsCallsCount);
            long avxStatTicks = System.Threading.Interlocked.Read(ref BetterFpsRuntimeState.Avx2FrameStatsTotalTicks);
            double avxStatUs = avxStatCalls > 0 ? NativeAvx2Bridge.TicksToMicroseconds(avxStatTicks) / avxStatCalls : 0.0;
            AppendInt("avx2Patched", BetterFpsRuntimeState.Avx2PatchedSystemsCount, true);
            AppendInt("avx2Total", BetterFpsRuntimeState.Avx2TotalSystemsCount, true);
            AppendInt("avx2Calls", (int)Math.Min(int.MaxValue, avxCalls), true);
            AppendNum("avx2Us", avxUs, true);
            AppendInt("avx2StatCalls", (int)Math.Min(int.MaxValue, avxStatCalls), true);
            AppendNum("avx2StatUs", avxStatUs, true);
            AppendNum("gcSlice", BetterFpsRuntimeState.ActualGcSliceMs, true);
            AppendNum("gcOrigSlice", BetterFpsRuntimeState.OrigGcSliceMs, true);
            AppendInt("gcEv", (int)Math.Min(int.MaxValue, BetterFpsRuntimeState.GcEventTotalCount), true);
            AppendNum("gcMaxMs", BetterFpsRuntimeState.GcSpikeMaxFrameMs, true);
            AppendNum("mHeap", BetterFpsRuntimeState.ManagedHeapMb, true);
            AppendNum("mAllocRate", BetterFpsRuntimeState.ManagedAllocRateMbPerSec, true);
            AppendNum("agcExecMs", BetterFpsRuntimeState.AdaptiveGcActualExecMs, true);
            AppendBool("memPulse", BetterFpsRuntimeState.MemoryUnloadPulsing, true);
            AppendInt("memPulses", BetterFpsRuntimeState.MemoryUnloadPulseCount, true);
            AppendInt("dualSpk", (int)Math.Min(int.MaxValue, BetterFpsRuntimeState.DualTotalSpikes), true);
            AppendInt("gcSpk", (int)Math.Min(int.MaxValue, BetterFpsRuntimeState.DualGcCorrelatedSpikes), true);
            AppendBool("gcNonGen", BetterFpsRuntimeState.GcNonGenerational, true);
            AppendInt("agcCalls", (int)Math.Min(int.MaxValue, BetterFpsRuntimeState.AdaptiveGcCalls), true);
            AppendBool("agcOff", BetterFpsRuntimeState.AdaptiveGcAutoDisabled, true);
            AppendInt("vtOrig", BetterFpsRuntimeState.VtCpuCacheOrigMb, true);
            AppendInt("vtApp", BetterFpsRuntimeState.VtCpuCacheAppliedMb, true);
            AppendInt("upSlice", BetterFpsRuntimeState.AsyncUploadTimeSliceApplied, true);
            AppendBool("upPers", BetterFpsRuntimeState.AsyncUploadPersistentApplied, true);
            AppendBool("mipDisc", BetterFpsRuntimeState.DiscardUnusedMipsApplied, true);
            AppendInt("uiClean", BetterFpsRuntimeState.UiCacheCleanCount, true);
            AppendNum("uiRecMb", BetterFpsRuntimeState.UiCacheReclaimedMb, true);
            AppendStr("lastSpk", BetterFpsRuntimeState.LastSpikeSummary, true);
            AppendBool("memWarn", BetterFpsRuntimeState.MemoryHighRamPressure || BetterFpsRuntimeState.MemoryHighMeshPressure, _panelOpen);

            // Skip heavy profiler arrays when dashboard is closed (near-zero overhead!)
            if (_panelOpen)
            {
                ProfilerSnapshot snap = SystemProfilerService.Aggregator.BuildSnapshot(12, 12);
                _sb.Append("\"phases\":[");
                for (int i = 0; i < snap.PhaseTotals.Count; i++)
                {
                    if (i > 0) _sb.Append(',');
                    PhaseProfileSummary p = snap.PhaseTotals[i];
                    _sb.Append("{\"n\":\"");
                    AppendEscaped(p.PhaseName);
                    _sb.Append("\",\"ms\":");
                    _sb.Append(p.TotalAvgMs.ToString("0.##", CultureInfo.InvariantCulture));
                    _sb.Append(",\"c\":");
                    _sb.Append(p.SystemCount);
                    _sb.Append('}');
                }
                _sb.Append("],\"mods\":");
                AppendEntriesArray(snap.TopMods);
                _sb.Append(",\"vanilla\":");
                AppendEntriesArray(snap.TopVanilla);
                _sb.Append(",\"topSpikes\":[");
                List<FrameSpikeRecord> topSp = _governorSystem != null ? _governorSystem.GetTopSpikes(5) : null;
                if (topSp != null)
                {
                    for (int i = 0; i < topSp.Count; i++)
                    {
                        if (i > 0) _sb.Append(',');
                        FrameSpikeRecord sp = topSp[i];
                        string who = !string.IsNullOrEmpty(sp.TopSystemName) ? sp.TopSystemName : sp.TopPhaseName;
                        _sb.Append("{\"n\":\"");
                        AppendEscaped(string.IsNullOrEmpty(who) ? "-" : who);
                        _sb.Append("\",\"a\":\"");
                        AppendEscaped(sp.GcOccurred ? (sp.GcNonGenerational ? "GC*" : "GC") : (string.IsNullOrEmpty(sp.TopSystemAssembly) ? "Phase" : sp.TopSystemAssembly));
                        _sb.Append("\",\"avg\":");
                        _sb.Append(sp.FrameMs.ToString("0.#", CultureInfo.InvariantCulture));
                        _sb.Append(",\"p95\":");
                        _sb.Append(sp.CpuGameMs.ToString("0.#", CultureInfo.InvariantCulture));
                        _sb.Append(",\"s\":");
                        _sb.Append(sp.GcOccurred ? 1 : 0);
                        _sb.Append('}');
                    }
                }
                _sb.Append(']');
            }

            _sb.Append('}');
            _payloadBinding?.Update(_sb.ToString());
        }

        private void AppendEntriesArray(List<SystemProfileEntry> list)
        {
            _sb.Append('[');
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) _sb.Append(',');
                    SystemProfileEntry e = list[i];
                    _sb.Append("{\"n\":\"");
                    AppendEscaped(e.ShortName);
                    _sb.Append("\",\"a\":\"");
                    AppendEscaped(e.AssemblyName);
                    _sb.Append("\",\"p\":\"");
                    AppendEscaped(e.PhaseName);
                    _sb.Append("\",\"avg\":");
                    _sb.Append(e.AvgMs.ToString("0.##", CultureInfo.InvariantCulture));
                    _sb.Append(",\"p95\":");
                    _sb.Append(e.P95Ms.ToString("0.##", CultureInfo.InvariantCulture));
                    _sb.Append(",\"max\":");
                    _sb.Append(e.MaxMs.ToString("0.##", CultureInfo.InvariantCulture));
                    _sb.Append(",\"s\":");
                    _sb.Append(e.SpikeCount);
                    _sb.Append('}');
                }
            }
            _sb.Append(']');
        }

        private void AppendStr(string key, string val, bool comma)
        {
            _sb.Append('"').Append(key).Append("\":\"");
            AppendEscaped(val);
            _sb.Append('"');
            if (comma) _sb.Append(',');
        }

        private void AppendNum(string key, double val, bool comma)
        {
            if (double.IsNaN(val) || double.IsInfinity(val)) val = 0.0;
            _sb.Append('"').Append(key).Append("\":");
            _sb.Append(val.ToString("0.##", CultureInfo.InvariantCulture));
            if (comma) _sb.Append(',');
        }

        private void AppendInt(string key, int val, bool comma)
        {
            _sb.Append('"').Append(key).Append("\":").Append(val);
            if (comma) _sb.Append(',');
        }

        private void AppendBool(string key, bool val, bool comma)
        {
            _sb.Append('"').Append(key).Append("\":").Append(val ? "true" : "false");
            if (comma) _sb.Append(',');
        }

        private static string FormatProfilerMode(ProfilerMode mode)
        {
            switch (mode)
            {
                case ProfilerMode.Lite: return "Lite";
                case ProfilerMode.Full: return "Full";
                default: return "Standard";
            }
        }

        private static string FormatMemoryMode(MemoryOptimizationMode mode)
        {
            switch (mode)
            {
                case MemoryOptimizationMode.Performance: return "Performance";
                case MemoryOptimizationMode.LowMemory: return "LowMemory";
                default: return "Balanced";
            }
        }

        private static string FormatBottleneck(BottleneckKind kind)
        {
            switch (kind)
            {
                case BottleneckKind.GpuBound: return "GpuBound";
                case BottleneckKind.CpuGameBound: return "CpuGameBound";
                case BottleneckKind.CpuRenderBound: return "CpuRenderBound";
                case BottleneckKind.Balanced: return "Balanced";
                default: return "None";
            }
        }

        private void AppendEscaped(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') _sb.Append("\\\\");
                else if (c == '"') _sb.Append("\\\"");
                else if (c == '\n') _sb.Append("\\n");
                else if (c == '\r') _sb.Append("\\r");
                else if (c == '\t') _sb.Append("\\t");
                else if (c < 32 || c > 126)
                {
                    _sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    _sb.Append(c);
                }
            }
        }
    }
}
