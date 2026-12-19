using System;
using System.Collections.Generic;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.Runtime.CompilerServices;
using BattleScale.Simulation;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: InternalsVisibleTo("BattleScale.Demo.Tests")]

namespace BattleScale.UnityHost
{
    [RequireComponent(typeof(Camera))]
    public sealed class BattleHost : MonoBehaviour
    {
        private const int TeamCount = 2;
        private const int SquadsPerTeam = 5;
        private const int Columns = 10;
        private const float PickRadius = 5f;
        private const int HudHeight = 200;
        private const int BattleSquadsPerTeam = 10;
        private const int BattleUnitsPerSquad = 500;
        private const int BattleColumns = 25;
        private const float BattleCameraDistance = 170f;
        private const int BatchSize = 128;
        private const int AttackTrailCapacity = 512;
        private const int ProjectileImpactCapacity = 511;
        private const int DeathVisualCapacity = 128;
        private const int VisualUnitCapacity = 40000;
        private int battleSectors = 1;
        private static float SectorZ(int sector, int sectors) => (sector - (sectors - 1) * 0.5f) * 130f;
        private const float AttackVisualDuration = 0.45f;
        private readonly long[] strikeIds = new long[VisualUnitCapacity];
        private readonly long[] strikeTicks = new long[VisualUnitCapacity];
        private readonly Quaternion[] strikeFacing = new Quaternion[VisualUnitCapacity];
        private readonly float[][] strikeWeights = new float[6][];
        private MaterialPropertyBlock strikeProperties;
        private static readonly int StrikeId = Shader.PropertyToID("_Strike");
        private const float DeathVisualDuration = 0.55f;
        private const float CaptureInterval = 1f / 30f;
        private const int ProfilerSampleCapacity = 128;

        [SerializeField] private Mesh unitMesh;
        [SerializeField] private Material[] teamMaterials;
        [SerializeField] private Material groundMaterial;
        [SerializeField] private Material neighborhoodMaterial;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material mountainMaterialAsset;
        [SerializeField] private Material mountainWireMaterialAsset;

        private readonly NeighborhoodOverlay neighborhood = new NeighborhoodOverlay();
        private readonly Matrix4x4[][] batches =
        {
            new Matrix4x4[BatchSize],
            new Matrix4x4[BatchSize]
        };
        private readonly int[] batchCounts = new int[TeamCount];
        private readonly Matrix4x4[][] archerBatches =
        {
            new Matrix4x4[BatchSize],
            new Matrix4x4[BatchSize]
        };
        private readonly int[] archerBatchCounts = new int[TeamCount];
        private readonly Matrix4x4[][] guardianBatches =
        {
            new Matrix4x4[BatchSize],
            new Matrix4x4[BatchSize]
        };
        private readonly int[] guardianBatchCounts = new int[TeamCount];
        private readonly Matrix4x4[][] flagBatches = { new Matrix4x4[BatchSize], new Matrix4x4[BatchSize] };
        private readonly int[] flagBatchCounts = new int[TeamCount];
        private readonly Matrix4x4[][] lowDetailBatches =
        {
            new Matrix4x4[BatchSize],
            new Matrix4x4[BatchSize]
        };
        private readonly int[] lowDetailBatchCounts = new int[TeamCount];
        private readonly Matrix4x4[][] lowArcherBatches = { new Matrix4x4[BatchSize], new Matrix4x4[BatchSize] };
        private readonly Matrix4x4[][] lowGuardianBatches = { new Matrix4x4[BatchSize], new Matrix4x4[BatchSize] };
        private readonly int[] lowArcherBatchCounts = new int[TeamCount];
        private readonly int[] lowGuardianBatchCounts = new int[TeamCount];
        private readonly AttackEvent[] attackTrails = new AttackEvent[AttackTrailCapacity];
        private readonly float[] attackExpiry = new float[AttackTrailCapacity];
        private readonly Matrix4x4[] sceneryMatrices = new Matrix4x4[8];
        private readonly Matrix4x4[] ridgeMatrices = new Matrix4x4[30];
        private readonly Matrix4x4[][] attackBatches =
        {
            new Matrix4x4[BatchSize],
            new Matrix4x4[BatchSize]
        };
        private readonly int[] attackBatchCounts = new int[TeamCount];
        private readonly Matrix4x4[][] slashBatches = { new Matrix4x4[BatchSize], new Matrix4x4[BatchSize] };
        private readonly int[] slashBatchCounts = new int[TeamCount];
        private readonly Matrix4x4[] hitFlashBatches = new Matrix4x4[ProjectileImpactCapacity];
        private int hitFlashCount;
        private readonly DeathVisual[] deathVisuals = new DeathVisual[DeathVisualCapacity];
        private int nextDeathVisual;
        private readonly Matrix4x4[][] deathBatches =
        {
            new Matrix4x4[DeathVisualCapacity], new Matrix4x4[DeathVisualCapacity], new Matrix4x4[DeathVisualCapacity],
            new Matrix4x4[DeathVisualCapacity], new Matrix4x4[DeathVisualCapacity], new Matrix4x4[DeathVisualCapacity]
        };
        private readonly int[] deathBatchCounts = new int[TeamCount * 3];
        private readonly long[] cachedVisualIds = new long[VisualUnitCapacity];
        private readonly Vector3[] cachedVisualPositions = new Vector3[VisualUnitCapacity];
        private readonly Quaternion[] cachedVisualFacing = new Quaternion[VisualUnitCapacity];
        private readonly UnitKind[] cachedVisualKinds = new UnitKind[VisualUnitCapacity];
        private readonly int[] cachedVisualTeams = new int[VisualUnitCapacity];
        private readonly int[] seenVisualStamp = new int[VisualUnitCapacity];
        private int[] activeVisualSlots = new int[VisualUnitCapacity];
        private int[] nextActiveVisualSlots = new int[VisualUnitCapacity];
        private int activeVisualCount;
        private int nextActiveVisualCount;
        private int visualScanStamp;
        private long lastVisualScanTick = long.MinValue;
        private readonly List<int> selectedSquads = new List<int>(TeamCount * SquadsPerTeam);
        private readonly Plane ground = new Plane(Vector3.up, Vector3.zero);
        private readonly Vector2[] minimapCameraCorners = new Vector2[4];
        private static readonly Vector2[] MinimapViewportCorners = { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        private static readonly CameraShot[] CinematicShots =
        {
            new CameraShot(0, new Vector3(23, 0, -23), -90, 9, 18),
            new CameraShot(4, new Vector3(3, 0, -20), -78, 19, 44),
            new CameraShot(8, new Vector3(0, 0, 5), 4, 47, 182),
            new CameraShot(12, new Vector3(78, 0, -15), 18, 50, 39),
            new CameraShot(16, new Vector3(75, 0, -15), 14, 42, 28),
            new CameraShot(19, new Vector3(57, 0, -15), 8, 33, 49),
            new CameraShot(23, new Vector3(0, 0, -10), 3, 27, 19),
            new CameraShot(26, new Vector3(0, 0, -4), 1, 24, 13),
            new CameraShot(30, new Vector3(0, 0, 6), 9, 45, 165)
        };
        private Vector2[] squadScreenMin = new Vector2[TeamCount * SquadsPerTeam];
        private Vector2[] squadScreenMax = new Vector2[TeamCount * SquadsPerTeam];
        private bool[] squadScreenBoundsValid = new bool[TeamCount * SquadsPerTeam];
        private Camera viewCamera;
        private Mesh infantryMesh;
        private Mesh archerMesh;
        private Mesh guardianMesh;
        private Mesh lowDetailMesh;
        private Mesh lowArcherMesh;
        private Mesh lowGuardianMesh;
        private Mesh attackVisualMesh;
        private Mesh slashMesh;
        private Mesh hitFlashMesh;
        private Mesh treeMesh;
        private Mesh ridgeMesh;
        private Mesh ridgeWireMesh;
        private Mesh flagInfantryMesh;
        private Material treeMaterial;
        private Material ridgeMaterial;
        private Material ridgeWireMaterial;
        private Material hitFlashMaterial;
        private BattleSimulation simulation;
        private BattlefieldMap map;
        private BattlefieldMap wallMeshMap;
        private Mesh wallMesh;
        private readonly Plane[] viewPlanes = new Plane[6];
        private float elapsed;
        private float renderedInterpolationAlpha;
        private bool useRenderedInterpolation;
        private bool measureRenderCpuTime;
        private int nextAttackTrail;

        private bool recording;
        private bool formationDiagnostics;
        private float2[] diagnosticInitialPositions;
        private int[] diagnosticFirstArcherAttackTick;
        private int[] diagnosticInitialArcherCounts;
        private int[] diagnosticMovedArcherCounts;
        private int[] diagnosticArcherAttacksThisTick;
        private bool diagnosticOneSecondLogged;
        private bool diagnosticProjectileCountLogged;
        private bool externalCapture;
        private string recordingDirectory;
        private float recordingEnd;
        private float recordingQuitAt;
        private float nextCapture;
        private float recordingSpeed = 1f;
        private bool skipRecordingStartTick;
        private int recordedFrames;
        private Vector3 cameraTarget;
        private float cameraYaw;
        private float cameraPitch;
        private float cameraDistance = 110f;
        private float cinematicElapsed;
        private bool cinematicCameraActive;
        private float cameraPanSpeed = 48f;
        private float lodDistance = 125f;
        private Vector2 leftPressPosition;
        private Vector2 rightPressPosition;
        private Vector2 rightGestureStart;
        private Vector2 selectionPointer;
        private bool leftDragging;
        private bool rightRotating;
        private bool rightGestureConsumed;
        private bool leftPressOverUi;
        private bool rightPressOverUi;
        private bool extendBoxSelection;
        private bool settingsOpen;
        private bool showMinimap = true;
        private int lastLowDetailUnits;
        private float lastFrameMilliseconds;
        private float frameWindowElapsed;
        private float statisticsWindowElapsed;
        private int frameTimeSamples;
        private readonly float[] tickSamples = new float[ProfilerSampleCapacity];
        private readonly float[] movementSamples = new float[ProfilerSampleCapacity];
        private readonly float[] avoidanceSamples = new float[ProfilerSampleCapacity];
        private readonly float[] combatSamples = new float[ProfilerSampleCapacity];
        private readonly float[] gridSamples = new float[ProfilerSampleCapacity];
        private int metricSampleCount;
        private int metricSampleCursor;
        private int hudMode;
        private float[] stillAtSeconds = Array.Empty<float>();
        private bool[] stillCapturedTimes = Array.Empty<bool>();
        private string stillPath;
        private float nextHudRefreshAt;
        private float hudFrameMilliseconds;
        private float hudTickMilliseconds;
        private float hudGridMilliseconds;
        private float hudTickP95;
        private float hudTickP99;
        private float hudMovementMilliseconds;
        private float hudAvoidanceMilliseconds;
        private float hudCombatMilliseconds;
        private long hudGcBytes;
        private bool hudHasTick;
        private bool hudHasGrid;
        private bool hudHasPhases;
        private bool hudHasGc;
        private long gcBytesAtLastSample;
        private string armyBlueText = "—";
        private string armyRedText = "—";
        private string armyTotalText = "—";
        private string hudFrameText = "FRAME TIME   —";
        private string hudGridText = "GRID BUILD   —";
        private string hudPercentileText = "TICK P95 / P99   —";
        private string hudPhaseText = "MOVE / ORCA / COMBAT   —";
        private string hudGcText = "GC ALLOC   —";
        private string hudFpsText = "—";
        private string hudTickText = "—";
        private string hudActiveText = "ACTIVE UNITS   —";
        private string hudDrawCallsText = "DRAW CALLS   —      ACTIVE UNITS   —";
        private GUIStyle performanceTitleStyle;
        private GUIStyle performanceMetricsStyle;
        private GUIStyle performanceTickStyle;
        private GUIStyle performanceDetailStyle;
        private GUIStyle armyBlueStyle;
        private GUIStyle armyRedStyle;
        private GUIStyle armyTotalStyle;
        private GUIStyle armyHeaderStyle;
        private GUIStyle shortcutStyle;

        internal bool Paused { get; private set; }
        internal bool InspectingNeighbors { get; private set; }
        internal bool SettingsOpen => settingsOpen;
        internal bool ShowPerformanceHud => true;
        internal bool ShowMinimap => showMinimap;
        internal bool IsBoxSelecting => leftDragging;
        internal int LastLowDetailUnits => lastLowDetailUnits;
        internal float CameraPanSpeed => cameraPanSpeed;
        internal float LodDistance => lodDistance;
        internal Vector3 CameraTarget => cameraTarget;
        internal float CameraPitch => cameraPitch;
        internal float CameraYaw => cameraYaw;
        internal float CameraDistance => cameraDistance;
        internal string CameraPoseDescription =>
            $"target=({cameraTarget.x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}," +
            $"{cameraTarget.y.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}," +
            $"{cameraTarget.z.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}) m; " +
            $"yaw={cameraYaw.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)} deg; " +
            $"pitch={cameraPitch.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)} deg; " +
            $"distance={cameraDistance.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)} m";
        internal float LastFrameMilliseconds => lastFrameMilliseconds;
        internal IReadOnlyList<int> SelectedSquads => selectedSquads;
        internal IBattleSimulation Simulation => simulation;
        internal double LastRenderCpuMilliseconds { get; private set; }
        internal BattleFrame Frame => simulation.ReadFrame();

        private void OnEnable()
        {
            viewCamera = GetComponent<Camera>();
            cameraTarget = viewCamera.transform.position + viewCamera.transform.forward * 105f;
            cameraYaw = viewCamera.transform.eulerAngles.y;
            cameraPitch = viewCamera.transform.eulerAngles.x;
            cameraDistance = Vector3.Distance(viewCamera.transform.position, cameraTarget);
            ApplyCameraPose();
            strikeProperties = new MaterialPropertyBlock();
            for (int i = 0; i < strikeWeights.Length; i++) strikeWeights[i] = new float[BatchSize];
            infantryMesh = LowPolySoldierMeshFactory.Infantry();
            archerMesh = LowPolySoldierMeshFactory.Archer();
            flagInfantryMesh = LowPolySoldierMeshFactory.Infantry(true);
            guardianMesh = LowPolySoldierMeshFactory.Guardian();
            lowDetailMesh = CreateLowDetailMesh(UnitKind.Infantry);
            lowArcherMesh = CreateLowDetailMesh(UnitKind.Archer);
            lowGuardianMesh = CreateLowDetailMesh(UnitKind.Guardian);
            attackVisualMesh = CreateAttackVisualMesh();
            slashMesh = CreateSlashMesh();
            hitFlashMesh = CreateHitFlashMesh();
            treeMesh = CreateTreeMesh();
            ridgeMesh = CreateDistantRidgeMesh(out ridgeWireMesh);
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            treeMaterial = litShader != null ? new Material(litShader) { name = "Field foliage" } : new Material(groundMaterial);
            treeMaterial.color = new Color(0.17f, 0.27f, 0.19f);
            treeMaterial.enableInstancing = true;
            ridgeMaterial = new Material(mountainMaterialAsset != null ? mountainMaterialAsset : wallMaterial) { name = "Distant ridge" };
            ridgeMaterial.enableInstancing = true;
            ridgeMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            ridgeWireMaterial = new Material(mountainWireMaterialAsset != null ? mountainWireMaterialAsset : ridgeMaterial)
            { name = "Electric blue mountain ridges" };
            hitFlashMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? ridgeMaterial.shader)
            { name = "Combat hit glint", color = new Color32(234, 248, 255, 255) };
            hitFlashMaterial.enableInstancing = true;
            treeMaterial.color = new Color32(14, 47, 82, 255);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color32(3, 11, 33, 255);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0012f;
            RenderSettings.ambientLight = new Color32(28, 55, 102, 255);
            InitializeScenery();
            Paused = false;
            StartBattleDemo();
        }

        private void Start()
        {
            if (BattleScaleBenchmark.TryRunFromCommandLine())
                return;
            if (RenderedBattleScaleBenchmark.TryStart(this))
                return;

            string[] args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-recordBattle") < 0)
            {
                if (CommandArgument(args, "-battleUnits") == "40000")
                {
                    battleSectors = 4;
                    StartBattleDemo();
                }
                return;
            }

            recordingDirectory = CommandArgument(args, "-recordFrames") ??
                System.IO.Path.Combine(System.Environment.CurrentDirectory, "Builds", "BattleScale-frames");
            externalCapture = System.Array.IndexOf(args, "-recordExternal") >= 0;
            cinematicMetrics = System.Array.IndexOf(args, "-recordCinematicMetrics") >= 0;
            if (!externalCapture)
                System.IO.Directory.CreateDirectory(recordingDirectory);
            formationDiagnostics = System.Array.IndexOf(args, "-recordFormationDiagnostics") >= 0;
            if (formationDiagnostics)
            {
                BattleSimulation.PhaseMetricsEnabled = true;
                diagnosticInitialPositions = new float2[VisualUnitCapacity];
                diagnosticFirstArcherAttackTick = new[] { -1, -1 };
                diagnosticInitialArcherCounts = new int[TeamCount];
                diagnosticMovedArcherCounts = new int[TeamCount];
                diagnosticArcherAttacksThisTick = new int[TeamCount];
            }
            battleSectors = CommandArgument(args, "-battleUnits") == "40000" ? 4 : 1;
            StartBattleDemo();
            Paused = System.Array.IndexOf(args, "-recordPaused") >= 0;
            recording = true;
            skipRecordingStartTick = true;
            cinematicCameraActive = System.Array.IndexOf(args, "-recordCinematic") >= 0;
            cinematicElapsed = 0f;
            hudMode = System.Array.IndexOf(args, "-recordProfiler") >= 0 ? 1 : 0;
            recordingEnd = Time.unscaledTime + float.Parse(CommandArgument(args, "-recordSeconds") ?? "10");
            recordingSpeed = Mathf.Max(1f, float.Parse(CommandArgument(args, "-recordSpeed") ?? "1"));
            string stillTimesArgument = CommandArgument(args, "-stillAtSeconds");
            if (!string.IsNullOrWhiteSpace(stillTimesArgument))
            {
                string[] values = stillTimesArgument.Split(',');
                stillAtSeconds = new float[values.Length];
                stillCapturedTimes = new bool[values.Length];
                for (int i = 0; i < values.Length; i++)
                    stillAtSeconds[i] = Mathf.Max(0f, float.Parse(values[i], System.Globalization.CultureInfo.InvariantCulture));
                stillPath = CommandArgument(args, "-stillPath") ?? System.Environment.CurrentDirectory;
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
        }

        private void ResetBattle(bool battleDemo = false)
        {
            int squadsPerTeam = battleDemo ? BattleSquadsPerTeam : SquadsPerTeam;
            var squads = battleDemo ? CreateBattleDemoSpawns(battleSectors) : new SquadSpawn[TeamCount * squadsPerTeam];
            if (!battleDemo)
            {
                for (int team = 0; team < TeamCount; team++)
                {
                    for (int index = 0; index < squadsPerTeam; index++)
                    {
                        float2 center = new float2(team == 0 ? -31f : 31f, (index - 2) * 13f);
                        squads[team * squadsPerTeam + index] = new SquadSpawn(team, center, 100, Columns, 1f, UnitKind.Infantry);
                    }
                }
            }

            elapsed = 0;
            nextAttackTrail = 0;
            Array.Clear(strikeIds, 0, strikeIds.Length);
            System.Array.Clear(attackExpiry, 0, attackExpiry.Length);
            selectedSquads.Clear();
            InspectingNeighbors = false;
            map = battleDemo
                ? CreateBattleMap(battleSectors)
                : new BattlefieldMap(new float2(-55, -38), new float2(55, 38),
                    new BattlefieldWall(new float2(-2, -38), new float2(2, 2)),
                    new BattlefieldWall(new float2(-2, 5), new float2(2, 38)));
            simulation?.Dispose();
            simulation = new BattleSimulation(squads, map);
            if (battleDemo)
                StartReinforcedBattle(battleSectors);
            if (battleDemo && formationDiagnostics)
                CaptureFormationDiagnosticBaseline();
        }

        internal static BattlefieldMap CreateBattleMap(int sectors = 1)
        {
            int gates = 4 * sectors;
            float extent = 65 * sectors;
            var walls = new BattlefieldWall[2 * (gates + 1)];
            for (int team = 0; team < 2; team++)
            {
                float x = team == 0 ? -75 : 75;
                for (int i = 0; i <= gates; i++)
                {
                    float min = i == 0 ? -extent : GateZ(i - 1, sectors) + 1.8f;
                    float max = i == gates ? extent : GateZ(i, sectors) - 1.8f;
                    walls[team * (gates + 1) + i] = new BattlefieldWall(new float2(x - 2, min), new float2(x + 2, max));
                }
            }
            return new BattlefieldMap(new float2(-110, -extent), new float2(110, extent), walls);
        }

        private static float GateZ(int gate, int sectors) =>
            SectorZ(gate / 4, sectors) + (gate % 4 - 1.5f) * 23f;

        private void StartReinforcedBattle(int sectors = 1)
        {
            int gates = 4 * sectors;
            var routes = new ReinforcementLane[2 * gates];
            for (int team = 0; team < 2; team++)
            {
                float sign = team == 0 ? -1 : 1;
                for (int i = 0; i < gates; i++)
                {
                    int sector = i / 4;
                    int rank = (i + 1) % 4;
                    int squad = (team * sectors + sector) * BattleSquadsPerTeam + (rank < 2 ? rank : rank + 1) * 2 + 1;
                    routes[team * gates + i] = new ReinforcementLane(squad,
                        new float2(sign * 95, GateZ(sector * 4 + rank, sectors)), sign * 78, sign * 72, sign * 28);
                }
            }
            simulation.ConfigureReinforcements(routes);
            simulation.StartBattle();
        }

        internal static SquadSpawn[] CreateBattleDemoSpawns(int sectors = 1)
        {
            var squads = new SquadSpawn[TeamCount * BattleSquadsPerTeam * sectors];
            for (int team = 0; team < TeamCount; team++)
            {
                for (int bandRank = 0; bandRank < sectors * BattleSquadsPerTeam / 2; bandRank++)
                {
                    for (int column = 0; column < 2; column++)
                    {
                        int sector = bandRank / 5;
                        int rank = bandRank % 5;
                        float wing = rank switch { 0 => 54f, 1 => 52f, 2 => 53f, 3 => 53f, _ => 54f };
                        float teamSign = team == 0 ? -1f : 1f;
                        float x = teamSign * (column == 0 ? wing : 25.75f);
                        float z = SectorZ(sector, sectors) + (rank - 2) * 23f;
                        UnitKind kind = rank == 2 ? UnitKind.Guardian :
                            column == 0 ? UnitKind.Archer : UnitKind.Infantry;
                        int index = (team * sectors + sector) * BattleSquadsPerTeam + rank * 2 + column;
                        squads[index] = new SquadSpawn(team, new float2(x, z), BattleUnitsPerSquad,
                            BattleColumns, 1f, kind);
                    }
                }
            }
            return squads;
        }

        private void CaptureFormationDiagnosticBaseline()
        {
            BattleFrame frame = simulation.ReadFrame();
            Array.Clear(diagnosticInitialArcherCounts, 0, diagnosticInitialArcherCounts.Length);
            for (int row = 0; row < frame.Positions.Length; row++)
            {
                diagnosticInitialPositions[row] = frame.Positions[row];
                if (frame.GetUnitKind(row) == UnitKind.Archer)
                    diagnosticInitialArcherCounts[frame.GetSquad(frame.GetUnitSquad(row)).Team]++;
            }
            diagnosticFirstArcherAttackTick[0] = diagnosticFirstArcherAttackTick[1] = -1;
            diagnosticOneSecondLogged = false;
            diagnosticProjectileCountLogged = false;
            Debug.Log($"BattleScale formation diagnostics: tick=0 archers moved=0/{diagnosticInitialArcherCounts[0]} team0, 0/{diagnosticInitialArcherCounts[1]} team1; rear centers x=+/-52..54 m, front centers x=+/-25.75 m.");
        }

        private void LogFormationDiagnostics(BattleFrame frame)
        {
            if (!formationDiagnostics) return;
            if (frame.Tick % 20 == 0)
            {
                var m = frame.StepMetrics;
                Debug.Log($"Phase tick={frame.Tick} target={m.TargetPreparationMilliseconds:F2} preferred={m.PreferredTargetMilliseconds:F2} choose={m.Avoidance.ChooseWallMilliseconds:F2} closure={m.Avoidance.ConflictClosureMilliseconds:F2} recovery={m.Avoidance.RecoveryMilliseconds:F2} commit={m.PositionCommitMilliseconds:F2} combat={m.CombatResolveMilliseconds:F2} other={m.GridAndRemainingMilliseconds:F2}");
                Debug.Log($"Reserves tick={frame.Tick} alive={frame.Positions.Length} spawned={simulation.Reinforced} through={simulation.CrossedGate} joined={simulation.JoinedFront} arrows={frame.ArrowCount} hits={frame.ArrowHits.Length}");
            }

            Array.Clear(diagnosticMovedArcherCounts, 0, diagnosticMovedArcherCounts.Length);
            for (int row = 0; row < frame.Positions.Length; row++)
            {
                if (frame.GetUnitKind(row) != UnitKind.Archer ||
                    math.distancesq(frame.Positions[row], diagnosticInitialPositions[row]) <= 0.0001f)
                    continue;
                diagnosticMovedArcherCounts[frame.GetSquad(frame.GetUnitSquad(row)).Team]++;
            }

            if (!diagnosticOneSecondLogged && frame.Tick >= Mathf.RoundToInt(1f / BattleSimulation.TickSeconds))
            {
                Debug.Log($"BattleScale formation diagnostics: tick={frame.Tick} seconds=1.0 rear archers moved={diagnosticMovedArcherCounts[0]}/{diagnosticInitialArcherCounts[0]} team0, {diagnosticMovedArcherCounts[1]}/{diagnosticInitialArcherCounts[1]} team1.");
                diagnosticOneSecondLogged = true;
            }

            if (!diagnosticProjectileCountLogged && frame.Tick >= Mathf.RoundToInt(6f / BattleSimulation.TickSeconds))
            {
                Debug.Log($"BattleScale formation diagnostics: tick={frame.Tick} seconds=6.0 arrowsInFlight={frame.ArrowCount}.");
                diagnosticProjectileCountLogged = true;
            }

            Array.Clear(diagnosticArcherAttacksThisTick, 0, diagnosticArcherAttacksThisTick.Length);
            foreach (AttackEvent attack in frame.Attacks)
                if (attack.Kind == UnitKind.Archer) diagnosticArcherAttacksThisTick[attack.Team]++;
            for (int team = 0; team < TeamCount; team++)
            {
                if (diagnosticArcherAttacksThisTick[team] == 0 || diagnosticFirstArcherAttackTick[team] >= 0) continue;
                diagnosticFirstArcherAttackTick[team] = (int)frame.Tick;
                Debug.Log($"BattleScale formation diagnostics: first archer attack team={team} tick={frame.Tick} countOnFirstTick={diagnosticArcherAttacksThisTick[team]} seconds={frame.Tick * BattleSimulation.TickSeconds:F2}.");
            }
        }

        private void StartGateDemo()
        {
            ResetBattle();
            cameraTarget = Vector3.zero;
            cameraDistance = Mathf.Clamp(Vector3.Distance(viewCamera.transform.position,
                cameraTarget), 32f, 130f);
            ApplyCameraPose();
            int west = SquadsPerTeam / 2;
            int east = SquadsPerTeam + west;
            selectedSquads.Add(west);
            selectedSquads.Add(east);
            simulation.TryQueueMove(west, new float2(17, -6));
            simulation.TryQueueMove(east, new float2(-17, 6));
        }

        private void StartBattleDemo()
        {
            ResetBattle(battleDemo: true);
            cameraTarget = battleSectors == 4 ? Vector3.zero : new Vector3(0f, 0f, 14f);
            if (battleSectors == 4)
            {
                cameraPitch = 55f;
                cameraYaw = 90f;
            }
            cameraDistance = BattleCameraDistance * (battleSectors == 4 ? 2.9f : 1f);
            ApplyCameraPose();
            Paused = false;
        }

        private void OnDisable()
        {
            simulation?.Dispose();
            simulation = null;
            if (infantryMesh != null) Destroy(infantryMesh);
            if (archerMesh != null) Destroy(archerMesh);
            if (flagInfantryMesh != null) Destroy(flagInfantryMesh);
            if (guardianMesh != null) Destroy(guardianMesh);
            if (lowDetailMesh != null) Destroy(lowDetailMesh);
            if (lowArcherMesh != null) Destroy(lowArcherMesh);
            if (lowGuardianMesh != null) Destroy(lowGuardianMesh);
            if (attackVisualMesh != null) Destroy(attackVisualMesh);
            if (wallMesh != null) Destroy(wallMesh);
            if (slashMesh != null) Destroy(slashMesh);
            if (hitFlashMesh != null) Destroy(hitFlashMesh);
            if (treeMesh != null) Destroy(treeMesh);
            if (ridgeMesh != null) Destroy(ridgeMesh);
            if (ridgeWireMesh != null) Destroy(ridgeWireMesh);
            if (treeMaterial != null) Destroy(treeMaterial);
            if (ridgeMaterial != null) Destroy(ridgeMaterial);
            if (ridgeWireMaterial != null) Destroy(ridgeWireMaterial);
            if (hitFlashMaterial != null) Destroy(hitFlashMaterial);
        }

        private void Update()
        {
            if (RenderedBattleScaleBenchmark.Update(this))
                return;

            if (recordingQuitAt > 0 && Time.unscaledTime >= recordingQuitAt)
            {
                Application.Quit();
                return;
            }
            if (recording && Time.unscaledTime >= recordingEnd)
            {
                recording = false;
                recordingQuitAt = Time.unscaledTime + 1;
                return;
            }

            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            float frameMilliseconds = Time.unscaledDeltaTime * 1000f;
            lastFrameMilliseconds = frameMilliseconds;
            frameWindowElapsed += Time.unscaledDeltaTime;
            statisticsWindowElapsed += Time.unscaledDeltaTime;
            frameTimeSamples++;
            if (statisticsWindowElapsed >= 0.5f)
            {
                float frameWindowMilliseconds = frameWindowElapsed * 1000f;
                hudFrameMilliseconds = frameWindowMilliseconds / frameTimeSamples;
                hudHasTick = !Paused && metricSampleCount > 0;
                if (hudHasTick)
                {
                    hudTickMilliseconds = Average(tickSamples, metricSampleCount);
                    hudTickP95 = Percentile(tickSamples, metricSampleCount, 0.95f);
                    hudTickP99 = Percentile(tickSamples, metricSampleCount, 0.99f);
                    hudHasGrid = !Paused && HasSamples(gridSamples, metricSampleCount);
                    if (hudHasGrid) hudGridMilliseconds = Average(gridSamples, metricSampleCount);
                    hudHasPhases = !Paused && HasSamples(movementSamples, metricSampleCount);
                    if (hudHasPhases)
                    {
                        hudMovementMilliseconds = Average(movementSamples, metricSampleCount);
                        hudAvoidanceMilliseconds = Average(avoidanceSamples, metricSampleCount);
                        hudCombatMilliseconds = Average(combatSamples, metricSampleCount);
                    }
                    long currentGcBytes = System.GC.GetAllocatedBytesForCurrentThread();
                    hudGcBytes = gcBytesAtLastSample == 0 ? 0 : currentGcBytes - gcBytesAtLastSample;
                    hudHasGc = !Paused && gcBytesAtLastSample != 0;
                    gcBytesAtLastSample = currentGcBytes;
                }
                frameWindowElapsed = 0f;
                statisticsWindowElapsed = 0f;
                frameTimeSamples = 0;
                metricSampleCount = 0;
                metricSampleCursor = 0;
            }
            if (Time.unscaledTime >= nextHudRefreshAt)
            {
                RefreshHudText();
                nextHudRefreshAt = Time.unscaledTime + 0.2f;
            }
            if (keyboard != null && keyboard.cKey.wasPressedThisFrame)
            {
                cinematicCameraActive = !cinematicCameraActive;
                cinematicElapsed = 0f;
            }
            if (cinematicCameraActive)
                UpdateCinematicCamera();
            else
                UpdateCameraControls(mouse, keyboard);
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame)
                hudMode = 1;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
                hudMode = 0;
            if (keyboard != null && keyboard.f3Key.wasPressedThisFrame)
                hudMode = 2;
            if (keyboard != null && keyboard.f4Key.wasPressedThisFrame)
                settingsOpen = !settingsOpen;
            if (keyboard != null && keyboard.mKey.wasPressedThisFrame)
                showMinimap = !showMinimap;
            if (keyboard != null && keyboard.nKey.wasPressedThisFrame)
                InspectingNeighbors = !InspectingNeighbors;
            if (keyboard != null && keyboard.bKey.wasPressedThisFrame)
                StartBattleDemo();
            else if (keyboard != null && keyboard.gKey.wasPressedThisFrame)
                StartGateDemo();
            else
                ReadPointer(keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed));
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                TogglePause();
            if (keyboard != null && keyboard.periodKey.wasPressedThisFrame)
                StepWhilePaused();

            if (Paused)
                return;

            if (recording && skipRecordingStartTick)
            {
                skipRecordingStartTick = false;
            }
            else
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.2f) * (recording ? recordingSpeed : 1f);
                while (elapsed >= BattleSimulation.TickSeconds)
                {
                    long tickStart = Stopwatch.GetTimestamp();
                    simulation.Step();
                    float tickMilliseconds = (float)((Stopwatch.GetTimestamp() - tickStart) * 1000.0 / Stopwatch.Frequency);
                    RecordTickMetrics(tickMilliseconds, Frame);
                    CaptureAttackTrails();
                    LogFormationDiagnostics(Frame);
                    elapsed -= BattleSimulation.TickSeconds;
                }
            }
        }

        internal void BeginRenderedBenchmark(SquadSpawn[] spawns, BattlefieldMap benchmarkMap, bool measureCpuTime,
            bool startsBattle = false, bool baselineCamera = false)
        {
            if (baselineCamera && !startsBattle)
                throw new System.ArgumentException("The baseline camera option requires a BattleDemo benchmark.", nameof(baselineCamera));

            simulation?.Dispose();
            simulation = new BattleSimulation(spawns, benchmarkMap);
            if (startsBattle)
            {
                battleSectors = spawns.Length / (TeamCount * BattleSquadsPerTeam);
                StartReinforcedBattle(battleSectors);
                cameraTarget = Vector3.zero;
                if (baselineCamera)
                {
                    var baselineRotation = new Quaternion(0.2412f, 0.0759f, -0.0191f, 0.9693f);
                    Vector3 baselineEuler = baselineRotation.eulerAngles;
                    cameraYaw = baselineEuler.y;
                    cameraPitch = baselineEuler.x;
                    cameraDistance = 180f;
                }
                else
                {
                    cameraYaw = 9f;
                    cameraPitch = 45f;
                    cameraDistance = BattleCameraDistance * (battleSectors == 4 ? 2.9f : 1f);
                }
                ApplyCameraPose();
            }
            map = benchmarkMap;
            elapsed = 0;
            renderedInterpolationAlpha = 0;
            useRenderedInterpolation = true;
            measureRenderCpuTime = measureCpuTime;
            LastRenderCpuMilliseconds = 0;
            selectedSquads.Clear();
            Paused = false;
        }

        internal void SetRenderedInterpolation(float alpha)
        {
            renderedInterpolationAlpha = Mathf.Clamp01(alpha);
            useRenderedInterpolation = true;
        }

        internal void ClearRenderedInterpolation()
        {
            useRenderedInterpolation = false;
            measureRenderCpuTime = false;
            LastRenderCpuMilliseconds = 0;
        }

        private void LateUpdate()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            long renderStart = measureRenderCpuTime ? Stopwatch.GetTimestamp() : 0;

            var frame = Frame;
            bool scanVisualDeaths = BeginVisualDeathScan(frame);
            lastLowDetailUnits = 0;
            float alpha = Paused ? 1 : useRenderedInterpolation
                ? renderedInterpolationAlpha
                : elapsed / BattleSimulation.TickSeconds;
            // Extend the field beyond the simulation bounds so the oblique camera has visible depth behind the armies.
            DrawBox(groundMaterial, (map.Min + map.Max) * 0.5f, new float2(1200, 800), -0.5f, 1f);
            DrawWalls();
            GeometryUtility.CalculateFrustumPlanes(viewCamera, viewPlanes);
            DrawScenery();

            if (neighborhoodMaterial != null)
            {
                foreach (int squad in selectedSquads)
                {
                    foreach (float2 waypoint in frame.GetSquadRoute(squad))
                        DrawBox(neighborhoodMaterial, waypoint, new float2(0.75f), 0.05f, 0.1f);
                }
            }

            Vector3 cameraPosition = viewCamera.transform.position;
            int visibleUnits = 0;
            Quaternion blueDefaultFacing = Quaternion.Euler(0, 90, 0);
            Quaternion orangeDefaultFacing = Quaternion.Euler(0, -90, 0);
            for (int row = 0; row < frame.Positions.Length; row++)
            {
                var squad = frame.GetSquad(frame.GetUnitSquad(row));
                float2 position = math.lerp(frame.PreviousPositions[row], frame.Positions[row], alpha);
                UnitKind kind = frame.GetUnitKind(row);
                Vector3 world = new Vector3(position.x, 0, position.y);
                bool visible = InView(world, 3.4f);
                if (!visible && !scanVisualDeaths) continue;
                long stableId = frame.GetStableUnitId(row);
                bool flagBearer = kind == UnitKind.Infantry && stableId % 41 == 0;
                float unitLodThreshold = lodDistance + LodDistanceVariation(stableId);
                bool lowDetail = ShouldUseLowDetailSquared((cameraPosition - world).sqrMagnitude,
                    unitLodThreshold * unitLodThreshold) && !flagBearer;
                float2 velocity = frame.Positions[row] - frame.PreviousPositions[row];
                Quaternion facing = math.lengthsq(velocity) > 0.0001f
                    ? Quaternion.LookRotation(new Vector3(velocity.x, 0, velocity.y))
                    : (squad.Team == 0 ? blueDefaultFacing : orangeDefaultFacing);
                float strike = 0;
                int slot = (int)(uint)stableId;
                if (!lowDetail && (uint)slot < strikeIds.Length && strikeIds[slot] == stableId)
                {
                    float age = (frame.Tick - strikeTicks[slot] + alpha) * BattleSimulation.TickSeconds;
                    if (age >= 0 && age < AttackVisualDuration)
                    {
                        facing = strikeFacing[slot];
                        float t = age / AttackVisualDuration;
                        strike = Mathf.SmoothStep(0, 1, Mathf.Min(t / 0.34f, (1f - t) / 0.66f));
                    }
                }
                if (scanVisualDeaths)
                    TrackVisualUnit(stableId, world, facing, kind, squad.Team);
                if (!visible) continue;
                visibleUnits++;
                Matrix4x4 matrix = Matrix4x4.TRS(world, facing, Vector3.one);
                if (lowDetail)
                {
                    lastLowDetailUnits++;
                    Matrix4x4[][] lodBatches = kind == UnitKind.Archer ? lowArcherBatches :
                        kind == UnitKind.Guardian ? lowGuardianBatches : lowDetailBatches;
                    int[] lodCounts = kind == UnitKind.Archer ? lowArcherBatchCounts :
                        kind == UnitKind.Guardian ? lowGuardianBatchCounts : lowDetailBatchCounts;
                    int index = lodCounts[squad.Team]++;
                    lodBatches[squad.Team][index] = matrix;
                    if (lodCounts[squad.Team] == BatchSize) DrawLowDetailBatch(squad.Team, kind);
                }
                else if (flagBearer)
                {
                    int index = flagBatchCounts[squad.Team]++;
                    strikeWeights[4 + squad.Team][index] = strike;
                    flagBatches[squad.Team][index] = matrix;
                    if (flagBatchCounts[squad.Team] == BatchSize) DrawFlagBatch(squad.Team);
                }
                else if (kind == UnitKind.Guardian)
                {
                    int index = guardianBatchCounts[squad.Team]++;
                    strikeWeights[2 + squad.Team][index] = strike;
                    guardianBatches[squad.Team][index] = matrix;
                    if (guardianBatchCounts[squad.Team] == BatchSize) DrawBatch(squad.Team, UnitKind.Guardian);
                }
                else if (kind == UnitKind.Archer)
                {
                    int index = archerBatchCounts[squad.Team]++;
                    archerBatches[squad.Team][index] = matrix;
                    if (archerBatchCounts[squad.Team] == BatchSize) DrawBatch(squad.Team, UnitKind.Archer);
                }
                else
                {
                    int index = batchCounts[squad.Team]++;
                    strikeWeights[squad.Team][index] = strike;
                    batches[squad.Team][index] = matrix;
                    if (batchCounts[squad.Team] == BatchSize) DrawBatch(squad.Team, UnitKind.Infantry);
                }
            }

            if (scanVisualDeaths)
                EndVisualDeathScan(frame.Tick);

            for (int team = 0; team < TeamCount; team++)
            {
                DrawBatch(team, UnitKind.Infantry);
                DrawBatch(team, UnitKind.Archer);
                DrawBatch(team, UnitKind.Guardian);
                DrawLowDetailBatch(team, UnitKind.Infantry);
                DrawLowDetailBatch(team, UnitKind.Archer);
                DrawLowDetailBatch(team, UnitKind.Guardian);
                DrawFlagBatch(team);
            }
            if (InspectingNeighbors && neighborhoodMaterial != null)
                neighborhood.Draw(frame, unitMesh, neighborhoodMaterial);
            DrawDeathVisuals();
            CaptureCinematicMetrics(frame, visibleUnits);
            DrawArrowProjectiles(frame, Mathf.Clamp01(useRenderedInterpolation
                ? renderedInterpolationAlpha : elapsed / BattleSimulation.TickSeconds));
            DrawAttackTrails((frame.Tick + alpha) * BattleSimulation.TickSeconds);
            CaptureFrame();
            CaptureStillIfRequested();
            if (measureRenderCpuTime)
                LastRenderCpuMilliseconds = (Stopwatch.GetTimestamp() - renderStart) * (1000d / Stopwatch.Frequency);
        }

        private bool BeginVisualDeathScan(BattleFrame frame)
        {
            if (frame.Tick == lastVisualScanTick) return false;
            if (frame.Tick < lastVisualScanTick)
            {
                Array.Clear(cachedVisualIds, 0, cachedVisualIds.Length);
                activeVisualCount = 0;
            }

            if (++visualScanStamp == 0)
            {
                Array.Clear(seenVisualStamp, 0, seenVisualStamp.Length);
                visualScanStamp = 1;
            }
            nextActiveVisualCount = 0;
            return true;
        }

        private void TrackVisualUnit(long id, Vector3 position, Quaternion facing, UnitKind kind, int team)
        {
            int slot = (int)(uint)id;
            if ((uint)slot >= (uint)cachedVisualIds.Length || nextActiveVisualCount >= nextActiveVisualSlots.Length) return;

            if (cachedVisualIds[slot] != 0 && cachedVisualIds[slot] != id)
                AddDeathVisual(slot);
            cachedVisualIds[slot] = id;
            seenVisualStamp[slot] = visualScanStamp;
            cachedVisualPositions[slot] = position;
            cachedVisualKinds[slot] = kind;
            cachedVisualTeams[slot] = team;
            cachedVisualFacing[slot] = facing;
            nextActiveVisualSlots[nextActiveVisualCount++] = slot;
        }

        private void EndVisualDeathScan(long tick)
        {
            for (int i = 0; i < activeVisualCount; i++)
            {
                int slot = activeVisualSlots[i];
                if (seenVisualStamp[slot] == visualScanStamp || cachedVisualIds[slot] == 0) continue;
                AddDeathVisual(slot);
                cachedVisualIds[slot] = 0;
            }

            int[] previous = activeVisualSlots;
            activeVisualSlots = nextActiveVisualSlots;
            nextActiveVisualSlots = previous;
            activeVisualCount = nextActiveVisualCount;
            lastVisualScanTick = tick;
        }

        private void AddDeathVisual(int slot)
        {
            deathVisuals[nextDeathVisual] = new DeathVisual
            {
                Position = cachedVisualPositions[slot],
                Facing = cachedVisualFacing[slot],
                Kind = cachedVisualKinds[slot],
                Team = cachedVisualTeams[slot],
                StartedAt = Time.unscaledTime
            };
            nextDeathVisual = (nextDeathVisual + 1) % deathVisuals.Length;
        }

        private void DrawDeathVisuals()
        {
            Array.Clear(deathBatchCounts, 0, deathBatchCounts.Length);
            float now = Time.unscaledTime;
            for (int i = 0; i < deathVisuals.Length; i++)
            {
                DeathVisual death = deathVisuals[i];
                float age = now - death.StartedAt;
                if (death.StartedAt <= 0 || age >= DeathVisualDuration) continue;

                float progress = Mathf.Clamp01(age / DeathVisualDuration);
                float fall = Mathf.SmoothStep(0, 1, progress);
                Quaternion rotation = death.Facing * Quaternion.AngleAxis(86f * fall, Vector3.forward);
                Vector3 position = death.Position + Vector3.up * (0.03f + 0.12f * (1 - fall));
                Vector3 scale = new Vector3(1, 1 - 0.45f * fall, 1);
                int batch = death.Team * 3 + (int)death.Kind;
                int index = deathBatchCounts[batch]++;
                deathBatches[batch][index] = Matrix4x4.TRS(position, rotation, scale);
            }

            for (int batch = 0; batch < deathBatchCounts.Length; batch++)
            {
                int count = deathBatchCounts[batch];
                if (count == 0) continue;
                int team = batch / 3;
                UnitKind kind = (UnitKind)(batch % 3);
                Mesh mesh = kind == UnitKind.Archer ? archerMesh :
                    kind == UnitKind.Guardian ? guardianMesh : infantryMesh;
                Graphics.RenderMeshInstanced(new RenderParams(teamMaterials[team]), mesh, 0, deathBatches[batch], count);
            }
        }

        private void DrawBatch(int team, UnitKind kind)
        {
            int count = kind switch
            {
                UnitKind.Archer => archerBatchCounts[team],
                UnitKind.Guardian => guardianBatchCounts[team],
                _ => batchCounts[team]
            };
            if (count == 0)
                return;

            var parameters = new RenderParams(teamMaterials[team]);
            Matrix4x4[] matrices = kind switch
            {
                UnitKind.Archer => archerBatches[team],
                UnitKind.Guardian => guardianBatches[team],
                _ => batches[team]
            };
            Mesh mesh = kind switch
            {
                UnitKind.Archer => archerMesh,
                UnitKind.Guardian => guardianMesh,
                _ => infantryMesh
            };
            if (kind != UnitKind.Archer)
                parameters.matProps = StrikeBlock(team + (kind == UnitKind.Guardian ? 2 : 0), count);
            Graphics.RenderMeshInstanced(parameters, mesh, 0, matrices, count);
            if (kind == UnitKind.Archer) archerBatchCounts[team] = 0;
            else if (kind == UnitKind.Guardian) guardianBatchCounts[team] = 0;
            else batchCounts[team] = 0;
        }

        private void DrawLowDetailBatch(int team, UnitKind kind)
        {
            Matrix4x4[][] lodBatches = kind == UnitKind.Archer ? lowArcherBatches :
                kind == UnitKind.Guardian ? lowGuardianBatches : lowDetailBatches;
            int[] lodCounts = kind == UnitKind.Archer ? lowArcherBatchCounts :
                kind == UnitKind.Guardian ? lowGuardianBatchCounts : lowDetailBatchCounts;
            Mesh mesh = kind == UnitKind.Archer ? lowArcherMesh :
                kind == UnitKind.Guardian ? lowGuardianMesh : lowDetailMesh;
            int count = lodCounts[team];
            if (count == 0)
                return;
            Graphics.RenderMeshInstanced(new RenderParams(teamMaterials[team]), mesh, 0, lodBatches[team], count);
            lodCounts[team] = 0;
        }

        internal Mesh MeshForDistance(UnitKind kind, float cameraDistance)
        {
            return MeshForDistanceSquared(kind, cameraDistance * cameraDistance);
        }

        internal Mesh MeshForDistanceSquared(UnitKind kind, float cameraDistanceSquared)
        {
            return ShouldUseLowDetailSquared(cameraDistanceSquared, lodDistance * lodDistance) ? lowDetailMesh : kind switch
            {
                UnitKind.Archer => archerMesh,
                UnitKind.Guardian => guardianMesh,
                _ => infantryMesh
            };
        }

        internal static bool ShouldUseLowDetail(float cameraDistance, float threshold) =>
            ShouldUseLowDetailSquared(cameraDistance * cameraDistance, threshold * threshold);

        internal static bool ShouldUseLowDetailSquared(float cameraDistanceSquared, float thresholdSquared) =>
            cameraDistanceSquared >= thresholdSquared;

        private static float LodDistanceVariation(long stableId)
        {
            uint hash = unchecked((uint)stableId * 2654435761u);
            float normalized = (hash & 0xFFFFu) / 65535f;
            return normalized * 32f - 16f;
        }

        internal void SetCameraState(Vector3 target, float yaw, float pitch, float distance)
        {
            cameraTarget = ClampCameraTarget(target);
            cameraYaw = yaw;
            cameraPitch = Mathf.Clamp(pitch, 18f, 70f);
            cameraDistance = Mathf.Clamp(distance, 32f, 180f);
            ApplyCameraPose();
        }

        internal void SetCameraTuning(float panSpeed, float detailDistance)
        {
            cameraPanSpeed = Mathf.Clamp(panSpeed, 10f, 100f);
            lodDistance = Mathf.Clamp(detailDistance, 60f, 180f);
        }

        internal static Vector3 ClampCameraTarget(Vector3 target) =>
            new Vector3(Mathf.Clamp(target.x, -100f, 100f), 0, Mathf.Clamp(target.z, -100f, 100f));

        private float MaxCameraDistance => battleSectors == 4 ? 650f : 180f;

        private void ApplyCameraPose()
        {
            cameraTarget = battleSectors == 4
                ? new Vector3(Mathf.Clamp(cameraTarget.x, -100f, 100f), 0, Mathf.Clamp(cameraTarget.z, -250f, 250f))
                : ClampCameraTarget(cameraTarget);
            cameraPitch = Mathf.Clamp(cameraPitch, cinematicCameraActive ? 5f : 18f, 70f);
            cameraDistance = Mathf.Clamp(cameraDistance, cinematicCameraActive ? 8f : 32f, MaxCameraDistance);
            var rotation = Quaternion.Euler(cameraPitch, cameraYaw, 0);
            viewCamera.transform.rotation = rotation;
            viewCamera.transform.position = cameraTarget - rotation * Vector3.forward * cameraDistance;
        }

        private static Mesh CreateLowDetailMesh(UnitKind kind)
        {
            var vertices = new List<Vector3>(48);
            var triangles = new List<int>(72);
            AddBox(vertices, triangles, new Vector3(0, 0.38f, 0), new Vector3(0.48f, 0.72f, 0.4f));
            AddOctahedron(vertices, triangles, new Vector3(0, 0.87f, 0), new Vector3(0.24f, 0.25f, 0.24f));
            if (kind == UnitKind.Infantry)
            {
                AddRod(vertices, triangles, new Vector3(0.27f, 0.25f, 0.2f), new Vector3(0.27f, 1.52f, 0.2f), 0.04f);
                AddOctahedron(vertices, triangles, new Vector3(0.27f, 1.61f, 0.2f), new Vector3(0.08f, 0.14f, 0.08f));
            }
            else if (kind == UnitKind.Archer)
            {
                AddRod(vertices, triangles, new Vector3(-0.3f, 0.24f, 0.18f), new Vector3(-0.38f, 0.86f, 0.18f), 0.045f);
                AddRod(vertices, triangles, new Vector3(-0.38f, 0.86f, 0.18f), new Vector3(-0.3f, 1.48f, 0.18f), 0.045f);
                AddRod(vertices, triangles, new Vector3(0.22f, 0.5f, -0.2f), new Vector3(0.35f, 1.3f, -0.28f), 0.07f);
            }
            else
            {
                AddOrientedBox(vertices, triangles, new Vector3(0, 0.62f, 0.36f), new Vector3(0.64f, 0.72f, 0.16f), Quaternion.identity);
                AddOctahedron(vertices, triangles, new Vector3(0, 0.65f, 0.47f), new Vector3(0.16f, 0.18f, 0.05f));
                AddRod(vertices, triangles, new Vector3(0.3f, 0.3f, -0.05f), new Vector3(0.35f, 1.5f, 0.08f), 0.05f);
            }
            var mesh = new Mesh { name = $"Low-detail {kind} with weapon" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            ApplyAccentMask(mesh, vertices);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateAttackVisualMesh()
        {
            var vertices = new List<Vector3>(16);
            var triangles = new List<int>(72);
            AddCrossSection(vertices, 0.5f, 0f);
            AddCrossSection(vertices, 0.5f, 0.78f);
            AddCrossSection(vertices, 1f, 0.78f);
            vertices.Add(new Vector3(0, 0, 1.04f));
            for (int side = 0; side < 4; side++)
            {
                int next = (side + 1) % 4;
                triangles.Add(side); triangles.Add(next); triangles.Add(4 + next);
                triangles.Add(side); triangles.Add(4 + next); triangles.Add(4 + side);
                triangles.Add(4 + side); triangles.Add(4 + next); triangles.Add(8 + next);
                triangles.Add(4 + side); triangles.Add(8 + next); triangles.Add(8 + side);
                triangles.Add(8 + side); triangles.Add(8 + next); triangles.Add(12);
            }
            var mesh = new Mesh { name = "Instanced low-poly spear and arrow trail" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateHitFlashMesh()
        {
            var vertices = new List<Vector3>(6);
            var triangles = new List<int>(24);
            AddOctahedron(vertices, triangles, Vector3.zero, new Vector3(0.22f, 0.22f, 0.08f));
            var mesh = new Mesh { name = "Faceted combat impact glint" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateSlashMesh()
        {
            var vertices = new List<Vector3>(20);
            var triangles = new List<int>(48);
            const int segments = 8;
            int first = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.Lerp(-65f, 65f, i / (float)segments) * Mathf.Deg2Rad;
                Vector3 direction = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                vertices.Add(direction);
                vertices.Add(direction * (1f - 0.12f * Mathf.Sin(Mathf.PI * i / segments)));
                if (i == 0) continue;
                int previous = first + (i - 1) * 2;
                int current = first + i * 2;
                triangles.Add(previous); triangles.Add(current); triangles.Add(current + 1);
                triangles.Add(previous); triangles.Add(current + 1); triangles.Add(previous + 1);
                triangles.Add(current + 1); triangles.Add(current); triangles.Add(previous);
                triangles.Add(previous + 1); triangles.Add(current + 1); triangles.Add(previous);
            }
            var mesh = new Mesh { name = "Instanced low-poly Guardian sword sweep" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddCrossSection(List<Vector3> vertices, float radius, float z)
        {
            vertices.Add(new Vector3(-radius, -radius, z));
            vertices.Add(new Vector3(radius, -radius, z));
            vertices.Add(new Vector3(radius, radius, z));
            vertices.Add(new Vector3(-radius, radius, z));
        }

        private MaterialPropertyBlock StrikeBlock(int batch, int count)
        {
            var weights = strikeWeights[batch];
            for (int i = 0; i < count; i++)
            {
                if (weights[i] <= 0) continue;
                strikeProperties.SetFloatArray(StrikeId, weights);
                return strikeProperties;
            }
            return null;
        }

        private void DrawFlagBatch(int team)
        {
            int count = flagBatchCounts[team];
            if (count == 0) return;
            var parameters = new RenderParams(teamMaterials[team]) { matProps = StrikeBlock(4 + team, count) };
            Graphics.RenderMeshInstanced(parameters, flagInfantryMesh, 0, flagBatches[team], count);
            flagBatchCounts[team] = 0;
        }

        private static void AddBox(List<Vector3> vertices, List<int> triangles, Vector3 center, Vector3 size)
        {
            AddOrientedBox(vertices, triangles, center, size, Quaternion.identity);
        }

        private static void AddOrientedBox(List<Vector3> vertices, List<int> triangles, Vector3 center, Vector3 size, Quaternion rotation)
        {
            int start = vertices.Count;
            Vector3 h = size * 0.5f;
            for (int z = -1; z <= 1; z += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int x = -1; x <= 1; x += 2)
                        vertices.Add(center + rotation * Vector3.Scale(h, new Vector3(x, y, z)));
            int[] faces = { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4,
                2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 };
            for (int i = 0; i < faces.Length; i++) triangles.Add(start + faces[i]);
        }

        private static void AddOctahedron(List<Vector3> vertices, List<int> triangles, Vector3 center, Vector3 size)
        {
            int start = vertices.Count;
            vertices.Add(center + Vector3.up * size.y);
            vertices.Add(center + Vector3.down * size.y);
            vertices.Add(center + Vector3.right * size.x);
            vertices.Add(center - Vector3.right * size.x);
            vertices.Add(center + Vector3.forward * size.z);
            vertices.Add(center - Vector3.forward * size.z);
            int[] faces = { 0,4,2, 0,3,4, 0,5,3, 0,2,5, 1,2,4, 1,4,3, 1,3,5, 1,5,2 };
            for (int i = 0; i < faces.Length; i++) triangles.Add(start + faces[i]);
        }

        private static void AddFacetedHelmet(List<Vector3> vertices, List<int> triangles, Vector3 center, float lowerRadius, float crownRadius, float height)
        {
            const int sides = 8;
            int start = vertices.Count;
            for (int ring = 0; ring < 3; ring++)
            {
                float t = ring * 0.5f;
                float radius = Mathf.Lerp(lowerRadius, crownRadius, t);
                float y = center.y + height * t;
                for (int side = 0; side < sides; side++)
                {
                    float angle = (side + 0.5f) * (Mathf.PI * 2f / sides);
                    vertices.Add(new Vector3(center.x + Mathf.Cos(angle) * radius, y, center.z + Mathf.Sin(angle) * radius));
                }
            }
            for (int ring = 0; ring < 2; ring++)
                for (int side = 0; side < sides; side++)
                {
                    int a = start + ring * sides + side;
                    int b = start + ring * sides + (side + 1) % sides;
                    int c = start + (ring + 1) * sides + side;
                    int d = start + (ring + 1) * sides + (side + 1) % sides;
                    triangles.Add(a); triangles.Add(c); triangles.Add(d);
                    triangles.Add(a); triangles.Add(d); triangles.Add(b);
                }
            int peak = vertices.Count;
            vertices.Add(new Vector3(center.x, center.y + height * 1.15f, center.z));
            for (int side = 0; side < sides; side++)
            {
                triangles.Add(start + sides * 2 + side);
                triangles.Add(peak);
                triangles.Add(start + sides * 2 + (side + 1) % sides);
            }
        }

        private static void AddRod(List<Vector3> vertices, List<int> triangles, Vector3 from, Vector3 to, float radius)
        {
            Vector3 delta = to - from;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            Vector3 half = new Vector3(radius, delta.magnitude * 0.5f, radius);
            Vector3 center = (from + to) * 0.5f;
            AddOrientedBox(vertices, triangles, center, half * 2, rotation);
        }

        private void DrawBox(Material material, float2 center, float2 size, float altitude, float height)
        {
            Graphics.RenderMesh(new RenderParams(material), unitMesh, 0, Matrix4x4.TRS(
                new Vector3(center.x, altitude, center.y), Quaternion.identity, new Vector3(size.x, height, size.y)));
        }

        private bool InView(Vector3 center, float radius)
        {
            for (int i = 0; i < viewPlanes.Length; i++)
                if (viewPlanes[i].GetDistanceToPoint(center) < -radius)
                    return false;
            return true;
        }

        private void DrawWalls()
        {
            if (map != wallMeshMap)
            {
                wallMeshMap = map;
                if (wallMesh != null) Destroy(wallMesh);
                wallMesh = null;
                var boxes = new List<CombineInstance>();
                foreach (var wall in map.Walls)
                {
                    AddWallBox(boxes, (wall.Min + wall.Max) * 0.5f, wall.Max - wall.Min, 0.6f, 1.2f);
                    for (float z = wall.Min.y + 1f; z < wall.Max.y; z += 2.2f)
                    {
                        AddWallBox(boxes, new float2(wall.Min.x - 0.35f, z), new float2(0.9f), 1.38f, 0.55f);
                        AddWallBox(boxes, new float2(wall.Max.x + 0.35f, z), new float2(0.9f), 1.38f, 0.55f);
                    }
                    float mid = (wall.Min.x + wall.Max.x) * 0.5f;
                    AddWallBox(boxes, new float2(mid, wall.Min.y), new float2(5, 1), 1.38f, 0.5f);
                    AddWallBox(boxes, new float2(mid, wall.Max.y), new float2(5, 1), 1.38f, 0.5f);
                }
                if (boxes.Count > 0)
                {
                    wallMesh = new Mesh { name = "Combined battlefield walls", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    wallMesh.CombineMeshes(boxes.ToArray());
                    wallMesh.UploadMeshData(true);
                }
            }
            if (wallMesh != null)
                Graphics.RenderMesh(new RenderParams(wallMaterial), wallMesh, 0, Matrix4x4.identity);
        }

        private void AddWallBox(List<CombineInstance> boxes, float2 center, float2 size, float altitude, float height)
        {
            boxes.Add(new CombineInstance
            {
                mesh = unitMesh,
                transform = Matrix4x4.TRS(new Vector3(center.x, altitude, center.y),
                    Quaternion.identity, new Vector3(size.x, height, size.y))
            });
        }

        private bool cinematicMetrics;
        private long lastCinematicLogTick;

        private void CaptureCinematicMetrics(BattleFrame frame, int visible)
        {
            if (!cinematicMetrics || frame.Tick < lastCinematicLogTick + 20) return;
            lastCinematicLogTick = frame.Tick;
            Debug.Log($"Cinematic tick={frame.Tick} fps={1000f / hudFrameMilliseconds:F1} visible={visible} alive={frame.Positions.Length}");
        }

        private void DrawScenery()
        {
            Graphics.RenderMeshInstanced(new RenderParams(treeMaterial), treeMesh, 0, sceneryMatrices, sceneryMatrices.Length);
            Graphics.RenderMesh(new RenderParams(ridgeMaterial), ridgeMesh, 0, Matrix4x4.identity);
            Graphics.RenderMesh(new RenderParams(ridgeWireMaterial), ridgeWireMesh, 0, Matrix4x4.identity);
        }

        private void InitializeScenery()
        {
            Vector3[] corners =
            {
                new Vector3(-126, 0, -82), new Vector3(-126, 0, 82), new Vector3(126, 0, -82), new Vector3(126, 0, 82),
                new Vector3(-135, 0, 0), new Vector3(135, 0, 0), new Vector3(0, 0, -78), new Vector3(0, 0, 78)
            };
            for (int i = 0; i < corners.Length; i++)
                sceneryMatrices[i] = Matrix4x4.TRS(corners[i], Quaternion.Euler(0, i * 41, 0),
                    new Vector3(1.25f, 1.55f + (i % 3) * 0.15f, 1.25f));
        }

        private static Mesh CreateTreeMesh()
        {
            var vertices = new List<Vector3>(80);
            var triangles = new List<int>(160);
            AddBox(vertices, triangles, new Vector3(0, 0.9f, 0), new Vector3(0.3f, 1.8f, 0.3f));
            AddOctahedron(vertices, triangles, new Vector3(0, 2.3f, 0), new Vector3(0.95f, 1.1f, 0.95f));
            AddOctahedron(vertices, triangles, new Vector3(0.15f, 3.15f, 0.1f), new Vector3(0.62f, 0.9f, 0.62f));
            var mesh = new Mesh { name = "Low-poly field tree" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void ApplyAccentMask(Mesh mesh, List<Vector3> vertices)
        {
            var colors = new List<Color32>(vertices.Count);
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 point = vertices[i];
                bool bootOrWeapon = point.y < 0.25f || (point.z > 0.14f && point.x > 0.12f && point.x < 0.34f);
                colors.Add(bootOrWeapon ? new Color32(34, 52, 78, 0) : new Color32(255, 255, 255, 0));
            }
            mesh.SetColors(colors);
        }

        private static Mesh CreateDistantRidgeMesh(out Mesh wire)
        {
            var vertices = new List<Vector3>(400);
            var triangles = new List<int>(600);
            var lines = new List<int>(800);
            AddMountainLayer(vertices, triangles, lines, true, -265, 265, 235, 24, 0, 12);
            AddMountainLayer(vertices, triangles, lines, true, -290, 290, 310, 38, 1, 43);
            AddMountainLayer(vertices, triangles, lines, true, -260, 260, -285, 27, 0, 21);
            AddMountainLayer(vertices, triangles, lines, false, -215, 215, -260, 46, 0, 7);
            AddMountainLayer(vertices, triangles, lines, false, -195, 195, -225, 30, 0, 33);
            var mesh = new Mesh { name = "Low-poly mountain horizon" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            var colors = new List<Color32>(vertices.Count);
            for (int i = 0; i < vertices.Count; i++)
            {
                byte altitude = (byte)Mathf.RoundToInt(Mathf.Lerp(54f, 255f, Mathf.Clamp01(vertices[i].y / 48f)));
                colors.Add(new Color32(40, 120, altitude, 255));
            }
            mesh.SetColors(colors);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            wire = new Mesh { name = "Mountain ridge wireframe" };
            var wireVertices = new List<Vector3>(vertices.Count);
            for (int i = 0; i < vertices.Count; i++) wireVertices.Add(vertices[i] + Vector3.up * 0.045f);
            wire.SetVertices(wireVertices);
            wire.SetIndices(lines, MeshTopology.Lines, 0);
            wire.RecalculateBounds();
            return mesh;
        }

        private static void AddMountainLayer(List<Vector3> vertices, List<int> triangles, List<int> lines, bool alongX,
            float left, float right, float depth, float height, float floor, float seed)
        {
            const int peaks = 64;
            float side = Mathf.Sign(depth);
            float halfSlope = Mathf.Clamp(height * 1.25f, 18f, 32f);
            int start = vertices.Count;
            for (int i = 0; i <= peaks; i++)
            {
                float x = Mathf.Lerp(left, right, i / (float)peaks);
                float peak = 0.32f + 0.68f * Mathf.Abs(Mathf.Sin(i * 0.73f + seed) * Mathf.Cos(i * 0.27f + seed));
                float offset = Mathf.Sin(i * 0.21f + seed) * 7f;
                Vector3 high = alongX ? new Vector3(x, floor + peak * height, depth + offset) : new Vector3(depth + offset, floor + peak * height, x);
                Vector3 nearFoot = alongX ? new Vector3(x, -0.5f, depth + offset - side * halfSlope) : new Vector3(depth + offset - side * halfSlope, -0.5f, x);
                Vector3 farFoot = alongX ? new Vector3(x, -0.5f, depth + offset + side * halfSlope) : new Vector3(depth + offset + side * halfSlope, -0.5f, x);
                vertices.Add(high);
                vertices.Add(nearFoot);
                vertices.Add(farFoot);
                int top = start + i * 3;
                if (i % 2 == 0)
                {
                    lines.Add(top); lines.Add(top + 1);
                    lines.Add(top); lines.Add(top + 2);
                }
                if (i == 0) continue;
                int previous = top - 3;
                lines.Add(previous); lines.Add(top);
                if (i % 2 == 0)
                {
                    lines.Add(previous + 1); lines.Add(top + 1);
                    lines.Add(previous + 2); lines.Add(top + 2);
                    lines.Add(previous); lines.Add(top + 1);
                    lines.Add(previous); lines.Add(top + 2);
                }
                triangles.Add(previous); triangles.Add(top + 1); triangles.Add(top);
                triangles.Add(previous); triangles.Add(previous + 1); triangles.Add(top + 1);
                triangles.Add(previous); triangles.Add(top); triangles.Add(top + 2);
                triangles.Add(previous); triangles.Add(top + 2); triangles.Add(previous + 2);
            }
        }

        private void UpdateCameraControls(Mouse mouse, Keyboard keyboard)
        {
            if (mouse == null)
                return;

            Vector2 pointer = mouse.position.ReadValue();
            if (mouse.middleButton.wasPressedThisFrame && !IsPointerOverUi(pointer))
                rightPressPosition = pointer;
            if (mouse.middleButton.isPressed && !IsPointerOverUi(pointer))
            {
                Vector2 delta = pointer - rightPressPosition;
                Vector3 right = viewCamera.transform.right;
                right.y = 0;
                right.Normalize();
                Vector3 forward = viewCamera.transform.forward;
                forward.y = 0;
                forward.Normalize();
                float panPerPixel = cameraDistance / Mathf.Max(1, Screen.height) *
                    2f * Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * (cameraPanSpeed / 48f);
                cameraTarget = ClampCameraTarget(cameraTarget - right * delta.x * panPerPixel + forward * delta.y * panPerPixel);
                ApplyCameraPose();
                rightPressPosition = pointer;
            }

            if (mouse.rightButton.wasPressedThisFrame && !IsPointerOverUi(pointer))
            {
                rightPressPosition = pointer;
                rightGestureStart = pointer;
                rightRotating = false;
                rightGestureConsumed = false;
                rightPressOverUi = false;
            }
            else if (mouse.rightButton.wasPressedThisFrame)
                rightPressOverUi = true;
            if (mouse.rightButton.isPressed && !IsPointerOverUi(pointer))
            {
                Vector2 delta = pointer - rightPressPosition;
                if ((pointer - rightGestureStart).sqrMagnitude > 16 || rightRotating)
                {
                    rightRotating = true;
                    rightGestureConsumed = true;
                    cameraYaw += delta.x * 0.28f;
                    cameraPitch = Mathf.Clamp(cameraPitch - delta.y * 0.22f, 18f, 70f);
                    ApplyCameraPose();
                }
                rightPressPosition = pointer;
            }
            if (mouse.rightButton.wasReleasedThisFrame && rightRotating)
            {
                rightGestureConsumed = true;
                rightRotating = false;
            }

            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f && !IsPointerOverUi(pointer))
            {
                cameraDistance = Mathf.Clamp(cameraDistance * Mathf.Exp(-wheel * 0.0012f), 32f, MaxCameraDistance);
                ApplyCameraPose();
            }

            if (keyboard != null && !IsAnyTextFieldFocused())
            {
                Vector3 pan = Vector3.zero;
                pan += viewCamera.transform.right * ((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0));
                pan += viewCamera.transform.forward * ((keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
                pan.y = 0;
                if (pan.sqrMagnitude > 0)
                {
                    cameraTarget = ClampCameraTarget(cameraTarget + pan.normalized * cameraPanSpeed * Time.unscaledDeltaTime);
                    ApplyCameraPose();
                }
            }
        }

        private void UpdateCinematicCamera()
        {
            cinematicElapsed = Frame.Tick * BattleSimulation.TickSeconds + elapsed;
            int next = 1;
            while (next < CinematicShots.Length - 1 && cinematicElapsed > CinematicShots[next].Time)
                next++;
            CameraShot from = CinematicShots[next - 1];
            CameraShot to = CinematicShots[next];
            float duration = Mathf.Max(0.001f, to.Time - from.Time);
            float t = Mathf.Clamp01((cinematicElapsed - from.Time) / duration);
            t = t * t * (3f - 2f * t);
            cameraTarget = Vector3.Lerp(from.Target, to.Target, t);
            cameraYaw = Mathf.LerpAngle(from.Yaw, to.Yaw, t);
            cameraPitch = Mathf.Lerp(from.Pitch, to.Pitch, t);
            cameraDistance = Mathf.Lerp(from.Distance, to.Distance, t);
            ApplyCameraPose();
            if (cinematicElapsed >= CinematicShots[CinematicShots.Length - 1].Time)
                cinematicCameraActive = false;
        }

        private readonly struct CameraShot
        {
            public readonly float Time;
            public readonly Vector3 Target;
            public readonly float Yaw;
            public readonly float Pitch;
            public readonly float Distance;

            public CameraShot(float time, Vector3 target, float yaw, float pitch, float distance)
            {
                Time = time;
                Target = target;
                Yaw = yaw;
                Pitch = pitch;
                Distance = distance;
            }
        }

        private struct DeathVisual
        {
            public Vector3 Position;
            public Quaternion Facing;
            public UnitKind Kind;
            public int Team;
            public float StartedAt;
        }

        private static bool IsAnyTextFieldFocused() => !string.IsNullOrEmpty(GUI.GetNameOfFocusedControl());

        private bool IsPointerOverUi(Vector2 pointer)
        {
            float y = Screen.height - pointer.y;
            if (y <= HudHeight)
                return true;
            if (showMinimap && MinimapRect.Contains(new Vector2(pointer.x, y)))
                return true;
            return settingsOpen && SettingsRect.Contains(new Vector2(pointer.x, y));
        }

        private static Rect MinimapRect
        {
            get
            {
                float width = Mathf.Clamp(Screen.width * 0.22f, 160f, 350f);
                float height = width * 0.68f;
                return new Rect(Screen.width - width - 12f, Screen.height - height - 12f, width, height);
            }
        }
        private static Rect SettingsRect => new Rect(Screen.width - 250, 132, 236, 122);

        private void ReadPointer(bool extendSelection)
        {
            var mouse = Mouse.current;
            if (mouse == null)
                return;

            Vector2 pointer = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                leftPressPosition = pointer;
                selectionPointer = pointer;
                leftPressOverUi = IsPointerOverUi(pointer);
                extendBoxSelection = extendSelection;
                leftDragging = false;
            }
            if (mouse.leftButton.isPressed && !leftPressOverUi)
            {
                if ((pointer - leftPressPosition).sqrMagnitude > 36)
                    leftDragging = true;
                selectionPointer = pointer;
            }
            if (mouse.leftButton.wasReleasedThisFrame)
            {
                if (!leftPressOverUi && leftDragging)
                    SelectSquadsInScreenRect(ScreenRect(leftPressPosition, pointer), extendBoxSelection);
                else if (!leftPressOverUi && TryGroundPoint(pointer, out float2 point))
                {
                    if (InspectingNeighbors)
                        simulation.InspectUnit(point, 1.1f);
                    else
                        SelectSquad(point, extendBoxSelection);
                }
                leftDragging = false;
                leftPressOverUi = false;
            }

            if (mouse.rightButton.wasReleasedThisFrame)
            {
                if (!rightPressOverUi && !rightGestureConsumed && !IsPointerOverUi(pointer) && selectedSquads.Count > 0 && TryGroundPoint(pointer, out float2 point))
                    QueueSelectedMove(point);
                rightGestureConsumed = false;
                rightPressOverUi = false;
            }
        }

        private static Rect ScreenRect(Vector2 a, Vector2 b) =>
            Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));

        private bool TryGroundPoint(Vector2 pointer, out float2 point)
        {
            point = default;
            Ray ray = viewCamera.ScreenPointToRay(pointer);
            if (!ground.Raycast(ray, out float distance))
                return false;
            Vector3 hit = ray.GetPoint(distance);
            point = new float2(hit.x, hit.z);
            return true;
        }

        private void QueueSelectedMove(float2 point)
        {
            var frame = Frame;
            if (selectedSquads.Count == 1)
            {
                simulation.TryQueueMove(selectedSquads[0], point);
                return;
            }

            if (selectedSquads.Count == 2)
            {
                int first = selectedSquads[0];
                int second = selectedSquads[1];
                var separation = new float2(0, (Columns + 1) * 0.5f);
                if (frame.GetSquad(first).Center.y > frame.GetSquad(second).Center.y)
                    separation = -separation;
                simulation.TryQueueMove(first, point - separation);
                simulation.TryQueueMove(second, point + separation);
                return;
            }

            float2 center = float2.zero;
            for (int i = 0; i < selectedSquads.Count; i++)
                center += frame.GetSquad(selectedSquads[i]).Center;
            center /= selectedSquads.Count;
            for (int i = 0; i < selectedSquads.Count; i++)
            {
                int squad = selectedSquads[i];
                simulation.TryQueueMove(squad, point + frame.GetSquad(squad).Center - center);
            }
        }

        private void SelectSquad(float2 point, bool extendSelection)
        {
            int squad = PickSquad(point);
            if (!extendSelection)
                selectedSquads.Clear();
            if (squad >= 0)
            {
                if (extendSelection && selectedSquads.Remove(squad))
                    return;
                if (!selectedSquads.Contains(squad))
                    selectedSquads.Add(squad);
            }
        }

        private void SelectSquadsInScreenRect(Rect screenRect, bool extendSelection)
        {
            if (!extendSelection)
                selectedSquads.Clear();
            var frame = Frame;
            if (squadScreenMin.Length < frame.SquadCount)
            {
                System.Array.Resize(ref squadScreenMin, frame.SquadCount);
                System.Array.Resize(ref squadScreenMax, frame.SquadCount);
                System.Array.Resize(ref squadScreenBoundsValid, frame.SquadCount);
            }
            System.Array.Clear(squadScreenBoundsValid, 0, frame.SquadCount);
            for (int row = 0; row < frame.Positions.Length; row++)
            {
                int squad = frame.GetUnitSquad(row);
                float2 world = frame.Positions[row];
                Vector3 screen = viewCamera.WorldToScreenPoint(new Vector3(world.x, 0, world.y));
                if (screen.z <= 0)
                    continue;
                var point = new Vector2(screen.x, screen.y);
                if (!squadScreenBoundsValid[squad])
                {
                    squadScreenMin[squad] = point;
                    squadScreenMax[squad] = point;
                    squadScreenBoundsValid[squad] = true;
                }
                else
                {
                    squadScreenMin[squad] = Vector2.Min(squadScreenMin[squad], point);
                    squadScreenMax[squad] = Vector2.Max(squadScreenMax[squad], point);
                }
            }
            for (int index = 0; index < frame.SquadCount; index++)
            {
                if (!squadScreenBoundsValid[index])
                    continue;
                Rect memberBounds = Rect.MinMaxRect(squadScreenMin[index].x, squadScreenMin[index].y,
                    squadScreenMax[index].x, squadScreenMax[index].y);
                if (!screenRect.Overlaps(memberBounds, true))
                    continue;
                if (extendSelection && !selectedSquads.Remove(index))
                    selectedSquads.Add(index);
                else if (!extendSelection)
                    selectedSquads.Add(index);
            }
        }

        private int PickSquad(float2 point)
        {
            var frame = Frame;
            int squad = -1;
            float nearest = float.MaxValue;
            var query = frame.QueryRadius(point, 1.15f);
            while (query.MoveNext())
            {
                float distance = math.distancesq(frame.Positions[query.Current], point);
                if (distance < nearest)
                {
                    squad = frame.GetUnitSquad(query.Current);
                    nearest = distance;
                }
            }
            if (squad >= 0)
                return squad;

            for (int index = 0; index < frame.SquadCount; index++)
            {
                float2 delta = math.abs(point - frame.GetSquad(index).Center);
                float distance = math.lengthsq(delta);
                if (math.cmax(delta) <= PickRadius && distance < nearest)
                {
                    squad = index;
                    nearest = distance;
                }
            }
            return squad;
        }

        private void TogglePause()
        {
            Paused = !Paused;
            elapsed = 0;
        }

        internal void StepWhilePaused()
        {
            if (Paused)
            {
                simulation.Step();
                CaptureAttackTrails();
            }
        }

        private void CaptureAttackTrails()
        {
            foreach (var attack in simulation.ReadFrame().Attacks)
            {
                if (attack.Kind == UnitKind.Archer)
                {
                    continue;
                }

                int slot = (int)(uint)attack.AttackerId;
                float2 direction = attack.End - attack.Start;
                if ((uint)slot < strikeIds.Length && math.lengthsq(direction) > 0.0001f)
                {
                    strikeIds[slot] = attack.AttackerId;
                    strikeTicks[slot] = Frame.Tick;
                    strikeFacing[slot] = Quaternion.LookRotation(new Vector3(direction.x, 0, direction.y));
                }
                int index = nextAttackTrail;
                attackTrails[index] = attack;
                attackExpiry[index] = Frame.Tick * BattleSimulation.TickSeconds + AttackVisualDuration;
                nextAttackTrail = (index + 1) % AttackTrailCapacity;
            }
        }

        private void DrawAttackTrails(float now)
        {

            for (int index = 0; index < attackTrails.Length; index++)
            {
                if (attackExpiry[index] <= now)
                    continue;

                AttackEvent attack = attackTrails[index];
                float2 delta = attack.End - attack.Start;
                float distance = math.length(delta);
                if (distance < 0.001f)
                    continue;

                int team = attack.Team;
                float progress = Mathf.Clamp01(1f - (attackExpiry[index] - now) / AttackVisualDuration);
                if (progress > 0.12f && progress < 0.62f)
                {
                    float sweep = (progress - 0.12f) * 2f;
                    var origin = new Vector3(attack.Start.x, 0.96f, attack.Start.y);
                    AddSlash(team, origin, delta, sweep, attack.Kind == UnitKind.Guardian);
                }
                float impactProgress = 1f - (attackExpiry[index] - now) / AttackVisualDuration;
                if (impactProgress >= 0.1f && impactProgress < 0.6f && hitFlashCount < hitFlashBatches.Length)
                {
                    float scale = Mathf.Lerp(0.8f, 0.32f, impactProgress / 0.6f);
                    hitFlashBatches[hitFlashCount++] = Matrix4x4.TRS(
                        new Vector3(attack.End.x, 0.86f, attack.End.y), Quaternion.Euler(45f, impactProgress * 360f, 0),
                        Vector3.one * scale);
                }
            }

            for (int team = 0; team < TeamCount; team++)
            {
                DrawAttackBatch(team);
                DrawSlashBatch(team);
            }
            if (hitFlashCount > 0)
            {
                Graphics.RenderMeshInstanced(new RenderParams(hitFlashMaterial), hitFlashMesh, 0, hitFlashBatches, hitFlashCount);
                hitFlashCount = 0;
            }
        }

        private void DrawArrowProjectiles(BattleFrame frame, float alpha)
        {
            for (int i = 0; i < frame.ArrowCount; i++)
            {
                Arrow arrow = frame.GetArrow(i);
                AttackEvent shot = arrow.Shot;
                float distance = math.distance(shot.Start, shot.End);
                if (distance < 0.001f) continue;
                float progress = 1f - (arrow.ImpactTick - frame.Tick - alpha) / Arrow.FlightTicks;
                float tail = Mathf.Max(0f, progress - 2.2f / distance);
                Vector3 start = ProjectilePoint(shot, tail);
                Vector3 end = ProjectilePoint(shot, progress);
                if (InView((start + end) * 0.5f, (start - end).magnitude * 0.5f + 0.1f))
                    AddAttackSegment(shot.Team, start, end, 0.035f);
            }

            foreach (float2 hit in frame.ArrowHits)
            {
                if (hitFlashCount == hitFlashBatches.Length) break;
                hitFlashBatches[hitFlashCount++] = Matrix4x4.TRS(
                    new Vector3(hit.x, 0.86f, hit.y), Quaternion.Euler(45f, 45f, 0), Vector3.one * 0.44f);
            }
        }

        private static Vector3 ProjectilePoint(AttackEvent attack, float progress)
        {
            float arcHeight = Mathf.Clamp(math.distance(attack.Start, attack.End) * 0.22f, 1.2f, 5f);
            float arc = 4f * progress * (1f - progress) * arcHeight;
            return new Vector3(
                Mathf.Lerp(attack.Start.x, attack.End.x, progress),
                0.85f + arc,
                Mathf.Lerp(attack.Start.y, attack.End.y, progress));
        }

        private void AddAttackSegment(int team, Vector3 start, Vector3 end, float width)
        {
            Vector3 delta = end - start;
            float length = delta.magnitude;
            if (length < 0.001f)
                return;

            Quaternion rotation = Quaternion.LookRotation(delta / length);
            Vector3 center = (start + end) * 0.5f;
            attackBatches[team][attackBatchCounts[team]++] = Matrix4x4.TRS(center, rotation,
                new Vector3(width, width, Mathf.Max(width, length)));
            if (attackBatchCounts[team] == BatchSize)
                DrawAttackBatch(team);
        }

        private void DrawAttackBatch(int team)
        {
            int count = attackBatchCounts[team];
            if (count == 0)
                return;

            Graphics.RenderMeshInstanced(new RenderParams(teamMaterials[team]), attackVisualMesh, 0,
                attackBatches[team], count);
            attackBatchCounts[team] = 0;
        }

        private void AddSlash(int team, Vector3 origin, float2 direction, float sweep, bool sword)
        {
            if (slashBatchCounts[team] == BatchSize) DrawSlashBatch(team);
            Vector3 forward = new Vector3(direction.x, 0, direction.y);
            if (forward.sqrMagnitude < 0.0001f) return;
            slashBatches[team][slashBatchCounts[team]++] = Matrix4x4.TRS(
                origin, Quaternion.LookRotation(forward) * Quaternion.Euler(
                    Mathf.Lerp(-44f, 12f, sweep), Mathf.Lerp(35f, -35f, sweep), sword ? 30f : 72f),
                new Vector3(sword ? 0.83f : 0.39f, 1f, sword ? 1.08f : 1.35f));
        }

        private void DrawSlashBatch(int team)
        {
            int count = slashBatchCounts[team];
            if (count == 0) return;
            Graphics.RenderMeshInstanced(new RenderParams(hitFlashMaterial), slashMesh, 0, slashBatches[team], count);
            slashBatchCounts[team] = 0;
        }

        private void CaptureFrame()
        {
            if (!recording || externalCapture || Time.unscaledTime < nextCapture)
                return;

            string path = System.IO.Path.Combine(recordingDirectory, $"frame_{recordedFrames++:D5}.png");
            ScreenCapture.CaptureScreenshot(path);
            nextCapture = Time.unscaledTime + CaptureInterval;
        }

        private void CaptureStillIfRequested()
        {
            float simulationSeconds = Frame.Tick * BattleSimulation.TickSeconds;
            bool multiple = stillAtSeconds.Length > 1;
            bool capturedAny = false;
            for (int i = 0; i < stillAtSeconds.Length; i++)
            {
                if (stillCapturedTimes[i] || simulationSeconds < stillAtSeconds[i]) continue;
                string path = multiple
                    ? System.IO.Path.Combine(stillPath, $"astral-{stillAtSeconds[i]:00.0}s.png")
                    : stillPath;
                string fullPath = System.IO.Path.GetFullPath(path);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath));
                ScreenCapture.CaptureScreenshot(fullPath);
                stillCapturedTimes[i] = true;
                capturedAny = true;
                Debug.Log($"BattleScale still captured: {fullPath} at simulation time {simulationSeconds:F2}s");
            }
            if (capturedAny && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-stillQuit") >= 0 &&
                System.Array.TrueForAll(stillCapturedTimes, captured => captured))
                recordingQuitAt = Time.unscaledTime + 1f;
        }

        internal void CaptureVisualEventsAfterStep() => CaptureAttackTrails();

        private static string CommandArgument(string[] args, string name)
        {
            int index = System.Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private void OnGUI()
        {
            if (hudMode == 2)
                return;

            var frame = Frame;
            DrawPerformanceHud(frame);
            float hudScale = Mathf.Clamp(Screen.height / 1080f, 0.55f, 1.15f);
            Rect shortcuts = ShortcutRect(hudScale);
            DrawHudPanel(shortcuts);
            GUI.Label(new Rect(shortcuts.x + 10 * hudScale, shortcuts.y + 6 * hudScale,
                shortcuts.width - 20 * hudScale, shortcuts.height - 12 * hudScale),
                "SPACE  PAUSE    B  RESET    M  MAP\nC  CAMERA    F1–F3  HUD",
                GetShortcutStyle(hudScale));
            for (int row = 0; row < selectedSquads.Count; row++)
            {
                int index = selectedSquads[row];
                var squad = frame.GetSquad(index);
                string label = $"Squad {index + 1}";
                GUI.Label(new Rect(14 * hudScale, shortcuts.y - (selectedSquads.Count - row) * 22 * hudScale,
                    shortcuts.width - 24 * hudScale, 22 * hudScale), $"{label}  ·  {OrderStatus(frame, index)}");
                DrawMarker(squad.Center, (index + 1).ToString());
                if (!squad.Center.Equals(squad.Destination))
                    DrawMarker(squad.Destination, "+");
            }
            if (leftDragging)
                DrawSelectionRectangle(ScreenRect(leftPressPosition, selectionPointer));
            if (showMinimap)
                DrawMinimap(frame);
            if (settingsOpen)
                DrawSettingsPanel();
        }

        private static Rect ShortcutRect(float scale)
        {
            float width = Mathf.Min(Screen.width * 0.48f, 700f * scale);
            float height = Mathf.Clamp(48f * scale, 32f, 56f);
            return new Rect(12f * scale, Screen.height - height - 12f * scale, width, height);
        }

        private GUIStyle GetShortcutStyle(float scale)
        {
            if (shortcutStyle == null)
            {
                shortcutStyle = new GUIStyle(GUI.skin.label);
                shortcutStyle.normal.textColor = new Color(0.82f, 0.88f, 0.96f);
                shortcutStyle.wordWrap = true;
            }
            shortcutStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(14 * scale), 10, 16);
            return shortcutStyle;
        }

        private void DrawSettingsPanel()
        {
            GUI.Box(SettingsRect, "Settings");
            GUI.Label(new Rect(SettingsRect.x + 12, SettingsRect.y + 28, 110, 20), $"Pan speed {cameraPanSpeed:F0}");
            cameraPanSpeed = GUI.HorizontalSlider(new Rect(SettingsRect.x + 122, SettingsRect.y + 33, 100, 18), cameraPanSpeed, 10, 100);
            GUI.Label(new Rect(SettingsRect.x + 12, SettingsRect.y + 52, 110, 20), $"LOD distance {lodDistance:F0} m");
            lodDistance = GUI.HorizontalSlider(new Rect(SettingsRect.x + 122, SettingsRect.y + 57, 100, 18), lodDistance, 60, 180);
            if (GUI.Button(new Rect(SettingsRect.x + 12, SettingsRect.y + 82, 100, 24), showMinimap ? "Hide minimap" : "Show minimap"))
                showMinimap = !showMinimap;
            GUI.Label(new Rect(SettingsRect.x + 122, SettingsRect.y + 84, 100, 20), "F4 close");
        }

        private void DrawPerformanceHud(BattleFrame frame)
        {
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.55f, 1.15f);
            EnsureHudStyles(scale);
            float panelWidth = Screen.width * 0.40f;
            float panelHeight = Mathf.Max(Screen.height * (hudMode == 0 ? 0.27f : 0.38f),
                (hudMode == 0 ? 250f : 360f) * scale);
            Rect panel = new Rect(12 * scale, 12 * scale, panelWidth, panelHeight);
            DrawHudPanel(panel);
            DrawArmyPanel(frame);

            GUI.Label(new Rect(panel.x + 20 * scale, panel.y + 8 * scale, panel.width - 40 * scale, 40 * scale),
                hudMode == 0 ? "BATTLESCALE" : "BATTLESCALE  ·  PROFILER", performanceTitleStyle);
            GUI.Label(new Rect(panel.x + 20 * scale, panel.y + 63 * scale, 160 * scale, 36 * scale), "FPS", performanceDetailStyle);
            GUI.Label(new Rect(panel.x + 20 * scale, panel.y + 84 * scale, panel.width * 0.48f, 80 * scale),
                hudFpsText, performanceMetricsStyle);
            GUI.Label(new Rect(panel.x + panel.width * 0.52f, panel.y + 63 * scale, panel.width * 0.43f, 42 * scale), "TICK CPU", performanceDetailStyle);
            GUI.Label(new Rect(panel.x + panel.width * 0.52f, panel.y + 84 * scale, panel.width * 0.43f, 80 * scale),
                hudTickText, performanceTickStyle);

            float lineY = panel.y + 166 * scale;
            DrawHudLabel(panel, lineY, hudFrameText, scale);
            DrawHudLabel(panel, lineY + 32 * scale, hudGridText, scale);
            if (hudMode == 1)
            {
                DrawHudLabel(panel, lineY + 64 * scale, hudPercentileText, scale);
                DrawHudLabel(panel, lineY + 96 * scale, hudPhaseText, scale);
                DrawHudLabel(panel, lineY + 128 * scale, hudGcText, scale);
                DrawHudLabel(panel, lineY + 160 * scale, hudDrawCallsText, scale);
            }
        }

        private void RecordTickMetrics(float tickMilliseconds, BattleFrame frame)
        {
            int index = metricSampleCursor;
            tickSamples[index] = tickMilliseconds;
            var phases = frame.StepMetrics;
            movementSamples[index] = (float)phases.UnitMotionMilliseconds;
            avoidanceSamples[index] = (float)phases.AvoidanceSolveMilliseconds;
            combatSamples[index] = (float)phases.CombatResolveMilliseconds;
            gridSamples[index] = (float)frame.GridBuildMilliseconds;
            metricSampleCursor = (index + 1) % ProfilerSampleCapacity;
            metricSampleCount = Mathf.Min(metricSampleCount + 1, ProfilerSampleCapacity);
        }

        private void RefreshHudText()
        {
            bool hasFrame = !Paused && hudFrameMilliseconds > 0f;
            bool hasGrid = !Paused && hudHasGrid;
            bool hasTick = !Paused && hudHasTick;
            hudFrameText = $"FRAME TIME   {(hasFrame ? $"{hudFrameMilliseconds:F2} ms" : "—")}";
            hudGridText = $"GRID BUILD   {(hasGrid ? $"{hudGridMilliseconds:F2} ms" : "—")}";
            hudPercentileText = $"TICK P95 / P99   {(hasTick ? $"{hudTickP95:F2} / {hudTickP99:F2} ms" : "—")}";
            hudPhaseText = $"MOVE / ORCA / COMBAT   {(!Paused && hudHasPhases ? $"{hudMovementMilliseconds:F2} / {hudAvoidanceMilliseconds:F2} / {hudCombatMilliseconds:F2} ms" : "—")}";
            hudGcText = $"GC ALLOC   {(!Paused && hudHasGc ? $"{hudGcBytes / 1024f:F1} KB / 0.5 s" : "—")}";
            hudFpsText = hasFrame ? $"{1000f / hudFrameMilliseconds:F1}" : "—";
            hudTickText = hasTick ? $"{hudTickMilliseconds:F2} ms" : "—";
            var frame = Frame;
            hudActiveText = $"ACTIVE UNITS   {frame.Positions.Length:N0}";
            hudDrawCallsText = $"DRAW CALLS   —      {hudActiveText}";
            armyBlueText = $"{frame.GetLivingCount(1):N0}";
            armyRedText = $"{frame.GetLivingCount(0):N0}";
            armyTotalText = $"{frame.Positions.Length:N0} UNITS";
        }

        private static bool HasSamples(float[] samples, int count)
        {
            for (int i = 0; i < count; i++) if (samples[i] > 0f) return true;
            return false;
        }

        private static float Average(float[] samples, int count)
        {
            float total = 0f;
            for (int i = 0; i < count; i++) total += samples[i];
            return total / Mathf.Max(1, count);
        }

        private static float Percentile(float[] samples, int count, float percentile)
        {
            Span<float> ordered = stackalloc float[ProfilerSampleCapacity];
            for (int i = 0; i < count; i++) ordered[i] = samples[i];
            for (int i = 1; i < count; i++)
            {
                float value = ordered[i];
                int j = i - 1;
                while (j >= 0 && ordered[j] > value) { ordered[j + 1] = ordered[j]; j--; }
                ordered[j + 1] = value;
            }
            int rank = Mathf.Clamp(Mathf.CeilToInt(percentile * count) - 1, 0, count - 1);
            return ordered[rank];
        }

        private void EnsureHudStyles(float scale)
        {
            if (performanceTitleStyle == null) performanceTitleStyle = new GUIStyle(GUI.skin.label);
            if (performanceMetricsStyle == null) performanceMetricsStyle = new GUIStyle(GUI.skin.label);
            if (performanceTickStyle == null) performanceTickStyle = new GUIStyle(GUI.skin.label);
            if (performanceDetailStyle == null) performanceDetailStyle = new GUIStyle(GUI.skin.label);
            performanceTitleStyle.fontSize = Mathf.RoundToInt(38 * scale);
            performanceTitleStyle.fontStyle = FontStyle.Bold;
            performanceTitleStyle.alignment = TextAnchor.MiddleLeft;
            performanceTitleStyle.padding = new RectOffset(0, 0, 0, 0);
            performanceTitleStyle.normal.textColor = Color.white;
            performanceMetricsStyle.fontSize = Mathf.RoundToInt(70 * scale);
            performanceMetricsStyle.fontStyle = FontStyle.Bold;
            performanceMetricsStyle.alignment = TextAnchor.MiddleLeft;
            performanceMetricsStyle.padding = new RectOffset(0, 0, 0, 0);
            performanceMetricsStyle.normal.textColor = new Color32(0, 234, 255, 255);
            performanceTickStyle.fontSize = Mathf.RoundToInt(70 * scale);
            performanceTickStyle.fontStyle = FontStyle.Bold;
            performanceTickStyle.alignment = TextAnchor.MiddleLeft;
            performanceTickStyle.padding = new RectOffset(0, 0, 0, 0);
            performanceTickStyle.normal.textColor = Color.white;
            performanceDetailStyle.fontSize = Mathf.RoundToInt(30 * scale);
            performanceDetailStyle.fontStyle = FontStyle.Bold;
            performanceDetailStyle.alignment = TextAnchor.MiddleLeft;
            performanceDetailStyle.padding = new RectOffset(0, 0, 0, 0);
            performanceDetailStyle.normal.textColor = Color.white;
            if (armyBlueStyle == null) armyBlueStyle = new GUIStyle(GUI.skin.label);
            if (armyRedStyle == null) armyRedStyle = new GUIStyle(GUI.skin.label);
            if (armyTotalStyle == null) armyTotalStyle = new GUIStyle(GUI.skin.label);
            if (armyHeaderStyle == null) armyHeaderStyle = new GUIStyle(GUI.skin.label);
            armyBlueStyle.fontSize = armyRedStyle.fontSize = Mathf.RoundToInt(34 * scale);
            armyBlueStyle.fontStyle = armyRedStyle.fontStyle = FontStyle.Bold;
            armyBlueStyle.normal.textColor = armyRedStyle.normal.textColor = Color.white;
            armyHeaderStyle.fontSize = Mathf.RoundToInt(16 * scale);
            armyHeaderStyle.fontStyle = FontStyle.Bold;
            armyHeaderStyle.alignment = TextAnchor.MiddleCenter;
            armyTotalStyle.fontSize = Mathf.RoundToInt(28 * scale);
            armyTotalStyle.fontStyle = FontStyle.Bold;
            armyTotalStyle.alignment = TextAnchor.MiddleCenter;
            armyTotalStyle.normal.textColor = Color.white;
        }

        private static void DrawHudPanel(Rect rect)
        {
            GUI.color = new Color32(6, 21, 45, 217);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color32(71, 124, 184, 255);
            const float border = 2f;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, border), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - border, rect.width, border), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, border, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - border, rect.y, border, rect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawHudLabel(Rect panel, float y, string text, float scale)
        {
            GUI.Label(new Rect(panel.x + 20 * scale, y, panel.width - 40 * scale, 34 * scale), text, performanceDetailStyle);
        }

        private void DrawArmyPanel(BattleFrame frame)
        {
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.55f, 1.15f);
            float width = Screen.width * 0.46f;
            Rect panel = new Rect(Screen.width * 0.52f, 12 * scale, width, 108 * scale);
            DrawHudPanel(panel);
            int blue = frame.GetLivingCount(1);
            int red = frame.GetLivingCount(0);
            int total = blue + red;
            float barX = panel.x + 12 * scale;
            float barY = panel.y + 79 * scale;
            float barWidth = panel.width - 24 * scale;
            float blueWidth = total > 0 ? barWidth * blue / total : 0;
            GUI.color = new Color32(22, 133, 255, 255);
            GUI.DrawTexture(new Rect(barX, barY, blueWidth, 14 * scale), Texture2D.whiteTexture);
            GUI.color = new Color32(255, 104, 40, 255);
            GUI.DrawTexture(new Rect(barX + blueWidth, barY, barWidth - blueWidth, 14 * scale), Texture2D.whiteTexture);
            GUI.color = Color.white;
            float contentY = panel.y + 3 * scale;
            GUI.color = new Color32(18, 100, 255, 255);
            GUI.DrawTexture(new Rect(panel.x + 17 * scale, contentY + 11 * scale, 7 * scale, 25 * scale), Texture2D.whiteTexture);
            GUI.color = new Color32(255, 87, 46, 255);
            GUI.DrawTexture(new Rect(panel.x + panel.width - 24 * scale, contentY + 11 * scale, 7 * scale, 25 * scale), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Rect blueColumn = new Rect(panel.x + 29 * scale, contentY, panel.width * 0.3f, 50 * scale);
            Rect orangeColumn = new Rect(panel.x + panel.width * 0.70f - 24 * scale, contentY, panel.width * 0.3f, 50 * scale);
            GUI.Label(new Rect(blueColumn.x, blueColumn.y, blueColumn.width, 18 * scale), "BLUE", armyHeaderStyle);
            GUI.Label(new Rect(orangeColumn.x, orangeColumn.y, orangeColumn.width, 18 * scale), "ORANGE", armyHeaderStyle);
            GUI.Label(new Rect(blueColumn.x, blueColumn.y + 15 * scale, blueColumn.width, 38 * scale), armyBlueText, armyBlueStyle);
            GUI.Label(new Rect(orangeColumn.x, orangeColumn.y + 15 * scale, orangeColumn.width, 38 * scale), armyRedText, armyRedStyle);
            GUI.Label(new Rect(panel.x + panel.width * 0.35f, contentY + 5 * scale, panel.width * 0.3f, 48 * scale), armyTotalText, armyTotalStyle);
        }

        private void DrawMinimap(BattleFrame frame)
        {
            Rect outer = MinimapRect;
            GUI.Box(outer, "Battle map");
            Rect mapRect = new Rect(outer.x + 8, outer.y + 24, outer.width - 16, outer.height - 32);
            GUI.color = new Color32(16, 36, 67, 245);
            GUI.DrawTexture(mapRect, Texture2D.whiteTexture);
            DrawMinimapGrid(mapRect);
            GUI.color = Color.white;
            foreach (var wall in map.Walls)
                DrawMapRect(mapRect, wall.Min, wall.Max, new Color(0.58f, 0.53f, 0.4f));
            for (int squadIndex = 0; squadIndex < frame.SquadCount; squadIndex++)
            {
                var squad = frame.GetSquad(squadIndex);
                Vector2 point = WorldToMap(mapRect, squad.Center);
                GUI.color = squad.Team == 0 ? new Color32(255, 104, 40, 255) : new Color32(22, 133, 255, 255);
                GUI.DrawTexture(new Rect(point.x - 3, point.y - 3, 6, 6), Texture2D.whiteTexture);
                if (selectedSquads.Contains(squadIndex))
                {
                    GUI.color = Color.white;
                    GUI.Box(new Rect(point.x - 5, point.y - 5, 10, 10), GUIContent.none);
                }
            }
            GUI.color = Color.white;
            DrawMinimapCamera(mapRect);
        }

        private static void DrawMinimapGrid(Rect rect)
        {
            Color grid = new Color32(37, 80, 128, 100);
            for (int i = 1; i < 8; i++)
            {
                float x = Mathf.Lerp(rect.xMin, rect.xMax, i / 8f);
                DrawGuiLine(new Vector2(x, rect.yMin), new Vector2(x, rect.yMax), grid, 1f);
            }
            for (int i = 1; i < 6; i++)
            {
                float y = Mathf.Lerp(rect.yMin, rect.yMax, i / 6f);
                DrawGuiLine(new Vector2(rect.xMin, y), new Vector2(rect.xMax, y), grid, 1f);
            }
        }

        private Vector2 WorldToMap(Rect rect, float2 world)
        {
            float x = Mathf.InverseLerp(map.Min.x, map.Max.x, world.x);
            float y = Mathf.InverseLerp(map.Min.y, map.Max.y, world.y);
            return new Vector2(rect.x + x * rect.width, rect.yMax - y * rect.height);
        }

        private void DrawMapRect(Rect rect, float2 min, float2 max, Color color)
        {
            Vector2 a = WorldToMap(rect, min);
            Vector2 b = WorldToMap(rect, max);
            GUI.color = color;
            GUI.DrawTexture(Rect.MinMaxRect(a.x, b.y, b.x, a.y), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawMinimapCamera(Rect rect)
        {
            for (int i = 0; i < minimapCameraCorners.Length; i++)
            {
                Vector2 viewport = MinimapViewportCorners[i];
                Ray ray = viewCamera.ViewportPointToRay(viewport);
                if (ground.Raycast(ray, out float distance))
                {
                    Vector3 hit = ray.GetPoint(distance);
                    minimapCameraCorners[i] = WorldToMap(rect, new float2(hit.x, hit.z));
                }
                else
                {
                    minimapCameraCorners[i] = WorldToMap(rect, new float2(map.Min.x + (map.Max.x - map.Min.x) * viewport.x,
                        map.Min.y + (map.Max.y - map.Min.y) * viewport.y));
                }
            }
            GUI.color = Color.white;
            for (int i = 0; i < minimapCameraCorners.Length; i++)
                DrawGuiLine(minimapCameraCorners[i], minimapCameraCorners[(i + 1) % minimapCameraCorners.Length], Color.white, 1);
        }

        private static void DrawGuiLine(Vector2 start, Vector2 end, Color color, float width)
        {
            Matrix4x4 matrix = GUI.matrix;
            Color oldColor = GUI.color;
            Vector2 delta = end - start;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
            GUI.DrawTexture(new Rect(start.x, start.y, delta.magnitude, width), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = oldColor;
        }

        private static void DrawSelectionRectangle(Rect screenRect)
        {
            Rect guiRect = new Rect(screenRect.xMin, Screen.height - screenRect.yMax, screenRect.width, screenRect.height);
            Color old = GUI.color;
            GUI.color = new Color(0f, 234f / 255f, 1f, 0.2f);
            GUI.Box(guiRect, GUIContent.none);
            GUI.color = old;
        }

        private static string OrderStatus(BattleFrame frame, int index)
        {
            var squad = frame.GetSquad(index);
            return squad.MoveOrder switch
            {
                MoveOrderStatus.DestinationBlocked => "Destination blocked · choose room for the full squad",
                MoveOrderStatus.DestinationOccupied => "Destination reserved · choose clear ground",
                MoveOrderStatus.NoRoute => "No route · previous order kept",
                MoveOrderStatus.PassageBlocked => "Passage blocked · clear the route and order again",
                MoveOrderStatus.PassageInProgress => frame.GetSquadRoute(index).IsEmpty
                    ? "Squad reformed · issue a new order"
                    : "Squad in passage · retry after it reforms",
                _ => squad.FormationMotion switch
                {
                    FormationMotion.WaitingForPassage => "Waiting for the gate",
                    FormationMotion.SingleFile => "Passing the gate in single file",
                    FormationMotion.Weaving => "Weaving · units choose their own way",
                    FormationMotion.Reforming => "Reforming at destination",
                    FormationMotion.Marching => "Marching in formation",
                    _ => "Holding formation"
                }
            };
        }

        private void DrawMarker(float2 point, string label)
        {
            Vector3 screen = viewCamera.WorldToScreenPoint(new Vector3(point.x, 0, point.y));
            Color old = GUI.color;
            GUI.color = new Color32(0, 234, 255, 255);
            GUI.Box(new Rect(screen.x - 11, Screen.height - screen.y - 11, 22, 22), label);
            GUI.color = old;
        }
    }
}
