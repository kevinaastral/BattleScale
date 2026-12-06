# Chokepoint scale run

This archive contains one headless Chokepoint run each at 1k, 5k and 10k configured units. These are scale and behavior checks for the gate workload, not repeated M5 performance results.

## Workload and measurement

Each configured population is present in the simulation, but only 100 units per team are routed through the gate (200 active routed units total). The other units are stationary off-lane observers: 400 per team at 1k, 2,400 per team at 5k, and 4,900 per team at 10k. The observers do not traverse the gate or engage in combat. The scenario keeps the established 3 m gate and the same opening destinations at every size.

Each run used 0 warmup ticks and 1,800 measured simulation ticks at 0.05 seconds per Tick (90 simulated seconds). Rendering was disabled; the Player reported a Null graphics device. The Tick times below are simulation-step measurements, not elapsed wall time or rendered frame rates.

| Configured units | Active routed units | Stationary observers | Distinct crossings team 0/1 | SingleFile samples | Reforming samples | Tick P50 / P95 / P99 (ms) |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1,000 | 100 / 100 | 400 / 400 | 100 / 100 | 1,527 | 118 | 0.9303 / 1.3931 / 1.7025 |
| 5,000 | 100 / 100 | 2,400 / 2,400 | 100 / 100 | 1,373 | 192 | 1.9645 / 2.5204 / 3.0115 |
| 10,000 | 100 / 100 | 4,900 / 4,900 | 100 / 100 | 1,476 | 171 | 3.1105 / 3.6369 / 4.1721 |

All three runs exited successfully, accepted both opening movement orders, and recorded the required 100 distinct crossings for each team within the measured window. Combat is disabled, so the battle outcome remains `NotStarted`; these runs do not measure combat throughput. The single-file counters show that routed units exercised the narrow gate. They do not mean the full configured population was congested at the gate.

## Build and machine

| Item | Value |
| --- | --- |
| Unity | 6000.5.11f1 |
| Build GUID | `3cf538a69b1d4564bce0a0ca5a11a0fd` |
| OS | Windows 11 (10.0.26300) |
| CPU | 12th Gen Intel(R) Core(TM) i5-12600KF, 16 logical processors |
| RAM | 32,581 MB |
| Graphics | Null; rendering disabled |
| Warmup / measured ticks | 0 / 1,800 per run |
| Tick interval | 0.05 s |

The code was based on published main revision `ecb73b7719adb10f6f5c609f86e0a8cde18fc625`, with the Chokepoint observer-spacing change in `BattleScaleBenchmark.cs` identified by SHA256 `89BAA17711BDB95962697D6F081FF71D50B3549E37DA7F198ECB08AF02422C79`. The environment files retain the literal source-revision label passed to the Player; it is a run label, not a Git commit identifier. The build and source details above identify this specific evidence.

## Raw files

Each size directory contains the original CSV, summary, and environment file copied without edits:

- [`1k/`](1k/) — 1,000 configured units.
- [`5k/`](5k/) — 5,000 configured units.
- [`10k/`](10k/) — 10,000 configured units.

No Player logs or test artifacts are included in this archive.

## Reproduction

Build the Windows Player from a consuming project using the sample's documented build method, then use a fresh output directory for each run:

```powershell
BattleScale.exe -batchmode -nographics -benchScenario chokepoint -benchUnits 1000 -benchWarmup 0 -benchTicks 1800 -benchOutput <fresh-output-directory>
```

Repeat with `-benchUnits 5000` and `-benchUnits 10000`. Treat nonzero exit as a failed workload and discard that invocation's output. The CSV stores per-Tick data; the adjacent summary and environment files record counters, configuration, and machine/build information.
