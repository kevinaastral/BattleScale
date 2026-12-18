# Arrow arrival in the 10,000-unit demo

Unity 6000.5.11f1 Windows Player, Direct3D 12, i5-12600KF and RX 7800 XT. Both players ran at 1920×1080 with VSync off, no frame cap, a 10 s warmup and a 30 s sample. Both stayed focused throughout 600 simulation ticks. The camera targeted the origin at yaw 8.95°, pitch 27.95° and distance 180 m.

The [baseline](baseline/BattleScale-RenderedBattleDemo-10000.summary.txt) applied damage when firing. The [updated build](performance/BattleScale-RenderedBattleDemo-10000.summary.txt) predicts the landing point and resolves damage 20 ticks later. The starting deployment is identical. Each build was sampled once.

| Metric | Before | After |
| --- | ---: | ---: |
| Average FPS | 344.70 | 282.17 |
| Frame P95 (ms) | 13.2672 | 18.0793 |
| Tick P95 (ms) | 16.9589 | 18.5394 |
| LateUpdate CPU P95 (ms) | 1.6612 | 1.7913 |
| Unity allocated P95 (decimal MB) | 160.88 | 161.40 |
| Managed bytes per Tick P95 | 0 | 0 |
| Average living units | 6,416 | 7,710 |
| Attacks recorded | 34,191 | 43,567 |

Average FPS dropped 18.1%, outside the 5% budget. Delayed hits and misses changed how long troops lived. This comparison includes a 20.2% higher average active population. Whole-frame GC and draw call counters were unavailable. The previous and current raw CSV files are in the linked directories.

## Tick P95 grouped by surviving troops

Nearest-rank percentiles from the Tick CSV files. Differences in formation density, attacks and sample sizes remain. These figures cannot isolate the cost of one query.

| Living units | Before (ms) | After (ms) | Samples before / after |
| --- | ---: | ---: | ---: |
| 6,500–6,999 | 16.78 | 16.77 | 55 / 107 |
| 7,000–7,499 | 17.15 | 16.98 | 62 / 108 |
| 7,500–7,999 | 16.86 | 17.78 | 55 / 100 |
| 8,000–8,499 | 17.96 | 18.82 | 61 / 102 |

For a lower rendering budget reduce the mesh LOD distance in F4. Tick spikes need separate profiling of movement, target selection and arrival queries. Frame P95 exceeds the 8.33 ms budget for sustained 120 FPS.

[Formation diagnostics](formation.txt) record 4,000 archers moving by 1 s, first launches at 1.10 s and 954 arrows in flight at 6 s.

```powershell
.\BattleScale.exe -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -benchRendered -benchBattleDemo -benchmark-camera-baseline -benchUnits 10000 -benchWarmupSeconds 10 -benchSampleSeconds 30 -benchWidth 1920 -benchHeight 1080 -benchVSync 0 -benchTargetFps -1 -benchOutput .\run
```
