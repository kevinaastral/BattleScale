# BattleScale performance report

## Release sample

The release measurements were collected from the Windows x64 non-development Player built with Unity 6000.5.11f1 (`CompressWithLz4HC`, Mono scripting backend). The benchmark uses the same `BattleSimulation.Step()` entry point as the game. Graphics were disabled (`Graphics: Null`). There is no render resolution for this run.

| Environment | Value |
| --- | --- |
| OS | Windows 11 (10.0.26300) |
| CPU | Intel Core i5-12600KF, 16 logical processors |
| Memory | 32,581 MB |
| Unity | 6000.5.11f1 |
| Release Build GUID | `b49ab074f3e54474bd4979fd8bb6761e` |
| Source revision | `27d901f7be4a9314be64e80455eb809003a0ef5d` |
| Warmup / measured ticks | 100 / 300 |
| Simulated step | 50 ms (20 Hz) |
| Rendering / combat | Disabled / disabled |

The deterministic workload creates two opposing formations, keeps the population fixed, and alternates a 10 m lateral movement order every 100 ticks. It records per-tick duration, Grid build time, neighborhood candidates, and managed bytes. Percentiles use the nearest-rank sample. The workload does not include active target scans, damage, or rendering, so it should not be read as a full-battle or frame-rate benchmark.

## Before and after

The baseline was the original full ORCA-radius candidate scan. The release build uses a 2 m Grid and first checks a 2.8 m local radius; when it finds at least 16 neighbors, that set is the exact nearest 16, otherwise it falls back to the full ORCA radius. This reduced candidate work while preserving the selected neighbor set.

| Units | Baseline Tick P50 / P95 (ms) | Release Tick P50 / P95 (ms) | Release Grid P95 (ms) | Candidate P95, baseline → release | Tick P95 change |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 1,000 | 0.2456 / 9.8134 | 0.2503 / 5.8471 | 0.1305 | 243,579 → 107,990 | −40.4% |
| 5,000 | 1.2587 / 53.3704 | 1.2400 / 27.3153 | 0.6223 | 1,508,664 → 513,364 | −48.8% |
| 10,000 | 2.4995 / 108.8089 | 2.4840 / 53.0349 | 1.2629 | 3,242,356 → 997,625 | −51.3% |

Managed allocations were **0 bytes per Tick at both P50 and P95** for all three release runs. The 10,000-unit Tick P95 remains 3.03 ms above the nominal 50 ms step budget, so this build does not meet a strict 20 Hz P95 target at 10,000 units on the recorded machine. The 5,000-unit P95 was 27.32 ms. These are no-render movement results, not a claim about combat-plus-rendering throughput.

## Grid cell-size check

The 1 m comparison lowered candidate counts, but increased Grid build time and barely changed Tick P95. The 2 m cell width remains the chosen balance for this workload.

| Units | Grid | Tick P95 (ms) | Grid build P95 (ms) | Candidate P95 |
| ---: | ---: | ---: | ---: | ---: |
| 1,000 | 1 m | 5.8118 | 0.1611 | 85,104 |
| 1,000 | 2 m | 5.8471 | 0.1305 | 107,990 |
| 5,000 | 1 m | 26.7218 | 0.6651 | 393,588 |
| 5,000 | 2 m | 27.3153 | 0.6223 | 513,364 |
| 10,000 | 1 m | 52.5567 | 1.4339 | 749,608 |
| 10,000 | 2 m | 53.0349 | 1.2629 | 997,625 |

## Correctness gate

Unity Edit Mode ran **43 tests: 43 passed, 0 failed, 0 skipped**, using Unity 6000.5.11f1. This suite covers dense-store lifecycle and column movement, movement orders, opposing formations at a narrow gate, collision/avoidance, reformation, combat range and cooldowns, target invalidation, simultaneous lethal attacks, and battle outcome. The XML test result is archived at [`editmode-results.xml`](editmode-results.xml).

## Raw data

- [`baseline/`](baseline/) — full-radius ORCA scan from source revision `f1f5c05bcd97367e4cfc1def23b7167f9b88f4ee`, CSV and environment per scale.
- [`final/`](final/) — release sample for Build GUID `b49ab074f3e54474bd4979fd8bb6761e`.
- [`grid-1m/`](grid-1m/) — cell-size experiment.
- Each `.csv` contains all 300 measured ticks; the adjacent summary and environment files contain the percentile and machine/build details.

To reproduce the release run after building the player, use the command in the [root README](../../README.md#performance-reproduction). The recorded sample date was 2026-12-04 (local time).
