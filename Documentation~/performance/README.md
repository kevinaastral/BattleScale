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
- [`control-repeated-2026-12-06/`](control-repeated-2026-12-06/README.md) — five fixed-population movement-control runs per scale at 1k/5k/10k, using the newer Release Build GUID `941b891ba4804f2c9e3338e14073204d` and source revision `de0f3cf993ac3e23fd6fd623a906d79dc9f5e743`. Each run warms up 200 ticks and measures 1,200 ticks (60 simulated seconds); rendering is disabled. This control archive is not a combat or frame-rate result.
- [`chokepoint-scale-2026-12-06/`](chokepoint-scale-2026-12-06/README.md) — one headless Chokepoint run each at 1k/5k/10k. Only 100 units per team route through the gate; the remaining configured population consists of stationary observers. This is a single-run gate-scale slice, not the repeated M5 scenario matrix.
- [`scenario-matrix-repeated-2026-12-06/`](scenario-matrix-repeated-2026-12-06/README.md) — five headless runs each for Open Battlefield, Chokepoint, Dense Melee and Ranged Warfare at 1k/5k/10k using source revision `c8b8c40e26117060922c7a7116f914d6a0bb2e9e` and Build GUID `a0d32c15bd8c4e8d9bedb4cc11fa181f`. All runs start measuring on their first Tick; Open/Combat measure 300 ticks and Chokepoint measures 1,800 ticks. Chokepoint routes only 100 units per team, with the rest recorded as stationary observers.
- [`stress-one-off-2026-12-07/`](stress-one-off-2026-12-07/README.md) — one headless Control and one Open Battlefield run each at 20k and 50k. Control uses 100 warmup/300 measured Ticks; Open uses 0/300 to measure its finite movement order. These four runs are single stress samples, not a repeated or full-scenario stress matrix.
- [`stress-expanded-2026-12-07/`](stress-expanded-2026-12-07/README.md) — single bounded 20k/50k Chokepoint, Dense Melee and Ranged Warfare samples. Chokepoint routes only 100 units per team and measures 1,800 Ticks to observe both teams crossing; combat windows are 30 or 60 Ticks and record both sides attacking. These expand behavior coverage but are not repeated performance estimates.
- [`rendered-one-off-2026-12-07/`](rendered-one-off-2026-12-07/README.md) — one headful Open Battlefield run each at 1k/5k/10k with a 10 s warmup and 60 s sample, 1280×720 window, VSync off and target 60 FPS. It reports CPU-side Update-start intervals and simulation Tick times separately; it is not GPU timing or a repeated frame-rate matrix.
- [`rendered-repeated-2026-12-07/`](rendered-repeated-2026-12-07/README.md) — partial foreground samples: three valid 1k runs and five valid 5k runs, each with a 10 s warmup and 60 s sample. No repeated 10k sample passed the focus check, so this archive does not complete M5's rendered coverage.
- [`profile-one-off-2026-12-07/`](profile-one-off-2026-12-07/README.md) — instrumented Open Battlefield and Dense Melee samples at 1k/5k/10k, with nine opt-in Tick-phase timings, UnitStore/Grid NativeArray payload bytes and Unity-wide allocated/reserved memory. These single-run instrumented samples are not directly comparable to ordinary timings; native payload excludes allocator overhead and other simulation allocations.
- The `baseline/`, `final/` and `grid-1m/` CSVs contain 300 measured Ticks each. The repeated-control archive contains 1,200 measured Ticks per run. Adjacent summaries and environment files document each workload's percentiles and build/machine details.

The recorded sample date was 2026-12-04 (local time). The measurements were collected before the repository was converted into a UPM package; the simulation source is unchanged by that packaging work.

## Reproducing the sample

1. Create a Unity 6000.5 host project and install the Input System and Universal Render Pipeline.
2. Add BattleScale from the Git URL in the [root README](../../README.md#install-from-git), then import its Battlefield Demo sample from Package Manager.
3. Set `BATTLESCALE_PLAYER_OUTPUT` to an executable path and run the host project's Unity Editor in batch mode with `-executeMethod BattleScale.Editor.BuildWindowsPlayer.Build`.
4. Run the resulting player with `-batchmode -nographics -benchUnits 1000,5000,10000 -benchWarmup 100 -benchTicks 300 -benchOutput <output-directory>`.

The player runs the same `BattleSimulation.Step()` method as the interactive sample. The fixed-population command remains the control. The optional `-benchScenario` selects `open-battlefield`, `chokepoint`, `dense-melee`, or `ranged-warfare`; each scenario writes unique CSV, summary, and environment files. The sample README documents commands and workload guards. Each run validates its behavior before saving results: movement must advance after accepted orders, the gate case must sample SingleFile motion and team-specific crossings, and combat cases must record both sides' attacks from the expected unit kind without spending most of the measured window after the outcome.

Example 1,000-unit behavior run:

```powershell
BattleScale.exe -batchmode -nographics -benchScenario dense-melee -benchUnits 1000 -benchWarmup 0 -benchTicks 300 -benchOutput <output-directory>
```

Every headless CSV row is one measured Tick. Summaries use nearest-rank P50/P95/P99 for Tick and Grid durations, query candidates, and calling-thread managed bytes; they also report per-team population and attacks, outcome, gate traversal, and active single-file formation counts. Environment files record the Unity version and build GUID, source revision, operating system, processor and memory, graphics device state, and scenario configuration. The optional `-benchRendered` sample path writes a separate raw rendered-frame CSV and a raw simulation-Tick CSV, with independent P50/P95/P99 values; consult the sample README for its configuration and limits. The four named workloads now have five behavior-checked headless runs each at 1k/5k/10k. One-off 20k/50k headless samples cover only Control and Open Battlefield. One-off rendered samples cover Open Battlefield at 1k/5k/10k; they report CPU-side Update intervals, not GPU time, and are not repeated frame-rate results. One-off instrumented profiles cover Open Battlefield and Dense Melee at 1k/5k/10k; they include opt-in per-phase timings, UnitStore/Grid NativeArray payload bytes, and Unity-wide memory observations, and are not directly comparable to uninstrumented samples. M5 remains incomplete: broader 20k/50k workload coverage, repeatable rendered measurements, and repeatable per-phase/native-memory evidence across acceptance workloads remain outstanding. These archives do not establish a 10k/60-FPS result.

For archived runs, set `BATTLESCALE_SOURCE_REVISION` to the checked-out source revision before launching the player. Preserve each scenario's three output files together with the exact command and player build; use separate output directories when comparing builds.
