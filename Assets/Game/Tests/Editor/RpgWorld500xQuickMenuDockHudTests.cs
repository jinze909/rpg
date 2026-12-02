using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xQuickMenuDockHudTests
    {
        [Test]
        public void AllFourRegions_QuickMenuDockChineseLabelsFitAndRemainClickable()
        {
            var font = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var host = new GameObject("DockReadable_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });
                    var dockRoot = host.transform.Find("World500xPlayModeUiRoot/World500xQuickMenuDockHud");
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
                    var statusRoot = ctrl.Bootstrapper.Driver.transform.Find("World500xStatusOverlayHud");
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
                    var mapRoot = ctrl.Bootstrapper.Driver.transform.Find("RpgWorld500xMinimapHud_" + spec.MapId);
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
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { ToggleOverviewMapPressed = true }, 0.05f);
                    Assert.IsTrue(ctrl.Bootstrapper.Driver.Facade.Session.MinimapHud.IsOverviewMode);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsFalse(ScreenBounds((RectTransform)panel).Overlaps(ScreenBounds(mapPanel)),
                        spec.MapId + ":expanded map");
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { ToggleOverviewMapPressed = true }, 0.05f);
                    Assert.IsFalse(ctrl.Bootstrapper.Driver.Facade.Session.MinimapHud.IsOverviewMode);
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
                        "world500x-quick-dock-" + spec.MapId + "-ready-zh");
                    var journal = panel.Find("DockBtn_QuestJournal").GetComponent<Button>();
                    journal.onClick.Invoke();
                    Assert.AreEqual(RpgWorld500xModalKind.QuestJournal, ctrl.MenuRouter.ActiveModal);
                    SoundwellSmokeHost.CaptureStoryCanvas(canvas,
                        "world500x-quick-dock-" + spec.MapId + "-active-zh");
                    journal.onClick.Invoke();
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal);
                }
                finally
                {
                    ctrl.Shutdown();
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
            var root = new GameObject("World500xQuickMenuDockHudTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupRouter = new RpgWorld500xMenuRouter(root.transform, warmupBoot, new RpgWorld500xCampHavenService()))
                using (var warmupDock = new RpgWorld500xQuickMenuDockHud(root.transform, warmupRouter))
                {
                    warmupDock.TryClickModalButton(RpgWorld500xModalKind.WorldAtlas);
                    warmupDock.TryClickModalButton(RpgWorld500xModalKind.WorldAtlas);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var router = new RpgWorld500xMenuRouter(root.transform, boot, new RpgWorld500xCampHavenService()))
                using (var dock = new RpgWorld500xQuickMenuDockHud(root.transform, router))
                {
                    Assert.AreEqual(16, dock.DisplayedButtonCount);
                    Assert.AreEqual(RpgWorld500xModalKind.None, dock.ActiveHighlightedModal);

                    // Clicking BountyBoard opens it and highlights the dock button.
                    Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.BountyBoard));
                    Assert.AreEqual(RpgWorld500xModalKind.BountyBoard, router.ActiveModal);
                    Assert.AreEqual(RpgWorld500xModalKind.BountyBoard, dock.ActiveHighlightedModal);

                    // Clicking TravelItinerary switches modals cleanly.
                    Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.TravelItinerary));
                    Assert.AreEqual(RpgWorld500xModalKind.TravelItinerary, router.ActiveModal);
                    Assert.AreEqual(RpgWorld500xModalKind.TravelItinerary, dock.ActiveHighlightedModal);

                    // Parent CanvasGroup lock blocks dock clicks AND direct stale button callbacks cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(dock.TryClickModalButton(RpgWorld500xModalKind.TravelItinerary));
                    Button itineraryDockBtn = root.transform
                        .Find("World500xQuickMenuDockHud/QuickMenuDockPanel/DockBtn_TravelItinerary")
                        .GetComponent<Button>();
                    itineraryDockBtn.onClick.Invoke();
                    Assert.AreEqual(RpgWorld500xModalKind.TravelItinerary, router.ActiveModal);
                    group.interactable = true;

                    // Clicking the active modal button again toggles it closed.
                    Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.TravelItinerary));
                    Assert.AreEqual(RpgWorld500xModalKind.None, router.ActiveModal);
                    Assert.AreEqual(RpgWorld500xModalKind.None, dock.ActiveHighlightedModal);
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
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgWorld500xMenuRouter(
                        root.transform, boot, new RpgWorld500xCampHavenService(),
                        new RpgWorld500xSaveSlotManager(new RpgWorld500xInMemorySaveSlotStorage())))
                    using (var dock = new RpgWorld500xQuickMenuDockHud(root.transform, router))
                    {
                        Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.SaveSlots));
                        var savePanel = router.SaveSlotPanel;
                        string header = savePanel.HeaderText;
                        string status = savePanel.StatusText;
                        router.AtlasPanel.Dispose();
                        router.MerchantPanel.Dispose();

                        foreach (var kind in new[] { RpgWorld500xModalKind.WorldAtlas, RpgWorld500xModalKind.CampMerchant })
                        {
                            string context = spec.MapId + ":" + kind;
                            var rawButton = root.transform.Find(
                                "World500xQuickMenuDockHud/QuickMenuDockPanel/DockBtn_" + kind)
                                .GetComponent<Button>();
                            Assert.IsFalse(router.OpenModal(kind), context);
                            Assert.IsFalse(router.ToggleModal(kind), context);
                            Assert.IsFalse(dock.TryClickModalButton(kind), context);
                            rawButton.onClick.Invoke();

                            Assert.AreEqual(RpgWorld500xModalKind.SaveSlots, router.ActiveModal, context);
                            Assert.AreEqual(RpgWorld500xModalKind.SaveSlots, dock.ActiveHighlightedModal, context);
                            Assert.IsTrue(savePanel.IsVisible, context);
                            Assert.AreEqual(header, savePanel.HeaderText, context);
                            Assert.AreEqual(status, savePanel.StatusText, context);
                        }

                        Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.CacheAndShortcut));
                        Assert.AreEqual(RpgWorld500xModalKind.CacheAndShortcut, router.ActiveModal);
                        Assert.IsFalse(savePanel.IsVisible);
                        Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.CacheAndShortcut));
                        Assert.AreEqual(RpgWorld500xModalKind.None, router.ActiveModal);
                        Assert.AreEqual(RpgWorld500xModalKind.None, dock.ActiveHighlightedModal);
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
