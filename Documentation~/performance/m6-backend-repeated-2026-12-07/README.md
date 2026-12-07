# Repeated uninstrumented motion backend comparison

This archive compares the serial C# motion backend with the opt-in Unity Jobs C# backend using the same benchmark Player and workload setup. It contains three runs per scenario, scale and backend: Open Battlefield and Dense Melee at 1k, 5k and 10k, for 36 runs total. All runs passed the workload guards and recorded exactly 120 measured Ticks. There were no invalid attempts or exclusions.

The Unity 6000.5.11f1 Player has Build GUID `e04e7d212a9e4a89977c11ce78118e4c` and source fingerprint `dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f`. It ran on Windows 11 (10.0.26300), Intel Core i5-12600KF (16 logical processors), with 32,581 MB RAM and Null Graphics. `BATTLESCALE_SOURCE_REVISION` was set to the fingerprint. Environment and command records are retained with each run.

## Results

Times are milliseconds. P50/P95/P99 columns show the median of the three run-level percentiles; the following range column shows the minimum–maximum run-level Tick P95. P95 speedup is the serial median P95 divided by Jobs median P95. The raw run summaries contain exact per-run values.

| Scenario | Units | Serial Tick P50 / P95 / P99 median | Serial P95 range | Jobs Tick P50 / P95 / P99 median | Jobs P95 range | Median P95 speedup |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Open Battlefield | 1k | 5.9541 / 6.5221 / 7.5063 | 6.4009–7.0654 | 2.0704 / 2.5155 / 2.9261 | 2.4718–2.6871 | 2.59× |
| Open Battlefield | 5k | 26.6873 / 27.7769 / 28.2443 | 27.6746–27.8236 | 8.7075 / 9.3914 / 9.9292 | 9.3260–9.6215 | 2.96× |
| Open Battlefield | 10k | 52.7229 / 55.7232 / 59.2088 | 55.0038–56.0338 | 16.6961 / 17.3903 / 19.8894 | 17.2897–17.6377 | 3.20× |
| Dense Melee | 1k | 14.7365 / 18.4360 / 22.7120 | 17.8957–19.0113 | 7.6574 / 10.6906 / 14.0203 | 10.4298–11.4664 | 1.72× |
| Dense Melee | 5k | 88.9225 / 102.6786 / 148.3225 | 101.5646–103.9766 | 58.9491 / 71.5318 / 136.7626 | 70.2838–73.6502 | 1.44× |
| Dense Melee | 10k | 233.6905 / 260.0517 / 336.0541 | 252.9144–266.1541 | 181.9454 / 204.1512 / 310.9680 | 203.4921–207.5751 | 1.27× |

Jobs reduced median Tick P95 in every sampled pair. Dense Melee still exceeds the 50 ms nominal Tick budget at 5k and 10k; at 10k, CombatPrepare is the dominant phase in the separate instrumented profiles. Open Battlefield Jobs remained below 20 ms median P95 at 10k in this sample. These observations describe this Player and machine, not a general capacity guarantee.

## Workload and validity checks

- Open Battlefield runs accepted both opening movement orders, kept the full configured population active, and recorded no attacks.
- Dense Melee runs kept the full population active, recorded attacks by both teams, and had 120 ongoing samples.
- Every summary reported zero managed bytes per Tick; every Tick CSV contained 120 rows with zero `AllocatedBytes`.
- Each environment file matches the stated Unity version, Build GUID and source fingerprint. No `.profile.csv` files were produced; this comparison omitted `-benchProfile`.

## Raw runs

Each path below contains `run-01`, `run-02`, and `run-03`; each run directory has a portable `command.txt`, environment file, Tick CSV, and summary.

- Open Battlefield: [`1k serial`](open-battlefield/1k/serial/), [`1k Jobs`](open-battlefield/1k/jobs/), [`5k serial`](open-battlefield/5k/serial/), [`5k Jobs`](open-battlefield/5k/jobs/), [`10k serial`](open-battlefield/10k/serial/), [`10k Jobs`](open-battlefield/10k/jobs/)
- Dense Melee: [`1k serial`](dense-melee/1k/serial/), [`1k Jobs`](dense-melee/1k/jobs/), [`5k serial`](dense-melee/5k/serial/), [`5k Jobs`](dense-melee/5k/jobs/), [`10k serial`](dense-melee/10k/serial/), [`10k Jobs`](dense-melee/10k/jobs/)

## Reproduction

Run from the package consuming project. Set `BATTLESCALE_SOURCE_REVISION` to the source fingerprint above, select a fresh output folder for each invocation, and choose `serial` or `jobs` explicitly. Do not add `-benchProfile` for this uninstrumented comparison.

```powershell
$env:BATTLESCALE_SOURCE_REVISION = 'dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f'
BattleScale.exe -batchmode -nographics -benchUnits <units> -benchScenario <open-battlefield|dense-melee> -benchWarmup 0 -benchTicks 120 -benchMotionBackend <serial|jobs> -benchOutput <fresh-output-directory>
```

This is a headless simulation CPU benchmark, not a rendered frame-rate or GPU benchmark. The separate [`m6-motion-backend-2026-12-07`](../m6-motion-backend-2026-12-07/README.md) archive is instrumented and reports phase timings, scheduling and completion wait; those measurements should not be directly compared to the uninstrumented timings here. Serial remains the public simulation and benchmark default; Jobs selection is opt-in at the benchmark boundary and the interactive demo selects Jobs internally.
