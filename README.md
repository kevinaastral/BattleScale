# BattleScale

BattleScale is a small real-time strategy combat simulation built to demonstrate the engineering behind large crowds of player-commanded units. It pairs a dense, native-backed entity store with fixed-step C# systems and a Unity presentation layer.

![BattleScale battle demo](docs/media/BattleScale-battle-demo.gif)

## What is included

- A generational `EntityId` and dense component columns backed by `NativeArray<T>`. Deletion uses swap-back while keeping every component column aligned.
- Player-commanded squad formations, shared eight-direction A* routes, queued single-file passage through narrow gates, local avoidance, continuous collision checks, and formation restoration at the destination.
- A 2 m uniform grid used for spatial queries, with a brute-force reference in tests.
- Infantry and archers, target acquisition, range and cooldown rules, same-tick damage resolution, unit cleanup, and a winnable battle.
- One simulation entry point for Unity, Edit Mode tests, and the no-render benchmark.

## Run the demo

Open the project with the Unity version in `ProjectSettings/ProjectVersion.txt` (6000.5.11f1), open `Assets/Scenes/Battlefield.unity`, and press Play. The default scene shows 1,000 units in formations.

The Windows x64 player produced for this demo is `Builds/Windows/BattleScale.exe`. It is generated locally and excluded from Git; rebuild it from Unity with **BattleScale.Editor.BuildWindowsPlayer.Build**. Set `BATTLESCALE_PLAYER_OUTPUT` to choose an output path. The build uses the Battlefield scene and LZ4HC compression.

### Controls

| Input | Action |
| --- | --- |
| Left-click | Select a squad |
| Shift + left-click | Add or remove a second squad |
| Right-click | Move the selected squad(s) |
| Space | Pause or resume |
| `.` while paused | Advance one simulation tick |
| N | Toggle neighborhood-query debug view |
| G | Reset to the narrow-gate movement demo |
| B | Start the open-field battle demo |

The G scenario sends two opposing formations through a narrow gate. The B scenario starts ten formations (1,000 infantry and archers) in combat.

## Tests

Run the Edit Mode suite using the editor version pinned by the project:

```powershell
New-Item -ItemType Directory -Force Logs | Out-Null
$unity = '<path to Unity 6000.5.11f1>\Editor\Unity.exe'
& $unity -batchmode -nographics -projectPath (Get-Location).Path `
  -runTests -testPlatform EditMode -assemblyNames BattleScale.Tests `
  -testResults (Join-Path (Get-Location).Path 'Logs/EditMode-results.xml')
```

For a Windows build, set `BATTLESCALE_PLAYER_OUTPUT` if desired, then run:

```powershell
$env:BATTLESCALE_PLAYER_OUTPUT = Join-Path (Get-Location).Path 'Builds/Windows/BattleScale.exe'
& $unity -batchmode -quit -projectPath (Get-Location).Path `
  -executeMethod BattleScale.Editor.BuildWindowsPlayer.Build
```

## Performance reproduction

Run the Windows player without graphics. This uses the same `BattleSimulation.Step()` implementation as the interactive scene. The checked-in raw CSV, summary, environment, and build GUID are under [`docs/performance`](docs/performance/README.md).

```powershell
& '.\Builds\Windows\BattleScale.exe' -batchmode -nographics `
  -benchUnits 1000,5000,10000 -benchWarmup 100 -benchTicks 300 `
  -benchOutput (Join-Path (Get-Location).Path 'Performance')
```

The measurement scene keeps both teams alive, alternates their lateral movement order every 100 ticks, warms up for 100 ticks, then records 300 ticks. It has no rendering or combat. Results are specific to the recorded hardware and build; see the report for the 10,000-unit tick-time limitation.

## License

No code or asset license has been declared. A public GitHub repository would not by itself grant permission to reuse its contents.
