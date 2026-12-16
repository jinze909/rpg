using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFieldRumorStatusLocaleTests
    {
        [Test]
        public void TrackedAndStaleStatusTextUpdatesLiveAcrossLocalesAndAdaptsPortraitFontSize()
        {
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("FieldRumorStatusLocaleTestRoot");
            try
            {
                var specs = RpgExpandedWorldScale.AllSpecs;
                Assert.GreaterOrEqual(specs.Count, 2);
                var origin = specs[0].MapId;
                var destination = specs[1].MapId;

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: origin,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    var modal = root.transform.Find("MapFieldRumorAndLoreHudPanel/RumorLoreModalBox");
                    var statusLabel = modal.Find("StatusLabel").GetComponent<Text>();

                    Assert.IsTrue(panel.Show(RpgMapRumorLoreTab.FieldRumors));
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(30, statusLabel.fontSize);

                    // Hear the first rumor and track its target in English.
                    var npcs = RpgMapLivingWorldCatalog.GetFieldNpcs(origin);
                    Assert.Greater(npcs.Count, 0);
                    var firstNpc = npcs[0];
                    var npcTile = new Vector2(firstNpc.Tile.x + 0.5f, firstNpc.Tile.y + 0.5f);
                    Assert.IsTrue(boot.Driver.Facade.ActivityDirector.LivingWorld.TryTalkToNearbyNpc(
                        npcTile, 4f, out _, out _, out _));

                    panel.Refresh();
                    Assert.IsTrue(panel.TryClickTrackRumorTarget(firstNpc.Id));
                    StringAssert.Contains("on the compass", panel.StatusText);
                    StringAssert.Contains("Rumor target [", panel.StatusText);

                    // Switching to Chinese updates the tracked status text and portrait font size live.
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("罗盘追踪", panel.StatusText);
                    StringAssert.Contains("已将传闻目标【", panel.StatusText);
                    Assert.AreEqual(42, statusLabel.fontSize);

                    // Switching back to English restores English tracked text and portrait font size.
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("on the compass", panel.StatusText);
                    Assert.AreEqual(30, statusLabel.fontSize);

                    // Trigger stale view status by switching map without refreshing panel first.
                    Assert.IsTrue(boot.SwitchMap(destination));
                    Assert.IsFalse(panel.TryClickTrackRumorTarget(firstNpc.Id));
                    StringAssert.Contains("rumor log has changed", panel.StatusText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("请确认后重新追踪", panel.StatusText);
                    Assert.AreEqual(42, statusLabel.fontSize);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("rumor log has changed", panel.StatusText);
                    Assert.AreEqual(30, statusLabel.fontSize);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RumorAndLoreRowsLocalizeLiveWithoutRebuildingRows()
        {
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("FieldRumorRowsLocaleRoot");
            try
            {
                var origin = RpgExpandedWorldScale.AllSpecs[0].MapId;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: origin,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    var npcs = RpgMapLivingWorldCatalog.GetFieldNpcs(origin);
                    var spots = RpgMapLivingWorldCatalog.GetStorySpots(origin);
                    Assert.GreaterOrEqual(npcs.Count, 2);
                    Assert.GreaterOrEqual(spots.Count, 2);

                    var livingWorld = boot.Driver.Facade.ActivityDirector.LivingWorld;
                    Assert.IsTrue(livingWorld.TryTalkToNearbyNpc(
                        new Vector2(npcs[0].Tile.x + 0.5f, npcs[0].Tile.y + 0.5f), 4f, out _, out _, out _));
                    Assert.IsTrue(livingWorld.TryInspectNearbyStorySpot(
                        new Vector2(spots[0].Tile.x + 0.5f, spots[0].Tile.y + 0.5f), 4f, out _, out _));

                    Assert.IsTrue(panel.Show(RpgMapRumorLoreTab.FieldRumors));
                    Transform rows = root.transform.Find("MapFieldRumorAndLoreHudPanel/RumorLoreModalBox/RumorLoreRows");
                    Assert.IsNotNull(rows);

                    Transform heardRow = rows.Find("RumorRow_" + npcs[0].Id);
                    Transform unheardRow = rows.Find("RumorRow_" + npcs[1].Id);
                    Assert.IsNotNull(heardRow);
                    Assert.IsNotNull(unheardRow);
                    Text heardTitle = heardRow.Find("Title").GetComponent<Text>();
                    Text heardDetail = heardRow.Find("Detail").GetComponent<Text>();
                    Text unheardTitle = unheardRow.Find("Title").GetComponent<Text>();
                    Text unheardDetail = unheardRow.Find("Detail").GetComponent<Text>();

                    StringAssert.StartsWith("已打听", heardTitle.text);
                    StringAssert.StartsWith("未打听", unheardTitle.text);
                    StringAssert.Contains("前往交谈获取线索", unheardDetail.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(rows.Find("RumorRow_" + npcs[0].Id), Is.SameAs(heardRow));
                    Assert.That(rows.Find("RumorRow_" + npcs[1].Id), Is.SameAs(unheardRow));
                    StringAssert.StartsWith("Heard", heardTitle.text);
                    StringAssert.StartsWith("Not heard", unheardTitle.text);
                    StringAssert.Contains("Go and talk for a lead", unheardDetail.text);
                    if (!string.IsNullOrEmpty(npcs[0].RumorTargetMarkerId))
                    {
                        StringAssert.Contains("Trackable landmark: ", heardDetail.text);
                    }

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(rows.Find("RumorRow_" + npcs[0].Id), Is.SameAs(heardRow));
                    StringAssert.StartsWith("已打听", heardTitle.text);
                    StringAssert.StartsWith("未打听", unheardTitle.text);

                    Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                    Transform inspectedRow = rows.Find("LoreRow_" + spots[0].Id);
                    Transform uninspectedRow = rows.Find("LoreRow_" + spots[1].Id);
                    Assert.IsNotNull(inspectedRow);
                    Assert.IsNotNull(uninspectedRow);
                    Text inspectedTitle = inspectedRow.Find("Title").GetComponent<Text>();
                    Text uninspectedTitle = uninspectedRow.Find("Title").GetComponent<Text>();
                    Text uninspectedDetail = uninspectedRow.Find("Detail").GetComponent<Text>();

                    StringAssert.StartsWith("已勘察", inspectedTitle.text);
                    StringAssert.StartsWith("未勘察", uninspectedTitle.text);
                    StringAssert.Contains("靠近后调查", uninspectedDetail.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(rows.Find("LoreRow_" + spots[0].Id), Is.SameAs(inspectedRow));
                    Assert.That(rows.Find("LoreRow_" + spots[1].Id), Is.SameAs(uninspectedRow));
                    StringAssert.StartsWith("Surveyed", inspectedTitle.text);
                    StringAssert.StartsWith("Not surveyed", uninspectedTitle.text);
                    StringAssert.Contains("Get close to investigate", uninspectedDetail.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(rows.Find("LoreRow_" + spots[0].Id), Is.SameAs(inspectedRow));
                    StringAssert.StartsWith("已勘察", inspectedTitle.text);
                    StringAssert.StartsWith("未勘察", uninspectedTitle.text);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }
    }
}
