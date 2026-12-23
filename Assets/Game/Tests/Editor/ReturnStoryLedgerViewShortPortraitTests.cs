using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ReturnStoryLedgerViewShortPortraitTests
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
        public void ShortPortraitKeepsLedgerButtonsAt44PxFloorInChinese()
        {
            AssertShortPortraitLayout(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitKeepsLedgerButtonsAt44PxFloorInEnglish()
        {
            AssertShortPortraitLayout(RpgUiLocalization.English, "-en");
        }

        private static void AssertShortPortraitLayout(string language, string suffix)
        {
            var root = new GameObject("Return ledger short portrait" + suffix);
            string previousLanguage = RpgUiLocalization.Language;
            ReturnStoryLedgerView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                int closedCalls = 0;
                int departedCalls = 0;
                view = new ReturnStoryLedgerView(root.transform, EmptySnapshot(), () => closedCalls++);
                Canvas canvas = view.Body.GetComponentInParent<Canvas>();

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1024f)));

                Button[] baseButtons =
                {
                    view.MainTabButton,
                    view.RosterTabButton,
                    view.RegionalTabButton,
                    view.CloseButton
                };
                foreach (Button button in baseButtons)
                    Assert.That(((RectTransform)button.transform).sizeDelta.y, Is.EqualTo(136f), button.name);
                AssertNativeShortPortraitRender(root, canvas, view, baseButtons);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "return-ledger-short-main" + suffix, 320, 568);

                // Offer departure action and verify side-by-side footer buttons remain >= 44px and non-overlapping.
                view.OfferDeparture(night: false, () => departedCalls++);
                view.RosterTabButton.onClick.Invoke();
                Assert.That(view.ActiveTab, Is.EqualTo(ReturnStoryLedgerTab.RosterCases));
                Button[] withDepartureButtons =
                {
                    view.MainTabButton,
                    view.RosterTabButton,
                    view.RegionalTabButton,
                    view.DepartureButton,
                    view.CloseButton
                };
                foreach (Button button in withDepartureButtons)
                    Assert.That(((RectTransform)button.transform).sizeDelta.y, Is.EqualTo(136f), button.name);
                AssertNativeShortPortraitRender(root, canvas, view, withDepartureButtons);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "return-ledger-short-departure" + suffix, 320, 568);

                // Switching 320x568 <-> 320x800 <-> 390x844 preserves active tab and >=44px touch targets.
                foreach (float aspect in new[] { 320f / 800f, 390f / 844f })
                {
                    view.LayoutForViewportAspect(aspect);
                    Assert.That(view.ActiveTab, Is.EqualTo(ReturnStoryLedgerTab.RosterCases));
                    Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1024f)));
                    Assert.That(((RectTransform)view.MainTabButton.transform).sizeDelta.y, Is.EqualTo(136f));
                    Assert.That(((RectTransform)view.DepartureButton.transform).sizeDelta,
                        Is.EqualTo(new Vector2(404f, 136f)));
                }

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.ActiveTab, Is.EqualTo(ReturnStoryLedgerTab.RosterCases));
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1024f)));
                Assert.That(((RectTransform)view.DepartureButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(404f, 136f)));

                view.DepartureButton.onClick.Invoke();
                Assert.That(departedCalls, Is.EqualTo(1));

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

        private static void AssertNativeShortPortraitRender(
            GameObject root, Canvas canvas, ReturnStoryLedgerView view, Button[] controls)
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
            var probeObject = new GameObject("Return ledger 320x568 canvas raycast", typeof(Camera));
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

                AssertRenderedBestFitUnclipped(view.Heading, minRenderedPx: 9, "heading");
                AssertRenderedBestFitUnclipped(view.Body, minRenderedPx: 8, "body");

                var corners = new Vector3[4];
                var screenRects = new List<Rect>(controls.Length);
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current ?? root.AddComponent<EventSystem>())
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    AssertRenderedBestFitUnclipped(
                        button.GetComponentInChildren<Text>(), minRenderedPx: 8, button.name);
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                        high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                        Is.True, button.name + " must fit 320x568 and reach 44 px touch target floor.");
                    var rect = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
                    foreach (var other in screenRects)
                        Assert.That(rect.Overlaps(other), Is.False, button.name + " must not overlap another button.");
                    screenRects.Add(rect);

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
