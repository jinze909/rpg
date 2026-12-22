using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapMinimapHudTests
    {
        private GameObject root;
        private RpgMapMinimapHud hud;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("MapMinimapHudTestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            hud?.Dispose();
            hud = null;
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
        }

        [Test]
        public void DownsampledMinimapRendersFixedTextureTracksDiscoveryOverviewCompassAndDisposesCleanly()
        {
            RpgExpandedMapSpec spec = RpgExpandedWorldScale.GetSpec(RpgWorldMapId.RedSaltHarbor);
            var tracker = new RpgMapExplorationTracker(RpgWorldMapId.RedSaltHarbor);

            hud = new RpgMapMinimapHud(
                root.transform,
                spec,
                (x, y) => y < 420 ? (int)HarborTileKind.WaterDeep : (int)HarborTileKind.QuayStone,
                useHarborPalette: true,
                tracker: tracker);

            Assert.That(hud.TextureWidth, Is.EqualTo(RpgMapMinimapHud.DefaultTextureWidth));
            Assert.That(hud.TextureHeight, Is.EqualTo(RpgMapMinimapHud.DefaultTextureHeight));
            Assert.That(hud.MinimapTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(hud.PinCount, Is.EqualTo(tracker.TotalMarkerCount));

            // Compact mode hides undiscovered non-main-story markers.
            int compactInitial = hud.VisiblePinCount;
            Assert.That(compactInitial, Is.LessThan(hud.PinCount));

            // Discovering a landmark and tracking a quest updates compass and visible pins.
            Assert.That(tracker.DiscoverMarkersInRange(new Vector2(360f, 540f)), Is.EqualTo(1));
            Assert.That(tracker.TrySetTrackedQuest("q.rsh.compare-salt-prices"), Is.True);
            Assert.That(hud.UpdatePlayerAndCompass(new Vector2(360f, 540f), "外港浅水泊位"), Is.True);
            Assert.That(hud.VisiblePinCount, Is.GreaterThan(compactInitial));
            Assert.That(hud.LastCompassText, Does.Contain("外港浅水泊位"));
            Assert.That(hud.LastCompassText, Does.Contain("摸底赤盐行情"));
            Assert.That(hud.LastCompassText, Does.Contain("东北"));

            // Overview mode reveals all landmark pins across the world-map map.
            Assert.That(hud.SetOverviewMode(true), Is.True);
            Assert.That(hud.IsOverviewMode, Is.True);
            Assert.That(hud.VisiblePinCount, Is.EqualTo(hud.PinCount));

            // Non-finite coordinates fail closed without corrupting HUD.
            Assert.That(hud.UpdatePlayerAndCompass(new Vector2(float.NaN, 100f)), Is.False);
            GameObject threatPin = hud.RootObject.transform.Find("MapPanel/MinimapImage/ThreatPin").gameObject;
            Assert.That(hud.UpdateThreatMarker(new Vector2(360f, 540f), true), Is.True);
            Assert.That(threatPin.activeSelf, Is.True);
            Assert.That(hud.UpdateThreatMarker(new Vector2(float.PositiveInfinity, 100f), true), Is.False);
            Assert.That(threatPin.activeSelf, Is.False, "An invalid replacement must clear the old marker.");
            Assert.That(hud.UpdateThreatMarker(new Vector2(360f, 540f), true), Is.True);
            Assert.That(hud.UpdateThreatMarker(new Vector2(-1f, 540f), true), Is.False);
            Assert.That(threatPin.activeSelf, Is.False, "Off-map enemies must not appear clamped to the map edge.");
            Assert.That(hud.UpdateThreatMarker(new Vector2(float.NaN, 0f), false), Is.True);

            // External parent teardown + Dispose must release native Texture2D cleanly.
            Texture2D tex = hud.MinimapTexture;
            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(hud.IsDisposed, Is.True);
            Assert.DoesNotThrow(() => hud.Dispose());
            Assert.That(tex == null, Is.True, "Owned minimap Texture2D must be destroyed on Dispose.");
        }

        [Test]
        public void CompassBannerPortraitIsReadableWithoutMovingMinimapOrChangingLandscapePixels()
        {
            var spec = RpgExpandedWorldScale.GetSpec(RpgWorldMapId.RedSaltHarbor);
            var tracker = new RpgMapExplorationTracker(spec.MapId);
            hud = new RpgMapMinimapHud(root.transform, spec, (_, __) => (int)HarborTileKind.QuayStone,
                useHarborPalette: true, tracker: tracker);
            var banner = hud.RootObject.transform.Find("CompassBannerBounds/CompassBanner").GetComponent<UnityEngine.UI.Text>();
            var clip = banner.GetComponentInParent<UnityEngine.UI.RectMask2D>(true);
            Assert.IsNotNull(clip);
            Assert.IsFalse(clip.enabled, "Landscape must remain unmasked.");
            var map = (RectTransform)hud.RootObject.transform.Find("MapPanel");
            var pin = (RectTransform)map.Find("MinimapImage/PlayerPin");

            Assert.AreEqual(1, tracker.DiscoverMarkersInRange(new Vector2(360f, 540f)));
            Assert.IsTrue(tracker.TrySetTrackedQuest("q.rsh.compare-salt-prices"));
            Assert.IsTrue(hud.UpdatePlayerAndCompass(new Vector2(360f, 540f), "外港浅水泊位"));
            string compact = hud.LastCompassText;
            StringAssert.Contains("外港浅水泊位", compact);
            StringAssert.Contains("摸底赤盐行情", compact);
            StringAssert.Contains("东北", compact);
            StringAssert.Contains("格", compact);
            StringAssert.Contains("地标", compact);
            StringAssert.Contains("任务", compact);
            var compactPin = pin.anchorMin;
            var compactMap = map.sizeDelta;
            var landscape = CaptureCompass(960, 540, null, banner, map, false, out _);
            CaptureCompass(320, 800, "map-minimap-compass-portrait-compact-before", banner, map, false, out var compactBefore);
            hud.LayoutCompassForViewportAspect(320f / 800f);
            Assert.IsTrue(clip.enabled, "Portrait must clip glyphs to the reserved region.");
            CaptureCompass(320, 800, "map-minimap-compass-portrait-compact-after", banner, map, true, out var compactAfter);
            AssertLargerGlyphSignal(compactBefore, compactAfter, "Compact");
            Assert.AreEqual(compact, hud.LastCompassText);
            Assert.AreEqual(compactPin, pin.anchorMin);
            Assert.AreEqual(compactMap, map.sizeDelta);
            hud.LayoutCompassForViewportAspect(960f / 540f);
            Assert.IsFalse(clip.enabled);
            CollectionAssert.AreEqual(landscape, CaptureCompass(960, 540, null, banner, map, false, out _));

            Assert.IsTrue(hud.SetOverviewMode(true));
            Assert.IsTrue(hud.UpdatePlayerAndCompass(new Vector2(370f, 550f), spec.DisplayNameZh));
            string overview = hud.LastCompassText;
            Assert.AreNotEqual(compact, overview);
            var overviewPin = pin.anchorMin;
            var overviewMap = map.sizeDelta;
            var landscapeOverview = CaptureCompass(960, 540, null, banner, map, false, out _);
            CaptureCompass(320, 800, "map-minimap-compass-portrait-overview-before", banner, map, false, out var overviewBefore);
            hud.LayoutCompassForViewportAspect(320f / 800f);
            Assert.IsTrue(clip.enabled, "Portrait must clip glyphs to the reserved region.");
            CaptureCompass(320, 800, "map-minimap-compass-portrait-overview-after", banner, map, true, out var overviewAfter);
            AssertLargerGlyphSignal(overviewBefore, overviewAfter, "Overview");
            Assert.AreEqual(overview, hud.LastCompassText);
            Assert.AreEqual(overviewPin, pin.anchorMin);
            Assert.AreEqual(overviewMap, map.sizeDelta);
            Assert.AreEqual(hud.PinCount, hud.VisiblePinCount);
            hud.LayoutCompassForViewportAspect(960f / 540f);
            Assert.IsFalse(clip.enabled);
            CollectionAssert.AreEqual(landscapeOverview, CaptureCompass(960, 540, null, banner, map, false, out _));
        }

        private static void AssertLargerGlyphSignal(Vector3Int before, Vector3Int after, string mode)
        {
            Assert.Greater(before.x, 0, mode + " old compass must paint real glyphs against its control.");
            Assert.AreEqual(0, before.z, mode + " baseline must not change pixels outside the compass.");
            Assert.AreEqual(0, after.z, mode + " candidate must not change pixels outside the compass.");
            Assert.Greater(after.x, before.x, mode + " must visibly paint more compass glyph pixels.");
            Assert.Greater(after.y, before.y, mode + " must visibly occupy more vertical compass ink.");
        }

        private static Color32[] CaptureCompass(int width, int height, string name,
            UnityEngine.UI.Text banner, RectTransform map, bool checkPortrait, out Vector3Int inkSignal)
        {
            inkSignal = Vector3Int.zero;
            var canvas = banner.GetComponentInParent<Canvas>();
            var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            var cameraObject = new GameObject("Minimap compass evidence camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var mode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldPlane = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            bool oldBannerEnabled = banner.enabled;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var oldTarget = RenderTexture.active;
            Texture2D frame = null;
            try
            {
                camera.enabled = false;
                camera.targetTexture = target;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                // Match the already-proven Atlas/Story render path; do not move UGUI to a reserved layer.
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                Rect PixelRect(RectTransform rect)
                {
                    var corners = new Vector3[4];
                    rect.GetWorldCorners(corners);
                    var a = camera.WorldToViewportPoint(corners[0]);
                    var b = camera.WorldToViewportPoint(corners[2]);
                    return Rect.MinMaxRect(a.x * width, a.y * height, b.x * width, b.y * height);
                }

                Rect box = PixelRect(banner.rectTransform);
                Rect mapBox = PixelRect(map);
                frame = new Texture2D(width, height, TextureFormat.RGB24, false);
                Color32[] Read()
                {
                    RenderTexture.active = target;
                    frame.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                    frame.Apply();
                    return frame.GetPixels32();
                }
                Color32[] pixels = Read();
                if (name != null)
                {
                    const string folder = "artifacts/p0/story";
                    System.IO.Directory.CreateDirectory(folder);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), frame.EncodeToPNG());

                    // Exact A/B of the same camera and canvas. Disable only Text rendering; the map,
                    // positions, anchors, color, clear settings, and effective scale remain identical.
                    banner.enabled = false;
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    var control = Read();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + "-control.png"), frame.EncodeToPNG());
                    banner.enabled = oldBannerEnabled;
                    Canvas.ForceUpdateCanvases();
                    camera.Render();

                    int inside = 0, insideRows = 0, outside = 0;
                    for (int y = 0; y < height; y++)
                    {
                        bool paintedRow = false;
                        for (int x = 0; x < width; x++)
                        {
                            int index = x + y * width;
                            Color32 first = pixels[index], second = control[index];
                            if (Mathf.Max(Mathf.Abs(first.r - second.r),
                                Mathf.Max(Mathf.Abs(first.g - second.g), Mathf.Abs(first.b - second.b))) < 6)
                                continue;
                            // Pixel centers with a one-pixel tolerance for subpixel projection.
                            if (x + .5f >= box.xMin - 1f && x + .5f <= box.xMax + 1f &&
                                y + .5f >= box.yMin - 1f && y + .5f <= box.yMax + 1f)
                            {
                                inside++;
                                paintedRow = true;
                            }
                            else
                                outside++;
                        }
                        if (paintedRow)
                            insideRows++;
                    }
                    inkSignal = new Vector3Int(inside, insideRows, outside);
                    TestContext.Out.WriteLine(name + ": compass delta " + inside + " pixels, " +
                        insideRows + " rows; outside " + outside + "; coverage " + box);
                }

                if (checkPortrait)
                {
                    Assert.GreaterOrEqual(banner.fontSize * canvas.scaleFactor, 11f);
                    Assert.GreaterOrEqual(box.xMin, 199.5f, "Keep right of the existing top-left 190px quick dock.");
                    Assert.LessOrEqual(box.xMax, width);
                    Assert.GreaterOrEqual(box.yMin, height - 140.5f);
                    Assert.Less(box.yMax, mapBox.yMin, "Banner must stay below the minimap, including overview.");
                    Assert.AreEqual(mapBox.xMax, box.xMax, 0.1f);
                    var settings = banner.GetGenerationSettings(banner.rectTransform.rect.size);
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    using (var unclipped = new TextGenerator())
                    {
                        Assert.IsTrue(unclipped.Populate(RpgCjkText.DrawnTextOf(banner), settings));
                        Assert.AreEqual(unclipped.characterCountVisible, banner.cachedTextGenerator.characterCountVisible);
                    }
                    Assert.LessOrEqual(banner.preferredHeight, banner.rectTransform.rect.height + 1f);
                }

                return pixels;
            }
            finally
            {
                canvas.renderMode = mode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldPlane;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                banner.enabled = oldBannerEnabled;
                camera.targetTexture = null;
                RenderTexture.active = oldTarget;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(frame);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
