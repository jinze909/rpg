using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapSaveSlotPortraitTouchTargetTests
    {
        private const float MinTouchTargetPx = 44f;

        [Test]
        public void SaveSlotHudPanel_NarrowPortraitButtons_Meet44PxTouchTargets_Chinese()
        {
            AssertNarrowPortraitTouchTargets(RpgUiLocalization.Chinese);
        }

        [Test]
        public void SaveSlotHudPanel_NarrowPortraitButtons_Meet44PxTouchTargets_English()
        {
            AssertNarrowPortraitTouchTargets(RpgUiLocalization.English);
        }

        private static void AssertNarrowPortraitTouchTargets(string language)
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("SaveSlotPortraitTouchTargets_" + language);
            try
            {
                RpgUiLocalization.SetLanguage(language);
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
                        var header = modal.Find("HeaderLabel").GetComponent<RectTransform>();
                        var status = modal.Find("StatusLabel").GetComponent<RectTransform>();
                        var rows = modal.Find("SaveSlotRows").GetComponent<RectTransform>();
                        var confirmOverwrite = modal.Find("ConfirmOverwriteButton").GetComponent<RectTransform>();
                        var cancelOverwrite = modal.Find("CancelOverwriteButton").GetComponent<RectTransform>();
                        var confirmDelete = modal.Find("ConfirmDeleteButton").GetComponent<RectTransform>();
                        var cancelDelete = modal.Find("CancelDeleteButton").GetComponent<RectTransform>();

                        Assert.IsTrue(panel.Show());

                        var viewports = new[]
                        {
                            (320, 568),
                            (320, 800),
                            (390, 844)
                        };

                        foreach (var (width, height) in viewports)
                        {
                            float scale = Mathf.Min(width / 960f, height / 540f);
                            float canvasWidth = width / scale;
                            float canvasHeight = height / scale;

                            panel.ApplyLayoutForViewportAspect((float)width / height);
                            Canvas.ForceUpdateCanvases();

                            Assert.IsTrue(panel.IsNarrowPortraitLayout, $"{width}x{height}");
                            Assert.LessOrEqual(modal.sizeDelta.x, canvasWidth + 0.5f, $"{width}x{height} modal width");
                            Assert.LessOrEqual(modal.sizeDelta.y, canvasHeight + 0.5f, $"{width}x{height} modal height");

                            Assert.Greater(header.anchorMin.y, status.anchorMax.y, $"{width}x{height} header/status");
                            Assert.Greater(status.anchorMin.y, confirmOverwrite.anchorMax.y, $"{width}x{height} status/confirm");
                            Assert.Greater(confirmOverwrite.anchorMin.y, rows.anchorMax.y, $"{width}x{height} confirm/rows");

                            Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1), $"{width}x{height} trigger overwrite");
                            Canvas.ForceUpdateCanvases();
                            AssertButtonMeetsTouchTarget(confirmOverwrite, scale, $"{width}x{height} ConfirmOverwrite");
                            AssertButtonMeetsTouchTarget(cancelOverwrite, scale, $"{width}x{height} CancelOverwrite");
                            Assert.Less(confirmOverwrite.anchorMax.x, cancelOverwrite.anchorMin.x, $"{width}x{height} overwrite pair");

                            if (width == 320 && height == 568)
                            {
                                string tag = language == RpgUiLocalization.Chinese ? "zh" : "en";
                                RpgFrameCapture.CaptureOverlayCanvasAt(
                                    canvas,
                                    "map-save-slot-actions-320x568-" + tag,
                                    320,
                                    568);
                            }

                            Assert.IsTrue(panel.TryClickDelete(RpgMapSaveSlotId.Slot1), $"{width}x{height} trigger delete");
                            Canvas.ForceUpdateCanvases();
                            AssertButtonMeetsTouchTarget(confirmDelete, scale, $"{width}x{height} ConfirmDelete");
                            AssertButtonMeetsTouchTarget(cancelDelete, scale, $"{width}x{height} CancelDelete");
                            Assert.Less(confirmDelete.anchorMax.x, cancelDelete.anchorMin.x, $"{width}x{height} delete pair");

                            Assert.AreEqual(4, panel.DisplayedSlotRowCount, $"{width}x{height} row count");
                            foreach (Transform child in rows)
                            {
                                if (!child.gameObject.activeInHierarchy)
                                    continue;

                                var rowLabel = child.Find("Label").GetComponent<Text>();
                                var saveBtn = child.Find("SaveButton").GetComponent<RectTransform>();
                                var loadBtn = child.Find("LoadButton").GetComponent<RectTransform>();
                                var deleteBtn = child.Find("DeleteButton").GetComponent<RectTransform>();

                                AssertButtonMeetsTouchTarget(saveBtn, scale, $"{width}x{height} {child.name}/Save");
                                AssertButtonMeetsTouchTarget(loadBtn, scale, $"{width}x{height} {child.name}/Load");
                                AssertButtonMeetsTouchTarget(deleteBtn, scale, $"{width}x{height} {child.name}/Delete");

                                Assert.Less(saveBtn.anchorMax.y, rowLabel.rectTransform.anchorMin.y, $"{width}x{height} {child.name} btn/label");
                                Assert.Less(saveBtn.anchorMax.x, loadBtn.anchorMin.x, $"{width}x{height} {child.name} save/load");
                                Assert.Less(loadBtn.anchorMax.x, deleteBtn.anchorMin.x, $"{width}x{height} {child.name} load/delete");
                                Assert.LessOrEqual(
                                    rowLabel.preferredHeight,
                                    rowLabel.rectTransform.rect.height + 1f,
                                    $"{width}x{height} {child.name} label fit: {rowLabel.text}");
                            }
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertButtonMeetsTouchTarget(RectTransform buttonRect, float scale, string label)
        {
            float screenWidth = buttonRect.rect.width * scale;
            float screenHeight = buttonRect.rect.height * scale;
            Assert.GreaterOrEqual(screenWidth, MinTouchTargetPx, $"{label} width={screenWidth:F2}px");
            Assert.GreaterOrEqual(screenHeight, MinTouchTargetPx, $"{label} height={screenHeight:F2}px");

            var text = buttonRect.Find("Text").GetComponent<Text>();
            Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 1f, $"{label} text width: {text.text}");
            Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f, $"{label} text height: {text.text}");
        }
    }
}
