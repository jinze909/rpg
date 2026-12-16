using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapMenuRouterTests
    {
        [Test]
        public void MenuRouter_CampRestWritesLoadableAutoSaveWithInjectedManager()
        {
            MenuRouter_CampRestWritesLoadableAutoSaveInSharedSlots(true);
        }

        [Test]
        public void MenuRouter_CampRestWritesLoadableAutoSaveWithDefaultManager()
        {
            MenuRouter_CampRestWritesLoadableAutoSaveInSharedSlots(false);
        }

        private void MenuRouter_CampRestWritesLoadableAutoSaveInSharedSlots(bool injectManager)
        {
            var root = new GameObject("MapCampRestAutoSaveTestRoot");
            var manager = injectManager ? new RpgMapSaveSlotManager(
                new RpgMapInMemorySaveSlotStorage()) : null;
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var router = new RpgMapMenuRouter(
                    root.transform, boot, new RpgMapCampHavenService(), manager))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(30);
                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.WorldAtlas));
                    Assert.IsTrue(router.AtlasPanel.TryClickCampRest());
                    Assert.That(router.AtlasPanel.StatusBannerText, Does.Contain(
                        RpgUiLocalization.Get("map.atlas.panel.rest_saved").Replace("{0}", string.Empty)));
                    int restedDay = boot.Driver.Facade.Atmosphere.DayCount;
                    float restedTime = boot.Driver.Facade.Atmosphere.TimeOfDayMinutes;
                    int restedBalance = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                    if (manager != null)
                    {
                        var saved = manager.InspectSlot(RpgMapSaveSlotId.AutoSave);
                        Assert.IsTrue(saved.IsOccupied);
                        Assert.IsFalse(saved.IsCorrupted);
                        Assert.AreEqual(restedDay, saved.DayCount);
                        Assert.AreEqual(restedBalance, saved.SaltSilverBalance);
                    }

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(20);
                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.SaveSlots));
                    Assert.IsTrue(router.SaveSlotPanel.TryClickLoad(RpgMapSaveSlotId.AutoSave));
                    Assert.That(router.SaveSlotPanel.StatusText, Is.EqualTo(
                        string.Format(RpgUiLocalization.Get("map.save_slot.status.loaded"),
                            RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(RpgMapSaveSlotId.AutoSave),
                            boot.Driver.Facade.Session.Host.Layout.Spec.DisplayNameZh, restedBalance)));
                    Assert.AreEqual(restedDay, boot.Driver.Facade.Atmosphere.DayCount);
                    Assert.AreEqual(restedTime, boot.Driver.Facade.Atmosphere.TimeOfDayMinutes);
                    Assert.AreEqual(restedBalance, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MenuRouter_OwnsFrameLoopAndSuppressesAutomaticDriverUpdate()
        {
            var root = new GameObject("MapFrameOwnershipTestRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var driver = boot.Driver;
                    Assert.IsTrue(driver.AutomaticFrameUpdates);
                    Assert.IsEmpty(driver.LastEnvironmentCaptionZh);
                    using (var router = new RpgMapMenuRouter(
                        root.transform, boot, new RpgMapCampHavenService()))
                    {
                        Assert.IsFalse(driver.AutomaticFrameUpdates);
                        Assert.IsTrue(router.OpenModal(RpgMapModalKind.WorldAtlas));
                        float clock = driver.Facade.Atmosphere.TimeOfDayMinutes;
                        Vector2 position = driver.Facade.Session.Host.PlayerPosition;

                        // Invoke the actual Update method directly: Unity SendMessage
                        // rejects non-ExecuteAlways behaviours in EditMode before
                        // the method runs (ShouldRunBehaviour assertion).
                        var update = typeof(RpgMapRuntimeDriver).GetMethod("Update",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        Assert.IsNotNull(update);
                        update.Invoke(driver, null);
                        Assert.IsEmpty(driver.LastEnvironmentCaptionZh);
                        Assert.AreEqual(clock, driver.Facade.Atmosphere.TimeOfDayMinutes);
                        Assert.AreEqual(position, driver.Facade.Session.Host.PlayerPosition);

                        router.StepFrameWithModalGuard(Vector2.right, 1f, true, true);
                        Assert.IsNotEmpty(driver.LastEnvironmentCaptionZh);
                        Assert.AreEqual(clock, driver.Facade.Atmosphere.TimeOfDayMinutes);
                        Assert.AreEqual(position, driver.Facade.Session.Host.PlayerPosition);

                        router.CloseAll();
                        router.StepFrameWithModalGuard(Vector2.zero, 1f);
                        Assert.Greater(driver.Facade.Atmosphere.TimeOfDayMinutes, clock);
                    }

                    Assert.IsTrue(driver.AutomaticFrameUpdates,
                        "Disposing the router restores standalone driver behavior.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MenuRouter_DisposeClosesSceneOwnedJournalBeforeRestoringWorldInput()
        {
            var root = new GameObject("MapJournalRouterDisposeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var driver = boot.Driver;
                    var journal = driver.Facade.Session.JournalPanel;
                    using (var router = new RpgMapMenuRouter(
                        root.transform, boot, new RpgMapCampHavenService()))
                    {
                        Assert.IsTrue(router.OpenModal(RpgMapModalKind.QuestJournal));
                        Assert.IsTrue(journal.IsVisible);
                        Assert.IsFalse(driver.AutomaticFrameUpdates);
                        router.Dispose();
                        Assert.IsFalse(journal.IsVisible);
                        Assert.IsFalse(journal.IsDisposed, "The scene still owns its journal.");
                        Assert.IsTrue(driver.AutomaticFrameUpdates);
                        Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                    }

                    // A fresh router can reopen the same scene-owned journal.
                    using (var next = new RpgMapMenuRouter(
                        root.transform, boot, new RpgMapCampHavenService()))
                    {
                        Assert.IsTrue(next.OpenModal(RpgMapModalKind.QuestJournal));
                        Assert.IsTrue(journal.IsVisible);
                    }
                    Assert.IsFalse(journal.IsVisible);
                    Assert.IsTrue(driver.AutomaticFrameUpdates);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void UndefinedModalId_DoesNotCloseActivePanelOrReportSuccess()
        {
            var root = new GameObject("MapInvalidModalGuardTestRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var router = new RpgMapMenuRouter(
                    root.transform, boot, new RpgMapCampHavenService()))
                {
                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.QuestJournal));
                    Assert.IsTrue(boot.Driver.Facade.Session.JournalPanel.IsVisible);
                    Assert.IsFalse(router.OpenModal((RpgMapModalKind)255),
                        "Unknown serialized panel IDs must be rejected.");
                    Assert.IsFalse(router.ToggleModal((RpgMapModalKind)255));
                    Assert.AreEqual(RpgMapModalKind.QuestJournal, router.ActiveModal);
                    Assert.IsTrue(boot.Driver.Facade.Session.JournalPanel.IsVisible,
                        "Invalid panel requests must not dismiss the active journal.");

                    // Explicit None still means close all via OpenModal.
                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.None));
                    Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                }

                Assert.AreEqual(0, root.transform.childCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MenuRouter_EnforcesMutualExclusionBlocksInputWhenOpenAndDisposesWithZeroLeak()
        {
            var root = new GameObject("MapMenuRouterTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var warmupHaven = new RpgMapCampHavenService();
                    using (var warmupRouter = new RpgMapMenuRouter(root.transform, warmupBoot, warmupHaven))
                    {
                        warmupRouter.OpenModal(RpgMapModalKind.WorldAtlas);
                        warmupRouter.OpenModal(RpgMapModalKind.CampMerchant);
                        warmupRouter.OpenModal(RpgMapModalKind.Bestiary);
                        warmupRouter.OpenModal(RpgMapModalKind.FastTravelBeacons);
                        warmupRouter.OpenModal(RpgMapModalKind.CartographyReputation);
                        warmupRouter.OpenModal(RpgMapModalKind.SaveSlots);
                        warmupRouter.OpenModal(RpgMapModalKind.FieldRumorAndLore);
                        warmupRouter.OpenModal(RpgMapModalKind.ExpeditionMilestones);
                        warmupRouter.OpenModal(RpgMapModalKind.CacheAndShortcut);
                        warmupRouter.OpenModal(RpgMapModalKind.ExpeditionDigest);
                        warmupRouter.OpenModal(RpgMapModalKind.BountyBoard);
                        warmupRouter.OpenModal(RpgMapModalKind.ExpeditionReadiness);
                        warmupRouter.OpenModal(RpgMapModalKind.DangerTacticalBrief);
                        warmupRouter.OpenModal(RpgMapModalKind.WorldGazetteer);
                        warmupRouter.OpenModal(RpgMapModalKind.TravelItinerary);
                        warmupRouter.CloseAll();
                    }
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var haven = new RpgMapCampHavenService(
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => store[k] = v);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var router = new RpgMapMenuRouter(root.transform, boot, haven))
                {
                    Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                    Assert.IsFalse(router.HasAnyModalOpen);

                    // Opening QuestJournal sets ActiveModal to QuestJournal.
                    Assert.IsTrue(router.ToggleModal(RpgMapModalKind.QuestJournal));
                    Assert.AreEqual(RpgMapModalKind.QuestJournal, router.ActiveModal);
                    Assert.IsTrue(boot.Driver.Facade.Session.JournalPanel.IsVisible);

                    // Opening WorldAtlas automatically closes QuestJournal (mutual exclusion).
                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.WorldAtlas));
                    Assert.AreEqual(RpgMapModalKind.WorldAtlas, router.ActiveModal);
                    Assert.IsFalse(boot.Driver.Facade.Session.JournalPanel.IsVisible);
                    Assert.IsTrue(router.AtlasPanel.IsVisible);

                    // Movement is blocked while WorldAtlas modal is open.
                    Vector2 posBefore = boot.Driver.Facade.Session.Host.PlayerPosition;
                    router.StepFrameWithModalGuard(Vector2.right, 0.5f, sprinting: true, interactPressed: true);
                    Assert.AreEqual(posBefore, boot.Driver.Facade.Session.Host.PlayerPosition);

                    // Switching across all remaining 14 panels enforces strict mutual exclusion.
                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.CampMerchant));
                    Assert.AreEqual(RpgMapModalKind.CampMerchant, router.ActiveModal);
                    Assert.IsFalse(router.AtlasPanel.IsVisible);
                    Assert.IsTrue(router.MerchantPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.Bestiary));
                    Assert.AreEqual(RpgMapModalKind.Bestiary, router.ActiveModal);
                    Assert.IsFalse(router.MerchantPanel.IsVisible);
                    Assert.IsTrue(router.BestiaryPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.FastTravelBeacons));
                    Assert.AreEqual(RpgMapModalKind.FastTravelBeacons, router.ActiveModal);
                    Assert.IsFalse(router.BestiaryPanel.IsVisible);
                    Assert.IsTrue(router.BeaconWarpPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.CartographyReputation));
                    Assert.AreEqual(RpgMapModalKind.CartographyReputation, router.ActiveModal);
                    Assert.IsFalse(router.BeaconWarpPanel.IsVisible);
                    Assert.IsTrue(router.CartographyPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.SaveSlots));
                    Assert.AreEqual(RpgMapModalKind.SaveSlots, router.ActiveModal);
                    Assert.IsFalse(router.CartographyPanel.IsVisible);
                    Assert.IsTrue(router.SaveSlotPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.FieldRumorAndLore));
                    Assert.AreEqual(RpgMapModalKind.FieldRumorAndLore, router.ActiveModal);
                    Assert.IsFalse(router.SaveSlotPanel.IsVisible);
                    Assert.IsTrue(router.RumorLorePanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.ExpeditionMilestones));
                    Assert.AreEqual(RpgMapModalKind.ExpeditionMilestones, router.ActiveModal);
                    Assert.IsFalse(router.RumorLorePanel.IsVisible);
                    Assert.IsTrue(router.MilestonesPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.CacheAndShortcut));
                    Assert.AreEqual(RpgMapModalKind.CacheAndShortcut, router.ActiveModal);
                    Assert.IsFalse(router.MilestonesPanel.IsVisible);
                    Assert.IsTrue(router.CacheShortcutPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.ExpeditionDigest));
                    Assert.AreEqual(RpgMapModalKind.ExpeditionDigest, router.ActiveModal);
                    Assert.IsFalse(router.CacheShortcutPanel.IsVisible);
                    Assert.IsTrue(router.ExpeditionDigestPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.BountyBoard));
                    Assert.AreEqual(RpgMapModalKind.BountyBoard, router.ActiveModal);
                    Assert.IsFalse(router.ExpeditionDigestPanel.IsVisible);
                    Assert.IsTrue(router.BountyBoardPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.ExpeditionReadiness));
                    Assert.AreEqual(RpgMapModalKind.ExpeditionReadiness, router.ActiveModal);
                    Assert.IsFalse(router.BountyBoardPanel.IsVisible);
                    Assert.IsTrue(router.ReadinessPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.DangerTacticalBrief));
                    Assert.AreEqual(RpgMapModalKind.DangerTacticalBrief, router.ActiveModal);
                    Assert.IsFalse(router.ReadinessPanel.IsVisible);
                    Assert.IsTrue(router.DangerBriefPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.WorldGazetteer));
                    Assert.AreEqual(RpgMapModalKind.WorldGazetteer, router.ActiveModal);
                    Assert.IsFalse(router.DangerBriefPanel.IsVisible);
                    Assert.IsTrue(router.GazetteerPanel.IsVisible);

                    Assert.IsTrue(router.OpenModal(RpgMapModalKind.TravelItinerary));
                    Assert.AreEqual(RpgMapModalKind.TravelItinerary, router.ActiveModal);
                    Assert.IsFalse(router.GazetteerPanel.IsVisible);
                    Assert.IsTrue(router.ItineraryPanel.IsVisible);

                    // Toggling active panel again closes all modals.
                    Assert.IsTrue(router.ToggleModal(RpgMapModalKind.TravelItinerary));
                    Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                    Assert.IsFalse(router.HasAnyModalOpen);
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
