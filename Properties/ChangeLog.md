- Release v1.0.5
- Preserve engine-default 3 ms incremental GC time slice in HQ 100 FPS preset and add GC actual slice, execution time, managed heap, and allocation rate diagnostics
- Eliminate per-frame Phase enum.ToString, dictionary lookups, and locks in Standard mode using pre-cached phase names and indexed lock-free recording; cache preset, shader tier, and HUD mode labels
- Fix weighted phase-staggered throttling for dynamic intervals using zero-allocation in-place LPT rebalancing across passive vanilla UI, AuxRender, Visual, and Tier 1/2 systems
- Add Dual 1% Low Spike Tracker (absolute 33.3ms+ and relative median-based thresholds) with Mono Boehm non-generational GC delta tracking and top phase/system attribution in reports and HUD
- Eliminate per-frame reflection boxing via generic CellMapAccess FieldRefAccess, strongly typed SystemBase.Dependency delegates, and SimulationSystem FieldRefAccess
- Add conservative headroom-based Adaptive Incremental GC with per-window P99 regression watchdog (fixed window flag reset)
- Add three-tier RAM manager (Performance / Balanced / LowMemory): shrink-only VT CPU Cache, async upload smoothing, safe Coherent UI unused image cache cleanup, and LowMemory-only unused mip discard (Balanced never drops mips)
- Reuse persistent Heights2D NativeArray buffer in WindSimulationSystem.UpdateWindVelocityJob with proper JobHandle dependencies and disposal (keeps per-step sampling for full water accuracy)

- Release v1.0.4
- Add smart throttling for 40 passive non-interactive vanilla Game.UI.InGame infoview and HUD data systems (25-35 Hz) while strictly excluding tools, toolbar, camera, selection, menus, and all third-party mods
- Upgrade WindSimulationSystem.UpdateWindVelocityJob with 43.6x 2D terrain+water height deduplication (4,096 samples instead of 178,605) plus a new parallel 256-bit AVX2 and FMA3 velocity kernel (10 native SIMD kernels total)
- Expand vanilla-only non-movement throttling: add OutsideConnectionDelaySystem, WeatherHazardSystem, PollutionSensitivitySystem, and NetEdgeDensitySystem to Tier 1 coprime scaler, and NetDeteriorationSystem to Tier 2
- Add Ryzen/multi-core JobsUtility.JobWorkerCount reservation tuning (default reserve 2 threads in high-FPS presets, cleanly restored on disable or dispose) to reduce SMT and L2 cache contention with Main and Render threads

- Release v1.0.3
- Fix SystemBase.Dependency reflection so all 8/8 vanilla AVX2+FMA3 hooks install cleanly
- Add 3 bit-exact AVX2 kernels: GroundWaterSystem, ZoneAmbienceSystem, and WindTextureSystem
- Separate AVX2 Sim Kernels telemetry from Frame Stats AVX2 in reports and Pipeline UI
- Add 4 pure-stats vanilla systems to Tier 1 throttling and AvailabilityInfoToGridSystem to Tier 2

- Release v1.0.2
- Add native 256-bit CPU AVX2+FMA3 engine for 5 vanilla dense-grid systems and frame-stats reduction (CPUID/XGETBV probed, zero external DLLs)
- Strictly vanilla-only: exclude third-party mod systems from throttling and AVX2 hooks
- Separate one-shot load phases in profiler reports and auto-reset stats after load
- Format closed generic ECS system names cleanly and read real Windows OS/Process RAM (always classifying Bottleneck)
- Show AVX2/FMA3 telemetry in Pipeline tab and Process RAM plus Unity Heap in Memory tab

- Release v1.0.1
- Fix grass clipping through roads (keep vanilla terrain tessellation by default and never force-enable VegetationRenderSystem)
- Preserve visual quality in HighQuality100Fps (EngineDefault shader tier, 4 shadow cascades, lodCrossFade, clamped Governor caps, LOD floor 0.55)
- Fix Smart Motion Vectors boot race, HDRP VolumeComponentWithQuality Custom (3) override, and VSync persistence
- Default EnableLiveProfiler to false for zero background overhead

- Release v1.0.0
- Initial public release for Cities: Skylines II 1.7
- Real-time Harmony profiler (Vanilla vs Mod, Avg/P95/Max/Spikes, Markdown + JSON export)
- HighQuality100Fps and Target100Fps presets, coprime sim scaler, 50Hz aux throttling, frame-budgeted SimulationSystem pacing
- ExtraQualitySettings unlock, shadow/HDRP overrides, Adaptive FPS Governor, VRAM/Stutter Guard
- Root-cause fixes (2048f shadow culling, safe Motion Vectors, WaterSystem GPU sim, LOD curve), bilingual React dashboard (en-US / zh-HANT)
