# Better FPS

A comprehensive performance diagnostics and root-cause optimization mod for **Cities: Skylines II 1.7**.

### Core Pillars (v1.0.0)
- **Live System & Frame Profiler**: Low-overhead Harmony transpiler on `Game.UpdateSystem.Update` separating **Vanilla ECS Systems** vs **Third-Party Mod Systems**, with phase breakdowns, Avg/P95/Max/Spikes, and JSON + Markdown report export.
- **PC-Hidden Engine Parameters & Render Pipeline Tuning**: Unlocks console-only `ExtraQualitySettings` (Shader Quality Tier & Shadow Cascade Split Count), exposes `RenderingSystem.shadowBias`, scales `CameraUpdateSystem.ShadowCascadeLevels`, disables `lodCrossFade`, tunes HDRP Volumetrics/CloudShadows/SSAO/SSR/DoF/MotionBlur/WaterTessellation, and offers a 1-click DLSS/Upscaler + VSync quick-fix.
- **Adaptive FPS Governor**: Closed-loop hysteresis controller reading `FrameTimingManager` CPU Game / CPU Render / GPU timings to classify bottlenecks and smoothly scale LOD, shadow distance, shadow bias, culling, light count, post-processing, water GPU simulation frequency, and `SimulationSystem.performancePreference`.
- **Memory & Stutter / VRAM Guard**: Calibrates `BatchMeshSystem.memoryBudget` & `strictMemoryBudget` to GPU VRAM, pulses `forceMeshUnloading` only during sustained overrun with cooldown, and tunes Unity incremental GC time slicing.
- **Root-Cause Engine Fixes**:
  1. Fixes vanilla CS2's hardcoded `2048f` shadow resolution inside `RenderingSystem.GetShadowCullingData`.
  2. Smart Motion Vector gating inside `RenderingSystem.GetMotionVectorsEnabled` (automatically keeps motion vectors ON whenever DLSS/FSR/XeSS/TAA/Motion Blur/Volumetric Reprojection is active).
  3. Pauses/throttles `WaterSystem.OnSimulateGPU` when paused or idle to cut per-frame GPU compute & `CommandBuffer.Submit()` stalls.
  4. Zoom-out LOD taper & camera-motion LOD dip inside `BatchDataSystem.GetLevelOfDetail`.
  5. Safe optional throttling of non-critical visual systems (`WindTextureSystem`, `CityBoundaryMeshSystem`, `NotificationIconBufferSystem`).
