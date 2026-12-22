using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFieldSupplyHotbarHudTests
    {
        private string _previousLanguage;

        [SetUp]
        public void PinChineseForExistingCopyAssertions()
        {
            _previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
        }

        [TearDown]
        public void RestoreLanguage()
        {
            RpgUiLocalization.SetLanguage(_previousLanguage);
        }

        [Test]
        public void EchoWellLiveHotbarLocaleChangesPreserveStockFocusAndPreview() =>
            CheckLiveHotbarLocaleChanges(RpgWorldMapId.EchoWell);

        [Test]
        public void RedSaltHarborLiveHotbarLocaleChangesPreserveStockFocusAndPreview() =>
            CheckLiveHotbarLocaleChanges(RpgWorldMapId.RedSaltHarbor);

        private void CheckLiveHotbarLocaleChanges(RpgWorldMapId mapId)
        {
            var root = new GameObject("SupplyLocale_" + mapId);
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: mapId,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot,
                    clockSecondsProvider: () => 12f))
                {
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(200);
                    Assert.That(shop.TryPurchaseSupply("lamp_oil", 1),
                        Is.EqualTo(RpgCampSupplyPurchaseStatus.Succeeded));
                    var panel = root.transform.Find("MapFieldSupplyHotbarHud/SupplyHotbarPanel");
                    var labels = panel.GetComponentsInChildren<Button>().Select(
                        b => b.GetComponentInChildren<Text>()).ToArray();
                    var oil = panel.Find("SupplySlot_lamp_oil");
                    var focus = oil.GetComponent<EventTrigger>();
                    var oilButton = oil.GetComponent<Button>();
                    var canvas = panel.GetComponentInParent<Canvas>();

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    hud.Refresh(12f);
                    var originalAnchors = labels.Select(x => x.rectTransform.anchorMin).ToArray();
                    Assert.That(labels.Length, Is.EqualTo(6));
                    string[] expected = { "Gauze", "Rations", "Oil", "Cloth", "Flare", "Clamps" };
                    for (int i = 0; i < labels.Length; i++)
                        StringAssert.Contains(expected[i], labels[i].text);
                    StringAssert.Contains("Field supplies", hud.FeedbackText);
                    Assert.That(hud.ActiveBuffsText, Is.EqualTo("Active effects: none"));
                    focus.OnSelect(new BaseEventData(null));
                    StringAssert.Contains("Oil: Wider lantern light for 90s.", hud.FeedbackText);
                    Assert.That(shop.GetOwnedSupplyCount("lamp_oil"), Is.EqualTo(1));

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    hud.Refresh(12f);
                    StringAssert.Contains("灯油", labels[2].text);
                    StringAssert.Contains("提灯照明范围扩大（90 秒）", hud.FeedbackText);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    hud.Refresh(12f);
                    StringAssert.Contains("Oil: Wider lantern light for 90s.", hud.FeedbackText);
                    Assert.That(labels.Select(x => x.rectTransform.anchorMin), Is.EqualTo(originalAnchors));
                    Assert.That(oilButton.IsInteractable(), Is.True);

                    focus.OnDeselect(new BaseEventData(null));
                    StringAssert.Contains("Field supplies", hud.FeedbackText);
                    oilButton.onClick.Invoke();
                    StringAssert.Contains("Used Oil.", hud.FeedbackText);
                    Assert.That(hud.ActiveBuffsText, Is.EqualTo("Active: Oil 90s"));
                    Assert.That(shop.GetOwnedSupplyCount("lamp_oil"), Is.Zero);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    hud.Refresh(12f);
                    StringAssert.Contains("已使用", hud.FeedbackText);
                    StringAssert.Contains("灯油照明", hud.ActiveBuffsText);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    hud.Refresh(12f);
                    StringAssert.Contains("Used Oil.", hud.FeedbackText);
                    Assert.That(hud.ActiveBuffsText, Is.EqualTo("Active: Oil 90s"));
                    Assert.That(oilButton.IsInteractable(), Is.False);
                    Assert.That(hud.ActiveBuffCount, Is.EqualTo(1));
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        hud.LayoutForViewportAspect(320f / 800f);
                        CapturePortraitSupplies(canvas, panel.GetComponentsInChildren<Button>(),
                            "map-field-supply-320x800-" + mapId + "-en-active.png");
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        hud.Refresh(12f);
                        hud.LayoutForViewportAspect(320f / 800f);
                        CapturePortraitSupplies(canvas, panel.GetComponentsInChildren<Button>(),
                            "map-field-supply-320x800-" + mapId + "-zh-active.png");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
        [Test]
        public void AllFourRegions_HotbarOnlySupplyButtonsReceivePointerInput()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                string context = spec.MapId.ToString();
                var host = new GameObject("HotbarPointerTargets_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    ctrl.Initialize(overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });
                    var hudRoot = host.transform.Find("MapPlayModeUiRoot/MapFieldSupplyHotbarHud");
                    Assert.IsNotNull(hudRoot, context);
                    var canvas = hudRoot.GetComponent<Canvas>();
                    Assert.IsNotNull(canvas.GetComponent<GraphicRaycaster>(), context);
                    var panel = hudRoot.Find("SupplyHotbarPanel");
                    Assert.IsNotNull(panel, context);
                    var buttons = panel.GetComponentsInChildren<Button>(true);
                    Assert.AreEqual(6, buttons.Length, context);
                    Assert.AreEqual(8, panel.GetComponentsInChildren<Text>(true).Length, context);
                    foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                    {
                        bool isSlotTarget = graphic is Image && graphic.GetComponent<Button>() != null;
                        Assert.AreEqual(isSlotTarget, graphic.raycastTarget,
                            context + ":" + graphic.name);
                    }

                    var shop = ctrl.Bootstrapper.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(200);
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 1), context);
                    var hud = ctrl.SupplyHotbarHud;
                    hud.Refresh(0f);
                    var button = panel.Find("SupplySlot_lamp_oil").GetComponent<Button>();
                    Assert.IsTrue(button.IsInteractable(), context);
                    Assert.IsTrue(button.GetComponent<Image>().raycastTarget, context);
                    string feedback = hud.FeedbackText;
                    var group = panel.GetComponent<CanvasGroup>();
                    Assert.IsNotNull(group, context);
                    group.interactable = false;
                    group.blocksRaycasts = false;
                    button.onClick.Invoke();
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), context);
                    Assert.AreEqual(feedback, hud.FeedbackText, context);
                    group.interactable = true;
                    group.blocksRaycasts = true;
                    button.onClick.Invoke();
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"), context);
                    Assert.IsFalse(button.IsInteractable(), context);
                    StringAssert.Contains("灯油照明", hud.ActiveBuffsText, context);
                    button.onClick.Invoke();
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"), context);
                }
                finally
                {
                    ctrl.Shutdown();
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }
        }

        [Test]
        public void PortraitSupplyGridKeepsAllSixButtonsReadableAboveReservedBottomRows()
        {
            var host = new GameObject("Portrait field supply grid");
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(), overrideTileSlices: new Sprite[] { null });
                var panel = (RectTransform)host.transform.Find("MapPlayModeUiRoot/MapFieldSupplyHotbarHud/SupplyHotbarPanel");
                Assert.That(panel, Is.Not.Null);
                var buttons = panel.GetComponentsInChildren<Button>(true);
                Assert.That(buttons, Has.Length.EqualTo(6));
                ctrl.SupplyHotbarHud.LayoutForViewportAspect(16f / 9f);
                Vector2 desktop = panel.sizeDelta;
                Vector2 bottomReservation = panel.anchoredPosition;

                // Exercise one stocked slot and five empty ones in the actual
                // render, rather than assuming a fully gray empty grid is readable.
                var shop = ctrl.Bootstrapper.Driver.Facade.BountyAndSupply;
                shop.AddSaltSilver(200);
                Assert.That(shop.TryPurchaseSupply("lamp_oil", 1), Is.EqualTo(RpgCampSupplyPurchaseStatus.Succeeded));
                ctrl.SupplyHotbarHud.Refresh(10f);
                var stockedButton = panel.Find("SupplySlot_lamp_oil").GetComponent<Button>();
                Assert.That(stockedButton.IsInteractable(), Is.True);
                Assert.That(stockedButton.GetComponentInChildren<Text>().text, Does.EndWith("×1"));
                Assert.That(buttons.Count(button => button.IsInteractable()), Is.EqualTo(1));

                // Refresh uses the current Editor window. Adopt the portrait
                // evidence dimensions only after the real inventory is sampled.
                ctrl.SupplyHotbarHud.LayoutForViewportAspect(320f / 800f);
                Assert.That(panel.anchoredPosition, Is.EqualTo(bottomReservation));
                Assert.That(panel.sizeDelta.x / 4f, Is.LessThan(320f));
                for (int i = 0; i < 6; i++)
                {
                    var rect = (RectTransform)buttons[i].transform;
                    Assert.That((rect.anchorMax.x - rect.anchorMin.x) * panel.sizeDelta.x / 4f,
                        Is.GreaterThan(80f), "Physical target width at 320px.");
                    Assert.That(rect.anchorMin.y, Is.EqualTo(i < 3 ? 0.33f : 0.055f));
                    var label = buttons[i].GetComponentInChildren<Text>();
                    Assert.That(label.fontSize / 4f, Is.EqualTo(12f));
                    Assert.That(label.resizeTextMinSize / 4f, Is.EqualTo(11f));
                    Assert.That((rect.anchorMax.y - rect.anchorMin.y) * panel.sizeDelta.y / 4f,
                        Is.GreaterThan(38f), "Keep room for both 11–12px lines and the font's vertical metrics.");
                }
                Assert.That(((RectTransform)buttons[2].transform).anchorMin.x,
                    Is.GreaterThan(((RectTransform)buttons[1].transform).anchorMax.x));
                Assert.That(((RectTransform)buttons[3].transform).anchorMax.y,
                    Is.LessThan(((RectTransform)buttons[0].transform).anchorMin.y));

                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    CapturePortraitSupplies(panel.GetComponentInParent<Canvas>(), buttons);

                ctrl.SupplyHotbarHud.LayoutForViewportAspect(16f / 9f);
                Assert.That(panel.sizeDelta, Is.EqualTo(desktop));
                Assert.That(buttons[0].GetComponentInChildren<Text>().fontSize, Is.EqualTo(16));
                Assert.That(((RectTransform)buttons[5].transform).anchorMin.y, Is.EqualTo(0.04f));
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void CapturePortraitSupplies(Canvas canvas, Button[] buttons,
            string fileName = "map-field-supply-320x800-echo-well.png")
        {
            const int width = 320, height = 800, layer = 31;
            var cameraObject = new GameObject("Field supply evidence camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var scaler = canvas.GetComponent<CanvasScaler>();
            var originalCamera = canvas.worldCamera;
            var originalMode = canvas.renderMode;
            float originalScale = canvas.scaleFactor;
            float originalPlane = canvas.planeDistance;
            bool scalerWasEnabled = scaler.enabled;
            var layers = new Dictionary<GameObject, int>();
            var target = RenderTexture.GetTemporary(width, height, 24);
            var oldActive = RenderTexture.active;
            Texture2D frame = null;
            try
            {
                foreach (var node in canvas.GetComponentsInChildren<Transform>(true))
                {
                    layers.Add(node.gameObject, node.gameObject.layer);
                    node.gameObject.layer = layer;
                }
                camera.enabled = false;
                camera.targetTexture = target;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << layer;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                foreach (var button in buttons)
                {
                    var label = button.GetComponentInChildren<Text>();
                    Assert.That(label.text, Is.Not.Empty, button.name);
                    Vector3[] corners = new Vector3[4];
                    label.rectTransform.GetWorldCorners(corners);
                    Vector3 lower = camera.WorldToViewportPoint(corners[0]);
                    Vector3 upper = camera.WorldToViewportPoint(corners[2]);
                    Assert.That(lower.x, Is.GreaterThanOrEqualTo(0f), button.name);
                    Assert.That(upper.x, Is.LessThanOrEqualTo(1f), button.name);
                    Assert.That(lower.y, Is.GreaterThan(0f), button.name);
                    Assert.That(upper.y, Is.LessThan(1f), button.name);
                    var actual = label.cachedTextGenerator;
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    // The dynamic TextGenerator reports its chosen glyph size
                    // in render-target pixels, already incorporating pixelsPerUnit.
                    int renderedFontPx = actual.fontSizeUsedForBestFit;
                    Assert.That(renderedFontPx, Is.InRange(11, 12), button.name);
                    settings.resizeTextForBestFit = false;
                    // New generation settings start from logical size; invert the
                    // same scale to build an unclipped comparison at the same size.
                    settings.fontSize = Mathf.RoundToInt(renderedFontPx / settings.scaleFactor);
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    using (var unclipped = new TextGenerator())
                    {
                        Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, button.name);
                        Assert.That(actual.characterCountVisible, Is.GreaterThan(0), button.name);
                        Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible), button.name);
                    }
                }

                RenderTexture.active = target;
                frame = new Texture2D(width, height, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                const string directory = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(directory);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory,
                    fileName), frame.EncodeToPNG());
            }
            finally
            {
                foreach (var entry in layers)
                    entry.Key.layer = entry.Value;
                canvas.renderMode = originalMode;
                canvas.worldCamera = originalCamera;
                canvas.planeDistance = originalPlane;
                canvas.scaleFactor = originalScale;
                scaler.enabled = scalerWasEnabled;
                camera.targetTexture = null;
                RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(target);
                if (frame != null)
                    UnityEngine.Object.DestroyImmediate(frame);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void AllFourRegions_HotbarChineseFontCoversSlotFeedbackAndBuffLabels()
        {
            Font chineseFont = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(chineseFont, "The pinned Chinese HUD font must be available.");
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("SupplyChineseFont_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot,
                        clockSecondsProvider: () => 10f))
                    {
                        var shop = boot.Driver.Facade.BountyAndSupply;
                        shop.AddSaltSilver(200);
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                            shop.TryPurchaseSupply("lamp_oil", 1));
                        hud.Refresh(10f);

                        var panel = root.transform.Find("MapFieldSupplyHotbarHud/SupplyHotbarPanel");
                        Assert.IsNotNull(panel);
                        var texts = panel.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                        Assert.AreEqual(8, texts.Length);
                        foreach (var label in texts)
                        {
                            Assert.AreSame(chineseFont, label.font, spec.MapId + ": " + label.name);
                            Assert.GreaterOrEqual(label.fontSize, 16, label.name);
                            if (label.name == "Label")
                                StringAssert.Contains("\n×", label.text, label.transform.parent.name);
                        }
                        Assert.AreEqual(new Vector2(680f, 136f),
                            panel.GetComponent<RectTransform>().sizeDelta);

                        var button = panel.Find("SupplySlot_lamp_oil").GetComponent<UnityEngine.UI.Button>();
                        Assert.IsTrue(button.IsInteractable());
                        var canvas = panel.GetComponentInParent<Canvas>();
                        Assert.IsNotNull(canvas);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-hotbar-" + spec.MapId + "-stocked-zh");
                        button.onClick.Invoke();
                        Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"));
                        StringAssert.Contains("矿灯灯油", hud.FeedbackText);
                        StringAssert.Contains("灯油照明", hud.ActiveBuffsText);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-hotbar-" + spec.MapId + "-active-buff-zh");
                        hud.Refresh(120f);
                        StringAssert.Contains("无", hud.ActiveBuffsText);
                        foreach (var label in texts)
                            Assert.AreSame(chineseFont, label.font, spec.MapId + ": " + label.name);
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
        public void FieldSupplyHotbarHud_ShowsEffectiveKeyAndHidesClearedKeyboardShortcut()
        {
            var root = new GameObject("SupplyShortcutHints");
            var asset = Resources.Load<InputActionAsset>("Input/RpgControls");
            Assert.IsNotNull(asset);
            var action = asset.FindActionMap("World", true).FindAction("SupplySlot3", true);
            int keyIndex = -1;
            for (int i = 0; i < action.bindings.Count; i++)
                if (action.bindings[i].path == "<Keyboard>/3")
                    keyIndex = i;
            Assert.GreaterOrEqual(keyIndex, 0);
            var previous = action.bindings[keyIndex];
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot))
                {
                    var slot = root.transform.Find("MapFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_lamp_oil");
                    var label = slot.Find("Label").GetComponent<Text>();
                    action.ApplyBindingOverride(keyIndex, "<Keyboard>/k");
                    hud.Refresh(1f);
                    Assert.AreEqual(action.GetBindingDisplayString(keyIndex) + ":灯油\n×0", label.text);
                    RpgFrameCapture.CaptureStoryCanvas(slot.GetComponentInParent<Canvas>(),
                        "map-hotbar-effective-keyboard-shortcut");
                    action.ApplyBindingOverride(keyIndex, "");
                    hud.Refresh(2f);
                    Assert.AreEqual("灯油\n×0", label.text);
                }
            }
            finally
            {
                action.ApplyBindingOverride(keyIndex, previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HotbarKeepsExactSnapshotSecondsWithoutRebuildingUnchangedUi()
        {
            var root = new GameObject("Supply display cache");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot))
                {
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(200);
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2));
                    Assert.IsTrue(hud.TryClickUseSupply("lamp_oil", 10f));
                    var precise = hud.LastInventorySnapshot;
                    var text = hud.ActiveBuffsText;
                    var summary = hud.InventorySummaryText;
                    hud.Refresh(10.25f);
                    Assert.That(hud.ActiveBuffsText, Is.SameAs(text));
                    Assert.That(hud.InventorySummaryText, Is.SameAs(summary));
                    Assert.That(precise.Slots[2].RemainingBuffSeconds, Is.EqualTo(90f));
                    Assert.That(hud.LastInventorySnapshot.Slots[2].RemainingBuffSeconds, Is.EqualTo(89.75f));
                    hud.Refresh(11f);
                    StringAssert.Contains("89s", hud.ActiveBuffsText);
                    hud.Refresh(100f);
                    Assert.That(hud.ActiveBuffCount, Is.Zero);
                    Assert.That(hud.TotalOwnedSupplyCount, Is.EqualTo(1));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SupplySlotHoverShowsTheActualEffectBeforeConsuming()
        {
            var root = new GameObject("Supply effect preview");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot,
                    clockSecondsProvider: () => 12f))
                {
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(200);
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 1));
                    hud.Refresh(12f);
                    var slot = root.transform.Find("MapFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_lamp_oil");
                    var events = slot.GetComponent<EventTrigger>();
                    string original = hud.FeedbackText;
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("gauze", 1));
                    hud.Refresh(12f);
                    var gauze = root.transform.Find("MapFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_gauze")
                        .GetComponent<EventTrigger>();
                    gauze.OnSelect(new BaseEventData(null));
                    StringAssert.Contains("25%", hud.FeedbackText);
                    events.OnPointerEnter(new PointerEventData(null));
                    StringAssert.Contains("90 秒", hud.FeedbackText);
                    events.OnPointerExit(new PointerEventData(null));
                    StringAssert.Contains("25%", hud.FeedbackText,
                        "Leaving another item restores the preview for the still-focused supply.");
                    gauze.OnDeselect(new BaseEventData(null));
                    Assert.AreEqual(original, hud.FeedbackText);
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("gauze"));
                    events.OnPointerEnter(new PointerEventData(null));
                    StringAssert.Contains("提灯照明范围扩大（90 秒）", hud.FeedbackText);
                    Assert.That(shop.GetOwnedSupplyCount("lamp_oil"), Is.EqualTo(1));
                    Assert.That(hud.ActiveBuffCount, Is.Zero);
                    RpgFrameCapture.CaptureStoryCanvas(slot.GetComponentInParent<Canvas>(), "map-supply-effect-preview");
                    events.OnPointerExit(new PointerEventData(null));
                    Assert.That(hud.FeedbackText, Is.EqualTo(original));

                    events.OnSelect(new BaseEventData(null));
                    StringAssert.Contains("90 秒", hud.FeedbackText);
                    events.OnPointerEnter(new PointerEventData(null));
                    events.OnPointerExit(new PointerEventData(null));
                    StringAssert.Contains("90 秒", hud.FeedbackText,
                        "A mouse leaving the slot must not erase the gamepad's focused preview.");
                    events.OnPointerEnter(new PointerEventData(null));
                    events.OnDeselect(new BaseEventData(null));
                    StringAssert.Contains("90 秒", hud.FeedbackText,
                        "Deselecting a slot must not erase its still-hovered preview.");
                    slot.GetComponent<Button>().onClick.Invoke();
                    Assert.That(shop.GetOwnedSupplyCount("lamp_oil"), Is.Zero);
                    events.OnDeselect(new BaseEventData(null));
                    StringAssert.Contains("已使用", hud.FeedbackText,
                        "Leaving the slot after use cannot replace its actual result with the preview.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FieldSupplyHotbarHud_RejectsLockedEventsAndReportsActualConsumption()
        {
            var root = new GameObject("SupplyHotbarActionGuardRoot");
            try
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                Action<string, int> write = (k, v) => store[k] = v;
                var shop = new RpgMapFieldBountyAndSupplyService(read, write);
                shop.AddSaltSilver(100);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 2));
                var use = new RpgMapFieldSupplyUseService(read, write);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot, use, () => 20f))
                {
                    hud.Refresh(10f);
                    var button = Array.Find(root.GetComponentsInChildren<UnityEngine.UI.Button>(true),
                        b => b.name == "SupplySlot_lamp_oil");
                    Assert.IsNotNull(button);
                    var group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    button.onClick.Invoke();
                    Assert.IsFalse(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(2, use.GetOwnedCount("lamp_oil"));
                    group.interactable = true;
                    root.SetActive(false);
                    button.onClick.Invoke();
                    Assert.IsFalse(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(2, use.GetOwnedCount("lamp_oil"));
                    root.SetActive(true);

                    // An inactive component can still have a retained UnityEvent reference.
                    button.enabled = false;
                    button.onClick.Invoke();
                    Assert.IsFalse(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(2, use.GetOwnedCount("lamp_oil"));
                    button.enabled = true;

                    Assert.IsFalse(hud.TryClickUseSupply("lamp_oil", float.NaN));
                    Assert.AreEqual(2, use.GetOwnedCount("lamp_oil"));
                    Assert.IsTrue(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(1, use.GetOwnedCount("lamp_oil"));
                    Assert.AreEqual(90f, use.GetRemainingBuffSeconds("lamp_oil", 10f), 0.01f);
                    button.onClick.Invoke();
                    Assert.AreEqual(0, use.GetOwnedCount("lamp_oil"));
                    Assert.AreEqual(170f, use.GetRemainingBuffSeconds("lamp_oil", 20f), 0.01f);
                    // Once the stock is exhausted, a retained event cannot extend the buff.
                    button.onClick.Invoke();
                    Assert.IsFalse(hud.TryClickUseSupply("lamp_oil", 20f));
                    Assert.AreEqual(0, use.GetOwnedCount("lamp_oil"));
                    Assert.AreEqual(170f, use.GetRemainingBuffSeconds("lamp_oil", 20f), 0.01f);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FieldSupplyHotbarHud_DisabledCanvasRejectsConsumptionUntilRestored()
        {
            var root = new GameObject("SupplyHotbarDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot, clockSecondsProvider: () => 20f))
                {
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(200);
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 2));
                    hud.Refresh(10f);
                    var canvas = root.transform.Find("MapFieldSupplyHotbarHud").GetComponent<Canvas>();
                    var button = canvas.transform.Find("SupplyHotbarPanel/SupplySlot_lamp_oil")
                        .GetComponent<UnityEngine.UI.Button>();
                    Assert.IsTrue(button.IsInteractable());
                    string feedback = hud.FeedbackText;
                    string buffs = hud.ActiveBuffsText;

                    canvas.enabled = false;
                    Assert.IsTrue(button.IsInteractable());
                    button.onClick.Invoke();
                    Assert.IsFalse(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(2, hud.TotalOwnedSupplyCount);
                    Assert.AreEqual(0, hud.ActiveBuffCount);
                    Assert.AreEqual(0f, hud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 20f));
                    Assert.AreEqual(feedback, hud.FeedbackText);
                    Assert.AreEqual(buffs, hud.ActiveBuffsText);

                    canvas.enabled = true;
                    Assert.IsTrue(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(90f, hud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 10f), 0.01f);
                    button.onClick.Invoke();
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(170f, hud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 20f), 0.01f);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HotbarClearsFocusedPreviewWhenAnotherPathConsumesTheLastItem()
        {
            var root = new GameObject("Supply preview stock change");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot,
                    clockSecondsProvider: () => 12f))
                {
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(200);
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 1));
                    hud.Refresh(12f);
                    string before = hud.FeedbackText;
                    var slot = root.transform.Find("MapFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_lamp_oil");
                    slot.GetComponent<EventTrigger>().OnSelect(new BaseEventData(null));
                    StringAssert.Contains("90 秒", hud.FeedbackText);
                    Assert.IsTrue(hud.SupplyUseService.TryConsumeSupply("lamp_oil", 12f).Succeeded);
                    hud.Refresh(12f);
                    Assert.AreEqual(before, hud.FeedbackText);
                    Assert.IsFalse(slot.GetComponent<Button>().IsInteractable());
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DefaultHotbarConsumesLiveInventoryAndPersistsAcrossSaveReload()
        {
            var root = new GameObject("SupplyHotbarLiveInventoryRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot))
                {
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(200);
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2));
                    hud.Refresh(10f);
                    Assert.AreEqual(2, hud.TotalOwnedSupplyCount);
                    Assert.IsTrue(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(1, hud.TotalOwnedSupplyCount);
                    Assert.AreEqual(90f, hud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 10f), 0.01f);
                    string saved = boot.ExportSaveJson();
                    using (var restored = new RpgMapSceneBootstrapper(
                        initialMapId: RpgWorldMapId.EchoWell,
                        overrideTileSlices: new Sprite[] { null }))
                    {
                        Assert.IsTrue(restored.TryImportSaveJson(saved, out string error), error);
                        Assert.AreEqual(1, restored.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FieldSupplyHotbarHud_ConsumesOwnedSuppliesShowsBuffsRespectsParentLockAndZeroLeak()
        {
            var root = new GameObject("MapFieldSupplyHotbarHudTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupHud = new RpgMapFieldSupplyHotbarHud(root.transform, warmupBoot))
                {
                    warmupHud.Refresh(1f);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                Action<string, int> write = (k, v) => store[k] = v;

                var shop = new RpgMapFieldBountyAndSupplyService(read, write);
                shop.AddSaltSilver(200);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 2));

                var useSvc = new RpgMapFieldSupplyUseService(read, write);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot, useSvc))
                {
                    Assert.AreEqual(6, hud.DisplayedSlotCount);
                    Assert.AreEqual(6, hud.LastInventorySnapshot.Slots.Count);
                    Assert.AreEqual(2, hud.TotalOwnedSupplyCount);
                    Assert.AreEqual(1, hud.DistinctOwnedSupplyKinds);
                    Assert.AreEqual(0, hud.ActiveBuffCount);
                    Assert.IsTrue(hud.HasUsableSupply("lamp_oil"));
                    Assert.IsFalse(hud.HasUsableSupply("flare"));
                    StringAssert.Contains("【随身补给】", hud.InventorySummaryText);
                    Assert.IsFalse(hud.TryClickUseSupply("flare", 10f));

                    // Parent CanvasGroup lock blocks clicks cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(2, useSvc.GetOwnedCount("lamp_oil"));
                    group.interactable = true;

                    // Clicking owned lamp_oil consumes 1 and displays active buff.
                    Assert.IsTrue(hud.TryClickUseSupply("lamp_oil", 10f));
                    Assert.AreEqual(1, useSvc.GetOwnedCount("lamp_oil"));
                    Assert.AreEqual(1, hud.TotalOwnedSupplyCount);
                    Assert.AreEqual(1, hud.ActiveBuffCount);
                    Assert.IsTrue(hud.FeedbackText.Contains("矿灯灯油"));
                    Assert.IsTrue(hud.ActiveBuffsText.Contains("灯油照明"));

                    // After buff expires, active buffs readout clears.
                    hud.Refresh(120f);
                    Assert.AreEqual(0, hud.ActiveBuffCount);
                    Assert.IsTrue(hud.ActiveBuffsText.Contains("无"));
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
        public void AllFourRegions_InvalidHotbarClockPreservesActiveBuffsAndStockAcrossBothInputPaths()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                string context = spec.MapId.ToString();
                var root = new GameObject("SupplyInvalidClock_" + spec.MapId);
                float mouseClock = 10f;
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var hud = new RpgMapFieldSupplyHotbarHud(root.transform, boot,
                        clockSecondsProvider: () => mouseClock))
                    {
                        var shop = boot.Driver.Facade.BountyAndSupply;
                        shop.AddSaltSilver(200);
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 2), context);
                        hud.Refresh(10f);
                        Assert.IsTrue(hud.TryClickUseSupply("lamp_oil", 10f), context);
                        hud.Refresh(20f);
                        Assert.AreEqual(1, hud.TotalOwnedSupplyCount, context);
                        Assert.AreEqual(1, hud.ActiveBuffCount, context);
                        Assert.AreEqual(80f, hud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 20f), 0.01f, context);
                        string summary = hud.InventorySummaryText;
                        string buffs = hud.ActiveBuffsText;
                        string feedback = hud.FeedbackText;
                        var button = root.transform.Find("MapFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_lamp_oil")
                            .GetComponent<UnityEngine.UI.Button>();
                        Assert.IsTrue(button.IsInteractable(), context);
                        foreach (float invalid in new[] { -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                        {
                            hud.Refresh(invalid);
                            Assert.IsFalse(hud.TryClickUseSupply("lamp_oil", invalid), context);
                            mouseClock = invalid;
                            button.onClick.Invoke();
                            Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), context);
                            Assert.AreEqual(1, hud.TotalOwnedSupplyCount, context);
                            Assert.AreEqual(1, hud.ActiveBuffCount, context);
                            Assert.AreEqual(summary, hud.InventorySummaryText, context);
                            Assert.AreEqual(buffs, hud.ActiveBuffsText, context);
                            Assert.AreEqual(feedback, hud.FeedbackText, context);
                            Assert.AreEqual(80f, hud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 20f), 0.01f, context);
                        }
                        mouseClock = 20f;
                        button.onClick.Invoke();
                        Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"), context);
                        Assert.AreEqual(170f, hud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 20f), 0.01f, context);
                        hud.Refresh(190f);
                        Assert.AreEqual(0, hud.ActiveBuffCount, context);
                        StringAssert.Contains("无", hud.ActiveBuffsText, context);
                    }
                    Assert.AreEqual(0, root.transform.childCount, context);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

    }
}
