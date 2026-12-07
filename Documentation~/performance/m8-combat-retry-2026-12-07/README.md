# M8 combat target-search retry

M8 adds a deterministic retry delay after a unit's full target search finds no enemy. First acquisition remains immediate. A still-valid target is retained without searching again, while a dead or stale stored target triggers immediate reacquisition. Failed searches are staggered by unit slot and simulation Tick, so rediscovery is checked at least once every three Ticks. Target selection, nearest ordering, range, damage, cooldown, simultaneous damage, death removal, and battle outcomes are unchanged.

## Repeated uninstrumented results

Each post-change cell has three headless Unity Jobs C# repetitions, 120 measured Ticks, zero warmup, and zero managed bytes per Tick. The source is M8 Build GUID `dd3cd193c5124c81b9750df90727ee00`, source fingerprint `997e903e02ee8fc693c581cfb733a5cb3bc1b0dac194ad4d40286f5a3bcfcfa7`. The run machine was Windows 11 (10.0.26300), Intel Core i5-12600KF (16 logical processors), 32,581 MB RAM, Unity 6000.5.11f1, Null Graphics.

Pre-change timing rows reuse the accepted uninstrumented Jobs runs: Dense Melee from [`m6-backend-repeated-2026-12-07`](../m6-backend-repeated-2026-12-07/README.md), and Ranged Warfare from the M7-source runs linked below. The separate counter-only pre-change Player adds only an internal full-search counter to the M7 behavior, with no retry delay. Its GUID is `6b65ab38d48c4122989f639541881a95` and counter-only source fingerprint is `f8c91eeeb49ff3ed4ce0a1ec6a5447fb9fba14ebecc16af0ff2ce380b9343aa5`. These counter-only runs establish search counts; their timings are not used for the before/after timing comparison.

The P50/P95/P99 columns give the median of the three run-level percentiles. P95 range is min–max across the three runs. Search totals are the sum of the per-Tick `FullTargetSearches` column over 120 Ticks; counts were identical across all three counter-only and all three M8 runs in each cell. Post-change attacks are median total attacks for team 0 / team 1.

| Scenario | Units | Pre Tick P50 / P95 / P99 ms | Pre P95 range ms | M8 Tick P50 / P95 / P99 ms | M8 P95 range ms | Full searches, pre → M8 | M8 attacks, team 0 / 1 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Dense Melee | 1k | 7.6574 / 10.6906 / 14.0203 | 10.4298–11.4664 | 7.6096 / 11.4013 / 18.0674 | 11.1905–11.4125 | 4,145 → 4,007 | 260 / 265 |
| Dense Melee | 5k | 58.9491 / 71.5318 / 136.7626 | 70.2838–73.6502 | 34.7432 / 48.2556 / 117.3398 | 48.0788–48.6156 | 297,064 → 105,822 | 517 / 522 |
| Dense Melee | 10k | 181.9454 / 204.1512 / 310.9680 | 203.4921–207.5751 | 84.7270 / 108.7600 / 226.9885 | 107.9813–111.2615 | 770,925 → 268,341 | 711 / 719 |
| Ranged Warfare | 1k | 7.6963 / 14.6262 / 21.0441 | 14.0591–14.8714 | 7.6214 / 14.8032 / 20.3468 | 14.2303–15.1159 | 6,969 → 6,969 | 350 / 354 |
| Ranged Warfare | 5k | 65.2476 / 95.0049 / 235.3794 | 92.7253–96.2339 | 37.3083 / 66.8239 / 205.3463 | 65.1485–68.2458 | 284,260 → 102,882 | 601 / 612 |
| Ranged Warfare | 10k | 192.2454 / 237.0298 / 341.5199 | 231.4017–238.2922 | 87.5803 / 130.1567 / 338.2475 | 129.6188–131.6913 | 754,192 → 263,647 | 803 / 806 |

The retry cadence removed 64–65% of full searches at 5k and 10k in both combat scenarios. At 1k, Dense Melee removed 138 of 4,145 searches (3.3%), while Ranged Warfare needed no retries in this fixed 120-Tick window. Median uninstrumented Tick P95 improved 32.5% for Dense Melee 5k, 46.7% for Dense Melee 10k, 29.7% for Ranged Warfare 5k, and 45.1% for Ranged Warfare 10k. At 1k, Dense Melee P95 increased 6.6% (10.6906 to 11.4013 ms) and Ranged Warfare increased 1.2% (14.6262 to 14.8032 ms). Ten-thousand-unit P95 still exceeds the 50 ms Tick budget in both scenarios.

Attack counts within a fixed 120-Tick window can shift slightly because acquisition is retried on a bounded cadence. Combat rules are checked by deterministic Edit Mode tests, including retained targets, immediate reacquisition after target death, entry into sight within three Ticks, damage/cooldown/death/outcome behavior, and repeatable combat traces.

## Instrumented 10k phase comparison

Three same-source M8 `-benchProfile` runs per scenario recorded phase timings, full searches, simulation-owned native payload and Unity-wide memory. These values include instrumentation and must not be compared directly with uninstrumented Tick times. Against the accepted M6 Jobs profiles, median `CombatPrepare` P95 changed as follows:

| Scenario | Pre CombatPrepare P95 range / median ms | M8 CombatPrepare P95 range / median ms | Median change |
| --- | ---: | ---: | ---: |
| Dense Melee 10k | 173.9549–178.0155 / 177.4433 | 60.5155–62.2534 / 61.1492 | −65.5% |
| Ranged Warfare 10k | 159.8793–163.4308 / 160.9732 | 58.1506–59.6829 / 59.2471 | −63.2% |

M8 profile runs reported 1,075,900 simulation native payload bytes for Dense Melee and 1,074,140 bytes for Ranged Warfare; allocator overhead is excluded. Unity-wide allocated memory was about 75.9–76.0 MB and reserved memory was 148.5 MB. These are whole-Unity process values, not simulation-only memory. The target-search CSV sequence in each post profile matched its paired uninstrumented M8 run for all 120 Ticks, including attacks and surviving team counts.

## Validation and provenance

- Unity 6000.5.11f1 Edit Mode: `BattleScale.Tests` passed 54/54; final focused `BattleCombatTests` passed 11/11. `BattleScale.Demo.Tests` passed 1/1 against the refreshed sample source.
- All 18 post-change uninstrumented runs and all 18 accepted counter-only runs have 120 CSV rows, the correct scenario and unit count, both teams' combat attacks, and zero managed bytes per Tick. Counter totals match across each set of three repetitions.
- `counter-only/dense-melee/1k/jobs/run-01` is preserved as a rejected launch attempt because it produced no benchmark data. `run-02` has an environment record whose `Source revision` is `unspecified`; it is excluded from the accepted three-run Dense Melee 1k counter set. Runs 03–05 have the counter-only fingerprint and common build GUID. The remaining counter-only cells use runs 01–03.
- The raw M7 Ranged Warfare timing baseline was collected with Build GUID `2f89d4c37cea4f659dd7f0aabe7c1638` and source fingerprint `846f6024fd6da1dbc7df2c1cc53d36dddde48032b43308d14534da0e1d0269fa`. Dense Melee timing baseline uses the three accepted Jobs runs from M6 Build GUID `e04e7d212a9e4a89977c11ce78118e4c` / source fingerprint `dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f`.
- Full post-change source hashes are in [`source-fingerprints.sha256`](source-fingerprints.sha256); counter-only baseline hashes are in [`pre-change/counter-only/source-fingerprints.sha256`](pre-change/counter-only/source-fingerprints.sha256). Build IDs and source revisions are also retained per run in each environment file.

All runs are headless simulation CPU measurements. They do not measure GPU work, rendered frame rate, or claim 10k at 60 FPS.

## Reproduction

Use the M8 Windows Player with Unity 6000.5.11f1. Set `BATTLESCALE_SOURCE_REVISION` to the M8 fingerprint, use a fresh output folder per run, and omit `-benchProfile` for the repeated uninstrumented matrix. Add `-benchProfile` only for phase measurements.

```powershell
$env:BATTLESCALE_SOURCE_REVISION = '997e903e02ee8fc693c581cfb733a5cb3bc1b0dac194ad4d40286f5a3bcfcfa7'
BattleScale.exe -batchmode -nographics -benchUnits <1000|5000|10000> -benchScenario <dense-melee|ranged-warfare> -benchWarmup 0 -benchTicks 120 -benchMotionBackend jobs -benchOutput <fresh-output-directory>
```

## Raw evidence

- [Counter-only Dense Melee runs](pre-change/counter-only/dense-melee/)
- [Counter-only Ranged Warfare runs](pre-change/counter-only/ranged-warfare/)
- [M8 uninstrumented Dense Melee runs](post-change/uninstrumented/dense-melee/)
- [M8 uninstrumented Ranged Warfare runs](post-change/uninstrumented/ranged-warfare/)
- [M8 Dense Melee 10k phase profiles](post-change/profile-10k/dense-melee/)
- [M8 Ranged Warfare 10k phase profiles](post-change/profile-10k/ranged-warfare/)
- [Pre-change Ranged Warfare timing runs](pre-change/ranged-warfare/)
