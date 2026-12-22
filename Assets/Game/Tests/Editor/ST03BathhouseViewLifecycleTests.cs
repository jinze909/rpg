using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ST03BathhouseViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static ST03BathhouseSession CreateSession(Dictionary<string, int> values)
        {
            Assert.That(ST03BathhouseSession.TryCreate(
                Reader(values), out ST03BathhouseSession session), Is.True);
            return session;
        }

        private static void AdvanceToComparePlans(ST03BathhouseView view)
        {
            view.BoilerClueButton.onClick.Invoke();
            view.LockersClueButton.onClick.Invoke();
            view.LettersClueButton.onClick.Invoke();
            view.InterviewWuSuButton.onClick.Invoke();
            view.MakeSafeRouteButton.onClick.Invoke();
            view.CompleteTrialNightButton.onClick.Invoke();
            view.ReconcileBudgetButton.onClick.Invoke();
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("ST03 view partial teardown");
            var values = new Dictionary<string, int>();
            string previousLanguage = RpgUiLocalization.Language;
            ST03BathhouseView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                ST03BathhouseSession session = CreateSession(values);
                int calls = 0;
                view = new ST03BathhouseView(
                    root.transform, session, () => true, () => true, () => true, () => true, () => calls++);

                var boilerBtn = view.BoilerClueButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => boilerBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
                Assert.That(session.InspectedClueCount, Is.EqualTo(0));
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
            var root = new GameObject("ST03 view invalid aspects");
            var values = new Dictionary<string, int>();
            ST03BathhouseView view = null;
            try
            {
                ST03BathhouseSession session = CreateSession(values);
                view = new ST03BathhouseView(
                    root.transform, session, () => true, () => true, () => true, () => true, () => { });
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
            ST03BathhouseView view, CanvasGroup group, UnityEngine.UI.Button button,
            Dictionary<string, int> values)
        {
            ST03BathhouseSession session = view.Session;
            ST03BathhousePhase phase = session.Phase;
            int clues = session.InspectedClueCount;
            bool trial = session.TrialCompleted;
            group.interactable = false;
            Assert.That(button.IsInteractable(), Is.False);
            button.onClick.Invoke();
            group.interactable = true;

            view.Panel.gameObject.SetActive(false);
            button.onClick.Invoke();
            view.Panel.gameObject.SetActive(true);
            Assert.That(session.Phase, Is.EqualTo(phase));
            Assert.That(session.InspectedClueCount, Is.EqualTo(clues));
            Assert.That(session.TrialCompleted, Is.EqualTo(trial));
            Assert.That(values, Is.Empty);
        }

        [Test]
        public void EffectiveInputLockPreservesBathhouseEvidenceAndRelocationOutcome()
        {
            var root = new GameObject("ST03 effective input lock");
            var values = new Dictionary<string, int>();
            ST03BathhouseView view = null;
            try
            {
                ST03BathhouseSession session = CreateSession(values);
                int commits = 0;
                view = new ST03BathhouseView(root.transform, session,
                    () => true, () => true, () => true, () => true, () =>
                    {
                        commits++;
                        Assert.That(session.TryCommit(Reader(values), (k, v) => values[k] = v), Is.True);
                    });
                var group = root.AddComponent<CanvasGroup>();
                foreach (var button in new[]
                {
                    view.BoilerClueButton, view.LockersClueButton, view.LettersClueButton
                })
                {
                    AssertLockedChoiceDoesNotAdvance(view, group, button, values);
                    button.onClick.Invoke();
                }

                Assert.That(session.Phase, Is.EqualTo(ST03BathhousePhase.MeetResidentsAtCareHome));
                AssertLockedChoiceDoesNotAdvance(view, group, view.InterviewWuSuButton, values);
                view.InterviewWuSuButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(ST03BathhousePhase.RepairRouteAndTransport));
                AssertLockedChoiceDoesNotAdvance(view, group, view.MakeSafeRouteButton, values);
                view.MakeSafeRouteButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(ST03BathhousePhase.TrialReopening));
                AssertLockedChoiceDoesNotAdvance(view, group, view.CompleteTrialNightButton, values);
                view.CompleteTrialNightButton.onClick.Invoke();
                Assert.That(session.TrialCompleted, Is.True);
                AssertLockedChoiceDoesNotAdvance(view, group, view.ReconcileBudgetButton, values);
                view.ReconcileBudgetButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(ST03BathhousePhase.CompareOperatingPlans));

                AssertLockedChoiceDoesNotAdvance(view, group, view.ReopenSubsidizedButton, values);
                AssertLockedChoiceDoesNotAdvance(view, group, view.ElderBackroomButton, values);
                AssertLockedChoiceDoesNotAdvance(view, group, view.SellAndRelocateButton, values);
                Assert.That(commits, Is.Zero);

                view.SellAndRelocateButton.onClick.Invoke();
                Assert.That(commits, Is.EqualTo(1));
                Assert.That(ST03BathhouseFacts.TryRead(Reader(values), out ST03BathhouseRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.M15Sign, Is.EqualTo(ST03M15BathhouseSign.NoNewSignAtOldSite));
                Assert.That(saved.Value.WusuWorkplace, Is.EqualTo(ST03WusuWorkplace.CareHome));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantPlanSubmitClickIsIgnoredDuringSubmissionCallback()
        {
            var root = new GameObject("ST03 view reentrant submit");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ST03BathhouseView view = null;
            try
            {
                ST03BathhouseSession session = CreateSession(values);
                int invocations = 0;
                view = new ST03BathhouseView(
                    root.transform, session, () => true, () => true, () => true, () => true, () =>
                    {
                        invocations++;
                        Assert.That(view.ReopenSubsidizedButton.interactable, Is.False);
                        view.ReopenSubsidizedButton.onClick.Invoke();
                        Assert.That(session.TryCommit(read, write), Is.True);
                    });

                AdvanceToComparePlans(view);
                view.ReopenSubsidizedButton.onClick.Invoke();

                Assert.That(invocations, Is.EqualTo(1));
                Assert.That(session.Phase, Is.EqualTo(ST03BathhousePhase.Completed));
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
            var root = new GameObject("ST03 view dispose in callback");
            var values = new Dictionary<string, int>();
            ST03BathhouseView view = null;
            try
            {
                ST03BathhouseSession session = CreateSession(values);
                view = new ST03BathhouseView(
                    root.transform, session, () => true, () => true, () => true, () => true, () =>
                    {
                        view.Dispose();
                        throw new InvalidOperationException("Simulated ST03 teardown during submit");
                    });

                AdvanceToComparePlans(view);
                Assert.Throws<InvalidOperationException>(() => view.ElderBackroomButton.onClick.Invoke());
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
        public void PortraitBathhouseScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitBathhouseLayout(chinese: false);
        }

        [Test]
        public void PortraitBathhouseScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitBathhouseLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("ST03 missing border on resize");
            var values = new Dictionary<string, int>();
            ST03BathhouseView view = null;
            try
            {
                ST03BathhouseSession session = CreateSession(values);
                view = new ST03BathhouseView(
                    root.transform, session, () => true, () => true, () => true, () => true, () => { });
                Transform border = view.Panel.Find("ST03 bathhouse border");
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

        private static void AssertPortraitBathhouseLayout(bool chinese)
        {
            var root = new GameObject("ST03 portrait regression");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string savedLanguage = RpgUiLocalization.Language;
            ST03BathhouseView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                ST03BathhouseSession session = CreateSession(values);
                view = new ST03BathhouseView(
                    root.transform, session, () => true, () => true, () => true, () => true,
                    () => Assert.That(session.TryCommit(read, write), Is.True));
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var buttons = new[]
                {
                    view.ReopenSubsidizedButton,
                    view.ElderBackroomButton,
                    view.SellAndRelocateButton
                };
                var buttonLabels = new[]
                {
                    buttons[0].GetComponentInChildren<Text>(true),
                    buttons[1].GetComponentInChildren<Text>(true),
                    buttons[2].GetComponentInChildren<Text>(true)
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 780f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 320f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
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
                        (view.Pager.PageText, 8, "PageText"),
                        (nextLabel, 9, "NextLabel")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st03-bathhouse-portrait-reading" + suffix, 320, 800);

                view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                view.Pager.FinishAll();
                view.BoilerClueButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.LockersClueButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.LettersClueButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.InterviewWuSuButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.MakeSafeRouteButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.CompleteTrialNightButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.ReconcileBudgetButton.onClick.Invoke();
                view.Pager.FinishAll();
                Assert.That(session.Phase, Is.EqualTo(ST03BathhousePhase.CompareOperatingPlans));
                Assert.That(view.Pager.IsReading, Is.False);

                float previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < buttons.Length; i++)
                {
                    var rect = (RectTransform)buttons[i].transform;
                    Assert.That(buttons[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                    Assert.That(buttonLabels[i].fontSize, Is.EqualTo(28));
                    Assert.That(buttonLabels[i].resizeTextMaxSize, Is.EqualTo(28));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    buttons,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.PageText, 8, "PageText"),
                        (buttonLabels[0], 8, "ReopenSubsidized"),
                        (buttonLabels[1], 8, "ElderBackroom"),
                        (buttonLabels[2], 8, "SellAndRelocate")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st03-bathhouse-portrait-choices" + suffix, 320, 800);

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
                for (int i = 0; i < buttons.Length; i++)
                {
                    Assert.That(((RectTransform)buttons[i].transform).sizeDelta,
                        Is.EqualTo(new Vector2(272f, 38f)));
                    Assert.That(buttonLabels[i].fontSize, Is.EqualTo(13));
                    Assert.That(buttonLabels[i].resizeTextMaxSize, Is.EqualTo(13));
                }
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st03-bathhouse-legacy-layout" + suffix, 960, 540);

                // Return to portrait and verify plan choice commits cleanly.
                view.LayoutForViewportAspect(320f / 800f);
                view.Pager.FinishAll();
                view.ReopenSubsidizedButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(ST03BathhousePhase.Completed));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ShortBathhousePlansHaveFullTouchTargetsInEnglish()
        {
            AssertShortPortraitPlans(false);
        }

        [Test]
        public void ShortBathhousePlansHaveFullTouchTargetsInChinese()
        {
            AssertShortPortraitPlans(true);
        }

        private static void AssertShortPortraitPlans(bool chinese)
        {
            var root = new GameObject("ST03 short portrait plans");
            var values = new Dictionary<string, int>();
            string previousLanguage = RpgUiLocalization.Language;
            int submissions = 0;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = CreateSession(values);
                Func<string, int> read = Reader(values);
                using (var view = new ST03BathhouseView(root.transform, session, () => true,
                    () => true, () => true, () => true, () =>
                    {
                        submissions++;
                        Assert.That(session.TryCommit(read, (k, v) => values[k] = v), Is.True);
                    }))
                {
                    Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                    string language = chinese ? "zh" : "en";
                    view.LayoutForViewportAspect(320f / 568f);
                    Assert.That(view.Pager.IsReading, Is.True);
                    Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                        Is.EqualTo(new Vector2(180f, 132f)));
                    view.Pager.RevealPage();
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "st03-bathhouse-reading-" + language + "-320x568", 320, 568);
                    AssertNativePortraitRender(canvas, new[] { view.Pager.NextButton }, new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.PageText, 8, "Body"),
                        (view.Pager.NextButton.GetComponentInChildren<Text>(true), 8, "NextLabel")
                    }, 568, 43.9f, false);
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                        Is.EqualTo(new Vector2(180f, 72f)));
                    foreach (Button step in new[] { view.BoilerClueButton, view.LockersClueButton,
                        view.LettersClueButton, view.InterviewWuSuButton, view.MakeSafeRouteButton,
                        view.CompleteTrialNightButton, view.ReconcileBudgetButton })
                    {
                        view.Pager.FinishAll();
                        Assert.That(step.IsInteractable(), Is.True);
                        step.onClick.Invoke();
                    }
                    view.Pager.FinishAll();
                    Assert.That(session.Phase, Is.EqualTo(ST03BathhousePhase.CompareOperatingPlans));
                    view.LayoutForViewportAspect(320f / 568f);
                    Assert.That(view.Pager.IsReading, Is.False);
                    Assert.That(submissions, Is.Zero);
                    var buttons = new[] { view.ReopenSubsidizedButton, view.ElderBackroomButton,
                        view.SellAndRelocateButton };
                    foreach (var button in buttons)
                    {
                        Assert.That(button.IsInteractable(), Is.True);
                        Assert.That(((RectTransform)button.transform).rect.height, Is.EqualTo(132f));
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "st03-bathhouse-plans-" + language + "-320x568", 320, 568);
                    AssertNativePortraitRender(canvas, buttons, new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (buttons[0].GetComponentInChildren<Text>(), 8, "Reopen"),
                        (buttons[1].GetComponentInChildren<Text>(), 8, "ElderBackroom"),
                        (buttons[2].GetComponentInChildren<Text>(), 8, "SellAndRelocate")
                    }, 568, 43.9f, true);
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        Assert.That(submissions, Is.EqualTo(1));
                        Assert.That(session.Phase, Is.EqualTo(ST03BathhousePhase.Completed));
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels, int height = 800,
            float minHitHeight = 23.5f, bool clickLastLowerEdge = false)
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
            var probeObject = new GameObject("ST03 320x800 canvas raycast", typeof(Camera));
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
                if (clickLastLowerEdge)
                {
                    var button = controls[controls.Length - 1];
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    data.position = new Vector2((low.x + high.x) * 0.5f, low.y + 1f);
                    hits.Clear();
                    raycaster.Raycast(data, hits);
                    Assert.That(hits, Is.Not.Empty);
                    Assert.That(ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data,
                        ExecuteEvents.pointerClickHandler), Is.SameAs(button.gameObject));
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
