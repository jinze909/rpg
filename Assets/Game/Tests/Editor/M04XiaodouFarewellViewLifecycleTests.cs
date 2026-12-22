using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04XiaodouFarewellViewLifecycleTests
    {
        [Test]
        public void DestroyedCanvasReportsDisposedImmediatelyAndBlocksEncounterMutation()
        {
            var root = new GameObject("M04XiaodouCanvasDestroyRoot");
            string previousLanguage = RpgUiLocalization.Language;
            M04XiaodouFarewellView view = null;

            try
            {
                int completions = 0;
                view = new M04XiaodouFarewellView(root.transform, true, _ => completions++);
                Assert.That(view.IsDisposed, Is.False);
                Assert.That(root.transform.childCount, Is.EqualTo(1));

                var advance = view.AdvanceButton;
                var choice0 = view.GetChoiceButton(0);

                UnityEngine.Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => advance.onClick.Invoke());
                Assert.DoesNotThrow(() => choice0.onClick.Invoke());
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.Greeting));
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
        public void NonFiniteAndNonPositiveAspectIsIgnoredWithoutThrowingOrDisposing()
        {
            var root = new GameObject("M04XiaodouAspectRoot");
            M04XiaodouFarewellView view = null;

            try
            {
                view = new M04XiaodouFarewellView(root.transform, false, _ => { });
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
        public void NarrowFarewellReadsPagesChoicesAndAdvanceCleanlyInBothLanguages() =>
            FarewellReadsPagesChoicesAndAdvanceAtPortraitHeight(800);

        [Test]
        public void ShortPortraitFarewellReadsPagesChoicesAndAdvanceCleanlyInBothLanguages() =>
            FarewellReadsPagesChoicesAndAdvanceAtPortraitHeight(568);

        private static void FarewellReadsPagesChoicesAndAdvanceAtPortraitHeight(int viewportHeight)
        {
            var root = new GameObject("M04 portrait Xiaodou farewell regression");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                    string portraitSuffix = viewportHeight == 800 ? suffix : suffix + "-320x568";
                    int finishedCalls = 0;
                    using (var view = new M04XiaodouFarewellView(
                        root.transform, true, _ => finishedCalls++))
                    {
                        Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                        var paper = (RectTransform)view.Heading.transform.parent.Find("M04 Xiaodou farewell canvas paper");
                        Assert.That(paper, Is.Not.Null);
                        view.LayoutForViewportAspect(320f / viewportHeight);
                        Assert.That(paper.rect.height, Is.EqualTo(RpgUiTheme.ReferenceHeight - 25f));
                        view.Pager.RevealPage();
                        Assert.That(view.Pager.HasMorePages, Is.True);
                        string fullText = view.Pager.FullText;
                        Assert.That(view.Heading.fontSize, Is.EqualTo(30));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(30));
                        var printed = view.Pager.PageText.rectTransform;
                        var next = (RectTransform)view.Pager.NextButton.transform;
                        Assert.That(next.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                        Assert.That(next.anchoredPosition.y + next.rect.yMax,
                            Is.LessThan(printed.anchoredPosition.y + printed.rect.yMin));
                        var advanceGroup = view.AdvanceButton.GetComponent<CanvasGroup>();
                        Assert.That(advanceGroup.alpha, Is.EqualTo(0f));
                        Assert.That(advanceGroup.blocksRaycasts, Is.False);
                        var nextCaption = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(nextCaption.fontSize, Is.EqualTo(30));
                        Assert.That(nextCaption.resizeTextForBestFit, Is.False);
                        Assert.That(nextCaption.preferredWidth,
                            Is.LessThanOrEqualTo(nextCaption.rectTransform.rect.width));
                        Assert.That(nextCaption.preferredHeight,
                            Is.LessThanOrEqualTo(nextCaption.rectTransform.rect.height));
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m04-xiaodou-portrait-reading" + portraitSuffix, 320, viewportHeight);

                        int page = view.Pager.PageIndex;
                        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                            view.Pager.NextButton.onClick.Invoke();
                        else
                            AssertPortraitOverlayEdges(canvas, new[] { view.Pager.NextButton },
                                new[] { view.AdvanceButton, view.GetChoiceButton(0), view.GetChoiceButton(1) },
                                click: view.Pager.NextButton, viewportHeight: viewportHeight);
                        Assert.That(view.Pager.PageIndex, Is.EqualTo(page + 1));
                        Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                        Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.Greeting));
                        Assert.That(finishedCalls, Is.Zero);
                        view.Pager.RevealPage();
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m04-xiaodou-portrait-after-next" + portraitSuffix, 320, viewportHeight);

                        view.Pager.FinishAll();
                        Canvas.ForceUpdateCanvases();
                        var advanceRect = (RectTransform)view.AdvanceButton.transform;
                        Assert.That(view.AdvanceButton.IsInteractable(), Is.True);
                        if (viewportHeight == 568)
                            Assert.That(advanceRect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f - 0.01f));
                        else
                            Assert.That(advanceRect.rect.height / 3f, Is.EqualTo(24f).Within(0.1f));
                        Assert.That(view.AdvanceButton.GetComponentInChildren<Text>().fontSize, Is.EqualTo(30));
                        AssertPortraitOverlayEdges(canvas, new[] { view.AdvanceButton },
                            new[] { view.Pager.NextButton }, viewportHeight: viewportHeight);

                        // Advance to ChoosingTrueLine and inspect both stacked portrait choices.
                        view.AdvanceButton.onClick.Invoke();
                        Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.ChoosingTrueLine));
                        view.Pager.FinishAll();
                        Canvas.ForceUpdateCanvases();
                        var choices = new[] { view.GetChoiceButton(0), view.GetChoiceButton(1) };
                        float edge = next.anchoredPosition.y + next.rect.yMin;
                        foreach (Button choice in choices)
                        {
                            var rect = (RectTransform)choice.transform;
                            Assert.That(choice.IsInteractable(), Is.True);
                            Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f - 0.01f));
                            Assert.That(choice.GetComponentInChildren<Text>().fontSize, Is.EqualTo(30));
                            Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f, Is.LessThan(edge));
                            edge = rect.anchoredPosition.y - rect.rect.height / 2f;
                        }
                        float paperBottom = paper.anchoredPosition.y + paper.rect.yMin;
                        Assert.That(edge - paperBottom, Is.GreaterThanOrEqualTo(18f),
                            "Both portrait choices must leave at least 6 projected pixels inside the brass bottom rule.");
                        Assert.That(paper.anchoredPosition.y + paper.rect.yMax,
                            Is.EqualTo((RpgUiTheme.ReferenceHeight - 25f) / 2f));
                        AssertPortraitOverlayEdges(canvas, choices, new[] { view.Pager.NextButton },
                            viewportHeight: viewportHeight, minimumHitHeight: 44f);
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m04-xiaodou-portrait-choices" + portraitSuffix, 320, viewportHeight);

                        // Switching back to 16:9 restores legacy geometry.
                        view.LayoutForViewportAspect(16f / 9f);
                        view.Pager.FinishAll();
                        Canvas.ForceUpdateCanvases();
                        Assert.That(paper.rect.height, Is.EqualTo(RpgUiTheme.ReferenceHeight - 25f));
                        Assert.That(paper.anchoredPosition.y, Is.Zero);
                        Assert.That(view.Heading.fontSize, Is.EqualTo(24));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(20));
                        Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                        Assert.That(next.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                        Assert.That(nextCaption.fontSize, Is.EqualTo(14));
                        Assert.That(nextCaption.resizeTextForBestFit, Is.True);
                        Assert.That(((RectTransform)choices[0].transform).sizeDelta,
                            Is.EqualTo(new Vector2(760f, 43f)));
                        Assert.That(advanceRect.sizeDelta, Is.EqualTo(new Vector2(460f, 43f)));
                        if (viewportHeight == 800)
                            RpgFrameCapture.CaptureOverlayCanvasAt(
                                canvas, "m04-xiaodou-legacy-layout" + suffix, 960, 540);

                        // Finish the farewell in portrait.
                        view.LayoutForViewportAspect(320f / viewportHeight);
                        view.Pager.FinishAll();
                        choices[0].onClick.Invoke();
                        Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.HearingResponse));
                        Assert.That(paper.rect.height, Is.EqualTo(RpgUiTheme.ReferenceHeight - 25f));
                        view.Pager.FinishAll();
                        Assert.That(finishedCalls, Is.Zero);
                        view.AdvanceButton.onClick.Invoke();
                        Assert.That(finishedCalls, Is.EqualTo(1));
                        Assert.That(fullText, Is.Not.Empty);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            foreach (string child in new[] { "icon", "next", "next-label" })
            {
                var root = new GameObject("M04 Xiaodou missing portrait child");
                try
                {
                    using (var view = new M04XiaodouFarewellView(root.transform, true, _ => { }))
                    {
                        view.LayoutForViewportAspect(16f / 9f);
                        GameObject missing = child == "icon" ? view.StageIcon.gameObject :
                            child == "next" ? view.Pager.NextButton.gameObject :
                            view.Pager.NextButton.GetComponentInChildren<Text>(true).gameObject;
                        UnityEngine.Object.DestroyImmediate(missing);
                        Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f), child);
                        Assert.That(view.IsDisposed, Is.True, child);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void FinishedFarewellStagesKeepControlsRevealedAcrossPortraitReflowAndLanguageSwitch()
        {
            var root = new GameObject("M04 Xiaodou finished persistence");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                int finishedCalls = 0;
                using (var view = new M04XiaodouFarewellView(root.transform, true, _ => finishedCalls++))
                {
                    view.LayoutForViewportAspect(320f / 800f);
                    view.Pager.FinishAll();
                    view.Pager.RevealPage();
                    AssertControlRevealed(view.AdvanceButton, "greeting initial");

                    view.LayoutForViewportAspect(16f / 9f);
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(view.Pager.IsReading, Is.False);
                    AssertControlRevealed(view.AdvanceButton, "greeting after aspect reflow");

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(view.Pager.IsReading, Is.False);
                    AssertControlRevealed(view.AdvanceButton, "greeting after language switch");

                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.ChoosingTrueLine));
                    Assert.That(view.Pager.PageIndex, Is.Zero);
                    view.Pager.FinishAll();
                    view.Pager.RevealPage();

                    view.LayoutForViewportAspect(16f / 9f);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(view.Pager.IsReading, Is.False);
                    AssertControlRevealed(view.GetChoiceButton(0), "choice 0 after reflow and language switch");
                    AssertControlRevealed(view.GetChoiceButton(1), "choice 1 after reflow and language switch");

                    view.GetChoiceButton(0).onClick.Invoke();
                    Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.HearingResponse));
                    Assert.That(view.Pager.PageIndex, Is.Zero);
                    view.Pager.FinishAll();
                    view.Pager.RevealPage();

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    view.LayoutForViewportAspect(16f / 9f);
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(view.Pager.IsReading, Is.False);
                    AssertControlRevealed(view.AdvanceButton, "hearing response after reflow and language switch");

                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(finishedCalls, Is.EqualTo(1));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertControlRevealed(Button button, string context)
        {
            Assert.That(button, Is.Not.Null, context);
            Assert.That(button.gameObject.activeSelf, Is.True, context);
            Assert.That(button.IsInteractable(), Is.True, context);
            var group = button.GetComponent<CanvasGroup>();
            Assert.That(group, Is.Not.Null, context);
            Assert.That(group.alpha, Is.EqualTo(1f).Within(0.001f), context);
            Assert.That(group.blocksRaycasts, Is.True, context);
        }

        private static void AssertPortraitOverlayEdges(Canvas canvas, Button[] hits, Button[] hidden,
            Button click = null, int viewportHeight = 800, float minimumHitHeight = 0f)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var priorMode = canvas.renderMode;
            var priorCamera = canvas.worldCamera;
            float priorDistance = canvas.planeDistance;
            float priorScale = canvas.scaleFactor;
            bool priorScaler = scaler.enabled;
            var priorTarget = RenderTexture.active;
            var probe = new GameObject("M04 Xiaodou viewport edge raycast", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, viewportHeight, 24);
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(
                    320f / scaler.referenceResolution.x,
                    viewportHeight / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var results = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left
                };
                GameObject Receiver(Vector2 at)
                {
                    data.position = at;
                    results.Clear();
                    raycaster.Raycast(data, results);
                    return results.Count == 0 ? null :
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(results[0].gameObject);
                }
                var points = new Vector3[4];
                Vector2? clickPoint = null;
                foreach (Button button in hits)
                {
                    ((RectTransform)button.transform).GetWorldCorners(points);
                    Vector2 lt = RectTransformUtility.WorldToScreenPoint(camera, points[1]);
                    Vector2 rb = RectTransformUtility.WorldToScreenPoint(camera, points[3]);
                    Assert.That(lt.x >= 0f && rb.x <= 320f && rb.y >= 0f && lt.y <= viewportHeight,
                        Is.True, button.name);
                    Assert.That(lt.y - rb.y, Is.GreaterThanOrEqualTo(minimumHitHeight - 0.01f), button.name);
                    float mid = (lt.x + rb.x) / 2f;
                    Assert.That(Receiver(new Vector2(mid, lt.y - 1f)), Is.SameAs(button.gameObject));
                    var lower = new Vector2(mid, rb.y + 1f);
                    Assert.That(Receiver(lower), Is.SameAs(button.gameObject));
                    if (button == click)
                    {
                        Assert.That(lt.y - rb.y, Is.GreaterThanOrEqualTo(24f));
                        clickPoint = lower;
                    }
                }
                foreach (Button button in hidden)
                    Assert.That(
                        Receiver(RectTransformUtility.WorldToScreenPoint(camera, button.transform.position)),
                        Is.Not.SameAs(button.gameObject));
                if (click != null)
                {
                    Assert.That(clickPoint.HasValue, Is.True);
                    var receiver = Receiver(clickPoint.Value);
                    Assert.That(receiver, Is.SameAs(click.gameObject));
                    Assert.That(ExecuteEvents.Execute(receiver, data, ExecuteEvents.pointerClickHandler), Is.True);
                }
            }
            finally
            {
                RenderTexture.active = priorTarget;
                if (target != null)
                    RenderTexture.ReleaseTemporary(target);
                canvas.renderMode = priorMode;
                canvas.worldCamera = priorCamera;
                canvas.planeDistance = priorDistance;
                canvas.scaleFactor = priorScale;
                scaler.enabled = priorScaler;
                Canvas.ForceUpdateCanvases();
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }
    }
}
