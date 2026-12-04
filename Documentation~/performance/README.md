# BattleScale performance report

## Release sample

The release measurements were collected from the Windows x64 non-development Player built with Unity 6000.5.11f1 (`CompressWithLz4HC`, Mono scripting backend). The benchmark uses the same `BattleSimulation.Step()` entry point as the game. Graphics were disabled (`Graphics: Null`). There is no render resolution for this run.

| Environment | Value |
| --- | --- |
| OS | Windows 11 (10.0.26300) |
| CPU | Intel Core i5-12600KF, 16 logical processors |
| Memory | 32,581 MB |
| Unity | 6000.5.11f1 |
| Release Build GUID | `5057dfc1c3aa42b2bff9f2a62e3dc68d` |
| Source revision | `b3ab05924efc4d561703fbb0fb6f55add28a77fb` |
| Warmup / measured ticks | 100 / 300 |
| Simulated step | 50 ms (20 Hz) |
| Rendering / combat | Disabled / disabled |

The deterministic workload creates two opposing formations, keeps the population fixed, and alternates a 10 m lateral movement order every 100 ticks. It records per-tick duration, Grid build time, neighborhood candidates, and managed bytes. Percentiles use the nearest-rank sample. The workload does not include active target scans, damage, or rendering, so it should not be read as a full-battle or frame-rate benchmark.

## Before and after

The baseline was the original full ORCA-radius candidate scan. The release build uses a 2 m Grid and first checks a 2.6 m local radius; when it finds at least 16 neighbors, that set is the exact nearest 16, otherwise it falls back to the full ORCA radius. This reduced candidate work while preserving the selected neighbor set.

| Units | Baseline Tick P50 / P95 (ms) | Release Tick P50 / P95 (ms) | Release Grid P95 (ms) | Candidate P95, baseline → release | Tick P95 change |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 1,000 | 0.2456 / 9.8134 | 0.2490 / 5.7769 | 0.1319 | 243,579 → 107,990 | −41.1% |
| 5,000 | 1.2587 / 53.3704 | 1.1815 / 27.5139 | 0.6941 | 1,508,664 → 513,364 | −48.4% |
| 10,000 | 2.4995 / 108.8089 | 2.5104 / 55.1666 | 1.4134 | 3,242,356 → 997,625 | −49.3% |

Managed allocations were **0 bytes per Tick at both P50 and P95** for all three release runs. The 10,000-unit Tick P95 is 5.17 ms above the nominal 50 ms step budget, so this build does not meet a strict 20 Hz P95 target at 10,000 units on the recorded machine. The 5,000-unit P95 was 27.51 ms. These are no-render movement results, not a claim about combat-plus-rendering throughput.

## Grid cell-size check

The 1 m comparison lowered candidate counts, but its Tick and Grid timings were mixed across unit counts. These are single runs and are too close to establish an optimal cell width. The project retains the 2 m cell width as the current default; repeat measurements belong in the next benchmark expansion.

| Units | Grid | Tick P95 (ms) | Grid build P95 (ms) | Candidate P95 |
| ---: | ---: | ---: | ---: | ---: |
| 1,000 | 1 m | 5.8118 | 0.1611 | 85,104 |
| 1,000 | 2 m | 5.7769 | 0.1319 | 107,990 |
| 5,000 | 1 m | 26.7218 | 0.6651 | 393,588 |
| 5,000 | 2 m | 27.5139 | 0.6941 | 513,364 |
| 10,000 | 1 m | 52.5567 | 1.4339 | 749,608 |
| 10,000 | 2 m | 55.1666 | 1.4134 | 997,625 |

## Correctness gate

The archived pre-package host-project Edit Mode run reports **43 tests: 43 passed, 0 failed, 0 skipped**, using Unity 6000.5.11f1. It includes the scene integration test alongside the simulation tests. The XML test result is archived at [`editmode-results.xml`](editmode-results.xml). The package-facing core and sample test assemblies are now split into `BattleScale.Tests` and `BattleScale.Demo.Tests`; rerun them after importing the package and sample in a clean host project for current package-install verification.

## Raw data

- [`baseline/`](baseline/) — full-radius ORCA scan from source revision `f1f5c05bcd97367e4cfc1def23b7167f9b88f4ee`, CSV and environment per scale.
- [`final/`](final/) — release sample for Build GUID `5057dfc1c3aa42b2bff9f2a62e3dc68d`.
- [`grid-1m/`](grid-1m/) — cell-size experiment.
- Each `.csv` contains all 300 measured ticks; the adjacent summary and environment files contain the percentile and machine/build details.

The recorded sample date was 2026-12-04 (local time). The measurements were collected before the repository was converted into a UPM package; the simulation source is unchanged by that packaging work.

## Reproducing the sample

1. Create a Unity 6000.5 host project and install the Input System and Universal Render Pipeline.
2. Add BattleScale from the Git URL in the [root README](../../README.md#install-from-git), then import its Battlefield Demo sample from Package Manager.
3. Set `BATTLESCALE_PLAYER_OUTPUT` to an executable path and run the host project's Unity Editor in batch mode with `-executeMethod BattleScale.Editor.BuildWindowsPlayer.Build`.
4. Run the resulting player with `-batchmode -nographics -benchUnits 1000,5000,10000 -benchWarmup 100 -benchTicks 300 -benchOutput <output-directory>`.

The player runs the same `BattleSimulation.Step()` method as the interactive sample. The benchmark disables rendering and combat; it is a simulation timing run, not a rendered FPS measurement. Keep the generated CSV and environment files beside the build and record the build GUID and source revision when repeating the measurement.
