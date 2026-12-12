using System.Collections;
using System.IO;
using BattleScale.Simulation;
using BattleScale.UnityHost;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace BattleScale.Demo.Tests
{
    public class BattlefieldSceneTests
    {
        [UnityTest]
        public IEnumerator SceneSpawnsTeamsAndProcessesPausedMoveWithOneStep()
        {
            EditorSceneManager.OpenScene(FindBattlefieldScene());
            var sceneHost = Object.FindAnyObjectByType<BattleHost>();
            Assert.That(sceneHost, Is.Not.Null);
            var setup = new SerializedObject(sceneHost);
            Assert.That(setup.FindProperty("unitMesh").objectReferenceValue, Is.InstanceOf<Mesh>());
            var neighborhood = setup.FindProperty("neighborhoodMaterial").objectReferenceValue as Material;
            Assert.That(neighborhood, Is.Not.Null);
            Assert.That(neighborhood.enableInstancing, Is.True);
            Assert.That(setup.FindProperty("wallMaterial").objectReferenceValue, Is.InstanceOf<Material>());
            var materials = setup.FindProperty("teamMaterials");
            Assert.That(materials.arraySize, Is.EqualTo(2));
            for (int team = 0; team < materials.arraySize; team++)
            {
                var material = materials.GetArrayElementAtIndex(team).objectReferenceValue as Material;
                Assert.That(material, Is.Not.Null);
                Assert.That(material.name, Is.EqualTo(team == 0 ? "RedSquad" : "BlueSquad"));
                Assert.That(material.enableInstancing, Is.True);
            }

            yield return new EnterPlayMode();
            var host = Object.FindAnyObjectByType<BattleHost>();
            var camera = host.GetComponent<Camera>();
            Assert.That(((BattleSimulation)host.Simulation).SelectedMotionBackend, Is.EqualTo(MotionBackend.Jobs));
            var frame = host.Frame;
            var counts = new int[2];
            for (int row = 0; row < frame.Positions.Length; row++)
                counts[frame.GetSquad(frame.GetUnitSquad(row)).Team]++;
            Assert.That(frame.Positions.Length, Is.EqualTo(10000));
            Assert.That(counts, Is.EqualTo(new[] { 5000, 5000 }));

            // Route queued input to the game even when the batch Editor has no focused Game view.
            var settings = InputSystem.settings;
            var originalBackground = settings.backgroundBehavior;
            var originalRouting = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G, Key.Space));
                yield return null;
                Assert.That(host.Paused, Is.True);
                Assert.That(host.Frame.Positions.Length, Is.EqualTo(1000),
                    "The gate scenario remains a smaller movement regression after verifying the 10,000-unit default.");
                long tick = host.Frame.Tick;
                int pathSearchesBeforeMove = host.Frame.PathSearches;

                var center = host.Frame.GetSquad(2).Center;
                Vector2 origin = camera.WorldToScreenPoint(new Vector3(center.x, 0, center.y));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = origin }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = origin });
                yield return null;
                Assert.That(host.SelectedSquads, Is.EqualTo(new[] { 2 }));
                Vector2 target = camera.WorldToScreenPoint(Vector3.zero);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = target }.WithButton(MouseButton.Right));
                yield return null;
                Assert.That(host.Frame.Tick, Is.EqualTo(tick));
                Assert.That(host.Frame.GetSquad(2).Center, Is.EqualTo(center));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = target });
                yield return null;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Period));
                yield return null;
                Assert.That(host.Frame.Tick, Is.EqualTo(tick + 1));
                Assert.That(host.Frame.GetSquad(2).MoveOrder, Is.EqualTo(MoveOrderStatus.DestinationBlocked));
                Assert.That(host.Paused, Is.True);

                Vector2 across = camera.WorldToScreenPoint(new Vector3(18, 0, 0));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = across });
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = across }.WithButton(MouseButton.Right));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = across });
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Period));
                yield return null;
                Assert.That(host.Frame.GetSquad(2).MoveOrder, Is.EqualTo(MoveOrderStatus.Accepted));
                Assert.That(host.Frame.PathSearches, Is.EqualTo(pathSearchesBeforeMove + 1));
                Assert.That(host.Frame.GetSquadRoute(2).Length, Is.GreaterThan(2));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.N));
                yield return null;
                Assert.That(host.InspectingNeighbors, Is.True);
                var unitPosition = host.Frame.Positions[0];
                Vector2 unitScreen = camera.WorldToScreenPoint(new Vector3(unitPosition.x, 0, unitPosition.y));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = unitScreen }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = unitScreen });
                yield return null;
                Assert.That(host.Frame.InspectedUnitRow, Is.Zero);
                Assert.That(host.SelectedSquads, Is.EqualTo(new[] { 2 }));
                Assert.That(host.Frame.Tick, Is.EqualTo(tick + 2));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.N));
                yield return null;
                var firstCenter = host.Frame.GetSquad(0).Center;
                Vector2 first = camera.WorldToScreenPoint(new Vector3(firstCenter.x, 0, firstCenter.y));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = first }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = first });
                yield return null;
                Assert.That(host.SelectedSquads, Is.EqualTo(new[] { 0 }));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift));
                var secondCenter = host.Frame.GetSquad(1).Center;
                Vector2 second = camera.WorldToScreenPoint(new Vector3(secondCenter.x, 0, secondCenter.y));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = second }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = second });
                yield return null;
                Assert.That(host.SelectedSquads, Is.EqualTo(new[] { 0, 1 }));

                Vector2 pairTarget = camera.WorldToScreenPoint(new Vector3(-18, 0, -19.5f));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pairTarget }.WithButton(MouseButton.Right));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pairTarget });
                yield return null;
                Assert.That(host.Frame.Tick, Is.EqualTo(tick + 2));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Period));
                yield return null;
                Assert.That(host.Frame.Tick, Is.EqualTo(tick + 3));
                var firstMove = host.Frame.GetSquad(0);
                var secondMove = host.Frame.GetSquad(1);
                Assert.That(firstMove.MoveOrder, Is.EqualTo(MoveOrderStatus.Accepted));
                Assert.That(secondMove.MoveOrder, Is.EqualTo(MoveOrderStatus.Accepted));
                Assert.That(firstMove.Center.x, Is.GreaterThan(-31));
                Assert.That(secondMove.Center.x, Is.GreaterThan(-31));
                Assert.That(secondMove.Destination.y - firstMove.Destination.y, Is.EqualTo(11).Within(0.001));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.B));
                yield return null;
                Assert.That(host.Frame.Tick, Is.LessThanOrEqualTo(1));
                Assert.That(host.Frame.Outcome, Is.EqualTo(BattleOutcome.Ongoing));
                Assert.That(host.Frame.Positions.Length, Is.EqualTo(10000));
                Assert.That(host.Frame.GetLivingCount(0), Is.EqualTo(5000));
                Assert.That(host.Frame.GetLivingCount(1), Is.EqualTo(5000));
                int archers = 0;
                int guardians = 0;
                for (int row = 0; row < host.Frame.Positions.Length; row++)
                {
                    archers += host.Frame.GetUnitKind(row) == UnitKind.Archer ? 1 : 0;
                    guardians += host.Frame.GetUnitKind(row) == UnitKind.Guardian ? 1 : 0;
                }
                Assert.That(archers, Is.EqualTo(4000));
                Assert.That(guardians, Is.EqualTo(2000));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return null;
                Assert.That(host.Paused, Is.True);
                long battleTick = host.Frame.Tick;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Period));
                yield return null;
                Assert.That(host.Frame.Tick, Is.EqualTo(battleTick + 1));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
                yield return null;
                Assert.That(host.Frame.Tick, Is.Zero);
                Assert.That(host.SelectedSquads, Is.EqualTo(new[] { 2, 7 }));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Period));
                yield return null;
                Assert.That(host.Frame.Tick, Is.EqualTo(1));
                AssertGateDemoApproachesAndCompletes(host);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = originalRouting;
                settings.backgroundBehavior = originalBackground;
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator CameraMarqueeHudMinimapSettingsAndLodWorkWithoutChangingSimulation()
        {
            EditorSceneManager.OpenScene(FindBattlefieldScene());
            yield return new EnterPlayMode();
            var host = Object.FindAnyObjectByType<BattleHost>();
            var camera = host.GetComponent<Camera>();
            var originalTarget = host.CameraTarget;
            float originalYaw = host.CameraYaw;
            float originalPitch = host.CameraPitch;
            float originalDistance = host.CameraDistance;
            host.SetCameraState(new Vector3(300, 24, -300), -45, -5, 500);
            Assert.That(host.CameraTarget.x, Is.EqualTo(100));
            Assert.That(host.CameraTarget.z, Is.EqualTo(-100));
            Assert.That(host.CameraPitch, Is.EqualTo(18));
            Assert.That(host.CameraDistance, Is.EqualTo(180));
            Assert.That(Mathf.DeltaAngle(camera.transform.eulerAngles.x, 18), Is.EqualTo(0).Within(0.01));
            host.SetCameraState(originalTarget, originalYaw, originalPitch, originalDistance);

            var frame = host.Frame;
            long tick = frame.Tick;
            int units = frame.Positions.Length;
            Mesh detailed = host.MeshForDistance(UnitKind.Guardian, host.LodDistance - 1);
            Mesh simplified = host.MeshForDistance(UnitKind.Guardian, host.LodDistance + 1);
            Assert.That(detailed, Is.Not.Null);
            Assert.That(simplified, Is.Not.Null.And.Not.SameAs(detailed));
            Assert.That(BattleHost.ShouldUseLowDetail(host.LodDistance + 1, host.LodDistance), Is.True);
            Assert.That(host.Frame.Tick, Is.EqualTo(tick));
            Assert.That(host.Frame.Positions.Length, Is.EqualTo(units));

            var settings = InputSystem.settings;
            var originalBackground = settings.backgroundBehavior;
            var originalRouting = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return null;
                Assert.That(host.Paused, Is.True);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F2));
                yield return null;
                Assert.That(host.SettingsOpen, Is.True);
                host.SetCameraTuning(72, 145);
                Assert.That(host.CameraPanSpeed, Is.EqualTo(72));
                Assert.That(host.LodDistance, Is.EqualTo(145));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.That(host.ShowPerformanceHud, Is.True, "The large performance HUD is always visible.");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.M));
                yield return null;
                Assert.That(host.ShowMinimap, Is.False);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F2));
                yield return null;
                Assert.That(host.SettingsOpen, Is.False);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;

                float yaw = host.CameraYaw;
                Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center }.WithButton(MouseButton.Right));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center + new Vector2(28, 12) }.WithButton(MouseButton.Right));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center + new Vector2(28, 12) });
                yield return null;
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, host.CameraYaw)), Is.GreaterThan(1));

                Vector3 beforePan = host.CameraTarget;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center }.WithButton(MouseButton.Middle));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center + new Vector2(20, 10) }.WithButton(MouseButton.Middle));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center + new Vector2(20, 10) });
                yield return null;
                Assert.That(Vector3.Distance(beforePan, host.CameraTarget), Is.GreaterThan(0.01f));
                float distanceBeforeZoom = host.CameraDistance;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center, scroll = new Vector2(0, 1200) });
                yield return null;
                Assert.That(host.CameraDistance, Is.LessThan(distanceBeforeZoom));

                var selectionCameraState = host.CameraTarget;
                float selectionYaw = host.CameraYaw, selectionPitch = host.CameraPitch, selectionDistance = host.CameraDistance;
                host.SetCameraState(Vector3.zero, 0, 28, 75);
                frame = host.Frame;
                Rect firstPair = SquadBounds(frame, camera, 0, 1);
                Vector2 boxStart = new Vector2(firstPair.xMin - 3, firstPair.yMin - 3);
                Vector2 boxEnd = new Vector2(firstPair.xMax + 3, firstPair.yMax + 3);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = boxStart }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = boxEnd }.WithButton(MouseButton.Left));
                yield return null;
                Assert.That(host.IsBoxSelecting, Is.True);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = boxEnd });
                yield return null;
                Assert.That(host.SelectedSquads, Is.EqualTo(new[] { 0, 1 }));
                Rect thirdSquad = SquadBounds(host.Frame, camera, 2);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(thirdSquad.xMin - 3, thirdSquad.yMin - 3) }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(thirdSquad.xMax + 3, thirdSquad.yMax + 3) }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(thirdSquad.xMax + 3, thirdSquad.yMax + 3) });
                yield return null;
                Assert.That(host.SelectedSquads, Is.EqualTo(new[] { 0, 1, 2 }));
                Assert.That(host.Frame.Tick, Is.EqualTo(tick));
                Assert.That(host.Frame.Positions.Length, Is.EqualTo(units));
                host.SetCameraState(selectionCameraState, selectionYaw, selectionPitch, selectionDistance);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = originalRouting;
                settings.backgroundBehavior = originalBackground;
            }
            yield return new ExitPlayMode();
        }

        private static Rect SquadBounds(BattleFrame frame, Camera camera, params int[] squads)
        {
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int row = 0; row < frame.Positions.Length; row++)
            {
                if (System.Array.IndexOf(squads, frame.GetUnitSquad(row)) < 0)
                    continue;
                var position = frame.Positions[row];
                Vector3 screen = camera.WorldToScreenPoint(new Vector3(position.x, 0, position.y));
                min = Vector2.Min(min, screen);
                max = Vector2.Max(max, screen);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void AssertGateDemoApproachesAndCompletes(BattleHost host)
        {
            const int west = 2;
            const int east = 7;
            var first = host.Frame;
            Assert.That(first.GetSquad(west).MoveOrder, Is.EqualTo(MoveOrderStatus.Accepted));
            Assert.That(first.GetSquad(east).MoveOrder, Is.EqualTo(MoveOrderStatus.Accepted));
            for (int row = 0; row < first.Positions.Length; row++)
            {
                int squad = first.GetUnitSquad(row);
                float horizontalMove = first.Positions[row].x - first.PreviousPositions[row].x;
                if (squad == west)
                    Assert.That(horizontalMove, Is.Positive, $"West unit {row} should approach immediately.");
                if (squad == east)
                    Assert.That(horizontalMove, Is.Negative, $"East unit {row} should approach before admission.");
            }
            long westEntry = 0, eastEntry = 0, westArrival = 0, eastArrival = 0;
            float eastWaitX = 31f;
            while (host.Frame.Tick < 2200)
            {
                host.StepWhilePaused();
                var frame = host.Frame;
                bool westPassing = frame.IsPassingInSingleFile(west);
                bool eastPassing = frame.IsPassingInSingleFile(east);
                Assert.That(westPassing && eastPassing, Is.False);
                if (westEntry == 0 && westPassing)
                    westEntry = frame.Tick;
                if (eastEntry == 0 && eastPassing)
                    eastEntry = frame.Tick;
                if (westArrival == 0 && frame.GetSquad(east).FormationMotion == FormationMotion.WaitingForPassage)
                    eastWaitX = frame.GetSquad(east).Center.x;
                if (westArrival == 0 && frame.GetSquad(west).FormationMotion == FormationMotion.Holding)
                    westArrival = frame.Tick;
                if (eastArrival == 0 && frame.GetSquad(east).FormationMotion == FormationMotion.Holding)
                    eastArrival = frame.Tick;
                if (westArrival != 0 && eastArrival != 0)
                    break;
            }

            TestContext.WriteLine($"West entered at {westEntry} and reformed at {westArrival}. " +
                $"East waited at x={eastWaitX} before entering at {eastEntry} and reforming at {eastArrival}.");
            Assert.That(eastWaitX, Is.LessThan(28f), "The east squad should move to a waiting point before admission.");
            Assert.That(westEntry, Is.GreaterThan(0));
            Assert.That(westArrival, Is.GreaterThan(westEntry));
            Assert.That(eastEntry, Is.GreaterThan(westArrival));
            Assert.That(eastArrival, Is.GreaterThan(eastEntry));
        }

        private static string FindBattlefieldScene()
        {
            foreach (string guid in AssetDatabase.FindAssets("Battlefield t:Scene"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == "Battlefield" &&
                    path.StartsWith("Assets/Samples/BattleScale/", System.StringComparison.Ordinal) &&
                    path.Contains("/Battlefield Demo/Scenes/"))
                    return path;
            }

            throw new FileNotFoundException("Import the BattleScale Battlefield Demo sample into Assets/Samples first.");
        }
    }
}
