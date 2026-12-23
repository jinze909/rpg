using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Bootstrap.EditorTests
{
    public sealed class RpgMapReconPulsePortraitTouchTargetTests
    {
        private const float MinTouchTargetPx = 44f;

        [Test]
        public void ReconPulseHudBar_NarrowPortraitTouchTargetIsAtLeast44Px_Chinese()
        {
            VerifyPortraitTouchTarget(RpgUiLocalization.Chinese, "zh");
        }

        [Test]
        public void ReconPulseHudBar_NarrowPortraitTouchTargetIsAtLeast44Px_English()
        {
            VerifyPortraitTouchTarget(RpgUiLocalization.English, "en");
        }

        private static void VerifyPortraitTouchTarget(string language, string suffix)
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("ReconPulsePortraitTouchTargetRoot");
            try
            {
                RpgUiLocalization.SetLanguage(language);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    var layoutMethod = typeof(RpgMapReconPulseHudBar).GetMethod(
                        "LayoutForBottomHud",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert.IsNotNull(layoutMethod, "LayoutForBottomHud method must exist.");
                    layoutMethod.Invoke(bar, new object[] { true });

                    Assert.IsTrue(bar.TryClickPulseScan(0f), "Pulse scan must trigger.");
                    Canvas.ForceUpdateCanvases();

                    var canvas = root.GetComponentInChildren<Canvas>(true);
                    Assert.IsNotNull(canvas, "Recon pulse canvas must exist.");
                    var panel = (RectTransform)canvas.transform.Find("ReconPulsePanel");
                    Assert.IsNotNull(panel, "ReconPulsePanel must exist.");
                    var scanButton = (RectTransform)panel.Find("PulseScanButton");
                    var banner = (RectTransform)panel.Find("BannerLabel");
                    var pings = (RectTransform)panel.Find("PingsLabel");
                    Assert.IsNotNull(scanButton);
                    Assert.IsNotNull(banner);
                    Assert.IsNotNull(pings);

                    var scaler = canvas.GetComponent<CanvasScaler>();
                    Assert.IsNotNull(scaler);

                    var viewports = new[]
                    {
                        new Vector2Int(320, 568),
                        new Vector2Int(320, 800),
                        new Vector2Int(390, 844),
                    };

                    foreach (Vector2Int viewport in viewports)
                    {
                        float scale = Mathf.Min(
                            viewport.x / scaler.referenceResolution.x,
                            viewport.y / scaler.referenceResolution.y);
                        Assert.IsTrue(!float.IsNaN(scale) && !float.IsInfinity(scale) && scale > 0f);

                        float buttonWidthPx = scanButton.rect.width * scale;
                        float buttonHeightPx = scanButton.rect.height * scale;
                        Assert.GreaterOrEqual(buttonWidthPx, MinTouchTargetPx,
                            $"PulseScanButton width at {viewport.x}x{viewport.y} ({language}) must be >= {MinTouchTargetPx}px.");
                        Assert.GreaterOrEqual(buttonHeightPx, MinTouchTargetPx,
                            $"PulseScanButton height at {viewport.x}x{viewport.y} ({language}) must be >= {MinTouchTargetPx}px.");

                        Assert.Less(scanButton.anchorMax.x, banner.anchorMin.x,
                            "Scan button must not overlap banner horizontally.");
                        Assert.Less(pings.offsetMax.y, scanButton.offsetMin.y,
                            "Pings text must sit strictly below scan button.");
                        Assert.LessOrEqual(panel.rect.width * scale, viewport.x + 0.01f,
                            $"Panel must fit horizontally at {viewport.x}x{viewport.y}.");
                        Assert.LessOrEqual((panel.anchoredPosition.y + panel.rect.height) * scale, viewport.y + 0.01f,
                            $"Panel must fit vertically at {viewport.x}x{viewport.y}.");
                    }

                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        CapturePortrait(canvas, 320, 568, "map-recon-pulse-actions-320x568-" + suffix);
                    }

                    // Switching back to desktop 16:9 restores compact desktop bar dimensions.
                    layoutMethod.Invoke(bar, new object[] { false });
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(460f, panel.sizeDelta.x, 0.01f);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CapturePortrait(Canvas canvas, int width, int height, string name)
        {
            var scaler = canvas.GetComponent<CanvasScaler>();
            RenderMode oldMode = canvas.renderMode;
            Camera oldCamera = canvas.worldCamera;
            float oldPlane = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool scalerEnabled = scaler.enabled;
            RenderTexture oldTarget = RenderTexture.active;

            var cameraObject = new GameObject("ReconTouchTargetCamera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 24);
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);

            try
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(
                    width / scaler.referenceResolution.x,
                    height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var panel = (RectTransform)canvas.transform.Find("ReconPulsePanel");
                var corners = new Vector3[4];
                panel.GetWorldCorners(corners);
                foreach (Vector3 corner in corners)
                {
                    Vector3 vp = camera.WorldToViewportPoint(corner);
                    Assert.That(vp.x, Is.InRange(-0.001f, 1.001f));
                    Assert.That(vp.y, Is.InRange(-0.001f, 1.001f));
                }

                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                frame.Apply();

                const string folder = "artifacts/p0/story";
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), frame.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldPlane;
                canvas.scaleFactor = oldScale;
                scaler.enabled = scalerEnabled;
                camera.targetTexture = null;
                RenderTexture.active = oldTarget;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(frame);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
