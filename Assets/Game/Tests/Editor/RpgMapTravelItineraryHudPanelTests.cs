using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapTravelItineraryHudPanelTests
    {
        [UnityTest]
        public IEnumerator TravelItineraryHudPanel_DirectionalFocusStaysInPanelAndReturnsOnClose()
        {
            // EventSystem.Current is populated by enabling a live EventSystem.
            // A detached Edit Mode instance can accept SetSelectedGameObject
            // without ever becoming the scene's registered system.
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return VerifyItineraryDirectionalFocus();
            yield return new ExitPlayMode();
        }

        private static IEnumerator VerifyItineraryDirectionalFocus()
        {
            var root = new GameObject("Itinerary directional input");
            var previousSystem = EventSystem.current;
            try
            {
                var events = root.AddComponent<EventSystem>();
                EventSystem.current = events;
                var opener = new GameObject("Prior menu selection", typeof(RectTransform), typeof(Button));
                opener.transform.SetParent(root.transform, false);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell, overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                {
                    yield return null;
                    EventSystem.current = events;
                    Assert.AreSame(events, EventSystem.current,
                        "The menu must use the registered scene EventSystem.");
                    events.SetSelectedGameObject(opener);
                    var facade = boot.Driver.Facade;
                    int silver = facade.BountyAndSupply.SaltSilverBalance;
                    float clock = facade.Atmosphere.TimeOfDayMinutes;
                    var specs = RpgExpandedWorldScale.AllSpecs;
                    var last = specs[specs.Count - 1].MapId;
                    Assert.IsTrue(panel.Show(last));
                    Assert.AreEqual("Dest_" + last, events.currentSelectedGameObject.name);

                    var right = new AxisEventData(events) { moveDir = MoveDirection.Right };
                    ExecuteEvents.Execute(events.currentSelectedGameObject, right, ExecuteEvents.moveHandler);
                    Assert.AreEqual("Dest_" + last, events.currentSelectedGameObject.name,
                        "Moving past the rightmost region must not escape into the world HUD.");
                    var left = new AxisEventData(events) { moveDir = MoveDirection.Left };
                    ExecuteEvents.Execute(events.currentSelectedGameObject, left, ExecuteEvents.moveHandler);
                    var neighbor = specs[specs.Count - 2].MapId;
                    Assert.AreEqual("Dest_" + neighbor, events.currentSelectedGameObject.name);
                    events.currentSelectedGameObject.GetComponent<Button>().onClick.Invoke();
                    Assert.AreEqual(neighbor, panel.SelectedDestination);
                    Assert.AreEqual("Dest_" + neighbor, events.currentSelectedGameObject.name);
                    var depart = root.transform.Find(
                        "MapTravelItineraryHudPanel/ItineraryModalBox/DepartFirstLegButton").GetComponent<Button>();
                    events.SetSelectedGameObject(depart.gameObject);
                    Assert.IsTrue(panel.TrySelectDestination(RpgWorldMapId.Soundwell));
                    Assert.IsFalse(depart.IsInteractable(), "The current map needs no departure.");
                    Assert.AreEqual("Dest_Soundwell", events.currentSelectedGameObject.name,
                        "A disabled action must hand focus back to a valid planning target.");
                    Assert.AreEqual(silver, facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(clock, facade.Atmosphere.TimeOfDayMinutes);
                    Assert.AreEqual(RpgWorldMapId.Soundwell, facade.CurrentMapId);
                    Assert.IsTrue(panel.TryClickClose());
                    Assert.AreSame(opener, events.currentSelectedGameObject);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                if (previousSystem != null) EventSystem.current = previousSystem;
            }
        }

        [Test]
        public void TravelItineraryHudPanel_AllFourRegions_RequiresConfirmationOfChangedProvisioningQuote()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                var origin = specs[i].MapId;
                var destination = specs[(i + 1) % specs.Count].MapId;
                var root = new GameObject("ItineraryQuote_" + origin);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: origin, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                    {
                        var facade = boot.Driver.Facade;
                        var shop = facade.BountyAndSupply;
                        foreach (var spec in specs)
                            facade.Atmosphere.SetWeather(spec.MapId, RpgMapWeatherKind.Clear);
                        shop.AddSaltSilver(500);
                        Assert.IsTrue(panel.Show(destination));
                        var canvas = root.transform.Find("MapTravelItineraryHudPanel").GetComponent<Canvas>();
                        var action = canvas.transform.Find("ItineraryModalBox/AutoProvisionItineraryButton")
                            .GetComponent<Button>().onClick;
                        var original = panel.LastProvisioningPlan;
                        var receipt = panel.LastProvisioningReceipt;
                        Assert.Greater(original.Lines.Count, 1);

                        shop.AddSaltSilver(20);
                        action.Invoke();
                        StringAssert.Contains("整备报价已更新", panel.FeedbackText);
                        Assert.AreEqual(520, shop.SaltSilverBalance);
                        Assert.AreEqual(receipt, panel.LastProvisioningReceipt);
                        Assert.AreEqual(520, panel.LastProvisioningPlan.AvailableSaltSilver);
                        foreach (var line in original.Lines)
                            Assert.AreEqual(0, shop.GetOwnedSupplyCount(line.ItemId));

                        // A separate merchant purchase changes the list without
                        // changing the origin. The old button must not buy again.
                        var first = panel.LastProvisioningPlan.Lines[0];
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                            shop.TryPurchaseSupply(first.ItemId, first.Quantity));
                        int balance = shop.SaltSilverBalance;
                        action.Invoke();
                        StringAssert.Contains("整备报价已更新", panel.FeedbackText);
                        Assert.AreEqual(balance, shop.SaltSilverBalance);
                        Assert.AreEqual(receipt, panel.LastProvisioningReceipt);
                        Assert.AreEqual(first.Quantity, shop.GetOwnedSupplyCount(first.ItemId));
                        Assert.Less(panel.LastProvisioningPlan.TotalRequiredSaltSilver,
                            original.TotalRequiredSaltSilver);
                        foreach (var line in panel.LastProvisioningPlan.Lines)
                            Assert.AreEqual(0, shop.GetOwnedSupplyCount(line.ItemId));
                        SoundwellSmokeHost.CaptureStoryCanvas(canvas, "map-itinerary-quote-refresh-" + origin);

                        int confirmedCost = panel.LastProvisioningPlan.TotalRequiredSaltSilver;
                        Assert.Greater(confirmedCost, 0);
                        Assert.IsTrue(panel.TryClickAutoProvision());
                        Assert.IsTrue(panel.LastProvisioningReceipt.FullyProvisioned);
                        Assert.AreEqual(confirmedCost, panel.LastProvisioningReceipt.TotalSpentSaltSilver);
                        Assert.AreEqual(balance - confirmedCost, shop.SaltSilverBalance);
                        Assert.AreEqual(origin, facade.CurrentMapId);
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
        public void TravelItineraryHudPanel_AllFourRegions_RejectsUnknownDestinationWithoutMutatingState()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            var invalidDestination = (RpgWorldMapId)255;
            for (int i = 0; i < specs.Count; i++)
            {
                var origin = specs[i].MapId;
                var destination = specs[(i + 1) % specs.Count].MapId;
                var alternate = specs[(i + 2) % specs.Count].MapId;
                var root = new GameObject("ItineraryUnknownDestination_" + origin);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: origin, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                    {
                        var canvas = root.transform.Find("MapTravelItineraryHudPanel");
                        var originalDestination = panel.SelectedDestination;
                        var originalItinerary = panel.LastItinerary;
                        var originalPlan = panel.LastProvisioningPlan;
                        int originalRows = panel.DisplayedLegRowCount;
                        Assert.IsFalse(panel.Show(invalidDestination, 99f));
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        Assert.AreEqual(originalDestination, panel.SelectedDestination);
                        Assert.AreEqual(originalItinerary, panel.LastItinerary);
                        Assert.AreEqual(originalPlan, panel.LastProvisioningPlan);
                        Assert.AreEqual(originalRows, panel.DisplayedLegRowCount);

                        Assert.IsTrue(panel.Show(destination, 5f));
                        var itinerary = panel.LastItinerary;
                        var plan = panel.LastProvisioningPlan;
                        var receipt = panel.LastProvisioningReceipt;
                        int rows = panel.DisplayedLegRowCount;
                        string header = panel.HeaderText;
                        string summary = panel.SummaryBannerText;
                        string feedback = panel.FeedbackText;
                        int balance = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;

                        Assert.IsFalse(panel.Show(invalidDestination, 99f));
                        Assert.IsFalse(panel.TrySelectDestination(invalidDestination));
                        Assert.IsTrue(panel.IsVisible);
                        Assert.IsTrue(canvas.gameObject.activeSelf);
                        Assert.AreEqual(destination, panel.SelectedDestination);
                        Assert.AreEqual(itinerary, panel.LastItinerary);
                        Assert.AreEqual(plan, panel.LastProvisioningPlan);
                        Assert.AreEqual(receipt, panel.LastProvisioningReceipt);
                        Assert.AreEqual(rows, panel.DisplayedLegRowCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(summary, panel.SummaryBannerText);
                        Assert.AreEqual(feedback, panel.FeedbackText);
                        Assert.AreEqual(origin, boot.Driver.Facade.CurrentMapId);
                        Assert.AreEqual(balance, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                        Assert.IsTrue(panel.TrySelectDestination(alternate));
                        Assert.AreEqual(alternate, panel.SelectedDestination);
                        Assert.IsTrue(panel.TryClickClose());
                        Assert.IsFalse(panel.IsVisible);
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
        public void TravelItineraryHudPanel_AllFourRegions_RejectsReopenAfterOwnerDisposal()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                var origin = specs[i].MapId;
                var destination = specs[(i + 1) % specs.Count].MapId;
                var otherDestination = specs[(i + 2) % specs.Count].MapId;
                var root = new GameObject("ItineraryDisposedOwner_" + origin);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: origin, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show(destination, 5f), origin.ToString());
                        var canvas = root.transform.Find("MapTravelItineraryHudPanel");
                        var modal = canvas.Find("ItineraryModalBox");
                        var provision = modal.Find("AutoProvisionItineraryButton").GetComponent<Button>().onClick;
                        var depart = modal.Find("DepartFirstLegButton").GetComponent<Button>().onClick;
                        var select = modal.Find("Dest_" + otherDestination).GetComponent<Button>().onClick;
                        var close = modal.Find("CloseItineraryButton").GetComponent<Button>().onClick;
                        var itinerary = panel.LastItinerary;
                        var plan = panel.LastProvisioningPlan;
                        var receipt = panel.LastProvisioningReceipt;
                        int rows = panel.DisplayedLegRowCount;
                        string header = panel.HeaderText;
                        string summary = panel.SummaryBannerText;
                        string feedback = panel.FeedbackText;

                        boot.Dispose();
                        provision.Invoke();
                        depart.Invoke();
                        select.Invoke();
                        close.Invoke();
                        Assert.IsTrue(panel.IsVisible);
                        Assert.IsFalse(panel.TryClickAutoProvision());
                        Assert.IsFalse(panel.TryClickDepartFirstLeg());
                        Assert.IsFalse(panel.TrySelectDestination(otherDestination));
                        Assert.IsFalse(panel.TryClickClose());
                        Assert.IsTrue(panel.Hide());

                        Assert.IsFalse(panel.Show(otherDestination, 12f), origin.ToString());
                        Assert.IsFalse(panel.Show());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        Assert.AreEqual(destination, panel.SelectedDestination);
                        Assert.AreEqual(itinerary, panel.LastItinerary);
                        Assert.AreEqual(plan, panel.LastProvisioningPlan);
                        Assert.AreEqual(receipt, panel.LastProvisioningReceipt);
                        Assert.AreEqual(rows, panel.DisplayedLegRowCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(summary, panel.SummaryBannerText);
                        Assert.AreEqual(feedback, panel.FeedbackText);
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
        public void TravelItineraryHudPanel_DisabledCanvasRejectsProvisioningAndTravelUntilRestored()
        {
            var root = new GameObject("ItineraryDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                {
                    var facade = boot.Driver.Facade;
                    facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                    facade.BountyAndSupply.AddSaltSilver(300);
                    Assert.IsTrue(panel.Show(RpgWorldMapId.MineCamp));
                    var canvas = root.transform.Find("MapTravelItineraryHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("ItineraryModalBox");
                    var provision = modal.Find("AutoProvisionItineraryButton").GetComponent<Button>();
                    var depart = modal.Find("DepartFirstLegButton").GetComponent<Button>();
                    var destination = modal.Find("Dest_RedSaltHarbor").GetComponent<Button>();
                    var close = modal.Find("CloseItineraryButton").GetComponent<Button>();
                    string feedback = panel.FeedbackText;
                    string summary = panel.SummaryBannerText;
                    int lines = panel.LastProvisioningPlan.Lines.Count;
                    int cost = panel.LastProvisioningPlan.TotalRequiredSaltSilver;
                    Assert.Greater(lines, 0);
                    Assert.Greater(cost, 0);
                    Assert.IsTrue(provision.IsInteractable());
                    Assert.IsTrue(depart.IsInteractable());

                    canvas.enabled = false;
                    Assert.IsTrue(provision.IsInteractable());
                    provision.onClick.Invoke();
                    depart.onClick.Invoke();
                    destination.onClick.Invoke();
                    close.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickAutoProvision());
                    Assert.IsFalse(panel.TryClickDepartFirstLeg());
                    Assert.IsFalse(panel.TrySelectDestination(RpgWorldMapId.RedSaltHarbor));
                    Assert.IsFalse(panel.TryClickClose());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(RpgWorldMapId.Soundwell, facade.CurrentMapId);
                    Assert.AreEqual(RpgWorldMapId.MineCamp, panel.SelectedDestination);
                    Assert.AreEqual(2, panel.DisplayedLegRowCount);
                    Assert.AreEqual(lines, panel.LastProvisioningPlan.Lines.Count);
                    Assert.AreEqual(cost, panel.LastProvisioningPlan.TotalRequiredSaltSilver);
                    Assert.AreEqual(300, facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(0, facade.BountyAndSupply.GetOwnedSupplyCount("rations"));
                    Assert.AreEqual(0, facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(0, facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                    Assert.AreEqual(feedback, panel.FeedbackText);
                    Assert.AreEqual(summary, panel.SummaryBannerText);

                    canvas.enabled = true;
                    Assert.IsTrue(panel.TryClickAutoProvision());
                    Assert.IsTrue(panel.LastProvisioningReceipt.FullyProvisioned);
                    Assert.AreEqual(300 - panel.LastProvisioningReceipt.TotalSpentSaltSilver,
                        facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(0, panel.LastProvisioningPlan.Lines.Count);
                    Assert.IsFalse(panel.TryClickAutoProvision());
                    depart.onClick.Invoke();
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, facade.CurrentMapId);
                    Assert.AreEqual(1, panel.DisplayedLegRowCount);
                    Assert.IsTrue(panel.TryClickClose());
                    Assert.IsFalse(panel.IsVisible);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TravelItineraryHudPanel_PlansMultiHopDepartsFirstLegRespectsLockAndZeroLeak()
        {
            var root = new GameObject("MapTravelItineraryHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapTravelItineraryHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show(RpgWorldMapId.RedSaltHarbor);
                    warmupPanel.TryClickClose();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                {
                    // Hidden panel rejects clicks AND direct stale button callbacks without travelling.
                    Assert.IsFalse(panel.TryClickDepartFirstLeg());
                    Assert.IsFalse(panel.TrySelectDestination(RpgWorldMapId.MineCamp));
                    Button departBtn = root.transform
                        .Find("MapTravelItineraryHudPanel/ItineraryModalBox/DepartFirstLegButton")
                        .GetComponent<Button>();
                    departBtn.onClick.Invoke();
                    Assert.AreEqual(RpgWorldMapId.Soundwell, boot.Driver.Facade.CurrentMapId);

                    Assert.IsTrue(panel.Show(RpgWorldMapId.MineCamp));
                    Assert.AreEqual(2, panel.LastItinerary.HopCount);
                    Assert.AreEqual(2, panel.DisplayedLegRowCount);
                    Assert.AreEqual(270, panel.LastItinerary.TotalTravelMinutesInGame);

                    // Parent CanvasGroup lock blocks destination switch, depart, close, AND direct stale depart clicks.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TrySelectDestination(RpgWorldMapId.RedSaltHarbor));
                    Assert.IsFalse(panel.TryClickDepartFirstLeg());
                    Assert.IsFalse(panel.TryClickClose());
                    departBtn.onClick.Invoke();
                    Assert.AreEqual(RpgWorldMapId.Soundwell, boot.Driver.Facade.CurrentMapId);
                    group.interactable = true;

                    // Depart first leg: Soundwell -> RedSaltHarbor, remaining itinerary becomes 1 hop to MineCamp.
                    Assert.IsTrue(panel.TryClickDepartFirstLeg());
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, boot.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(1, panel.LastItinerary.HopCount);
                    Assert.AreEqual(1, panel.DisplayedLegRowCount);
                    Assert.IsTrue(panel.FeedbackText.Contains("已沿"));

                    // Selecting current map disables depart button cleanly.
                    Assert.IsTrue(panel.TrySelectDestination(RpgWorldMapId.RedSaltHarbor));
                    Assert.AreEqual(0, panel.LastItinerary.HopCount);
                    Assert.IsFalse(panel.TryClickDepartFirstLeg());

                    Assert.IsTrue(panel.TryClickClose());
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
        public void TravelItineraryHudPanel_AutoProvisionsSelectedMultiHopDestinationRespectsLockAndDisablesWhenStocked()
        {
            var root = new GameObject("MapItineraryProvisioningBtnTestRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                {
                    RpgMapGrandRuntimeFacade facade = boot.Driver.Facade;
                    facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                    facade.BountyAndSupply.AddSaltSilver(300);

                    // Hidden panel must reject auto-provision click AND direct stale callback without spending Salt-Silver.
                    Assert.IsFalse(panel.TryClickAutoProvision());
                    Button provisionBtn = root.transform
                        .Find("MapTravelItineraryHudPanel/ItineraryModalBox/AutoProvisionItineraryButton")
                        .GetComponent<Button>();
                    provisionBtn.onClick.Invoke();
                    Assert.AreEqual(300, facade.BountyAndSupply.SaltSilverBalance);

                    Assert.IsTrue(panel.Show(RpgWorldMapId.MineCamp));
                    Assert.Greater(panel.LastProvisioningPlan.Lines.Count, 0);

                    // Parent CanvasGroup lock blocks auto-provision click AND direct stale callback cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TryClickAutoProvision());
                    provisionBtn.onClick.Invoke();
                    Assert.AreEqual(300, facade.BountyAndSupply.SaltSilverBalance);
                    group.interactable = true;

                    // Clicking auto-provision stocks all required 2-hop hazardous supplies and disables the button once stocked.
                    Assert.IsTrue(panel.TryClickAutoProvision());
                    Assert.IsTrue(panel.LastProvisioningReceipt.FullyProvisioned);
                    Assert.Greater(panel.LastProvisioningReceipt.TotalSpentSaltSilver, 0);
                    Assert.AreEqual(2, facade.BountyAndSupply.GetOwnedSupplyCount("rations"));
                    Assert.AreEqual(1, facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(1, facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                    Assert.AreEqual(0, panel.LastProvisioningPlan.Lines.Count);
                    Assert.IsFalse(panel.TryClickAutoProvision());

                    // Immediately depart first leg to RedSaltHarbor.
                    Assert.IsTrue(panel.TryClickDepartFirstLeg());
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, facade.CurrentMapId);
                }

                Assert.AreEqual(0, root.transform.childCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TravelItineraryHudPanel_HonorsActiveSupplyBuffsToAvoidRedundantProvisioningSpend()
        {
            var root = new GameObject("MapItinerarySupplyBuffTestRoot");
            try
            {
                var buffStore = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["rpg.return.world.supply.item.lamp_oil"] = 1
                };
                var supplyUse = new RpgMapFieldSupplyUseService(
                    k => buffStore.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => buffStore[k] = v);
                Assert.IsTrue(supplyUse.TryConsumeSupply("lamp_oil", 2f).Succeeded);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot, supplyUse))
                {
                    RpgMapGrandRuntimeFacade facade = boot.Driver.Facade;
                    facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                    facade.BountyAndSupply.AddSaltSilver(300);

                    Assert.IsTrue(panel.Show(RpgWorldMapId.MineCamp, elapsedSeconds: 10f));
                    Assert.IsTrue(panel.TryClickAutoProvision());
                    Assert.IsTrue(panel.LastProvisioningReceipt.FullyProvisioned);
                    // Active lamp_oil buff avoids redundant 22 Salt-Silver purchase while still stocking rations & flare.
                    Assert.AreEqual(0, facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(2, facade.BountyAndSupply.GetOwnedSupplyCount("rations"));
                    Assert.AreEqual(1, facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                }

                Assert.AreEqual(0, root.transform.childCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
