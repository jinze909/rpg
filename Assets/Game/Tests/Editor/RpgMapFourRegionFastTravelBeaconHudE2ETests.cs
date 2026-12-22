using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Four-region E2E regression tests for RpgMapFastTravelBeaconHudPanel
    /// covering beacon network coverage summaries, nearest discovered/undiscovered
    /// beacon readouts, ancestor CanvasGroup warp lock/unlock recovery, and zero
    /// native Texture2D/Sprite leaks across EchoWell, RedSaltHarbor,
    /// WhitewaterCrossing, and MineCamp.
    /// </summary>
    public sealed class RpgMapFourRegionFastTravelBeaconHudE2ETests
    {
        [Test]
        public void AllFourRegions_BeaconChineseFontPersistsAcrossDiscoveryAndWarpRefresh()
        {
            Font chineseFont = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(chineseFont, "The pinned Chinese HUD font must be available.");
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("BeaconChineseFont_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show());
                        var modal = root.transform.Find("MapFastTravelBeaconHudPanel/BeaconWarpModalBox");
                        Assert.IsNotNull(modal);
                        Assert.Greater(panel.DisplayedBeaconRowCount, 1);
                        AssertBeaconTextFonts(modal, chineseFont, panel.DisplayedBeaconRowCount);
                        var canvas = modal.GetComponentInParent<Canvas>();
                        Assert.IsNotNull(canvas);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-beacon-" + spec.MapId + "-before-discovery-zh");

                        string target = panel.NearestUndiscoveredBeaconId;
                        Assert.IsFalse(string.IsNullOrEmpty(target));
                        var host = boot.Driver.Facade.Session.Host;
                        Assert.IsTrue(host.Tracker.TryDiscoverMarker(target));
                        panel.Refresh();
                        AssertBeaconTextFonts(modal, chineseFont, panel.DisplayedBeaconRowCount);

                        var button = modal.Find("BeaconRows/BeaconRow_" + target + "/WarpButton")
                            .GetComponent<UnityEngine.UI.Button>();
                        Assert.IsTrue(button.IsInteractable());
                        button.onClick.Invoke();
                        StringAssert.Contains((RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "已传送至" : "Warped to"), panel.StatusText);
                        Assert.AreEqual(target, panel.NearestDiscoveredBeaconId);
                        AssertBeaconTextFonts(modal, chineseFont, panel.DisplayedBeaconRowCount);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-beacon-" + spec.MapId + "-after-warp-zh");
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static void AssertBeaconTextFonts(Transform modal, Font expected, int rowCount)
        {
            Canvas.ForceUpdateCanvases();
            var labels = modal.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            Assert.AreEqual(3 + 3 * rowCount, labels.Length);
            var rows = modal.Find("BeaconRows");
            Assert.IsNotNull(rows);
            Assert.AreEqual(rowCount, rows.childCount);
            foreach (Transform row in rows)
            {
                var name = row.Find("Label").GetComponent<UnityEngine.UI.Text>();
                var details = row.Find("RouteDetails").GetComponent<UnityEngine.UI.Text>();
                Assert.Greater(name.fontSize, details.fontSize, row.name);
                bool isChinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                StringAssert.Contains(isChinese ? "坐标" : "Tile ", details.text, row.name);
                StringAssert.Contains(isChinese ? "直线" : "tiles straight", details.text, row.name);
                Assert.Greater(name.rectTransform.anchorMin.y, details.rectTransform.anchorMax.y, row.name);
                AssertRendersGlyphs(name);
                AssertRendersGlyphs(details);
            }
            var closeButton = modal.Find("CloseBeaconPanelButton");
            Assert.IsNotNull(closeButton, "The modal must include its explicit close control.");
            var closeLabel = closeButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
            Assert.IsNotNull(closeLabel);
            Assert.AreSame(expected, closeLabel.font, "Close control must use the same CJK font.");
            foreach (var label in labels)
            {
                Assert.AreSame(expected, label.font, label.name);
                Assert.GreaterOrEqual(label.fontSize, 16, label.name);
            }
        }

        private static void AssertRendersGlyphs(UnityEngine.UI.Text label)
        {
            Assert.AreEqual(VerticalWrapMode.Overflow, label.verticalOverflow, label.name);
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            using (var generator = new TextGenerator())
            {
                Assert.IsTrue(generator.Populate(RpgCjkText.DrawnTextOf(label), settings), label.name);
                Assert.Greater(generator.verts.Count, 4, label.name + " was truncated out of the row.");
            }
        }

        [Test]
        public void AllFourRegions_FastTravelBeaconHud_TracksNetworkSummaryLocksWarpUnderCanvasGroupAndDisposesCleanly()
        {
            var root = new GameObject("FourRegionBeaconHudRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                // This sweep exercises the default English UI. The locale tests cover live switching.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapFastTravelBeaconHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
                Assert.AreEqual(4, specs.Count);

                for (int r = 0; r < specs.Count; r++)
                {
                    RpgExpandedMapSpec spec = specs[r];
                    var regionRoot = new GameObject("RegionBeaconHud_" + spec.MapId);
                    regionRoot.transform.SetParent(root.transform, false);

                    try
                    {
                        using (var boot = new RpgMapSceneBootstrapper(
                            initialMapId: spec.MapId,
                            overrideTileSlices: new Sprite[] { null }))
                        using (var panel = new RpgMapFastTravelBeaconHudPanel(regionRoot.transform, boot))
                        {
                            Assert.IsTrue(panel.Show(), $"FastTravelBeaconHudPanel failed to show on {spec.MapId}.");

                            int initialUnlocked = panel.UnlockedBeaconCount;
                            int total = panel.TotalBeaconCount;
                            Assert.Greater(total, 1, $"Expected multiple fast-travel beacons on {spec.MapId}.");
                            Assert.AreEqual(total, panel.DisplayedBeaconRowCount);
                            Assert.AreEqual(total, panel.LastNetworkSummary.TotalBeaconCount);
                            Assert.AreEqual(initialUnlocked, panel.LastNetworkSummary.DiscoveredBeaconCount);
                            StringAssert.Contains(spec.DisplayNameEn, panel.HeaderText);
                            StringAssert.Contains("【传送烽火】", panel.NetworkSummaryText);

                            string targetUndiscoveredId = panel.NearestUndiscoveredBeaconId;
                            Assert.IsFalse(string.IsNullOrEmpty(targetUndiscoveredId),
                                $"Expected an undiscovered beacon on {spec.MapId}.");
                            Assert.GreaterOrEqual(panel.NearestUndiscoveredBeaconDistanceTiles, 0f);

                            // Discover nearest undiscovered beacon and refresh network summary.
                            Assert.IsTrue(boot.Driver.Facade.Session.Host.Tracker.TryDiscoverMarker(targetUndiscoveredId));
                            panel.Refresh();
                            Assert.AreEqual(initialUnlocked + 1, panel.UnlockedBeaconCount);
                            Assert.AreEqual(initialUnlocked + 1, panel.LastNetworkSummary.DiscoveredBeaconCount);
                            Assert.AreNotEqual(targetUndiscoveredId, panel.NearestUndiscoveredBeaconId);

                            // Ancestor CanvasGroup lock blocks beacon warp cleanly.
                            CanvasGroup group = regionRoot.AddComponent<CanvasGroup>();
                            group.interactable = false;
                            Assert.IsFalse(panel.TryClickWarp(targetUndiscoveredId),
                                $"Beacon warp succeeded under ancestor CanvasGroup lock on {spec.MapId}.");

                            // Unlocking restores warp execution and updates nearest discovered beacon.
                            group.interactable = true;
                            Assert.IsTrue(panel.TryClickWarp(targetUndiscoveredId),
                                $"Beacon warp failed after CanvasGroup unlock on {spec.MapId}.");
                            Assert.AreEqual(targetUndiscoveredId, panel.NearestDiscoveredBeaconId);
                            Assert.GreaterOrEqual(panel.NearestDiscoveredBeaconDistanceTiles, 0f);
                            StringAssert.Contains("Warped to", panel.StatusText);

                            Assert.IsTrue(panel.Hide());
                            Assert.IsFalse(panel.IsVisible);
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(regionRoot);
                    }
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore,
                    "Texture2D leak detected after four-region FastTravelBeaconHudPanel sweep.");
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore,
                    "Sprite leak detected after four-region FastTravelBeaconHudPanel sweep.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }
    }
}
