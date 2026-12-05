# BattleScale project roadmap

## Project goal

The original BattleScale proposal describes a technical portfolio project for demonstrating independent design and implementation of large-scale Unity client systems: simulation, spatial algorithms, group movement, combat, performance analysis, testing, and release engineering. Its 10,000-unit / 60 FPS figure is explicitly a challenge target, not a result to assume.

The proposal is the source of the long-term product goals. It contains both concrete acceptance criteria and future-version ideas. Later project decisions narrowed the first playable delivery to M0–M3 and explicitly deferred a general-purpose ECS, BVH, and a reusable status-effect framework. The deferred items remain visible here; they are not described as complete or silently included in the uploaded milestone.

## Current status

| Area | Current implementation | Remaining against the original proposal |
| --- | --- | --- |
| Simulation architecture | Fixed 20 Hz C# simulation, separate Unity host, dense `NativeArray<T>` columns and generation-checked handles. | Configurable 10/20/30/60 Hz clock, max catch-up policy and backlog metrics. |
| Unit storage | Purpose-built fixed-layout store, swap-back lifecycle, aligned component columns. | General archetype ECS is explicitly deferred; no dynamic composition or broad entity query framework is planned for the current version. |
| Spatial query | 2 m Uniform Grid used by local avoidance and combat; brute-force comparisons cover query correctness. | BVH build/refit and broad Grid/BVH experiments are explicitly deferred. More query scenarios and measured distributions remain. |
| Navigation and movement | Shared eight-direction A* routes, formation motion, narrow-gate serialization, ORCA local avoidance, swept collision checks, stalled recovery and destination reformation. | A* currently uses a managed `SortedSet`, not the proposal's binary heap. Path caching/request coalescing, configurable navigation resolution, richer formations and broader obstacle maps remain. The demo scene covers 110 × 76 m rather than the proposed 256 × 256 m. Current ORCA horizon is six ticks (0.3 s at 20 Hz), rather than the proposal's 1.5 s starting value. |
| Combat | Infantry and archer; target retention and reacquisition, range, cooldown, simultaneous damage, death removal and battle outcome. | Guardian unit, attack phase detail, armor, richer projectile presentation and remaining combat scenarios. |
| Status effects | None. | Slow, Bleeding and Shield plus a reusable status-effect framework are explicitly deferred. |
| Rendering and controls | Instanced mesh rendering, interpolation, squad selection and movement commands, pause/single-step, spatial debug overlay and combat/gate demos. | Free camera controls, box selection, configurable settings panel, full performance HUD, minimap, LOD and GameObject/instancing comparisons. |
| Test coverage | 43 Unity Edit Mode tests; narrow gate, collision, formation recovery, store lifecycle, query and combat regressions. | Play Mode coverage, long-duration/stress tests, CI workflow and repeatable multi-run performance regression checks. |
| Benchmarking | The fixed-population movement control is available at 1k, 5k and 10k. The initial M5 implementation adds deterministic Open Battlefield, Chokepoint, Dense Melee and Ranged Warfare workloads with behavior guards, raw Tick CSV, P50/P95/P99, Grid time, candidates, managed allocations, population, attacks and environment metadata. M5 is still in progress. | Complete and archive representative repeated runs at 1k/5k/10k; add 20k/50k stress runs, rendered frame time/FPS, native-memory and per-system timings; evaluate longer 10 s warmup, 60 s samples and five-run comparisons after workload behavior is established. Controlled AoS/SoA and serial/Jobs/Burst comparisons remain future experiments. |
| Delivery | The repository is a Unity Package Manager package with an optional battlefield sample, English README, archived test/performance evidence and a full-battle accelerated GIF. A Windows x64 Player was built locally for the reported measurements; no executable is committed to the package repository. | The proposal's narrated or captioned 90-second video, a downloadable Windows release asset, chosen repository license and complete v1.0 acceptance pass. |

The current performance report is not evidence of 10,000 units at 60 FPS. The latest 10,000-unit result is movement-only with graphics and combat disabled: Tick P95 55.17 ms on the recorded machine. That exceeds the 50 ms budget of a 20 Hz simulation step. Rendered frame time has not yet been measured at that scale.

The current scene is also deliberately smaller than the proposed 256 × 256 m world. The delivered battle is a prototype scenario and does not yet include all proposed units, status effects, camera controls, presentation LOD, or benchmark modes.

## Suggested next sequence

The next work should extend measurement and evidence before multiplying implementation paths:

1. **M4 — UPM delivery.** Keep package installation, sample import, and the clean consuming-project test path reliable.
2. **M5 — Benchmark coverage.** Finish behavior-checked Open Battlefield, Chokepoint, Dense Melee and Ranged Warfare workloads; keep fixed-population movement as the control. Archive representative repeated 1k/5k/10k runs, then add 20k/50k stress runs, rendered frame P50/P95/P99 and FPS, native-memory and per-system timings, and longer-run settings where useful. The first scenario slice does not complete M5.
3. **M6 — Profile-guided optimization.** If measured Tick or render profiles justify it, compare serial C# with Jobs, then evaluate Burst while keeping the same scenario and validating the same results. Record synchronization waits and correctness with each run.
4. **M7 — Spatial-index comparison.** Expand workload and density evidence for the Grid. Implement a contiguous BVH experiment only if real query patterns show it is worth its update/refit cost; compare both build and query time against the existing Grid and brute-force reference.
5. **M8 — Combat depth.** Revisit Guardian, status effects, and additional combat rules based on the intended portfolio demonstration. Generic status-effect infrastructure remains deferred until separately approved.
6. **M9 — Presentation and controls.** Revisit larger/configurable maps, camera controls, selection tools, HUD diagnostics, and LOD. The initial 3D sample facelift is complete; this milestone covers the remaining presentation work. Add the longer narrated/captioned video after those features stabilize.
7. **M10 — Delivery and CI.** Run the full test matrix, document measured results and known limits, select a license after checking asset redistribution rights, prepare the Windows release build and 90-second video, and verify the repository from a clean checkout. GitHub publication remains a separate decision.

Generic archetype storage, BVH, and the status-effect framework remain deferred until a later design decision. No performance number should be promoted to an acceptance claim without the workload, build, hardware, and raw results beside it.
