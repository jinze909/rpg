using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M08FirstWorldNoticeViewLifecycleTests
    {
        [Test]
        public void DestroyingCoreChildControlDetachesLocaleAndBlocksAcknowledge()
        {
            var root = new GameObject("M08 notice partial teardown");
            string savedLanguage = RpgUiLocalization.Language;
            M08FirstWorldNoticeView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                int calls = 0;
                view = new M08FirstWorldNoticeView(root.transform, () =>
                {
                    calls++;
                    return true;
                });
                Assert.That(view.IsDisposed, Is.False);

                // Destroy a core child control while leaving canvas and panel alive.
                UnityEngine.Object.DestroyImmediate(view.CaseList.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => view.AcknowledgeButton.onClick.Invoke());
                Assert.That(calls, Is.Zero);
                Assert.That(view.IsDelivered, Is.False);
                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => view.Dispose());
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
            var root = new GameObject("M08 notice aspect guard");
            M08FirstWorldNoticeView view = null;
            try
            {
                view = new M08FirstWorldNoticeView(root.transform, () => true);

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
        public void ReentrantAcknowledgeClickIsBlockedWhileHostCallbackIsInFlight()
        {
            var root = new GameObject("M08 notice reentrant ack");
            M08FirstWorldNoticeView view = null;
            try
            {
                int calls = 0;
                view = new M08FirstWorldNoticeView(root.transform, () =>
                {
                    calls++;
                    Assert.That(view.AcknowledgeButton.interactable, Is.False);
                    view.AcknowledgeButton.onClick.Invoke();
                    return true;
                });

                view.AcknowledgeButton.onClick.Invoke();
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(view.IsDelivered, Is.True);
                Assert.That(view.AcknowledgeButton.interactable, Is.False);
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
            var root = new GameObject("M08 notice throw handling");
            string savedLanguage = RpgUiLocalization.Language;
            M08FirstWorldNoticeView retryView = null;
            M08FirstWorldNoticeView disposedView = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

                int attempts = 0;
                retryView = new M08FirstWorldNoticeView(root.transform, () =>
                {
                    attempts++;
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted Makinom write");
                    return true;
                });
                Assert.Throws<InvalidOperationException>(() =>
                    retryView.AcknowledgeButton.onClick.Invoke());
                Assert.That(retryView.IsDelivered, Is.False);
                Assert.That(retryView.AcknowledgeButton.interactable, Is.True);

                retryView.AcknowledgeButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(retryView.IsDelivered, Is.True);

                disposedView = new M08FirstWorldNoticeView(root.transform, () =>
                {
                    disposedView.Dispose();
                    throw new InvalidOperationException("Host disposed view before throwing");
                });
                Assert.Throws<InvalidOperationException>(() =>
                    disposedView.AcknowledgeButton.onClick.Invoke());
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
        public void PortraitFirstWorldNoticeScalesReadableTypeAndTouchTargetInEnglish()
        {
            AssertPortraitNoticeLayout(chinese: false);
        }

        [Test]
        public void PortraitFirstWorldNoticeScalesReadableTypeAndTouchTargetInChinese()
        {
            AssertPortraitNoticeLayout(chinese: true);
        }

        [Test]
        public void ShortPortraitFirstWorldNoticeRaisesAcknowledgeTargetTo44PxInEnglish()
        {
            AssertShortPortraitNoticeLayout(chinese: false);
        }

        [Test]
        public void ShortPortraitFirstWorldNoticeRaisesAcknowledgeTargetTo44PxInChinese()
        {
            AssertShortPortraitNoticeLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("M08 notice missing border on resize");
            M08FirstWorldNoticeView view = null;
            try
            {
                view = new M08FirstWorldNoticeView(root.transform, () => true);
                Transform border = view.Panel.Find("M08 notice border");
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

        private static void AssertPortraitNoticeLayout(bool chinese)
        {
            var root = new GameObject("M08 notice portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            M08FirstWorldNoticeView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                int acks = 0;
                view = new M08FirstWorldNoticeView(root.transform, () => { acks++; return true; });
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var ackRect = (RectTransform)view.AcknowledgeButton.transform;
                var ackLabel = view.AcknowledgeButton.GetComponentInChildren<Text>();

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1100f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(34));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(34));
                Assert.That(view.Notice.rectTransform.sizeDelta, Is.EqualTo(new Vector2(838f, 276f)));
                Assert.That(view.Notice.fontSize, Is.EqualTo(30));
                Assert.That(view.Notice.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(view.CaseList.rectTransform.sizeDelta, Is.EqualTo(new Vector2(838f, 544f)));
                Assert.That(view.CaseList.fontSize, Is.EqualTo(30));
                Assert.That(view.CaseList.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(ackRect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                Assert.That(ackLabel.fontSize, Is.EqualTo(28));
                Assert.That(ackLabel.resizeTextMaxSize, Is.EqualTo(28));

                // Verify strict non-overlapping top-to-bottom vertical stack inside the panel.
                float headingBottom = view.Heading.rectTransform.anchoredPosition.y - view.Heading.rectTransform.rect.height / 2f;
                float noticeTop = view.Notice.rectTransform.anchoredPosition.y + view.Notice.rectTransform.rect.height / 2f;
                float noticeBottom = view.Notice.rectTransform.anchoredPosition.y - view.Notice.rectTransform.rect.height / 2f;
                float rosterTop = view.CaseList.rectTransform.anchoredPosition.y + view.CaseList.rectTransform.rect.height / 2f;
                float rosterBottom = view.CaseList.rectTransform.anchoredPosition.y - view.CaseList.rectTransform.rect.height / 2f;
                float ackTop = ackRect.anchoredPosition.y + ackRect.rect.height / 2f;
                float ackBottom = ackRect.anchoredPosition.y - ackRect.rect.height / 2f;
                Assert.That(noticeTop, Is.LessThan(headingBottom));
                Assert.That(rosterTop, Is.LessThan(noticeBottom));
                Assert.That(ackTop, Is.LessThan(rosterBottom));
                Assert.That(ackBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    new[] { view.AcknowledgeButton },
                    new[]
                    {
                        (view.Heading, 9, "Heading"),
                        (view.Notice, 8, "Notice"),
                        (view.CaseList, 8, "CaseList"),
                        (ackLabel, 8, "AcknowledgeLabel")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m08-notice-portrait" + suffix, 320, 800);

                // Restore 16:9 legacy geometry and verify all exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 304f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Notice.rectTransform.sizeDelta, Is.EqualTo(new Vector2(838f, 92f)));
                Assert.That(view.Notice.fontSize, Is.EqualTo(16));
                Assert.That(view.Notice.resizeTextMaxSize, Is.EqualTo(16));
                Assert.That(view.CaseList.rectTransform.sizeDelta, Is.EqualTo(new Vector2(838f, 105f)));
                Assert.That(view.CaseList.fontSize, Is.EqualTo(14));
                Assert.That(view.CaseList.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(ackRect.sizeDelta, Is.EqualTo(new Vector2(474f, 38f)));
                Assert.That(ackLabel.fontSize, Is.EqualTo(14));
                Assert.That(ackLabel.resizeTextMaxSize, Is.EqualTo(14));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m08-notice-legacy-layout" + suffix, 960, 540);

                // Return to portrait and verify acknowledge callback delivers cleanly.
                view.LayoutForViewportAspect(320f / 800f);
                view.AcknowledgeButton.onClick.Invoke();
                Assert.That(acks, Is.EqualTo(1));
                Assert.That(view.IsDelivered, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertShortPortraitNoticeLayout(bool chinese)
        {
            var root = new GameObject("M08 notice short portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            M08FirstWorldNoticeView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                int acks = 0;
                view = new M08FirstWorldNoticeView(root.transform, () => { acks++; return true; });
                view.LayoutForViewportAspect(320f / 568f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var ackRect = (RectTransform)view.AcknowledgeButton.transform;
                var ackLabel = view.AcknowledgeButton.GetComponentInChildren<Text>();

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1160f)));
                Assert.That(view.Panel.anchoredPosition, Is.EqualTo(new Vector2(0f, 590f)));
                Assert.That(ackRect.sizeDelta, Is.EqualTo(new Vector2(838f, 132f)));
                Assert.That(ackRect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));

                float headingBottom = view.Heading.rectTransform.anchoredPosition.y - view.Heading.rectTransform.rect.height / 2f;
                float noticeTop = view.Notice.rectTransform.anchoredPosition.y + view.Notice.rectTransform.rect.height / 2f;
                float noticeBottom = view.Notice.rectTransform.anchoredPosition.y - view.Notice.rectTransform.rect.height / 2f;
                float rosterTop = view.CaseList.rectTransform.anchoredPosition.y + view.CaseList.rectTransform.rect.height / 2f;
                float rosterBottom = view.CaseList.rectTransform.anchoredPosition.y - view.CaseList.rectTransform.rect.height / 2f;
                float ackTop = ackRect.anchoredPosition.y + ackRect.rect.height / 2f;
                float ackBottom = ackRect.anchoredPosition.y - ackRect.rect.height / 2f;
                Assert.That(noticeTop, Is.LessThan(headingBottom));
                Assert.That(rosterTop, Is.LessThan(noticeBottom));
                Assert.That(ackTop, Is.LessThan(rosterBottom));
                Assert.That(ackBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    new[] { view.AcknowledgeButton },
                    new[]
                    {
                        (view.Heading, 9, "Heading"),
                        (view.Notice, 8, "Notice"),
                        (view.CaseList, 8, "CaseList"),
                        (ackLabel, 8, "AcknowledgeLabel")
                    },
                    viewportWidth: 320,
                    viewportHeight: 568,
                    minTouchPx: 43.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m08-notice-short-portrait" + suffix, 320, 568);

                // Switching from short portrait to tall portrait restores the standard 1100f/72f layout.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1100f)));
                Assert.That(view.Panel.anchoredPosition, Is.EqualTo(new Vector2(0f, 560f)));
                Assert.That(ackRect.sizeDelta, Is.EqualTo(new Vector2(838f, 72f)));

                // Return to short portrait and confirm acknowledge callback delivers cleanly.
                view.LayoutForViewportAspect(320f / 568f);
                view.AcknowledgeButton.onClick.Invoke();
                Assert.That(acks, Is.EqualTo(1));
                Assert.That(view.IsDelivered, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // Provisional (暂定，待 John 确认): the evening page after a forced
        // M07 boarding. Shen Li's question about Uncle Liang with its two
        // answers, her parting words, and the visit to Uncle Liang must read
        // whole, above their buttons, in every layout and both languages.
        [Test]
        public void LiangEveningPagesReadWholeAboveTheirButtonsInEnglish() => AssertLiangEveningLayouts(false);

        [Test]
        public void LiangEveningPagesReadWholeAboveTheirButtonsInChinese() => AssertLiangEveningLayouts(true);

        private static void AssertLiangEveningLayouts(bool chinese)
        {
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                string suffix = chinese ? "-zh" : "-en";
                foreach (string state in new[] { "question", "split", "asked" })
                {
                    var root = new GameObject("M08 Liang evening " + state);
                    M08FirstWorldNoticeView view = null;
                    try
                    {
                        view = new M08FirstWorldNoticeView(root.transform, () => true,
                            shenContinuesTogether: true, askAboutLiang: true);
                        if (state == "split")
                            view.KeepAboardButton.onClick.Invoke();
                        else if (state == "asked")
                            view.AskLiangButton.onClick.Invoke();
                        Assert.That(view.EveningPending, Is.True, state);
                        Assert.That(view.LiangQuestionPending, Is.EqualTo(state == "question"), state);
                        Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                        Text askLabel = view.AskLiangButton.GetComponentInChildren<Text>();
                        Text keepLabel = view.KeepAboardButton.GetComponentInChildren<Text>();
                        Button[] buttons = state == "question"
                            ? new[] { view.AskLiangButton, view.KeepAboardButton }
                            : new[] { view.AskLiangButton };

                        foreach (var (width, height, layout) in new[]
                                 {
                                     (320, 800, "portrait"), (320, 568, "short-portrait"), (960, 540, "legacy-layout")
                                 })
                        {
                            view.LayoutForViewportAspect((float)width / height);
                            Canvas.ForceUpdateCanvases();
                            string context = state + " " + layout + suffix;
                            Assert.That(view.KeepAboardButton.gameObject.activeSelf,
                                Is.EqualTo(state == "question"), context);

                            // The page's own words end above every button, and the
                            // two answers never overlap each other.
                            RectTransform eveningRect = view.Evening.rectTransform;
                            float eveningTop = eveningRect.anchoredPosition.y + eveningRect.rect.height / 2f;
                            float textBottom = view.Evening.resizeTextForBestFit
                                ? eveningRect.anchoredPosition.y - eveningRect.rect.height / 2f
                                : eveningTop - view.Evening.preferredHeight;
                            Assert.That(view.Evening.resizeTextForBestFit ||
                                view.Evening.preferredHeight <= eveningRect.rect.height, Is.True,
                                context + ": the page fits its text box at full size.");
                            var boxes = new List<Rect>();
                            foreach (Button button in buttons)
                            {
                                var rect = (RectTransform)button.transform;
                                float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                                Assert.That(top, Is.LessThan(textBottom), context + ": " + button.name);
                                Assert.That(rect.anchoredPosition.y - rect.rect.height / 2f,
                                    Is.GreaterThan(-view.Panel.rect.height / 2f), context + ": " + button.name);
                                boxes.Add(new Rect(rect.anchoredPosition - rect.rect.size / 2f, rect.rect.size));
                            }
                            if (boxes.Count == 2)
                                Assert.That(boxes[0].Overlaps(boxes[1]), Is.False, context + ": the answers overlap.");

                            var labels = new List<(Text, int, string)>
                            {
                                (view.Heading, layout == "legacy-layout" ? 7 : 9, "Heading"),
                                (view.Evening, layout == "legacy-layout" ? 7 : 8, "Evening"),
                                (askLabel, layout == "legacy-layout" ? 6 : 8, "AskLiangLabel")
                            };
                            if (state == "question")
                                labels.Add((keepLabel, layout == "legacy-layout" ? 6 : 8, "KeepAboardLabel"));
                            AssertNativePortraitRender(canvas, buttons, labels.ToArray(),
                                viewportWidth: width, viewportHeight: height,
                                minTouchPx: layout == "short-portrait" ? 43.5f : 2f);
                            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                "m08-liang-" + state + "-" + layout + suffix, width, height);
                        }
                    }
                    finally
                    {
                        view?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(savedLanguage);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels,
            int viewportWidth = 320,
            int viewportHeight = 800,
            float minTouchPx = 2f)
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
            var probeObject = new GameObject("M08 notice canvas raycast", typeof(Camera));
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
                canvas.scaleFactor = Mathf.Min((float)viewportWidth / scaler.referenceResolution.x,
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
                        high.y - low.y >= minTouchPx, Is.True, button.name + " must fit the evidence viewport.");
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
