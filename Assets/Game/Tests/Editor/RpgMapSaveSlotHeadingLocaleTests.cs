using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapSaveSlotHeadingLocaleTests
    {
        [Test]
        public void SaveSlotHeadingLocalizesLiveAndUpdatesValidCountWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapSaveSlotHeadingLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var storage = new RpgMapInMemorySaveSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager);
                    try
                    {
                        Assert.IsTrue(panel.Show());
                        var canvas = root.transform.Find("MapSaveSlotHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("SaveSlotModalBox");
                        var header = modal.Find("HeaderLabel").GetComponent<Text>();
                        var rows = modal.Find("SaveSlotRows");
                        Assert.AreEqual(4, rows.childCount);

                        Assert.AreEqual("world-map 大世界远征存档簿（有效档位 0/4）", panel.HeaderText);
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f, header.text);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-heading-320x568-zh", 320, 568);

                        Transform firstRow = rows.GetChild(0);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual("world-map expedition save book (0/4 valid slots)", panel.HeaderText);
                        Assert.AreSame(firstRow, rows.GetChild(0));
                        Canvas.ForceUpdateCanvases();
                        Assert.IsFalse(header.resizeTextForBestFit);
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f, header.text);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-heading-320x568-en", 320, 568);

                        Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1));
                        Assert.AreEqual("world-map expedition save book (1/4 valid slots)", panel.HeaderText);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f, header.text);

                        Transform savedFirstRow = rows.GetChild(0);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual("world-map 大世界远征存档簿（有效档位 1/4）", panel.HeaderText);
                        Assert.AreSame(savedFirstRow, rows.GetChild(0));
                    }
                    finally
                    {
                        panel.Dispose();
                    }

                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SaveSlotStatusBannersLocalizeLiveWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapSaveSlotStatusLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var storage = new RpgMapInMemorySaveSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                {
                    Assert.IsTrue(panel.Show());
                    var rows = root.transform.Find("MapSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows");
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(35);

                    Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1));
                    string mapZh = manager.InspectSlot(RpgMapSaveSlotId.Slot1).MapDisplayNameZh;
                    Assert.AreEqual(
                        string.Format(RpgUiLocalization.Get("map.save_slot.status.saved"),
                            RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(RpgMapSaveSlotId.Slot1), mapZh, 35),
                        panel.StatusText);

                    Transform rowBeforeSwitch = rows.GetChild(0);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreEqual(
                        string.Format(RpgUiLocalization.Get("map.save_slot.status.saved"),
                            RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(RpgMapSaveSlotId.Slot1), mapZh, 35),
                        panel.StatusText);
                    Assert.AreSame(rowBeforeSwitch, rows.GetChild(0));

                    Assert.IsTrue(panel.TryClickLoad(RpgMapSaveSlotId.Slot1));
                    Assert.AreEqual(
                        string.Format(RpgUiLocalization.Get("map.save_slot.status.loaded"),
                            RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(RpgMapSaveSlotId.Slot1), mapZh, 35),
                        panel.StatusText);

                    Transform rowBeforeDelete = rows.GetChild(0);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreEqual(
                        string.Format(RpgUiLocalization.Get("map.save_slot.status.loaded"),
                            RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(RpgMapSaveSlotId.Slot1), mapZh, 35),
                        panel.StatusText);
                    Assert.AreSame(rowBeforeDelete, rows.GetChild(0));

                    Assert.IsTrue(panel.TryClickDelete(RpgMapSaveSlotId.Slot1));
                    Assert.IsTrue(panel.TryClickConfirmDelete());
                    Assert.AreEqual(
                        string.Format(RpgUiLocalization.Get("map.save_slot.status.deleted"),
                            RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(RpgMapSaveSlotId.Slot1)),
                        panel.StatusText);

                    Transform rowAfterDelete = rows.GetChild(0);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreEqual(
                        string.Format(RpgUiLocalization.Get("map.save_slot.status.deleted"),
                            RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(RpgMapSaveSlotId.Slot1)),
                        panel.StatusText);
                    Assert.AreSame(rowAfterDelete, rows.GetChild(0));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SaveSlotRowsLocalizeLiveWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapSaveSlotRowsLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var storage = new RpgMapInMemorySaveSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out _, out string err, "补给点"), err);
                    storage.Write(RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.Slot2), "{corrupt-save-payload");

                    using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                    {
                        Assert.IsTrue(panel.Show());
                        var rows = root.transform.Find("MapSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows");
                        Transform validRow = rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot1);
                        Transform corruptRow = rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot2);
                        Transform emptyRow = rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot3);
                        Assert.IsNotNull(validRow);
                        Assert.IsNotNull(corruptRow);
                        Assert.IsNotNull(emptyRow);

                        Text validLabel = validRow.Find("Label").GetComponent<Text>();
                        Text corruptLabel = corruptRow.Find("Label").GetComponent<Text>();
                        Text emptyLabel = emptyRow.Find("Label").GetComponent<Text>();

                        StringAssert.StartsWith("[远征存档一] ", validLabel.text);
                        StringAssert.Contains("盐银 ", validLabel.text);
                        StringAssert.Contains("记录时间：", validLabel.text);
                        StringAssert.Contains("备注：补给点", validLabel.text);
                        StringAssert.Contains("[损坏已隔离]", corruptLabel.text);
                        StringAssert.Contains("空档位", emptyLabel.text);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreSame(validRow, rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot1));
                        Assert.AreSame(corruptRow, rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot2));
                        Assert.AreSame(emptyRow, rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot3));
                        StringAssert.StartsWith("[Expedition save 1] ", validLabel.text);
                        StringAssert.Contains("Salt silver ", validLabel.text);
                        StringAssert.Contains("Saved at: ", validLabel.text);
                        StringAssert.Contains("Note: 补给点", validLabel.text);
                        StringAssert.Contains("[Corrupted, quarantined]", corruptLabel.text);
                        StringAssert.Contains("Empty slot", emptyLabel.text);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreSame(validRow, rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot1));
                        StringAssert.StartsWith("[远征存档一] ", validLabel.text);
                        StringAssert.Contains("[损坏已隔离]", corruptLabel.text);
                        StringAssert.Contains("空档位", emptyLabel.text);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }
    }
}
