using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ST05TwoDoorsViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static ST05TwoDoorsSession CreateSession(Dictionary<string, int> values)
        {
            Assert.That(ST05TwoDoorsSession.TryCreate(
                Reader(values), out ST05TwoDoorsSession session), Is.True);
            return session;
        }

        private static void AdvanceToAgreeHome(ST05TwoDoorsView view)
        {
            view.ConvertToBenchesButton.onClick.Invoke();
            view.TestMarketGiftsButton.onClick.Invoke();
            view.ResolveCourtyardButton.onClick.Invoke();
            view.HearBothPartnersButton.onClick.Invoke();
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("ST05 view partial teardown");
            var values = new Dictionary<string, int>();
            string previousLanguage = RpgUiLocalization.Language;
            ST05TwoDoorsView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                ST05TwoDoorsSession session = CreateSession(values);
                int homeCalls = 0;
                view = new ST05TwoDoorsView(
                    root.transform, session, () => true, () => true, () => true,
                    () => true, () => true, () => true, () => homeCalls++, () => { });

                var benchBtn = view.ConvertToBenchesButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => benchBtn.onClick.Invoke());
                Assert.That(homeCalls, Is.EqualTo(0));
                Assert.That(session.Phase, Is.EqualTo(ST05TwoDoorsPhase.UnblockStaircase));
                Assert.That(view.Panel == null, Is.True);

                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidViewportAspectsAreIgnoredWithoutDistortingPanelScale()
        {
            var root = new GameObject("ST05 view invalid aspects");
            var values = new Dictionary<string, int>();
            ST05TwoDoorsView view = null;
            try
            {
                ST05TwoDoorsSession session = CreateSession(values);
                view = new ST05TwoDoorsView(
                    root.transform, session, () => true, () => true, () => true,
                    () => true, () => true, () => true, () => { }, () => { });
                view.LayoutForViewportAspect(16f / 9f);
                Vector3 baselineScale = view.Panel.localScale;

                foreach (float invalidAspect in new[]
                    { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(invalidAspect));
                    Assert.That(view.Panel.localScale, Is.EqualTo(baselineScale));
                }
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertLockedChoiceDoesNotAdvance(
            ST05TwoDoorsView view, CanvasGroup group, UnityEngine.UI.Button button,
            Dictionary<string, int> values)
        {
            var phase = view.Session.Phase;
            var before = new Dictionary<string, int>(values);
            group.interactable = false;
            Assert.That(button.IsInteractable(), Is.False);
            button.onClick.Invoke();
            group.interactable = true;
            Assert.That(view.Session.Phase, Is.EqualTo(phase));
            CollectionAssert.AreEquivalent(before, values);

            view.Panel.gameObject.SetActive(false);
            Assert.That(button.IsActive(), Is.False);
            button.onClick.Invoke();
            view.Panel.gameObject.SetActive(true);
            Assert.That(view.Session.Phase, Is.EqualTo(phase));
            CollectionAssert.AreEquivalent(before, values);
        }

        [Test]
        public void EffectiveInputLockPreventsUnwitnessedHomeAndAssignmentDecisions()
        {
            var root = new GameObject("ST05 effective input lock");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ST05TwoDoorsView view = null;
            try
            {
                var session = CreateSession(values);
                int homeCalls = 0;
                int assignmentCalls = 0;
                view = new ST05TwoDoorsView(
                    root.transform, session, () => true, () => true, () => true,
                    () => true, () => true, () => true,
                    () =>
                    {
                        homeCalls++;
                        Assert.That(session.TryCommitLivingAgreement(read, write), Is.True);
                    },
                    () =>
                    {
                        assignmentCalls++;
                        Assert.That(session.TryCommitChengAssignment(read, write), Is.True);
                    });
                var group = root.AddComponent<CanvasGroup>();
                foreach (var button in new[] { view.RemoveDoorFrameButton,
                    view.ConvertToBenchesButton, view.ReturnBedButton })
                    AssertLockedChoiceDoesNotAdvance(view, group, button, values);
                view.ConvertToBenchesButton.onClick.Invoke();
                foreach (var button in new[] { view.TestMarketGiftsButton,
                    view.ResolveCourtyardButton, view.HearBothPartnersButton })
                {
                    AssertLockedChoiceDoesNotAdvance(view, group, button, values);
                    button.onClick.Invoke();
                }

                Assert.That(session.Phase, Is.EqualTo(ST05TwoDoorsPhase.AgreeHomeAndKeys));
                AssertLockedChoiceDoesNotAdvance(view, group, view.KeepTwoDoorsButton, values);
                AssertLockedChoiceDoesNotAdvance(view, group, view.TrialSharedHomeButton, values);
                Assert.That(homeCalls, Is.Zero);
                Assert.That(values, Is.Empty);
                view.KeepTwoDoorsButton.onClick.Invoke();
                Assert.That(homeCalls, Is.EqualTo(1));

                Assert.That(session.Phase, Is.EqualTo(ST05TwoDoorsPhase.AwaitChengOwnJobDecision));
                AssertLockedChoiceDoesNotAdvance(view, group, view.ChengStayLocalButton, values);
                AssertLockedChoiceDoesNotAdvance(view, group, view.ChengOutsideSurveyButton, values);
                Assert.That(assignmentCalls, Is.Zero);
                Assert.That(read(ST05TwoDoorsFacts.AssignmentConfirmedKey), Is.Zero);
                view.ChengOutsideSurveyButton.onClick.Invoke();

                Assert.That(assignmentCalls, Is.EqualTo(1));
                Assert.That(session.Phase, Is.EqualTo(ST05TwoDoorsPhase.Completed));
                Assert.That(ST05TwoDoorsFacts.TryRead(read, out ST05TwoDoorsOutcome? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Home.Arrangement,
                    Is.EqualTo(ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable));
                Assert.That(saved.Value.Assignment, Is.EqualTo(ST05ChengAssignment.AcceptOutsideSurvey));
                Assert.That(saved.Value.OutsideWorkStarted, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantHomeAndAssignmentSubmitsAreIgnoredDuringCallbacks()
        {
            var root = new GameObject("ST05 view reentrant submits");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ST05TwoDoorsView view = null;
            try
            {
                ST05TwoDoorsSession session = CreateSession(values);
                int homeCalls = 0;
                int jobCalls = 0;
                view = new ST05TwoDoorsView(
                    root.transform, session, () => true, () => true, () => true,
                    () => true, () => true, () => true,
                    () =>
                    {
                        homeCalls++;
                        Assert.That(view.KeepTwoDoorsButton.interactable, Is.False);
                        view.KeepTwoDoorsButton.onClick.Invoke();
                        Assert.That(session.TryCommitLivingAgreement(read, write), Is.True);
                    },
                    () =>
                    {
                        jobCalls++;
                        Assert.That(view.ChengStayLocalButton.interactable, Is.False);
                        view.ChengStayLocalButton.onClick.Invoke();
                        Assert.That(session.TryCommitChengAssignment(read, write), Is.True);
                    });

                AdvanceToAgreeHome(view);
                view.KeepTwoDoorsButton.onClick.Invoke();
                Assert.That(homeCalls, Is.EqualTo(1));
                Assert.That(session.Phase, Is.EqualTo(ST05TwoDoorsPhase.AwaitChengOwnJobDecision));

                view.ChengStayLocalButton.onClick.Invoke();
                Assert.That(jobCalls, Is.EqualTo(1));
                Assert.That(session.Phase, Is.EqualTo(ST05TwoDoorsPhase.Completed));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposingViewInsideThrowingCallbackDoesNotThrowOnFinallyRefresh()
        {
            var root = new GameObject("ST05 view dispose in callback");
            var values = new Dictionary<string, int>();
            ST05TwoDoorsView view = null;
            try
            {
                ST05TwoDoorsSession session = CreateSession(values);
                view = new ST05TwoDoorsView(
                    root.transform, session, () => true, () => true, () => true,
                    () => true, () => true, () => true,
                    () =>
                    {
                        view.Dispose();
                        throw new InvalidOperationException("Simulated ST05 teardown during submit");
                    },
                    () => { });

                AdvanceToAgreeHome(view);
                Assert.Throws<InvalidOperationException>(() => view.KeepTwoDoorsButton.onClick.Invoke());
                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitTwoDoorsScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitTwoDoorsLayout(chinese: false);
            AssertPortraitTwoDoorsLayout(chinese: false, viewportHeight: 568);
        }

        [Test]
        public void PortraitTwoDoorsScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitTwoDoorsLayout(chinese: true);
            AssertPortraitTwoDoorsLayout(chinese: true, viewportHeight: 568);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("ST05 missing border on resize");
            var values = new Dictionary<string, int>();
            ST05TwoDoorsView view = null;
            try
            {
                ST05TwoDoorsSession session = CreateSession(values);
                view = new ST05TwoDoorsView(
                    root.transform, session, () => true, () => true, () => true,
                    () => true, () => true, () => true, () => { }, () => { });
                Transform border = view.Panel.Find("ST05 two doors border");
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

        private static void AssertPortraitTwoDoorsLayout(bool chinese, int viewportHeight = 800)
        {
            var root = new GameObject("ST05 portrait regression");
            var values = new Dictionary<string, int>();
            string savedLanguage = RpgUiLocalization.Language;
            ST05TwoDoorsView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                ST05TwoDoorsSession session = CreateSession(values);
                view = new ST05TwoDoorsView(
                    root.transform, session, () => true, () => true, () => true,
                    () => true, () => true, () => true, () => { }, () => { });
                view.LayoutForViewportAspect(320f / viewportHeight);

                bool shortPortrait = viewportHeight == 568;
                float minHitHeight = shortPortrait ? 43.9f : 23.5f;
                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = (shortPortrait ? "-320x568" : "") + (chinese ? "-zh" : "-en");
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var choices = new[]
                {
                    view.RemoveDoorFrameButton,
                    view.ConvertToBenchesButton,
                    view.ReturnBedButton
                };
                var choiceLabels = new[]
                {
                    choices[0].GetComponentInChildren<Text>(true),
                    choices[1].GetComponentInChildren<Text>(true),
                    choices[2].GetComponentInChildren<Text>(true)
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, shortPortrait ? 980f : 780f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, shortPortrait ? 304f : 320f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, shortPortrait ? 132f : 72f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(view.Pager.PageIndex, Is.EqualTo(0));

                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (nextLabel, 9, "NextLabel")
                    }, viewportHeight, minHitHeight);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st05-two-doors-portrait-reading" + suffix, 320, viewportHeight);

                if (shortPortrait && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    AssertNativePortraitRender(canvas, new[] { view.Pager.NextButton },
                        Array.Empty<(Text, int, string)>(), viewportHeight, minHitHeight,
                        drive: click => click(view.Pager.NextButton));
                else
                    view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                view.Pager.FinishAll();
                Assert.That(view.Pager.IsReading, Is.False);

                float previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < choices.Length; i++)
                {
                    var rect = (RectTransform)choices[i].transform;
                    Assert.That(choices[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(shortPortrait ? 44f : 24f));
                    Assert.That(choiceLabels[i].fontSize, Is.EqualTo(28));
                    Assert.That(choiceLabels[i].resizeTextMaxSize, Is.EqualTo(28));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    choices,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (choiceLabels[0], 8, "RemoveDoorFrame"),
                        (choiceLabels[1], 8, "ConvertToBenches"),
                        (choiceLabels[2], 8, "ReturnBed")
                    }, viewportHeight, minHitHeight);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st05-two-doors-portrait-choices" + suffix, 320, viewportHeight);

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 88f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(15));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(15));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                for (int i = 0; i < choices.Length; i++)
                {
                    Assert.That(((RectTransform)choices[i].transform).sizeDelta,
                        Is.EqualTo(new Vector2(272f, 38f)));
                    Assert.That(choiceLabels[i].fontSize, Is.EqualTo(13));
                    Assert.That(choiceLabels[i].resizeTextMaxSize, Is.EqualTo(13));
                }
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st05-two-doors-legacy-layout" + suffix, 960, 540);

                // Return to portrait and verify staircase choice advances cleanly.
                view.LayoutForViewportAspect(320f / viewportHeight);
                view.Pager.FinishAll();
                view.ConvertToBenchesButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(ST05TwoDoorsPhase.TestMarketGifts));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ShortStaircaseRejectsUnpaidReturnInEnglish()
        {
            AssertShortStaircase(false);
        }

        [Test]
        public void ShortStaircaseRejectsUnpaidReturnInChinese()
        {
            AssertShortStaircase(true);
        }

        private static void AssertShortStaircase(bool chinese)
        {
            var root = new GameObject("ST05 short staircase choice");
            var values = new Dictionary<string, int>();
            string oldLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var s = CreateSession(values);
                using (var view = new ST05TwoDoorsView(root.transform, s, () => false, () => true,
                    () => true, () => true, () => true, () => true,
                    () => Assert.Fail("Choosing how to move the bed cannot settle the home."),
                    () => Assert.Fail("Choosing how to move the bed cannot settle Cheng's job.")))
                {
                    view.LayoutForViewportAspect(320f / 800f);
                    view.Pager.FinishAll();
                    view.LayoutForViewportAspect(320f / 568f);
                    Assert.That(view.Pager.IsReading, Is.False);
                    Assert.That(s.Phase, Is.EqualTo(ST05TwoDoorsPhase.UnblockStaircase));
                    var controls = new[] { view.RemoveDoorFrameButton, view.ConvertToBenchesButton,
                        view.ReturnBedButton };
                    Assert.That(controls[0].IsInteractable(), Is.True);
                    Assert.That(controls[1].IsInteractable(), Is.True);
                    Assert.That(controls[2].IsInteractable(), Is.True);
                    foreach (var button in controls)
                        Assert.That(((RectTransform)button.transform).rect.height, Is.EqualTo(132f));
                    Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st05-staircase-unpaid-320x568-" +
                        (chinese ? "zh" : "en"), 320, 568);
                    AssertNativePortraitRender(canvas, controls, new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (controls[0].GetComponentInChildren<Text>(), 8, "RemoveFrame"),
                        (controls[1].GetComponentInChildren<Text>(), 8, "MakeBenches"),
                        (controls[2].GetComponentInChildren<Text>(), 8, "ReturnUnpaid")
                    }, 568, 43.9f, hit =>
                    {
                        hit(controls[2]);
                        Assert.That(s.Phase, Is.EqualTo(ST05TwoDoorsPhase.UnblockStaircase));
                        hit(controls[1]);
                        Assert.That(s.Phase, Is.EqualTo(ST05TwoDoorsPhase.TestMarketGifts));
                    });
                    Assert.That(values, Is.Empty);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLocale);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels, int height = 800,
            float minHitHeight = 23.5f, Action<Action<Button>> drive = null)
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
            var probeObject = new GameObject("ST05 320x800 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, height, 24);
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
                    height / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= height &&
                        high.y - low.y >= minHitHeight, Is.True, button.name + " must fit the evidence viewport.");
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
                        fieldName + " rendered font size must reach portrait readability floor.");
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
                        fieldName + " must render unclipped at portrait size.");
                }
                drive?.Invoke(button =>
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    data.position = new Vector2((low.x + high.x) * 0.5f, low.y + 1f);
                    hits.Clear();
                    raycaster.Raycast(data, hits);
                    Assert.That(hits, Is.Not.Empty);
                    Assert.That(ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data,
                        ExecuteEvents.pointerClickHandler), Is.SameAs(button.gameObject));
                });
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
