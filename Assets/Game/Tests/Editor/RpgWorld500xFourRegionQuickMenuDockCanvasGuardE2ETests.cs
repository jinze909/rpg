using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    [TestFixture]
    public sealed class RpgWorld500xFourRegionQuickMenuDockCanvasGuardE2ETests
    {
        [Test]
        public void AllFourRegions_QuickMenuDock_ExposesAll16ButtonsAndSyncsActiveHighlightOnClick()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions in 500x world scale.");

            RpgWorld500xModalKind[] sampleModals =
            {
                RpgWorld500xModalKind.QuestJournal,
                RpgWorld500xModalKind.WorldAtlas,
                RpgWorld500xModalKind.BountyBoard,
                RpgWorld500xModalKind.TravelItinerary
            };

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var uiRoot = new GameObject("FourRegionQuickMenuDock_" + spec.MapId);
                try
                {
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgWorld500xMenuRouter(uiRoot.transform, boot, new RpgWorld500xCampHavenService()))
                    using (var dock = new RpgWorld500xQuickMenuDockHud(uiRoot.transform, router))
                    {
                        Assert.AreEqual(16, dock.DisplayedButtonCount, $"Expected 16 dock buttons in {spec.MapId}.");
                        Assert.AreEqual(RpgWorld500xModalKind.None, dock.ActiveHighlightedModal);

                        foreach (RpgWorld500xModalKind kind in sampleModals)
                        {
                            Assert.IsTrue(dock.TryClickModalButton(kind), $"Clicking dock button {kind} should succeed in {spec.MapId}.");
                            Assert.AreEqual(kind, router.ActiveModal);
                            Assert.AreEqual(kind, dock.ActiveHighlightedModal);
                        }

                        Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.TravelItinerary));
                        Assert.AreEqual(RpgWorld500xModalKind.None, router.ActiveModal);
                        Assert.AreEqual(RpgWorld500xModalKind.None, dock.ActiveHighlightedModal);
                    }

                    Assert.AreEqual(0, uiRoot.transform.childCount, $"Disposal should leave zero UI children in {spec.MapId}.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(uiRoot);
                }
            }
        }

        [Test]
        public void AllFourRegions_QuickMenuDock_DisabledOwningCanvasRejectsOpenCloseAndSwitch()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            foreach (RpgExpandedMapSpec spec in specs)
            {
                var root = new GameObject("QuickDockDisabledCanvas_" + spec.MapId);
                try
                {
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgWorld500xMenuRouter(root.transform, boot, new RpgWorld500xCampHavenService()))
                    using (var dock = new RpgWorld500xQuickMenuDockHud(root.transform, router))
                    {
                        var canvas = root.transform.Find("World500xQuickMenuDockHud").GetComponent<Canvas>();
                        var panel = canvas.transform.Find("QuickMenuDockPanel");
                        var atlas = panel.Find("DockBtn_WorldAtlas").GetComponent<Button>();
                        var bestiary = panel.Find("DockBtn_Bestiary").GetComponent<Button>();
                        Assert.IsTrue(atlas.IsInteractable());
                        canvas.enabled = false;
                        // The Button remains interactable in UGUI when only its Canvas is disabled.
                        Assert.IsTrue(atlas.IsInteractable());
                        atlas.onClick.Invoke();
                        Assert.IsFalse(dock.TryClickModalButton(RpgWorld500xModalKind.WorldAtlas));
                        Assert.AreEqual(RpgWorld500xModalKind.None, router.ActiveModal);
                        Assert.AreEqual(RpgWorld500xModalKind.None, dock.ActiveHighlightedModal);

                        canvas.enabled = true;
                        Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.WorldAtlas));
                        Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, router.ActiveModal);
                        canvas.enabled = false;
                        atlas.onClick.Invoke();
                        bestiary.onClick.Invoke();
                        Assert.IsFalse(dock.TryClickModalButton(RpgWorld500xModalKind.WorldAtlas));
                        Assert.IsFalse(dock.TryClickModalButton(RpgWorld500xModalKind.Bestiary));
                        Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, router.ActiveModal);
                        Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, dock.ActiveHighlightedModal);

                        canvas.enabled = true;
                        bestiary.onClick.Invoke();
                        Assert.AreEqual(RpgWorld500xModalKind.Bestiary, router.ActiveModal);
                        Assert.AreEqual(RpgWorld500xModalKind.Bestiary, dock.ActiveHighlightedModal);
                        Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.Bestiary));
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

        [Test]
        public void AllFourRegions_QuickMenuDock_BlocksCanvasGroupLockedClicksAndStaleCallbacks()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions in 500x world scale.");

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var uiRoot = new GameObject("FourRegionQuickMenuDockLock_" + spec.MapId);
                try
                {
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgWorld500xMenuRouter(uiRoot.transform, boot, new RpgWorld500xCampHavenService()))
                    using (var dock = new RpgWorld500xQuickMenuDockHud(uiRoot.transform, router))
                    {
                        Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.WorldGazetteer));
                        Assert.AreEqual(RpgWorld500xModalKind.WorldGazetteer, router.ActiveModal);

                        CanvasGroup group = uiRoot.AddComponent<CanvasGroup>();
                        group.interactable = false;

                        Assert.IsFalse(dock.TryClickModalButton(RpgWorld500xModalKind.WorldGazetteer));
                        Assert.IsFalse(dock.TryClickModalButton(RpgWorld500xModalKind.Bestiary));

                        Button gazetteerBtn = uiRoot.transform
                            .Find("World500xQuickMenuDockHud/QuickMenuDockPanel/DockBtn_WorldGazetteer")
                            .GetComponent<Button>();
                        Assert.IsNotNull(gazetteerBtn);
                        gazetteerBtn.onClick.Invoke();

                        Assert.AreEqual(RpgWorld500xModalKind.WorldGazetteer, router.ActiveModal,
                            $"Locked CanvasGroup must block stale dock button callback in {spec.MapId}.");
                        Assert.AreEqual(RpgWorld500xModalKind.WorldGazetteer, dock.ActiveHighlightedModal);

                        group.interactable = true;
                        Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.WorldGazetteer));
                        Assert.AreEqual(RpgWorld500xModalKind.None, router.ActiveModal);
                        Assert.AreEqual(RpgWorld500xModalKind.None, dock.ActiveHighlightedModal);
                    }

                    Assert.AreEqual(0, uiRoot.transform.childCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(uiRoot);
                }
            }
        }

        [Test]
        public void AllFourRegions_StatusOverlayUsesBundledChineseFontDuringLiveSync()
        {
            Font expectedFont = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
            Assert.IsNotNull(expectedFont, "The existing bundled story font must be available.");
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);

            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("ChineseStatusOverlay_" + spec.MapId);
                try
                {
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var overlay = new RpgWorld500xStatusOverlayHud(root.transform))
                    {
                        Assert.IsTrue(overlay.SyncFromDriver(boot.Driver), spec.MapId.ToString());
                        var overlayRoot = root.transform.Find("World500xStatusOverlayHud");
                        var canvas = overlayRoot.GetComponent<Canvas>();
                        var labels = overlayRoot.GetComponentsInChildren<Text>(true);
                        Assert.AreEqual(3, labels.Length);
                        foreach (Text label in labels)
                            Assert.AreSame(expectedFont, label.font, label.name);
                        Assert.IsNotEmpty(overlay.EnvironmentReadout);
                        StringAssert.Contains("盐银", overlay.WaypointAndEconomyReadout);
                        StringAssert.Contains("探索度", overlay.WaypointAndEconomyReadout);
                        foreach (char glyph in "盐银探索度航点")
                            Assert.IsTrue(expectedFont.HasCharacter(glyph), "Missing glyph: " + glyph);
                        foreach (Graphic graphic in overlayRoot.GetComponentsInChildren<Graphic>(true))
                            Assert.IsFalse(graphic.raycastTarget, graphic.name);
                        Canvas.ForceUpdateCanvases();
                        SoundwellSmokeHost.CaptureStoryCanvas(canvas, "world500x-status-overlay-chinese-" + spec.MapId);

                        Assert.IsTrue(overlay.SyncFromDriver(boot.Driver));
                        foreach (Text label in labels)
                            Assert.AreSame(expectedFont, label.font, label.name);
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
        public void AllFourRegions_QuickDockAndWeatherBadgeUseBundledChineseFont()
        {
            Font expectedFont = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
            Assert.IsNotNull(expectedFont, "The existing bundled story font must be available.");
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);

            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                string context = spec.MapId.ToString();
                var root = new GameObject("ChineseDockWeather_" + spec.MapId);
                try
                {
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgWorld500xMenuRouter(root.transform, boot, new RpgWorld500xCampHavenService()))
                    using (var dock = new RpgWorld500xQuickMenuDockHud(root.transform, router))
                    using (var weather = new RpgWorld500xWeatherAdvisoryHudBadge(root.transform, boot))
                    {
                        var dockRoot = root.transform.Find("World500xQuickMenuDockHud");
                        var weatherRoot = root.transform.Find("World500xWeatherAdvisoryHudBadge");
                        var dockLabels = dockRoot.GetComponentsInChildren<Text>(true);
                        var weatherLabels = weatherRoot.GetComponentsInChildren<Text>(true);
                        Assert.AreEqual(16, dockLabels.Length, context);
                        Assert.AreEqual(3, weatherLabels.Length, context);
                        foreach (Text label in dockLabels)
                        {
                            Assert.AreSame(expectedFont, label.font, context + ": " + label.text);
                            Assert.IsNotEmpty(label.text, context);
                            Assert.GreaterOrEqual(label.fontSize, 11, context);
                        }
                        foreach (Text label in weatherLabels)
                        {
                            Assert.AreSame(expectedFont, label.font, context + ": " + label.name);
                            Assert.IsNotEmpty(label.text, context);
                        }
                        Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.SaveSlots), context);
                        Assert.AreEqual(RpgWorld500xModalKind.SaveSlots, dock.ActiveHighlightedModal, context);
                        Assert.IsTrue(dock.TryClickModalButton(RpgWorld500xModalKind.SaveSlots), context);
                        weather.Refresh(25f);
                        Assert.IsNotEmpty(weather.AdvisoryText, context);
                        foreach (Text label in weatherLabels)
                            Assert.AreSame(expectedFont, label.font, context);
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
