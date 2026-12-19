using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapDangerTacticalBriefHudPanelTests
    {
        [Test]
        public void DangerTacticalBriefHudPanel_NarrowPortraitLayout_FitsRowsEmptyStateAndRestoresLegacyLayout()
        {
            var root = new GameObject("DangerBriefPortraitLayoutRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapDangerTacticalBriefHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapDangerTacticalBriefHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("DangerBriefModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var ribbon = modal.Find("SummaryRibbonBox/SummaryRibbonLabel").GetComponent<Text>();
                    var rowsRect = modal.Find("DangerZoneRows").GetComponent<RectTransform>();
                    var empty = modal.Find("EmptyFilterLabel").GetComponent<Text>();
                    var levelBtn = modal.Find("CycleThreatLevelButton").GetComponent<Button>();
                    var tierBtn = modal.Find("CycleThreatTierButton").GetComponent<Button>();
                    var refreshBtn = modal.Find("RefreshDangerBriefButton").GetComponent<Button>();
                    var closeBtn = modal.Find("CloseDangerBriefButton").GetComponent<Button>();
                    var levelLabel = levelBtn.GetComponentInChildren<Text>(true);
                    var tierLabel = tierBtn.GetComponentInChildren<Text>(true);
                    var refreshLabel = refreshBtn.GetComponentInChildren<Text>(true);
                    var closeLabel = closeBtn.GetComponentInChildren<Text>(true);

                    Assert.IsTrue(panel.Show(RpgMapDangerBriefFilter.AllZones));
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(1220f, modal.sizeDelta.x, 0.01f);
                    Assert.AreEqual(2800f, modal.sizeDelta.y, 0.5f);
                    Assert.AreEqual(42, header.fontSize);
                    Assert.AreEqual(38, ribbon.fontSize);
                    Assert.AreEqual(40, empty.fontSize);
                    Assert.AreEqual(42, levelLabel.fontSize);
                    Assert.AreEqual(42, tierLabel.fontSize);
                    Assert.AreEqual(42, refreshLabel.fontSize);
                    Assert.AreEqual(42, closeLabel.fontSize);
                    Assert.IsFalse(header.resizeTextForBestFit);
                    Assert.IsFalse(ribbon.resizeTextForBestFit);
                    Assert.IsFalse(levelLabel.resizeTextForBestFit);
                    Assert.IsFalse(tierLabel.resizeTextForBestFit);

                    Canvas.ForceUpdateCanvases();
                    Assert.GreaterOrEqual(header.rectTransform.rect.height + 1f, header.preferredHeight);
                    Assert.GreaterOrEqual(ribbon.rectTransform.rect.height + 1f, ribbon.preferredHeight);
                    Assert.GreaterOrEqual(levelLabel.rectTransform.rect.width + 1f, levelLabel.preferredWidth);
                    Assert.GreaterOrEqual(tierLabel.rectTransform.rect.width + 1f, tierLabel.preferredWidth);
                    Assert.GreaterOrEqual(refreshLabel.rectTransform.rect.width + 1f, refreshLabel.preferredWidth);
                    Assert.GreaterOrEqual(closeLabel.rectTransform.rect.width + 1f, closeLabel.preferredWidth);

                    Assert.Greater(rowsRect.childCount, 0);
                    float rowsContainerHeight = rowsRect.rect.height;
                    for (int i = 0; i < rowsRect.childCount; i++)
                    {
                        var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                        var rowLabel = rowRect.GetComponentInChildren<Text>(true);
                        Assert.AreEqual(210f, rowRect.sizeDelta.y, 0.5f);
                        Assert.AreEqual(38, rowLabel.fontSize);
                        Assert.IsFalse(rowLabel.resizeTextForBestFit);
                        Assert.GreaterOrEqual(rowLabel.rectTransform.rect.height + 1f, rowLabel.preferredHeight);
                        float bottomExtent = -rowRect.anchoredPosition.y + rowRect.sizeDelta.y;
                        Assert.LessOrEqual(bottomExtent, rowsContainerHeight + 1f);
                    }

                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-danger-brief-portrait-all-zh", 320, 800);

                    const float shortAspect = 320f / 568f;
                    panel.ApplyLayoutForViewportAspect(shortAspect);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(Mathf.Min(2800f, (1280f / shortAspect) * 0.90f), modal.sizeDelta.y, 0.5f);
                    Assert.GreaterOrEqual(header.rectTransform.rect.height + 1f, header.preferredHeight);
                    Assert.GreaterOrEqual(ribbon.rectTransform.rect.height + 1f, ribbon.preferredHeight);
                    for (int i = 0; i < rowsRect.childCount; i++)
                    {
                        var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                        var rowLabel = rowRect.GetComponentInChildren<Text>(true);
                        Assert.GreaterOrEqual(rowLabel.rectTransform.rect.height + 1f, rowLabel.preferredHeight);
                        Assert.LessOrEqual(-rowRect.anchoredPosition.y + rowRect.sizeDelta.y, rowsRect.rect.height + 1f);
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-danger-brief-portrait-short-zh", 320, 568);

                    panel.ApplyLayoutForViewportAspect(320f / 800f);

                    Assert.IsTrue(panel.TrySetThreatCriteria(5, RpgMapThreatTier.Skirmisher));
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(0, panel.DisplayedRowCount);
                    Assert.IsTrue(empty.gameObject.activeSelf);
                    Canvas.ForceUpdateCanvases();
                    Assert.GreaterOrEqual(empty.rectTransform.rect.height + 1f, empty.preferredHeight);

                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-danger-brief-portrait-empty-zh", 320, 800);

                    Assert.IsTrue(panel.TrySetThreatCriteria(1, null));
                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(760f, modal.sizeDelta.x, 0.01f);
                    Assert.AreEqual(500f, modal.sizeDelta.y, 0.01f);
                    Assert.AreEqual(15, header.fontSize);
                    Assert.AreEqual(12, ribbon.fontSize);
                    Assert.AreEqual(14, empty.fontSize);
                    Assert.AreEqual(12, levelLabel.fontSize);
                    Assert.AreEqual(12, tierLabel.fontSize);
                    Assert.AreEqual(36f, rowsRect.GetChild(0).GetComponent<RectTransform>().sizeDelta.y, 0.01f);
                    Assert.AreEqual(11, rowsRect.GetChild(0).GetComponentInChildren<Text>(true).fontSize);

                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-danger-brief-legacy-restored-zh", 960, 540);

                    panel.ApplyLayoutForViewportAspect(0f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    panel.ApplyLayoutForViewportAspect(-0.5f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    panel.ApplyLayoutForViewportAspect(float.NaN);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    panel.ApplyLayoutForViewportAspect(float.PositiveInfinity);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                }

                Assert.AreEqual(0, root.transform.childCount);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DangerTacticalBriefHudPanel_AllFourRegions_ThreatCriteriaButtonsFilterLiveRowsAndExplainEmptyResults()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("DangerCriteriaButtons_" + spec.MapId);
                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapDangerTacticalBriefHudPanel(root.transform, boot))
                    {
                        var canvas = root.transform.Find("MapDangerTacticalBriefHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("DangerBriefModalBox");
                        var level = modal.Find("CycleThreatLevelButton").GetComponent<Button>();
                        var tier = modal.Find("CycleThreatTierButton").GetComponent<Button>();
                        var empty = modal.Find("EmptyFilterLabel").GetComponent<Text>();
                        var levelLabel = level.GetComponentInChildren<Text>(true);
                        var tierLabel = tier.GetComponentInChildren<Text>(true);
                        level.onClick.Invoke();
                        tier.onClick.Invoke();
                        Assert.AreEqual(1, panel.MinEffectiveThreatLevel);
                        Assert.IsNull(panel.TierFilter);
                        Assert.IsTrue(panel.Show(RpgMapDangerBriefFilter.AllZones));
                        int total = panel.LastBrief.TotalDangerZones;
                        int silver = panel.LastPayoutSummary.RemainingStandardSilver;
                        int wallet = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                        Assert.AreEqual(total, panel.DisplayedRowCount);
                        Assert.IsFalse(empty.gameObject.activeSelf);
                        Assert.AreSame(Resources.Load<Font>("Fonts/RpgCjk"), levelLabel.font);
                        for (int i = 2; i <= 5; i++)
                        {
                            level.onClick.Invoke();
                            Assert.AreEqual(i, panel.MinEffectiveThreatLevel);
                            Assert.AreEqual("最低威胁：" + i, levelLabel.text);
                            var matching = RpgMapDangerZoneTacticalBriefService.FilterEntries(panel.LastBrief, false, i);
                            Assert.AreEqual(matching.Count, panel.DisplayedRowCount);
                            if (matching.Count > 0)
                                Assert.That(panel.SummaryRibbonText, Is.EqualTo("最近未清剿：" + matching[0].SummaryLineZh));
                            else
                                Assert.That(panel.SummaryRibbonText, Does.Contain("当前筛选下没有未清剿目标"));
                        }
                        tier.onClick.Invoke();
                        Assert.AreEqual(RpgMapThreatTier.Skirmisher, panel.TierFilter);
                        Assert.AreEqual(0, panel.DisplayedRowCount);
                        Assert.IsTrue(empty.gameObject.activeSelf);
                        StringAssert.Contains("没有符合当前筛选", empty.text);
                        StringAssert.Contains("当前筛选下没有未清剿目标", panel.SummaryRibbonText);
                        StringAssert.Contains("本境仍有 " + panel.LastBrief.RemainingDangerZones + " 处", panel.SummaryRibbonText);
                        Canvas.ForceUpdateCanvases();
                        Assert.GreaterOrEqual(levelLabel.rectTransform.rect.width + 1f, levelLabel.preferredWidth);
                        Assert.GreaterOrEqual(tierLabel.rectTransform.rect.width + 1f, tierLabel.preferredWidth);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-danger-criteria-" + spec.MapId + "-empty-zh");
                        canvas.enabled = false;
                        level.onClick.Invoke();
                        tier.onClick.Invoke();
                        Assert.AreEqual(5, panel.MinEffectiveThreatLevel);
                        Assert.AreEqual(RpgMapThreatTier.Skirmisher, panel.TierFilter);
                        canvas.enabled = true;
                        var group = root.AddComponent<CanvasGroup>();
                        group.interactable = false;
                        tier.onClick.Invoke();
                        Assert.AreEqual(RpgMapThreatTier.Skirmisher, panel.TierFilter);
                        group.interactable = true;
                        level.onClick.Invoke();
                        Assert.AreEqual(1, panel.MinEffectiveThreatLevel);
                        tier.onClick.Invoke();
                        Assert.AreEqual(RpgMapThreatTier.ElitePatrol, panel.TierFilter);
                        tier.onClick.Invoke();
                        Assert.AreEqual(RpgMapThreatTier.HazardBoss, panel.TierFilter);
                        tier.onClick.Invoke();
                        Assert.IsNull(panel.TierFilter);
                        Assert.AreEqual("类型：全部", tierLabel.text);
                        Assert.AreEqual(total, panel.DisplayedRowCount);
                        Assert.IsFalse(empty.gameObject.activeSelf);
                        Assert.AreEqual(silver, panel.LastPayoutSummary.RemainingStandardSilver);
                        Assert.AreEqual(wallet, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-danger-criteria-" + spec.MapId + "-all-zh");
                        boot.Dispose();
                        level.onClick.Invoke();
                        tier.onClick.Invoke();
                        Assert.AreEqual(1, panel.MinEffectiveThreatLevel);
                        Assert.IsNull(panel.TierFilter);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void DangerTacticalBriefHudPanel_AllFourRegions_RejectsUnknownFiltersWithoutMutatingState()
        {
            var invalidFilter = (RpgMapDangerBriefFilter)255;
            var invalidTier = (RpgMapThreatTier)255;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("DangerBriefUnknownFilters_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapDangerTacticalBriefHudPanel(root.transform, boot))
                    {
                        var canvas = root.transform.Find("MapDangerTacticalBriefHudPanel");
                        int initialRows = panel.DisplayedRowCount;
                        string initialHeader = panel.HeaderText;
                        Assert.IsFalse(panel.Show(invalidFilter, 99f));
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        Assert.AreEqual(RpgMapDangerBriefFilter.UnclearedOnly, panel.ActiveFilter);
                        Assert.AreEqual(initialRows, panel.DisplayedRowCount);
                        Assert.AreEqual(initialHeader, panel.HeaderText);

                        Assert.IsTrue(panel.Show(RpgMapDangerBriefFilter.UnclearedOnly, 5f));
                        Assert.IsTrue(panel.TrySetThreatCriteria(2, RpgMapThreatTier.ElitePatrol));
                        int rows = panel.DisplayedRowCount;
                        string header = panel.HeaderText;
                        string ribbon = panel.SummaryRibbonText;
                        string payout = panel.PayoutSummaryText;
                        string reputation = panel.FirstClearSummaryText;

                        Assert.IsFalse(panel.Show(invalidFilter, 99f));
                        Assert.IsFalse(panel.TrySelectFilter(invalidFilter));
                        Assert.IsFalse(panel.TrySetThreatCriteria(5, invalidTier));
                        Assert.IsTrue(panel.IsVisible);
                        Assert.IsTrue(canvas.gameObject.activeSelf);
                        Assert.AreEqual(RpgMapDangerBriefFilter.UnclearedOnly, panel.ActiveFilter);
                        Assert.AreEqual(2, panel.MinEffectiveThreatLevel);
                        Assert.AreEqual(RpgMapThreatTier.ElitePatrol, panel.TierFilter);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(ribbon, panel.SummaryRibbonText);
                        Assert.AreEqual(payout, panel.PayoutSummaryText);
                        Assert.AreEqual(reputation, panel.FirstClearSummaryText);
                        Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId);

                        Assert.IsTrue(panel.TrySelectFilter(RpgMapDangerBriefFilter.AllZones));
                        Assert.IsTrue(panel.TrySetThreatCriteria());
                        Assert.AreEqual(RpgMapDangerBriefFilter.AllZones, panel.ActiveFilter);
                        Assert.AreEqual(1, panel.MinEffectiveThreatLevel);
                        Assert.IsNull(panel.TierFilter);
                        Assert.IsTrue(panel.TryClickClose());
                        Assert.IsFalse(panel.IsVisible);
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
        public void DangerTacticalBriefHudPanel_AllFourRegions_RejectsReopenAfterOwnerDisposal()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("DangerBriefDisposedOwner_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapDangerTacticalBriefHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show(), spec.MapId.ToString());
                        var modal = root.transform.Find("MapDangerTacticalBriefHudPanel/DangerBriefModalBox");
                        var all = modal.Find("Tab_AllZones").GetComponent<Button>().onClick;
                        var refresh = modal.Find("RefreshDangerBriefButton").GetComponent<Button>().onClick;
                        var close = modal.Find("CloseDangerBriefButton").GetComponent<Button>().onClick;
                        Assert.IsTrue(panel.Hide());
                        string header = panel.HeaderText;
                        string ribbon = panel.SummaryRibbonText;
                        int rows = panel.DisplayedRowCount;
                        int silver = panel.LastPayoutSummary.RemainingStandardSilver;
                        boot.Dispose();

                        Assert.IsFalse(panel.Show(RpgMapDangerBriefFilter.AllZones, 12f), spec.MapId.ToString());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(modal.parent.gameObject.activeSelf);
                        all.Invoke();
                        refresh.Invoke();
                        close.Invoke();
                        Assert.IsFalse(panel.TrySelectFilter(RpgMapDangerBriefFilter.AllZones));
                        Assert.IsFalse(panel.TrySetThreatCriteria(4, RpgMapThreatTier.HazardBoss));
                        Assert.IsFalse(panel.TryClickRefresh(12f));
                        Assert.IsFalse(panel.TryClickClose());
                        Assert.AreEqual(RpgMapDangerBriefFilter.UnclearedOnly, panel.ActiveFilter);
                        Assert.AreEqual(1, panel.MinEffectiveThreatLevel);
                        Assert.IsNull(panel.TierFilter);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(ribbon, panel.SummaryRibbonText);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                        Assert.AreEqual(silver, panel.LastPayoutSummary.RemainingStandardSilver);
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
        public void DangerTacticalBriefHudPanel_DisabledCanvasRejectsRefreshFiltersAndCloseUntilRestored()
        {
            var root = new GameObject("DangerBriefDisabledCanvasRoot");
            try
            {
                var clearFlags = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => clearFlags.TryGetValue(k, out int v) ? v : 0;
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapDangerTacticalBriefHudPanel(root.transform, boot, read))
                {
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapDangerTacticalBriefHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("DangerBriefModalBox");
                    var all = modal.Find("Tab_AllZones").GetComponent<Button>();
                    var refresh = modal.Find("RefreshDangerBriefButton").GetComponent<Button>();
                    var close = modal.Find("CloseDangerBriefButton").GetComponent<Button>();
                    int total = panel.LastBrief.TotalDangerZones;
                    int silver = panel.LastPayoutSummary.RemainingStandardSilver;
                    int reputation = panel.RemainingFirstClearStandardReputation;
                    string header = panel.HeaderText;
                    string ribbon = panel.SummaryRibbonText;
                    Assert.Greater(total, 0);
                    string marker = panel.LastBrief.NearestUnclearedZone.MarkerId;

                    canvas.enabled = false;
                    Assert.IsTrue(refresh.IsInteractable());
                    clearFlags[RpgMapDangerVictoryRewardService.FirstClearKey(marker)] = 1;
                    refresh.onClick.Invoke();
                    all.onClick.Invoke();
                    close.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickRefresh(5f));
                    Assert.IsFalse(panel.TrySelectFilter(RpgMapDangerBriefFilter.AllZones));
                    Assert.IsFalse(panel.TrySetThreatCriteria(4, RpgMapThreatTier.HazardBoss));
                    Assert.IsFalse(panel.TryClickClose());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(RpgMapDangerBriefFilter.UnclearedOnly, panel.ActiveFilter);
                    Assert.AreEqual(1, panel.MinEffectiveThreatLevel);
                    Assert.IsNull(panel.TierFilter);
                    Assert.AreEqual(total, panel.DisplayedRowCount);
                    Assert.AreEqual(silver, panel.LastPayoutSummary.RemainingStandardSilver);
                    Assert.AreEqual(reputation, panel.RemainingFirstClearStandardReputation);
                    Assert.AreEqual(header, panel.HeaderText);
                    Assert.AreEqual(ribbon, panel.SummaryRibbonText);

                    // Programmatic synchronization remains valid while input is disabled.
                    panel.Refresh(5f);
                    Assert.AreEqual(total - 1, panel.DisplayedRowCount);
                    Assert.Less(panel.LastPayoutSummary.RemainingStandardSilver, silver);
                    Assert.Less(panel.RemainingFirstClearStandardReputation, reputation);

                    canvas.enabled = true;
                    all.onClick.Invoke();
                    Assert.AreEqual(RpgMapDangerBriefFilter.AllZones, panel.ActiveFilter);
                    Assert.AreEqual(total, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.TrySetThreatCriteria(1, panel.LastBrief.Entries[0].Tier));
                    Assert.IsTrue(panel.TrySetThreatCriteria());
                    Assert.IsTrue(panel.TryClickRefresh(6f));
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
        public void DangerTacticalBriefHudPanel_FiltersClearedZonesRespectsCanvasGroupLockAndZeroLeak()
        {
            var root = new GameObject("MapDangerTacticalBriefHudPanelTestRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapDangerTacticalBriefHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.TrySelectFilter(RpgMapDangerBriefFilter.AllZones);
                    warmupPanel.TryClickClose();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var clearFlags = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => clearFlags.TryGetValue(k, out int v) ? v : 0;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapDangerTacticalBriefHudPanel(root.transform, boot, read))
                {
                    // Hidden panel rejects Try* calls AND direct stale tab callbacks cleanly.
                    Assert.IsFalse(panel.TrySelectFilter(RpgMapDangerBriefFilter.AllZones));
                    Assert.IsFalse(panel.TrySetThreatCriteria(3, RpgMapThreatTier.ElitePatrol));
                    Assert.IsFalse(panel.TryClickRefresh(1f));
                    Assert.IsFalse(panel.TryClickClose());
                    Button allZonesBtn = root.transform
                        .Find("MapDangerTacticalBriefHudPanel/DangerBriefModalBox/Tab_AllZones")
                        .GetComponent<Button>();
                    allZonesBtn.onClick.Invoke();
                    Assert.AreEqual(RpgMapDangerBriefFilter.UnclearedOnly, panel.ActiveFilter);

                    Assert.IsTrue(panel.Show());
                    int totalZones = panel.LastBrief.TotalDangerZones;
                    Assert.Greater(totalZones, 0);
                    Assert.AreEqual(totalZones, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.SummaryRibbonText.Contains("最近未清剿"));
                    Assert.AreEqual(totalZones, panel.LastPayoutSummary.RemainingZones);
                    Assert.Greater(panel.LastPayoutSummary.RemainingLockBreakSilver,
                        panel.LastPayoutSummary.RemainingStandardSilver);
                    StringAssert.Contains("清剿收益预估", panel.PayoutSummaryText);
                    StringAssert.Contains("余赏", panel.HeaderText);
                    Assert.AreEqual(totalZones, panel.LastFirstClearSummary.RemainingDangerZones);
                    Assert.Greater(panel.RemainingFirstClearLockBreakReputation,
                        panel.RemainingFirstClearStandardReputation);
                    StringAssert.Contains("【首破悬赏余量】", panel.FirstClearSummaryText);
                    StringAssert.Contains("余声望", panel.HeaderText);

                    // Mark first DangerZone cleared -> UnclearedOnly drops by 1; AllZones keeps full count.
                    string firstMarkerId = panel.LastBrief.NearestUnclearedZone.MarkerId;
                    int initialRemainingSilver = panel.LastPayoutSummary.RemainingStandardSilver;
                    int initialRemainingRep = panel.RemainingFirstClearStandardReputation;
                    clearFlags[RpgMapDangerVictoryRewardService.FirstClearKey(firstMarkerId)] = 1;
                    Assert.IsTrue(panel.TryClickRefresh(5f));
                    Assert.AreEqual(totalZones - 1, panel.DisplayedRowCount);
                    Assert.Less(panel.LastPayoutSummary.RemainingStandardSilver, initialRemainingSilver);
                    Assert.AreEqual(1, panel.LastFirstClearSummary.ClearedDangerZones);
                    Assert.Less(panel.RemainingFirstClearStandardReputation, initialRemainingRep);

                    // Parent CanvasGroup lock prevents tab switch, criteria change, refresh, close, AND direct stale callbacks cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TrySelectFilter(RpgMapDangerBriefFilter.AllZones));
                    Assert.IsFalse(panel.TrySetThreatCriteria(4, RpgMapThreatTier.HazardBoss));
                    Assert.IsFalse(panel.TryClickRefresh(6f));
                    Assert.IsFalse(panel.TryClickClose());
                    allZonesBtn.onClick.Invoke();
                    Assert.AreEqual(RpgMapDangerBriefFilter.UnclearedOnly, panel.ActiveFilter);
                    Assert.AreEqual(1, panel.MinEffectiveThreatLevel);
                    Assert.IsNull(panel.TierFilter);
                    group.interactable = true;

                    Assert.IsTrue(panel.TrySelectFilter(RpgMapDangerBriefFilter.AllZones));
                    Assert.AreEqual(totalZones, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.HeaderText.Contains("已首破 1/" + totalZones));

                    // Apply threat tier filter matching first entry and then reset back to all entries.
                    RpgMapThreatTier sampleTier = panel.LastBrief.Entries[0].Tier;
                    Assert.IsTrue(panel.TrySetThreatCriteria(minEffectiveThreatLevel: 1, tierFilter: sampleTier));
                    Assert.AreEqual(sampleTier, panel.TierFilter);
                    Assert.Greater(panel.DisplayedRowCount, 0);
                    Assert.LessOrEqual(panel.DisplayedRowCount, totalZones);

                    Assert.IsTrue(panel.TrySetThreatCriteria(minEffectiveThreatLevel: 1, tierFilter: null));
                    Assert.AreEqual(totalZones, panel.DisplayedRowCount);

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
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
