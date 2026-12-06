# Repeated fixed-population movement control — 2026-12-06

## Scope and reproduction

This archive contains five completed runs each at 1,000, 5,000 and 10,000 units for the fixed-population `Control` workload. Each run warmed up for 200 simulation ticks (10 simulated seconds), then measured 1,200 ticks (60 simulated seconds) at the configured 0.05-second Tick interval. These durations are simulated time, not a 10-second or 60-second wall-clock wait; actual elapsed time depends on the Player and workload.

The control creates two opposing infantry squads, accepts two opening movement orders and alternates lateral destinations every 100 Ticks. Population remains fixed. These runs measure `BattleSimulation.Step`, Grid build time, query candidates and calling-thread managed allocations. Summaries use nearest-rank percentiles.

Reproduce one run with a fresh output directory, then repeat with another directory for each scale:

```powershell
$env:BATTLESCALE_SOURCE_REVISION = 'de0f3cf993ac3e23fd6fd623a906d79dc9f5e743'
BattleScale.exe -batchmode -nographics -benchUnits 1000 -benchWarmup 200 -benchTicks 1200 -benchOutput <fresh-output-directory>
```

For the other populations, change `-benchUnits` to `5000` or `10000`. Every archived run directory contains the original CSV, summary and environment files. The CSV contains one row per measured Tick (1,200 rows plus the header). The 15 source player logs all recorded the successful result-saved marker and no error matches; logs are excluded because they include machine-local output paths.

## Player and machine

| Property | Value |
| --- | --- |
| Unity | 6000.5.11f1 |
| Windows Release Player Build GUID | `941b891ba4804f2c9e3338e14073204d` |
| Source revision | `de0f3cf993ac3e23fd6fd623a906d79dc9f5e743` |
| OS | Windows 11 (10.0.26300) |
| CPU | Intel Core i5-12600KF, 16 logical processors |
| RAM | 32,581 MB |
| Graphics | Null; rendering disabled |
| VSync / frame rate | Not applicable; no rendered frames were measured |
| Workload | Fixed-population movement control; 200 warmup / 1,200 measured Ticks |

## Per-run Tick percentiles

| Units | Run | Tick P95 (ms) | Tick P99 (ms) | Raw CSV | Summary | Environment |
| ---: | :---: | ---: | ---: | --- | --- | --- |
| 1,000 | 01 | 5.4591 | 5.7369 | [CSV](1000-run-01/BattleScale-1000.csv) | [Summary](1000-run-01/BattleScale-1000.summary.txt) | [Environment](1000-run-01/BattleScale-1000.environment.txt) |
| 1,000 | 02 | 5.4310 | 5.6679 | [CSV](1000-run-02/BattleScale-1000.csv) | [Summary](1000-run-02/BattleScale-1000.summary.txt) | [Environment](1000-run-02/BattleScale-1000.environment.txt) |
| 1,000 | 03 | 5.5213 | 5.8297 | [CSV](1000-run-03/BattleScale-1000.csv) | [Summary](1000-run-03/BattleScale-1000.summary.txt) | [Environment](1000-run-03/BattleScale-1000.environment.txt) |
| 1,000 | 04 | 5.4072 | 5.7053 | [CSV](1000-run-04/BattleScale-1000.csv) | [Summary](1000-run-04/BattleScale-1000.summary.txt) | [Environment](1000-run-04/BattleScale-1000.environment.txt) |
| 1,000 | 05 | 5.5491 | 5.8705 | [CSV](1000-run-05/BattleScale-1000.csv) | [Summary](1000-run-05/BattleScale-1000.summary.txt) | [Environment](1000-run-05/BattleScale-1000.environment.txt) |
| 5,000 | 01 | 25.2043 | 26.5412 | [CSV](5000-run-01/BattleScale-5000.csv) | [Summary](5000-run-01/BattleScale-5000.summary.txt) | [Environment](5000-run-01/BattleScale-5000.environment.txt) |
| 5,000 | 02 | 25.0391 | 25.7306 | [CSV](5000-run-02/BattleScale-5000.csv) | [Summary](5000-run-02/BattleScale-5000.summary.txt) | [Environment](5000-run-02/BattleScale-5000.environment.txt) |
| 5,000 | 03 | 25.1399 | 26.2785 | [CSV](5000-run-03/BattleScale-5000.csv) | [Summary](5000-run-03/BattleScale-5000.summary.txt) | [Environment](5000-run-03/BattleScale-5000.environment.txt) |
| 5,000 | 04 | 25.4159 | 26.5110 | [CSV](5000-run-04/BattleScale-5000.csv) | [Summary](5000-run-04/BattleScale-5000.summary.txt) | [Environment](5000-run-04/BattleScale-5000.environment.txt) |
| 5,000 | 05 | 25.4053 | 26.1473 | [CSV](5000-run-05/BattleScale-5000.csv) | [Summary](5000-run-05/BattleScale-5000.summary.txt) | [Environment](5000-run-05/BattleScale-5000.environment.txt) |
| 10,000 | 01 | 49.7655 | 51.3228 | [CSV](10000-run-01/BattleScale-10000.csv) | [Summary](10000-run-01/BattleScale-10000.summary.txt) | [Environment](10000-run-01/BattleScale-10000.environment.txt) |
| 10,000 | 02 | 49.8572 | 50.8063 | [CSV](10000-run-02/BattleScale-10000.csv) | [Summary](10000-run-02/BattleScale-10000.summary.txt) | [Environment](10000-run-02/BattleScale-10000.environment.txt) |
| 10,000 | 03 | 49.2705 | 50.5471 | [CSV](10000-run-03/BattleScale-10000.csv) | [Summary](10000-run-03/BattleScale-10000.summary.txt) | [Environment](10000-run-03/BattleScale-10000.environment.txt) |
| 10,000 | 04 | 49.2032 | 50.2842 | [CSV](10000-run-04/BattleScale-10000.csv) | [Summary](10000-run-04/BattleScale-10000.summary.txt) | [Environment](10000-run-04/BattleScale-10000.environment.txt) |
| 10,000 | 05 | 49.1403 | 50.4555 | [CSV](10000-run-05/BattleScale-10000.csv) | [Summary](10000-run-05/BattleScale-10000.summary.txt) | [Environment](10000-run-05/BattleScale-10000.environment.txt) |

Across the five runs, Tick P95/P99 ranges are 5.4072–5.5491 / 5.6679–5.8705 ms at 1,000 units, 25.0391–25.4159 / 25.7306–26.5412 ms at 5,000, and 49.1403–49.8572 / 50.2842–51.3228 ms at 10,000. At 10,000, P95 is close to the nominal 50 ms Tick budget and P99 exceeds it in all five runs.

## Limits

This is movement-control evidence only. The runs record no attacks, use no active combat and render no frames. They provide no FPS or VSync result and must not be described as combat throughput, a rendered-frame benchmark, or proof of 60 FPS. The 10,000-unit control results are near the 20 Hz Tick budget; the P99 values exceed 50 ms. M5 remains incomplete: the repeated control matrix does not replace the behavior-checked Open Battlefield, Chokepoint, Dense Melee and Ranged Warfare matrix, rendered runs, or bounded 20k/50k stress measurements.
