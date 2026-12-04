# BattleScale

Use [the engineering design](Documentation~/engineering-design.md) for module boundaries and milestone acceptance criteria.

- Keep unit handles local to their simulation. Resolve a handle again after a structural change.
- Keep native memory ownership with the store. Systems borrow component columns for a single phase.
- Keep Tick order visible at its call site. Introduce an interface when a caller needs a substitution boundary.
- Run the simulation tests in a consuming Unity project's Test Runner under Edit Mode. Add `com.kevinaastral.battlescale` to that project's `Packages/manifest.json` `testables` list and install Unity Test Framework.
- For a batch run, use Unity 6000.5.11f1 with `-batchmode -nographics -projectPath <consumer-project> -runTests -testPlatform EditMode -assemblyNames BattleScale.Tests -testResults <xml>`.
