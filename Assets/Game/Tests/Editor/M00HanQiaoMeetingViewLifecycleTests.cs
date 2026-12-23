using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M00HanQiaoMeetingViewLifecycleTests
    {
        private GameObject root;
        private M00HanQiaoMeetingView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M00 Han Qiao meeting lifecycle root");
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
        public void IsDisposedTracksExplicitDisposeAndExternalCanvasDestruction()
        {
            M00HanQiaoMeetingSequence sequence = Begun();
            view = new M00HanQiaoMeetingView(root.transform, sequence, _ => { });
            Assert.That(view.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(view.IsDisposed, Is.True);

            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void DestroyedCanvasBlocksChooseWithoutMutatingSequenceOrFiringRansomCallback()
        {
            M00HanQiaoMeetingSequence sequence = Begun();
            int ransomCalls = 0;
            view = new M00HanQiaoMeetingView(root.transform, sequence, _ => { }, () => ransomCalls++);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.GetChoiceButton(0).onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.AwaitingOpeningChoice));
            Assert.That(sequence.OpeningChoice, Is.Null);
            Assert.That(ransomCalls, Is.Zero);
        }

        [Test]
        public void DestroyedCanvasBlocksClosingContinueWithoutCompletingOrFiringHostCallback()
        {
            M00HanQiaoMeetingSequence sequence = Begun();
            int finishedCalls = 0;
            view = new M00HanQiaoMeetingView(root.transform, sequence, _ => finishedCalls++);
            view.GetChoiceButton(2).onClick.Invoke();
            view.ContinueButton.onClick.Invoke();
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.Closing));

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.ContinueButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.Closing));
            Assert.That(sequence.IsComplete, Is.False);
            Assert.That(finishedCalls, Is.Zero);
        }

        [Test]
        public void FailedHostCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            M00HanQiaoMeetingSequence sequence = Begun();
            view = new M00HanQiaoMeetingView(root.transform, sequence, _ =>
            {
                view.Dispose();
                throw new InvalidOperationException("Host tore down meeting view and failed");
            });
            view.GetChoiceButton(2).onClick.Invoke();
            view.ContinueButton.onClick.Invoke();
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.Closing));

            Assert.Throws<InvalidOperationException>(() => view.ContinueButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.Closing));
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonPositiveAndNonFiniteAspects()
        {
            M00HanQiaoMeetingSequence sequence = Begun();
            view = new M00HanQiaoMeetingView(root.transform, sequence, _ => { });

            view.LayoutForViewportAspect(16f / 9f);
            Vector3 expectedScale = view.ContinueButton.transform.parent.localScale;

            view.LayoutForViewportAspect(0f);
            view.LayoutForViewportAspect(-1f);
            view.LayoutForViewportAspect(float.NaN);
            view.LayoutForViewportAspect(float.PositiveInfinity);
            view.LayoutForViewportAspect(float.NegativeInfinity);

            Assert.That(view.ContinueButton.transform.parent.localScale, Is.EqualTo(expectedScale));
            Assert.That(view.IsDisposed, Is.False);
        }

        [Test]
        public void PortraitLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutChinese()
        {
            AssertPortraitLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void PortraitLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutEnglish()
        {
            AssertPortraitLayout(RpgUiLocalization.English);
        }

        [Test]
        public void ShortPortraitLayoutReaches44PxTouchFloorAndPreservesPagerStateChinese()
        {
            AssertShortPortraitTouchTargets(RpgUiLocalization.Chinese);
        }

        [Test]
        public void ShortPortraitLayoutReaches44PxTouchFloorAndPreservesPagerStateEnglish()
        {
            AssertShortPortraitTouchTargets(RpgUiLocalization.English);
        }

        private void AssertPortraitLayout(string language)
        {
            RpgUiLocalization.SetLanguage(language);
            string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
            M00HanQiaoMeetingSequence sequence = Begun();
            int finishedCount = 0;
            view = new M00HanQiaoMeetingView(root.transform, sequence, _ => finishedCount++);

            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            var choiceButtons = new[]
            {
                view.GetChoiceButton(0),
                view.GetChoiceButton(1),
                view.GetChoiceButton(2)
            };
            var choiceLabels = new[]
            {
                choiceButtons[0].GetComponentInChildren<Text>(),
                choiceButtons[1].GetComponentInChildren<Text>(),
                choiceButtons[2].GetComponentInChildren<Text>()
            };
            var continueLabel = view.ContinueButton.GetComponentInChildren<Text>();
            var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>();

            // Opening beat in portrait (may be reading via pager).
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1600f)));
            Assert.That(view.HeadingText.fontSize, Is.EqualTo(34));
            Assert.That(view.DialogueText.fontSize, Is.EqualTo(30));
            if (view.Pager.IsReading)
            {
                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.HeadingText, 8, "Heading"),
                        (view.Pager.PageText, 8, "PageText"),
                        (nextLabel, 8, "NextButton")
                    });
            }
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m00-hanqiao-portrait-reading" + suffix, 320, 800);

            while (view.Pager.IsReading)
                view.Pager.NextButton.onClick.Invoke();

            AssertNativePortraitRender(canvas,
                choiceButtons,
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.Pager.PageText, 8, "PageText"),
                    (choiceLabels[0], 11, "Choice0"),
                    (choiceLabels[1], 11, "Choice1"),
                    (choiceLabels[2], 11, "Choice2")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m00-hanqiao-portrait-choices" + suffix, 320, 800);

            // Restore 16:9 legacy layout and verify exact legacy metrics.
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(view.StageIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 65f)));
            Assert.That(view.StageIcon.rectTransform.sizeDelta, Is.EqualTo(new Vector2(112f, 112f)));
            Assert.That(view.HeadingText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 225f)));
            Assert.That(view.HeadingText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(840f, 46f)));
            Assert.That(view.HeadingText.fontSize, Is.EqualTo(25));
            Assert.That(view.HeadingText.resizeTextForBestFit, Is.True);
            Assert.That(view.DialogueText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 65f)));
            Assert.That(view.DialogueText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(688f, 275f)));
            Assert.That(view.DialogueText.alignment, Is.EqualTo(TextAnchor.MiddleLeft));
            Assert.That(view.DialogueText.fontSize, Is.EqualTo(19));
            view.Pager.FinishAll();
            var paper = (RectTransform)view.AuthoredPanel.Find("M00 Han Qiao meeting canvas paper");
            float upperEdge = view.DialogueText.rectTransform.anchoredPosition.y + view.DialogueText.rectTransform.rect.yMin;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                var button = (RectTransform)choiceButtons[i].transform;
                Assert.That(button.gameObject.activeInHierarchy, Is.True);
                Assert.That(button.anchoredPosition, Is.EqualTo(new Vector2(0f, -112f - 53f * i)));
                Assert.That(button.sizeDelta, Is.EqualTo(new Vector2(830f, 46f)));
                Assert.That(choiceLabels[i].fontSize, Is.EqualTo(17));
                Assert.That(button.anchoredPosition.y + button.rect.yMax, Is.LessThan(upperEdge));
                upperEdge = button.anchoredPosition.y + button.rect.yMin;
                Assert.That(upperEdge, Is.GreaterThanOrEqualTo(paper.anchoredPosition.y + paper.rect.yMin + 16f),
                    "Keep the whole hit target inside the gold border, including the last answer.");
            }
            Assert.That(((RectTransform)view.ContinueButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -213f)));
            Assert.That(((RectTransform)view.ContinueButton.transform).sizeDelta, Is.EqualTo(new Vector2(300f, 46f)));
            Assert.That(continueLabel.fontSize, Is.EqualTo(17));
            Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m00-hanqiao-legacy-layout" + suffix, 960, 540);

            // Return to portrait and complete the full meeting through Continue.
            view.LayoutForViewportAspect(320f / 800f);
            while (view.Pager.IsReading)
                view.Pager.NextButton.onClick.Invoke();
            choiceButtons[2].onClick.Invoke();
            while (view.Pager.IsReading)
                view.Pager.NextButton.onClick.Invoke();
            AssertNativePortraitRender(canvas,
                new[] { view.ContinueButton },
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.Pager.PageText, 8, "PageText"),
                    (continueLabel, 8, "ContinueButton")
                });
            view.ContinueButton.onClick.Invoke();
            while (view.Pager.IsReading)
                view.Pager.NextButton.onClick.Invoke();

            // The bridge follow-up has the longest localized choice labels.
            // Check actual glyph fit and targets before activating either answer.
            Assert.That(choiceButtons[0].gameObject.activeInHierarchy, Is.True);
            Assert.That(choiceButtons[1].gameObject.activeInHierarchy, Is.True);
            Assert.That(choiceButtons[2].gameObject.activeInHierarchy, Is.False);
            AssertNativePortraitRender(canvas,
                new[] { choiceButtons[0], choiceButtons[1] },
                new[]
                {
                    (view.HeadingText, 8, "FollowupHeading"),
                    (view.Pager.PageText, 8, "FollowupText"),
                    (choiceLabels[0], 11, "FollowupChoice0"),
                    (choiceLabels[1], 11, "FollowupChoice1")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m00-hanqiao-portrait-followup-choices" + suffix, 320, 800);

            choiceButtons[0].onClick.Invoke();
            while (view.Pager.IsReading)
                view.Pager.NextButton.onClick.Invoke();
            view.ContinueButton.onClick.Invoke();
            Assert.That(finishedCount, Is.EqualTo(1));
        }

        private void AssertShortPortraitTouchTargets(string language)
        {
            RpgUiLocalization.SetLanguage(language);
            M00HanQiaoMeetingSequence sequence = Begun();
            int finishedCount = 0;
            view = new M00HanQiaoMeetingView(root.transform, sequence, _ => finishedCount++);

            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
            void CaptureShort(string stage) => RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                "m00-hanqiao-short-" + stage + "-320x568-" + suffix, 320, 568);
            var choiceButtons = new[]
            {
                view.GetChoiceButton(0),
                view.GetChoiceButton(1),
                view.GetChoiceButton(2)
            };
            var choiceLabels = new[]
            {
                choiceButtons[0].GetComponentInChildren<Text>(),
                choiceButtons[1].GetComponentInChildren<Text>(),
                choiceButtons[2].GetComponentInChildren<Text>()
            };
            var continueLabel = view.ContinueButton.GetComponentInChildren<Text>();
            var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>();

            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1600f)));
            foreach (var button in choiceButtons)
                Assert.That(((RectTransform)button.transform).sizeDelta, Is.EqualTo(new Vector2(840f, 136f)));
            Assert.That(((RectTransform)view.ContinueButton.transform).sizeDelta, Is.EqualTo(new Vector2(840f, 136f)));

            if (view.Pager.IsReading)
            {
                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.HeadingText, 8, "Heading"),
                        (view.Pager.PageText, 8, "PageText"),
                        (nextLabel, 8, "NextButton")
                    },
                    320, 568, 44f);
                CaptureShort("reading");
            }

            while (view.Pager.IsReading)
                view.Pager.NextButton.onClick.Invoke();

            AssertNativePortraitRender(canvas,
                choiceButtons,
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.Pager.PageText, 8, "PageText"),
                    (choiceLabels[0], 11, "Choice0"),
                    (choiceLabels[1], 11, "Choice1"),
                    (choiceLabels[2], 11, "Choice2")
                },
                320, 568, 44f);
            CaptureShort("choices");

            // Switching between short (320x568) and tall (320x800) portrait must keep the >= 44 px
            // touch floor without rewinding a finished pager back to reading mode.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1600f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta, Is.EqualTo(new Vector2(840f, 136f)));
            Assert.That(view.Pager.IsReading, Is.False);

            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1600f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta, Is.EqualTo(new Vector2(840f, 136f)));
            Assert.That(view.Pager.IsReading, Is.False);

            choiceButtons[2].onClick.Invoke();
            while (view.Pager.IsReading)
                view.Pager.NextButton.onClick.Invoke();
            AssertNativePortraitRender(canvas,
                new[] { view.ContinueButton },
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.Pager.PageText, 8, "PageText"),
                    (continueLabel, 8, "ContinueButton")
                },
                320, 568, 44f);
            CaptureShort("continue");

            view.ContinueButton.onClick.Invoke();
            while (view.Pager.IsReading)
                view.Pager.NextButton.onClick.Invoke();
            AssertNativePortraitRender(canvas,
                new[] { choiceButtons[0], choiceButtons[1] },
                new[]
                {
                    (view.HeadingText, 8, "FollowupHeading"),
                    (view.Pager.PageText, 8, "FollowupText"),
                    (choiceLabels[0], 11, "FollowupChoice0"),
                    (choiceLabels[1], 11, "FollowupChoice1")
                },
                320, 568, 44f);
            CaptureShort("followup-choices");

            choiceButtons[0].onClick.Invoke();
            while (view.Pager.IsReading)
                view.Pager.NextButton.onClick.Invoke();
            view.ContinueButton.onClick.Invoke();
            Assert.That(finishedCount, Is.EqualTo(1));
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels,
            int viewportWidth = 320,
            int viewportHeight = 800,
            float minControlHeightPx = 44f)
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
            var probeObject = new GameObject($"M00 Han Qiao {viewportWidth}x{viewportHeight} canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(viewportWidth, viewportHeight, 24);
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
                canvas.scaleFactor = Mathf.Min(viewportWidth / scaler.referenceResolution.x,
                    viewportHeight / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= viewportWidth && low.y >= 0f && high.y <= viewportHeight &&
                        high.y - low.y >= minControlHeightPx, Is.True, button.name + " must fit the evidence viewport.");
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

        private static M00HanQiaoMeetingSequence Begun()
        {
            var sequence = new M00HanQiaoMeetingSequence();
            sequence.Begin();
            return sequence;
        }
    }
}
