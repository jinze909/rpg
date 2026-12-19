using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapCartographyReputationHudPanelTests
    {
        [Test]
        public void CartographyRegionSelectorLocalizesWithoutChangingTheSelectedRegionOrRecord()
        {
            var root = new GameObject("Cartography bilingual selector");
            string originalLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot);
                panel.LayoutForViewportAspect(320f / 568f);
                Assert.That(panel.Show(), Is.True);
                var canvas = root.transform.Find("MapCartographyReputationHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("CartographyReputationModalBox");
                var tabs = modal.Find("RegionTabs");
                var rows = modal.Find("DistrictAndMilestoneRows");
                Button Region(RpgWorldMapId id) => tabs.Find("Tab_" + id).GetComponent<Button>();
                var top = tabs.Find("HighestStandingButton").GetComponent<Button>();
                Text Caption(Button button) => button.transform.Find("Label").GetComponent<Text>();
                void AssertEveryTabGlyphFits()
                {
                    Canvas.ForceUpdateCanvases();
                    foreach (Transform tab in tabs)
                    {
                        if (!tab.TryGetComponent<Button>(out var button)) continue;
                        Text text = Caption(button);
                        Vector2 size = text.rectTransform.rect.size;
                        Assert.That(size.x, Is.Positive, text.text);
                        Assert.That(size.y, Is.Positive, text.text);
                        var settings = text.GetGenerationSettings(size);
                        settings.verticalOverflow = VerticalWrapMode.Overflow;
                        var reference = new TextGenerator();
                        Assert.That(reference.Populate(text.text, settings), Is.True, text.text);
                        Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(size.x + 1f), text.text + ": must fit one line");
                        Assert.That(text.cachedTextGenerator.characterCountVisible,
                            Is.EqualTo(reference.characterCountVisible), text.text + ": clipped glyphs");
                    }
                }
                Region(RpgWorldMapId.RedSaltHarbor).onClick.Invoke();
                Assert.That(panel.SelectedMapId, Is.EqualTo(RpgWorldMapId.RedSaltHarbor));
                Assert.That(Caption(top).text, Is.EqualTo("最高声望"));
                Assert.That(rows.childCount, Is.Positive);
                var row = rows.GetChild(rows.childCount - 1);
                int count = panel.DisplayedRowCount;
                int wallet = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                AssertEveryTabGlyphFits();
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cartography-region-selector-320x568-zh", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(Caption(top).text, Is.EqualTo("Top standing"));
                Canvas.ForceUpdateCanvases();
                Assert.That(Caption(Region(RpgWorldMapId.EchoWell)).text, Is.EqualTo("Echo Well"));
                Assert.That(Caption(Region(RpgWorldMapId.RedSaltHarbor)).text, Is.EqualTo("Red Salt Harbor"));
                Assert.That(Caption(Region(RpgWorldMapId.WhitewaterCrossing)).text, Is.EqualTo("Whitewater"));
                Assert.That(Caption(Region(RpgWorldMapId.MineCamp)).text, Is.EqualTo("Mine Camp"));
                Assert.That(Caption(top).preferredHeight, Is.LessThanOrEqualTo(Caption(top).rectTransform.rect.height + 1f));
                Assert.That(panel.SelectedMapId, Is.EqualTo(RpgWorldMapId.RedSaltHarbor));
                Assert.That(panel.DisplayedRowCount, Is.EqualTo(count));
                Assert.That(rows.GetChild(rows.childCount - 1), Is.SameAs(row));
                Assert.That(row.gameObject.activeInHierarchy, Is.True);
                Assert.That(panel.SummaryText, Does.StartWith("Not your current region"));
                Assert.That(panel.SummaryText, Does.Contain("Survey milestones claimed:"));
                Assert.That(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(wallet));
                AssertEveryTabGlyphFits();
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cartography-region-selector-320x568-en", 320, 568);
                panel.LayoutForViewportAspect(960f / 540f);
                AssertEveryTabGlyphFits();
                panel.LayoutForViewportAspect(320f / 568f);
                AssertEveryTabGlyphFits();
                top.onClick.Invoke();
                Assert.That(panel.SelectedMapId, Is.EqualTo(panel.LastWorldReputationOverview.HighestStandingMapId));
                Assert.That(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(wallet));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(Caption(top).text, Is.EqualTo("最高声望"));
                Assert.That(panel.SummaryText, Does.Contain("综合堪舆度："));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CartographyCurrentRegionHeadingSuffixLocalizesLiveWithoutRebuildingRows()
        {
            var root = new GameObject("Cartography heading suffix locale");
            string originalLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot);
                panel.LayoutForViewportAspect(320f / 568f);
                Assert.That(panel.Show(), Is.True);

                var modal = root.transform.Find("MapCartographyReputationHudPanel/CartographyReputationModalBox");
                var header = modal.Find("HeaderLabel").GetComponent<Text>();
                var rows = modal.Find("DistrictAndMilestoneRows");
                var lastRow = rows.GetChild(rows.childCount - 1);
                int rowCount = panel.DisplayedRowCount;

                void AssertHeaderFits()
                {
                    Canvas.ForceUpdateCanvases();
                    Assert.That(header.preferredWidth, Is.LessThanOrEqualTo(header.rectTransform.rect.width + 1f), header.text);
                    Assert.That(header.preferredHeight, Is.LessThanOrEqualTo(header.rectTransform.rect.height + 1f), header.text);
                }

                StringAssert.EndsWith(" [当前所在]", panel.HeaderText);
                AssertHeaderFits();

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                StringAssert.EndsWith(" [You are here]", panel.HeaderText);
                Assert.That(panel.DisplayedRowCount, Is.EqualTo(rowCount));
                Assert.That(rows.GetChild(rows.childCount - 1), Is.SameAs(lastRow));
                AssertHeaderFits();

                panel.LayoutForViewportAspect(960f / 540f);
                StringAssert.EndsWith(" [You are here]", panel.HeaderText);
                AssertHeaderFits();

                Assert.That(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor), Is.True);
                Assert.That(panel.HeaderText, Does.Not.Contain("[You are here]"));
                Assert.That(panel.HeaderText, Does.Not.Contain("[当前所在]"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(panel.HeaderText, Does.Not.Contain("[You are here]"));
                Assert.That(panel.HeaderText, Does.Not.Contain("[当前所在]"));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CartographyReputationStandingBannerLocalizesLiveWithoutRebuildingRows()
        {
            var root = new GameObject("Cartography standing banner locale");
            string originalLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot);
                panel.LayoutForViewportAspect(320f / 568f);
                Assert.That(panel.Show(), Is.True);

                var modal = root.transform.Find("MapCartographyReputationHudPanel/CartographyReputationModalBox");
                var reputation = modal.Find("ReputationLabel").GetComponent<Text>();
                var rows = modal.Find("DistrictAndMilestoneRows");
                var lastRow = rows.GetChild(rows.childCount - 1);
                int rowCount = panel.DisplayedRowCount;

                void AssertReputationFits()
                {
                    Canvas.ForceUpdateCanvases();
                    Assert.That(reputation.preferredHeight,
                        Is.LessThanOrEqualTo(reputation.rectTransform.rect.height + 1f),
                        reputation.text);
                }

                StringAssert.Contains("营地折扣 -0%", panel.ReputationText);
                Assert.That(panel.ReputationText, Does.Not.Contain("称号【"));
                AssertReputationFits();

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                StringAssert.Contains("pts | Camp discount -0%", panel.ReputationText);
                Assert.That(panel.ReputationText, Does.Not.Contain("Title ["));
                Assert.That(panel.DisplayedRowCount, Is.EqualTo(rowCount));
                Assert.That(rows.GetChild(rows.childCount - 1), Is.SameAs(lastRow));
                AssertReputationFits();

                panel.LayoutForViewportAspect(16f / 9f);
                StringAssert.Contains("pts | Camp discount -0%", panel.ReputationText);
                AssertReputationFits();

                // Grant Sworn reputation to verify honor title segment localizes live as well.
                var store = (System.Collections.Generic.IDictionary<string, int>)boot.Store;
                store[RpgMapRegionalReputationService.ReputationKey(RpgWorldMapId.EchoWell)] =
                    RpgMapRegionalReputationService.SwornThreshold;
                panel.Refresh();
                lastRow = rows.GetChild(rows.childCount - 1);
                rowCount = panel.DisplayedRowCount;

                StringAssert.Contains("pts | Camp discount -", panel.ReputationText);
                StringAssert.Contains(" | Title [", panel.ReputationText);
                AssertReputationFits();

                panel.LayoutForViewportAspect(320f / 568f);
                AssertReputationFits();
                lastRow = rows.GetChild(rows.childCount - 1);
                rowCount = panel.DisplayedRowCount;

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                StringAssert.Contains("点｜营地折扣 -", panel.ReputationText);
                StringAssert.Contains("｜称号【", panel.ReputationText);
                Assert.That(panel.DisplayedRowCount, Is.EqualTo(rowCount));
                Assert.That(rows.GetChild(rows.childCount - 1), Is.SameAs(lastRow));
                AssertReputationFits();
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CartographyReputationHudPanel_AllFourRegions_HighestStandingButtonUsesLiveOverviewAndInputGuards()
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("CartographyHighestStandingRoot");
                string originalLocale = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot))
                    {
                        var canvas = root.transform.Find("MapCartographyReputationHudPanel").GetComponent<Canvas>();
                        var button = canvas.transform.Find("CartographyReputationModalBox/RegionTabs/HighestStandingButton")
                            .GetComponent<UnityEngine.UI.Button>();
                        var label = button.transform.Find("Label").GetComponent<UnityEngine.UI.Text>();
                        var action = button.onClick;
                        action.Invoke();
                        Assert.AreEqual(spec.MapId, panel.SelectedMapId);
                        Assert.IsTrue(panel.Show());
                        var highest = panel.LastWorldReputationOverview.HighestStandingMapId;
                        var other = highest == RpgWorldMapId.EchoWell ? RpgWorldMapId.RedSaltHarbor : RpgWorldMapId.EchoWell;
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
                        string key = RpgMapRegionalReputationService.ReputationKey(target);
                        store[key] = RpgMapRegionalReputationService.SwornThreshold;
                        int wallet = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                        Assert.AreEqual(highest, panel.LastWorldReputationOverview.HighestStandingMapId);
                        action.Invoke();
                        Assert.AreEqual(target, panel.SelectedMapId);
                        Assert.AreEqual(target, panel.LastWorldReputationOverview.HighestStandingMapId);
                        Assert.AreEqual(RpgMapRegionalReputationService.SwornThreshold, store[key]);
                        Assert.AreEqual(wallet, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        other = highest;

                        Assert.AreSame(Resources.Load<Font>("Fonts/RpgCjk"), label.font);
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
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-cartography-highest-standing-" + spec.MapId);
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
                    RpgUiLocalization.SetLanguage(originalLocale);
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
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapCartographyReputationHudPanel").GetComponent<Canvas>();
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
                    Assert.AreEqual(RpgWorldMapId.EchoWell, panel.SelectedMapId);
                    Assert.AreEqual(header, panel.HeaderText);
                    Assert.AreEqual(summary, panel.SummaryText);
                    Assert.AreEqual(rows, panel.DisplayedRowCount);
                    Assert.AreEqual(coverage, panel.ActiveDistrictCoverageRatio);
                    Assert.IsTrue(panel.HasCurrentMapCartographyPreview);
                    Assert.AreEqual(RpgWorldMapId.EchoWell, panel.LastCartographyPreview.MapId);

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
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot))
                {
                    var button = root.transform
                        .Find("MapCartographyReputationHudPanel/CartographyReputationModalBox/RegionTabs/Tab_RedSaltHarbor")
                        .GetComponent<UnityEngine.UI.Button>();
                    var action = button.onClick;
                    string header = panel.HeaderText;
                    string summary = panel.SummaryText;
                    int rows = panel.DisplayedRowCount;
                    void AssertUnchanged()
                    {
                        Assert.AreEqual(RpgWorldMapId.EchoWell, panel.SelectedMapId);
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
                    Assert.IsTrue(panel.ReputationText.Contains("赤盐港渔户与货帮"));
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
            var root = new GameObject("MapCartographyReputationHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapCartographyReputationHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor);
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot))
                {
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsFalse(panel.TrySelectHighestStandingRegion());
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(RpgWorldMapId.EchoWell, panel.SelectedMapId);
                    Assert.IsTrue(panel.HeaderText.Contains(RpgUiLocalization.Get("map.reputation.panel.current_suffix")));
                    string expectedDiscountMarker = RpgUiLocalization.Language == RpgUiLocalization.Chinese
                        ? "营地折扣"
                        : "Camp discount";
                    Assert.IsTrue(panel.ReputationText.Contains(expectedDiscountMarker));
                    Assert.IsFalse(panel.HeaderText.Contains(expectedDiscountMarker));
                    Assert.IsTrue(panel.SummaryText.Contains(
                        RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "综合堪舆度" : "Overall survey:"));
                    Assert.IsTrue(panel.SummaryText.Contains("【堪舆里程碑】"));
                    Assert.IsTrue(panel.SummaryText.Contains("【四境声望总览】"));
                    Assert.IsTrue(panel.WorldReputationSummaryZh.Contains("【四境声望总览】"));
                    Assert.IsTrue(panel.HasCurrentMapCartographyPreview);
                    Assert.AreEqual(RpgWorldMapId.EchoWell, panel.LastCartographyPreview.MapId);
                    Assert.IsTrue(panel.CartographyPreviewSummaryZh.Contains("【堪舆里程碑】"));
                    Assert.AreEqual(panel.RemainingMilestoneSaltSilver, panel.LastCartographyPreview.RemainingSaltSilver);
                    Assert.GreaterOrEqual(panel.ActiveDistrictCoverageRatio, 0f);
                    Assert.LessOrEqual(panel.ActiveDistrictCoverageRatio, 1f);
                    Assert.AreEqual(0, panel.ClaimedMilestoneCount);
                    Assert.AreEqual(3, panel.TotalMilestoneCount);
                    Assert.Greater(panel.RemainingMilestoneSaltSilver, 0);
                    // EchoWell has 4 districts + 3 cartography milestones = 7 rows.
                    Assert.AreEqual(7, panel.DisplayedRowCount);

                    // Switch tab to WhitewaterCrossing (3 districts + 3 milestones = 6 rows).
                    Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.WhitewaterCrossing));
                    Assert.AreEqual(RpgWorldMapId.WhitewaterCrossing, panel.SelectedMapId);
                    Assert.IsTrue(panel.ReputationText.Contains("白水渡工兵防线"));
                    Assert.IsFalse(panel.HasCurrentMapCartographyPreview);
                    Assert.AreEqual(string.Empty, panel.CartographyPreviewSummaryZh);
                    Assert.AreEqual(0f, panel.ActiveDistrictCoverageRatio, 0.0001f);
                    Assert.AreEqual(6, panel.DisplayedRowCount);

                    // Switch tab to RedSaltHarbor (4 districts + 3 milestones = 7 rows).
                    Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                    Assert.IsTrue(panel.ReputationText.Contains("赤盐港渔户与货帮"));
                    Assert.AreEqual(7, panel.DisplayedRowCount);

                    // Switch tab to MineCamp (4 districts + 3 milestones = 7 rows).
                    Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.MineCamp));
                    Assert.IsTrue(panel.ReputationText.Contains("赤盐矿营互助会"));
                    Assert.AreEqual(7, panel.DisplayedRowCount);

                    // Jump directly to highest-standing region (defaults to EchoWell when tied at 0).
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

        [Test]
        public void CartographyReputationHudPanel_NarrowPortraitReflowsTabsAndRowsAndRestoresLandscape()
        {
            var root = new GameObject("MapCartographyPortraitTestRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot))
                {
                    var store = (System.Collections.Generic.IDictionary<string, int>)boot.Store;
                    store[RpgMapRegionalReputationService.ReputationKey(RpgWorldMapId.EchoWell)] =
                        RpgMapRegionalReputationService.SwornThreshold;

                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapCartographyReputationHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("CartographyReputationModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<UnityEngine.UI.Text>();
                    var reputation = modal.Find("ReputationLabel").GetComponent<UnityEngine.UI.Text>();
                    var tabs = modal.Find("RegionTabs").GetComponent<RectTransform>();
                    var summary = modal.Find("SummaryLabel").GetComponent<UnityEngine.UI.Text>();
                    var rows = modal.Find("DistrictAndMilestoneRows").GetComponent<RectTransform>();

                    // Verify the initial desktop arrangement before switching aspect ratios.
                    panel.LayoutForViewportAspect(16f / 9f);
                    AssertLandscapeCartographyLayout(canvas, modal, header, reputation, tabs, summary, rows);

                    // Current region (7 rows + Sworn title) in narrow portrait (320x800).
                    panel.LayoutForViewportAspect(320f / 800f);
                    Assert.AreEqual(new Vector2(920f, 2160f), modal.sizeDelta);
                    foreach (float invalid in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                    {
                        Assert.DoesNotThrow(() => panel.LayoutForViewportAspect(invalid));
                        Assert.AreEqual(new Vector2(920f, 2160f), modal.sizeDelta);
                    }
                    AssertPortraitCartographyLayout(canvas, modal, header, reputation, tabs, summary, rows);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cartography-portrait-current", 320, 800);

                    // Short portrait phone (320x568) adapts modal height and keeps all 7 rows inside bounds.
                    panel.LayoutForViewportAspect(320f / 568f);
                    Assert.AreEqual(new Vector2(920f, 1534f), modal.sizeDelta);
                    AssertPortraitCartographyLayout(canvas, modal, header, reputation, tabs, summary, rows);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cartography-portrait-short", 320, 568);

                    // Switch back to 320x800 and switch region tab to verify rows stay in portrait metrics.
                    panel.LayoutForViewportAspect(320f / 800f);
                    Assert.AreEqual(new Vector2(920f, 2160f), modal.sizeDelta);
                    Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                    AssertPortraitCartographyLayout(canvas, modal, header, reputation, tabs, summary, rows);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cartography-portrait-remote", 320, 800);

                    // Restore 16:9 legacy layout and verify exact legacy metrics.
                    panel.LayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(new Vector2(900f, 510f), modal.sizeDelta);
                    Assert.AreEqual(18, header.fontSize);
                    Assert.AreEqual(16, summary.fontSize);
                    AssertLandscapeCartographyLayout(canvas, modal, header, reputation, tabs, summary, rows);
                    foreach (var text in canvas.GetComponentsInChildren<UnityEngine.UI.Text>())
                    {
                        Assert.GreaterOrEqual(text.fontSize, 16, text.name);
                        Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f, text.text);
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cartography-legacy-layout", 960, 540);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertLandscapeCartographyLayout(
            Canvas canvas,
            RectTransform modal,
            UnityEngine.UI.Text header,
            UnityEngine.UI.Text reputation,
            RectTransform tabs,
            UnityEngine.UI.Text summary,
            RectTransform rows)
        {
            Canvas.ForceUpdateCanvases();
            Rect modalRect = modal.rect;
            var regions = new[] { header.rectTransform, reputation.rectTransform, tabs, summary.rectTransform, rows };
            var bounds = new Bounds[regions.Length];
            for (int i = 0; i < regions.Length; i++)
            {
                bounds[i] = RectTransformUtility.CalculateRelativeRectTransformBounds(modal, regions[i]);
                Assert.IsTrue(modalRect.Contains(bounds[i].min, true) && modalRect.Contains(bounds[i].max, true),
                    regions[i].name + " must stay inside landscape modal.");
                for (int j = 0; j < i; j++)
                    Assert.IsFalse(bounds[i].Intersects(bounds[j]),
                        regions[i].name + " overlaps " + regions[j].name);
            }

            foreach (Transform child in rows)
            {
                if (!child.gameObject.activeInHierarchy)
                    continue;
                var rect = child.GetComponent<RectTransform>();
                Assert.GreaterOrEqual(rect.anchoredPosition.y - rect.rect.height,
                    -rows.rect.height - 0.1f, child.name);
            }

            foreach (var text in canvas.GetComponentsInChildren<UnityEngine.UI.Text>())
            {
                Assert.GreaterOrEqual(text.fontSize, 16, text.name + " landscape font too small.");
                Assert.IsFalse(text.resizeTextForBestFit, text.name + " must not silently shrink text.");
                Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f,
                    text.name + " clips wrapped text in landscape.");
            }
        }

        private static void AssertPortraitCartographyLayout(
            Canvas canvas,
            RectTransform modal,
            UnityEngine.UI.Text header,
            UnityEngine.UI.Text reputation,
            RectTransform tabs,
            UnityEngine.UI.Text summary,
            RectTransform rows)
        {
            Canvas.ForceUpdateCanvases();
            Rect modalRect = modal.rect;
            var regions = new[] { header.rectTransform, reputation.rectTransform, tabs, summary.rectTransform, rows };
            var bounds = new Bounds[regions.Length];
            for (int i = 0; i < regions.Length; i++)
            {
                bounds[i] = RectTransformUtility.CalculateRelativeRectTransformBounds(modal, regions[i]);
                Assert.IsTrue(modalRect.Contains(bounds[i].min, true) && modalRect.Contains(bounds[i].max, true),
                    regions[i].name + " must stay inside portrait modal.");
                for (int j = 0; j < i; j++)
                    Assert.IsFalse(bounds[i].Intersects(bounds[j]),
                        regions[i].name + " overlaps " + regions[j].name);
            }

            // All 5 tabs must stay inside RegionTabs without overlapping each other.
            var tabRects = new System.Collections.Generic.List<RectTransform>();
            foreach (Transform child in tabs)
                tabRects.Add(child.GetComponent<RectTransform>());
            Assert.AreEqual(5, tabRects.Count);
            var tabBounds = new Bounds[tabRects.Count];
            Rect tabsRect = tabs.rect;
            for (int i = 0; i < tabRects.Count; i++)
            {
                tabBounds[i] = RectTransformUtility.CalculateRelativeRectTransformBounds(tabs, tabRects[i]);
                Assert.IsTrue(tabsRect.Contains(tabBounds[i].min, true) && tabsRect.Contains(tabBounds[i].max, true),
                    tabRects[i].name + " must stay inside RegionTabs.");
                for (int j = 0; j < i; j++)
                    Assert.IsFalse(tabBounds[i].Intersects(tabBounds[j]),
                        tabRects[i].name + " overlaps " + tabRects[j].name);
            }

            // All active rows must stay inside DistrictAndMilestoneRows.
            foreach (Transform child in rows)
            {
                if (!child.gameObject.activeInHierarchy)
                    continue;
                var rect = child.GetComponent<RectTransform>();
                Assert.GreaterOrEqual(rect.anchoredPosition.y - rect.rect.height,
                    -rows.rect.height - 0.1f, child.name);
            }

            foreach (var text in canvas.GetComponentsInChildren<UnityEngine.UI.Text>())
            {
                Assert.GreaterOrEqual(text.fontSize, 30, text.name + " portrait font too small.");
                Assert.IsFalse(text.resizeTextForBestFit, text.name + " must not silently shrink text.");
                Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f,
                    text.name + " clips wrapped text in portrait.");
            }
        }

        [Test]
        public void CartographySummaryLocalizesLiveForCurrentAndRemoteRegionsWithoutRebuildingRows()
        {
            string originalLocale = RpgUiLocalization.Language;
            var root = new GameObject("CartographySummaryLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot);
                Assert.IsTrue(panel.Show());

                var rows = root.transform.Find("MapCartographyReputationHudPanel/CartographyReputationModalBox/DistrictAndMilestoneRows");
                Assert.That(rows.childCount, Is.Positive);
                Transform firstRow = rows.GetChild(0);

                string localZh = panel.SummaryText;
                StringAssert.Contains("综合堪舆度：", localZh);
                StringAssert.Contains("堪舆里程碑：", localZh);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                StringAssert.Contains("Overall survey:", panel.SummaryText);
                StringAssert.Contains("Survey milestones:", panel.SummaryText);
                Assert.AreSame(firstRow, rows.GetChild(0));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreEqual(localZh, panel.SummaryText);
                Assert.AreSame(firstRow, rows.GetChild(0));

                Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                Transform remoteFirstRow = rows.GetChild(0);
                string remoteZh = panel.SummaryText;
                StringAssert.Contains("非当前所在区域", remoteZh);
                StringAssert.Contains("已领堪舆里程碑：", remoteZh);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                StringAssert.Contains("Not your current region", panel.SummaryText);
                StringAssert.Contains("Survey milestones claimed:", panel.SummaryText);
                Assert.AreSame(remoteFirstRow, rows.GetChild(0));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreEqual(remoteZh, panel.SummaryText);
                Assert.AreSame(remoteFirstRow, rows.GetChild(0));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CartographyDistrictAndMilestoneRowsLocalizeLiveWithoutRebuildingRows()
        {
            string originalLocale = RpgUiLocalization.Language;
            var root = new GameObject("CartographyRowsLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot);
                Assert.IsTrue(panel.Show());

                var rows = root.transform.Find("MapCartographyReputationHudPanel/CartographyReputationModalBox/DistrictAndMilestoneRows");
                Assert.That(rows.childCount, Is.Positive);

                Transform districtRow = rows.GetChild(0);
                Transform milestoneRow = rows.GetChild(rows.childCount - 1);
                StringAssert.StartsWith("DistrictRow_", districtRow.name);
                StringAssert.StartsWith("MilestoneRow_", milestoneRow.name);

                Text districtLabel = districtRow.Find("Label").GetComponent<Text>();
                Text milestoneLabel = milestoneRow.Find("Label").GetComponent<Text>();

                string districtZh = districtLabel.text;
                string milestoneZh = milestoneLabel.text;
                StringAssert.Contains("片区]", districtZh);
                StringAssert.Contains("区块覆盖", districtZh);
                StringAssert.Contains("[堪舆里程碑 ·", milestoneZh);
                StringAssert.Contains("奖励：盐银 +", milestoneZh);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreSame(districtRow, rows.GetChild(0));
                Assert.AreSame(milestoneRow, rows.GetChild(rows.childCount - 1));
                StringAssert.Contains("district]", districtLabel.text.ToLowerInvariant());
                StringAssert.Contains("Chunk coverage", districtLabel.text);
                StringAssert.Contains("[Survey milestone ·", milestoneLabel.text);
                StringAssert.Contains("Reward: salt silver +", milestoneLabel.text);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreSame(districtRow, rows.GetChild(0));
                Assert.AreEqual(districtZh, districtLabel.text);
                Assert.AreEqual(milestoneZh, milestoneLabel.text);

                Assert.IsTrue(panel.TrySelectRegion(RpgWorldMapId.RedSaltHarbor));
                Transform remoteDistrictRow = rows.GetChild(0);
                Text remoteDistrictLabel = remoteDistrictRow.Find("Label").GetComponent<Text>();
                string remoteDistrictZh = remoteDistrictLabel.text;
                StringAssert.StartsWith("[片区] ", remoteDistrictZh);
                Assert.That(remoteDistrictZh, Does.Not.Contain("区块覆盖"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreSame(remoteDistrictRow, rows.GetChild(0));
                StringAssert.StartsWith("[District] ", remoteDistrictLabel.text);
                Assert.That(remoteDistrictLabel.text, Does.Not.Contain("Chunk coverage"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreSame(remoteDistrictRow, rows.GetChild(0));
                Assert.AreEqual(remoteDistrictZh, remoteDistrictLabel.text);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                Object.DestroyImmediate(root);
            }
        }
    }
}
