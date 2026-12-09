using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapEndToEndJourneyTests
    {
        [Test]
        public void EndToEndJourney_RestocksConsumesSupplySavesTravelsCrossRegionRollsBackAndZeroLeak()
        {
            var hostGo = new GameObject("MapEndToEndJourneyTestHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                // This journey asserts Chinese HUD copy; do not inherit another test's locale.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                ctrl.MenuRouter.OpenModal(RpgMapModalKind.TravelItinerary);
                ctrl.Shutdown();

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                DateTime clock = new DateTime(2026, 11, 25, 9, 0, 0, DateTimeKind.Utc);
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    utcNowProvider: () => clock,
                    overrideTileSlices: new Sprite[] { null });

                Assert.IsNotNull(ctrl.QuickMenuDockHud);
                Assert.AreEqual(16, ctrl.QuickMenuDockHud.DisplayedButtonCount);
                Assert.AreEqual(RpgMapModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal);

                // 1. Seed wallet and set GaleStorm on EchoWell; open ExpeditionReadiness via P hotkey.
                ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.AddSaltSilver(300);
                ctrl.Bootstrapper.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.GaleStorm);

                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.P, out RpgMapModalKind prepModal));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = prepModal }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.ExpeditionReadiness, ctrl.MenuRouter.ActiveModal);
                Assert.AreEqual(RpgMapModalKind.ExpeditionReadiness, ctrl.QuickMenuDockHud.ActiveHighlightedModal);
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.TryClickBuyRecommended());
                Assert.GreaterOrEqual(ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), 1);

                // Top up multi-hop cross-region rations for EchoWell -> MineCamp via CampProvisioningService.
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.TryAutoProvisionForDestination(
                    RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false));
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.LastProvisioningReceipt.FullyProvisioned);
                Assert.AreEqual(2, ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("rations"));

                // Close readiness modal, then consume lamp_oil (slot 3) on the next open-world frame.
                ctrl.ProcessInputFrame(new RpgMapInputFrame { CloseModalPressed = true }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal);
                Assert.AreEqual(RpgMapModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal);

                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedSupplySlotIndex = 3 }, 0.1f);
                Assert.IsTrue(ctrl.SupplyHotbarHud.ActiveBuffsText.Contains("灯油照明"));

                RpgMapExpeditionDigest digest = ctrl.BuildExpeditionDigest();
                Assert.AreEqual(RpgWorldMapId.EchoWell, digest.MapId);
                Assert.GreaterOrEqual(digest.ReadinessScore, 70);
                Assert.IsTrue(digest.FormattedDigestZh.Contains("整备状态："));
                Assert.IsTrue(digest.FormattedDigestZh.Contains("行囊已齐备"));
                Assert.IsTrue(digest.FormattedDigestZh.Contains("灯油照明"));

                int savedSilver = ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.SaltSilverBalance;

                // 2. Save checkpoint to Slot1 via SaveSlots modal (O hotkey).
                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.O, out RpgMapModalKind saveModal));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = saveModal }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.SaveSlots, ctrl.MenuRouter.ActiveModal);
                Assert.AreEqual(RpgMapModalKind.SaveSlots, ctrl.QuickMenuDockHud.ActiveHighlightedModal);
                Assert.IsTrue(ctrl.MenuRouter.SaveSlotPanel.TryClickSave(RpgMapSaveSlotId.Slot1));

                // 3. Plan hazardous multi-hop itinerary to MineCamp (Y hotkey), replenish consumed lamp_oil via ItineraryPanel Auto-Provision, and depart first leg -> RedSaltHarbor.
                ctrl.Bootstrapper.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.Y, out RpgMapModalKind itineraryModal));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = itineraryModal }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.TravelItinerary, ctrl.MenuRouter.ActiveModal);
                Assert.AreEqual(RpgMapModalKind.TravelItinerary, ctrl.QuickMenuDockHud.ActiveHighlightedModal);
                Assert.IsTrue(ctrl.MenuRouter.ItineraryPanel.TrySelectDestination(RpgWorldMapId.MineCamp));
                Assert.AreEqual(2, ctrl.MenuRouter.ItineraryPanel.LastItinerary.HopCount);
                Assert.IsTrue(ctrl.MenuRouter.ItineraryPanel.TryClickAutoProvision());
                Assert.IsTrue(ctrl.MenuRouter.ItineraryPanel.LastProvisioningReceipt.FullyProvisioned);
                Assert.AreEqual(1, ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                Assert.IsFalse(ctrl.MenuRouter.ItineraryPanel.TryClickAutoProvision());
                Assert.IsTrue(ctrl.MenuRouter.ItineraryPanel.TryClickDepartFirstLeg());
                Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);

                // 4. Inspect BountyBoard (V hotkey) and launch/toggle WorldGazetteer via QuickMenuDockHud button click on RedSaltHarbor.
                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.V, out RpgMapModalKind bountyModal));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = bountyModal }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.BountyBoard, ctrl.MenuRouter.ActiveModal);
                Assert.AreEqual(RpgMapModalKind.BountyBoard, ctrl.QuickMenuDockHud.ActiveHighlightedModal);
                Assert.AreEqual(3, ctrl.MenuRouter.BountyBoardPanel.DisplayedRowCount);

                Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgMapModalKind.WorldGazetteer));
                Assert.AreEqual(RpgMapModalKind.WorldGazetteer, ctrl.MenuRouter.ActiveModal);
                Assert.AreEqual(RpgMapModalKind.WorldGazetteer, ctrl.QuickMenuDockHud.ActiveHighlightedModal);
                Assert.AreEqual(4, ctrl.MenuRouter.GazetteerPanel.DisplayedRowCount);

                // Clicking the active QuickMenuDockHud button toggles it closed cleanly.
                Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgMapModalKind.WorldGazetteer));
                Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal);
                Assert.AreEqual(RpgMapModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal);

                // 5. Mutate wallet on RedSaltHarbor, then reload Slot1 -> rolls back cleanly to EchoWell, savedSilver, provisioned rations & pre-topup lamp_oil.
                ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.AddSaltSilver(55);
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = saveModal }, 0.1f);
                Assert.IsTrue(ctrl.MenuRouter.SaveSlotPanel.TryClickLoad(RpgMapSaveSlotId.Slot1));
                Assert.AreEqual(RpgWorldMapId.EchoWell, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);
                Assert.AreEqual(savedSilver, ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(2, ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("rations"));
                Assert.AreEqual(0, ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));

                ctrl.Shutdown();
                Assert.IsTrue(ctrl.QuickMenuDockHud == null || ctrl.QuickMenuDockHud.IsDisposed);
                Assert.AreEqual(0, hostGo.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                ctrl.Shutdown();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }
    }
}
