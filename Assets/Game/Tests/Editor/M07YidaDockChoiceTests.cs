using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class M07YidaDockChoiceTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM06(Dictionary<string, int> values, M06RescuePlan plan)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M05LettersFacts.TryRecord(
                M05LetterDecision.TakePacket, read, write), Is.True);
            foreach (M06FamilyLetterRecipient recipient in new[]
            {
                M06FamilyLetterRecipient.TaoJi,
                M06FamilyLetterRecipient.LedgerMiner,
                M06FamilyLetterRecipient.PendingMiner
            })
            {
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(recipient, read, write), Is.True);
            }
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    plan, true,
                    M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
        }

        private static void AdvanceToDockRollCall(M07ExtractionNightView view, bool pivotFallback = false)
        {
            if (pivotFallback)
                view.PivotFallbackButton.onClick.Invoke();
            else
                view.ExecutePlanButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.ArrestRusButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
        }

        [Test]
        public void ChinesePortraitDockChoicesAreReachableAndCommitTogether()
            => AssertLiveDockChoices(true, 320, 800);

        [Test]
        public void EnglishPortraitDockChoicesAreReachableAndCommitTogether()
            => AssertLiveDockChoices(false, 320, 800);

        [Test]
        public void ChineseLandscapeDockChoicesAreReachableAndCommitTogether()
            => AssertLiveDockChoices(true, 960, 540);

        [Test]
        public void EnglishLandscapeDockChoicesAreReachableAndCommitTogether()
            => AssertLiveDockChoices(false, 960, 540);

        private static void AssertLiveDockChoices(bool chinese, int width, int height)
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M07 final dock live choice evidence");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            var read = Reader(values);
            M07ExtractionNightHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                host = new M07ExtractionNightHost(root.transform, () => true, () => true, read,
                    (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                AdvanceToDockRollCall(view);
                view.LayoutForViewportAspect((float)width / height);
                var yida = view.YidaChoiceButton;
                var liang = view.LiangStayButton;
                var beforeChoices = new Dictionary<string, int>(values);
                Assert.That(view.Pager.HasMorePages, Is.True);
                Assert.That(yida.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
                view.Pager.FinishAll();
                view.Pager.RevealPage();
                Assert.That(view.Pager.HasMorePages, Is.False);
                Assert.That(yida.GetComponent<CanvasGroup>().blocksRaycasts, Is.True);
                Assert.That(liang.GetComponent<CanvasGroup>().blocksRaycasts, Is.True);
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));

                var canvas = view.Panel.GetComponentInParent<Canvas>();
                string frame = $"m07-yida-dock-{width}x{height}-{(chinese ? "zh" : "en")}";
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, frame + "-before", width, height);
                var buttons = new[] { yida, liang, view.LiangPersuadeButton, view.LiangForceButton };
                DispatchDockClick(canvas, buttons, yida, width, height);
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
                Assert.That(values, Is.EquivalentTo(beforeChoices), "Changing Yida's choice must not save anything.");
                Assert.That(yida.GetComponentInChildren<Text>(true).text,
                    Does.Contain(chinese ? "不带他走" : "Leave behind"));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, frame + "-switched", width, height);

                DispatchDockClick(canvas, buttons, liang, width, height);
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.YidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void DispatchDockClick(Canvas canvas, Button[] choices, Button activate,
            int width, int height)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                // Exercise logical state even when there can be no native hit evidence.
                activate.onClick.Invoke();
                return;
            }
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var previousMode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            var previousDistance = canvas.planeDistance;
            var previousScale = canvas.scaleFactor;
            var previousScaler = scaler.enabled;
            var previousTarget = RenderTexture.active;
            var probe = new GameObject("M07 dock edge raycast", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(width, height, 24);
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                    height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var results = new List<RaycastResult>();
                var point = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                GameObject Receiver(Vector2 at)
                {
                    point.position = at;
                    results.Clear();
                    raycaster.Raycast(point, results);
                    return results.Count == 0 ? null :
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(results[0].gameObject);
                }

                var corners = new Vector3[4];
                var activationPoint = Vector2.zero;
                foreach (var choice in choices)
                {
                    Assert.That(choice.IsInteractable(), Is.True, choice.name);
                    ((RectTransform)choice.transform).GetWorldCorners(corners);
                    Vector2 upperLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[1]);
                    Vector2 lowerRight = RectTransformUtility.WorldToScreenPoint(camera, corners[3]);
                    Assert.That(upperLeft.x >= 0f && lowerRight.x <= width &&
                        lowerRight.y >= 0f && upperLeft.y <= height, Is.True, choice.name);
                    Assert.That(upperLeft.y - lowerRight.y,
                        Is.GreaterThanOrEqualTo(width < height ? 23f : 35f), choice.name);
                    float mid = (upperLeft.x + lowerRight.x) * 0.5f;
                    var lowerEdge = new Vector2(mid, lowerRight.y + 1f);
                    Assert.That(Receiver(lowerEdge), Is.SameAs(choice.gameObject), choice.name);
                    Assert.That(Receiver(new Vector2(mid, upperLeft.y - 1f)),
                        Is.SameAs(choice.gameObject), choice.name);
                    if (choice == activate)
                        activationPoint = lowerEdge;
                }
                var receiver = Receiver(activationPoint);
                Assert.That(receiver, Is.SameAs(activate.gameObject));
                Assert.That(ExecuteEvents.Execute(receiver, point, ExecuteEvents.pointerClickHandler), Is.True);
            }
            finally
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousDistance;
                canvas.scaleFactor = previousScale;
                scaler.enabled = previousScaler;
                camera.targetTexture = null;
                RenderTexture.active = previousTarget;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }

        [Test]
        public void OfficialHandoverAllowsCyclingAllThreeYidaChoicesAndPersistsSelection()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M07 yida official handover");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);

                M07ExtractionNightView view = host.ActiveView;
                AdvanceToDockRollCall(view);
                Text yidaLabel = view.YidaChoiceButton.GetComponentInChildren<Text>(true);

                Assert.That(view.CanHandYidaToInspector, Is.True);
                Assert.That(view.YidaChoiceButton.gameObject.activeSelf, Is.True);
                Assert.That(view.YidaChoiceButton.interactable, Is.True);
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));
                Assert.That(yidaLabel.text, Does.Contain("交镜湾监察方"));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                Assert.That(yidaLabel.text, Does.Contain("不带他走"));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));
                Assert.That(yidaLabel.text, Does.Contain("带他上船"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(yidaLabel.text, Does.Contain("Take aboard"));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));
                Assert.That(yidaLabel.text, Does.Contain("Hand to inspectors"));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                Assert.That(yidaLabel.text, Does.Contain("Leave behind"));

                view.LiangStayButton.onClick.Invoke();
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.YidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                Assert.That(read(M07ExtractionFacts.YidaChoiceKey), Is.EqualTo((int)M07YidaChoice.LeaveBehind));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NonInspectorRouteOmitsInspectorHandoverAndCyclesBetweenTakeAlongAndLeaveBehind()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M07 yida non inspector");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);

                M07ExtractionNightView view = host.ActiveView;
                AdvanceToDockRollCall(view);
                Text yidaLabel = view.YidaChoiceButton.GetComponentInChildren<Text>(true);

                Assert.That(view.CanHandYidaToInspector, Is.False);
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong),
                    "Without inspectors on site, HandToInspector must fall back to TakeAlong.");
                Assert.That(yidaLabel.text, Does.Contain("带他上船"));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));

                view.LiangPersuadeButton.onClick.Invoke();
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.YidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));
                Assert.That(read(M07ExtractionFacts.YidaChoiceKey), Is.EqualTo((int)M07YidaChoice.TakeAlong));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FallbackOfficialHandoverRestoresInspectorHandoverChoice()
        {
            var root = new GameObject("M07 yida fallback handover");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);

                M07ExtractionNightView view = host.ActiveView;
                AdvanceToDockRollCall(view, pivotFallback: true);

                Assert.That(view.Session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.FallbackOfficialHandover));
                Assert.That(view.CanHandYidaToInspector, Is.True);
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));

                view.LiangStayButton.onClick.Invoke();
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.YidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
