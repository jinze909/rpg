using System;
using System.Collections;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapSaveSlotHudPanelTests
    {
        [UnityTest]
        public IEnumerator SaveBookFocusStartsInThePanelAndDeleteOrOverwriteDefaultsToCancel()
        {
            // EventSystem only registers enabled instances in the live player
            // lifecycle. Creating one during an EditMode [Test] does not do that.
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
                UnityEditor.SceneManagement.NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            ExerciseSaveBookFocusInPlayMode();
            yield return null;
            yield return new ExitPlayMode();
        }

        private static void ExerciseSaveBookFocusInPlayMode()
        {
            var previous = EventSystem.current;
            var root = new GameObject("Save book focus path");
            var events = root.AddComponent<EventSystem>();
            EventSystem.current = events;
            try
            {
                Assert.That(EventSystem.current, Is.SameAs(events),
                    "The play-mode EventSystem must be active before opening the save book.");
                var storage = new RpgMapInMemorySaveSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                var slot = RpgMapSaveSlotId.Slot1;
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                {
                    Assert.That(manager.TrySaveSlot(boot, slot, out _, out string error), Is.True, error);
                    Assert.That(panel.Show(), Is.True);
                    Assert.That(events.currentSelectedGameObject, Is.Not.Null, "Opening must establish usable focus.");
                    Assert.That(events.currentSelectedGameObject.name, Is.EqualTo("LoadButton"));
                    Assert.That(events.currentSelectedGameObject.transform.parent.name, Is.EqualTo("SaveSlotRow_Slot1"));
                    var key = RpgMapSaveSlotManager.GetStorageKey(slot);
                    Assert.That(storage.TryRead(key, out string original), Is.True);
                    var beforeRefresh = events.currentSelectedGameObject;
                    panel.Refresh();
                    Assert.That(events.currentSelectedGameObject, Is.Not.SameAs(beforeRefresh));
                    Assert.That(events.currentSelectedGameObject.name, Is.EqualTo("LoadButton"));

                    Assert.That(panel.TryClickDelete(slot), Is.True);
                    var cancelDelete = events.currentSelectedGameObject.GetComponent<Button>();
                    Assert.That(cancelDelete.name, Is.EqualTo("CancelDeleteButton"));
                    Assert.That(cancelDelete.targetGraphic.canvasRenderer.GetColor(),
                        Is.EqualTo(cancelDelete.colors.selectedColor));
                    Assert.That(cancelDelete.colors.selectedColor,
                        Is.Not.EqualTo(cancelDelete.colors.normalColor));
                    Assert.That(cancelDelete.FindSelectableOnLeft().name, Is.EqualTo("ConfirmDeleteButton"));
                    Assert.That(cancelDelete.FindSelectableOnDown(), Is.Null);
                    var canvas = root.transform.Find("MapSaveSlotHudPanel").GetComponent<Canvas>();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-save-book-delete-cancel-focus");
                    Assert.That(ExecuteEvents.Execute(cancelDelete.gameObject, new BaseEventData(events),
                        ExecuteEvents.submitHandler), Is.True);
                    Assert.That(events.currentSelectedGameObject.name, Is.EqualTo("DeleteButton"));
                    Assert.That(manager.InspectSlot(slot).IsOccupied, Is.True);

                    Assert.That(panel.TryClickSave(slot), Is.True);
                    var cancelOverwrite = events.currentSelectedGameObject.GetComponent<Button>();
                    Assert.That(cancelOverwrite.name, Is.EqualTo("CancelOverwriteButton"));
                    Assert.That(cancelOverwrite.targetGraphic.canvasRenderer.GetColor(),
                        Is.EqualTo(cancelOverwrite.colors.selectedColor));
                    Assert.That(cancelOverwrite.FindSelectableOnLeft().name, Is.EqualTo("ConfirmOverwriteButton"));
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-save-book-overwrite-cancel-focus");
                    Assert.That(ExecuteEvents.Execute(cancelOverwrite.gameObject, new BaseEventData(events),
                        ExecuteEvents.submitHandler), Is.True);
                    Assert.That(storage.TryRead(key, out string unchanged), Is.True);
                    Assert.That(unchanged, Is.EqualTo(original));
                    Assert.That(events.currentSelectedGameObject.name, Is.EqualTo("SaveButton"));
                    Assert.That(panel.Hide(), Is.True);
                    Assert.That(events.currentSelectedGameObject, Is.Null);

                    var opener = new GameObject("OpenSaveBook", typeof(RectTransform), typeof(Button));
                    opener.transform.SetParent(root.transform, false);
                    events.SetSelectedGameObject(opener);
                    Assert.That(panel.Show(), Is.True);
                    Assert.That(events.currentSelectedGameObject, Is.Not.SameAs(opener));
                    // A duplicate show call must not record the panel as its own opener.
                    Assert.That(panel.Show(), Is.True);
                    Assert.That(panel.Hide(), Is.True);
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(opener));

                    Assert.That(panel.Show(), Is.True);
                    opener.GetComponent<Button>().interactable = false;
                    Assert.That(panel.Hide(), Is.True);
                    Assert.That(events.currentSelectedGameObject, Is.Null);
                }
            }
            finally
            {
                events.enabled = false;
                if (previous != null)
                    EventSystem.current = previous;
                UnityEngine.Object.Destroy(root);
            }
        }

        private sealed class ChangingSlotStorage : IRpgMapSaveSlotStorage
        {
            private readonly RpgMapInMemorySaveSlotStorage _inner = new RpgMapInMemorySaveSlotStorage();
            public string TargetKey;
            public string ReplaceAfterRead;
            public bool ThrowOnRead;
            public bool ThrowOnWrite;
            public int MutationCount;
            public bool TryRead(string key, out string payload)
            {
                if (key == TargetKey && ThrowOnRead)
                    throw new InvalidOperationException("slot unavailable");
                bool found = _inner.TryRead(key, out payload);
                if (key == TargetKey && ReplaceAfterRead != null)
                {
                    _inner.Write(key, ReplaceAfterRead);
                    ReplaceAfterRead = null;
                }
                return found;
            }
            public void Write(string key, string payload)
            {
                if (key == TargetKey && ThrowOnWrite)
                    throw new InvalidOperationException("slot write unavailable");
                MutationCount++;
                _inner.Write(key, payload);
            }
            public void Delete(string key) { MutationCount++; _inner.Delete(key); }
        }

        [Test]
        public void RepeatSaveShowsSealOnlyAfterThePlayerConfirmsAndStorageVerifies()
        {
            var root = new GameObject("Live save feedback path");
            var toastHost = new GameObject("Manual seal harness");
            string previousLanguage = RpgUiLocalization.Language;
            var instance = typeof(RpgLiveSaveSealAndJournalToastOverhaul).GetField("activeInstance",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(instance, Is.Not.Null);
            object previous = instance.GetValue(null);
            try
            {
                var toast = toastHost.AddComponent<RpgLiveSaveSealAndJournalToastOverhaul>();
                // EditMode does not run RuntimeInitializeOnLoadMethod. Route the
                // exact production static call to a real toast component here.
                instance.SetValue(null, toast);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var storage = new ChangingSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                {
                    Assert.That(panel.Show(), Is.True);
                    Assert.That(toast.CurrentLabel, Is.Empty);
                    Assert.That(panel.TryClickSave(slot), Is.True);
                    toast.StepToast(0.55f);
                    Assert.That(toast.CurrentLabel, Is.EqualTo("已封存记录"));
                    Assert.That(toast.IsToastVisible, Is.True);
                    string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                    Assert.That(storage.TryRead(key, out string original), Is.True);
                    var canvas = toastHost.GetComponentInChildren<Canvas>(true);
                    var label = canvas.GetComponentInChildren<UnityEngine.UI.Text>(true);
                    Assert.That(label.font, Is.SameAs(Resources.Load<Font>("Fonts/RpgCjk")));
                    Assert.That(label.raycastTarget, Is.False);
                    Assert.That(canvas.pixelPerfect, Is.True);
                    Assert.That(canvas.GetComponent<UnityEngine.UI.CanvasScaler>().uiScaleMode,
                        Is.EqualTo(UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize));
                    Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(20));
                    Canvas.ForceUpdateCanvases();
                    Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height));
                    Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width));
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-manual-save-seal-confirmed-zh");

                    toast.ClearToast();
                    Assert.That(panel.TryClickSave(slot), Is.True);
                    toast.StepToast(0.55f);
                    Assert.That(toast.IsToastVisible, Is.False, "An unconfirmed overwrite must not show success.");
                    Assert.That(storage.TryRead(key, out string afterPrompt), Is.True);
                    Assert.That(afterPrompt, Is.EqualTo(original));

                    storage.TargetKey = key;
                    storage.ThrowOnWrite = true;
                    Assert.That(panel.TryClickConfirmOverwrite(), Is.False);
                    toast.StepToast(0.55f);
                    Assert.That(toast.IsToastVisible, Is.False, "A failed write must not show success.");
                    Assert.That(storage.TryRead(key, out string failedWrite), Is.True);
                    Assert.That(failedWrite, Is.EqualTo(original));
                    StringAssert.Contains("保存失败", panel.StatusText);

                    storage.ThrowOnWrite = false;
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(12);
                    Assert.That(panel.TryClickSave(slot), Is.True);
                    Assert.That(panel.TryClickConfirmOverwrite(), Is.True);
                    toast.StepToast(0.55f);
                    Assert.That(toast.CurrentLabel, Is.EqualTo("Record sealed"));
                    Assert.That(toast.IsToastVisible, Is.True);
                    Assert.That(storage.TryRead(key, out string overwritten), Is.True);
                    Assert.That(overwritten, Is.Not.EqualTo(original));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(toastHost);
                instance.SetValue(null, previous);
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void AllFourRegions_SaveSlotHudLongLabelsPreserveTimestampAndStoredPayload()
        {
            const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
            string originalLabel = "<size=99>远征\n手记</size>" + new string('境', 100);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("SaveSlotReadable_" + spec.MapId);
                try
                {
                    var storage = new RpgMapInMemorySaveSlotStorage();
                    var manager = new RpgMapSaveSlotManager(storage);
                    string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    {
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                        Assert.IsTrue(manager.TrySaveSlot(boot, slot, out _, out string error, originalLabel), error);
                        Assert.IsTrue(storage.TryRead(key, out string originalPayload));
                        using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                        {
                            Assert.IsTrue(panel.Show());
                            var canvas = root.transform.Find("MapSaveSlotHudPanel").GetComponent<Canvas>();
                            var rows = canvas.transform.Find("SaveSlotModalBox/SaveSlotRows").GetComponent<RectTransform>();
                            var label = rows.Find("SaveSlotRow_Slot1/Label").GetComponent<UnityEngine.UI.Text>();
                            bool isChinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                            StringAssert.Contains(isChinese ? "盐银 40" : "Salt silver 40", label.text);
                            StringAssert.Contains(isChinese ? "\n记录时间：" : "\nSaved at: ", label.text);
                            StringAssert.Contains(isChinese ? "\n备注：" : "\nNote: ", label.text);
                            StringAssert.EndsWith("…", label.text);
                            Assert.AreEqual(3, label.text.Split('\n').Length);
                            Assert.IsFalse(label.supportRichText);
                            Assert.AreEqual(4, panel.DisplayedSlotRowCount);
                            Canvas.ForceUpdateCanvases();
                            Assert.IsTrue(canvas.pixelPerfect);
                            var font = Resources.Load<Font>("Fonts/RpgCjk");
                            Assert.IsNotNull(font);
                            foreach (var text in canvas.GetComponentsInChildren<UnityEngine.UI.Text>())
                            {
                                Assert.AreSame(font, text.font);
                                Assert.GreaterOrEqual(text.fontSize, 16);
                                Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f, text.text);
                                Assert.IsFalse(text.raycastTarget);
                            }
                            foreach (Transform child in rows)
                            {
                                if (!child.gameObject.activeInHierarchy)
                                    continue;
                                var rect = child.GetComponent<RectTransform>();
                                Assert.GreaterOrEqual(rect.anchoredPosition.y - rect.rect.height,
                                    -rows.rect.height - 0.1f, child.name);
                            }
                            panel.Refresh();
                            Assert.IsTrue(storage.TryRead(key, out string unchanged));
                            Assert.AreEqual(originalPayload, unchanged);
                            Assert.AreEqual(originalLabel, manager.InspectSlot(slot).CustomLabelZh);
                            RpgFrameCapture.CaptureStoryCanvas(canvas, "map-save-slot-long-label-" + spec.MapId);
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void AllFourRegions_SaveSlotHudBindsDisplayedRevisionAndProtectsUnreadableSlot()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
            const RpgMapSaveSlotId other = RpgMapSaveSlotId.Slot2;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("SaveSlotReadGuard_" + spec.MapId);
                try
                {
                    var storage = new ChangingSlotStorage { TargetKey = RpgMapSaveSlotManager.GetStorageKey(slot) };
                    var manager = new RpgMapSaveSlotManager(storage);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    {
                        var shop = boot.Driver.Facade.BountyAndSupply;
                        shop.AddSaltSilver(40);
                        Assert.IsTrue(manager.TrySaveSlot(boot, slot, out _, out string error), error);
                        shop.AddSaltSilver(20);
                        Assert.IsTrue(manager.TrySaveSlot(boot, other, out _, out error), error);
                        Assert.IsTrue(storage.TryRead(RpgMapSaveSlotManager.GetStorageKey(other), out string replacement));
                        using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                        {
                            const string row = "MapSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows/SaveSlotRow_Slot1/";
                            storage.ReplaceAfterRead = replacement;
                            Assert.IsTrue(panel.Show());
                            var label = root.transform.Find(row + "Label").GetComponent<UnityEngine.UI.Text>();
                            bool isChinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                            StringAssert.Contains(isChinese ? "盐银 40" : "Salt silver 40", label.text);
                            int writes = storage.MutationCount;
                            Assert.IsFalse(panel.TryClickDelete(slot));
                            Assert.AreEqual(RpgUiLocalization.Get("map.save_slot.status.slot_changed"), panel.StatusText);
                            Assert.AreEqual(writes, storage.MutationCount);
                            Assert.AreEqual(60, manager.InspectSlot(slot).SaltSilverBalance);

                            storage.ThrowOnRead = true;
                            Assert.IsFalse(panel.TryClickLoad(slot));
                            Assert.AreEqual(RpgUiLocalization.Get("map.save_slot.status.slot_unreadable"), panel.StatusText);
                            Assert.IsFalse(panel.TryClickSave(slot));
                            Assert.IsFalse(panel.TryClickDelete(slot));
                            Assert.AreEqual(4, panel.DisplayedSlotRowCount);
                            Assert.AreEqual(writes, storage.MutationCount);
                            Assert.IsFalse(manager.TryLoadSlot(boot, slot, out _, out error));
                            Assert.IsFalse(manager.TryCopySlot(slot, other, out error));
                            Assert.AreEqual(60, shop.SaltSilverBalance);
                            StringAssert.Contains(isChinese ? "读取失败" : "Could not read",
                                root.transform.Find(row + "Label").GetComponent<UnityEngine.UI.Text>().text);

                            storage.ThrowOnRead = false;
                            panel.Refresh();
                            Assert.IsTrue(panel.TryClickLoad(slot));
                            Assert.AreEqual(60, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                            Assert.AreEqual(60, manager.InspectSlot(other).SaltSilverBalance);
                            Assert.IsTrue(panel.TryClickDelete(slot));
                            Assert.IsTrue(panel.TryClickConfirmDelete());
                            Assert.IsFalse(manager.InspectSlot(slot).IsOccupied);
                        }
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void SaveSlotHudPanel_AllFourRegions_RejectsReopenAfterOwnerDisposal()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("SaveSlotDisposedOwner_" + spec.MapId);
                try
                {
                    var storage = new RpgMapInMemorySaveSlotStorage();
                    var manager = new RpgMapSaveSlotManager(storage);
                    const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
                    string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                    {
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                        Assert.IsTrue(panel.Show(), spec.MapId.ToString());
                        Assert.IsTrue(panel.TryClickSave(slot));
                        Assert.IsTrue(storage.TryRead(key, out string original));
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(60);
                        var canvas = root.transform.Find("MapSaveSlotHudPanel");
                        var row = canvas.Find("SaveSlotModalBox/SaveSlotRows/SaveSlotRow_Slot1");
                        var save = row.Find("SaveButton").GetComponent<UnityEngine.UI.Button>().onClick;
                        var load = row.Find("LoadButton").GetComponent<UnityEngine.UI.Button>().onClick;
                        var delete = row.Find("DeleteButton").GetComponent<UnityEngine.UI.Button>().onClick;
                        string header = panel.HeaderText;
                        string status = panel.StatusText;
                        int rows = panel.DisplayedSlotRowCount;

                        boot.Dispose();
                        save.Invoke();
                        load.Invoke();
                        delete.Invoke();
                        Assert.IsFalse(panel.TryClickSave(slot));
                        Assert.IsFalse(panel.TryClickLoad(slot));
                        Assert.IsFalse(panel.TryClickDelete(slot));
                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.Show(), spec.MapId.ToString());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        save.Invoke();
                        load.Invoke();
                        delete.Invoke();
                        panel.Refresh();
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(status, panel.StatusText);
                        Assert.AreEqual(rows, panel.DisplayedSlotRowCount);
                        Assert.IsTrue(storage.TryRead(key, out string unchanged));
                        Assert.AreEqual(original, unchanged);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void SaveSlotHudPanel_DisabledCanvasRejectsSaveLoadAndDeleteUntilRestored()
        {
            var root = new GameObject("SaveSlotDisabledCanvasRoot");
            try
            {
                var storage = new RpgMapInMemorySaveSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
                string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.TryClickSave(slot));
                    Assert.IsTrue(storage.TryRead(key, out string original));
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(60);
                    var canvas = root.transform.Find("MapSaveSlotHudPanel").GetComponent<Canvas>();
                    var row = canvas.transform.Find("SaveSlotModalBox/SaveSlotRows/SaveSlotRow_Slot1");
                    var save = row.Find("SaveButton").GetComponent<UnityEngine.UI.Button>();
                    var load = row.Find("LoadButton").GetComponent<UnityEngine.UI.Button>();
                    var delete = row.Find("DeleteButton").GetComponent<UnityEngine.UI.Button>();
                    string status = panel.StatusText;
                    canvas.enabled = false;
                    Assert.IsTrue(save.IsInteractable());
                    Assert.IsTrue(load.IsInteractable());
                    Assert.IsTrue(delete.IsInteractable());
                    Assert.IsFalse(panel.TryClickSave(slot));
                    Assert.IsFalse(panel.TryClickLoad(slot));
                    Assert.IsFalse(panel.TryClickDelete(slot));
                    save.onClick.Invoke();
                    load.onClick.Invoke();
                    delete.onClick.Invoke();
                    Assert.IsTrue(storage.TryRead(key, out string unchanged));
                    Assert.AreEqual(original, unchanged);
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, boot.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(100, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(status, panel.StatusText);

                    canvas.enabled = true;
                    Assert.IsTrue(panel.TryClickLoad(slot));
                    Assert.AreEqual(RpgWorldMapId.EchoWell, boot.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(40, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    Assert.IsTrue(panel.TryClickDelete(slot));
                    Assert.IsTrue(panel.TryClickConfirmDelete());
                    Assert.IsFalse(storage.TryRead(key, out _));
                    Assert.IsTrue(panel.TryClickSave(slot));
                    Assert.IsTrue(storage.TryRead(key, out _));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SaveSlotHudPanel_RejectsHiddenDisabledRetiredAndDisposedEvents()
        {
            var root = new GameObject("SaveSlotEventLifetimeRoot");
            try
            {
                var storage = new RpgMapInMemorySaveSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
                string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                {
                    const string row = "MapSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows/SaveSlotRow_Slot1/";
                    UnityEngine.UI.Button ButtonAt(string name) =>
                        root.transform.Find(row + name).GetComponent<UnityEngine.UI.Button>();

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                    Assert.IsFalse(panel.TryClickSave(slot));
                    Assert.IsTrue(panel.Show());
                    var emptyDelete = ButtonAt("DeleteButton").onClick;
                    Assert.IsTrue(panel.TryClickSave(slot));
                    Assert.IsTrue(storage.TryRead(key, out string original));
                    var save = ButtonAt("SaveButton").onClick;
                    var load = ButtonAt("LoadButton").onClick;
                    var delete = ButtonAt("DeleteButton").onClick;

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(60);
                    emptyDelete.Invoke();
                    panel.Hide();
                    save.Invoke();
                    load.Invoke();
                    delete.Invoke();
                    Assert.IsFalse(panel.TryClickSave(slot));
                    Assert.IsFalse(panel.TryClickLoad(slot));
                    Assert.IsFalse(panel.TryClickDelete(slot));
                    Assert.IsTrue(storage.TryRead(key, out string afterHidden));
                    Assert.AreEqual(original, afterHidden);
                    Assert.AreEqual(100, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                    panel.Show();
                    save.Invoke();
                    load.Invoke();
                    delete.Invoke();
                    var currentDelete = ButtonAt("DeleteButton");
                    currentDelete.interactable = false;
                    currentDelete.onClick.Invoke();
                    Assert.IsTrue(storage.TryRead(key, out string afterRetired));
                    Assert.AreEqual(original, afterRetired);
                    Assert.AreEqual(100, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                    // A current click may replace the slot, but the replaced row
                    // cannot delete or restore that new revision.
                    var retiredDelete = currentDelete.onClick;
                    Assert.IsTrue(panel.TryClickSave(slot));
                    Assert.IsTrue(panel.TryClickConfirmOverwrite());
                    Assert.IsTrue(storage.TryRead(key, out string replacement));
                    Assert.AreNotEqual(original, replacement);
                    retiredDelete.Invoke();
                    Assert.IsTrue(storage.TryRead(key, out string afterReplacement));
                    Assert.AreEqual(replacement, afterReplacement);

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(20);
                    Assert.IsTrue(panel.TryClickLoad(slot));
                    Assert.AreEqual(100, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    var disposedDelete = ButtonAt("DeleteButton").onClick;
                    panel.Dispose();
                    disposedDelete.Invoke();
                    Assert.IsTrue(storage.TryRead(key, out string afterDispose));
                    Assert.AreEqual(replacement, afterDispose);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SaveSlotHudPanel_RequiresExplicitOverwriteAndRejectsChangedRevision()
        {
            var root = new GameObject("SaveSlotOverwriteConfirmationRoot");
            try
            {
                var storage = new RpgMapInMemorySaveSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
                string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                {
                    var economy = boot.Driver.Facade.BountyAndSupply;
                    Assert.IsTrue(panel.Show());
                    economy.AddSaltSilver(30);
                    Assert.IsTrue(panel.TryClickSave(slot));
                    Assert.IsTrue(storage.TryRead(key, out string original));
                    Assert.IsFalse(panel.TryClickConfirmOverwrite(), "The empty slot saves immediately.");

                    var modal = root.transform.Find("MapSaveSlotHudPanel/SaveSlotModalBox");
                    var confirm = modal.Find("ConfirmOverwriteButton").GetComponent<UnityEngine.UI.Button>();
                    var cancel = modal.Find("CancelOverwriteButton").GetComponent<UnityEngine.UI.Button>();
                    economy.AddSaltSilver(10);
                    Assert.IsTrue(panel.TryClickSave(slot));
                    Assert.AreEqual(string.Format(RpgUiLocalization.Get("map.save_slot.status.confirm_overwrite"),
                        RpgUiLocalization.Get("map.save_slot.name.slot1")), panel.StatusText);
                    Assert.IsTrue(confirm.gameObject.activeSelf);
                    Assert.IsTrue(panel.TryClickSave(slot), "A second press of Save is not confirmation.");
                    Assert.IsTrue(storage.TryRead(key, out string unchanged));
                    Assert.AreEqual(original, unchanged);
                    cancel.onClick.Invoke();
                    confirm.onClick.Invoke();
                    Assert.IsFalse(confirm.gameObject.activeSelf);
                    Assert.IsTrue(storage.TryRead(key, out unchanged));
                    Assert.AreEqual(original, unchanged);

                    Assert.IsTrue(panel.TryClickSave(slot));
                    Assert.IsTrue(panel.Hide());
                    Assert.IsTrue(panel.Show());
                    Assert.IsFalse(panel.TryClickConfirmOverwrite(), "Reopening does not retain consent.");
                    Assert.IsTrue(panel.TryClickSave(slot));
                    Assert.IsTrue(manager.TrySaveSlot(boot, slot, out _, out string error), error);
                    Assert.IsTrue(storage.TryRead(key, out string newer));
                    economy.AddSaltSilver(10);
                    Assert.IsFalse(panel.TryClickConfirmOverwrite());
                    Assert.AreEqual(RpgUiLocalization.Get("map.save_slot.status.slot_changed"), panel.StatusText);
                    Assert.IsTrue(storage.TryRead(key, out unchanged));
                    Assert.AreEqual(newer, unchanged);

                    Assert.IsTrue(panel.TryClickSave(slot));
                    confirm.onClick.Invoke();
                    Assert.AreEqual(50, manager.InspectSlot(slot).SaltSilverBalance);
                    Assert.AreEqual(string.Format(RpgUiLocalization.Get("map.save_slot.status.saved"), RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(slot), manager.InspectSlot(slot).MapDisplayNameZh, 50), panel.StatusText);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SaveSlotHudPanel_RejectsActionsOnExternallyReplacedRevision()
        {
            var root = new GameObject("SaveSlotExternalRevisionRoot");
            try
            {
                var storage = new RpgMapInMemorySaveSlotStorage();
                DateTime clock = new DateTime(2026, 11, 24, 8, 0, 0, DateTimeKind.Utc);
                var manager = new RpgMapSaveSlotManager(storage, () => clock);
                var external = new RpgMapSaveSlotManager(storage, () => clock);
                const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
                string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                {
                    var economy = boot.Driver.Facade.BountyAndSupply;
                    string ExternalReplace()
                    {
                        economy.AddSaltSilver(10);
                        Assert.IsTrue(external.TrySaveSlot(boot, slot, out _, out string error), error);
                        Assert.IsTrue(storage.TryRead(key, out string payload));
                        economy.AddSaltSilver(1);
                        return payload;
                    }

                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.TryClickSave(slot));

                    // Even identical timestamps cannot identify different payloads.
                    string replacement = ExternalReplace();
                    Assert.IsFalse(panel.TryClickSave(slot));
                    Assert.IsTrue(storage.TryRead(key, out string unchanged));
                    Assert.AreEqual(replacement, unchanged);
                    Assert.AreEqual(RpgUiLocalization.Get("map.save_slot.status.slot_changed"), panel.StatusText);

                    replacement = ExternalReplace();
                    int liveSilver = economy.SaltSilverBalance;
                    Assert.IsFalse(panel.TryClickLoad(slot));
                    Assert.AreEqual(liveSilver, economy.SaltSilverBalance);
                    Assert.IsTrue(storage.TryRead(key, out unchanged));
                    Assert.AreEqual(replacement, unchanged);

                    const string path = "MapSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows/SaveSlotRow_Slot1/DeleteButton";
                    var staleDelete = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                    replacement = ExternalReplace();
                    staleDelete.Invoke();
                    Assert.IsTrue(storage.TryRead(key, out unchanged));
                    Assert.AreEqual(replacement, unchanged);
                    Assert.AreEqual(RpgUiLocalization.Get("map.save_slot.status.slot_changed"), panel.StatusText);

                    // First click is only a prompt. An external replacement
                    // between the two buttons still cannot be removed.
                    Assert.IsTrue(panel.TryClickDelete(slot));
                    Assert.AreEqual(string.Format(RpgUiLocalization.Get("map.save_slot.status.confirm_delete"),
                        RpgUiLocalization.Get("map.save_slot.name.slot1")), panel.StatusText);
                    Assert.IsTrue(storage.TryRead(key, out unchanged));
                    Assert.AreEqual(replacement, unchanged);
                    var confirmCanvas = root.transform.Find("MapSaveSlotHudPanel").GetComponent<UnityEngine.Canvas>();
                    string captureLanguage = RpgUiLocalization.Language;
                    try
                    {
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        RpgFrameCapture.CaptureStoryCanvas(confirmCanvas, "map-save-delete-confirmation-zh");
                    }
                    finally { RpgUiLocalization.SetLanguage(captureLanguage); }
                    replacement = ExternalReplace();
                    Assert.IsFalse(panel.TryClickConfirmDelete());
                    Assert.IsTrue(storage.TryRead(key, out unchanged));
                    Assert.AreEqual(replacement, unchanged);
                    Assert.IsTrue(panel.TryClickDelete(slot));
                    var cancel = confirmCanvas.transform.Find("SaveSlotModalBox/CancelDeleteButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    cancel.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickConfirmDelete());
                    Assert.IsTrue(storage.TryRead(key, out unchanged));
                    Assert.AreEqual(replacement, unchanged);
                    Assert.IsTrue(panel.TryClickDelete(slot));
                    Assert.IsTrue(panel.Hide());
                    Assert.IsTrue(panel.Show());
                    Assert.IsFalse(panel.TryClickConfirmDelete());
                    Assert.IsTrue(panel.TryClickDelete(slot));
                    var confirm = confirmCanvas.transform.Find("SaveSlotModalBox/ConfirmDeleteButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    Assert.IsTrue(confirm.isActiveAndEnabled);
                    confirm.onClick.Invoke();
                    Assert.IsFalse(storage.TryRead(key, out _));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SaveSlotHudPanel_KeepsLegacyWidthForPreciseCheckpointTimestamp()
        {
            var root = new GameObject("SaveSlotTimestampRoot");
            try
            {
                DateTime clock = new DateTime(2026, 11, 24, 8, 0, 0, DateTimeKind.Utc).AddMilliseconds(100);
                var manager = new RpgMapSaveSlotManager(new RpgMapInMemorySaveSlotStorage(), () => clock);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1));
                    var saved = manager.InspectSlot(RpgMapSaveSlotId.Slot1);
                    Assert.AreEqual("2026-11-24T08:00:00.1000000Z", saved.SavedAtUtcIso);
                    const string path = "MapSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows/SaveSlotRow_Slot1/Label";
                    string label = root.transform.Find(path).GetComponent<UnityEngine.UI.Text>().text;
                    bool isChinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                    Assert.That(label, Does.Contain(isChinese
                        ? "记录时间：2026-11-24T08:00:00Z（世界标记 "
                        : "Saved at: 2026-11-24T08:00:00Z ("));
                    Assert.That(label, Does.Not.Contain(".1000000"));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SaveSlotHudPanel_SavesLoadsDeletesIsolatesCorruptAndDisposesWithZeroLeak()
        {
            var root = new GameObject("MapSaveSlotHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapSaveSlotHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var storage = new RpgMapInMemorySaveSlotStorage();
                DateTime clock = new DateTime(2026, 11, 23, 15, 30, 0, DateTimeKind.Utc);
                var manager = new RpgMapSaveSlotManager(storage, () => clock);

                // Seed a corrupted payload into Slot3 to verify UI disables Load but allows Delete/Overwrite.
                storage.Write(RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.Slot3), "{corrupt");

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.AreEqual(4, panel.DisplayedSlotRowCount);
                    Assert.IsFalse(panel.TryClickLoad(RpgMapSaveSlotId.Slot1));
                    Assert.IsFalse(panel.TryClickLoad(RpgMapSaveSlotId.Slot3));

                    // Save EchoWell state with 110 Salt-Silver to Slot1.
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(110);
                    Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1));
                    Assert.AreEqual(string.Format(RpgUiLocalization.Get("map.save_slot.status.saved"), RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(RpgMapSaveSlotId.Slot1), manager.InspectSlot(RpgMapSaveSlotId.Slot1).MapDisplayNameZh, 110), panel.StatusText);

                    // Mutate state: switch to RedSaltHarbor and add more Salt-Silver.
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(50);
                    Assert.AreEqual(160, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                    // Load Slot1 via UI -> returns to EchoWell with 110 Salt-Silver.
                    Assert.IsTrue(panel.TryClickLoad(RpgMapSaveSlotId.Slot1));
                    Assert.AreEqual(RpgWorldMapId.EchoWell, boot.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(110, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(string.Format(RpgUiLocalization.Get("map.save_slot.status.loaded"), RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(RpgMapSaveSlotId.Slot1), manager.InspectSlot(RpgMapSaveSlotId.Slot1).MapDisplayNameZh, 110), panel.StatusText);

                    // Delete corrupted Slot3 cleanly via UI.
                    Assert.IsTrue(panel.TryClickDelete(RpgMapSaveSlotId.Slot3));
                    Assert.IsTrue(panel.TryClickConfirmDelete());
                    Assert.IsFalse(panel.TryClickDelete(RpgMapSaveSlotId.Slot3));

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
