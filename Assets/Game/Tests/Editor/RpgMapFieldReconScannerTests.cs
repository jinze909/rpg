using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFieldReconScannerTests
    {
        [Test]
        public void AllFourRegions_RumorPingsCarryBothAuthoredNames()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var npcs = RpgMapLivingWorldCatalog.GetFieldNpcs(spec.MapId);
                Assert.IsNotEmpty(npcs);
                foreach (var npc in npcs)
                {
                    var scanner = new RpgMapFieldReconScannerService();
                    var center = new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f);
                    Assert.IsTrue(scanner.TryPulseScan(spec.MapId, center, 0f, out var pings, out _,
                        maxResults: 1, filterKind: RpgMapReconPingKind.UnheardRumorNpc));
                    Assert.That(pings.Count, Is.EqualTo(1));
                    var ping = pings[0];
                    Assert.That(ping.EntityId, Is.EqualTo(npc.Id));
                    Assert.That(ping.TitleZh, Is.EqualTo(npc.DisplayNameZh).And.Not.Empty);
                    Assert.That(ping.TitleEn, Is.EqualTo(npc.DisplayNameEn).And.Not.Empty);
                    Assert.That(ping.TitleEn, Is.Not.EqualTo(ping.TitleZh));
                }
            }
        }

        [Test]
        public void AllFourRegions_ReconRejectsEveryPositiveRemainingCooldown()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var cache = RpgMapContentCatalog.GetCaches(spec.MapId)[0];
                var player = new Vector2(cache.Tile.x + 0.5f, cache.Tile.y + 0.5f);
                foreach (float cooldown in new[] { 4f, 0.00005f })
                {
                    int reads = 0;
                    var scanner = new RpgMapFieldReconScannerService(
                        _ => { reads++; return 0; }, cooldown);
                    Assert.IsTrue(scanner.TryPulseScan(spec.MapId, player, 0f,
                        out _, out _, filterKind: RpgMapReconPingKind.HiddenCache));
                    int before = reads;
                    float early = cooldown - 0.000025f;
                    Assert.Greater(scanner.GetRemainingCooldown(early), 0f);
                    Assert.IsFalse(scanner.TryPulseScan(spec.MapId, player, early,
                        out var blocked, out var banner, filterKind: RpgMapReconPingKind.HiddenCache));
                    Assert.IsEmpty(blocked);
                    StringAssert.Contains("冷却", banner);
                    Assert.AreEqual(before, reads);
                    Assert.AreEqual(0f, scanner.GetRemainingCooldown(cooldown));
                    Assert.IsTrue(scanner.TryPulseScan(spec.MapId, player, cooldown,
                        out var recovered, out _, filterKind: RpgMapReconPingKind.HiddenCache));
                    Assert.IsNotEmpty(recovered);
                    Assert.AreEqual(cache.Id, recovered[0].EntityId);
                    Assert.AreEqual(cooldown, scanner.GetRemainingCooldown(cooldown));
                }
            }
        }

        [Test]
        public void TryPulseScan_FindsSortedUncompletedTargetsRespectsCooldownAndFiltersCompleted()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            var scanner = new RpgMapFieldReconScannerService(
                getInt: k => store.TryGetValue(k, out int v) ? v : 0,
                cooldownSeconds: 4f);

            // Near EchoWell entry (260, 720): multiple caches, NPCs, story spots, shortcuts within 420 tiles.
            Assert.IsTrue(scanner.TryPulseScan(
                RpgWorldMapId.EchoWell,
                new Vector2(260f, 720f),
                nowSeconds: 10f,
                out List<RpgMapReconPing> pings,
                out string banner,
                baseRadiusTiles: 420f,
                visibilityMultiplier: 1f,
                maxResults: 6));

            Assert.Greater(pings.Count, 0);
            Assert.LessOrEqual(pings.Count, 6);
            Assert.IsTrue(banner.Contains("勘测发现"));

            // Results must be sorted by ascending distance.
            for (int i = 1; i < pings.Count; i++)
            {
                Assert.LessOrEqual(pings[i - 1].DistanceTiles, pings[i].DistanceTiles);
                Assert.IsFalse(string.IsNullOrWhiteSpace(pings[i].DirectionZh));
            }

            // Immediate re-scan within cooldown is rejected.
            Assert.IsFalse(scanner.TryPulseScan(
                RpgWorldMapId.EchoWell,
                new Vector2(260f, 720f),
                nowSeconds: 12f,
                out _,
                out string cdBanner));
            Assert.IsTrue(cdBanner.Contains("冷却"));
            Assert.AreEqual(2f, scanner.GetRemainingCooldown(12f), 0.01f);

            // Mark the closest non-ambient entity completed, scan again after cooldown -> excluded.
            IReadOnlyList<RpgFieldNpcDef> npcs = RpgMapLivingWorldCatalog.GetFieldNpcs(RpgWorldMapId.EchoWell);
            RpgFieldNpcDef npc0 = npcs[0]; // (250, 690)
            store[npc0.RumorMakinomKey] = 1;

            Assert.IsTrue(scanner.TryPulseScan(
                RpgWorldMapId.EchoWell,
                new Vector2(npc0.Tile.x + 0.5f, npc0.Tile.y + 0.5f),
                nowSeconds: 15f,
                out List<RpgMapReconPing> afterDone,
                out _,
                baseRadiusTiles: 200f,
                maxResults: 10));

            for (int i = 0; i < afterDone.Count; i++)
            {
                Assert.AreNotEqual(npc0.Id, afterDone[i].EntityId);
            }

            // Non-finite coordinates are rejected safely.
            Assert.IsFalse(scanner.TryPulseScan(
                RpgWorldMapId.EchoWell,
                new Vector2(float.NaN, 0f),
                nowSeconds: 30f,
                out _,
                out _));
        }

        [Test]
        public void TryPulseScanWithFilterAndTryFindNearestByKind_ReturnOnlyRequestedCategoryWithoutTriggeringCooldown()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            var scanner = new RpgMapFieldReconScannerService(
                getInt: k => store.TryGetValue(k, out int v) ? v : 0,
                cooldownSeconds: 4f);

            // Cooldown-free nearest lookup finds an unlooted HiddenCache and leaves pulse cooldown at 0.
            Assert.IsTrue(scanner.TryFindNearestByKind(
                RpgWorldMapId.EchoWell,
                new Vector2(260f, 720f),
                RpgMapReconPingKind.HiddenCache,
                out RpgMapReconPing nearestCache));
            Assert.AreEqual(RpgMapReconPingKind.HiddenCache, nearestCache.Kind);
            Assert.AreEqual(0f, scanner.GetRemainingCooldown(10f), 0.001f);

            // Filtered pulse scan returns only LockedShortcut pings.
            Assert.IsTrue(scanner.TryPulseScan(
                RpgWorldMapId.EchoWell,
                new Vector2(260f, 720f),
                nowSeconds: 10f,
                out List<RpgMapReconPing> shortcutsOnly,
                out _,
                baseRadiusTiles: 1600f,
                maxResults: 10,
                filterKind: RpgMapReconPingKind.LockedShortcut));
            Assert.Greater(shortcutsOnly.Count, 0);
            for (int i = 0; i < shortcutsOnly.Count; i++)
            {
                Assert.AreEqual(RpgMapReconPingKind.LockedShortcut, shortcutsOnly[i].Kind);
            }
        }

        [Test]
        public void InvalidRegionAndNegativeClock_DoNotConsumeOrResetPulseCooldown()
        {
            var scanner = new RpgMapFieldReconScannerService(cooldownSeconds: 4f);
            var invalidMap = (RpgWorldMapId)255;
            var player = new Vector2(260f, 720f);

            Assert.IsFalse(scanner.TryPulseScan(invalidMap, player, 10f, out var invalidPings, out string invalidBanner));
            Assert.IsEmpty(invalidPings);
            StringAssert.Contains("区域无效", invalidBanner);
            Assert.IsFalse(scanner.TryFindNearestByKind(invalidMap, player,
                RpgMapReconPingKind.HiddenCache, out _));
            Assert.AreEqual(0f, scanner.GetRemainingCooldown(10f));

            Assert.IsFalse(scanner.TryPulseScan(RpgWorldMapId.EchoWell, player, -1f, out var negativePings, out _));
            Assert.IsEmpty(negativePings);
            Assert.AreEqual(0f, scanner.GetRemainingCooldown(10f));

            Assert.IsTrue(scanner.TryPulseScan(RpgWorldMapId.EchoWell, player, 10f, out _, out _));
            Assert.IsFalse(scanner.TryPulseScan(RpgWorldMapId.EchoWell, player, -1f, out _, out _));
            Assert.IsFalse(scanner.TryPulseScan(invalidMap, player, 11f, out _, out _));
            Assert.AreEqual(4f, scanner.GetRemainingCooldown(-1f));
            Assert.AreEqual(2f, scanner.GetRemainingCooldown(12f), 0.001f);
            Assert.IsFalse(scanner.TryPulseScan(RpgWorldMapId.EchoWell, player, 12f, out _, out _));
            Assert.IsTrue(scanner.TryPulseScan(RpgWorldMapId.EchoWell, player, 14f, out _, out _));
        }


        [Test]
        public void InvalidCoordinatesAndFilterCannotSpendOrResetReconPulseCooldown()
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                var scanner = new RpgMapFieldReconScannerService(cooldownSeconds: 4f);
                var player = new Vector2(260f, 720f);
                var invalidKind = (RpgMapReconPingKind)255;
                var invalidTiles = new[]
                {
                    new Vector2(-0.1f, player.y),
                    new Vector2(player.x, -0.1f),
                    new Vector2(spec.ExpandedWidth, player.y),
                    new Vector2(player.x, spec.ExpandedHeight),
                    new Vector2(float.MaxValue, player.y)
                };

                foreach (Vector2 invalid in invalidTiles)
                {
                    Assert.IsFalse(scanner.TryPulseScan(spec.MapId, invalid, 10f,
                        out var pings, out string banner));
                    Assert.IsEmpty(pings);
                    StringAssert.Contains("坐标超出区域", banner);
                    Assert.IsFalse(scanner.TryFindNearestByKind(spec.MapId, invalid,
                        RpgMapReconPingKind.HiddenCache, out _));
                    Assert.AreEqual(0f, scanner.GetRemainingCooldown(10f));
                }

                Assert.IsFalse(scanner.TryPulseScan(spec.MapId, player, 10f,
                    out var invalidFilterPings, out string invalidFilterBanner, filterKind: invalidKind));
                Assert.IsEmpty(invalidFilterPings);
                StringAssert.Contains("分类无效", invalidFilterBanner);
                Assert.IsFalse(scanner.TryFindNearestByKind(spec.MapId, player, invalidKind, out _));
                Assert.AreEqual(0f, scanner.GetRemainingCooldown(10f));

                Assert.IsTrue(scanner.TryPulseScan(spec.MapId, player, 10f, out _, out _));
                Assert.IsFalse(scanner.TryPulseScan(spec.MapId, invalidTiles[0], 11f, out _, out _));
                Assert.IsFalse(scanner.TryPulseScan(spec.MapId, player, 12f,
                    out _, out _, filterKind: invalidKind));
                Assert.AreEqual(1f, scanner.GetRemainingCooldown(13f), 0.001f);
                Assert.IsTrue(scanner.TryPulseScan(spec.MapId, player, 14f, out _, out _,
                    filterKind: RpgMapReconPingKind.HiddenCache));
            }
        }

        [Test]
        public void BackwardClockCannotBypassOrMoveReconCooldownAcrossRegions()
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                var scanner = new RpgMapFieldReconScannerService(cooldownSeconds: 4f);
                var player = new Vector2(260f, 720f);

                Assert.IsTrue(scanner.TryPulseScan(spec.MapId, player, 10f, out _, out _));
                Assert.AreEqual(4f, scanner.GetRemainingCooldown(9f), 0.001f);
                Assert.IsFalse(scanner.TryPulseScan(spec.MapId, player, 9f,
                    out var stalePings, out string staleBanner));
                Assert.IsEmpty(stalePings);
                StringAssert.Contains("时钟无效", staleBanner);
                Assert.AreEqual(2f, scanner.GetRemainingCooldown(12f), 0.001f);
                Assert.IsFalse(scanner.TryPulseScan(spec.MapId, player, 13f, out _, out _));
                Assert.IsTrue(scanner.TryPulseScan(spec.MapId, player, 14f, out _, out _));

                // With zero configured cooldown, stale timestamps are still invalid.
                var immediate = new RpgMapFieldReconScannerService(cooldownSeconds: 0f);
                Assert.IsTrue(immediate.TryPulseScan(spec.MapId, player, 10f, out _, out _));
                Assert.IsFalse(immediate.TryPulseScan(spec.MapId, player, 9f, out _, out _));
                Assert.IsTrue(immediate.TryPulseScan(spec.MapId, player, 10f, out _, out _));
            }
        }

        [Test]
        public void AllFourRegions_ReconPulseCommitsCooldownOnlyAfterSuccessfulNonReentrantScan()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var cache = RpgMapContentCatalog.GetCaches(spec.MapId)[0];
                var player = new Vector2(cache.Tile.x + 0.5f, cache.Tile.y + 0.5f);
                bool throwOnRead = false;
                int reads = 0;
                var scanner = new RpgMapFieldReconScannerService(
                    getInt: _ =>
                    {
                        reads++;
                        if (throwOnRead && reads == 2)
                            throw new InvalidOperationException("progress unavailable");
                        return 0;
                    }, cooldownSeconds: 4f);
                Assert.IsTrue(scanner.TryPulseScan(spec.MapId, player, 10f, out _, out _));
                reads = 0;
                throwOnRead = true;
                List<RpgMapReconPing> failedPings = null;
                Assert.Throws<InvalidOperationException>(() => scanner.TryPulseScan(
                    spec.MapId, player, 14f, out failedPings, out _,
                    filterKind: RpgMapReconPingKind.HiddenCache));
                Assert.IsNotNull(failedPings);
                Assert.IsEmpty(failedPings);
                Assert.AreEqual(0f, scanner.GetRemainingCooldown(14f), 0.001f);
                Assert.AreEqual(1f, scanner.GetRemainingCooldown(13f), 0.001f);

                throwOnRead = false;
                Assert.IsTrue(scanner.TryPulseScan(spec.MapId, player, 14f,
                    out var recovered, out _, filterKind: RpgMapReconPingKind.HiddenCache));
                Assert.IsNotEmpty(recovered);
                Assert.AreEqual(cache.Id, recovered[0].EntityId);
                Assert.AreEqual(4f, scanner.GetRemainingCooldown(14f), 0.001f);

                RpgMapFieldReconScannerService immediate = null;
                bool tryNested = true;
                bool nestedSucceeded = true;
                string nestedBanner = null;
                List<RpgMapReconPing> nestedPings = null;
                immediate = new RpgMapFieldReconScannerService(
                    getInt: _ =>
                    {
                        if (tryNested)
                        {
                            tryNested = false;
                            nestedSucceeded = immediate.TryPulseScan(spec.MapId, player, 30f,
                                out nestedPings, out nestedBanner,
                                filterKind: RpgMapReconPingKind.HiddenCache);
                        }
                        return 0;
                    }, cooldownSeconds: 0f);
                Assert.IsTrue(immediate.TryPulseScan(spec.MapId, player, 20f,
                    out var outer, out _, filterKind: RpgMapReconPingKind.HiddenCache));
                Assert.IsNotEmpty(outer);
                Assert.IsFalse(nestedSucceeded);
                Assert.IsEmpty(nestedPings);
                StringAssert.Contains("勘测正在进行", nestedBanner);
                // A rejected nested scan at 30 seconds must not move the
                // successful clock forward and reject this legitimate retry.
                Assert.IsTrue(immediate.TryPulseScan(spec.MapId, player, 21f, out _, out _));
            }
        }

        [Test]
        public void AllFourRegions_ReconRadiusCannotOverflowEmptyScanReadout()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var cache = RpgMapContentCatalog.GetCaches(spec.MapId)[0];
                var player = new Vector2(cache.Tile.x + 0.5f, cache.Tile.y + 0.5f);
                int diagonal = Mathf.RoundToInt((float)Math.Sqrt(
                    (double)spec.ExpandedWidth * spec.ExpandedWidth +
                    (double)spec.ExpandedHeight * spec.ExpandedHeight));
                var completed = new RpgMapFieldReconScannerService(
                    getInt: _ => 1, cooldownSeconds: 4f);
                Assert.IsTrue(completed.TryPulseScan(spec.MapId, player, 10f,
                    out var empty, out string banner, baseRadiusTiles: float.MaxValue,
                    visibilityMultiplier: 1.5f, filterKind: RpgMapReconPingKind.HiddenCache));
                Assert.IsEmpty(empty);
                Assert.AreEqual("半径 " + diagonal + " 格内暂无未探索目标", banner);
                Assert.AreEqual(4f, completed.GetRemainingCooldown(10f), 0.001f);
                Assert.IsTrue(completed.TryPulseScan(spec.MapId, player, 14f,
                    out _, out string normalBanner, baseRadiusTiles: 100f,
                    visibilityMultiplier: 1.5f, filterKind: RpgMapReconPingKind.HiddenCache));
                Assert.AreEqual("半径 150 格内暂无未探索目标", normalBanner);

                var scanner = new RpgMapFieldReconScannerService(cooldownSeconds: 0f);
                Assert.IsTrue(scanner.TryPulseScan(spec.MapId, player, 10f,
                    out var oversized, out _, baseRadiusTiles: float.MaxValue,
                    visibilityMultiplier: 1.5f, maxResults: int.MaxValue,
                    filterKind: RpgMapReconPingKind.HiddenCache));
                Assert.AreEqual(RpgMapContentCatalog.GetCaches(spec.MapId).Count, oversized.Count);
                Assert.AreEqual(cache.Id, oversized[0].EntityId);
            }
        }

        [Test]
        public void ResolveDirection8Zh_CoversAllEightCompassSectorsAndUnderfoot()
        {
            var origin = new Vector2(100.5f, 100.5f);
            Assert.AreEqual("脚下", RpgMapFieldReconScannerService.ResolveDirection8Zh(origin, new Vector2Int(100, 100)));
            Assert.AreEqual("正东", RpgMapFieldReconScannerService.ResolveDirection8Zh(origin, new Vector2Int(150, 100)));
            Assert.AreEqual("东北", RpgMapFieldReconScannerService.ResolveDirection8Zh(origin, new Vector2Int(150, 150)));
            Assert.AreEqual("正北", RpgMapFieldReconScannerService.ResolveDirection8Zh(origin, new Vector2Int(100, 150)));
            Assert.AreEqual("西北", RpgMapFieldReconScannerService.ResolveDirection8Zh(origin, new Vector2Int(50, 150)));
            Assert.AreEqual("正西", RpgMapFieldReconScannerService.ResolveDirection8Zh(origin, new Vector2Int(50, 100)));
            Assert.AreEqual("西南", RpgMapFieldReconScannerService.ResolveDirection8Zh(origin, new Vector2Int(50, 50)));
            Assert.AreEqual("正南", RpgMapFieldReconScannerService.ResolveDirection8Zh(origin, new Vector2Int(100, 50)));
            Assert.AreEqual("东南", RpgMapFieldReconScannerService.ResolveDirection8Zh(origin, new Vector2Int(150, 50)));
        }
    }
}
