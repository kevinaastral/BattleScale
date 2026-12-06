# One-off rendered runs

This archive contains one visible Windows Player run each at 1k, 5k and 10k units. Each run used a 10-second warmup followed by a 60-second sample, a windowed 1280×720 resolution, VSync off and a requested 60 FPS target. The runs are individual observations, not a repeated rendered-performance matrix.

## Build and machine

| Item | Value |
| --- | --- |
| Unity | 6000.5.11f1 |
| Player | Windows x64, visible windowed Player |
| Build GUID | `a0d32c15bd8c4e8d9bedb4cc11fa181f` |
| Source revision | `c8b8c40e26117060922c7a7116f914d6a0bb2e9e` |
| OS | Windows 11 (10.0.26300) |
| CPU | 12th Gen Intel(R) Core(TM) i5-12600KF, 16 logical processors |
| RAM | 32,581 MB |
| Graphics device | Direct3D12 / AMD Radeon RX 7800 XT |
| Window | 1280×720 requested and actual for all runs |
| VSync / target frame rate | 0 / 60 |
| Warmup / sample | 10 s / 60 s per run |

Rendering was active. Focused-frame proportions were 100% in all runs. Every run accepted both movement orders and passed the measured travel guard. The machine reported no Null Graphics device.

## Results

`FrameMilliseconds` is the CPU-side wall interval between successive starts of the rendered-frame `Update` method. This interval can include time after the previous Update, such as rendering, presentation and frame waits; it is not a GPU execution-time measurement. `StepMilliseconds` is sampled separately inside `BattleSimulation.Step`. Both columns use nearest-rank P50/P95/P99 over the 60-second sample.

| Units | Sampled frames | Measured FPS (frames / 60 s) | Focused frames | Accepted orders | Travel per team | Frame interval P50 / P95 / P99 (ms) | Tick P50 / P95 / P99 (ms) | Tick samples |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1,000 | 3,599 | 59.98 | 3,599 / 3,599 | 2 / 2 | 684 m | 16.6678 / 16.7381 / 16.9054 | 6.8151 / 9.0154 / 10.8588 | 1,200 |
| 5,000 | 2,578 | 42.97 | 2,578 / 2,578 | 2 / 2 | 720 m | 16.7277 / 32.4305 / 33.7265 | 28.5893 / 30.7508 / 32.5556 | 1,200 |
| 10,000 | 269 | 4.48 | 269 / 269 | 2 / 2 | 645.5995 m | 222.6814 / 233.3697 / 240.1352 | 54.8428 / 58.3903 / 61.1650 | 1,076 |

The 10k sample recorded about 4.48 frames per second by the stated frame-count/sample-duration calculation, with a Tick P95 of 58.39 ms. The 10k run also recorded 1,076 simulation Ticks in the 60-second sample, below the nominal 1,200 Ticks at 20 Hz. These are observations from one headful run; they do not establish repeatability or isolate GPU cost.

## Raw files

Each size directory contains the original frame CSV, simulation-Tick CSV, summary and environment file:

- [`1k/`](1k/)
- [`5k/`](5k/)
- [`10k/`](10k/)

The frame CSV records `SampleFrame`, `ElapsedSeconds`, `FrameMilliseconds`, `SimulationTicksInFrame` and `WindowFocused`. The Tick CSV stores `StepMilliseconds`, Grid time, query candidates, managed bytes and living team counts per sampled Tick.

Exact per-run commands and Player logs are retained in the separate local evidence directory and are not included here. A reproduction command is:

```powershell
$env:BATTLESCALE_SOURCE_REVISION = 'c8b8c40e26117060922c7a7116f914d6a0bb2e9e'
BattleScale.exe -benchRendered -benchUnits 10000 -benchWarmupSeconds 10 -benchSampleSeconds 60 -benchWidth 1280 -benchHeight 720 -benchVSync 0 -benchTargetFps 60 -benchOutput <fresh-output-directory> -screen-width 1280 -screen-height 720 -screen-fullscreen 0
```

Use a fresh output directory and substitute 1,000 or 5,000 units for the other runs. The command requires an active graphics device; do not pass `-batchmode` or `-nographics`.

## M5 status

These three samples add rendered observations at 1k/5k/10k but are not repeated measurements, and `FrameMilliseconds` does not provide GPU timing. M5 remains incomplete pending repeatable rendered evidence, native-memory measurements, per-system timings and broader stress coverage.
