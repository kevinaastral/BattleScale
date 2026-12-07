# Opt-in Tick phase and memory profiles

This archive contains one headless Open Battlefield and one Dense Melee profile at each of 1k, 5k and 10k units. All six runs came from the same fresh Windows x64 Player build and the same instrumented source snapshot. Each used zero warmup Ticks and 300 measured Ticks. Open Battlefield accepted both opening orders and both forces advanced. Dense Melee recorded attacks from both infantry teams and remained ongoing for all 300 measured Ticks at every scale.

The runs use `-benchProfile`, which enables phase timestamp instrumentation inside `BattleSimulation.Step`. The added timestamp reads affect timing; these measurements must not be compared directly with the uninstrumented repeated benchmark matrix.

## Build and machine

| Item | Value |
| --- | --- |
| Unity | 6000.5.11f1 |
| Build GUID | `8f35e7b1c3344d08b4132a8cc628edd5` |
| Source revision | `working-tree-m5-phase-profile-2026-12-07` (uncommitted source snapshot; SHA256 fingerprints below) |
| OS | Windows 11 (10.0.26300) |
| CPU | 12th Gen Intel(R) Core(TM) i5-12600KF, 16 logical processors |
| RAM | 32,581 MB |
| Graphics | Null Graphics (`-nographics`) |
| Workloads | Open Battlefield movement; Dense Melee infantry combat |
| Warmup / measured | 0 / 300 Ticks per run |

## Results

| Units | Scenario | Tick P50 / P95 / P99 (ms) | Combat prepare P95 (ms) | Unit motion P95 (ms) | Grid rebuild P95 (ms) | Simulation NativeArray payload (bytes) | Unity allocated / reserved (bytes) |
| ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1,000 | Open Battlefield | 0.2544 / 6.1048 / 6.5271 | 0.0007 | 5.8687 | 0.1356 | 96,012 | 77,462,527 / 171,585,536 |
| 1,000 | Dense Melee | 14.3568 / 18.2559 / 20.9370 | 1.9548 | 16.9186 | 0.1226 | 95,596 | 77,593,439 / 171,585,536 |
| 5,000 | Open Battlefield | 1.2988 / 28.4993 / 29.8289 | 0.0021 | 27.2879 | 0.6077 | 435,756 | 77,943,735 / 171,585,536 |
| 5,000 | Dense Melee | 91.3429 / 109.4844 / 145.9071 | 52.0494 | 62.5625 | 0.5832 | 418,164 | 77,926,615 / 171,585,536 |
| 10,000 | Open Battlefield | 52.3640 / 55.0072 / 56.3606 | 0.0024 | 52.6252 | 1.2304 | 855,764 | 78,372,887 / 171,585,536 |
| 10,000 | Dense Melee | 242.7693 / 273.9845 / 337.3843 | 180.2128 | 113.9243 | 1.4034 | 815,884 | 78,596,943 / 171,585,536 |

The Open workload is movement only; its `NotStarted` battle outcome is expected because combat is disabled. At 10,000 units, instrumented Tick P95 is 55.01 ms for Open Battlefield and 273.98 ms for Dense Melee. Dense combat preparation and unit motion dominate at the largest scale. These are single-run diagnostic observations, not repeated acceptance results or a 10,000-unit 60-FPS claim.

## What the memory columns mean

`SimulationNativePayloadBytes` is the sum of element payload sizes for every `NativeArray` owned by `UnitStore` and `UnitSpatialGrid`, calculated from array capacities and `UnsafeUtility.SizeOf<T>()`. It excludes allocator metadata/overhead and other managed or native simulation structures. Unity allocated and reserved bytes use `Profiler.GetTotalAllocatedMemoryLong()` and `Profiler.GetTotalReservedMemoryLong()`; those are whole-Unity Player totals, not simulation-native measurements. The profile CSV reports P50/P95/P99 for all three memory columns and nine Tick phases.

## Files and reproduction

Each scale directory contains five files per workload: the standard benchmark CSV, summary and environment, plus the per-Tick profile CSV and profile summary. The two CSVs each contain one header and 300 data rows. All files were copied from the same fresh build's output directory after each player exited with code 0.

```powershell
$env:BATTLESCALE_SOURCE_REVISION = 'working-tree-m5-phase-profile-2026-12-07'
BattleScale.exe -batchmode -nographics -benchUnits 10000 -benchScenario dense-melee -benchWarmup 0 -benchTicks 300 -benchProfile -benchOutput <fresh-output-directory>
```

Use `-benchScenario open-battlefield` for movement. Run one scenario per fresh output directory. The measured executable was a non-development Windows x64 Player built with `CompressWithLz4HC`.

## Source provenance

SHA256 fingerprints of the instrumented package and benchmark sources used to build all six runs:

| File | SHA256 |
| --- | --- |
| `Runtime/BattleSimulation.cs` | `D0C476DE0A4824C0862DA2AFD654598A1BBC9998446F077A27C2F9FBED9FB0EC` |
| `Runtime/IBattleSimulation.cs` | `6C91A9A06E3FCACEF402D721151AB838587E9CB90448EEB9B2C69C28BABD8A7D` |
| `Runtime/Ecs/UnitStore.cs` | `FC68FC93EF285E2119DE0B146866C14A449FE9FA23F6F2AC8835E0AC37894179` |
| `Runtime/UnitSpatialGrid.cs` | `B50FFE3694AB47EB22DEEB08387E0A647D9B3234D3ABB238C9C4576ED7E7CBA5` |
| `Samples~/BattlefieldDemo/Runtime/BattleHost.cs` | `9DAC1CB3F18305FE6DAEDEB44C2D312C8D4AE0ABA2F155A2F35E7558A8FDAF2D` |
| `Samples~/BattlefieldDemo/Runtime/BattleScaleBenchmark.cs` | `F909F53876651FB231C69598905D64856C9996C4FCA57FD26F13E349D8858CD7` |

The repeatable uninstrumented headless matrix and earlier single-run workload archives are documented separately in [`../README.md`](../README.md). M5 remains incomplete pending broader repeated phase/native-memory evidence and its other outstanding coverage; this opt-in profile slice does not complete that milestone.
