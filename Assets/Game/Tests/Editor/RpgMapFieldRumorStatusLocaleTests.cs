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
    }
}
