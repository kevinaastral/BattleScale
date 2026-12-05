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
