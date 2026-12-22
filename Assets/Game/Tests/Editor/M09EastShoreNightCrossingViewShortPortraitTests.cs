using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M09EastShoreNightCrossingViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitLayoutKeepsAllControlsAtPhoneTouchFloorInChinese()
        {
            VerifyShortPortraitLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void ShortPortraitLayoutKeepsAllControlsAtPhoneTouchFloorInEnglish()
        {
            VerifyShortPortraitLayout(RpgUiLocalization.English);
        }

        private static void VerifyShortPortraitLayout(string language)
        {
            string savedLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M09 east shore night short portrait");
            M09EastShoreNightCrossingView view = null;
            int completions = 0;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = new M09EastShoreNightCrossingSession(3);
                view = new M09EastShoreNightCrossingView(
                    root.transform, session, 2, _ => true, _ => completions++, shenLiPresentAtJetty: true);
                var canvas = root.GetComponentInChildren<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 980f)));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));

                // Step to JettyRollCall where all 3 choice buttons are active.
                FinishReading(view);
                view.ListenOrProceedButton.onClick.Invoke();
                FinishReading(view);
                view.ListenOrProceedButton.onClick.Invoke();
                FinishReading(view);
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.JettyRollCall));

                if (view.Pager.IsReading)
                {
                    AssertNativeShortPortraitControls(canvas, new[] { view.Pager.NextButton });
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "m09-east-shore-short-reading" + suffix, 320, 568);
                    FinishReading(view);
                }

                AssertNativeShortPortraitControls(canvas, new[]
                {
                    view.ListenOrProceedButton,
                    view.RiskOrRefuseButton,
                    view.DeferButton
                });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m09-east-shore-short-rollcall" + suffix, 320, 568);

                // Switch 320x568 <-> 320x800 preserving finished pager state and tall-portrait metrics.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)view.ListenOrProceedButton.transform).sizeDelta.y,
                    Is.EqualTo(72f));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(124f, 38f)));
                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)view.ListenOrProceedButton.transform).sizeDelta.y,
                    Is.EqualTo(136f));

                // Complete boarding and verify FinishButton at 320x568.
                view.ListenOrProceedButton.onClick.Invoke();
                FinishReading(view);
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.Completed));
                FinishReading(view);
                AssertNativeShortPortraitControls(canvas, new[] { view.FinishButton });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m09-east-shore-short-finish" + suffix, 320, 568);

                view.FinishButton.onClick.Invoke();
                Assert.That(completions, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void FinishReading(M09EastShoreNightCrossingView view)
        {
            if (view.Pager != null && view.Pager.IsReading)
            {
                view.Pager.FinishAll();
                view.Pager.RevealPage();
            }
        }

        private static void AssertNativeShortPortraitControls(Canvas canvas, Button[] controls)
        {
            foreach (var button in controls)
            {
                var rect = (RectTransform)button.transform;
                Assert.That(rect.sizeDelta.y, Is.EqualTo(136f), button.name);
                Assert.That(rect.sizeDelta.x, Is.GreaterThanOrEqualTo(136f), button.name);
            }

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
            var probeObject = new GameObject("M09 east shore 320x568 raycast", typeof(Camera));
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
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                        high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                        Is.True, button.name + " must fit 320x568 and reach 44 px touch target floor.");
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
    }
}
