# Battlefield Demo sample

This optional sample shows one way to host BattleScale's simulation in a Unity scene. It is not required by the core package.

## Requirements

- Unity 6000.5 or later
- Unity Input System
- Universal Render Pipeline

Install the Input System and Universal Render Pipeline packages in the host project before importing this sample. Use a URP project template, or assign a URP Pipeline Asset in **Project Settings → Graphics** and **Project Settings → Quality**. Set **Project Settings → Player → Active Input Handling** to **Input System Package (New)** or **Both**. Also ensure the host project has Unity Test Framework installed if you want to run the sample's scene integration tests. In Package Manager, select **BattleScale → Samples → Battlefield Demo → Import**. Unity imports it under `Assets/Samples/BattleScale/<package-version>/Battlefield Demo/`.

Open `Scenes/Battlefield.unity` from the imported sample and press Play. The scene starts with two 500-unit teams. Use left-click to select, Shift+left-click to add a second squad, right-click to move, Space to pause, and Period to advance one tick while paused. Press `B` for the open battle or `G` for the narrow-gate scenario.

The battlefield uses a low, wide perspective camera at a side-front oblique angle, with the horizon and distant field visible behind the armies. Infantry carry shields and spears; archers have a tall bow silhouette. Units are procedural low-poly meshes drawn in team-colored instanced batches, with a distant tree line and a crenellated gate wall. The sample needs no third-party art assets.

The host reads and displays simulation frames; all movement, avoidance, collision, and combat rules remain in the package's `BattleScale.Simulation` assembly. The sample benchmark uses the same `BattleSimulation.Step()` entry point.

## Headless benchmarks

Build the sample's Windows Player from the consuming project's Editor with `BattleScale.Editor.BuildWindowsPlayer.Build`, then run it with `-batchmode -nographics`. The legacy fixed-population movement control remains available with its original command and output naming:

```powershell
BattleScale.exe -batchmode -nographics -benchUnits 1000,5000,10000 -benchWarmup 200 -benchTicks 1000 -benchOutput <output-directory>
```

Choose a named workload with `-benchScenario open-battlefield`, `chokepoint`, `dense-melee`, or `ranged-warfare`. Each writes scenario-specific CSV, summary, and environment files. For example:

```powershell
BattleScale.exe -batchmode -nographics -benchScenario ranged-warfare -benchUnits 1000 -benchWarmup 0 -benchTicks 300 -benchOutput <output-directory>
```

The Open Battlefield workload checks that both movement orders are accepted and both formations advance. Chokepoint routes up to 100 units per team through the tested gate; remaining units are labeled off-lane observers. It records SingleFile and Reforming samples, routed counts, and distinct team-specific crossings in the measured window. Dense Melee and Ranged Warfare start the corresponding infantry or archer combat, record attacks by team and unit kind, living populations and outcome, and reject windows dominated by post-victory ticks. Keep combat warmup at zero when the purpose is to retain the engagement window.

The CSV stores each raw Tick duration, Grid build duration, query candidate count, calling-thread managed bytes, alive totals and per-team counts, attacks, outcome, and movement-specific counters. The summary reports nearest-rank P50/P95/P99. The environment file records Unity/build identity, source revision (set `BATTLESCALE_SOURCE_REVISION`), OS, CPU, RAM, graphics-device state, and scenario configuration. These measurements cover simulation Tick time; they do not measure rendered frame time. Capture 1k behavior successfully before increasing population or treating stress runs as representative results.

Use a fresh output directory for each invocation. A nonzero exit means a workload guard failed; discard pre-existing or partial files in a reused output directory rather than treating them as evidence from that invocation.
