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
        private const int HudHeight = 126;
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
        private readonly List<int> selectedSquads = new List<int>(2);
        private readonly Plane ground = new Plane(Vector3.up, Vector3.zero);
        private Camera viewCamera;
        private Mesh infantryMesh;
        private Mesh archerMesh;
        private Mesh guardianMesh;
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
        private string recordingDirectory;
        private float recordingEnd;
        private float recordingQuitAt;
        private float nextCapture;
        private float recordingSpeed = 1f;
        private bool skipRecordingStartTick;
        private int recordedFrames;

        internal bool Paused { get; private set; }
        internal bool InspectingNeighbors { get; private set; }
        internal IReadOnlyList<int> SelectedSquads => selectedSquads;
        internal IBattleSimulation Simulation => simulation;
        internal double LastRenderCpuMilliseconds { get; private set; }
        internal BattleFrame Frame => simulation.ReadFrame();

        private void OnEnable()
        {
            viewCamera = GetComponent<Camera>();
            infantryMesh = CreateFighterMesh(false);
            archerMesh = CreateFighterMesh(true);
            guardianMesh = CreateGuardianMesh();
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
            ResetBattle();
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
            System.IO.Directory.CreateDirectory(recordingDirectory);
            StartBattleDemo();
            recording = true;
            skipRecordingStartTick = true;
            recordingEnd = Time.unscaledTime + float.Parse(CommandArgument(args, "-recordSeconds") ?? "10");
            recordingSpeed = Mathf.Max(1f, float.Parse(CommandArgument(args, "-recordSpeed") ?? "1"));
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
        }

        private void ResetBattle(bool battleDemo = false)
        {
            var squads = new SquadSpawn[TeamCount * SquadsPerTeam];
            float[] ranks = { -24, -12, 0, 12, 24 };
            for (int team = 0; team < TeamCount; team++)
            {
                for (int index = 0; index < SquadsPerTeam; index++)
                {
                    float2 center = battleDemo
                        ? new float2(team == 0 ? -16 : 16, ranks[index])
                        : new float2(team == 0 ? -31f : 31f, (index - 2) * 13f);
                    UnitKind kind = battleDemo && index == SquadsPerTeam / 2
                        ? UnitKind.Guardian
                        : battleDemo && (index == 0 || index == 4) ? UnitKind.Archer : UnitKind.Infantry;
                    squads[team * SquadsPerTeam + index] =
                        new SquadSpawn(team, center, 100, Columns, 1f, kind);
                }
            }

            elapsed = 0;
            nextAttackTrail = 0;
            System.Array.Clear(attackExpiry, 0, attackExpiry.Length);
            selectedSquads.Clear();
            InspectingNeighbors = false;
            map = battleDemo
                ? new BattlefieldMap(new float2(-55, -38), new float2(55, 38))
                : new BattlefieldMap(new float2(-55, -38), new float2(55, 38),
                    new BattlefieldWall(new float2(-2, -38), new float2(2, 2)),
                    new BattlefieldWall(new float2(-2, 5), new float2(2, 38)));
            simulation?.Dispose();
            simulation = new BattleSimulation(squads, map, MotionBackend.Jobs);
            if (battleDemo)
                simulation.StartBattle();
        }

        private void StartGateDemo()
        {
            ResetBattle();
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
            Paused = false;
        }

        private void OnDisable()
        {
            simulation?.Dispose();
            simulation = null;
            if (infantryMesh != null) Destroy(infantryMesh);
            if (archerMesh != null) Destroy(archerMesh);
            if (guardianMesh != null) Destroy(guardianMesh);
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
            simulation = new BattleSimulation(spawns, benchmarkMap, MotionBackend.Jobs);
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
                float2 velocity = frame.Positions[row] - frame.PreviousPositions[row];
                Quaternion facing = math.lengthsq(velocity) > 0.0001f
                    ? Quaternion.LookRotation(new Vector3(velocity.x, 0, velocity.y))
                    : (squad.Team == 0 ? Quaternion.Euler(0, 90, 0) : Quaternion.Euler(0, -90, 0));
                Matrix4x4 matrix = Matrix4x4.TRS(world, facing, Vector3.one);
                if (kind == UnitKind.Guardian)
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

        private void ReadPointer(bool extendSelection)
        {
            var mouse = Mouse.current;
            if (mouse == null)
                return;

            bool select = mouse.leftButton.wasPressedThisFrame;
            bool move = mouse.rightButton.wasPressedThisFrame;
            if (!select && !move)
                return;

            Vector2 pointer = mouse.position.ReadValue();
            if (pointer.y >= viewCamera.pixelHeight - HudHeight)
                return;

            Ray ray = viewCamera.ScreenPointToRay(pointer);
            if (!ground.Raycast(ray, out float distance))
                return;

            Vector3 hit = ray.GetPoint(distance);
            float2 point = new float2(hit.x, hit.z);
            if (select)
            {
                if (InspectingNeighbors)
                    simulation.InspectUnit(point, 1.1f);
                else
                    SelectSquad(point, extendSelection);
            }
            if (move && selectedSquads.Count == 1)
                simulation.TryQueueMove(selectedSquads[0], point);
            else if (move && selectedSquads.Count == 2)
            {
                var frame = Frame;
                int first = selectedSquads[0];
                int second = selectedSquads[1];
                var separation = new float2(0, (Columns + 1) * 0.5f);
                if (frame.GetSquad(first).Center.y > frame.GetSquad(second).Center.y)
                    separation = -separation;
                simulation.TryQueueMove(first, point - separation);
                simulation.TryQueueMove(second, point + separation);
            }
        }

        private void SelectSquad(float2 point, bool extendSelection)
        {
            int squad = PickSquad(point);
            if (!extendSelection)
                selectedSquads.Clear();
            if (squad >= 0 && !selectedSquads.Remove(squad) && selectedSquads.Count < 2)
                selectedSquads.Add(squad);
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
            if (!recording || Time.unscaledTime < nextCapture)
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
            string battleStatus = frame.Outcome switch
            {
                BattleOutcome.Ongoing => "Battle in progress",
                BattleOutcome.Team0Wins => "Red wins",
                BattleOutcome.Team1Wins => "Blue wins",
                BattleOutcome.Draw => "Draw",
                _ => "Ready"
            };
            GUI.Label(new Rect(14, 7, Screen.width - 28, 23),
                $"BattleScale  |  {frame.Positions.Length:N0} units  |  Tick {frame.Tick}  |  {battleStatus}  |  Red {frame.GetLivingCount(0):N0}  ·  Blue {frame.GetLivingCount(1):N0}");
            string help = InspectingNeighbors
                ? "Left click unit   ·   N resume squad selection"
                : "Left click squad   ·   Shift-click second squad   ·   Right click move   ·   Space pause   ·   . step   ·   B battle (Guardian center ranks)";
            GUI.Label(new Rect(14, 55, Screen.width - 28, 23), help);
            if (GUI.Button(new Rect(14, 31, 92, 22), Paused ? "Resume" : "Pause"))
                TogglePause();
            bool guiEnabled = GUI.enabled;
            GUI.enabled = guiEnabled && Paused;
            if (GUI.Button(new Rect(112, 31, 70, 22), "Step"))
                StepWhilePaused();
            GUI.enabled = guiEnabled;

            if (GUI.Button(new Rect(193, 31, 108, 22), InspectingNeighbors ? "Squads [N]" : "Neighbors [N]"))
                InspectingNeighbors = !InspectingNeighbors;
            if (GUI.Button(new Rect(312, 31, 152, 22), "Reset & gate demo [G]"))
            {
                StartGateDemo();
                return;
            }
            if (GUI.Button(new Rect(474, 31, 145, 22), "Battle demo [B]"))
            {
                StartBattleDemo();
                return;
            }
            if (InspectingNeighbors)
            {
                string stats = frame.InspectedUnitRow < 0
                    ? $"Grid {frame.GridBuildMilliseconds:F3} ms   ·   Select a unit"
                    : $"Grid {frame.GridBuildMilliseconds:F3} ms   ·   {neighborhood.Neighbors} neighbors / {neighborhood.Candidates} candidates";
                GUI.Label(new Rect(270, 55, Screen.width - 280, 23), stats);
            }
            for (int row = 0; row < selectedSquads.Count; row++)
            {
                int index = selectedSquads[row];
                var squad = frame.GetSquad(index);
                string label = $"Squad {index + 1}";
                GUI.Label(new Rect(14, 77 + 22 * row, 620, 23), $"{label}  ·  {OrderStatus(frame, index)}");
                DrawMarker(squad.Center, (index + 1).ToString());
                if (!squad.Center.Equals(squad.Destination))
                    DrawMarker(squad.Destination, "+");
            }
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
