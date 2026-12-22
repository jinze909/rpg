using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M06PumpRoomReunionViewShortPortraitTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM05Arrival(
            Dictionary<string, int> values,
            M05LetterDecision letterDecision)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);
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
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M05LettersFacts.TryRecord(letterDecision, read, write), Is.True);
        }

        [Test]
        public void ShortPortraitLayoutKeepsAllControlsAtPhoneTouchFloorInChinese()
        {
            VerifyShortPortraitLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void ShortPortraitLayoutKeepsAllControlsAtPhoneTouchFloorInEnglish()
        {
            VerifyShortPortraitLayout(RpgUiLocalization.English);
        }

        private static void VerifyShortPortraitLayout(string language)
        {
            string savedLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M06 pump room reunion short portrait");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M06PumpRoomReunionView view = null;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                    read, write, out var session), Is.True);

                int saves = 0;
                view = new M06PumpRoomReunionView(root.transform, session, plan =>
                {
                    saves++;
                    Assert.That(session.TryConfirmRescuePlan(plan, read, write), Is.True);
                });
                var canvas = root.GetComponentInChildren<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";

                // 1. Short-portrait initial reading & pager Next button.
                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1140f)));
                if (view.Pager.IsReading)
                {
                    AssertNativeShortPortraitControls(canvas, new[] { view.Pager.NextButton });
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "m06-pump-reunion-short-reading" + suffix, 320, 568);
                    view.Pager.FinishAll();
                    view.Pager.RevealPage();
                }

                // 2. Greeting choices at 320x568.
                var greetingButtons = new[]
                {
                    view.GreetingBringBackButton,
                    view.GreetingWrenchButton,
                    view.GreetingWithdrawalOrChannelButton
                };
                AssertNativeShortPortraitControls(canvas, greetingButtons);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m06-pump-reunion-short-greeting" + suffix, 320, 568);

                // 3. Step through to LetterHandoff and verify all 3 letter buttons + AdvanceButton.
                view.GreetingWrenchButton.onClick.Invoke();
                FinishReading(view);
                AssertNativeShortPortraitControls(canvas, new[] { view.AdvanceButton });
                view.AdvanceButton.onClick.Invoke();
                FinishReading(view);
                view.TaoJiLetterButton.onClick.Invoke();
                FinishReading(view);
                view.LedgerLetterButton.onClick.Invoke();
                FinishReading(view);
                view.ReturnedLetterButton.onClick.Invoke();
                FinishReading(view);
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.True);
                AssertNativeShortPortraitControls(canvas, new[]
                {
                    view.TaoJiLetterButton,
                    view.LedgerLetterButton,
                    view.ReturnedLetterButton,
                    view.AdvanceButton
                });

                // 4. Step through to RescuePlanDecision and verify all 4 plan buttons at 320x568.
                view.AdvanceButton.onClick.Invoke();
                FinishReading(view);
                view.AdvanceButton.onClick.Invoke();
                FinishReading(view);
                view.ShenHelpButton.onClick.Invoke();
                FinishReading(view);
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));

                var planButtons = new[]
                {
                    view.OfficialHandoverButton,
                    view.CargoCoverButton,
                    view.MinerShutdownButton,
                    view.ForceBreakoutButton
                };
                AssertNativeShortPortraitControls(canvas, planButtons);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m06-pump-reunion-short-plans" + suffix, 320, 568);

                // 5. Switch 320x568 <-> 320x800 preserving finished pager state and tall-portrait metrics.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)view.OfficialHandoverButton.transform).sizeDelta.y,
                    Is.EqualTo(82f));
                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)view.OfficialHandoverButton.transform).sizeDelta.y,
                    Is.EqualTo(136f));

                // 6. Confirm rescue plan cleanly.
                view.MinerShutdownButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.Completed));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void FinishReading(M06PumpRoomReunionView view)
        {
            if (view.Pager != null && view.Pager.IsReading)
            {
                view.Pager.FinishAll();
                view.Pager.RevealPage();
            }
        }

        private static void AssertNativeShortPortraitControls(Canvas canvas, Button[] controls)
        {
            foreach (var button in controls)
            {
                var rect = (RectTransform)button.transform;
                Assert.That(rect.sizeDelta.y, Is.EqualTo(136f), button.name);
                Assert.That(rect.sizeDelta.x, Is.GreaterThanOrEqualTo(136f), button.name);
            }

            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("M06 320x568 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 568, 24);
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(320f / scaler.referenceResolution.x,
                    568f / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                        high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                        Is.True, button.name + " must fit 320x568 and reach 44 px touch target floor.");
                    if (!button.interactable)
                        continue;
                    foreach (float y in new[] { low.y + 1f, high.y - 1f })
                    {
                        data.position = new Vector2((low.x + high.x) * 0.5f, y);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        Assert.That(hits, Is.Not.Empty, button.name + " at y=" + y);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name + " at y=" + y);
                    }
                }
            }
            finally
            {
                RenderTexture.active = oldActive;
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                Canvas.ForceUpdateCanvases();
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probeObject);
            }
        }
    }
}
