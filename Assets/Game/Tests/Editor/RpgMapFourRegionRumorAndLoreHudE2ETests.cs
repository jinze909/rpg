using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionRumorAndLoreHudE2ETests
    {
        [Test]
        public void AllFourRegions_RumorTrackingRejectsStaleMapAndRestoredUnheardRumor()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                var origin = specs[i].MapId;
                var destination = specs[(i + 1) % specs.Count].MapId;
                for (int inputPath = 0; inputPath < 3; inputPath++)
                {
                    var root = new GameObject("RumorStaleTracking_" + origin + "_" + inputPath);
                    try
                    {
                        using (var boot = new RpgMapSceneBootstrapper(
                            initialMapId: origin, overrideTileSlices: new Sprite[] { null }))
                        using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                        {
                            var npc = RpgMapLivingWorldCatalog.GetFieldNpcs(origin)[0];
                            var tile = new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f);
                            string unheardSave = boot.ExportSaveJson();
                            Assert.IsNotEmpty(unheardSave);
                            Assert.IsTrue(boot.Driver.Facade.ActivityDirector.LivingWorld.TryTalkToNearbyNpc(
                                tile, 4f, out _, out _, out _));
                            Assert.IsTrue(panel.Show());
                            Assert.AreEqual(1, panel.HeardRumorCount);
                            var oldButton = root.transform.Find(
                                "MapFieldRumorAndLoreHudPanel/RumorLoreModalBox/RumorLoreRows/RumorRow_" +
                                npc.Id + "/TrackButton").GetComponent<UnityEngine.UI.Button>();
                            Assert.IsTrue(oldButton.IsInteractable());

                            if (inputPath == 2)
                                Assert.IsTrue(boot.SwitchMap(destination));
                            else
                            {
                                Assert.IsTrue(boot.TryImportSaveJson(unheardSave, out string error), error);
                                Assert.AreEqual(origin, boot.Driver.Facade.CurrentMapId);
                                Assert.IsFalse(boot.Store.TryGetValue(npc.RumorMakinomKey, out int heard) && heard == 1);
                            }

                            var tracker = boot.Driver.Facade.Session.Host.Tracker;
                            string before = tracker.TrackedMarkerId;
                            if (inputPath == 0)
                                Assert.IsFalse(panel.TryClickTrackRumorTarget(npc.Id));
                            else
                                oldButton.onClick.Invoke();

                            Assert.AreEqual(before, tracker.TrackedMarkerId);
                            StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "请确认后重新追踪" : "rumor log has changed", panel.StatusText);
                            var spec = boot.Driver.Facade.Session.Host.Layout.Spec;
                            string expectedMapName = RpgUiLocalization.Language == RpgUiLocalization.Chinese
                                ? spec.DisplayNameZh : spec.DisplayNameEn;
                            StringAssert.Contains(expectedMapName, panel.HeaderText);
                            Assert.AreEqual(0, panel.HeardRumorCount);
                            Assert.IsFalse(panel.TryClickTrackRumorTarget(npc.Id));

                            if (inputPath != 2)
                            {
                                Assert.IsTrue(boot.Driver.Facade.ActivityDirector.LivingWorld.TryTalkToNearbyNpc(
                                    tile, 4f, out _, out _, out _));
                                panel.Refresh();
                                Assert.IsTrue(panel.TryClickTrackRumorTarget(npc.Id));
                                Assert.AreEqual(npc.RumorTargetMarkerId, tracker.TrackedMarkerId);
                                StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "罗盘追踪" : "on the compass", panel.StatusText);
                            }
                        }
                        Assert.AreEqual(0, root.transform.childCount);
                    }
                    finally
                    {
                        Object.DestroyImmediate(root);
                    }
                }
            }
        }

        [Test]
        public void FieldRumorAndLoreHudPanel_TracksHeardRumorsAndInspectedStorySpotsAcrossAllFourRegionsWithZeroLeak()
        {
            var root = new GameObject("MapFourRegionRumorLoreE2ERoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                RpgWorldMapId[] regions =
                {
                    RpgWorldMapId.EchoWell,
                    RpgWorldMapId.RedSaltHarbor,
                    RpgWorldMapId.WhitewaterCrossing,
                    RpgWorldMapId.MineCamp
                };

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: regions[0],
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());

                    for (int i = 0; i < regions.Length; i++)
                    {
                        RpgWorldMapId mapId = regions[i];
                        if (i > 0)
                        {
                            Assert.IsTrue(boot.SwitchMap(mapId));
                            Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.FieldRumors));
                        }

                        Assert.AreEqual(6, panel.TotalRumorCount);
                        Assert.AreEqual(4, panel.TotalStorySpotCount);
                        StringAssert.Contains("【风土与传闻】", panel.ProgressSummaryText);
                        Assert.IsNotEmpty(panel.NearestUndiscoveredId);

                        // Hear first NPC rumor in this region and track its target landmark.
                        IReadOnlyList<RpgFieldNpcDef> npcs = RpgMapLivingWorldCatalog.GetFieldNpcs(mapId);
                        RpgFieldNpcDef firstNpc = npcs[0];
                        Assert.IsTrue(boot.Driver.Facade.ActivityDirector.LivingWorld.TryTalkToNearbyNpc(
                            new Vector2(firstNpc.Tile.x + 0.5f, firstNpc.Tile.y + 0.5f),
                            4f,
                            out _,
                            out _,
                            out _));

                        panel.Refresh();
                        Assert.AreEqual(1, panel.HeardRumorCount);
                        Assert.AreEqual(5, panel.LastProgressSummary.RemainingRumorCount);
                        Assert.IsTrue(panel.TryClickTrackRumorTarget(firstNpc.Id));
                        Assert.AreEqual(firstNpc.RumorTargetMarkerId, boot.Driver.Facade.Session.Host.Tracker.TrackedMarkerId);

                        // Switch to StorySpots tab, inspect nearest uninspected spot, verify counter & nearest update.
                        Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                        Assert.AreEqual(4, panel.DisplayedRowCount);
                        string nearestSpotId = panel.NearestUndiscoveredId;
                        Assert.IsNotEmpty(nearestSpotId);

                        IReadOnlyList<RpgStorySpotDef> spots = RpgMapLivingWorldCatalog.GetStorySpots(mapId);
                        RpgStorySpotDef targetSpot = spots[0];
                        for (int s = 0; s < spots.Count; s++)
                        {
                            if (spots[s].Id == nearestSpotId)
                            {
                                targetSpot = spots[s];
                                break;
                            }
                        }

                        Assert.IsTrue(boot.Driver.Facade.ActivityDirector.LivingWorld.TryInspectNearbyStorySpot(
                            new Vector2(targetSpot.Tile.x + 0.5f, targetSpot.Tile.y + 0.5f),
                            4f,
                            out _,
                            out _));

                        panel.Refresh();
                        Assert.AreEqual(1, panel.InspectedStorySpotCount);
                        Assert.AreEqual(3, panel.LastProgressSummary.RemainingStorySpotCount);
                        Assert.AreNotEqual(nearestSpotId, panel.NearestUndiscoveredId);
                    }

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
