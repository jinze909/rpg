using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionCacheAndShortcutHudE2ETests
    {
        [Test]
        public void AllFourRegions_CacheShortcutFilterButtonTogglesActualRowsAndExplainsCompletion()
        {
            var font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("CacheShortcutPlayerFilter_" + spec.MapId);
                string oldLocale = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot))
                    {
                        var shortcuts = RpgMapContentCatalog.GetShortcuts(spec.MapId);
                        var caches = RpgMapContentCatalog.GetCaches(spec.MapId);
                        var canvas = root.transform.Find("MapCacheAndShortcutHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("CacheShortcutModalBox");
                        var filter = modal.Find("IncompleteFilter").GetComponent<UnityEngine.UI.Button>();
                        var filterLabel = filter.GetComponentInChildren<UnityEngine.UI.Text>();
                        var empty = modal.Find("EmptyStateLabel").GetComponent<UnityEngine.UI.Text>();

                        filter.onClick.Invoke();
                        Assert.IsFalse(panel.IncompleteOnly);
                        Assert.IsTrue(panel.Show(RpgMapCacheShortcutTab.Shortcuts));
                        Assert.AreSame(font, filterLabel.font);
                        Assert.GreaterOrEqual(filterLabel.fontSize, 16);
                        Assert.AreEqual("仅未完成", filterLabel.text);
                        Assert.AreEqual(shortcuts.Count, panel.DisplayedRowCount);
                        Assert.IsFalse(empty.gameObject.activeSelf);

                        var ctrl = boot.Driver.Facade.ActivityDirector.CachesAndShortcuts;
                        var first = shortcuts[0];
                        Assert.IsTrue(ctrl.TryUnlockNearbyShortcut(
                            new Vector2(first.TriggerTile.x + 0.5f, first.TriggerTile.y + 0.5f), 6f, out _));
                        panel.Refresh();
                        var group = root.AddComponent<CanvasGroup>();
                        group.interactable = false;
                        filter.onClick.Invoke();
                        Assert.IsFalse(panel.IncompleteOnly);
                        Assert.AreEqual(shortcuts.Count, panel.DisplayedRowCount);
                        group.interactable = true;

                        filter.onClick.Invoke();
                        Assert.IsTrue(panel.IncompleteOnly);
                        Assert.AreEqual("显示全部", filterLabel.text);
                        Assert.AreEqual(shortcuts.Count - 1, panel.DisplayedRowCount);
                        RpgFrameCapture.CaptureStoryCanvas(canvas,
                            "map-cache-shortcut-" + spec.MapId + "-filtered-zh");

                        for (int i = 1; i < shortcuts.Count; i++)
                        {
                            var sc = shortcuts[i];
                            Assert.IsTrue(ctrl.TryUnlockNearbyShortcut(
                                new Vector2(sc.TriggerTile.x + 0.5f, sc.TriggerTile.y + 0.5f), 6f, out _));
                        }
                        panel.Refresh();
                        Assert.AreEqual(0, panel.DisplayedRowCount);
                        Assert.IsTrue(empty.gameObject.activeInHierarchy);
                        Assert.IsFalse(empty.raycastTarget);
                        StringAssert.Contains("捷径已全部打通", empty.text);
                        RpgFrameCapture.CaptureStoryCanvas(canvas,
                            "map-cache-shortcut-" + spec.MapId + "-complete-zh");

                        Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.HiddenCaches));
                        Assert.IsTrue(panel.IncompleteOnly);
                        Assert.AreEqual(caches.Count, panel.DisplayedRowCount);
                        Assert.IsFalse(empty.gameObject.activeSelf);
                        Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                        Assert.IsTrue(empty.gameObject.activeInHierarchy);
                        filter.onClick.Invoke();
                        Assert.IsFalse(panel.IncompleteOnly);
                        Assert.AreEqual("仅未完成", filterLabel.text);
                        Assert.AreEqual(shortcuts.Count, panel.DisplayedRowCount);
                        Assert.IsFalse(empty.gameObject.activeSelf);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(oldLocale);
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void FourRegion_CacheAndShortcutHudPanel_TabsNearestTargetAndIncompleteOnlyAcrossAllFourRegionsWithZeroSpriteLeak()
        {
            var root = new GameObject("MapFourRegionCacheShortcutHudRoot");
            try
            {
                IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
                Assert.AreEqual(4, specs.Count);

                // Warm up one-time UGUI/font and per-region caches before steady-state leak baseline.
                for (int w = 0; w < specs.Count; w++)
                {
                    using (var warmupBoot = new RpgMapSceneBootstrapper(
                        initialMapId: specs[w].MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var warmupPanel = new RpgMapCacheAndShortcutHudPanel(root.transform, warmupBoot))
                    {
                        warmupPanel.Show();
                        warmupPanel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts);
                        warmupPanel.Hide();
                    }
                }

                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                for (int i = 0; i < specs.Count; i++)
                {
                    RpgExpandedMapSpec spec = specs[i];
                    var regionRoot = new GameObject("RegionCacheShortcut_" + spec.MapId);
                    regionRoot.transform.SetParent(root.transform, false);
                    try
                    {
                        IReadOnlyList<RpgSupplyCacheDef> caches = RpgMapContentCatalog.GetCaches(spec.MapId);
                        IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgMapContentCatalog.GetShortcuts(spec.MapId);
                        Assert.Greater(caches.Count, 0, $"Expected hidden caches on {spec.MapId}.");
                        Assert.Greater(shortcuts.Count, 0, $"Expected shortcuts on {spec.MapId}.");

                        using (var boot = new RpgMapSceneBootstrapper(
                            initialMapId: spec.MapId,
                            overrideTileSlices: new Sprite[] { null }))
                        using (var panel = new RpgMapCacheAndShortcutHudPanel(regionRoot.transform, boot))
                        {
                            Assert.IsTrue(panel.Show(), $"CacheAndShortcutHudPanel failed to show on {spec.MapId}.");
                            Assert.IsTrue(panel.IsVisible);
                            Assert.AreEqual(RpgMapCacheShortcutTab.HiddenCaches, panel.ActiveTab);
                            Assert.IsFalse(panel.IncompleteOnly);
                            Assert.AreEqual(caches.Count, panel.DisplayedRowCount);
                            Assert.AreEqual(caches.Count, panel.LastProgressSummary.TotalCacheCount);
                            Assert.AreEqual(shortcuts.Count, panel.LastProgressSummary.TotalShortcutCount);
                            Assert.AreEqual(0, panel.LootedCacheCount);
                            Assert.AreEqual(0, panel.UnlockedShortcutCount);
                            Assert.Greater(panel.RemainingCacheSaltSilver, 0);
                            Assert.AreEqual(panel.LastProgressSummary.RemainingCacheSaltSilver, panel.RemainingCacheSaltSilver);
                            StringAssert.Contains(spec.DisplayNameZh, panel.HeaderText);
                            StringAssert.Contains("【秘藏与捷径】", panel.ProgressSummaryText);
                            StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "未领补给盐银" : "Unclaimed cache Salt-Silver", panel.SummaryText);
                            Assert.IsNotEmpty(panel.NearestIncompleteId);
                            Assert.GreaterOrEqual(panel.NearestIncompleteDistanceTiles, 0f);
                            Assert.IsFalse(string.IsNullOrEmpty(panel.NearestIncompleteLabelZh));

                            // Switch to Shortcuts tab and unlock first shortcut dynamically.
                            Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                            Assert.AreEqual(RpgMapCacheShortcutTab.Shortcuts, panel.ActiveTab);
                            Assert.AreEqual(shortcuts.Count, panel.DisplayedRowCount);
                            Assert.IsNotEmpty(panel.NearestIncompleteId);

                            var triggerPos = new Vector2(
                                shortcuts[0].TriggerTile.x + 0.5f,
                                shortcuts[0].TriggerTile.y + 0.5f);
                            Assert.IsTrue(boot.Driver.Facade.ActivityDirector.CachesAndShortcuts
                                .TryUnlockNearbyShortcut(triggerPos, 6f, out _));

                            panel.Refresh();
                            Assert.AreEqual(1, panel.UnlockedShortcutCount);
                            Assert.AreEqual(1, panel.LastProgressSummary.UnlockedShortcutCount);
                            Assert.AreEqual(shortcuts.Count - 1, panel.LastProgressSummary.LockedShortcutCount);
                            Assert.AreEqual(shortcuts.Count, panel.DisplayedRowCount);
                            string expectedShortcutProgress = (RpgUiLocalization.Language == RpgUiLocalization.Chinese
                                ? "捷径 1/"
                                : "shortcuts 1/") + shortcuts.Count;
                            StringAssert.Contains(expectedShortcutProgress, panel.HeaderText);

                            // IncompleteOnly hides unlocked shortcut (N -> N - 1) and restores cleanly.
                            Assert.IsTrue(panel.TrySetIncompleteOnly(true));
                            Assert.IsTrue(panel.IncompleteOnly);
                            Assert.AreEqual(shortcuts.Count - 1, panel.DisplayedRowCount);

                            Assert.IsTrue(panel.TrySetIncompleteOnly(false));
                            Assert.IsFalse(panel.IncompleteOnly);
                            Assert.AreEqual(shortcuts.Count, panel.DisplayedRowCount);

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
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FourRegion_CacheAndShortcutHudPanel_RespectsHiddenAncestorCanvasGroupLockAndPostDisposeGuard()
        {
            var root = new GameObject("MapFourRegionCacheShortcutGuardRoot");
            RpgMapCacheAndShortcutHudPanel disposedPanel = null;
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot))
                {
                    disposedPanel = panel;

                    // Hidden panel rejects tab switch and IncompleteOnly toggle.
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsFalse(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                    Assert.IsFalse(panel.TrySetIncompleteOnly(true));

                    Assert.IsTrue(panel.Show());
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;

                    Assert.IsFalse(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                    Assert.IsFalse(panel.TrySetIncompleteOnly(true));
                    Assert.AreEqual(RpgMapCacheShortcutTab.HiddenCaches, panel.ActiveTab);
                    Assert.IsFalse(panel.IncompleteOnly);

                    group.interactable = true;
                    Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                    Assert.IsTrue(panel.TrySetIncompleteOnly(true));
                    Assert.AreEqual(RpgMapCacheShortcutTab.Shortcuts, panel.ActiveTab);
                    Assert.IsTrue(panel.IncompleteOnly);
                    Assert.IsTrue(panel.Hide());
                    Assert.IsFalse(panel.IsVisible);
                }

                Assert.IsNotNull(disposedPanel);
                Assert.IsTrue(disposedPanel.IsDisposed);
                Assert.IsFalse(disposedPanel.IsVisible);
                Assert.IsFalse(disposedPanel.TrySelectTab(RpgMapCacheShortcutTab.HiddenCaches));
                Assert.IsFalse(disposedPanel.TrySetIncompleteOnly(false));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
