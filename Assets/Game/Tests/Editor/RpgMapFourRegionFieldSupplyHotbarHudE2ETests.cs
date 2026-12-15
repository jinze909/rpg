using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionFieldSupplyHotbarHudE2ETests
    {
        [Test]
        public void AllFourRegions_HotbarInventoryTotalSaturatesAndRecoversAfterSaveImport()
        {
            var root = new GameObject("MapHotbarInventoryTotalRoot");
            try
            {
                Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
                foreach (var spec in RpgExpandedWorldScale.AllSpecs)
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot))
                    {
                        const string gauzeKey = "rpg.world.supply.item.gauze";
                        const string rationsKey = "rpg.world.supply.item.rations";
                        var flags = new Dictionary<string, int>(System.StringComparer.Ordinal);
                        foreach (var entry in boot.Store)
                            flags[entry.Key] = entry.Value;
                        foreach (var item in RpgMapBountyAndSupplyCatalog.GetCampSupplies())
                            flags[item.OwnedCountKey] = 0;

                        // Above the int boundary, exactly at it, then ordinary stock.
                        int[] gauzeCounts = { int.MaxValue, int.MaxValue, 3 };
                        int[] rationCounts = { 2, 0, 2 };
                        string[] expectedTotals = { int.MaxValue + "+", int.MaxValue.ToString(), "5" };
                        for (int i = 0; i < gauzeCounts.Length; i++)
                        {
                            flags[gauzeKey] = gauzeCounts[i];
                            flags[rationsKey] = rationCounts[i];
                            var facade = boot.Driver.Facade;
                            var snapshot = RpgMapSaveSnapshotSerializer.Capture(
                                spec.MapId, facade.Session.Host.PlayerPosition, flags, facade.Atmosphere);
                            Assert.IsTrue(boot.TryImportSaveJson(
                                RpgMapSaveSnapshotSerializer.Serialize(snapshot), out string error), error);

                            hud.Refresh(10f + i);
                            Assert.AreEqual(i < 2 ? int.MaxValue : 5, hud.TotalOwnedSupplyCount);
                            StringAssert.Contains("共 " + expectedTotals[i] + " 件", hud.InventorySummaryText);
                            Assert.AreEqual(i == 1 ? 1 : 2, hud.DistinctOwnedSupplyKinds);
                            Assert.AreEqual(gauzeCounts[i], hud.SupplyUseService.GetOwnedCount("gauze"));
                            Assert.AreEqual(rationCounts[i], hud.SupplyUseService.GetOwnedCount("rations"));
                            Assert.AreEqual(gauzeCounts[i], boot.Store[gauzeKey]);
                            Assert.AreEqual(rationCounts[i], boot.Store[rationsKey]);
                            Assert.AreEqual(0, hud.ActiveBuffCount);
                            Assert.IsTrue(hud.HasUsableSupply("gauze"));
                            Assert.AreEqual(rationCounts[i] > 0, hud.HasUsableSupply("rations"));
                        }
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FourRegion_FieldSupplyHotbarHud_ConsumesLiveInventoryPersistsAcrossSaveAndExpiresBuffWithZeroSpriteLeak()
        {
            var root = new GameObject("MapFourRegionSupplyHotbarRoot");
            try
            {
                IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
                Assert.AreEqual(4, specs.Count);

                // Warm up one-time UGUI/font and per-region caches before steady-state leak baseline.
                for (int w = 0; w < specs.Count; w++)
                {
                    using (var warmupBoot = new RpgMapSceneBootstrapper(
                        initialMapId: specs[w].MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var warmupHud = new RpgMapFieldSupplyHotbarHud(root.transform, warmupBoot))
                    {
                        warmupHud.Refresh(0f);
                    }
                }

                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                for (int i = 0; i < specs.Count; i++)
                {
                    RpgExpandedMapSpec spec = specs[i];
                    var regionRoot = new GameObject("RegionSupplyHotbar_" + spec.MapId);
                    regionRoot.transform.SetParent(root.transform, false);
                    try
                    {
                        using (var boot = new RpgMapSceneBootstrapper(
                            initialMapId: spec.MapId,
                            overrideTileSlices: new Sprite[] { null }))
                        using (var hud = new RpgMapFieldSupplyHotbarHud(regionRoot.transform, boot))
                        {
                            var shop = boot.Driver.Facade.BountyAndSupply;
                            shop.AddSaltSilver(200);
                            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                                shop.TryPurchaseSupply("lamp_oil", 2));

                            hud.Refresh(10f);
                            Assert.AreEqual(6, hud.DisplayedSlotCount);
                            Assert.AreEqual(6, hud.LastInventorySnapshot.Slots.Count);
                            Assert.AreEqual(2, hud.TotalOwnedSupplyCount);
                            Assert.AreEqual(1, hud.DistinctOwnedSupplyKinds);
                            Assert.AreEqual(0, hud.ActiveBuffCount);
                            Assert.IsTrue(hud.HasUsableSupply("lamp_oil"));
                            Assert.IsFalse(hud.HasUsableSupply("flare"));
                            Assert.IsFalse(hud.TryClickUseSupply("flare", 10f));
                            StringAssert.Contains("【随身补给】", hud.InventorySummaryText);

                            // Consume 1 lamp_oil and verify live inventory, active buff, and save persistence.
                            Assert.IsTrue(hud.TryClickUseSupply("lamp_oil", 10f));
                            Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));
                            Assert.AreEqual(1, hud.TotalOwnedSupplyCount);
                            Assert.AreEqual(1, hud.ActiveBuffCount);
                            StringAssert.Contains(
                                RpgUiLocalization.Language == RpgUiLocalization.Chinese
                                    ? "矿灯灯油" : "Used Oil.", hud.FeedbackText);
                            StringAssert.Contains(
                                RpgUiLocalization.Language == RpgUiLocalization.Chinese
                                    ? "灯油照明" : "Oil", hud.ActiveBuffsText);
                            Assert.AreEqual(90f, hud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 10f), 0.01f);

                            string saved = boot.ExportSaveJson();
                            using (var restored = new RpgMapSceneBootstrapper(
                                initialMapId: spec.MapId,
                                overrideTileSlices: new Sprite[] { null }))
                            {
                                Assert.IsTrue(restored.TryImportSaveJson(saved, out string error), error);
                                Assert.AreEqual(spec.MapId, restored.Driver.Facade.CurrentMapId);
                                Assert.AreEqual(1, restored.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                            }

                            // Buff expires cleanly after duration elapses.
                            hud.Refresh(120f);
                            Assert.AreEqual(0, hud.ActiveBuffCount);
                            StringAssert.Contains(
                                RpgUiLocalization.Language == RpgUiLocalization.Chinese
                                    ? "无" : "Active effects: none", hud.ActiveBuffsText);
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(regionRoot);
                    }
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FourRegion_FieldSupplyHotbarHud_RespectsAncestorCanvasGroupLockAndPostDisposeGuard()
        {
            var root = new GameObject("MapFourRegionSupplyHotbarGuardRoot");
            RpgMapFieldSupplyHotbarHud disposedHud = null;
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.MineCamp,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot))
                {
                    disposedHud = hud;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(120);
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 1));
                    hud.Refresh(10f);

                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(0, hud.ActiveBuffCount);

                    group.interactable = true;
                    Assert.IsTrue(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"));
                    Assert.IsFalse(hud.HasUsableSupply("lamp_oil"));
                    Assert.AreEqual(1, hud.ActiveBuffCount);
                }

                Assert.IsNotNull(disposedHud);
                Assert.IsTrue(disposedHud.IsDisposed);
                Assert.IsFalse(disposedHud.HasUsableSupply("lamp_oil"));
                Assert.IsFalse(disposedHud.TryClickUseSupply("lamp_oil", 20f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FieldSupplyHotbarHudLiveLocale_TranslatesSlotsBuffsAndFeedbackImmediatelyWithoutRefreshTick()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapSupplyHotbarLiveLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot))
                    {
                        var shop = boot.Driver.Facade.BountyAndSupply;
                        shop.AddSaltSilver(200);
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                            shop.TryPurchaseSupply("lamp_oil", 2));
                        Assert.IsTrue(hud.TryClickUseSupply("lamp_oil", 10f));

                        var canvas = root.transform.Find("MapFieldSupplyHotbarHud").GetComponent<Canvas>();
                        var panelRect = canvas.transform.Find("SupplyHotbarPanel").GetComponent<RectTransform>();
                        var lampBtn = panelRect.Find("SupplySlot_lamp_oil").GetComponent<Button>();
                        var lampLabel = lampBtn.transform.Find("Label").GetComponent<Text>();
                        var lampAction = lampBtn.onClick;

                        hud.LayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Vector2 portraitSize = panelRect.sizeDelta;

                        StringAssert.Contains("灯油", lampLabel.text);
                        StringAssert.Contains("×1", lampLabel.text);
                        StringAssert.Contains("灯油照明", hud.ActiveBuffsText);
                        StringAssert.Contains("矿灯灯油", hud.FeedbackText);

                        // Switch to English without calling Refresh(now): UI must update immediately.
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Canvas.ForceUpdateCanvases();
                        StringAssert.Contains("Oil", lampLabel.text);
                        StringAssert.Contains("×1", lampLabel.text);
                        StringAssert.Contains("Oil", hud.ActiveBuffsText);
                        StringAssert.Contains("Used Oil.", hud.FeedbackText);
                        Assert.AreEqual(portraitSize, panelRect.sizeDelta);
                        Assert.AreSame(lampAction, lampBtn.onClick);
                        Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));
                        Assert.AreEqual(1, hud.ActiveBuffCount);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-field-supply-hotbar-live-320x568-en", 320, 568);

                        // Switch back to Chinese without calling Refresh(now).
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Canvas.ForceUpdateCanvases();
                        StringAssert.Contains("灯油", lampLabel.text);
                        StringAssert.Contains("×1", lampLabel.text);
                        StringAssert.Contains("灯油照明", hud.ActiveBuffsText);
                        StringAssert.Contains("矿灯灯油", hud.FeedbackText);
                        Assert.AreEqual(portraitSize, panelRect.sizeDelta);
                        Assert.AreSame(lampAction, lampBtn.onClick);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-field-supply-hotbar-live-320x568-zh", 320, 568);

                        foreach (float aspect in new[] { 320f / 800f, 16f / 9f })
                        {
                            hud.LayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            Vector2 expectedSize = panelRect.sizeDelta;

                            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                            Canvas.ForceUpdateCanvases();
                            StringAssert.Contains("Oil", lampLabel.text);
                            StringAssert.Contains("Used Oil.", hud.FeedbackText);
                            Assert.AreEqual(expectedSize, panelRect.sizeDelta);

                            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                            Canvas.ForceUpdateCanvases();
                            StringAssert.Contains("灯油", lampLabel.text);
                            StringAssert.Contains("矿灯灯油", hud.FeedbackText);
                            Assert.AreEqual(expectedSize, panelRect.sizeDelta);
                        }
                    }

                    // Disposed HUD must stay unsubscribed from live locale changes.
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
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
