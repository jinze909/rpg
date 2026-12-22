using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ST02RiverLanternsViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void AdvanceToOldLockRescue(ST02RiverLanternsView view)
        {
            view.InspectXieZhiBoatButton.onClick.Invoke();
            view.InspectWenShengBoatButton.onClick.Invoke();
            view.GatherDockFeedbackButton.onClick.Invoke();
            view.PublishToBothButton.onClick.Invoke();
            view.JointBidButton.onClick.Invoke();
        }

        private static void AssertLockedAndHiddenClicksIgnored(
            ST02RiverLanternsView view, CanvasGroup group, Dictionary<string, int> values)
        {
            var session = view.Session;
            var stage = session.Stage;
            var inspections = session.Inspections;
            bool relayed = session.OriginalWordsRelayed;
            bool feedback = session.DockFeedbackGathered;
            var disclosure = session.TrialDisclosure;
            var bid = session.BidMode;
            var rescue = session.LockRescue;
            Action clickBoth = () =>
            {
                view.InspectXieZhiBoatButton.onClick.Invoke();
                view.InspectWenShengBoatButton.onClick.Invoke();
            };
            Action assertUnchanged = () =>
            {
                Assert.That(session.Stage, Is.EqualTo(stage));
                Assert.That(session.Inspections, Is.EqualTo(inspections));
                Assert.That(session.OriginalWordsRelayed, Is.EqualTo(relayed));
                Assert.That(session.DockFeedbackGathered, Is.EqualTo(feedback));
                Assert.That(session.TrialDisclosure, Is.EqualTo(disclosure));
                Assert.That(session.BidMode, Is.EqualTo(bid));
                Assert.That(session.LockRescue, Is.EqualTo(rescue));
                Assert.That(values, Is.Empty);
            };
            group.interactable = false;
            clickBoth();
            assertUnchanged();
            group.interactable = true;
            view.Panel.gameObject.SetActive(false);
            clickBoth();
            assertUnchanged();
            view.Panel.gameObject.SetActive(true);
        }

        [Test]
        public void EffectiveInputLockPreservesPrivateTrialIndependentBidAndExplicitRescue()
        {
            var root = new GameObject("ST02 effective input lock");
            var values = new Dictionary<string, int>();
            ST02RiverLanternsView view = null;
            try
            {
                var session = new ST02RiverLanternsSession();
                int submissions = 0;
                view = new ST02RiverLanternsView(root.transform, session, method =>
                {
                    submissions++;
                    Assert.That(session.TryResolveOldLockAndCommit(
                        method, Reader(values), (k, v) => values[k] = v), Is.True);
                });
                var group = root.AddComponent<CanvasGroup>();

                AssertLockedAndHiddenClicksIgnored(view, group, values);
                view.InspectXieZhiBoatButton.onClick.Invoke();
                AssertLockedAndHiddenClicksIgnored(view, group, values);
                view.InspectWenShengBoatButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(ST02Stage.DockTrialAndFeedback));

                AssertLockedAndHiddenClicksIgnored(view, group, values);
                view.RelayOriginalWordsButton.onClick.Invoke();
                AssertLockedAndHiddenClicksIgnored(view, group, values);
                view.GatherDockFeedbackButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(ST02Stage.TrialDisclosureChoice));

                AssertLockedAndHiddenClicksIgnored(view, group, values);
                view.ReturnPrivatelyButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(ST02Stage.BiddingDecision));

                AssertLockedAndHiddenClicksIgnored(view, group, values);
                view.IndependentBidButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(ST02Stage.OldLockRescue));

                AssertLockedAndHiddenClicksIgnored(view, group, values);
                Assert.That(submissions, Is.Zero);
                Assert.That(view.DismantleLanternButton.IsInteractable(), Is.True);
                view.DismantleLanternButton.onClick.Invoke();
                view.BraceHullStressButton.onClick.Invoke();

                Assert.That(submissions, Is.EqualTo(1));
                Assert.That(session.IsCompleted, Is.True);
                Assert.That(ST02RiverLanternsFacts.TryRead(Reader(values),
                    out ST02RiverLanternsRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Inspections, Is.EqualTo(ST02InspectionFlags.All));
                Assert.That(saved.Value.OriginalWordsRelayed, Is.True);
                Assert.That(saved.Value.DockFeedbackGathered, Is.True);
                Assert.That(saved.Value.TrialDisclosure, Is.EqualTo(ST02TrialDisclosure.ReturnPrivatelyToEach));
                Assert.That(saved.Value.BidMode, Is.EqualTo(ST02BidMode.IndependentWithSubcontract));
                Assert.That(saved.Value.LockRescue, Is.EqualTo(ST02LockRescueMethod.DismantleLanternFrame));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("ST02 view partial teardown");
            string previousLanguage = RpgUiLocalization.Language;
            ST02RiverLanternsView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new ST02RiverLanternsSession();
                int calls = 0;
                view = new ST02RiverLanternsView(root.transform, session, _ => calls++);

                var inspectBtn = view.InspectXieZhiBoatButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => inspectBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
                Assert.That(session.Inspections, Is.EqualTo(ST02InspectionFlags.None));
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
            var root = new GameObject("ST02 view invalid aspects");
            ST02RiverLanternsView view = null;
            try
            {
                var session = new ST02RiverLanternsSession();
                view = new ST02RiverLanternsView(root.transform, session, _ => { });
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
        public void ReentrantRescueSubmitClickIsIgnoredDuringSubmissionCallback()
        {
            var root = new GameObject("ST02 view reentrant submit");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ST02RiverLanternsView view = null;
            try
            {
                var session = new ST02RiverLanternsSession();
                int invocations = 0;
                view = new ST02RiverLanternsView(root.transform, session, method =>
                {
                    invocations++;
                    Assert.That(view.BraceHullStressButton.interactable, Is.False);
                    view.BraceHullStressButton.onClick.Invoke();
                    Assert.That(session.TryResolveOldLockAndCommit(method, read, write), Is.True);
                });

                AdvanceToOldLockRescue(view);
                view.BraceHullStressButton.onClick.Invoke();

                Assert.That(invocations, Is.EqualTo(1));
                Assert.That(session.IsCompleted, Is.True);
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
            var root = new GameObject("ST02 view dispose in callback");
            ST02RiverLanternsView view = null;
            try
            {
                var session = new ST02RiverLanternsSession();
                view = new ST02RiverLanternsView(root.transform, session, _ =>
                {
                    view.Dispose();
                    throw new InvalidOperationException("Simulated ST02 teardown during submit");
                });

                AdvanceToOldLockRescue(view);
                Assert.Throws<InvalidOperationException>(() => view.DismantleLanternButton.onClick.Invoke());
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
        public void PortraitRiverLanternsStacksChoicesAndReadingCleanlyInEnglish()
        {
            AssertPortraitRiverLanternsLayout(chinese: false);
        }

        [Test]
        public void PortraitRiverLanternsStacksChoicesAndReadingCleanlyInChinese()
        {
            AssertPortraitRiverLanternsLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("ST02 river lanterns missing border on resize");
            ST02RiverLanternsView view = null;
            try
            {
                var session = new ST02RiverLanternsSession();
                view = new ST02RiverLanternsView(root.transform, session, _ => { });
                Transform border = view.Panel.Find("ST02 river lanterns border");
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

        private static void AssertPortraitRiverLanternsLayout(bool chinese)
        {
            var root = new GameObject("ST02 river lanterns portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            ST02RiverLanternsView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = new ST02RiverLanternsSession();
                view = new ST02RiverLanternsView(root.transform, session, _ => { });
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
                    new[] { (view.Heading, 8), (nextText, 9) });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st02-lanterns-portrait-reading" + suffix, 320, 800);

                string readingFullText = view.Pager.FullText;
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                Assert.That(view.Pager.FullText, Is.EqualTo(readingFullText));

                view.Pager.FinishAll();
                var choices = new[]
                {
                    view.InspectXieZhiBoatButton,
                    view.InspectWenShengBoatButton
                };
                var choiceLabels = new (Text label, int minRenderedPx)[choices.Length + 1];
                choiceLabels[0] = (view.Heading, 8);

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
                AssertNativePortraitRender(canvas, choices, choiceLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st02-lanterns-portrait-choices" + suffix, 320, 800);

                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15));
                Assert.That(((RectTransform)choices[0].transform).sizeDelta, Is.EqualTo(new Vector2(272f, 38f)));
                var firstChoiceLabel = choices[0].GetComponentInChildren<Text>();
                Assert.That(firstChoiceLabel.fontSize, Is.EqualTo(13));
                Assert.That(firstChoiceLabel.resizeTextMaxSize, Is.EqualTo(13));
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextText.fontSize, Is.EqualTo(14));
                Assert.That(nextText.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextText.resizeTextForBestFit, Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st02-lanterns-legacy-layout" + suffix, 960, 540);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChineseOldLockRescueChoicesFitShortPortrait()
        {
            AssertOldLockRescueChoicesFitShortPortrait(true);
        }

        [Test]
        public void EnglishOldLockRescueChoicesFitShortPortrait()
        {
            AssertOldLockRescueChoicesFitShortPortrait(false);
        }

        private static void AssertOldLockRescueChoicesFitShortPortrait(bool chinese)
        {
            var root = new GameObject("ST02 short portrait old lock rescue");
            string savedLanguage = RpgUiLocalization.Language;
            ST02RiverLanternsView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = new ST02RiverLanternsSession();
                var values = new Dictionary<string, int>();
                var submitted = new List<ST02LockRescueMethod>();
                view = new ST02RiverLanternsView(root.transform, session, method =>
                {
                    submitted.Add(method);
                    Assert.That(session.TryResolveOldLockAndCommit(
                        method, Reader(values), (key, value) => values[key] = value), Is.True);
                });
                view.LayoutForViewportAspect(320f / 568f);
                AdvanceToOldLockRescue(view);
                view.Pager.FinishAll();
                Assert.That(session.Stage, Is.EqualTo(ST02Stage.OldLockRescue));
                Assert.That(submitted, Is.Empty);
                Assert.That(values, Is.Empty);
                Button[] choices = { view.BraceHullStressButton, view.DismantleLanternButton };
                foreach (Button choice in choices)
                {
                    Assert.That(choice.IsInteractable(), Is.True);
                    Assert.That(((RectTransform)choice.transform).rect.height, Is.EqualTo(132f));
                }
                Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                string suffix = chinese ? "zh" : "en";
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st02-old-lock-" + suffix + "-320x568",
                    320, 568);
                AssertNativePortraitRender(canvas, choices, new[]
                {
                    (view.Heading, 8),
                    (choices[0].GetComponentInChildren<Text>(), 8),
                    (choices[1].GetComponentInChildren<Text>(), 8)
                }, 568, 43.9f, true);
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    Assert.That(submitted, Is.EqualTo(new[] { ST02LockRescueMethod.DismantleLanternFrame }));
                    Assert.That(session.IsCompleted, Is.True);
                }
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
            float minHitHeight = 23.5f, bool fireLastLowerEdge = false)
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
            var probeObject = new GameObject("ST02 river lanterns portrait raycast", typeof(Camera));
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
                        high.y - low.y >= minHitHeight, Is.True,
                        button.name + " must fit the evidence viewport and meet its touch floor.");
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
                if (fireLastLowerEdge)
                {
                    var last = controls[controls.Length - 1];
                    ((RectTransform)last.transform).GetWorldCorners(corners);
                    Vector2 lo = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 hi = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    data.position = new Vector2((lo.x + hi.x) * 0.5f, lo.y + 1f);
                    hits.Clear();
                    raycaster.Raycast(data, hits);
                    Assert.That(hits, Is.Not.Empty, last.name);
                    Assert.That(ExecuteEvents.ExecuteHierarchy(
                        hits[0].gameObject, data, ExecuteEvents.pointerClickHandler), Is.SameAs(last.gameObject));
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
