using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xDistrictProgressTrackerTests
    {
        [Test]
        public void All15Districts_PartitionEvery500xMapWithoutOverlapOrGaps()
        {
            var globalIds = new HashSet<string>(StringComparer.Ordinal);
            int totalDistricts = 0;

            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                IReadOnlyList<RpgWorld500xDistrictDef> districts = RpgWorld500xDistrictCatalog.GetDistricts(spec.MapId);
                Assert.GreaterOrEqual(districts.Count, 3, spec.DisplayNameEn);
                totalDistricts += districts.Count;

                long coveredArea = 0;
                for (int i = 0; i < districts.Count; i++)
                {
                    RpgWorld500xDistrictDef a = districts[i];
                    Assert.IsTrue(globalIds.Add(a.Id), a.Id);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(a.DisplayNameZh), a.Id);
                    Assert.GreaterOrEqual(a.BoundsTiles.xMin, 0, a.Id);
                    Assert.GreaterOrEqual(a.BoundsTiles.yMin, 0, a.Id);
                    Assert.LessOrEqual(a.BoundsTiles.xMax, spec.ExpandedWidth, a.Id);
                    Assert.LessOrEqual(a.BoundsTiles.yMax, spec.ExpandedHeight, a.Id);
                    coveredArea += (long)a.BoundsTiles.width * a.BoundsTiles.height;

                    for (int j = i + 1; j < districts.Count; j++)
                    {
                        Assert.IsFalse(a.BoundsTiles.Overlaps(districts[j].BoundsTiles),
                            $"District overlap on {spec.DisplayNameEn}: {a.Id} vs {districts[j].Id}");
                    }
                }

                long expectedArea = (long)spec.ExpandedWidth * spec.ExpandedHeight;
                Assert.AreEqual(expectedArea, coveredArea,
                    $"Districts on {spec.DisplayNameEn} must cover 100% of map area.");
            }

            Assert.AreEqual(15, totalDistricts);
        }

        [Test]
        public void FogOfWarDistrictTransitionAndMilestonesWorkIdempotently()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;

            RpgWorld500xMapLayout soundwell = RpgWorld500xMapLayout.Build(RpgWorldMapId.Soundwell);
            var exploration = new RpgMapExplorationTracker(RpgWorldMapId.Soundwell);
            var cachesCtrl = new RpgWorld500xCachesAndShortcutsController(soundwell, read, write);

            int rewardTotal = 0;
            var tracker = new RpgWorld500xDistrictProgressTracker(
                soundwell.Spec, read, write, m => rewardTotal += m.SaltSilverReward);

            // Entering SW district reveals chunks and fires district entry once
            Assert.IsTrue(tracker.RecordPlayerTile(new Vector2(200.5f, 300.5f), 1, out RpgWorld500xDistrictDef first));
            Assert.AreEqual("sw_dist_sw", first.Id);
            Assert.IsTrue(tracker.IsChunkVisited(6, 9));
            Assert.Greater(tracker.VisitedChunkCount, 0);

            // Staying in same district does not re-fire transition
            Assert.IsFalse(tracker.RecordPlayerTile(new Vector2(220.5f, 300.5f), 1, out _));

            // Crossing into NE district fires transition
            Assert.IsTrue(tracker.RecordPlayerTile(new Vector2(1800.5f, 900.5f), 1, out RpgWorld500xDistrictDef second));
            Assert.AreEqual("sw_dist_ne", second.Id);

            // Claim 25% & 50% milestones once; duplicate call grants nothing
            List<RpgWorld500xCartographyMilestone> firstClaim = tracker.ClaimEligibleMilestones(55);
            Assert.AreEqual(2, firstClaim.Count);
            Assert.AreEqual(135, rewardTotal);
            for (int i = 0; i < firstClaim.Count; i++)
            {
                Assert.IsTrue(firstClaim[i].MakinomKey.StartsWith("rpg.return.world.cartography.", StringComparison.Ordinal));
            }

            List<RpgWorld500xCartographyMilestone> secondClaim = tracker.ClaimEligibleMilestones(55);
            Assert.AreEqual(0, secondClaim.Count);
            Assert.AreEqual(135, rewardTotal);

            // Summary computation returns valid bounded ratios
            RpgWorld500xMapCompletionSummary summary = tracker.ComputeCompletionSummary(soundwell, exploration, cachesCtrl);
            Assert.AreEqual(soundwell.Markers.Count, summary.TotalMarkers);
            Assert.AreEqual(12, summary.TotalCaches);
            Assert.AreEqual(4, summary.TotalShortcuts);
            Assert.AreEqual(4, summary.TotalStorySpots);
            Assert.GreaterOrEqual(summary.OverallCompletionPercent, 0);
            Assert.LessOrEqual(summary.OverallCompletionPercent, 100);
        }

        [Test]
        public void AllFourRegions_CompletionSummaryIgnoresForeignRegionProgressAndRecovers()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var foreignMap = spec.MapId == RpgWorldMapId.Soundwell
                    ? RpgWorldMapId.RedSaltHarbor : RpgWorldMapId.Soundwell;
                var localLayout = RpgWorld500xMapLayout.Build(spec.MapId);
                var foreignLayout = RpgWorld500xMapLayout.Build(foreignMap);
                var localTracker = new RpgMapExplorationTracker(spec.MapId);
                var foreignTracker = new RpgMapExplorationTracker(foreignMap);
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var marker in foreignLayout.Markers)
                    Assert.IsTrue(foreignTracker.TryDiscoverMarker(marker.Id));
                foreach (var cache in RpgWorld500xContentCatalog.GetCaches(foreignMap))
                    store[cache.MakinomKey] = 1;
                foreach (var shortcut in RpgWorld500xContentCatalog.GetShortcuts(foreignMap))
                    store[shortcut.MakinomKey] = 1;

                Func<string, int> read = key => store.TryGetValue(key, out int value) ? value : 0;
                int writes = 0;
                Action<string, int> write = (key, value) => { writes++; store[key] = value; };
                var foreignContent = new RpgWorld500xCachesAndShortcutsController(foreignLayout, read, write);
                Assert.Greater(foreignContent.LootedCacheCount, 0);
                Assert.Greater(foreignContent.UnlockedShortcutCount, 0);
                var tracker = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                int beforeWrites = writes;

                var stale = tracker.ComputeCompletionSummary(foreignLayout, foreignTracker, foreignContent);
                Assert.AreEqual(spec.MapId, stale.MapId);
                Assert.AreEqual(localLayout.Markers.Count, stale.TotalMarkers);
                Assert.AreEqual(0, stale.DiscoveredMarkers);
                Assert.AreEqual(0, stale.LootedCaches);
                Assert.AreEqual(0, stale.UnlockedShortcuts);
                Assert.AreEqual(0, stale.OverallCompletionPercent);
                Assert.AreEqual(beforeWrites, writes);

                var localCache = RpgWorld500xContentCatalog.GetCaches(spec.MapId)[0];
                var localShortcut = RpgWorld500xContentCatalog.GetShortcuts(spec.MapId)[0];
                store[localCache.MakinomKey] = 1;
                store[localShortcut.MakinomKey] = 1;
                Assert.IsTrue(localTracker.TryDiscoverMarker(localLayout.Markers[0].Id));
                var localContent = new RpgWorld500xCachesAndShortcutsController(localLayout, read, write);

                var mixed = tracker.ComputeCompletionSummary(foreignLayout, localTracker, localContent);
                var restored = tracker.ComputeCompletionSummary(localLayout, localTracker, localContent);
                Assert.AreEqual(1, restored.DiscoveredMarkers);
                Assert.AreEqual(1, restored.LootedCaches);
                Assert.AreEqual(1, restored.UnlockedShortcuts);
                Assert.AreEqual(restored.TotalMarkers, mixed.TotalMarkers);
                Assert.AreEqual(restored.DiscoveredMarkers, mixed.DiscoveredMarkers);
                Assert.AreEqual(restored.OverallCompletionPercent, mixed.OverallCompletionPercent);

                var missing = tracker.ComputeCompletionSummary(null, null, foreignContent);
                Assert.AreEqual(restored.TotalMarkers, missing.TotalMarkers);
                Assert.AreEqual(0, missing.OverallCompletionPercent);
                Assert.AreEqual(beforeWrites, writes);
            }
        }

        [Test]
        public void CartographyClaimRequiresPersistedFlagAndRetriesRejectedWritesWithoutDuplicateReward()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                var milestones = RpgWorld500xDistrictCatalog.GetMilestones(spec.MapId);
                int silver = 0;
                int callbacks = 0;
                Action<RpgWorld500xCartographyMilestone> reward = m =>
                {
                    silver += m.SaltSilverReward;
                    callbacks++;
                };

                var readOnly = new RpgWorld500xDistrictProgressTracker(spec, read, onMilestoneClaimed: reward);
                Assert.IsEmpty(readOnly.ClaimEligibleMilestones(100));
                Assert.AreEqual(0, store.Count);
                Assert.AreEqual(0, silver);
                Assert.AreEqual(0, callbacks);

                bool rejectFirst = true;
                var tracker = new RpgWorld500xDistrictProgressTracker(spec, read,
                    (k, v) =>
                    {
                        if (!rejectFirst || k != milestones[0].MakinomKey)
                            store[k] = v;
                    }, reward);

                var first = tracker.ClaimEligibleMilestones(55);
                Assert.AreEqual(1, first.Count);
                Assert.AreEqual(milestones[1].MakinomKey, first[0].MakinomKey);
                Assert.AreEqual(90, silver);
                Assert.AreEqual(1, callbacks);
                Assert.IsFalse(store.ContainsKey(milestones[0].MakinomKey));
                Assert.AreEqual(1, tracker.BuildCartographyPreview(55).ClaimableCount);
                Assert.IsEmpty(tracker.ClaimEligibleMilestones(55));
                Assert.AreEqual(90, silver);

                rejectFirst = false;
                var retry = tracker.ClaimEligibleMilestones(55);
                Assert.AreEqual(1, retry.Count);
                Assert.AreEqual(milestones[0].MakinomKey, retry[0].MakinomKey);
                Assert.AreEqual(1, store[milestones[0].MakinomKey]);
                Assert.AreEqual(135, silver);
                Assert.AreEqual(2, callbacks);
                Assert.IsEmpty(tracker.ClaimEligibleMilestones(55));

                var restored = new RpgWorld500xDistrictProgressTracker(spec, read, (k, v) => store[k] = v, reward);
                Assert.IsEmpty(restored.ClaimEligibleMilestones(55));
                Assert.AreEqual(1, restored.ClaimEligibleMilestones(100).Count);
                Assert.AreEqual(315, silver);
                Assert.AreEqual(3, callbacks);
                Assert.IsEmpty(restored.ClaimEligibleMilestones(100));
                Assert.AreEqual(0, restored.BuildCartographyPreview(100).ClaimableCount);
            }
        }

        [Test]
        public void AllFourRegions_CartographyClaimBlocksReentrantPersistenceAndRewardCallbacks()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var milestones = RpgWorld500xDistrictCatalog.GetMilestones(spec.MapId);
                RpgWorld500xDistrictProgressTracker tracker = null;
                bool readReentered = false;
                bool writeReentered = false;
                bool rewardReentered = false;
                int rewards = 0;
                int silver = 0;
                int writes = 0;
                bool rejectFirst = true;
                tracker = new RpgWorld500xDistrictProgressTracker(spec,
                    key =>
                    {
                        if (tracker != null && key == milestones[0].MakinomKey && !readReentered)
                        {
                            readReentered = true;
                            Assert.IsEmpty(tracker.ClaimEligibleMilestones(100));
                        }
                        return store.TryGetValue(key, out int value) ? value : 0;
                    },
                    (key, value) =>
                    {
                        writes++;
                        if (!writeReentered)
                        {
                            writeReentered = true;
                            Assert.IsEmpty(tracker.ClaimEligibleMilestones(100));
                        }
                        if (!rejectFirst || key != milestones[0].MakinomKey)
                            store[key] = value;
                    },
                    m =>
                    {
                        rewards++;
                        silver += m.SaltSilverReward;
                        if (!rewardReentered)
                        {
                            rewardReentered = true;
                            Assert.IsEmpty(tracker.ClaimEligibleMilestones(100));
                        }
                    });

                var first = tracker.ClaimEligibleMilestones(55);
                Assert.IsTrue(readReentered && writeReentered && rewardReentered);
                Assert.AreEqual(1, first.Count);
                Assert.AreEqual(milestones[1].MakinomKey, first[0].MakinomKey);
                Assert.AreEqual(2, writes);
                Assert.AreEqual(1, rewards);
                Assert.AreEqual(90, silver);
                Assert.IsFalse(store.ContainsKey(milestones[0].MakinomKey));
                Assert.IsFalse(store.ContainsKey(milestones[2].MakinomKey));

                rejectFirst = false;
                Assert.AreEqual(1, tracker.ClaimEligibleMilestones(55).Count);
                Assert.AreEqual(135, silver);
                Assert.AreEqual(1, tracker.ClaimEligibleMilestones(100).Count);
                Assert.AreEqual(315, silver);
                Assert.AreEqual(3, rewards);
                Assert.AreEqual(4, writes);
                Assert.IsEmpty(tracker.ClaimEligibleMilestones(100));
                Assert.AreEqual(4, writes);
            }
        }

        [Test]
        public void AllFourRegions_CartographyClaimReleasesReservationAfterWriteException()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                bool fail = true;
                int silver = 0;
                var tracker = new RpgWorld500xDistrictProgressTracker(spec,
                    k => store.TryGetValue(k, out int value) ? value : 0,
                    (k, v) =>
                    {
                        if (fail)
                            throw new InvalidOperationException("Injected write failure");
                        store[k] = v;
                    }, m => silver += m.SaltSilverReward);

                Assert.Throws<InvalidOperationException>(() => tracker.ClaimEligibleMilestones(25));
                Assert.AreEqual(0, silver);
                fail = false;
                Assert.AreEqual(1, tracker.ClaimEligibleMilestones(25).Count);
                Assert.AreEqual(45, silver);
                Assert.IsEmpty(tracker.ClaimEligibleMilestones(25));
            }
        }

        [Test]
        public void AllFourRegions_FogRevealRequiresPersistedBitsAndRetriesRejectedWrites()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                bool reject = true;
                bool partial = false;
                int writes = 0;
                Action<string, int> write = (k, v) =>
                {
                    writes++;
                    if (!reject)
                        store[k] = partial ? v & 1 : v;
                };
                var tracker = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                var first = new Vector2(0.5f, 0.5f);
                var second = new Vector2(RpgLargeMapChunkRenderer.ChunkSizeTiles + 0.5f, 0.5f);
                tracker.RecordPlayerTile(first, 0, out var district);
                Assert.IsFalse(tracker.IsChunkVisited(0, 0), spec.MapId.ToString());
                Assert.AreEqual(0, tracker.VisitedChunkCount);
                Assert.AreEqual(0f, tracker.ComputeDistrictChunkCoverageRatio(district.Id), 0.0001f);
                Assert.IsEmpty(store);
                Assert.AreEqual(1, writes);

                reject = false;
                tracker.RecordPlayerTile(first, 0, out _);
                Assert.IsTrue(tracker.IsChunkVisited(0, 0));
                Assert.AreEqual(1, tracker.VisitedChunkCount);
                Assert.AreEqual(2, writes);
                tracker.RecordPlayerTile(first, 0, out _);
                Assert.AreEqual(2, writes, "Confirmed chunks must not write again.");

                partial = true;
                tracker.RecordPlayerTile(second, 0, out _);
                Assert.IsTrue(tracker.IsChunkVisited(0, 0));
                Assert.IsFalse(tracker.IsChunkVisited(1, 0));
                Assert.AreEqual(1, tracker.VisitedChunkCount);
                Assert.AreEqual(3, writes);
                var restoredBeforeRetry = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                Assert.AreEqual(tracker.VisitedChunkCount, restoredBeforeRetry.VisitedChunkCount);

                partial = false;
                tracker.RecordPlayerTile(second, 0, out _);
                Assert.AreEqual(2, tracker.VisitedChunkCount);
                Assert.IsTrue(tracker.IsChunkVisited(1, 0));
                Assert.AreEqual(4, writes);
                var restored = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                Assert.AreEqual(2, restored.VisitedChunkCount);
                Assert.IsTrue(restored.IsChunkVisited(0, 0));
                Assert.IsTrue(restored.IsChunkVisited(1, 0));

                var readOnly = new RpgWorld500xDistrictProgressTracker(spec, read);
                readOnly.RecordPlayerTile(new Vector2(2 * RpgLargeMapChunkRenderer.ChunkSizeTiles + 0.5f, 0.5f), 0, out _);
                Assert.AreEqual(2, readOnly.VisitedChunkCount);
                Assert.IsFalse(readOnly.IsChunkVisited(2, 0));

                var sessionOnly = new RpgWorld500xDistrictProgressTracker(spec);
                sessionOnly.RecordPlayerTile(first, 0, out _);
                Assert.AreEqual(1, sessionOnly.VisitedChunkCount);
                Assert.IsTrue(sessionOnly.IsChunkVisited(0, 0));
            }
        }

        [Test]
        public void AllFourRegions_StaleFogTrackersPreserveSharedBlockAndAvoidDuplicateWrites()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                int writes = 0;
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                Action<string, int> write = (k, v) => { writes++; store[k] = v; };
                var first = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                var stale = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                float chunkSize = RpgLargeMapChunkRenderer.ChunkSizeTiles;
                var a = new Vector2(0.5f, 0.5f);
                var b = new Vector2(chunkSize + 0.5f, 0.5f);
                var c = new Vector2(2 * chunkSize + 0.5f, 0.5f);

                first.RecordPlayerTile(a, 0, out _);
                Assert.AreEqual(1, writes);
                Assert.IsFalse(stale.IsChunkVisited(0, 0));
                stale.RecordPlayerTile(b, 0, out _);
                Assert.AreEqual(2, writes);
                Assert.IsTrue(stale.IsChunkVisited(0, 0));
                Assert.IsTrue(stale.IsChunkVisited(1, 0));
                Assert.AreEqual(2, stale.VisitedChunkCount);

                first.RecordPlayerTile(b, 0, out _);
                Assert.AreEqual(2, writes, "Already persisted chunks must not write again.");
                Assert.AreEqual(2, first.VisitedChunkCount);

                first.RecordPlayerTile(c, 0, out _);
                Assert.AreEqual(3, writes);
                stale.RecordPlayerTile(c, 0, out _);
                Assert.AreEqual(3, writes);
                Assert.AreEqual(3, stale.VisitedChunkCount);
                Assert.AreEqual(1, store.Count);
                var restored = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                Assert.AreEqual(3, restored.VisitedChunkCount);
                for (int x = 0; x < 3; x++)
                    Assert.IsTrue(restored.IsChunkVisited(x, 0), spec.MapId.ToString());
            }
        }

        [Test]
        public void FogCoveragePersistsInCompactRegionalBlocksWithoutRepeatWrites()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            int writes = 0;
            Action<string, int> write = (k, v) => { store[k] = v; writes++; };
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                var tracker = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                Assert.AreEqual(0, tracker.VisitedChunkCount);
                tracker.RecordPlayerTile(new Vector2(200.5f, 300.5f), 1, out _);
                int visited = tracker.VisitedChunkCount;
                int priorWrites = writes;
                tracker.RecordPlayerTile(new Vector2(200.5f, 300.5f), 1, out _);
                Assert.AreEqual(priorWrites, writes);
                var restored = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                Assert.AreEqual(visited, restored.VisitedChunkCount);
                Assert.IsTrue(restored.IsChunkVisited(6, 9));
                Assert.IsFalse(restored.IsChunkVisited(0, 0));
                Assert.IsEmpty(restored.CurrentDistrictId);
            }
            foreach (var entry in store)
            {
                StringAssert.StartsWith("rpg.return.world.cartography.fog.", entry.Key);
                Assert.Greater(entry.Value, 0);
            }
            Assert.Less(store.Count, 4 * 9);
        }

        [Test]
        public void RecordPlayerTile_RejectsOutOfBoundsAndBoundsOversizedRevealWork()
        {
            RpgExpandedMapSpec spec = RpgExpandedWorldScale.GetSpec(RpgWorldMapId.Soundwell);
            var tracker = new RpgWorld500xDistrictProgressTracker(spec);
            var invalid = new[]
            {
                new Vector2(-0.1f, 300f),
                new Vector2(200f, -0.1f),
                new Vector2(spec.ExpandedWidth, 300f),
                new Vector2(200f, spec.ExpandedHeight),
                new Vector2(float.MaxValue, 300f),
                new Vector2(float.NaN, 300f)
            };
            foreach (Vector2 tile in invalid)
            {
                Assert.IsFalse(tracker.RecordPlayerTile(tile, 1, out _));
                Assert.AreEqual(0, tracker.VisitedChunkCount);
                Assert.IsEmpty(tracker.CurrentDistrictId);
            }

            Assert.IsTrue(tracker.RecordPlayerTile(new Vector2(200.5f, 300.5f), 0, out var entered));
            Assert.AreEqual(1, tracker.VisitedChunkCount);
            Assert.IsFalse(tracker.RecordPlayerTile(invalid[2], int.MaxValue, out _));
            Assert.AreEqual(1, tracker.VisitedChunkCount);
            Assert.AreEqual(entered.Id, tracker.CurrentDistrictId);

            // Valid positions retain square reveal semantics, with work bounded to map size.
            Assert.IsFalse(tracker.RecordPlayerTile(new Vector2(200.5f, 300.5f), int.MaxValue, out _));
            Assert.AreEqual(tracker.TotalChunks, tracker.VisitedChunkCount);
        }

        [Test]
        public void BuildCartographyPreviewAndDistrictCoverage_AreReadOnlyAndTrackThresholdsAccurately()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;

            RpgWorld500xMapLayout soundwell = RpgWorld500xMapLayout.Build(RpgWorldMapId.Soundwell);
            int rewardTotal = 0;
            var tracker = new RpgWorld500xDistrictProgressTracker(
                soundwell.Spec, read, write, m => rewardTotal += m.SaltSilverReward);

            // District coverage starts at 0, handles unknown/empty ids safely, and increases on visit.
            Assert.AreEqual(0f, tracker.ComputeDistrictChunkCoverageRatio(null), 0.0001f);
            Assert.AreEqual(0f, tracker.ComputeDistrictChunkCoverageRatio("unknown_district"), 0.0001f);
            Assert.AreEqual(0f, tracker.ComputeDistrictChunkCoverageRatio("sw_dist_sw"), 0.0001f);
            tracker.RecordPlayerTile(new Vector2(200.5f, 300.5f), 1, out _);
            Assert.Greater(tracker.ComputeDistrictChunkCoverageRatio("sw_dist_sw"), 0f);
            Assert.AreEqual(0f, tracker.ComputeDistrictChunkCoverageRatio("sw_dist_ne"), 0.0001f);

            int persistedFogFacts = store.Count;
            Assert.Greater(persistedFogFacts, 0);

            // Below 25%: next threshold is 25%, remaining silver is 45 + 90 + 180 = 315.
            RpgWorld500xCartographyProgressPreview early = tracker.BuildCartographyPreview(10);
            Assert.AreEqual(RpgWorldMapId.Soundwell, early.MapId);
            Assert.AreEqual(0, early.ClaimedCount);
            Assert.AreEqual(3, early.TotalMilestones);
            Assert.AreEqual(0, early.ClaimableCount);
            Assert.AreEqual(315, early.RemainingSaltSilver);
            Assert.IsTrue(early.HasNextThreshold);
            Assert.AreEqual(25, early.NextThresholdPercent);
            StringAssert.Contains("下一阶 25%", early.SummaryZh);

            // At 55%: 25% & 50% are claimable (+135), strictly read-only (no writes or callbacks).
            RpgWorld500xCartographyProgressPreview ready = tracker.BuildCartographyPreview(55);
            Assert.AreEqual(0, ready.ClaimedCount);
            Assert.AreEqual(2, ready.ClaimableCount);
            Assert.AreEqual(135, ready.ClaimableSaltSilver);
            Assert.AreEqual(315, ready.RemainingSaltSilver);
            Assert.IsTrue(ready.HasNextThreshold);
            Assert.AreEqual(100, ready.NextThresholdPercent);
            StringAssert.Contains("可领 2 项（+135 盐银）", ready.SummaryZh);
            Assert.AreEqual(persistedFogFacts, store.Count);
            Assert.AreEqual(0, rewardTotal);

            // After claiming all 3 at 100%: 3/3 claimed, 0 remaining, cleared copy.
            Assert.AreEqual(3, tracker.ClaimEligibleMilestones(100).Count);
            Assert.AreEqual(315, rewardTotal);
            RpgWorld500xCartographyProgressPreview cleared = tracker.BuildCartographyPreview(100);
            Assert.AreEqual(3, cleared.ClaimedCount);
            Assert.AreEqual(0, cleared.ClaimableCount);
            Assert.AreEqual(0, cleared.RemainingSaltSilver);
            Assert.IsFalse(cleared.HasNextThreshold);
            StringAssert.Contains("本境堪舆里程碑已全部结清", cleared.SummaryZh);
        }
    }
}
