using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeCacheAndShortcutCombinedSaveE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerCombinedCacheLootAndShortcutUnlockPersistAcrossHydration()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionCacheShortcutCombinedSave_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var facade = boot.Driver.Facade;
                    var cachesSvc = facade.ActivityDirector.CachesAndShortcuts;
                    var shop = facade.BountyAndSupply;

                    // 1. Loot one reachable regional cache through unified facade interaction.
                    IReadOnlyList<RpgSupplyCacheDef> caches = RpgWorld500xContentCatalog.GetCaches(spec.MapId);
                    Assert.Greater(caches.Count, 0, spec.MapId.ToString());
                    RpgSupplyCacheDef cache = default;
                    bool placed = false;
                    for (int i = 0; i < caches.Count; i++)
                    {
                        if (facade.Session.Host.TryPlaceAtWalkableTile(caches[i].Tile))
                        {
                            cache = caches[i];
                            placed = true;
                            break;
                        }
                    }

                    Assert.IsTrue(placed, "Expected a walkable cache tile in " + spec.MapId);
                    Vector2 cachePos = facade.Session.Host.PlayerPosition;
                    Assert.IsTrue(facade.TryInteractUnified(0.5f, out var looted, out _), spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xInteractionKind.CacheLooted, looted.Kind, spec.MapId.ToString());
                    Assert.IsTrue(cachesSvc.IsCacheLooted(cache.Id), spec.MapId.ToString());

                    // 2. Unlock the first regional shortcut in the same session.
                    IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgWorld500xContentCatalog.GetShortcuts(spec.MapId);
                    Assert.Greater(shortcuts.Count, 0, spec.MapId.ToString());
                    RpgWorldShortcutDef shortcut = shortcuts[0];
                    var shortcutPos = new Vector2(shortcut.TriggerTile.x + 0.5f, shortcut.TriggerTile.y + 0.5f);
                    Assert.IsTrue(cachesSvc.TryUnlockNearbyShortcut(shortcutPos, 1.5f, out _), spec.MapId.ToString());
                    Assert.IsTrue(cachesSvc.IsShortcutUnlocked(shortcut.Id), spec.MapId.ToString());

                    int afterSilver = shop.SaltSilverBalance;
                    string saved = boot.ExportSaveJson();
                    Assert.IsNotEmpty(saved, spec.MapId.ToString());

                    // 3. Hydrate into a fresh bootstrapper started on another map and verify both persist idempotently.
                    RpgWorldMapId otherMap = spec.MapId == RpgWorldMapId.Soundwell
                        ? RpgWorldMapId.RedSaltHarbor
                        : RpgWorldMapId.Soundwell;
                    using (var restored = new RpgWorld500xSceneBootstrapper(
                        initialMapId: otherMap,
                        overrideTileSlices: new Sprite[] { null }))
                    {
                        Assert.IsTrue(restored.TryImportSaveJson(saved, out string error), error);
                        Assert.AreEqual(spec.MapId, restored.Driver.Facade.CurrentMapId, spec.MapId.ToString());
                        Assert.AreEqual(1, restored.Store[cache.MakinomKey], spec.MapId.ToString());
                        Assert.AreEqual(1, restored.Store[shortcut.MakinomKey], spec.MapId.ToString());

                        var restoredCaches = restored.Driver.Facade.ActivityDirector.CachesAndShortcuts;
                        Assert.IsTrue(restoredCaches.IsCacheLooted(cache.Id), spec.MapId.ToString());
                        Assert.IsTrue(restoredCaches.IsShortcutUnlocked(shortcut.Id), spec.MapId.ToString());
                        Assert.AreEqual(
                            afterSilver,
                            restored.Driver.Facade.BountyAndSupply.SaltSilverBalance,
                            spec.MapId.ToString());

                        Assert.IsFalse(restoredCaches.TryLootNearbyCache(cachePos, 0.5f, out _), spec.MapId.ToString());
                        Assert.IsFalse(restoredCaches.TryUnlockNearbyShortcut(shortcutPos, 1.5f, out _), spec.MapId.ToString());
                    }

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
