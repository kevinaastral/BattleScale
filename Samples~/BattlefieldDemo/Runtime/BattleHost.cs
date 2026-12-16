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
        private const float BattleCameraDistance = 180f;
        private const int BatchSize = 128;
        private const int AttackTrailCapacity = 512;
        private const float CaptureInterval = 1f / 30f;

        [SerializeField] private Mesh unitMesh;
        [SerializeField] private Material[] teamMaterials;
        [SerializeField] private Material groundMaterial;
        [SerializeField] private Material neighborhoodMaterial;
        [SerializeField] private Material wallMaterial;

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
        private readonly Matrix4x4[][] lowDetailBatches =
        {
            new Matrix4x4[BatchSize],
            new Matrix4x4[BatchSize]
        };
        private readonly int[] lowDetailBatchCounts = new int[TeamCount];
        private readonly AttackEvent[] attackTrails = new AttackEvent[AttackTrailCapacity];
        private readonly float[] attackExpiry = new float[AttackTrailCapacity];
        private readonly Matrix4x4[] sceneryMatrices = new Matrix4x4[48];
        private readonly Matrix4x4[] ridgeMatrices = new Matrix4x4[6];
        private readonly Matrix4x4[][] attackBatches =
        {
            new Matrix4x4[BatchSize],
            new Matrix4x4[BatchSize]
        };
        private readonly int[] attackBatchCounts = new int[TeamCount];
        private readonly List<int> selectedSquads = new List<int>(TeamCount * SquadsPerTeam);
        private readonly Plane ground = new Plane(Vector3.up, Vector3.zero);
        private readonly Vector2[] minimapCameraCorners = new Vector2[4];
        private static readonly Vector2[] MinimapViewportCorners = { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        private Vector2[] squadScreenMin = new Vector2[TeamCount * SquadsPerTeam];
        private Vector2[] squadScreenMax = new Vector2[TeamCount * SquadsPerTeam];
        private bool[] squadScreenBoundsValid = new bool[TeamCount * SquadsPerTeam];
        private Camera viewCamera;
        private Mesh infantryMesh;
        private Mesh archerMesh;
        private Mesh guardianMesh;
        private Mesh lowDetailMesh;
        private Mesh treeMesh;
        private Mesh ridgeMesh;
        private Material treeMaterial;
        private Material ridgeMaterial;
        private IBattleSimulation simulation;
        private BattlefieldMap map;
        private float elapsed;
        private float renderedInterpolationAlpha;
        private bool useRenderedInterpolation;
        private bool measureRenderCpuTime;
        private int nextAttackTrail;
        private bool recording;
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
        private float smoothedFrameMilliseconds = 16f;
        private float frameTimeAccumulator;
        private int frameTimeSamples;
        private GUIStyle performanceTitleStyle;
        private GUIStyle performanceMetricsStyle;
        private GUIStyle performanceDetailStyle;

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
            infantryMesh = CreateFighterMesh(false);
            archerMesh = CreateFighterMesh(true);
            guardianMesh = CreateGuardianMesh();
            lowDetailMesh = CreateLowDetailMesh();
            treeMesh = CreateTreeMesh();
            ridgeMesh = CreateRidgeMesh();
            treeMaterial = new Material(groundMaterial) { name = "Field foliage" };
            treeMaterial.color = new Color(0.17f, 0.27f, 0.19f);
            treeMaterial.enableInstancing = true;
            ridgeMaterial = new Material(wallMaterial) { name = "Distant ridge" };
            ridgeMaterial.color = new Color(0.35f, 0.4f, 0.42f);
            ridgeMaterial.enableInstancing = true;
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
                return;

            recordingDirectory = CommandArgument(args, "-recordFrames") ??
                System.IO.Path.Combine(System.Environment.CurrentDirectory, "Builds", "BattleScale-frames");
            externalCapture = System.Array.IndexOf(args, "-recordExternal") >= 0;
            if (!externalCapture)
                System.IO.Directory.CreateDirectory(recordingDirectory);
            StartBattleDemo();
            recording = true;
            skipRecordingStartTick = true;
            recordingEnd = Time.unscaledTime + float.Parse(CommandArgument(args, "-recordSeconds") ?? "10");
            recordingSpeed = Mathf.Max(1f, float.Parse(CommandArgument(args, "-recordSpeed") ?? "1"));
            if (externalCapture)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            else
            {
                Application.targetFrameRate = 60;
            }
            Application.runInBackground = true;
        }

        private void ResetBattle(bool battleDemo = false)
        {
            int squadsPerTeam = battleDemo ? BattleSquadsPerTeam : SquadsPerTeam;
            var squads = new SquadSpawn[TeamCount * squadsPerTeam];
            for (int team = 0; team < TeamCount; team++)
            {
                for (int index = 0; index < squadsPerTeam; index++)
                {
                    int rank = battleDemo ? index / 2 : index;
                    int column = battleDemo ? index % 2 : 0;
                    float2 center = battleDemo
                        ? new float2(team == 0 ? -38.75f + column * 26f : 38.75f - column * 26f,
                            (rank - 2) * 23f)
                        : new float2(team == 0 ? -31f : 31f, (index - 2) * 13f);
                    UnitKind kind = battleDemo && rank == 2
                        ? UnitKind.Guardian
                        : battleDemo && (rank == 0 || rank == 4) ? UnitKind.Archer : UnitKind.Infantry;
                    squads[team * squadsPerTeam + index] = new SquadSpawn(team, center,
                        battleDemo ? BattleUnitsPerSquad : 100, battleDemo ? BattleColumns : Columns, 1f, kind);
                }
            }

            elapsed = 0;
            nextAttackTrail = 0;
            System.Array.Clear(attackExpiry, 0, attackExpiry.Length);
            selectedSquads.Clear();
            InspectingNeighbors = false;
            map = battleDemo
                ? new BattlefieldMap(new float2(-110, -65), new float2(110, 65))
                : new BattlefieldMap(new float2(-55, -38), new float2(55, 38),
                    new BattlefieldWall(new float2(-2, -38), new float2(2, 2)),
                    new BattlefieldWall(new float2(-2, 5), new float2(2, 38)));
            simulation?.Dispose();
            simulation = new BattleSimulation(squads, map);
            if (battleDemo)
                simulation.StartBattle();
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
            cameraTarget = Vector3.zero;
            cameraDistance = BattleCameraDistance;
            ApplyCameraPose();
            Paused = false;
        }

        private void OnDisable()
        {
            simulation?.Dispose();
            simulation = null;
            if (infantryMesh != null) Destroy(infantryMesh);
            if (archerMesh != null) Destroy(archerMesh);
            if (guardianMesh != null) Destroy(guardianMesh);
            if (lowDetailMesh != null) Destroy(lowDetailMesh);
            if (treeMesh != null) Destroy(treeMesh);
            if (ridgeMesh != null) Destroy(ridgeMesh);
            if (treeMaterial != null) Destroy(treeMaterial);
            if (ridgeMaterial != null) Destroy(ridgeMaterial);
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
            frameTimeAccumulator += Mathf.Min(frameMilliseconds, 100f);
            frameTimeSamples++;
            if (frameTimeAccumulator >= 100f || frameTimeSamples >= 15)
            {
                smoothedFrameMilliseconds = frameTimeAccumulator / frameTimeSamples;
                frameTimeAccumulator = 0f;
                frameTimeSamples = 0;
            }
            UpdateCameraControls(mouse, keyboard);
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame)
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
                    simulation.Step();
                    CaptureAttackTrails();
                    elapsed -= BattleSimulation.TickSeconds;
                }
            }
        }

        internal void BeginRenderedBenchmark(SquadSpawn[] spawns, BattlefieldMap benchmarkMap, bool measureCpuTime)
        {
            simulation?.Dispose();
            simulation = new BattleSimulation(spawns, benchmarkMap);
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
            lastLowDetailUnits = 0;
            float alpha = Paused ? 1 : useRenderedInterpolation
                ? renderedInterpolationAlpha
                : elapsed / BattleSimulation.TickSeconds;
            // Extend the field beyond the simulation bounds so the oblique camera has visible depth behind the armies.
            DrawBox(groundMaterial, (map.Min + map.Max) * 0.5f, new float2(1200, 800), -0.5f, 1f);
            foreach (var wall in map.Walls)
            {
                DrawBox(wallMaterial, (wall.Min + wall.Max) * 0.5f, wall.Max - wall.Min, 0.6f, 1.2f);
                DrawWallCoping(wall);
            }
            DrawScenery();

            if (neighborhoodMaterial != null)
            {
                foreach (int squad in selectedSquads)
                {
                    foreach (float2 waypoint in frame.GetSquadRoute(squad))
                        DrawBox(neighborhoodMaterial, waypoint, new float2(0.75f), 0.05f, 0.1f);
                }
            }

            for (int row = 0; row < frame.Positions.Length; row++)
            {
                var squad = frame.GetSquad(frame.GetUnitSquad(row));
                float2 position = math.lerp(frame.PreviousPositions[row], frame.Positions[row], alpha);
                UnitKind kind = frame.GetUnitKind(row);
                Vector3 world = new Vector3(position.x, 0, position.y);
                bool lowDetail = MeshForDistanceSquared(kind, (viewCamera.transform.position - world).sqrMagnitude) == lowDetailMesh;
                float2 velocity = frame.Positions[row] - frame.PreviousPositions[row];
                Quaternion facing = math.lengthsq(velocity) > 0.0001f
                    ? Quaternion.LookRotation(new Vector3(velocity.x, 0, velocity.y))
                    : (squad.Team == 0 ? Quaternion.Euler(0, 90, 0) : Quaternion.Euler(0, -90, 0));
                Matrix4x4 matrix = Matrix4x4.TRS(world, facing, Vector3.one);
                if (lowDetail)
                {
                    lastLowDetailUnits++;
                    int index = lowDetailBatchCounts[squad.Team]++;
                    lowDetailBatches[squad.Team][index] = matrix;
                    if (lowDetailBatchCounts[squad.Team] == BatchSize) DrawLowDetailBatch(squad.Team);
                }
                else if (kind == UnitKind.Guardian)
                {
                    int index = guardianBatchCounts[squad.Team]++;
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
                    batches[squad.Team][index] = matrix;
                    if (batchCounts[squad.Team] == BatchSize) DrawBatch(squad.Team, UnitKind.Infantry);
                }
            }

            for (int team = 0; team < TeamCount; team++)
            {
                DrawBatch(team, UnitKind.Infantry);
                DrawBatch(team, UnitKind.Archer);
                DrawBatch(team, UnitKind.Guardian);
                DrawLowDetailBatch(team);
            }
            if (InspectingNeighbors && neighborhoodMaterial != null)
                neighborhood.Draw(frame, unitMesh, neighborhoodMaterial);
            DrawAttackTrails();
            CaptureFrame();
            if (measureRenderCpuTime)
                LastRenderCpuMilliseconds = (Stopwatch.GetTimestamp() - renderStart) * (1000d / Stopwatch.Frequency);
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
            Graphics.RenderMeshInstanced(parameters, mesh, 0, matrices, count);
            if (kind == UnitKind.Archer) archerBatchCounts[team] = 0;
            else if (kind == UnitKind.Guardian) guardianBatchCounts[team] = 0;
            else batchCounts[team] = 0;
        }

        private void DrawLowDetailBatch(int team)
        {
            int count = lowDetailBatchCounts[team];
            if (count == 0)
                return;
            Graphics.RenderMeshInstanced(new RenderParams(teamMaterials[team]), lowDetailMesh, 0,
                lowDetailBatches[team], count);
            lowDetailBatchCounts[team] = 0;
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

        private void ApplyCameraPose()
        {
            cameraTarget = ClampCameraTarget(cameraTarget);
            cameraPitch = Mathf.Clamp(cameraPitch, 18f, 70f);
            cameraDistance = Mathf.Clamp(cameraDistance, 32f, 180f);
            var rotation = Quaternion.Euler(cameraPitch, cameraYaw, 0);
            viewCamera.transform.rotation = rotation;
            viewCamera.transform.position = cameraTarget - rotation * Vector3.forward * cameraDistance;
        }

        private static Mesh CreateLowDetailMesh()
        {
            var vertices = new List<Vector3>(24);
            var triangles = new List<int>(36);
            AddBox(vertices, triangles, new Vector3(0, 0.38f, 0), new Vector3(0.48f, 0.72f, 0.4f));
            AddOctahedron(vertices, triangles, new Vector3(0, 0.87f, 0), new Vector3(0.24f, 0.25f, 0.24f));
            var mesh = new Mesh { name = "Low-detail instanced soldier" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateFighterMesh(bool archer)
        {
            var vertices = new List<Vector3>(archer ? 108 : 96);
            var triangles = new List<int>(vertices.Capacity * 2);
            AddBox(vertices, triangles, new Vector3(0, 0.5f, 0), new Vector3(0.34f, 0.55f, 0.25f));
            AddOctahedron(vertices, triangles, new Vector3(0, 0.98f, 0), new Vector3(0.18f, 0.2f, 0.18f));
            AddBox(vertices, triangles, new Vector3(-0.105f, 0.15f, 0), new Vector3(0.1f, 0.3f, 0.12f));
            AddBox(vertices, triangles, new Vector3(0.105f, 0.15f, 0), new Vector3(0.1f, 0.3f, 0.12f));
            if (archer)
            {
                // Tall bow silhouette and diagonal quiver distinguish ranged ranks at battlefield scale.
                AddRod(vertices, triangles, new Vector3(-0.28f, 0.42f, 0.2f), new Vector3(-0.4f, 0.78f, 0.2f), 0.035f);
                AddRod(vertices, triangles, new Vector3(-0.4f, 0.78f, 0.2f), new Vector3(-0.28f, 1.14f, 0.2f), 0.035f);
                AddRod(vertices, triangles, new Vector3(0.16f, 0.78f, -0.16f), new Vector3(0.26f, 1.2f, -0.25f), 0.055f);
            }
            else
            {
                AddBox(vertices, triangles, new Vector3(-0.23f, 0.48f, 0.12f), new Vector3(0.12f, 0.36f, 0.08f));
                AddRod(vertices, triangles, new Vector3(0.22f, 0.28f, 0.18f), new Vector3(0.22f, 1.32f, 0.18f), 0.035f);
                AddOctahedron(vertices, triangles, new Vector3(0.22f, 1.38f, 0.18f), new Vector3(0.08f, 0.14f, 0.08f));
            }
            var mesh = new Mesh { name = archer ? "Low-poly archer" : "Low-poly infantry" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateGuardianMesh()
        {
            var vertices = new List<Vector3>(108);
            var triangles = new List<int>(216);
            AddBox(vertices, triangles, new Vector3(0, 0.5f, 0), new Vector3(0.38f, 0.55f, 0.3f));
            AddOctahedron(vertices, triangles, new Vector3(0, 0.98f, 0), new Vector3(0.18f, 0.2f, 0.18f));
            AddBox(vertices, triangles, new Vector3(-0.12f, 0.15f, 0), new Vector3(0.12f, 0.3f, 0.14f));
            AddBox(vertices, triangles, new Vector3(0.12f, 0.15f, 0), new Vector3(0.12f, 0.3f, 0.14f));
            AddOrientedBox(vertices, triangles, new Vector3(0, 0.68f, 0.36f),
                new Vector3(0.56f, 0.76f, 0.16f), Quaternion.identity);
            AddOctahedron(vertices, triangles, new Vector3(0, 0.72f, 0.46f), new Vector3(0.11f, 0.14f, 0.05f));
            AddRod(vertices, triangles, new Vector3(0.28f, 0.3f, 0.12f), new Vector3(0.28f, 1.28f, 0.12f), 0.045f);

            var mesh = new Mesh { name = "Low-poly Guardian with shield" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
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

        private void DrawWallCoping(BattlefieldWall wall)
        {
            for (float z = wall.Min.y + 1f; z < wall.Max.y; z += 2.2f)
            {
                DrawBox(wallMaterial, new float2(wall.Min.x - 0.35f, z), new float2(0.9f, 0.9f), 1.38f, 0.55f);
                DrawBox(wallMaterial, new float2(wall.Max.x + 0.35f, z), new float2(0.9f, 0.9f), 1.38f, 0.55f);
            }
            DrawBox(wallMaterial, new float2((wall.Min.x + wall.Max.x) * 0.5f, wall.Min.y), new float2(5.0f, 1.0f), 1.38f, 0.5f);
            DrawBox(wallMaterial, new float2((wall.Min.x + wall.Max.x) * 0.5f, wall.Max.y), new float2(5.0f, 1.0f), 1.38f, 0.5f);
        }

        private void DrawScenery()
        {
            Graphics.RenderMeshInstanced(new RenderParams(treeMaterial), treeMesh, 0, sceneryMatrices, sceneryMatrices.Length);
            Graphics.RenderMeshInstanced(new RenderParams(ridgeMaterial), ridgeMesh, 0, ridgeMatrices, ridgeMatrices.Length);
        }

        private void InitializeScenery()
        {
            int count = 0;
            for (int i = 0; i < 12; i++)
            {
                float offset = ((i * 37) % 11) - 5;
                float lane = i % 3;
                sceneryMatrices[count++] = Matrix4x4.TRS(
                    new Vector3(-64 + offset, 0, -52 - lane * 4.5f + (i % 2) * 2),
                    Quaternion.Euler(0, i * 47, 0), new Vector3(2.5f + (i % 3) * 0.35f, 3.1f + (i % 4) * 0.35f, 2.5f));
                sceneryMatrices[count++] = Matrix4x4.TRS(
                    new Vector3(64 - offset * 0.8f, 0, -54 - lane * 4 + (i % 3)),
                    Quaternion.Euler(0, i * 29, 0), new Vector3(2.4f + (i % 2) * 0.4f, 3.2f + (i % 3) * 0.3f, 2.4f));
            }
            for (int i = 0; i < 24; i++)
            {
                float x = -86 + (i % 12) * 15.2f + ((i * 13) % 7) - 3;
                float z = 56 + (i / 12) * 7 + (i % 4) * 1.8f;
                sceneryMatrices[count++] = Matrix4x4.TRS(new Vector3(x, 0, z),
                    Quaternion.Euler(0, i * 53, 0), new Vector3(2.5f + (i % 4) * 0.35f, 3.3f + (i % 5) * 0.4f, 2.5f));
            }
            ridgeMatrices[0] = Matrix4x4.TRS(new Vector3(-65, -2, 94), Quaternion.Euler(0, 11, 0), new Vector3(52, 20, 17));
            ridgeMatrices[1] = Matrix4x4.TRS(new Vector3(4, -1, 101), Quaternion.Euler(0, -9, 0), new Vector3(65, 23, 20));
            ridgeMatrices[2] = Matrix4x4.TRS(new Vector3(76, -3, 96), Quaternion.Euler(0, 15, 0), new Vector3(46, 19, 17));
            ridgeMatrices[3] = Matrix4x4.TRS(new Vector3(-78, -1, 127), Quaternion.Euler(0, -14, 0), new Vector3(56, 24, 19));
            ridgeMatrices[4] = Matrix4x4.TRS(new Vector3(0, -2, 132), Quaternion.Euler(0, 7, 0), new Vector3(71, 27, 23));
            ridgeMatrices[5] = Matrix4x4.TRS(new Vector3(80, -3, 124), Quaternion.Euler(0, -17, 0), new Vector3(47, 22, 18));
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

        private static Mesh CreateRidgeMesh()
        {
            var vertices = new List<Vector3>(18);
            var triangles = new List<int>(24);
            AddOctahedron(vertices, triangles, new Vector3(0, 0.3f, 0), new Vector3(1, 0.85f, 0.55f));
            AddOctahedron(vertices, triangles, new Vector3(-0.68f, 0.18f, 0.08f), new Vector3(0.7f, 0.7f, 0.48f));
            AddOctahedron(vertices, triangles, new Vector3(0.72f, 0.2f, -0.05f), new Vector3(0.65f, 0.72f, 0.5f));
            var mesh = new Mesh { name = "Low-poly distant ridge" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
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
                cameraDistance = Mathf.Clamp(cameraDistance * Mathf.Exp(-wheel * 0.0012f), 32f, 180f);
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

        private static Rect MinimapRect => new Rect(Screen.width - 210, Screen.height - 152, 194, 132);
        private static Rect SettingsRect => new Rect(Screen.width - 250, 34, 236, 122);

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
                int index = nextAttackTrail;
                attackTrails[index] = attack;
                attackExpiry[index] = Time.unscaledTime + 0.18f;
                nextAttackTrail = (index + 1) % AttackTrailCapacity;
            }
        }

        private void DrawAttackTrails()
        {
            float now = Time.unscaledTime;
            for (int index = 0; index < attackTrails.Length; index++)
            {
                if (attackExpiry[index] <= now)
                    continue;

                AttackEvent attack = attackTrails[index];
                float2 delta = attack.End - attack.Start;
                float distance = math.length(delta);
                if (distance < 0.001f)
                    continue;

                var center = (attack.Start + attack.End) * 0.5f;
                var rotation = Quaternion.LookRotation(new Vector3(delta.x, 0, delta.y));
                float width = attack.Kind == UnitKind.Archer ? 0.08f : attack.Kind == UnitKind.Guardian ? 0.22f : 0.16f;
                var scale = new Vector3(width, width, math.max(width, distance));
                var matrix = Matrix4x4.TRS(new Vector3(center.x, 0.85f, center.y), rotation, scale);
                int team = attack.Team;
                attackBatches[team][attackBatchCounts[team]++] = matrix;
                if (attackBatchCounts[team] == BatchSize)
                    DrawAttackBatch(team);
            }

            for (int team = 0; team < TeamCount; team++)
                DrawAttackBatch(team);
        }

        private void DrawAttackBatch(int team)
        {
            int count = attackBatchCounts[team];
            if (count == 0)
                return;

            Graphics.RenderMeshInstanced(new RenderParams(teamMaterials[team]), unitMesh, 0,
                attackBatches[team], count);
            attackBatchCounts[team] = 0;
        }

        private void CaptureFrame()
        {
            if (!recording || externalCapture || Time.unscaledTime < nextCapture)
                return;

            string path = System.IO.Path.Combine(recordingDirectory, $"frame_{recordedFrames++:D5}.png");
            ScreenCapture.CaptureScreenshot(path);
            nextCapture = Time.unscaledTime + CaptureInterval;
        }

        private static string CommandArgument(string[] args, string name)
        {
            int index = System.Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private void OnGUI()
        {
            var frame = Frame;
            GUI.Box(new Rect(0, 0, Screen.width, HudHeight), GUIContent.none);
            DrawPerformanceHud(frame);
            string help = InspectingNeighbors
                ? "Left click unit   ·   N resume squad selection"
                : "Left click / box select   ·   Shift add   ·   Right click move   ·   Space pause   ·   . step   ·   B 10,000 battle   ·   G gate   ·   F2 settings   ·   M minimap";
            GUI.Label(new Rect(18, 116, Screen.width - 36, 20), help);
            if (GUI.Button(new Rect(14, 140, 92, 22), Paused ? "Resume" : "Pause"))
                TogglePause();
            bool guiEnabled = GUI.enabled;
            GUI.enabled = guiEnabled && Paused;
            if (GUI.Button(new Rect(112, 140, 70, 22), "Step"))
                StepWhilePaused();
            GUI.enabled = guiEnabled;

            if (GUI.Button(new Rect(193, 140, 108, 22), InspectingNeighbors ? "Squads [N]" : "Neighbors [N]"))
                InspectingNeighbors = !InspectingNeighbors;
            if (GUI.Button(new Rect(312, 140, 152, 22), "Reset & gate demo [G]"))
            {
                StartGateDemo();
                return;
            }
            if (GUI.Button(new Rect(474, 140, 145, 22), "Reset 10,000 battle [B]"))
            {
                StartBattleDemo();
                return;
            }
            if (GUI.Button(new Rect(628, 140, 92, 22), settingsOpen ? "Settings [F2] ✓" : "Settings [F2]"))
                settingsOpen = !settingsOpen;
            if (GUI.Button(new Rect(725, 140, 88, 22), showMinimap ? "Map [M] ✓" : "Map [M]"))
                showMinimap = !showMinimap;
            if (InspectingNeighbors)
            {
                string stats = frame.InspectedUnitRow < 0
                    ? $"Grid {frame.GridBuildMilliseconds:F3} ms   ·   Select a unit"
                    : $"Grid {frame.GridBuildMilliseconds:F3} ms   ·   {neighborhood.Neighbors} neighbors / {neighborhood.Candidates} candidates";
                GUI.Label(new Rect(270, 116, Screen.width - 280, 20), stats);
            }
            for (int row = 0; row < selectedSquads.Count; row++)
            {
                int index = selectedSquads[row];
                var squad = frame.GetSquad(index);
                string label = $"Squad {index + 1}";
                GUI.Label(new Rect(14, 166 + 22 * row, 620, 23), $"{label}  ·  {OrderStatus(frame, index)}");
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

        private void DrawSettingsPanel()
        {
            GUI.Box(SettingsRect, "Settings");
            GUI.Label(new Rect(SettingsRect.x + 12, SettingsRect.y + 28, 110, 20), $"Pan speed {cameraPanSpeed:F0}");
            cameraPanSpeed = GUI.HorizontalSlider(new Rect(SettingsRect.x + 122, SettingsRect.y + 33, 100, 18), cameraPanSpeed, 10, 100);
            GUI.Label(new Rect(SettingsRect.x + 12, SettingsRect.y + 52, 110, 20), $"LOD distance {lodDistance:F0} m");
            lodDistance = GUI.HorizontalSlider(new Rect(SettingsRect.x + 122, SettingsRect.y + 57, 100, 18), lodDistance, 60, 180);
            if (GUI.Button(new Rect(SettingsRect.x + 12, SettingsRect.y + 82, 100, 24), showMinimap ? "Hide minimap" : "Show minimap"))
                showMinimap = !showMinimap;
            GUI.Label(new Rect(SettingsRect.x + 122, SettingsRect.y + 84, 100, 20), "F2 close");
        }

        private void DrawPerformanceHud(BattleFrame frame)
        {
            float fps = smoothedFrameMilliseconds > 0 ? 1000f / smoothedFrameMilliseconds : 0;
            if (performanceTitleStyle == null)
            {
                performanceTitleStyle = new GUIStyle(GUI.skin.label);
                performanceTitleStyle.fontSize = 26;
                performanceTitleStyle.fontStyle = FontStyle.Bold;
                performanceTitleStyle.normal.textColor = Color.white;
                performanceMetricsStyle = new GUIStyle(GUI.skin.label);
                performanceMetricsStyle.fontSize = 22;
                performanceMetricsStyle.fontStyle = FontStyle.Bold;
                performanceMetricsStyle.normal.textColor = new Color(0.96f, 0.88f, 0.55f);
                performanceDetailStyle = new GUIStyle(GUI.skin.label);
                performanceDetailStyle.fontSize = 16;
                performanceDetailStyle.normal.textColor = Color.white;
            }

            GUI.Label(new Rect(18, 7, Screen.width - 36, 31),
                $"BATTLESCALE  |  {frame.Positions.Length:N0} ACTIVE UNITS  |  {fps:F1} FPS  ·  {smoothedFrameMilliseconds:F1} ms / frame",
                performanceTitleStyle);
            GUI.Label(new Rect(18, 40, Screen.width - 36, 25),
                $"Tick {frame.StepMilliseconds:F2} ms   ·   Tick {frame.Tick:N0}   ·   Red alive {frame.GetLivingCount(0):N0}   ·   Blue alive {frame.GetLivingCount(1):N0}",
                performanceMetricsStyle);
            GUI.Label(new Rect(18, 67, Screen.width - 36, 21),
                $"Grid {frame.GridBuildMilliseconds:F2} ms   ·   {frame.CandidatesExamined:N0} spatial candidates   ·   {frame.Attacks.Length:N0} attacks / tick",
                performanceDetailStyle);
            GUI.Label(new Rect(18, 89, Screen.width - 36, 21),
                "Active optimizations: Burst-parallel ORCA and targeting  ·  enemy-team spatial grid  ·  swept conflict closure  ·  instanced meshes with distance LOD",
                performanceDetailStyle);
        }

        private void DrawMinimap(BattleFrame frame)
        {
            Rect outer = MinimapRect;
            GUI.Box(outer, "Battle map");
            Rect mapRect = new Rect(outer.x + 8, outer.y + 24, outer.width - 16, outer.height - 32);
            GUI.color = new Color(0.13f, 0.18f, 0.15f, 0.94f);
            GUI.DrawTexture(mapRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            foreach (var wall in map.Walls)
                DrawMapRect(mapRect, wall.Min, wall.Max, new Color(0.58f, 0.53f, 0.4f));
            for (int squadIndex = 0; squadIndex < frame.SquadCount; squadIndex++)
            {
                var squad = frame.GetSquad(squadIndex);
                Vector2 point = WorldToMap(mapRect, squad.Center);
                GUI.color = squad.Team == 0 ? new Color(0.95f, 0.28f, 0.2f) : new Color(0.22f, 0.56f, 0.98f);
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
            GUI.color = new Color(0.4f, 0.85f, 1f, 0.2f);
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
            GUI.Box(new Rect(screen.x - 11, Screen.height - screen.y - 11, 22, 22), label);
        }
    }
}
