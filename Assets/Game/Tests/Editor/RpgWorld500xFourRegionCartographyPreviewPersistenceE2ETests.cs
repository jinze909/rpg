using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionCartographyPreviewPersistenceE2ETests
    {
        [Test]
        public void AllFourRegions_CartographyFinalMilestoneRequiresLastUnvisitedChunk()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var layout = RpgWorld500xMapLayout.Build(spec.MapId);
                var exploration = new RpgMapExplorationTracker(spec.MapId);
                foreach (var marker in layout.Markers)
                    Assert.IsTrue(exploration.TryDiscoverMarker(marker.Id));

                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var cache in RpgWorld500xContentCatalog.GetCaches(spec.MapId))
                    store[cache.MakinomKey] = 1;
                foreach (var shortcut in RpgWorld500xContentCatalog.GetShortcuts(spec.MapId))
                    store[shortcut.MakinomKey] = 1;
                foreach (var spot in RpgWorld500xLivingWorldCatalog.GetStorySpots(spec.MapId))
                    store[spot.MakinomKey] = 1;

                Func<string, int> read = key => store.TryGetValue(key, out int value) ? value : 0;
                Action<string, int> write = (key, value) => store[key] = value;
                var content = new RpgWorld500xCachesAndShortcutsController(layout, read, write);
                int silver = 0;
                var tracker = new RpgWorld500xDistrictProgressTracker(
                    spec, read, write, m => silver += m.SaltSilverReward);
                int chunkSize = RpgLargeMapChunkRenderer.ChunkSizeTiles;
                int width = spec.ExpandedWidth / chunkSize;
                int height = spec.ExpandedHeight / chunkSize;

                // Reveal all but the final chunk through the real fog tracker.
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (x == width - 1 && y == height - 1)
                            continue;
                        tracker.RecordPlayerTile(
                            new Vector2(x * chunkSize + 0.5f, y * chunkSize + 0.5f), 0, out _);
                    }
                }

                // Restore the persisted fog before previewing or paying rewards.
                tracker = new RpgWorld500xDistrictProgressTracker(
                    spec, read, write, m => silver += m.SaltSilverReward);
                var almost = tracker.ComputeCompletionSummary(layout, exploration, content);
                Assert.AreEqual(almost.TotalChunks - 1, almost.VisitedChunks);
                Assert.AreEqual(1f, almost.PoiCompletionRatio);
                Assert.Less(almost.ChunkCoverageRatio, 1f);
                Assert.AreEqual(99, almost.OverallCompletionPercent, spec.MapId.ToString());
                var preview = tracker.BuildCartographyPreview(almost.OverallCompletionPercent);
                Assert.AreEqual(2, preview.ClaimableCount);
                Assert.AreEqual(100, preview.NextThresholdPercent);
                Assert.AreEqual(2, tracker.ClaimEligibleMilestones(almost.OverallCompletionPercent).Count);
                Assert.AreEqual(135, silver);
                Assert.IsEmpty(tracker.ClaimEligibleMilestones(almost.OverallCompletionPercent));

                tracker.RecordPlayerTile(
                    new Vector2((width - 1) * chunkSize + 0.5f, (height - 1) * chunkSize + 0.5f),
                    0, out _);
                var complete = tracker.ComputeCompletionSummary(layout, exploration, content);
                Assert.AreEqual(complete.TotalChunks, complete.VisitedChunks);
                Assert.AreEqual(100, complete.OverallCompletionPercent);
                Assert.AreEqual(1, tracker.BuildCartographyPreview(complete.OverallCompletionPercent).ClaimableCount);
                Assert.AreEqual(1, tracker.ClaimEligibleMilestones(complete.OverallCompletionPercent).Count);
                Assert.AreEqual(315, silver);
                Assert.IsEmpty(tracker.ClaimEligibleMilestones(complete.OverallCompletionPercent));

                var restored = new RpgWorld500xDistrictProgressTracker(
                    spec, read, write, m => silver += m.SaltSilverReward);
                var saved = restored.ComputeCompletionSummary(layout, exploration, content);
                Assert.AreEqual(100, saved.OverallCompletionPercent);
                Assert.IsEmpty(restored.ClaimEligibleMilestones(saved.OverallCompletionPercent));
                Assert.AreEqual(315, silver);
            }
        }

        [Test]
        public void DistrictProgressTracker_AcrossAllFourRegions_PersistsFogBlocksAndPreviewsClaimsMilestonesIdempotently()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.That(specs.Count, Is.EqualTo(4));

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                int writes = 0;
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                Action<string, int> write = (k, v) =>
                {
                    store[k] = v;
                    writes++;
                };

                var tracker = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                Assert.That(tracker.VisitedChunkCount, Is.EqualTo(0));

                tracker.RecordPlayerTile(new Vector2(200.5f, 300.5f), 1, out _);
                int visited = tracker.VisitedChunkCount;
                Assert.That(visited, Is.GreaterThan(0));
                Assert.IsTrue(tracker.IsChunkVisited(6, 9));
                Assert.IsFalse(tracker.IsChunkVisited(0, 0));

                int writesAfterFirstReveal = writes;
                tracker.RecordPlayerTile(new Vector2(200.5f, 300.5f), 1, out _);
                Assert.That(writes, Is.EqualTo(writesAfterFirstReveal));

                var restored = new RpgWorld500xDistrictProgressTracker(spec, read, write);
                Assert.That(restored.VisitedChunkCount, Is.EqualTo(visited));
                Assert.IsTrue(restored.IsChunkVisited(6, 9));
                Assert.IsFalse(restored.IsChunkVisited(0, 0));

                int storeBeforePreview = store.Count;
                var early = restored.BuildCartographyPreview(10);
                Assert.That(early.MapId, Is.EqualTo(spec.MapId));
                Assert.IsTrue(early.HasNextThreshold);
                Assert.That(early.NextThresholdPercent, Is.EqualTo(25));
                Assert.That(store.Count, Is.EqualTo(storeBeforePreview));

                var mid = restored.BuildCartographyPreview(60);
                Assert.IsTrue(mid.HasNextThreshold);
                Assert.That(mid.NextThresholdPercent, Is.EqualTo(100));
                StringAssert.Contains("可领 2 项", mid.SummaryZh);
                Assert.That(store.Count, Is.EqualTo(storeBeforePreview));

                var claimedMid = restored.ClaimEligibleMilestones(60);
                Assert.That(claimedMid.Count, Is.EqualTo(2));

                var claimedFinal = restored.ClaimEligibleMilestones(100);
                Assert.That(claimedFinal.Count, Is.EqualTo(1));

                var finished = restored.BuildCartographyPreview(100);
                Assert.IsFalse(finished.HasNextThreshold);
                StringAssert.Contains("本境堪舆里程碑已全部结清", finished.SummaryZh);
                Assert.IsEmpty(restored.ClaimEligibleMilestones(100));
            }
        }

        [Test]
        public void DistrictProgressTracker_AcrossAllFourRegions_KeepsRegionalFogAndMilestoneKeysIsolated()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.That(specs.Count, Is.EqualTo(4));

            var sharedStore = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => sharedStore.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => sharedStore[k] = v;

            var firstTracker = new RpgWorld500xDistrictProgressTracker(specs[0], read, write);
            firstTracker.RecordPlayerTile(new Vector2(200.5f, 300.5f), 1, out _);
            Assert.That(firstTracker.ClaimEligibleMilestones(100).Count, Is.EqualTo(3));

            for (int i = 1; i < specs.Count; i++)
            {
                var otherTracker = new RpgWorld500xDistrictProgressTracker(specs[i], read, write);
                Assert.That(otherTracker.VisitedChunkCount, Is.EqualTo(0));
                Assert.IsFalse(otherTracker.IsChunkVisited(6, 9));
                var preview = otherTracker.BuildCartographyPreview(10);
                Assert.That(preview.MapId, Is.EqualTo(specs[i].MapId));
                Assert.IsTrue(preview.HasNextThreshold);
                Assert.That(preview.NextThresholdPercent, Is.EqualTo(25));
                Assert.That(otherTracker.ClaimEligibleMilestones(100).Count, Is.EqualTo(3));
            }
        }
    }
}
