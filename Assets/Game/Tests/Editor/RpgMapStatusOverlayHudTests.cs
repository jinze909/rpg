using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    internal static class StatusHudExpectedCopy
    {
        private static bool Chinese => RpgUiLocalization.Language == RpgUiLocalization.Chinese;
        internal static string SaltSilver => Chinese ? "盐银" : "Salt-Silver";
        internal static string Explored => Chinese ? "探索度" : "Explored";
    }

    public sealed class RpgMapStatusOverlayHudTests
    {
        [Test]
        public void StatusHudRowsStayInsideTheExpandCanvasOnEveryScreenShape()
        {
            var root = new GameObject("Status overlay aspect probe");
            RpgMapStatusOverlayHud hud = null;
            try
            {
                hud = new RpgMapStatusOverlayHud(root.transform);
                var canvas = root.GetComponentInChildren<Canvas>();
                var scaler = canvas.GetComponent<CanvasScaler>();
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1280f, 720f)));
                var left = (RectTransform)canvas.transform.Find("EnvironmentStatusPanel");
                var right = (RectTransform)canvas.transform.Find("WaypointEconomyPanel");
                var toast = (RectTransform)canvas.transform.Find("ToastBannerPanel");
                var label = right.GetComponentInChildren<Text>();
                Assert.That(label.resizeTextForBestFit, Is.True);
                Assert.That(root.GetComponentInChildren<GraphicRaycaster>(), Is.Null);

                // Portrait, 4:3, 16:9, 21:9 and 32:9. Under the Expand fit the
                // canvas is never narrower than 1280 or shorter than 720, so
                // both rows stay on screen and never overlap each other.
                float[] aspects = { 0.4f, 4f / 3f, 16f / 9f, 21f / 9f, 32f / 9f };
                foreach (float aspect in aspects)
                {
                    string shape = "aspect " + aspect.ToString("0.000");
                    Vector2 logical = RpgUiTheme.LogicalCanvasSize(aspect, new Vector2(1280f, 720f));
                    Assert.That(logical.x, Is.GreaterThanOrEqualTo(1280f - 0.01f), shape);
                    Assert.That(logical.y, Is.GreaterThanOrEqualTo(720f - 0.01f), shape);
                    hud.LayoutForViewportAspect(aspect);

                    Vector2 leftX = HorizontalExtent(left, logical.x);
                    Vector2 rightX = HorizontalExtent(right, logical.x);
                    Assert.That(leftX.x, Is.GreaterThanOrEqualTo(-0.01f), shape);
                    Assert.That(leftX.y, Is.LessThanOrEqualTo(logical.x + 0.01f), shape);
                    Assert.That(rightX.x, Is.GreaterThanOrEqualTo(-0.01f), shape);
                    Assert.That(rightX.y, Is.LessThanOrEqualTo(logical.x + 0.01f), shape);
                    bool sameRow = Mathf.Abs(right.anchoredPosition.y - left.anchoredPosition.y) < 0.01f;
                    if (sameRow)
                        Assert.That(leftX.y, Is.LessThan(rightX.x), shape + ": rows side by side must not overlap.");
                    else
                        Assert.That(right.anchoredPosition.y, Is.LessThan(left.anchoredPosition.y - left.sizeDelta.y),
                            shape + ": a stacked row sits under the district row.");
                    Assert.That(label.alignment,
                        Is.EqualTo(right.anchorMin.x > 0.5f ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft), shape);
                    Assert.That(toast.sizeDelta.x + 32f, Is.LessThanOrEqualTo(logical.x + 0.01f), shape);
                    Assert.That(-left.anchoredPosition.y + left.sizeDelta.y, Is.LessThanOrEqualTo(logical.y), shape);
                    Assert.That(-right.anchoredPosition.y + right.sizeDelta.y, Is.LessThanOrEqualTo(logical.y), shape);
                }

                hud.LayoutForViewportAspect(320f / 800f);
                Assert.That(left.sizeDelta.x, Is.GreaterThanOrEqualTo(880f));
                Assert.That(right.anchoredPosition.y, Is.LessThan(left.anchoredPosition.y - left.sizeDelta.y));
                // Verify a physical-pixel legibility floor, not just that
                // the writer chose a larger logical number than desktop.
                float dpiScale = 320f / scaler.referenceResolution.x;
                Assert.That(label.resizeTextMinSize * dpiScale, Is.GreaterThanOrEqualTo(9f));
                Assert.That(label.fontSize * dpiScale, Is.GreaterThanOrEqualTo(11f));
                Assert.That(right.sizeDelta.y * dpiScale, Is.GreaterThanOrEqualTo(36f));
                var statusRowsBottom = typeof(RpgMapStatusOverlayHud).GetMethod("StatusRowsBottom",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                Assert.That(statusRowsBottom, Is.Not.Null);
                var reportedBottom = (float)statusRowsBottom.Invoke(null, new object[] { 320f / 800f });
                Assert.That(reportedBottom, Is.EqualTo(-right.anchoredPosition.y + right.sizeDelta.y));

                hud.LayoutForViewportAspect(16f / 9f);
                Assert.That(label.fontSize, Is.EqualTo(18));
                Assert.That(label.resizeTextMinSize, Is.EqualTo(12));
                Assert.That(right.anchorMin, Is.EqualTo(Vector2.one));
                Assert.That(right.anchoredPosition.y, Is.EqualTo(left.anchoredPosition.y));
                Assert.That(label.alignment, Is.EqualTo(TextAnchor.MiddleRight));
            }
            finally
            {
                hud?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NarrowStatusHudRendersBothLiveReadoutsAt320By800()
        {
            var root = new GameObject("Portrait status render probe");
            var driver = root.AddComponent<RpgMapRuntimeDriver>();
            RpgMapStatusOverlayHud hud = null;
            try
            {
                driver.Initialize(overrideMap: RpgWorldMapId.RedSaltHarbor, overrideTileSlices: new Sprite[] { null });
                hud = new RpgMapStatusOverlayHud(root.transform);
                Assert.That(hud.SyncFromDriver(driver), Is.True);
                Assert.That(hud.EnvironmentReadout, Is.Not.Empty);
                Assert.That(hud.WaypointAndEconomyReadout, Does.Contain(StatusHudExpectedCopy.Explored));
                hud.LayoutForViewportAspect(16f / 9f);
                string fullEnvironment = hud.EnvironmentReadout;
                Assert.That(fullEnvironment, Does.Contain("｜"), "The harbor fixture must exercise a live ambient caption.");
                hud.LayoutForViewportAspect(320f / 800f);
                Assert.That(hud.EnvironmentReadout, Is.EqualTo(fullEnvironment.Replace("｜", "\n")),
                    "Portrait reflows the full live caption rather than dropping the weather or ambient event.");
                // Geometry and live text are checked even without a graphics device.
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    // The real map driver also creates canvases under this test
                    // root. Capture the status HUD, never the first arbitrary UI.
                    Transform statusRoot = root.transform.Find("MapStatusOverlayHud");
                    Assert.That(statusRoot, Is.Not.Null, "The live status HUD root was not found.");
                    Canvas canvas = statusRoot.GetComponent<Canvas>();
                    Assert.That(canvas, Is.Not.Null);
                    CapturePortraitStatusRows(canvas);
                }
            }
            finally
            {
                hud?.Dispose();
                driver.Shutdown();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StatusEconomyReadoutFollowsLocaleWithoutChangingLiveValues()
        {
            const int credit = 45;
            var root = new GameObject("Status economy language probe");
            var driver = root.AddComponent<RpgMapRuntimeDriver>();
            string previous = RpgUiLocalization.Language;
            RpgMapStatusOverlayHud hud = null;
            try
            {
                driver.Initialize(overrideMap: RpgWorldMapId.RedSaltHarbor, overrideTileSlices: new Sprite[] { null });
                int before = driver.Facade.BountyAndSupply.SaltSilverBalance;
                driver.Facade.BountyAndSupply.AddSaltSilver(credit);
                int silver = driver.Facade.BountyAndSupply.SaltSilverBalance;
                Assert.That(silver, Is.EqualTo(before + credit));
                int percent = driver.Facade.GetCompletionSummary().OverallCompletionPercent;
                string waypoint = driver.LastNearestWaypointReadoutZh;
                Assert.That(waypoint, Is.Not.Empty, "The harbor fixture must expose a real waypoint.");
                hud = new RpgMapStatusOverlayHud(root.transform);

                void Check(string locale, string expectedWaypoint, string expectedEconomy, string evidence)
                {
                    RpgUiLocalization.SetLanguage(locale);
                    Assert.That(hud.SyncFromDriver(driver), Is.True);
                    Assert.That(hud.WaypointAndEconomyReadout, Is.EqualTo(expectedWaypoint + "\n" + expectedEconomy));
                    Assert.That(driver.Facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(silver));
                    Assert.That(driver.Facade.GetCompletionSummary().OverallCompletionPercent, Is.EqualTo(percent));
                    if (evidence != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        hud.LayoutForViewportAspect(320f / 800f);
                        var canvas = root.transform.Find("MapStatusOverlayHud").GetComponent<Canvas>();
                        CapturePortraitStatusRows(canvas, evidence, requireFullEconomy: true);
                    }
                }

                string chinese = "盐银 " + silver + " · 探索度 " + percent + "%";
                string english = "Salt-Silver " + silver + " · Explored " + percent + "%";
                Check(RpgUiLocalization.Chinese, waypoint, chinese, "map-status-economy-320x800-zh.png");
                Check(RpgUiLocalization.English, waypoint, english, "map-status-economy-320x800-en.png");
                Check(RpgUiLocalization.Chinese, waypoint, chinese, null);

                // Simulate the driver publishing no nearby target without ticking travel or changing currency.
                var publishedWaypoint = typeof(RpgMapRuntimeDriver).GetProperty(
                    nameof(RpgMapRuntimeDriver.LastNearestWaypointReadoutZh));
                var setter = publishedWaypoint?.GetSetMethod(nonPublic: true);
                Assert.That(setter, Is.Not.Null);
                setter.Invoke(driver, new object[] { string.Empty });
                Check(RpgUiLocalization.English, "No nearby waypoint", english, null);
                Check(RpgUiLocalization.Chinese, "暂无附近航点", chinese, null);
            }
            finally
            {
                hud?.Dispose();
                driver.Shutdown();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        [Test]
        public void LocaleSwitchTranslatesLiveHarborClockAndWeatherWithoutTicking()
        {
            var root = new GameObject("Portrait harbor weather language probe");
            var driver = root.AddComponent<RpgMapRuntimeDriver>();
            string previousLocale = RpgUiLocalization.Language;
            RpgMapStatusOverlayHud hud = null;
            try
            {
                const RpgWorldMapId map = RpgWorldMapId.RedSaltHarbor;
                driver.Initialize(overrideMap: map, overrideTileSlices: new Sprite[] { null });
                var atmosphere = driver.Facade.Atmosphere;
                atmosphere.RestAtCampfire(map);
                atmosphere.SetWeather(map, RpgMapWeatherKind.GaleStorm);
                hud = new RpgMapStatusOverlayHud(root.transform);

                void Check(string locale, string phase, string weather, string artifact)
                {
                    var before = atmosphere.GetSnapshot(map);
                    RpgUiLocalization.SetLanguage(locale);
                    Assert.That(hud.SyncFromDriver(driver), Is.True);
                    StringAssert.Contains(before.FormattedClock + " " + phase + " · " + weather,
                        hud.EnvironmentReadout);
                    var after = atmosphere.GetSnapshot(map);
                    Assert.That(after.DayCount, Is.EqualTo(before.DayCount));
                    Assert.That(after.TimeOfDayMinutes, Is.EqualTo(before.TimeOfDayMinutes));
                    Assert.That(after.Weather, Is.EqualTo(before.Weather));
                    if (artifact != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        hud.LayoutForViewportAspect(320f / 800f);
                        var canvas = root.transform.Find("MapStatusOverlayHud").GetComponent<Canvas>();
                        CapturePortraitStatusRows(canvas, artifact, requireFullEconomy: true);
                    }
                }

                Check(RpgUiLocalization.Chinese, "拂晓", "盐潮狂风", "map-status-harbor-weather-320x800-zh.png");
                Check(RpgUiLocalization.English, "Dawn", "Salt-tide gale", "map-status-harbor-weather-320x800-en.png");
                Check(RpgUiLocalization.Chinese, "拂晓", "盐潮狂风", null);

                // The longer English weather label must fit at the same viewport
                // and refresh with the live forecast, not stick to the previous locale/state.
                atmosphere.SetWeather(map, RpgMapWeatherKind.RainDrizzle);
                Check(RpgUiLocalization.English, "Dawn", "Salt-wind downpour",
                    "map-status-harbor-downpour-320x800-en.png");
                StringAssert.DoesNotContain("Salt-tide gale", hud.EnvironmentReadout);
                Check(RpgUiLocalization.Chinese, "拂晓", "咸风骤雨", null);
            }
            finally
            {
                hud?.Dispose();
                driver.Shutdown();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLocale);
            }
        }

        private static void CapturePortraitStatusRows(Canvas canvas,
            string fileName = "map-status-overlay-320x800-red-salt-harbor.png", bool requireFullEconomy = false)
        {
            const int width = 320;
            const int height = 800;
            const int layer = 31;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var cameraObject = new GameObject("Portrait status evidence camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 24);
            var oldActive = RenderTexture.active;
            Texture2D frame = null;
            try
            {
                // Only this disposable test canvas is moved to the evidence layer.
                foreach (var node in canvas.GetComponentsInChildren<Transform>(true))
                    node.gameObject.layer = layer;
                camera.enabled = false;
                camera.targetTexture = target;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << layer;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                float scale = Mathf.Min(width / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
                scaler.enabled = false;
                canvas.scaleFactor = scale;
                Canvas.ForceUpdateCanvases();
                camera.Render();

                RequireFullVisibleText(canvas.transform.Find("EnvironmentStatusPanel").GetComponentInChildren<Text>());
                if (requireFullEconomy)
                    RequireFullVisibleText(canvas.transform.Find("WaypointEconomyPanel").GetComponentInChildren<Text>());

                RenderTexture.active = target;
                frame = new Texture2D(width, height, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                RequireVisibleText(frame, camera, (RectTransform)canvas.transform.Find("EnvironmentStatusPanel"));
                RequireVisibleText(frame, camera, (RectTransform)canvas.transform.Find("WaypointEconomyPanel"));
                const string directory = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(directory);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory, fileName), frame.EncodeToPNG());
            }
            finally
            {
                canvas.worldCamera = null;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                scaler.enabled = true;
                camera.targetTexture = null;
                RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(target);
                if (frame != null)
                    UnityEngine.Object.DestroyImmediate(frame);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        private static void RequireFullVisibleText(Text label)
        {
            var actual = label.cachedTextGenerator;
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            settings.resizeTextForBestFit = false;
            settings.fontSize = actual.fontSizeUsedForBestFit > 0 ? actual.fontSizeUsedForBestFit : label.fontSize;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var full = new TextGenerator())
            {
                Assert.That(full.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True);
                Assert.That(actual.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    "All text must be visible at this viewport, including the last economy line.");
            }
        }

        private static void RequireVisibleText(Texture2D frame, Camera camera, RectTransform panel)
        {
            Assert.That(panel, Is.Not.Null, "The status canvas does not contain its expected panel.");
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            Vector3 bottomLeft = camera.WorldToViewportPoint(corners[0]);
            Vector3 topRight = camera.WorldToViewportPoint(corners[2]);
            Assert.That(bottomLeft.x, Is.GreaterThanOrEqualTo(0f));
            Assert.That(topRight.y, Is.LessThanOrEqualTo(1f));
            int x0 = Mathf.Clamp(Mathf.CeilToInt(bottomLeft.x * frame.width) + 3, 0, frame.width);
            int x1 = Mathf.Clamp(Mathf.FloorToInt(topRight.x * frame.width) - 3, 0, frame.width);
            int y0 = Mathf.Clamp(Mathf.CeilToInt(bottomLeft.y * frame.height) + 2, 0, frame.height);
            int y1 = Mathf.Clamp(Mathf.FloorToInt(topRight.y * frame.height) - 2, 0, frame.height);
            int visibleTextPixels = 0;
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                Color pixel = frame.GetPixel(x, y);
                if (pixel.r > 0.45f && pixel.g > 0.45f && pixel.b > 0.45f)
                    visibleTextPixels++;
            }
            Assert.That(visibleTextPixels, Is.GreaterThan(12),
                panel.name + " did not show visible ink in the portrait frame.");
        }

        // Left and right edges of a fixed-size panel on a canvas this wide.
        private static Vector2 HorizontalExtent(RectTransform rect, float canvasWidth)
        {
            float anchorX = rect.anchorMin.x * canvasWidth + rect.anchoredPosition.x;
            float leftEdge = anchorX - rect.pivot.x * rect.sizeDelta.x;
            return new Vector2(leftEdge, leftEdge + rect.sizeDelta.x);
        }

        [Test]
        public void ToastExpiresWithoutClearingRecentHistory()
        {
            var root = new GameObject("Map status toast duration");
            var driver = root.AddComponent<RpgMapRuntimeDriver>();
            RpgMapStatusOverlayHud hud = null;
            float age = 0f;
            try
            {
                driver.Initialize(overrideMap: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                hud = new RpgMapStatusOverlayHud(root.transform, () => driver.LastToastTime + age);
                var record = typeof(RpgMapRuntimeDriver).GetMethod("RecordToast",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(record, Is.Not.Null);
                record.Invoke(driver, new object[] { "进入片区", "声井入口" });
                Assert.That(hud.SyncFromDriver(driver), Is.True);
                Assert.That(hud.ToastReadout, Is.EqualTo("进入片区：声井入口"));
                Assert.That(hud.IsToastVisible, Is.True);
                var canvas = root.transform.Find("MapStatusOverlayHud").GetComponent<Canvas>();
                RpgFrameCapture.CaptureStoryCanvas(canvas, "map-district-toast-visible");
                age = 3.99f;
                hud.SyncFromDriver(driver);
                Assert.That(hud.IsToastVisible, Is.True);
                age = 4.1f;
                hud.SyncFromDriver(driver);
                Assert.That(hud.IsToastVisible, Is.False);
                Assert.That(hud.ToastReadout, Is.Empty);
                RpgFrameCapture.CaptureStoryCanvas(canvas, "map-district-toast-expired");
                Assert.That(driver.RecentToasts.Count, Is.EqualTo(1));
                Assert.That(driver.RecentToasts[0], Is.EqualTo("进入片区：声井入口"));
            }
            finally
            {
                hud?.Dispose();
                driver.Shutdown();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StatusOverlayHud_SyncsDistrictClockWaypointEconomyAndDisposesCleanly()
        {
            var root = new GameObject("MapStatusOverlayHudTestRoot");
            RpgMapRuntimeDriver driver = null;
            RpgMapStatusOverlayHud hud = null;
            try
            {
                driver = root.AddComponent<RpgMapRuntimeDriver>();

                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                driver.Initialize(overrideMap: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                hud = new RpgMapStatusOverlayHud(root.transform);
                hud.SyncFromDriver(driver);
                hud.Dispose();
                hud = null;
                driver.Shutdown();

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                driver.Initialize(overrideMap: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                hud = new RpgMapStatusOverlayHud(root.transform);

                driver.TickFrame(Vector2.right, 0.2f);
                driver.Facade.BountyAndSupply.AddSaltSilver(45);

                Assert.IsTrue(hud.SyncFromDriver(driver));
                Assert.IsFalse(string.IsNullOrEmpty(hud.EnvironmentReadout));
                Assert.IsTrue(hud.WaypointAndEconomyReadout.Contains(StatusHudExpectedCopy.SaltSilver + " 45"));
                Assert.IsTrue(hud.WaypointAndEconomyReadout.Contains(StatusHudExpectedCopy.Explored));

                string environment = hud.EnvironmentReadout;
                string economy = hud.WaypointAndEconomyReadout;
                for (int i = 0; i < 4; i++)
                    Assert.IsTrue(hud.SyncFromDriver(driver));
                Assert.AreEqual(environment, hud.EnvironmentReadout);
                Assert.AreEqual(economy, hud.WaypointAndEconomyReadout);

                driver.Facade.BountyAndSupply.AddSaltSilver(2);
                Assert.IsTrue(hud.SyncFromDriver(driver), "Wallet changes must not wait for movement or a timer.");
                Assert.That(hud.WaypointAndEconomyReadout, Does.Contain(StatusHudExpectedCopy.SaltSilver + " 47"));
                Assert.AreEqual(environment, hud.EnvironmentReadout);

                // Switch to RedSaltHarbor and confirm HUD updates cleanly
                Assert.IsTrue(driver.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                driver.TickFrame(Vector2.zero, 0.1f);
                Assert.IsTrue(hud.SyncFromDriver(driver));
                Assert.IsFalse(string.IsNullOrEmpty(hud.EnvironmentReadout));

                hud.Dispose();
                hud.Dispose();
                Assert.IsTrue(hud.IsDisposed);
                Assert.IsFalse(hud.SyncFromDriver(driver));
                hud = null;

                driver.Shutdown();
                Assert.AreEqual(0, root.transform.childCount);

                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                hud?.Dispose();
                if (driver != null)
                {
                    driver.Shutdown();
                }

                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StatusOverlayHudLiveLocale_TranslatesEnvironmentAndEconomyImmediatelyWithoutSyncFromDriver()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("StatusOverlayImmediateLiveLocaleRoot");
            RpgMapRuntimeDriver driver = null;
            RpgMapStatusOverlayHud hud = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var driverGo = new GameObject("StatusOverlayLocaleDriver");
                driverGo.transform.SetParent(root.transform, false);
                driver = driverGo.AddComponent<RpgMapRuntimeDriver>();
                driver.AutomaticFrameUpdates = false;
                driver.Initialize(overrideMap: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });

                hud = new RpgMapStatusOverlayHud(root.transform);
                driver.Facade.BountyAndSupply.AddSaltSilver(45);
                Assert.IsTrue(hud.SyncFromDriver(driver));
                hud.LayoutForViewportAspect(320f / 568f);

                string zhEnvironment = hud.EnvironmentReadout;
                string zhEconomy = hud.WaypointAndEconomyReadout;
                StringAssert.Contains("盐银 45", zhEconomy);
                StringAssert.Contains("探索度", zhEconomy);
                StringAssert.DoesNotContain("｜", zhEnvironment);

                // Switch to English without calling SyncFromDriver(); portrait wrapping must stay intact.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                StringAssert.Contains("Salt-Silver 45", hud.WaypointAndEconomyReadout);
                StringAssert.Contains("Explored", hud.WaypointAndEconomyReadout);
                StringAssert.DoesNotContain("盐银", hud.WaypointAndEconomyReadout);
                Assert.AreNotEqual(zhEnvironment, hud.EnvironmentReadout);
                StringAssert.DoesNotContain("｜", hud.EnvironmentReadout);

                // Switch back to Chinese without calling SyncFromDriver().
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreEqual(zhEnvironment, hud.EnvironmentReadout);
                Assert.AreEqual(zhEconomy, hud.WaypointAndEconomyReadout);

                hud.Dispose();
                hud = null;
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                hud?.Dispose();
                if (driver != null)
                {
                    driver.Shutdown();
                }

                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
