using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04QiQueCupViewLifecycleTests
    {
        [Test]
        public void DestroyedCanvasReportsDisposedImmediatelyAndBlocksEncounterMutation()
        {
            var root = new GameObject("M04QiQueCupCanvasDestroyRoot");
            string previousLanguage = RpgUiLocalization.Language;
            M04QiQueCupView view = null;

            try
            {
                int completions = 0;
                view = new M04QiQueCupView(root.transform, true, true, _ => completions++);
                Assert.That(view.IsDisposed, Is.False);
                Assert.That(root.transform.childCount, Is.EqualTo(1));

                var advance = view.AdvanceButton;
                var choice0 = view.GetChoiceButton(0);

                UnityEngine.Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => advance.onClick.Invoke());
                Assert.DoesNotThrow(() => choice0.onClick.Invoke());
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.OfferingCup));
                Assert.That(view.Encounter.CupTaken, Is.False);
                Assert.That(completions, Is.Zero);

                string alternate = previousLanguage == RpgUiLocalization.Chinese
                    ? RpgUiLocalization.English
                    : RpgUiLocalization.Chinese;
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(alternate));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FarewellPageControlDoesNotOverlapTheBodyInEitherLanguage()
        {
            var root = new GameObject("M04QiQueCupFooterRoot");
            string previousLanguage = RpgUiLocalization.Language;
            M04QiQueCupView view = null;

            try
            {
                view = new M04QiQueCupView(root.transform, true, true, _ => { });
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    bool chinese = language == RpgUiLocalization.Chinese;
                    RpgUiLocalization.SetLanguage(language);
                    view.LayoutForViewportAspect(chinese ? 9f / 20f : 21f / 9f);
                    // Repeat the authored narration to exercise a full body page,
                    // regardless of later edits to the length of the opening.
                    string narration = view.Dialogue.text;
                    Assert.That(narration, Is.Not.Empty);
                    view.Dialogue.text = string.Concat(System.Linq.Enumerable.Repeat(narration + "\n", 10));
                    view.Pager.Sync();
                    Assert.That(view.Pager.HasMorePages, Is.True);
                    Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);

                    var body = new Vector3[4];
                    var next = new Vector3[4];
                    view.Pager.PageText.rectTransform.GetWorldCorners(body);
                    ((RectTransform)view.Pager.NextButton.transform).GetWorldCorners(next);
                    Assert.That(body[0].y, Is.GreaterThan(next[1].y),
                        "The next control must be below the last usable body line (" + language + ").");
                }
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NonFiniteAndNonPositiveAspectIsIgnoredWithoutThrowingOrDisposing()
        {
            var root = new GameObject("M04QiQueCupAspectRoot");
            M04QiQueCupView view = null;

            try
            {
                view = new M04QiQueCupView(root.transform, true, false, _ => { });
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.NaN));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.PositiveInfinity));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.NegativeInfinity));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(0f));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(-1f));
                Assert.That(view.IsDisposed, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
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

        private static void AssertPortraitLayout(string language)
        {
            var root = new GameObject("M04QiQueCupPortrait_" + language);
            string previousLanguage = RpgUiLocalization.Language;
            M04QiQueCupView view = null;
            int completions = 0;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M04QiQueCupView(root.transform, true, true, _ => completions++);
                string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);

                var advanceLabel = view.AdvanceButton.GetComponentInChildren<Text>();
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>();
                var choices = new[]
                {
                    view.GetChoiceButton(0),
                    view.GetChoiceButton(1),
                    view.GetChoiceButton(2),
                    view.GetChoiceButton(3)
                };
                var choiceLabels = new Text[choices.Length];
                for (int i = 0; i < choices.Length; i++)
                    choiceLabels[i] = choices[i].GetComponentInChildren<Text>();

                // Portrait OfferingCup state.
                view.LayoutForViewportAspect(320f / 800f);
                view.Pager.FinishAll();
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(34));
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(30));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                AssertNativePortraitRender(canvas,
                    new[] { view.AdvanceButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.PageText, 8, "PageText"),
                        (advanceLabel, 8, "AdvanceButton")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-qi-que-cup-portrait-offering" + suffix, 320, 800);

                // Portrait ChoosingReply state with all 4 choices visible.
                view.AdvanceButton.onClick.Invoke();
                view.Pager.FinishAll();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.ChoosingReply));
                AssertNativePortraitRender(canvas,
                    choices,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.PageText, 8, "PageText"),
                        (choiceLabels[0], 8, "Choice0"),
                        (choiceLabels[1], 8, "Choice1"),
                        (choiceLabels[2], 8, "Choice2"),
                        (choiceLabels[3], 8, "Choice3")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-qi-que-cup-portrait-choices" + suffix, 320, 800);

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
                Assert.That(view.GiftIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 75f)));
                Assert.That(view.Heading.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 210f)));
                Assert.That(view.Heading.rectTransform.sizeDelta, Is.EqualTo(new Vector2(840f, 48f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(24));
                Assert.That(view.Dialogue.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 75f)));
                Assert.That(view.Dialogue.rectTransform.sizeDelta, Is.EqualTo(new Vector2(678f, 175f)));
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(20));
                for (int i = 0; i < choices.Length; i++)
                {
                    Assert.That(((RectTransform)choices[i].transform).anchoredPosition,
                        Is.EqualTo(new Vector2(0f, -86f - i * 45f)));
                    Assert.That(((RectTransform)choices[i].transform).sizeDelta,
                        Is.EqualTo(new Vector2(810f, 40f)));
                    Assert.That(choiceLabels[i].fontSize, Is.EqualTo(17));
                }
                Assert.That(((RectTransform)view.AdvanceButton.transform).anchoredPosition,
                    Is.EqualTo(new Vector2(0f, -222f)));
                Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(460f, 38f)));
                Assert.That(advanceLabel.fontSize, Is.EqualTo(17));
                var paper = (RectTransform)view.AuthoredPanel.Find("M04 Qi Que cup canvas paper");
                foreach (Button last in new[] { choices[3], view.AdvanceButton })
                {
                    var button = (RectTransform)last.transform;
                    Assert.That(button.anchoredPosition.y + button.rect.yMin,
                        Is.GreaterThanOrEqualTo(paper.anchoredPosition.y + paper.rect.yMin + 16f));
                }
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-qi-que-cup-legacy-layout" + suffix, 960, 540);

                // Return to portrait and finish the gift encounter cleanly.
                view.LayoutForViewportAspect(320f / 800f);
                view.Pager.FinishAll();
                choices[0].onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.Responding));
                view.Pager.FinishAll();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(completions, Is.EqualTo(1));
                Assert.That(view.Encounter.CupTaken, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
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
            var probeObject = new GameObject("M04QiQueCup 320x800 canvas raycast", typeof(Camera));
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
                        high.y - low.y >= 43.5f, Is.True, button.name + " must reach 44px inside the evidence viewport.");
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
