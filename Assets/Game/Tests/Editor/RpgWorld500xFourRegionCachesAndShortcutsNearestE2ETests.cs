using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionCachesAndShortcutsNearestE2ETests
    {
        [Test]
        public void AllFourRegions_OffMapCacheAndShortcutOriginsCannotGuideOrMutateWorld()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var map = RpgWorld500xMapLayout.Build(spec.MapId);
                int reads = 0;
                int writes = 0;
                int rewards = 0;
                var ctrl = new RpgWorld500xCachesAndShortcutsController(
                    map,
                    k => { reads++; return store.TryGetValue(k, out int value) ? value : 0; },
                    (k, v) => { writes++; store[k] = v; },
                    _ => rewards++);
                int initialReads = reads;

                foreach (var origin in new[]
                {
                    new Vector2(-0.1f, 10f),
                    new Vector2(10f, -0.1f),
                    new Vector2(map.Width, 10f),
                    new Vector2(10f, map.Height),
                    new Vector2(float.MaxValue, float.MaxValue),
                    new Vector2(float.NaN, 10f),
                    new Vector2(10f, float.PositiveInfinity)
                })
                {
                    Assert.IsFalse(ctrl.TryFindNearestUnlootedCache(origin, out _, out float cacheDistance));
                    Assert.AreEqual(0f, cacheDistance);
                    Assert.IsFalse(ctrl.TryFindNearestLockedShortcut(origin, out _, out float shortcutDistance));
                    Assert.AreEqual(0f, shortcutDistance);
                    Assert.IsFalse(ctrl.TryLootNearbyCache(origin, float.MaxValue, out _));
                    Assert.IsFalse(ctrl.TryUnlockNearbyShortcut(origin, float.MaxValue, out _));
                }

                Assert.AreEqual(initialReads, reads);
                Assert.AreEqual(0, writes);
                Assert.AreEqual(0, rewards);
                Assert.AreEqual(0, ctrl.LootedCacheCount);
                Assert.AreEqual(0, ctrl.UnlockedShortcutCount);
                Assert.IsEmpty(store);

                // Valid positions still guide and allow normal one-time settlement.
                Assert.IsTrue(ctrl.TryFindNearestUnlootedCache(Vector2.zero, out var cache, out _));
                Assert.IsTrue(ctrl.TryFindNearestLockedShortcut(
                    new Vector2(map.Width - 0.5f, map.Height - 0.5f), out var shortcut, out _));
                Assert.IsTrue(ctrl.TryLootNearbyCache(
                    new Vector2(cache.Tile.x + 0.5f, cache.Tile.y + 0.5f), 0.5f, out var looted));
                Assert.AreEqual(cache.Id, looted.Id);
                Assert.IsTrue(ctrl.TryUnlockNearbyShortcut(
                    new Vector2(shortcut.TriggerTile.x + 0.5f, shortcut.TriggerTile.y + 0.5f),
                    0.5f, out var unlocked));
                Assert.AreEqual(shortcut.Id, unlocked.Id);
                Assert.AreEqual(2, writes);
                Assert.AreEqual(1, rewards);
                Assert.AreEqual(1, store[cache.MakinomKey]);
                Assert.AreEqual(1, store[shortcut.MakinomKey]);
            }
        }

        [Test]
        public void AllFourRegions_CacheAndShortcutInteractionsMatchNearestGuidanceAcrossChunkBoundaries()
        {
            int verifiedRegions = 0;

            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var map = RpgWorld500xMapLayout.Build(spec.MapId);
                int rewards = 0;
                var ctrl = new RpgWorld500xCachesAndShortcutsController(
                    map,
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => store[k] = v,
                    _ => rewards++);

                var player = new Vector2(0.5f, 0.5f);

                // Nearest unlooted cache boundary: just under fails, just over loots exact same cache.
                Assert.IsTrue(
                    ctrl.TryFindNearestUnlootedCache(player, out var cache, out float cacheDistance),
                    "Expected unlooted cache in " + spec.MapId);
                Assert.Greater(cacheDistance, 1f);
                Assert.IsFalse(ctrl.TryLootNearbyCache(player, cacheDistance - 1f, out _));
                Assert.IsTrue(ctrl.TryLootNearbyCache(player, cacheDistance + 1f, out var looted));
                Assert.AreEqual(cache.Id, looted.Id);
                Assert.AreEqual(1, store[cache.MakinomKey]);
                Assert.AreEqual(1, rewards);
                Assert.IsTrue(ctrl.TryFindNearestUnlootedCache(player, out var nextCache, out _));
                Assert.AreNotEqual(cache.Id, nextCache.Id);

                // Nearest locked shortcut boundary: just under fails, just over unlocks exact same shortcut.
                Assert.IsTrue(
                    ctrl.TryFindNearestLockedShortcut(player, out var shortcut, out float shortcutDistance),
                    "Expected locked shortcut in " + spec.MapId);
                Assert.Greater(shortcutDistance, 1f);
                Assert.IsFalse(ctrl.TryUnlockNearbyShortcut(player, shortcutDistance - 1f, out _));
                Assert.IsTrue(ctrl.TryUnlockNearbyShortcut(player, shortcutDistance + 1f, out var unlocked));
                Assert.AreEqual(shortcut.Id, unlocked.Id);
                Assert.AreEqual(1, store[shortcut.MakinomKey]);
                Assert.IsTrue(ctrl.TryFindNearestLockedShortcut(player, out var nextShortcut, out _));
                Assert.AreNotEqual(shortcut.Id, nextShortcut.Id);

                // Non-finite inputs fail closed without mutating persisted state or reward counts.
                Assert.IsFalse(ctrl.TryLootNearbyCache(new Vector2(float.NaN, 0f), 1000f, out _));
                Assert.IsFalse(ctrl.TryUnlockNearbyShortcut(player, float.PositiveInfinity, out _));
                Assert.AreEqual(2, store.Count);
                Assert.AreEqual(1, rewards);

                verifiedRegions++;
            }

            Assert.AreEqual(4, verifiedRegions);
        }
    }
}
