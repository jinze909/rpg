using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionPlayModeAll16HotkeysE2ETests
    {
        private static readonly KeyCode[] All16ModalKeys =
        {
            KeyCode.J, KeyCode.M, KeyCode.B, KeyCode.K,
            KeyCode.T, KeyCode.N, KeyCode.O, KeyCode.L,
            KeyCode.U, KeyCode.C, KeyCode.H, KeyCode.V,
            KeyCode.P, KeyCode.X, KeyCode.G, KeyCode.Y
        };

        [Test]
        public void AllFourRegions_PlayModeControllerDrivesAll16ModalHotkeysDockSyncAndCloseCleanly()
        {
            var resolvedModals = new List<RpgMapModalKind>(16);
            var unique = new HashSet<RpgMapModalKind>();
            for (int i = 0; i < All16ModalKeys.Length; i++)
            {
                Assert.IsTrue(
                    RpgMapPlayModeController.TryResolveModalHotkey(All16ModalKeys[i], out RpgMapModalKind modal),
                    "Expected hotkey mapping for " + All16ModalKeys[i]);
                Assert.AreNotEqual(RpgMapModalKind.None, modal);
                Assert.IsTrue(unique.Add(modal), "Duplicate modal mapping: " + modal);
                resolvedModals.Add(modal);
            }

            Assert.AreEqual(16, resolvedModals.Count);
            Assert.IsFalse(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.W, out _));
            Assert.IsFalse(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.R, out _));
            Assert.IsFalse(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.Escape, out _));

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionAll16Hotkeys_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    for (int i = 0; i < resolvedModals.Count; i++)
                    {
                        RpgMapModalKind modal = resolvedModals[i];
                        ctrl.ProcessInputFrame(new RpgMapInputFrame
                        {
                            RequestedModalToggle = modal
                        }, 0.05f);

                        Assert.AreEqual(modal, ctrl.MenuRouter.ActiveModal, spec.MapId + ":" + modal);
                        Assert.AreEqual(modal, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId + ":" + modal);
                    }

                    // Pressing the active modal's hotkey again toggles it closed cleanly.
                    RpgMapModalKind lastModal = resolvedModals[resolvedModals.Count - 1];
                    ctrl.ProcessInputFrame(new RpgMapInputFrame
                    {
                        RequestedModalToggle = lastModal
                    }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgMapModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());

                    // Re-open and verify CloseModalPressed closes cleanly.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame
                    {
                        RequestedModalToggle = RpgMapModalKind.WorldAtlas
                    }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.WorldAtlas, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgMapInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgMapModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());

                    ctrl.Shutdown();
                    Assert.AreEqual(0, host.transform.childCount, spec.MapId.ToString());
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
