using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ReturnStoryLedgerViewLifecycleTests
    {
        private static ReturnStoryProgressSnapshot EmptySnapshot()
        {
            var values = new Dictionary<string, int>();
            Assert.That(ReturnStoryLedger.TryBuildSnapshot(
                k => values.TryGetValue(k, out int v) ? v : 0,
                out ReturnStoryProgressSnapshot snapshot), Is.True);
            return snapshot;
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksTabClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("Ledger view partial teardown tab");
            string previousLanguage = RpgUiLocalization.Language;
            ReturnStoryLedgerView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                int closedCalls = 0;
                view = new ReturnStoryLedgerView(root.transform, EmptySnapshot(), () => closedCalls++);

                var rosterTab = view.RosterTabButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => rosterTab.onClick.Invoke());
                Assert.That(view.ActiveTab, Is.EqualTo(ReturnStoryLedgerTab.MainStory));
                Assert.That(closedCalls, Is.EqualTo(0));
                Assert.That(view.Panel == null, Is.True);

                Assert.DoesNotThrow(() => view.UpdateSnapshot(EmptySnapshot()));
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
        public void PartialChildTeardownOnCloseClickDisposesViewWithoutInvokingOnClosed()
        {
            var root = new GameObject("Ledger view partial teardown close");
            ReturnStoryLedgerView view = null;
            try
            {
                int closedCalls = 0;
                view = new ReturnStoryLedgerView(root.transform, EmptySnapshot(), () => closedCalls++);

                var closeBtn = view.CloseButton;
                UnityEngine.Object.DestroyImmediate(view.Body.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => closeBtn.onClick.Invoke());
                Assert.That(closedCalls, Is.EqualTo(0));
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
            var root = new GameObject("Ledger view invalid aspects");
            ReturnStoryLedgerView view = null;
            try
            {
                view = new ReturnStoryLedgerView(root.transform, EmptySnapshot());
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
        public void InvalidTabEnumIsIgnoredAndReentrantCloseClickFiresOnce()
        {
            var root = new GameObject("Ledger view invalid tab and close");
            ReturnStoryLedgerView view = null;
            try
            {
                int closedCalls = 0;
                view = new ReturnStoryLedgerView(root.transform, EmptySnapshot(), () =>
                {
                    closedCalls++;
                    Assert.That(view.IsDisposed, Is.True);
                    view.CloseButton.onClick.Invoke();
                });

                view.SelectTab((ReturnStoryLedgerTab)99);
                Assert.That(view.ActiveTab, Is.EqualTo(ReturnStoryLedgerTab.MainStory));

                view.CloseButton.onClick.Invoke();
                Assert.That(closedCalls, Is.EqualTo(1));
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitLedgerKeepsTabsAndCloseReadableInEnglish()
        {
            AssertPortraitLedgerLayout(chinese: false);
        }

        [Test]
        public void PortraitLedgerKeepsTabsAndCloseReadableInChinese()
        {
            AssertPortraitLedgerLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("Ledger view missing border on resize");
            ReturnStoryLedgerView view = null;
            try
            {
                view = new ReturnStoryLedgerView(root.transform, EmptySnapshot());
                Transform border = view.Panel.Find("Return story ledger border");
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

        private static void AssertPortraitLedgerLayout(bool chinese)
        {
            var root = new GameObject("Return ledger portrait regression");
            string previousLanguage = RpgUiLocalization.Language;
            ReturnStoryLedgerView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                int closedCalls = 0;
                view = new ReturnStoryLedgerView(root.transform, EmptySnapshot(), () => closedCalls++);
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var buttons = new[]
                {
                    view.MainTabButton,
                    view.RosterTabButton,
                    view.RegionalTabButton,
                    view.CloseButton
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1024f)));
                Assert.That(((RectTransform)view.MainTabButton.transform).sizeDelta.y, Is.EqualTo(136f));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Body.fontSize, Is.EqualTo(27));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(27));

                var headingRect = view.Heading.rectTransform;
                var bodyRect = view.Body.rectTransform;
                Assert.That(bodyRect.anchoredPosition.y + bodyRect.rect.height / 2f,
                    Is.LessThan(headingRect.anchoredPosition.y - headingRect.rect.height / 2f));

                float lowerEdge = bodyRect.anchoredPosition.y - bodyRect.rect.height / 2f;
                foreach (Button button in buttons)
                {
                    var rect = (RectTransform)button.transform;
                    var label = button.GetComponentInChildren<Text>();
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f), button.name);
                    Assert.That(rect.anchoredPosition.x, Is.Zero, button.name);
                    Assert.That(label.fontSize, Is.EqualTo(28), button.name);
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(28), button.name);
                    Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f,
                        Is.LessThan(lowerEdge), button.name);
                    lowerEdge = rect.anchoredPosition.y - rect.rect.height / 2f;
                }

                AssertNativePortraitEdgesAndText(canvas, view, buttons);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "return-ledger-portrait-main" + suffix, 320, 800);

                view.RosterTabButton.onClick.Invoke();
                Assert.That(view.ActiveTab, Is.EqualTo(ReturnStoryLedgerTab.RosterCases));
                Assert.That(view.RosterTabButton.interactable, Is.False);
                Assert.That(view.MainTabButton.interactable, Is.True);
                AssertNativePortraitEdgesAndText(canvas, view, buttons);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "return-ledger-portrait-roster" + suffix, 320, 800);

                view.RegionalTabButton.onClick.Invoke();
                Assert.That(view.ActiveTab, Is.EqualTo(ReturnStoryLedgerTab.RegionalTales));
                Assert.That(view.RegionalTabButton.interactable, Is.False);
                AssertNativePortraitEdgesAndText(canvas, view, buttons);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "return-ledger-portrait-regional" + suffix, 320, 800);

                // Restore 16:9 legacy geometry and verify all exact legacy metrics and Best Fit caps.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Body.fontSize, Is.EqualTo(14));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(((RectTransform)view.MainTabButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(272f, 36f)));
                Assert.That(((RectTransform)view.CloseButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(180f, 28f)));
                var mainLabel = view.MainTabButton.GetComponentInChildren<Text>();
                var closeLabel = view.CloseButton.GetComponentInChildren<Text>();
                Assert.That(mainLabel.fontSize, Is.EqualTo(13));
                Assert.That(mainLabel.resizeTextMaxSize, Is.EqualTo(13));
                Assert.That(closeLabel.fontSize, Is.EqualTo(12));
                Assert.That(closeLabel.resizeTextMaxSize, Is.EqualTo(12));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "return-ledger-legacy-layout" + suffix, 320, 800);

                // Return to portrait and verify CloseButton still fires once and disposes.
                view.LayoutForViewportAspect(320f / 800f);
                view.CloseButton.onClick.Invoke();
                Assert.That(closedCalls, Is.EqualTo(1));
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitEdgesAndText(
            Canvas canvas, ReturnStoryLedgerView view, Button[] controls)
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
            var probeObject = new GameObject("Return ledger 320x800 canvas raycast", typeof(Camera));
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

                AssertRenderedBestFitUnclipped(view.Heading, minRenderedPx: 9, "heading");
                AssertRenderedBestFitUnclipped(view.Body, minRenderedPx: 8, "body");

                var corners = new Vector3[4];
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    AssertRenderedBestFitUnclipped(
                        button.GetComponentInChildren<Text>(), minRenderedPx: 8, button.name);
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 800f &&
                        high.y - low.y >= 43.5f, Is.True, button.name + " must fit the evidence viewport at >= 44px.");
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

        private static void AssertRenderedBestFitUnclipped(Text label, int minRenderedPx, string context)
        {
            var actual = label.cachedTextGenerator;
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            int renderedFontPx = actual.fontSizeUsedForBestFit;
            Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx), context);
            settings.resizeTextForBestFit = false;
            settings.fontSize = Mathf.RoundToInt(renderedFontPx / settings.scaleFactor);
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var unclipped = new TextGenerator())
            {
                Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, context);
                Assert.That(actual.characterCountVisible, Is.GreaterThan(0), context);
                Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible), context);
            }
        }
    }
}
