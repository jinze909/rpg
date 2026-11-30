using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionDangerTacticalBriefServiceMatrixE2ETests
    {
        [Test]
        public void AllFourRegions_DangerBriefPrefersActualNearestWithinRoundedDistanceTie()
        {
            Assert.That(RpgExpandedWorldScale.AllSpecs.Count, Is.EqualTo(4));
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: spec.MapId,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var host = boot.Driver.Facade.Session.Host;
                    var zones = new List<RpgMapLandmarkMarker>();
                    foreach (var marker in host.Layout.Markers)
                    {
                        if (marker.Category == RpgMapMarkerCategory.DangerZone)
                            zones.Add(marker);
                    }
                    zones.Sort((a, b) => StringComparer.Ordinal.Compare(a.Id, b.Id));

                    bool found = false;
                    for (int i = 0; i < zones.Count && !found; i++)
                    {
                        for (int j = i + 1; j < zones.Count && !found; j++)
                        {
                            var far = zones[i];
                            var near = zones[j];
                            Vector2 a = new Vector2(far.Tile.x + 0.5f, far.Tile.y + 0.5f);
                            Vector2 b = new Vector2(near.Tile.x + 0.5f, near.Tile.y + 0.5f);
                            Vector2 direction = (b - a).normalized;
                            Vector2 perpendicular = new Vector2(-direction.y, direction.x);
                            // Search the bisector for a walkable point with an
                            // equal displayed distance but unequal real distances.
                            for (int offset = -4000; offset <= 4000 && !found; offset++)
                            {
                                Vector2 p = (a + b) * 0.5f + perpendicular * offset + direction * 0.1f;
                                if (p.x < 0f || p.y < 0f ||
                                    p.x >= host.Layout.Width || p.y >= host.Layout.Height)
                                    continue;
                                float farDistance = Vector2.Distance(p, a);
                                float nearDistance = Vector2.Distance(p, b);
                                if (farDistance <= nearDistance ||
                                    Mathf.CeilToInt(farDistance) != Mathf.CeilToInt(nearDistance))
                                    continue;
                                if (!host.TryPlaceAtWalkablePosition(p))
                                    continue;

                                string farKey = RpgWorld500xDangerVictoryRewardService.FirstClearKey(far.Id);
                                string nearKey = RpgWorld500xDangerVictoryRewardService.FirstClearKey(near.Id);
                                bool clearNear = false;
                                Func<string, int> read = key =>
                                    key == farKey || (key == nearKey && !clearNear) ? 0 : 1;
                                var brief = RpgWorld500xDangerZoneTacticalBriefService.BuildRegionBrief(
                                    boot, overrideGetInt: read);
                                Assert.AreEqual(2, brief.RemainingDangerZones, spec.MapId.ToString());
                                Assert.IsTrue(brief.HasNearestUncleared);
                                Assert.AreEqual(near.Id, brief.NearestUnclearedZone.MarkerId);
                                Assert.AreEqual(near.Id, brief.Entries[0].MarkerId);
                                Assert.AreEqual(far.Id, brief.Entries[1].MarkerId);
                                Assert.AreEqual(brief.Entries[0].DistanceTiles, brief.Entries[1].DistanceTiles);
                                clearNear = true;
                                var next = RpgWorld500xDangerZoneTacticalBriefService.BuildRegionBrief(
                                    boot, overrideGetInt: read);
                                Assert.AreEqual(1, next.RemainingDangerZones);
                                Assert.AreEqual(far.Id, next.NearestUnclearedZone.MarkerId);
                                found = true;
                            }
                        }
                    }
                    Assert.IsTrue(found, "No walkable rounded-distance tie in " + spec.MapId);
                }
            }
        }

        [Test]
        public void DangerBriefAndFirstClearRewardServices_AcrossAllFourRegions_StaySynchronizedAcrossPersistedFlagValues()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.That(specs.Count, Is.EqualTo(4));

            for (int i = 0; i < specs.Count; i++)
            {
                var mapId = specs[i].MapId;
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: mapId,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var flags = new Dictionary<string, int>(StringComparer.Ordinal);
                    Func<string, int> read = k => flags.TryGetValue(k, out int v) ? v : 0;

                    var baseline = RpgWorld500xDangerZoneTacticalBriefService.BuildRegionBrief(
                        boot, elapsedSeconds: 5f, overrideGetInt: read);
                    Assert.That(baseline.TotalDangerZones, Is.GreaterThan(0));
                    string markerId = baseline.NearestUnclearedZone.MarkerId;
                    string key = RpgWorld500xDangerVictoryRewardService.FirstClearKey(markerId);

                    foreach (int persistedValue in new[] { 0, 1, 2, -1 })
                    {
                        flags[key] = persistedValue;
                        var brief = RpgWorld500xDangerZoneTacticalBriefService.BuildRegionBrief(
                            boot, elapsedSeconds: 5f, overrideGetInt: read);
                        var preview = RpgWorld500xDangerVictoryRewardService.PreviewVictoryReward(
                            mapId, markerId, false, read);
                        var remaining = RpgWorld500xDangerVictoryRewardService.SummarizeRemainingFirstClearRewards(
                            boot.Driver.Facade.Session.Host.Layout, read);
                        var payouts = RpgWorld500xDangerZoneTacticalBriefService.SummarizeRemainingPayouts(brief);

                        Assert.That(!preview.IsFirstClear, Is.EqualTo(persistedValue != 0));
                        Assert.That(brief.ClearedDangerZones, Is.EqualTo(remaining.ClearedDangerZones));
                        Assert.That(payouts.RemainingZones, Is.EqualTo(remaining.RemainingDangerZones));
                        Assert.That(payouts.RemainingStandardSilver, Is.EqualTo(remaining.RemainingStandardSaltSilver));
                        Assert.That(payouts.RemainingLockBreakSilver, Is.EqualTo(remaining.RemainingLockBreakSaltSilver));
                        Assert.That(flags[key], Is.EqualTo(persistedValue));
                    }
                }
            }
        }

        [Test]
        public void DangerZoneTacticalBriefService_AcrossAllFourRegions_ScalesWithStormFiltersEntriesAndZeroesWhenCleared()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.That(specs.Count, Is.EqualTo(4));

            for (int i = 0; i < specs.Count; i++)
            {
                var mapId = specs[i].MapId;
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: mapId,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var flags = new Dictionary<string, int>(StringComparer.Ordinal);
                    Func<string, int> read = k => flags.TryGetValue(k, out int v) ? v : 0;

                    boot.Driver.Facade.Atmosphere.SetWeather(mapId, RpgWorld500xWeatherKind.Clear);
                    var clearBrief = RpgWorld500xDangerZoneTacticalBriefService.BuildRegionBrief(
                        boot, elapsedSeconds: 5f, overrideGetInt: read);
                    var clearPayout = RpgWorld500xDangerZoneTacticalBriefService.SummarizeRemainingPayouts(clearBrief);
                    Assert.That(clearPayout.MapId, Is.EqualTo(mapId));
                    Assert.That(clearPayout.RemainingZones, Is.EqualTo(clearBrief.TotalDangerZones));
                    Assert.That(clearPayout.RemainingStandardSilver, Is.GreaterThan(0));
                    Assert.That(clearPayout.RemainingLockBreakSilver, Is.GreaterThan(clearPayout.RemainingStandardSilver));
                    Assert.That(clearPayout.LockBreakBonusSilver, Is.EqualTo(clearPayout.RemainingLockBreakSilver - clearPayout.RemainingStandardSilver));
                    Assert.IsFalse(string.IsNullOrEmpty(clearPayout.TopRecommendedSupplyId));
                    StringAssert.Contains("清剿收益预估", clearPayout.SummaryZh);

                    boot.Driver.Facade.Atmosphere.SetWeather(mapId, RpgWorld500xWeatherKind.GaleStorm);
                    var stormBrief = RpgWorld500xDangerZoneTacticalBriefService.BuildRegionBrief(
                        boot, elapsedSeconds: 5f, overrideGetInt: read);
                    var stormPayout = RpgWorld500xDangerZoneTacticalBriefService.SummarizeRemainingPayouts(stormBrief);
                    Assert.That(stormPayout.PeakEffectiveThreatLevel, Is.GreaterThanOrEqualTo(clearPayout.PeakEffectiveThreatLevel));

                    var sampleTier = stormBrief.Entries[0].Tier;
                    int sampleLevel = stormBrief.Entries[0].EffectiveThreatLevel;
                    var filtered = RpgWorld500xDangerZoneTacticalBriefService.FilterEntries(
                        stormBrief,
                        unclearedOnly: true,
                        minEffectiveThreatLevel: sampleLevel,
                        tierFilter: sampleTier);
                    Assert.That(filtered.Count, Is.GreaterThan(0));
                    for (int j = 0; j < filtered.Count; j++)
                    {
                        Assert.IsFalse(filtered[j].IsCleared);
                        Assert.That(filtered[j].Tier, Is.EqualTo(sampleTier));
                        Assert.That(filtered[j].EffectiveThreatLevel, Is.GreaterThanOrEqualTo(sampleLevel));
                    }

                    for (int j = 0; j < stormBrief.Entries.Count; j++)
                    {
                        flags[RpgWorld500xDangerVictoryRewardService.FirstClearKey(stormBrief.Entries[j].MarkerId)] = 1;
                    }

                    var clearedBrief = RpgWorld500xDangerZoneTacticalBriefService.BuildRegionBrief(
                        boot, elapsedSeconds: 5f, overrideGetInt: read);
                    var clearedPayout = RpgWorld500xDangerZoneTacticalBriefService.SummarizeRemainingPayouts(clearedBrief);
                    Assert.That(clearedPayout.RemainingZones, Is.EqualTo(0));
                    Assert.That(clearedPayout.RemainingStandardSilver, Is.EqualTo(0));
                    Assert.That(clearedPayout.RemainingLockBreakSilver, Is.EqualTo(0));
                    Assert.That(clearedPayout.PeakEffectiveThreatLevel, Is.EqualTo(0));
                    Assert.That(clearedPayout.TopRecommendedSupplyId, Is.EqualTo(string.Empty));
                    StringAssert.Contains("已全部首破", clearedPayout.SummaryZh);
                    Assert.IsEmpty(RpgWorld500xDangerZoneTacticalBriefService.FilterEntries(clearedBrief, unclearedOnly: true));
                }
            }
        }
    }
}
