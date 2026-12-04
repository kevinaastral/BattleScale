# BattleScale

![BattleScale battle demo — full battle shown at 4× simulation speed](docs/media/BattleScale-battle-demo.gif)

BattleScale is a portfolio project about the engineering behind large, player-commanded RTS armies. Its purpose is to show how a Unity game client can represent, move, query, and fight with large groups of units without making each unit a GameObject or a `MonoBehaviour`. It is a playable battle simulation plus a test and benchmark harness that exercise the same simulation code.

The repository demonstrates how to keep thousands of units in compact native-backed data, process them at a fixed simulation rate, move armies as formations, resolve local crowd interactions, and finish a deterministic battle. The scene makes those systems visible and lets a reader issue commands, pause the simulation, and inspect spatial queries.

### Current scope

The current branch completes the focused **M0–M3 prototype**: a 1,000-unit scene, formation movement, narrow-gate traffic, local collision avoidance, a basic two-unit-type battle, tests, and an initial performance report. **This does not complete the original BattleScale project proposal or its v1.0 acceptance list.** That proposal also describes larger performance studies, additional combat and presentation features, and later parallel and spatial-index experiments. See the [project roadmap](docs/project-roadmap.md) for a requirement-by-requirement status and a suggested next sequence.

This is not a complete commercial RTS or a general-purpose ECS framework. Some proposed items were explicitly deferred in the approved prototype scope, including archetype-style generic ECS, BVH, and a reusable buff framework. Other proposal items remain future work rather than being silently treated as done.

## What the project demonstrates

- **Dense entity storage:** one row per live unit across aligned `NativeArray<T>` component columns, stable generational `EntityId` handles, and swap-back removal.
- **RTS formation movement:** command a squad as one formation on clear routes; route around static geometry; break formation when its members need independent avoidance; serialize squads at a narrow gate; reform at the destination.
- **Local crowd avoidance:** a 2D ORCA velocity solver using a 2 m uniform grid, up to 16 nearest neighbors, and a six-tick prediction horizon (0.3 s at the current 20 Hz step).
- **Collision safety:** swept-circle checks for unit motion and wall clearance so planned movement does not tunnel through agents or static obstacles.
- **Combat:** infantry and archers acquire targets, close to their effective range, observe cooldowns, deal simultaneous same-tick damage, and produce a terminal win, loss, or draw state.
- **One simulation entry point:** the Unity host, Edit Mode tests, and no-render performance runner all advance the same `BattleSimulation.Step()` code.

## Demo

The GIF above shows a complete battle, recorded with simulation running at 4× speed so the opening formations, first contact, casualties, and final outcome fit in one clip. It is captured from the Windows Player, not assembled from a mockup. It starts with 500 units on each side at Tick 0 and ends with the HUD showing Red wins (16 survivors). It is a compact overview; the original proposal's narrated or captioned 90-second portfolio video remains future work.

To record a new accelerated sequence from the local Windows Player:

```powershell
& '.\Builds\Windows\BattleScale.exe' -screen-width 1280 -screen-height 720 `
  -screen-fullscreen 0 -recordBattle -recordSeconds 12 -recordSpeed 4 `
  -recordFrames (Join-Path (Get-Location).Path 'Builds/BattleScale-frames')
```

The default scene starts with 1,000 units arranged in ten squads. Use **B** to start the open-field battle with infantry and archers. Use **G** to reset to the two-army narrow-gate scenario. The gate scene is useful for watching a squad preserve its shape while space allows, pass through the bottleneck in single file, then reform at its destination.

### Controls

| Input | Action |
| --- | --- |
| Left-click | Select a squad |
| Shift + left-click | Add or remove a second selected squad |
| Right-click | Issue a move order to the selected squad(s) |
| Space | Pause or resume |
| `.` while paused | Advance exactly one simulation tick |
| N | Toggle the neighborhood-query overlay |
| G | Reset to the narrow-gate movement demo |
| B | Start the open-field battle demo |

When two squads are selected, a move order gives them adjacent destinations and queues both orders into the same simulation tick. The HUD displays squad state, unit counts, and the current battle result.

## How it is structured

The project uses a purpose-built ECS-style store rather than a general ECS package:

```text
BattleHost (input, Unity rendering, HUD)
    └── IBattleSimulation
          └── BattleSimulation.Step() — explicit system order
                ├── UnitStore — native component columns and handle lifecycle
                ├── SquadPathfinder / SquadPassage — routes and gate scheduling
                ├── UnitSpatialGrid — spatial candidate queries
                ├── UnitAvoidance / OrcaVelocity — local velocity constraints
                ├── FormationRestoration — recover squad slots
                └── CombatSystem — targets, damage, deaths, and outcome
```

`UnitStore` owns native memory. Systems borrow columns while a simulation phase runs; a row is only a temporary dense index. Structural changes use an `EntityId` that is resolved again before deletion, so a swap-back cannot silently redirect an attack or stale reference to a different unit. All component columns move together when the final live row fills a removed row.

The 20 Hz tick order is visible in `BattleSimulation.Step()`:

1. Consume queued move orders and plan routes.
2. Admit a squad to a passage if the gate is available, then advance routes and formation targets.
3. Use the current spatial grid to find or retain combat targets and produce movement and attack intent.
4. Resolve preferred movement through ORCA, static-wall clearance, and swept unit-collision checks.
5. Apply all attacks for the tick, collect deaths, and remove dead units after resolving their handles.
6. Update passage ownership, restore stalled formations, rebuild the position grid, and publish the frame.

Movement commands take precedence while a squad is travelling. When it reaches its destination and restores its formation, its units can autonomously engage enemies. Damage is accumulated before removals, so opposing lethal hits in the same tick can end in a draw.

### Army and unit rules

Squads share a route and formation target while the route is clear. A blocked route is planned with eight-direction A*. Diagonal steps cannot cut through blocked orthogonal cells. If a squad cannot fit through a passage in formation, the passage scheduler grants one owner at a time and sends that squad through in single file. Other squads can approach and wait in a safe forecourt. Distinct squads can move concurrently when their paths do not conflict. On arrival, units match back to their formation slots and stop.

The dynamic unit index is a rebuilt uniform grid with 2 m cells. ORCA queries nearby candidates through the grid and uses the exact nearest 16 whenever the local search contains enough neighbors; otherwise it expands to the full ORCA query radius. The grid is also used for combat target acquisition. Grid queries are checked against a brute-force reference in tests.

| Unit | Health | Damage | Range | Cooldown | Sight |
| --- | ---: | ---: | ---: | ---: | ---: |
| Infantry | 100 | 20 | 1.4 m | 16 ticks (0.8 s) | 32 m |
| Archer | 60 | 15 | 8 m | 24 ticks (1.2 s) | 32 m |

The open-field battle starts with 500 units on each side. The army composition and stats are fixed in code to make the battle repeatable and its rules easy to test.

The original proposal specified a third Guardian unit, three status effects, a larger configurable map, adjustable simulation frequency, and more detailed combat phases. These are not part of this prototype's combat loop yet; see the roadmap before interpreting the current two-unit implementation as final feature coverage.

## Build and run

Use the Unity editor version recorded in [`ProjectSettings/ProjectVersion.txt`](ProjectSettings/ProjectVersion.txt), currently **Unity 6000.5.11f1**. Open the project, open `Assets/Scenes/Battlefield.unity`, and press Play.

To build the Windows x64 player from the Unity Editor, run the included build method. The build uses the Battlefield scene and LZ4HC compression; its default output is `Builds/Windows/BattleScale.exe`. That generated player folder is local build output and is excluded from Git.

```powershell
$unity = 'C:\Path\To\Unity\6000.5.11f1\Editor\Unity.exe' # set this to the installed editor path
$env:BATTLESCALE_PLAYER_OUTPUT = Join-Path (Get-Location).Path 'Builds/Windows/BattleScale.exe'
& $unity -batchmode -quit -projectPath (Get-Location).Path `
  -executeMethod BattleScale.Editor.BuildWindowsPlayer.Build
```

## Tests

Run the Edit Mode suite with Unity Test Runner in batch mode:

```powershell
New-Item -ItemType Directory -Force Logs | Out-Null
$unity = 'C:\Path\To\Unity\6000.5.11f1\Editor\Unity.exe' # set this to the installed editor path
& $unity -batchmode -nographics -projectPath (Get-Location).Path `
  -runTests -testPlatform EditMode -assemblyNames BattleScale.Tests `
  -testResults (Join-Path (Get-Location).Path 'Logs/EditMode-results.xml')
```

The recorded suite result is **43 passed, 0 failed, 0 skipped**. It covers entity creation, capacity and stale-handle behavior, component-column movement, grid-query equivalence, movement and formation recovery, two squads approaching a narrow gate concurrently, collision avoidance, combat ranges and cooldowns, target invalidation, simultaneous kills, and battle outcomes. The XML result is included at [`docs/performance/editmode-results.xml`](docs/performance/editmode-results.xml).

## Performance

The included runner creates two opposing formations, keeps the population fixed, and alternates lateral movement orders every 100 ticks. It warms up for 100 ticks and measures 300. The Windows Player runs with graphics disabled. The runner records raw per-tick time, grid-build time, candidates examined, and managed allocation on the same simulation entry point used by the scene.

Run it after building the Windows Player:

```powershell
& '.\Builds\Windows\BattleScale.exe' -batchmode -nographics `
  -benchUnits 1000,5000,10000 -benchWarmup 100 -benchTicks 300 `
  -benchOutput (Join-Path (Get-Location).Path 'Performance')
```

Recorded movement-only results on Windows 11 with an Intel Core i5-12600KF and 32 GB RAM:

| Units | Tick P50 | Tick P95 | Grid-build P95 | Managed bytes per tick (P95) |
| ---: | ---: | ---: | ---: | ---: |
| 1,000 | 0.25 ms | 5.78 ms | 0.13 ms | 0 |
| 5,000 | 1.18 ms | 27.51 ms | 0.69 ms | 0 |
| 10,000 | 2.51 ms | 55.17 ms | 1.41 ms | 0 |

This workload measures movement only: it has no active battle and no rendering. A 20 Hz tick has a 50 ms budget. The 10,000-unit P95 is about 5 ms above that budget on the recorded machine, so the current build does not meet a strict 20 Hz P95 target at that scale. The 5,000-unit P95 is within the budget. The full before-and-after comparison, the 1 m grid experiment, build details, and all raw CSV samples are in the [performance report](docs/performance/README.md).

The proposal's 10,000-unit / 60 FPS goal is a challenge target, not an achieved result. This repository has not yet measured rendered frame time at that scale, and the no-render Tick P95 is about 5 ms over the 50 ms step budget. It does not claim that goal is met.

## Repository layout

```text
Assets/BattleScale/Simulation/   simulation, native store, movement and combat
Assets/BattleScale/UnityHost/    scene host, controls, rendering and benchmark CLI
Assets/BattleScale/Editor/       Windows Player build entry point
Assets/BattleScale/Tests/        Unity Edit Mode tests
Assets/Scenes/Battlefield.unity  playable demonstration scene
docs/engineering-design.md       module boundaries and design decisions
docs/project-roadmap.md          original proposal coverage and remaining work
docs/performance/                benchmark report, raw data and test result
docs/media/                      recorded battle GIF shown above
```

## Scope and license

The current prototype prioritizes a complete small simulation loop and evidence over generalized infrastructure. Jobs/Burst scheduling, a buff framework, BVH, generic archetype storage, networking, and broad terrain tooling are outside this milestone. The roadmap separates explicit deferrals from remaining v1.0 requirements.

No code or asset license has been declared. Public visibility of the repository does not grant reuse rights; a license should be chosen before inviting external reuse or accepting contributions.
