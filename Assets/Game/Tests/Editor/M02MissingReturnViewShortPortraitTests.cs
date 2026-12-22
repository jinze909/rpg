using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02MissingReturnViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitKeepsMissingReturnControlsAt44PxFloorInChinese()
        {
            AssertShortPortraitMissingReturn(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitKeepsMissingReturnControlsAt44PxFloorInEnglish()
        {
            AssertShortPortraitMissingReturn(RpgUiLocalization.English, "-en");
        }

        private static void AssertShortPortraitMissingReturn(string language, string suffix)
        {
            var root = new GameObject("M02 missing-return short portrait" + suffix);
            string savedLanguage = RpgUiLocalization.Language;
            M02MissingReturnView cardView = null;
            M02MissingReturnView hallView = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);

                // Card mode (onLocation: false) with both Request and Stamp buttons active.
                cardView = new M02MissingReturnView(
                    root.transform,
                    M01PensionChoice.RequestMissingReturnReview,
                    M02BridgeEvidence.WarReportDraft,
                    assistanceAccepted: false,
                    _ => { });
                Canvas cardCanvas = cardView.AuthoredPanel.GetComponentInParent<Canvas>();
                cardView.LayoutForViewportAspect(320f / 568f);

                Assert.That(cardView.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(((RectTransform)cardView.RequestButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(((RectTransform)cardView.LeaveButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                AssertNativeShortPortraitTarget(root, cardCanvas, cardView.RequestButton);
                AssertNativeShortPortraitTarget(root, cardCanvas, cardView.LeaveButton);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    cardCanvas, "m02-missing-return-short-card" + suffix, 320, 568);

                // Request unlocks Stamp; verify Stamp and Leave both meet the 44 px floor.
                cardView.RequestButton.onClick.Invoke();
                Assert.That(cardView.StampButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(((RectTransform)cardView.StampButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                AssertNativeShortPortraitTarget(root, cardCanvas, cardView.StampButton);

                // Round-trip 320x568 <-> 320x800 restores tall portrait and returns cleanly.
                cardView.LayoutForViewportAspect(320f / 800f);
                Assert.That(cardView.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1800f)));
                Assert.That(((RectTransform)cardView.StampButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 104f)));
                Assert.That(((RectTransform)cardView.LeaveButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 104f)));

                cardView.LayoutForViewportAspect(320f / 568f);
                Assert.That(cardView.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(((RectTransform)cardView.StampButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(((RectTransform)cardView.LeaveButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));

                cardView.Dispose();
                cardView = null;

                // On-location front-hall mode (onLocation: true) on 320x568.
                hallView = new M02MissingReturnView(
                    root.transform,
                    M01PensionChoice.RequestMissingReturnReview,
                    M02BridgeEvidence.WarReportDraft,
                    assistanceAccepted: false,
                    _ => { },
                    onLocation: true);
                Canvas hallCanvas = hallView.AuthoredPanel.GetComponentInParent<Canvas>();
                hallView.LayoutForViewportAspect(320f / 568f);

                Assert.That(((RectTransform)hallView.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(((RectTransform)hallView.LeaveButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));

                if (hallView.Pager.IsReading)
                {
                    AssertNativeShortPortraitTargetsNonOverlapping(
                        root, hallCanvas, hallView.Pager.NextButton, hallView.LeaveButton);
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        hallCanvas, "m02-missing-return-short-hall-reading" + suffix, 320, 568);
                    hallView.Pager.FinishAll();
                }

                Assert.That(hallView.RequestButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(((RectTransform)hallView.RequestButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                AssertNativeShortPortraitTarget(root, hallCanvas, hallView.RequestButton);
                AssertNativeShortPortraitTarget(root, hallCanvas, hallView.LeaveButton);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    hallCanvas, "m02-missing-return-short-hall-choices" + suffix, 320, 568);

                // Round-trip 320x568 <-> 320x800 preserves finished pager and restores tall portrait sizes.
                hallView.LayoutForViewportAspect(320f / 800f);
                Assert.That(hallView.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)hallView.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(124f, 36f)));
                Assert.That(((RectTransform)hallView.RequestButton.transform).sizeDelta,
                    Is.EqualTo(RpgUiTheme.ChoiceSize));
                Assert.That(((RectTransform)hallView.LeaveButton.transform).sizeDelta,
                    Is.EqualTo(RpgUiTheme.DialogueAdvanceSize));

                hallView.LayoutForViewportAspect(320f / 568f);
                Assert.That(hallView.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)hallView.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(((RectTransform)hallView.RequestButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(((RectTransform)hallView.LeaveButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
            }
            finally
            {
                cardView?.Dispose();
                hallView?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativeShortPortraitTargetsNonOverlapping(
            GameObject root, Canvas canvas, params Button[] buttons)
        {
            foreach (Button button in buttons)
                AssertNativeShortPortraitTarget(root, canvas, button);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ||
                buttons.Length < 2)
                return;
            var corners = new Vector3[4];
            var rects = new List<(string name, Rect rect)>(buttons.Length);
            foreach (Button button in buttons)
            {
                ((RectTransform)button.transform).GetWorldCorners(corners);
                var rect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                foreach (var prev in rects)
                    Assert.That(rect.Overlaps(prev.rect), Is.False,
                        button.name + " must not overlap " + prev.name + " on 320x568.");
                rects.Add((button.name, rect));
            }
        }

        private static void AssertNativeShortPortraitTarget(GameObject root, Canvas canvas, Button button)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var eventSystem = EventSystem.current ?? root.AddComponent<EventSystem>();
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("M02 missing-return 320x568 raycast", typeof(Camera));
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

                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                    high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                    Is.True, button.name + " must fit 320x568 and reach 44 px floor.");

                var hits = new List<RaycastResult>();
                var data = new PointerEventData(eventSystem)
                    { button = PointerEventData.InputButton.Left };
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
