# Uniform Grid and brute-force radius queries

This archive compares the existing uniform Grid query with a brute-force scan over the exact same deterministic initial `BattleSimulation` snapshot. It includes three runs for Open Battlefield, Chokepoint, Dense Melee and Ranged Warfare at 1k, 5k and 10k units (36 runs). Each run tests 128 evenly distributed centers over that scenario's map at two radii: **2.0001 m** and **32 m**. The first is the current swept-collision/avoidance broad-phase radius from `2 × UnitRadius + 2 × (12 m/s × 0.05 s Tick) + 0.0001`; 32 m is the current combat sight radius.

Each radius gets one warmup sweep followed by five measured sweeps. A sweep queries all 128 centers. The Grid is built once by the normal `BattleSimulation` constructor; its build time is recorded separately. The simulation Tick is not advanced, so the setup and query snapshot remain identical. Every measured and warmup query compares the exact row set returned by the Grid with the brute-force result and fails the benchmark on any mismatch.

## Results

All query times are milliseconds for one sweep across 128 centers. `Grid P50` and `Brute P50` show the median of each run's five measured sweep times, then the min–max range across its three repetitions. P95 is the median of the three run-level P95 values. Because each run has only five measured sweeps, nearest-rank P95/P99 within a run is the slowest of those five; use P50 and the across-run range as the more useful summary. Candidate counts are per sweep; brute force always examines 128 × configured units. Build time is the normal Grid build during simulation creation and is reported independently from query timing.

| Scenario | Units | Radius | Grid build ms median | Grid P50 ms median [range] | Grid P95 median ms | Brute P50 ms median [range] | Brute P95 median ms | Candidates Grid / Brute | Brute/Grid P50 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Open Battlefield | 1k | 2.0001 m | 0.1192 | 0.0296 [0.0271–0.0303] | 0.0329 | 0.6905 [0.6900–0.7107] | 0.9347 | 481 / 128,000 | 23.33× |
| Open Battlefield | 1k | 32 m | 0.1192 | 0.6792 [0.6577–0.7257] | 0.7478 | 0.7421 [0.7399–0.7507] | 0.8834 | 48,559 / 128,000 | 1.09× |
| Open Battlefield | 5k | 2.0001 m | 0.5807 | 0.0458 [0.0451–0.0469] | 0.0513 | 3.5660 [3.5260–3.6877] | 3.7563 | 792 / 640,000 | 77.86× |
| Open Battlefield | 5k | 32 m | 0.5807 | 1.1215 [1.0999–1.1628] | 1.1879 | 3.6408 [3.6170–3.7591] | 3.9231 | 95,630 / 640,000 | 3.25× |
| Open Battlefield | 10k | 2.0001 m | 1.1520 | 0.0716 [0.0681–0.0769] | 0.1027 | 7.3693 [7.1068–7.5794] | 8.4180 | 882 / 1,280,000 | 102.92× |
| Open Battlefield | 10k | 32 m | 1.1520 | 1.2846 [1.2659–1.2980] | 1.3893 | 7.3042 [7.0650–7.3697] | 7.8392 | 112,830 / 1,280,000 | 5.69× |
| Chokepoint | 1k | 2.0001 m | 0.1172 | 0.0276 [0.0275–0.0277] | 0.0310 | 0.6897 [0.6879–0.6909] | 0.7964 | 528 / 128,000 | 24.99× |
| Chokepoint | 1k | 32 m | 0.1172 | 0.6516 [0.6513–0.6587] | 0.7697 | 0.7343 [0.7342–0.7419] | 0.8522 | 47,808 / 128,000 | 1.13× |
| Chokepoint | 5k | 2.0001 m | 0.5716 | 0.0502 [0.0488–0.0545] | 0.0583 | 3.5264 [3.4682–3.8020] | 3.6316 | 1,463 / 640,000 | 70.25× |
| Chokepoint | 5k | 32 m | 0.5716 | 1.4586 [1.4509–1.5666] | 1.5777 | 3.7853 [3.7033–4.0683] | 4.1203 | 142,604 / 640,000 | 2.60× |
| Chokepoint | 10k | 2.0001 m | 1.1266 | 0.0970 [0.0819–0.1304] | 0.1214 | 7.2536 [7.0784–7.6693] | 7.8070 | 1,936 / 1,280,000 | 74.78× |
| Chokepoint | 10k | 32 m | 1.1266 | 1.8554 [1.8283–1.9508] | 2.0935 | 7.2609 [7.1491–7.4311] | 7.3674 | 178,889 / 1,280,000 | 3.91× |
| Dense Melee | 1k | 2.0001 m | 0.1230 | 0.0274 [0.0273–0.0286] | 0.0641 | 0.6873 [0.6872–0.6924] | 0.8310 | 512 / 128,000 | 25.08× |
| Dense Melee | 1k | 32 m | 0.1230 | 0.6663 [0.6570–0.6703] | 0.6886 | 0.7543 [0.7514–0.7574] | 0.8717 | 50,720 / 128,000 | 1.13× |
| Dense Melee | 5k | 2.0001 m | 0.6140 | 0.0477 [0.0467–0.0479] | 0.0530 | 3.5263 [3.4555–3.5563] | 3.6114 | 1,032 / 640,000 | 73.93× |
| Dense Melee | 5k | 32 m | 0.6140 | 1.4752 [1.4523–1.5014] | 1.4987 | 3.8576 [3.7936–3.9230] | 4.0925 | 140,560 / 640,000 | 2.61× |
| Dense Melee | 10k | 2.0001 m | 1.1387 | 0.1236 [0.0841–0.1385] | 0.1487 | 7.6210 [7.4485–7.9185] | 10.0349 | 1,910 / 1,280,000 | 61.66× |
| Dense Melee | 10k | 32 m | 1.1387 | 2.0098 [1.9941–2.1273] | 2.4091 | 7.4783 [7.4541–8.0585] | 8.0791 | 196,492 / 1,280,000 | 3.72× |
| Ranged Warfare | 1k | 2.0001 m | 0.1235 | 0.0277 [0.0268–0.0315] | 0.0392 | 0.7001 [0.6620–0.7654] | 0.8814 | 528 / 128,000 | 25.27× |
| Ranged Warfare | 1k | 32 m | 0.1235 | 0.6810 [0.6793–1.1351] | 1.0574 | 0.8122 [0.7503–1.2028] | 1.0318 | 52,864 / 128,000 | 1.19× |
| Ranged Warfare | 5k | 2.0001 m | 0.5743 | 0.0484 [0.0475–0.0487] | 0.0679 | 3.5434 [3.4952–3.5645] | 3.6520 | 1,152 / 640,000 | 73.21× |
| Ranged Warfare | 5k | 32 m | 0.5743 | 1.6415 [1.4924–1.6691] | 1.6671 | 3.7555 [3.7155–3.7656] | 3.8888 | 144,480 / 640,000 | 2.29× |
| Ranged Warfare | 10k | 2.0001 m | 1.1310 | 0.0881 [0.0852–0.0887] | 0.1132 | 7.1565 [7.0731–7.4513] | 7.7128 | 1,944 / 1,280,000 | 81.23× |
| Ranged Warfare | 10k | 32 m | 1.1310 | 2.1711 [2.0188–2.2221] | 2.3923 | 7.4963 [7.3845–8.0875] | 8.3324 | 201,760 / 1,280,000 | 3.45× |

## M7 decision: keep the Grid; defer BVH

The Grid returned exactly the same row sets as brute force for every query in all 36 runs. For the tight 2.0001 m avoidance query, Grid P50 was 0.027–0.124 ms per sweep versus 0.66–7.92 ms for brute force, while examining roughly 481–1,944 candidates versus 128,000–1,280,000 full-scan candidates. For 32 m combat sight queries, the Grid was near brute force at 1k (0.65–0.68 ms versus 0.73–0.81 ms) and faster at 5k/10k (1.10–2.17 ms versus 3.64–7.50 ms). Its build cost was about 0.12, 0.57–0.61 and 1.13–1.15 ms at 1k, 5k and 10k, respectively.

These measurements do not justify a BVH experiment for the current caller radii and tested scales: the Grid is decisively faster for local avoidance and remains faster for broad combat sight queries at 5k/10k. A BVH would add build/refit work that this experiment did not measure. Revisit it only if larger maps, substantially different query radii, or workload profiles show the existing Grid becoming a real bottleneck.

## Reproduction and provenance

The Player was built with Unity 6000.5.11f1 from Build GUID `2f89d4c37cea4f659dd7f0aabe7c1638`. The content fingerprint is `846f6024fd6da1dbc7df2c1cc53d36dddde48032b43308d14534da0e1d0269fa`, the SHA-256 of the archived `source-fingerprints.sha256` manifest. Environment files record Windows 11 (10.0.26300), Intel Core i5-12600KF (16 logical processors), 32,581 MB RAM and Null Graphics. The imported sample benchmark source matched the package sample source when the Player was built.

Each run used a fresh output directory and this portable command shape. Scenarios are `open-battlefield`, `chokepoint`, `dense-melee` and `ranged-warfare`; units are 1,000, 5,000 and 10,000.

```powershell
$env:BATTLESCALE_SOURCE_REVISION = '846f6024fd6da1dbc7df2c1cc53d36dddde48032b43308d14534da0e1d0269fa'
BattleScale.exe -batchmode -nographics -benchSpatialCompare -benchUnits <units> -benchScenario <scenario> -benchOutput <fresh-output-directory>
```

Build and sample validation: `BattleScale.Demo.Tests` passed 1/1 in Unity Edit Mode. `BuildWindowsPlayer.Build` produced the Windows x64 Player (94,794,304 bytes). Grid and brute query timers include clearing and filling the same-sized per-center row-presence buffers; exact row-set comparison runs after both timers stop. The snapshot is created from `CreateScenario` and no simulation Tick is advanced. All 36 runs passed exact parity and produced 10 CSV rows (five passes for each radius), with no invalid attempts or exclusions.

Each scale directory contains the three raw run directories. Every run retains its portable command, Tick-independent query CSV, summary and environment file.
