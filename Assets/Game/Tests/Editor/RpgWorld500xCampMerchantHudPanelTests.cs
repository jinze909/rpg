using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xCampMerchantHudPanelTests
    {
        [Test]
        public void AllFourRegions_CampMerchantBountyClaimRowDoesNotOverlapContractRows()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("MerchantBountyClearance_" + spec.MapId);
                try
                {
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    {
                        var store = (IDictionary<string, int>)boot.Store;
                        var haven = new RpgWorld500xCampHavenService(
                            k => store.TryGetValue(k, out int v) ? v : 0,
                            (k, v) => store[k] = v);
                        using (var panel = new RpgWorld500xCampMerchantHudPanel(root.transform, boot, haven))
                        {
                            Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                            var canvas = root.transform.Find("World500xCampMerchantHudPanel").GetComponent<Canvas>();
                            var modal = canvas.transform.Find("MerchantModalBox");
                            var rows = modal.Find("MerchantRows").GetComponent<RectTransform>();
                            var supply = boot.Driver.Facade.BountyAndSupply;
                            int before = supply.SaltSilverBalance;
                            Font font = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
                            Assert.IsNotNull(font);
                            void AssertReadableRows(int expected)
                            {
                                Canvas.ForceUpdateCanvases();
                                Assert.IsTrue(canvas.pixelPerfect);
                                Assert.AreEqual(new Vector2(960f, 540f),
                                    canvas.GetComponent<UnityEngine.UI.CanvasScaler>().referenceResolution);
                                Assert.AreEqual(expected, panel.DisplayedRowCount);
                                foreach (var label in modal.GetComponentsInChildren<UnityEngine.UI.Text>())
                                {
                                    Assert.AreSame(font, label.font, label.text);
                                    Assert.GreaterOrEqual(label.fontSize, 16, label.text);
                                    Assert.IsFalse(label.raycastTarget);
                                    Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
                                }
                                float lastBottom = 0f;
                                foreach (Transform child in rows)
                                {
                                    if (!child.gameObject.activeInHierarchy)
                                        continue;
                                    var rect = child.GetComponent<RectTransform>();
                                    Assert.LessOrEqual(rect.anchoredPosition.y, lastBottom + 0.1f, child.name);
                                    lastBottom = rect.anchoredPosition.y - rect.rect.height;
                                    Assert.GreaterOrEqual(lastBottom, -rows.rect.height - 0.1f, child.name);
                                }
                            }
                            AssertReadableRows(RpgWorld500xBountyAndSupplyCatalog.GetCampSupplies().Count);
                            SoundwellSmokeHost.CaptureStoryCanvas(canvas, "world500x-merchant-supply-readable-" + spec.MapId);
                            modal.Find("BountiesTabButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                            Assert.AreEqual(RpgCampMerchantTab.Bounties, panel.CurrentTab);
                            Canvas.ForceUpdateCanvases();

                            float previousBottom = 0f;
                            int contractCount = 0;
                            foreach (Transform child in rows)
                            {
                                if (!child.gameObject.activeInHierarchy)
                                    continue;
                                var rect = child.GetComponent<RectTransform>();
                                float top = rect.anchoredPosition.y;
                                float bottom = top - rect.rect.height;
                                Assert.LessOrEqual(top, previousBottom + 0.1f, child.name + " overlaps previous row");
                                Assert.GreaterOrEqual(bottom, -rows.rect.height - 0.1f, child.name + " exceeds rows container");
                                previousBottom = bottom;
                                if (child.name.StartsWith("BountyRow_", StringComparison.Ordinal))
                                    contractCount++;
                            }
                            Assert.AreEqual(RpgWorld500xBountyAndSupplyCatalog.GetBounties(spec.MapId).Count, contractCount);
                            Assert.AreEqual(contractCount + 1, panel.DisplayedRowCount);
                            AssertReadableRows(contractCount + 1);
                            Assert.IsNotNull(rows.Find("ClaimAllBountiesRow/ActionButton"));
                            Assert.AreEqual(before, supply.SaltSilverBalance);
                            SoundwellSmokeHost.CaptureStoryCanvas(canvas, "world500x-merchant-bounty-row-clearance-" + spec.MapId);
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void AllFourRegions_CampMerchantFailedPurchaseRefreshesAuthoritativeBalanceAndRetiresOldOffer()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            const string wallet = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
            const string stock = "rpg.return.world.supply.item.flare";
            const string path = "World500xCampMerchantHudPanel/MerchantModalBox/MerchantRows/SupplyRow_flare/ActionButton";
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("MerchantFailedPurchase_" + spec.MapId);
                try
                {
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    {
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                        // Fault injection only: the public read-only view is backed by
                        // the bootstrapper's authoritative dictionary. Keep production
                        // storage API read-only and mutate only from this test callback.
                        Assert.IsInstanceOf<IDictionary<string, int>>(boot.Store);
                        var faultStore = (IDictionary<string, int>)boot.Store;
                        bool rejectStock = true;
                        bool rejectRefund = false;
                        var haven = new RpgWorld500xCampHavenService(
                            k => boot.Store.TryGetValue(k, out int v) ? v : 0,
                            (k, v) =>
                            {
                                if ((k == stock && rejectStock) ||
                                    (k == wallet && rejectRefund && v == 40))
                                    return;
                                faultStore[k] = v;
                            });
                        using (var panel = new RpgWorld500xCampMerchantHudPanel(root.transform, boot, haven))
                        {
                            Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                            Assert.AreEqual(30, haven.GetDiscountedUnitCost(spec.MapId, "flare"));
                            var oldOffer = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                            oldOffer.Invoke();
                            StringAssert.Contains("已退回扣款", panel.FeedbackText);
                            StringAssert.Contains("盐银余额 40", panel.HeaderText);
                            Assert.AreEqual(40, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                            Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));

                            rejectRefund = true;
                            oldOffer.Invoke();
                            Assert.AreEqual(40, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance,
                                "A retired quote must not perform another transaction.");
                            var currentOffer = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                            currentOffer.Invoke();
                            StringAssert.Contains("回退未完成", panel.FeedbackText);
                            StringAssert.Contains("实际扣除盐银 30", panel.FeedbackText);
                            StringAssert.Contains("盐银余额 10", panel.HeaderText);
                            Assert.AreEqual(10, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                            Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                            Assert.IsFalse(panel.TryClickBuySupply("flare"));
                            currentOffer.Invoke();
                            Assert.AreEqual(10, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                            rejectRefund = false;
                            rejectStock = false;
                            boot.Driver.Facade.BountyAndSupply.AddSaltSilver(30);
                            panel.Refresh();
                            Assert.IsTrue(panel.TryClickBuySupply("flare"));
                            StringAssert.Contains("已兑换", panel.FeedbackText);
                            Assert.AreEqual(10, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                            Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                        }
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
        public void CampMerchantPanel_AllFourRegions_RejectsInvalidTabAndDisposedOwner()
        {
            var invalidTab = (RpgCampMerchantTab)255;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("MerchantDisposedOwner_" + spec.MapId);
                try
                {
                    var store = new Dictionary<string, int>(StringComparer.Ordinal);
                    var haven = new RpgWorld500xCampHavenService(
                        k => store.TryGetValue(k, out int v) ? v : 0,
                        (k, v) => store[k] = v);
                    string wallet = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
                    store[wallet] = 100;
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgWorld500xCampMerchantHudPanel(root.transform, boot, haven))
                    {
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                        var canvas = root.transform.Find("World500xCampMerchantHudPanel");
                        var modal = canvas.Find("MerchantModalBox");
                        var bounties = modal.Find("BountiesTabButton").GetComponent<UnityEngine.UI.Button>().onClick;

                        Assert.IsFalse(panel.Show(invalidTab));
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        Assert.IsTrue(panel.SetTab(RpgCampMerchantTab.Bounties));
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                        Assert.IsFalse(panel.Show(invalidTab));
                        Assert.IsFalse(panel.SetTab(invalidTab));
                        Assert.AreEqual(RpgCampMerchantTab.Supplies, panel.CurrentTab);
                        Assert.AreEqual(6, panel.DisplayedRowCount);
                        bounties.Invoke();
                        Assert.AreEqual(RpgCampMerchantTab.Bounties, panel.CurrentTab);
                        Assert.AreEqual(4, panel.DisplayedRowCount);
                        var claim = modal.Find("MerchantRows/ClaimAllBountiesRow/ActionButton")
                            .GetComponent<UnityEngine.UI.Button>().onClick;
                        Assert.IsTrue(panel.SetTab(RpgCampMerchantTab.Supplies));
                        var buy = modal.Find("MerchantRows/SupplyRow_flare/ActionButton")
                            .GetComponent<UnityEngine.UI.Button>();
                        Assert.IsTrue(buy.IsInteractable());
                        var purchase = buy.onClick;
                        string header = panel.HeaderText;
                        string feedback = panel.FeedbackText;
                        int rows = panel.DisplayedRowCount;

                        boot.Dispose();
                        purchase.Invoke();
                        claim.Invoke();
                        bounties.Invoke();
                        Assert.IsFalse(panel.TryClickBuySupply("flare"));
                        Assert.IsFalse(panel.TryClickClaimBounties());
                        Assert.IsFalse(panel.SetTab(RpgCampMerchantTab.Bounties));
                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.Show(RpgCampMerchantTab.Bounties));
                        Assert.IsFalse(panel.Show());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        Assert.AreEqual(RpgCampMerchantTab.Supplies, panel.CurrentTab);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(feedback, panel.FeedbackText);
                        Assert.AreEqual(100, store[wallet]);
                        Assert.IsFalse(store.ContainsKey("rpg.return.world.supply.item.flare"));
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
        public void CampMerchantPanel_RejectsStaleRegionalAndReputationQuotesBeforeCharging()
        {
            var root = new GameObject("World500xMerchantQuoteRoot");
            var ctrl = root.AddComponent<RpgWorld500xPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.Soundwell,
                    saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var boot = ctrl.Bootstrapper;
                var haven = ctrl.CampHaven;
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgWorld500xModalKind.CampMerchant));
                var panel = ctrl.MenuRouter.MerchantPanel;
                const string path = "World500xPlayModeUiRoot/World500xCampMerchantHudPanel/MerchantModalBox/MerchantRows/SupplyRow_flare/ActionButton";
                Assert.AreEqual(30, haven.GetDiscountedUnitCost(RpgWorldMapId.Soundwell, "flare"));
                var staleReputationEvent = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                haven.Reputation.AddPoints(RpgWorldMapId.Soundwell, 800);
                staleReputationEvent.Invoke();
                Assert.AreEqual(100, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.That(panel.FeedbackText, Does.Contain("报价已更新"));
                Assert.That(panel.HeaderText, Does.Contain("折扣 30%"));
                Assert.IsTrue(panel.TryClickBuySupply("flare"));
                Assert.AreEqual(79, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));

                var staleRegionEvent = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                Assert.AreEqual(30, haven.GetDiscountedUnitCost(RpgWorldMapId.RedSaltHarbor, "flare"));
                staleRegionEvent.Invoke();
                Assert.AreEqual(79, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.That(panel.FeedbackText, Does.Contain("报价已更新"));
                Assert.IsTrue(panel.TryClickBuySupply("flare"));
                Assert.AreEqual(49, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CampMerchantPanel_RejectsHiddenRetiredAndDisposedButtonEvents()
        {
            var root = new GameObject("World500xMerchantEventLifetimeRoot");
            try
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var haven = new RpgWorld500xCampHavenService(
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => store[k] = v);
                string wallet = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
                const string owned = "rpg.return.world.supply.item.flare";
                store[wallet] = 100;
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xCampMerchantHudPanel(root.transform, boot, haven))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                    const string path = "World500xCampMerchantHudPanel/MerchantModalBox/MerchantRows/SupplyRow_flare/ActionButton";
                    Assert.IsFalse(panel.TryClickBuySupply("flare"));
                    Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                    var first = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>();
                    var firstEvent = first.onClick;

                    panel.Hide();
                    firstEvent.Invoke();
                    Assert.IsFalse(panel.TryClickBuySupply("flare"));
                    Assert.AreEqual(100, store[wallet]);
                    Assert.IsFalse(store.ContainsKey(owned));

                    panel.Show(RpgCampMerchantTab.Supplies);
                    var current = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>();
                    var currentEvent = current.onClick;
                    firstEvent.Invoke();
                    Assert.AreEqual(100, store[wallet]);
                    current.interactable = false;
                    currentEvent.Invoke();
                    Assert.IsFalse(panel.TryClickBuySupply("flare"));
                    Assert.AreEqual(100, store[wallet]);
                    current.interactable = true;

                    current.enabled = false;
                    currentEvent.Invoke();
                    Assert.IsFalse(panel.TryClickBuySupply("flare"));
                    Assert.AreEqual(100, store[wallet]);
                    current.enabled = true;

                    root.SetActive(false);
                    currentEvent.Invoke();
                    Assert.IsFalse(panel.TryClickBuySupply("flare"));
                    Assert.AreEqual(100, store[wallet]);
                    Assert.IsFalse(store.ContainsKey(owned));
                    root.SetActive(true);

                    Assert.IsTrue(panel.TryClickBuySupply("flare"));
                    Assert.AreEqual(70, store[wallet]);
                    Assert.AreEqual(1, store[owned]);

                    // Successful purchase rebuilds rows; old click cannot charge twice.
                    currentEvent.Invoke();
                    Assert.AreEqual(70, store[wallet]);
                    var lastEvent = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                    panel.SetTab(RpgCampMerchantTab.Bounties);
                    lastEvent.Invoke();
                    Assert.AreEqual(70, store[wallet]);
                    Assert.AreEqual(1, store[owned]);

                    panel.SetTab(RpgCampMerchantTab.Supplies);
                    var disposedEvent = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                    panel.Dispose();
                    disposedEvent.Invoke();
                    Assert.AreEqual(70, store[wallet]);
                    Assert.AreEqual(1, store[owned]);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CampMerchantPanel_DisabledCanvasRejectsInvisiblePurchaseAndTabEvents()
        {
            var root = new GameObject("World500xMerchantDisabledCanvas");
            var ctrl = root.AddComponent<RpgWorld500xPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.Soundwell,
                    saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var supply = ctrl.Bootstrapper.Driver.Facade.BountyAndSupply;
                supply.AddSaltSilver(100);
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgWorld500xModalKind.CampMerchant));
                var panel = ctrl.MenuRouter.MerchantPanel;
                var modal = root.transform.Find(
                    "World500xPlayModeUiRoot/World500xCampMerchantHudPanel/MerchantModalBox");
                var canvas = modal.GetComponentInParent<Canvas>();
                var buy = modal.Find("MerchantRows/SupplyRow_flare/ActionButton")
                    .GetComponent<UnityEngine.UI.Button>();
                var bounties = modal.Find("BountiesTabButton")
                    .GetComponent<UnityEngine.UI.Button>();
                Assert.IsTrue(buy.IsInteractable());

                canvas.enabled = false;
                buy.onClick.Invoke();
                bounties.onClick.Invoke();
                Assert.IsFalse(panel.TryClickBuySupply("flare"));
                Assert.AreEqual(RpgCampMerchantTab.Supplies, panel.CurrentTab);
                Assert.AreEqual(100, supply.SaltSilverBalance);
                Assert.AreEqual(0, supply.GetOwnedSupplyCount("flare"));

                canvas.enabled = true;
                Assert.IsTrue(panel.TryClickBuySupply("flare"));
                Assert.AreEqual(70, supply.SaltSilverBalance);
                Assert.AreEqual(1, supply.GetOwnedSupplyCount("flare"));
                bounties.onClick.Invoke();
                Assert.AreEqual(RpgCampMerchantTab.Bounties, panel.CurrentTab);
                var claim = modal.Find("MerchantRows/ClaimAllBountiesRow/ActionButton")
                    .GetComponent<UnityEngine.UI.Button>();
                claim.interactable = true;
                canvas.enabled = false;
                Assert.IsFalse(panel.TryClickClaimBounties());
                claim.onClick.Invoke();
                Assert.AreEqual(70, supply.SaltSilverBalance);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CampMerchantPanel_BuysDiscountedSuppliesSwitchesTabsAndDisposesWithZeroLeak()
        {
            var root = new GameObject("World500xCampMerchantHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var warmupStore = new Dictionary<string, int>(StringComparer.Ordinal);
                    var warmupHaven = new RpgWorld500xCampHavenService(
                        k => warmupStore.TryGetValue(k, out int v) ? v : 0,
                        (k, v) => warmupStore[k] = v);
                    using (var warmupPanel = new RpgWorld500xCampMerchantHudPanel(root.transform, warmupBoot, warmupHaven))
                    {
                        warmupPanel.Show(RpgCampMerchantTab.Supplies);
                        warmupPanel.SetTab(RpgCampMerchantTab.Bounties);
                    }
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var sharedStore = new Dictionary<string, int>(StringComparer.Ordinal);
                var haven = new RpgWorld500xCampHavenService(
                    k => sharedStore.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => sharedStore[k] = v);
                haven.Reputation.AddPoints(RpgWorldMapId.Soundwell, 800); // Sworn: 30% discount
                sharedStore[RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey] = 40;

                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xCampMerchantHudPanel(root.transform, boot, haven))
                {
                    // Fund bootstrapper wallet as well so header & button interactability reflect 40 salt silver.
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                    Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                    Assert.AreEqual(6, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.HeaderText.Contains("折扣 30%"));

                    // Buy flare (base 30 -> discounted 21)
                    Assert.IsTrue(panel.TryClickBuySupply("flare"));
                    Assert.IsTrue(panel.FeedbackText.Contains("消耗盐银 21"));
                    Assert.AreEqual(19, sharedStore[RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey]);

                    // Switch to Bounties tab (3 bounties + 1 claim row = 4 rows)
                    Assert.IsTrue(panel.SetTab(RpgCampMerchantTab.Bounties));
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    Assert.IsFalse(panel.TryClickClaimBounties());
                    var claimButton = root.transform.Find(
                        "World500xCampMerchantHudPanel/MerchantModalBox/MerchantRows/ClaimAllBountiesRow/ActionButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    // A disabled or inactive control is not an accepted action,
                    // even if its interactable flag is stale.
                    claimButton.interactable = true;
                    claimButton.enabled = false;
                    Assert.IsFalse(panel.TryClickClaimBounties());
                    claimButton.enabled = true;
                    root.SetActive(false);
                    Assert.IsFalse(panel.TryClickClaimBounties());
                    root.SetActive(true);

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
