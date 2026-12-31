# Better FPS

A performance diagnostics and root-cause optimization mod for **Cities: Skylines II 1.7**.

- **Paradox Mods**: https://mods.paradoxplaza.com/mods/174347/Windows (Mod ID: `174347`)
- **Latest Version**: `v1.0.5` (strictly vanilla-only optimizations — never modifies or throttles third-party mods)

## Benchmark Update (v1.0.5, Warm Runs)

| Metric | Vanilla (Original) | v1.0.4 | **v1.0.5 (`Standard`)** | **v1.0.5 (`Full`)** | v1.0.5 Std vs v1.0.4 |
|---|---:|---:|---:|---:|---|
| **Benchmark Avg FPS** | 34.46 FPS | 55.59 FPS | **57.14 FPS** | **56.88 FPS** | **+2.8%** |
| **Median Frame Time** | 28.12 ms | 17.70 ms | **17.17 ms** | 17.34 ms | **-0.53 ms** |
| **P95 / P99 Frame Time** | 42.91 / 49.97 ms | 24.93 / 29.37 ms | **23.89 / 28.93 ms** | 23.99 / 28.51 ms | **-1.04 / -0.44 ms** |
| **CPU Game Avg** | 17.06 ms | 10.49 ms | **9.74 ms** | 9.90 ms | **-7.1%** |
| **CPU Render Avg** | 11.55 ms | 7.41 ms | **6.81 ms** | 6.89 ms | **-8.1%** |
| **CPU Total Avg** | 28.59 ms | 17.91 ms | **16.54 ms** | 16.79 ms | **-7.6%** |
| **GPU Avg / P95** | 26.42 / 35.80 ms | 17.23 / 21.84 ms | **16.84 / 21.35 ms** | 16.89 / 21.38 ms | **-2.3% / -2.2%** |
| **Simulation Ticks** | 6,869 | 1,473 | 1,459 | **1,474** | Matched |
| **Live Avg FPS** | ~66 FPS | 110.89 FPS | **112.12 FPS** | **119.72 FPS** | **+1.2 ～ +8.8 FPS** |

## Before / After Benchmarks (v1.0.4 Charts)

Tested on **AMD Ryzen 5 5600X (6C/12T) · NVIDIA RTX 5070 12GB · 24GB RAM · 2560×1440 @ 165Hz · Direct3D 11 · CS2 1.7.0f1** (`HighQuality100Fps` preset).

![Better FPS v1.0.4 Benchmark Before/After Overview](Properties/Benchmark_BA_Overview.png)

![Better FPS v1.0.4 Frame-Time Curves and Live Gameplay](Properties/Benchmark_BA_Details.png)

### In-Game Benchmark (`Benchmark_original.coc` → `Benchmark.coc`)

| Metric | Before (Vanilla) | After (v1.0.4) | Delta |
|---|---:|---:|---:|
| **Avg FPS** | 34.46 FPS | **55.59 FPS** | **+61.3%** |
| **Median FPS** | 35.57 FPS | **56.50 FPS** | **+58.8%** |
| **1% Low FPS** (computed) | 16.56 FPS | **28.80 FPS** | **+73.9%** |
| **0.1% Low FPS** (computed) | 11.67 FPS | **20.75 FPS** | **+77.8%** |
| **Phase 3 (Heavy Downtown)** | 28.02 FPS | **53.07 FPS** | **+89.4%** |
| **CPU Game Avg** | 17.06 ms | **10.49 ms** | **-38.5%** |
| **CPU Render Avg** | 11.55 ms | **7.41 ms** | **-35.8%** |
| **CPU Total Avg** | 28.59 ms | **17.91 ms** | **-37.4%** |
| **GPU Avg** | 26.42 ms | **17.23 ms** | **-34.8%** |
| **Frame P95 / Max** | 42.91 / 105.70 ms | **24.93 / 51.18 ms** | **-41.9% / -51.6%** |
| **Stutters ≥33.3 ms (<30 FPS)** | 805 frames (26.8%) | **19 frames (0.4%)** | **-97.6%** |
| **60+ FPS Frames** | 2 frames (0.1%) | **1,662 frames (33.3%)** | **+33.2 pt** |
| **Loading Time** | 10.08 s | **9.26 s** | **-8.1%** |
| **Simulation Ticks** | 6,869 | 1,473 | -78.6% (paced) |

### Live Gameplay Report (`04:10:24` → `04:14:07`, DLSS 4 Balanced + VSync Off)

| Metric | Baseline | After (v1.0.4) | Delta |
|---|---:|---:|---:|
| **Avg FPS** | 97.62 FPS | **110.89 FPS** | **+13.6%** |
| **CPU Main (Game + Render)** | 9.88 ms | **7.91 ms** | **-19.9%** |
| **GPU Avg** | 8.66 ms | **5.81 ms** | **-32.9%** |
| **Frame Spikes (≥50 ms)** | 51 | **10** | **-80.4%** |
| **Governor Visual Scale** | `1.00` | **`1.00`** | Zero downgrade |
| **AVX2 + FMA3 Sim Engine** | `8/8` patched | **`8/8` active** | 34 calls · 815,104 cells · 193.99 µs avg |
| **Passive Vanilla UI Skips** | — | **`143,440`** | 40 non-interactive systems @ 25–35 Hz |
| **JobWorker Threads** | Default | **`9 / 11`** | Reserve 2 threads for Main/Render |

> **Notes**
> - In the in-game benchmark, `simulationTicks` dropped from `6,869` to `1,473` due to decoupled frame-budgeted simulation pacing. Independent **GPU (-34.8%)** and **CPU Render (-35.8%)** improvements (plus live **110.89 Avg FPS** at `1.00x` visual scale) confirm genuine rendering pipeline gains.
> - In the `04:14:07` live gameplay capture, 1% Low dipped to `37.35 FPS` solely due to a single `1,938.66 ms` freeze in the third-party mod `Placemaker` (`AssetCatalogSystem` during `UIUpdate`). Better FPS strictly leaves third-party mods untouched.

## Key Features (v1.0.5)

- **Frame Stability & 1% Low Engine**: Weighted dynamic-interval phase-staggered throttling (zero-alloc in-place LPT rebalancing), zero-boxing Harmony `FieldRefAccess` hooks, lock-free indexed `Standard` Phase profiling (pre-cached enum names, zero per-frame allocations), 4 Hz deferred `FrameStats` sorting, Dual 1% Low Spike Tracker with Mono Boehm GC-delta attribution, engine-default `3 ms` incremental GC slice preservation in `HighQuality100Fps`, and GC slice/heap/allocation-rate diagnostics.
- **Three-Tier RAM Manager (`Performance` / `Balanced` / `LowMemory`)**: Shrink-only Virtual Texturing CPU cache protection, async upload smoothing, cooldown-gated Coherent UI unused image cache cleanup, and `LowMemory`-only unused mip discard (`Balanced` never drops mipmaps).
- **Native 256-bit CPU AVX2 + FMA3 Sim Engine (Vanilla Only, 10 Kernels)**: Safely probes `CPUID` and `XGETBV`, then runs 8 vanilla dense-grid simulation systems asynchronously on Unity Job workers (`NoisePollution`, `GroundPollution`, `AirPollution`, `WindSimulation` pressure + 43.6× height-deduplicated velocity pass with persistent `Heights2D` buffer reuse, `TrafficAmbience`, `GroundWater`, `ZoneAmbience`, and `WindTexture`) plus AVX2 frame-stats reduction. Embedded as a zero-dependency native DLL (`BetterFPS_Avx2.dll`).
- **Passive Vanilla UI Throttling (25–35 Hz)**: Throttles 40 non-interactive vanilla `Game.UI.InGame` infoview and HUD data systems while strictly excluding tools, toolbar, camera, selection, menus, and all third-party mods.
- **Ryzen / Multi-Core JobWorker Tuning**: Reserves configurable logical threads (default `2` in high-FPS presets, floor `4`) to cut SMT and L2 cache contention with Main and Render threads. Cleanly restored on disable or dispose.
- **Real-Time System & Frame Profiler**: Harmony transpiler on `Game.UpdateSystem.Update` separating **Vanilla ECS Systems**, **Third-Party Mod Systems**, and **Load / One-Shot Phases**, with clean generic formatting, real Windows OS/Process RAM, Avg/P95/Max/Spikes, and Markdown + JSON export (`Logs/BetterFPS_Report_*.md`).
- **Coprime Background Simulation Scaler & 50Hz Aux Throttling**: Throttles non-movement vanilla background systems using strides coprime to 16 (`1/3`, `1/5`) so zero ECS buckets starve. Never touches vehicle/pedestrian movement or pathfinding.
- **PC-Hidden Engine Parameters & HDRP Tuning**: Unlocks console-only `ExtraQualitySettings` (Shader Quality Tier & Shadow Cascade Split Count), exposes `RenderingSystem.shadowBias`, tunes HDRP Fog/Clouds/SSAO/SSR/DoF/MotionBlur/Terrain/Water, preserves terrain tessellation by default, and provides 1-click best upscaler (DLSS 4 / FSR 4 / FSR 3 / XeSS 3) + VSync Off buttons.
- **Adaptive FPS Governor & VRAM/Stutter Guard**: Hysteresis bottleneck classifier (`GpuBound` / `CpuRenderBound` / `CpuGameBound` / `Balanced`), VRAM-calibrated `BatchMeshSystem.memoryBudget`, cooldown-gated unload pulses, and incremental GC time-slice tuning.
- **Root-Cause Engine Fixes**: Hardcoded `2048f` shadow resolution fix, safe Motion Vector gating, `WaterSystem.OnSimulateGPU` throttling, and zoom/motion LOD curve in `BatchDataSystem.GetLevelOfDetail`.
- **Bilingual UI**: Draggable in-game FPS pill and 4-tab dashboard (`Overview`, `Profiler`, `Pipeline`, `Memory`) plus Options UI in `en-US` and `zh-HANT`.

## Compatibility

- **Third-Party Mods**: Better FPS strictly excludes third-party mod assemblies from throttling and AVX2 hooks.
- **Big City Performance (`TevBenji/Big-City-Performance`)**: Compatible. Better FPS handles rendering/GPU/frame-pacing/VRAM/GC and AVX2 dense-grid kernels, while Big City Performance handles route deadlines and citizen dormancy. When Big City Performance's `CountPace` patch is active, Better FPS automatically avoids double-throttling `CountHouseholdDataSystem`, `CountCompanyDataSystem`, and `CountResidentialPropertySystem`. If you prioritize simulation speed over FPS cap in mega-cities, lower `Target FPS` or disable `Decouple Sim Pacing` in Better FPS, and keep `Extra simulation steps` off in Big City Performance while `Decouple Sim Pacing` is enabled.

## Build & Test

```powershell
# Run xUnit unit tests (46 tests including native AVX2+FMA3 kernel checks)
dotnet test tests\BetterFPS.Tests\BetterFPS.Tests.csproj -c Release

# Run UI regression checks
node tests\UI\test-ui-regressions.js

# Build mod (Release, CS2 modding toolchain required)
dotnet build BetterFPS.csproj -c Release
```
