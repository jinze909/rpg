using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEditor.SceneManagement;

namespace Rpg.Tests.Editor
{
    public sealed class M06MineCampSceneHostLifecycleTests
    {
        private static void SeedVerifiedLanding(Dictionary<string, int> save)
        {
            Func<string, int> read = key =>
                save.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (key, value) => save[key] = value;

            var manifest = new M04DepartureManifest(M03VoyageChoice.QiQueMerchant,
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
                new M05LandingReport(3, 8, true, true), read, write), Is.True);
        }

        private static GameObject CreateTestOrthographicCamera(out Camera camera)
        {
            var camObj = new GameObject("M06 scene host lifecycle camera", typeof(Camera));
            camera = camObj.GetComponent<Camera>();
            camera.orthographic = true;
            return camObj;
        }

        [Test]
        public void ExternalExplorationDisposalReportsIsDisposedAndExitsOnceOnTick()
        {
            var root = new GameObject("M06 scene host external exploration dispose");
            var camObj = CreateTestOrthographicCamera(out Camera camera);
            var save = new Dictionary<string, int>();
            SeedVerifiedLanding(save);
            Func<string, int> read = key => save.TryGetValue(key, out int v) ? v : 0;
            Action<string, int> write = (key, value) => save[key] = value;
            int exitCount = 0;
            M06MineCampSceneHost host = null;
            try
            {
                host = new M06MineCampSceneHost(
                    root.transform, camera, read, write, () => exitCount++);
                Assert.That(host.IsDisposed, Is.False);

                host.Exploration.Dispose();
                Assert.That(host.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => host.Tick(0.016f));
                Assert.DoesNotThrow(() => host.Tick(0.016f));
                Assert.That(exitCount, Is.EqualTo(1));
                Assert.That(host.Exploration, Is.Null);
                Assert.That(host.CameraRig, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(camObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator MineCampBackPausesAndRequiresTwoDistinctReturnPresses()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;

            var input = new InputTestFixture();
            var root = new GameObject("M06 live pause test");
            var camObj = CreateTestOrthographicCamera(out Camera camera);
            M06MineCampSceneHost host = null;
            input.Setup();
            try
            {
                var gamepad = InputSystem.AddDevice<Gamepad>();
                var save = new Dictionary<string, int>();
                SeedVerifiedLanding(save);
                Func<string, int> read = key => save.TryGetValue(key, out int v) ? v : 0;
                int exits = 0;
                host = new M06MineCampSceneHost(root.transform, camera, read, (key, value) => save[key] = value,
                    () => exits++);
                Vector2 initial = host.Exploration.PlayerPosition;

                // Give the new action map one live input frame and consume
                // any stale release before asking the host to handle Back.
                yield return null;
                host.Tick(0f);
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East));
                float firstPauseDeadline = Time.realtimeSinceStartup + 2f;
                do
                {
                    yield return null;
                    host.Tick(0.016f);
                } while (!RpgInputAdapter.IsUiContextActive &&
                         Time.realtimeSinceStartup < firstPauseDeadline);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True,
                    "A new Back input must open the pause menu.");
                // Inspect the menu in the same host tick that opened it, before the skin scan can run.
                Canvas pauseCanvas = root.GetComponentsInChildren<Canvas>()
                    .Single(canvas => canvas.name == "Story pause canvas");
                Button[] pauseButtons = pauseCanvas.GetComponentsInChildren<Button>(true);
                Button resume = pauseButtons.Single(button => button.name == "Story pause continue");
                Button logClose = pauseButtons.Single(button => button.name == "Story pause log close");
                Assert.That(logClose.gameObject.activeInHierarchy, Is.False);
                foreach (Button button in pauseButtons)
                {
                    Assert.That((button.targetGraphic as Image)?.sprite, Is.Not.Null, button.name);
                    AssertDecorativeImage(button.transform, RpgLiveUiArtSkinOverhaul.ButtonRimName);
                }
                AssertDecorativeImage(resume.transform.parent, RpgLiveUiArtSkinOverhaul.PanelFrameName);
                RpgFrameCapture.CaptureStoryCanvas(pauseCanvas, "m06-story-pause-first-frame");

                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                yield return null;
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(exits, Is.Zero);
                input.Set(gamepad.leftStick, Vector2.right);
                host.Tick(0.15f);
                Assert.That(host.Exploration.PlayerPosition, Is.EqualTo(initial));
                input.Set(gamepad.leftStick, Vector2.zero);
                resume.onClick.Invoke();
                yield return null;
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                Assert.That(host.Exploration.PlayerPosition, Is.EqualTo(initial));

                // Give the new action map one live input frame and consume
                // any stale release before asking the host to handle Back.
                yield return null;
                host.Tick(0f);
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East));
                float secondPauseDeadline = Time.realtimeSinceStartup + 2f;
                do
                {
                    yield return null;
                    host.Tick(0.016f);
                } while (!RpgInputAdapter.IsUiContextActive &&
                         Time.realtimeSinceStartup < secondPauseDeadline);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True,
                    "A new Back input must open the pause menu.");
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                yield return null;
                Button leave = root.GetComponentsInChildren<Button>()
                    .Single(button => button.name == "Story pause return");
                leave.onClick.Invoke();
                leave.onClick.Invoke();
                Assert.That(exits, Is.Zero, "A single frame cannot request and confirm leaving.");
                yield return null;
                leave.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(exits, Is.EqualTo(1));
            }
            finally
            {
                host?.Dispose();
                input.TearDown();
                UnityEngine.Object.Destroy(camObj);
                UnityEngine.Object.Destroy(root);
            }
            yield return new ExitPlayMode();
        }

        private static void AssertDecorativeImage(Transform owner, string name)
        {
            Image[] decorations = owner.Cast<Transform>()
                .Where(child => child.name == name)
                .Select(child => child.GetComponent<Image>())
                .ToArray();
            Assert.That(decorations, Has.Length.EqualTo(1), owner.name);
            Assert.That(decorations[0], Is.Not.Null, owner.name);
            Assert.That(decorations[0].sprite, Is.Not.Null, owner.name);
            Assert.That(decorations[0].raycastTarget, Is.False, owner.name);
        }

        [Test]
        public void DestroyedParentReportsIsDisposedAndExitsOnceOnTick()
        {
            var root = new GameObject("M06 scene host destroyed parent");
            var camObj = CreateTestOrthographicCamera(out Camera camera);
            var save = new Dictionary<string, int>();
            SeedVerifiedLanding(save);
            Func<string, int> read = key => save.TryGetValue(key, out int v) ? v : 0;
            Action<string, int> write = (key, value) => save[key] = value;
            int exitCount = 0;
            M06MineCampSceneHost host = null;
            try
            {
                host = new M06MineCampSceneHost(
                    root.transform, camera, read, write, () => exitCount++);
                Assert.That(host.IsDisposed, Is.False);

                UnityEngine.Object.DestroyImmediate(root);
                Assert.That(host.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => host.Tick(0.016f));
                Assert.DoesNotThrow(() => host.Tick(0.016f));
                Assert.That(exitCount, Is.EqualTo(1));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(camObj);
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TickIgnoresNonFiniteAndNonPositiveDeltaSecondsWithoutPoisoningPosition()
        {
            var root = new GameObject("M06 scene host non-finite delta");
            var camObj = CreateTestOrthographicCamera(out Camera camera);
            var save = new Dictionary<string, int>();
            SeedVerifiedLanding(save);
            Func<string, int> read = key => save.TryGetValue(key, out int v) ? v : 0;
            Action<string, int> write = (key, value) => save[key] = value;
            int exitCount = 0;
            M06MineCampSceneHost host = null;
            try
            {
                host = new M06MineCampSceneHost(
                    root.transform, camera, read, write, () => exitCount++);
                Vector2 initialPosition = host.Exploration.PlayerPosition;

                foreach (float delta in new[]
                    { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, 0f })
                {
                    Assert.DoesNotThrow(() => host.Tick(delta));
                    Vector2 pos = host.Exploration.PlayerPosition;
                    Assert.That(!float.IsNaN(pos.x) && !float.IsInfinity(pos.x), Is.True);
                    Assert.That(!float.IsNaN(pos.y) && !float.IsInfinity(pos.y), Is.True);
                    Assert.That(pos, Is.EqualTo(initialPosition));
                }

                Assert.That(host.IsDisposed, Is.False);
                Assert.That(exitCount, Is.Zero);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(camObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChangingMineCampRenderTargetRestoresLensWithoutWritingStoryFacts()
        {
            var root = new GameObject("M06 camera resize lifecycle");
            var cameraObject = CreateTestOrthographicCamera(out Camera camera);
            camera.enabled = false;
            var portrait = RenderTexture.GetTemporary(320, 568, 0);
            var landscape = RenderTexture.GetTemporary(960, 540, 0);
            var save = new Dictionary<string, int>();
            SeedVerifiedLanding(save);
            var before = new Dictionary<string, int>(save);
            M06MineCampSceneHost host = null;
            int exits = 0;
            try
            {
                camera.targetTexture = landscape;
                host = new M06MineCampSceneHost(root.transform, camera,
                    key => save.TryGetValue(key, out int value) ? value : 0,
                    (key, value) => save[key] = value, () => exits++);
                var rig = host.CameraRig;
                var pixel = camera.GetComponent<PixelPerfectCamera>();
                Assert.That(rig.FillsPortrait, Is.True);
                Vector2 player = host.Exploration.PlayerPosition;
                rig.RefreshFraming();
                float landscapeLens = rig.VirtualCamera.Lens.OrthographicSize;
                Assert.That(pixel.cropFrame, Is.EqualTo(PixelPerfectCamera.CropFrame.Windowbox));
                Assert.That(pixel.refResolutionX, Is.EqualTo(RpgCameraRig.ReferenceWidth));

                for (int iteration = 0; iteration < 2; iteration++)
                {
                    camera.targetTexture = portrait;
                    rig.RefreshFraming();
                    Assert.That(pixel.refResolutionX, Is.EqualTo(144));
                    Assert.That(pixel.cropFrame, Is.EqualTo(PixelPerfectCamera.CropFrame.None));
                    Assert.That(rig.VirtualCamera.Lens.OrthographicSize, Is.GreaterThan(landscapeLens));
                    camera.targetTexture = landscape;
                    rig.RefreshFraming();
                    Assert.That(pixel.refResolutionX, Is.EqualTo(RpgCameraRig.ReferenceWidth));
                    Assert.That(pixel.cropFrame, Is.EqualTo(PixelPerfectCamera.CropFrame.Windowbox));
                    Assert.That(rig.VirtualCamera.Lens.OrthographicSize, Is.EqualTo(landscapeLens));
                }

                Assert.That(host.Exploration.PlayerPosition, Is.EqualTo(player));
                Assert.That(save, Is.EquivalentTo(before));
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                camera.targetTexture = null;
                host?.Dispose();
                RenderTexture.ReleaseTemporary(portrait);
                RenderTexture.ReleaseTemporary(landscape);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExitAndDisposeAreIdempotentAndInvokeOnExitAtMostOnce()
        {
            var root = new GameObject("M06 scene host idempotent exit");
            var camObj = CreateTestOrthographicCamera(out Camera camera);
            var save = new Dictionary<string, int>();
            SeedVerifiedLanding(save);
            Func<string, int> read = key => save.TryGetValue(key, out int v) ? v : 0;
            Action<string, int> write = (key, value) => save[key] = value;
            int exitCount = 0;
            M06MineCampSceneHost host = null;
            try
            {
                host = new M06MineCampSceneHost(
                    root.transform, camera, read, write, () => exitCount++);
                host.Exit();
                host.Exit();
                host.Dispose();
                host.Dispose();

                Assert.That(exitCount, Is.EqualTo(1));
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.Exploration, Is.Null);
                Assert.That(host.CameraRig, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(camObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
