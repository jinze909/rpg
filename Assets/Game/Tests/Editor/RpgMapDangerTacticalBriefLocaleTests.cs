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
                    Assert.AreEqual(headerBefore, panel.HeaderText);
                    Assert.AreEqual(ribbonBefore, panel.SummaryRibbonText);

                    AssertControlsReadableAtAspect(
                        panel, 320f / 568f,
                        unclearedTab, allZonesTab, levelLabel, tierLabel, refreshLabel, closeLabel);
                    AssertControlsReadableAtAspect(
                        panel, 16f / 9f,
                        unclearedTab, allZonesTab, levelLabel, tierLabel, refreshLabel, closeLabel);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                    Assert.AreEqual("未清剿目标", unclearedTab.text);
                    Assert.AreEqual("全境危险区", allZonesTab.text);
                    Assert.AreEqual("最低威胁：3", levelLabel.text);
                    Assert.AreEqual("类型：精英巡逻", tierLabel.text);
                    Assert.AreEqual("刷新战备简报", refreshLabel.text);
                    Assert.AreEqual("关闭简报", closeLabel.text);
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
