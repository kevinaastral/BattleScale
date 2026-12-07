# Render isolation sample — 2026-12-07

This paired headful Player sample compares simulation-plus-rendering against a frozen 10,000-unit snapshot. It isolates host CPU work measured in `BattleHost.LateUpdate`; it does not measure GPU execution. Both Players were launched with `Start-Process -WindowStyle Hidden` to leave the user's desktop foreground untouched. The benchmark reports `Application.isFocused=true` for all sampled frames in both runs, but each mode was captured once; frame rates are observations from this setup, not repeated performance claims.

## Results

Unity 6000.5.11f1, Windows 11 10.0.26300, Intel Core i5-12600KF (16 logical processors), 32,581 MB RAM, AMD Radeon RX 7800 XT / Direct3D 12. Both runs used 1280×720, VSync off, target 60 FPS, 10 s warmup and 60 s sample.

| Mode | Frames / Ticks | Focused | Frame P50 / P95 / P99 (ms) | LateUpdate CPU P50 / P95 / P99 (ms) | Simulation Tick P50 / P95 / P99 (ms) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Frozen render-only | 3,599 / 0 | 3,599 of 3,599 | 16.6680 / 16.8238 / 17.0672 | 2.7718 / 5.3162 / 7.1266 | n/a |
| Simulation + rendering | 261 / 1,046 | 261 of 261 | 230.2524 / 236.8441 / 241.7450 | 1.5872 / 2.1197 / 2.5415 | 56.9517 / 59.8727 / 62.2113 |

The ordinary run completed exactly four simulation ticks in every sampled frame. Its frame P50 is close to four measured Tick P50s plus a small host/render remainder, while LateUpdate CPU P50 remained 1.59 ms. This points to simulation Tick cost as the primary CPU-side contributor to low frame rate at this population in this workload. The render-only run held the requested 60 FPS cap and shows LateUpdate CPU work at 2.77 ms P50. These numbers do not establish GPU cost, rendering scalability beyond this setup, or a stable repeated 10k frame-rate result.

## Files

- The initial stale-sample attempt was rejected: its Player did not recognize render-only mode and still ran four Ticks per frame. Its local diagnostic logs are not part of this archive.
- `render-only-10k/run-02/` — 1 s / 1k mode and schema smoke check, zero Ticks. Not a 10k timing result.
- `render-only-10k/run-03/` — valid 10k frozen render-only sample.
- `simulation-render-10k/run-01/` — matched ordinary 10k simulation-plus-rendering sample.

Each valid run contains raw frame/Tick CSV, summary, environment, and `command.txt` provenance. Process logs that echoed machine-local output paths were omitted from the archive. The 10k render-only Tick CSV contains only its header because `Simulation.Step()` was skipped throughout.

## Build provenance

The consumer project manifest resolved `com.kevinaastral.battlescale` to the Integration checkout. Unity Package Manager had copied the sample into `Assets/Samples/BattleScale/0.1.0/Battlefield Demo`; that imported sample was stale at the first attempted run. I copied only `BattleHost.cs` and `RenderedBattleScaleBenchmark.cs` from the package sample into the consumer's imported sample. Their SHA-256 hashes matched the package source before building. The successful hidden Editor build compiled and copied `BattleScale.UnityHost.dll` into `Library/ScriptAssemblies` and `Library/Bee/PlayerScriptAssemblies`, then produced the Player below.

- Unity build log and Player are local validation artifacts and are not included in the repository.
- Build GUID: `4622896f5eb642f888dfa731c82f0c61`
- Build command: `Unity.exe -batchmode -quit -projectPath <consumer-project> -executeMethod BattleScale.Editor.BuildWindowsPlayer.Build -logFile <build-log>` with `BATTLESCALE_PLAYER_OUTPUT` set to the Player path.
