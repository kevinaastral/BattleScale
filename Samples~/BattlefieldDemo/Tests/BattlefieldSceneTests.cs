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
            Assert.That(counts, Is.EqualTo(new[] { 500, 500 }));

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
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return null;
                Assert.That(host.Paused, Is.True);
                long tick = host.Frame.Tick;

                var center = host.Frame.GetSquad(2).Center;
                Vector2 origin = camera.WorldToScreenPoint(new Vector3(center.x, 0, center.y));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = origin }.WithButton(MouseButton.Left));
                yield return null;
                Assert.That(host.SelectedSquads, Is.EqualTo(new[] { 2 }));
                Vector2 target = camera.WorldToScreenPoint(Vector3.zero);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = target }.WithButton(MouseButton.Right));
                yield return null;
                Assert.That(host.Frame.Tick, Is.EqualTo(tick));
                Assert.That(host.Frame.GetSquad(2).Center, Is.EqualTo(center));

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
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Period));
                yield return null;
                Assert.That(host.Frame.GetSquad(2).MoveOrder, Is.EqualTo(MoveOrderStatus.Accepted));
                Assert.That(host.Frame.PathSearches, Is.EqualTo(1));
                Assert.That(host.Frame.GetSquadRoute(2).Length, Is.GreaterThan(2));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.N));
                yield return null;
                Assert.That(host.InspectingNeighbors, Is.True);
                var unitPosition = host.Frame.Positions[0];
                Vector2 unitScreen = camera.WorldToScreenPoint(new Vector3(unitPosition.x, 0, unitPosition.y));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = unitScreen }.WithButton(MouseButton.Left));
                yield return null;
                Assert.That(host.Frame.InspectedUnitRow, Is.Zero);
                Assert.That(host.SelectedSquads, Is.EqualTo(new[] { 2 }));
                Assert.That(host.Frame.Tick, Is.EqualTo(tick + 2));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.N));
                Vector2 first = camera.WorldToScreenPoint(new Vector3(-31, 0, -26));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = first }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift));
                Vector2 second = camera.WorldToScreenPoint(new Vector3(-31, 0, -13));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = second }.WithButton(MouseButton.Left));
                yield return null;
                Assert.That(host.SelectedSquads, Is.EqualTo(new[] { 0, 1 }));

                Vector2 pairTarget = camera.WorldToScreenPoint(new Vector3(-18, 0, -19.5f));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pairTarget }.WithButton(MouseButton.Right));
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
                Assert.That(host.Frame.GetLivingCount(0), Is.EqualTo(500));
                Assert.That(host.Frame.GetLivingCount(1), Is.EqualTo(500));
                int archers = 0;
                int guardians = 0;
                for (int row = 0; row < host.Frame.Positions.Length; row++)
                {
                    archers += host.Frame.GetUnitKind(row) == UnitKind.Archer ? 1 : 0;
                    guardians += host.Frame.GetUnitKind(row) == UnitKind.Guardian ? 1 : 0;
                }
                Assert.That(archers, Is.EqualTo(400));
                Assert.That(guardians, Is.EqualTo(200));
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
