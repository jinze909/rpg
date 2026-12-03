using System;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapQuickMenuDockAll16ModalsE2ETests
    {
        [Test]
        public void QuickMenuDockHud_CyclesAll16ModalsEnforcesMovementGuardRespectsCanvasGroupLockWithZeroLeak()
        {
            var uiRoot = new GameObject("MapQuickMenuDock16ModalsUiRoot");
            // Warm up one-time UGUI/font caches before steady-state leak baseline.
            var warmupGo = new GameObject("MapQuickMenuDock16WarmupHost");
            var warmupCtrl = warmupGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                warmupCtrl.Initialize(
                    overrideMap: RpgWorldMapId.Soundwell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                using (var warmupDock = new RpgMapQuickMenuDockHud(uiRoot.transform, warmupCtrl.MenuRouter))
                {
                    foreach (RpgMapModalKind kind in (RpgMapModalKind[])Enum.GetValues(typeof(RpgMapModalKind)))
                    {
                        if (kind == RpgMapModalKind.None) continue;
                        warmupDock.TryClickModalButton(kind);
                    }

                    warmupCtrl.MenuRouter.CloseAll();
                }
            }
            finally
            {
                warmupCtrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(warmupGo);
            }

            int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

            var hostGo = new GameObject("MapQuickMenuDock16E2EHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.Soundwell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                var router = ctrl.MenuRouter;
                var host = ctrl.Bootstrapper.Driver.Facade.Session.Host;

                using (var dock = new RpgMapQuickMenuDockHud(uiRoot.transform, router))
                {
                    int testedModalCount = 0;
                    RpgMapModalKind lastModal = RpgMapModalKind.None;

                    foreach (RpgMapModalKind kind in (RpgMapModalKind[])Enum.GetValues(typeof(RpgMapModalKind)))
                    {
                        if (kind == RpgMapModalKind.None)
                        {
                            continue;
                        }

                        Assert.IsTrue(dock.TryClickModalButton(kind), "Failed to open modal via dock: " + kind);
                        Assert.AreEqual(kind, router.ActiveModal);
                        Assert.AreEqual(kind, dock.ActiveHighlightedModal);
                        Assert.IsTrue(router.HasAnyModalOpen);

                        // Movement input must remain suppressed while any modal is open.
                        Vector2 posBefore = host.PlayerPosition;
                        router.StepFrameWithModalGuard(Vector2.right, 0.25f, sprinting: true, interactPressed: true);
                        Assert.AreEqual(posBefore, host.PlayerPosition, "Player moved while modal open: " + kind);

                        lastModal = kind;
                        testedModalCount++;
                    }

                    Assert.AreEqual(16, testedModalCount);

                    // Clicking the active modal button toggles it closed cleanly.
                    Assert.IsTrue(dock.TryClickModalButton(lastModal));
                    Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                    Assert.AreEqual(RpgMapModalKind.None, dock.ActiveHighlightedModal);
                    Assert.IsFalse(router.HasAnyModalOpen);

                    // Parent CanvasGroup lock blocks dock clicks.
                    CanvasGroup group = uiRoot.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(dock.TryClickModalButton(RpgMapModalKind.TravelItinerary));
                    Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                    group.interactable = true;
                }

                Assert.AreEqual(0, uiRoot.transform.childCount);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
                UnityEngine.Object.DestroyImmediate(uiRoot);
            }

            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
        }
    }
}
