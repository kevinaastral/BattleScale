# BattleScale

[![BattleScale front line in the live Unity Player](Documentation~/media/orca/cover.webp)](https://raw.githubusercontent.com/kevinaastral/BattleScale/main/Documentation~/media/orca/BattleScale-10k.mp4)

**[Watch the 30-second battle in 1080p](https://raw.githubusercontent.com/kevinaastral/BattleScale/main/Documentation~/media/orca/BattleScale-10k.mp4)** · [Performance data](Documentation~/performance/orca/README.md)

The demo opens with 5,000 units per side. At 0:12, watch a 5×5 infantry wave compress at a gate and spread out again. At 0:23, the camera follows spear thrusts, sword sweeps and arrows at the front. The video plays at real speed at 30 fps. The HUD reports the live Player frame rate.

BattleScale is a reusable Unity Package Manager package and engineering portfolio project for simulating large, player-commanded RTS armies. Its focused C# simulation core uses an ECS-inspired, fixed-layout `NativeArray<T>` store with dense rows and generation-checked local handles. It implements formation movement, shared A* routes, uniform-grid queries, ORCA local avoidance, swept collision checks, combat, and Edit Mode tests. It is a purpose-built simulation package, not a general-purpose ECS framework.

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

        // Reserve space for recruits; the default constructor fits initial units only.
        battle = new BattleSimulation(spawns, unitCapacity: 64);
        battle.TryQueueMove(0, new float2(4, 0));
    }

    private void FixedUpdate()
    {
        battle.Step();
        BattleFrame frame = battle.ReadFrame();
        long team0Kills = frame.GetKillCount(0);
        var killsThisTick = frame.KillEvents;
    }

    private void PurchaseReinforcements()
    {
        // Call after the game layer accepts a purchase. Units join squad 0 immediately.
        if (battle.TryRecruit(0, 4))
        {
            // Deduct the game's currency here.
        }
    }

    private void OnDestroy()
    {
        battle?.Dispose();
    }
}
```

`BattleSimulation.Step()` advances one fixed 0.05-second tick. `BattleFrame` borrows native storage and is valid only until the next `Step()` or `Dispose()`. See [IBattleSimulation.cs](Runtime/IBattleSimulation.cs) and the [engineering design](Documentation~/engineering-design.md) for the API and ownership rules.

Reserve unit capacity with the `unitCapacity` constructor argument to support purchases. `TryRecruit` adds units to an existing squad using that squad's kind and spacing; it returns `false` when capacity is full, the request is invalid, the battle has ended, or that squad is passing through a narrow route. `BattleFrame.KillEvents` contains kills from the latest tick, while `GetKillCount(team)` returns the cumulative total for that team.

## Optional battlefield sample

The sample starts a 5,000-versus-5,000 battle on an original low-poly 3D field. Its 45° oblique camera frames the infantry, archers, and Guardian formations; a compact HUD shows live frame, Tick, grid, and troop statistics. Units and scenery use instanced batches, generated low-poly meshes, and distance-based LOD.

The core package has no rendering or input-system dependency. To import the playable sample, first add the Input System, the built-in Screen Capture module (`com.unity.modules.screencapture`), and Universal Render Pipeline to the host project. Use a URP project template, or assign a URP Pipeline Asset under **Project Settings → Graphics** and **Project Settings → Quality**. Set **Project Settings → Player → Active Input Handling** to **Input System Package (New)** or **Both**, then select **BattleScale → Samples → Battlefield Demo → Import** in Package Manager. The sample includes the scene, controls, combat display, and benchmark entry point. If the sample is already installed, update the package, then reimport the sample to get the new scene.

Open `Assets/Samples/BattleScale/<package-version>/Battlefield Demo/Scenes/Battlefield.unity` after import. It starts with 10,000 units, 5,000 per team. Left-click selects squads; drag-box selects and Shift adds/toggles selections. Quick right-click moves, right-drag rotates, middle-drag/WASD pans, and the wheel zooms. `Space` pauses, `Period` steps while paused, `B` resets the battle, `M` toggles the minimap, `C` plays the optional 30-second camera sequence, and `F1`/`F2`/`F3` select Showcase/Profiler/Clean HUD modes. `F4` opens camera/LOD settings. Full setup details are in [the sample README](Samples~/BattlefieldDemo/README.md).

## What this repository demonstrates

- A purpose-built ECS-style store with contiguous `NativeArray<T>` columns, generation-checked local handles, and swap-back removal.
- RTS-style squad movement: keep formation in open space, weave around moving interference, queue at narrow passages, and reform at the destination.
- ORCA velocity selection, spatial-grid neighborhoods, swept collision checks, and recovery for blocked agents.
- Infantry, archer, and Guardian combat with range, cooldowns, direct armor mitigation, simultaneous damage resolution, predicted arrow landings and casualty removal. The sample replenishes 25 casualties at a time up to 5,000 per team. Battles without reinforcement lanes end when the final shots resolve.
- A visible Tick order, a narrow public substitution boundary, Edit Mode regression coverage, and archived benchmark data.

BattleScale has progressed beyond its first M0–M3 package delivery through combat, performance, and presentation work. The [roadmap](Documentation~/project-roadmap.md) separates completed evidence from remaining work, including the deferred GameObject-versus-instancing comparison and separate Windows release publication. The [reinforcement benchmark](Documentation~/performance/orca/README.md) includes raw samples and limitations. Earlier captures remain available as [an accelerated 10k battle excerpt](Documentation~/media/BattleScale-battle-demo.gif) and [a captioned project overview](Documentation~/media/BattleScale-demo-90s-captioned.gif). The 10,000-unit fixed-control result remains a movement-only measurement with rendering and combat disabled; its archived Tick P95 is 55.17 ms, above the 50 ms budget for 20 Hz. Other workload results use their own configurations and are not interchangeable with that control.

## Tests and measurements

The core package tests live in `Tests/Runtime`. To expose them from a Git dependency, add the package name to the consuming project's `Packages/manifest.json` and install Unity Test Framework:

```json
"testables": ["com.kevinaastral.battlescale"]
```

Run `BattleScale.Tests` in Unity Test Runner under Edit Mode. The package tests verify storage lifecycle, movement orders, formation recovery, passage traffic, avoidance, query results, and combat. The optional sample has a separate `BattleScale.Demo.Tests` scene-integration assembly.

Raw samples, machine details, and the archived test result are in [the performance report](Documentation~/performance/README.md). The [20k/50k repeated stress archive](Documentation~/performance/stress-repeated-2026-12-07/README.md) contains three headless Jobs C# runs for each of five scenarios at both scales. It measures Tick CPU only and makes no FPS claim; Chokepoint routes only 100 units per team, and dense combat misses the 50 ms Tick budget by a wide margin. Measurements distinguish simulated Tick time from rendered frame time; no 10,000-unit 60 FPS claim is made. The opt-in [GPU frame timing capture path](Documentation~/performance/gpu-frame-timing-2026-12-07/README.md) remains unverified because Unity Licensing Client initialization failed; no GPU measurement is claimed.

## Package layout

```text
Runtime/                         Reusable simulation API and systems
Tests/Runtime/                   Package Edit Mode tests
Samples~/BattlefieldDemo/        Optional scene, Unity host, and controls
Documentation~/                  Design, roadmap, recordings, screenshots, and benchmark evidence
package.json                     Unity Package Manager metadata
LICENSE                          MIT license for BattleScale-authored repository content
```

## License

BattleScale-authored source code, documentation, benchmark data, and original procedural sample assets are licensed under the [MIT License](LICENSE). Unity and package dependencies retain their own terms; this license does not relicense third-party software.

Author: Kevin Astral.
