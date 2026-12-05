using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapQuickMenuDockHudTests
    {
        [Test]
        public void QuickMenuDockCaptionsFollowSavedWorldKeyboardRemaps()
        {
            var host = new GameObject("Dock remapped captions");
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            const string prefs = "rpg.soundwell.input.binding-overrides.v1";
            bool hadPrefs = PlayerPrefs.HasKey(prefs);
            string originalPrefs = PlayerPrefs.GetString(prefs, string.Empty);
            string originalLanguage = SoundwellUiLocalization.Language;
            InputAction journal = null;
            int bindingIndex = -1;
            string originalOverride = null;
            try
            {
                ctrl.Initialize(overrideMap: RpgWorldMapId.Soundwell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
                var label = host.transform.Find(
                    "MapPlayModeUiRoot/MapQuickMenuDockHud/QuickMenuDockPanel/DockBtn_QuestJournal")
                    .GetComponentInChildren<Text>();
                var asset = Resources.Load<InputActionAsset>("Input/SoundwellControls");
                journal = asset.FindActionMap("World", true).FindAction("ModalQuestJournal", true);
                for (int i = 0; i < journal.bindings.Count; i++)
                    if (journal.bindings[i].path == "<Keyboard>/j")
                    {
                        bindingIndex = i;
                        break;
                    }
                Assert.GreaterOrEqual(bindingIndex, 0);
                originalOverride = journal.bindings[bindingIndex].overridePath;

                journal.ApplyBindingOverride(bindingIndex, "<Keyboard>/f7");
                SoundwellInputAdapter.SaveBindingOverrides();
                Assert.AreEqual("Log[" + journal.GetBindingDisplayString(bindingIndex) + "]", label.text);
                Assert.That(label.text, Does.Not.Contain("[J]"));

                journal.ApplyBindingOverride(bindingIndex, string.Empty);
                SoundwellInputAdapter.SaveBindingOverrides();
                Assert.AreEqual("Log", label.text, "An unbound keyboard key must not show the obsolete shortcut.");
                Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgMapModalKind.QuestJournal));
            }
            finally
            {
                if (journal != null && bindingIndex >= 0)
                {
                    if (originalOverride == null) journal.RemoveBindingOverride(bindingIndex);
                    else journal.ApplyBindingOverride(bindingIndex, originalOverride);
                }
                if (hadPrefs) PlayerPrefs.SetString(prefs, originalPrefs);
                else PlayerPrefs.DeleteKey(prefs);
                PlayerPrefs.Save();
                SoundwellUiLocalization.SetLanguage(originalLanguage);
                ctrl.Shutdown();
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void QuickMenuDockKeepsOnlyTheCurrentModalHighlightedAcrossIdleFrames()
        {
            var host = new GameObject("DockActivePalette");
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(overrideMap: RpgWorldMapId.Soundwell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var panel = host.transform.Find("MapPlayModeUiRoot/MapQuickMenuDockHud/QuickMenuDockPanel");
                var atlas = panel.Find("DockBtn_WorldAtlas").GetComponent<Image>();
                var bestiary = panel.Find("DockBtn_Bestiary").GetComponent<Image>();
                Color idle = atlas.color;
                Assert.That(bestiary.color, Is.EqualTo(idle));

                Assert.That(ctrl.QuickMenuDockHud.TryClickModalButton(RpgMapModalKind.WorldAtlas), Is.True);
                Color active = atlas.color;
                Assert.That(active, Is.Not.EqualTo(idle));
                Assert.That(bestiary.color, Is.EqualTo(idle));
                for (int i = 0; i < 8; i++)
                    ctrl.QuickMenuDockHud.RefreshActiveHighlight();
                Assert.That(atlas.color, Is.EqualTo(active));

                Assert.That(ctrl.QuickMenuDockHud.TryClickModalButton(RpgMapModalKind.Bestiary), Is.True);
                Assert.That(atlas.color, Is.EqualTo(idle));
                Assert.That(bestiary.color, Is.EqualTo(active));
                Assert.That(ctrl.QuickMenuDockHud.TryClickModalButton(RpgMapModalKind.Bestiary), Is.True);
                Assert.That(bestiary.color, Is.EqualTo(idle));
            }
            finally
            {
                ctrl.Shutdown();
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void AllFourRegions_QuickMenuDockChineseLabelsFitAndRemainClickable()
        {
            var font = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                string previousLanguage = SoundwellUiLocalization.Language;
                var host = new GameObject("DockReadable_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                    ctrl.Initialize(overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });
                    var dockRoot = host.transform.Find("MapPlayModeUiRoot/MapQuickMenuDockHud");
                    Assert.IsNotNull(dockRoot);
                    var canvas = dockRoot.GetComponent<Canvas>();
                    var panel = dockRoot.Find("QuickMenuDockPanel");
                    Assert.IsNotNull(panel);
                    Assert.IsNotNull(canvas.GetComponent<GraphicRaycaster>(), spec.MapId.ToString());
                    Assert.AreEqual(16, panel.GetComponentsInChildren<Button>(true).Length);
                    Assert.IsFalse(panel.GetComponent<Image>().raycastTarget, "Dock background must not intercept input.");
                    foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                    {
                        bool isActionTarget = graphic is Image && graphic.GetComponent<Button>() != null;
                        Assert.AreEqual(isActionTarget, graphic.raycastTarget,
                            spec.MapId + ":" + graphic.name);
                    }
                    Canvas.ForceUpdateCanvases();
                    var statusRoot = ctrl.Bootstrapper.Driver.transform.Find("MapStatusOverlayHud");
                    Assert.IsNotNull(statusRoot);
                    var dockBounds = ScreenBounds((RectTransform)panel);
                    foreach (string statusName in new[] { "EnvironmentStatusPanel", "WaypointEconomyPanel" })
                    {
                        var status = statusRoot.Find(statusName) as RectTransform;
                        Assert.IsNotNull(status, statusName);
                        var statusBounds = ScreenBounds(status);
                        Assert.Greater(dockBounds.width, 0f);
                        Assert.Greater(statusBounds.height, 0f);
                        Assert.IsFalse(dockBounds.Overlaps(statusBounds), spec.MapId + ":" + statusName);
                    }
                    var mapRoot = ctrl.Bootstrapper.Driver.transform.Find("RpgMapMinimapHud_" + spec.MapId);
                    Assert.IsNotNull(mapRoot);
                    var mapPanel = mapRoot.Find("MapPanel") as RectTransform;
                    Assert.IsNotNull(mapPanel);
                    var mapScaler = mapRoot.GetComponent<CanvasScaler>();
                    var dockScaler = dockRoot.GetComponent<CanvasScaler>();
                    Assert.IsNotNull(mapScaler);
                    Assert.IsNotNull(dockScaler);
                    Assert.AreEqual(dockScaler.referenceResolution, mapScaler.referenceResolution);
                    Assert.AreEqual(dockScaler.uiScaleMode, mapScaler.uiScaleMode);
                    Assert.IsFalse(dockBounds.Overlaps(ScreenBounds(mapPanel)), spec.MapId + ":compact map");
                    ctrl.ProcessInputFrame(new RpgMapInputFrame { ToggleOverviewMapPressed = true }, 0.05f);
                    Assert.IsTrue(ctrl.Bootstrapper.Driver.Facade.Session.MinimapHud.IsOverviewMode);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsFalse(ScreenBounds((RectTransform)panel).Overlaps(ScreenBounds(mapPanel)),
                        spec.MapId + ":expanded map");
                    ctrl.ProcessInputFrame(new RpgMapInputFrame { ToggleOverviewMapPressed = true }, 0.05f);
                    Assert.IsFalse(ctrl.Bootstrapper.Driver.Facade.Session.MinimapHud.IsOverviewMode);
                    Canvas.ForceUpdateCanvases();
                    var actualDockPanel = (RectTransform)panel;
                    // The dock and the status rows share the 1280x720 Expand fit,
                    // so the status rows' lower edge is already in dock units.
                    var statusScaler = statusRoot.GetComponent<CanvasScaler>();
                    Assert.IsNotNull(statusScaler);
                    Assert.AreEqual(dockScaler.referenceResolution, statusScaler.referenceResolution);
                    Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, dockScaler.screenMatchMode);
                    Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, statusScaler.screenMatchMode);
                    Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, mapScaler.screenMatchMode);
                    const float portrait = 320f / 800f;
                    ctrl.QuickMenuDockHud.LayoutForViewportAspect(portrait);
                    ctrl.Bootstrapper.StatusHud.LayoutForViewportAspect(portrait);
                    float statusBottomInDockUnits = 0f;
                    foreach (string statusName in new[] { "EnvironmentStatusPanel", "WaypointEconomyPanel" })
                    {
                        var status = (RectTransform)statusRoot.Find(statusName);
                        Assert.AreEqual(1f, status.pivot.y, statusName);
                        statusBottomInDockUnits = Mathf.Max(statusBottomInDockUnits,
                            -status.anchoredPosition.y + status.sizeDelta.y);
                    }
                    Assert.GreaterOrEqual(-actualDockPanel.anchoredPosition.y,
                        statusBottomInDockUnits + 12f, "Portrait shortcuts must not cover the status rows.");
                    Assert.AreEqual(16f, actualDockPanel.anchoredPosition.x,
                        "Narrow layout must keep horizontal clearance from the expanded map.");
                    ctrl.QuickMenuDockHud.LayoutForViewportAspect(1920f / 1080f);
                    Assert.AreEqual(-84f, actualDockPanel.anchoredPosition.y);
                    ctrl.QuickMenuDockHud.LayoutForViewportAspect(
                        (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                    ctrl.Bootstrapper.StatusHud.LayoutForViewportAspect(
                        (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                    Canvas.ForceUpdateCanvases();
                    var labels = panel.GetComponentsInChildren<Text>();
                    Assert.AreEqual(16, labels.Length);
                    foreach (var label in labels)
                    {
                        Assert.AreSame(font, label.font, label.text);
                        Assert.AreEqual(16, label.fontSize, label.text);
                        Assert.IsFalse(label.raycastTarget, label.text);
                        Assert.GreaterOrEqual(label.rectTransform.rect.height + 1f,
                            label.preferredHeight, label.text);
                        Assert.GreaterOrEqual(label.rectTransform.rect.width + 1f,
                            label.preferredWidth, label.text);
                        Assert.IsTrue(label.GetComponentInParent<Button>().GetComponent<Image>().raycastTarget);
                    }

                    SoundwellSmokeHost.CaptureStoryCanvas(canvas,
                        "map-quick-dock-" + spec.MapId + "-ready-zh");
                    var journal = panel.Find("DockBtn_QuestJournal").GetComponent<Button>();
                    journal.onClick.Invoke();
                    Assert.AreEqual(RpgMapModalKind.QuestJournal, ctrl.MenuRouter.ActiveModal);
                    SoundwellSmokeHost.CaptureStoryCanvas(canvas,
                        "map-quick-dock-" + spec.MapId + "-active-zh");
                    journal.onClick.Invoke();
                    Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal);

                    Assert.AreEqual("日志[J]", journal.GetComponentInChildren<Text>().text);
                    journal.onClick.Invoke();
                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
                    Assert.AreEqual("Log[J]", journal.GetComponentInChildren<Text>().text);
                    Assert.AreEqual(RpgMapModalKind.QuestJournal, ctrl.MenuRouter.ActiveModal);
                    foreach (var label in labels)
                    {
                        StringAssert.IsMatch(@"^[A-Za-z]+\[[A-Z]\]$", label.text);
                        Assert.GreaterOrEqual(label.rectTransform.rect.width + 1f,
                            label.preferredWidth, label.text);
                    }
                    journal.onClick.Invoke();
                    Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal);
                    SoundwellSmokeHost.CaptureStoryCanvas(canvas,
                        "map-quick-dock-" + spec.MapId + "-ready-en");
                }
                finally
                {
                    ctrl.Shutdown();
                    SoundwellUiLocalization.SetLanguage(previousLanguage);
                    Object.DestroyImmediate(host);
                }
            }
        }

        private static Rect ScreenBounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        [Test]
        public void QuickMenuDockHud_ExposesAll16ModalsTogglesActiveHighlightRespectsLockAndZeroLeak()
        {
            var root = new GameObject("MapQuickMenuDockHudTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupRouter = new RpgMapMenuRouter(root.transform, warmupBoot, new RpgMapCampHavenService()))
                using (var warmupDock = new RpgMapQuickMenuDockHud(root.transform, warmupRouter))
                {
                    warmupDock.TryClickModalButton(RpgMapModalKind.WorldAtlas);
                    warmupDock.TryClickModalButton(RpgMapModalKind.WorldAtlas);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var router = new RpgMapMenuRouter(root.transform, boot, new RpgMapCampHavenService()))
                using (var dock = new RpgMapQuickMenuDockHud(root.transform, router))
                {
                    Assert.AreEqual(16, dock.DisplayedButtonCount);
                    Assert.AreEqual(RpgMapModalKind.None, dock.ActiveHighlightedModal);

                    // Clicking BountyBoard opens it and highlights the dock button.
                    Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.BountyBoard));
                    Assert.AreEqual(RpgMapModalKind.BountyBoard, router.ActiveModal);
                    Assert.AreEqual(RpgMapModalKind.BountyBoard, dock.ActiveHighlightedModal);

                    // Clicking TravelItinerary switches modals cleanly.
                    Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.TravelItinerary));
                    Assert.AreEqual(RpgMapModalKind.TravelItinerary, router.ActiveModal);
                    Assert.AreEqual(RpgMapModalKind.TravelItinerary, dock.ActiveHighlightedModal);

                    // Parent CanvasGroup lock blocks dock clicks AND direct stale button callbacks cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(dock.TryClickModalButton(RpgMapModalKind.TravelItinerary));
                    Button itineraryDockBtn = root.transform
                        .Find("MapQuickMenuDockHud/QuickMenuDockPanel/DockBtn_TravelItinerary")
                        .GetComponent<Button>();
                    itineraryDockBtn.onClick.Invoke();
                    Assert.AreEqual(RpgMapModalKind.TravelItinerary, router.ActiveModal);
                    group.interactable = true;

                    // Clicking the active modal button again toggles it closed.
                    Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.TravelItinerary));
                    Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                    Assert.AreEqual(RpgMapModalKind.None, dock.ActiveHighlightedModal);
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
        public void QuickMenuDockHud_RetiredModalTargetPreservesActivePanelAndReportsFailureInAllRegions()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("RetiredModalTarget_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgMapMenuRouter(
                        root.transform, boot, new RpgMapCampHavenService(),
                        new RpgMapSaveSlotManager(new RpgMapInMemorySaveSlotStorage())))
                    using (var dock = new RpgMapQuickMenuDockHud(root.transform, router))
                    {
                        Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.SaveSlots));
                        var savePanel = router.SaveSlotPanel;
                        string header = savePanel.HeaderText;
                        string status = savePanel.StatusText;
                        router.AtlasPanel.Dispose();
                        router.MerchantPanel.Dispose();

                        foreach (var kind in new[] { RpgMapModalKind.WorldAtlas, RpgMapModalKind.CampMerchant })
                        {
                            string context = spec.MapId + ":" + kind;
                            var rawButton = root.transform.Find(
                                "MapQuickMenuDockHud/QuickMenuDockPanel/DockBtn_" + kind)
                                .GetComponent<Button>();
                            Assert.IsFalse(router.OpenModal(kind), context);
                            Assert.IsFalse(router.ToggleModal(kind), context);
                            Assert.IsFalse(dock.TryClickModalButton(kind), context);
                            rawButton.onClick.Invoke();

                            Assert.AreEqual(RpgMapModalKind.SaveSlots, router.ActiveModal, context);
                            Assert.AreEqual(RpgMapModalKind.SaveSlots, dock.ActiveHighlightedModal, context);
                            Assert.IsTrue(savePanel.IsVisible, context);
                            Assert.AreEqual(header, savePanel.HeaderText, context);
                            Assert.AreEqual(status, savePanel.StatusText, context);
                        }

                        Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.CacheAndShortcut));
                        Assert.AreEqual(RpgMapModalKind.CacheAndShortcut, router.ActiveModal);
                        Assert.IsFalse(savePanel.IsVisible);
                        Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.CacheAndShortcut));
                        Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                        Assert.AreEqual(RpgMapModalKind.None, dock.ActiveHighlightedModal);
                    }

                    Assert.AreEqual(0, root.transform.childCount, spec.MapId.ToString());
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }
    }
}
