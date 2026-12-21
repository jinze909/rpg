using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionReadinessHeadingLocaleTests
    {
        [Test]
        public void ReadinessHeadingFollowsLocaleForLocalAndRemotePreviewWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapExpeditionReadinessHeadingLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot);
                    try
                    {
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(120);
                        Assert.IsTrue(panel.Show(4f));
                        var canvas = root.transform.Find("MapExpeditionReadinessHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("ReadinessModalBox");
                        var header = modal.Find("HeaderLabel").GetComponent<Text>();
                        var rows = modal.Find("ReadinessRows");
                        Assert.AreEqual(4, rows.childCount);

                        Transform firstRow = rows.GetChild(0);
                        int balance = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                        int lockedLocal = panel.LastReport.LockedShortcutCount;
                        string localMap = panel.LastReport.MapDisplayNameZh;
                        string expectedLocalZh = $"【启程整备核验】{localMap}｜盐银余额 {balance}｜未通捷径 {lockedLocal} 处";
                        string expectedLocalEn = $"[Departure check] Echo Well Caverns | salt silver {balance} | {lockedLocal} shortcuts still closed";

                        Assert.AreEqual(expectedLocalZh, panel.HeaderText);
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-heading-local-320x568-zh", 320, 568);

                        firstRow = rows.GetChild(0);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual(expectedLocalEn, panel.HeaderText);
                        StringAssert.Contains("Echo Well Caverns", panel.GradeBannerText);
                        Assert.AreSame(firstRow, rows.GetChild(0));
                        Assert.AreEqual(balance, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        Assert.IsFalse(panel.IsPreviewingRemoteMap);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsFalse(header.resizeTextForBestFit);
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-heading-local-320x568-en", 320, 568);

                        Assert.IsTrue(panel.TryPreviewTargetMap(RpgWorldMapId.MineCamp));
                        Assert.IsTrue(panel.IsPreviewingRemoteMap);
                        Transform previewRow = rows.GetChild(0);
                        int lockedRemote = panel.LastReport.LockedShortcutCount;
                        string remoteMap = panel.LastReport.MapDisplayNameZh;
                        string expectedRemoteEn = $"[Expedition preview] Red Salt Mine Camp | salt silver {balance} | {lockedRemote} shortcuts still closed";
                        string expectedRemoteZh = $"【远征预检】{remoteMap}｜盐银余额 {balance}｜未通捷径 {lockedRemote} 处";
                        Assert.AreEqual(expectedRemoteEn, panel.HeaderText);
                        StringAssert.Contains("Red Salt Mine Camp", panel.GradeBannerText);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-heading-preview-320x568-en", 320, 568);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual(expectedRemoteZh, panel.HeaderText);
                        StringAssert.Contains(remoteMap, panel.GradeBannerText);
                        Assert.AreSame(previewRow, rows.GetChild(0));
                        Assert.IsTrue(panel.IsPreviewingRemoteMap);
                    }
                    finally
                    {
                        panel.Dispose();
                    }

                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReadinessFeedbackAndBuyButtonFollowLiveLocaleWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapExpeditionReadinessFeedbackLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                {
                    var facade = boot.Driver.Facade;
                    facade.BountyAndSupply.AddSaltSilver(300);
                    string snapshot = boot.ExportSaveJson();
                    Assert.IsTrue(panel.Show(5f));
                    panel.ApplyLayoutForViewportAspect(320f / 568f);

                    var canvas = root.transform.Find("MapExpeditionReadinessHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("ReadinessModalBox");
                    var feedback = modal.Find("FeedbackLabel").GetComponent<Text>();
                    var buyLabel = modal.Find("BuyRecommendedSuppliesButton").GetComponentInChildren<Text>(true);
                    var rows = modal.Find("ReadinessRows");

                    Transform firstRow = rows.GetChild(0);
                    Assert.AreEqual("出发前核对疗伤、照明、战术信号与修桥整备状态。", panel.FeedbackText);
                    Assert.AreEqual("一键补购欠缺补给", buyLabel.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual("Before setting out, check healing, light, tactical signals and bridge-repair readiness.", panel.FeedbackText);
                    Assert.AreEqual("Buy missing supplies", buyLabel.text);
                    Assert.AreSame(firstRow, rows.GetChild(0));
                    Assert.LessOrEqual(feedback.preferredHeight, feedback.rectTransform.rect.height + 1f, feedback.text);

                    // Stale save feedback switches live EN <-> ZH without rebuilding rows.
                    Assert.IsTrue(boot.TryImportSaveJson(snapshot, out string error), error);
                    Assert.IsFalse(panel.TryClickBuyRecommended());
                    Transform staleRow = rows.GetChild(0);
                    Assert.AreEqual("The save has changed. Check the new checklist before buying.", panel.FeedbackText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreEqual("存档已变化，请核对新的整备单后再补购。", panel.FeedbackText);
                    Assert.AreSame(staleRow, rows.GetChild(0));

                    // Purchase confirmation feedback switches live ZH <-> EN without rebuilding rows.
                    int expectedBought = panel.LastReport.RecommendedSupplyIds.Count;
                    Assert.Greater(expectedBought, 0);
                    Assert.IsTrue(panel.TryClickBuyRecommended());
                    Transform boughtRow = rows.GetChild(0);
                    Assert.AreEqual($"已补购 {expectedBought} 项推荐补给，整备状态已更新。", panel.FeedbackText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreEqual($"Bought {expectedBought} recommended supplies; readiness updated.", panel.FeedbackText);
                    Assert.AreSame(boughtRow, rows.GetChild(0));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReadinessChecklistRowsFollowLiveLocaleWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapExpeditionReadinessChecklistLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show(4f));
                    panel.ApplyLayoutForViewportAspect(320f / 568f);

                    var rows = root.transform.Find("MapExpeditionReadinessHudPanel/ReadinessModalBox/ReadinessRows");
                    Assert.AreEqual(4, rows.childCount);

                    Text RowLabel(string name) => rows.Find(name + "/Label").GetComponent<Text>();
                    Text healing = RowLabel("Check_Healing");
                    Text visibility = RowLabel("Check_Visibility");
                    Text stealth = RowLabel("Check_StealthFlare");
                    Text shortcut = RowLabel("Check_ShortcutTools");

                    void AssertAllRowsFit()
                    {
                        Canvas.ForceUpdateCanvases();
                        foreach (Text label in new[] { healing, visibility, stealth, shortcut })
                        {
                            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
                        }
                    }

                    Transform firstRow = rows.GetChild(0);
                    StringAssert.Contains("疗伤与干粮补给", healing.text);
                    StringAssert.Contains("夜间与浓雾照明准备", visibility.text);
                    StringAssert.Contains("潜行消声与盲区信号准备", stealth.text);
                    StringAssert.Contains("捷径与吊桥检修工具", shortcut.text);
                    AssertAllRowsFit();

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreSame(firstRow, rows.GetChild(0));
                    StringAssert.Contains("Healing and food", healing.text);
                    StringAssert.Contains("Light for night and thick fog", visibility.text);
                    StringAssert.Contains("Stealth and blind-spot signals", stealth.text);
                    StringAssert.Contains("Shortcut and rope-bridge repair tools", shortcut.text);
                    AssertAllRowsFit();

                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    healing = RowLabel("Check_Healing");
                    visibility = RowLabel("Check_Visibility");
                    stealth = RowLabel("Check_StealthFlare");
                    shortcut = RowLabel("Check_ShortcutTools");
                    Transform landscapeFirstRow = rows.GetChild(0);
                    StringAssert.Contains("Shortcut and rope-bridge repair tools", shortcut.text);
                    AssertAllRowsFit();

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreSame(landscapeFirstRow, rows.GetChild(0));
                    StringAssert.Contains("疗伤与干粮补给", healing.text);
                    StringAssert.Contains("捷径与吊桥检修工具", shortcut.text);
                    AssertAllRowsFit();
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReadinessGradeBannerFollowsLiveLocaleWithoutRebuildingRowsOrClipping()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapExpeditionReadinessGradeBannerLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(300);
                    Assert.IsTrue(panel.Show(4f));
                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();

                    var modal = root.transform.Find("MapExpeditionReadinessHudPanel/ReadinessModalBox");
                    var bannerText = modal.Find("GradeBannerBox/GradeBannerLabel").GetComponent<Text>();
                    var rows = modal.Find("ReadinessRows");
                    Transform firstRow = rows.GetChild(0);

                    Assert.AreEqual(panel.LastReport.ChecklistSummaryZh, panel.GradeBannerText);
                    StringAssert.StartsWith("【整备评估】", panel.GradeBannerText);
                    Assert.AreEqual(38, bannerText.fontSize);
                    Assert.LessOrEqual(bannerText.preferredHeight, bannerText.rectTransform.rect.height + 1f, bannerText.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreSame(firstRow, rows.GetChild(0));
                    StringAssert.StartsWith("[Readiness check]", panel.GradeBannerText);
                    StringAssert.Contains("score " + panel.LastReport.Score + "/100", panel.GradeBannerText);
                    StringAssert.Contains("Suggested purchases:", panel.GradeBannerText);
                    Assert.AreEqual(32, bannerText.fontSize);
                    Assert.LessOrEqual(bannerText.preferredHeight, bannerText.rectTransform.rect.height + 1f, bannerText.text);

                    foreach (float aspect in new[] { 320f / 800f, 16f / 9f })
                    {
                        panel.ApplyLayoutForViewportAspect(aspect);
                        Canvas.ForceUpdateCanvases();
                        StringAssert.StartsWith("[Readiness check]", panel.GradeBannerText);
                        Assert.LessOrEqual(bannerText.preferredHeight, bannerText.rectTransform.rect.height + 1f,
                            "GradeBannerLabel clips vertically in en at aspect " + aspect);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Canvas.ForceUpdateCanvases();
                        Assert.AreEqual(panel.LastReport.ChecklistSummaryZh, panel.GradeBannerText);
                        Assert.LessOrEqual(bannerText.preferredHeight, bannerText.rectTransform.rect.height + 1f,
                            "GradeBannerLabel clips vertically in zh at aspect " + aspect);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    }

                    // After purchasing recommended supplies, ready/all-stocked banner also localizes live.
                    Assert.IsTrue(panel.TryClickBuyRecommended());
                    Canvas.ForceUpdateCanvases();
                    Transform postBuyRow = rows.GetChild(0);
                    StringAssert.StartsWith("[Readiness check]", panel.GradeBannerText);
                    StringAssert.DoesNotContain("Suggested purchases:", panel.GradeBannerText);
                    Assert.LessOrEqual(bannerText.preferredHeight, bannerText.rectTransform.rect.height + 1f, bannerText.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreSame(postBuyRow, rows.GetChild(0));
                    Assert.AreEqual(panel.LastReport.ChecklistSummaryZh, panel.GradeBannerText);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }
    }
}
