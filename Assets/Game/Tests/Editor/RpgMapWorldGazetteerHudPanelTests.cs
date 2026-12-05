using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWorldGazetteerHudPanelTests
    {
        [Test]
        public void GazetteerSearchLetsPlayersReachResultsBeyondTheFirstTwelve()
        {
            var root = new GameObject("GazetteerSearchPages");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    const string keyword = "_c"; // Authored cache-ID prefix in all four maps.
                    var expected = RpgMapWorldGazetteerService.SearchGazetteer(keyword);
                    Assert.That(expected.Count, Is.GreaterThan(12));
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.TrySearch(keyword, false));
                    var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("GazetteerModalBox");
                    var pager = modal.Find("GazetteerSearchPager");
                    var previous = pager.Find("PreviousSearchPage").GetComponent<Button>();
                    var next = pager.Find("NextSearchPage").GetComponent<Button>();
                    var rows = modal.Find("GazetteerRows");
                    Assert.That(previous.IsInteractable(), Is.False);
                    Assert.That(next.IsInteractable(), Is.True);
                    Assert.That(panel.DisplayedRowCount, Is.EqualTo(12));
                    Assert.That(rows.Find("GazetteerHit_0_" + expected[0].Id), Is.Not.Null);
                    SoundwellSmokeHost.CaptureStoryCanvas(canvas, "map-gazetteer-search-page-one");

                    next.onClick.Invoke();
                    Assert.That(previous.IsInteractable(), Is.True);
                    Assert.That(rows.Find("GazetteerHit_0_" + expected[12].Id), Is.Not.Null);
                    Assert.That(panel.LastSearchHitCount, Is.EqualTo(expected.Count));
                    SoundwellSmokeHost.CaptureStoryCanvas(canvas, "map-gazetteer-search-page-two");
                    previous.onClick.Invoke();
                    Assert.That(rows.Find("GazetteerHit_0_" + expected[0].Id), Is.Not.Null);
                    Assert.IsTrue(panel.TrySearch("声井测绘初录", false));
                    Assert.That(panel.LastSearchHitCount, Is.EqualTo(1));
                    Assert.That(pager.gameObject.activeSelf, Is.False);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GazetteerSearchTab_AcceptsPlayerEnteredKeywordsAndClearResetsItsField()
        {
            var root = new GameObject("Gazetteer typed search");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("GazetteerModalBox");
                    var input = modal.Find("GazetteerKeywordInput").GetComponent<UnityEngine.UI.InputField>();
                    var search = modal.Find("SubmitGazetteerSearchButton").GetComponent<UnityEngine.UI.Button>();
                    Assert.IsFalse(input.gameObject.activeInHierarchy);
                    Assert.IsTrue(panel.TrySelectTab(RpgMapGazetteerHudTab.SearchResults));
                    Assert.IsTrue(input.gameObject.activeInHierarchy);
                    input.text = "港区航标巡查";
                    search.onClick.Invoke();
                    Assert.AreEqual("港区航标巡查", panel.SearchQuery);
                    Assert.GreaterOrEqual(panel.LastSearchHitCount, 1);
                    Assert.AreEqual(RpgWorldMapId.Soundwell, boot.Driver.Facade.CurrentMapId);
                    SoundwellSmokeHost.CaptureStoryCanvas(canvas, "map-gazetteer-typed-search-zh");
                    Assert.IsTrue(panel.TryClickClearSearch());
                    Assert.IsEmpty(input.text);
                    Assert.IsEmpty(panel.SearchQuery);
                    Assert.AreEqual(0, panel.LastSearchHitCount);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldGazetteerHudPanel_AllFourRegions_RoutePreferenceButtonUsesLiveCardsAndRespectsInputGuards()
        {
            var font = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("GazetteerRouteButton_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                    {
                        var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                        var button = canvas.transform.Find("GazetteerModalBox/ToggleRoutePreferenceButton").GetComponent<Button>();
                        var label = button.GetComponentInChildren<Text>(true);
                        Assert.AreSame(font, label.font);
                        button.onClick.Invoke();
                        Assert.IsFalse(panel.PreferSafestRoute, "Hidden callback must not change route preference.");
                        Assert.IsTrue(panel.Show());
                        Canvas.ForceUpdateCanvases();
                        Assert.AreEqual("路径：最短耗时", label.text);
                        button.onClick.Invoke();
                        Assert.IsTrue(panel.PreferSafestRoute);
                        Assert.AreEqual("路径：避险优先", label.text);
                        StringAssert.Contains("路径：避险优先", panel.StatusText);
                        Assert.AreEqual(4, panel.LastCards.Count);
                        Assert.AreEqual(4, panel.DisplayedRowCount);
                        foreach (char glyph in label.text)
                            Assert.IsTrue(font.HasCharacter(glyph), "Missing route label glyph: " + glyph);
                        Assert.GreaterOrEqual(label.rectTransform.rect.width + 1f, label.preferredWidth);
                        Assert.GreaterOrEqual(label.rectTransform.rect.height + 1f, label.preferredHeight);
                        canvas.enabled = false;
                        button.onClick.Invoke();
                        Assert.IsTrue(panel.PreferSafestRoute);
                        canvas.enabled = true;
                        var group = root.AddComponent<CanvasGroup>();
                        group.interactable = false;
                        button.onClick.Invoke();
                        Assert.IsTrue(panel.PreferSafestRoute);
                        group.interactable = true;
                        button.onClick.Invoke();
                        Assert.IsFalse(panel.PreferSafestRoute);
                        Assert.AreEqual("路径：最短耗时", label.text);
                        StringAssert.Contains("路径：最短耗时", panel.StatusText);
                        Assert.IsTrue(panel.TrySearch("港区航标巡查", false));
                        int hits = panel.LastSearchHitCount;
                        button.onClick.Invoke();
                        Assert.IsTrue(panel.PreferSafestRoute);
                        Assert.AreEqual(RpgMapGazetteerHudTab.SearchResults, panel.ActiveTab);
                        Assert.AreEqual("港区航标巡查", panel.SearchQuery);
                        Assert.AreEqual(hits, panel.LastSearchHitCount);
                        Assert.IsTrue(panel.TrySelectTab(RpgMapGazetteerHudTab.RegionOverview));
                        StringAssert.Contains("路径：避险优先", panel.StatusText);
                        SoundwellSmokeHost.CaptureStoryCanvas(canvas, "map-gazetteer-route-" + spec.MapId + "-zh");
                        boot.Dispose();
                        button.onClick.Invoke();
                        Assert.IsTrue(panel.PreferSafestRoute);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void WorldGazetteerHudPanel_AllFourRegions_RejectsInvalidTabAndDisposedOwner()
        {
            var invalidTab = (RpgMapGazetteerHudTab)255;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("GazetteerDisposedOwner_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                    {
                        Assert.IsFalse(panel.Show(invalidTab));
                        Assert.IsFalse(panel.IsVisible);
                        Assert.AreEqual(RpgMapGazetteerHudTab.RegionOverview, panel.ActiveTab);
                        Assert.IsTrue(panel.Show());
                        Assert.IsTrue(panel.TrySearch("港区航标巡查", filterActiveMapOnly: false));
                        Assert.IsTrue(panel.TrySetPreferSafestRoute(true));
                        var canvas = root.transform.Find("MapWorldGazetteerHudPanel");
                        var modal = canvas.Find("GazetteerModalBox");
                        var overview = modal.Find("Tab_RegionOverview").GetComponent<Button>();
                        var scope = modal.Find("ToggleSearchScopeButton").GetComponent<Button>();
                        var clear = modal.Find("ClearSearchButton").GetComponent<Button>();
                        var close = modal.Find("CloseGazetteerButton").GetComponent<Button>();
                        int rows = panel.DisplayedRowCount;
                        int hits = panel.LastSearchHitCount;
                        string query = panel.SearchQuery;
                        string header = panel.HeaderText;
                        string status = panel.StatusText;

                        Assert.IsFalse(panel.TrySelectTab(invalidTab));
                        Assert.IsFalse(panel.Show(invalidTab));
                        Assert.IsTrue(panel.IsVisible);
                        Assert.AreEqual(RpgMapGazetteerHudTab.SearchResults, panel.ActiveTab);
                        Assert.AreEqual(status, panel.StatusText);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);

                        boot.Dispose();
                        overview.onClick.Invoke();
                        scope.onClick.Invoke();
                        clear.onClick.Invoke();
                        close.onClick.Invoke();
                        Assert.IsFalse(panel.TrySelectTab(RpgMapGazetteerHudTab.RegionOverview));
                        Assert.IsFalse(panel.TrySearch("声井测绘初录", true));
                        Assert.IsFalse(panel.TryToggleSafestRoute());
                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.Show(RpgMapGazetteerHudTab.RegionOverview));
                        Assert.IsFalse(panel.Show());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        panel.Refresh();
                        Assert.AreEqual(RpgMapGazetteerHudTab.SearchResults, panel.ActiveTab);
                        Assert.IsFalse(panel.FilterActiveMapOnly);
                        Assert.IsTrue(panel.PreferSafestRoute);
                        Assert.AreEqual(query, panel.SearchQuery);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                        Assert.AreEqual(hits, panel.LastSearchHitCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(status, panel.StatusText);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void WorldGazetteerHudPanel_DisabledCanvasRejectsSearchScopeAndRouteChangesUntilRestored()
        {
            var root = new GameObject("GazetteerDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.TrySearch("港区航标巡查", filterActiveMapOnly: false));
                    Assert.GreaterOrEqual(panel.LastSearchHitCount, 1);
                    var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("GazetteerModalBox");
                    var overview = modal.Find("Tab_RegionOverview").GetComponent<Button>();
                    var search = modal.Find("Tab_SearchResults").GetComponent<Button>();
                    var scope = modal.Find("ToggleSearchScopeButton").GetComponent<Button>();
                    var clear = modal.Find("ClearSearchButton").GetComponent<Button>();
                    var close = modal.Find("CloseGazetteerButton").GetComponent<Button>();
                    string query = panel.SearchQuery;
                    string header = panel.HeaderText;
                    string status = panel.StatusText;
                    int rows = panel.DisplayedRowCount;
                    int hits = panel.LastSearchHitCount;

                    canvas.enabled = false;
                    Assert.IsTrue(scope.IsInteractable());
                    overview.onClick.Invoke();
                    search.onClick.Invoke();
                    scope.onClick.Invoke();
                    clear.onClick.Invoke();
                    close.onClick.Invoke();
                    Assert.IsFalse(panel.TrySelectTab(RpgMapGazetteerHudTab.RegionOverview));
                    Assert.IsFalse(panel.TrySearch("声井测绘初录", filterActiveMapOnly: true));
                    Assert.IsFalse(panel.TryClickToggleScope());
                    Assert.IsFalse(panel.TrySetPreferSafestRoute(true));
                    Assert.IsFalse(panel.TryToggleSafestRoute());
                    Assert.IsFalse(panel.TryClickClearSearch());
                    Assert.IsFalse(panel.TryClickClose());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(RpgMapGazetteerHudTab.SearchResults, panel.ActiveTab);
                    Assert.IsFalse(panel.FilterActiveMapOnly);
                    Assert.IsFalse(panel.PreferSafestRoute);
                    Assert.AreEqual(query, panel.SearchQuery);
                    Assert.AreEqual(header, panel.HeaderText);
                    Assert.AreEqual(status, panel.StatusText);
                    Assert.AreEqual(rows, panel.DisplayedRowCount);
                    Assert.AreEqual(hits, panel.LastSearchHitCount);

                    canvas.enabled = true;
                    scope.onClick.Invoke();
                    Assert.IsTrue(panel.FilterActiveMapOnly);
                    Assert.AreEqual(0, panel.LastSearchHitCount);
                    Assert.AreEqual(0, panel.DisplayedRowCount);
                    overview.onClick.Invoke();
                    Assert.AreEqual(RpgMapGazetteerHudTab.RegionOverview, panel.ActiveTab);
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.TryToggleSafestRoute());
                    Assert.IsTrue(panel.PreferSafestRoute);
                    Assert.IsTrue(panel.StatusText.Contains("路径：避险优先"));
                    search.onClick.Invoke();
                    clear.onClick.Invoke();
                    Assert.AreEqual(string.Empty, panel.SearchQuery);
                    close.onClick.Invoke();
                    Assert.IsFalse(panel.IsVisible);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldGazetteerHudPanel_ListsAllFourRegionsSearchesWithScopeToggleRespectsLockAndZeroLeak()
        {
            var root = new GameObject("MapWorldGazetteerHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapWorldGazetteerHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.TrySearch("声井测绘初录");
                    warmupPanel.TryClickClose();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);

                    // Hidden panel rejects Try* calls AND direct stale button callbacks cleanly.
                    Assert.IsFalse(panel.TrySelectTab(RpgMapGazetteerHudTab.SearchResults));
                    Assert.IsFalse(panel.TrySearch("港区航标巡查"));
                    Assert.IsFalse(panel.TryClickToggleScope());
                    Assert.IsFalse(panel.TryToggleSafestRoute());
                    Assert.IsFalse(panel.TryClickClose());
                    Button searchTabBtn = root.transform
                        .Find("MapWorldGazetteerHudPanel/GazetteerModalBox/Tab_SearchResults")
                        .GetComponent<Button>();
                    Button toggleScopeBtn = root.transform
                        .Find("MapWorldGazetteerHudPanel/GazetteerModalBox/ToggleSearchScopeButton")
                        .GetComponent<Button>();
                    searchTabBtn.onClick.Invoke();
                    toggleScopeBtn.onClick.Invoke();
                    Assert.AreEqual(RpgMapGazetteerHudTab.RegionOverview, panel.ActiveTab);
                    Assert.IsFalse(panel.FilterActiveMapOnly);

                    Assert.IsTrue(panel.Show());
                    Assert.AreEqual(RpgMapGazetteerHudTab.RegionOverview, panel.ActiveTab);
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    Assert.AreEqual(4, panel.LastCards.Count);
                    Assert.IsFalse(panel.PreferSafestRoute);
                    Assert.IsTrue(panel.StatusText.Contains("路径：最短耗时"));
                    Assert.IsTrue(panel.HeaderText.Contains("补给箱 42"));
                    Assert.IsTrue(panel.HeaderText.Contains("捷径 16"));
                    Assert.IsTrue(panel.HeaderText.Contains("悬赏 12"));

                    // Toggling safest-route mode updates live status label cleanly.
                    Assert.IsTrue(panel.TryToggleSafestRoute());
                    Assert.IsTrue(panel.PreferSafestRoute);
                    Assert.IsTrue(panel.StatusText.Contains("路径：避险优先"));

                    // Live route-risk & provisioning badges render on MineCamp row and update after auto-provisioning.
                    Text mineRowBefore = root.transform
                        .Find("MapWorldGazetteerHudPanel/GazetteerModalBox/GazetteerRows/GazetteerRegion_MineCamp/Label")
                        .GetComponent<Text>();
                    Assert.IsTrue(mineRowBefore.text.Contains("2跳险途"));
                    Assert.IsTrue(mineRowBefore.text.Contains("盐银不足"));

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(300);
                    RpgMapProvisioningReceipt receipt = RpgMapCampProvisioningService.ExecuteAutoProvisioning(
                        boot, RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false);
                    Assert.IsTrue(receipt.FullyProvisioned);
                    panel.Refresh();

                    Text mineRowAfter = root.transform
                        .Find("MapWorldGazetteerHudPanel/GazetteerModalBox/GazetteerRows/GazetteerRegion_MineCamp/Label")
                        .GetComponent<Text>();
                    Assert.IsTrue(mineRowAfter.text.Contains("行囊已齐备"));

                    // Search for a RedSaltHarbor bounty across all 4 regions -> found!
                    Assert.IsTrue(panel.TrySearch("港区航标巡查", filterActiveMapOnly: false));
                    Assert.AreEqual(RpgMapGazetteerHudTab.SearchResults, panel.ActiveTab);
                    Assert.GreaterOrEqual(panel.LastSearchHitCount, 1);
                    Assert.GreaterOrEqual(panel.DisplayedRowCount, 1);

                    // Toggle scope to ActiveMapOnly (Soundwell) -> RedSaltHarbor bounty filtered out.
                    Assert.IsTrue(panel.TryClickToggleScope());
                    Assert.IsTrue(panel.FilterActiveMapOnly);
                    Assert.AreEqual(0, panel.LastSearchHitCount);
                    Assert.AreEqual(0, panel.DisplayedRowCount);

                    // Parent CanvasGroup lock blocks tab switch, search, scope toggle, route-mode toggle, clear, close, AND direct stale callbacks.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TrySelectTab(RpgMapGazetteerHudTab.RegionOverview));
                    Assert.IsFalse(panel.TrySearch("声井测绘初录"));
                    Assert.IsFalse(panel.TryClickToggleScope());
                    Assert.IsFalse(panel.TryToggleSafestRoute());
                    Assert.IsFalse(panel.TryClickClearSearch());
                    Assert.IsFalse(panel.TryClickClose());
                    toggleScopeBtn.onClick.Invoke();
                    Assert.IsTrue(panel.FilterActiveMapOnly);
                    group.interactable = true;

                    Assert.IsTrue(panel.TryClickClearSearch());
                    Assert.AreEqual(string.Empty, panel.SearchQuery);
                    Assert.IsTrue(panel.TryClickClose());
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsFalse(panel.TryClickClose());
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
    }
}
