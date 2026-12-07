# Continuous integration and release status

## What the workflow checks

`.github/workflows/unity-ci.yml` creates a short-lived consuming Unity project in `.ci-consumer`, installs the checked-out BattleScale package through a local UPM `file:` dependency, marks the package testable, and copies the Battlefield Demo sample into the same `Assets/Samples/BattleScale/0.1.0/Battlefield Demo` location used by Package Manager's sample import. Keeping the consumer fixture separate verifies that package tests are discovered from a client project rather than only from the package source tree.

The workflow runs on pushes and pull requests targeting `main` when `Runtime/`, `Tests/`, `Samples~/BattlefieldDemo/`, `.github/consumer/`, `package.json`, or the workflow itself changes. Documentation-only changes do not start a Unity build; `workflow_dispatch` remains available for manual runs. It uses Unity `6000.5.11f1`, runs `BattleScale.Tests` and `BattleScale.Demo.Tests` separately in Edit Mode, then invokes `BattleScale.Editor.BuildWindowsPlayer.Build` for `StandaloneWindows64`. The two test actions are separate because Unity's `-assemblyNames` selects the requested assembly. The build still runs after a test failure so its output can be inspected, while the job remains failed if any check fails.

GitHub Actions uploads three artifacts for 14 days:

- `core-editmode-results`: core Test Runner XML and logs.
- `demo-editmode-results`: sample scene Test Runner XML and logs.
- `battlescale-windows-x64`: the Windows Player directory, including the executable and its required data files.

These artifacts are CI evidence and review downloads; the workflow does not publish a GitHub release.

## Latest remote run

The latest authoritative remote run is [47861568895](https://github.com/kevinaastral/BattleScale/actions/runs/47861568895) on commit `3a26732`. Its logs show GameCI CLI `v0.1.77` ran without a `--no-coverageEnabled` argument. Both Edit Mode steps reached GameCI license activation, then failed because the Unity license secrets were empty; Unity Test Runner did not run, so this is not a remote test pass or test failure. The Windows build also failed because no Unity license or serial was configured.

The workflow pins `cliVersion: v0.1.77` and sets `GAME_CI_COVERAGE_ENABLED: 'false'` in each test step's environment. It omits the `coverageEnabled: false` action input because that input generated an unsupported `--no-coverageEnabled` argument in the prior run. This is the current documented workaround. The remaining CI blocker is to configure the appropriate Unity license secrets and obtain a successful workflow run; local validation remains separate evidence. A fresh consuming Unity project passed 57/57 core and 2/2 demo Edit Mode tests, and its Windows Player built and batch-started locally. Those local results do not make the remote workflow passing.

## Required Unity license secrets

Create repository Actions secrets in **Settings → Secrets and variables → Actions** before a future build-capable remote run. GameCI needs a Unity license to run both Editor test actions and the build action. Do not put credentials in tracked manifests or workflow files.

| License type | Required secrets |
| --- | --- |
| Unity Personal | `UNITY_LICENSE` with the contents of the acquired `.ulf` file, `UNITY_EMAIL`, and `UNITY_PASSWORD` |
| Unity Plus/Pro serial license | `UNITY_SERIAL`, `UNITY_EMAIL`, and `UNITY_PASSWORD` |

Use the secret set matching the account's license. GameCI's current [activation guide](https://game.ci/docs/github/activation/) describes creating the license and adding the secrets. The repository owner must configure them; this workflow does not create or change secrets. GameCI's [Test Runner](https://game.ci/docs/github/test-runner/) and [Builder](https://game.ci/docs/github/builder/) v4 guides document the action inputs and artifact flow.

## Repository license

The repository's MIT license applies to BattleScale-authored source code, documentation, benchmark data, and original procedural sample assets. Unity and package dependencies retain their own terms and are not relicensed by BattleScale's MIT license.

## Local reproduction from a clean clone

Run these PowerShell commands from the repository root. They create the same consumer layout as CI and preserve the sample's Unity `.meta` files during import:

```powershell
Copy-Item .github/consumer .ci-consumer -Recurse
$samplePath = '.ci-consumer/Assets/Samples/BattleScale/0.1.0/Battlefield Demo'
New-Item -ItemType Directory -Force (Split-Path $samplePath) | Out-Null
Copy-Item 'Samples~/BattlefieldDemo' $samplePath -Recurse
```

The fixture manifest uses `file:../..`, which resolves from `.ci-consumer/Packages` to the repository root, and its `testables` list contains `com.kevinaastral.battlescale`. The fixture installs Test Framework 1.7.0, Input System 1.20.0, the built-in Screen Capture module 1.0.0, and URP 17.5.0.

Run the two suites separately with Unity 6000.5.11f1. Use a relative project path and create the report directory first. `../Builds/...` is relative to the consumer project and places the XML reports in the ignored repository-root `Builds` directory:

```powershell
$reportRoot = Join-Path (Resolve-Path .).Path 'Builds/M10-CI-Local'
New-Item -ItemType Directory -Force $reportRoot | Out-Null
Unity.exe -batchmode -nographics -projectPath .ci-consumer -runTests -testPlatform EditMode -assemblyNames BattleScale.Tests -testResults ../Builds/M10-CI-Local/core-editmode.xml
Unity.exe -batchmode -nographics -projectPath .ci-consumer -runTests -testPlatform EditMode -assemblyNames BattleScale.Demo.Tests -testResults ../Builds/M10-CI-Local/demo-editmode.xml
```

The relative-project invocation completed locally with core 57/57 and demo 2/2. An absolute `-projectPath` retry exited before Test Runner startup in this environment, so use the relative project-path form above.

Build the Windows x64 Player with the sample's supported build method:

```powershell
Unity.exe -batchmode -nographics -projectPath .ci-consumer -executeMethod BattleScale.Editor.BuildWindowsPlayer.Build
```

The editor must have Windows Standalone build support installed. The sample build method locates the imported `Battlefield` scene and fails if the sample was not imported. Its default output is rooted at the consuming project's `Builds/Windows/BattleScale.exe`, regardless of the Editor process working directory. The workflow uses GameCI's documented `customParameters` forwarding to pass `-buildOutput /github/workspace/.ci-consumer/Builds/Windows/BattleScale.exe`; this avoids relying on custom workflow environment variables, which are not forwarded to Unity by the Builder container.

## Limits and remaining M10 work

The CI job uses a headless Editor and verifies compile, Edit Mode tests, and Player build. It does not run a visible desktop smoke test, GPU timing, rendered performance suite, or the recorded performance matrices. Windows build output is generated in CI but is not committed or attached to a release.

Still pending for M10 are configuring the Unity license secrets and obtaining a successful remote workflow run, creating a downloadable Windows release asset, and an explicit public release publication decision. The README already includes the captioned 85.48-second overview GIF; a narrated MP4 can be added as an optional release asset later. These workflow artifacts do not decide or perform those release steps.
