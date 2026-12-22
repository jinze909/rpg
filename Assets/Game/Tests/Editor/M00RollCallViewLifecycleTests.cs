using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M00RollCallViewLifecycleTests
    {
        private GameObject root;
        private M00RollCallView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M00 roll call lifecycle root");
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
            M00RollCallSequence sequence = Begun();
            view = new M00RollCallView(root.transform, sequence, _ => { });
            Assert.That(view.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(view.IsDisposed, Is.True);

            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void DestroyedCanvasBlocksChooseAndUnansweredAdvanceWithoutMutatingSequence()
        {
            M00RollCallSequence sequence = Begun();
            view = new M00RollCallView(root.transform, sequence, _ => { });
            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(view.IsWaitingForNextCall, Is.True);
            Assert.That(sequence.CallsMade, Is.EqualTo(1));

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.GetChoiceButton(0).onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(sequence.CallsMade, Is.EqualTo(1));
            Assert.That(sequence.Outcome, Is.EqualTo(M00RollCallOutcome.Pending));

            // Fresh view destroyed while waiting for next call: AdvanceAfterUnansweredCall must dispose safely.
            root = new GameObject("M00 roll call advance root");
            M00RollCallSequence second = Begun();
            view = new M00RollCallView(root.transform, second, _ => { });
            view.GetChoiceButton(1).onClick.Invoke();
            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.That(view.AdvanceAfterUnansweredCall(), Is.False);
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(second.CallsMade, Is.EqualTo(1));
        }

        [Test]
        public void DestroyedCanvasBlocksContinueWithoutFiringHostCallback()
        {
            M00RollCallSequence sequence = Begun();
            int continuedCalls = 0;
            view = new M00RollCallView(root.transform, sequence, _ => continuedCalls++);
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(sequence.IsComplete, Is.True);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.ContinueButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(continuedCalls, Is.Zero);
        }

        [Test]
        public void FailedHostCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            M00RollCallSequence sequence = Begun();
            view = new M00RollCallView(root.transform, sequence, _ =>
            {
                view.Dispose();
                throw new InvalidOperationException("Host tore down roll call view and failed");
            });
            view.GetChoiceButton(0).onClick.Invoke();

            Assert.Throws<InvalidOperationException>(() => view.ContinueButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonPositiveAndNonFiniteAspects()
        {
            M00RollCallSequence sequence = Begun();
            view = new M00RollCallView(root.transform, sequence, _ => { });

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
        public void ShortPortraitLayoutMeets44PxTouchTargetChinese()
        {
            AssertShortPortraitLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void ShortPortraitLayoutMeets44PxTouchTargetEnglish()
        {
            AssertShortPortraitLayout(RpgUiLocalization.English);
        }

        private void AssertPortraitLayout(string language)
        {
            RpgUiLocalization.SetLanguage(language);
            string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
            M00RollCallSequence sequence = Begun();
            M00RollCallOutcome? deliveredOutcome = null;
            int continuedCount = 0;
            view = new M00RollCallView(root.transform, sequence, outcome =>
            {
                continuedCount++;
                deliveredOutcome = outcome;
            });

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

            // Opening call with 3 response choices in portrait.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1500f)));
            Assert.That(view.TitleText.fontSize, Is.EqualTo(34));
            Assert.That(view.SpeakerText.fontSize, Is.EqualTo(32));
            Assert.That(view.GuidanceText.fontSize, Is.EqualTo(28));
            AssertNativePortraitRender(canvas,
                choiceButtons,
                new[]
                {
                    (view.TitleText, 8, "Title"),
                    (view.SpeakerText, 8, "Speaker"),
                    (view.GuidanceText, 8, "Guidance"),
                    (choiceLabels[0], 8, "Choice0"),
                    (choiceLabels[1], 8, "Choice1"),
                    (choiceLabels[2], 8, "Choice2")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m00-rollcall-portrait-choices" + suffix, 320, 800);

            // Answer first call -> finished beat with Continue button.
            choiceButtons[0].onClick.Invoke();
            Assert.That(view.IsComplete, Is.True);
            AssertNativePortraitRender(canvas,
                new[] { view.ContinueButton },
                new[]
                {
                    (view.TitleText, 8, "Title"),
                    (view.SpeakerText, 8, "Speaker"),
                    (view.GuidanceText, 8, "Guidance"),
                    (continueLabel, 8, "ContinueButton")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m00-rollcall-portrait-finished" + suffix, 320, 800);

            // Restore 16:9 legacy layout and verify exact legacy metrics.
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(view.StageIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 95f)));
            Assert.That(view.StageIcon.rectTransform.sizeDelta, Is.EqualTo(new Vector2(96f, 96f)));
            Assert.That(view.TitleText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 184f)));
            Assert.That(view.TitleText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(820f, 42f)));
            Assert.That(view.TitleText.fontSize, Is.EqualTo(25));
            Assert.That(view.TitleText.resizeTextForBestFit, Is.True);
            Assert.That(view.SpeakerText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 91f)));
            Assert.That(view.SpeakerText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(676f, 110f)));
            Assert.That(view.SpeakerText.fontSize, Is.EqualTo(23));
            Assert.That(view.GuidanceText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 14f)));
            Assert.That(view.GuidanceText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(820f, 54f)));
            Assert.That(view.GuidanceText.fontSize, Is.EqualTo(16));
            Assert.That(((RectTransform)choiceButtons[0].transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -66f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta, Is.EqualTo(new Vector2(720f, 46f)));
            Assert.That(choiceLabels[0].fontSize, Is.EqualTo(17));
            Assert.That(((RectTransform)view.ContinueButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -188f)));
            Assert.That(((RectTransform)view.ContinueButton.transform).sizeDelta, Is.EqualTo(new Vector2(340f, 48f)));
            Assert.That(continueLabel.fontSize, Is.EqualTo(17));
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m00-rollcall-legacy-layout" + suffix, 960, 540);

            // Return to portrait and deliver outcome.
            view.LayoutForViewportAspect(320f / 800f);
            view.ContinueButton.onClick.Invoke();
            Assert.That(continuedCount, Is.EqualTo(1));
            Assert.That(deliveredOutcome, Is.EqualTo(M00RollCallOutcome.AnsweredFirst));
        }

        private void AssertShortPortraitLayout(string language)
        {
            RpgUiLocalization.SetLanguage(language);
            string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
            M00RollCallSequence sequence = Begun();
            M00RollCallOutcome? deliveredOutcome = null;
            int continuedCount = 0;
            view = new M00RollCallView(root.transform, sequence, outcome =>
            {
                continuedCount++;
                deliveredOutcome = outcome;
            });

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

            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1580f)));
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                var rect = (RectTransform)choiceButtons[i].transform;
                Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(840f, 134f)));
                Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
            }
            AssertNativePortraitRender(canvas,
                choiceButtons,
                new[]
                {
                    (view.TitleText, 8, "Title"),
                    (view.SpeakerText, 8, "Speaker"),
                    (view.GuidanceText, 8, "Guidance"),
                    (choiceLabels[0], 8, "Choice0"),
                    (choiceLabels[1], 8, "Choice1"),
                    (choiceLabels[2], 8, "Choice2")
                },
                viewportWidth: 320,
                viewportHeight: 568,
                minButtonHeightPx: 44f);
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m00-rollcall-short-portrait-choices" + suffix, 320, 568);

            // Answer first call -> finished beat with 44px Continue button.
            choiceButtons[0].onClick.Invoke();
            Assert.That(view.IsComplete, Is.True);
            var continueRect = (RectTransform)view.ContinueButton.transform;
            Assert.That(continueRect.sizeDelta, Is.EqualTo(new Vector2(840f, 134f)));
            Assert.That(continueRect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
            AssertNativePortraitRender(canvas,
                new[] { view.ContinueButton },
                new[]
                {
                    (view.TitleText, 8, "Title"),
                    (view.SpeakerText, 8, "Speaker"),
                    (view.GuidanceText, 8, "Guidance"),
                    (continueLabel, 8, "ContinueButton")
                },
                viewportWidth: 320,
                viewportHeight: 568,
                minButtonHeightPx: 44f);
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m00-rollcall-short-portrait-finished" + suffix, 320, 568);

            // Switching between tall portrait and short portrait must keep each geometry distinct.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1500f)));
            Assert.That(continueRect.sizeDelta, Is.EqualTo(new Vector2(840f, 104f)));

            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1580f)));
            Assert.That(continueRect.sizeDelta, Is.EqualTo(new Vector2(840f, 134f)));

            view.ContinueButton.onClick.Invoke();
            Assert.That(continuedCount, Is.EqualTo(1));
            Assert.That(deliveredOutcome, Is.EqualTo(M00RollCallOutcome.AnsweredFirst));
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels,
            int viewportWidth = 320,
            int viewportHeight = 800,
            float minButtonHeightPx = 23.5f)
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
            var probeObject = new GameObject(
                $"M00 Roll Call {viewportWidth}x{viewportHeight} canvas raycast",
                typeof(Camera));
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
                canvas.scaleFactor = Mathf.Min(
                    (float)viewportWidth / scaler.referenceResolution.x,
                    (float)viewportHeight / scaler.referenceResolution.y);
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
                        high.y - low.y >= minButtonHeightPx, Is.True,
                        button.name + $" must fit the {viewportWidth}x{viewportHeight} viewport and meet the {minButtonHeightPx}px touch floor.");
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

        private static M00RollCallSequence Begun()
        {
            var sequence = new M00RollCallSequence();
            sequence.Begin();
            return sequence;
        }
    }
}
