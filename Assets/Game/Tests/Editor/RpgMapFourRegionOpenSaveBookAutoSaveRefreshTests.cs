using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionOpenSaveBookAutoSaveRefreshTests
    {
        [Test]
        public void AllFourRegions_OpenSaveBookRefreshesQuickAutoSaveAndRejectsRetiredRow()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                string context = spec.MapId.ToString();
                var host = new GameObject("OpenSaveBookAutoSave_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    var storage = new RpgMapInMemorySaveSlotStorage();
                    ctrl.Initialize(overrideMap: spec.MapId, saveStorage: storage,
                        overrideTileSlices: new Sprite[] { null });
                    var boot = ctrl.Bootstrapper;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    var panel = ctrl.MenuRouter.SaveSlotPanel;
                    const RpgMapSaveSlotId slot = RpgMapSaveSlotId.AutoSave;
                    string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                    const string row = "MapPlayModeUiRoot/MapSaveSlotHudPanel/SaveSlotModalBox/SaveSlotRows/SaveSlotRow_AutoSave/";
                    Button ButtonAt(string name) => host.transform.Find(row + name).GetComponent<Button>();
                    string Label() => host.transform.Find(row + "Label").GetComponent<Text>().text;
                    string silverPrefix = RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "盐银 " : "Salt silver ";

                    Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgMapModalKind.SaveSlots), context);
                    StringAssert.Contains("0/4", panel.HeaderText, context);
                    Assert.IsFalse(ButtonAt("LoadButton").IsInteractable(), context);
                    shop.AddSaltSilver(100);

                    ctrl.ProcessInputFrame(new RpgMapInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, context);
                    Assert.AreEqual(RpgMapModalKind.SaveSlots, ctrl.MenuRouter.ActiveModal, context);
                    Assert.AreEqual(RpgMapModalKind.SaveSlots, ctrl.QuickMenuDockHud.ActiveHighlightedModal, context);
                    StringAssert.Contains("1/4", panel.HeaderText, context);
                    Assert.IsTrue(ButtonAt("LoadButton").IsInteractable(), context);
                    StringAssert.Contains(silverPrefix + shop.SaltSilverBalance, Label(), context);
                    Assert.IsTrue(storage.TryRead(key, out string first), context);
                    var retiredDelete = ButtonAt("DeleteButton").onClick;

                    // A second F5 replaces the displayed revision, not the modal.
                    shop.AddSaltSilver(37);
                    int expectedSilver = shop.SaltSilverBalance;
                    ctrl.ProcessInputFrame(new RpgMapInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    Assert.IsTrue(storage.TryRead(key, out string second), context);
                    Assert.AreNotEqual(first, second, context);
                    StringAssert.Contains(silverPrefix + expectedSilver, Label(), context);
                    retiredDelete.Invoke();
                    Assert.IsTrue(storage.TryRead(key, out string retained), context);
                    Assert.AreEqual(second, retained, context);
                    Assert.AreEqual(4, panel.DisplayedSlotRowCount, context);

                    // The current row can load the new snapshot on its first click.
                    shop.AddSaltSilver(21);
                    ButtonAt("LoadButton").onClick.Invoke();
                    Assert.AreEqual(
                        string.Format(RpgUiLocalization.Get("map.save_slot.status.loaded"),
                            RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(RpgMapSaveSlotId.AutoSave),
                            spec.DisplayNameZh, expectedSilver),
                        panel.StatusText, context);
                    Assert.AreEqual(expectedSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, context);
                    Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId, context);
                    Assert.AreEqual(RpgMapModalKind.SaveSlots, ctrl.MenuRouter.ActiveModal, context);
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, context);

                    ctrl.Shutdown();
                    Assert.AreEqual(0, host.transform.childCount, context);
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }
    }
}
