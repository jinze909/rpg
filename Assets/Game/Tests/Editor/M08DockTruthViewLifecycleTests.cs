using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M08DockTruthViewLifecycleTests
    {
        [Test]
        public void DestroyingCoreChildControlDetachesLocaleAndBlocksClicks()
        {
            var root = new GameObject("M08 dock truth partial teardown");
            string savedLanguage = RpgUiLocalization.Language;
            M08DockTruthView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M08DockTruthSession(true, true);
                int writes = 0;

                view = new M08DockTruthView(root.transform, session, _ =>
                {
                    writes++;
                    return true;
                });
                Assert.That(view.IsDisposed, Is.False);

                // Destroy a core child control while leaving canvas and panel alive.
                UnityEngine.Object.DestroyImmediate(view.FinishButton.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => view.HearButton.onClick.Invoke());
                Assert.That(session.Stage, Is.EqualTo(M08DockTruthStage.AwaitingTruth));
                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => view.Dispose());
                Assert.That(writes, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidViewportAspectsAreIgnoredWithoutThrowing()
        {
            var root = new GameObject("M08 dock truth aspect guard");
            M08DockTruthView view = null;
            try
            {
                var session = new M08DockTruthSession(true, true);
                view = new M08DockTruthView(root.transform, session, _ => true);

                view.LayoutForViewportAspect(16f / 9f);
                Vector3 expectedScale = view.Panel.localScale;

                foreach (float badAspect in new[]
                {
                    0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity
                })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(badAspect));
                    Assert.That(view.Panel.localScale, Is.EqualTo(expectedScale));
                }

                Assert.That(view.IsDisposed, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantFinishClickIsBlockedWhileHostAcknowledgeIsInFlight()
        {
            var root = new GameObject("M08 dock truth reentrant finish");
            M08DockTruthView view = null;
            try
            {
                var session = new M08DockTruthSession(true, true);
                int writes = 0;

                view = new M08DockTruthView(root.transform, session, _ =>
                {
                    writes++;
                    Assert.That(view.FinishButton.interactable, Is.False);
                    view.FinishButton.onClick.Invoke();
                    return true;
                });

                view.HearButton.onClick.Invoke();
                view.SecondResponseButton.onClick.Invoke();
                view.FinishButton.onClick.Invoke();

                Assert.That(writes, Is.EqualTo(1));
                Assert.That(session.IsCompleted, Is.True);
                Assert.That(view.FinishButton.interactable, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ThrowingAcknowledgeAllowsRetryWhenLiveAndDoesNotResurrectWhenDisposed()
        {
            var root = new GameObject("M08 dock truth throw handling");
            string savedLanguage = RpgUiLocalization.Language;
            M08DockTruthView retryView = null;
            M08DockTruthView disposedView = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

                // Case 1: Host throws without disposing -> button remains retryable.
                var retrySession = new M08DockTruthSession(true, true);
                int retryAttempts = 0;
                retryView = new M08DockTruthView(root.transform, retrySession, _ =>
                {
                    retryAttempts++;
                    if (retryAttempts == 1)
                        throw new InvalidOperationException("Interrupted Makinom write");
                    return true;
                });
                retryView.HearButton.onClick.Invoke();
                retryView.ThirdResponseButton.onClick.Invoke();
                Assert.Throws<InvalidOperationException>(() => retryView.FinishButton.onClick.Invoke());
                Assert.That(retrySession.IsCompleted, Is.False);
                Assert.That(retryView.FinishButton.interactable, Is.True);

                retryView.FinishButton.onClick.Invoke();
                Assert.That(retryAttempts, Is.EqualTo(2));
                Assert.That(retrySession.IsCompleted, Is.True);

                // Case 2: Host disposes view before throwing -> stays disposed cleanly.
                var disposedSession = new M08DockTruthSession(true, true);
                disposedView = new M08DockTruthView(root.transform, disposedSession, _ =>
                {
                    disposedView.Dispose();
                    throw new InvalidOperationException("Host disposed view before throwing");
                });
                disposedView.HearButton.onClick.Invoke();
                disposedView.FirstResponseButton.onClick.Invoke();
                Assert.Throws<InvalidOperationException>(() => disposedView.FinishButton.onClick.Invoke());
                Assert.That(disposedView.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => disposedView.Refresh());
                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            }
            finally
            {
                retryView?.Dispose();
                disposedView?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitDockTruthStacksResponsesAndFinishCleanlyInEnglish()
        {
            AssertPortraitDockTruthLayout(chinese: false);
        }

        [Test]
        public void PortraitDockTruthStacksResponsesAndFinishCleanlyInChinese()
        {
            AssertPortraitDockTruthLayout(chinese: true);
        }

        [Test]
        public void ShortPortraitDockTruthReaches44PxTouchFloorInEnglish()
        {
            AssertShortPortraitDockTruthLayout(chinese: false);
        }

        [Test]
        public void ShortPortraitDockTruthReaches44PxTouchFloorInChinese()
        {
            AssertShortPortraitDockTruthLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("M08 dock truth missing border on resize");
            M08DockTruthView view = null;
            try
            {
                var session = new M08DockTruthSession(true, true);
                view = new M08DockTruthView(root.transform, session, _ => true);
                Transform border = view.Panel.Find("M08 truth border");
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

        private static void AssertPortraitDockTruthLayout(bool chinese)
        {
            var root = new GameObject("M08 dock truth portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            M08DockTruthView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = new M08DockTruthSession(true, true);
                int writes = 0;
                view = new M08DockTruthView(root.transform, session, _ => { writes++; return true; });
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";

                // Verify multi-page portrait reading on AwaitingTruth.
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
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m08-truth-portrait-reading" + suffix, 320, 800);

                // Exercise real Next button paging and verify stage/text/write invariants.
                string readingFullText = view.Pager.FullText;
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                Assert.That(view.Pager.FullText, Is.EqualTo(readingFullText));
                Assert.That(session.Stage, Is.EqualTo(M08DockTruthStage.AwaitingTruth));
                Assert.That(writes, Is.Zero);

                // Finish reading, hear Shen Li's truth, and verify 3 stacked response buttons.
                view.Pager.FinishAll();
                var hearRect = (RectTransform)view.HearButton.transform;
                var hearText = view.HearButton.GetComponentInChildren<Text>();
                Assert.That(hearRect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                Assert.That(hearText.fontSize, Is.EqualTo(28));
                Assert.That(hearText.resizeTextMaxSize, Is.EqualTo(28));
                view.HearButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08DockTruthStage.AwaitingResponse));

                view.Pager.FinishAll();
                var responses = new[]
                {
                    view.FirstResponseButton,
                    view.SecondResponseButton,
                    view.ThirdResponseButton
                };
                var responseLabels = new (Text label, int minRenderedPx)[responses.Length + 1];
                responseLabels[0] = (view.Heading, 9);

                var bodyRect = view.Body.rectTransform;
                float lowerEdge = bodyRect.anchoredPosition.y - bodyRect.rect.height / 2f;
                for (int i = 0; i < responses.Length; i++)
                {
                    Button button = responses[i];
                    var rect = (RectTransform)button.transform;
                    var label = button.GetComponentInChildren<Text>();
                    responseLabels[i + 1] = (label, 8);
                    Assert.That(button.IsInteractable(), Is.True, button.name);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f), button.name);
                    Assert.That(rect.anchoredPosition.x, Is.Zero, button.name);
                    Assert.That(label.fontSize, Is.EqualTo(28), button.name);
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(28), button.name);
                    Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f,
                        Is.LessThan(lowerEdge), button.name);
                    lowerEdge = rect.anchoredPosition.y - rect.rect.height / 2f;
                }

                Assert.That(responses[0].FindSelectableOnDown(), Is.SameAs(responses[1]));
                Assert.That(responses[1].FindSelectableOnDown(), Is.SameAs(responses[2]));
                AssertNativePortraitRender(canvas, responses, responseLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m08-truth-portrait-responses" + suffix, 320, 800);

                // Restore 16:9 legacy geometry and verify all exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 248f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15));
                Assert.That(((RectTransform)responses[0].transform).sizeDelta, Is.EqualTo(new Vector2(280f, 38f)));
                var firstResponseLabel = responses[0].GetComponentInChildren<Text>();
                Assert.That(firstResponseLabel.fontSize, Is.EqualTo(14));
                Assert.That(firstResponseLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(hearRect.sizeDelta, Is.EqualTo(new Vector2(418f, 38f)));
                Assert.That(hearText.fontSize, Is.EqualTo(15));
                Assert.That(hearText.resizeTextMaxSize, Is.EqualTo(15));
                Assert.That(((RectTransform)view.FinishButton.transform).sizeDelta, Is.EqualTo(new Vector2(388f, 34f)));
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextText.fontSize, Is.EqualTo(14));
                Assert.That(nextText.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextText.resizeTextForBestFit, Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m08-truth-legacy-layout" + suffix, 960, 540);

                // Return to portrait, pick a response, and verify FinishButton geometry and commit.
                view.LayoutForViewportAspect(320f / 800f);
                view.Pager.FinishAll();
                view.FirstResponseButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08DockTruthStage.AwaitingHost));
                view.Pager.FinishAll();
                var finishRect = (RectTransform)view.FinishButton.transform;
                var finishText = view.FinishButton.GetComponentInChildren<Text>();
                Assert.That(finishRect.sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
                Assert.That(finishText.fontSize, Is.EqualTo(28));
                Assert.That(finishText.resizeTextMaxSize, Is.EqualTo(28));
                AssertNativePortraitRender(canvas,
                    new[] { view.FinishButton },
                    new[] { (view.Heading, 9), (finishText, 8) });
                view.FinishButton.onClick.Invoke();
                Assert.That(writes, Is.EqualTo(1));
                Assert.That(session.IsCompleted, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertShortPortraitDockTruthLayout(bool chinese)
        {
            var root = new GameObject("M08 dock truth short portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            M08DockTruthView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = new M08DockTruthSession(true, true);
                int writes = 0;
                view = new M08DockTruthView(root.transform, session, _ => { writes++; return true; });
                view.LayoutForViewportAspect(320f / 568f);

                Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                string locale = chinese ? "zh" : "en";
                void CaptureShort(string stage) => RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "m08-dock-truth-short-" + stage + "-320x568-" + locale, 320, 568);
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextText = view.Pager.NextButton.GetComponentInChildren<Text>();
                var hearRect = (RectTransform)view.HearButton.transform;
                var hearText = view.HearButton.GetComponentInChildren<Text>();
                var finishRect = (RectTransform)view.FinishButton.transform;
                var finishText = view.FinishButton.GetComponentInChildren<Text>();

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1040f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(hearRect.sizeDelta, Is.EqualTo(new Vector2(842f, 136f)));
                Assert.That(finishRect.sizeDelta, Is.EqualTo(new Vector2(842f, 136f)));

                view.Pager.RevealPage();
                if (view.Pager.HasMorePages)
                {
                    AssertNativePortraitRender(canvas,
                        new[] { view.Pager.NextButton },
                        new[] { (view.Heading, 9), (nextText, 9) },
                        320, 568, 44f);
                    CaptureShort("reading");
                }

                view.Pager.FinishAll();
                AssertNativePortraitRender(canvas,
                    new[] { view.HearButton },
                    new[] { (view.Heading, 9), (hearText, 8) },
                    320, 568, 44f);
                CaptureShort("hear");

                // Switching between short (320x568) and tall (320x800) portrait updates button height
                // without rewinding a finished pager back into reading mode.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 760f)));
                Assert.That(hearRect.sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
                Assert.That(view.Pager.IsReading, Is.False);

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1040f)));
                Assert.That(hearRect.sizeDelta, Is.EqualTo(new Vector2(842f, 136f)));
                Assert.That(view.Pager.IsReading, Is.False);

                view.HearButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08DockTruthStage.AwaitingResponse));
                view.Pager.FinishAll();

                var responses = new[]
                {
                    view.FirstResponseButton,
                    view.SecondResponseButton,
                    view.ThirdResponseButton
                };
                var responseLabels = new (Text label, int minRenderedPx)[responses.Length + 1];
                responseLabels[0] = (view.Heading, 9);
                var bodyRect = view.Body.rectTransform;
                float lowerEdge = bodyRect.anchoredPosition.y - bodyRect.rect.height / 2f;
                for (int i = 0; i < responses.Length; i++)
                {
                    var rect = (RectTransform)responses[i].transform;
                    responseLabels[i + 1] = (responses[i].GetComponentInChildren<Text>(), 8);
                    Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(842f, 136f)), responses[i].name);
                    Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f,
                        Is.LessThan(lowerEdge), responses[i].name);
                    lowerEdge = rect.anchoredPosition.y - rect.rect.height / 2f;
                }
                AssertNativePortraitRender(canvas, responses, responseLabels, 320, 568, 44f);
                CaptureShort("choices");

                view.FirstResponseButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08DockTruthStage.AwaitingHost));
                view.Pager.FinishAll();
                AssertNativePortraitRender(canvas,
                    new[] { view.FinishButton },
                    new[] { (view.Heading, 9), (finishText, 8) },
                    320, 568, 44f);
                CaptureShort("finish");

                view.FinishButton.onClick.Invoke();
                Assert.That(writes, Is.EqualTo(1));
                Assert.That(session.IsCompleted, Is.True);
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
            (Text label, int minRenderedPx)[] labels,
            int viewportWidth = 320,
            int viewportHeight = 800,
            float minControlHeightPx = 23.5f)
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
            var probeObject = new GameObject($"M08 dock truth {viewportWidth}x{viewportHeight} canvas raycast", typeof(Camera));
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
                        high.y - low.y >= minControlHeightPx, Is.True,
                        button.name + " must fit the evidence viewport and meet the touch floor.");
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
                    settings.fontSize = Mathf.RoundToInt(renderedFontPx / settings.scaleFactor);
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
