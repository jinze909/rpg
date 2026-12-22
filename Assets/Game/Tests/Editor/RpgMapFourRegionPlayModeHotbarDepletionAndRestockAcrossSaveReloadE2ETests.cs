using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionPlayModeHotbarDepletionAndRestockAcrossSaveReloadE2ETests
    {
        [Test]
        public void AllFourRegions_ComposedHotbarPreservesChineseFontAndSizeThroughConsumptionAndReload()
        {
            var font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var host = new GameObject("ComposedHotbarReadable_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    ctrl.Initialize(overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });
                    var boot = ctrl.Bootstrapper;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(200);
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 1));
                    ctrl.SupplyHotbarHud.Refresh(0f);
                    ctrl.LayoutBottomHudForViewportAspect(16f / 9f);
                    var panel = host.transform.Find(
                        "MapPlayModeUiRoot/MapFieldSupplyHotbarHud/SupplyHotbarPanel");
                    Assert.IsNotNull(panel);
                    var rect = panel.GetComponent<RectTransform>();
                    Assert.AreEqual(new Vector2(680f, 136f), rect.sizeDelta);
                    Assert.AreEqual(new Vector2(0f, 142f), rect.anchoredPosition);
                    var canvas = panel.GetComponentInParent<Canvas>();
                    Assert.IsNotNull(canvas);
                    Assert.IsNotNull(canvas.GetComponent<GraphicRaycaster>());
                    AssertComposedHotbarTypography(panel, font);
                    Assert.IsTrue(ctrl.SaveSlotManager.TrySaveSlot(boot,
                        RpgMapSaveSlotId.Slot1, out _, out string saveError), saveError);
                    RpgFrameCapture.CaptureStoryCanvas(canvas,
                        "map-composed-hotbar-" + spec.MapId + "-stocked-zh");
                    var button = panel.Find("SupplySlot_lamp_oil").GetComponent<Button>();
                    Assert.IsTrue(button.IsInteractable());
                    button.onClick.Invoke();
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"));
                    StringAssert.Contains(
                                RpgUiLocalization.Language == RpgUiLocalization.Chinese
                                    ? "灯油照明" : "Oil", ctrl.SupplyHotbarHud.ActiveBuffsText);
                    AssertComposedHotbarTypography(panel, font);
                    RpgFrameCapture.CaptureStoryCanvas(canvas,
                        "map-composed-hotbar-" + spec.MapId + "-active-buff-zh");
                    Assert.IsTrue(ctrl.SaveSlotManager.TryLoadSlot(boot,
                        RpgMapSaveSlotId.Slot1, out _, out string loadError), loadError);
                    ctrl.ProcessInputFrame(new RpgMapInputFrame(), 0.05f);
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                    AssertComposedHotbarTypography(panel, font);
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }

        [Test]
        public void BottomHudFitsAroundGrowingReconAcrossScreenShapes()
        {
            var host = new GameObject("Responsive lower world HUD");
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(overrideMap: RpgWorldMapId.RedSaltHarbor,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                var rects = host.GetComponentsInChildren<RectTransform>(true);
                RectTransform supply = rects.Single(rect => rect.name == "SupplyHotbarPanel");
                RectTransform recon = rects.Single(rect => rect.name == "ReconPulsePanel");
                RectTransform weather = rects.Single(rect => rect.name == "WeatherAdvisoryCard");
                RectTransform saveNotice = rects.Single(rect => rect.name == "Map quick save notice backing");
                RectTransform toast = ctrl.Bootstrapper.Driver.GetComponentsInChildren<RectTransform>(true)
                    .Single(rect => rect.name == "ToastBannerPanel");
                var panels = new[] { recon, supply, weather };
                foreach (var panel in panels)
                    RpgMapPlayModeControllerTests.AssertSkinDecoration(panel, RpgLiveUiArtSkinOverhaul.PanelFrameName);
                RpgMapPlayModeControllerTests.AssertSkinDecoration(supply.Find("SupplySlot_lamp_oil"),
                    RpgLiveUiArtSkinOverhaul.ButtonRimName);
                RpgMapPlayModeControllerTests.AssertSkinDecoration(recon.Find("PulseScanButton"),
                    RpgLiveUiArtSkinOverhaul.ButtonRimName);

                var shop = ctrl.Bootstrapper.Driver.Facade.BountyAndSupply;
                shop.AddSaltSilver(100);
                Assert.That(shop.TryPurchaseSupply("lamp_oil", 1), Is.EqualTo(RpgCampSupplyPurchaseStatus.Succeeded));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { ReconPulsePressed = true }, 0.25f);
                Assert.That(ctrl.ReconPulseHud.LastPingCount, Is.GreaterThan(0));
                // A wrapped result can exceed the short empty card. Exercise
                // the composition with a tall card independently of locale.
                recon.sizeDelta = new Vector2(recon.sizeDelta.x, 184f);

                foreach (var screen in new[] {
                    (Width: 1280, Height: 720, Name: "16x9", Wide: false),
                    (Width: 1024, Height: 768, Name: "4x3", Wide: false),
                    (Width: 1280, Height: 800, Name: "16x10", Wide: false),
                    (Width: 1680, Height: 720, Name: "21x9", Wide: true),
                    (Width: 2560, Height: 720, Name: "32x9", Wide: true),
                    (Width: 320, Height: 800, Name: "portrait", Wide: false),
                    (Width: 1280, Height: 720, Name: "restore-16x9", Wide: false) })
                {
                    float scale = Mathf.Min(screen.Width / 1280f, screen.Height / 720f);
                    var logicalSize = new Vector2(screen.Width / scale, screen.Height / scale);
                    ctrl.LayoutBottomHudForViewportAspect(screen.Width / (float)screen.Height);
                    Rect supplyBounds = AnchorBounds(supply, logicalSize);
                    Rect reconBounds = AnchorBounds(recon, logicalSize);
                    Rect weatherBounds = AnchorBounds(weather, logicalSize);
                    foreach (RectTransform panel in panels)
                    {
                        Rect bounds = AnchorBounds(panel, logicalSize);
                        Assert.That(bounds.xMin >= 0 && bounds.yMin >= 0 &&
                            bounds.xMax <= logicalSize.x && bounds.yMax <= logicalSize.y,
                            screen.Name + " clipped " + panel.name);
                    }
                    Assert.That(supplyBounds.Overlaps(reconBounds) || supplyBounds.Overlaps(weatherBounds),
                        Is.False, screen.Name + " overlapped live controls");
                    Assert.That(supplyBounds.Overlaps(AnchorBounds(saveNotice, logicalSize)), Is.False,
                        screen.Name + " overlapped the save notification");
                    Assert.That(supplyBounds.Overlaps(AnchorBounds(toast, logicalSize)), Is.False,
                        screen.Name + " overlapped the toast");
                    if (screen.Name == "portrait")
                    {
                        Assert.That(reconBounds.yMax + 8f, Is.LessThanOrEqualTo(weatherBounds.yMin));
                        Assert.That(weatherBounds.yMax + 8f, Is.LessThanOrEqualTo(supplyBounds.yMin));
                        Assert.That(supplyBounds.yMax + 8f,
                            Is.LessThanOrEqualTo(AnchorBounds(toast, logicalSize).yMin));
                        Assert.That(AnchorBounds(toast, logicalSize).yMax,
                            Is.LessThanOrEqualTo(AnchorBounds(saveNotice, logicalSize).yMin));
                        foreach (UnityEngine.UI.Text label in recon.GetComponentsInChildren<UnityEngine.UI.Text>())
                            Assert.That(label.fontSize * scale, Is.GreaterThanOrEqualTo(11f), label.name);
                        foreach (UnityEngine.UI.Text label in weather.GetComponentsInChildren<UnityEngine.UI.Text>())
                            Assert.That(label.fontSize * scale, Is.GreaterThanOrEqualTo(12f), label.name);
                        Assert.That(reconBounds.width, Is.EqualTo(1120f));
                        Canvas.ForceUpdateCanvases();
                        var pings = recon.GetComponentsInChildren<UnityEngine.UI.Text>().Single(label => label.name == "PingsLabel");
                        Assert.That(pings.text, Is.Not.Empty);
                        Assert.That(pings.rectTransform.rect.height,
                            Is.GreaterThanOrEqualTo(pings.preferredHeight - 0.5f),
                            "The actual captured scan rows must all fit in the portrait card.");
                    }
                    else
                    {
                        Assert.That(reconBounds.width, Is.EqualTo(460f));
                        var reconLabels = recon.GetComponentsInChildren<UnityEngine.UI.Text>();
                        Assert.That(reconLabels.Single(label => label.name == "PingsLabel").fontSize, Is.EqualTo(16));
                        Assert.That(reconLabels.Single(label => label.name == "BannerLabel").fontSize, Is.EqualTo(14));
                        Assert.That(weatherBounds.width, Is.EqualTo(440f));
                        Assert.That(weatherBounds.yMin, Is.EqualTo(16f));
                        foreach (UnityEngine.UI.Text label in weather.GetComponentsInChildren<UnityEngine.UI.Text>())
                            Assert.That(label.fontSize, Is.EqualTo(14), label.name);
                    }
                    if (screen.Wide)
                        Assert.That(supplyBounds.yMin, Is.EqualTo(reconBounds.yMin).Within(0.01f), screen.Name);
                    else
                        Assert.That(supplyBounds.yMin, Is.GreaterThanOrEqualTo(reconBounds.yMax + 8f), screen.Name);

                    if (screen.Name == "4x3" || screen.Name == "21x9" || screen.Name == "portrait")
                        CaptureLowerHud(panels, screen.Name, screen.Width, screen.Height, scale);
                }

                // Exercise the longer advisory and risk labels, not only the default
                // clear-weather sample. Use the same native-size camera evidence.
                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    var atmosphere = ctrl.Bootstrapper.Driver.Facade.Atmosphere;
                    foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(language);
                        foreach (var kind in new[] { RpgMapWeatherKind.GaleStorm, RpgMapWeatherKind.MistFog })
                        {
                            atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, kind);
                            ctrl.ProcessInputFrame(new RpgMapInputFrame(), 0.25f);
                            ctrl.LayoutBottomHudForViewportAspect(320f / 800f);
                            CaptureLowerHud(panels, "portrait-weather-" + language + "-" + kind, 320, 800, 0.25f);
                        }
                    }
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previousLanguage);
                }
            }
            finally
            {
                ctrl.Shutdown();
                Object.DestroyImmediate(host);
            }
        }

        private static Rect AnchorBounds(RectTransform panel, Vector2 canvasSize)
        {
            Assert.That(panel.anchorMin, Is.EqualTo(panel.anchorMax), panel.name);
            Vector2 corner = Vector2.Scale(panel.anchorMin, canvasSize) + panel.anchoredPosition -
                Vector2.Scale(panel.pivot, panel.sizeDelta);
            return new Rect(corner, panel.sizeDelta);
        }

        private static void CaptureLowerHud(RectTransform[] panels, string shape,
            int width, int height, float scale)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var cameraHost = new GameObject("Lower HUD evidence camera");
            var camera = cameraHost.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(23, 31, 39, 255);
            camera.transform.position = new Vector3(10000f, 10000f, -10f);
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
            RenderTexture previous = RenderTexture.active;
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            var canvases = panels.Select(panel => panel.GetComponentInParent<Canvas>()).ToArray();
            var scalers = canvases.Select(canvas => canvas.GetComponent<CanvasScaler>()).ToArray();
            var original = canvases.Select((canvas, i) => (canvas.renderMode, canvas.worldCamera,
                canvas.planeDistance, canvas.scaleFactor, scalerEnabled: scalers[i].enabled)).ToArray();
            try
            {
                camera.targetTexture = target;
                for (int i = 0; i < canvases.Length; i++)
                {
                    scalers[i].enabled = false;
                    canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                    canvases[i].worldCamera = camera;
                    canvases[i].planeDistance = 1f;
                    canvases[i].scaleFactor = scale;
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                if (width == 320 && height == 800)
                {
                    var weather = panels.Single(panel => panel.name == "WeatherAdvisoryCard");
                    foreach (var label in weather.GetComponentsInChildren<Text>())
                    {
                        Assert.That(label.fontSize * scale, Is.GreaterThanOrEqualTo(12f), label.name);
                        Assert.That(label.text, Is.Not.Empty, label.name);
                        Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height + 1f),
                            label.name + ": " + label.text);
                        var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                        settings.verticalOverflow = VerticalWrapMode.Overflow;
                        using (var unclipped = new TextGenerator())
                        {
                            Assert.IsTrue(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), label.name);
                            Assert.Greater(label.cachedTextGenerator.characterCountVisible, 0, label.name);
                            Assert.AreEqual(unclipped.characterCountVisible, label.cachedTextGenerator.characterCountVisible,
                                label.name + " clipped: " + label.text);
                        }
                    }
                }
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                Assert.That(frame.GetPixels32().Where((_, i) => i % 173 == 0)
                    .Distinct().Take(12).Count(), Is.EqualTo(12), "The actual HUD must render.");
                const string folder = "artifacts/p0/story";
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, "map-bottom-hud-" + shape + ".png"), frame.EncodeToPNG());
            }
            finally
            {
                for (int i = 0; i < canvases.Length; i++)
                {
                    canvases[i].renderMode = original[i].renderMode;
                    canvases[i].worldCamera = original[i].worldCamera;
                    canvases[i].planeDistance = original[i].planeDistance;
                    canvases[i].scaleFactor = original[i].scaleFactor;
                    scalers[i].enabled = original[i].scalerEnabled;
                }
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(frame);
                Object.DestroyImmediate(cameraHost);
            }
        }

        private static void AssertComposedHotbarTypography(Transform panel, Font font)
        {
            var labels = panel.GetComponentsInChildren<Text>(true);
            Assert.AreEqual(8, labels.Length);
            foreach (var label in labels)
            {
                Assert.AreSame(font, label.font, label.name);
                Assert.AreEqual(label.name == "Label" ? 16 : 18, label.fontSize, label.name);
                if (label.name == "Label")
                    StringAssert.Contains("\n×", label.text);
            }
        }

        [Test]
        public void AllFourRegions_DepleteSupplyViaUguiButton_RejectEmptyClick_RestockAndVerifyCrossRegionSaveReload()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId nextMap = specs[(i + 1) % specs.Count].MapId;

                var host = new GameObject("FourRegionHotbarDepletionRestock_" + startMap);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: startMap,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var manager = ctrl.SaveSlotManager;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(500);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 1),
                        startMap.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 1),
                        startMap.ToString());
                    int baselineSilver = shop.SaltSilverBalance;
                    ctrl.SupplyHotbarHud.Refresh(0f);

                    var flareBtn = host.transform.Find(
                        "MapPlayModeUiRoot/MapFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_flare")
                        .GetComponent<Button>();
                    var lampOilBtn = host.transform.Find(
                        "MapPlayModeUiRoot/MapFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_lamp_oil")
                        .GetComponent<Button>();
                    Assert.IsNotNull(flareBtn, startMap.ToString());
                    Assert.IsNotNull(lampOilBtn, startMap.ToString());

                    // 1. Save Slot1 baseline (flare=1, lamp_oil=1) on startMap.
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out _, out string err1), err1);

                    // 2. Deplete flare via live UGUI click and verify empty use is rejected cleanly.
                    flareBtn.onClick.Invoke();
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());
                    Assert.IsFalse(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 140f), startMap.ToString());
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("flare"), startMap.ToString());

                    // 3. Capture AutoSave with depleted flare (flare=0, lamp_oil=1) on startMap.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied, startMap.ToString());

                    // 4. Switch to nextMap, restock 2 flares, deplete lamp_oil via live UGUI click, and save Slot2.
                    Assert.IsTrue(boot.SwitchMap(nextMap), startMap + "->" + nextMap);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    var nextShop = boot.Driver.Facade.BountyAndSupply;
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        nextShop.TryPurchaseSupply("flare", 2),
                        nextMap.ToString());
                    ctrl.SupplyHotbarHud.Refresh(0f);
                    lampOilBtn.onClick.Invoke();
                    Assert.AreEqual(2, nextShop.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.AreEqual(0, nextShop.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot2, out _, out string err2), err2);

                    // 5. Reload AutoSave -> startMap, flare=0, lamp_oil=1.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgMapSaveSlotId.AutoSave, out _, out string loadAutoErr), loadAutoErr);
                    ctrl.ProcessInputFrame(new RpgMapInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    // 6. Reload Slot2 -> nextMap, flare=2, lamp_oil=0.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgMapSaveSlotId.Slot2, out _, out string load2Err), load2Err);
                    ctrl.ProcessInputFrame(new RpgMapInputFrame(), 0.05f);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());

                    // 7. Reload Slot1 -> startMap, flare=1, lamp_oil=1.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgMapSaveSlotId.Slot1, out _, out string load1Err), load1Err);
                    ctrl.ProcessInputFrame(new RpgMapInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    ctrl.Shutdown();
                    Assert.AreEqual(0, host.transform.childCount, startMap.ToString());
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
