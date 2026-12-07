# M8 Guardian combat depth

M8 adds a concrete front-line Guardian role to the existing deterministic combat loop. Guardian stats are 180 health, 6 armor, 24 damage, 1.4 m range, and a 20-Tick cooldown. Incoming damage is reduced by the defender's armor (`max(0, raw damage - armor)`). Existing target selection, attack ordering, same-Tick damage, cooldown behavior, casualty removal, and outcome rules remain in place. Armor is a direct per-hit rule; no generic status-effect or buff framework was added.

The `B` sample battle now assigns each team a 100-unit Guardian center squad alongside 200 infantry and 200 archers. Guardians use a broad low-poly shield silhouette and separate `Graphics.RenderMeshInstanced` batches, retaining the sample's instanced unit rendering.

## Validation

- Core Edit Mode suite: 57/57 passed (`M8-guardian-core-final.xml`).
- Demo scene Edit Mode test: 1/1 passed (`M8-guardian-demo.xml`), including B-battle unit composition.
- Fresh Unity 6000.5.11f1 Windows x64 Player build: succeeded; Unity reported `Build Finished, Result: Success` and wrote the Player. A headless startup reached scene load (`UnloadTime`); the launcher wait handle did not return an exit code after the Player process disappeared.
- Guardian tests cover survival through more same-target damage than Infantry, Guardian outgoing damage, armor's zero floor, Guardian death and battle victory, and repeated complete battle traces.

This is gameplay-depth work. No performance improvement or FPS claim is made. The existing M8 retry-cadence performance report remains separate.
