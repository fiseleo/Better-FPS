using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BetterFPS.Domain;

namespace BetterFPS.Infrastructure
{
    public static class ReportExporter
    {
        public static string ExportReport(
            string logsDir,
            FrameStatsSummary frameStats,
            GovernorOutput governor,
            ProfilerSnapshot profiler,
            double meshUsedMb,
            double meshBudgetMb,
            double ramUsedMb,
            double ramTotalMb,
            double processRamMb,
            double unityAllocMb,
            bool motionVectorsEnabled,
            int shadowResolution,
            int shadowCascades,
            float shadowDistanceScale,
            int shadowBias,
            int waterInterval,
            string activePreset,
            string shaderTier,
            string cpuIsa,
            bool avx2Active,
            string avx2Status,
            int avx2Patched,
            int avx2Total,
            long avx2Calls,
            long avx2Cells,
            double avx2AvgUs,
            long avx2StatCalls,
            double avx2StatAvgUs,
            long vanillaUiSkipped,
            int jobWorkersActive,
            int jobWorkersDefault,
            int jobWorkersReserve,
            List<FrameSpikeRecord> topSpikes = null,
            long dualTotalSpikes = 0,
            long dualAbsSpikes = 0,
            long dualRelSpikes = 0,
            long dualGcCorrelatedSpikes = 0,
            bool gcNonGenerational = false,
            string profilerMode = "Standard",
            string memoryMode = "Balanced",
            long adaptiveGcCalls = 0,
            double adaptiveGcTotalBudgetMs = 0.0,
            bool adaptiveGcAutoDisabled = false,
            int vtOrigMb = 0,
            int vtAppliedMb = 0,
            int uploadSliceOrig = 0,
            int uploadSliceApplied = 0,
            bool uploadPersistent = true,
            bool discardUnusedMips = false,
            int uiCacheCleanCount = 0,
            double uiCacheReclaimedMb = 0.0,
            float gcActualSliceMs = 3.0f,
            float gcOrigSliceMs = 3.0f,
            bool gcTuningEnabled = false,
            long gcEvents = 0,
            double gcSpikeTotalMs = 0.0,
            double gcSpikeMaxMs = 0.0,
            double managedHeapMb = 0.0,
            double managedPeakHeapMb = 0.0,
            double managedAllocRateMbSec = 0.0,
            double adaptiveGcActualExecMs = 0.0)
        {
            if (string.IsNullOrWhiteSpace(logsDir))
                throw new ArgumentException("logsDir must not be empty.", nameof(logsDir));

            Directory.CreateDirectory(logsDir);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string mdPath = Path.Combine(logsDir, "BetterFPS_Report_" + stamp + ".md");
            string jsonPath = Path.Combine(logsDir, "BetterFPS_Report_" + stamp + ".json");

            File.WriteAllText(mdPath, BuildMarkdown(
                frameStats, governor, profiler,
                meshUsedMb, meshBudgetMb, ramUsedMb, ramTotalMb, processRamMb, unityAllocMb,
                motionVectorsEnabled, shadowResolution, shadowCascades,
                shadowDistanceScale, shadowBias, waterInterval,
                activePreset, shaderTier, cpuIsa, avx2Active, avx2Status,
                avx2Patched, avx2Total, avx2Calls, avx2Cells, avx2AvgUs, avx2StatCalls, avx2StatAvgUs,
                vanillaUiSkipped, jobWorkersActive, jobWorkersDefault, jobWorkersReserve,
                topSpikes, dualTotalSpikes, dualAbsSpikes, dualRelSpikes, dualGcCorrelatedSpikes, gcNonGenerational,
                profilerMode, memoryMode, adaptiveGcCalls, adaptiveGcTotalBudgetMs, adaptiveGcAutoDisabled,
                vtOrigMb, vtAppliedMb, uploadSliceOrig, uploadSliceApplied, uploadPersistent, discardUnusedMips,
                uiCacheCleanCount, uiCacheReclaimedMb,
                gcActualSliceMs, gcOrigSliceMs, gcTuningEnabled, gcEvents, gcSpikeTotalMs, gcSpikeMaxMs,
                managedHeapMb, managedPeakHeapMb, managedAllocRateMbSec, adaptiveGcActualExecMs), Encoding.UTF8);

            File.WriteAllText(jsonPath, BuildJson(
                frameStats, governor, profiler,
                meshUsedMb, meshBudgetMb, ramUsedMb, ramTotalMb, processRamMb, unityAllocMb,
                motionVectorsEnabled, shadowResolution, shadowCascades,
                shadowDistanceScale, shadowBias, waterInterval,
                activePreset, shaderTier, cpuIsa, avx2Active, avx2Status,
                avx2Patched, avx2Total, avx2Calls, avx2Cells, avx2AvgUs, avx2StatCalls, avx2StatAvgUs,
                vanillaUiSkipped, jobWorkersActive, jobWorkersDefault, jobWorkersReserve,
                topSpikes, dualTotalSpikes, dualAbsSpikes, dualRelSpikes, dualGcCorrelatedSpikes, gcNonGenerational,
                profilerMode, memoryMode, adaptiveGcCalls, adaptiveGcTotalBudgetMs, adaptiveGcAutoDisabled,
                vtOrigMb, vtAppliedMb, uploadSliceOrig, uploadSliceApplied, uploadPersistent, discardUnusedMips,
                uiCacheCleanCount, uiCacheReclaimedMb,
                gcActualSliceMs, gcOrigSliceMs, gcTuningEnabled, gcEvents, gcSpikeTotalMs, gcSpikeMaxMs,
                managedHeapMb, managedPeakHeapMb, managedAllocRateMbSec, adaptiveGcActualExecMs), Encoding.UTF8);

            ModDiagnostics.Info("Exported profiler report: " + mdPath);
            return mdPath;
        }

        private static string BuildMarkdown(
            FrameStatsSummary frameStats,
            GovernorOutput governor,
            ProfilerSnapshot profiler,
            double meshUsedMb,
            double meshBudgetMb,
            double ramUsedMb,
            double ramTotalMb,
            double processRamMb,
            double unityAllocMb,
            bool motionVectorsEnabled,
            int shadowResolution,
            int shadowCascades,
            float shadowDistanceScale,
            int shadowBias,
            int waterInterval,
            string activePreset,
            string shaderTier,
            string cpuIsa,
            bool avx2Active,
            string avx2Status,
            int avx2Patched,
            int avx2Total,
            long avx2Calls,
            long avx2Cells,
            double avx2AvgUs,
            long avx2StatCalls,
            double avx2StatAvgUs,
            long vanillaUiSkipped,
            int jobWorkersActive,
            int jobWorkersDefault,
            int jobWorkersReserve,
            List<FrameSpikeRecord> topSpikes,
            long dualTotalSpikes,
            long dualAbsSpikes,
            long dualRelSpikes,
            long dualGcCorrelatedSpikes,
            bool gcNonGenerational,
            string profilerMode,
            string memoryMode,
            long adaptiveGcCalls,
            double adaptiveGcTotalBudgetMs,
            bool adaptiveGcAutoDisabled,
            int vtOrigMb,
            int vtAppliedMb,
            int uploadSliceOrig,
            int uploadSliceApplied,
            bool uploadPersistent,
            bool discardUnusedMips,
            int uiCacheCleanCount,
            double uiCacheReclaimedMb,
            float gcActualSliceMs,
            float gcOrigSliceMs,
            bool gcTuningEnabled,
            long gcEvents,
            double gcSpikeTotalMs,
            double gcSpikeMaxMs,
            double managedHeapMb,
            double managedPeakHeapMb,
            double managedAllocRateMbSec,
            double adaptiveGcActualExecMs)
        {
            var sb = new StringBuilder(6144);
            sb.AppendLine("# Better FPS Diagnostic Report");
            sb.AppendLine();
            sb.AppendLine("- Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("- Active Preset: `" + activePreset + "` | Profiler Mode: `" + profilerMode + "` | Memory Mode: `" + memoryMode + "`");
            sb.AppendLine("- Bottleneck: `" + governor.Bottleneck + "`");
            sb.AppendLine();
            sb.AppendLine("## Frame Summary");
            sb.AppendLine("| Metric | Value |");
            sb.AppendLine("|---|---:|");
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Avg FPS | {0:F2} |", frameStats.AvgFps));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| 1% Low FPS | {0:F2} |", frameStats.OnePercentLowFps));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| CPU Game (ms) | {0:F2} |", frameStats.AvgCpuGameMs));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| CPU Render (ms) | {0:F2} |", frameStats.AvgCpuRenderMs));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| CPU Main (ms) | {0:F2} |", frameStats.AvgCpuMainMs));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| GPU (ms) | {0:F2} |", frameStats.AvgGpuMs));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| GPU Bound % | {0:F1}% |", frameStats.GpuBoundPercent));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Frame Spikes (>=50ms) | {0} |", frameStats.SpikeCount));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Median / P99 Frame (ms) | {0:F2} / {1:F2} |", frameStats.MedianFrameMs, frameStats.P99FrameMs));
            sb.AppendLine();
            sb.AppendLine("## Pipeline & Memory State");
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Shader Tier: `{0}`", shaderTier));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Shadow Resolution: `{0}` | Cascades: `{1}` | Distance Scale: `{2:F2}` | Shadow LOD Bias: `{3}`", shadowResolution, shadowCascades, shadowDistanceScale, shadowBias));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Motion Vectors Enabled: `{0}` | Water GPU Interval: `{1}`", motionVectorsEnabled, waterInterval));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Mesh Memory: `{0:F1} / {1:F1} MB`", meshUsedMb, meshBudgetMb));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- System RAM (OS): `{0:F1} / {1:F1} MB` | Process RAM (Cities2.exe): `{2:F1} MB` | Unity Heap: `{3:F1} MB`", ramUsedMb, ramTotalMb, processRamMb, unityAllocMb));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- VT CPU Cache: `{0} MB` (Orig: `{1} MB`) | Async Upload Slice: `{2} ms` (Orig: `{3} ms`, Persistent: `{4}`) | Discard Unused Mips: `{5}`", vtAppliedMb, vtOrigMb, uploadSliceApplied, uploadSliceOrig, uploadPersistent, discardUnusedMips));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- UI Unused Image Cleanups: `{0}` | Measured Reclaimed: `{1:F1} MB`", uiCacheCleanCount, uiCacheReclaimedMb));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Adaptive Incremental GC: `{0}` calls (`{1:F1} ms` budget / `{2:F2} ms` actual) | Auto-Disabled: `{3}` | GC Non-Generational (Boehm): `{4}`", adaptiveGcCalls, adaptiveGcTotalBudgetMs, adaptiveGcActualExecMs, adaptiveGcAutoDisabled, gcNonGenerational));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- GC Diagnostics: Actual Slice `{0:F2} ms` (Orig: `{1:F2} ms`, Tuning: `{2}`) | Events: `{3}` | GC Frame Total/Max: `{4:F1} / {5:F1} ms` | Managed Heap: `{6:F1} MB` (Peak: `{7:F1} MB`, Alloc Rate: `{8:F2} MB/s`)", gcActualSliceMs, gcOrigSliceMs, gcTuningEnabled, gcEvents, gcSpikeTotalMs, gcSpikeMaxMs, managedHeapMb, managedPeakHeapMb, managedAllocRateMbSec));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Governor LOD Scale: `{0:F2}` | Shadow Dist Scale: `{1:F2}` | PostFX Scale: `{2:F2}` | Shadow Bias Delta: `+{3}`", governor.LodScale, governor.ShadowDistanceScale, governor.PostFxScale, governor.ShadowBiasDelta));
            sb.AppendLine();
            sb.AppendLine("## 1% Low / Frame Spike Attribution");
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Dual Spikes Total: `{0}` (Absolute >=33.3ms: `{1}` | Relative >=max(28ms,2.2xMed): `{2}` | GC-Correlated: `{3}`)", dualTotalSpikes, dualAbsSpikes, dualRelSpikes, dualGcCorrelatedSpikes));
            if (topSpikes != null && topSpikes.Count > 0)
            {
                sb.AppendLine("| Frame | Time (s) | Frame (ms) | Game (ms) | Render (ms) | GPU (ms) | Kind | GC | Top Phase | Top System |");
                sb.AppendLine("|---:|---:|---:|---:|---:|---:|---|---|---|---|");
                for (int i = 0; i < topSpikes.Count; i++)
                {
                    FrameSpikeRecord sp = topSpikes[i];
                    string kind = sp.IsAbsolute && sp.IsRelative ? "Abs+Rel" : (sp.IsAbsolute ? "Abs" : "Rel");
                    string gcCol = sp.GcOccurred
                        ? (sp.GcNonGenerational ? "Yes(Boehm)" : string.Format(CultureInfo.InvariantCulture, "Yes({0}/{1}/{2})", sp.GcGen0Delta, sp.GcGen1Delta, sp.GcGen2Delta))
                        : "No";
                    string phaseCol = string.IsNullOrEmpty(sp.TopPhaseName) ? "-" : string.Format(CultureInfo.InvariantCulture, "{0} ({1:F1})", sp.TopPhaseName, sp.TopPhaseMs);
                    string sysCol = string.IsNullOrEmpty(sp.TopSystemName) ? "-" : string.Format(CultureInfo.InvariantCulture, "{0} [{1}] ({2:F1})", sp.TopSystemName, sp.TopSystemAssembly, sp.TopSystemMs);
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "| {0} | {1:F1} | {2:F2} | {3:F2} | {4:F2} | {5:F2} | {6} | {7} | {8} | {9} |",
                        sp.FrameNumber, sp.ElapsedSec, sp.FrameMs, sp.CpuGameMs, sp.CpuRenderMs, sp.GpuMs, kind, gcCol, phaseCol, sysCol));
                }
            }
            sb.AppendLine();
            sb.AppendLine("## CPU AVX2 / FMA3 Engine");
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Detected ISA: `{0}` | Status: `{1}` | Enabled: `{2}` | Patched Vanilla Systems: `{3}/{4}`", cpuIsa ?? "Unknown", avx2Status ?? "Unknown", avx2Active, avx2Patched, avx2Total));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Sim Kernels: `{0}` calls | `{1}` cells processed | Avg Kernel Time: `{2:F2} us`", avx2Calls, avx2Cells, avx2AvgUs));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Frame Stats AVX2: `{0}` calls | Avg Time: `{1:F2} us`", avx2StatCalls, avx2StatAvgUs));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Job Workers: `{0} / {1}` (Reserve: `{2}`) | Vanilla UI Throttled Skips: `{3}`", jobWorkersActive, jobWorkersDefault, jobWorkersReserve, vanillaUiSkipped));
            sb.AppendLine();

            if (profiler != null)
            {
                sb.AppendLine("## Phase Totals (Runtime)");
                sb.AppendLine("| Phase | Total Avg (ms) | Systems |");
                sb.AppendLine("|---|---:|---:|");
                for (int i = 0; i < profiler.PhaseTotals.Count; i++)
                {
                    PhaseProfileSummary p = profiler.PhaseTotals[i];
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| {0} | {1:F3} | {2} |", p.PhaseName, p.TotalAvgMs, p.SystemCount));
                }
                sb.AppendLine();

                sb.AppendLine("## Top Third-Party Mod Systems (Runtime)");
                AppendSystemTable(sb, profiler.TopMods);
                sb.AppendLine();

                sb.AppendLine("## Top Vanilla ECS Systems (Runtime)");
                AppendSystemTable(sb, profiler.TopVanilla);

                if (profiler.TopLoadSystems != null && profiler.TopLoadSystems.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("## Load / One-Shot Phases");
                    if (profiler.LoadPhaseTotals != null && profiler.LoadPhaseTotals.Count > 0)
                    {
                        sb.AppendLine("| Phase | Total Avg (ms) | Systems |");
                        sb.AppendLine("|---|---:|---:|");
                        for (int i = 0; i < profiler.LoadPhaseTotals.Count; i++)
                        {
                            PhaseProfileSummary p = profiler.LoadPhaseTotals[i];
                            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| {0} | {1:F3} | {2} |", p.PhaseName, p.TotalAvgMs, p.SystemCount));
                        }
                        sb.AppendLine();
                    }
                    AppendSystemTable(sb, profiler.TopLoadSystems);
                }
            }

            return sb.ToString();
        }

        private static void AppendSystemTable(StringBuilder sb, List<SystemProfileEntry> list)
        {
            sb.AppendLine("| System | Assembly | Phase | Avg (ms) | P95 (ms) | Max (ms) | Spikes |");
            sb.AppendLine("|---|---|---|---:|---:|---:|---:|");
            if (list == null || list.Count == 0)
            {
                sb.AppendLine("| (no data) | - | - | 0 | 0 | 0 | 0 |");
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                SystemProfileEntry e = list[i];
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "| {0} | {1} | {2} | {3:F3} | {4:F3} | {5:F3} | {6} |",
                    e.ShortName, e.AssemblyName, e.PhaseName, e.AvgMs, e.P95Ms, e.MaxMs, e.SpikeCount));
            }
        }

        private static string BuildJson(
            FrameStatsSummary frameStats,
            GovernorOutput governor,
            ProfilerSnapshot profiler,
            double meshUsedMb,
            double meshBudgetMb,
            double ramUsedMb,
            double ramTotalMb,
            double processRamMb,
            double unityAllocMb,
            bool motionVectorsEnabled,
            int shadowResolution,
            int shadowCascades,
            float shadowDistanceScale,
            int shadowBias,
            int waterInterval,
            string activePreset,
            string shaderTier,
            string cpuIsa,
            bool avx2Active,
            string avx2Status,
            int avx2Patched,
            int avx2Total,
            long avx2Calls,
            long avx2Cells,
            double avx2AvgUs,
            long avx2StatCalls,
            double avx2StatAvgUs,
            long vanillaUiSkipped,
            int jobWorkersActive,
            int jobWorkersDefault,
            int jobWorkersReserve,
            List<FrameSpikeRecord> topSpikes,
            long dualTotalSpikes,
            long dualAbsSpikes,
            long dualRelSpikes,
            long dualGcCorrelatedSpikes,
            bool gcNonGenerational,
            string profilerMode,
            string memoryMode,
            long adaptiveGcCalls,
            double adaptiveGcTotalBudgetMs,
            bool adaptiveGcAutoDisabled,
            int vtOrigMb,
            int vtAppliedMb,
            int uploadSliceOrig,
            int uploadSliceApplied,
            bool uploadPersistent,
            bool discardUnusedMips,
            int uiCacheCleanCount,
            double uiCacheReclaimedMb,
            float gcActualSliceMs,
            float gcOrigSliceMs,
            bool gcTuningEnabled,
            long gcEvents,
            double gcSpikeTotalMs,
            double gcSpikeMaxMs,
            double managedHeapMb,
            double managedPeakHeapMb,
            double managedAllocRateMbSec,
            double adaptiveGcActualExecMs)
        {
            var sb = new StringBuilder(6144);
            sb.Append('{');
            sb.Append("\"generated\":\"").Append(DateTime.Now.ToString("o", CultureInfo.InvariantCulture)).Append("\",");
            sb.Append("\"preset\":\"").Append(EscapeJson(activePreset)).Append("\",");
            sb.Append("\"profilerMode\":\"").Append(EscapeJson(profilerMode)).Append("\",");
            sb.Append("\"memoryMode\":\"").Append(EscapeJson(memoryMode)).Append("\",");
            sb.Append("\"bottleneck\":\"").Append(governor.Bottleneck.ToString()).Append("\",");
            sb.Append("\"avgFps\":").Append(Fmt(frameStats.AvgFps)).Append(',');
            sb.Append("\"low1Fps\":").Append(Fmt(frameStats.OnePercentLowFps)).Append(',');
            sb.Append("\"cpuMainMs\":").Append(Fmt(frameStats.AvgCpuMainMs)).Append(',');
            sb.Append("\"cpuGameMs\":").Append(Fmt(frameStats.AvgCpuGameMs)).Append(',');
            sb.Append("\"cpuRenderMs\":").Append(Fmt(frameStats.AvgCpuRenderMs)).Append(',');
            sb.Append("\"gpuMs\":").Append(Fmt(frameStats.AvgGpuMs)).Append(',');
            sb.Append("\"gpuBoundPct\":").Append(Fmt(frameStats.GpuBoundPercent)).Append(',');
            sb.Append("\"spikes\":").Append(frameStats.SpikeCount).Append(',');
            sb.Append("\"shaderTier\":\"").Append(EscapeJson(shaderTier)).Append("\",");
            sb.Append("\"shadowResolution\":").Append(shadowResolution).Append(',');
            sb.Append("\"shadowCascades\":").Append(shadowCascades).Append(',');
            sb.Append("\"shadowDistanceScale\":").Append(Fmt(shadowDistanceScale)).Append(',');
            sb.Append("\"shadowBias\":").Append(shadowBias).Append(',');
            sb.Append("\"motionVectorsEnabled\":").Append(motionVectorsEnabled ? "true" : "false").Append(',');
            sb.Append("\"waterInterval\":").Append(waterInterval).Append(',');
            sb.Append("\"meshUsedMb\":").Append(Fmt(meshUsedMb)).Append(',');
            sb.Append("\"meshBudgetMb\":").Append(Fmt(meshBudgetMb)).Append(',');
            sb.Append("\"ramUsedMb\":").Append(Fmt(ramUsedMb)).Append(',');
            sb.Append("\"ramTotalMb\":").Append(Fmt(ramTotalMb)).Append(',');
            sb.Append("\"processRamMb\":").Append(Fmt(processRamMb)).Append(',');
            sb.Append("\"unityAllocMb\":").Append(Fmt(unityAllocMb)).Append(',');
            sb.Append("\"cpuIsa\":\"").Append(EscapeJson(cpuIsa)).Append("\",");
            sb.Append("\"avx2Active\":").Append(avx2Active ? "true" : "false").Append(',');
            sb.Append("\"avx2Status\":\"").Append(EscapeJson(avx2Status)).Append("\",");
            sb.Append("\"avx2Patched\":").Append(avx2Patched).Append(',');
            sb.Append("\"avx2Total\":").Append(avx2Total).Append(',');
            sb.Append("\"avx2Calls\":").Append(avx2Calls).Append(',');
            sb.Append("\"avx2Cells\":").Append(avx2Cells).Append(',');
            sb.Append("\"avx2AvgUs\":").Append(Fmt(avx2AvgUs)).Append(',');
            sb.Append("\"avx2StatCalls\":").Append(avx2StatCalls).Append(',');
            sb.Append("\"avx2StatAvgUs\":").Append(Fmt(avx2StatAvgUs)).Append(',');
            sb.Append("\"vanillaUiSkipped\":").Append(vanillaUiSkipped).Append(',');
            sb.Append("\"jobWorkersActive\":").Append(jobWorkersActive).Append(',');
            sb.Append("\"jobWorkersDefault\":").Append(jobWorkersDefault).Append(',');
            sb.Append("\"jobWorkersReserve\":").Append(jobWorkersReserve).Append(',');
            sb.Append("\"medianFrameMs\":").Append(Fmt(frameStats.MedianFrameMs)).Append(',');
            sb.Append("\"p99FrameMs\":").Append(Fmt(frameStats.P99FrameMs)).Append(',');
            sb.Append("\"dualTotalSpikes\":").Append(dualTotalSpikes).Append(',');
            sb.Append("\"dualAbsSpikes\":").Append(dualAbsSpikes).Append(',');
            sb.Append("\"dualRelSpikes\":").Append(dualRelSpikes).Append(',');
            sb.Append("\"dualGcCorrelatedSpikes\":").Append(dualGcCorrelatedSpikes).Append(',');
            sb.Append("\"gcNonGenerational\":").Append(gcNonGenerational ? "true" : "false").Append(',');
            sb.Append("\"adaptiveGcCalls\":").Append(adaptiveGcCalls).Append(',');
            sb.Append("\"adaptiveGcTotalBudgetMs\":").Append(Fmt(adaptiveGcTotalBudgetMs)).Append(',');
            sb.Append("\"adaptiveGcAutoDisabled\":").Append(adaptiveGcAutoDisabled ? "true" : "false").Append(',');
            sb.Append("\"vtCpuCacheOrigMb\":").Append(vtOrigMb).Append(',');
            sb.Append("\"vtCpuCacheAppliedMb\":").Append(vtAppliedMb).Append(',');
            sb.Append("\"asyncUploadTimeSliceOrig\":").Append(uploadSliceOrig).Append(',');
            sb.Append("\"asyncUploadTimeSliceApplied\":").Append(uploadSliceApplied).Append(',');
            sb.Append("\"asyncUploadPersistent\":").Append(uploadPersistent ? "true" : "false").Append(',');
            sb.Append("\"discardUnusedMips\":").Append(discardUnusedMips ? "true" : "false").Append(',');
            sb.Append("\"uiCacheCleanCount\":").Append(uiCacheCleanCount).Append(',');
            sb.Append("\"uiCacheReclaimedMb\":").Append(Fmt(uiCacheReclaimedMb)).Append(',');
            sb.Append("\"gcActualSliceMs\":").Append(Fmt(gcActualSliceMs)).Append(',');
            sb.Append("\"gcOrigSliceMs\":").Append(Fmt(gcOrigSliceMs)).Append(',');
            sb.Append("\"gcTuningEnabled\":").Append(gcTuningEnabled ? "true" : "false").Append(',');
            sb.Append("\"gcEvents\":").Append(gcEvents).Append(',');
            sb.Append("\"gcSpikeTotalMs\":").Append(Fmt(gcSpikeTotalMs)).Append(',');
            sb.Append("\"gcSpikeMaxMs\":").Append(Fmt(gcSpikeMaxMs)).Append(',');
            sb.Append("\"managedHeapMb\":").Append(Fmt(managedHeapMb)).Append(',');
            sb.Append("\"managedPeakHeapMb\":").Append(Fmt(managedPeakHeapMb)).Append(',');
            sb.Append("\"managedAllocRateMbSec\":").Append(Fmt(managedAllocRateMbSec)).Append(',');
            sb.Append("\"adaptiveGcActualExecMs\":").Append(Fmt(adaptiveGcActualExecMs)).Append(',');
            sb.Append("\"topSpikes\":[");
            if (topSpikes != null)
            {
                for (int i = 0; i < topSpikes.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    FrameSpikeRecord sp = topSpikes[i];
                    sb.Append("{\"frame\":").Append(sp.FrameNumber)
                      .Append(",\"sec\":").Append(Fmt(sp.ElapsedSec))
                      .Append(",\"frameMs\":").Append(Fmt(sp.FrameMs))
                      .Append(",\"gameMs\":").Append(Fmt(sp.CpuGameMs))
                      .Append(",\"renderMs\":").Append(Fmt(sp.CpuRenderMs))
                      .Append(",\"gpuMs\":").Append(Fmt(sp.GpuMs))
                      .Append(",\"medMs\":").Append(Fmt(sp.RollingMedianMs))
                      .Append(",\"abs\":").Append(sp.IsAbsolute ? "true" : "false")
                      .Append(",\"rel\":").Append(sp.IsRelative ? "true" : "false")
                      .Append(",\"gc\":").Append(sp.GcOccurred ? "true" : "false")
                      .Append(",\"gcNonGen\":").Append(sp.GcNonGenerational ? "true" : "false")
                      .Append(",\"phase\":\"").Append(EscapeJson(sp.TopPhaseName))
                      .Append("\",\"phaseMs\":").Append(Fmt(sp.TopPhaseMs))
                      .Append(",\"sys\":\"").Append(EscapeJson(sp.TopSystemName))
                      .Append("\",\"asm\":\"").Append(EscapeJson(sp.TopSystemAssembly))
                      .Append("\",\"isMod\":").Append(sp.TopSystemIsMod ? "true" : "false")
                      .Append(",\"sysMs\":").Append(Fmt(sp.TopSystemMs))
                      .Append('}');
                }
            }
            sb.Append("],\"topMods\":");
            AppendJsonEntries(sb, profiler != null ? profiler.TopMods : null);
            sb.Append(",\"topVanilla\":");
            AppendJsonEntries(sb, profiler != null ? profiler.TopVanilla : null);
            sb.Append(",\"topLoadSystems\":");
            AppendJsonEntries(sb, profiler != null ? profiler.TopLoadSystems : null);
            sb.Append('}');
            return sb.ToString();
        }

        private static void AppendJsonEntries(StringBuilder sb, List<SystemProfileEntry> entries)
        {
            sb.Append('[');
            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    SystemProfileEntry e = entries[i];
                    sb.Append("{\"name\":\"").Append(EscapeJson(e.ShortName))
                      .Append("\",\"full\":\"").Append(EscapeJson(e.FullTypeName))
                      .Append("\",\"asm\":\"").Append(EscapeJson(e.AssemblyName))
                      .Append("\",\"phase\":\"").Append(EscapeJson(e.PhaseName))
                      .Append("\",\"avg\":").Append(Fmt(e.AvgMs))
                      .Append(",\"p95\":").Append(Fmt(e.P95Ms))
                      .Append(",\"max\":").Append(Fmt(e.MaxMs))
                      .Append(",\"spikes\":").Append(e.SpikeCount)
                      .Append('}');
                }
            }
            sb.Append(']');
        }

        private static string Fmt(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string Fmt(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return "0";
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        public static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 32 || c > 126)
                {
                    sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }
}
