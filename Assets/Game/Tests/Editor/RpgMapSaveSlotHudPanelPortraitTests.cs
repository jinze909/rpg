using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapSaveSlotHudPanelPortraitTests
    {
        [Test]
        public void SaveSlotHudPanel_NarrowPortraitLayout_FitsRowsConfirmationAndRestoresLegacy()
        {
            var root = new GameObject("SaveSlotNarrowPortraitLayout");
            try
            {
                var storage = new RpgMapInMemorySaveSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.AutoSave, out _, out string autoErr), autoErr);
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out _, out string slot1Err), slot1Err);
                    storage.Write(RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.Slot2), "{corrupt-save-payload");

                    using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                    {
                        var canvas = root.transform.Find("MapSaveSlotHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("SaveSlotModalBox").GetComponent<RectTransform>();
                        var header = modal.Find("HeaderLabel").GetComponent<Text>();
                        var status = modal.Find("StatusLabel").GetComponent<Text>();
                        var rows = modal.Find("SaveSlotRows").GetComponent<RectTransform>();
                        var confirmOverwrite = modal.Find("ConfirmOverwriteButton").GetComponent<RectTransform>();
                        var cancelOverwrite = modal.Find("CancelOverwriteButton").GetComponent<RectTransform>();
                        var confirmDelete = modal.Find("ConfirmDeleteButton").GetComponent<RectTransform>();
                        var cancelDelete = modal.Find("CancelDeleteButton").GetComponent<RectTransform>();

                        Assert.IsTrue(panel.Show());
                        panel.ApplyLayoutForViewportAspect(320f / 800f);
                        Canvas.ForceUpdateCanvases();

                        Assert.IsTrue(panel.IsNarrowPortraitLayout);
                        Assert.AreEqual(new Vector2(916f, 2160f), modal.sizeDelta);
                        Assert.AreEqual(34, header.fontSize);
                        Assert.AreEqual(28, status.fontSize);
                        Assert.AreEqual(30, confirmOverwrite.Find("Text").GetComponent<Text>().fontSize);
                        Assert.AreEqual(30, cancelOverwrite.Find("Text").GetComponent<Text>().fontSize);
                        Assert.AreEqual(4, panel.DisplayedSlotRowCount);
                        var quarantined = rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot2);
                        Assert.IsNotNull(quarantined);
                        string rowText = quarantined.Find("Label").GetComponent<Text>().text;
                        StringAssert.Contains("损坏已隔离", rowText);
                        StringAssert.DoesNotContain("JSON", rowText);
                        StringAssert.DoesNotContain("corrupt-save-payload", rowText);
                        Assert.IsFalse(quarantined.Find("LoadButton").GetComponent<Button>().interactable);
                        var valid = rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot1);
                        Assert.IsTrue(valid.Find("LoadButton").GetComponent<Button>().interactable);
                        Assert.Less(confirmOverwrite.anchorMax.y, status.rectTransform.anchorMin.y);
                        Assert.Greater(confirmOverwrite.anchorMin.y, rows.anchorMax.y);
                        Assert.Less(confirmOverwrite.anchorMax.x, cancelOverwrite.anchorMin.x);
                        Assert.Less(confirmDelete.anchorMax.x, cancelDelete.anchorMin.x);

                        AssertRowsFit(rows, 28);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-portrait-list-zh", 320, 800);

                        Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1));
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(confirmOverwrite.gameObject.activeSelf);
                        Assert.IsTrue(cancelOverwrite.gameObject.activeSelf);
                        Assert.AreEqual(0.96f, status.rectTransform.anchorMax.x, 0.001f);
                        StringAssert.Contains("确定覆盖", panel.StatusText);
                        Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f, status.text);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-portrait-confirm-zh", 320, 800);

                        // Short phone portrait (320x568) adapts height to 90% of viewport without clipping rows.
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(panel.IsNarrowPortraitLayout);
                        Assert.AreEqual(new Vector2(916f, 1534f), modal.sizeDelta);
                        AssertRowsFit(rows, 28);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-portrait-short-list-zh", 320, 568);

                        Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1));
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(confirmOverwrite.gameObject.activeSelf);
                        Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f, status.text);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-portrait-short-confirm-zh", 320, 568);

                        // Invalid aspect values must not disturb active narrow-portrait state.
                        panel.ApplyLayoutForViewportAspect(float.NaN);
                        panel.ApplyLayoutForViewportAspect(float.PositiveInfinity);
                        panel.ApplyLayoutForViewportAspect(0f);
                        panel.ApplyLayoutForViewportAspect(-0.4f);
                        Assert.IsTrue(panel.IsNarrowPortraitLayout);

                        // Restoring 16:9 returns legacy geometry and font sizes cleanly.
                        panel.ApplyLayoutForViewportAspect(16f / 9f);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsFalse(panel.IsNarrowPortraitLayout);
                        Assert.AreEqual(new Vector2(900f, 510f), modal.sizeDelta);
                        Assert.AreEqual(18, header.fontSize);
                        Assert.AreEqual(16, status.fontSize);
                        Assert.AreEqual(4, panel.DisplayedSlotRowCount);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-legacy-restored-zh", 960, 540);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertRowsFit(RectTransform rows, int expectedFontSize)
        {
            float previousBottom = 0f;
            foreach (Transform child in rows)
            {
                if (!child.gameObject.activeInHierarchy)
                    continue;
                var rect = child.GetComponent<RectTransform>();
                Assert.LessOrEqual(rect.anchoredPosition.y, previousBottom + 0.1f, child.name);
                previousBottom = rect.anchoredPosition.y - rect.rect.height;
                Assert.GreaterOrEqual(previousBottom, -rows.rect.height - 0.1f, child.name);

                var rowLabel = child.Find("Label").GetComponent<Text>();
                var saveBtn = child.Find("SaveButton").GetComponent<RectTransform>();
                var loadBtn = child.Find("LoadButton").GetComponent<RectTransform>();
                var deleteBtn = child.Find("DeleteButton").GetComponent<RectTransform>();
                Assert.AreEqual(expectedFontSize, rowLabel.fontSize, child.name);
                Assert.AreEqual(expectedFontSize, saveBtn.Find("Text").GetComponent<Text>().fontSize, child.name);
                Assert.AreEqual(expectedFontSize, loadBtn.Find("Text").GetComponent<Text>().fontSize, child.name);
                Assert.AreEqual(expectedFontSize, deleteBtn.Find("Text").GetComponent<Text>().fontSize, child.name);
                Assert.Less(saveBtn.anchorMax.y, rowLabel.rectTransform.anchorMin.y, child.name);
                Assert.Less(saveBtn.anchorMax.x, loadBtn.anchorMin.x, child.name);
                Assert.Less(loadBtn.anchorMax.x, deleteBtn.anchorMin.x, child.name);
                Assert.LessOrEqual(rowLabel.preferredHeight, rowLabel.rectTransform.rect.height + 1f, rowLabel.text);
            }
        }
    }
}
