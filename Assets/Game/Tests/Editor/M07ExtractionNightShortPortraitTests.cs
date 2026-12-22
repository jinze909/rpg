using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M07ExtractionNightShortPortraitTests
    {
        private GameObject root;
        private M07ExtractionNightView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M07 extraction night short portrait root");
        }

        [TearDown]
        public void TearDown()
        {
            view?.Dispose();
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        [Test]
        public void ShortPortraitStagesReach44PxTouchFloorInChinese()
        {
            AssertShortPortraitStages(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitStagesReach44PxTouchFloorInEnglish()
        {
            AssertShortPortraitStages(RpgUiLocalization.English, "-en");
        }

        [Test]
        public void ShortPortraitRestoresTallPortraitAndLandscapeLayouts()
        {
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);

            view = new M07ExtractionNightView(root.transform, session, (liang, yida) =>
                Assert.That(session.TryCompleteDockRollCall(liang, yida, true, read, write), Is.True));

            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1168f)));
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta.y, Is.EqualTo(136f));

            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 844f)));
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta.y, Is.EqualTo(72f));

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 264f)));
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta.y, Is.EqualTo(36f));

            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1168f)));
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta.y, Is.EqualTo(136f));
        }

        private void AssertShortPortraitStages(string language, string suffix)
        {
            RpgUiLocalization.SetLanguage(language);
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);

            view = new M07ExtractionNightView(
                root.transform,
                session,
                (liang, yida) => Assert.That(
                    session.TryCompleteDockRollCall(liang, yida, true, read, write), Is.True),
                taoJiRescuedInScene: () => true);

            Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
            Text nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
            Text advanceLabel = view.AdvanceButton.GetComponentInChildren<Text>(true);
            Text taoJiLabel = view.TaoJiVesselButton.GetComponentInChildren<Text>(true);

            // Stage 1: RouteExecution (2 choices).
            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1168f)));
            FinishReading();
            AssertNativeShortPortraitRender(canvas,
                new[] { view.ExecutePlanButton, view.PivotFallbackButton },
                new[]
                {
                    (view.Heading, 9, "route heading"),
                    (view.Pager.PageText, 8, "route body"),
                    (view.ExecutePlanButton.GetComponentInChildren<Text>(true), 8, "execute plan"),
                    (view.PivotFallbackButton.GetComponentInChildren<Text>(true), 8, "pivot fallback")
                });

            // Stage 2: OulinLockAndYidaGate (multi-page reading with NextButton, then AdvanceButton).
            view.ExecutePlanButton.onClick.Invoke();
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.OulinLockAndYidaGate));
            Assert.That(view.Pager.IsReading, Is.True);
            view.Pager.RevealPage();
            AssertNativeShortPortraitRender(canvas,
                new[] { view.Pager.NextButton },
                new[]
                {
                    (view.Heading, 9, "reading heading"),
                    (view.Pager.PageText, 8, "reading body"),
                    (nextLabel, 9, "pager next")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m07-extraction-night-short-reading" + suffix, 320, 568);

            FinishReading();
            AssertNativeShortPortraitRender(canvas,
                new[] { view.AdvanceButton },
                new[]
                {
                    (view.Heading, 9, "tunnel heading"),
                    (view.Pager.PageText, 8, "tunnel body"),
                    (advanceLabel, 8, "tunnel advance")
                });

            // Stage 3: RusLedgerConfrontation (4 simultaneous choices).
            view.AdvanceButton.onClick.Invoke();
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.RusLedgerConfrontation));
            FinishReading();
            Button[] rusChoices =
            {
                view.ArrestRusButton,
                view.RusFledButton,
                view.RusLostContractButton,
                view.RusShelteredButton
            };
            AssertNativeShortPortraitRender(canvas, rusChoices, new[]
            {
                (view.Heading, 9, "rus heading"),
                (view.Pager.PageText, 8, "rus body"),
                (rusChoices[0].GetComponentInChildren<Text>(true), 8, "rus choice 0"),
                (rusChoices[1].GetComponentInChildren<Text>(true), 8, "rus choice 1"),
                (rusChoices[2].GetComponentInChildren<Text>(true), 8, "rus choice 2"),
                (rusChoices[3].GetComponentInChildren<Text>(true), 8, "rus choice 3")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m07-extraction-night-short-rus" + suffix, 320, 568);

            // Stage 4: ReturnLettersCheck -> Advance to DockRollCall.
            view.RusFledButton.onClick.Invoke();
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnLettersCheck));
            FinishReading();
            view.AdvanceButton.onClick.Invoke();

            // Stage 5: DockRollCall (5 simultaneous buttons: TaoJiVessel + 4 choices).
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
            FinishReading();
            Button[] rollCallControls =
            {
                view.TaoJiVesselButton,
                view.LiangStayButton,
                view.LiangPersuadeButton,
                view.LiangForceButton,
                view.YidaChoiceButton
            };
            AssertNativeShortPortraitRender(canvas, rollCallControls, new[]
            {
                (view.Heading, 9, "rollcall heading"),
                (view.Pager.PageText, 8, "rollcall body"),
                (taoJiLabel, 8, "tao ji vessel"),
                (view.LiangStayButton.GetComponentInChildren<Text>(true), 8, "liang stay"),
                (view.LiangPersuadeButton.GetComponentInChildren<Text>(true), 8, "liang persuade"),
                (view.LiangForceButton.GetComponentInChildren<Text>(true), 8, "liang force"),
                (view.YidaChoiceButton.GetComponentInChildren<Text>(true), 8, "yida choice")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m07-extraction-night-short-rollcall" + suffix, 320, 568);

            // Stage 6: ReturnVoyage (FogSeaStage above panel + expanded body + 44px AdvanceButton).
            view.LiangStayButton.onClick.Invoke();
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            Assert.That(view.VoyageSea, Is.Not.Null);
            Assert.That(view.VoyageSea.Root.localScale.x, Is.EqualTo(1f));
            float seaBottom = view.VoyageSea.Root.anchoredPosition.y -
                FogSeaStage.Size.y * 0.5f * view.VoyageSea.Root.localScale.y;
            Assert.That(seaBottom, Is.GreaterThanOrEqualTo(view.PanelTop + M07ExtractionNightView.VoyageSeaMargin));

            FinishReading();
            AssertNativeShortPortraitRender(canvas,
                new[] { view.AdvanceButton },
                new[]
                {
                    (view.Heading, 9, "voyage heading"),
                    (view.Pager.PageText, 10, "voyage body"),
                    (advanceLabel, 8, "voyage advance")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m07-extraction-night-short-voyage" + suffix, 320, 568);
        }

        private void FinishReading()
        {
            int guard = 0;
            while (view.Pager.IsReading && guard++ < 24)
                view.Pager.NextButton.onClick.Invoke();
            Assert.That(view.Pager.IsReading, Is.False);
            view.Pager.RevealPage();
        }

        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM06(
            Dictionary<string, int> values,
            M06RescuePlan plan)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);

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

            Assert.That(M05LettersFacts.TryRecord(M05LetterDecision.TakePacket, read, write), Is.True);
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
                new M06ReunionRecord(plan, true, M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
        }

        private static void AssertNativeShortPortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels)
        {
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
            var probeObject = new GameObject("M07ExtractionNight 320x568 canvas raycast", typeof(Camera));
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
                var screenRects = new List<(string name, Rect rect)>(controls.Length);
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    Assert.That(button.gameObject.activeInHierarchy, Is.True,
                        button.name + " must be active in short portrait.");
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    float heightPx = high.y - low.y;
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f,
                        Is.True, button.name + " must fit 320x568 viewport.");
                    Assert.That(heightPx, Is.GreaterThanOrEqualTo(44f),
                        button.name + " must meet 44 px mobile touch-target floor on 320x568.");
                    var rect = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
                    foreach (var prev in screenRects)
                    {
                        Assert.That(rect.Overlaps(prev.rect), Is.False,
                            button.name + " must not overlap " + prev.name + ".");
                    }
                    screenRects.Add((button.name, rect));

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

                foreach (var (label, minRenderedPx, fieldName) in labels)
                {
                    var actual = label.cachedTextGenerator;
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * canvas.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        fieldName + " rendered font size must reach short-portrait readability floor.");
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit
                        ? Mathf.RoundToInt(renderedFontPx / settings.scaleFactor)
                        : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var unclipped = new TextGenerator();
                    Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, fieldName);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0), fieldName);
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        fieldName + " must render unclipped on 320x568.");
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
