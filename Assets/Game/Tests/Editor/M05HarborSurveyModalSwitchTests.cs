using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rpg.Tests.Editor
{
    public sealed class M05HarborSurveyModalSwitchTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static void SeedVerifiedLanding(
            Func<string, int> read, Action<string, int> write)
        {
            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Verified civilian hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(fog.IsComplete && fog.Succeeded, Is.True);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(2, 3, true, true), read, write), Is.True);
        }

        private static void WalkTo(RedSaltHarborExplorationHost host, Vector2 target)
        {
            for (int axis = 0; axis < 2; axis++)
            {
                for (int i = 0; i < 900; i++)
                {
                    float delta = axis == 0
                        ? target.x - host.PlayerPosition.x
                        : target.y - host.PlayerPosition.y;
                    if (Mathf.Abs(delta) <= 0.25f)
                        break;
                    Vector2 input = axis == 0
                        ? new Vector2(Mathf.Sign(delta), 0f)
                        : new Vector2(0f, Mathf.Sign(delta));
                    host.StepExploration(input, 0.03f);
                }
            }
            Assert.That(Vector2.Distance(host.PlayerPosition, target), Is.LessThan(0.5f));
        }

        private static void Press(
            InputTestFixture input, Keyboard keyboard, M05RedSaltHarborSceneHost scene, Key key)
        {
            input.Press(keyboard[key]);
            InputSystem.Update();
            scene.Tick(0f);
            input.Release(keyboard[key]);
            InputSystem.Update();
            scene.Tick(0f);
        }

        [Test]
        public void SurveyModalHotkeysSwitchAnOpenJournalWithoutResumingMovement()
        {
            var input = new InputTestFixture();
            input.Setup();
            GameObject root = new GameObject("M05 survey modal-switch regression");
            GameObject cameraObject = new GameObject("M05 survey modal-switch camera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;

            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M05RedSaltHarborSceneHost scene = null;
            try
            {
                Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
                SeedVerifiedLanding(read, write);
                scene = new M05RedSaltHarborSceneHost(
                    root.transform, camera, read, write, _ => { }, () => { });

                WalkTo(scene.Exploration, new Vector2(22.5f, 24.5f));
                Assert.That(scene.Exploration.TryInteractAtCurrentPosition(), Is.True);
                RpgMapPlayableSession survey = scene.ActiveSurvey;
                Assert.That(survey, Is.Not.Null);
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);

                Press(input, keyboard, scene, Key.Tab);
                Assert.That(survey.JournalPanel.IsVisible, Is.True);
                Assert.That(survey.JournalPanel.CurrentTab,
                    Is.EqualTo(RpgQuestJournalTab.ActiveQuests));

                Vector2 beforeTravelHotkey = survey.Host.PlayerPosition;
                Press(input, keyboard, scene, Key.T);
                Assert.That(survey.JournalPanel.IsVisible, Is.True);
                Assert.That(survey.JournalPanel.CurrentTab,
                    Is.EqualTo(RpgQuestJournalTab.FastTravelBeacons));
                Assert.That(survey.StepMovement(Vector2.right, 0.5f), Is.False);
                Assert.That(survey.Host.PlayerPosition, Is.EqualTo(beforeTravelHotkey),
                    "Switching journal tabs must not leak the same input frame into movement.");

                Press(input, keyboard, scene, Key.M);
                Assert.That(survey.JournalPanel.IsVisible, Is.False);
                Assert.That(survey.MinimapHud.IsOverviewMode, Is.True);
                Assert.That(scene.ActiveSurvey, Is.SameAs(survey));

                Press(input, keyboard, scene, Key.Escape);
                Assert.That(survey.MinimapHud.IsOverviewMode, Is.False);
                Assert.That(scene.ActiveSurvey, Is.SameAs(survey));
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
            }
            finally
            {
                scene?.Dispose();
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
                if (cameraObject != null) UnityEngine.Object.DestroyImmediate(cameraObject);
                input.TearDown();
            }
        }
    }
}
