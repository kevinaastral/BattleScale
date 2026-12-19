# Visual upgrade performance comparison

This archive compares the 10,000-unit rendered BattleDemo before and after the sample presentation update. It contains three complete Windows Player runs per revision and all frame, Tick, summary, and environment files. The primary before/after runs use the same machine, workload, resolution, frame cap, simulation settings, and camera pose. Frame and simulation Tick P95 changes stay within 5%; Unity total allocated memory grows by about 5.5%, reported separately below.

## Test environment and workload

| Setting | Value |
| --- | --- |
| Unity | 6000.5.11f1 |
| OS | Windows 11 (10.0.26300) |
| CPU | Intel Core i5-12600KF, 16 logical processors |
| GPU / graphics API | AMD Radeon RX 7800 XT / Direct3D 12 |
| System memory | 32,581 MB |
| Player | Headful Windows Player; simulation plus rendering |
| Workload | Default BattleDemo, 10,000 units (5,000 per team), combat active |
| Resolution | 1920×1080 requested and actual |
| VSync / frame cap | VSync 0 / target FPS -1 (uncapped) |
| Warmup / sample | 10 s / 30 s; 600 simulation Ticks per run |

The three `before` runs use build GUID `07d81d9795d4446ebaf582ff1d1c006f`; the three camera-matched `after` runs use build GUID `b4909227563f40048b05787f17ce6e2e`. The builds are separate because the presentation source changed. All six environment files record the same Unity version, hardware, player mode, resolution, population, warmup/sample duration, VSync, and frame cap. Every sample frame in the six retained runs was focused.

### Camera pose

The old scene stored camera rotation quaternion `(0.2412, 0.0759, -0.0191, 0.9693)`. The before `StartBattleDemo` path reset the target to `(0,0,0)` and distance to `180 m`, while retaining that scene rotation. The matched after runs used `-benchmark-camera-baseline`, which reconstructs the same Unity Euler yaw/pitch from that quaternion and records its actual pose in each environment file: target `(0,0,0)`, yaw `8.95°`, pitch `27.95°`, distance `180 m`. The previous scene pose is therefore derived from the serialized source and explicitly reproduced in the after build.

## Run-by-run results

Average FPS is sampled rendered frames divided by the 30-second real-time capture window. Frame, Tick, and LateUpdate values are nearest-rank P95 milliseconds. `LateUpdate CPU` is host-side unit transform preparation and render-command submission, not GPU execution.

| Revision | Run | Frames / 30 s | Average FPS | Frame P95 (ms) | Tick P95 (ms) | LateUpdate CPU P95 (ms) |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Before | [run-01](before/run-01/) | 9,083 | 302.77 | 15.9679 | 16.1227 | 1.7012 |
| Before | [run-03-focused](before/run-03-focused/) | 8,621 | 287.37 | 15.6868 | 16.1749 | 1.9110 |
| Before | [run-04-focused](before/run-04-focused/) | 8,191 | 273.03 | 16.4593 | 16.5272 | 1.8004 |
| After | [camera-matched-run-01](after/camera-matched-run-01/) | 9,965 | 332.17 | 15.4947 | 16.6619 | 1.6076 |
| After | [camera-matched-run-02](after/camera-matched-run-02/) | 9,980 | 332.67 | 15.5275 | 16.4090 | 1.6271 |
| After | [camera-matched-run-03](after/camera-matched-run-03/) | 10,009 | 333.63 | 15.5229 | 16.7167 | 1.6178 |

The earlier 45° camera experiments remain under `after/exploratory-camera-45/`; one run was a slow outlier. They are excluded from the primary comparison because that camera differs from the before pose. The three camera-matched runs are stable and every sampled frame was focused.

| Metric | Before median (range) | After median (range) | Median change |
| --- | ---: | ---: | ---: |
| Average FPS | 287.37 (273.03–302.77) | 332.67 (332.17–333.63) | +15.76% |
| Frame P95 (ms) | 15.9679 (15.6868–16.4593) | 15.5229 (15.4947–15.5275) | −2.79% |
| Simulation Tick P95 (ms) | 16.1749 (16.1227–16.5272) | 16.6619 (16.4090–16.7167) | +3.01% |
| Spatial Grid Build P95 (ms) | 1.1494 (1.1445–1.2198) | 1.1384 (1.1252–1.1494) | −0.96% |
| LateUpdate CPU P95 (ms) | 1.8004 (1.7012–1.9110) | 1.6178 (1.6076–1.6271) | −10.14% |
| Unity total allocated memory P95 (MB, decimal) | 152.14 (152.12–152.57) | 160.53 (160.52–160.60) | +5.52% |
| Unity total reserved memory (MB, decimal) | 255.87 | 249.58 | −2.46% |
| Mono used memory P95 (MB, decimal) | 6.873 (6.869–6.939) | 6.832 (6.832–6.840) | −0.60% |

Average FPS improved 15.76%; frame P95 improved 2.79%; simulation Tick P95 increased 3.01%, within the 5% CPU timing target; spatial grid and LateUpdate CPU P95 decreased. Unity total allocated memory P95 increased 5.52% (about 8.39 MB), slightly above a strict 5% memory-growth target, while reserved memory and Mono used memory decreased. Treat this memory growth as a remaining cost to monitor. These results apply to this machine and build, not as a hardware-independent guarantee.

## Measurement meaning and unavailable counters

- `FrameMilliseconds` is wall-clock time between rendered-frame `Update` starts. Average FPS is frame count divided by real elapsed capture time; simulation speed does not scale it.
- `StepMilliseconds` is measured around `BattleSimulation.Step()`. Tick P95 is not frame time.
- `LateUpdateCpuMilliseconds` covers host-side drawing work, including transform preparation and render-command submission. It is **not GPU time**.
- `GridBuildMilliseconds` is the simulation's measured spatial-grid construction time.
- Benchmark Session Update managed allocation and managed bytes per Tick were 0 at P50/P95/P99 in all six runs. This does not prove the whole Player has zero GC allocation.
- `GC Allocated In Frame`, Native Used Memory, Draw Calls, process working set, and GPU frame timing were unavailable or unsupported in this Player capture and are recorded as `n/a`. No value is inferred from another metric.

## Raw data

Each run directory contains `.frames.csv`, `.ticks.csv`, `.summary.txt`, and `.environment.txt`:

- Before: [run-01](before/run-01/), [run-03-focused](before/run-03-focused/), [run-04-focused](before/run-04-focused/).
- After, camera-matched: [run-01](after/camera-matched-run-01/), [run-02](after/camera-matched-run-02/), [run-03](after/camera-matched-run-03/).
- Exploratory 45° camera samples (not used in the comparison above): [run-01](after/exploratory-camera-45/camera-run-01/), [run-02](after/exploratory-camera-45/camera-run-02/), [run-03](after/exploratory-camera-45/camera-run-03/).

## Visual deliverables

The associated real Player capture and screenshots live in [`Documentation~/media/visual-upgrade-2026-12-17`](../../media/visual-upgrade-2026-12-17/): the [30-second 1920×1080 original-speed MP4](../../media/visual-upgrade-2026-12-17/BattleScale-VisualUpgrade-30s-1080p.mp4), [15-second 2× GIF preview](../../media/visual-upgrade-2026-12-17/BattleScale-VisualUpgrade-15s-preview.gif), exact [zero-Tick 5,000-vs-5,000 initial formation](../../media/visual-upgrade-2026-12-17/screenshots/1920x1080/initial-formation-1920x1080.png), [640×360 engagement view](../../media/visual-upgrade-2026-12-17/screenshots/640x360/engagement-640x360.png), near/mid/far views, and Profiler Mode. The initial formation was captured from the real Player with `-recordPaused`; all 10,000 units are visible before the first simulation Tick.
