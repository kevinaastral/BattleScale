# M6 motion backend comparison

This is a single-run, instrumented comparison of the serial C# motion solver and an opt-in Unity Jobs C# implementation of the independent ORCA `Choose` phase. Both scenarios used the same 10,000-unit setup, Unity 6000.5.11f1 Player build, machine, and 120 measured Ticks. There was no warmup. Treat these values as directional evidence: repeat each case several times before making a release or capacity claim.

## Results

| Scenario | Backend | Tick P50 / P95 / P99 (ms) | Motion P50 / P95 (ms) | Job schedule P50 / P95 (ms) | Completion wait P50 / P95 (ms) |
| --- | --- | ---: | ---: | ---: | ---: |
| Open Battlefield | Serial | 52.6343 / 55.0098 / 56.8853 | 50.3783 / 52.5775 | 0 / 0 | 0 / 0 |
| Open Battlefield | Jobs | 16.6979 / 17.4065 / 18.1749 | 14.4548 / 15.0982 | 0.0044 / 0.0098 | 4.7165 / 4.9852 |
| Dense Melee | Serial | 235.2648 / 258.1195 / 324.5295 | 82.8233 / 106.7972 | 0 / 0 | 0 / 0 |
| Dense Melee | Jobs | 182.2142 / 206.8903 / 307.1888 | 32.8120 / 57.3860 | 0.0061 / 0.0115 | 8.8807 / 10.5057 |

Open Battlefield had two opposing 5,000-unit formations moving across the map, with combat disabled. Dense Melee began with two opposing 5,000-unit formations in combat. Dense Melee total attacks matched exactly between backends (team 0/1: 716/725); active population ranges also matched. All four runs reported zero managed bytes allocated per Tick. Full CSV rows, phase summaries, and environment captures are in each scenario/backend directory.

## Native memory interpretation

The Player used for these archived runs predates the Jobs buffer accounting fix. Its Jobs `SimulationNativePayloadBytes` field counts UnitStore and Grid but omits five persistent motion arrays and a one-wall-capacity backing array. For the 10,000-unit, zero-wall benchmark runs, add exactly 220,016 bytes (10,000 × 22 bytes per motion row + 16 bytes for the one-element wall array) to each archived Jobs payload value. Thus Open Battlefield Jobs is 1,075,780 bytes and Dense Melee Jobs is 1,035,900 bytes by the corrected element-payload calculation. These are deterministic corrections, not a new measurement. New profiles include these arrays directly; serial totals are unchanged.

Jobs improved the measured Tick percentiles in both cases, while Dense Melee remained expensive because `CombatPrepare` dominated (Jobs P50/P95 148.2563/177.2489 ms). Jobs P95 completion wait was 4.9852 ms for Open Battlefield and 10.5057 ms for Dense Melee. Scheduling time is reported separately from completion wait; neither number is GPU time.

## Behavior and implementation boundary

The public simulation constructor and headless benchmark default remain serial C#. The interactive demo selects Jobs C# through an internal constructor; the sample scene test verifies the host selection and exercises its commands and movement. This does not change the public simulation API. The Jobs candidate parallelizes only per-unit ORCA constraint construction and velocity choice. Conflict stopping, stall recovery, and position writeback remain serial because their results depend on other units' choices. Constructor allocation failures dispose any Jobs arrays already allocated before rethrowing. On maps with more than 20 walls, the internal Jobs candidate falls back to the reference serial motion solver to keep constraint scratch within its fixed capacity. The wall-heavy fallback is covered by a focused parity test.

The Burst trial was rejected. It diverged from the serial solver on dense melee at Tick 13 by 0.0906247 m, exceeding the 0.05 m differential limit, including with strict float mode and high precision. Burst is not retained as a backend or package dependency.

## Reproduction

Build the benchmark Player from the consuming Unity project using Unity 6000.5.11f1 and the checked-out package source. Set `BATTLESCALE_SOURCE_REVISION` to the source commit/hash when collecting new release evidence. Then run each case with a fresh output directory:

```powershell
BattleScale.exe -batchmode -nographics -benchUnits 10000 -benchScenario open-battlefield -benchWarmup 0 -benchTicks 120 -benchProfile -benchMotionBackend serial -benchOutput <fresh-output-directory>
BattleScale.exe -batchmode -nographics -benchUnits 10000 -benchScenario open-battlefield -benchWarmup 0 -benchTicks 120 -benchProfile -benchMotionBackend jobs -benchOutput <fresh-output-directory>
BattleScale.exe -batchmode -nographics -benchUnits 10000 -benchScenario dense-melee -benchWarmup 0 -benchTicks 120 -benchProfile -benchMotionBackend serial -benchOutput <fresh-output-directory>
BattleScale.exe -batchmode -nographics -benchUnits 10000 -benchScenario dense-melee -benchWarmup 0 -benchTicks 120 -benchProfile -benchMotionBackend jobs -benchOutput <fresh-output-directory>
```

## Final integration checks

With the wall-capacity fallback, Jobs payload accounting, and interactive host selection in place, Unity 6000.5.11f1 Edit Mode ran `BattleScale.Tests` 49/49 passed and `BattleScale.Demo.Tests` 1/1 passed. The demo scene test asserts the host selected Jobs and continues through its movement/combat/gate behavior checks. `BattleScale.Editor.BuildWindowsPlayer.Build` produced the refreshed Windows Player at `Builds/M6-JobBurst-Player-Final/BattleScale.exe` (94,786,625 bytes); Unity logged `Windows player written`. Source inputs are listed in `source-fingerprints.sha256`; its manifest digest is recorded below.

## Provenance and limits

Archived benchmark runs used Unity 6000.5.11f1, Build GUID `fd35465f491e434e9624c707df629aab`, Windows 11 (10.0.26300), Intel Core i5-12600KF (16 logical processors), 32,581 MB RAM, and Null Graphics. Each archived environment file records `Source revision: unspecified`; it was not inferred or rewritten. The final integration source fingerprint is the SHA-256 of `source-fingerprints.sha256`: `dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f`. The fresh Player was built from that source state. The archived timing sample remains one measured run per scenario/backend and predates the Jobs memory accounting fix.

These headless results measure simulation CPU time, not rendered frame rate or GPU execution. Per-phase instrumentation is enabled and may affect absolute times. Compare backends using the same instrumented settings, then repeat uninstrumented runs for release performance claims.
