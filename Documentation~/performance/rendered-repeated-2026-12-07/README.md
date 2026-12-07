# Repeated rendered samples (partial)

These headful Windows Player runs measure Open Battlefield movement at 1280×720 with VSync off, target 60 FPS, a 10-second warmup and a 60-second sample. The benchmark reports CPU-side intervals between `BattleHost.Update` starts and simulation Tick time separately; it does not measure GPU execution time.

| Units | Run | Focused frames | Frame P50 / P95 / P99 (ms) | Tick P50 / P95 / P99 (ms) |
| ---: | ---: | ---: | ---: | ---: |
| 1,000 | 01 | 3,599 / 3,599 | 16.6675 / 16.7114 / 16.7886 | 6.0372 / 8.7105 / 10.7848 |
| 1,000 | 02 | 3,600 / 3,600 | 16.6680 / 16.7208 / 16.8562 | 6.3128 / 9.1145 / 10.6047 |
| 1,000 | 04 | 3,599 / 3,599 | 16.6683 / 16.7153 / 16.8212 | 6.3473 / 9.8123 / 11.4340 |
| 5,000 | 01 | 2,444 / 2,444 | 16.8785 / 34.8819 / 37.0997 | 30.3165 / 33.5018 / 35.9790 |
| 5,000 | 02 | 2,490 / 2,490 | 16.8545 / 35.0073 / 39.7490 | 29.3667 / 34.0917 / 38.8188 |
| 5,000 | 03 | 2,503 / 2,503 | 16.7944 / 33.6603 / 35.9261 | 29.5805 / 32.4787 / 35.2004 |
| 5,000 | 04 | 2,517 / 2,517 | 16.7786 / 33.2115 / 35.2452 | 29.4406 / 31.8881 / 34.0549 |
| 5,000 | 05 | 2,509 / 2,509 | 16.7735 / 33.2759 / 34.8670 | 29.6095 / 31.9436 / 34.1500 |

All listed samples remained focused for every frame recorded. Each run also has a separate raw frame CSV, simulation Tick CSV, summary and environment record. The runs use Unity 6000.5.11f1, Windows x64 Player Build GUID `a0d32c15bd8c4e8d9bedb4cc11fa181f`, source revision `c8b8c40e26117060922c7a7116f914d6a0bb2e9e`, and the same hardware documented in those environment files.

## Current limits

The 1k archive has three accepted runs; the 5k archive has five. There is no accepted repeated 10k rendered sample yet. The earlier [`rendered-one-off-2026-12-07`](../rendered-one-off-2026-12-07/README.md) archive contains only one 10k sample. Runs that lost focus were excluded because background frame intervals are not representative of the foreground presentation workload.

This partial archive does not complete the M5 rendered-coverage requirement and does not establish 10k/60-FPS performance. It should be read alongside the headless scenario matrix: Open Battlefield is a movement-control workload, not a combat benchmark.

## Reproduction

Use a fresh output directory for each invocation and leave the visible Player window focused for the full sample:

```powershell
BattleScale.exe -benchRendered -benchUnits 5000 -benchWarmupSeconds 10 -benchSampleSeconds 60 -benchWidth 1280 -benchHeight 720 -benchVSync 0 -benchTargetFps 60 -benchOutput <fresh-output-directory> -screen-width 1280 -screen-height 720 -screen-fullscreen 0
```

Do not add `-batchmode` or `-nographics`. Check `Focused sampled frames` in the summary; exclude a run if the focused and sampled counts differ.

## Accepted raw runs

- [`1k/run-01/`](1k/run-01/), [`1k/run-02/`](1k/run-02/), [`1k/run-04/`](1k/run-04/)
- [`5k/run-01/`](5k/run-01/), [`5k/run-02/`](5k/run-02/), [`5k/run-03/`](5k/run-03/), [`5k/run-04/`](5k/run-04/), [`5k/run-05/`](5k/run-05/)
