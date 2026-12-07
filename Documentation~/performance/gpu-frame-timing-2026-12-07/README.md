# GPU Frame Timing Capture

This opt-in path adds Unity Frame Timing Manager samples to the existing headful rendered benchmark. It keeps the benchmark's wall-clock frame intervals, `BattleHost.LateUpdate` CPU time, simulation Tick durations, focus, and workload guards unchanged. Unity's CPU and GPU frame-time fields are stored in a separate `.frame-timings.csv` keyed by `FrameStartTimestamp`, because completed timing rows may arrive later and do not align with the Update CSV by row number.

## Capture requirements

- Unity 6000.5.11f1 Player with Frame Timing Stats enabled.
- A platform that supports Unity dynamic resolution and D3D12 for this capture path.
- A visible 1280×720 Player run, VSync off, 10 second warmup, 60 second capture, and 10,000 Open Battlefield units.
- `-benchGpuTiming`; use `-benchRenderOnly` for the frozen-snapshot pair.

Build the Windows Player through `BattleScale.Editor.BuildWindowsPlayer.Build` with `-buildEnableFrameTimingStats`. The script temporarily enables `PlayerSettings.enableFrameTimingStats` for that build, then restores the prior Editor setting. Runtime capture is separately opt-in; ordinary rendered benchmark runs keep their prior output schema. Pass Unity Player's Windows-only `-force-d3d12` argument so the benchmark's graphics-API guard can verify the intended backend.

Portable run template (use a fresh output folder for every run):

```powershell
BattleScale.exe -force-d3d12 -benchRendered -benchGpuTiming -benchUnits 10000 -benchWarmupSeconds 10 -benchSampleSeconds 60 -benchWidth 1280 -benchHeight 720 -benchVSync 0 -benchTargetFps 60 -benchOutput <fresh-output-directory>
```

Add `-benchRenderOnly` for the frozen snapshot. The intended evidence matrix is three simulation-plus-render runs and three frozen render-only runs, using the same Player build and configuration.

## Interpretation

`FrameMilliseconds` measures wall time between `Update` starts. `LateUpdateCpuMilliseconds` measures host-side transform preparation and render-command submission on the CPU. `StepMilliseconds` measures the simulation Tick. Frame Timing Manager adds CPU frame, main-thread, render-thread, present-wait, and GPU frame values. These are separate measurements; do not add them as if they were disjoint portions of one total. GPU values are written only when positive and finite. Zero/invalid GPU values remain blank and receive a missing or unsupported status; summaries use `n/a` if there are no valid samples. Empty polls and duplicate/old reads are counted, and the raw frame timestamp is retained. Polling Frame Timing Manager is part of this opt-in capture and can add instrumentation overhead, so compare runs made with the same setting and build.

The requested wall-clock window is `[warmup, warmup + sample)`. The timing lower bound is the latest completed `FrameStartTimestamp` seen at the first Update at or after warmup. The exclusive upper bound is fixed to the latest completed timestamp observed by an Update before the first Update at or after sample end. Once that bound is fixed, the benchmark continues polling for up to one second to drain delayed results, but accepts only timestamps at or below the bound. Because Unity returns completed timings asynchronously, the timing rows can cover slightly less than the requested wall-clock duration; `RetrievedElapsedSeconds` may be in the one-second drain period. `FrameStartTimestamp` determines eligibility, so no frame that starts after the fixed upper bound enters the sample.

## Validation state

Implementation and benchmark source fingerprint are recorded in the repository diff. Runtime/build verification and the six-run capture are currently **unverified**: the Unity 6000.5.11f1 Editor failed to initialize its Licensing Client while opening an isolated consumer (`Licensing initialization failed after 74.84s`); no test XML or Player build was produced by that attempt. The failed logs remain under the ignored `Builds/M10-CI-Validation/` area. No GPU timing or FPS conclusion is claimed until a stats-enabled Player is built and all six runs complete with valid focus and 1280×720 metadata.

Source SHA-256 at this handoff:

- `RenderedBattleScaleBenchmark.cs`: `7A473E116DD0E06E28F389CCC693A5BF0C4591E5D48F0127BF24FC0E6D9AC0BE`
- `BuildWindowsPlayer.cs`: `7785986F2791A8D039977877552195D6A61AC49C5975FFC760D6AF6D9292AA10`

The GPU timing summary preserves the specific general-support failure (Frame Timing Stats disabled, dynamic resolution unsupported, or non-D3D12 graphics API). It reports `unsupported-gpu-timer-frequency` only when general timing is supported but the GPU timer frequency is zero.

## Unity references

- [FrameTimingManager](https://docs.unity3d.com/6000.0/ScriptReference/FrameTimingManager.html): Frame Timing Stats must be enabled for non-Development Players; capture depends on platform dynamic-resolution support; completed timings are retrieved through `GetLatestTimings`.
- [PlayerSettings.enableFrameTimingStats](https://docs.unity3d.com/6000.0/ScriptReference/PlayerSettings-enableFrameTimingStats.html): enables CPU and GPU frame timing stats for a Player.
- [FrameTiming](https://docs.unity3d.com/6000.0/ScriptReference/FrameTiming.html): timing properties and frame timestamps; zero GPU time can be indeterminate and is not treated as a measurement.
- [Standalone Player command-line arguments](https://docs.unity.cn/6000.4/Documentation/Manual/PlayerCommandLineArguments.html): documents `-force-d3d12` for Windows Players.
