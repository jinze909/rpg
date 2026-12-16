using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionMilestonesSummaryStatusLocaleTests
    {
        [Test]
        public void SummaryAndClaimedStatusFollowLiveLocaleWithoutRebuildingRowsOrReclaiming()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MilestonesSummaryStatusLocaleRoot");
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var region in RpgExpandedWorldScale.AllSpecs)
            {
                store[RpgMapRegionalReputationService.ReputationKey(region.MapId)] =
                    RpgMapRegionalReputationService.SwornThreshold;
            }

            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    using (var panel = new RpgMapExpeditionMilestonesHudPanel(
                        root.transform,
                        boot,
                        k => store.TryGetValue(k, out int value) ? value : 0,
                        (k, v) => store[k] = v))
                    {
                        var canvas = root.transform.Find("MapExpeditionMilestonesHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("MilestonesModalBox").GetComponent<RectTransform>();
                        var summary = modal.Find("SummaryLabel").GetComponent<Text>();
                        var status = modal.Find("StatusLabel").GetComponent<Text>();
                        var rowsRect = modal.Find("MilestoneRows").GetComponent<RectTransform>();

                        Assert.IsTrue(panel.Show());
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();

                        Assert.IsTrue(panel.TryClickClaimAllEligible());
                        int balanceAfterClaim = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                        int claimedAfterClaim = panel.ClaimedCount;
                        Transform firstRow = rowsRect.GetChild(0);

                        string zhSummary = panel.SummaryText;
                        string zhStatus = panel.StatusText;
                        StringAssert.Contains("补给箱", zhSummary);
                        StringAssert.Contains("风物轶事", zhSummary);
                        StringAssert.Contains("已领取", zhStatus);
                        Assert.AreEqual(36, summary.fontSize);
                        Assert.AreEqual(34, status.fontSize);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(summary.preferredHeight, summary.rectTransform.rect.height + 1f);
                        Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-milestones-summary-status-320x568-zh", 320, 568);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Canvas.ForceUpdateCanvases();
                        StringAssert.Contains("Supply caches", panel.SummaryText);
                        StringAssert.Contains("Local lore", panel.SummaryText);
                        StringAssert.Contains("Regional bounties", panel.SummaryText);
                        StringAssert.Contains("Claimed", panel.StatusText);
                        StringAssert.Contains("salt silver +300", panel.StatusText);
                        Assert.AreEqual(26, summary.fontSize);
                        Assert.AreEqual(30, status.fontSize);
                        Assert.IsFalse(summary.resizeTextForBestFit);
                        Assert.IsFalse(status.resizeTextForBestFit);
                        Assert.LessOrEqual(summary.preferredHeight, summary.rectTransform.rect.height + 1f);
                        Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f);
                        Assert.AreSame(firstRow, rowsRect.GetChild(0));
                        Assert.AreEqual(balanceAfterClaim, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        Assert.AreEqual(claimedAfterClaim, panel.ClaimedCount);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-milestones-summary-status-320x568-en", 320, 568);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Canvas.ForceUpdateCanvases();
                        Assert.AreEqual(zhSummary, panel.SummaryText);
                        Assert.AreEqual(zhStatus, panel.StatusText);
                        Assert.AreEqual(36, summary.fontSize);
                        Assert.AreEqual(34, status.fontSize);
                        Assert.AreSame(firstRow, rowsRect.GetChild(0));

                        panel.ApplyLayoutForViewportAspect(16f / 9f);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Canvas.ForceUpdateCanvases();
                        Assert.AreEqual(12, summary.fontSize);
                        Assert.AreEqual(12, status.fontSize);
                        Assert.LessOrEqual(summary.preferredHeight, summary.rectTransform.rect.height + 1f);
                        Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f);
                    }

                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
