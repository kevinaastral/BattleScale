# One-off headless stress runs

This archive contains one bounded headless run for each of four Control/Open Battlefield configurations at 20k and 50k units. These are single-run stress samples, not a repeated matrix or a broad throughput claim.

## Build and environment

| Item | Value |
| --- | --- |
| Unity | 6000.5.11f1 |
| Player | Windows x64 Release, `-batchmode -nographics` |
| Build GUID | `a0d32c15bd8c4e8d9bedb4cc11fa181f` |
| Source revision | `c8b8c40e26117060922c7a7116f914d6a0bb2e9e` |
| OS | Windows 11 (10.0.26300) |
| CPU | 12th Gen Intel(R) Core(TM) i5-12600KF, 16 logical processors |
| RAM | 32,581 MB |
| Graphics | Null; rendering disabled; FPS/frame time not measured |
| Tick interval | 0.05 s (20 Hz) |

All runs completed with exit code 0. Each used a unique output directory and wrote the original CSV, summary, and environment file. Player logs and exact invocation records are retained outside this archive because they contain machine-local paths.

## Results

Each run used 300 measured Ticks. Control used 100 warmup ticks; Open Battlefield used 0 warmup ticks so the finite movement order was sampled from its first Tick. Tick time percentiles are milliseconds per simulation Tick; these are one-run observations.

| Workload | Units | Warmup / measured | Tick P50 / P95 / P99 (ms) | Behavior check |
| --- | ---: | ---: | ---: | --- |
| Control | 20,000 | 100 / 300 | 5.1736 / 109.3772 / 110.7818 | 20,000 active; 10,000 per team; 2 opening orders accepted |
| Control | 50,000 | 100 / 300 | 13.1514 / 270.3536 / 275.2312 | 50,000 active; 25,000 per team; 2 opening orders accepted |
| Open Battlefield | 20,000 | 0 / 300 | 108.4588 / 112.5020 / 115.1867 | Both orders accepted; 134 m measured travel per squad |
| Open Battlefield | 50,000 | 0 / 300 | 271.3739 / 278.2828 / 281.2295 | Both orders accepted; approximately 180 m measured travel per squad |

All configurations retained the full configured population and reported 0 managed bytes per Tick at P50/P95/P99. The Open Battlefield movement guard passed at both sizes. Combat was disabled. These runs did not collect rendered frame time, FPS, native memory, or per-system timing.

## Raw files

- [`control/20k/`](control/20k/) and [`control/50k/`](control/50k/) contain the fixed-population movement control files.
- [`open-battlefield/20k/`](open-battlefield/20k/) and [`open-battlefield/50k/`](open-battlefield/50k/) contain the finite-order movement workload files.

Each directory has the source CSV, summary, and environment file without edits. The command settings were:

```powershell
$env:BATTLESCALE_SOURCE_REVISION = 'c8b8c40e26117060922c7a7116f914d6a0bb2e9e'
BattleScale.exe -batchmode -nographics -benchScenario control -benchUnits 50000 -benchWarmup 100 -benchTicks 300 -benchOutput <fresh-output-directory>
BattleScale.exe -batchmode -nographics -benchScenario open-battlefield -benchUnits 50000 -benchWarmup 0 -benchTicks 300 -benchOutput <fresh-output-directory>
```

The 20k runs use the same commands with `-benchUnits 20000`.

## M5 status

These four one-off samples extend the headless Control and Open Battlefield evidence to 20k/50k. They do not replace repeated workload runs or establish behavior at those sizes for Chokepoint or combat. M5 remains incomplete pending rendered-frame timing/FPS, native-memory measurements, and per-system timings, along with the remaining stress coverage.
