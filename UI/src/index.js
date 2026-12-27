import React, { useState, useRef } from "react";
import { bindValue, trigger, useValue } from "cs2/api";
import { Scrollable } from "cs2/ui";

const GROUP = "bfps";
const visible$ = bindValue(GROUP, "visible", true);
const panelOpen$ = bindValue(GROUP, "panelOpen", false);
const payload$ = bindValue(GROUP, "payload", "{}");

function safeParse(text) {
  try {
    return text && typeof text === "string" ? JSON.parse(text) : {};
  } catch (_e) {
    return {};
  }
}

function safeTrigger(name, ...args) {
  try {
    trigger(GROUP, name, ...args);
  } catch (_e) {
    // ignore
  }
}

function num(v, d = 1) {
  const n = Number(v);
  if (!Number.isFinite(n)) return "0";
  return n.toFixed(d);
}

function bottleneckColor(kind) {
  if (kind === "GpuBound") return "#38bdf8";
  if (kind === "CpuGameBound") return "#fb923c";
  if (kind === "CpuRenderBound") return "#f472b6";
  if (kind === "Balanced") return "#a3e635";
  return "#94a3b8";
}

function fpsColor(fps) {
  const n = Number(fps) || 0;
  if (n >= 55) return "#4ade80";
  if (n >= 35) return "#facc15";
  return "#f87171";
}

function costColor(ms) {
  const n = Number(ms) || 0;
  if (n >= 4.0) return "#f87171";
  if (n >= 1.5) return "#fbbf24";
  return "#cbd5e1";
}

const PRESETS = [
  { id: "Quality", labelEn: "Qual", labelZh: "\u756b\u8cea" },
  { id: "Balanced", labelEn: "Bal", labelZh: "\u5e73\u8861" },
  { id: "HighQuality100Fps", labelEn: "HQ100", labelZh: "HQ100" },
  { id: "Performance", labelEn: "Perf", labelZh: "\u6548\u80fd" },
  { id: "Target100Fps", labelEn: "Turbo", labelZh: "\u6975\u901f" }
];

function BarRow({ label, ms, maxMs, color }) {
  const pct = Math.min(100, Math.max(2, ((Number(ms) || 0) / maxMs) * 100));
  return React.createElement(
    "div",
    { style: { marginBottom: "6rem" } },
    React.createElement(
      "div",
      { style: { display: "flex", justifyContent: "space-between", fontSize: "11rem", color: "#cbd5e1", marginBottom: "2rem" } },
      React.createElement("span", null, label),
      React.createElement("span", { style: { color, fontWeight: 700 } }, `${num(ms, 2)} ms`)
    ),
    React.createElement(
      "div",
      { style: { height: "6rem", width: "100%", background: "rgba(255,255,255,0.08)", borderRadius: "3rem", overflow: "hidden" } },
      React.createElement("div", { style: { height: "100%", width: `${pct}%`, background: color, borderRadius: "3rem" } })
    )
  );
}

function MetricPill({ label, value, color }) {
  return React.createElement(
    "div",
    {
      style: {
        flex: 1,
        padding: "6rem 8rem",
        marginRight: "4rem",
        background: "rgba(255,255,255,0.05)",
        borderRadius: "6rem",
        border: "1rem solid rgba(255,255,255,0.08)"
      }
    },
    React.createElement("div", { style: { fontSize: "9rem", color: "#94a3b8", textTransform: "uppercase" } }, label),
    React.createElement("div", { style: { fontSize: "14rem", fontWeight: 700, color: color || "#f1f5f9", marginTop: "2rem" } }, value)
  );
}

function SystemTable({ title, rows, emptyText }) {
  return React.createElement(
    "div",
    { style: { marginBottom: "10rem" } },
    React.createElement("div", { style: { fontSize: "11rem", fontWeight: 700, color: "#93c5fd", marginBottom: "4rem" } }, title),
    !rows || rows.length === 0
      ? React.createElement("div", { style: { fontSize: "10rem", color: "#64748b", padding: "4rem 0" } }, emptyText)
      : React.createElement(
          "div",
          null,
          rows.map((r, idx) =>
            React.createElement(
              "div",
              {
                key: `${r.n}_${idx}`,
                style: {
                  display: "flex",
                  justifyContent: "space-between",
                  alignItems: "center",
                  padding: "3rem 6rem",
                  marginBottom: "2rem",
                  borderRadius: "4rem",
                  background: idx % 2 === 0 ? "rgba(255,255,255,0.04)" : "transparent",
                  fontSize: "10rem"
                }
              },
              React.createElement(
                "div",
                { style: { flex: 1, overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap", paddingRight: "6rem" } },
                React.createElement("span", { style: { color: "#e2e8f0", fontWeight: 600 } }, r.n),
                React.createElement("span", { style: { color: "#64748b", marginLeft: "4rem" } }, `[${r.a}]`)
              ),
              React.createElement(
                "div",
                { style: { display: "flex", flexShrink: 0, textAlign: "right" } },
                React.createElement("span", { style: { width: "44rem", color: costColor(r.avg), fontWeight: 700 } }, `${num(r.avg, 2)}`),
                React.createElement("span", { style: { width: "44rem", color: "#94a3b8" } }, `${num(r.p95, 2)}`),
                React.createElement("span", { style: { width: "32rem", color: r.s > 0 ? "#fb7185" : "#475569" } }, `${r.s}`)
              )
            )
          )
        )
  );
}

function StatusRow({ label, value, color }) {
  return React.createElement(
    "div",
    {
      style: {
        display: "flex",
        justifyContent: "space-between",
        padding: "5rem 6rem",
        borderBottom: "1rem solid rgba(255,255,255,0.06)",
        fontSize: "11rem"
      }
    },
    React.createElement("span", { style: { color: "#94a3b8" } }, label),
    React.createElement("span", { style: { color: color || "#e2e8f0", fontWeight: 600 } }, value)
  );
}

function FpsLauncherButton() {
  const visible = useValue(visible$);
  const panelOpen = useValue(panelOpen$);
  const raw = useValue(payload$);
  const data = safeParse(raw);

  const [pos, setPos] = useState({ right: 16, top: 60 });
  const dragRef = useRef({ dragging: false, moved: false, startX: 0, startY: 0, startRight: 16, startTop: 60 });

  if (!visible) return null;

  const onMouseDown = (e) => {
    dragRef.current = {
      dragging: true,
      moved: false,
      startX: e.clientX,
      startY: e.clientY,
      startRight: pos.right,
      startTop: pos.top
    };
    const onMove = (ev) => {
      if (!dragRef.current.dragging) return;
      const dx = ev.clientX - dragRef.current.startX;
      const dy = ev.clientY - dragRef.current.startY;
      if (Math.abs(dx) > 3 || Math.abs(dy) > 3) dragRef.current.moved = true;
      setPos({
        right: Math.max(4, dragRef.current.startRight - dx),
        top: Math.max(4, dragRef.current.startTop + dy)
      });
    };
    const onUp = () => {
      dragRef.current.dragging = false;
      window.removeEventListener("mousemove", onMove);
      window.removeEventListener("mouseup", onUp);
    };
    window.addEventListener("mousemove", onMove);
    window.addEventListener("mouseup", onUp);
  };

  const onClick = () => {
    if (dragRef.current.moved) return;
    safeTrigger("togglePanel");
  };

  const fps = num(data.fps || 0, 0);
  const bColor = bottleneckColor(data.bottleneck);

  return React.createElement(
    "div",
    {
      style: {
        position: "fixed",
        right: `${pos.right}px`,
        top: `${pos.top}px`,
        zIndex: 999
      }
    },
    React.createElement(
      "button",
      {
        type: "button",
        onMouseDown,
        onClick,
        title: "Better FPS",
        style: {
          display: "flex",
          alignItems: "center",
          padding: "5rem 10rem",
          borderRadius: "8rem",
          border: panelOpen ? `1rem solid ${bColor}` : "1rem solid rgba(148,163,184,0.45)",
          background: panelOpen ? "rgba(15,23,42,0.96)" : "rgba(15,23,42,0.82)",
          color: "#f8fafc",
          fontSize: "12rem",
          fontWeight: 700,
          cursor: "pointer",
          boxShadow: "0 4rem 14rem rgba(0,0,0,0.4)"
        }
      },
      React.createElement("span", { style: { color: fpsColor(data.fps), marginRight: "6rem" } }, `${fps} FPS`),
      React.createElement("span", { style: { width: "7rem", height: "7rem", borderRadius: "4rem", background: bColor, display: "inline-block" } })
    )
  );
}

function BetterFpsDashboard() {
  const visible = useValue(visible$);
  const panelOpen = useValue(panelOpen$);
  const raw = useValue(payload$);
  const [tab, setTab] = useState("overview");

  if (!visible || !panelOpen) return null;

  const d = safeParse(raw);
  const isZh = (d.locale || "zh-HANT").startsWith("zh");
  const L = (en, zh) => (isZh ? zh : en);

  const btnStyle = (active) => ({
    flex: 1,
    padding: "5rem 6rem",
    marginRight: "3rem",
    borderRadius: "5rem",
    border: active ? "1rem solid #38bdf8" : "1rem solid rgba(255,255,255,0.12)",
    background: active ? "rgba(56,189,248,0.22)" : "rgba(255,255,255,0.05)",
    color: active ? "#e0f2fe" : "#cbd5e1",
    fontSize: "11rem",
    fontWeight: active ? 700 : 500,
    cursor: "pointer"
  });

  const actionBtn = (bg) => ({
    padding: "5rem 9rem",
    marginRight: "4rem",
    marginBottom: "4rem",
    borderRadius: "5rem",
    border: "1rem solid rgba(255,255,255,0.14)",
    background: bg || "rgba(255,255,255,0.08)",
    color: "#f8fafc",
    fontSize: "10rem",
    fontWeight: 600,
    cursor: "pointer"
  });

  const meshPct = d.meshBudget > 0 ? Math.min(100, Math.round((d.meshUsed / d.meshBudget) * 100)) : 0;
  const ramPct = d.ramTotal > 0 ? Math.min(100, Math.round((d.ramUsed / d.ramTotal) * 100)) : 0;

  return React.createElement(
    "div",
    {
      style: {
        position: "fixed",
        right: "16px",
        top: "98px",
        width: "400rem",
        maxHeight: "540rem",
        zIndex: 998,
        display: "flex",
        flexDirection: "column",
        padding: "12rem",
        borderRadius: "10rem",
        background: "linear-gradient(180deg, rgba(15,23,42,0.96), rgba(9,13,24,0.96))",
        border: "1rem solid rgba(148,163,184,0.35)",
        color: "#e2e8f0",
        boxShadow: "0 12rem 30rem rgba(0,0,0,0.55)"
      }
    },
    // Header
    React.createElement(
      "div",
      { style: { display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: "8rem" } },
      React.createElement(
        "div",
        { style: { display: "flex", alignItems: "center" } },
        React.createElement("span", { style: { fontSize: "14rem", fontWeight: 700, color: "#f8fafc", marginRight: "8rem" } }, "Better FPS"),
        React.createElement(
          "span",
          {
            style: {
              fontSize: "10rem",
              fontWeight: 700,
              padding: "2rem 6rem",
              borderRadius: "4rem",
              background: "rgba(255,255,255,0.08)",
              color: bottleneckColor(d.bottleneck)
            }
          },
          d.bottleneck || "None"
        )
      ),
      React.createElement(
        "div",
        { style: { display: "flex" } },
        React.createElement(
          "button",
          {
            type: "button",
            onClick: () => safeTrigger("toggleMasterEnable"),
            style: actionBtn(d.enabled ? "rgba(34,197,94,0.3)" : "rgba(239,68,68,0.3)")
          },
          d.enabled ? L("ON", "\u555f\u7528") : L("OFF", "\u505c\u7528")
        ),
        React.createElement(
          "button",
          { type: "button", onClick: () => safeTrigger("togglePanel"), style: actionBtn("rgba(255,255,255,0.1)") },
          "X"
        )
      )
    ),
    // Tabs
    React.createElement(
      "div",
      { style: { display: "flex", marginBottom: "10rem" } },
      React.createElement("button", { type: "button", style: btnStyle(tab === "overview"), onClick: () => setTab("overview") }, L("Overview", "\u7e3d\u89bd")),
      React.createElement("button", { type: "button", style: btnStyle(tab === "profiler"), onClick: () => setTab("profiler") }, L("Profiler", "\u5256\u6790")),
      React.createElement("button", { type: "button", style: btnStyle(tab === "pipeline"), onClick: () => setTab("pipeline") }, L("Pipeline", "\u7ba1\u7dda")),
      React.createElement("button", { type: "button", style: btnStyle(tab === "memory"), onClick: () => setTab("memory") }, L("Memory", "\u8a18\u61b6\u9ad4"))
    ),
    // Content
    React.createElement(
      Scrollable,
      { style: { flex: 1, maxHeight: "420rem" } },
      tab === "overview" &&
        React.createElement(
          "div",
          null,
          React.createElement(
            "div",
            { style: { display: "flex", marginBottom: "10rem" } },
            React.createElement(MetricPill, { label: "AVG FPS", value: num(d.fps, 1), color: fpsColor(d.fps) }),
            React.createElement(MetricPill, { label: "1% LOW", value: num(d.low1, 1), color: fpsColor(d.low1) }),
            React.createElement(MetricPill, { label: "GPU BOUND", value: `${num(d.gpuBound, 0)}%`, color: "#38bdf8" })
          ),
          React.createElement(BarRow, { label: L("CPU Game", "CPU \u904a\u6232"), ms: d.cpuGame, maxMs: 40, color: "#fb923c" }),
          React.createElement(BarRow, { label: L("CPU Render", "CPU \u5f69\u73fe"), ms: d.cpuRender, maxMs: 40, color: "#f472b6" }),
          React.createElement(BarRow, { label: "GPU", ms: d.gpu, maxMs: 40, color: "#38bdf8" }),
          React.createElement(
            "div",
            { style: { marginTop: "8rem", marginBottom: "6rem", fontSize: "10rem", color: "#94a3b8" } },
            L("Performance Preset", "\u6548\u80fd\u9810\u8a2d\u6a94")
          ),
          React.createElement(
            "div",
            { style: { display: "flex", marginBottom: "8rem" } },
            PRESETS.map((p) =>
              React.createElement(
                "button",
                {
                  key: p.id,
                  type: "button",
                  style: btnStyle(d.preset === p.id),
                  onClick: () => safeTrigger("applyPreset", p.id)
                },
                isZh ? p.labelZh : p.labelEn
              )
            )
          ),
          React.createElement(
            "div",
            { style: { display: "flex", flexWrap: "wrap", marginTop: "6rem" } },
            React.createElement(
              "button",
              {
                type: "button",
                onClick: () => safeTrigger("toggleGovernor"),
                style: actionBtn(d.governor ? "rgba(14,165,233,0.3)" : "rgba(255,255,255,0.08)")
              },
              `${L("Governor", "\u63a7\u5236\u5668")}: ${d.governor ? "ON" : "OFF"} (${d.targetFps || 60})`
            ),
            React.createElement(
              "button",
              {
                type: "button",
                onClick: () => safeTrigger("applyHq100Fps"),
                style: actionBtn("rgba(14,165,233,0.44)")
              },
              L("HQ 100 FPS (DLSS Bal)", "\u9ad8\u756b\u8cea 100 FPS (DLSS \u5e73\u8861)")
            ),
            React.createElement(
              "button",
              {
                type: "button",
                onClick: () => safeTrigger("apply100FpsTurbo"),
                style: actionBtn("rgba(16,185,129,0.42)")
              },
              L("100+ FPS Turbo (DLSS Perf)", "100+ FPS \u6975\u901f\u6a21\u5f0f")
            ),
            React.createElement(
              "button",
              {
                type: "button",
                onClick: () => safeTrigger("applyRecommendedDlss"),
                style: actionBtn("rgba(99,102,241,0.38)")
              },
              L("Best Upscaler + VSync Off", "\u5957\u7528\u6700\u4f73\u5347\u983b + \u95dc VSync")
            )
          ),
          React.createElement(
            "div",
            { style: { marginTop: "6rem", fontSize: "10rem", color: "#94a3b8" } },
            `Gov LOD: ${num((d.govLod || 1) * 100, 0)}% | Shadow: ${num((d.govShadow || 1) * 100, 0)}% | SimPace: 1/${d.simPace || 1}`
          ),
          d.msg
            ? React.createElement("div", { style: { marginTop: "6rem", fontSize: "10rem", color: "#86efac" } }, d.msg)
            : null
        ),
      tab === "profiler" &&
        React.createElement(
          "div",
          null,
          React.createElement(
            "div",
            { style: { display: "flex", flexWrap: "wrap", marginBottom: "8rem" } },
            React.createElement(
              "button",
              {
                type: "button",
                onClick: () => safeTrigger("toggleProfiler"),
                style: actionBtn(d.profMode === "Full" ? "rgba(34,197,94,0.3)" : (d.profMode === "Standard" ? "rgba(56,189,248,0.28)" : "rgba(255,255,255,0.08)"))
              },
              `${L("Mode", "\u6a21\u5f0f")}: ${d.profMode || "Standard"}`
            ),
            React.createElement("button", { type: "button", onClick: () => safeTrigger("resetProfiler"), style: actionBtn() }, L("Reset", "\u91cd\u7f6e")),
            React.createElement("button", { type: "button", onClick: () => safeTrigger("exportReport"), style: actionBtn("rgba(56,189,248,0.28)") }, L("Export Report", "\u532f\u51fa\u5831\u544a"))
          ),
          React.createElement(
            "div",
            { style: { display: "flex", justifyContent: "space-between", fontSize: "9rem", color: "#64748b", padding: "0 6rem 4rem 6rem" } },
            React.createElement("span", null, L("SYSTEM [ASSEMBLY]", "\u7cfb\u7d71 [\u7d44\u4ef6]")),
            React.createElement(
              "div",
              { style: { display: "flex", textAlign: "right" } },
              React.createElement("span", { style: { width: "44rem" } }, "AVG"),
              React.createElement("span", { style: { width: "44rem" } }, "P95"),
              React.createElement("span", { style: { width: "32rem" } }, "SPK")
            )
          ),
          React.createElement(SystemTable, {
            title: L(`Top 1% Low Spikes (Dual: ${d.dualSpk || 0} | GC: ${d.gcSpk || 0})`, `1% Low \u5c16\u5cf0\u6b78\u56e0 (\u96d9\u6a19: ${d.dualSpk || 0} | GC: ${d.gcSpk || 0})`),
            rows: d.topSpikes,
            emptyText: L("No spikes recorded yet.", "\u5c1a\u7121\u7570\u5e38\u5c16\u5cf0\u7d00\u9304\u3002")
          }),
          React.createElement(SystemTable, {
            title: L("Top Mod Systems", "\u7b2c\u4e09\u65b9\u6a21\u7d44\u8017\u6642\u6392\u884c"),
            rows: d.mods,
            emptyText: L("No mod system samples yet.", "\u5c1a\u7121\u6a21\u7d44\u63a1\u6a23\u6578\u64da\u3002")
          }),
          React.createElement(SystemTable, {
            title: L("Top Vanilla ECS Systems", "\u539f\u7248 ECS \u7cfb\u7d71\u8017\u6642\u6392\u884c"),
            rows: d.vanilla,
            emptyText: L("No vanilla system samples yet.", "\u5c1a\u7121\u539f\u7248\u7cfb\u7d71\u63a1\u6a23\u6578\u64da\u3002")
          })
        ),
      tab === "pipeline" &&
        React.createElement(
          "div",
          null,
          React.createElement(StatusRow, { label: L("Harmony Patches", "Harmony \u4fee\u6b63\u639b\u920e"), value: d.patchOk ? "ACTIVE" : "INACTIVE", color: d.patchOk ? "#4ade80" : "#f87171" }),
          React.createElement(StatusRow, {
            label: L("CPU AVX2+FMA3 (Sim)", "CPU AVX2+FMA3 (\u6a21\u64ec)"),
            value: d.avx2On ? `ON (${d.avx2Patched || 0}/${d.avx2Total || 8} | ${d.avx2Calls || 0} | ${num(d.avx2Us, 1)}us)` : `OFF (${d.cpuIsa || "N/A"})`,
            color: d.avx2On && (d.avx2Patched || 0) > 0 ? "#4ade80" : "#94a3b8"
          }),
          React.createElement(StatusRow, {
            label: L("CPU AVX2+FMA3 (Stats)", "CPU AVX2+FMA3 (\u7d71\u8a08)"),
            value: d.avx2On ? `ON (${d.avx2StatCalls || 0} | ${num(d.avx2StatUs, 1)}us)` : `OFF`,
            color: d.avx2On ? "#4ade80" : "#94a3b8"
          }),
          React.createElement(StatusRow, { label: L("Shader Quality Tier", "Shader \u54c1\u8cea\u968e\u5c64"), value: d.shaderTier || "Default" }),
          React.createElement(StatusRow, { label: L("Shadow Cascades", "\u9670\u5f71\u7d1a\u806f\u5c64\u6578"), value: `${d.cascades || 4}` }),
          React.createElement(StatusRow, { label: L("Shadow Distance Scale", "\u9670\u5f71\u8ddd\u96e2\u500d\u7387"), value: `${num((d.shadowDist || 1) * 100, 0)}%` }),
          React.createElement(StatusRow, { label: L("Shadow LOD Bias", "\u9670\u5f71 LOD \u504f\u79fb"), value: `${d.shadowBias || 0}` }),
          React.createElement(StatusRow, { label: L("Shadow Res Fix", "\u9670\u5f71\u89e3\u6790\u5ea6 Bug \u4fee\u6b63"), value: d.shadowFix ? `${d.shadowRes || 2048}px` : "OFF", color: d.shadowFix ? "#4ade80" : "#94a3b8" }),
          React.createElement(StatusRow, { label: L("Effective LOD", "\u5be6\u969b LOD \u500d\u7387"), value: `${num((d.lodEff || 1) * 100, 0)}%` }),
          React.createElement(StatusRow, { label: L("LOD Cross-Fade", "LOD Cross-Fade"), value: d.cfOff ? "OFF (Saved)" : "ON", color: d.cfOff ? "#4ade80" : "#fbbf24" }),
          React.createElement(StatusRow, { label: L("Motion Vectors", "Motion Vectors"), value: d.mv ? "ON (Required)" : "OFF (Saved)", color: d.mv ? "#93c5fd" : "#4ade80" }),
          React.createElement(StatusRow, { label: L("Sim Pacer", "\u6a21\u64ec\u89e3\u8026\u7bc0\u6d41"), value: `1 / ${d.simPace || 1} (skip: ${d.simSkip || 0})`, color: (d.simPace || 1) > 1 ? "#4ade80" : "#94a3b8" }),
          React.createElement(StatusRow, { label: L("Late-Game Sim Stride", "\u5927\u57ce\u80cc\u666f\u6a21\u64ec\u6b65\u9032"), value: `1 / ${d.lgStride || 1} (skip: ${d.lgSkip || 0})`, color: (d.lgStride || 1) > 1 ? "#4ade80" : "#94a3b8" }),
          React.createElement(StatusRow, { label: L("50Hz Aux Render", "50Hz \u8f14\u52a9\u6e32\u67d3/\u97f3\u6548"), value: `skip: ${d.auxSkip || 0}`, color: (d.auxSkip || 0) > 0 ? "#4ade80" : "#94a3b8" }),
          React.createElement(StatusRow, { label: L("Vanilla UI Throttle", "\u539f\u7248 UI \u667a\u6167\u964d\u983b"), value: `skip: ${d.uiSkip || 0}`, color: (d.uiSkip || 0) > 0 ? "#4ade80" : "#94a3b8" }),
          React.createElement(StatusRow, { label: L("Job Workers", "Job Worker \u57f7\u884c\u7dd2"), value: `${d.jwActive || 0} / ${d.jwDef || 0}`, color: (d.jwActive || 0) > 0 ? "#93c5fd" : "#94a3b8" }),
          React.createElement(StatusRow, { label: L("Volumetric Clouds", "\u9ad4\u7a4d\u96f2"), value: d.cloudsOff ? "OFF (Saved)" : "ON", color: d.cloudsOff ? "#4ade80" : "#fbbf24" }),
          React.createElement(StatusRow, { label: "SSAO / SSR", value: `${d.ssaoOff ? "OFF" : "ON"} / ${d.ssrOff ? "OFF" : "ON"}`, color: d.ssaoOff && d.ssrOff ? "#4ade80" : "#fbbf24" }),
          React.createElement(StatusRow, { label: L("Sun Shadows", "\u592a\u967d\u9670\u5f71"), value: d.shdOff ? "OFF (Max FPS)" : `${d.shadowRes || 2048}px x${d.cascades || 4}`, color: d.shdOff ? "#4ade80" : "#cbd5e1" }),
          React.createElement(StatusRow, { label: L("Water GPU Interval", "\u6c34\u9ad4 GPU \u9593\u9694"), value: `1 / ${d.waterInt || 1} (skip: ${d.waterSkip || 0})` })
        ),
      tab === "memory" &&
        React.createElement(
          "div",
          null,
          React.createElement(BarRow, {
            label: `${L("Mesh Cache", "\u7db2\u683c\u5feb\u53d6")} (${num(d.meshUsed, 0)} / ${num(d.meshBudget, 0)} MB)`,
            ms: meshPct,
            maxMs: 100,
            color: meshPct > 95 ? "#f87171" : meshPct > 80 ? "#fbbf24" : "#4ade80"
          }),
          React.createElement(BarRow, {
            label: `${L("System RAM", "\u7cfb\u7d71\u8a18\u61b6\u9ad4")} (${num(d.ramUsed, 0)} / ${num(d.ramTotal, 0)} MB)`,
            ms: ramPct,
            maxMs: 100,
            color: ramPct > 88 ? "#f87171" : ramPct > 75 ? "#fbbf24" : "#38bdf8"
          }),
          React.createElement(StatusRow, { label: L("Process RAM (CS2)", "\u904a\u6232\u7a0b\u5e8f RAM (CS2)"), value: `${num(d.procRam, 0)} MB`, color: "#93c5fd" }),
          React.createElement(StatusRow, { label: L("Unity Heap", "Unity \u5167\u90e8\u914d\u7f6e"), value: `${num(d.unityRam, 0)} MB`, color: "#94a3b8" }),
          React.createElement(StatusRow, { label: L("Pressure Warning", "\u58d3\u529b\u8b66\u544a"), value: d.memWarn ? "HIGH" : "OK", color: d.memWarn ? "#f87171" : "#4ade80" }),
          React.createElement(StatusRow, { label: L("Unload Pulse Active", "\u5378\u8f09\u8108\u885d\u72c0\u614b"), value: d.memPulse ? "PULSING" : "IDLE", color: d.memPulse ? "#fbbf24" : "#94a3b8" }),
          React.createElement(StatusRow, { label: L("Total Unload Pulses", "\u7d2f\u8a08\u5378\u8f09\u6b21\u6578"), value: `${d.memPulses || 0}` }),
          React.createElement(StatusRow, { label: L("Memory Mode", "\u8a18\u61b6\u9ad4\u6a21\u5f0f"), value: d.memMode || "Balanced", color: "#93c5fd" }),
          React.createElement(StatusRow, { label: L("VT CPU Cache", "VT CPU \u5feb\u53d6"), value: `${d.vtApp || 0} / ${d.vtOrig || 0} MB` }),
          React.createElement(StatusRow, { label: L("Async Upload", "\u975e\u540c\u6b65\u4e0a\u50b3"), value: `${d.upSlice || 0} ms | ${d.upPers ? "Persist" : "NoPersist"}${d.mipDisc ? " | DropMip" : ""}` }),
          React.createElement(StatusRow, { label: L("UI Image Cleanups", "UI \u5716\u7247\u5feb\u53d6\u6e05\u7406"), value: `${d.uiClean || 0} (${num(d.uiRecMb, 1)} MB)` }),
          React.createElement(StatusRow, { label: L("Adaptive GC", "\u81ea\u9069\u61c9\u589e\u91cf GC"), value: d.agcOff ? "AUTO-OFF (P99)" : `${d.agcCalls || 0} calls${d.gcNonGen ? " (Boehm)" : ""}`, color: d.agcOff ? "#fbbf24" : "#4ade80" }),
          React.createElement(StatusRow, { label: L("Dual Spikes / GC", "\u96d9\u6a19\u5c16\u5cf0 / GC"), value: `${d.dualSpk || 0} / ${d.gcSpk || 0}`, color: (d.dualSpk || 0) > 0 ? "#fb923c" : "#4ade80" }),
          React.createElement(StatusRow, { label: L("Incremental GC Slice", "\u6f38\u9032\u5f0f GC \u6642\u9593\u7247"), value: `${num(d.gcSlice, 2)} / ${num(d.gcOrigSlice || 3, 2)} ms` }),
          React.createElement(StatusRow, { label: L("GC Events / Max", "GC \u6b21\u6578 / \u6700\u5927\u8017\u6642"), value: `${d.gcEv || 0} (${num(d.gcMaxMs, 1)} ms)`, color: (d.gcMaxMs || 0) > 33 ? "#fb923c" : "#93c5fd" }),
          React.createElement(StatusRow, { label: L("Managed Heap / Alloc", "\u8a17\u7ba1\u5806\u758a / \u914d\u7f6e\u7387"), value: `${num(d.mHeap, 0)} MB (${num(d.mAllocRate, 1)} MB/s)` }),
          React.createElement(StatusRow, { label: L("Frame Spikes (>=50ms)", "\u5e40\u5361\u9813\u5c16\u5cf0"), value: `${d.spikes || 0}`, color: (d.spikes || 0) > 0 ? "#fb923c" : "#4ade80" })
        )
    )
  );
}

const register = (moduleRegistry) => {
  moduleRegistry.append("GameTopRight", FpsLauncherButton);
  moduleRegistry.append("Game", BetterFpsDashboard);
};

export const hasCSS = false;
export default register;
