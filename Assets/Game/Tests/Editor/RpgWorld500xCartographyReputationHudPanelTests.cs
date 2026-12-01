using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xCartographyReputationHudPanelTests
    {
        [Test]
        public void CartographyReputationHudPanel_AllFourRegions_HighestStandingButtonUsesLiveOverviewAndInputGuards()
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("CartographyHighestStandingRoot");
                try
                {
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgWorld500xCartographyReputationHudPanel(root.transform, boot))
                    {
                        var canvas = root.transform.Find("World500xCartographyReputationHudPanel").GetComponent<Canvas>();
                        var button = canvas.transform.Find("CartographyReputationModalBox/RegionTabs/HighestStandingButton")
                            .GetComponent<UnityEngine.UI.Button>();
                        var label = button.transform.Find("Label").GetComponent<UnityEngine.UI.Text>();
                        var action = button.onClick;
                        action.Invoke();
                        Assert.AreEqual(spec.MapId, panel.SelectedMapId);
                        Assert.IsTrue(panel.Show());
                        var highest = panel.LastWorldReputationOverview.HighestStandingMapId;
                        var other = highest == RpgWorldMapId.Soundwell ? RpgWorldMapId.RedSaltHarbor : RpgWorldMapId.Soundwell;
                        Assert.IsTrue(panel.TrySelectRegion(other));
                        string summary = panel.SummaryText;
                        canvas.enabled = false;
                        action.Invoke();
                        Assert.AreEqual(other, panel.SelectedMapId);
                        Assert.AreEqual(summary, panel.SummaryText);
                        canvas.enabled = true;
                        button.interactable = false;
                        action.Invoke();
                        Assert.AreEqual(other, panel.SelectedMapId);
                        button.interactable = true;
                        var group = canvas.gameObject.AddComponent<CanvasGroup>();
                        group.interactable = false;
                        action.Invoke();
                        Assert.AreEqual(other, panel.SelectedMapId);
                        group.interactable = true;
                        action.Invoke();
                        Assert.AreEqual(highest, panel.SelectedMapId);
                        Assert.AreEqual(panel.LastWorldReputationOverview.HighestStandingMapId, panel.SelectedMapId);

                        // Simulate an authoritative reputation grant after the last
                        // rendered overview, without refreshing the panel.
                        var target = spec.MapId == highest ? other : spec.MapId;
                        var store = (System.Collections.Generic.IDictionary<string, int>)boot.Store;
                        string key = RpgWorld500xRegionalReputationService.ReputationKey(target);
                        store[key] = RpgWorld500xRegionalReputationService.SwornThreshold;
                        int wallet = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                        Assert.AreEqual(highest, panel.LastWorldReputationOverview.HighestStandingMapId);
                        action.Invoke();
                        Assert.AreEqual(target, panel.SelectedMapId);
                        Assert.AreEqual(target, panel.LastWorldReputationOverview.HighestStandingMapId);
                        Assert.AreEqual(RpgWorld500xRegionalReputationService.SwornThreshold, store[key]);
                        Assert.AreEqual(wallet, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        other = highest;

                        Assert.AreSame(Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese"), label.font);
                        Assert.AreEqual("最高声望", label.text);
                        Assert.IsFalse(label.raycastTarget);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(canvas.pixelPerfect);
                        Assert.AreEqual(new Vector2(960f, 540f),
                            canvas.GetComponent<UnityEngine.UI.CanvasScaler>().referenceResolution);
                        foreach (var text in canvas.GetComponentsInChildren<UnityEngine.UI.Text>())
                        {
                            Assert.AreSame(label.font, text.font);
                            Assert.GreaterOrEqual(text.fontSize, 16, text.name);
                            Assert.IsFalse(text.raycastTarget);
                            Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f, text.text);
                        }
                        var rows = canvas.transform.Find("CartographyReputationModalBox/DistrictAndMilestoneRows")
                            .GetComponent<RectTransform>();
                        foreach (Transform child in rows)
                        {
                            if (!child.gameObject.activeInHierarchy)
                                continue;
                            var rect = child.GetComponent<RectTransform>();
                            Assert.GreaterOrEqual(rect.anchoredPosition.y - rect.rect.height,
                                -rows.rect.height - 0.1f, child.name);
                        }
                        Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f);
                        Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f);
                        SoundwellSmokeHost.CaptureStoryCanvas(canvas, "world500x-cartography-highest-standing-" + spec.MapId);
                        Assert.IsTrue(panel.TrySelectRegion(other));
                        panel.Hide();
                        action.Invoke();
                        Assert.AreEqual(other, panel.SelectedMapId);
                        Assert.IsTrue(panel.Show());
                        Assert.IsTrue(panel.TrySelectRegion(other));
                        boot.Dispose();
                        action.Invoke();
                        Assert.AreEqual(other, panel.SelectedMapId);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void CartographyReputationHudPanel_DisabledCanvasRejectsRegionSelectionUntilRestored()
        {
            var root = new GameObject("CartographyDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xCartographyReputationHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("World500xCartographyReputationHudPanel").GetComponent<Canvas>();
                    var button = canvas.transform.Find("CartographyReputationModalBox/RegionTabs/Tab_RedSaltHarbor")
                        .GetComponent<UnityEngine.UI.Button>();
                    var action = button.onClick;
                    string header = panel.HeaderText;
                    string summary = panel.SummaryText;
                    int rows = panel.DisplayedRowCount;
                    float coverage = panel.ActiveDistrictCoverageRatio;
                    Assert.IsTrue(panel.HasCurrentMapCartographyPreview);

                    canvas.enabled = false;
                    Assert.IsTrue(button.IsInteractable());
                    action.Invoke();
                    Assert.IsFalse(panel.TrySelectRegion(RpgWorldMapId.WhitewaterCrossing));
                    Assert.IsFalse(panel.TrySelectHighestStandingRegion());
                    Assert.AreEqual(RpgWorldMapId.Soundwell, panel.SelectedMapId);
                    Assert.AreEqual(header, panel.HeaderText);
                    Assert.AreEqual(summary, panel.SummaryText);
                    Assert.AreEqual(rows, panel.DisplayedRowCount);
                    Assert.AreEqual(coverage, panel.ActiveDistrictCoverageRatio);
                    Assert.IsTrue(panel.HasCurrentMapCartographyPreview);
                    Assert.AreEqual(RpgWorldMapId.Soundwell, panel.LastCartographyPreview.MapId);

                    canvas.enabled = true;
                    action.Invoke();
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, panel.SelectedMapId);
                    Assert.IsFalse(panel.HasCurrentMapCartographyPreview);
                    Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.WhitewaterCrossing));
                    Assert.AreEqual(RpgWorldMapId.WhitewaterCrossing, panel.SelectedMapId);
                    Assert.AreEqual(6, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.TrySelectHighestStandingRegion());
                    Assert.AreEqual(panel.LastWorldReputationOverview.HighestStandingMapId, panel.SelectedMapId);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CartographyReputationHudPanel_RejectsHiddenDisabledAndDisposedRegionActions()
        {
            var root = new GameObject("CartographyTabLifetimeRoot");
            try
            {
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xCartographyReputationHudPanel(root.transform, boot))
                {
                    var button = root.transform
                        .Find("World500xCartographyReputationHudPanel/CartographyReputationModalBox/RegionTabs/Tab_RedSaltHarbor")
                        .GetComponent<UnityEngine.UI.Button>();
                    var action = button.onClick;
                    string header = panel.HeaderText;
                    string summary = panel.SummaryText;
                    int rows = panel.DisplayedRowCount;
                    void AssertUnchanged()
                    {
                        Assert.AreEqual(RpgWorldMapId.Soundwell, panel.SelectedMapId);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(summary, panel.SummaryText);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                    }

                    action.Invoke();
                    Assert.IsFalse(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                    AssertUnchanged();

                    Assert.IsTrue(panel.Show());
                    header = panel.HeaderText;
                    summary = panel.SummaryText;
                    rows = panel.DisplayedRowCount;
                    button.interactable = false;
                    action.Invoke();
                    Assert.IsFalse(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                    AssertUnchanged();

                    button.interactable = true;
                    button.enabled = false;
                    action.Invoke();
                    Assert.IsFalse(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                    AssertUnchanged();
                    button.enabled = true;

                    root.SetActive(false);
                    action.Invoke();
                    Assert.IsFalse(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                    AssertUnchanged();
                    root.SetActive(true);

                    Assert.IsTrue(panel.Hide());
                    action.Invoke();
                    Assert.IsFalse(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                    AssertUnchanged();

                    Assert.IsTrue(panel.Show());
                    action.Invoke();
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, panel.SelectedMapId);
                    Assert.IsTrue(panel.HeaderText.Contains("赤盐港渔户与货帮"));
                    Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.MineCamp));
                    Assert.AreEqual(RpgWorldMapId.MineCamp, panel.SelectedMapId);

                    panel.Dispose();
                    action.Invoke();
                    Assert.IsFalse(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                    Assert.AreEqual(RpgWorldMapId.MineCamp, panel.SelectedMapId);
                    Assert.AreEqual(0, root.transform.childCount);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CartographyReputationHudPanel_SwitchesAcrossAllFourRegionsAndDisposesWithZeroLeak()
        {
            var root = new GameObject("World500xCartographyReputationHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgWorld500xCartographyReputationHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor);
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xCartographyReputationHudPanel(root.transform, boot))
                {
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsFalse(panel.TrySelectHighestStandingRegion());
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(RpgWorldMapId.Soundwell, panel.SelectedMapId);
                    Assert.IsTrue(panel.HeaderText.Contains("当前所在"));
                    Assert.IsTrue(panel.SummaryText.Contains("综合堪舆度"));
                    Assert.IsTrue(panel.SummaryText.Contains("【堪舆里程碑】"));
                    Assert.IsTrue(panel.SummaryText.Contains("【四境声望总览】"));
                    Assert.IsTrue(panel.WorldReputationSummaryZh.Contains("【四境声望总览】"));
                    Assert.IsTrue(panel.HasCurrentMapCartographyPreview);
                    Assert.AreEqual(RpgWorldMapId.Soundwell, panel.LastCartographyPreview.MapId);
                    Assert.IsTrue(panel.CartographyPreviewSummaryZh.Contains("【堪舆里程碑】"));
                    Assert.AreEqual(panel.RemainingMilestoneSaltSilver, panel.LastCartographyPreview.RemainingSaltSilver);
                    Assert.GreaterOrEqual(panel.ActiveDistrictCoverageRatio, 0f);
                    Assert.LessOrEqual(panel.ActiveDistrictCoverageRatio, 1f);
                    Assert.AreEqual(0, panel.ClaimedMilestoneCount);
                    Assert.AreEqual(3, panel.TotalMilestoneCount);
                    Assert.Greater(panel.RemainingMilestoneSaltSilver, 0);
                    // Soundwell has 4 districts + 3 cartography milestones = 7 rows.
                    Assert.AreEqual(7, panel.DisplayedRowCount);

                    // Switch tab to WhitewaterCrossing (3 districts + 3 milestones = 6 rows).
                    Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.WhitewaterCrossing));
                    Assert.AreEqual(RpgWorldMapId.WhitewaterCrossing, panel.SelectedMapId);
                    Assert.IsTrue(panel.HeaderText.Contains("白水渡工兵防线"));
                    Assert.IsFalse(panel.HasCurrentMapCartographyPreview);
                    Assert.AreEqual(string.Empty, panel.CartographyPreviewSummaryZh);
                    Assert.AreEqual(0f, panel.ActiveDistrictCoverageRatio, 0.0001f);
                    Assert.AreEqual(6, panel.DisplayedRowCount);

                    // Switch tab to RedSaltHarbor (4 districts + 3 milestones = 7 rows).
                    Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                    Assert.IsTrue(panel.HeaderText.Contains("赤盐港渔户与货帮"));
                    Assert.AreEqual(7, panel.DisplayedRowCount);

                    // Switch tab to MineCamp (4 districts + 3 milestones = 7 rows).
                    Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.MineCamp));
                    Assert.IsTrue(panel.HeaderText.Contains("赤盐矿营互助会"));
                    Assert.AreEqual(7, panel.DisplayedRowCount);

                    // Jump directly to highest-standing region (defaults to Soundwell when tied at 0).
                    Assert.IsTrue(panel.TrySelectHighestStandingRegion());
                    Assert.AreEqual(panel.LastWorldReputationOverview.HighestStandingMapId, panel.SelectedMapId);
                    Assert.IsTrue(panel.HasCurrentMapCartographyPreview);

                    Assert.IsTrue(panel.Hide());
                    Assert.IsFalse(panel.IsVisible);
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
