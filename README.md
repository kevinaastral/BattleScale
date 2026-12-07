# BattleScale

![BattleScale oblique 3D battle from the opening formations to the result](Documentation~/media/BattleScale-battle-demo.gif)

The GIF above is a short, accelerated view of the complete battle (13.28 seconds). The captioned project overview below runs for 85.48 seconds, slows the full battle for inspection, and adds feature and performance evidence cards.

### Captioned project overview

![Captioned BattleScale project overview with slowed battle playback, system features, and benchmark limits](Documentation~/media/BattleScale-demo-90s-captioned.gif)

BattleScale is a Unity package and engineering portfolio project for large, player-commanded RTS armies. The reusable package contains a focused simulation core: a dense native unit store, formation movement, shared A* routes, a uniform spatial grid, ORCA local avoidance, swept collision checks, combat, and deterministic Edit Mode tests.

The repository itself is the Unity Package Manager package. It does not contain a Unity project, generated Library data, or project-specific rendering settings. An optional battlefield sample supplies a scene and Unity host without adding those assets to every project's imported package.

## Install from Git

Use Unity 6000.5 or later. In Unity, open **Window → Package Manager**, click **+**, choose **Add package from git URL**, and enter:

```text
https://github.com/kevinaastral/BattleScale.git#main
```

To pin a reproducible revision, replace `main` with a commit SHA. Unity's Package Manager expects `package.json` at the repository root for this URL. See the [Unity Git URL manual](https://docs.unity3d.com/Manual/upm-git.html).

The runtime package depends on Unity Collections 6.5.0 and Unity Mathematics 1.4.0. These are declared in [package.json](package.json).

## Quick start

Create a small simulation from your game's own MonoBehaviour, system, or test:

```csharp
using BattleScale.Simulation;
using Unity.Mathematics;
using UnityEngine;

public sealed class BattleScaleQuickStart : MonoBehaviour
{
    private BattleSimulation battle;

    private void Start()
    {
        var spawns = new[]
        {
            new SquadSpawn(0, new float2(-8, 0), 24, 6, 1.2f),
            new SquadSpawn(1, new float2( 8, 0), 24, 6, 1.2f)
        };

        battle = new BattleSimulation(spawns);
        battle.TryQueueMove(0, new float2(4, 0));
    }

    private void FixedUpdate()
    {
        battle.Step();
        BattleFrame frame = battle.ReadFrame();
        // Read positions and squad state during this phase.
    }

    private void OnDestroy()
    {
        battle?.Dispose();
    }
}
```

`BattleSimulation.Step()` advances one fixed 0.05-second tick. `BattleFrame` borrows native storage and is valid only until the next `Step()` or `Dispose()`. See [IBattleSimulation.cs](Runtime/IBattleSimulation.cs) and the [engineering design](Documentation~/engineering-design.md) for the API and ownership rules.

## Optional battlefield sample

The sample stages a battle between two 500-unit armies on an original low-poly 3D field. An oblique perspective camera shows the infantry and archers in the foreground and the formations behind them. The sample draws units in instanced batches using meshes generated in C#.

The core package has no rendering or input-system dependency. To import the playable sample, first add the Input System, the built-in Screen Capture module (`com.unity.modules.screencapture`), and Universal Render Pipeline to the host project. Use a URP project template, or assign a URP Pipeline Asset under **Project Settings → Graphics** and **Project Settings → Quality**. Set **Project Settings → Player → Active Input Handling** to **Input System Package (New)** or **Both**, then select **BattleScale → Samples → Battlefield Demo → Import** in Package Manager. The sample includes the scene, controls, combat display, and benchmark entry point. If the sample is already installed, update the package, then reimport the sample to get the new scene.

Open `Assets/Samples/BattleScale/<package-version>/Battlefield Demo/Scenes/Battlefield.unity` after import. Left-click selects and drag-box selects squads; Shift adds/toggles a selection. Quick right-click moves, right-drag rotates, middle-drag/WASD pans, and the wheel zooms. Space pauses, Period steps, `B` starts battle, `G` starts the gate scenario, `F2` opens the camera/LOD settings, `F3` toggles the CPU-oriented performance HUD, and `M` toggles the minimap. Full setup details are in [the sample README](Samples~/BattlefieldDemo/README.md).

## What this repository demonstrates

- A purpose-built ECS-style store with contiguous `NativeArray<T>` columns, generation-checked local handles, and swap-back removal.
- RTS-style squad movement: keep formation in open space, weave around moving interference, queue at narrow passages, and reform at the destination.
- ORCA velocity selection, spatial-grid neighborhoods, swept collision checks, and recovery for blocked agents.
- Infantry, archer, and Guardian combat with range, cooldowns, direct armor mitigation, same-tick damage, casualty removal, and a battle outcome.
- A visible Tick order, a narrow public substitution boundary, Edit Mode regression coverage, and archived benchmark data.

BattleScale has progressed beyond its first M0–M3 package delivery through M9 combat, performance, and presentation work. The [roadmap](Documentation~/project-roadmap.md) separates completed evidence from remaining work: the deferred GameObject-versus-instancing comparison, Unity license setup and a successful remote CI run, and the separate Windows release publication. This README includes both a 13.28-second full-battle GIF and an 85.48-second captioned project overview. The latest remote workflow run reached GameCI license activation but could not run Unity tests or build the Player because license secrets were empty. The workflow now pins GameCI CLI v0.1.77 and uses the documented coverage environment setting; the remote tests have not passed yet. The 10,000-unit fixed-control result remains a movement-only measurement with rendering and combat disabled; its archived Tick P95 is 55.17 ms, above the 50 ms budget for 20 Hz. Other workload results use their own configurations and are not interchangeable with that control.

## Tests and measurements

The core package tests live in `Tests/Runtime`. To expose them from a Git dependency, add the package name to the consuming project's `Packages/manifest.json` and install Unity Test Framework:

```json
"testables": ["com.kevinaastral.battlescale"]
```

Run `BattleScale.Tests` in Unity Test Runner under Edit Mode. The package tests verify storage lifecycle, movement orders, formation recovery, passage traffic, avoidance, query results, and combat. The optional sample has a separate `BattleScale.Demo.Tests` scene-integration assembly.

Raw samples, machine details, and the archived test result are in [the performance report](Documentation~/performance/README.md). The [20k/50k repeated stress archive](Documentation~/performance/stress-repeated-2026-12-07/README.md) contains three headless Jobs C# runs for each of five scenarios at both scales. It measures Tick CPU only and makes no FPS claim; Chokepoint routes only 100 units per team, and dense combat misses the 50 ms Tick budget by a wide margin. Measurements distinguish simulated Tick time from rendered frame time; no 10,000-unit 60 FPS claim is made. The opt-in [GPU frame timing capture path](Documentation~/performance/gpu-frame-timing-2026-12-07/README.md) remains unverified because Unity Licensing Client initialization failed; no GPU measurement is claimed. The [CI and release guide](Documentation~/ci-release.md) explains the consuming-project GitHub Actions workflow, local reproduction, artifact downloads, and remaining release decisions.

## Package layout

```text
Runtime/                         Reusable simulation API and systems
Tests/Runtime/                   Package Edit Mode tests
Samples~/BattlefieldDemo/        Optional scene, Unity host, and controls
Documentation~/                  Design, roadmap, GIF, and benchmark evidence
package.json                     Unity Package Manager metadata
LICENSE                          MIT license for BattleScale-authored repository content
```

## License

BattleScale-authored source code, documentation, benchmark data, and original procedural sample assets are licensed under the [MIT License](LICENSE). Unity and package dependencies retain their own terms; this license does not relicense third-party software.

Author: Kevin Astral.
