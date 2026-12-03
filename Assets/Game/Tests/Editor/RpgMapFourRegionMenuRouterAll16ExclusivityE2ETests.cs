using System;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    [TestFixture]
    public sealed class RpgMapFourRegionMenuRouterAll16ExclusivityE2ETests
    {
        [Test]
        public void AllFourRegions_MenuRouter_CyclesAll16ModalsWithMutualExclusionAndInputBlocking()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions at world-map scale.");

            var allKinds = (RpgMapModalKind[])Enum.GetValues(typeof(RpgMapModalKind));

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var uiRoot = new GameObject("FourRegionMenuRouterAll16_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var router = new RpgMapMenuRouter(uiRoot.transform, boot,
                            new RpgMapCampHavenService(),
                            new RpgMapSaveSlotManager(new RpgMapInMemorySaveSlotStorage())))
                    {
                        Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                        Assert.IsFalse(router.HasAnyModalOpen);

                        int modalCount = 0;
                        foreach (RpgMapModalKind kind in allKinds)
                        {
                            if (kind == RpgMapModalKind.None)
                            {
                                continue;
                            }

                            modalCount++;
                            Assert.IsTrue(router.OpenModal(kind), $"OpenModal({kind}) should succeed in {spec.MapId}.");
                            Assert.AreEqual(kind, router.ActiveModal, $"ActiveModal mismatch for {kind} in {spec.MapId}.");
                            Assert.IsTrue(router.HasAnyModalOpen);

                            Vector2 posBefore = boot.Driver.Facade.Session.Host.PlayerPosition;
                            router.StepFrameWithModalGuard(Vector2.right, 0.25f, sprinting: true, interactPressed: true);
                            Assert.AreEqual(posBefore, boot.Driver.Facade.Session.Host.PlayerPosition,
                                $"Movement must be suppressed while modal {kind} is open in {spec.MapId}.");
                        }

                        Assert.AreEqual(16, modalCount, "Expected exactly 16 non-None modal kinds in RpgMapModalKind.");

                        router.CloseAll();
                        Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                        Assert.IsFalse(router.HasAnyModalOpen);
                    }

                    Assert.AreEqual(0, uiRoot.transform.childCount, $"MenuRouter disposal should leave zero UI children in {spec.MapId}.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(uiRoot);
                }
            }
        }

        [Test]
        public void AllFourRegions_MenuRouter_ToggleModalAndDisposeRestoreDriverAutoUpdatesCleanly()
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                var uiRoot = new GameObject("FourRegionMenuRouterToggle_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    {
                        bool initialAuto = boot.Driver.AutomaticFrameUpdates;
                        using (var router = new RpgMapMenuRouter(uiRoot.transform, boot,
                            new RpgMapCampHavenService(),
                            new RpgMapSaveSlotManager(new RpgMapInMemorySaveSlotStorage())))
                        {
                            Assert.IsFalse(boot.Driver.AutomaticFrameUpdates, $"MenuRouter should pause driver auto-updates in {spec.MapId}.");

                            Assert.IsTrue(router.ToggleModal(RpgMapModalKind.TravelItinerary));
                            Assert.AreEqual(RpgMapModalKind.TravelItinerary, router.ActiveModal);
                            Assert.IsTrue(router.ItineraryPanel.IsVisible);

                            Assert.IsTrue(router.ToggleModal(RpgMapModalKind.TravelItinerary));
                            Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                            Assert.IsFalse(router.ItineraryPanel.IsVisible);
                            Assert.IsFalse(router.HasAnyModalOpen);
                        }

                        Assert.AreEqual(initialAuto, boot.Driver.AutomaticFrameUpdates,
                            $"Disposing MenuRouter must restore AutomaticFrameUpdates in {spec.MapId}.");
                        Assert.AreEqual(0, uiRoot.transform.childCount);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(uiRoot);
                }
            }
        }
    }
}
