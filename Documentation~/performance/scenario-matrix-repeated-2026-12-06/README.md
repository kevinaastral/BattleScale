# Repeated headless scenario matrix

This archive contains five sequential runs for each of the four named workloads at 1k, 5k and 10k configured units: 60 runs total. Every run exited successfully and passed its workload checks. Each run directory contains the original raw Tick CSV, summary and environment file.

## Configuration and provenance

| Item | Value |
| --- | --- |
| Unity | 6000.5.11f1 |
| Player | Windows x64 Release, headless (`-batchmode -nographics`) |
| Build GUID | `a0d32c15bd8c4e8d9bedb4cc11fa181f` |
| Source revision | `c8b8c40e26117060922c7a7116f914d6a0bb2e9e` |
| OS | Windows 11 (10.0.26300) |
| CPU | 12th Gen Intel(R) Core(TM) i5-12600KF, 16 logical processors |
| RAM | 32,581 MB |
| Graphics | Null; rendering disabled; FPS/frame time not measured |
| Warmup | 0 ticks for all named workloads |
| Measured window | Open, Dense Melee and Ranged Warfare: 300 Ticks; Chokepoint: 1,800 Ticks |
| Tick interval | 0.05 s (20 Hz); windows are simulated time, not wall-clock duration |

The package `Runtime/` files and `package.json` were checked against the published source revision before building. `BATTLESCALE_SOURCE_REVISION` was set to that commit for every run. Tick percentiles use nearest-rank samples from each individual run. The ranges below show the minimum and maximum of the five run-level P50, P95 or P99 values; they are descriptive repeat ranges for this workload and machine, not a general performance guarantee.

## Tick timing ranges

All times are milliseconds per simulation Tick.

| Scenario | Configured units | Runs | P50 range | P95 range | P99 range |
| --- | ---: | ---: | ---: | ---: | ---: |
| Open Battlefield | 1,000 | 5 | 0.2409–0.2542 | 5.8776–6.1759 | 6.0087–6.4014 |
| Open Battlefield | 5,000 | 5 | 1.3031–1.4910 | 26.6669–27.8657 | 27.1276–28.8259 |
| Open Battlefield | 10,000 | 5 | 50.4644–52.6694 | 53.0140–57.0129 | 54.5433–62.6746 |
| Chokepoint | 1,000 | 5 | 0.9033–0.9268 | 1.3496–1.4291 | 1.6569–1.7896 |
| Chokepoint | 5,000 | 5 | 1.9293–1.9837 | 2.4001–2.5504 | 2.8049–2.9555 |
| Chokepoint | 10,000 | 5 | 3.1893–3.2759 | 3.7148–4.0097 | 4.2814–5.0558 |
| Dense Melee | 1,000 | 5 | 14.2697–14.7711 | 18.2964–19.3844 | 21.2856–23.2649 |
| Dense Melee | 5,000 | 5 | 92.1453–94.8787 | 110.9447–114.2136 | 145.9767–156.9870 |
| Dense Melee | 10,000 | 5 | 246.0964–248.4552 | 272.2427–275.8487 | 335.8089–340.9331 |
| Ranged Warfare | 1,000 | 5 | 13.2532–13.4549 | 18.5576–19.1885 | 22.2465–23.8592 |
| Ranged Warfare | 5,000 | 5 | 96.8576–97.7367 | 122.6226–123.9933 | 168.0351–178.1854 |
| Ranged Warfare | 10,000 | 5 | 247.1658–253.9283 | 290.0989–295.9943 | 356.9628–371.0502 |

## Workload checks

| Workload | Configuration and observed checks |
| --- | --- |
| Open Battlefield | Two opposing formations; both opening orders were accepted and both squads moved during the measured window in every run. Total measured travel was 57 m per squad at 1k, 84 m at 5k and 105 m at 10k. Combat was disabled. |
| Chokepoint | Exactly 100 routed units per team (200 total) use the tested 3 m gate. The remaining configured population is stationary off-lane observers: 400 per team at 1k, 2,400 at 5k and 4,900 at 10k. All 15 runs recorded 100/100 distinct team crossings during the measured window and positive SingleFile samples. This is a gate-scale test, not full-population congestion. Combat was disabled. |
| Dense Melee | All configured units start as infantry combatants. Every run recorded attacks from both infantry teams, positive living population on both teams, and no `NotStarted` samples. Per-run attacks were 717/738 at 1k, 1,405/1,403 at 5k and 1,893/1,906 at 10k. |
| Ranged Warfare | All configured units start as archer combatants. Every run recorded attacks from both archer teams, positive living population on both teams, and no `NotStarted` samples. Per-run attacks were 800/785 at 1k, 1,595/1,616 at 5k and 2,277/2,284 at 10k. |

The benchmark's own guards also require movement, narrow-gate SingleFile/crossing activity, and combat activity throughout a meaningful portion of each measured window. No run in the final 60-run matrix failed a guard or timed out.

## Archive layout and reproduction

Directories are organized as `<scenario>/<scale>/run-01` through `run-05`. Every directory contains the matching `BattleScale-*.csv`, `.summary.txt` and `.environment.txt` files. Player logs and exact per-invocation command records remain in the separate local evidence directory; they are not included here because they contain machine-local paths.

Example command (repeat with fresh output paths and unit counts 1,000, 5,000 and 10,000):

```powershell
$env:BATTLESCALE_SOURCE_REVISION = 'c8b8c40e26117060922c7a7116f914d6a0bb2e9e'
BattleScale.exe -batchmode -nographics -benchScenario dense-melee -benchUnits 1000 -benchWarmup 0 -benchTicks 300 -benchOutput <fresh-output-directory>
```

Use `-benchScenario open-battlefield` with 300 measured Ticks, `-benchScenario chokepoint` with 1,800 measured Ticks, or `-benchScenario ranged-warfare` with 300 measured Ticks. Keep each run's output directory unique; discard an invocation with a nonzero exit from the accepted matrix.

Two preliminary window-configuration probes are kept outside this archive and are excluded from the 60 final runs: Open Battlefield 1k with a 100-Tick warmup left no travel in its measured window, and Chokepoint 1k with a 100-Tick warmup recorded 96/100 crossings in-window. The final matrix therefore samples each named workload from its first Tick (0 warmup), so these probes are not failures of the final configuration.

## M5 status

This repeated named-scenario matrix is one completed evidence slice; M5 remains incomplete. Bounded 20k/50k stress evidence, rendered-frame timing, native-memory measurements and per-system timings remain outstanding. These headless results do not report FPS or rendered frame time.
