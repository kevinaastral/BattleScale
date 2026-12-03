using System.Collections.Generic;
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
        private const int HudHeight = 126;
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
        private readonly List<int> selectedSquads = new List<int>(2);
        private readonly Plane ground = new Plane(Vector3.up, Vector3.zero);
        private Camera viewCamera;
        private IBattleSimulation simulation;
        private BattlefieldMap map;
        private float elapsed;

        internal bool Paused { get; private set; }
        internal bool InspectingNeighbors { get; private set; }
        internal IReadOnlyList<int> SelectedSquads => selectedSquads;
        internal BattleFrame Frame => simulation.ReadFrame();

        private void OnEnable()
        {
            viewCamera = GetComponent<Camera>();
            Paused = false;
            ResetBattle();
        }

        private void ResetBattle()
        {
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
            selectedSquads.Clear();
            InspectingNeighbors = false;
            map = new BattlefieldMap(new float2(-55, -38), new float2(55, 38),
                new BattlefieldWall(new float2(-2, -38), new float2(2, 2)),
                new BattlefieldWall(new float2(-2, 5), new float2(2, 38)));
            simulation?.Dispose();
            simulation = new BattleSimulation(squads, map);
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
            if (keyboard != null && keyboard.gKey.wasPressedThisFrame)
                StartGateDemo();
            else
                ReadPointer(keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed));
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
                simulation.Step();
        }

        private void OnGUI()
        {
            var frame = Frame;
            GUI.Box(new Rect(0, 0, Screen.width, HudHeight), GUIContent.none);
            GUI.Label(new Rect(14, 7, 620, 23), $"BattleScale  |  {frame.Positions.Length:N0} units  |  Tick {frame.Tick}");
            string help = InspectingNeighbors
                ? "Left click unit   ·   N resume squad selection"
                : "Left click squad   ·   Shift-click second squad   ·   Right click move   ·   Space pause   ·   . step";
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
