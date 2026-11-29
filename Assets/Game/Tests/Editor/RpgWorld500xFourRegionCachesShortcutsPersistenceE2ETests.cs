using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    [TestFixture]
    public sealed class RpgWorld500xFourRegionCachesShortcutsPersistenceE2ETests
    {
        [Test]
        public void AllFourRegions_CacheLootAndShortcutUnlock_PersistInSharedStoreWithoutCrossRegionLeakage()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions in 500x world scale.");

            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;

            var lootedCacheIdByRegion = new Dictionary<RpgWorldMapId, string>();
            var unlockedShortcutIdByRegion = new Dictionary<RpgWorldMapId, string>();
            var expectedRemainingSilverByRegion = new Dictionary<RpgWorldMapId, int>();

            foreach (RpgExpandedMapSpec spec in specs)
            {
                RpgWorld500xMapLayout map = RpgWorld500xMapLayout.Build(spec.MapId);
                int callbackSilver = 0;
                var ctrl = new RpgWorld500xCachesAndShortcutsController(
                    map, read, write, c => callbackSilver += c.SaltSilverReward);

                RpgWorld500xCacheShortcutProgressSummary before = ctrl.BuildProgressSummary();
                Assert.AreEqual(spec.MapId, before.MapId);
                Assert.AreEqual(0, before.LootedCacheCount, $"Region {spec.MapId} should start with 0 looted caches in shared store.");
                Assert.AreEqual(0, before.UnlockedShortcutCount, $"Region {spec.MapId} should start with 0 unlocked shortcuts in shared store.");
                Assert.Greater(before.TotalCacheCount, 0, $"Region {spec.MapId} must define caches.");
                Assert.Greater(before.TotalShortcutCount, 0, $"Region {spec.MapId} must define shortcuts.");

                var spawn = new Vector2(map.PlayerSpawn.x + 0.5f, map.PlayerSpawn.y + 0.5f);
                Assert.IsTrue(ctrl.TryFindNearestUnlootedCache(spawn, out RpgSupplyCacheDef nearestCache, out float cacheDist));
                Assert.IsTrue(ctrl.TryLootNearbyCache(spawn, cacheDist + 1f, out RpgSupplyCacheDef looted));
                Assert.AreEqual(nearestCache.Id, looted.Id);
                Assert.IsTrue(ctrl.IsCacheLooted(nearestCache.Id));
                Assert.AreEqual(1, store[nearestCache.MakinomKey]);
                Assert.AreEqual(nearestCache.SaltSilverReward, callbackSilver);

                Assert.IsTrue(ctrl.TryFindNearestLockedShortcut(spawn, out RpgWorldShortcutDef nearestShortcut, out float shortcutDist));
                Assert.IsTrue(ctrl.TryUnlockNearbyShortcut(spawn, shortcutDist + 1f, out RpgWorldShortcutDef unlocked));
                Assert.AreEqual(nearestShortcut.Id, unlocked.Id);
                Assert.IsTrue(ctrl.IsShortcutUnlocked(nearestShortcut.Id));
                Assert.AreEqual(1, store[nearestShortcut.MakinomKey]);

                lootedCacheIdByRegion[spec.MapId] = nearestCache.Id;
                unlockedShortcutIdByRegion[spec.MapId] = nearestShortcut.Id;
                expectedRemainingSilverByRegion[spec.MapId] = before.RemainingCacheSaltSilver - nearestCache.SaltSilverReward;
            }

            foreach (RpgExpandedMapSpec spec in specs)
            {
                RpgWorld500xMapLayout map = RpgWorld500xMapLayout.Build(spec.MapId);
                var reloaded = new RpgWorld500xCachesAndShortcutsController(map, read, write);
                Assert.IsTrue(reloaded.IsCacheLooted(lootedCacheIdByRegion[spec.MapId]), $"Looted cache should persist on reload for {spec.MapId}.");
                Assert.IsTrue(reloaded.IsShortcutUnlocked(unlockedShortcutIdByRegion[spec.MapId]), $"Unlocked shortcut should persist on reload for {spec.MapId}.");

                RpgWorld500xCacheShortcutProgressSummary after = reloaded.BuildProgressSummary();
                Assert.AreEqual(1, after.LootedCacheCount);
                Assert.AreEqual(1, after.UnlockedShortcutCount);
                Assert.AreEqual(expectedRemainingSilverByRegion[spec.MapId], after.RemainingCacheSaltSilver);
            }
        }

        [Test]
        public void AllFourRegions_StaleCacheAndShortcutControllersObservePriorSettlementWithoutRepeatingIt()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                int writes = 0;
                int rewards = 0;
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                Action<string, int> write = (k, v) => { writes++; store[k] = v; };
                var firstMap = RpgWorld500xMapLayout.Build(spec.MapId);
                var staleMap = RpgWorld500xMapLayout.Build(spec.MapId);
                var first = new RpgWorld500xCachesAndShortcutsController(
                    firstMap, read, write, _ => rewards++);
                var stale = new RpgWorld500xCachesAndShortcutsController(
                    staleMap, read, write, _ => rewards++);

                var cache = RpgWorld500xContentCatalog.GetCaches(spec.MapId)[0];
                var shortcut = RpgWorld500xContentCatalog.GetShortcuts(spec.MapId)[0];
                var cacheTile = new Vector2(cache.Tile.x + 0.5f, cache.Tile.y + 0.5f);
                var shortcutTile = new Vector2(shortcut.TriggerTile.x + 0.5f, shortcut.TriggerTile.y + 0.5f);
                int x = Mathf.Max(1, shortcut.UnlockSpan.xMin);
                int y = Mathf.Max(1, shortcut.UnlockSpan.yMin);

                Assert.IsTrue(first.TryLootNearbyCache(cacheTile, 0.5f, out var looted));
                Assert.AreEqual(cache.Id, looted.Id);
                Assert.IsTrue(first.TryUnlockNearbyShortcut(shortcutTile, 0.5f, out var unlocked));
                Assert.AreEqual(shortcut.Id, unlocked.Id);
                Assert.AreEqual(2, writes);
                Assert.AreEqual(1, rewards);
                Assert.IsFalse(stale.IsCacheLooted(cache.Id));
                Assert.IsFalse(stale.IsShortcutUnlocked(shortcut.Id));

                // A stale click must not grant a duplicate reward or unlock a
                // different target in the same interaction, even with a wide radius.
                Assert.IsFalse(stale.TryLootNearbyCache(cacheTile, float.MaxValue, out _));
                Assert.IsFalse(stale.TryUnlockNearbyShortcut(shortcutTile, float.MaxValue, out _));
                Assert.AreEqual(2, writes);
                Assert.AreEqual(1, rewards);
                Assert.AreEqual(2, store.Count);
                Assert.IsTrue(stale.IsCacheLooted(cache.Id));
                Assert.IsTrue(stale.IsShortcutUnlocked(shortcut.Id));
                Assert.AreEqual(shortcut.UnlockedTileCode, staleMap.Tiles[x, y]);
                Assert.AreEqual(1, stale.BuildProgressSummary().LootedCacheCount);
                Assert.AreEqual(1, stale.BuildProgressSummary().UnlockedShortcutCount);

                // The next genuinely unclaimed cache and shortcut remain playable.
                Assert.IsTrue(stale.TryFindNearestUnlootedCache(cacheTile, out var nextCache, out _));
                Assert.AreNotEqual(cache.Id, nextCache.Id);
                Assert.IsTrue(stale.TryLootNearbyCache(
                    new Vector2(nextCache.Tile.x + 0.5f, nextCache.Tile.y + 0.5f), 0.5f, out var nextLooted));
                Assert.AreEqual(nextCache.Id, nextLooted.Id);
                Assert.IsTrue(stale.TryFindNearestLockedShortcut(shortcutTile, out var nextShortcut, out _));
                Assert.AreNotEqual(shortcut.Id, nextShortcut.Id);
                Assert.IsTrue(stale.TryUnlockNearbyShortcut(
                    new Vector2(nextShortcut.TriggerTile.x + 0.5f, nextShortcut.TriggerTile.y + 0.5f),
                    0.5f, out var nextUnlocked));
                Assert.AreEqual(nextShortcut.Id, nextUnlocked.Id);
                Assert.AreEqual(4, writes);
                Assert.AreEqual(2, rewards);
                Assert.AreEqual(4, store.Count);
            }
        }

        [Test]
        public void AllFourRegions_InvalidInputsAndOutOfRangeInteractions_RejectSafelyWithoutMutatingState()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions in 500x world scale.");

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                int callbacks = 0;
                RpgWorld500xMapLayout map = RpgWorld500xMapLayout.Build(spec.MapId);
                var ctrl = new RpgWorld500xCachesAndShortcutsController(
                    map,
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => store[k] = v,
                    _ => callbacks++);

                var origin = new Vector2(0.5f, 0.5f);
                Assert.IsFalse(ctrl.TryFindNearestUnlootedCache(new Vector2(float.NaN, 0f), out _, out _));
                Assert.IsFalse(ctrl.TryFindNearestUnlootedCache(new Vector2(0f, float.PositiveInfinity), out _, out _));
                Assert.IsFalse(ctrl.TryFindNearestLockedShortcut(new Vector2(float.NaN, 0f), out _, out _));
                Assert.IsFalse(ctrl.TryFindNearestLockedShortcut(new Vector2(0f, float.NegativeInfinity), out _, out _));

                Assert.IsFalse(ctrl.TryLootNearbyCache(origin, 0f, out _));
                Assert.IsFalse(ctrl.TryLootNearbyCache(origin, -5f, out _));
                Assert.IsFalse(ctrl.TryLootNearbyCache(origin, float.NaN, out _));
                Assert.IsFalse(ctrl.TryLootNearbyCache(origin, float.PositiveInfinity, out _));
                Assert.IsFalse(ctrl.TryUnlockNearbyShortcut(origin, 0f, out _));
                Assert.IsFalse(ctrl.TryUnlockNearbyShortcut(origin, -5f, out _));
                Assert.IsFalse(ctrl.TryUnlockNearbyShortcut(origin, float.NaN, out _));
                Assert.IsFalse(ctrl.TryUnlockNearbyShortcut(origin, float.PositiveInfinity, out _));

                Assert.IsTrue(ctrl.TryFindNearestUnlootedCache(origin, out _, out float cacheDist));
                if (cacheDist > 1f)
                {
                    Assert.IsFalse(ctrl.TryLootNearbyCache(origin, cacheDist - 1f, out _));
                }

                Assert.IsTrue(ctrl.TryFindNearestLockedShortcut(origin, out _, out float shortcutDist));
                if (shortcutDist > 1f)
                {
                    Assert.IsFalse(ctrl.TryUnlockNearbyShortcut(origin, shortcutDist - 1f, out _));
                }

                Assert.AreEqual(0, store.Count, $"Invalid/out-of-range interactions must not write facts in {spec.MapId}.");
                Assert.AreEqual(0, callbacks, $"Invalid/out-of-range interactions must not fire reward callbacks in {spec.MapId}.");
            }
        }
    }
}
