# Repeated Jobs phase profiles

This archive contains three instrumented Windows Player runs for each combination of Open Battlefield, Chokepoint, Dense Melee and Ranged Warfare at 1k, 5k and 10k configured units (36 runs total). Every run passed its workload guards and contains one CSV row per requested measured Tick. There were no invalid attempts or exclusions.

The runs used Unity 6000.5.11f1, Build GUID `e04e7d212a9e4a89977c11ce78118e4c`, source fingerprint `dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f`, Windows 11 (10.0.26300), Intel Core i5-12600KF (16 logical processors), 32,581 MB RAM, and Null Graphics. `BATTLESCALE_SOURCE_REVISION` was set to the source fingerprint for each run. Each run's environment file records these values; `command.txt`, summary, profile summary, profile CSV and Tick CSV are retained in its `run-01` through `run-03` directory.

## Results

Values below are the minimum–maximum across the three runs for each metric. Tick percentiles show P50/P95/P99 in milliseconds; the other timing columns report per-run P95. Native payload and Unity-wide allocated/reserved values are bytes. Native payload and reserved memory were constant across each trio; allocated memory is shown as a range. Exact per-run P50/P95/P99 and all phase percentiles are available in the raw summaries.

| Scenario | Units | Ticks per run | Tick P50 / P95 / P99 range ms | Motion P95 ms | Combat prepare P95 ms | Grid P95 ms | Job schedule P95 ms | Job wait P95 ms | Native payload bytes | Unity allocated bytes | Unity reserved bytes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Open Battlefield | 1k | 120 | 2.0347–2.0739 / 2.2860–2.6573 / 2.4269–2.8070 | 2.0433–2.4116 | 0.0004–0.0005 | 0.1232–0.1286 | 0.0052–0.0060 | 0.9931–1.1825 | 118,028 | 74,905,679–75,036,847 | 148,512,768 |
| Open Battlefield | 5k | 120 | 8.6040–8.7370 / 9.1722–9.6488 / 9.9902–11.2404 | 8.0350–8.5695 | 0.0011–0.0013 | 0.5726–0.5863 | 0.0069–0.0087 | 2.9399–3.6475 | 545,772 | 75,344,495–75,606,671 | 148,512,768 |
| Open Battlefield | 10k | 120 | 16.5880–16.6813 / 17.1975–17.3914 / 17.9242–23.8728 | 14.9705–15.0807 | 0.0017–0.0019 | 1.1198–1.1411 | 0.0091–0.0099 | 4.9961–5.0391 | 1,075,780 | 76,017,319–76,017,343 | 148,512,768 |
| Chokepoint | 1k | 1,800 | 0.8103–0.8141 / 1.1902–1.2043 / 1.3825–1.4819 | 1.0613–1.0766 | 0.0004–0.0005 | 0.1298–0.1313 | 0.0024–0.0026 | 0.7725–0.8008 | 114,756 | 75,209,319–75,340,487 | 148,512,768 |
| Chokepoint | 5k | 1,800 | 1.8531–1.8856 / 2.2769–2.3217 / 2.6226–2.7920 | 1.6746–1.6891 | 0.0009–0.0011 | 0.6029–0.6494 | 0.0038–0.0052 | 0.8755–0.8964 | 520,276 | 75,626,063–75,757,247 | 148,512,768 |
| Chokepoint | 10k | 1,800 | 3.1433–3.1596 / 3.5944–3.6087 / 3.9721–4.1288 | 2.4133–2.4273 | 0.0013–0.0015 | 1.2003–1.2012 | 0.0048–0.0049 | 0.9401–0.9498 | 1,033,124 | 76,019,311–76,412,599 | 148,512,768 |
| Dense Melee | 1k | 120 | 7.2778–7.5359 / 10.7535–10.9660 / 13.4730–13.8611 | 9.2553–9.3599 | 1.9941–2.1052 | 0.1230–0.1246 | 0.0063–0.0068 | 1.3943–1.5455 | 117,612 | 74,905,199–75,167,303 | 148,512,768 |
| Dense Melee | 5k | 120 | 59.0833–59.5098 / 71.8776–72.4819 / 137.4645–142.5614 | 28.3986–28.8441 | 52.1348–53.1493 | 0.5936–0.6011 | 0.0117–0.0128 | 5.7042–6.6199 | 528,180 | 75,327,135–75,720,375 | 148,512,768 |
| Dense Melee | 10k | 120 | 181.8355–182.3431 / 202.8992–203.6997 / 306.3467–314.9096 | 54.8392–56.5892 | 173.9549–178.0155 | 1.1547–1.2033 | 0.0118–0.0121 | 10.2700–10.3964 | 1,035,900 | 75,846,271–75,977,471 | 148,512,768 |
| Ranged Warfare | 1k | 120 | 7.4443–7.4923 / 13.8040–14.1530 / 19.8262–20.7784 | 13.3343–13.6999 | 3.2736–3.3257 | 0.1195–0.1242 | 0.0078–0.0096 | 1.3845–1.4427 | 116,620 | 75,035,247–75,035,271 | 148,512,768 |
| Ranged Warfare | 5k | 120 | 62.8297–64.5836 / 90.0999–93.2574 / 222.2323–226.4832 | 43.7319–45.7297 | 44.8654–48.2238 | 0.5710–0.6263 | 0.0112–0.0121 | 6.1909–6.6075 | 526,740 | 75,325,055–75,587,263 | 148,512,768 |
| Ranged Warfare | 10k | 120 | 186.8518–188.7334 / 229.9214–231.6914 / 323.1913–329.9517 | 63.6641–67.1661 | 159.8793–163.4308 | 1.2394–1.3313 | 0.0109–0.0116 | 10.1267–10.1696 | 1,034,140 | 75,844,223–75,844,247 | 148,512,768 |

The full per-run percentile triplets are retained in each `.summary.txt` and `.profile.summary.txt`. Tick P50 and P99, plus the other instrumented phase timings (commands/path planning, passage admission, squad advance, combat resolve, passage update and formation recovery), are therefore available without averaging away run-level variation.

## Workload checks

- **Open Battlefield:** all 1k/5k/10k runs accepted both opening movement orders, kept the full population active, and recorded no attacks during the 120-Tick window.
- **Chokepoint:** all runs measured 1,800 Ticks, recorded 100 distinct crossings per team, and matched the configured scenario split: 200 routed active units total, with all remaining units stationary as observers.
- **Dense Melee:** all 120-Tick runs kept the full configured population active and recorded attacks by both teams.
- **Ranged Warfare:** all 120-Tick runs kept the full configured population active and recorded archer attacks by both teams.
- Every run reported zero managed bytes per Tick. The profile CSV row count equaled the requested Tick count, with nonzero simulation NativeArray payload and Unity allocated/reserved memory fields.

## Raw runs

Each directory below contains `run-01`, `run-02`, and `run-03`; every run directory includes the portable command, environment, Tick CSV, profile CSV, and both summaries.

- Open Battlefield: [`1k`](open-battlefield/1k/), [`5k`](open-battlefield/5k/), [`10k`](open-battlefield/10k/)
- Chokepoint: [`1k`](chokepoint/1k/), [`5k`](chokepoint/5k/), [`10k`](chokepoint/10k/)
- Dense Melee: [`1k`](dense-melee/1k/), [`5k`](dense-melee/5k/), [`10k`](dense-melee/10k/)
- Ranged Warfare: [`1k`](ranged-warfare/1k/), [`5k`](ranged-warfare/5k/), [`10k`](ranged-warfare/10k/)

## Reproduction

Run from the package consuming project with a fresh output directory for each invocation. Set `BATTLESCALE_SOURCE_REVISION` to the source fingerprint above. Replace `<units>`, `<scenario>`, `<ticks>`, and `<fresh-output-directory>` using the matrix: scenarios are `open-battlefield`, `chokepoint`, `dense-melee`, `ranged-warfare`; sizes are 1,000, 5,000 and 10,000; Chokepoint uses 1,800 measured Ticks and the other scenarios use 120.

```powershell
$env:BATTLESCALE_SOURCE_REVISION = 'dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f'
BattleScale.exe -batchmode -nographics -benchUnits <units> -benchScenario <scenario> -benchWarmup 0 -benchTicks <ticks> -benchProfile -benchMotionBackend jobs -benchOutput <fresh-output-directory>
```

The CSV captures per-Tick simulation phases, including Jobs schedule time and completion wait. The profile is opt-in instrumentation and can affect absolute timings; compare only like-for-like instrumented runs, then use uninstrumented runs for release performance claims. Timing values are CPU measurements. They do not measure GPU execution or rendered frame rate. Simulation native payload counts the element payload of UnitStore, Grid and active Jobs motion arrays; it excludes allocator overhead. Unity allocated and reserved values cover the whole Unity process, not only the simulation.
