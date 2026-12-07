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

The archived pre-package host-project Edit Mode run reports **43 tests: 43 passed, 0 failed, 0 skipped**, using Unity 6000.5.11f1. It includes the scene integration test alongside the simulation tests. The XML test result is archived at [`editmode-results.xml`](editmode-results.xml). The package-facing core and sample test assemblies are now split into `BattleScale.Tests` and `BattleScale.Demo.Tests`. The current M6 consuming-project Edit Mode suites passed **49 core tests and 1 demo integration test** with Unity 6000.5.11f1 after the Jobs backend and lifecycle changes; the focused Jobs suite passed 4/4.

## Raw data

- [`baseline/`](baseline/) — full-radius ORCA scan from source revision `f1f5c05bcd97367e4cfc1def23b7167f9b88f4ee`, CSV and environment per scale.
- [`final/`](final/) — release sample for Build GUID `5057dfc1c3aa42b2bff9f2a62e3dc68d`.
- [`grid-1m/`](grid-1m/) — cell-size experiment.
- [`control-repeated-2026-12-06/`](control-repeated-2026-12-06/README.md) — five fixed-population movement-control runs per scale at 1k/5k/10k, using the newer Release Build GUID `941b891ba4804f2c9e3338e14073204d` and source revision `de0f3cf993ac3e23fd6fd623a906d79dc9f5e743`. Each run warms up 200 ticks and measures 1,200 ticks (60 simulated seconds); rendering is disabled. This control archive is not a combat or frame-rate result.
- [`chokepoint-scale-2026-12-06/`](chokepoint-scale-2026-12-06/README.md) — one headless Chokepoint run each at 1k/5k/10k. Only 100 units per team route through the gate; the remaining configured population consists of stationary observers. This is a single-run gate-scale slice, not the repeated M5 scenario matrix.
- [`scenario-matrix-repeated-2026-12-06/`](scenario-matrix-repeated-2026-12-06/README.md) — five headless runs each for Open Battlefield, Chokepoint, Dense Melee and Ranged Warfare at 1k/5k/10k using source revision `c8b8c40e26117060922c7a7116f914d6a0bb2e9e` and Build GUID `a0d32c15bd8c4e8d9bedb4cc11fa181f`. All runs start measuring on their first Tick; Open/Combat measure 300 ticks and Chokepoint measures 1,800 ticks. Chokepoint routes only 100 units per team, with the rest recorded as stationary observers.
- [`stress-one-off-2026-12-07/`](stress-one-off-2026-12-07/README.md) — one headless Control and one Open Battlefield run each at 20k and 50k. Control uses 100 warmup/300 measured Ticks; Open uses 0/300 to measure its finite movement order. These four runs are single stress samples, not a repeated or full-scenario stress matrix.
- [`stress-expanded-2026-12-07/`](stress-expanded-2026-12-07/README.md) — single bounded 20k/50k Chokepoint, Dense Melee and Ranged Warfare samples. Chokepoint routes only 100 units per team and measures 1,800 Ticks to observe both teams crossing; combat windows are 30 or 60 Ticks and record both sides attacking. These expand behavior coverage but are not repeated performance estimates.
- [`stress-repeated-2026-12-07/`](stress-repeated-2026-12-07/README.md) — three headless Unity Jobs C# runs per scenario and scale for Control, Open Battlefield, Chokepoint, Dense Melee and Ranged Warfare at 20k/50k (30 accepted runs). The archive includes per-run and across-run Tick percentiles for the exact build and machine. These are simulation CPU Tick measurements only; there is no 20k/50k FPS claim. Chokepoint routes 100 units per team and leaves the rest as stationary observers. Dense and ranged combat exceed the 50 ms Tick budget by a wide margin.
- [`rendered-one-off-2026-12-07/`](rendered-one-off-2026-12-07/README.md) — one headful Open Battlefield run each at 1k/5k/10k with a 10 s warmup and 60 s sample, 1280×720 window, VSync off and target 60 FPS. These archived runs report CPU-side Update-start intervals and simulation Tick times separately; they predate the LateUpdate CPU timer and are not GPU timing or a repeated frame-rate matrix.
- [`rendered-repeated-2026-12-07/`](rendered-repeated-2026-12-07/README.md) — focused Open Battlefield samples: three accepted 1k runs and five accepted 5k runs from the earlier build, plus five 10k runs from final Integration Build GUID `e04e7d212a9e4a89977c11ce78118e4c` / source fingerprint `dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f`. Each run has 10 s warmup and 60 s capture. The 10k set recorded 1,200 Ticks and retained focus for every sampled frame; it reached about 50.0–50.9 FPS with target 60, so it does not establish 60-FPS performance. The archive README has run-level percentiles and exclusions.
- [`render-isolation-2026-12-07/`](render-isolation-2026-12-07/README.md) — one paired, focused 10k headful sample comparing normal simulation plus rendering with a frozen render-only snapshot. It shows the simulation's CPU contribution for this setup; it does not measure GPU execution or provide repeated 10k frame-rate evidence.
- [`profile-one-off-2026-12-07/`](profile-one-off-2026-12-07/README.md) — instrumented Open Battlefield and Dense Melee samples at 1k/5k/10k, with nine opt-in Tick-phase timings, UnitStore/Grid NativeArray payload bytes and Unity-wide allocated/reserved memory. These single-run instrumented samples are not directly comparable to ordinary timings; native payload excludes allocator overhead and other simulation allocations.
- [`profile-repeated-2026-12-07/`](profile-repeated-2026-12-07/README.md) — three instrumented Unity Jobs C# runs for each of Open Battlefield, Chokepoint, Dense Melee and Ranged Warfare at 1k/5k/10k (36 runs). Open/Dense/Ranged measure 120 Ticks and Chokepoint measures 1,800 Ticks. Each run records all Tick-phase timings, Jobs schedule/completion wait, simulation NativeArray payload and Unity-wide allocated/reserved memory. The archive is from Build GUID `e04e7d212a9e4a89977c11ce78118e4c` and source fingerprint `dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f`; timings are instrumented CPU measurements, not GPU or rendered-frame timing.
- [`m6-motion-backend-2026-12-07/`](m6-motion-backend-2026-12-07/README.md) — one instrumented serial C# versus Unity Jobs C# comparison for 10k Open Battlefield and Dense Melee. Jobs improved both measured Tick P95 values while preserving the tested combat and collision behavior. Burst was rejected after a dense-melee movement differential exceeded the accepted tolerance. These four samples are directional evidence, not repeated release estimates.
- [`m6-backend-repeated-2026-12-07/`](m6-backend-repeated-2026-12-07/README.md) — three uninstrumented serial-versus-Jobs repetitions for Open Battlefield and Dense Melee at 1k/5k/10k (36 runs). Jobs had lower median Tick P95 in all six scenario/scale comparisons. These headless timings measure simulation CPU and are separate from the instrumented phase profiles; Dense Melee remains over the 50 ms Tick budget at 5k/10k.
- [`spatial-index-comparison-2026-12-07/`](spatial-index-comparison-2026-12-07/README.md) — three exact Grid-versus-brute radius-query comparisons for each named scenario at 1k/5k/10k. The benchmark tests the current 2.0001 m avoidance broad-phase and 32 m combat sight radii on the same 128-center snapshot, validates exact row-set equality, and records Grid build cost separately. The Grid remains faster at 5k/10k for both query classes; current evidence does not justify adding a BVH.
- [`m8-combat-retry-2026-12-07/`](m8-combat-retry-2026-12-07/README.md) — three uninstrumented Jobs C# repetitions for Dense Melee and Ranged Warfare at 1k/5k/10k, matched counter-only pre-change search counts, and three instrumented 10k phase profiles per scenario. The deterministic retry cadence reduced full target searches by about 64–65% at 5k/10k and lowered median instrumented CombatPrepare P95 by 63–66%. Ten-thousand-unit uninstrumented Tick P95 remains over the 50 ms budget.
- [`m9-presentation-2026-12-07/`](m9-presentation-2026-12-07/README.md) — M9 camera, marquee selection, settings, HUD, minimap, and instanced LOD changes with a focused 10k Open Battlefield Player smoke. The valid run confirms requested resolution/focus and records frame, LateUpdate CPU submission, and Tick CPU percentiles separately; it is one smoke sample, not an LOD performance comparison or GPU benchmark.
- [`m8-combat-depth-2026-12-07/`](m8-combat-depth-2026-12-07/README.md) — Guardian front-line role, fixed health/armor/damage/cooldown stats, direct per-hit armor mitigation, instanced low-poly demo presentation, and deterministic combat tests. This is gameplay-depth work; it makes no FPS or throughput claim.
- The `baseline/`, `final/` and `grid-1m/` CSVs contain 300 measured Ticks each. The repeated-control archive contains 1,200 measured Ticks per run. Adjacent summaries and environment files document each workload's percentiles and build/machine details.

The rendered benchmark now also supports `-benchRenderOnly`, which freezes the spawned snapshot and skips `Simulation.Step()` while retaining the same drawing path. Its frame CSV adds `LateUpdateCpuMilliseconds` (host-side CPU time for `LateUpdate` drawing work, including transform preparation and render-command submission), per-frame simulation Tick count, focus, and mode; summaries report frame and LateUpdate CPU percentiles, with simulation fields marked `n/a` when no Ticks ran. This is an isolation tool, not GPU timing. One paired 10k sample is archived in [`render-isolation-2026-12-07/`](render-isolation-2026-12-07/README.md). The repeated rendered archive now has five focused 10k runs on the final Integration Jobs-enabled demo host; it reports frame and Tick costs separately and does not demonstrate a sustained 60 FPS.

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

Every headless CSV row is one measured Tick. Summaries use nearest-rank P50/P95/P99 for Tick and Grid durations, query candidates, and calling-thread managed bytes; they also report per-team population and attacks, outcome, gate traversal, and active single-file formation counts. Environment files record the Unity version and build GUID, source revision, operating system, processor and memory, graphics device state, and scenario configuration. The optional `-benchRendered` sample path writes a separate raw rendered-frame CSV and a raw simulation-Tick CSV, with independent P50/P95/P99 values; consult the sample README for its configuration and limits. The four named workloads have five behavior-checked headless runs each at 1k/5k/10k. Repeated 20k/50k headless runs now cover Control, Open Battlefield, Chokepoint, Dense Melee and Ranged Warfare; see [`stress-repeated-2026-12-07/`](stress-repeated-2026-12-07/README.md). They measure simulation Tick CPU only, do not measure FPS or GPU time, and use only 100 routed units per team in Chokepoint. Dense and ranged combat Tick P95/P99 are well above the 50 ms budget at both larger scales. Repeated rendered samples cover Open Battlefield at 1k/5k/10k and report CPU-side frame intervals, not GPU time. Five focused final-source 10k runs reached about 50.0–50.9 FPS against a 60-FPS request. The repeated profile archive contains three instrumented Jobs runs per named workload and 1k/5k/10k scale, with per-phase timing and native/Unity memory fields; these instrumented CPU profiles are not directly comparable to uninstrumented samples. These archives do not establish 10k/60-FPS or any 20k/50k FPS result.

For archived runs, set `BATTLESCALE_SOURCE_REVISION` to the checked-out source revision before launching the player. Preserve each scenario's three output files together with the exact command and player build; use separate output directories when comparing builds.
