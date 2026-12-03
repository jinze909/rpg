using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionPlayModeItineraryAndReadinessE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerReadinessProvisionAndItineraryDepartureWorkEndToEnd()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                RpgWorldMapId targetMap = spec.MapId == RpgWorldMapId.MineCamp
                    ? RpgWorldMapId.Soundwell
                    : RpgWorldMapId.MineCamp;

                var host = new GameObject("FourRegionItineraryReadiness_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var facade = ctrl.Bootstrapper.Driver.Facade;
                    var shop = facade.BountyAndSupply;
                    facade.Atmosphere.SetWeather(spec.MapId, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(targetMap, RpgMapWeatherKind.GaleStorm);
                    shop.AddSaltSilver(300);

                    // 1. Open ExpeditionReadiness via hotkey and auto-buy recommended supplies.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame
                    {
                        RequestedModalToggle = RpgMapModalKind.ExpeditionReadiness
                    }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.ExpeditionReadiness, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());

                    var buyRecBtn = host.transform
                        .Find("MapPlayModeUiRoot/MapExpeditionReadinessHudPanel/ReadinessModalBox/BuyRecommendedSuppliesButton")
                        .GetComponent<Button>();
                    Assert.IsNotNull(buyRecBtn, spec.MapId.ToString());
                    Assert.IsTrue(buyRecBtn.IsInteractable(), spec.MapId.ToString());
                    buyRecBtn.onClick.Invoke();
                    Assert.Less(shop.SaltSilverBalance, 300, spec.MapId.ToString());

                    // 2. Switch to TravelItinerary via hotkey, select targetMap, auto-provision if needed, and depart first leg.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame
                    {
                        RequestedModalToggle = RpgMapModalKind.TravelItinerary
                    }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.TravelItinerary, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());

                    var itineraryModal = host.transform.Find(
                        "MapPlayModeUiRoot/MapTravelItineraryHudPanel/ItineraryModalBox");
                    Assert.IsNotNull(itineraryModal, spec.MapId.ToString());

                    var destBtn = itineraryModal.Find("Dest_" + targetMap).GetComponent<Button>();
                    var provisionBtn = itineraryModal.Find("AutoProvisionItineraryButton").GetComponent<Button>();
                    var departBtn = itineraryModal.Find("DepartFirstLegButton").GetComponent<Button>();
                    Assert.IsNotNull(destBtn, spec.MapId.ToString());
                    Assert.IsNotNull(provisionBtn, spec.MapId.ToString());
                    Assert.IsNotNull(departBtn, spec.MapId.ToString());

                    destBtn.onClick.Invoke();
                    if (provisionBtn.IsInteractable())
                    {
                        provisionBtn.onClick.Invoke();
                    }

                    Assert.IsTrue(departBtn.IsInteractable(), spec.MapId.ToString());
                    departBtn.onClick.Invoke();
                    Assert.AreNotEqual(spec.MapId, facade.CurrentMapId, spec.MapId.ToString());

                    ctrl.Shutdown();
                    Assert.AreEqual(0, host.transform.childCount, spec.MapId.ToString());
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }
    }
}
