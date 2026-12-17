using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapCacheAndShortcutHudPanelTests
    {
        [Test]
        public void CacheShortcutStatusBarLocalizesLiveInLandscapeAndPortraitWithoutRebuildingRows()
        {
            var root = new GameObject("CacheShortcutStatusLocale");
            string oldLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot);
                try
                {
                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Assert.IsTrue(panel.Show(RpgMapCacheShortcutTab.HiddenCaches));
                    var canvas = root.transform.Find("MapCacheAndShortcutHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("CacheShortcutModalBox");
                    var summary = modal.Find("SummaryLabel").GetComponent<Text>();
                    var rows = modal.Find("CacheShortcutRows");
                    var facade = boot.Driver.Facade;
                    Vector2 playerPos = facade.Session.Host.PlayerPosition;
                    int tileX = Mathf.FloorToInt(playerPos.x);
                    int tileY = Mathf.FloorToInt(playerPos.y);
                    int clamps = facade.BountyAndSupply.GetOwnedSupplyCount("iron_clamps");
                    int remaining = panel.RemainingCacheSaltSilver;
                    int balance = facade.BountyAndSupply.SaltSilverBalance;
                    string expectedZh = $"当前坐标：{tileX},{tileY}｜随身便携修桥铁件：{clamps}｜未领补给盐银：{remaining}";
                    string expectedEn = $"Position: {tileX},{tileY} | Portable bridge clamps: {clamps} | Unclaimed cache Salt-Silver: {remaining}";

                    Assert.AreEqual(expectedZh, panel.SummaryText);
                    Assert.AreEqual(expectedZh, summary.text);
                    Transform firstRow = rows.GetChild(0);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreEqual(expectedEn, panel.SummaryText);
                    Assert.AreEqual(expectedEn, summary.text);
                    Assert.AreSame(firstRow, rows.GetChild(0));
                    Assert.AreEqual(remaining, panel.RemainingCacheSaltSilver);
                    Assert.AreEqual(balance, facade.BountyAndSupply.SaltSilverBalance);
                    Canvas.ForceUpdateCanvases();
                    Assert.LessOrEqual(summary.preferredHeight, summary.rectTransform.rect.height + 1f, summary.text);

                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(expectedEn, panel.SummaryText);
                    Assert.AreEqual(expectedEn, summary.text);
                    Assert.LessOrEqual(summary.preferredHeight, summary.rectTransform.rect.height + 1f, summary.text);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-status-320x568-en", 320, 568);

                    Transform portraitRow = rows.GetChild(0);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreEqual(expectedZh, panel.SummaryText);
                    Assert.AreEqual(expectedZh, summary.text);
                    Assert.AreSame(portraitRow, rows.GetChild(0));
                    Assert.AreEqual(remaining, panel.RemainingCacheSaltSilver);
                    Assert.AreEqual(balance, facade.BountyAndSupply.SaltSilverBalance);
                }
                finally
                {
                    panel.Dispose();
                }

                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CacheShortcutHeadingLocalizesLiveInLandscapeAndPortraitWithoutRebuildingRows()
        {
            var root = new GameObject("CacheShortcutHeadingLocale");
            string oldLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot);
                try
                {
                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Assert.IsTrue(panel.Show(RpgMapCacheShortcutTab.HiddenCaches));
                    var canvas = root.transform.Find("MapCacheAndShortcutHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("CacheShortcutModalBox");
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var rows = modal.Find("CacheShortcutRows");
                    string mapName = boot.Driver.Facade.Session.Host.Layout.Spec.DisplayNameZh;
                    string expectedZh = $"{mapName} · 秘藏补给与捷径图谱（补给 0/12｜捷径 0/4）";
                    string expectedEn = $"{mapName} · Hidden Caches & Shortcuts (caches 0/12 | shortcuts 0/4)";

                    Assert.AreEqual(expectedZh, panel.HeaderText);
                    Assert.AreEqual(expectedZh, header.text);
                    Transform firstRow = rows.GetChild(0);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreEqual(expectedEn, panel.HeaderText);
                    Assert.AreEqual(expectedEn, header.text);
                    Assert.AreSame(firstRow, rows.GetChild(0));
                    Canvas.ForceUpdateCanvases();
                    Assert.IsFalse(header.resizeTextForBestFit);
                    Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f, header.text);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-heading-960x540-en", 960, 540);

                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(expectedEn, panel.HeaderText);
                    Assert.AreEqual(mapName, header.text);
                    Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f, header.text);

                    Transform portraitRow = rows.GetChild(0);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreEqual(expectedZh, panel.HeaderText);
                    Assert.AreEqual(mapName, header.text);
                    Assert.AreSame(portraitRow, rows.GetChild(0));
                }
                finally
                {
                    panel.Dispose();
                }

                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CacheNavigationFollowsLocaleWithoutRetiringRowsOrChangingTracking()
        {
            var root = new GameObject("CacheNavigationLocale");
            string oldLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                Assert.That(panel.Show(RpgMapCacheShortcutTab.HiddenCaches), Is.True);
                var canvas = root.transform.Find("MapCacheAndShortcutHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("CacheShortcutModalBox");
                var filterButton = modal.Find("IncompleteFilter").GetComponent<Button>();
                filterButton.onClick.Invoke();
                Assert.That(panel.IncompleteOnly, Is.True);
                var rows = modal.Find("CacheShortcutRows");
                Assert.That(panel.DisplayedRowCount, Is.GreaterThan(0));
                Transform shown = rows.GetChild(rows.childCount - 1);
                string nearest = panel.NearestIncompleteId;
                int balance = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                Text ControlLabel(string name)
                {
                    Transform caption = modal.Find(name + "/Text");
                    Assert.That(caption, Is.Not.Null, name + " caption");
                    var text = caption.GetComponent<Text>();
                    Assert.That(text, Is.Not.Null, name + " text component");
                    return text;
                }
                string Caption(string name) => ControlLabel(name).text;
                void AssertLabelsFit()
                {
                    Canvas.ForceUpdateCanvases();
                    foreach (string name in new[] { "Tab_HiddenCaches", "Tab_Shortcuts", "IncompleteFilter" })
                    {
                        Text text = ControlLabel(name);
                        var gen = new TextGenerator();
                        var bounds = text.rectTransform.rect.size;
                        Assert.That(bounds.x, Is.Positive, name);
                        Assert.That(bounds.y, Is.Positive, name);
                        var settings = text.GetGenerationSettings(bounds);
                        settings.verticalOverflow = VerticalWrapMode.Overflow;
                        Assert.That(gen.Populate(text.text, settings), Is.True, name);
                        Assert.That(text.cachedTextGenerator.characterCountVisible,
                            Is.EqualTo(gen.characterCountVisible), name + ": all glyphs must be visible");
                    }
                }
                Assert.That(Caption("IncompleteFilter"), Is.EqualTo("显示全部"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(Caption("Tab_HiddenCaches"), Is.EqualTo("Hidden caches"));
                Assert.That(Caption("Tab_Shortcuts"), Is.EqualTo("Shortcuts"));
                Assert.That(Caption("IncompleteFilter"), Is.EqualTo("Show all"));
                Assert.That(rows.GetChild(rows.childCount - 1), Is.SameAs(shown));
                Assert.That(shown.gameObject.activeInHierarchy, Is.True);
                Assert.That(panel.ActiveTab, Is.EqualTo(RpgMapCacheShortcutTab.HiddenCaches));
                Assert.That(panel.IncompleteOnly, Is.True);
                Assert.That(panel.NearestIncompleteId, Is.EqualTo(nearest));
                Assert.That(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(balance));
                AssertLabelsFit();
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-navigation-320x568-en", 320, 568);
                panel.ApplyLayoutForViewportAspect(960f / 540f);
                AssertLabelsFit();
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                AssertLabelsFit();
                int beforeTabChange = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                modal.Find("Tab_Shortcuts").GetComponent<Button>().onClick.Invoke();
                Assert.That(panel.ActiveTab, Is.EqualTo(RpgMapCacheShortcutTab.Shortcuts));
                Assert.That(panel.IncompleteOnly, Is.True);
                Assert.That(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(beforeTabChange));
                Assert.That(rows.childCount, Is.GreaterThan(0));
                Transform selectedShortcut = rows.GetChild(rows.childCount - 1);
                string selectedNearest = panel.NearestIncompleteId;

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(Caption("Tab_Shortcuts"), Is.EqualTo("可解锁捷径"));
                Assert.That(rows.GetChild(rows.childCount - 1), Is.SameAs(selectedShortcut));
                Assert.That(panel.ActiveTab, Is.EqualTo(RpgMapCacheShortcutTab.Shortcuts));
                Assert.That(panel.NearestIncompleteId, Is.EqualTo(selectedNearest));
                AssertLabelsFit();
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-navigation-320x568-zh", 320, 568);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CompletedCacheAndShortcutEmptyStatesFollowLiveLocaleWithoutChangingProgress()
        {
            var root = new GameObject("CacheShortcutCompleteLocale");
            string oldLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                var facade = boot.Driver.Facade;
                var controller = facade.ActivityDirector.CachesAndShortcuts;
                foreach (var cache in RpgMapContentCatalog.GetCaches(facade.CurrentMapId))
                {
                    var tile = new Vector2(cache.Tile.x + 0.5f, cache.Tile.y + 0.5f);
                    Assert.That(controller.TryLootNearbyCache(tile, 0.5f, out var looted), Is.True, cache.Id);
                    Assert.That(looted.Id, Is.EqualTo(cache.Id));
                }
                foreach (var shortcut in RpgMapContentCatalog.GetShortcuts(facade.CurrentMapId))
                {
                    var tile = new Vector2(shortcut.TriggerTile.x + 0.5f, shortcut.TriggerTile.y + 0.5f);
                    Assert.That(controller.TryUnlockNearbyShortcut(tile, 0.5f, out var unlocked), Is.True, shortcut.Id);
                    Assert.That(unlocked.Id, Is.EqualTo(shortcut.Id));
                }
                Assert.That(controller.LootedCacheCount, Is.Positive);
                Assert.That(controller.UnlockedShortcutCount, Is.Positive);
                int balance = facade.BountyAndSupply.SaltSilverBalance;
                using var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                Assert.That(panel.Show(RpgMapCacheShortcutTab.HiddenCaches), Is.True);
                Assert.That(panel.TrySetIncompleteOnly(true), Is.True);
                var canvas = root.transform.Find("MapCacheAndShortcutHudPanel").GetComponent<Canvas>();
                var empty = canvas.transform.Find("CacheShortcutModalBox/EmptyStateLabel").GetComponent<Text>();

                void AssertComplete(RpgMapCacheShortcutTab tab, string expected, string expectedZh)
                {
                    Assert.That(panel.ActiveTab, Is.EqualTo(tab));
                    Assert.That(panel.IncompleteOnly, Is.True);
                    Assert.That(panel.DisplayedRowCount, Is.Zero);
                    Assert.That(panel.NearestIncompleteId, Is.Empty);
                    Assert.That(panel.NearestIncompleteLabelZh, Is.EqualTo(expectedZh));
                    Assert.That(panel.LootedCacheCount, Is.EqualTo(controller.TotalCacheCount));
                    Assert.That(panel.UnlockedShortcutCount, Is.EqualTo(controller.TotalShortcutCount));
                    Assert.That(panel.RemainingCacheSaltSilver, Is.Zero);
                    Assert.That(facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(balance));
                    Assert.That(empty.gameObject.activeInHierarchy, Is.True);
                    Assert.That(empty.text, Is.EqualTo(expected));
                    Canvas.ForceUpdateCanvases();
                    Assert.That(empty.preferredHeight, Is.LessThanOrEqualTo(empty.rectTransform.rect.height + 1f));
                }

                const string cachesZh = "本境补给箱已全部开启";
                const string shortcutsZh = "本境捷径已全部打通";
                const string cachesEn = "Every cache in this region is open";
                const string shortcutsEn = "Every shortcut in this region is open";
                AssertComplete(RpgMapCacheShortcutTab.HiddenCaches, cachesZh, cachesZh);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-complete-caches-320x568-zh", 320, 568);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertComplete(RpgMapCacheShortcutTab.HiddenCaches, cachesEn, cachesZh);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-complete-caches-320x568-en", 320, 568);

                Assert.That(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts), Is.True);
                AssertComplete(RpgMapCacheShortcutTab.Shortcuts, shortcutsEn, shortcutsZh);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-complete-shortcuts-320x568-en", 320, 568);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertComplete(RpgMapCacheShortcutTab.Shortcuts, shortcutsZh, shortcutsZh);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-complete-shortcuts-320x568-zh", 320, 568);

                Assert.That(panel.TrySetIncompleteOnly(false), Is.True);
                Assert.That(panel.DisplayedRowCount, Is.EqualTo(controller.TotalShortcutCount));
                Assert.That(empty.gameObject.activeSelf, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(panel.DisplayedRowCount, Is.EqualTo(controller.TotalShortcutCount));
                Assert.That(empty.gameObject.activeSelf, Is.False);
                Assert.That(panel.TrySetIncompleteOnly(true), Is.True);
                AssertComplete(RpgMapCacheShortcutTab.Shortcuts, shortcutsEn, shortcutsZh);
                panel.ApplyLayoutForViewportAspect(16f / 9f);
                AssertComplete(RpgMapCacheShortcutTab.Shortcuts, shortcutsEn, shortcutsZh);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CacheAndShortcutHudPanel_RejectsUnknownTabWithoutChangingTrackingOrVisibility()
        {
            var root = new GameObject("CacheShortcutUnknownTabRoot");
            try
            {
                foreach (var spec in RpgExpandedWorldScale.AllSpecs)
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot))
                    {
                        var invalid = (RpgMapCacheShortcutTab)255;
                        Assert.IsFalse(panel.Show(invalid));
                        Assert.IsFalse(panel.IsVisible);
                        Assert.AreEqual(RpgMapCacheShortcutTab.HiddenCaches, panel.ActiveTab);

                        Assert.IsTrue(panel.Show(RpgMapCacheShortcutTab.HiddenCaches));
                        Assert.IsTrue(panel.TrySetIncompleteOnly(true));
                        int rows = panel.DisplayedRowCount;
                        string header = panel.HeaderText;
                        string summary = panel.SummaryText;
                        string nearest = panel.NearestIncompleteId;
                        float distance = panel.NearestIncompleteDistanceTiles;
                        Assert.IsFalse(panel.TrySelectTab(invalid));
                        Assert.IsFalse(panel.Show(invalid));
                        Assert.IsTrue(panel.IsVisible);
                        Assert.AreEqual(RpgMapCacheShortcutTab.HiddenCaches, panel.ActiveTab);
                        Assert.IsTrue(panel.IncompleteOnly);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(summary, panel.SummaryText);
                        Assert.AreEqual(nearest, panel.NearestIncompleteId);
                        Assert.AreEqual(distance, panel.NearestIncompleteDistanceTiles);
                        Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                        Assert.AreEqual(RpgMapCacheShortcutTab.Shortcuts, panel.ActiveTab);

                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.Show(invalid));
                        Assert.IsFalse(panel.IsVisible);
                        Assert.AreEqual(RpgMapCacheShortcutTab.Shortcuts, panel.ActiveTab);
                        Assert.IsTrue(panel.Show());
                        Assert.AreEqual(RpgMapCacheShortcutTab.Shortcuts, panel.ActiveTab);
                    }
                    Assert.AreEqual(0, root.transform.childCount, spec.MapId.ToString());
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CacheAndShortcutHudPanel_DisabledCanvasRejectsTabAndFilterUntilRestored()
        {
            var root = new GameObject("CacheShortcutDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapCacheAndShortcutHudPanel").GetComponent<Canvas>();
                    var button = canvas.transform.Find("CacheShortcutModalBox/Tab_Shortcuts").GetComponent<Button>();
                    var action = button.onClick;
                    string header = panel.HeaderText;
                    string summary = panel.SummaryText;
                    string nearest = panel.NearestIncompleteId;
                    string label = panel.NearestIncompleteLabelZh;
                    float distance = panel.NearestIncompleteDistanceTiles;
                    int remaining = panel.RemainingCacheSaltSilver;
                    Assert.AreEqual(12, panel.DisplayedRowCount);

                    canvas.enabled = false;
                    Assert.IsTrue(button.IsInteractable());
                    action.Invoke();
                    Assert.IsFalse(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                    Assert.IsFalse(panel.TrySetIncompleteOnly(true));
                    Assert.AreEqual(RpgMapCacheShortcutTab.HiddenCaches, panel.ActiveTab);
                    Assert.IsFalse(panel.IncompleteOnly);
                    Assert.AreEqual(12, panel.DisplayedRowCount);
                    Assert.AreEqual(header, panel.HeaderText);
                    Assert.AreEqual(summary, panel.SummaryText);
                    Assert.AreEqual(nearest, panel.NearestIncompleteId);
                    Assert.AreEqual(label, panel.NearestIncompleteLabelZh);
                    Assert.AreEqual(distance, panel.NearestIncompleteDistanceTiles);
                    Assert.AreEqual(remaining, panel.RemainingCacheSaltSilver);

                    // World progress can still update independently of hidden input.
                    Assert.IsTrue(boot.Driver.Facade.ActivityDirector.CachesAndShortcuts
                        .TryUnlockNearbyShortcut(new Vector2(380.5f, 920.5f), 6f, out _));
                    panel.Refresh();
                    Assert.AreEqual(1, panel.UnlockedShortcutCount);
                    Assert.AreEqual(RpgMapCacheShortcutTab.HiddenCaches, panel.ActiveTab);

                    canvas.enabled = true;
                    action.Invoke();
                    Assert.AreEqual(RpgMapCacheShortcutTab.Shortcuts, panel.ActiveTab);
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.TrySetIncompleteOnly(true));
                    Assert.AreEqual(3, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.HiddenCaches));
                    Assert.AreEqual(12, panel.DisplayedRowCount);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CacheAndShortcutHudPanel_ListsAllCachesAndShortcutsTracksProgressAndZeroLeak()
        {
            var root = new GameObject("MapCacheAndShortcutHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapCacheAndShortcutHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts);
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot))
                {
                    // Hidden panel rejects tab switch, incomplete filter, AND direct stale tab callbacks cleanly.
                    Assert.IsFalse(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                    Assert.IsFalse(panel.TrySetIncompleteOnly(true));
                    Button shortcutsTabBtn = root.transform
                        .Find("MapCacheAndShortcutHudPanel/CacheShortcutModalBox/Tab_Shortcuts")
                        .GetComponent<Button>();
                    shortcutsTabBtn.onClick.Invoke();
                    Assert.AreEqual(RpgMapCacheShortcutTab.HiddenCaches, panel.ActiveTab);

                    Assert.IsTrue(panel.Show());
                    Assert.AreEqual(RpgMapCacheShortcutTab.HiddenCaches, panel.ActiveTab);
                    Assert.IsFalse(panel.IncompleteOnly);
                    // EchoWell has 12 hidden caches and 4 shortcuts.
                    Assert.AreEqual(12, panel.DisplayedRowCount);
                    Assert.AreEqual(0, panel.LootedCacheCount);
                    Assert.AreEqual(0, panel.UnlockedShortcutCount);
                    Assert.AreEqual(12, panel.LastProgressSummary.TotalCacheCount);
                    Assert.AreEqual(4, panel.LastProgressSummary.TotalShortcutCount);
                    StringAssert.Contains("【秘藏与捷径】", panel.ProgressSummaryText);
                    Assert.Greater(panel.RemainingCacheSaltSilver, 0);
                    Assert.IsNotEmpty(panel.NearestIncompleteId);
                    Assert.GreaterOrEqual(panel.NearestIncompleteDistanceTiles, 0f);
                    Assert.IsFalse(string.IsNullOrEmpty(panel.NearestIncompleteLabelZh));
                    StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "未领补给盐银" : "Unclaimed cache Salt-Silver", panel.SummaryText);

                    // Parent CanvasGroup lock prevents tab switch, incomplete filter, AND direct stale tab callbacks cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                    Assert.IsFalse(panel.TrySetIncompleteOnly(true));
                    shortcutsTabBtn.onClick.Invoke();
                    Assert.AreEqual(RpgMapCacheShortcutTab.HiddenCaches, panel.ActiveTab);
                    Assert.IsFalse(panel.IncompleteOnly);
                    group.interactable = true;

                    // Switch to Shortcuts tab -> 4 shortcut rows.
                    Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                    Assert.AreEqual(RpgMapCacheShortcutTab.Shortcuts, panel.ActiveTab);
                    Assert.AreEqual(4, panel.DisplayedRowCount);

                    // Unlock shortcut sw_sc_entry_north at (380, 920) and verify counter & IncompleteOnly filter updates.
                    Assert.IsTrue(boot.Driver.Facade.ActivityDirector.CachesAndShortcuts
                        .TryUnlockNearbyShortcut(new Vector2(380.5f, 920.5f), 6f, out _));
                    panel.Refresh();
                    Assert.AreEqual(1, panel.UnlockedShortcutCount);
                    Assert.AreEqual(1, panel.LastProgressSummary.UnlockedShortcutCount);
                    Assert.AreEqual(3, panel.LastProgressSummary.LockedShortcutCount);
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    string expectedShortcutProgress = RpgUiLocalization.Language == RpgUiLocalization.Chinese
                        ? "捷径 1/4"
                        : "shortcuts 1/4";
                    Assert.IsTrue(panel.HeaderText.Contains(expectedShortcutProgress), panel.HeaderText);

                    Assert.IsTrue(panel.TrySetIncompleteOnly(true));
                    Assert.IsTrue(panel.IncompleteOnly);
                    Assert.AreEqual(3, panel.DisplayedRowCount);
                    Assert.IsNotEmpty(panel.NearestIncompleteId);
                    Assert.IsFalse(string.IsNullOrEmpty(panel.NearestIncompleteLabelZh));

                    Assert.IsTrue(panel.TrySetIncompleteOnly(false));
                    Assert.AreEqual(4, panel.DisplayedRowCount);

                    Assert.IsTrue(panel.Hide());
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsFalse(panel.TrySelectTab(RpgMapCacheShortcutTab.HiddenCaches));
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CacheAndShortcutRowsLocalizeLiveWithoutRebuildingRows()
        {
            var root = new GameObject("CacheShortcutRowsLocale");
            string oldLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot);
                try
                {
                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Assert.IsTrue(panel.Show(RpgMapCacheShortcutTab.HiddenCaches));
                    var modal = root.transform.Find("MapCacheAndShortcutHudPanel/CacheShortcutModalBox");
                    var rows = modal.Find("CacheShortcutRows");
                    Assert.Greater(rows.childCount, 0);

                    Transform firstCacheRow = rows.GetChild(0);
                    Text cacheLabel = firstCacheRow.Find("Label").GetComponent<Text>();
                    string nearestCacheZh = panel.NearestIncompleteLabelZh;
                    StringAssert.StartsWith("[未开启]", cacheLabel.text);
                    StringAssert.Contains("盐银 +", cacheLabel.text);
                    StringAssert.Contains("方位：", cacheLabel.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreSame(firstCacheRow, rows.GetChild(0));
                    StringAssert.StartsWith("[Unopened]", cacheLabel.text);
                    StringAssert.Contains("Salt-Silver +", cacheLabel.text);
                    StringAssert.Contains("Bearing:", cacheLabel.text);
                    Assert.AreEqual(nearestCacheZh, panel.NearestIncompleteLabelZh);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreSame(firstCacheRow, rows.GetChild(0));
                    StringAssert.StartsWith("[未开启]", cacheLabel.text);
                    StringAssert.Contains("盐银 +", cacheLabel.text);

                    Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                    Assert.Greater(rows.childCount, 0);

                    Transform firstShortcutRow = rows.GetChild(0);
                    Text shortcutLabel = firstShortcutRow.Find("Label").GetComponent<Text>();
                    string nearestShortcutZh = panel.NearestIncompleteLabelZh;
                    StringAssert.StartsWith("[未解锁]", shortcutLabel.text);
                    StringAssert.Contains("方位：", shortcutLabel.text);
                    StringAssert.Contains("抵达触发点按交互键打通捷径通道", shortcutLabel.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreSame(firstShortcutRow, rows.GetChild(0));
                    StringAssert.StartsWith("[Locked]", shortcutLabel.text);
                    StringAssert.Contains("Bearing:", shortcutLabel.text);
                    StringAssert.Contains("Reach the trigger point and press Interact to open the shortcut", shortcutLabel.text);
                    Assert.AreEqual(nearestShortcutZh, panel.NearestIncompleteLabelZh);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreSame(firstShortcutRow, rows.GetChild(0));
                    StringAssert.StartsWith("[未解锁]", shortcutLabel.text);
                    StringAssert.Contains("抵达触发点按交互键打通捷径通道", shortcutLabel.text);
                }
                finally
                {
                    panel.Dispose();
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
