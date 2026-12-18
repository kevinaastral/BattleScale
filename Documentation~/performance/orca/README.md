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

## Cinematic rendering follow-up

The first published video showed about 151–166 FPS in the front-line close-up. The revised renderer combines wall sections and coping into one static mesh and skips off-screen unit and arrow draws. The camera path, combat, replenishment and melee animation are unchanged. Both recordings use 1920×1080 at 30 fps with window capture and software H.264 encoding. The original recording provides HUD readings at nearby shots. The logs below give the revised HUD readings by simulation tick.

| Camera moment | Revised with capture | Revised without capture | Living / submitted at sample |
| --- | ---: | ---: | ---: |
| Gate at 12 s | 402.0 FPS | 496.6 FPS | 9,996 / 720 |
| Front line at 24 s | 249.8 FPS | 300.6 FPS | 9,969 / 5,472 |
| Front line at 25 s | 245.4 FPS | 340.8 FPS | 9,969 / 4,814 |
| Front line at 26 s | 291.2 FPS | 352.6 FPS | 9,974 / 4,429 |

FPS is the in-game HUD's roughly 0.5-second average at each sample. These readings do not establish whole-run frame time percentiles. The fixed-camera table above applies to the first published build.

[With capture](cinematic-recording.txt) · [Without capture](cinematic-unrecorded.txt)
