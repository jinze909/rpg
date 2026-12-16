using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionReadinessHudPanelTests
    {
        private string _previousLanguage;

        [SetUp]
        public void PinChineseLocale()
        {
            _previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
        }

        [TearDown]
        public void RestoreLocale()
        {
            RpgUiLocalization.SetLanguage(_previousLanguage);
        }

        [Test]
        public void ExpeditionReadinessHudPanel_RejectsPurchasesFromStaleRestoreOrRemoteOrigin()
        {
            for (int path = 0; path < 4; path++)
            {
                var root = new GameObject("ReadinessStalePurchase_" + path);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                    {
                        var facade = boot.Driver.Facade;
                        facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                        facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                        facade.BountyAndSupply.AddSaltSilver(300);
                        string snapshot = boot.ExportSaveJson();
                        Assert.IsNotEmpty(snapshot);
                        Assert.IsTrue(panel.Show(5f));
                        if (path == 3)
                            Assert.IsTrue(panel.TryPreviewTargetMap(RpgWorldMapId.MineCamp));
                        Assert.Greater(panel.LastReport.RecommendedSupplyIds.Count, 0);
                        var button = root.transform.Find(
                            "MapExpeditionReadinessHudPanel/ReadinessModalBox/BuyRecommendedSuppliesButton")
                            .GetComponent<Button>();
                        Assert.IsTrue(button.IsInteractable());
                        var receipt = panel.LastProvisioningReceipt;

                        if (path == 3)
                            Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                        else
                            Assert.IsTrue(boot.TryImportSaveJson(snapshot, out string error), error);

                        var shop = boot.Driver.Facade.BountyAndSupply;
                        int balance = shop.SaltSilverBalance;
                        var ids = panel.LastReport.RecommendedSupplyIds;
                        var counts = new int[ids.Count];
                        for (int i = 0; i < ids.Count; i++)
                            counts[i] = shop.GetOwnedSupplyCount(ids[i]);

                        switch (path)
                        {
                            case 0: Assert.IsFalse(panel.TryClickBuyRecommended()); break;
                            case 1: button.onClick.Invoke(); break;
                            case 2: Assert.IsFalse(panel.TryAutoProvisionForDestination(RpgWorldMapId.MineCamp)); break;
                            case 3: Assert.IsFalse(panel.TryClickBuyRecommended()); break;
                        }

                        Assert.AreEqual(balance, shop.SaltSilverBalance);
                        for (int i = 0; i < ids.Count; i++)
                            Assert.AreEqual(counts[i], shop.GetOwnedSupplyCount(ids[i]));
                        Assert.AreEqual(receipt, panel.LastProvisioningReceipt);
                        StringAssert.Contains("请核对新的整备单后再补购", panel.FeedbackText);
                        Assert.AreEqual(4, panel.DisplayedRowCount);
                        Assert.IsTrue(panel.IsVisible);

                        if (path == 2)
                            Assert.IsTrue(panel.TryAutoProvisionForDestination(RpgWorldMapId.MineCamp));
                        else
                            Assert.IsTrue(panel.TryClickBuyRecommended());
                        Assert.Less(shop.SaltSilverBalance, balance);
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
        public void ExpeditionReadinessPublicActionRefreshesBeforeChargingForANewlyMissingSupply()
        {
            AssertReadinessRefreshesBeforeChargingForANewlyMissingSupply(false);
        }

        [Test]
        public void ExpeditionReadinessCanvasButtonRefreshesBeforeChargingForANewlyMissingSupply()
        {
            AssertReadinessRefreshesBeforeChargingForANewlyMissingSupply(true);
        }

        private static void AssertReadinessRefreshesBeforeChargingForANewlyMissingSupply(bool useActualButton)
        {
            var root = new GameObject("ReadinessChangedBasket");
            var controller = root.AddComponent<RpgMapPlayModeController>();
            try
            {
                controller.Initialize(overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var boot = controller.Bootstrapper;
                var shop = boot.Driver.Facade.BountyAndSupply;
                var field = controller.SupplyHotbarHud.SupplyUseService;
                shop.AddSaltSilver(300);
                Assert.That(shop.TryPurchaseSupply("gauze", 1), Is.EqualTo(RpgCampSupplyPurchaseStatus.Succeeded));

                using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot, field))
                {
                    Assert.That(panel.Show(5f), Is.True);
                    CollectionAssert.DoesNotContain(panel.LastReport.RecommendedSupplyIds, "gauze");
                    CollectionAssert.Contains(panel.LastReport.RecommendedSupplyIds, "rations");
                    var button = root.transform.Find(
                        "MapExpeditionReadinessHudPanel/ReadinessModalBox/BuyRecommendedSuppliesButton")
                        .GetComponent<Button>();

                    // The hotbar's real field-use service changes the player's
                    // inventory while the open readiness report still shows the old basket.
                    Assert.That(field.TryConsumeSupply("gauze", 5f).Succeeded, Is.True);
                    int balance = shop.SaltSilverBalance;
                    if (useActualButton)
                        button.onClick.Invoke();
                    else
                        Assert.That(panel.TryClickBuyRecommended(), Is.False);

                    Assert.That(shop.SaltSilverBalance, Is.EqualTo(balance));
                    Assert.That(shop.GetOwnedSupplyCount("gauze"), Is.Zero);
                    Assert.That(shop.GetOwnedSupplyCount("rations"), Is.Zero);
                    CollectionAssert.Contains(panel.LastReport.RecommendedSupplyIds, "gauze");
                    StringAssert.Contains("推荐补给已变化", panel.FeedbackText);

                    Assert.That(panel.TryClickBuyRecommended(), Is.True);
                    Assert.That(shop.SaltSilverBalance, Is.LessThan(balance));
                    Assert.That(shop.GetOwnedSupplyCount("gauze"), Is.EqualTo(1));
                    Assert.That(shop.GetOwnedSupplyCount("rations"), Is.EqualTo(1));
                }
            }
            finally
            {
                controller.Shutdown();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExpeditionReadinessHudPanel_AllFourRegions_RejectsReopenAfterOwnerDisposal()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("ReadinessDisposedOwner_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show(5f), spec.MapId.ToString());
                        var canvas = root.transform.Find("MapExpeditionReadinessHudPanel");
                        var modal = canvas.Find("ReadinessModalBox");
                        var buy = modal.Find("BuyRecommendedSuppliesButton").GetComponent<Button>().onClick;
                        var refresh = modal.Find("RefreshReadinessButton").GetComponent<Button>().onClick;
                        var close = modal.Find("CloseReadinessButton").GetComponent<Button>().onClick;
                        Assert.IsTrue(panel.Hide());
                        var report = panel.LastReport;
                        var receipt = panel.LastProvisioningReceipt;
                        string header = panel.HeaderText;
                        string banner = panel.GradeBannerText;
                        string feedback = panel.FeedbackText;
                        int rows = panel.DisplayedRowCount;

                        boot.Dispose();
                        Assert.IsFalse(panel.Show(12f), spec.MapId.ToString());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        buy.Invoke();
                        refresh.Invoke();
                        close.Invoke();
                        Assert.IsFalse(panel.TryClickBuyRecommended());
                        Assert.IsFalse(panel.TryPreviewTargetMap(RpgWorldMapId.MineCamp));
                        Assert.IsFalse(panel.TryAutoProvisionForDestination(RpgWorldMapId.MineCamp));
                        Assert.IsFalse(panel.TryClickRefresh(12f));
                        Assert.IsFalse(panel.TryClickClose());
                        Assert.AreEqual(string.Empty, panel.FormatProvisioningBreakdownForDestination(RpgWorldMapId.MineCamp));
                        Assert.AreEqual(report, panel.LastReport);
                        Assert.AreEqual(receipt, panel.LastProvisioningReceipt);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(banner, panel.GradeBannerText);
                        Assert.AreEqual(feedback, panel.FeedbackText);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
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
        public void ExpeditionReadinessHudPanel_DisabledCanvasRejectsPurchasesAndPreviewUntilRestored()
        {
            var root = new GameObject("ReadinessDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                {
                    var facade = boot.Driver.Facade;
                    var shop = facade.BountyAndSupply;
                    facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                    shop.AddSaltSilver(300);
                    Assert.IsTrue(panel.Show(5f));
                    Assert.Greater(panel.LastReport.RecommendedSupplyIds.Count, 0);
                    var canvas = root.transform.Find("MapExpeditionReadinessHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("ReadinessModalBox");
                    var buy = modal.Find("BuyRecommendedSuppliesButton").GetComponent<Button>();
                    var refresh = modal.Find("RefreshReadinessButton").GetComponent<Button>();
                    var close = modal.Find("CloseReadinessButton").GetComponent<Button>();
                    int score = panel.LastReport.Score;
                    string header = panel.HeaderText;
                    string banner = panel.GradeBannerText;
                    string feedback = panel.FeedbackText;
                    string breakdown = panel.FormatProvisioningBreakdownForDestination(RpgWorldMapId.MineCamp);
                    var receipt = panel.LastProvisioningReceipt;

                    canvas.enabled = false;
                    Assert.IsTrue(buy.IsInteractable());
                    buy.onClick.Invoke();
                    refresh.onClick.Invoke();
                    close.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickBuyRecommended());
                    Assert.IsFalse(panel.TryAutoProvisionForDestination(RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false));
                    Assert.IsFalse(panel.TryPreviewTargetMap(RpgWorldMapId.MineCamp));
                    Assert.IsFalse(panel.TryClickRefresh(10f));
                    Assert.IsFalse(panel.TryClickClose());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.IsFalse(panel.IsPreviewingRemoteMap);
                    Assert.AreEqual(RpgWorldMapId.EchoWell, panel.EvaluatedMapId);
                    Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                    Assert.AreEqual(300, shop.SaltSilverBalance);
                    foreach (string id in panel.LastReport.RecommendedSupplyIds)
                        Assert.AreEqual(0, shop.GetOwnedSupplyCount(id));
                    Assert.AreEqual(receipt, panel.LastProvisioningReceipt);
                    Assert.AreEqual(score, panel.LastReport.Score);
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    Assert.AreEqual(header, panel.HeaderText);
                    Assert.AreEqual(banner, panel.GradeBannerText);
                    Assert.AreEqual(feedback, panel.FeedbackText);
                    Assert.AreEqual(breakdown, panel.FormatProvisioningBreakdownForDestination(RpgWorldMapId.MineCamp));

                    canvas.enabled = true;
                    Assert.IsTrue(panel.TryPreviewTargetMap(RpgWorldMapId.MineCamp));
                    Assert.IsTrue(panel.IsPreviewingRemoteMap);
                    Assert.AreEqual(RpgWorldMapId.MineCamp, panel.EvaluatedMapId);
                    Assert.IsTrue(panel.TryPreviewTargetMap(null));
                    Assert.IsTrue(panel.TryAutoProvisionForDestination(RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false));
                    Assert.IsTrue(panel.LastProvisioningReceipt.FullyProvisioned);
                    Assert.Greater(panel.LastProvisioningReceipt.TotalSpentSaltSilver, 0);
                    Assert.AreEqual(300 - panel.LastProvisioningReceipt.TotalSpentSaltSilver, shop.SaltSilverBalance);
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("rations"));
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("flare"));
                    int balance = shop.SaltSilverBalance;
                    buy.onClick.Invoke();
                    Assert.AreEqual(balance, shop.SaltSilverBalance);
                    Assert.IsTrue(panel.TryClickRefresh(10f));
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
        public void ExpeditionReadinessHudPanel_AutoRestocksRecommendedSuppliesRespectsCanvasGroupLockAndZeroLeak()
        {
            var root = new GameObject("MapExpeditionReadinessHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapExpeditionReadinessHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show(0f);
                    warmupPanel.TryClickRefresh(1f);
                    warmupPanel.TryClickClose();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                {
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.GaleStorm);
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(300);

                    // An invisible modal must not spend currency, even via a stale click.
                    Assert.IsFalse(panel.TryClickBuyRecommended());
                    Assert.IsFalse(panel.TryClickRefresh());
                    Assert.IsFalse(panel.TryClickClose());
                    var modal = root.transform.Find("MapExpeditionReadinessHudPanel");
                    Assert.IsNotNull(modal.GetComponent<GraphicRaycaster>());
                    var buy = modal.Find("ReadinessModalBox/BuyRecommendedSuppliesButton").GetComponent<Button>();
                    buy.onClick.Invoke();
                    Assert.AreEqual(300, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                    Assert.IsTrue(panel.Show(5f));
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    Assert.AreEqual(RpgMapReadinessGrade.Critical, panel.LastReport.Grade);
                    Assert.Greater(panel.LastReport.RecommendedSupplyIds.Count, 0);

                    // Parent CanvasGroup lock prevents restock, refresh, and close clicks cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TryClickBuyRecommended());
                    Assert.IsFalse(panel.TryClickRefresh(6f));
                    Assert.IsFalse(panel.TryClickClose());
                    buy.onClick.Invoke();
                    Assert.AreEqual(300, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    group.interactable = true;

                    // A purchase made by another UI after Show must not be duplicated.
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("gauze", 1));
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("gauze"));

                    // One-click restock buys only the still-missing supplies and upgrades readiness.
                    Assert.IsTrue(panel.TryClickBuyRecommended());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("gauze"));
                    Assert.Less(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, 300);
                    Assert.AreEqual(0, panel.LastReport.RecommendedSupplyIds.Count);
                    Assert.GreaterOrEqual(panel.LastReport.Score, 70);
                    Assert.IsTrue(panel.FeedbackText.Contains("已补购"));
                    Assert.IsFalse(panel.TryClickBuyRecommended());

                    Assert.IsTrue(panel.TryClickClose());
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsFalse(panel.TryClickRefresh());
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

        [Test]
        public void ExpeditionReadinessHudPanel_AutoProvisionsCrossRegionHazardousTripAndRespectsVisibilityAndLock()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapReadinessProvisioningHudTestRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                {
                    RpgMapGrandRuntimeFacade facade = boot.Driver.Facade;
                    facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                    facade.BountyAndSupply.AddSaltSilver(300);

                    // Hidden panel must reject cross-region auto-provisioning and remote preview cleanly.
                    Assert.IsFalse(panel.TryAutoProvisionForDestination(RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false));
                    Assert.IsFalse(panel.TryPreviewTargetMap(RpgWorldMapId.MineCamp));
                    Assert.AreEqual(300, facade.BountyAndSupply.SaltSilverBalance);

                    Assert.IsTrue(panel.Show(5f));
                    Assert.IsFalse(panel.IsPreviewingRemoteMap);
                    Assert.AreEqual(RpgWorldMapId.EchoWell, panel.EvaluatedMapId);

                    // Remote preview switches evaluation to stormy MineCamp without changing CurrentMapId.
                    Assert.IsTrue(panel.TryPreviewTargetMap(RpgWorldMapId.MineCamp));
                    Assert.IsTrue(panel.IsPreviewingRemoteMap);
                    Assert.AreEqual(RpgWorldMapId.MineCamp, panel.EvaluatedMapId);
                    Assert.AreEqual(RpgMapReadinessGrade.Critical, panel.LastReport.Grade);
                    Assert.IsTrue(panel.HeaderText.Contains("【远征预检】"));
                    Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                    var readinessCanvas = root.GetComponentInChildren<Canvas>();
                    var chineseFont = Resources.Load<Font>("Fonts/RpgCjk");
                    Assert.That(chineseFont, Is.Not.Null);
                    Assert.That(chineseFont.HasCharacter('检'), Is.True);
                    foreach (Text label in readinessCanvas.GetComponentsInChildren<Text>(false))
                        Assert.That(label.font, Is.SameAs(chineseFont), label.gameObject.name);
                    var gradeLabel = readinessCanvas.transform.Find(
                        "ReadinessModalBox/GradeBannerBox/GradeBannerLabel").GetComponent<Text>();
                    var gradeBox = (RectTransform)gradeLabel.transform.parent;
                    var feedbackRect = (RectTransform)readinessCanvas.transform.Find(
                        "ReadinessModalBox/FeedbackLabel");
                    var rowsRect = (RectTransform)readinessCanvas.transform.Find(
                        "ReadinessModalBox/ReadinessRows");
                    Canvas.ForceUpdateCanvases();
                    StringAssert.Contains("天时高危，建议营火休整后启程", gradeLabel.text);
                    Assert.That(gradeLabel.preferredHeight, Is.LessThanOrEqualTo(
                        gradeLabel.rectTransform.rect.height + 0.1f),
                        "The full hazardous-weather advice must fit, not just the recommendation prefix.");
                    Assert.That(gradeBox.anchorMin.y, Is.GreaterThan(feedbackRect.anchorMax.y));
                    Assert.That(feedbackRect.anchorMin.y, Is.GreaterThan(rowsRect.anchorMax.y));
                    Assert.That(rowsRect.rect.height, Is.GreaterThanOrEqualTo(192f),
                        "All four stock checks must still fit above the footer.");
                    var refreshCaption = readinessCanvas.transform.Find(
                        "ReadinessModalBox/RefreshReadinessButton").GetComponentInChildren<Text>(true);
                    var closeCaption = readinessCanvas.transform.Find(
                        "ReadinessModalBox/CloseReadinessButton").GetComponentInChildren<Text>(true);
                    Assert.AreEqual("刷新评估", refreshCaption.text);
                    Assert.AreEqual("关闭整备单", closeCaption.text);
                    RpgFrameCapture.CaptureStoryCanvas(readinessCanvas, "map-readiness-remote-before-close-zh");

                    Assert.IsTrue(panel.Hide());
                    Assert.IsTrue(panel.Show(5f));
                    Assert.IsFalse(panel.IsPreviewingRemoteMap, "An earlier remote report is not the next local basket.");
                    Assert.AreEqual(RpgWorldMapId.EchoWell, panel.EvaluatedMapId);
                    StringAssert.Contains("【启程整备核验】", panel.HeaderText);
                    Assert.AreEqual("刷新评估", refreshCaption.text);
                    Assert.AreEqual("关闭整备单", closeCaption.text);
                    RpgFrameCapture.CaptureStoryCanvas(readinessCanvas, "map-readiness-local-after-reopen-zh");
                    Assert.AreEqual(300, facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);

                    Assert.IsTrue(panel.TryPreviewTargetMap(RpgWorldMapId.MineCamp));
                    Assert.IsTrue(panel.TryPreviewTargetMap(null));
                    Assert.IsFalse(panel.IsPreviewingRemoteMap);
                    Assert.AreEqual(RpgWorldMapId.EchoWell, panel.EvaluatedMapId);

                    string breakdownBefore = panel.FormatProvisioningBreakdownForDestination(RpgWorldMapId.MineCamp);
                    Assert.IsTrue(breakdownBefore.Contains("合计"));
                    Assert.IsTrue(breakdownBefore.Contains("盐银"));

                    // Parent CanvasGroup lock must block cross-region auto-provisioning and remote preview cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TryAutoProvisionForDestination(RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false));
                    Assert.IsFalse(panel.TryPreviewTargetMap(RpgWorldMapId.MineCamp));
                    Assert.AreEqual(300, facade.BountyAndSupply.SaltSilverBalance);
                    group.interactable = true;

                    // Strict cap below full cost rejects without spending; partial cap spends within 35 Salt-Silver.
                    Assert.IsTrue(panel.TryAutoProvisionForDestination(
                        RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false, maxBudgetSaltSilver: 35));
                    Assert.IsFalse(panel.LastProvisioningReceipt.FullyProvisioned);
                    Assert.AreEqual(0, panel.LastProvisioningReceipt.TotalSpentSaltSilver);
                    Assert.AreEqual(300, facade.BountyAndSupply.SaltSilverBalance);
                    Assert.IsTrue(panel.FeedbackText.Contains("超出预算上限"));

                    Assert.IsTrue(panel.TryAutoProvisionForDestination(
                        RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: true, maxBudgetSaltSilver: 35));
                    Assert.IsFalse(panel.LastProvisioningReceipt.FullyProvisioned);
                    Assert.Greater(panel.LastProvisioningReceipt.TotalSpentSaltSilver, 0);
                    Assert.LessOrEqual(panel.LastProvisioningReceipt.TotalSpentSaltSilver, 35);

                    // Full cross-region provisioning stocks remaining items (2 rations + lamp_oil + flare + gauze + iron_clamps).
                    Assert.IsTrue(panel.TryAutoProvisionForDestination(RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false));
                    Assert.IsTrue(panel.LastProvisioningReceipt.FullyProvisioned);
                    Assert.Greater(panel.LastProvisioningReceipt.TotalSpentSaltSilver, 0);
                    Assert.AreEqual(2, facade.BountyAndSupply.GetOwnedSupplyCount("rations"));
                    Assert.AreEqual(1, facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(1, facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                    Assert.AreEqual(RpgMapReadinessGrade.WellPrepared, panel.LastReport.Grade);
                    Assert.IsTrue(panel.FeedbackText.Contains("全额备齐"));
                    Assert.AreEqual(
                        "行囊已齐备（无需补购）",
                        panel.FormatProvisioningBreakdownForDestination(RpgWorldMapId.MineCamp));
                }

                // Safest-route forwarding stocks direct clear WhitewaterCrossing -> MineCamp cleanly.
                using (var safeBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.WhitewaterCrossing,
                    overrideTileSlices: new Sprite[] { null }))
                using (var safePanel = new RpgMapExpeditionReadinessHudPanel(root.transform, safeBoot))
                {
                    safeBoot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.Clear);
                    safeBoot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.Clear);
                    safeBoot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);
                    safeBoot.Driver.Facade.BountyAndSupply.AddSaltSilver(300);

                    Assert.IsTrue(safePanel.Show(5f));
                    Assert.IsTrue(safePanel.FormatProvisioningBreakdownForDestination(
                        RpgWorldMapId.MineCamp, preferSafestRoute: true).Contains("合计"));
                    Assert.IsTrue(safePanel.TryAutoProvisionForDestination(
                        RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false, preferSafestRoute: true));
                    Assert.IsTrue(safePanel.LastProvisioningReceipt.FullyProvisioned);
                    Assert.AreEqual(
                        "当前路线无需补购，仍可选备辅助物资",
                        safePanel.FormatProvisioningBreakdownForDestination(
                            RpgWorldMapId.MineCamp, preferSafestRoute: true));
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
}
