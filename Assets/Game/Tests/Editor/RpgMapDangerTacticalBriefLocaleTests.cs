using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapDangerTacticalBriefLocaleTests
    {
        [Test]
        public void ChangingLanguageUpdatesControlsWithoutResettingFiltersOrClipping()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapDangerTacticalBriefLocaleTests");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapDangerTacticalBriefHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show(RpgMapDangerBriefFilter.AllZones));
                    Assert.IsTrue(panel.TrySetThreatCriteria(3, RpgMapThreatTier.ElitePatrol));
                    Assert.AreEqual(RpgMapDangerBriefFilter.AllZones, panel.ActiveFilter);
                    Assert.AreEqual(3, panel.MinEffectiveThreatLevel);
                    Assert.AreEqual(RpgMapThreatTier.ElitePatrol, panel.TierFilter);

                    Transform modal = root.transform.Find("MapDangerTacticalBriefHudPanel/DangerBriefModalBox");
                    Assert.IsNotNull(modal);
                    Text headerLabel = modal.Find("HeaderLabel").GetComponent<Text>();
                    Assert.IsNotNull(headerLabel);
                    Text unclearedTab = modal.Find("Tab_UnclearedOnly").GetComponentInChildren<Text>(true);
                    Text allZonesTab = modal.Find("Tab_AllZones").GetComponentInChildren<Text>(true);
                    Text levelLabel = modal.Find("CycleThreatLevelButton").GetComponentInChildren<Text>(true);
                    Text tierLabel = modal.Find("CycleThreatTierButton").GetComponentInChildren<Text>(true);
                    Text refreshLabel = modal.Find("RefreshDangerBriefButton").GetComponentInChildren<Text>(true);
                    Text closeLabel = modal.Find("CloseDangerBriefButton").GetComponentInChildren<Text>(true);
                    Transform rowsContainer = modal.Find("DangerZoneRows");
                    Assert.IsNotNull(rowsContainer);

                    int rowCountBefore = panel.DisplayedRowCount;
                    GameObject firstRowBefore = rowsContainer.childCount > 0
                        ? rowsContainer.GetChild(0).gameObject
                        : null;
                    string headerBefore = panel.HeaderText;
                    string ribbonBefore = panel.SummaryRibbonText;

                    Assert.AreEqual("未清剿目标", unclearedTab.text);
                    Assert.AreEqual("全境危险区", allZonesTab.text);
                    Assert.AreEqual("最低威胁：3", levelLabel.text);
                    Assert.AreEqual("类型：精英巡逻", tierLabel.text);
                    Assert.AreEqual("刷新战备简报", refreshLabel.text);
                    Assert.AreEqual("关闭简报", closeLabel.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

                    Assert.AreEqual("Uncleared targets", unclearedTab.text);
                    Assert.AreEqual("All danger zones", allZonesTab.text);
                    Assert.AreEqual("Min threat: 3", levelLabel.text);
                    Assert.AreEqual("Type: elite patrol", tierLabel.text);
                    Assert.AreEqual("Refresh briefing", refreshLabel.text);
                    Assert.AreEqual("Close briefing", closeLabel.text);
                    Assert.AreEqual(RpgMapDangerBriefFilter.AllZones, panel.ActiveFilter);
                    Assert.AreEqual(3, panel.MinEffectiveThreatLevel);
                    Assert.AreEqual(RpgMapThreatTier.ElitePatrol, panel.TierFilter);
                    Assert.AreEqual(rowCountBefore, panel.DisplayedRowCount);
                    if (firstRowBefore != null)
                    {
                        Assert.AreSame(firstRowBefore, rowsContainer.GetChild(0).gameObject);
                    }
                    string expectedHeaderEn = string.Format(
                        "[Danger zone briefing] {0} (first clears {1}/{2} | {3} left | bounty left {4}/lock-break {5} | standing left {6}/lock-break {7})",
                        panel.LastBrief.MapDisplayNameZh,
                        panel.LastBrief.ClearedDangerZones,
                        panel.LastBrief.TotalDangerZones,
                        panel.LastBrief.RemainingDangerZones,
                        panel.LastPayoutSummary.RemainingStandardSilver,
                        panel.LastPayoutSummary.RemainingLockBreakSilver,
                        panel.RemainingFirstClearStandardReputation,
                        panel.RemainingFirstClearLockBreakReputation);
                    Assert.AreEqual(expectedHeaderEn, panel.HeaderText);
                    Text ribbonLabel = modal.Find("SummaryRibbonBox/SummaryRibbonLabel").GetComponent<Text>();
                    Assert.IsNotNull(ribbonLabel);
                    var matching = RpgMapDangerZoneTacticalBriefService.FilterEntries(panel.LastBrief,
                        false, 3, RpgMapThreatTier.ElitePatrol);
                    string expectedEntryEn = matching.Count > 0
                        ? RpgMapDangerTacticalBriefHudPanel.FormatEntrySummary(matching[0])
                        : string.Empty;
                    string expectedRibbon = matching.Count > 0
                        ? "Nearest uncleared: " + expectedEntryEn
                        : "No uncleared targets under the current filters (" + panel.LastBrief.RemainingDangerZones + " still left in this region).";
                    Assert.AreEqual(expectedRibbon, panel.SummaryRibbonText);
                    Text firstRowLabel = firstRowBefore != null
                        ? firstRowBefore.transform.Find("Label").GetComponent<Text>()
                        : null;
                    if (matching.Count > 0)
                    {
                        StringAssert.Contains("| Threat Lv.", expectedEntryEn);
                        StringAssert.Contains("| Bearing:", expectedEntryEn);
                        StringAssert.Contains("| Est. Salt-Silver", expectedEntryEn);
                        Assert.IsNotNull(firstRowLabel);
                        Assert.AreEqual(expectedEntryEn, firstRowLabel.text);
                    }

                    AssertControlsReadableAtAspect(
                        panel, 320f / 568f,
                        unclearedTab, allZonesTab, levelLabel, tierLabel, refreshLabel, closeLabel);
                    Assert.IsFalse(headerLabel.resizeTextForBestFit, headerLabel.name);
                    Assert.AreEqual(30, headerLabel.fontSize);
                    Assert.LessOrEqual(headerLabel.preferredHeight, headerLabel.rectTransform.rect.height + 1f, headerLabel.text);
                    Assert.LessOrEqual(ribbonLabel.preferredHeight, ribbonLabel.rectTransform.rect.height + 1f, ribbonLabel.text);
                    if (firstRowLabel != null)
                    {
                        Assert.LessOrEqual(firstRowLabel.preferredHeight, firstRowLabel.rectTransform.rect.height + 1f, firstRowLabel.text);
                    }

                    AssertControlsReadableAtAspect(
                        panel, 16f / 9f,
                        unclearedTab, allZonesTab, levelLabel, tierLabel, refreshLabel, closeLabel);
                    Assert.IsFalse(headerLabel.resizeTextForBestFit, headerLabel.name);
                    Assert.AreEqual(11, headerLabel.fontSize);
                    Assert.LessOrEqual(headerLabel.preferredHeight, headerLabel.rectTransform.rect.height + 1f, headerLabel.text);
                    Assert.LessOrEqual(ribbonLabel.preferredHeight, ribbonLabel.rectTransform.rect.height + 1f, ribbonLabel.text);
                    if (firstRowLabel != null)
                    {
                        Assert.LessOrEqual(firstRowLabel.preferredHeight, firstRowLabel.rectTransform.rect.height + 1f, firstRowLabel.text);
                    }

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                    Assert.AreEqual(headerBefore, panel.HeaderText);
                    Assert.AreEqual(15, headerLabel.fontSize);
                    Assert.AreEqual("未清剿目标", unclearedTab.text);
                    Assert.AreEqual("全境危险区", allZonesTab.text);
                    Assert.AreEqual("最低威胁：3", levelLabel.text);
                    Assert.AreEqual("类型：精英巡逻", tierLabel.text);
                    Assert.AreEqual("刷新战备简报", refreshLabel.text);
                    Assert.AreEqual("关闭简报", closeLabel.text);
                    Assert.AreEqual(ribbonBefore, panel.SummaryRibbonText);
                    if (firstRowLabel != null && matching.Count > 0)
                    {
                        Assert.AreEqual(matching[0].SummaryLineZh, firstRowLabel.text);
                    }
                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(42, headerLabel.fontSize);
                    Assert.LessOrEqual(headerLabel.preferredHeight, headerLabel.rectTransform.rect.height + 1f, headerLabel.text);
                    Assert.AreEqual(RpgMapDangerBriefFilter.AllZones, panel.ActiveFilter);
                    Assert.AreEqual(3, panel.MinEffectiveThreatLevel);
                    Assert.AreEqual(RpgMapThreatTier.ElitePatrol, panel.TierFilter);

                    panel.Dispose();
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FilteredAndCompletedStatusFollowLanguageWithoutRefreshingDangerProgress()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("DangerBriefStatusLocale");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var clearFlags = new Dictionary<string, int>();
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapDangerTacticalBriefHudPanel(root.transform, boot,
                    key => clearFlags.TryGetValue(key, out int value) ? value : 0);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                Assert.IsTrue(panel.Show());
                int remaining = panel.LastBrief.RemainingDangerZones;
                Assert.Greater(remaining, 0);
                int wallet = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                int remainingSilver = panel.LastPayoutSummary.RemainingStandardSilver;
                int remainingReputation = panel.RemainingFirstClearStandardReputation;
                var canvas = root.transform.Find("MapDangerTacticalBriefHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("DangerBriefModalBox");
                var ribbon = modal.Find("SummaryRibbonBox/SummaryRibbonLabel").GetComponent<Text>();
                var empty = modal.Find("EmptyFilterLabel").GetComponent<Text>();

                Assert.IsTrue(panel.TrySetThreatCriteria(5, RpgMapThreatTier.Skirmisher));
                Assert.AreEqual(0, panel.DisplayedRowCount);
                void AssertEmpty(string expectedRibbon, string expectedEmpty, string frame)
                {
                    Assert.AreEqual(RpgMapDangerBriefFilter.UnclearedOnly, panel.ActiveFilter);
                    Assert.AreEqual(5, panel.MinEffectiveThreatLevel);
                    Assert.AreEqual(RpgMapThreatTier.Skirmisher, panel.TierFilter);
                    Assert.AreEqual(0, panel.DisplayedRowCount);
                    Assert.IsTrue(empty.gameObject.activeInHierarchy);
                    Assert.AreEqual(expectedRibbon, ribbon.text);
                    Assert.AreEqual(expectedEmpty, empty.text);
                    foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                    {
                        panel.ApplyLayoutForViewportAspect(aspect);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(ribbon.preferredHeight, ribbon.rectTransform.rect.height + 1f);
                        Assert.LessOrEqual(empty.preferredHeight, empty.rectTransform.rect.height + 1f);
                    }
                    Assert.AreEqual(wallet, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, frame, 320, 568);
                }

                AssertEmpty("当前筛选下没有未清剿目标（本境仍有 " + remaining + " 处）。",
                    "没有符合当前筛选的危险区，请调整威胁等级或类型。",
                    "map-danger-status-filtered-320x568-zh");
                foreach (var entry in panel.LastBrief.Entries)
                    clearFlags[RpgMapDangerVictoryRewardService.FirstClearKey(entry.MarkerId)] = 1;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertEmpty("No uncleared targets under the current filters (" + remaining + " still left in this region).",
                    "No danger zones match the current filters. Adjust the threat level or type.",
                    "map-danger-status-filtered-320x568-en");
                Assert.AreEqual(remaining, panel.LastBrief.RemainingDangerZones, "Locale is not a live refresh.");
                Assert.AreEqual(remainingSilver, panel.LastPayoutSummary.RemainingStandardSilver);
                Assert.AreEqual(remainingReputation, panel.RemainingFirstClearStandardReputation);

                Assert.IsTrue(panel.TryClickRefresh(0f));
                Assert.AreEqual(0, panel.LastBrief.RemainingDangerZones);
                Assert.AreEqual(0, panel.LastPayoutSummary.RemainingStandardSilver);
                Assert.AreEqual(0, panel.RemainingFirstClearStandardReputation);
                AssertEmpty("Every danger zone in this region has had its first clear.",
                    "Every danger zone here has had its first clear. Switch to All danger zones to see the record.",
                    "map-danger-status-cleared-320x568-en");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertEmpty("本境所有危险区均已完成首破清剿。",
                    "本境危险区均已首破，切换全境危险区可查看记录。",
                    "map-danger-status-cleared-320x568-zh");

                Assert.IsTrue(panel.TrySelectFilter(RpgMapDangerBriefFilter.AllZones));
                Assert.IsTrue(panel.TrySetThreatCriteria(1, null));
                Assert.AreEqual(remaining, panel.DisplayedRowCount);
                Assert.IsFalse(empty.gameObject.activeSelf);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreEqual("Every danger zone in this region has had its first clear.", ribbon.text);
                Assert.AreEqual(remaining, panel.DisplayedRowCount);
                Assert.IsFalse(empty.gameObject.activeSelf);
                Assert.AreEqual(wallet, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        private static void AssertControlsReadableAtAspect(
            RpgMapDangerTacticalBriefHudPanel panel,
            float viewportAspect,
            params Text[] labels)
        {
            panel.ApplyLayoutForViewportAspect(viewportAspect);
            Canvas.ForceUpdateCanvases();
            foreach (Text label in labels)
            {
                Assert.IsFalse(label.resizeTextForBestFit, label.name);
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f, label.text);
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
            }
        }
    }
}
