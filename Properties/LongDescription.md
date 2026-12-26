# Better FPS

A performance diagnostics and root-cause optimization mod for **Cities: Skylines II 1.7**.

### Key Features (v1.0.4)
- **Native 256-bit CPU AVX2 and FMA3 Sim Engine (Vanilla Only, 10 Kernels)**: Safely probes CPUID and XGETBV, then accelerates 8 vanilla dense-grid systems (including both Pressure and 43.6x deduplicated Velocity passes of WindSimulation, plus Noise/Ground/Air Pollution, TrafficAmbience, GroundWater, ZoneAmbience, and WindTexture) asynchronously on Unity Job worker threads plus AVX2 frame-stats reduction. Never modifies third-party mods.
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

### Benchmark Results (v1.0.4 Before vs After)
Tested on Ryzen 5 5600X (6C/12T), RTX 5070 12GB, 24GB RAM, 2560x1440 at 165Hz, Direct3D 11, CS2 1.7.0f1 (HighQuality100Fps preset):
- **In-Game Benchmark**: Avg FPS **34.46 to 55.59 (+61.3%)**, 1% Low **16.56 to 28.80 (+73.9%)**, 0.1% Low **11.67 to 20.75 (+77.8%)**, Phase 3 heavy downtown shot **28.02 to 53.07 (+89.4%)**.
- **Frame Times and Stutters**: CPU Game **-38.5%** (17.06 to 10.49 ms), CPU Render **-35.8%** (11.55 to 7.41 ms), GPU **-34.8%** (26.42 to 17.23 ms), Frame P95 **-41.9%** (42.91 to 24.93 ms), under-30-FPS stutters **805 to 19 frames (-97.6%)**, 60+ FPS frames **0.1% to 33.3%**.
- **Live Gameplay (DLSS 4 Balanced, VSync Off)**: Avg FPS **97.62 to 110.89 (+13.6%)**, CPU Main **9.88 to 7.91 ms (-19.9%)**, GPU **8.66 to 5.81 ms (-32.9%)**, 50ms+ spikes **51 to 10 (-80.4%)**, Governor visual scale **1.00x (zero downgrade)**, AVX2+FMA3 **8/8 vanilla systems active**, and **143,440** passive vanilla UI skips.
- Note: Benchmark SimulationTicks moved from 6,869 to 1,473 via decoupled frame-budgeted pacing while GPU and CPU Render gains independently verify real rendering speedups.

### Compatibility and Source
- Zero-dependency (bundles `0Harmony.dll`). Disabling the master toggle restores original engine settings cleanly.
- GitHub: https://github.com/fiseleo/Better-FPS
