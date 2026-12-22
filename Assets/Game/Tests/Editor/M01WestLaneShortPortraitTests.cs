using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M01WestLaneShortPortraitTests
    {
        private GameObject root;
        private M01WestLaneView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M01 West Lane short portrait root");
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
        public void ShortPortraitCardReaches44PxTouchFloorInChinese()
        {
            AssertShortPortraitCard(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitCardReaches44PxTouchFloorInEnglish()
        {
            AssertShortPortraitCard(RpgUiLocalization.English, "-en");
        }

        [Test]
        public void ShortPortraitOnLocationReaches44PxTouchFloorInChinese()
        {
            AssertShortPortraitOnLocation(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitOnLocationReaches44PxTouchFloorInEnglish()
        {
            AssertShortPortraitOnLocation(RpgUiLocalization.English, "-en");
        }

        private void AssertShortPortraitCard(string language, string suffix)
        {
            RpgUiLocalization.SetLanguage(language);
            M01PensionChoice? chosen = null;
            view = new M01WestLaneView(root.transform, M00RollCallOutcome.AnsweredSecond, true,
                decision => chosen = decision);

            Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Text progressLabel = view.ProgressButton.GetComponentInChildren<Text>();
            Button[] choiceButtons =
            {
                view.GetChoiceButton(0),
                view.GetChoiceButton(1),
                view.GetChoiceButton(2),
                view.GetChoiceButton(3)
            };
            Text[] choiceLabels =
            {
                choiceButtons[0].GetComponentInChildren<Text>(),
                choiceButtons[1].GetComponentInChildren<Text>(),
                choiceButtons[2].GetComponentInChildren<Text>(),
                choiceButtons[3].GetComponentInChildren<Text>()
            };

            // Stage 1: AtDoor
            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1620f)));
            AssertNativeShortPortraitRender(canvas, new[] { view.ProgressButton }, new[]
            {
                (view.HeadingText, 10, "heading"),
                (view.DialogueText, 8, "dialogue"),
                (progressLabel, 8, "progressLabel")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-west-lane-short-door" + suffix, 320, 568);

            // Advance through AtIronBox to ChoosingPension (all 4 choices visible).
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.AtIronBox));
            AssertNativeShortPortraitRender(canvas, new[] { view.ProgressButton }, new[]
            {
                (view.DialogueText, 8, "iron box dialogue"),
                (progressLabel, 8, "open box button")
            });

            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));
            AssertNativeShortPortraitRender(canvas, choiceButtons, new[]
            {
                (view.HeadingText, 10, "heading"),
                (view.DialogueText, 8, "pension dialogue"),
                (choiceLabels[0], 8, "choice 0"),
                (choiceLabels[1], 8, "choice 1"),
                (choiceLabels[2], 8, "choice 2"),
                (choiceLabels[3], 8, "choice 3")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-west-lane-short-choices" + suffix, 320, 568);

            // Tall portrait and landscape restore exact geometry.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1800f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta,
                Is.EqualTo(new Vector2(840f, 104f)));

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta,
                Is.EqualTo(new Vector2(830f, 44f)));

            view.LayoutForViewportAspect(320f / 568f);
            choiceButtons[2].onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
            view.ProgressButton.onClick.Invoke();
            Assert.That(chosen, Is.EqualTo(M01PensionChoice.RequestMissingReturnReview));
        }

        private void AssertShortPortraitOnLocation(string language, string suffix)
        {
            RpgUiLocalization.SetLanguage(language);
            M01PensionChoice? chosen = null;
            view = new M01WestLaneView(root.transform, M00RollCallOutcome.Silent, false,
                decision => chosen = decision, onLocation: true);

            Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Text progressLabel = view.ProgressButton.GetComponentInChildren<Text>();
            Button[] choiceButtons =
            {
                view.GetChoiceButton(0),
                view.GetChoiceButton(1),
                view.GetChoiceButton(2),
                view.GetChoiceButton(3)
            };
            Text[] choiceLabels =
            {
                choiceButtons[0].GetComponentInChildren<Text>(),
                choiceButtons[1].GetComponentInChildren<Text>(),
                choiceButtons[2].GetComponentInChildren<Text>(),
                choiceButtons[3].GetComponentInChildren<Text>()
            };

            // Stage 1: AtDoor fits comfortably in the expanded short-portrait box; verify Knock button >= 44 px.
            view.LayoutForViewportAspect(320f / 568f);
            Canvas.ForceUpdateCanvases();
            view.Pager.FinishAll();
            AssertNativeShortPortraitRender(canvas, new[] { view.ProgressButton }, new[]
            {
                (view.HeadingText, 8, "heading"),
                (view.Pager.PageText, 8, "door page text"),
                (progressLabel, 8, "knock button")
            });

            // Stage 2: AtIronBox has multi-page speaker dialogue; verify pager Next button >= 44 px.
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.AtIronBox));
            Canvas.ForceUpdateCanvases();
            view.Pager.RevealPage();
            Assert.That(view.Pager.HasMorePages, Is.True);
            Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
            AssertNativeShortPortraitRender(canvas, new[] { view.Pager.NextButton }, new[]
            {
                (view.HeadingText, 8, "heading"),
                (view.Pager.PageText, 8, "iron box page text")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-west-lane-on-location-short-reading" + suffix, 320, 568);

            // Stage 3: ChoosingPension with all 4 stacked choices >= 44 px.
            view.Pager.FinishAll();
            view.ProgressButton.onClick.Invoke();
            view.Pager.FinishAll();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));

            AssertNativeShortPortraitRender(canvas, choiceButtons, new[]
            {
                (view.HeadingText, 8, "heading"),
                (view.Pager.PageText, 8, "page text"),
                (choiceLabels[0], 8, "choice 0"),
                (choiceLabels[1], 8, "choice 1"),
                (choiceLabels[2], 8, "choice 2"),
                (choiceLabels[3], 8, "choice 3")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m01-west-lane-on-location-short-choices" + suffix, 320, 568);

            // Restore tall portrait and landscape cleanly without losing finished choices.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(124f, 36f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta,
                Is.EqualTo(RpgUiTheme.ChoiceSize));
            Assert.That(choiceButtons[0].gameObject.activeSelf, Is.True);

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
            Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(64f, 26f)));
            Assert.That(((RectTransform)view.DialogueText.transform).sizeDelta,
                Is.EqualTo(RpgUiTheme.DialogueTextSize));

            view.LayoutForViewportAspect(320f / 568f);
            choiceButtons[0].onClick.Invoke();
            view.Pager.FinishAll();
            view.ProgressButton.onClick.Invoke();
            Assert.That(chosen, Is.EqualTo(M01PensionChoice.RegisterLivingIdentity));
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
            var probeObject = new GameObject("M01WestLane 320x568 canvas raycast", typeof(Camera));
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
