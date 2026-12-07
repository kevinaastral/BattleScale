# Repeated rendered samples

These headful Windows Player runs exercise the Open Battlefield workload at 1280×720, VSync off and a requested/effective target of 60 FPS. Every run warms up for 10 seconds and captures 60 seconds. The frame interval is wall time between `BattleHost.Update` starts; simulation Tick and `LateUpdate` host CPU timings are reported separately. `LateUpdate` covers transform preparation and render-command submission, not GPU execution.

## Accepted run-level measurements

All accepted runs recorded only focused frames, both initial movement orders, and the expected full sample: 1,200 Ticks at 10k (and frame CSV Tick totals also equal 1,200). No managed bytes were allocated per Tick in the accepted 10k runs.

| Units | Run | Focused frames | Frame P50 / P95 / P99 (ms) | Tick P50 / P95 / P99 (ms) | LateUpdate CPU P50 / P95 / P99 (ms) |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 1,000 | 01 | 3,599 / 3,599 | 16.6675 / 16.7114 / 16.7886 | 6.0372 / 8.7105 / 10.7848 | not recorded by this older build |
| 1,000 | 02 | 3,600 / 3,600 | 16.6680 / 16.7208 / 16.8562 | 6.3128 / 9.1145 / 10.6047 | not recorded by this older build |
| 1,000 | 04 | 3,599 / 3,599 | 16.6683 / 16.7153 / 16.8212 | 6.3473 / 9.8123 / 11.4340 | not recorded by this older build |
| 5,000 | 01 | 2,444 / 2,444 | 16.8785 / 34.8819 / 37.0997 | 30.3165 / 33.5018 / 35.9790 | not recorded by this older build |
| 5,000 | 02 | 2,490 / 2,490 | 16.8545 / 35.0073 / 39.7490 | 29.3667 / 34.0917 / 38.8188 | not recorded by this older build |
| 5,000 | 03 | 2,503 / 2,503 | 16.7944 / 33.6603 / 35.9261 | 29.5805 / 32.4787 / 35.2004 | not recorded by this older build |
| 5,000 | 04 | 2,517 / 2,517 | 16.7786 / 33.2115 / 35.2452 | 29.4406 / 31.8881 / 34.0549 | not recorded by this older build |
| 5,000 | 05 | 2,509 / 2,509 | 16.7735 / 33.2759 / 34.8670 | 29.6095 / 31.9436 / 34.1500 | not recorded by this older build |
| 10,000 | 07 | 3,039 / 3,039 | 16.7071 / 28.4051 / 32.4805 | 21.5184 / 28.6505 / 32.9547 | 1.5162 / 1.7627 / 2.0956 |
| 10,000 | 08 | 3,052 / 3,052 | 16.7093 / 27.6453 / 32.5521 | 21.3496 / 28.3246 / 33.4749 | 1.5144 / 1.8087 / 2.1025 |
| 10,000 | 09 | 2,999 / 2,999 | 16.7093 / 29.0914 / 34.0123 | 21.8493 / 29.7245 / 33.6099 | 1.4906 / 1.8029 / 2.1239 |
| 10,000 | 10 | 3,048 / 3,048 | 16.7076 / 27.8268 / 31.8806 | 21.4231 / 28.4223 / 32.0492 | 1.5005 / 1.7467 / 2.1043 |
| 10,000 | 11 | 3,046 / 3,046 | 16.7044 / 27.4767 / 32.2467 | 21.4666 / 28.1409 / 33.3475 | 1.5136 / 1.8499 / 2.0420 |

The current-source 10k runs used Build GUID `e04e7d212a9e4a89977c11ce78118e4c` and source fingerprint `dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f`. Their environments record Windows 11 (10.0.26300), Intel Core i5-12600KF (16 logical processors), 32,581 MB RAM, and Direct3D12 / AMD Radeon RX 7800 XT. The current interactive `BattleHost` uses the internal Jobs C# motion backend. The 1k/5k rows are earlier accepted runs from Build GUID `a0d32c15bd8c4e8d9bedb4cc11fa181f` and source revision `c8b8c40e26117060922c7a7116f914d6a0bb2e9e`; do not compare them as a controlled backend comparison.

The five 10k samples recorded 2,999–3,052 focused frames during each 60-second capture, or roughly 50.0–50.9 frames per second despite the requested 60 FPS cap. Their frame P50 was near 16.7 ms, but P95 was 27.48–29.72 ms. Therefore the run set does not establish sustained 60 FPS at 10k. Tick P95 was 28.14–29.72 ms, while `LateUpdate` CPU P95 was 1.75–1.85 ms. The CPU evidence points to simulation work as the larger measured cost for this scenario; it does not isolate GPU execution or prove GPU headroom.

The 1k and 5k sets contain three and five accepted runs, respectively. The 10k set contains five accepted current-source runs: [`10k/run-07/`](10k/run-07/), [`10k/run-08/`](10k/run-08/), [`10k/run-09/`](10k/run-09/), [`10k/run-10/`](10k/run-10/), and [`10k/run-11/`](10k/run-11/). Each directory contains frame and Tick CSVs, summary, environment, Player log, and a portable command record.

## Excluded and retained earlier attempts

- `10k/run-01/` is excluded: only 30 of 258 sampled frames were focused.
- `10k/run-02/` contains only a Player startup log; no complete sample files were written. `10k/run-03/` is empty.
- `10k/run-04/` remained focused, but used the older Build GUID/source shown above; it is preserved as a legacy run and is not counted in the five-run current-source set.
- `10k/run-05/` and `10k/run-06/` preserve launch attempts with no benchmark output or Player log; they are not counted.
- Earlier 1k runs `run-03` and `run-05` lost focus and remain excluded.

## Reproduction

Set `BATTLESCALE_SOURCE_REVISION` to the source fingerprint from the final Integration build and use a fresh output directory for each run. Keep the visible Player focused for the full sample:

```powershell
$env:BATTLESCALE_SOURCE_REVISION = 'dfc6555a8ba34e0f5a9fbb6363c2048038baea7f78a4a298e5d5780b76067d1f'
BattleScale.exe -benchRendered -benchUnits 10000 -benchWarmupSeconds 10 -benchSampleSeconds 60 -benchWidth 1280 -benchHeight 720 -benchVSync 0 -benchTargetFps 60 -benchOutput <fresh-output-directory> -screen-width 1280 -screen-height 720 -screen-fullscreen 0
```

Do not add `-batchmode` or `-nographics`. Validate each sample by checking that the summary's focused-frame count equals its sampled-frame count, the Tick CSV has 1,200 rows, per-frame Tick totals also sum to 1,200, both initial orders were accepted, both teams advanced, and the environment reports the requested resolution and frame cap. Runs that fail these checks remain preserved but are excluded.

This repeated rendered sample closes the 10k focused-run gap only. It does not complete M5's broader 20k/50k workload coverage or repeated phase/native-memory evidence across acceptance scenarios. Open Battlefield is a movement-control workload, not a combat benchmark.

## Accepted raw runs

- [`1k/run-01/`](1k/run-01/), [`1k/run-02/`](1k/run-02/), [`1k/run-04/`](1k/run-04/)
- [`5k/run-01/`](5k/run-01/), [`5k/run-02/`](5k/run-02/), [`5k/run-03/`](5k/run-03/), [`5k/run-04/`](5k/run-04/), [`5k/run-05/`](5k/run-05/)
- [`10k/run-07/`](10k/run-07/), [`10k/run-08/`](10k/run-08/), [`10k/run-09/`](10k/run-09/), [`10k/run-10/`](10k/run-10/), [`10k/run-11/`](10k/run-11/)
