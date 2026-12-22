using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RC04ReefListeningViewLifecycleTests
    {
        [Test]
        public void EffectiveInputLockProtectsListeningRoundsAndExplicitApproach()
        {
            var root = new GameObject("RC04 listening effective input lock");
            var group = root.AddComponent<CanvasGroup>();
            RC04ReefListeningView view = null;
            try
            {
                var session = new RC04DingYueReefSession();
                int calls = 0;
                bool passageReady = false;
                view = new RC04ReefListeningView(root.transform, session, _ =>
                {
                    calls++;
                    return passageReady;
                });

                void AssertBlockedClicks()
                {
                    int rounds = session.CompletedListeningRounds;
                    bool window = session.TidalWindowLocated;
                    bool delivered = view.ApproachDelivered;
                    int before = calls;
                    string prompt = view.Body.text;
                    void InvokeAll()
                    {
                        view.SlowEchoButton.onClick.Invoke();
                        view.FastEchoButton.onClick.Invoke();
                        view.ApproachButton.onClick.Invoke();
                    }

                    group.interactable = false;
                    InvokeAll();
                    group.interactable = true;
                    view.Panel.gameObject.SetActive(false);
                    InvokeAll();
                    view.Panel.gameObject.SetActive(true);

                    Assert.That(session.CompletedListeningRounds, Is.EqualTo(rounds));
                    Assert.That(session.TidalWindowLocated, Is.EqualTo(window));
                    Assert.That(session.IsResolved, Is.False);
                    Assert.That(view.ApproachDelivered, Is.EqualTo(delivered));
                    Assert.That(calls, Is.EqualTo(before));
                    Assert.That(view.Body.text, Is.EqualTo(prompt));
                }

                for (int i = 0; i < 3; i++)
                {
                    AssertBlockedClicks();
                    view.FastEchoButton.onClick.Invoke();
                    Assert.That(session.CompletedListeningRounds, Is.EqualTo(i));
                    view.SlowEchoButton.onClick.Invoke();
                    Assert.That(session.CompletedListeningRounds, Is.EqualTo(i + 1));
                }

                Assert.That(session.TidalWindowLocated, Is.True);
                Assert.That(calls, Is.Zero);
                AssertBlockedClicks();
                view.ApproachButton.onClick.Invoke();
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(view.ApproachDelivered, Is.False);

                passageReady = true;
                AssertBlockedClicks();
                view.ApproachButton.onClick.Invoke();
                Assert.That(calls, Is.EqualTo(2));
                Assert.That(view.ApproachDelivered, Is.True);
                AssertBlockedClicks();
                view.ApproachButton.onClick.Invoke();
                Assert.That(calls, Is.EqualTo(2));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksEchoClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("RC04 listening partial teardown echo");
            string previousLanguage = RpgUiLocalization.Language;
            RC04ReefListeningView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new RC04DingYueReefSession();
                view = new RC04ReefListeningView(root.transform, session, _ => true);

                var slowBtn = view.SlowEchoButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => slowBtn.onClick.Invoke());
                Assert.That(session.CompletedListeningRounds, Is.EqualTo(0));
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
        public void PartialChildTeardownOnApproachClickDisposesViewCleanly()
        {
            var root = new GameObject("RC04 listening partial teardown approach");
            RC04ReefListeningView view = null;
            try
            {
                var session = new RC04DingYueReefSession();
                for (int i = 0; i < 3; i++)
                    Assert.That(session.SubmitEchoDiscrimination(RC04EchoChoice.SlowHumanEcho), Is.True);

                int calls = 0;
                view = new RC04ReefListeningView(root.transform, session, _ => { calls++; return true; });
                var approachBtn = view.ApproachButton;
                UnityEngine.Object.DestroyImmediate(view.Body.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => approachBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
                Assert.That(view.ApproachDelivered, Is.False);
                Assert.That(view.Panel == null, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidViewportAspectsAreIgnoredWithoutDistortingPanelScale()
        {
            var root = new GameObject("RC04 listening invalid aspects");
            RC04ReefListeningView view = null;
            try
            {
                var session = new RC04DingYueReefSession();
                view = new RC04ReefListeningView(root.transform, session, _ => true);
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
        public void ReentrantApproachClickAndDisposeInsideThrowingCallbackAreGuarded()
        {
            var root = new GameObject("RC04 listening reentrant and dispose");
            RC04ReefListeningView view1 = null;
            RC04ReefListeningView view2 = null;
            try
            {
                var session1 = new RC04DingYueReefSession();
                for (int i = 0; i < 3; i++)
                    Assert.That(session1.SubmitEchoDiscrimination(RC04EchoChoice.SlowHumanEcho), Is.True);

                int invocations = 0;
                view1 = new RC04ReefListeningView(root.transform, session1, _ =>
                {
                    invocations++;
                    Assert.That(view1.ApproachButton.interactable, Is.False);
                    view1.ApproachButton.onClick.Invoke();
                    return true;
                });
                view1.ApproachButton.onClick.Invoke();
                Assert.That(invocations, Is.EqualTo(1));
                Assert.That(view1.ApproachDelivered, Is.True);

                var session2 = new RC04DingYueReefSession();
                for (int i = 0; i < 3; i++)
                    Assert.That(session2.SubmitEchoDiscrimination(RC04EchoChoice.SlowHumanEcho), Is.True);

                view2 = new RC04ReefListeningView(root.transform, session2, _ =>
                {
                    view2.Dispose();
                    throw new InvalidOperationException("Simulated RC04 listening teardown during approach");
                });
                Assert.Throws<InvalidOperationException>(() => view2.ApproachButton.onClick.Invoke());
                Assert.That(view2.IsDisposed, Is.True);
                Assert.That(view2.ApproachDelivered, Is.False);
                Assert.DoesNotThrow(() => view2.Refresh());
                Assert.DoesNotThrow(() => view2.LayoutForViewportAspect(16f / 9f));
            }
            finally
            {
                view1?.Dispose();
                view2?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitReefListeningScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitReefListeningLayout(chinese: false);
        }

        [Test]
        public void PortraitReefListeningScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitReefListeningLayout(chinese: true);
        }

        [Test]
        public void ShortPortraitReefListeningChoicesReach44PxTargetsInEnglish()
        {
            AssertShortPortraitReefListeningChoices(chinese: false);
        }

        [Test]
        public void ShortPortraitReefListeningChoicesReach44PxTargetsInChinese()
        {
            AssertShortPortraitReefListeningChoices(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("RC04 listening missing border on resize");
            RC04ReefListeningView view = null;
            try
            {
                var session = new RC04DingYueReefSession();
                view = new RC04ReefListeningView(root.transform, session, _ => true);
                Transform border = view.Panel.Find("RC04 listening border");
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

        private static void AssertPortraitReefListeningLayout(bool chinese)
        {
            var root = new GameObject("RC04 listening portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            RC04ReefListeningView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = new RC04DingYueReefSession();
                view = new RC04ReefListeningView(root.transform, session, _ => true);
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var choices = new[] { view.SlowEchoButton, view.FastEchoButton };
                var choiceLabels = new[]
                {
                    choices[0].GetComponentInChildren<Text>(true),
                    choices[1].GetComponentInChildren<Text>(true)
                };
                var approachLabel = view.ApproachButton.GetComponentInChildren<Text>(true);

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 700f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 320f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(view.Pager.PageIndex, Is.EqualTo(0));

                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (nextLabel, 9, "NextLabel")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc04-reef-listening-portrait-reading" + suffix, 320, 800);

                view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                view.Pager.FinishAll();
                Assert.That(view.Pager.IsReading, Is.False);

                float previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < choices.Length; i++)
                {
                    var rect = (RectTransform)choices[i].transform;
                    Assert.That(choices[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                    Assert.That(choiceLabels[i].fontSize, Is.EqualTo(28));
                    Assert.That(choiceLabels[i].resizeTextMaxSize, Is.EqualTo(28));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    choices,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (choiceLabels[0], 8, "SlowEcho"),
                        (choiceLabels[1], 8, "FastEcho")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc04-reef-listening-portrait-choices" + suffix, 320, 800);

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 248f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 91f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(15));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(15));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                Assert.That(((RectTransform)view.SlowEchoButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(435f, 38f)));
                Assert.That(((RectTransform)view.FastEchoButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(435f, 38f)));
                Assert.That(((RectTransform)view.ApproachButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(492f, 38f)));
                Assert.That(choiceLabels[0].fontSize, Is.EqualTo(14));
                Assert.That(choiceLabels[1].fontSize, Is.EqualTo(14));
                Assert.That(approachLabel.fontSize, Is.EqualTo(14));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc04-reef-listening-legacy-layout" + suffix, 960, 540);

                // Return to portrait and verify 3 rounds advance cleanly to the approach button.
                view.LayoutForViewportAspect(320f / 800f);
                for (int r = 0; r < 3; r++)
                {
                    view.Pager.FinishAll();
                    view.SlowEchoButton.onClick.Invoke();
                }
                view.Pager.FinishAll();
                Assert.That(session.TidalWindowLocated, Is.True);
                Assert.That(view.ApproachButton.gameObject.activeSelf, Is.True);
                Assert.That(approachLabel.fontSize, Is.EqualTo(28));
                AssertNativePortraitRender(canvas,
                    new[] { view.ApproachButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (approachLabel, 8, "Approach")
                    });
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertShortPortraitReefListeningChoices(bool chinese)
        {
            var root = new GameObject("RC04 listening short portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            RC04ReefListeningView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = new RC04DingYueReefSession();
                view = new RC04ReefListeningView(root.transform, session, _ => true);
                view.LayoutForViewportAspect(320f / 568f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var choices = new[] { view.SlowEchoButton, view.FastEchoButton };
                var choiceLabels = new[]
                {
                    choices[0].GetComponentInChildren<Text>(true),
                    choices[1].GetComponentInChildren<Text>(true)
                };
                var approachLabel = view.ApproachButton.GetComponentInChildren<Text>(true);

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 820f)));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 320f)));

                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 132f)));
                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (nextLabel, 9, "NextLabel")
                    },
                    viewportHeight: 568,
                    minButtonHeightPx: 43.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc04-reef-listening-short-reading" + suffix, 320, 568);

                view.Pager.FinishAll();
                Assert.That(view.Pager.IsReading, Is.False);

                float previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < choices.Length; i++)
                {
                    var rect = (RectTransform)choices[i].transform;
                    Assert.That(choices[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    choices,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (choiceLabels[0], 8, "SlowEcho"),
                        (choiceLabels[1], 8, "FastEcho")
                    },
                    viewportHeight: 568,
                    minButtonHeightPx: 43.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc04-reef-listening-short-choices" + suffix, 320, 568);

                for (int r = 0; r < 3; r++)
                {
                    view.Pager.FinishAll();
                    view.SlowEchoButton.onClick.Invoke();
                }
                view.Pager.FinishAll();
                Assert.That(session.TidalWindowLocated, Is.True);
                Assert.That(view.ApproachButton.gameObject.activeSelf, Is.True);
                Assert.That(((RectTransform)view.ApproachButton.transform).rect.height / 3f, Is.GreaterThanOrEqualTo(44f));

                AssertNativePortraitRender(canvas,
                    new[] { view.ApproachButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (approachLabel, 8, "Approach")
                    },
                    viewportHeight: 568,
                    minButtonHeightPx: 43.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc04-reef-listening-short-approach" + suffix, 320, 568);

                // Switching from short portrait to tall portrait restores the tall portrait layout.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 700f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                Assert.That(((RectTransform)view.SlowEchoButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
                Assert.That(((RectTransform)view.FastEchoButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
                Assert.That(((RectTransform)view.ApproachButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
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
            (Text label, int minRenderedPx, string fieldName)[] labels,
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
            var probeObject = new GameObject($"RC04 listening 320x{viewportHeight} canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, viewportHeight, 24);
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
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= viewportHeight &&
                        high.y - low.y >= minButtonHeightPx, Is.True, button.name + " must fit the evidence viewport.");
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
