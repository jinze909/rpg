using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionAtlasFullLoopE2ETests
    {
        [Test]
        public void AllFourRegions_AtlasRejectsStaleCampRestWithoutOverwritingAutosave()
        {
            var root = new GameObject("MapStaleAtlasRestRoot");
            try
            {
                var specs = RpgExpandedWorldScale.AllSpecs;
                Assert.AreEqual(4, specs.Count);
                for (int i = 0; i < specs.Count; i++)
                {
                    var origin = specs[i].MapId;
                    var relocated = specs[(i + 1) % specs.Count].MapId;
                    foreach (bool useRawClick in new[] { false, true })
                    {
                        var storage = new RpgMapInMemorySaveSlotStorage();
                        var slots = new RpgMapSaveSlotManager(storage);
                        string key = RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.AutoSave);
                        using (var boot = new RpgMapSceneBootstrapper(
                            initialMapId: origin, overrideTileSlices: new Sprite[] { null }))
                        using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot,
                            saveSlotManager: slots))
                        {
                            Assert.IsTrue(slots.TryAutoSave(boot, out _, out string error), error);
                            Assert.IsTrue(storage.TryRead(key, out string oldPayload));
                            Assert.IsTrue(panel.Show());
                            var button = root.transform.Find("MapAtlasHudPanel/AtlasModalBox/CampRestButton")
                                .GetComponent<UnityEngine.UI.Button>();
                            Assert.IsTrue(button.IsInteractable());
                            Assert.IsTrue(boot.SwitchMap(relocated));
                            var facade = boot.Driver.Facade;
                            var before = facade.Atmosphere.GetSnapshot(relocated);
                            var facts = new System.Collections.Generic.Dictionary<string, int>();
                            foreach (var entry in boot.Store)
                                facts.Add(entry.Key, entry.Value);

                            if (useRawClick)
                                button.onClick.Invoke();
                            else
                                Assert.IsFalse(panel.TryClickCampRest());

                            Assert.AreEqual(relocated, facade.CurrentMapId);
                            var after = facade.Atmosphere.GetSnapshot(relocated);
                            Assert.AreEqual(before.DayCount, after.DayCount);
                            Assert.AreEqual(before.TimeOfDayMinutes, after.TimeOfDayMinutes);
                            CollectionAssert.AreEquivalent(facts, boot.Store);
                            Assert.IsTrue(storage.TryRead(key, out string retained));
                            Assert.AreEqual(oldPayload, retained);
                            Assert.IsEmpty(panel.LastCampSaveJson);
                            Assert.AreEqual(RpgUiLocalization.Get("map.atlas.panel.stale_rest"), panel.StatusBannerText);

                            Assert.IsTrue(panel.TryClickCampRest());
                            Assert.IsNotEmpty(panel.LastCampSaveJson);
                            var saved = slots.InspectSlot(RpgMapSaveSlotId.AutoSave);
                            Assert.IsTrue(saved.IsOccupied);
                            Assert.IsFalse(saved.IsCorrupted);
                            Assert.AreEqual(relocated, saved.MapId);
                            StringAssert.Contains(
                                RpgUiLocalization.Get("map.atlas.panel.rest_saved").Replace("{0}", string.Empty),
                                panel.StatusBannerText);
                        }
                        Assert.AreEqual(0, root.transform.childCount);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldAtlasHudPanel_PreviewsAll16RegionPairsAndCompletesFourRegionGrandCircuitWithZeroLeak()
        {
            var root = new GameObject("MapFourRegionAtlasGrandCircuitRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapWorldAtlasHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                RpgWorldMapId[] allRegions =
                {
                    RpgWorldMapId.EchoWell,
                    RpgWorldMapId.RedSaltHarbor,
                    RpgWorldMapId.MineCamp,
                    RpgWorldMapId.WhitewaterCrossing
                };

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: allRegions[0],
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.AreEqual(4, panel.DisplayedRegionRowCount);
                    Assert.AreEqual(4, panel.LastAtlasSummary.TotalRegions);
                    Assert.AreEqual(12, panel.TotalBounties);
                    StringAssert.Contains("【四境总览】", panel.AtlasSummaryText);

                    for (int originIdx = 0; originIdx < allRegions.Length; originIdx++)
                    {
                        RpgWorldMapId origin = allRegions[originIdx];
                        Assert.AreEqual(origin, boot.Driver.Facade.CurrentMapId);

                        // Preview shortest route to all 4 destinations from current origin.
                        for (int targetIdx = 0; targetIdx < allRegions.Length; targetIdx++)
                        {
                            RpgWorldMapId target = allRegions[targetIdx];
                            Assert.IsTrue(panel.TryPreviewShortestRouteTo(target, out RpgMapRegionPathPlan plan));
                            if (origin == target)
                            {
                                Assert.AreEqual(0, plan.Hops.Count);
                                Assert.AreEqual(0, plan.TotalTravelMinutesInGame);
                            }
                            else
                            {
                                Assert.GreaterOrEqual(plan.Hops.Count, 1);
                                Assert.Greater(plan.TotalTravelMinutesInGame, 0);
                            }
                        }

                        // Travel directly along the first hop of the shortest path to the next region in the circuit.
                        RpgWorldMapId nextStop = allRegions[(originIdx + 1) % allRegions.Length];
                        Assert.IsTrue(panel.TryPreviewShortestRouteTo(nextStop, out RpgMapRegionPathPlan nextPlan));
                        RpgWorldMapId firstHopMap = nextPlan.Hops[0].ToMap;
                        Assert.IsTrue(panel.TryClickTravelTo(firstHopMap));
                        if (firstHopMap != nextStop)
                        {
                            Assert.IsTrue(panel.TryClickTravelTo(nextStop));
                        }
                    }

                    // Completed full 4-region grand circuit back to EchoWell.
                    Assert.AreEqual(RpgWorldMapId.EchoWell, boot.Driver.Facade.CurrentMapId);
                    Assert.IsTrue(panel.Hide());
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
    }
}
