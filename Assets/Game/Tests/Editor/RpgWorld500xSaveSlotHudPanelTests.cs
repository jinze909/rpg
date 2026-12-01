using System;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xSaveSlotHudPanelTests
    {
        private sealed class ChangingSlotStorage : IRpgWorld500xSaveSlotStorage
        {
            private readonly RpgWorld500xInMemorySaveSlotStorage _inner = new RpgWorld500xInMemorySaveSlotStorage();
            public string TargetKey;
            public string ReplaceAfterRead;
            public bool ThrowOnRead;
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
            public void Write(string key, string payload) { MutationCount++; _inner.Write(key, payload); }
            public void Delete(string key) { MutationCount++; _inner.Delete(key); }
        }

        [Test]
        public void AllFourRegions_SaveSlotHudLongLabelsPreserveTimestampAndStoredPayload()
        {
            const RpgWorld500xSaveSlotId slot = RpgWorld500xSaveSlotId.Slot1;
            string originalLabel = "<size=99>远征\n手记</size>" + new string('境', 100);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("SaveSlotReadable_" + spec.MapId);
                try
                {
                    var storage = new RpgWorld500xInMemorySaveSlotStorage();
                    var manager = new RpgWorld500xSaveSlotManager(storage);
                    string key = RpgWorld500xSaveSlotManager.GetStorageKey(slot);
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    {
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                        Assert.IsTrue(manager.TrySaveSlot(boot, slot, out _, out string error, originalLabel), error);
                        Assert.IsTrue(storage.TryRead(key, out string originalPayload));
                        using (var panel = new RpgWorld500xSaveSlotHudPanel(root.transform, boot, manager))
                        {
                            Assert.IsTrue(panel.Show());
                            var canvas = root.transform.Find("World500xSaveSlotHudPanel").GetComponent<Canvas>();
                            var rows = canvas.transform.Find("SaveSlotModalBox/SaveSlotRows").GetComponent<RectTransform>();
                            var label = rows.Find("SaveSlotRow_Slot1/Label").GetComponent<UnityEngine.UI.Text>();
                            StringAssert.Contains("盐银 40", label.text);
                            StringAssert.Contains("\n记录时间：", label.text);
                            StringAssert.Contains("\n备注：", label.text);
                            StringAssert.EndsWith("…", label.text);
                            Assert.AreEqual(3, label.text.Split('\n').Length);
                            Assert.IsFalse(label.supportRichText);
                            Assert.AreEqual(4, panel.DisplayedSlotRowCount);
                            Canvas.ForceUpdateCanvases();
                            Assert.IsTrue(canvas.pixelPerfect);
                            var font = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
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
                            SoundwellSmokeHost.CaptureStoryCanvas(canvas, "world500x-save-slot-long-label-" + spec.MapId);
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
            const RpgWorld500xSaveSlotId slot = RpgWorld500xSaveSlotId.Slot1;
            const RpgWorld500xSaveSlotId other = RpgWorld500xSaveSlotId.Slot2;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("SaveSlotReadGuard_" + spec.MapId);
                try
                {
                    var storage = new ChangingSlotStorage { TargetKey = RpgWorld500xSaveSlotManager.GetStorageKey(slot) };
                    var manager = new RpgWorld500xSaveSlotManager(storage);
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    {
                        var shop = boot.Driver.Facade.BountyAndSupply;
                        shop.AddSaltSilver(40);
                        Assert.IsTrue(manager.TrySaveSlot(boot, slot, out _, out string error), error);
                        shop.AddSaltSilver(20);
                        Assert.IsTrue(manager.TrySaveSlot(boot, other, out _, out error), error);
                        Assert.IsTrue(storage.TryRead(RpgWorld500xSaveSlotManager.GetStorageKey(other), out string replacement));
                        using (var panel = new RpgWorld500xSaveSlotHudPanel(root.transform, boot, manager))
                        {
                            const string row = "World500xSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows/SaveSlotRow_Slot1/";
                            storage.ReplaceAfterRead = replacement;
                            Assert.IsTrue(panel.Show());
                            var label = root.transform.Find(row + "Label").GetComponent<UnityEngine.UI.Text>();
                            StringAssert.Contains("盐银 40", label.text);
                            int writes = storage.MutationCount;
                            Assert.IsFalse(panel.TryClickDelete(slot));
                            StringAssert.Contains("档位已更新", panel.StatusText);
                            Assert.AreEqual(writes, storage.MutationCount);
                            Assert.AreEqual(60, manager.InspectSlot(slot).SaltSilverBalance);

                            storage.ThrowOnRead = true;
                            Assert.IsFalse(panel.TryClickLoad(slot));
                            StringAssert.Contains("读取失败", panel.StatusText);
                            Assert.IsFalse(panel.TryClickSave(slot));
                            Assert.IsFalse(panel.TryClickDelete(slot));
                            Assert.AreEqual(4, panel.DisplayedSlotRowCount);
                            Assert.AreEqual(writes, storage.MutationCount);
                            Assert.IsFalse(manager.TryLoadSlot(boot, slot, out _, out error));
                            Assert.IsFalse(manager.TryCopySlot(slot, other, out error));
                            Assert.AreEqual(60, shop.SaltSilverBalance);
                            StringAssert.Contains("读取失败",
                                root.transform.Find(row + "Label").GetComponent<UnityEngine.UI.Text>().text);

                            storage.ThrowOnRead = false;
                            panel.Refresh();
                            Assert.IsTrue(panel.TryClickLoad(slot));
                            Assert.AreEqual(60, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                            Assert.AreEqual(60, manager.InspectSlot(other).SaltSilverBalance);
                            Assert.IsTrue(panel.TryClickDelete(slot));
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
                    var storage = new RpgWorld500xInMemorySaveSlotStorage();
                    var manager = new RpgWorld500xSaveSlotManager(storage);
                    const RpgWorld500xSaveSlotId slot = RpgWorld500xSaveSlotId.Slot1;
                    string key = RpgWorld500xSaveSlotManager.GetStorageKey(slot);
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgWorld500xSaveSlotHudPanel(root.transform, boot, manager))
                    {
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                        Assert.IsTrue(panel.Show(), spec.MapId.ToString());
                        Assert.IsTrue(panel.TryClickSave(slot));
                        Assert.IsTrue(storage.TryRead(key, out string original));
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(60);
                        var canvas = root.transform.Find("World500xSaveSlotHudPanel");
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
                var storage = new RpgWorld500xInMemorySaveSlotStorage();
                var manager = new RpgWorld500xSaveSlotManager(storage);
                const RpgWorld500xSaveSlotId slot = RpgWorld500xSaveSlotId.Slot1;
                string key = RpgWorld500xSaveSlotManager.GetStorageKey(slot);
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xSaveSlotHudPanel(root.transform, boot, manager))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.TryClickSave(slot));
                    Assert.IsTrue(storage.TryRead(key, out string original));
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(60);
                    var canvas = root.transform.Find("World500xSaveSlotHudPanel").GetComponent<Canvas>();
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
                    Assert.AreEqual(RpgWorldMapId.Soundwell, boot.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(40, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    Assert.IsTrue(panel.TryClickDelete(slot));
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
                var storage = new RpgWorld500xInMemorySaveSlotStorage();
                var manager = new RpgWorld500xSaveSlotManager(storage);
                const RpgWorld500xSaveSlotId slot = RpgWorld500xSaveSlotId.Slot1;
                string key = RpgWorld500xSaveSlotManager.GetStorageKey(slot);
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xSaveSlotHudPanel(root.transform, boot, manager))
                {
                    const string row = "World500xSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows/SaveSlotRow_Slot1/";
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
        public void SaveSlotHudPanel_RejectsActionsOnExternallyReplacedRevision()
        {
            var root = new GameObject("SaveSlotExternalRevisionRoot");
            try
            {
                var storage = new RpgWorld500xInMemorySaveSlotStorage();
                DateTime clock = new DateTime(2026, 11, 24, 8, 0, 0, DateTimeKind.Utc);
                var manager = new RpgWorld500xSaveSlotManager(storage, () => clock);
                var external = new RpgWorld500xSaveSlotManager(storage, () => clock);
                const RpgWorld500xSaveSlotId slot = RpgWorld500xSaveSlotId.Slot1;
                string key = RpgWorld500xSaveSlotManager.GetStorageKey(slot);
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xSaveSlotHudPanel(root.transform, boot, manager))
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
                    Assert.That(panel.StatusText, Does.Contain("档位已更新"));

                    replacement = ExternalReplace();
                    int liveSilver = economy.SaltSilverBalance;
                    Assert.IsFalse(panel.TryClickLoad(slot));
                    Assert.AreEqual(liveSilver, economy.SaltSilverBalance);
                    Assert.IsTrue(storage.TryRead(key, out unchanged));
                    Assert.AreEqual(replacement, unchanged);

                    const string path = "World500xSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows/SaveSlotRow_Slot1/DeleteButton";
                    var staleDelete = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>().onClick;
                    replacement = ExternalReplace();
                    staleDelete.Invoke();
                    Assert.IsTrue(storage.TryRead(key, out unchanged));
                    Assert.AreEqual(replacement, unchanged);
                    Assert.That(panel.StatusText, Does.Contain("档位已更新"));

                    // The refreshed row can still perform an intentional action.
                    Assert.IsTrue(panel.TryClickDelete(slot));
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
                var manager = new RpgWorld500xSaveSlotManager(new RpgWorld500xInMemorySaveSlotStorage(), () => clock);
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xSaveSlotHudPanel(root.transform, boot, manager))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.TryClickSave(RpgWorld500xSaveSlotId.Slot1));
                    var saved = manager.InspectSlot(RpgWorld500xSaveSlotId.Slot1);
                    Assert.AreEqual("2026-11-24T08:00:00.1000000Z", saved.SavedAtUtcIso);
                    const string path = "World500xSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows/SaveSlotRow_Slot1/Label";
                    string label = root.transform.Find(path).GetComponent<UnityEngine.UI.Text>().text;
                    Assert.That(label, Does.Contain("记录时间：2026-11-24T08:00:00Z（世界标记 "));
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
            var root = new GameObject("World500xSaveSlotHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgWorld500xSaveSlotHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var storage = new RpgWorld500xInMemorySaveSlotStorage();
                DateTime clock = new DateTime(2026, 11, 23, 15, 30, 0, DateTimeKind.Utc);
                var manager = new RpgWorld500xSaveSlotManager(storage, () => clock);

                // Seed a corrupted payload into Slot3 to verify UI disables Load but allows Delete/Overwrite.
                storage.Write(RpgWorld500xSaveSlotManager.GetStorageKey(RpgWorld500xSaveSlotId.Slot3), "{corrupt");

                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xSaveSlotHudPanel(root.transform, boot, manager))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.AreEqual(4, panel.DisplayedSlotRowCount);
                    Assert.IsFalse(panel.TryClickLoad(RpgWorld500xSaveSlotId.Slot1));
                    Assert.IsFalse(panel.TryClickLoad(RpgWorld500xSaveSlotId.Slot3));

                    // Save Soundwell state with 110 Salt-Silver to Slot1.
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(110);
                    Assert.IsTrue(panel.TryClickSave(RpgWorld500xSaveSlotId.Slot1));
                    Assert.IsTrue(panel.StatusText.Contains("已保存至"));

                    // Mutate state: switch to RedSaltHarbor and add more Salt-Silver.
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(50);
                    Assert.AreEqual(160, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                    // Load Slot1 via UI -> returns to Soundwell with 110 Salt-Silver.
                    Assert.IsTrue(panel.TryClickLoad(RpgWorld500xSaveSlotId.Slot1));
                    Assert.AreEqual(RpgWorldMapId.Soundwell, boot.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(110, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    Assert.IsTrue(panel.StatusText.Contains("已读取"));

                    // Delete corrupted Slot3 cleanly via UI.
                    Assert.IsTrue(panel.TryClickDelete(RpgWorld500xSaveSlotId.Slot3));
                    Assert.IsFalse(panel.TryClickDelete(RpgWorld500xSaveSlotId.Slot3));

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
