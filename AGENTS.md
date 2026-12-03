# BattleScale

Use [the engineering design](docs/engineering-design.md) for module boundaries and milestone acceptance criteria.

- Keep unit handles local to their simulation. Resolve a handle again after a structural change.
- Keep native memory ownership with the store. Systems borrow component columns for a single phase.
- Keep Tick order visible at its call site. Introduce an interface when a caller needs a substitution boundary.
- Run the simulation tests in Unity Test Runner under Edit Mode. For a batch run, launch the editor version in `ProjectSettings/ProjectVersion.txt` with `-batchmode -nographics -projectPath <project> -runTests -testPlatform EditMode -assemblyNames BattleScale.Tests -testResults <xml>`.
