using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapCampMerchantHudPanelTests
    {
        [Test]
        public void AllFourRegions_CampMerchantBountyClaimRowDoesNotOverlapContractRows()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("MerchantBountyClearance_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    {
                        var store = (IDictionary<string, int>)boot.Store;
                        var haven = new RpgMapCampHavenService(
                            k => store.TryGetValue(k, out int v) ? v : 0,
                            (k, v) => store[k] = v);
                        using (var panel = new RpgMapCampMerchantHudPanel(root.transform, boot, haven))
                        {
                            Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                            var canvas = root.transform.Find("MapCampMerchantHudPanel").GetComponent<Canvas>();
                            var modal = canvas.transform.Find("MerchantModalBox");
                            var rows = modal.Find("MerchantRows").GetComponent<RectTransform>();
                            var supply = boot.Driver.Facade.BountyAndSupply;
                            int before = supply.SaltSilverBalance;
                            Font font = Resources.Load<Font>("Fonts/RpgCjk");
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
                            AssertReadableRows(RpgMapBountyAndSupplyCatalog.GetCampSupplies().Count);
                            RpgFrameCapture.CaptureStoryCanvas(canvas, "map-merchant-supply-readable-" + spec.MapId);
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
                            Assert.AreEqual(RpgMapBountyAndSupplyCatalog.GetBounties(spec.MapId).Count, contractCount);
                            Assert.AreEqual(contractCount + 1, panel.DisplayedRowCount);
                            AssertReadableRows(contractCount + 1);
                            Assert.IsNotNull(rows.Find("ClaimAllBountiesRow/ActionButton"));
                            Assert.AreEqual(before, supply.SaltSilverBalance);
                            RpgFrameCapture.CaptureStoryCanvas(canvas, "map-merchant-bounty-row-clearance-" + spec.MapId);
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
            const string wallet = RpgMapFieldBountyAndSupplyService.WalletSaltSilverKey;
            const string stock = "rpg.world.supply.item.flare";
            const string path = "MapCampMerchantHudPanel/MerchantModalBox/MerchantRows/SupplyRow_flare/ActionButton";
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("MerchantFailedPurchase_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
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
                        var haven = new RpgMapCampHavenService(
                            k => boot.Store.TryGetValue(k, out int v) ? v : 0,
                            (k, v) =>
                            {
                                if ((k == stock && rejectStock) ||
                                    (k == wallet && rejectRefund && v == 40))
                                    return;
                                faultStore[k] = v;
                            });
                        using (var panel = new RpgMapCampMerchantHudPanel(root.transform, boot, haven))
                        {
                            Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                            Assert.AreEqual(30, haven.GetDiscountedUnitCost(spec.MapId, "flare"));
                            var oldOffer = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                            oldOffer.Invoke();
                            Assert.AreEqual(RpgUiLocalization.Get("map.camp.merchant.feedback.inventory_failed"), panel.FeedbackText);
                            StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "盐银余额 40" : "Salt-Silver 40", panel.HeaderText);
                            Assert.AreEqual(40, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                            Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));

                            rejectRefund = true;
                            oldOffer.Invoke();
                            Assert.AreEqual(40, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance,
                                "A retired quote must not perform another transaction.");
                            var currentOffer = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                            currentOffer.Invoke();
                            Assert.AreEqual(string.Format(RpgUiLocalization.Get("map.camp.merchant.feedback.rollback_failed"), 30), panel.FeedbackText);
                            StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "盐银余额 10" : "Salt-Silver 10", panel.HeaderText);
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
                            StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "已兑换" : "Bought [", panel.FeedbackText);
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
                    var haven = new RpgMapCampHavenService(
                        k => store.TryGetValue(k, out int v) ? v : 0,
                        (k, v) => store[k] = v);
                    string wallet = RpgMapFieldBountyAndSupplyService.WalletSaltSilverKey;
                    store[wallet] = 100;
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapCampMerchantHudPanel(root.transform, boot, haven))
                    {
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                        var canvas = root.transform.Find("MapCampMerchantHudPanel");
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
                        Assert.IsFalse(store.ContainsKey("rpg.world.supply.item.flare"));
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
            var root = new GameObject("MapMerchantQuoteRoot");
            var ctrl = root.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var boot = ctrl.Bootstrapper;
                var haven = ctrl.CampHaven;
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.CampMerchant));
                var panel = ctrl.MenuRouter.MerchantPanel;
                const string path = "MapPlayModeUiRoot/MapCampMerchantHudPanel/MerchantModalBox/MerchantRows/SupplyRow_flare/ActionButton";
                Assert.AreEqual(30, haven.GetDiscountedUnitCost(RpgWorldMapId.EchoWell, "flare"));
                var staleReputationEvent = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                haven.Reputation.AddPoints(RpgWorldMapId.EchoWell, 800);
                staleReputationEvent.Invoke();
                Assert.AreEqual(100, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(RpgUiLocalization.Get("map.camp.merchant.feedback.quote_changed"), panel.FeedbackText);
                Assert.That(panel.HeaderText, Does.Contain(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "折扣 30%" : "30% discount"));
                Assert.IsTrue(panel.TryClickBuySupply("flare"));
                Assert.AreEqual(79, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));

                var staleRegionEvent = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                Assert.AreEqual(30, haven.GetDiscountedUnitCost(RpgWorldMapId.RedSaltHarbor, "flare"));
                staleRegionEvent.Invoke();
                Assert.AreEqual(79, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(RpgUiLocalization.Get("map.camp.merchant.feedback.quote_changed"), panel.FeedbackText);
                Assert.IsTrue(panel.TryClickBuySupply("flare"));
                Assert.AreEqual(49, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.That(panel.FeedbackText, Does.Contain(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "消耗盐银 30" : "30 Salt-Silver spent"));
                var merchantCanvas = root.transform.Find("MapPlayModeUiRoot/MapCampMerchantHudPanel")
                    .GetComponent<Canvas>();
                RpgFrameCapture.CaptureStoryCanvas(merchantCanvas, "map-merchant-receipt-red-salt-zh");

                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.EchoWell));
                panel.Refresh();
                Assert.That(panel.FeedbackText, Is.Empty, "Do not show Red Salt Harbor's receipt in EchoWell.");
                Assert.AreEqual(49, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                RpgFrameCapture.CaptureStoryCanvas(merchantCanvas, "map-merchant-receipt-echo-well-cleared-zh");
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
            var root = new GameObject("MapMerchantEventLifetimeRoot");
            try
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var haven = new RpgMapCampHavenService(
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => store[k] = v);
                string wallet = RpgMapFieldBountyAndSupplyService.WalletSaltSilverKey;
                const string owned = "rpg.world.supply.item.flare";
                store[wallet] = 100;
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCampMerchantHudPanel(root.transform, boot, haven))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                    const string path = "MapCampMerchantHudPanel/MerchantModalBox/MerchantRows/SupplyRow_flare/ActionButton";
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
            var root = new GameObject("MapMerchantDisabledCanvas");
            var ctrl = root.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var supply = ctrl.Bootstrapper.Driver.Facade.BountyAndSupply;
                supply.AddSaltSilver(100);
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.CampMerchant));
                var panel = ctrl.MenuRouter.MerchantPanel;
                var modal = root.transform.Find(
                    "MapPlayModeUiRoot/MapCampMerchantHudPanel/MerchantModalBox");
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
            var root = new GameObject("MapCampMerchantHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var warmupStore = new Dictionary<string, int>(StringComparer.Ordinal);
                    var warmupHaven = new RpgMapCampHavenService(
                        k => warmupStore.TryGetValue(k, out int v) ? v : 0,
                        (k, v) => warmupStore[k] = v);
                    using (var warmupPanel = new RpgMapCampMerchantHudPanel(root.transform, warmupBoot, warmupHaven))
                    {
                        warmupPanel.Show(RpgCampMerchantTab.Supplies);
                        warmupPanel.SetTab(RpgCampMerchantTab.Bounties);
                    }
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var sharedStore = new Dictionary<string, int>(StringComparer.Ordinal);
                var haven = new RpgMapCampHavenService(
                    k => sharedStore.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => sharedStore[k] = v);
                haven.Reputation.AddPoints(RpgWorldMapId.EchoWell, 800); // Sworn: 30% discount
                sharedStore[RpgMapFieldBountyAndSupplyService.WalletSaltSilverKey] = 40;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCampMerchantHudPanel(root.transform, boot, haven))
                {
                    // Fund bootstrapper wallet as well so header & button interactability reflect 40 salt silver.
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                    Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                    Assert.AreEqual(6, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.HeaderText.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "折扣 30%" : "30% discount"));

                    // Buy flare (base 30 -> discounted 21)
                    Assert.IsTrue(panel.TryClickBuySupply("flare"));
                    Assert.IsTrue(panel.FeedbackText.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "消耗盐银 21" : "21 Salt-Silver spent"));
                    Assert.AreEqual(19, sharedStore[RpgMapFieldBountyAndSupplyService.WalletSaltSilverKey]);

                    // Switch to Bounties tab (3 bounties + 1 claim row = 4 rows)
                    Assert.IsTrue(panel.SetTab(RpgCampMerchantTab.Bounties));
                    Assert.That(panel.FeedbackText, Is.Empty, "A supply receipt is not a bounty claim.");
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    Assert.IsFalse(panel.TryClickClaimBounties());
                    var claimButton = root.transform.Find(
                        "MapCampMerchantHudPanel/MerchantModalBox/MerchantRows/ClaimAllBountiesRow/ActionButton")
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

        [Test]
        public void CampMerchantHeadingLocalizesLiveWithoutRebuildingRowsOrQuotes()
        {
            var root = new GameObject("CampMerchantHeadingLocaleRoot");
            string originalLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var sharedStore = new System.Collections.Generic.Dictionary<string, int>(System.StringComparer.Ordinal);
                var haven = new RpgMapCampHavenService(
                    k => sharedStore.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => sharedStore[k] = v);
                haven.Reputation.AddPoints(RpgWorldMapId.EchoWell, 800);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCampMerchantHudPanel(root.transform, boot, haven))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));

                    var modal = root.transform.Find("MapCampMerchantHudPanel/MerchantModalBox");
                    var header = modal.Find("HeaderLabel").GetComponent<UnityEngine.UI.Text>();
                    var rows = modal.Find("MerchantRows");
                    var lastRow = rows.GetChild(rows.childCount - 1);
                    int rowCount = panel.DisplayedRowCount;

                    void AssertHeaderFits()
                    {
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f, header.text);
                    }

                    StringAssert.Contains("折扣 30%", panel.HeaderText);
                    StringAssert.Contains("盐银余额 40", panel.HeaderText);
                    AssertHeaderFits();

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("30% discount", panel.HeaderText);
                    StringAssert.Contains("Salt-Silver 40", panel.HeaderText);
                    Assert.AreEqual(rowCount, panel.DisplayedRowCount);
                    Assert.AreSame(lastRow, rows.GetChild(rows.childCount - 1));
                    AssertHeaderFits();

                    panel.ApplyLayoutForViewportAspect(960f / 540f);
                    StringAssert.Contains("30% discount", panel.HeaderText);
                    StringAssert.Contains("Salt-Silver 40", panel.HeaderText);
                    AssertHeaderFits();

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("折扣 30%", panel.HeaderText);
                    StringAssert.Contains("盐银余额 40", panel.HeaderText);
                    AssertHeaderFits();
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CampMerchantFeedbackBannersLocalizeLiveWithoutRebuildingRows()
        {
            string previousLocale = RpgUiLocalization.Language;
            var root = new GameObject("CampMerchantFeedbackLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                var store = (IDictionary<string, int>)boot.Store;
                var haven = new RpgMapCampHavenService(
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => store[k] = v);
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                using var panel = new RpgMapCampMerchantHudPanel(root.transform, boot, haven);

                Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                var rows = root.transform.Find("MapCampMerchantHudPanel/MerchantModalBox/MerchantRows");
                const string flareBtnPath = "MapCampMerchantHudPanel/MerchantModalBox/MerchantRows/SupplyRow_flare/ActionButton";
                var staleClick = root.transform.Find(flareBtnPath).GetComponent<UnityEngine.UI.Button>().onClick;

                haven.Reputation.AddPoints(RpgWorldMapId.EchoWell, 800);
                staleClick.Invoke();
                Assert.AreEqual(RpgUiLocalization.Get("map.camp.merchant.feedback.quote_changed"), panel.FeedbackText);

                Transform rowBeforeQuoteSwitch = rows.GetChild(0);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreEqual(RpgUiLocalization.Get("map.camp.merchant.feedback.quote_changed"), panel.FeedbackText);
                Assert.AreSame(rowBeforeQuoteSwitch, rows.GetChild(0));

                Assert.IsTrue(panel.TryClickBuySupply("flare"));
                Assert.That(panel.FeedbackText, Does.Contain("21 Salt-Silver spent"));

                Transform rowBeforeBoughtSwitch = rows.GetChild(0);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(panel.FeedbackText, Does.Contain("消耗盐银 21"));
                Assert.AreSame(rowBeforeBoughtSwitch, rows.GetChild(0));

                Assert.IsTrue(panel.SetTab(RpgCampMerchantTab.Bounties));
                Assert.That(panel.FeedbackText, Is.Empty);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(panel.FeedbackText, Is.Empty);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLocale);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
