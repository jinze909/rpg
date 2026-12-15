using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapBountyBoardLocaleTests
    {
        [Test]
        public void ChangingLanguageUpdatesNavigationAndActionsWithoutResettingScopeOrClipping()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapBountyBoardLocaleTests");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBountyBoardHudPanel(root.transform, boot))
                {
                    UnlockRegionShortcuts(boot, RpgWorldMapId.EchoWell);
                    Assert.IsTrue(panel.Show(RpgMapBountyBoardScope.AllRegions));
                    Assert.AreEqual(RpgMapBountyBoardScope.AllRegions, panel.ActiveScope);
                    Assert.Greater(panel.ClaimableCount, 0);

                    Transform modal = root.transform.Find("MapBountyBoardHudPanel/BountyBoardModalBox");
                    Assert.IsNotNull(modal);
                    Text activeTabLabel = modal.Find("Tab_ActiveMap").GetComponentInChildren<Text>(true);
                    Text allRegionsTabLabel = modal.Find("Tab_AllRegions").GetComponentInChildren<Text>(true);
                    Text claimLabel = modal.Find("ClaimEligibleBountiesButton").GetComponentInChildren<Text>(true);
                    Text closeLabel = modal.Find("CloseBountyBoardButton").GetComponentInChildren<Text>(true);
                    Transform rowsContainer = modal.Find("BountyRows");
                    Assert.IsNotNull(rowsContainer);
                    Assert.AreEqual(12, panel.DisplayedRowCount);

                    GameObject firstRowBefore = rowsContainer.GetChild(0).gameObject;
                    string headerBefore = panel.HeaderText;
                    string feedbackBefore = panel.FeedbackText;
                    int claimableSilver = panel.ClaimableSaltSilver;

                    Assert.AreEqual("本境悬赏（3）", activeTabLabel.text);
                    Assert.AreEqual("四境总榜（12）", allRegionsTabLabel.text);
                    Assert.AreEqual("领取本境已达标悬赏（+" + claimableSilver + " 盐银）", claimLabel.text);
                    Assert.AreEqual("关闭悬赏榜", closeLabel.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

                    Assert.AreEqual("This region (3)", activeTabLabel.text);
                    Assert.AreEqual("All four regions (12)", allRegionsTabLabel.text);
                    Assert.AreEqual("Claim completed bounties here (+" + claimableSilver + " Salt-Silver)", claimLabel.text);
                    Assert.AreEqual("Close bounty board", closeLabel.text);
                    Assert.AreEqual(RpgMapBountyBoardScope.AllRegions, panel.ActiveScope);
                    Assert.AreEqual(12, panel.DisplayedRowCount);
                    Assert.AreSame(firstRowBefore, rowsContainer.GetChild(0).gameObject);
                    Assert.AreEqual(headerBefore, panel.HeaderText);
                    Assert.AreEqual(feedbackBefore, panel.FeedbackText);

                    AssertControlsReadableAtAspect(panel, 320f / 568f, activeTabLabel, allRegionsTabLabel, claimLabel, closeLabel);
                    AssertControlsReadableAtAspect(panel, 16f / 9f, activeTabLabel, allRegionsTabLabel, claimLabel, closeLabel);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                    Assert.AreEqual("本境悬赏（3）", activeTabLabel.text);
                    Assert.AreEqual("四境总榜（12）", allRegionsTabLabel.text);
                    Assert.AreEqual("领取本境已达标悬赏（+" + claimableSilver + " 盐银）", claimLabel.text);
                    Assert.AreEqual("关闭悬赏榜", closeLabel.text);
                    Assert.AreEqual(RpgMapBountyBoardScope.AllRegions, panel.ActiveScope);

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
            RpgMapBountyBoardHudPanel panel,
            float viewportAspect,
            params Text[] labels)
        {
            panel.ApplyLayoutForViewportAspect(viewportAspect);
            Canvas.ForceUpdateCanvases();
            foreach (Text label in labels)
            {
                Assert.IsFalse(label.resizeTextForBestFit, label.name);
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
            }
        }

        private static void UnlockRegionShortcuts(RpgMapSceneBootstrapper boot, RpgWorldMapId map)
        {
            var shortcuts = RpgMapContentCatalog.GetShortcuts(map);
            Assert.GreaterOrEqual(shortcuts.Count, 2);
            for (int i = 0; i < shortcuts.Count; i++)
            {
                var pos = new Vector2(shortcuts[i].TriggerTile.x + 0.5f,
                    shortcuts[i].TriggerTile.y + 0.5f);
                Assert.IsTrue(boot.Driver.Facade.ActivityDirector.CachesAndShortcuts
                    .TryUnlockNearbyShortcut(pos, 6f, out _));
            }
        }
    }
}
