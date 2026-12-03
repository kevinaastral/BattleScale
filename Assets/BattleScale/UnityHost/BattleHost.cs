using System.Runtime.CompilerServices;
using BattleScale.Simulation;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: InternalsVisibleTo("BattleScale.Tests")]

namespace BattleScale.UnityHost
{
    [RequireComponent(typeof(Camera))]
    public sealed class BattleHost : MonoBehaviour
    {
        private const int TeamCount = 2;
        private const int SquadsPerTeam = 5;
        private const int Columns = 10;
        private const float PickRadius = 5f;
        private const int HudHeight = 104;
        private const int BatchSize = 128;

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
        private readonly Plane ground = new Plane(Vector3.up, Vector3.zero);
        private Camera viewCamera;
        private IBattleSimulation simulation;
        private BattlefieldMap map;
        private float elapsed;

        internal bool Paused { get; private set; }
        internal bool InspectingNeighbors { get; private set; }
        internal int SelectedSquad { get; private set; } = -1;
        internal BattleFrame Frame => simulation.ReadFrame();

        private void OnEnable()
        {
            viewCamera = GetComponent<Camera>();
            var squads = new SquadSpawn[TeamCount * SquadsPerTeam];
            for (int team = 0; team < TeamCount; team++)
            {
                for (int index = 0; index < SquadsPerTeam; index++)
                {
                    float2 center = new float2(team == 0 ? -31f : 31f, (index - 2) * 13f);
                    squads[team * SquadsPerTeam + index] = new SquadSpawn(team, center, 100, Columns, 1f);
                }
            }

            elapsed = 0;
            SelectedSquad = -1;
            Paused = false;
            InspectingNeighbors = false;
            map = new BattlefieldMap(new float2(-55, -38), new float2(55, 38),
                new BattlefieldWall(new float2(-2, -38), new float2(2, 2)),
                new BattlefieldWall(new float2(-2, 5), new float2(2, 38)));
            simulation = new BattleSimulation(squads, map);
        }

        private void OnDisable()
        {
            simulation?.Dispose();
            simulation = null;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.nKey.wasPressedThisFrame)
                InspectingNeighbors = !InspectingNeighbors;
            ReadPointer();
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                TogglePause();
            if (keyboard != null && keyboard.periodKey.wasPressedThisFrame)
                StepWhilePaused();

            if (Paused)
                return;

            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.2f);
            while (elapsed >= BattleSimulation.TickSeconds)
            {
                simulation.Step();
                elapsed -= BattleSimulation.TickSeconds;
            }
        }

        private void LateUpdate()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;

            var frame = Frame;
            float alpha = Paused ? 1 : elapsed / BattleSimulation.TickSeconds;
            DrawBox(groundMaterial, (map.Min + map.Max) * 0.5f, map.Max - map.Min, -0.5f, 1f);
            foreach (var wall in map.Walls)
                DrawBox(wallMaterial, (wall.Min + wall.Max) * 0.5f, wall.Max - wall.Min, 0.6f, 1.2f);

            if (SelectedSquad >= 0 && neighborhoodMaterial != null)
            {
                foreach (float2 waypoint in frame.GetSquadRoute(SelectedSquad))
                    DrawBox(neighborhoodMaterial, waypoint, new float2(0.75f), 0.05f, 0.1f);
            }

            for (int row = 0; row < frame.Positions.Length; row++)
            {
                var squad = frame.GetSquad(frame.GetUnitSquad(row));
                float2 position = math.lerp(frame.PreviousPositions[row], frame.Positions[row], alpha);
                int index = batchCounts[squad.Team]++;
                batches[squad.Team][index] = Matrix4x4.TRS(
                    new Vector3(position.x, 0.45f, position.y), Quaternion.identity, new Vector3(0.72f, 0.9f, 0.72f));
                if (batchCounts[squad.Team] == BatchSize)
                    DrawBatch(squad.Team);
            }

            for (int team = 0; team < TeamCount; team++)
                DrawBatch(team);
            if (InspectingNeighbors && neighborhoodMaterial != null)
                neighborhood.Draw(frame, unitMesh, neighborhoodMaterial);
        }

        private void DrawBatch(int team)
        {
            if (batchCounts[team] == 0)
                return;

            var parameters = new RenderParams(teamMaterials[team]);
            Graphics.RenderMeshInstanced(parameters, unitMesh, 0, batches[team], batchCounts[team]);
            batchCounts[team] = 0;
        }

        private void DrawBox(Material material, float2 center, float2 size, float altitude, float height)
        {
            Graphics.RenderMesh(new RenderParams(material), unitMesh, 0, Matrix4x4.TRS(
                new Vector3(center.x, altitude, center.y), Quaternion.identity, new Vector3(size.x, height, size.y)));
        }

        private void ReadPointer()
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
                    SelectSquad(point);
            }
            if (move && SelectedSquad >= 0)
                simulation.TryQueueMove(SelectedSquad, point);
        }

        private void SelectSquad(float2 point)
        {
            var frame = Frame;
            SelectedSquad = -1;
            float nearest = float.MaxValue;
            var query = frame.QueryRadius(point, 1.15f);
            while (query.MoveNext())
            {
                float distance = math.distancesq(frame.Positions[query.Current], point);
                if (distance < nearest)
                {
                    SelectedSquad = frame.GetUnitSquad(query.Current);
                    nearest = distance;
                }
            }
            if (SelectedSquad >= 0)
                return;

            for (int index = 0; index < frame.SquadCount; index++)
            {
                float2 delta = math.abs(point - frame.GetSquad(index).Center);
                float distance = math.lengthsq(delta);
                if (math.cmax(delta) <= PickRadius && distance < nearest)
                {
                    SelectedSquad = index;
                    nearest = distance;
                }
            }
        }

        private void TogglePause()
        {
            Paused = !Paused;
            elapsed = 0;
        }

        private void StepWhilePaused()
        {
            if (Paused)
                simulation.Step();
        }

        private void OnGUI()
        {
            var frame = Frame;
            GUI.Box(new Rect(0, 0, Screen.width, HudHeight), GUIContent.none);
            GUI.Label(new Rect(14, 7, 620, 23), $"BattleScale  |  {frame.Positions.Length:N0} units  |  Tick {frame.Tick}");
            string help = InspectingNeighbors
                ? "Left click unit   ·   N resume squad selection"
                : "Left click squad   ·   Right click destination   ·   Space pause   ·   . step";
            GUI.Label(new Rect(14, 55, 620, 23), help);
            if (GUI.Button(new Rect(14, 31, 92, 22), Paused ? "Resume" : "Pause"))
                TogglePause();
            bool guiEnabled = GUI.enabled;
            GUI.enabled = guiEnabled && Paused;
            if (GUI.Button(new Rect(112, 31, 70, 22), "Step"))
                StepWhilePaused();
            GUI.enabled = guiEnabled;

            string selection = SelectedSquad < 0 ? "Select a squad" : $"Squad {SelectedSquad + 1} selected";
            GUI.Label(new Rect(193, 31, 300, 22), selection);
            if (GUI.Button(new Rect(325, 31, 108, 22), InspectingNeighbors ? "Squads [N]" : "Neighbors [N]"))
                InspectingNeighbors = !InspectingNeighbors;
            if (InspectingNeighbors)
            {
                string stats = frame.InspectedUnitRow < 0
                    ? $"Grid {frame.GridBuildMilliseconds:F3} ms   ·   Select a unit"
                    : $"Grid {frame.GridBuildMilliseconds:F3} ms   ·   {neighborhood.Neighbors} neighbors / {neighborhood.Candidates} candidates";
                GUI.Label(new Rect(270, 55, Screen.width - 280, 23), stats);
            }
            if (SelectedSquad < 0)
                return;

            var squad = frame.GetSquad(SelectedSquad);
            string order = squad.MoveOrder switch
            {
                MoveOrderStatus.DestinationBlocked => "Destination blocked · choose room for the full squad",
                MoveOrderStatus.DestinationOccupied => "Destination reserved · choose clear ground",
                MoveOrderStatus.NoRoute => "No route · previous order kept",
                MoveOrderStatus.PassageBlocked => "Passage blocked · clear the route and order again",
                MoveOrderStatus.PassageInProgress => frame.GetSquadRoute(SelectedSquad).IsEmpty
                    ? "Squad reformed · issue a new order"
                    : "Squad in passage · retry after it reforms",
                _ => frame.IsWaitingForPassage(SelectedSquad) ? "Waiting for the gate · formation held"
                    : frame.IsPassingInSingleFile(SelectedSquad) ? "Single file · shared route"
                    : squad.FormationMotion == FormationMotion.Weaving ? "Weaving · units choose their own way"
                    : squad.FormationMotion == FormationMotion.Reforming ? "Reforming at destination"
                    : frame.GetSquadRoute(SelectedSquad).IsEmpty ? "" : "Formation march · shared route"
            };
            GUI.Label(new Rect(14, 77, 620, 23), order);
            DrawMarker(squad.Center, (SelectedSquad + 1).ToString());
            if (!squad.Center.Equals(squad.Destination))
                DrawMarker(squad.Destination, "+");
        }

        private void DrawMarker(float2 point, string label)
        {
            Vector3 screen = viewCamera.WorldToScreenPoint(new Vector3(point.x, 0, point.y));
            GUI.Box(new Rect(screen.x - 11, Screen.height - screen.y - 11, 22, 22), label);
        }
    }
}
