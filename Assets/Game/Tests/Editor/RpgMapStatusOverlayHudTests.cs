using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapStatusOverlayHudTests
    {
        [Test]
        public void NarrowStatusHudStacksReadableRowsAndRestoresTheLandscapeLayout()
        {
            var root = new GameObject("Status overlay aspect probe");
            RpgMapStatusOverlayHud hud = null;
            try
            {
                hud = new RpgMapStatusOverlayHud(root.transform);
                var canvas = root.GetComponentInChildren<Canvas>();
                var left = (RectTransform)canvas.transform.Find("EnvironmentStatusPanel");
                var right = (RectTransform)canvas.transform.Find("WaypointEconomyPanel");
                var toast = (RectTransform)canvas.transform.Find("ToastBannerPanel");
                const float portrait = 0.4f;
                float logicalWidth = Mathf.Sqrt(1280f * 720f * portrait);
                hud.LayoutForViewportAspect(portrait);
                Assert.That(right.anchorMin, Is.EqualTo(new Vector2(0f, 1f)));
                Assert.That(right.anchoredPosition.y, Is.LessThan(left.anchoredPosition.y - left.sizeDelta.y));
                Assert.That(right.sizeDelta.x + 32f, Is.LessThanOrEqualTo(logicalWidth + 0.01f));
                Assert.That(toast.sizeDelta.x + 32f, Is.LessThanOrEqualTo(logicalWidth + 0.01f));
                var label = right.GetComponentInChildren<Text>();
                Assert.That(label.resizeTextForBestFit, Is.True);
                Assert.That(label.fontSize, Is.EqualTo(18));
                Assert.That(label.alignment, Is.EqualTo(TextAnchor.MiddleLeft));
                Assert.That(root.GetComponentInChildren<GraphicRaycaster>(), Is.Null);

                hud.LayoutForViewportAspect(16f / 9f);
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
