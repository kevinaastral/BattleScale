using System.Collections;
using BattleScale.UnityHost;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace BattleScale.Tests
{
    public class BattlefieldSceneTests
    {
        [UnityTest]
        public IEnumerator SceneSpawnsTeamsAndProcessesPausedMoveWithOneStep()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Battlefield.unity");
            var sceneHost = Object.FindAnyObjectByType<BattleHost>();
            Assert.That(sceneHost, Is.Not.Null);
            var setup = new SerializedObject(sceneHost);
            Assert.That(setup.FindProperty("unitMesh").objectReferenceValue, Is.InstanceOf<Mesh>());
            var neighborhood = setup.FindProperty("neighborhoodMaterial").objectReferenceValue as Material;
            Assert.That(neighborhood, Is.Not.Null);
            Assert.That(neighborhood.enableInstancing, Is.True);
            var materials = setup.FindProperty("teamMaterials");
            Assert.That(materials.arraySize, Is.EqualTo(2));
            for (int team = 0; team < materials.arraySize; team++)
            {
                var material = materials.GetArrayElementAtIndex(team).objectReferenceValue as Material;
                Assert.That(material, Is.Not.Null);
                Assert.That(material.enableInstancing, Is.True);
            }

            yield return new EnterPlayMode();
            var host = Object.FindAnyObjectByType<BattleHost>();
            var camera = host.GetComponent<Camera>();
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
                Assert.That(host.SelectedSquad, Is.EqualTo(2));
                Vector2 target = camera.WorldToScreenPoint(Vector3.zero);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = target }.WithButton(MouseButton.Right));
                yield return null;
                Assert.That(host.Frame.Tick, Is.EqualTo(tick));
                Assert.That(host.Frame.GetSquad(2).Center, Is.EqualTo(center));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Period));
                yield return null;
                Assert.That(host.Frame.Tick, Is.EqualTo(tick + 1));
                Assert.That(host.Frame.GetSquad(2).Center.x, Is.GreaterThan(center.x));
                Assert.That(host.Paused, Is.True);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.N));
                yield return null;
                Assert.That(host.InspectingNeighbors, Is.True);
                var unitPosition = host.Frame.Positions[0];
                Vector2 unitScreen = camera.WorldToScreenPoint(new Vector3(unitPosition.x, 0, unitPosition.y));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = unitScreen }.WithButton(MouseButton.Left));
                yield return null;
                Assert.That(host.Frame.InspectedUnitRow, Is.Zero);
                Assert.That(host.SelectedSquad, Is.EqualTo(2));
                Assert.That(host.Frame.Tick, Is.EqualTo(tick + 1));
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
    }
}
