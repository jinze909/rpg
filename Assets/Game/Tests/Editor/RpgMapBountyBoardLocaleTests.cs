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
                    Text headerLabel = modal.Find("HeaderLabel").GetComponent<Text>();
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
                    string expectedHeaderEn = string.Format(
                        RpgUiLocalization.Get("map.bounty.board.header", RpgUiLocalization.English),
                        boot.Driver.Facade.Session.Host.Layout.Spec.DisplayNameZh,
                        panel.ClaimedCount,
                        panel.TotalBountyCount,
                        panel.ClaimableCount,
                        panel.RemainingSaltSilver,
                        boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(expectedHeaderEn, panel.HeaderText);
                    Assert.AreEqual("After surveying districts, recovering supplies or opening shortcuts, settle your Salt-Silver bounties here in one go.", panel.FeedbackText);

                    AssertControlsReadableAtAspect(panel, 320f / 568f, headerLabel, activeTabLabel, allRegionsTabLabel, claimLabel, closeLabel);
                    Assert.AreEqual(36, headerLabel.fontSize);
                    AssertControlsReadableAtAspect(panel, 16f / 9f, headerLabel, activeTabLabel, allRegionsTabLabel, claimLabel, closeLabel);
                    Assert.AreEqual(20, headerLabel.fontSize);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                    Assert.AreEqual(headerBefore, panel.HeaderText);
                    Assert.AreEqual("本境悬赏（3）", activeTabLabel.text);
                    Assert.AreEqual("四境总榜（12）", allRegionsTabLabel.text);
                    Assert.AreEqual("领取本境已达标悬赏（+" + claimableSilver + " 盐银）", claimLabel.text);
                    Assert.AreEqual("关闭悬赏榜", closeLabel.text);
                    Assert.AreEqual(feedbackBefore, panel.FeedbackText);
                    Assert.AreEqual(RpgMapBountyBoardScope.AllRegions, panel.ActiveScope);
                    AssertControlsReadableAtAspect(panel, 320f / 568f, headerLabel, activeTabLabel, allRegionsTabLabel, claimLabel, closeLabel);
                    Assert.AreEqual(44, headerLabel.fontSize);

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
        public void SettlementFeedbackFollowsLiveLanguageWithoutRevalidatingQuoteOrPayingAgain()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapBountyBoardFeedbackLocale");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapBountyBoardHudPanel(root.transform, boot);
                UnlockRegionShortcuts(boot, RpgWorldMapId.EchoWell);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                Assert.IsTrue(panel.Show(RpgMapBountyBoardScope.AllRegions));
                var canvas = root.transform.Find("MapBountyBoardHudPanel").GetComponent<Canvas>();
                Transform modal = canvas.transform.Find("BountyBoardModalBox");
                var feedback = modal.Find("FeedbackLabel").GetComponent<Text>();
                var rows = modal.Find("BountyRows");
                var facade = boot.Driver.Facade;
                var supply = facade.BountyAndSupply;
                int walletBefore = supply.SaltSilverBalance;
                Assert.AreEqual(60, panel.ClaimableSaltSilver);
                Assert.AreEqual(1, panel.ClaimableCount);

                void AssertMessage(string expected, string frame)
                {
                    Assert.AreEqual(expected, feedback.text);
                    Assert.AreEqual(expected, panel.FeedbackText);
                    Assert.AreEqual(RpgMapBountyBoardScope.AllRegions, panel.ActiveScope);
                    Assert.AreEqual(12, panel.DisplayedRowCount);
                    AssertControlsReadableAtAspect(panel, 320f / 568f, feedback);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, frame, 320, 568);
                    AssertControlsReadableAtAspect(panel, 16f / 9f, feedback);
                    AssertControlsReadableAtAspect(panel, 320f / 568f, feedback);
                }

                AssertMessage("完成片区踏勘、补给回收或捷径贯通后，可在此一键结算盐银悬赏。",
                    "map-bounty-feedback-intro-320x568-zh");
                var host = facade.Session.Host;
                Assert.GreaterOrEqual(host.Layout.Markers.Count, 6);
                for (int i = 0; i < 6; i++)
                {
                    string id = host.Layout.Markers[i].Id;
                    if (!host.Tracker.IsMarkerDiscovered(id))
                        Assert.IsTrue(host.Tracker.TryDiscoverMarker(id));
                }
                GameObject quotedRow = rows.GetChild(0).gameObject;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertMessage("After surveying districts, recovering supplies or opening shortcuts, settle your Salt-Silver bounties here in one go.",
                    "map-bounty-feedback-intro-320x568-en");
                Assert.AreSame(quotedRow, rows.GetChild(0).gameObject);
                Assert.AreEqual(60, panel.ClaimableSaltSilver, "Locale must not replace the displayed quote.");
                Assert.AreEqual(walletBefore, supply.SaltSilverBalance);

                Assert.IsTrue(panel.TryClickClaimEligible());
                Assert.AreEqual(0, panel.ClaimedCount);
                Assert.AreEqual(walletBefore, supply.SaltSilverBalance);
                Assert.AreEqual(100, panel.ClaimableSaltSilver);
                AssertMessage("This region's bounties changed. Check them and try again.",
                    "map-bounty-feedback-changed-320x568-en");
                GameObject refreshedRow = rows.GetChild(0).gameObject;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertMessage("本境悬赏已更新，请确认后重试",
                    "map-bounty-feedback-changed-320x568-zh");
                Assert.AreSame(refreshedRow, rows.GetChild(0).gameObject);
                Assert.AreEqual(walletBefore, supply.SaltSilverBalance);

                Assert.IsTrue(panel.TryClickClaimEligible());
                Assert.AreEqual(2, panel.ClaimedCount);
                Assert.AreEqual(0, panel.ClaimableCount);
                Assert.AreEqual(walletBefore + 100, supply.SaltSilverBalance);
                AssertMessage("已结算 2 项悬赏，入账盐银 +100！",
                    "map-bounty-feedback-claimed-320x568-zh");
                GameObject settledRow = rows.GetChild(0).gameObject;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertMessage("Settled 2 bounties, Salt-Silver +100!",
                    "map-bounty-feedback-claimed-320x568-en");
                Assert.AreSame(settledRow, rows.GetChild(0).gameObject);
                Assert.IsFalse(panel.TryClickClaimEligible());
                Assert.AreEqual(2, panel.ClaimedCount);
                Assert.AreEqual(walletBefore + 100, supply.SaltSilverBalance);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreEqual("已结算 2 项悬赏，入账盐银 +100！", panel.FeedbackText);
                Assert.AreEqual(walletBefore + 100, supply.SaltSilverBalance);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BountyBoardRowsLocalizeLiveWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapBountyBoardRowsLocale");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapBountyBoardHudPanel(root.transform, boot);
                UnlockRegionShortcuts(boot, RpgWorldMapId.EchoWell);
                Assert.IsTrue(panel.Show(RpgMapBountyBoardScope.ActiveMap));

                Transform rows = root.transform.Find("MapBountyBoardHudPanel/BountyBoardModalBox/BountyRows");
                Assert.AreEqual(3, rows.childCount);

                Transform readyRow = null;
                Transform inProgressRow = null;
                foreach (Transform row in rows)
                {
                    string text = row.Find("Label").GetComponent<Text>().text;
                    if (text.StartsWith("[可领取] "))
                        readyRow = row;
                    else if (text.StartsWith("[进行中] "))
                        inProgressRow = row;
                }
                Assert.IsNotNull(readyRow);
                Assert.IsNotNull(inProgressRow);

                Text readyLabel = readyRow.Find("Label").GetComponent<Text>();
                Text inProgressLabel = inProgressRow.Find("Label").GetComponent<Text>();
                StringAssert.Contains("赏金：盐银 +", readyLabel.text);
                StringAssert.Contains("进度：", readyLabel.text);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreSame(readyRow, rows.Find(readyRow.name));
                Assert.AreSame(inProgressRow, rows.Find(inProgressRow.name));
                StringAssert.StartsWith("[Ready] ", readyLabel.text);
                StringAssert.Contains("Reward: Salt-Silver +", readyLabel.text);
                StringAssert.Contains("Progress:", readyLabel.text);
                StringAssert.StartsWith("[In progress] ", inProgressLabel.text);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreSame(readyRow, rows.Find(readyRow.name));
                StringAssert.StartsWith("[可领取] ", readyLabel.text);
                StringAssert.StartsWith("[进行中] ", inProgressLabel.text);

                Assert.IsTrue(panel.TrySelectScope(RpgMapBountyBoardScope.AllRegions));
                Assert.AreEqual(12, rows.childCount);

                Transform allReadyRow = null;
                Transform allOpenRow = null;
                foreach (Transform row in rows)
                {
                    string text = row.Find("Label").GetComponent<Text>().text;
                    if (text.StartsWith("[可领] "))
                        allReadyRow = row;
                    else if (text.StartsWith("[未领] "))
                        allOpenRow = row;
                }
                Assert.IsNotNull(allReadyRow);
                Assert.IsNotNull(allOpenRow);

                Text allReadyLabel = allReadyRow.Find("Label").GetComponent<Text>();
                Text allOpenLabel = allOpenRow.Find("Label").GetComponent<Text>();
                StringAssert.Contains("（目标 ", allReadyLabel.text);
                StringAssert.Contains("盐银 +", allReadyLabel.text);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreSame(allReadyRow, rows.Find(allReadyRow.name));
                Assert.AreSame(allOpenRow, rows.Find(allOpenRow.name));
                StringAssert.StartsWith("[Ready] ", allReadyLabel.text);
                StringAssert.Contains("(target ", allReadyLabel.text);
                StringAssert.Contains("Salt-Silver +", allReadyLabel.text);
                StringAssert.StartsWith("[Open] ", allOpenLabel.text);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreSame(allReadyRow, rows.Find(allReadyRow.name));
                StringAssert.StartsWith("[可领] ", allReadyLabel.text);
                StringAssert.StartsWith("[未领] ", allOpenLabel.text);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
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
