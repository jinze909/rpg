using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M03LuJunShortPortraitTests
    {
        private GameObject root;
        private M03LuJunView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M03 Lu Jun short portrait root");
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
            int completions = 0;
            view = new M03LuJunView(root.transform, M02BridgeEvidence.WarReportDraft, true,
                _ => completions++);

            Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Text advanceLabel = view.AdvanceButton.GetComponentInChildren<Text>();
            Text informantLabel = view.InformantButton.GetComponentInChildren<Text>();
            Button[] choiceButtons =
            {
                view.GetChoiceButton(0),
                view.GetChoiceButton(1),
                view.GetChoiceButton(2),
                view.GetChoiceButton(3),
                view.GetChoiceButton(4)
            };
            Text[] choiceLabels =
            {
                choiceButtons[0].GetComponentInChildren<Text>(),
                choiceButtons[1].GetComponentInChildren<Text>(),
                choiceButtons[2].GetComponentInChildren<Text>(),
                choiceButtons[3].GetComponentInChildren<Text>(),
                choiceButtons[4].GetComponentInChildren<Text>()
            };

            // Stage 1: VisitingVeterans (roll call + informant button stacked).
            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1620f)));
            AssertNativeShortPortraitRender(canvas,
                new[] { view.InformantButton, view.AdvanceButton },
                new[]
                {
                    (view.HeadingText, 10, "heading"),
                    (view.Dialogue, 8, "dialogue"),
                    (informantLabel, 8, "informant"),
                    (advanceLabel, 8, "advance")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m03-lu-jun-short-card-rollcall" + suffix, 320, 568);

            // Stage 2: RespondingToConfession (longest body + 3 choices).
            for (int beat = 0; beat < 4; beat++)
                view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
            choiceButtons[0].onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.RespondingToConfession));
            AssertNativeShortPortraitRender(canvas,
                new[] { choiceButtons[0], choiceButtons[1], choiceButtons[2] },
                new[]
                {
                    (view.HeadingText, 10, "heading"),
                    (view.Dialogue, 8, "dialogue"),
                    (choiceLabels[0], 8, "choice 0"),
                    (choiceLabels[1], 8, "choice 1"),
                    (choiceLabels[2], 8, "choice 2")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m03-lu-jun-short-card-confession" + suffix, 320, 568);

            // Stage 3: ChoosingVoyage (5 voyage choices).
            choiceButtons[0].onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ReplyingToSecrecyRequest));
            choiceButtons[0].onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            AssertNativeShortPortraitRender(canvas,
                choiceButtons,
                new[]
                {
                    (view.HeadingText, 10, "heading"),
                    (view.Dialogue, 8, "dialogue"),
                    (choiceLabels[0], 8, "choice 0"),
                    (choiceLabels[1], 8, "choice 1"),
                    (choiceLabels[2], 8, "choice 2"),
                    (choiceLabels[3], 8, "choice 3"),
                    (choiceLabels[4], 8, "choice 4")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m03-lu-jun-short-card-voyage" + suffix, 320, 568);

            // Tall portrait and landscape restore exact geometry.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1800f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta,
                Is.EqualTo(new Vector2(840f, 96f)));

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta,
                Is.EqualTo(new Vector2(825f, 39f)));

            view.LayoutForViewportAspect(320f / 568f);
            choiceButtons[0].onClick.Invoke();
            Assert.That(completions, Is.EqualTo(1));
        }

        private void AssertShortPortraitOnLocation(string language, string suffix)
        {
            RpgUiLocalization.SetLanguage(language);
            int completions = 0;
            view = new M03LuJunView(root.transform, M02BridgeEvidence.WarReportDraft, true,
                _ => completions++, onLocation: true);

            Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Text advanceLabel = view.AdvanceButton.GetComponentInChildren<Text>();
            Text informantLabel = view.InformantButton.GetComponentInChildren<Text>();
            Button[] choiceButtons =
            {
                view.GetChoiceButton(0),
                view.GetChoiceButton(1),
                view.GetChoiceButton(2),
                view.GetChoiceButton(3),
                view.GetChoiceButton(4)
            };
            Text[] choiceLabels =
            {
                choiceButtons[0].GetComponentInChildren<Text>(),
                choiceButtons[1].GetComponentInChildren<Text>(),
                choiceButtons[2].GetComponentInChildren<Text>(),
                choiceButtons[3].GetComponentInChildren<Text>(),
                choiceButtons[4].GetComponentInChildren<Text>()
            };

            // State 1: reading roll call with pager Next button >= 44 px.
            view.LayoutForViewportAspect(320f / 568f);
            Canvas.ForceUpdateCanvases();
            view.Pager.RevealPage();
            Assert.That(view.Pager.HasMorePages, Is.True);
            Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
            AssertNativeShortPortraitRender(canvas,
                new[] { view.Pager.NextButton },
                new[]
                {
                    (view.HeadingText, 8, "heading"),
                    (view.Pager.PageText, 8, "page text")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m03-lu-jun-short-camp-reading" + suffix, 320, 568);

            // State 2: finished roll call page with both Informant and Advance buttons >= 44 px.
            view.Pager.FinishAll();
            Assert.That(view.InformantButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(view.AdvanceButton.gameObject.activeInHierarchy, Is.True);
            AssertNativeShortPortraitRender(canvas,
                new[] { view.InformantButton, view.AdvanceButton },
                new[]
                {
                    (view.HeadingText, 8, "heading"),
                    (view.Pager.PageText, 8, "page text"),
                    (informantLabel, 8, "informant"),
                    (advanceLabel, 8, "advance")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m03-lu-jun-short-camp-rollcall" + suffix, 320, 568);

            // State 3: advance to ChoosingVoyage (5 choices stacked above dialogue box).
            for (int beat = 0; beat < 4; beat++)
            {
                view.AdvanceButton.onClick.Invoke();
                view.Pager.FinishAll();
            }
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
            choiceButtons[0].onClick.Invoke();
            view.Pager.FinishAll();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.RespondingToConfession));
            choiceButtons[0].onClick.Invoke();
            view.Pager.FinishAll();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ReplyingToSecrecyRequest));
            choiceButtons[0].onClick.Invoke();
            view.Pager.FinishAll();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));

            AssertNativeShortPortraitRender(canvas,
                choiceButtons,
                new[]
                {
                    (view.HeadingText, 8, "heading"),
                    (view.Pager.PageText, 8, "page text"),
                    (choiceLabels[0], 8, "choice 0"),
                    (choiceLabels[1], 8, "choice 1"),
                    (choiceLabels[2], 8, "choice 2"),
                    (choiceLabels[3], 8, "choice 3"),
                    (choiceLabels[4], 8, "choice 4")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m03-lu-jun-short-camp-voyage" + suffix, 320, 568);

            // Restore tall portrait and landscape cleanly without losing finished choices.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(124f, 36f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta,
                Is.EqualTo(new Vector2(444f, 96f)));
            Assert.That(choiceButtons[0].gameObject.activeSelf, Is.True);

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
            Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(64f, 26f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta,
                Is.EqualTo(RpgUiTheme.ChoiceSize));

            view.LayoutForViewportAspect(320f / 568f);
            choiceButtons[0].onClick.Invoke();
            Assert.That(completions, Is.EqualTo(1));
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
            var probeObject = new GameObject("M03LuJun 320x568 canvas raycast", typeof(Camera));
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
