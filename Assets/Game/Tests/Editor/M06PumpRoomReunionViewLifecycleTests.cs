using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M06PumpRoomReunionViewLifecycleTests
    {
        private static M06PumpRoomReunionSession CreateSession()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = key => values.TryGetValue(key, out int v) ? v : 0;
            Action<string, int> write = (key, value) => values[key] = value;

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
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            return session;
        }

        [Test]
        public void ActualEnglishReunionOpeningKeepsNextControlClearOfText() =>
            AssertActualReunionOpeningKeepsNextControlClearOfText(RpgUiLocalization.English);

        [Test]
        public void ActualChineseReunionOpeningKeepsNextControlClearOfText() =>
            AssertActualReunionOpeningKeepsNextControlClearOfText(RpgUiLocalization.Chinese);

        private static void AssertActualReunionOpeningKeepsNextControlClearOfText(string language)
        {
            var root = new GameObject("M06 reunion footer");
            string prior = RpgUiLocalization.Language;
            M06PumpRoomReunionView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = CreateSession();
                view = new M06PumpRoomReunionView(root.transform, session,
                    _ => Assert.Fail("Reading must not select a rescue plan."));
                var pager = view.Pager;
                Assert.That(pager.ReserveNextControlFooter, Is.True);
                pager.RevealPage();
                Assert.That(pager.HasMorePages, Is.True);
                Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
                Canvas.ForceUpdateCanvases();
                var text = new Vector3[4];
                var next = new Vector3[4];
                pager.PageText.rectTransform.GetWorldCorners(text);
                ((RectTransform)pager.NextButton.transform).GetWorldCorners(next);
                Assert.That(text[0].y, Is.GreaterThan(next[1].y),
                    "The next button must sit below the usable text area.");
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                    language == RpgUiLocalization.Chinese ? "m06-reunion-footer-zh" : "m06-reunion-footer-en");
                pager.NextButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.VesselBriefing));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(prior);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonFiniteAndNonPositiveAspects()
        {
            var root = new GameObject("M06 reunion view invalid aspect");
            M06PumpRoomReunionView view = null;
            try
            {
                M06PumpRoomReunionSession session = CreateSession();
                view = new M06PumpRoomReunionView(root.transform, session, _ => { });
                Vector3 initialScale = view.Panel.localScale;

                foreach (float aspect in new[]
                    { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 0f, -1.5f })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                    Assert.That(view.Panel.localScale, Is.EqualTo(initialScale));
                    Assert.That(view.IsDisposed, Is.False);
                }
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartialCanvasDestructionDisposesOnChoiceClickWithoutAdvancingSession()
        {
            var root = new GameObject("M06 reunion view partial choice click");
            M06PumpRoomReunionView view = null;
            try
            {
                M06PumpRoomReunionSession session = CreateSession();
                view = new M06PumpRoomReunionView(root.transform, session, _ => { });
                Button greetingBtn = view.GreetingBringBackButton;

                UnityEngine.Object.DestroyImmediate(view.Heading);
                Assert.DoesNotThrow(() => greetingBtn.onClick.Invoke());
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.VesselBriefing));
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartialCanvasDestructionDisposesOnAdvanceClickWithoutAdvancingSession()
        {
            var root = new GameObject("M06 reunion view partial advance click");
            M06PumpRoomReunionView view = null;
            try
            {
                M06PumpRoomReunionSession session = CreateSession();
                view = new M06PumpRoomReunionView(root.transform, session, _ => { });
                view.GreetingBringBackButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.PumpRoomWitnesses));
                Button advanceBtn = view.AdvanceButton;

                UnityEngine.Object.DestroyImmediate(view.Body);
                Assert.DoesNotThrow(() => advanceBtn.onClick.Invoke());
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.PumpRoomWitnesses));
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitReunionScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitReunionLayout(chinese: false);
        }

        [Test]
        public void PortraitReunionScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitReunionLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("M06 reunion missing border on resize");
            M06PumpRoomReunionView view = null;
            try
            {
                view = new M06PumpRoomReunionView(root.transform, CreateSession(), _ => { });
                Transform border = view.Panel.Find("M06 reunion border");
                Assert.That(border, Is.Not.Null);
                UnityEngine.Object.DestroyImmediate(border.gameObject);

                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f));
                Assert.That(view.Panel == null, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitReunionLayout(bool chinese)
        {
            var root = new GameObject("M06 reunion portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            M06PumpRoomReunionView view = null;
            using (new ChoiceConsequencesSetting(true))
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = CreateSession();
                M06RescuePlan? confirmed = null;
                view = new M06PumpRoomReunionView(root.transform, session, plan =>
                {
                    confirmed = plan;
                });
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var advanceRect = (RectTransform)view.AdvanceButton.transform;
                var advanceLabel = view.AdvanceButton.GetComponentInChildren<Text>(true);

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 880f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(144f, 76f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(advanceRect.sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
                Assert.That(advanceRect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                Assert.That(advanceLabel.fontSize, Is.EqualTo(28));
                Assert.That(advanceLabel.resizeTextMaxSize, Is.EqualTo(28));

                // Initial multi-page reading state: pager Next button clears body text and advances without selecting a plan.
                view.Pager.RevealPage();
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
                Canvas.ForceUpdateCanvases();
                var textCorners = new Vector3[4];
                var nextCorners = new Vector3[4];
                view.Pager.PageText.rectTransform.GetWorldCorners(textCorners);
                nextRect.GetWorldCorners(nextCorners);
                Assert.That(textCorners[0].y, Is.GreaterThan(nextCorners[1].y),
                    "Portrait Next button must clear the usable paged body area.");
                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 9, "Heading"),
                        (view.Pager.PageText, 8, "BodyPageText"),
                        (nextLabel, 10, "PagerNextLabel")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m06-reunion-portrait-reading" + suffix, 320, 800);

                // Advance to RescuePlanDecision where all 4 rescue choices stack vertically.
                session.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
                session.WitnessPumpRoomAndInspection();
                session.HearOulinRetaliationTruth();
                session.RespondToShen(M06ShenResponse.HelpRepairValve);
                view.Refresh();
                view.Pager.FinishAll();

                var planButtons = new[]
                {
                    view.OfficialHandoverButton,
                    view.CargoCoverButton,
                    view.MinerShutdownButton,
                    view.ForceBreakoutButton
                };
                float upperEdge = nextRect.anchoredPosition.y + nextRect.rect.yMin;
                var choiceLabels = new (Text label, int minRenderedPx, string fieldName)[planButtons.Length + 2];
                choiceLabels[0] = (view.Heading, 9, "Heading");
                choiceLabels[1] = (view.Pager.PageText, 8, "BodyPageText");
                for (int i = 0; i < planButtons.Length; i++)
                {
                    var rect = (RectTransform)planButtons[i].transform;
                    var label = planButtons[i].GetComponentInChildren<Text>();
                    Assert.That(planButtons[i].gameObject.activeInHierarchy, Is.True, planButtons[i].name);
                    Assert.That(planButtons[i].IsInteractable(), Is.True, planButtons[i].name);
                    Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(842f, 82f)), planButtons[i].name);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(26f), planButtons[i].name);
                    Assert.That(label.fontSize, Is.EqualTo(32), planButtons[i].name);
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(32), planButtons[i].name);
                    Assert.That(label.lineSpacing, Is.EqualTo(0.88f), planButtons[i].name);
                    string plan = M06PumpRoomReunionSession.FormatPlanLabel((M06RescuePlan)(i + 1), chinese);
                    int cost = plan.IndexOf(chinese ? '（' : '(');
                    Assert.That(cost, Is.GreaterThan(0), planButtons[i].name);
                    Assert.That(label.text, Is.EqualTo(plan.Substring(0, cost).TrimEnd()
                        + "\n" + plan.Substring(cost)));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(upperEdge), planButtons[i].name);
                    Assert.That(bottom, Is.GreaterThan(-view.Panel.rect.height / 2f), planButtons[i].name);
                    upperEdge = bottom;
                    choiceLabels[i + 2] = (label, 10, "RescueChoice" + i);
                }

                AssertNativePortraitRender(canvas, planButtons, choiceLabels, exactTwoLineButtons: planButtons);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m06-reunion-portrait-plans" + suffix, 320, 800);

                // The safe order must be visible with the default, action-only setting.
                RpgChoiceConsequences.Set(false);
                Assert.That(planButtons[2].GetComponentInChildren<Text>().text, Is.EqualTo(
                    chinese ? "先撤五百人，停泵三小时" : "Move 500 up; stop pump 3h"));
                AssertNativePortraitRender(canvas, planButtons, choiceLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m06-reunion-portrait-plans-default" + suffix, 320, 800);
                RpgChoiceConsequences.Set(true);

                // Restore 16:9 legacy geometry and verify all exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 244f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 102f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(15));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(15));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                Assert.That(((RectTransform)view.OfficialHandoverButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(414f, 36f)));
                for (int i = 0; i < planButtons.Length; i++)
                {
                    var label = planButtons[i].GetComponentInChildren<Text>();
                    Assert.That(label.fontSize, Is.EqualTo(14));
                    Assert.That(label.lineSpacing, Is.EqualTo(1f));
                    Assert.That(label.text,
                        Is.EqualTo(M06PumpRoomReunionSession.FormatPlanLabel((M06RescuePlan)(i + 1), chinese)));
                }
                Assert.That(advanceRect.sizeDelta, Is.EqualTo(new Vector2(222f, 36f)));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m06-reunion-legacy-layout" + suffix, 320, 800);

                // Return to portrait and confirm plan selection commits cleanly.
                view.LayoutForViewportAspect(320f / 800f);
                view.MinerShutdownButton.onClick.Invoke();
                Assert.That(confirmed, Is.EqualTo(M06RescuePlan.MinerShutdown));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels, Button[] exactTwoLineButtons = null)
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
            var probeObject = new GameObject("M06 reunion 320x800 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 800, 24);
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
                    800f / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 800f &&
                        high.y - low.y > 2f, Is.True, button.name + " must fit the evidence viewport.");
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
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * settings.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        fieldName + " rendered font size must reach portrait readability floor.");
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit
                        ? Mathf.RoundToInt(renderedFontPx / settings.scaleFactor)
                        : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var unclipped = new TextGenerator();
                    Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, fieldName);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0), fieldName);
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        fieldName + " must render unclipped at portrait size.");
                    if (exactTwoLineButtons != null &&
                        Array.Exists(exactTwoLineButtons, b => label.transform.IsChildOf(b.transform)))
                        Assert.That(actual.lineCount, Is.EqualTo(2),
                            fieldName + " keeps the decision on one line and its cost on the next.");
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

        [Test]
        public void ChoiceConsequencesToggleControlsFourRescuePlanLabelsInPortraitAndLandscape()
        {
            var root = new GameObject("M06 choice consequences toggle");
            string savedLanguage = RpgUiLocalization.Language;
            M06PumpRoomReunionView view = null;
            using (new ChoiceConsequencesSetting(false))
            {
                try
                {
                    var session = CreateSession();
                    view = new M06PumpRoomReunionView(root.transform, session, _ => { });
                    session.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
                    session.WitnessPumpRoomAndInspection();
                    session.HearOulinRetaliationTruth();
                    session.RespondToShen(M06ShenResponse.HelpRepairValve);
                    view.Refresh();
                    view.Pager.FinishAll();

                    var buttons = new[]
                    {
                        view.OfficialHandoverButton,
                        view.CargoCoverButton,
                        view.MinerShutdownButton,
                        view.ForceBreakoutButton
                    };
                    Text Label(int i) => buttons[i].GetComponentInChildren<Text>(true);

                    // Portrait, default off: clean single-line action labels without parentheses or newline split.
                    view.LayoutForViewportAspect(320f / 800f);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(Label(0).text, Is.EqualTo("凭伊蕾的副本走移交"));
                    Assert.That(Label(1).text, Is.EqualTo("人藏盐箱走货船"));
                    Assert.That(Label(2).text, Is.EqualTo("先撤五百人，停泵三小时"));
                    Assert.That(Label(3).text, Is.EqualTo("武装夺栈桥"));

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(Label(0).text, Is.EqualTo("Legal release via Yi Lei"));
                    Assert.That(Label(1).text, Is.EqualTo("Hide them in salt crates"));
                    Assert.That(Label(2).text, Is.EqualTo("Move 500 up; stop pump 3h"));
                    Assert.That(Label(3).text, Is.EqualTo("Seize the pier"));

                    // Toggle on in portrait: splits cleanly onto two lines at the consequence parenthetical.
                    RpgChoiceConsequences.Set(true);
                    Assert.That(Label(0).text, Is.EqualTo("Legal release via Yi Lei\n(slow, costly)"));
                    Assert.That(Label(1).text, Is.EqualTo("Hide them in salt crates\n(freight lost)"));
                    Assert.That(Label(2).text, Is.EqualTo("Move 500 up; stop pump 3h\n(repair costs)"));
                    Assert.That(Label(3).text, Is.EqualTo("Seize the pier\n(wreckage, wounded)"));

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(Label(0).text, Is.EqualTo("凭伊蕾的副本走移交\n（慢，补给账涨）"));
                    Assert.That(Label(1).text, Is.EqualTo("人藏盐箱走货船\n（让出运费）"));
                    Assert.That(Label(2).text, Is.EqualTo("先撤五百人，停泵三小时\n（检修费）"));
                    Assert.That(Label(3).text, Is.EqualTo("武装夺栈桥\n（码头毁，有人伤）"));

                    // Landscape keeps single-line parenthetical when on and hides it when toggled off.
                    view.LayoutForViewportAspect(16f / 9f);
                    Assert.That(Label(0).text, Is.EqualTo("凭伊蕾的副本走移交（慢，补给账涨）"));
                    Assert.That(Label(3).text, Is.EqualTo("武装夺栈桥（码头毁，有人伤）"));
                    RpgChoiceConsequences.Set(false);
                    Assert.That(Label(0).text, Is.EqualTo("凭伊蕾的副本走移交"));
                    Assert.That(Label(3).text, Is.EqualTo("武装夺栈桥"));
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(savedLanguage);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }
    }
}
