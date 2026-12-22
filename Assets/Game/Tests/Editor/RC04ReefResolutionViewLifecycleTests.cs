using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RC04ReefResolutionViewLifecycleTests
    {
        private static RC04DingYueReefSession AfterListening()
        {
            var session = new RC04DingYueReefSession();
            for (int i = 0; i < 3; i++)
                Assert.That(session.SubmitEchoDiscrimination(
                    RC04EchoChoice.SlowHumanEcho), Is.True);
            return session;
        }

        [Test]
        public void EffectiveInputLockProtectsVerifiedSceneConditionsAndExplicitResolution()
        {
            var root = new GameObject("RC04 resolution effective input lock");
            var group = root.AddComponent<CanvasGroup>();
            RC04ReefResolutionView view = null;
            try
            {
                var session = AfterListening();
                int checks = 0, submits = 0;
                bool landingVerified = true, accepted = false;
                RC04Resolution? requested = null;
                view = new RC04ReefResolutionView(root.transform, session, choice =>
                {
                    checks++;
                    return choice == RC04Resolution.BringDingYueBack && landingVerified;
                }, choice =>
                {
                    submits++;
                    requested = choice;
                    return accepted;
                });

                void AssertBlockedClicks()
                {
                    int beforeChecks = checks, beforeSubmits = submits;
                    var beforeChoice = requested;
                    bool beforeDelivered = view.ResolutionDelivered;
                    void InvokeAll()
                    {
                        view.SongKillButton.onClick.Invoke();
                        view.DecoyKillButton.onClick.Invoke();
                        view.BringDingYueButton.onClick.Invoke();
                        view.BeaconButton.onClick.Invoke();
                    }

                    group.interactable = false;
                    InvokeAll();
                    group.interactable = true;
                    view.Panel.gameObject.SetActive(false);
                    InvokeAll();
                    view.Panel.gameObject.SetActive(true);

                    Assert.That(checks, Is.EqualTo(beforeChecks));
                    Assert.That(submits, Is.EqualTo(beforeSubmits));
                    Assert.That(requested, Is.EqualTo(beforeChoice));
                    Assert.That(view.ResolutionDelivered, Is.EqualTo(beforeDelivered));
                    Assert.That(session.IsResolved, Is.False);
                }

                Assert.That(view.BringDingYueButton.interactable, Is.True);
                AssertBlockedClicks();
                landingVerified = false;
                view.BringDingYueButton.onClick.Invoke();
                Assert.That(submits, Is.Zero);
                Assert.That(view.ResolutionDelivered, Is.False);

                landingVerified = true;
                view.Refresh();
                AssertBlockedClicks();
                view.BringDingYueButton.onClick.Invoke();
                Assert.That(submits, Is.EqualTo(1));
                Assert.That(view.ResolutionDelivered, Is.False);

                accepted = true;
                AssertBlockedClicks();
                view.BringDingYueButton.onClick.Invoke();
                Assert.That(submits, Is.EqualTo(2));
                Assert.That(requested, Is.EqualTo(RC04Resolution.BringDingYueBack));
                Assert.That(view.ResolutionDelivered, Is.True);
                AssertBlockedClicks();
                view.BringDingYueButton.onClick.Invoke();
                Assert.That(submits, Is.EqualTo(2));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksChoiceLayoutAndLocaleRefresh()
        {
            var root = new GameObject("RC04 resolution partial teardown");
            string previousLanguage = RpgUiLocalization.Language;
            RC04ReefResolutionView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                RC04DingYueReefSession session = AfterListening();
                int calls = 0;
                view = new RC04ReefResolutionView(
                    root.transform, session, _ => true, _ => { calls++; return true; });

                var bringBtn = view.BringDingYueButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(view.CanChoose(RC04Resolution.BringDingYueBack), Is.False);

                Assert.DoesNotThrow(() => bringBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
                Assert.That(view.ResolutionDelivered, Is.False);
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
            var root = new GameObject("RC04 resolution invalid aspects");
            RC04ReefResolutionView view = null;
            try
            {
                RC04DingYueReefSession session = AfterListening();
                view = new RC04ReefResolutionView(
                    root.transform, session, _ => true, _ => true);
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
        public void ReentrantResolutionClickIsIgnoredDuringSubmissionCallback()
        {
            var root = new GameObject("RC04 resolution reentrant submit");
            RC04ReefResolutionView view = null;
            try
            {
                RC04DingYueReefSession session = AfterListening();
                int invocations = 0;
                view = new RC04ReefResolutionView(
                    root.transform, session, _ => true, _ =>
                    {
                        invocations++;
                        Assert.That(view.BringDingYueButton.interactable, Is.False);
                        Assert.That(view.BeaconButton.interactable, Is.False);
                        view.BringDingYueButton.onClick.Invoke();
                        view.BeaconButton.onClick.Invoke();
                        return true;
                    });

                view.BringDingYueButton.onClick.Invoke();
                Assert.That(invocations, Is.EqualTo(1));
                Assert.That(view.ResolutionDelivered, Is.True);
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
            var root = new GameObject("RC04 resolution dispose in callback");
            RC04ReefResolutionView view = null;
            try
            {
                RC04DingYueReefSession session = AfterListening();
                view = new RC04ReefResolutionView(
                    root.transform, session, _ => true, _ =>
                    {
                        view.Dispose();
                        throw new InvalidOperationException("Simulated RC04 resolution teardown during submit");
                    });

                Assert.Throws<InvalidOperationException>(() => view.BeaconButton.onClick.Invoke());
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(view.ResolutionDelivered, Is.False);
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
        public void PortraitReefResolutionScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitReefResolutionLayout(chinese: false);
        }

        [Test]
        public void PortraitReefResolutionScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitReefResolutionLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("RC04 resolution missing border on resize");
            RC04ReefResolutionView view = null;
            try
            {
                RC04DingYueReefSession session = AfterListening();
                view = new RC04ReefResolutionView(
                    root.transform, session, _ => true, _ => true);
                Transform border = view.Panel.Find("RC04 resolution border");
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

        private static void AssertPortraitReefResolutionLayout(bool chinese)
        {
            var root = new GameObject("RC04 resolution portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            RC04ReefResolutionView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                RC04DingYueReefSession session = AfterListening();
                view = new RC04ReefResolutionView(
                    root.transform, session, _ => true, _ => true);
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var buttons = new[]
                {
                    view.SongKillButton,
                    view.DecoyKillButton,
                    view.BringDingYueButton,
                    view.BeaconButton
                };
                var buttonLabels = new[]
                {
                    buttons[0].GetComponentInChildren<Text>(true),
                    buttons[1].GetComponentInChildren<Text>(true),
                    buttons[2].GetComponentInChildren<Text>(true),
                    buttons[3].GetComponentInChildren<Text>(true)
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 860f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Story.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 320f)));
                Assert.That(view.Story.fontSize, Is.EqualTo(36));
                Assert.That(view.Story.resizeTextMaxSize, Is.EqualTo(36));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(36));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(nextLabel.rectTransform.offsetMin, Is.EqualTo(new Vector2(6f, 1f)));
                Assert.That(nextLabel.rectTransform.offsetMax, Is.EqualTo(new Vector2(-6f, -1f)));
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(view.Pager.PageIndex, Is.EqualTo(0));
                view.Pager.RevealPage();

                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.PageText, 12, "Story body"),
                        (nextLabel, 9, "NextLabel")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc04-reef-resolution-portrait-reading" + suffix, 320, 800);

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 132f)));
                view.Pager.RevealPage();
                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.PageText, 12, "Story body"),
                        (nextLabel, 9, "NextLabel")
                    },
                    height: 568,
                    minButtonHeightPx: 43.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc04-reef-resolution-short-reading" + suffix, 320, 568);

                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));

                var body = view.Pager.PageText;
                int portraitPages = view.Pager.PageCount;
                Assert.That(portraitPages, Is.GreaterThan(1));
                string immutableCopy = view.Pager.FullText;
                for (int i = 0; i < portraitPages; i++)
                {
                    view.Pager.RevealPage();
                    Assert.That(view.Pager.PageIndex, Is.EqualTo(i));
                    var settings = body.GetGenerationSettings(body.rectTransform.rect.size);
                    settings.scaleFactor = 1f;
                    settings.resizeTextForBestFit = false;
                    Assert.That(body.text, Is.Not.Empty, "A page must not lose its body.");
                    Assert.That(new TextGenerator().GetPreferredHeight(body.text, settings),
                        Is.LessThanOrEqualTo(body.rectTransform.rect.height + 0.5f),
                        "Enlarged body must not overflow into the footer on page " + i + suffix);
                    if (!view.Pager.HasMorePages) break;
                    // The pager holds its choices with a CanvasGroup, not
                    // by deactivating their GameObjects. In EditMode the
                    // group keeps its interactable flag for other direct
                    // tests; no early choice may be visible or take a pointer.
                    Assert.That(view.Pager.ChoiceAlpha, Is.Zero,
                        "Enlarging the story must leave early choices invisible.");
                    foreach (var choice in buttons)
                    {
                        var group = choice.GetComponent<CanvasGroup>();
                        Assert.That(group, Is.Not.Null, choice.name);
                        Assert.That(group.alpha, Is.Zero, choice.name);
                        Assert.That(group.blocksRaycasts, Is.False, choice.name);
                    }
                    Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
                    view.Pager.NextButton.onClick.Invoke();
                }
                Assert.That(view.Pager.PageIndex, Is.EqualTo(portraitPages - 1));
                Assert.That(view.Pager.ChoiceAlpha, Is.EqualTo(1f));
                Assert.That(view.Pager.FullText, Is.EqualTo(immutableCopy));
                Assert.That(view.Pager.IsReading, Is.False);

                float previousBottom = view.Story.rectTransform.anchoredPosition.y -
                    view.Story.rectTransform.rect.height / 2f;
                for (int i = 0; i < buttons.Length; i++)
                {
                    var rect = (RectTransform)buttons[i].transform;
                    Assert.That(buttons[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                    Assert.That(buttonLabels[i].fontSize, Is.EqualTo(36));
                    Assert.That(buttonLabels[i].resizeTextMaxSize, Is.EqualTo(36));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                var labels = new[]
                {
                    (view.Heading, 8, "Heading"),
                    (buttonLabels[0], 12, "SongKill"),
                    (buttonLabels[1], 12, "DecoyKill"),
                    (buttonLabels[2], 12, "BringDingYue"),
                    (buttonLabels[3], 12, "Beacon")
                };
                AssertNativePortraitRender(canvas, buttons, labels);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc04-reef-resolution-portrait-choices" + suffix, 320, 800);
                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(session.IsResolved, Is.False);
                AssertNativePortraitRender(canvas, buttons, labels, height: 568, minButtonHeightPx: 43.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "rc04-reef-resolution-short-portrait-choices" + suffix, 320, 568);

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 286f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Story.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 89f)));
                Assert.That(view.Story.fontSize, Is.EqualTo(15));
                Assert.That(view.Story.resizeTextMaxSize, Is.EqualTo(15));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                Assert.That(nextLabel.rectTransform.offsetMin, Is.EqualTo(new Vector2(8f, 2f)));
                Assert.That(nextLabel.rectTransform.offsetMax, Is.EqualTo(new Vector2(-8f, -2f)));
                for (int i = 0; i < buttons.Length; i++)
                {
                    Assert.That(((RectTransform)buttons[i].transform).sizeDelta,
                        Is.EqualTo(new Vector2(426f, 40f)));
                    Assert.That(buttonLabels[i].fontSize, Is.EqualTo(14));
                    Assert.That(buttonLabels[i].resizeTextMaxSize, Is.EqualTo(14));
                }
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc04-reef-resolution-legacy-layout" + suffix, 960, 540);

                // Return to portrait and verify resolution choice delivers cleanly.
                view.LayoutForViewportAspect(320f / 800f);
                view.Pager.FinishAll();
                view.BeaconButton.onClick.Invoke();
                Assert.That(view.ResolutionDelivered, Is.True);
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
            int height = 800,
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
            var probeObject = new GameObject("RC04 resolution portrait canvas raycast", typeof(Camera));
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
                    (float)height / scaler.referenceResolution.y);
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
