using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rpg.Runtime
{
    public readonly struct RpgMapDangerZoneTacticalEntry
    {
        public RpgMapDangerZoneTacticalEntry(
            string markerId,
            string enemyNameZh,
            RpgMapThreatTier tier,
            Vector2Int tile,
            int distanceTiles,
            string direction8Zh,
            bool isCleared,
            int effectiveThreatLevel,
            string recommendedSupplyId,
            int estimatedStandardSilver,
            int estimatedLockBreakSilver,
            string summaryLineZh)
        {
            MarkerId = markerId ?? string.Empty;
            EnemyNameZh = enemyNameZh ?? string.Empty;
            Tier = tier;
            Tile = tile;
            DistanceTiles = distanceTiles;
            Direction8Zh = direction8Zh ?? string.Empty;
            IsCleared = isCleared;
            EffectiveThreatLevel = effectiveThreatLevel;
            RecommendedSupplyId = recommendedSupplyId ?? string.Empty;
            EstimatedStandardSilver = estimatedStandardSilver;
            EstimatedLockBreakSilver = estimatedLockBreakSilver;
            SummaryLineZh = summaryLineZh ?? string.Empty;
        }

        public string MarkerId { get; }
        public string EnemyNameZh { get; }
        public RpgMapThreatTier Tier { get; }
        public Vector2Int Tile { get; }
        public int DistanceTiles { get; }
        public string Direction8Zh { get; }
        public bool IsCleared { get; }
        public int EffectiveThreatLevel { get; }
        public string RecommendedSupplyId { get; }
        public int EstimatedStandardSilver { get; }
        public int EstimatedLockBreakSilver { get; }
        public string SummaryLineZh { get; }
    }

    public readonly struct RpgMapRegionThreatBrief
    {
        public RpgMapRegionThreatBrief(
            RpgWorldMapId mapId,
            string mapDisplayNameZh,
            RpgMapTravelRiskLevel travelRiskLevel,
            int totalDangerZones,
            int clearedDangerZones,
            int remainingDangerZones,
            bool hasNearestUncleared,
            RpgMapDangerZoneTacticalEntry nearestUnclearedZone,
            IReadOnlyList<RpgMapDangerZoneTacticalEntry> entries,
            string formattedBriefZh)
        {
            MapId = mapId;
            MapDisplayNameZh = mapDisplayNameZh ?? string.Empty;
            TravelRiskLevel = travelRiskLevel;
            TotalDangerZones = totalDangerZones;
            ClearedDangerZones = clearedDangerZones;
            RemainingDangerZones = remainingDangerZones;
            HasNearestUncleared = hasNearestUncleared;
            NearestUnclearedZone = nearestUnclearedZone;
            Entries = entries ?? Array.Empty<RpgMapDangerZoneTacticalEntry>();
            FormattedBriefZh = formattedBriefZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public string MapDisplayNameZh { get; }
        public RpgMapTravelRiskLevel TravelRiskLevel { get; }
        public int TotalDangerZones { get; }
        public int ClearedDangerZones { get; }
        public int RemainingDangerZones { get; }
        public bool HasNearestUncleared { get; }
        public RpgMapDangerZoneTacticalEntry NearestUnclearedZone { get; }
        public IReadOnlyList<RpgMapDangerZoneTacticalEntry> Entries { get; }
        public string FormattedBriefZh { get; }
    }

    public readonly struct RpgMapDangerClearancePayoutSummary
    {
        public RpgMapDangerClearancePayoutSummary(
            RpgWorldMapId mapId,
            int remainingZones,
            int remainingStandardSilver,
            int remainingLockBreakSilver,
            int lockBreakBonusSilver,
            int peakEffectiveThreatLevel,
            string topRecommendedSupplyId,
            string summaryZh)
        {
            MapId = mapId;
            RemainingZones = remainingZones;
            RemainingStandardSilver = remainingStandardSilver;
            RemainingLockBreakSilver = remainingLockBreakSilver;
            LockBreakBonusSilver = lockBreakBonusSilver;
            PeakEffectiveThreatLevel = peakEffectiveThreatLevel;
            TopRecommendedSupplyId = topRecommendedSupplyId ?? string.Empty;
            SummaryZh = summaryZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public int RemainingZones { get; }
        public int RemainingStandardSilver { get; }
        public int RemainingLockBreakSilver { get; }
        public int LockBreakBonusSilver { get; }
        public int PeakEffectiveThreatLevel { get; }
        public string TopRecommendedSupplyId { get; }
        public string SummaryZh { get; }
    }

    /// <summary>
    /// Builds a deterministic DangerZone tactical briefing for the active world-map map,
    /// combining Bestiary threat profiles, live weather risk scaling, 8-direction
    /// bearing/distance from the player, persisted first-clear flags, and expected
    /// standard vs. Lock-Break Salt-Silver payouts.
    /// </summary>
    public static class RpgMapDangerZoneTacticalBriefService
    {
        public static RpgMapRegionThreatBrief BuildRegionBrief(
            RpgMapSceneBootstrapper bootstrapper,
            float elapsedSeconds = 0f,
            Func<string, int> overrideGetInt = null)
        {
            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                throw new ArgumentNullException(nameof(bootstrapper));
            }

            RpgMapGrandRuntimeFacade facade = bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = facade.CurrentMapId;
            RpgMapLayout layout = facade.Session.Host.Layout;
            string mapNameZh = layout.Spec.DisplayNameZh;
            Vector2 playerPos = facade.Session.Host.PlayerPosition;

            RpgMapAtmosphereSnapshot atmo = facade.Atmosphere.GetSnapshot(mapId);
            RpgMapTravelAdvisoryReport advisory =
                RpgMapWeatherTravelAdvisoryService.BuildAdvisory(atmo, elapsedSeconds);

            IReadOnlyDictionary<string, int> store = bootstrapper.Store;
            Func<string, int> read = overrideGetInt ??
                (k => (store != null && store.TryGetValue(k, out int v)) ? v : 0);

            var entries = new List<RpgMapDangerZoneTacticalEntry>();
            int clearedCount = 0;

            for (int i = 0; i < layout.Markers.Count; i++)
            {
                RpgMapLandmarkMarker marker = layout.Markers[i];
                if (marker.Category != RpgMapMarkerCategory.DangerZone)
                {
                    continue;
                }

                RpgMapThreatProfileDef profile =
                    RpgMapBestiaryCatalog.ResolveProfileForMarker(mapId, marker.Id);
                bool isCleared = RpgMapDangerVictoryRewardService.IsFirstClearCompleted(marker.Id, read);
                if (isCleared)
                {
                    clearedCount++;
                }

                int dist = Mathf.CeilToInt(Vector2.Distance(
                    playerPos,
                    new Vector2(marker.Tile.x + 0.5f, marker.Tile.y + 0.5f)));
                string dirZh = RpgMapFieldReconScannerService.ResolveDirection8Zh(playerPos, marker.Tile);
                int effectiveLevel = ComputeEffectiveThreatLevel(profile.Tier, advisory.RiskLevel);

                RpgMapDangerVictoryReward stdReward =
                    RpgMapDangerVictoryRewardService.ComputeReward(mapId, marker.Id, lockBreakAchieved: false, isFirstClear: !isCleared);
                RpgMapDangerVictoryReward lbReward =
                    RpgMapDangerVictoryRewardService.ComputeReward(mapId, marker.Id, lockBreakAchieved: true, isFirstClear: !isCleared);

                string statusTag = isCleared
                    ? RpgUiLocalization.Get("map.danger.brief.tag.cleared", RpgUiLocalization.Chinese)
                    : RpgUiLocalization.Get("map.danger.brief.tag.uncleared", RpgUiLocalization.Chinese);
                string line = string.Format(RpgUiLocalization.Get("map.danger.brief.entry", RpgUiLocalization.Chinese),
                    statusTag, profile.EnemyNameZh, effectiveLevel, dirZh, dist,
                    stdReward.SaltSilverReward, lbReward.SaltSilverReward);

                entries.Add(new RpgMapDangerZoneTacticalEntry(
                    marker.Id,
                    profile.EnemyNameZh,
                    profile.Tier,
                    marker.Tile,
                    dist,
                    dirZh,
                    isCleared,
                    effectiveLevel,
                    profile.RecommendedSupplyId,
                    stdReward.SaltSilverReward,
                    lbReward.SaltSilverReward,
                    line));
            }

            entries.Sort((a, b) =>
            {
                int clearedCmp = a.IsCleared.CompareTo(b.IsCleared);
                if (clearedCmp != 0) return clearedCmp;
                int distCmp = a.DistanceTiles.CompareTo(b.DistanceTiles);
                if (distCmp != 0) return distCmp;
                // Displayed tile counts are rounded up. Within the same
                // displayed bucket, prefer the genuinely closer danger zone.
                float aDistanceSq = (playerPos - new Vector2(a.Tile.x + 0.5f, a.Tile.y + 0.5f)).sqrMagnitude;
                float bDistanceSq = (playerPos - new Vector2(b.Tile.x + 0.5f, b.Tile.y + 0.5f)).sqrMagnitude;
                int exactDistanceCmp = aDistanceSq.CompareTo(bDistanceSq);
                if (exactDistanceCmp != 0) return exactDistanceCmp;
                return StringComparer.Ordinal.Compare(a.MarkerId, b.MarkerId);
            });

            bool hasNearest = false;
            RpgMapDangerZoneTacticalEntry nearest = default;
            for (int i = 0; i < entries.Count; i++)
            {
                if (!entries[i].IsCleared)
                {
                    hasNearest = true;
                    nearest = entries[i];
                    break;
                }
            }

            int total = entries.Count;
            int remaining = Math.Max(0, total - clearedCount);

            var sb = new StringBuilder(256);
            sb.AppendLine(string.Format(RpgUiLocalization.Get("map.danger.brief.title", RpgUiLocalization.Chinese),
                mapNameZh, clearedCount, total, advisory.RiskLabelZh));
            if (hasNearest)
            {
                sb.AppendFormat(RpgUiLocalization.Get("map.danger.brief.nearest", RpgUiLocalization.Chinese), nearest.SummaryLineZh);
            }
            else
            {
                sb.Append(RpgUiLocalization.Get("map.danger.brief.all_cleared", RpgUiLocalization.Chinese));
            }

            return new RpgMapRegionThreatBrief(
                mapId,
                mapNameZh,
                advisory.RiskLevel,
                total,
                clearedCount,
                remaining,
                hasNearest,
                nearest,
                entries,
                sb.ToString());
        }

        /// <summary>
        /// Aggregates remaining standard vs. Lock-Break Salt-Silver payouts, peak
        /// effective threat level, and top recommended camp supply across all uncleared
        /// DangerZones in a region tactical brief.
        /// </summary>
        public static RpgMapDangerClearancePayoutSummary SummarizeRemainingPayouts(
            RpgMapRegionThreatBrief brief)
        {
            IReadOnlyList<RpgMapDangerZoneTacticalEntry> entries =
                brief.Entries ?? Array.Empty<RpgMapDangerZoneTacticalEntry>();

            int remainingZones = 0;
            int remainingStd = 0;
            int remainingLockBreak = 0;
            int peakThreat = 0;
            var supplyCounts = new Dictionary<string, int>(StringComparer.Ordinal);

            for (int i = 0; i < entries.Count; i++)
            {
                RpgMapDangerZoneTacticalEntry entry = entries[i];
                if (entry.IsCleared)
                {
                    continue;
                }

                remainingZones++;
                remainingStd += Math.Max(0, entry.EstimatedStandardSilver);
                remainingLockBreak += Math.Max(0, entry.EstimatedLockBreakSilver);
                if (entry.EffectiveThreatLevel > peakThreat)
                {
                    peakThreat = entry.EffectiveThreatLevel;
                }

                if (!string.IsNullOrEmpty(entry.RecommendedSupplyId))
                {
                    supplyCounts.TryGetValue(entry.RecommendedSupplyId, out int c);
                    supplyCounts[entry.RecommendedSupplyId] = c + 1;
                }
            }

            string topSupply = string.Empty;
            int topSupplyCount = 0;
            foreach (KeyValuePair<string, int> kv in supplyCounts)
            {
                if (kv.Value > topSupplyCount ||
                    (kv.Value == topSupplyCount && StringComparer.Ordinal.Compare(kv.Key, topSupply) < 0))
                {
                    topSupply = kv.Key;
                    topSupplyCount = kv.Value;
                }
            }

            int lockBreakBonus = Math.Max(0, remainingLockBreak - remainingStd);
            string mapName = string.IsNullOrEmpty(brief.MapDisplayNameZh)
                ? brief.MapId.ToString()
                : brief.MapDisplayNameZh;
            string summaryZh = remainingZones == 0
                ? string.Format(RpgUiLocalization.Get("map.danger.payout.all_cleared", RpgUiLocalization.Chinese), mapName)
                : string.Format(RpgUiLocalization.Get("map.danger.payout.remaining", RpgUiLocalization.Chinese),
                    mapName, remainingZones, peakThreat, remainingStd, remainingLockBreak, lockBreakBonus);

            return new RpgMapDangerClearancePayoutSummary(
                brief.MapId,
                remainingZones,
                remainingStd,
                remainingLockBreak,
                lockBreakBonus,
                peakThreat,
                topSupply,
                summaryZh);
        }

        /// <summary>
        /// Filters entries from a region threat brief by clearance status, minimum
        /// effective threat level, and optional threat tier while preserving distance order.
        /// </summary>
        public static List<RpgMapDangerZoneTacticalEntry> FilterEntries(
            RpgMapRegionThreatBrief brief,
            bool unclearedOnly = false,
            int minEffectiveThreatLevel = 1,
            RpgMapThreatTier? tierFilter = null)
        {
            var filtered = new List<RpgMapDangerZoneTacticalEntry>();
            IReadOnlyList<RpgMapDangerZoneTacticalEntry> entries =
                brief.Entries ?? Array.Empty<RpgMapDangerZoneTacticalEntry>();

            for (int i = 0; i < entries.Count; i++)
            {
                RpgMapDangerZoneTacticalEntry entry = entries[i];
                if (unclearedOnly && entry.IsCleared)
                {
                    continue;
                }

                if (entry.EffectiveThreatLevel < minEffectiveThreatLevel)
                {
                    continue;
                }

                if (tierFilter.HasValue && entry.Tier != tierFilter.Value)
                {
                    continue;
                }

                filtered.Add(entry);
            }

            return filtered;
        }

        public static int ComputeEffectiveThreatLevel(
            RpgMapThreatTier tier,
            RpgMapTravelRiskLevel travelRisk)
        {
            int baseLevel;
            switch (tier)
            {
                case RpgMapThreatTier.HazardBoss:
                    baseLevel = 4;
                    break;
                case RpgMapThreatTier.ElitePatrol:
                    baseLevel = 3;
                    break;
                case RpgMapThreatTier.Skirmisher:
                default:
                    baseLevel = 2;
                    break;
            }

            if (travelRisk == RpgMapTravelRiskLevel.Hazardous)
            {
                baseLevel += 1;
            }
            else if (travelRisk == RpgMapTravelRiskLevel.StealthAdvantage)
            {
                baseLevel -= 1;
            }

            return Mathf.Clamp(baseLevel, 1, 5);
        }
    }
}
