# Repeated 20k/50k stress matrix

This archive contains three independent headless Windows Player runs for each of five workloads at 20,000 and 50,000 configured units (30 accepted runs). It uses the same `BattleSimulation.Step()` benchmark entry point as the demo. Rendering and profiling instrumentation were disabled. Every accepted invocation exited with code 0, passed the scenario guard, and produced its requested Tick sample count.

## Build and machine

| Item | Value |
| --- | --- |
| Unity | 6000.5.11f1 |
| Player | Windows x64 Release, batch mode, Null Graphics |
| Build GUID | `3f2e597620194978815a53b575a9c5b1` |
| Source fingerprint | `dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f` |
| OS | Windows 11 (10.0.26300) |
| CPU | 12th Gen Intel Core i5-12600KF, 16 logical processors |
| Memory | 32,581 MB |
| Motion backend | Unity Jobs C# (`-benchMotionBackend jobs`) |
| Tick interval | 0.05 s (20 Hz target) |

The source fingerprint and Build GUID were read from each run environment file. Each environment file records the OS, CPU, memory, graphics state, scenario, population, tick counts, backend, and configuration.

## Across-run percentile summary

Each cell reports the median of the three per-run Tick P50/P95/P99 values, followed by their minimum–maximum range. These are ranges of run-level percentiles, not percentiles computed by pooling all samples. Grid P95 is shown as median [min–max]. Detailed per-run values are in linked summaries below.

| Scenario | Units | Warmup / ticks | Tick P50 ms, median [range] | Tick P95 ms, median [range] | Tick P99 ms, median [range] | Grid P95 ms, median [range] |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| control | 20,000 | 100 / 300 | 5.1409 [5.1337–5.1773] | 39.0627 [38.4741–39.1087] | 61.4210 [52.6496–64.6692] | 3.1465 [2.7262–3.3542] |
| control | 50,000 | 100 / 300 | 12.7671 [12.7364–12.8881] | 95.3373 [95.1624–95.5745] | 121.6609 [119.0689–125.1723] | 8.4419 [7.8713–8.5410] |
| open-battlefield | 20,000 | 0 / 300 | 35.2466 [35.0880–35.4726] | 46.5844 [44.2863–53.5351] | 68.6402 [65.4706–70.1392] | 3.0153 [2.8974–3.0407] |
| open-battlefield | 50,000 | 0 / 300 | 90.6186 [90.5292–91.5750] | 125.1851 [123.6758–128.2116] | 144.6522 [141.2713–164.2608] | 8.1449 [8.0704–8.8929] |
| chokepoint | 20,000 | 0 / 1800 | 5.6834 [5.6589–5.7413] | 7.8496 [7.6979–7.8605] | 12.6609 [10.7364–15.7384] | 2.7553 [2.7322–2.7923] |
| chokepoint | 50,000 | 0 / 1800 | 13.1671 [13.1578–13.1671] | 18.7588 [18.4599–19.0896] | 29.7896 [26.8374–30.0548] | 7.3359 [7.3172–7.4432] |
| dense-melee | 20,000 | 0 / 60 | 217.2831 [215.5863–219.3900] | 275.4947 [271.6564–279.8588] | 734.5697 [730.8631–738.6000] | 2.6653 [2.6423–2.7295] |
| dense-melee | 50,000 | 0 / 30 | 608.2478 [601.1925–621.4210] | 721.9309 [698.3351–761.1956] | 1982.2110 [1955.1557–2007.4081] | 8.8979 [7.2233–9.1992] |
| ranged-warfare | 20,000 | 0 / 60 | 209.6966 [200.0990–218.0801] | 323.5861 [297.4973–352.4562] | 1202.9476 [1173.7930–1288.5408] | 2.6643 [2.5603–2.7185] |
| ranged-warfare | 50,000 | 0 / 30 | 598.6481 [583.2009–602.4711] | 1016.5834 [994.6185–1090.3759] | 2102.1237 [2028.9354–2137.2559] | 6.7376 [6.1901–6.8861] |

## Per-run Tick percentiles

| Scenario | Units | Run | Ticks | Tick P50 / P95 / P99 ms | Raw summary |
| --- | ---: | ---: | ---: | ---: | --- |
| control | 20,000 | 01 | 300 | 5.1337 / 39.1087 / 52.6496 | [summary](control/20k/run-01/BattleScale-20000.summary.txt) |
| control | 20,000 | 02 | 300 | 5.1409 / 38.4741 / 61.4210 | [summary](control/20k/run-02/BattleScale-20000.summary.txt) |
| control | 20,000 | 03 | 300 | 5.1773 / 39.0627 / 64.6692 | [summary](control/20k/run-03/BattleScale-20000.summary.txt) |
| control | 50,000 | 01 | 300 | 12.7364 / 95.1624 / 121.6609 | [summary](control/50k/run-01/BattleScale-50000.summary.txt) |
| control | 50,000 | 02 | 300 | 12.8881 / 95.5745 / 119.0689 | [summary](control/50k/run-02/BattleScale-50000.summary.txt) |
| control | 50,000 | 03 | 300 | 12.7671 / 95.3373 / 125.1723 | [summary](control/50k/run-03/BattleScale-50000.summary.txt) |
| open-battlefield | 20,000 | 01 | 300 | 35.2466 / 46.5844 / 70.1392 | [summary](open-battlefield/20k/run-01/BattleScale-OpenBattlefield-20000.summary.txt) |
| open-battlefield | 20,000 | 02 | 300 | 35.4726 / 53.5351 / 68.6402 | [summary](open-battlefield/20k/run-02/BattleScale-OpenBattlefield-20000.summary.txt) |
| open-battlefield | 20,000 | 03 | 300 | 35.0880 / 44.2863 / 65.4706 | [summary](open-battlefield/20k/run-03/BattleScale-OpenBattlefield-20000.summary.txt) |
| open-battlefield | 50,000 | 01 | 300 | 91.5750 / 128.2116 / 144.6522 | [summary](open-battlefield/50k/run-01/BattleScale-OpenBattlefield-50000.summary.txt) |
| open-battlefield | 50,000 | 02 | 300 | 90.5292 / 123.6758 / 141.2713 | [summary](open-battlefield/50k/run-02/BattleScale-OpenBattlefield-50000.summary.txt) |
| open-battlefield | 50,000 | 03 | 300 | 90.6186 / 125.1851 / 164.2608 | [summary](open-battlefield/50k/run-03/BattleScale-OpenBattlefield-50000.summary.txt) |
| chokepoint | 20,000 | 01 | 1800 | 5.7413 / 7.6979 / 15.7384 | [summary](chokepoint/20k/run-01/BattleScale-Chokepoint-20000.summary.txt) |
| chokepoint | 20,000 | 02 | 1800 | 5.6834 / 7.8496 / 12.6609 | [summary](chokepoint/20k/run-02/BattleScale-Chokepoint-20000.summary.txt) |
| chokepoint | 20,000 | 03 | 1800 | 5.6589 / 7.8605 / 10.7364 | [summary](chokepoint/20k/run-03/BattleScale-Chokepoint-20000.summary.txt) |
| chokepoint | 50,000 | 01 | 1800 | 13.1671 / 18.7588 / 30.0548 | [summary](chokepoint/50k/run-01/BattleScale-Chokepoint-50000.summary.txt) |
| chokepoint | 50,000 | 02 | 1800 | 13.1671 / 19.0896 / 26.8374 | [summary](chokepoint/50k/run-02/BattleScale-Chokepoint-50000.summary.txt) |
| chokepoint | 50,000 | 03 | 1800 | 13.1578 / 18.4599 / 29.7896 | [summary](chokepoint/50k/run-03/BattleScale-Chokepoint-50000.summary.txt) |
| dense-melee | 20,000 | 01 | 60 | 217.2831 / 271.6564 / 738.6000 | [summary](dense-melee/20k/run-01/BattleScale-DenseMelee-20000.summary.txt) |
| dense-melee | 20,000 | 02 | 60 | 219.3900 / 275.4947 / 734.5697 | [summary](dense-melee/20k/run-02/BattleScale-DenseMelee-20000.summary.txt) |
| dense-melee | 20,000 | 03 | 60 | 215.5863 / 279.8588 / 730.8631 | [summary](dense-melee/20k/run-03/BattleScale-DenseMelee-20000.summary.txt) |
| dense-melee | 50,000 | 01 | 30 | 601.1925 / 721.9309 / 1955.1557 | [summary](dense-melee/50k/run-01/BattleScale-DenseMelee-50000.summary.txt) |
| dense-melee | 50,000 | 02 | 30 | 608.2478 / 761.1956 / 1982.2110 | [summary](dense-melee/50k/run-02/BattleScale-DenseMelee-50000.summary.txt) |
| dense-melee | 50,000 | 03 | 30 | 621.4210 / 698.3351 / 2007.4081 | [summary](dense-melee/50k/run-03/BattleScale-DenseMelee-50000.summary.txt) |
| ranged-warfare | 20,000 | 01 | 60 | 200.0990 / 297.4973 / 1288.5408 | [summary](ranged-warfare/20k/run-01/BattleScale-RangedWarfare-20000.summary.txt) |
| ranged-warfare | 20,000 | 02 | 60 | 209.6966 / 352.4562 / 1202.9476 | [summary](ranged-warfare/20k/run-02/BattleScale-RangedWarfare-20000.summary.txt) |
| ranged-warfare | 20,000 | 03 | 60 | 218.0801 / 323.5861 / 1173.7930 | [summary](ranged-warfare/20k/run-03/BattleScale-RangedWarfare-20000.summary.txt) |
| ranged-warfare | 50,000 | 01 | 30 | 583.2009 / 1016.5834 / 2028.9354 | [summary](ranged-warfare/50k/run-01/BattleScale-RangedWarfare-50000.summary.txt) |
| ranged-warfare | 50,000 | 02 | 30 | 602.4711 / 1090.3759 / 2137.2559 | [summary](ranged-warfare/50k/run-02/BattleScale-RangedWarfare-50000.summary.txt) |
| ranged-warfare | 50,000 | 03 | 30 | 598.6481 / 994.6185 / 2102.1237 | [summary](ranged-warfare/50k/run-03/BattleScale-RangedWarfare-50000.summary.txt) |

## Behavior checks

- **Control:** 100 warmup and 300 measured Ticks at both scales; both movement orders were accepted, all configured units stayed active, and no attacks occurred.
- **Open Battlefield:** 0 warmup and 300 measured Ticks at both scales; both orders were accepted, the movement guard passed, all configured units remained active, and no attacks occurred.
- **Chokepoint:** 0 warmup and 1,800 measured Ticks at both scales; 100 routed units per team passed the gate and each team recorded 100 distinct crossings. At 20k, 9,900 units per team are stationary observers; at 50k, 24,900 per team are observers. These runs do not route the full population.
- **Dense Melee:** 0 warmup; 60 measured Ticks at 20k and 30 at 50k; all configured units were active, both infantry teams attacked, and the battle remained ongoing for the sampled window.
- **Ranged Warfare:** 0 warmup; 60 measured Ticks at 20k and 30 at 50k; all configured units were active, both archer teams attacked, and the battle remained ongoing for the sampled window.
- All 30 accepted runs report 0 managed bytes per Tick at P50/P95/P99. CSV data rows match the requested sample count.

## Raw runs and logs

Each run directory contains its raw per-Tick CSV, summary, environment, and a portable command record. Full unmodified Unity `Player.log` files and the exact machine-local invocation (including absolute Player/output paths) are retained in `Builds/M10-CI-Validation/m5-repeated/<scenario>/<scale>/run-<n>/`.

- **control:** [20k](control/20k/), [50k](control/50k/)
- **open-battlefield:** [20k](open-battlefield/20k/), [50k](open-battlefield/50k/)
- **chokepoint:** [20k](chokepoint/20k/), [50k](chokepoint/50k/)
- **dense-melee:** [20k](dense-melee/20k/), [50k](dense-melee/50k/)
- **ranged-warfare:** [20k](ranged-warfare/20k/), [50k](ranged-warfare/50k/)

Each output group contains `run-01`, `run-02`, and `run-03`; each row links its exact per-run summary. Full Player logs remain in the corresponding local Build output directory.

## Excluded attempts

The first three 50k Dense Melee and first three 50k Ranged Warfare attempts used 60 measured Ticks instead of the established 30-Tick bounded window. They are preserved, with their original CSVs, summaries, environment files, commands, and Player logs, under `Builds/M10-CI-Validation/m5-repeated/excluded-60tick-combat-window-mismatch/`; they are excluded from all tables and replaced by the valid 30-Tick repetitions archived here.

## Limits

These are three process-level repetitions on one machine and one Player build; they do not characterize machine-to-machine variation. The simulation is headless and uses Unity Jobs C#; the results do not measure rendering, frame rate, or GPU work. They do not compare Jobs against serial C# or Burst. The Chokepoint measures a 200-unit routed subset with stationary observers. At 20k/50k Dense Melee and Ranged Warfare, the Tick P95/P99 values exceed the 50 ms 20 Hz budget by a large margin; these runs establish bounded combat behavior and performance limits, not real-time operation at those scales. Do not pool these short stress windows with the 1k/5k/10k repeated matrix.
