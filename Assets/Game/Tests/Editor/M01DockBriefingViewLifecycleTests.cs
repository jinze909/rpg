using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M01DockBriefingViewLifecycleTests
    {
        private GameObject root;
        private M01DockBriefingView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M01 dock briefing lifecycle root");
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
            view = new M01DockBriefingView(root.transform, () => { });
            Assert.That(view.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.PreferredFocusTarget, Is.Null);

            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void DestroyedCanvasBlocksChooseAndAdvanceWithoutMutatingBriefingOrThrowing()
        {
            int finishedCalls = 0;
            view = new M01DockBriefingView(root.transform, () => finishedCalls++);
            view.GetChoiceButton(1).onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
            Assert.That(view.InspectedLead, Is.Null);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.GetChoiceButton(0).onClick.Invoke());
            Assert.DoesNotThrow(() => view.AdvanceButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
            Assert.That(view.InspectedLead, Is.Null);
            Assert.That(finishedCalls, Is.Zero);
        }

        [Test]
        public void FailedHostCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            view = new M01DockBriefingView(root.transform, () =>
            {
                view.Dispose();
                throw new InvalidOperationException("Host tore down dock briefing view and failed");
            });
            view.GetChoiceButton(0).onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));

            Assert.Throws<InvalidOperationException>(() => view.AdvanceButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonPositiveAndNonFiniteAspects()
        {
            view = new M01DockBriefingView(root.transform, () => { });

            view.LayoutForViewportAspect(16f / 9f);
            Vector3 expectedScale = view.AdvanceButton.transform.parent.localScale;

            view.LayoutForViewportAspect(0f);
            view.LayoutForViewportAspect(-1f);
            view.LayoutForViewportAspect(float.NaN);
            view.LayoutForViewportAspect(float.PositiveInfinity);
            view.LayoutForViewportAspect(float.NegativeInfinity);

            Assert.That(view.AdvanceButton.transform.parent.localScale, Is.EqualTo(expectedScale));
            Assert.That(view.IsDisposed, Is.False);
        }

        [Test]
        public void PortraitViewportAdaptsDockBriefingCardAndRestoresLandscapeInChinese()
        {
            AssertPortraitViewportAdaptsAndRestoresLandscape(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void PortraitViewportAdaptsDockBriefingCardAndRestoresLandscapeInEnglish()
        {
            AssertPortraitViewportAdaptsAndRestoresLandscape(RpgUiLocalization.English, "-en");
        }

        private void AssertPortraitViewportAdaptsAndRestoresLandscape(string language, string suffix)
        {
            RpgUiLocalization.SetLanguage(language);
            int completions = 0;
            view = new M01DockBriefingView(root.transform, () => completions++);

            Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Button[] choiceButtons =
            {
                view.GetChoiceButton(0),
                view.GetChoiceButton(1),
                view.GetChoiceButton(2)
            };
            Text[] choiceLabels =
            {
                choiceButtons[0].GetComponentInChildren<Text>(),
                choiceButtons[1].GetComponentInChildren<Text>(),
                choiceButtons[2].GetComponentInChildren<Text>()
            };
            Text advanceLabel = view.AdvanceButton.GetComponentInChildren<Text>();

            // Portrait state 1: opening reply choices.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1480f)));
            AssertNativePortraitRender(canvas, choiceButtons, new[]
            {
                (view.Heading, 11, "heading"),
                (view.Dialogue, 9, "dialogue"),
                (choiceLabels[0], 9, "choice 0"),
                (choiceLabels[1], 9, "choice 1"),
                (choiceLabels[2], 9, "choice 2")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-dock-briefing-portrait-opening" + suffix, 320, 800);

            // Advance through cake offer into route review and inspect Lu Jun's route (longest copy).
            choiceButtons[0].onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.OfferingCake));
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
            choiceButtons[1].onClick.Invoke();
            Assert.That(view.InspectedLead, Is.EqualTo(M01VoyageLead.LuJunOldGuard));

            Button[] reviewControls =
            {
                choiceButtons[0],
                choiceButtons[1],
                choiceButtons[2],
                view.AdvanceButton
            };
            AssertNativePortraitRender(canvas, reviewControls, new[]
            {
                (view.Heading, 11, "heading"),
                (view.Dialogue, 9, "dialogue"),
                (choiceLabels[0], 9, "choice 0"),
                (choiceLabels[1], 9, "choice 1"),
                (choiceLabels[2], 9, "choice 2"),
                (advanceLabel, 10, "advanceLabel")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-dock-briefing-portrait-routes" + suffix, 320, 800);

            // Restore landscape layout cleanly and verify authored geometry.
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(view.StageIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 76f)));
            Assert.That(view.Heading.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 216f)));
            Assert.That(view.Heading.rectTransform.sizeDelta, Is.EqualTo(new Vector2(830f, 50f)));
            Assert.That(view.Heading.fontSize, Is.EqualTo(25));
            Assert.That(view.Dialogue.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 76f)));
            Assert.That(view.Dialogue.rectTransform.sizeDelta, Is.EqualTo(new Vector2(686f, 235f)));
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(20));
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                Assert.That(((RectTransform)choiceButtons[i].transform).anchoredPosition,
                    Is.EqualTo(new Vector2(0f, -72f - 59f * i)));
                Assert.That(((RectTransform)choiceButtons[i].transform).sizeDelta,
                    Is.EqualTo(new Vector2(820f, 48f)));
                Assert.That(choiceLabels[i].fontSize, Is.EqualTo(17));
            }
            Assert.That(((RectTransform)view.AdvanceButton.transform).anchoredPosition,
                Is.EqualTo(new Vector2(0f, -227f)));
            Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(440f, 45f)));
            Assert.That(advanceLabel.fontSize, Is.EqualTo(17));
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-dock-briefing-legacy-layout" + suffix, 960, 540);

            // Return to portrait and finish the briefing cleanly.
            view.LayoutForViewportAspect(320f / 800f);
            view.AdvanceButton.onClick.Invoke();
            Assert.That(completions, Is.EqualTo(1));
        }

        private static void AssertNativePortraitRender(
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
            var probeObject = new GameObject("M01DockBriefing 320x800 canvas raycast", typeof(Camera));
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
                        high.y - low.y >= 23.5f, Is.True, button.name + " must fit the evidence viewport.");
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
    }
}
