using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M01WestLaneViewLifecycleTests
    {
        private GameObject root;
        private M01WestLaneView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M01 West Lane lifecycle root");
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
            view = new M01WestLaneView(root.transform, M00RollCallOutcome.Silent, false, _ => { });
            Assert.That(view.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(view.IsDisposed, Is.True);

            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void DestroyedCanvasBlocksAdvanceAndChooseWithoutMutatingStageOrDecision()
        {
            int chosenCalls = 0;
            view = new M01WestLaneView(root.transform, M00RollCallOutcome.AnsweredSecond, true, _ => chosenCalls++);
            view.ProgressButton.onClick.Invoke();
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.GetChoiceButton(1).onClick.Invoke());
            Assert.DoesNotThrow(() => view.ProgressButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));
            Assert.That(view.Decision, Is.Null);
            Assert.That(chosenCalls, Is.Zero);
        }

        [Test]
        public void DestroyedCanvasBlocksConcludedHandoffWithoutFiringHostCallback()
        {
            int chosenCalls = 0;
            view = new M01WestLaneView(root.transform, M00RollCallOutcome.Silent, false, _ => chosenCalls++);
            view.ProgressButton.onClick.Invoke();
            view.ProgressButton.onClick.Invoke();
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.ProgressButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(chosenCalls, Is.Zero);
        }

        [Test]
        public void FailedHostCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            view = new M01WestLaneView(root.transform, M00RollCallOutcome.AnsweredFirst, false, _ =>
            {
                view.Dispose();
                throw new InvalidOperationException("Host tore down West Lane view and failed");
            });
            view.ProgressButton.onClick.Invoke();
            view.ProgressButton.onClick.Invoke();
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));

            Assert.Throws<InvalidOperationException>(() => view.ProgressButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonPositiveAndNonFiniteAspects()
        {
            view = new M01WestLaneView(root.transform, M00RollCallOutcome.Silent, false, _ => { });

            view.LayoutForViewportAspect(16f / 9f);
            Vector3 expectedScale = view.ProgressButton.transform.parent.localScale;

            view.LayoutForViewportAspect(0f);
            view.LayoutForViewportAspect(-1f);
            view.LayoutForViewportAspect(float.NaN);
            view.LayoutForViewportAspect(float.PositiveInfinity);
            view.LayoutForViewportAspect(float.NegativeInfinity);

            Assert.That(view.ProgressButton.transform.parent.localScale, Is.EqualTo(expectedScale));
            Assert.That(view.IsDisposed, Is.False);
        }

        [Test]
        public void PortraitCardLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutChinese()
        {
            AssertPortraitCardLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void PortraitCardLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutEnglish()
        {
            AssertPortraitCardLayout(RpgUiLocalization.English);
        }

        private void AssertPortraitCardLayout(string language)
        {
            RpgUiLocalization.SetLanguage(language);
            string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
            M01PensionChoice? deliveredChoice = null;
            int deliveredCount = 0;

            view = new M01WestLaneView(root.transform, M00RollCallOutcome.AnsweredSecond, true, choice =>
            {
                deliveredCount++;
                deliveredChoice = choice;
            });

            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            var progressLabel = view.ProgressButton.GetComponentInChildren<Text>();
            var choiceButtons = new[]
            {
                view.GetChoiceButton(0),
                view.GetChoiceButton(1),
                view.GetChoiceButton(2),
                view.GetChoiceButton(3)
            };
            var choiceLabels = new[]
            {
                choiceButtons[0].GetComponentInChildren<Text>(),
                choiceButtons[1].GetComponentInChildren<Text>(),
                choiceButtons[2].GetComponentInChildren<Text>(),
                choiceButtons[3].GetComponentInChildren<Text>()
            };

            // Stage 1: AtDoor portrait layout.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1800f)));
            Assert.That(view.HeadingText.fontSize, Is.EqualTo(32));
            Assert.That(view.DialogueText.fontSize, Is.EqualTo(26));
            var progressRect = (RectTransform)view.ProgressButton.transform;
            var bodyRect = view.DialogueText.rectTransform;
            Assert.That(progressRect.sizeDelta, Is.EqualTo(new Vector2(840f, 104f)));
            Assert.That(progressRect.anchoredPosition.y, Is.EqualTo(240f));
            Assert.That(bodyRect.anchoredPosition.y + bodyRect.rect.yMax, Is.EqualTo(690f));
            Assert.That(bodyRect.anchoredPosition.y + bodyRect.rect.yMin -
                (progressRect.anchoredPosition.y + progressRect.rect.yMax), Is.EqualTo(28f));
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-west-lane-portrait-door" + suffix, 320, 800);
            AssertNativeChoiceRender(canvas,
                new[] { view.ProgressButton },
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.DialogueText, 8, "Dialogue"),
                    (progressLabel, 8, "ProgressButton")
                }, click: view.ProgressButton);
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.AtIronBox));
            Assert.That(deliveredCount, Is.Zero, "Knocking does not record a pension decision.");
            Assert.That(progressRect.anchoredPosition.y, Is.EqualTo(118f));
            Assert.That(bodyRect.sizeDelta, Is.EqualTo(new Vector2(840f, 470f)));
            Assert.That(bodyRect.anchoredPosition.y + bodyRect.rect.yMax, Is.EqualTo(690f));
            Assert.That(bodyRect.anchoredPosition.y + bodyRect.rect.yMin -
                (progressRect.anchoredPosition.y + progressRect.rect.yMax), Is.EqualTo(50f));
            Assert.That(progressRect.anchoredPosition.y + progressRect.rect.yMax,
                Is.LessThan(240f + progressRect.rect.yMin), "A second tap at the old door action cannot open the box.");
            AssertNativeChoiceRender(canvas, new[] { view.ProgressButton }, new[]
            {
                (view.HeadingText, 8, "Heading"),
                (view.DialogueText, 8, "Dialogue"),
                (progressLabel, 8, "ProgressButton")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-west-lane-portrait-after-knock" + suffix, 320, 800);

            // Stage 3: ChoosingPension (longest dialogue + 4 choice buttons).
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));
            Assert.That(bodyRect.sizeDelta, Is.EqualTo(new Vector2(840f, 860f)));
            AssertNativeChoiceRender(canvas,
                choiceButtons,
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.DialogueText, 8, "Dialogue"),
                    (choiceLabels[0], 8, "Choice0"),
                    (choiceLabels[1], 8, "Choice1"),
                    (choiceLabels[2], 8, "Choice2"),
                    (choiceLabels[3], 8, "Choice3")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-west-lane-portrait-choices" + suffix, 320, 800);

            // Restore 16:9 and verify the wide panel, including its choice/border separation.
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(view.StageIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 69f)));
            Assert.That(view.StageIcon.rectTransform.sizeDelta, Is.EqualTo(new Vector2(112f, 112f)));
            Assert.That(view.HeadingText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 216f)));
            Assert.That(view.HeadingText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(845f, 43f)));
            Assert.That(view.HeadingText.fontSize, Is.EqualTo(24));
            Assert.That(view.HeadingText.resizeTextForBestFit, Is.True);
            Assert.That(view.DialogueText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 69f)));
            Assert.That(view.DialogueText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(688f, 232f)));
            Assert.That(view.DialogueText.alignment, Is.EqualTo(TextAnchor.MiddleLeft));
            Assert.That(view.DialogueText.fontSize, Is.EqualTo(19));
            Assert.That(((RectTransform)choiceButtons[0].transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -72f)));
            var paper = view.AuthoredPanel.Find("M01 West Lane canvas paper") as RectTransform;
            Assert.That(paper, Is.Not.Null);
            Assert.That(paper.sizeDelta, Is.EqualTo(new Vector2(920f, 515f)));
            float previousBottom = view.DialogueText.rectTransform.anchoredPosition.y -
                view.DialogueText.rectTransform.sizeDelta.y * 0.5f;
            for (int index = 0; index < choiceButtons.Length; index++)
            {
                var button = (RectTransform)choiceButtons[index].transform;
                float top = button.anchoredPosition.y + button.sizeDelta.y * 0.5f;
                float bottom = button.anchoredPosition.y - button.sizeDelta.y * 0.5f;
                Assert.That(button.sizeDelta, Is.EqualTo(new Vector2(830f, 44f)));
                Assert.That(previousBottom - top, Is.GreaterThanOrEqualTo(index == 0 ? 3f : 8f));
                Assert.That(bottom - (paper.anchoredPosition.y - paper.sizeDelta.y * 0.5f),
                    Is.GreaterThanOrEqualTo(7f), button.name + " must not cover the paper frame.");
                previousBottom = bottom;
            }
            Assert.That(choiceLabels[0].fontSize, Is.EqualTo(17));
            Assert.That(((RectTransform)view.ProgressButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -199f)));
            Assert.That(((RectTransform)view.ProgressButton.transform).sizeDelta, Is.EqualTo(new Vector2(360f, 50f)));
            Assert.That(progressLabel.fontSize, Is.EqualTo(17));
            AssertNativeChoiceRender(canvas, choiceButtons,
                new[]
                {
                    (choiceLabels[0], 14, "WideChoice0"),
                    (choiceLabels[1], 14, "WideChoice1"),
                    (choiceLabels[2], 14, "WideChoice2"),
                    (choiceLabels[3], 14, "WideChoice3")
                }, width: 960, height: 540, minControlHeight: 43f, inactivePaperEdge: paper);
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-west-lane-legacy-layout" + suffix, 960, 540);

            // Return to portrait, choose RequestMissingReturnReview (longest conclusion), and deliver.
            view.LayoutForViewportAspect(320f / 800f);
            choiceButtons[2].onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
            AssertNativeChoiceRender(canvas,
                new[] { view.ProgressButton },
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.DialogueText, 8, "Dialogue"),
                    (progressLabel, 8, "ProgressButton")
                });
            view.ProgressButton.onClick.Invoke();
            Assert.That(deliveredCount, Is.EqualTo(1));
            Assert.That(deliveredChoice, Is.EqualTo(M01PensionChoice.RequestMissingReturnReview));
        }

        private static void AssertNativeChoiceRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels, Button click = null,
            int width = 320, int height = 800, float minControlHeight = 23.5f,
            RectTransform inactivePaperEdge = null)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                if (click != null)
                    click.onClick.Invoke();
                return;
            }
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject($"M01 West Lane {width}x{height} canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(width, height, 24);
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
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                    height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                Vector2? clickPoint = null;
                foreach (var button in controls)
                {
                    if (inactivePaperEdge != null)
                        Assert.That(button.IsInteractable(), Is.True, button.name + " must accept wide input.");
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= width && low.y >= 0f && high.y <= height &&
                        high.y - low.y >= minControlHeight, Is.True, button.name + " must fit the evidence viewport.");
                    if (button == click)
                        clickPoint = new Vector2((low.x + high.x) * 0.5f, low.y + 1f);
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

                // A pointer one pixel inside the brass divider must not
                // select the last answer (or any other choice).
                if (inactivePaperEdge != null)
                {
                    inactivePaperEdge.GetWorldCorners(corners);
                    Vector2 left = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 right = RectTransformUtility.WorldToScreenPoint(camera, corners[3]);
                    data.position = new Vector2((left.x + right.x) * 0.5f, left.y + 1f);
                    Assert.That(data.position.x >= 0f && data.position.x < width &&
                        data.position.y >= 0f && data.position.y < height,
                        Is.True, "The divider probe must be inside the evidence viewport.");
                    hits.Clear();
                    raycaster.Raycast(data, hits);
                    foreach (RaycastResult result in hits)
                    {
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(result.gameObject);
                        foreach (var button in controls)
                            Assert.That(handler, Is.Not.SameAs(button.gameObject),
                                button.name + " must not respond to a pointer on the paper divider.");
                    }
                }

                foreach (var (label, minRenderedPx, fieldName) in labels)
                {
                    var actual = label.cachedTextGenerator;
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * canvas.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        fieldName + " rendered font size must reach the evidence viewport readability floor.");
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
                        fieldName + " must render unclipped at the evidence viewport size.");
                }

                if (click != null)
                {
                    Assert.That(clickPoint.HasValue, Is.True);
                    data.position = clickPoint.Value;
                    hits.Clear();
                    raycaster.Raycast(data, hits);
                    Assert.That(hits, Is.Not.Empty);
                    var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                    Assert.That(handler, Is.SameAs(click.gameObject));
                    Assert.That(ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerClickHandler), Is.True);
                    Canvas.ForceUpdateCanvases();
                    hits.Clear();
                    raycaster.Raycast(data, hits);
                    Assert.That(hits.Count == 0 ? null :
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),
                        Is.Not.SameAs(click.gameObject),
                        "Reusing the old knock point must not hit the iron-box action.");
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
