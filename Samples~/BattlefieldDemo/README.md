# Battlefield Demo sample

This optional sample shows one way to host BattleScale's simulation in a Unity scene. It is not required by the core package.

## Requirements

- Unity 6000.5 or later
- Unity Input System
- Unity Screen Capture module (`com.unity.modules.screencapture`)
- Universal Render Pipeline

Install the Input System, Screen Capture module, and Universal Render Pipeline packages in the host project before importing this sample. The Screen Capture module supplies the optional frame-recording command-line path used by the built Player. Use a URP project template, or assign a URP Pipeline Asset in **Project Settings → Graphics** and **Project Settings → Quality**. Set **Project Settings → Player → Active Input Handling** to **Input System Package (New)** or **Both**. Also ensure the host project has Unity Test Framework installed if you want to run the sample's scene integration tests. In Package Manager, select **BattleScale → Samples → Battlefield Demo → Import**. Unity imports it under `Assets/Samples/BattleScale/<package-version>/Battlefield Demo/`.

Open `Scenes/Battlefield.unity` from the imported sample and press Play. It starts a live 10,000-unit battle with 5,000 units per team in 20 formations. The default 45° perspective view frames both armies on a deep-blue field with an anti-aliased world grid, ten-meter major lines, low-poly trees and rock formations. The compact HUD shows measured FPS, frame time, Tick CPU, grid time, and surviving troops. F1 selects Showcase, F2 Profiler, and F3 Clean; unsupported counters remain marked with a dash. The instanced units retain kind-based LOD, and ranged attacks use curved, team-colored projectiles.

Left-click selects a squad; drag a box to select squads by their member bounds, and hold Shift to add or toggle selections. A quick right-click issues a move order; right-drag rotates the camera. Middle-drag or WASD pans, and the wheel zooms. Space pauses, Period advances one Tick while paused, `B` resets the 10,000-unit Guardian battle, `G` starts the narrow-gate movement scenario, `N` toggles neighbor inspection, `F2` opens Profiler, `F3` hides all screen overlays, `F4` opens settings, `M` toggles the minimap, and `C` plays an optional 30-second real-time camera sequence. The camera sequence does not change the simulation clock.

The tactical minimap sits at the lower right and marks walls, squad centers, selection, and the current camera footprint. The rendered sample uses instanced formations and batched edge scenery; it creates no per-unit GameObjects and uses no real-time shadows or post-processing. The HUD reports CPU-side measurements, not GPU time. The opt-in rendered benchmark can collect Unity Frame Timing Manager GPU samples when supported. Settings adjust camera pan speed, minimap visibility, and the distance threshold for low-detail meshes. Full-detail meshes remain nearby; distant units use a simpler instanced mesh.

The default battle replaces every 25 casualties per side with a 5×5 infantry formation. Each side rotates through four gates. Occupied spawn areas delay the next wave. Steering narrows the formation on approach, ORCA resolves nearby traffic, and survivors fan out into the battle. The HUD counts living troops including arrivals in transit. For a finite match, omit ConfigureReinforcements when constructing the simulation.

Infantry carry spears; archers have a tall bow silhouette. Press `B` for a battle with 5,000 units per team: 2,000 archers in the rear column, 2,000 infantry in the forward column, and a 1,000-unit Guardian center formation. The forward centers begin at ±25.75 m; rear centers are staggered from ±52 to ±54 m. The four rear archer formations keep ranged units behind the four forward infantry formations; the two center formations remain Guardians. Archers search for targets up to 80 m away and attack within 32 m, so they advance before their first shot. Archers lead the target using its velocity at launch. Team-colored arrows fly for 20 simulation ticks (1 s) toward a fixed point. On arrival, the nearest enemy within 0.6 m takes damage and flashes. An empty landing area produces a miss. The 24-tick cooldown starts at launch. Shots survive their shooter, and the battle waits for the final arrows to land. Guardians have a broad shield silhouette and remain in their own team-colored instanced batch. Each Guardian has 180 health, 6 armor, 24 damage, 1.4 m range, and a 20-Tick cooldown. Armor subtracts directly from each incoming hit, with damage clamped at zero. These are fixed unit stats, not a general status-effect system. Units are procedural low-poly meshes; the sample needs no third-party art assets.

## Recording the 10,000-unit battle

Pass these arguments to the built Player to record a sped-up battle. Every `-recordBattle` run starts the 10,000-unit Guardian battle; it does not accept a smaller recording population. `-recordSpeed` advances simulation time faster while the HUD continues to show the actual frame interval and FPS.

```text
BattleScale.exe -recordBattle -recordSpeed 4 -recordSeconds 30 -recordFrames "C:\BattleScale\recorded-frames"
```

Frames are saved as numbered PNG files at up to 30 captures per second. The Player exits shortly after the requested recording duration. Pass `-recordExternal` to disable in-game screenshot capture and leave the frame rate uncapped for external window capture.

Pass `-recordPaused` with `-recordBattle` to capture the complete 5,000-vs-5,000 formation before the first simulation Tick. The simulation metrics show dashes while paused, and live troop counts remain visible. For example, `BattleScale.exe -recordBattle -recordPaused -recordExternal -recordSeconds 30` keeps a windowed Player available for a 30-second external screenshot or video capture.

The host reads and displays simulation frames; all movement, avoidance, collision, and combat rules remain in the package's `BattleScale.Simulation` assembly. The sample benchmark uses the same `BattleSimulation.Step()` entry point.

## Headless benchmarks

Build the sample's Windows Player from the consuming project's Editor with `BattleScale.Editor.BuildWindowsPlayer.Build`, then run it with `-batchmode -nographics`. The legacy fixed-population movement control remains available with its original command and output naming:

```powershell
BattleScale.exe -batchmode -nographics -benchUnits 1000,5000,10000 -benchWarmup 200 -benchTicks 1000 -benchOutput <output-directory>
```

Choose a named workload with `-benchScenario open-battlefield`, `chokepoint`, `dense-melee`, or `ranged-warfare`. Each writes scenario-specific CSV, summary, and environment files. For example:

```powershell
BattleScale.exe -batchmode -nographics -benchScenario ranged-warfare -benchUnits 1000 -benchWarmup 0 -benchTicks 300 -benchOutput <output-directory>
```

The Open Battlefield workload checks that both movement orders are accepted and both formations advance. Chokepoint routes up to 100 units per team through the tested gate; remaining units are labeled off-lane observers. It records SingleFile and Reforming samples, routed counts, and distinct team-specific crossings in the measured window. Dense Melee and Ranged Warfare start the corresponding infantry or archer combat, record attacks by team and unit kind, living populations and outcome, and reject windows dominated by post-victory ticks. Keep combat warmup at zero when the purpose is to retain the engagement window.

The CSV stores each raw Tick duration, Grid build duration, query candidate count, calling-thread managed bytes, alive totals and per-team counts, attacks, outcome, and movement-specific counters. The summary reports nearest-rank P50/P95/P99. The environment file records Unity/build identity, source revision (set `BATTLESCALE_SOURCE_REVISION`), OS, CPU, RAM, graphics-device state, and scenario configuration. These measurements cover simulation Tick time; they do not measure rendered frame time. Capture 1k behavior successfully before increasing population or treating stress runs as representative results.

Add `-benchProfile` to opt into per-phase Tick timings. This adds timestamp reads inside each `BattleSimulation.Step()`, so profile timings are instrumented and should not be directly compared with ordinary benchmark results. The additional `.profile.csv` contains one row per measured Tick and columns for commands/path planning, passage admission, squad advance, combat prepare, unit motion/avoidance, combat resolve, passage update, formation recovery and Grid rebuild. Its `.profile.summary.txt` gives nearest-rank P50/P95/P99 for every phase.

The same profile output reports `SimulationNativePayloadBytes`, the exact element payload sum for the UnitStore, UnitSpatialGrid, and active Jobs motion `NativeArray` allocations using their capacities and `UnsafeUtility.SizeOf<T>()`; allocator overhead and managed simulation structures are excluded. `UnityTotalAllocatedBytes` and `UnityTotalReservedBytes` come from Unity's `Profiler.GetTotalAllocatedMemoryLong()` and `GetTotalReservedMemoryLong()` APIs and describe whole-Unity memory, not simulation-only memory. The benchmark's default motion backend remains serial C#; select the internal Jobs candidate with `-benchMotionBackend jobs` when comparing it. The interactive sample host uses Jobs C#.

```powershell
BattleScale.exe -batchmode -nographics -benchScenario dense-melee -benchUnits 1000 -benchWarmup 0 -benchTicks 300 -benchProfile -benchOutput <fresh-output-directory>
```

## Rendered benchmark smoke runs

`-benchRendered` runs the Open Battlefield movement workload in a visible, windowed Windows Player. Do not pass `-batchmode` or `-nographics`: the run requires an active graphics device and rejects Null Graphics. The consuming project must have URP assigned in both **Project Settings → Graphics** and **Project Settings → Quality**, and the sample must be imported. Use a fresh output directory for every run.

For a 10,000-unit battle comparison against the scene's previous camera, add `-benchBattleDemo -benchmark-camera-baseline`. It restores the serialized pre-upgrade camera rotation and distance while leaving the normal 45° showcase camera unchanged. Each run records the resolved target, yaw, pitch, and distance in its `.environment.txt` and startup log. Keep this flag paired with identical machine, resolution, simulation, warmup, and sample settings when comparing results.

`FrameMilliseconds` is wall time between successive starts of `BattleHost.Update` during the rendered sample window. It captures the interval between frame updates, including time after the previous update such as rendering, presentation, and any frame wait. `LateUpdateCpuMilliseconds` separately measures the host's full main-thread `LateUpdate` drawing work, including unit transform/matrix preparation and render-command submission. It does not measure GPU execution. `StepMilliseconds` is sampled independently inside `BattleSimulation.Step()`; frame intervals, host drawing work, and simulation Tick durations are separate measurements.

Add `-benchRenderOnly` to hold the initial unit snapshot in place and skip all calls to `Simulation.Step()` while continuing to prepare and submit the same instanced draws. Compare this with the normal simulation-plus-rendering run using the same population, resolution, and sample settings to estimate the CPU-side cost of the rendering path. The frame CSV records `FrameMilliseconds`, `LateUpdateCpuMilliseconds`, simulation Ticks in that frame, focus, and mode. Render-only runs have zero Tick rows and report simulation-only summary fields as `n/a`. This isolates CPU preparation/submission from simulation work; it is not a GPU benchmark.

`-benchVSync` accepts `0` or `1`. With VSync off, `-benchTargetFps -1` requests no frame cap; a positive value requests that cap. The default is VSync off at 60 FPS. Raw samples use invariant CSV files named `BattleScale-RenderedOpen-<units>.frames.csv` and `BattleScale-RenderedOpen-<units>.ticks.csv`. The frame columns are `SampleFrame,ElapsedSeconds,FrameMilliseconds,LateUpdateCpuMilliseconds,SimulationTicksInFrame,WindowFocused,Mode`. The Tick columns are `SampleTick,ElapsedSeconds,StepMilliseconds,GridBuildMilliseconds,QueryCandidates,AllocatedBytes,AliveTeam0,AliveTeam1`. Matching `.summary.txt` files report workload checks and nearest-rank P50/P95/P99, including LateUpdate CPU time; `.environment.txt` files report Unity/build identity, source revision, hardware, graphics device, resolution, VSync, cap, and run configuration.

```powershell
BattleScale.exe -benchRendered -benchBattleDemo -benchmark-camera-baseline -benchUnits 10000 -benchWarmupSeconds 10 -benchSampleSeconds 30 -benchWidth 1920 -benchHeight 1080 -benchVSync 0 -benchTargetFps -1 -benchOutput <fresh-output-directory>
```

Render-only CPU preparation/submission comparison:

```powershell
BattleScale.exe -benchRendered -benchRenderOnly -benchUnits 10000 -benchWarmupSeconds 10 -benchSampleSeconds 60 -benchWidth 1280 -benchHeight 720 -benchVSync 0 -benchTargetFps -1 -benchOutput <fresh-output-directory>
```

Frame sampling reserves space for up to 1,000 frames/second. Exceeding that buffer or failing the movement checks exits with an error and writes no result files. A successful run logs `BattleScale rendered benchmark saved to <output> (<frames> frames, <ticks> ticks)` after all four result files have been written; treat this message and the complete file set as the completion marker. Check `WindowFocused` and actual resolution in the output. Short samples establish that the workload and reporting path execute; they are not representative performance claims. Headless `-benchUnits` runs remain the no-render control. M5 benchmarking is still in progress; this rendered smoke path does not complete that milestone or establish stable performance claims. Do not reuse an output directory or keep files from a run with a nonzero exit.

Use a fresh output directory for each invocation. A nonzero exit means a workload guard failed; discard pre-existing or partial files in a reused output directory rather than treating them as evidence from that invocation.

To capture Unity Frame Timing Manager CPU/GPU samples, build the Player through `BattleScale.Editor.BuildWindowsPlayer.Build` with `-buildEnableFrameTimingStats`, then add `-benchGpuTiming` to the rendered benchmark command. This option requires Frame Timing Stats enabled in the Player build, a dynamic-resolution-capable platform, and D3D12 for this capture path. The build option enables the Player setting only while building and restores the Editor setting afterward. Without the runtime flag, existing benchmark output and behavior are unchanged.

GPU and related Frame Timing samples are written to a separate `.frame-timings.csv`, keyed by Unity's `FrameStartTimestamp`; completed samples can arrive later and are deduplicated. `GpuFrameMilliseconds` is blank when Unity reports zero or an invalid value, and the summary says `n/a` if no valid GPU samples were received. An explicit unsupported status is written when Player settings, platform support, or graphics API requirements are not met. Timing rows are keyed by the captured frame timestamp and retrieval elapsed time, not their row number in `.frames.csv`. `FrameMilliseconds`, `LateUpdateCpuMilliseconds`, `StepMilliseconds`, Frame Timing CPU fields, and GPU time represent distinct measurements. GPU time comes from Unity's Frame Timing Manager; it is not inferred from CPU wall time or render submission.

```powershell
BattleScale.exe -force-d3d12 -benchRendered -benchGpuTiming -benchUnits 10000 -benchWarmupSeconds 10 -benchSampleSeconds 60 -benchWidth 1280 -benchHeight 720 -benchVSync 0 -benchTargetFps 60 -benchOutput <fresh-output-directory>
```

## 40,000-unit stress run

The sample still defaults to 10,000 units. Launch the Windows Player with `-battleUnits 40000` for four adjacent battle sectors, 20,000 units per side and 16 reinforcement gates per side. Both populations use the same grid, target selection, ORCA and contact checks.

Pass `-benchRendered -benchBattleDemo -benchUnits 40000 -benchPhases` for frame and Tick data. Add `-benchmark-camera-baseline` to use the fixed 180 m reference camera. Omit it for the wide view. The camera only changes rendering coverage. All 40,000 units enter the simulation in both views.
