# Expanded 20k/50k stress samples

These bounded, headless samples extend the earlier 20k/50k Control and Open Battlefield runs with Chokepoint, Dense Melee, and Ranged Warfare at both scales. Each scenario was launched through the same Windows x64 Player benchmark entry point and passed its workload behavior guards before output was written.

| Units | Scenario | Measured ticks | Tick P50 / P95 / P99 (ms) | Behavior evidence |
| ---: | --- | ---: | ---: | --- |
| 20,000 | Chokepoint | 1,800 | 5.7677 / 6.5750 / 7.9336 | 100 distinct crossings per team; 100 routed units per team sampled in SingleFile |
| 50,000 | Chokepoint | 1,800 | 13.6724 / 16.8348 / 21.7184 | 100 distinct crossings per team; 100 routed units per team sampled in SingleFile |
| 20,000 | Dense Melee | 60 | 560.3601 / 618.9189 / 842.9938 | 515 attacks per team; 60 ongoing samples |
| 50,000 | Dense Melee | 30 | 1,822.8517 / 2,086.2199 / 2,113.3876 | 327 attacks per team; 30 ongoing samples |
| 20,000 | Ranged Warfare | 60 | 554.8260 / 641.9849 / 1,437.5422 | 743/742 archer attacks by team; 60 ongoing samples |
| 50,000 | Ranged Warfare | 30 | 1,806.7074 / 2,135.5007 / 2,241.2880 | 942 archer attacks per team; 30 ongoing samples |

The runs use Unity 6000.5.11f1, Windows x64 Player Build GUID `8f35e7b1c3344d08b4132a8cc628edd5`, and source revision `35ef734017096429de8e9fe80e9cbf382a5ee8fc`. Rendering was disabled. Each CSV contains per-Tick samples; adjacent summary and environment files record behavior, percentiles, workload setup, build identity, and hardware.

At 20k and 50k, Chokepoint routes only 100 units per team; the rest are stationary observers used to measure the spatial index at larger configured populations. These gate samples do not represent full-population pathing. Combat samples start with both sides active and did not reach a terminal outcome during the measured window.

These are single bounded stress samples, not repeated performance estimates. Dense Melee and Ranged Warfare exceed the 50 ms Tick budget by a wide margin at these scales. They establish the tested behavior and the size of the current performance gap; they do not claim real-time 20 Hz operation at 20k or 50k. Do not compare their short windows directly with the repeated 1k/5k/10k matrix.

## Raw data

- [`chokepoint/20k-1800ticks/`](chokepoint/20k-1800ticks/)
- [`chokepoint/50k-1800ticks/`](chokepoint/50k-1800ticks/)
- [`dense-melee/20k/`](dense-melee/20k/)
- [`dense-melee/50k-30ticks/`](dense-melee/50k-30ticks/)
- [`ranged-warfare/20k/`](ranged-warfare/20k/)
- [`ranged-warfare/50k-30ticks/`](ranged-warfare/50k-30ticks/)
