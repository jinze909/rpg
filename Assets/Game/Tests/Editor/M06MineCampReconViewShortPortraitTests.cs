using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M06MineCampReconViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitLayoutKeepsPagerAndConfirmAtPhoneTouchFloorInChinese()
        {
            VerifyShortPortraitLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void ShortPortraitLayoutKeepsPagerAndConfirmAtPhoneTouchFloorInEnglish()
        {
            VerifyShortPortraitLayout(RpgUiLocalization.English);
        }

        private static void VerifyShortPortraitLayout(string language)
        {
            string savedLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M06 mine camp recon short portrait");
            M06MineCampReconView view = null;
            int callbacks = 0;
            M06MineCampLead recorded = default;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M06MineCampReconView(root.transform, M06MineCampLead.GuardPatrol, lead =>
                {
                    callbacks++;
                    recorded = lead;
                });
                var canvas = root.GetComponentInChildren<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 780f)));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(((RectTransform)view.ConfirmButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(842f, 136f)));

                if (view.Pager.NextButton.gameObject.activeInHierarchy)
                {
                    AssertNativeShortPortraitControl(root, canvas, view.Pager.NextButton);
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "m06-recon-short-reading" + suffix, 320, 568);
                }

                if (view.Pager.IsReading)
                {
                    view.Pager.FinishAll();
                    view.Pager.RevealPage();
                }

                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.ConfirmButton.gameObject.activeInHierarchy, Is.True);
                AssertNativeShortPortraitControl(root, canvas, view.ConfirmButton);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m06-recon-short-confirm" + suffix, 320, 568);

                // Switching 320x568 <-> 320x800 preserves finished pager state and tall-portrait metrics.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(144f, 76f)));
                Assert.That(((RectTransform)view.ConfirmButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(842f, 72f)));

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(((RectTransform)view.ConfirmButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(842f, 136f)));

                view.ConfirmButton.onClick.Invoke();
                Assert.That(callbacks, Is.EqualTo(1));
                Assert.That(recorded, Is.EqualTo(M06MineCampLead.GuardPatrol));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativeShortPortraitControl(GameObject root, Canvas canvas, Button button)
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
            var probeObject = new GameObject("M06 recon 320x568 raycast", typeof(Camera));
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
                    Is.True, button.name + " must fit 320x568 and reach 44 px touch target floor.");

                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current ?? root.AddComponent<EventSystem>())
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
