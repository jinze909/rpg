using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapPlayModeControllerTests
    {
        internal static void AssertSkinDecoration(Transform element, string decorationName)
        {
            Assert.That(element, Is.Not.Null, decorationName);
            var background = element.GetComponent<UnityEngine.UI.Image>();
            Assert.That(background.sprite, Is.Not.Null, element.name);
            Assert.That(background.type, Is.EqualTo(UnityEngine.UI.Image.Type.Sliced), element.name);
            int decorationCount = 0;
            foreach (Transform child in element)
            {
                if (child.name != decorationName)
                    continue;
                decorationCount++;
                var decoration = child.GetComponent<UnityEngine.UI.Image>();
                Assert.That(decoration.sprite, Is.Not.Null, child.name);
                Assert.That(decoration.raycastTarget, Is.False, child.name);
            }
            Assert.That(decorationCount, Is.EqualTo(1), element.name + " / " + decorationName);
        }

        [Test]
        public void PlayModeController_ReconMouseAndPublicClickRespectModalAndClosingFrame()
        {
            var host = new GameObject("ReconModalInputGuard");
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var hud = ctrl.ReconPulseHud;
                var button = host.transform.Find(
                    "MapPlayModeUiRoot/MapReconPulseHudBar/ReconPulsePanel/PulseScanButton")
                    .GetComponent<UnityEngine.UI.Button>();
                string banner = hud.BannerText;
                Assert.IsTrue(hud.IsScanButtonInteractable);

                // Opening via a menu button can happen before the next controller frame.
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.WorldAtlas));
                Assert.IsFalse(hud.IsScanButtonInteractable);
                button.onClick.Invoke();
                Assert.IsFalse(hud.TryClickPulseScan(0f));
                Assert.AreEqual(banner, hud.BannerText);
                Assert.AreEqual(0, hud.LastPingCount);

                ctrl.ProcessInputFrame(new RpgMapInputFrame { ReconPulsePressed = true }, 0.1f);
                Assert.IsFalse(button.interactable);
                button.onClick.Invoke();
                Assert.AreEqual(banner, hud.BannerText);

                ctrl.ProcessInputFrame(new RpgMapInputFrame
                {
                    CloseModalPressed = true,
                    ReconPulsePressed = true
                }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal);
                Assert.IsFalse(hud.IsScanButtonInteractable);
                button.onClick.Invoke();
                Assert.IsFalse(hud.TryClickPulseScan(0.2f));
                Assert.AreEqual(0, hud.LastPingCount);
                Assert.AreEqual(banner, hud.BannerText);

                ctrl.ProcessInputFrame(new RpgMapInputFrame(), 0.1f);
                Assert.IsTrue(hud.IsScanButtonInteractable);
                Assert.IsTrue(button.interactable);
                button.onClick.Invoke();
                Assert.Greater(hud.LastPingCount, 0);
                Assert.IsFalse(hud.IsScanButtonInteractable);
                Assert.AreNotEqual(banner, hud.BannerText);

                ctrl.Shutdown();
                Assert.AreEqual(0, host.transform.childCount);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void PlayModeController_MapsAll16ModalsToUniqueNonCollidingHotkeysAndDrivesNewPanels()
        {
            KeyCode[] keys =
            {
                KeyCode.J, KeyCode.M, KeyCode.B, KeyCode.K,
                KeyCode.T, KeyCode.N, KeyCode.O, KeyCode.L,
                KeyCode.U, KeyCode.C, KeyCode.H, KeyCode.V,
                KeyCode.P, KeyCode.X, KeyCode.G, KeyCode.Y
            };

            var mappedModals = new HashSet<RpgMapModalKind>();
            for (int i = 0; i < keys.Length; i++)
            {
                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(keys[i], out RpgMapModalKind modal),
                    "Expected hotkey mapping for " + keys[i]);
                Assert.AreNotEqual(RpgMapModalKind.None, modal);
                Assert.IsTrue(mappedModals.Add(modal), "Duplicate modal mapping: " + modal);
            }

            Assert.AreEqual(16, mappedModals.Count);
            Assert.IsFalse(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.W, out _));
            Assert.IsFalse(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.R, out _));
            Assert.IsFalse(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.Escape, out _));

            var hostGo = new GameObject("MapPlayMode16PanelHotkeyTestHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                Assert.IsNotNull(ctrl.QuickMenuDockHud);
                Assert.AreEqual(16, ctrl.QuickMenuDockHud.DisplayedButtonCount);

                RpgMapModalKind[] newModals =
                {
                    RpgMapModalKind.CacheAndShortcut,
                    RpgMapModalKind.ExpeditionDigest,
                    RpgMapModalKind.BountyBoard,
                    RpgMapModalKind.ExpeditionReadiness,
                    RpgMapModalKind.DangerTacticalBrief,
                    RpgMapModalKind.WorldGazetteer,
                    RpgMapModalKind.TravelItinerary
                };

                for (int i = 0; i < newModals.Length; i++)
                {
                    ctrl.ProcessInputFrame(new RpgMapInputFrame
                    {
                        RequestedModalToggle = newModals[i]
                    }, 0.05f);
                    Assert.AreEqual(newModals[i], ctrl.MenuRouter.ActiveModal);
                    Assert.AreEqual(newModals[i], ctrl.QuickMenuDockHud.ActiveHighlightedModal);
                }

                ctrl.ProcessInputFrame(new RpgMapInputFrame { CloseModalPressed = true }, 0.05f);
                Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal);
                Assert.AreEqual(RpgMapModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void PlayModeController_WiresModalRaycastersAndReusesSceneEventSystem()
        {
            var hostGo = new GameObject("MapPointerInputTestHost");
            var sceneInput = new GameObject("Existing scene input", typeof(UnityEngine.EventSystems.EventSystem));
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var uiRoot = hostGo.transform.Find("MapPlayModeUiRoot");
                Assert.IsNotNull(uiRoot);
                Assert.IsNull(uiRoot.GetComponent<UnityEngine.EventSystems.EventSystem>(),
                    "Do not create a duplicate scene EventSystem.");
                var canvases = uiRoot.GetComponentsInChildren<Canvas>(true);
                Assert.AreEqual(20, canvases.Length);
                var notice = uiRoot.Find("Map quick save notice").GetComponent<Canvas>();
                Assert.IsNull(notice.GetComponent<UnityEngine.UI.GraphicRaycaster>(),
                    "The temporary save acknowledgement must not intercept clicks.");
                foreach (Canvas canvas in canvases)
                    if (canvas != notice)
                        Assert.IsNotNull(canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>(), canvas.name);

                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.CampMerchant));
                var merchant = uiRoot.Find("MapCampMerchantHudPanel");
                Assert.IsTrue(merchant.GetComponent<UnityEngine.UI.GraphicRaycaster>().isActiveAndEnabled);
                ctrl.MenuRouter.CloseAll();
                Assert.IsFalse(merchant.GetComponent<UnityEngine.UI.GraphicRaycaster>().isActiveAndEnabled);

                // Journal is remounted per map outside the controller's UI root.
                var session = ctrl.Bootstrapper.Driver.Facade.Session;
                Assert.IsNotNull(session.JournalPanel.RootObject.GetComponent<UnityEngine.UI.GraphicRaycaster>());
                Assert.IsTrue(ctrl.Bootstrapper.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.QuestJournal));
                Assert.IsTrue(session.JournalPanel.RootObject.GetComponent<UnityEngine.UI.GraphicRaycaster>().isActiveAndEnabled);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(sceneInput);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void PlayModeController_EveryMapHudCanvasUsesTheSharedExpandFit()
        {
            var hostGo = new GameObject("MapHudScreenFitTestHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var uiRoot = hostGo.transform.Find("MapPlayModeUiRoot");
                Assert.IsNotNull(uiRoot);
                var scalers = new List<UnityEngine.UI.CanvasScaler>(
                    uiRoot.GetComponentsInChildren<UnityEngine.UI.CanvasScaler>(true));
                Assert.AreEqual(20, scalers.Count, "Every modal, dock and HUD canvas, including the save notice, has a scaler.");

                // The status rows and the minimap live on the map driver.
                Transform driver = ctrl.Bootstrapper.Driver.transform;
                var statusRoot = driver.Find("MapStatusOverlayHud");
                var mapRoot = driver.Find("RpgMapMinimapHud_" + RpgWorldMapId.EchoWell);
                Assert.IsNotNull(statusRoot);
                Assert.IsNotNull(mapRoot);
                scalers.Add(statusRoot.GetComponent<UnityEngine.UI.CanvasScaler>());
                scalers.Add(mapRoot.GetComponent<UnityEngine.UI.CanvasScaler>());

                foreach (var scaler in scalers)
                {
                    Assert.IsNotNull(scaler);
                    string name = scaler.gameObject.name;
                    Assert.AreEqual(UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode, name);
                    Assert.AreEqual(UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand, scaler.screenMatchMode, name);
                    Vector2 reference = scaler.referenceResolution;
                    Assert.IsTrue(reference == new Vector2(1280f, 720f) || reference == new Vector2(960f, 540f),
                        name + " keeps its authored reference, got " + reference);
                }
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void PlayModeController_CampMerchantSharesWalletStockAndReputationWithSave()
        {
            var hostGo = new GameObject("MapSharedCampStoreTestHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.RedSaltHarbor,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var boot = ctrl.Bootstrapper;
                var supply = boot.Driver.Facade.BountyAndSupply;
                supply.AddSaltSilver(100);
                ctrl.CampHaven.Reputation.AddPoints(RpgWorldMapId.RedSaltHarbor, 800);
                string before = boot.ExportSaveJson();

                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.CampMerchant));
                Assert.IsTrue(ctrl.MenuRouter.MerchantPanel.TryClickBuySupply("flare"));
                Assert.AreEqual(79, supply.SaltSilverBalance);
                Assert.AreEqual(1, supply.GetOwnedSupplyCount("flare"));
                Assert.IsTrue(ctrl.MenuRouter.MerchantPanel.FeedbackText.Contains(
                    RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "消耗盐银 21" : "21 Salt-Silver spent"));
                Assert.IsTrue(ctrl.MenuRouter.MerchantPanel.HeaderText.Contains(
                    RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "盐银余额 79" : "Salt-Silver 79"));

                string after = boot.ExportSaveJson();
                Assert.IsTrue(boot.TryImportSaveJson(before, out string restoreError), restoreError);
                Assert.AreEqual(100, supply.SaltSilverBalance);
                Assert.AreEqual(0, supply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(800, ctrl.CampHaven.Reputation.GetPoints(RpgWorldMapId.RedSaltHarbor));

                Assert.IsTrue(boot.TryImportSaveJson(after, out string purchaseError), purchaseError);
                Assert.AreEqual(79, supply.SaltSilverBalance);
                Assert.AreEqual(1, supply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(800, ctrl.CampHaven.Reputation.GetPoints(RpgWorldMapId.RedSaltHarbor));

                ctrl.Shutdown();
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.RedSaltHarbor,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                Assert.AreEqual(0, ctrl.CampHaven.Reputation.GetPoints(RpgWorldMapId.RedSaltHarbor));
                Assert.AreEqual(0, ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void PlayModeController_InvalidReinitializePreservesLiveSessionAndMenus()
        {
            var hostGo = new GameObject("MapControllerInitGuardTest");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var boot = ctrl.Bootstrapper;
                var menu = ctrl.MenuRouter;
                var slots = ctrl.SaveSlotManager;
                var liveHost = boot.Driver.Facade.Session.Host;
                Assert.IsTrue(liveHost.TryPlaceAtWalkableTile(new Vector2Int(680, 640)));
                Assert.IsTrue(liveHost.TryTriggerNearbyDangerEncounter(out string dangerId));
                string saved = boot.ExportSaveJson();
                int children = hostGo.transform.childCount;

                Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                    ctrl.Initialize(overrideMap: (RpgWorldMapId)999,
                        overrideTileSlices: new Sprite[] { null }));
                Assert.IsTrue(ctrl.IsInitialized);
                Assert.AreSame(boot, ctrl.Bootstrapper);
                Assert.AreSame(menu, ctrl.MenuRouter);
                Assert.AreSame(slots, ctrl.SaveSlotManager);
                Assert.AreSame(liveHost, ctrl.Bootstrapper.Driver.Facade.Session.Host);
                Assert.AreEqual(dangerId, liveHost.Bridge.ActiveEncounterMarkerId);
                Assert.AreEqual(children, hostGo.transform.childCount);
                Assert.AreEqual(saved, boot.ExportSaveJson());
                Assert.IsTrue(ctrl.TryResolveActiveDangerVictory(true, out _, out _));
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void PlayModeController_ResolveActiveDangerVictory_CreditsSilverReputationAndBanner()
        {
            var hostGo = new GameObject("MapDangerVictoryTestHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                // Without an active danger encounter, resolving returns false cleanly.
                Assert.IsFalse(ctrl.TryResolveActiveDangerVictory(true, out _, out _));

                // Trigger DangerZone sw.sunken-drain at (680, 640) via bridge and resolve with Lock-Break.
                RpgWorldOrkExplorationBridge bridge = ctrl.Bootstrapper.Driver.Facade.Session.Host.Bridge;
                Assert.IsTrue(bridge.TryTriggerDangerZoneEncounter("sw.sunken-drain", new Vector2(680f, 640f)));
                Assert.IsTrue(ctrl.TryResolveActiveDangerVictory(
                    lockBreakAchieved: true,
                    out RpgDangerZoneEncounterResult encounter,
                    out RpgMapDangerVictoryReward reward));

                Assert.AreEqual("sw.sunken-drain", encounter.MarkerId);
                Assert.IsTrue(encounter.LockBreakBonus);
                Assert.Greater(reward.SaltSilverReward, 0);
                Assert.Greater(reward.ReputationGain, 0);
                Assert.AreEqual(reward.SaltSilverReward, ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(reward.ReputationGain, ctrl.CampHaven.Reputation.GetPoints(RpgWorldMapId.EchoWell));
                Assert.IsTrue(ctrl.LastDangerVictoryBannerZh.Contains("破锁精通"));

                // Production entry omits explicit store delegates; first clear and loot must still persist.
                string clearKey = RpgMapDangerVictoryRewardService.FirstClearKey(encounter.MarkerId);
                Assert.IsTrue(reward.IsFirstClear);
                Assert.AreEqual(1, ctrl.Bootstrapper.Store[clearKey]);
                Assert.AreEqual(1, reward.BonusSupplyQuantity);
                Assert.IsNotEmpty(reward.BonusSupplyId);
                Assert.AreEqual(reward.BonusSupplyQuantity,
                    ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount(reward.BonusSupplyId));

                string saved = ctrl.Bootstrapper.ExportSaveJson();
                using (var restored = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    Assert.IsTrue(restored.TryImportSaveJson(saved, out string error), error);
                    Assert.AreEqual(1, restored.Store[clearKey]);
                    Assert.AreEqual(reward.BonusSupplyQuantity,
                        restored.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount(reward.BonusSupplyId));
                    var preview = RpgMapDangerVictoryRewardService.PreviewVictoryReward(
                        RpgWorldMapId.EchoWell, encounter.MarkerId, false,
                        key => restored.Store.TryGetValue(key, out int value) ? value : 0);
                    Assert.IsFalse(preview.IsFirstClear);
                    Assert.AreEqual(0, preview.BonusSupplyQuantity);
                }

                // Duplicate resolution is rejected cleanly.
                Assert.IsFalse(ctrl.TryResolveActiveDangerVictory(true, out _, out _));
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [UnityTest]
        public IEnumerator PlayModeController_SupplyHotbarReservesSeparateHudRowAndCapturesEvidence()
        {
            yield return new EnterPlayMode(expectDomainReload: true);
            var hostGo = new GameObject("MapSupplyHudLayoutEvidence");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var ui = hostGo.transform.Find("MapPlayModeUiRoot");
                var supply = ui.Find("MapFieldSupplyHotbarHud/SupplyHotbarPanel") as RectTransform;
                var recon = ui.Find("MapReconPulseHudBar/ReconPulsePanel") as RectTransform;
                var weather = ui.Find("MapWeatherAdvisoryHudBadge/WeatherAdvisoryCard") as RectTransform;
                Assert.IsNotNull(supply);
                Assert.IsNotNull(recon);
                Assert.IsNotNull(weather);
                foreach (var panel in new[] { supply, recon, weather })
                    AssertSkinDecoration(panel, RpgLiveUiArtSkinOverhaul.PanelFrameName);
                AssertSkinDecoration(supply.Find("SupplySlot_lamp_oil"), RpgLiveUiArtSkinOverhaul.ButtonRimName);
                AssertSkinDecoration(recon.Find("PulseScanButton"), RpgLiveUiArtSkinOverhaul.ButtonRimName);
                var status = ctrl.Bootstrapper.Driver.transform.Find("MapStatusOverlayHud");
                Assert.That(status, Is.Not.Null);
                AssertSkinDecoration(status.Find("ToastBannerPanel"), RpgLiveUiArtSkinOverhaul.PanelFrameName);
                ctrl.LayoutBottomHudForViewportAspect(16f / 9f);
                Assert.AreEqual(0f, supply.anchorMin.y);
                Assert.AreEqual(0f, supply.pivot.y);
                Assert.GreaterOrEqual(supply.anchoredPosition.y,
                    Mathf.Max(recon.anchoredPosition.y + recon.sizeDelta.y,
                        weather.anchoredPosition.y + weather.sizeDelta.y) + 8f);
                var shop = ctrl.Bootstrapper.Driver.Facade.BountyAndSupply;
                shop.AddSaltSilver(100);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 2));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedSupplySlotIndex = 3 }, 0.1f);
                Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));
                Font expectedFont = Resources.Load<Font>("Fonts/RpgCjk");
                Assert.IsNotNull(expectedFont, "The pinned OFL font must be imported.");
                foreach (var label in supply.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                {
                    Assert.AreSame(expectedFont, label.font);
                    Assert.GreaterOrEqual(label.fontSize, 14);
                    foreach (char glyph in label.text)
                    {
                        if (!char.IsWhiteSpace(glyph))
                            Assert.IsTrue(label.font.HasCharacter(glyph), "Missing hotbar glyph: " + glyph);
                    }
                }
                yield return null;
                Canvas.ForceUpdateCanvases();
                RpgFrameCapture.CaptureStoryCanvas(supply.GetComponentInParent<Canvas>(),
                    "map-live-supply-hotbar-active");

                // The real Atlas hotkey and actual Runtime EventSystem must
                // move away from the outside dock without selecting an action.
                var events = UnityEngine.EventSystems.EventSystem.current;
                Assert.That(events, Is.Not.Null);
                var openButton = Array.Find(ui.GetComponentsInChildren<UnityEngine.UI.Button>(true),
                    action => action.name == "DockBtn_WorldAtlas");
                Assert.That(openButton, Is.Not.Null);
                AssertSkinDecoration(openButton.transform, RpgLiveUiArtSkinOverhaul.ButtonRimName);
                events.SetSelectedGameObject(openButton.gameObject);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(openButton.gameObject));
                var facade = ctrl.Bootstrapper.Driver.Facade;
                float minutes = facade.Atmosphere.TimeOfDayMinutes;
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = RpgMapModalKind.WorldAtlas }, 0f);
                var atlas = ctrl.MenuRouter.AtlasPanel;
                Assert.That(atlas.IsVisible, Is.True);
                GameObject first = events.currentSelectedGameObject;
                Assert.That(first, Is.Not.Null);
                Assert.That(first.name, Is.EqualTo("TravelButton"));
                Assert.That(first.GetComponent<UnityEngine.UI.Button>().IsInteractable(), Is.True);
                AssertSkinDecoration(first.transform, RpgLiveUiArtSkinOverhaul.ButtonRimName);
                string route = first.transform.parent.name;

                atlas.Refresh();
                GameObject rebuilt = events.currentSelectedGameObject;
                Assert.That(rebuilt, Is.Not.Null);
                Assert.That(rebuilt, Is.Not.SameAs(first));
                Assert.That(rebuilt.transform.parent.name, Is.EqualTo(route));
                Assert.That(rebuilt.GetComponent<UnityEngine.UI.Button>().IsInteractable(), Is.True);
                AssertSkinDecoration(rebuilt.transform, RpgLiveUiArtSkinOverhaul.ButtonRimName);
                RpgFrameCapture.CaptureStoryCanvas(rebuilt.GetComponentInParent<Canvas>(),
                    "map-world-atlas-first-frame-skin");
                Assert.That(facade.CurrentMapId, Is.EqualTo(RpgWorldMapId.EchoWell));
                Assert.That(facade.Atmosphere.TimeOfDayMinutes, Is.EqualTo(minutes));
                Assert.That(atlas.LastCampSaveJson, Is.Empty);

                ctrl.ProcessInputFrame(new RpgMapInputFrame { CloseModalPressed = true }, 0f);
                Assert.That(atlas.IsVisible, Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(openButton.gameObject));

                ctrl.ProcessInputFrame(new RpgMapInputFrame
                    { RequestedModalToggle = RpgMapModalKind.FastTravelBeacons }, 0f);
                Assert.That(ctrl.MenuRouter.BeaconWarpPanel.IsVisible, Is.True);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var beaconCanvas = ui.Find("MapFastTravelBeaconHudPanel").GetComponent<Canvas>();
                var close = (RectTransform)beaconCanvas.transform.Find("BeaconWarpModalBox/CloseBeaconPanelButton");
                var screenPoint = RectTransformUtility.WorldToScreenPoint(null,
                    close.TransformPoint(close.rect.center));
                var pointer = new UnityEngine.EventSystems.PointerEventData(events)
                {
                    position = screenPoint,
                    button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
                };
                var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                events.RaycastAll(pointer, hits);
                var beaconHit = hits.Find(hit => hit.module.gameObject == beaconCanvas.gameObject);
                Assert.That(beaconHit.gameObject, Is.Not.Null, "The live beacon canvas must receive the pointer.");
                Assert.That(beaconHit.gameObject.transform.IsChildOf(close), Is.True,
                    "The actual pointer hit must fall on the close button or its label.");
                UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(beaconHit.gameObject, pointer,
                    UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                Assert.That(ctrl.MenuRouter.BeaconWarpPanel.IsVisible, Is.False);
                Assert.That(ctrl.MenuRouter.ActiveModal, Is.EqualTo(RpgMapModalKind.None));
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.Destroy(hostGo);
            }
            yield return null;
            yield return new ExitPlayMode();
        }

        [Test]
        public void PlayModeController_SupplyHotbarConsumesPersistedStockAndBuildsExpeditionDigest()
        {
            var hostGo = new GameObject("MapSupplyHotbarDigestTestHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                // This journey asserts Chinese HUD copy; do not inherit another test's locale.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                var shop = ctrl.Bootstrapper.Driver.Facade.BountyAndSupply;
                shop.AddSaltSilver(100);
                // Slot 3 is lamp_oil (22 Salt-Silver).
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 1));
                Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));

                var button = hostGo.transform.Find(
                    "MapPlayModeUiRoot/MapFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_lamp_oil")
                    .GetComponent<UnityEngine.UI.Button>();
                ctrl.SupplyHotbarHud.Refresh(0f);
                Assert.IsTrue(button.IsInteractable());

                // Modal open blocks hotbar consumption from both hardware and UGUI.
                ctrl.ProcessInputFrame(new RpgMapInputFrame
                {
                    RequestedModalToggle = RpgMapModalKind.WorldAtlas,
                    RequestedSupplySlotIndex = 3
                }, 0.1f);
                Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));

                Assert.IsFalse(button.IsInteractable());
                button.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(
                    UnityEngine.EventSystems.EventSystem.current)
                {
                    button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
                });
                Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));

                // Dismissing modal does not leak hotbar consumption in the same frame.
                ctrl.ProcessInputFrame(new RpgMapInputFrame
                {
                    CloseModalPressed = true,
                    RequestedSupplySlotIndex = 3
                }, 0.1f);
                Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));

                Assert.IsFalse(button.IsInteractable());
                ctrl.ProcessInputFrame(default, 0.1f);
                Assert.IsTrue(button.IsInteractable());

                // Next open-world frame consumes lamp_oil from shared persisted store and activates buff.
                ctrl.ProcessInputFrame(new RpgMapInputFrame
                {
                    RequestedSupplySlotIndex = 3
                }, 0.1f);
                Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"));
                Assert.IsTrue(ctrl.SupplyHotbarHud.ActiveBuffsText.Contains("灯油照明"));

                RpgMapExpeditionDigest digest = ctrl.BuildExpeditionDigest();
                Assert.AreEqual(RpgWorldMapId.EchoWell, digest.MapId);
                Assert.AreEqual(78, digest.SaltSilverBalance);
                Assert.IsTrue(digest.FormattedDigestZh.Contains("灯油照明"));
            }
            finally
            {
                ctrl.Shutdown();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        private sealed class WriteBlockedSaveStorage : IRpgMapSaveSlotStorage
        {
            public bool TryRead(string key, out string payload)
            {
                payload = null;
                return false;
            }
            public void Write(string key, string payload) => throw new System.IO.IOException("Write blocked.");
            public void Delete(string key) { }
        }

        [Test]
        public void QuickSaveFailureIsVisibleAndDoesNotClaimAStoredCheckpoint()
        {
            var root = new GameObject("Map quick save failure");
            var ctrl = root.AddComponent<RpgMapPlayModeController>();
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                ctrl.Initialize(overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new WriteBlockedSaveStorage(), overrideTileSlices: new Sprite[] { null });
                ctrl.ProcessInputFrame(new RpgMapInputFrame { QuickAutoSavePressed = true }, 0f);
                Assert.That(ctrl.SaveSlotManager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied, Is.False);
                var notice = GameObject.Find("Map quick save notice");
                Assert.That(notice, Is.Not.Null);
                Assert.That(notice.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("Quick save failed. Try again."));
                RpgFrameCapture.CaptureStoryCanvas(notice.GetComponent<Canvas>(), "world-map-quick-save-failed");
            }
            finally
            {
                ctrl.Shutdown();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PlayModeController_DrivesAll9ModalsOverviewReconPulseQuickAutoSaveAndDisposesWithZeroLeak()
        {
            var hostGo = new GameObject("MapPlayModeControllerTestHost");
            RpgMapPlayModeController ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                ctrl.ProcessInputFrame(new RpgMapInputFrame
                {
                    RequestedModalToggle = RpgMapModalKind.ExpeditionMilestones
                }, 0.05f);
                ctrl.Shutdown();

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var storage = new RpgMapInMemorySaveSlotStorage();
                DateTime fixedUtc = new DateTime(2026, 11, 23, 19, 10, 0, DateTimeKind.Utc);
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: storage,
                    utcNowProvider: () => fixedUtc,
                    overrideTileSlices: new Sprite[] { null });

                Assert.IsTrue(ctrl.IsInitialized);
                Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal);
                Assert.IsNotNull(ctrl.ReconPulseHud);
                Assert.IsNotNull(ctrl.WeatherAdvisoryHud);
                Assert.IsNotNull(ctrl.SupplyHotbarHud);

                // Weather advisory HUD badge updates live on atmosphere change.
                ctrl.Bootstrapper.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.GaleStorm);
                ctrl.ProcessInputFrame(new RpgMapInputFrame(), 0.05f);
                Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, ctrl.WeatherAdvisoryHud.LastRiskLevel);
                Assert.IsTrue(ctrl.WeatherAdvisoryHud.LastRecommendCampfireRest);

                // Toggle overview map when no modal is open.
                ctrl.ProcessInputFrame(new RpgMapInputFrame { ToggleOverviewMapPressed = true }, 0.05f);
                Assert.IsTrue(ctrl.Bootstrapper.Driver.Facade.Session.MinimapHud.IsOverviewMode);

                // Open ExpeditionMilestones modal -> movement and recon pulse are blocked.
                ctrl.ProcessInputFrame(new RpgMapInputFrame
                {
                    RequestedModalToggle = RpgMapModalKind.ExpeditionMilestones
                }, 0.05f);
                Assert.AreEqual(RpgMapModalKind.ExpeditionMilestones, ctrl.MenuRouter.ActiveModal);

                Vector2 posWhileOpen = ctrl.Bootstrapper.Driver.Facade.Session.Host.PlayerPosition;
                ctrl.ProcessInputFrame(new RpgMapInputFrame
                {
                    Move = Vector2.right,
                    Sprint = true,
                    InteractPressed = true,
                    ReconPulsePressed = true
                }, 0.4f);
                Assert.AreEqual(posWhileOpen, ctrl.Bootstrapper.Driver.Facade.Session.Host.PlayerPosition);
                Assert.AreEqual(0, ctrl.ReconPulseHud.LastPingCount);

                // Esc dismisses the modal, but the same input frame must not
                // move the party, interact with the world, toggle overview, or pulse recon.
                int interactionCount = ctrl.Bootstrapper.Driver.Facade.ActivityDirector.InteractionCount;
                bool overviewBeforeClose = ctrl.Bootstrapper.Driver.Facade.Session.MinimapHud.IsOverviewMode;
                ctrl.ProcessInputFrame(new RpgMapInputFrame
                {
                    CloseModalPressed = true,
                    Move = Vector2.right,
                    Sprint = true,
                    InteractPressed = true,
                    ToggleOverviewMapPressed = true,
                    ReconPulsePressed = true
                }, 0.5f);
                Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal);
                Assert.AreEqual(posWhileOpen, ctrl.Bootstrapper.Driver.Facade.Session.Host.PlayerPosition,
                    "Closing a modal must not move the party until the next input frame.");
                Assert.AreEqual(interactionCount, ctrl.Bootstrapper.Driver.Facade.ActivityDirector.InteractionCount,
                    "Closing a modal must not activate a world object in the same input frame.");
                Assert.AreEqual(overviewBeforeClose,
                    ctrl.Bootstrapper.Driver.Facade.Session.MinimapHud.IsOverviewMode,
                    "The overview shortcut must not leak through an exiting modal.");
                Assert.AreEqual(0, ctrl.ReconPulseHud.LastPingCount,
                    "The recon pulse shortcut must not leak through an exiting modal.");

                // On the next open-world frame, ReconPulsePressed triggers the scan cleanly.
                ctrl.ProcessInputFrame(new RpgMapInputFrame { ReconPulsePressed = true }, 0.1f);
                Assert.Greater(ctrl.ReconPulseHud.LastPingCount, 0);
                Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable);

                // Quick auto-save writes AutoSave slot cleanly.
                ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.AddSaltSilver(75);
                ctrl.ProcessInputFrame(new RpgMapInputFrame
                {
                    QuickAutoSavePressed = true
                }, 0.05f);

                Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal);
                Assert.IsTrue(ctrl.LastAutoSaveStatusZh.Contains("自动存档成功"));
                RpgMapSaveSlotSummary autoSlot = ctrl.SaveSlotManager.InspectSlot(RpgMapSaveSlotId.AutoSave);
                Assert.IsTrue(autoSlot.IsOccupied && !autoSlot.IsCorrupted);
                Assert.AreEqual(75, autoSlot.SaltSilverBalance);
                var notice = GameObject.Find("Map quick save notice");
                Assert.That(notice, Is.Not.Null, "F5 should acknowledge the checkpoint without opening a menu.");
                Canvas.ForceUpdateCanvases();
                var noticeCorners = new Vector3[4];
                notice.GetComponentInChildren<UnityEngine.UI.Image>().rectTransform.GetWorldCorners(noticeCorners);
                foreach (string hudName in new[] { "ReconPulsePanel", "WeatherAdvisoryCard", "SupplyHotbarPanel" })
                {
                    var neighbour = GameObject.Find(hudName)?.GetComponent<RectTransform>();
                    Assert.That(neighbour, Is.Not.Null, hudName);
                    var corners = new Vector3[4];
                    neighbour.GetWorldCorners(corners);
                    bool separated = noticeCorners[0].x >= corners[2].x ||
                        noticeCorners[2].x <= corners[0].x ||
                        noticeCorners[0].y >= corners[2].y ||
                        noticeCorners[2].y <= corners[0].y;
                    Assert.That(separated, Is.True, "The save notice must not cover " + hudName);
                }
                string savedLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    ctrl.ProcessInputFrame(default, 0f);
                    Assert.That(notice.GetComponentInChildren<UnityEngine.UI.Text>().text, Is.EqualTo("Quick save complete"));
                    RpgFrameCapture.CaptureStoryCanvas(notice.GetComponent<Canvas>(), "world-map-quick-save-confirmed");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    ctrl.ProcessInputFrame(default, 0f);
                    Assert.That(notice.GetComponentInChildren<UnityEngine.UI.Text>().text, Is.EqualTo("已完成快速存档"));
                }
                finally { RpgUiLocalization.SetLanguage(savedLanguage); }
                ctrl.ProcessInputFrame(default, 3.1f);
                Assert.That(notice.activeSelf, Is.False, "The acknowledgement clears without another key press.");

                ctrl.Shutdown();
                Assert.IsFalse(ctrl.IsInitialized);
                Assert.AreEqual(0, hostGo.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }
    }
}
