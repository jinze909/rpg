using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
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
                    Vector2 logical = SoundwellUiTheme.LogicalCanvasSize(aspect, new Vector2(1280f, 720f));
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
                Assert.That(label.resizeTextMinSize, Is.GreaterThanOrEqualTo(22));
                Assert.That(label.fontSize, Is.GreaterThan(18));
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
                driver.Initialize(overrideMap: RpgWorldMapId.Soundwell, overrideTileSlices: new Sprite[] { null });
                hud = new RpgMapStatusOverlayHud(root.transform, () => driver.LastToastTime + age);
                var record = typeof(RpgMapRuntimeDriver).GetMethod("RecordToast",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(record, Is.Not.Null);
                record.Invoke(driver, new object[] { "进入片区", "声井入口" });
                Assert.That(hud.SyncFromDriver(driver), Is.True);
                Assert.That(hud.ToastReadout, Is.EqualTo("进入片区：声井入口"));
                Assert.That(hud.IsToastVisible, Is.True);
                var canvas = root.transform.Find("MapStatusOverlayHud").GetComponent<Canvas>();
                SoundwellSmokeHost.CaptureStoryCanvas(canvas, "map-district-toast-visible");
                age = 3.99f;
                hud.SyncFromDriver(driver);
                Assert.That(hud.IsToastVisible, Is.True);
                age = 4.1f;
                hud.SyncFromDriver(driver);
                Assert.That(hud.IsToastVisible, Is.False);
                Assert.That(hud.ToastReadout, Is.Empty);
                SoundwellSmokeHost.CaptureStoryCanvas(canvas, "map-district-toast-expired");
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
                driver.Initialize(overrideMap: RpgWorldMapId.Soundwell, overrideTileSlices: new Sprite[] { null });
                hud = new RpgMapStatusOverlayHud(root.transform);
                hud.SyncFromDriver(driver);
                hud.Dispose();
                hud = null;
                driver.Shutdown();

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                driver.Initialize(overrideMap: RpgWorldMapId.Soundwell, overrideTileSlices: new Sprite[] { null });
                hud = new RpgMapStatusOverlayHud(root.transform);

                driver.TickFrame(Vector2.right, 0.2f);
                driver.Facade.BountyAndSupply.AddSaltSilver(45);

                Assert.IsTrue(hud.SyncFromDriver(driver));
                Assert.IsFalse(string.IsNullOrEmpty(hud.EnvironmentReadout));
                Assert.IsTrue(hud.WaypointAndEconomyReadout.Contains("盐银 45"));
                Assert.IsTrue(hud.WaypointAndEconomyReadout.Contains("探索度"));

                string environment = hud.EnvironmentReadout;
                string economy = hud.WaypointAndEconomyReadout;
                for (int i = 0; i < 4; i++)
                    Assert.IsTrue(hud.SyncFromDriver(driver));
                Assert.AreEqual(environment, hud.EnvironmentReadout);
                Assert.AreEqual(economy, hud.WaypointAndEconomyReadout);

                driver.Facade.BountyAndSupply.AddSaltSilver(2);
                Assert.IsTrue(hud.SyncFromDriver(driver), "Wallet changes must not wait for movement or a timer.");
                Assert.That(hud.WaypointAndEconomyReadout, Does.Contain("盐银 47"));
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
    }
}
