using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapDangerZoneTacticalBriefTests
    {
        [Test]
        public void BuildRegionBrief_RanksNearestUnclearedScalesWithWeatherAndTracksFirstClears()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                var clearFlags = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => clearFlags.TryGetValue(k, out int v) ? v : 0;

                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                RpgMapRegionThreatBrief clearBrief =
                    RpgMapDangerZoneTacticalBriefService.BuildRegionBrief(boot, elapsedSeconds: 5f, overrideGetInt: read);

                Assert.AreEqual(RpgWorldMapId.Soundwell, clearBrief.MapId);
                Assert.Greater(clearBrief.TotalDangerZones, 0);
                Assert.AreEqual(0, clearBrief.ClearedDangerZones);
                Assert.AreEqual(clearBrief.TotalDangerZones, clearBrief.RemainingDangerZones);
                Assert.IsTrue(clearBrief.HasNearestUncleared);
                Assert.AreEqual(clearBrief.Entries[0].MarkerId, clearBrief.NearestUnclearedZone.MarkerId);
                Assert.Greater(clearBrief.NearestUnclearedZone.EstimatedLockBreakSilver,
                    clearBrief.NearestUnclearedZone.EstimatedStandardSilver);
                Assert.IsTrue(clearBrief.FormattedBriefZh.Contains("危险区战备简报"));

                int clearLevel = clearBrief.NearestUnclearedZone.EffectiveThreatLevel;

                // GaleStorm elevates effective threat level; MistFog lowers it for stealth advantage.
                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.GaleStorm);
                RpgMapRegionThreatBrief stormBrief =
                    RpgMapDangerZoneTacticalBriefService.BuildRegionBrief(boot, elapsedSeconds: 5f, overrideGetInt: read);
                Assert.GreaterOrEqual(stormBrief.NearestUnclearedZone.EffectiveThreatLevel, clearLevel);

                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.MistFog);
                RpgMapRegionThreatBrief fogBrief =
                    RpgMapDangerZoneTacticalBriefService.BuildRegionBrief(boot, elapsedSeconds: 5f, overrideGetInt: read);
                Assert.LessOrEqual(fogBrief.NearestUnclearedZone.EffectiveThreatLevel, clearLevel);

                // Marking the nearest zone cleared moves it after remaining uncleared targets.
                string firstId = clearBrief.NearestUnclearedZone.MarkerId;
                clearFlags[RpgMapDangerVictoryRewardService.FirstClearKey(firstId)] = 1;

                RpgMapRegionThreatBrief afterClear =
                    RpgMapDangerZoneTacticalBriefService.BuildRegionBrief(boot, elapsedSeconds: 5f, overrideGetInt: read);
                Assert.AreEqual(1, afterClear.ClearedDangerZones);
                Assert.AreEqual(clearBrief.TotalDangerZones - 1, afterClear.RemainingDangerZones);
                if (afterClear.RemainingDangerZones > 0)
                {
                    Assert.IsTrue(afterClear.HasNearestUncleared);
                    Assert.AreNotEqual(firstId, afterClear.NearestUnclearedZone.MarkerId);
                }
            }
        }

        [Test]
        public void RegionBriefAndFirstClearPreview_UseSamePersistedCompletionRule()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                var flags = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => flags.TryGetValue(k, out int v) ? v : 0;
                var baseline = RpgMapDangerZoneTacticalBriefService.BuildRegionBrief(boot, overrideGetInt: read);
                Assert.Greater(baseline.TotalDangerZones, 0);
                string markerId = baseline.NearestUnclearedZone.MarkerId;
                string key = RpgMapDangerVictoryRewardService.FirstClearKey(markerId);

                foreach (int persistedValue in new[] { 0, 1, 2, -1 })
                {
                    flags[key] = persistedValue;
                    var brief = RpgMapDangerZoneTacticalBriefService.BuildRegionBrief(boot, overrideGetInt: read);
                    var preview = RpgMapDangerVictoryRewardService.PreviewVictoryReward(
                        RpgWorldMapId.Soundwell, markerId, false, read);
                    var remaining = RpgMapDangerVictoryRewardService.SummarizeRemainingFirstClearRewards(
                        boot.Driver.Facade.Session.Host.Layout, read);
                    var payouts = RpgMapDangerZoneTacticalBriefService.SummarizeRemainingPayouts(brief);

                    Assert.AreEqual(persistedValue != 0, !preview.IsFirstClear);
                    Assert.AreEqual(remaining.ClearedDangerZones, brief.ClearedDangerZones);
                    Assert.AreEqual(remaining.RemainingDangerZones, payouts.RemainingZones);
                    Assert.AreEqual(remaining.RemainingStandardSaltSilver, payouts.RemainingStandardSilver);
                    Assert.AreEqual(remaining.RemainingLockBreakSaltSilver, payouts.RemainingLockBreakSilver);
                    foreach (var entry in brief.Entries)
                    {
                        if (entry.MarkerId != markerId) continue;
                        Assert.AreEqual(!preview.IsFirstClear, entry.IsCleared);
                        Assert.AreEqual(preview.SaltSilverReward, entry.EstimatedStandardSilver);
                    }
                    Assert.AreEqual(persistedValue, flags[key], "Preview must not rewrite saved flags.");
                }
            }
        }

        [Test]
        public void SummarizeRemainingPayoutsAndFilterEntries_TrackClearanceTotalsThreatThresholdAndTier()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                var clearFlags = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => clearFlags.TryGetValue(k, out int v) ? v : 0;

                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                RpgMapRegionThreatBrief brief =
                    RpgMapDangerZoneTacticalBriefService.BuildRegionBrief(boot, elapsedSeconds: 5f, overrideGetInt: read);

                RpgMapDangerClearancePayoutSummary initialPayout =
                    RpgMapDangerZoneTacticalBriefService.SummarizeRemainingPayouts(brief);
                Assert.AreEqual(RpgWorldMapId.Soundwell, initialPayout.MapId);
                Assert.AreEqual(brief.TotalDangerZones, initialPayout.RemainingZones);
                Assert.Greater(initialPayout.RemainingStandardSilver, 0);
                Assert.Greater(initialPayout.RemainingLockBreakSilver, initialPayout.RemainingStandardSilver);
                Assert.AreEqual(initialPayout.RemainingLockBreakSilver - initialPayout.RemainingStandardSilver,
                    initialPayout.LockBreakBonusSilver);
                Assert.GreaterOrEqual(initialPayout.PeakEffectiveThreatLevel, 1);
                Assert.IsFalse(string.IsNullOrEmpty(initialPayout.TopRecommendedSupplyId));
                StringAssert.Contains("清剿收益预估", initialPayout.SummaryZh);

                // Filter by tier matching the first entry preserves distance order and tier constraint.
                RpgMapThreatTier sampleTier = brief.Entries[0].Tier;
                int sampleLevel = brief.Entries[0].EffectiveThreatLevel;
                List<RpgMapDangerZoneTacticalEntry> filtered =
                    RpgMapDangerZoneTacticalBriefService.FilterEntries(
                        brief,
                        unclearedOnly: true,
                        minEffectiveThreatLevel: sampleLevel,
                        tierFilter: sampleTier);
                Assert.Greater(filtered.Count, 0);
                for (int i = 0; i < filtered.Count; i++)
                {
                    Assert.IsFalse(filtered[i].IsCleared);
                    Assert.AreEqual(sampleTier, filtered[i].Tier);
                    Assert.GreaterOrEqual(filtered[i].EffectiveThreatLevel, sampleLevel);
                }

                // Clearing every DangerZone zeroes remaining payouts and switches to cleared summary copy.
                for (int i = 0; i < brief.Entries.Count; i++)
                {
                    clearFlags[RpgMapDangerVictoryRewardService.FirstClearKey(brief.Entries[i].MarkerId)] = 1;
                }

                RpgMapRegionThreatBrief clearedBrief =
                    RpgMapDangerZoneTacticalBriefService.BuildRegionBrief(boot, elapsedSeconds: 5f, overrideGetInt: read);
                RpgMapDangerClearancePayoutSummary clearedPayout =
                    RpgMapDangerZoneTacticalBriefService.SummarizeRemainingPayouts(clearedBrief);
                Assert.AreEqual(0, clearedPayout.RemainingZones);
                Assert.AreEqual(0, clearedPayout.RemainingStandardSilver);
                Assert.AreEqual(0, clearedPayout.RemainingLockBreakSilver);
                Assert.AreEqual(0, clearedPayout.PeakEffectiveThreatLevel);
                Assert.AreEqual(string.Empty, clearedPayout.TopRecommendedSupplyId);
                StringAssert.Contains("已全部首破", clearedPayout.SummaryZh);

                Assert.AreEqual(0,
                    RpgMapDangerZoneTacticalBriefService.FilterEntries(clearedBrief, unclearedOnly: true).Count);
            }
        }
    }
}