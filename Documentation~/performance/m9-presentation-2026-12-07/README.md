# M9 presentation and controls

M9 extends the sample host while leaving the simulation API and BattleScale core unchanged. The battlefield keeps its oblique perspective camera and instanced unit rendering.

- **Camera:** middle-drag or WASD pans; right-drag rotates; a short right-click remains a move command; the wheel zooms. Camera target, pitch, and zoom are clamped.
- **Selection:** a click selects a squad. A drag box tests overlap with each squad's projected member AABB. Shift adds or toggles selected squads. Move orders preserve the relative layout of selections larger than two squads.
- **Settings:** F2 opens controls for pan speed, minimap visibility, and the LOD distance threshold.
- **Performance HUD:** F3 shows frame interval/FPS, latest Tick CPU time, candidates, target searches, and active units. Frame interval includes rendering/presentation waits; GPU execution time is not measured.
- **Minimap:** M toggles a map view with map bounds, walls, team squad markers, selection, and the camera footprint.
- **LOD:** near units keep their full kind-specific procedural meshes. Beyond the configurable distance, units use a simpler team-colored instanced mesh. The path selects by squared distance and adds no per-unit GameObjects.

The GameObject-versus-instancing comparison is deferred. Two paired M9 10k Open Battlefield smoke runs from the same Player are archived below. They validate the run path and report host CPU drawing preparation/submission separately from simulation; they do not compare LOD against an earlier rendering path or establish a repeated performance estimate.

| Run | Status | Frames / Ticks | Focus | Frame P50/P95/P99 ms | LateUpdate CPU P50/P95/P99 ms | Tick CPU P50/P95/P99 ms |
| --- | --- | ---: | ---: | --- | --- | --- |
| `rendered-10k-smoke/` | Excluded: actual window 3440×1440, not requested 1280×720 | 554 / 200 | 554 / 554 | 16.6978 / 20.9758 / 24.1786 | 1.8280 / 2.0736 / 2.6556 | 17.7659 / 20.3134 / 22.4198 |
| `rendered-10k-smoke-02/` | Valid one-off smoke | 559 / 200 | 559 / 559 | 16.7016 / 20.9050 / 22.2550 | 1.8048 / 2.5155 / 2.8242 | 17.7402 / 19.7689 / 21.6659 |
| `render-only-10k/` | Valid paired frozen-snapshot smoke | 600 / 0 | 600 / 600 | 16.6669 / 16.6927 / 16.7236 | 2.2913 / 3.8285 / 4.7496 | n/a |

Both valid runs used Unity 6000.5.11f1, Windows 11, Intel Core i5-12600KF, AMD Radeon RX 7800 XT / Direct3D 12, 1280×720, VSync off, requested 60 FPS, 2 s warmup, and 10 s capture. Run 02 completed the Open Battlefield movement guard and recorded zero managed bytes per Tick. Render-only kept the frozen 10k snapshot, skipped all simulation Ticks, and continued the same instanced drawing path. Its `LateUpdate` CPU P50 was 2.2913 ms versus 1.8048 ms for the paired simulation-plus-rendering sample; this one-run difference is within setup/workload variation and is not evidence of an optimization regression or improvement. Neither run measures GPU execution. The source revision field in raw environments is `unspecified`; build GUID is `8793d04bc5d64e22816c6ec1690dc27b`. The aggregate SHA-256 of the 21 C# files under `Runtime/` and `Samples~/BattlefieldDemo/Runtime/` at build/run time is `9f7da28b73f87da6b117c9946dc7bf4357c0f07bd938f67144dbb3f37d77d18b`. The imported and package `BattleHost.cs` SHA-256 matched: `59ccbe80777e0bcc5c018f1cea86616a49f7ea5ef954e48df1d6e27ae1a1ca07`.

`LateUpdateCpuMilliseconds` measures main-thread transform preparation and render-command submission; it does not measure GPU execution. The 10k headless/CPU numbers are scenario-specific and do not establish 10k/60-FPS performance. For a historical paired CPU baseline from M6 (different source and one run), see [render isolation](../render-isolation-2026-12-07/README.md); it reported 2.7718 ms render-only LateUpdate CPU P50 and 56.9517 ms simulation Tick P50. Do not interpret that cross-source comparison as an M9 improvement measurement.

## Reproduction

Use the command in each run directory with a fresh output folder. `rendered-10k-smoke-02/command.txt` includes explicit Unity window-size flags; preserve focus and verify actual resolution and `Focused sampled frames` in the outputs. The first run is retained as an excluded attempt because the Player ignored the requested size without those flags.

## Validation

- Core Edit Mode suite: 57/57 passed (`M9-core-tests-final.xml`).
- Demo Edit Mode suite: 2/2 passed (`M9-demo-tests-06.xml`): movement/pause/gate behavior and camera, drag selection, settings/HUD/minimap state, and LOD mesh selection.
- Fresh Windows x64 Player build: Unity 6000.5.11f1 reported success; Build GUID `8793d04bc5d64e22816c6ec1690dc27b`.
- The focused 10k Player smoke reached the normal completion summary with matching 1280×720 resolution and full focus.
