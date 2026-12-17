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
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("SaveSlotNarrowPortraitLayout");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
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
                        StringAssert.Contains(
                            RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "损坏已隔离" : "Corrupted, quarantined",
                            rowText);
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
                        AssertChineseRowActions(rows);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-portrait-list-zh", 320, 800);

                        Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1));
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(confirmOverwrite.gameObject.activeSelf);
                        Assert.IsTrue(cancelOverwrite.gameObject.activeSelf);
                        Assert.AreEqual(0.96f, status.rectTransform.anchorMax.x, 0.001f);
                        StringAssert.Contains("确定覆盖", panel.StatusText);
                        Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f, status.text);
                        AssertChineseRowActions(rows);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-portrait-confirm-zh", 320, 800);

                        // Short phone portrait (320x568) adapts height to 90% of viewport without clipping rows.
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(panel.IsNarrowPortraitLayout);
                        Assert.AreEqual(new Vector2(916f, 1534f), modal.sizeDelta);
                        AssertRowsFit(rows, 28);
                        AssertChineseRowActions(rows);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-portrait-short-list-zh", 320, 568);

                        Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1));
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(confirmOverwrite.gameObject.activeSelf);
                        Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f, status.text);
                        AssertChineseRowActions(rows);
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
                        AssertChineseRowActions(rows);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-legacy-restored-zh", 960, 540);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertChineseRowActions(RectTransform rows)
        {
            foreach (Transform child in rows)
            {
                if (!child.gameObject.activeInHierarchy)
                    continue;
                Assert.AreEqual("保存", child.Find("SaveButton/Text").GetComponent<Text>().text, child.name);
                Assert.AreEqual("读取", child.Find("LoadButton/Text").GetComponent<Text>().text, child.name);
                Assert.AreEqual("删除", child.Find("DeleteButton/Text").GetComponent<Text>().text, child.name);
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

        [Test]
        public void SaveSlotHudPanelLiveLocale_TranslatesRowActionsWithoutResettingRowsOrPendingDelete()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("SaveSlotLiveLocale");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var storage = new RpgMapInMemorySaveSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out _, out string slot1Err), slot1Err);

                    using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                    {
                        var canvas = root.transform.Find("MapSaveSlotHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("SaveSlotModalBox").GetComponent<RectTransform>();
                        var rows = modal.Find("SaveSlotRows").GetComponent<RectTransform>();
                        var confirmDelete = modal.Find("ConfirmDeleteButton").gameObject;
                        var cancelDelete = modal.Find("CancelDeleteButton").gameObject;
                        var confirmDeleteBtn = confirmDelete.GetComponent<Button>();
                        var cancelDeleteBtn = cancelDelete.GetComponent<Button>();
                        var confirmOverwriteBtn = modal.Find("ConfirmOverwriteButton").GetComponent<Button>();
                        var cancelOverwriteBtn = modal.Find("CancelOverwriteButton").GetComponent<Button>();
                        string storageKey = RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.Slot1);
                        Assert.IsTrue(storage.TryRead(storageKey, out string originalPayload));

                        Assert.IsTrue(panel.Show());
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();

                        Assert.IsTrue(panel.TryClickDelete(RpgMapSaveSlotId.Slot1));
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(confirmDelete.activeSelf);
                        Assert.IsTrue(cancelDelete.activeSelf);

                        var slotRow = rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot1);
                        Assert.IsNotNull(slotRow);
                        var saveBtn = slotRow.Find("SaveButton").GetComponent<Button>();
                        var loadBtn = slotRow.Find("LoadButton").GetComponent<Button>();
                        var deleteBtn = slotRow.Find("DeleteButton").GetComponent<Button>();
                        var saveAction = saveBtn.onClick;
                        var loadAction = loadBtn.onClick;
                        var deleteAction = deleteBtn.onClick;

                        AssertRowButtonCopy(saveBtn, "保存");
                        AssertRowButtonCopy(loadBtn, "读取");
                        AssertRowButtonCopy(deleteBtn, "删除");

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Canvas.ForceUpdateCanvases();
                        AssertRowButtonCopy(saveBtn, "Save");
                        AssertRowButtonCopy(loadBtn, "Load");
                        AssertRowButtonCopy(deleteBtn, "Delete");
                        AssertRowButtonCopy(confirmDeleteBtn, "Confirm delete");
                        AssertRowButtonCopy(cancelDeleteBtn, "Cancel");
                        Assert.AreEqual("Clear [Expedition save 1]? Your current expedition will not end.", panel.StatusText);
                        Assert.IsTrue(storage.TryRead(storageKey, out string stillPending));
                        Assert.AreEqual(originalPayload, stillPending);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-actions-320x568-en", 320, 568);

                        Assert.IsTrue(panel.IsVisible);
                        Assert.IsTrue(confirmDelete.activeSelf);
                        Assert.IsTrue(cancelDelete.activeSelf);
                        Assert.AreSame(slotRow, rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot1));
                        Assert.AreSame(saveAction, saveBtn.onClick);
                        Assert.AreSame(loadAction, loadBtn.onClick);
                        Assert.AreSame(deleteAction, deleteBtn.onClick);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Canvas.ForceUpdateCanvases();
                        AssertRowButtonCopy(saveBtn, "保存");
                        AssertRowButtonCopy(loadBtn, "读取");
                        AssertRowButtonCopy(deleteBtn, "删除");
                        AssertRowButtonCopy(confirmDeleteBtn, "确认删除");
                        AssertRowButtonCopy(cancelDeleteBtn, "取消");
                        StringAssert.Contains("确定清空【远征存档一】", panel.StatusText);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-actions-320x568-zh", 320, 568);
                        Assert.AreSame(slotRow, rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot1));
                        Assert.IsTrue(confirmDelete.activeSelf);
                        Assert.IsTrue(cancelDelete.activeSelf);

                        cancelDeleteBtn.onClick.Invoke();
                        Assert.IsFalse(confirmDelete.activeSelf);
                        Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1));
                        Assert.IsTrue(confirmOverwriteBtn.gameObject.activeSelf);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Canvas.ForceUpdateCanvases();
                        AssertRowButtonCopy(confirmOverwriteBtn, "Confirm overwrite");
                        AssertRowButtonCopy(cancelOverwriteBtn, "Cancel");
                        Assert.AreEqual("Overwrite [Expedition save 1]? The existing save will be replaced by your current progress.",
                            panel.StatusText);
                        Assert.IsTrue(storage.TryRead(storageKey, out stillPending));
                        Assert.AreEqual(originalPayload, stillPending);
                        Assert.AreSame(slotRow, rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot1));
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-overwrite-320x568-en", 320, 568);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Canvas.ForceUpdateCanvases();
                        AssertRowButtonCopy(confirmOverwriteBtn, "确认覆盖");
                        AssertRowButtonCopy(cancelOverwriteBtn, "取消");
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-save-slot-overwrite-320x568-zh", 320, 568);
                        cancelOverwriteBtn.onClick.Invoke();
                        Assert.IsFalse(confirmOverwriteBtn.gameObject.activeSelf);
                        Assert.IsTrue(storage.TryRead(storageKey, out stillPending));
                        Assert.AreEqual(originalPayload, stillPending);

                        foreach (float aspect in new[] { 320f / 800f, 16f / 9f })
                        {
                            panel.ApplyLayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            var row = rows.Find("SaveSlotRow_" + RpgMapSaveSlotId.Slot1);
                            Assert.IsNotNull(row);
                            var sBtn = row.Find("SaveButton").GetComponent<Button>();
                            var lBtn = row.Find("LoadButton").GetComponent<Button>();
                            var dBtn = row.Find("DeleteButton").GetComponent<Button>();

                            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                            Canvas.ForceUpdateCanvases();
                            AssertRowButtonCopy(sBtn, "Save");
                            AssertRowButtonCopy(lBtn, "Load");
                            AssertRowButtonCopy(dBtn, "Delete");

                            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                            Canvas.ForceUpdateCanvases();
                            AssertRowButtonCopy(sBtn, "保存");
                            AssertRowButtonCopy(lBtn, "读取");
                            AssertRowButtonCopy(dBtn, "删除");
                        }
                    }

                    // Disposed panel must stay unsubscribed from live locale changes.
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertRowButtonCopy(Button button, string expectedText)
        {
            var label = button.GetComponentInChildren<Text>(true);
            Assert.IsNotNull(label, button.name);
            Assert.AreEqual(expectedText, label.text, button.name);
            Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f, button.name + ":" + label.text);
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, button.name + ":" + label.text);
        }
    }
}
