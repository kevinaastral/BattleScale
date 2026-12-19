# 40,000-unit BattleScale stress test

## December 18 phase follow-up

The Windows Player used the fixed camera at 1920×1080, an 8 s warmup and a 16 s sample. Every run below captured 320 Ticks with the window focused throughout. Candidate runs reused the baseline executable and scene assets with the rebuilt simulation assembly and its Burst library. Timing runs used phase timers with ORCA row sampling disabled.

| Change tested | Avg FPS | Frame P95 (ms) | Tick P95 (ms) | Target preparation P95 (ms) | Conflict closure P95 (ms) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Phase-split baseline | 69.3 | 29.87 | 21.48 | 5.22 | 4.87 |
| Cached ORCA neighbor cutoff | 68.8 | 29.93 | 22.00 | 5.18 | 4.89 |
| Target cell pruning | 73.6 | 27.69 | 19.53 | 2.04 | 4.95 |
| Target pruning plus swept endpoint shortcuts | 72.8 | 28.32 | 19.92 | 2.10 | 5.05 |

Separate ORCA samples timed roughly 1,250 rows per Tick. The baseline sums across sampled rows had P95 values of 2.10 ms for neighbor search, 0.41 ms for constraint construction, and 0.95 ms for the solver. The cached cutoff raised the neighbor sample P95 to 2.16 ms. The swept endpoint shortcuts also increased the measured phase cost. The selected version uses target cell pruning.

Target search applies [RVO2's distance bound](https://github.com/snape/RVO2/blob/main/src/KdTree.cc) to the enemy grid. Cells beyond the closest candidate can be skipped while the exact sight radius and slot-based tie break still govern selection. The existing search retry cadence staggers misses by unit slot, comparable to [OpenRA's scan interval](https://github.com/OpenRA/OpenRA/blob/bleed/OpenRA.Mods.Common/Traits/AutoTarget.cs). Combined query candidates at P95 fell from 8.73 million to 4.53 million per Tick.

At Tick 600, both the phase-split baseline and the selected version recorded 10,072 reinforcements through the gate and 6,966 joined to the front. Unity 6000.5.11f1 Edit Mode ran 57 simulation tests with zero failures or skips. An additional check used the demo's 40,000-unit spawns, map and reinforcement setup, inspected swept separation on all 600 Ticks, and found zero pairs closer than 0.7999 m. It reproduced both reinforcement counts.

## Earlier runs

The scene starts with two armies of 20,000. Four adjacent sectors extend the original battle along the front while retaining initial formation spacing, three unit types and reinforcement waves. The standard sample still defaults to 10,000.

Unity 6000.5.11f1 Windows Player, Direct3D 12, i5-12600KF, Radeon RX 7800 XT, 1920×1080. The focused Player runs uncapped with VSync off. Each sample starts after an 8 s warmup and lasts 16 s. The reference camera stays 180 m from the target and frames only part of the field. All units are simulated.

| Build | Avg FPS | Frame P95 (ms) | Tick P95 (ms) | Recovery P95 (ms) |
| --- | ---: | ---: | ---: | ---: |
| [Scaled baseline](before/) | 23.9 | 52.87 | 43.49 | 11.15 |
| [Shared recovery query, wall checks skipped in the open center](after/) | 37.3 | 45.13 | 36.60 | 4.93 |
| [Extended reinforcement approach](lanes/) | 37.6 | 45.14 | 36.30 | 5.01 |
| [Failed recovery probes staggered](final/) | 43.9 | 41.65 | 33.16 | 1.86 |
| [Rear archers give way](yield/) | 41.1 | 43.04 | 34.36 | 1.63 |

The build with rear archers giving way ran 320 simulation ticks and kept 39,952 to 40,000 units within the per-team bounds. Unity allocated memory P95 was 177.99 MB and managed allocation from Step was 0 bytes at P95. Whole-frame GC allocation and draw-call counters were unavailable. Final P95s for preferred movement, ORCA selection and conflict closure were 9.57, 7.44 and 4.57 ms respectively. Phase percentiles were calculated independently, so their sum does not equal Tick P95.

Recovery now tests ordered alternatives in one spatial query and defers a failed attempt for one to four ticks. Ordinary avoidance and the swept motion checks run each Tick. [OpenRA Move](https://github.com/OpenRA/OpenRA/blob/bleed/OpenRA.Mods.Common/Activities/Move/Move.cs) separates waiting from persistent obstruction and replanning. [DetourCrowd](https://github.com/recastnavigation/recastnavigation/blob/main/DetourCrowd/Source/DetourCrowd.cpp) rate limits path optimization. BattleScale applies the scheduling idea to its own local recovery probes.

The last three samples use the same reinforcement layout. The new gates line up with the spaces between starting rear formations. Approach steering stays active until the troops reach the interior merge line. Local avoidance continues to resolve moving units on the approach. The gate exit and the merge line have separate counters.

In the live wide shot at Tick 600, the route with archer yielding advanced [7,221 of 10,081 gate crossers](route-yield.txt) past the merge line. With the same route and no archer yielding, [716 of 10,207](route-final.txt) reached it. This leaves traffic between the gate and the merge line even after the change. The [wide screenshot](battle-40k.png) shows the full field and live HUD at 12 seconds. At that moment the HUD reported 39.3 FPS. The table uses the fixed-camera benchmark and should be read separately from that screenshot.

The archived Unity summaries use a legacy 10,000-unit scenario label. The `Units` field and raw counts describe the actual 40,000-unit run. The label is corrected in the current source.

The remaining movement costs suggest two bounded experiments. [Unity ECS job samples](https://github.com/Unity-Technologies/EntityComponentSystemSamples/blob/master/EntitiesSamples/Assets/ExampleCode/Jobs.cs) show contiguous columns processed in Burst jobs. BattleScale can move the ordinary preferred-motion path into a job while leaving passage updates visible in the main Tick. [RVO2](https://github.com/snape/RVO2/blob/main/src/Agent.cc) keeps a bounded nearest-neighbor set and tightens the search radius once that set fills. BattleScale already caps ORCA neighbors. A corresponding grid pruning test would check whether the search can skip cells outside the current cutoff while retaining a separate swept conflict check.

## Steering and neighbor search follow-up

The fixed-camera runs used the same 8 s warmup and 16 s sample, with 320 simulation ticks and every sampled frame focused. Frame P95 combines frames with and without a simulation Tick.

| Build | Avg FPS | Frame P95 (ms) | Tick P95 (ms) | Preferred movement P95 (ms) | ORCA selection P95 (ms) |
| --- | ---: | ---: | ---: | ---: | ---: |
| [Archer-yield baseline](yield/) | 41.1 | 43.04 | 34.36 | 9.57 | 7.44 |
| [Burst steering](steering/) | 61.2 | 34.36 | 26.79 | 0.23 | 7.90 |
| [Nearest-neighbor pruning](neighbors/) | 62.9 | 33.82 | 26.47 | 0.23 | 6.80 |
| [Grid rebuild in Burst](grid/) | 72.1 | 29.05 | 20.70 | 0.21 | 6.86 |
| [Final rebuild with the stable renderer and temporary-input compatibility](optimized/) | 72.0 | 29.22 | 21.75 | 0.23 | 6.94 |

Engaged units calculate preferred displacement in parallel. Explicit movement orders and active passage plans use the existing steering path. The Burst run produced slightly different attack counts from the managed baseline. The two runs with Burst steering recorded exactly the same attack counts across the window.

The neighbor pass uses the worst accepted distance to reject entire grid cells while preserving radius query order and ties. The independent swept-conflict pass retains its existing coverage. Candidates examined per Tick at P95 fell from 9,662,221 to 8,727,773. These totals include other query consumers.

With pruning, frames without a simulation Tick had P95 of 9.00 ms. Frames with a Tick had P95 of 35.83 ms. Rendering has its own cost, and the simulation still drives the longer frames.

The grid build computes and saves each row's cell once. Burst counts rows, builds prefix offsets and scatters them in the same stable order into both the full index and the team partitions. Grid P95 went from 5.28 to 0.34 ms. The grid build measured 319 in-window ticks due to the wall-clock sample boundary.

### Rendering experiment

The experiment wrote the upright soldier transform directly from its heading. Resolution, LOD, visibility and attack animation remained the same. The order was grid, render, render, grid. The current sample retains the original transform path because the experiment raised the full run's frame P95 in both comparisons.

| Run | Avg FPS | P95 without Tick (ms) | Frame P95 (ms) |
| --- | ---: | ---: | ---: |
| [Grid](grid/) | 72.1 | 9.54 | 29.05 |
| [Render trial](render-trial/) | 70.9 | 8.73 | 31.18 |
| [Render repeat](render-repeat/) | 70.4 | 8.77 | 30.97 |
| [Grid repeat](grid-repeat/) | 72.6 | 9.14 | 28.93 |

The render trial and repeat use the same simulation changes as the grid builds.

The final build retains the renderer from the grid run. It distinguishes the persistent simulation snapshot consumed by Burst from synchronous callers that pass temporary arrays. Final grid P95 is 0.33 ms. See the [live wide shot](battle-40k-optimized.png) for the camera that frames all four sectors. The reported performance table uses the fixed 180 m camera.

### Resolution check

The same final Player ran at 1080p, 720p and 1080p in that order, with the same 180 m camera and 40,000-unit battle. The [first 1080p run](resolution-1080-a/) lost focus and is retained as a diagnostic. Both runs in the table stayed focused.

| Resolution | Avg FPS | Frame P95 (ms) | No Tick P95 (ms) | One Tick P95 (ms) | Tick P95 (ms) |
| --- | ---: | ---: | ---: | ---: | ---: |
| [1280×720](resolution-720/) | 70.2 | 29.79 | 9.32 | 31.59 | 21.69 |
| [1920×1080](resolution-1080-b/) | 71.1 | 29.38 | 9.24 | 30.69 | 21.27 |

The reduction in pixel count did not lower long-frame time in this workload. Render-only frames still exceed the 8.33 ms budget for sustained 120 FPS at P95. GPU frame time was unavailable because Frame Timing Stats was disabled in the Player. The data supports prioritizing the simulation at this camera. It does not quantify GPU time for the cinematic close-up or other hardware.

```powershell
.\BattleScale.exe -battleUnits 40000
.\BattleScale.exe -benchRendered -benchBattleDemo -benchUnits 40000 -benchmark-camera-baseline -benchPhases -benchWidth 1920 -benchHeight 1080 -benchWarmupSeconds 8 -benchSampleSeconds 16 -benchVSync 0 -benchTargetFps -1 -benchOutput .\performance
```
