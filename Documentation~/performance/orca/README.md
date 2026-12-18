# Reinforcements at 10,000 units

Unity 6000.5.11f1, Windows Player, 1920×1080, D3D12, i5-12600KF and Radeon RX 7800 XT. The rendered benchmark uses a fixed camera, a 10-second warmup and a 30-second sample. VSync and the frame cap are disabled.

| Metric | Initial reinforcement build | Final build |
| --- | ---: | ---: |
| Tick P95 (ms) | 51.07 | 13.90 |
| Frame time P95 (ms) | 52.04 | 15.35 |
| LateUpdate P95 (ms) | 2.34 | 3.09 |
| Frames focused | 214 / 1,227 | 6,634 / 6,634 |

The initial window lost focus, so the frame and Tick differences include that limitation. The final run averaged 221.1 FPS with all 600 simulation ticks completed. Frame time P95 exceeds the 8.33 ms budget for sustained 120 FPS. Unity allocated memory P95 was 166.73 MB. The managed Tick allocation P95 was 0 bytes.

The final build distributes waves across four lanes per side and runs sequential stalled-unit recovery in Burst. At Tick 480 with the cinematic camera and capture enabled, the managed recovery build took 15.13 ms in recovery. The final build took 3.47 ms at that Tick. These are individual Tick measurements. Near-camera spear and sword movement is driven by the actual melee attacks.

By Tick 600 the capture logged 2,750 arrivals, 2,470 units past a gate and 9,975 living units. The demo targets 5,000 living units per side and replenishes in batches of 25. A partial wave or occupied spawn area can temporarily leave troops below the cap.

[Initial raw data](initial/) · [Final raw data](final/) · [Capture diagnostics](capture.log.txt) · [Video](../../media/orca/BattleScale-10k.mp4)
