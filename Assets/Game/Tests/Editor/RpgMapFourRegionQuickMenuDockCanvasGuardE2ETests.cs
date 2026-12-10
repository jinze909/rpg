using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    [TestFixture]
    public sealed class RpgMapFourRegionQuickMenuDockCanvasGuardE2ETests
    {
        [Test]
        public void AllFourRegions_QuickMenuDock_ExposesAll16ButtonsAndSyncsActiveHighlightOnClick()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions at world-map scale.");

            RpgMapModalKind[] sampleModals =
            {
                RpgMapModalKind.QuestJournal,
                RpgMapModalKind.WorldAtlas,
                RpgMapModalKind.BountyBoard,
                RpgMapModalKind.TravelItinerary
            };

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var uiRoot = new GameObject("FourRegionQuickMenuDock_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgMapMenuRouter(uiRoot.transform, boot, new RpgMapCampHavenService()))
                    using (var dock = new RpgMapQuickMenuDockHud(uiRoot.transform, router))
                    {
                        Assert.AreEqual(16, dock.DisplayedButtonCount, $"Expected 16 dock buttons in {spec.MapId}.");
                        Assert.AreEqual(RpgMapModalKind.None, dock.ActiveHighlightedModal);

                        foreach (RpgMapModalKind kind in sampleModals)
                        {
                            Assert.IsTrue(dock.TryClickModalButton(kind), $"Clicking dock button {kind} should succeed in {spec.MapId}.");
                            Assert.AreEqual(kind, router.ActiveModal);
                            Assert.AreEqual(kind, dock.ActiveHighlightedModal);
                        }

                        Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.TravelItinerary));
                        Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                        Assert.AreEqual(RpgMapModalKind.None, dock.ActiveHighlightedModal);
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
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgMapMenuRouter(root.transform, boot, new RpgMapCampHavenService()))
                    using (var dock = new RpgMapQuickMenuDockHud(root.transform, router))
                    {
                        var canvas = root.transform.Find("MapQuickMenuDockHud").GetComponent<Canvas>();
                        var panel = canvas.transform.Find("QuickMenuDockPanel");
                        var atlas = panel.Find("DockBtn_WorldAtlas").GetComponent<Button>();
                        var bestiary = panel.Find("DockBtn_Bestiary").GetComponent<Button>();
                        Assert.IsTrue(atlas.IsInteractable());
                        canvas.enabled = false;
                        // The Button remains interactable in UGUI when only its Canvas is disabled.
                        Assert.IsTrue(atlas.IsInteractable());
                        atlas.onClick.Invoke();
                        Assert.IsFalse(dock.TryClickModalButton(RpgMapModalKind.WorldAtlas));
                        Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                        Assert.AreEqual(RpgMapModalKind.None, dock.ActiveHighlightedModal);

                        canvas.enabled = true;
                        Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.WorldAtlas));
                        Assert.AreEqual(RpgMapModalKind.WorldAtlas, router.ActiveModal);
                        canvas.enabled = false;
                        atlas.onClick.Invoke();
                        bestiary.onClick.Invoke();
                        Assert.IsFalse(dock.TryClickModalButton(RpgMapModalKind.WorldAtlas));
                        Assert.IsFalse(dock.TryClickModalButton(RpgMapModalKind.Bestiary));
                        Assert.AreEqual(RpgMapModalKind.WorldAtlas, router.ActiveModal);
                        Assert.AreEqual(RpgMapModalKind.WorldAtlas, dock.ActiveHighlightedModal);

                        canvas.enabled = true;
                        bestiary.onClick.Invoke();
                        Assert.AreEqual(RpgMapModalKind.Bestiary, router.ActiveModal);
                        Assert.AreEqual(RpgMapModalKind.Bestiary, dock.ActiveHighlightedModal);
                        Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.Bestiary));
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

        [Test]
        public void AllFourRegions_QuickMenuDock_BlocksCanvasGroupLockedClicksAndStaleCallbacks()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions at world-map scale.");

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var uiRoot = new GameObject("FourRegionQuickMenuDockLock_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgMapMenuRouter(uiRoot.transform, boot, new RpgMapCampHavenService()))
                    using (var dock = new RpgMapQuickMenuDockHud(uiRoot.transform, router))
                    {
                        Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.WorldGazetteer));
                        Assert.AreEqual(RpgMapModalKind.WorldGazetteer, router.ActiveModal);

                        CanvasGroup group = uiRoot.AddComponent<CanvasGroup>();
                        group.interactable = false;

                        Assert.IsFalse(dock.TryClickModalButton(RpgMapModalKind.WorldGazetteer));
                        Assert.IsFalse(dock.TryClickModalButton(RpgMapModalKind.Bestiary));

                        Button gazetteerBtn = uiRoot.transform
                            .Find("MapQuickMenuDockHud/QuickMenuDockPanel/DockBtn_WorldGazetteer")
                            .GetComponent<Button>();
                        Assert.IsNotNull(gazetteerBtn);
                        gazetteerBtn.onClick.Invoke();

                        Assert.AreEqual(RpgMapModalKind.WorldGazetteer, router.ActiveModal,
                            $"Locked CanvasGroup must block stale dock button callback in {spec.MapId}.");
                        Assert.AreEqual(RpgMapModalKind.WorldGazetteer, dock.ActiveHighlightedModal);

                        group.interactable = true;
                        Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.WorldGazetteer));
                        Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                        Assert.AreEqual(RpgMapModalKind.None, dock.ActiveHighlightedModal);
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
            Font expectedFont = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(expectedFont, "The existing bundled story font must be available.");
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);

            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("ChineseStatusOverlay_" + spec.MapId);
                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var overlay = new RpgMapStatusOverlayHud(root.transform))
                    {
                        var facade = boot.Driver.Facade;
                        var atmosphere = facade.Atmosphere;
                        atmosphere.SetWeather(spec.MapId, RpgMapWeatherKind.GaleStorm);
                        var snapshot = atmosphere.GetSnapshot(spec.MapId);
                        Assert.AreEqual(RpgMapWeatherKind.GaleStorm, snapshot.Weather);
                        string zhAtmosphere = snapshot.FormattedClock + " " + snapshot.PhaseDisplayName +
                                              " · " + snapshot.WeatherDisplayName;
                        string expectedEnglishWeather = spec.MapId switch
                        {
                            RpgWorldMapId.EchoWell => "Valley gale",
                            RpgWorldMapId.RedSaltHarbor => "Salt-tide gale",
                            RpgWorldMapId.WhitewaterCrossing => "River gale",
                            RpgWorldMapId.MineCamp => "Mine sandstorm",
                            _ => throw new System.ArgumentOutOfRangeException(nameof(spec.MapId))
                        };
                        Assert.IsTrue(overlay.SyncFromDriver(boot.Driver), spec.MapId.ToString());
                        var overlayRoot = root.transform.Find("MapStatusOverlayHud");
                        var canvas = overlayRoot.GetComponent<Canvas>();
                        var labels = overlayRoot.GetComponentsInChildren<Text>(true);
                        Assert.AreEqual(3, labels.Length);
                        foreach (Text label in labels)
                            Assert.AreSame(expectedFont, label.font, label.name);
                        Assert.IsNotEmpty(overlay.EnvironmentReadout);
                        StringAssert.Contains("盐银", overlay.WaypointAndEconomyReadout);
                        StringAssert.Contains("探索度", overlay.WaypointAndEconomyReadout);
                        StringAssert.DoesNotContain("Salt-Silver", overlay.WaypointAndEconomyReadout);
                        StringAssert.DoesNotContain("Explored", overlay.WaypointAndEconomyReadout);
                        foreach (char glyph in "盐银探索度航点")
                            Assert.IsTrue(expectedFont.HasCharacter(glyph), "Missing glyph: " + glyph);
                        foreach (Graphic graphic in overlayRoot.GetComponentsInChildren<Graphic>(true))
                            Assert.IsFalse(graphic.raycastTarget, graphic.name);
                        StringAssert.Contains(zhAtmosphere, overlay.EnvironmentReadout);
                        StringAssert.DoesNotContain(" · " + expectedEnglishWeather, overlay.EnvironmentReadout);
                        Canvas.ForceUpdateCanvases();
                        EchoWellSmokeHost.CaptureStoryCanvas(canvas, "map-status-overlay-chinese-" + spec.MapId);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.IsTrue(overlay.SyncFromDriver(boot.Driver));
                        StringAssert.Contains(snapshot.FormattedClock + " ", overlay.EnvironmentReadout);
                        StringAssert.Contains(" · " + expectedEnglishWeather, overlay.EnvironmentReadout);
                        StringAssert.DoesNotContain(zhAtmosphere, overlay.EnvironmentReadout);
                        StringAssert.Contains("Salt-Silver", overlay.WaypointAndEconomyReadout);
                        StringAssert.Contains("Explored", overlay.WaypointAndEconomyReadout);
                        StringAssert.DoesNotContain("盐银", overlay.WaypointAndEconomyReadout);
                        StringAssert.DoesNotContain("探索度", overlay.WaypointAndEconomyReadout);
                        Canvas.ForceUpdateCanvases();
                        EchoWellSmokeHost.CaptureStoryCanvas(canvas, "map-status-overlay-english-" + spec.MapId);
                        foreach (Text label in labels)
                            Assert.AreSame(expectedFont, label.font, label.name);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void AllFourRegions_QuickDockAndWeatherBadgeUseBundledChineseFont()
        {
            Font expectedFont = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(expectedFont, "The existing bundled story font must be available.");
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);

            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                string context = spec.MapId.ToString();
                var root = new GameObject("ChineseDockWeather_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgMapMenuRouter(root.transform, boot, new RpgMapCampHavenService()))
                    using (var dock = new RpgMapQuickMenuDockHud(root.transform, router))
                    using (var weather = new RpgMapWeatherAdvisoryHudBadge(root.transform, boot))
                    {
                        var dockRoot = root.transform.Find("MapQuickMenuDockHud");
                        var weatherRoot = root.transform.Find("MapWeatherAdvisoryHudBadge");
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
                        Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.SaveSlots), context);
                        Assert.AreEqual(RpgMapModalKind.SaveSlots, dock.ActiveHighlightedModal, context);
                        Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.SaveSlots), context);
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
