# Better FPS

A performance diagnostics and root-cause optimization mod for **Cities: Skylines II 1.7**.

### Key Features (v1.0.5)
- **Frame Stability and 1% Low Engine**: Weighted phase-staggered throttling eliminates same-frame bursts across passive vanilla UI and auxiliary systems, paired with zero-boxing Harmony FieldRef hooks, a unified lock-free profiler cache, 4 Hz deferred FrameStats sorting, Dual 1% Low Spike Attribution (with Mono Boehm GC-delta tracking), and conservative headroom-based Adaptive Incremental GC with an automatic P99 regression watchdog.
- **Three-Tier RAM Manager (Performance / Balanced / LowMemory)**: Shrink-only Virtual Texturing CPU cache protection (never increases past engine defaults), async upload smoothing, cooldown-gated Coherent UI unused image cleanup with measured reclaimed MB, and LowMemory-only mipmap discard and non-persistent upload buffer.
- **Native 256-bit CPU AVX2 and FMA3 Sim Engine (Vanilla Only, 10 Kernels)**: Safely probes CPUID and XGETBV, then accelerates 8 vanilla dense-grid systems (including both Pressure and 43.6x deduplicated Velocity passes with persistent height-buffer reuse, plus Noise/Ground/Air Pollution, TrafficAmbience, GroundWater, ZoneAmbience, and WindTexture) asynchronously on Unity Job worker threads plus AVX2 frame-stats reduction. Never modifies third-party mods.
- **Vanilla Passive UI Throttling and JobWorker Tuning**: Runs 40 non-interactive vanilla infoview and data UI systems at 25-35 Hz (zero effect on tools, camera, selection, or mods) and reserves logical threads on multi-core CPUs to cut SMT/L2 cache contention.
- **Real-Time System and Frame Profiler**: Low-overhead Harmony transpiler on `Game.UpdateSystem.Update` separating **Vanilla ECS Systems** vs **Third-Party Mod Systems** and **Load / One-Shot Phases** (`Deserialize`, `PrefabReferences`, `PrefabUpdate`), with clean generic type formatting, real Windows OS/Process RAM, Avg/P95/Max/Spikes, and Markdown + JSON report export (`Logs/BetterFPS_Report_*.md`).
- **High-Quality 100+ FPS Late-Game Mode**: Default `HighQuality100Fps` preset preserves volumetric clouds, atmospheric fog, SSAO, SSR, and crisp 2048px shadows while accelerating late-game mega-cities.
- **Coprime Background Simulation Scaler**: Throttles non-movement background systems (pets, wildlife, statistics counters, wind, snow, tree growth; plus pollution and happiness under CPU load) using strides coprime to 16 (`1/3`, `1/5`) so zero ECS buckets starve. Never touches vehicle/pedestrian movement or pathfinding.
- **50Hz Auxiliary Render and Audio Throttling**: Runs auxiliary audio, infoview colors, wind texture, and icon layout systems every other frame for invisible CPU savings at high refresh rates.
- **Decoupled Frame-Budgeted Simulation Pacing**: Smoothly paces `SimulationSystem.OnUpdate` ticks across frames when CPU exceeds target frame time without freezing interpolation or breaking UI speed controls.
- **PC-Hidden Engine Parameters and HDRP Pipeline Tuning**: Unlocks console-only `ExtraQualitySettings` (Shader Quality Tier and Shadow Cascade Split Count), exposes `RenderingSystem.shadowBias`, scales `CameraUpdateSystem.ShadowCascadeLevels`, disables `lodCrossFade` and 8x outlines MSAA, tunes HDRP Fog/Clouds/SSAO/SSR/DoF/MotionBlur/Terrain/Water, and adds 1-click best upscaler (DLSS 4 / FSR 4 / FSR 3 / XeSS 3) + VSync Off buttons.
- **Adaptive FPS Governor**: Closed-loop hysteresis controller classifying `GpuBound` / `CpuRenderBound` / `CpuGameBound` / `Balanced` bottlenecks and dynamically adjusting LOD, shadow distance, shadow bias, culling, lights, post-FX, and `SimulationSystem.performancePreference`.
- **VRAM and Stutter Guard**: Calibrates `BatchMeshSystem.memoryBudget` and `strictMemoryBudget` to GPU VRAM, pulses `forceMeshUnloading` only during sustained overruns with cooldown, and tunes Unity incremental GC time slicing.
- **Root-Cause Engine Fixes**:
  1. Fixes vanilla CS2's hardcoded `2048f` shadow resolution inside `RenderingSystem.GetShadowCullingData`.
  2. Smart Motion Vector gating inside `RenderingSystem.GetMotionVectorsEnabled` (always keeps motion vectors ON when any temporal upscaler/TAA/MotionBlur/Reprojection is active).
  3. Skips/throttles `WaterSystem.OnSimulateGPU` when paused or on skipped frames.
  4. Zoom-out LOD taper and camera-motion LOD dip inside `BatchDataSystem.GetLevelOfDetail`.
- **Bilingual UI**: In-game draggable FPS pill and 4-tab dashboard (`Overview`, `Profiler`, `Pipeline`, `Memory`) plus Options UI in both English (`en-US`) and Traditional Chinese (`zh-HANT`).

### Benchmark Results (v1.0.5 Before vs After)
Tested on Ryzen 5 5600X (6C/12T), RTX 5070 12GB, 24GB RAM, 2560x1440 at 165Hz, Direct3D 11, CS2 1.7.0f1 (HighQuality100Fps preset):
- **In-Game Benchmark (v1.0.5 Standard / Warm)**: Avg FPS **34.46 to 57.14 (+65.8%, +2.8% over v1.0.4)**, CPU Game **17.06 to 9.74 ms (-42.9%)**, CPU Render **11.55 to 6.81 ms (-41.0%)**, CPU Total **28.59 to 16.54 ms (-42.1%)**, GPU **26.42 to 16.84 ms (-36.3%)**, Frame P95 **42.91 to 23.89 ms (-44.3%)**, Frame P99 **49.97 to 28.93 ms (-42.1%)**, Simulation Ticks **1,459 to 1,474** (matches v1.0.4 throughput).
- **Live Gameplay (DLSS 4 Balanced, VSync Off)**: Avg FPS **97.62 to 112.12 - 119.72 (+14.9% to +22.6%)**, CPU Main **9.88 to 6.27 - 7.12 ms**, GPU **8.66 to 6.06 ms**, Governor visual scale **1.00x (zero downgrade)**, AVX2+FMA3 **8/8 vanilla systems active (155-195 us avg)**, and **300,804** passive vanilla UI skips.
- Note: Benchmark SimulationTicks moved from 6,869 to 1,459-1,474 via decoupled frame-budgeted pacing while GPU and CPU Render gains independently verify real rendering speedups.

### Compatibility and Source
- Zero-dependency (bundles `0Harmony.dll`). Disabling the master toggle restores original engine settings cleanly.
- GitHub: https://github.com/fiseleo/Better-FPS
