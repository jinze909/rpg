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
    }
}
