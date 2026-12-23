using System.IO;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Bootstrap.EditorTests
{
    public sealed class RpgMapFieldSupplyHotbarPortraitTouchTargetTests
    {
        private const float MinTouchTargetPx = 44f;

        [Test]
        public void FieldSupplyHotbar_NarrowPortraitSlotsAreAtLeast44Px_Chinese()
        {
            VerifyPortraitTouchTargets(RpgUiLocalization.Chinese, "zh");
        }

        [Test]
        public void FieldSupplyHotbar_NarrowPortraitSlotsAreAtLeast44Px_English()
        {
            VerifyPortraitTouchTargets(RpgUiLocalization.English, "en");
        }

        private static void VerifyPortraitTouchTargets(string language, string suffix)
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("FieldSupplyPortraitTouchTargetRoot");
            try
            {
                RpgUiLocalization.SetLanguage(language);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(200);
                    Assert.That(
                        boot.Driver.Facade.BountyAndSupply.TryPurchaseSupply("lamp_oil", 1),
                        Is.EqualTo(RpgCampSupplyPurchaseStatus.Succeeded));
                    hud.Refresh(10f);

                    var canvas = root.GetComponentInChildren<Canvas>(true);
                    Assert.IsNotNull(canvas);
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    Assert.IsNotNull(scaler);
                    var panel = (RectTransform)canvas.transform.Find("SupplyHotbarPanel");
                    Assert.IsNotNull(panel);
                    Button[] buttons = panel.GetComponentsInChildren<Button>(true);
                    Assert.That(buttons, Has.Length.EqualTo(6));

                    var viewports = new[]
                    {
                        new Vector2Int(320, 568),
                        new Vector2Int(320, 800),
                        new Vector2Int(390, 844),
                    };

                    foreach (Vector2Int viewport in viewports)
                    {
                        float aspect = (float)viewport.x / viewport.y;
                        hud.LayoutForViewportAspect(aspect);
                        Canvas.ForceUpdateCanvases();

                        float scale = Mathf.Min(
                            viewport.x / scaler.referenceResolution.x,
                            viewport.y / scaler.referenceResolution.y);
                        Assert.IsTrue(!float.IsNaN(scale) && !float.IsInfinity(scale) && scale > 0f);

                        Assert.LessOrEqual(panel.rect.width * scale, viewport.x + 0.01f,
                            $"SupplyHotbarPanel must fit horizontally at {viewport.x}x{viewport.y}.");
                        Assert.LessOrEqual((panel.anchoredPosition.y + panel.rect.height) * scale, viewport.y + 0.01f,
                            $"SupplyHotbarPanel must fit vertically at {viewport.x}x{viewport.y}.");

                        for (int i = 0; i < buttons.Length; i++)
                        {
                            var rect = (RectTransform)buttons[i].transform;
                            float widthPx = rect.rect.width * scale;
                            float heightPx = rect.rect.height * scale;
                            Assert.GreaterOrEqual(widthPx, MinTouchTargetPx,
                                $"{buttons[i].name} width at {viewport.x}x{viewport.y} ({language}) must be >= {MinTouchTargetPx}px.");
                            Assert.GreaterOrEqual(heightPx, MinTouchTargetPx,
                                $"{buttons[i].name} height at {viewport.x}x{viewport.y} ({language}) must be >= {MinTouchTargetPx}px.");
                        }

                        // Verify row 1 and row 2 do not overlap vertically.
                        for (int col = 0; col < 3; col++)
                        {
                            var topRow = (RectTransform)buttons[col].transform;
                            var bottomRow = (RectTransform)buttons[col + 3].transform;
                            Assert.Less(bottomRow.anchorMax.y, topRow.anchorMin.y,
                                $"Supply row 2 col {col} must sit strictly below row 1.");
                        }
                    }

                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        hud.LayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        CapturePortrait(canvas, 320, 568, "map-field-supply-actions-320x568-" + suffix);
                    }

                    // Desktop 16:9 geometry stays unchanged.
                    hud.LayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(new Vector2(680f, 136f), panel.sizeDelta);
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

            var cameraObject = new GameObject("SupplyTouchTargetCamera", typeof(Camera));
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

                var panel = (RectTransform)canvas.transform.Find("SupplyHotbarPanel");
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
