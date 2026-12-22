using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ST01TheaterChoiceViewLifecycleTests
    {
        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("ST01 view partial teardown");
            string previousLanguage = RpgUiLocalization.Language;
            ST01TheaterChoiceView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                int calls = 0;
                view = new ST01TheaterChoiceView(
                    root.transform, null, null, _ => true, _ => calls++);

                var boycottBtn = view.BoycottButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => boycottBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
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
            var root = new GameObject("ST01 view invalid aspects");
            ST01TheaterChoiceView view = null;
            try
            {
                view = new ST01TheaterChoiceView(
                    root.transform, null, null, _ => true, _ => { });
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

        [Test]
        public void ReentrantChoiceSubmitClickIsIgnoredDuringSubmissionCallback()
        {
            var root = new GameObject("ST01 view reentrant submit");
            ST01TheaterChoiceView view = null;
            try
            {
                int invocations = 0;
                view = new ST01TheaterChoiceView(
                    root.transform, null, null, _ => true, _ =>
                    {
                        invocations++;
                        Assert.That(view.RewriteButton.interactable, Is.False);
                        Assert.That(view.ContractButton.interactable, Is.False);
                        view.RewriteButton.onClick.Invoke();
                        view.ContractButton.onClick.Invoke();
                    });

                view.RewriteButton.onClick.Invoke();
                Assert.That(invocations, Is.EqualTo(1));
                Assert.That(view.RewriteButton.interactable, Is.True);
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
            var root = new GameObject("ST01 view dispose in callback");
            ST01TheaterChoiceView view = null;
            try
            {
                view = new ST01TheaterChoiceView(
                    root.transform, null, null, _ => true, _ =>
                    {
                        view.Dispose();
                        throw new InvalidOperationException("Simulated ST01 teardown during submit");
                    });

                Assert.Throws<InvalidOperationException>(() => view.BoycottButton.onClick.Invoke());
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
        public void PortraitTheaterChoiceStacksChoicesAndReadingCleanlyInEnglish()
        {
            AssertPortraitTheaterChoiceLayout(chinese: false);
        }

        [Test]
        public void PortraitTheaterChoiceStacksChoicesAndReadingCleanlyInChinese()
        {
            AssertPortraitTheaterChoiceLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("ST01 theater missing border on resize");
            ST01TheaterChoiceView view = null;
            try
            {
                view = new ST01TheaterChoiceView(
                    root.transform, ST01DepartureChoice.TalkTogether, null, _ => true, _ => { });
                Transform border = view.Panel.Find("ST01 theater border");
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

        [Test]
        public void ChineseShortPortraitResumesOnlyThePendingTheaterDecision()
        {
            AssertShortPortraitResumesOnlyThePendingTheaterDecision(true);
        }

        [Test]
        public void EnglishShortPortraitResumesOnlyThePendingTheaterDecision()
        {
            AssertShortPortraitResumesOnlyThePendingTheaterDecision(false);
        }

        private void AssertShortPortraitResumesOnlyThePendingTheaterDecision(bool chinese)
        {
            var root = new GameObject("ST01 short portrait pending decision");
            string oldLanguage = RpgUiLocalization.Language;
            var submitted = new List<ST01TheaterChoice>();
            const ST01TheaterChoice expected = ST01TheaterChoice.KeepContractAndHearResidents;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                using (var view = new ST01TheaterChoiceView(root.transform,
                    ST01DepartureChoice.TalkTogether, expected, _ => true, submitted.Add))
                {
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    view.LayoutForViewportAspect(320f / 568f);
                    view.Pager.RevealPage();
                    Assert.That(view.Pager.HasMorePages, Is.True);
                    Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
                    var nextRect = (RectTransform)view.Pager.NextButton.transform;
                    var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                    Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 132f)));
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "st01-theater-reading-320x568-" + (chinese ? "zh" : "en"), 320, 568);
                    AssertNativePortraitRender(canvas,
                        new[] { view.Pager.NextButton },
                        new[] { (view.Heading, 9), (view.Pager.PageText, 9), (nextLabel, 9) },
                        height: 568, minHitHeight: 43.9f, clickAtLowerEdge: null);
                    view.Pager.NextButton.onClick.Invoke();
                    Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                    Assert.That(submitted, Is.Empty);

                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                    view.Pager.FinishAll();
                    view.LayoutForViewportAspect(320f / 568f);
                    Assert.That(view.Pager.IsReading, Is.False);
                    var buttons = new[] { view.RewriteButton, view.ContractButton, view.BoycottButton };
                    var labels = new (Text label, int minRenderedPx)[buttons.Length + 1];
                    labels[0] = (view.Heading, 9);
                    for (int i = 0; i < buttons.Length; i++)
                    {
                        labels[i + 1] = (buttons[i].GetComponentInChildren<Text>(), 8);
                        Assert.That(((RectTransform)buttons[i].transform).rect.height, Is.EqualTo(132f));
                    }

                    Assert.That(view.RewriteButton.IsInteractable(), Is.False);
                    Assert.That(view.BoycottButton.IsInteractable(), Is.False);
                    Assert.That(view.ContractButton.IsInteractable(), Is.True);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "st01-pending-theater-320x568-" + (chinese ? "zh" : "en"), 320, 568);

                    // Try both locked controls through the actual input dispatch; neither may reach the callback.
                    AssertNativePortraitRender(canvas, buttons, labels, height: 568, minHitHeight: 43.9f, clickAtLowerEdge: view.RewriteButton);
                    AssertNativePortraitRender(canvas, buttons, labels, height: 568, minHitHeight: 43.9f, clickAtLowerEdge: view.BoycottButton);
                    Assert.That(submitted, Is.Empty);
                    AssertNativePortraitRender(canvas, buttons, labels, height: 568, minHitHeight: 43.9f, clickAtLowerEdge: view.ContractButton);
                    Assert.That(submitted, Is.EqualTo(new[] { expected }));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitTheaterChoiceLayout(bool chinese)
        {
            var root = new GameObject("ST01 theater portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            ST01TheaterChoiceView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                view = new ST01TheaterChoiceView(
                    root.transform, ST01DepartureChoice.TalkTogether, null, _ => true, _ => { });
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 760f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));

                view.Pager.RevealPage();
                Assert.That(view.Pager.HasMorePages, Is.True);
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextText = view.Pager.NextButton.GetComponentInChildren<Text>();
                var pageRect = view.Pager.PageText.rectTransform;
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(1f, 1f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                Assert.That(nextRect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                Assert.That(nextText.fontSize, Is.EqualTo(30));
                Assert.That(nextText.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextText.resizeTextForBestFit, Is.False);
                Assert.That(nextRect.anchoredPosition.x,
                    Is.LessThan(view.Panel.rect.width * 0.5f));
                Assert.That(nextRect.anchoredPosition.y,
                    Is.LessThan(pageRect.anchoredPosition.y - pageRect.rect.height * 0.5f));
                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[] { (view.Heading, 9), (nextText, 9) });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st01-theater-portrait-reading" + suffix, 320, 800);

                string readingFullText = view.Pager.FullText;
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                Assert.That(view.Pager.FullText, Is.EqualTo(readingFullText));

                view.Pager.FinishAll();
                var choices = new[]
                {
                    view.RewriteButton,
                    view.ContractButton,
                    view.BoycottButton
                };
                var choiceLabels = new (Text label, int minRenderedPx)[choices.Length + 1];
                choiceLabels[0] = (view.Heading, 9);

                var bodyRect = view.Body.rectTransform;
                float lowerEdge = bodyRect.anchoredPosition.y - bodyRect.rect.height / 2f;
                for (int i = 0; i < choices.Length; i++)
                {
                    Button button = choices[i];
                    var rect = (RectTransform)button.transform;
                    var label = button.GetComponentInChildren<Text>();
                    choiceLabels[i + 1] = (label, 8);
                    Assert.That(button.IsInteractable(), Is.True, button.name);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f), button.name);
                    Assert.That(rect.anchoredPosition.x, Is.Zero, button.name);
                    Assert.That(label.fontSize, Is.EqualTo(28), button.name);
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(28), button.name);
                    Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f,
                        Is.LessThan(lowerEdge), button.name);
                    lowerEdge = rect.anchoredPosition.y - rect.rect.height / 2f;
                }

                Assert.That(choices[0].FindSelectableOnDown(), Is.SameAs(choices[1]));
                Assert.That(choices[1].FindSelectableOnDown(), Is.SameAs(choices[2]));
                AssertNativePortraitRender(canvas, choices, choiceLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st01-theater-portrait-choices" + suffix, 320, 800);

                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(14));
                Assert.That(((RectTransform)choices[0].transform).sizeDelta, Is.EqualTo(new Vector2(276f, 38f)));
                var firstChoiceLabel = choices[0].GetComponentInChildren<Text>();
                Assert.That(firstChoiceLabel.fontSize, Is.EqualTo(13));
                Assert.That(firstChoiceLabel.resizeTextMaxSize, Is.EqualTo(13));
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextText.fontSize, Is.EqualTo(14));
                Assert.That(nextText.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextText.resizeTextForBestFit, Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st01-theater-legacy-layout" + suffix, 960, 540);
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
            (Text label, int minRenderedPx)[] labels, int height = 800,
            float minHitHeight = 23.5f,
            Button clickAtLowerEdge = null)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                clickAtLowerEdge?.onClick.Invoke();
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
            var probeObject = new GameObject("ST01 theater 320x800 canvas raycast", typeof(Camera));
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
                        high.y - low.y >= minHitHeight, Is.True,
                        button.name + " must fit the evidence viewport and meet the touch floor.");
                    foreach (float y in new[] { low.y + 1f, high.y - 1f })
                    {
                        data.position = new Vector2((low.x + high.x) * 0.5f, y);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        Assert.That(hits, Is.Not.Empty, button.name + " at y=" + y);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name + " at y=" + y);
                        if (button == clickAtLowerEdge && y == low.y + 1f)
                            Assert.That(ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerClickHandler), Is.True);
                    }
                }

                foreach (var (label, minRenderedPx) in labels)
                {
                    var actual = label.cachedTextGenerator;
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * canvas.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        label.name + " rendered font size must reach portrait readability floor.");
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit
                        ? Mathf.RoundToInt(renderedFontPx / settings.scaleFactor)
                        : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var unclipped = new TextGenerator();
                    Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, label.name);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0), label.name);
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        label.name + " must render unclipped at portrait size.");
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
