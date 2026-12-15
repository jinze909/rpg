using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    public readonly struct RpgMapFirstClearSummary
    {
        public RpgMapFirstClearSummary(
            RpgWorldMapId mapId,
            int totalDangerZones,
            int clearedDangerZones,
            int remainingDangerZones,
            int remainingStandardSaltSilver,
            int remainingLockBreakSaltSilver,
            int remainingStandardReputation,
            int remainingLockBreakReputation,
            string summaryZh)
        {
            MapId = mapId;
            TotalDangerZones = totalDangerZones;
            ClearedDangerZones = clearedDangerZones;
            RemainingDangerZones = remainingDangerZones;
            RemainingStandardSaltSilver = remainingStandardSaltSilver;
            RemainingLockBreakSaltSilver = remainingLockBreakSaltSilver;
            RemainingStandardReputation = remainingStandardReputation;
            RemainingLockBreakReputation = remainingLockBreakReputation;
            SummaryZh = summaryZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public int TotalDangerZones { get; }
        public int ClearedDangerZones { get; }
        public int RemainingDangerZones { get; }
        public int RemainingStandardSaltSilver { get; }
        public int RemainingLockBreakSaltSilver { get; }
        public int RemainingStandardReputation { get; }
        public int RemainingLockBreakReputation { get; }
        public string SummaryZh { get; }
    }

    public readonly struct RpgMapDangerVictoryReward
    {
        public RpgMapDangerVictoryReward(
            RpgWorldMapId mapId,
            string markerId,
            string enemyNameZh,
            RpgMapThreatTier tier,
            bool isFirstClear,
            bool lockBreakAchieved,
            int saltSilverReward,
            int reputationGain,
            string bonusSupplyId,
            string bonusSupplyNameZh,
            int bonusSupplyQuantity,
            string summaryBannerZh)
        {
            MapId = mapId;
            MarkerId = markerId ?? string.Empty;
            EnemyNameZh = enemyNameZh ?? string.Empty;
            Tier = tier;
            IsFirstClear = isFirstClear;
            LockBreakAchieved = lockBreakAchieved;
            SaltSilverReward = saltSilverReward;
            ReputationGain = reputationGain;
            BonusSupplyId = bonusSupplyId ?? string.Empty;
            BonusSupplyNameZh = bonusSupplyNameZh ?? string.Empty;
            BonusSupplyQuantity = bonusSupplyQuantity;
            SummaryBannerZh = summaryBannerZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public string MarkerId { get; }
        public string EnemyNameZh { get; }
        public RpgMapThreatTier Tier { get; }
        public bool IsFirstClear { get; }
        public bool LockBreakAchieved { get; }
        public int SaltSilverReward { get; }
        public int ReputationGain { get; }
        public string BonusSupplyId { get; }
        public string BonusSupplyNameZh { get; }
        public int BonusSupplyQuantity { get; }
        public string SummaryBannerZh { get; }
    }

    /// <summary>
    /// Deterministic DangerZone combat victory reward resolver for all four world-map maps.
    /// Scales Salt-Silver, regional faction reputation, and recommended camp supply
    /// drops by threat tier, first-clear status, and Lock-Break mastery under the
    /// rpg.world.danger_clear.* namespace.
    /// </summary>
    public static class RpgMapDangerVictoryRewardService
    {
        public const string FirstClearKeyPrefix = "rpg.world.danger_clear.";

        [ThreadStatic] private static bool _settlementInProgress;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _settlementInProgress = false;
        }

        public static string FirstClearKey(string markerId) =>
            FirstClearKeyPrefix + (markerId ?? string.Empty);

        public static bool IsFirstClearCompleted(string markerId, Func<string, int> getInt)
        {
            return !string.IsNullOrWhiteSpace(markerId) &&
                   getInt != null &&
                   getInt(FirstClearKey(markerId)) != 0;
        }

        public static RpgMapDangerVictoryReward PreviewVictoryReward(
            RpgWorldMapId mapId,
            string markerId,
            bool lockBreakAchieved,
            Func<string, int> getInt = null)
        {
            bool isFirstClear = !string.IsNullOrWhiteSpace(markerId) && !IsFirstClearCompleted(markerId, getInt);
            return ComputeReward(mapId, markerId, lockBreakAchieved, isFirstClear);
        }

        public static RpgMapFirstClearSummary SummarizeRemainingFirstClearRewards(
            RpgMapLayout layout,
            Func<string, int> getInt = null)
        {
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            RpgWorldMapId mapId = layout.Spec.MapId;
            int total = 0;
            int cleared = 0;
            int remStdSilver = 0;
            int remLbSilver = 0;
            int remStdRep = 0;
            int remLbRep = 0;

            for (int i = 0; i < layout.Markers.Count; i++)
            {
                RpgMapLandmarkMarker marker = layout.Markers[i];
                if (marker.Category != RpgMapMarkerCategory.DangerZone)
                {
                    continue;
                }

                total++;
                if (IsFirstClearCompleted(marker.Id, getInt))
                {
                    cleared++;
                    continue;
                }

                RpgMapDangerVictoryReward std = ComputeReward(mapId, marker.Id, lockBreakAchieved: false, isFirstClear: true);
                RpgMapDangerVictoryReward lb = ComputeReward(mapId, marker.Id, lockBreakAchieved: true, isFirstClear: true);
                remStdSilver += std.SaltSilverReward;
                remLbSilver += lb.SaltSilverReward;
                remStdRep += std.ReputationGain;
                remLbRep += lb.ReputationGain;
            }

            int remaining = Math.Max(0, total - cleared);
            string summaryZh = remaining > 0
                ? string.Format(RpgUiLocalization.Get("map.danger.first_clear.remaining", RpgUiLocalization.Chinese),
                    layout.Spec.DisplayNameZh, cleared, total, remStdSilver, remLbSilver, remStdRep, remLbRep)
                : string.Format(RpgUiLocalization.Get("map.danger.first_clear.all_done", RpgUiLocalization.Chinese),
                    layout.Spec.DisplayNameZh, cleared, total);

            return new RpgMapFirstClearSummary(
                mapId,
                total,
                cleared,
                remaining,
                remStdSilver,
                remLbSilver,
                remStdRep,
                remLbRep,
                summaryZh);
        }

        public static RpgMapDangerVictoryReward ComputeReward(
            RpgWorldMapId mapId,
            string markerId,
            bool lockBreakAchieved,
            bool isFirstClear)
        {
            RpgMapThreatProfileDef profile =
                RpgMapBestiaryCatalog.ResolveProfileForMarker(mapId, markerId);

            int baseSilver;
            int baseRep;
            switch (profile.Tier)
            {
                case RpgMapThreatTier.HazardBoss:
                    baseSilver = 85;
                    baseRep = 60;
                    break;
                case RpgMapThreatTier.ElitePatrol:
                    baseSilver = 50;
                    baseRep = 35;
                    break;
                case RpgMapThreatTier.Skirmisher:
                default:
                    baseSilver = 30;
                    baseRep = 20;
                    break;
            }

            float clearScale = isFirstClear ? 1.0f : 0.60f;
            float repScale = isFirstClear ? 1.0f : 0.50f;
            float lockBreakScale = lockBreakAchieved ? 1.35f : 1.0f;

            int finalSilver = Math.Max(1, Mathf.CeilToInt(baseSilver * clearScale * lockBreakScale));
            int finalRep = Math.Max(1, Mathf.CeilToInt(baseRep * repScale)) + (lockBreakAchieved ? 15 : 0);

            bool grantSupply = isFirstClear || lockBreakAchieved;
            string supplyId = grantSupply ? profile.RecommendedSupplyId : string.Empty;
            string supplyNameZh = grantSupply ? ResolveSupplyNameZh(supplyId) : string.Empty;
            int supplyQty = grantSupply && !string.IsNullOrEmpty(supplyId) ? 1 : 0;

            string clearTag = isFirstClear
                ? RpgUiLocalization.Get("map.danger.reward.tag.first_clear", RpgUiLocalization.Chinese)
                : RpgUiLocalization.Get("map.danger.reward.tag.clear", RpgUiLocalization.Chinese);
            string lbTag = lockBreakAchieved ? RpgUiLocalization.Get("map.danger.reward.tag.lock_break", RpgUiLocalization.Chinese) : string.Empty;
            string supplySegment = supplyQty > 0
                ? string.Format(RpgUiLocalization.Get("map.danger.reward.loot", RpgUiLocalization.Chinese), supplyNameZh, supplyQty)
                : string.Empty;
            string banner = string.Format(RpgUiLocalization.Get("map.danger.reward.banner", RpgUiLocalization.Chinese),
                clearTag, lbTag, profile.EnemyNameZh, finalSilver, finalRep, supplySegment);

            return new RpgMapDangerVictoryReward(
                mapId,
                markerId,
                profile.EnemyNameZh,
                profile.Tier,
                isFirstClear,
                lockBreakAchieved,
                finalSilver,
                finalRep,
                supplyId,
                supplyNameZh,
                supplyQty,
                banner);
        }

        public static RpgMapDangerVictoryReward GrantVictoryReward(
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapCampHavenService campHaven,
            RpgWorldMapId mapId,
            string markerId,
            bool lockBreakAchieved,
            Func<string, int> getInt = null,
            Action<string, int> setInt = null)
        {
            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                throw new ArgumentNullException(nameof(bootstrapper));
            }

            // Reserve before invoking any persistence or reward callbacks.
            // Nested settlement is not a separate completed encounter.
            if (_settlementInProgress)
            {
                return new RpgMapDangerVictoryReward(
                    mapId, markerId, string.Empty, default, false, false,
                    0, 0, string.Empty, string.Empty, 0,
                    RpgUiLocalization.Get("map.danger.settle.in_progress", RpgUiLocalization.Chinese));
            }

            _settlementInProgress = true;
            try
            {
                return GrantVictoryRewardCore(bootstrapper, campHaven, mapId, markerId,
                    lockBreakAchieved, getInt, setInt);
            }
            finally
            {
                _settlementInProgress = false;
            }
        }

        private static RpgMapDangerVictoryReward GrantVictoryRewardCore(
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapCampHavenService campHaven,
            RpgWorldMapId mapId,
            string markerId,
            bool lockBreakAchieved,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            // Only a real DangerZone in the active region can grant victory
            // rewards. The bestiary fallback is useful for previews, not payment.
            RpgMapGrandRuntimeFacade facade = bootstrapper.Driver.Facade;
            RpgMapLayout layout = facade.Session.Host.Layout;
            bool validMarker = false;
            if (facade.CurrentMapId == mapId && layout.Spec.MapId == mapId &&
                !string.IsNullOrWhiteSpace(markerId) &&
                RpgMapEnrichedContentAuditor.IsSafeWorldKey(FirstClearKey(markerId)))
            {
                for (int i = 0; i < layout.Markers.Count; i++)
                {
                    RpgMapLandmarkMarker marker = layout.Markers[i];
                    if (marker.Category == RpgMapMarkerCategory.DangerZone &&
                        string.Equals(marker.Id, markerId, StringComparison.Ordinal))
                    {
                        validMarker = true;
                        break;
                    }
                }
            }

            if (!validMarker)
            {
                return new RpgMapDangerVictoryReward(
                    mapId, markerId, string.Empty, default, false, false,
                    0, 0, string.Empty, string.Empty, 0,
                    RpgUiLocalization.Get("map.danger.settle.invalid_marker", RpgUiLocalization.Chinese));
            }

            Func<string, int> reader = getInt ??
                (k => (bootstrapper.Store != null && bootstrapper.Store.TryGetValue(k, out int v)) ? v : 0);

            Action<string, int> writer = setInt ?? bootstrapper.WriteWorldRewardFact;

            string clearKey = FirstClearKey(markerId);
            bool isFirstClear = !string.IsNullOrWhiteSpace(markerId) && reader(clearKey) == 0;

            RpgMapDangerVictoryReward reward = ComputeReward(mapId, markerId, lockBreakAchieved, isFirstClear);

            if (isFirstClear && RpgMapEnrichedContentAuditor.IsSafeWorldKey(clearKey))
            {
                writer(clearKey, 1);
                // Do not award a first-clear bonus unless its one-time claim is
                // confirmed. A rejected claim must remain retryable without payout.
                if (reader(clearKey) != 1)
                {
                    return new RpgMapDangerVictoryReward(
                        mapId, markerId, reward.EnemyNameZh, reward.Tier, false,
                        lockBreakAchieved, 0, 0, string.Empty, string.Empty, 0,
                        RpgUiLocalization.Get("map.danger.settle.unconfirmed", RpgUiLocalization.Chinese));
                }
            }

            RpgMapFieldBountyAndSupplyService supplySvc = bootstrapper.Driver.Facade.BountyAndSupply;
            supplySvc.AddSaltSilver(reward.SaltSilverReward);

            if (reward.BonusSupplyQuantity > 0 && TryFindSupply(reward.BonusSupplyId, out RpgMapCampSupplyItemDef item))
            {
                int owned = supplySvc.GetOwnedSupplyCount(item.Id);
                int granted = 0;
                if (owned < item.MaxStock)
                {
                    int capped = owned + Math.Min(item.MaxStock - owned, reward.BonusSupplyQuantity);
                    writer(item.OwnedCountKey, capped);
                    granted = Math.Min(reward.BonusSupplyQuantity,
                        Math.Max(0, supplySvc.GetOwnedSupplyCount(item.Id) - owned));
                }

                // The preview describes the potential loot, but the settlement
                // must describe what the authoritative inventory actually received.
                if (granted != reward.BonusSupplyQuantity)
                {
                    string lootFormat = RpgUiLocalization.Get("map.danger.reward.loot", RpgUiLocalization.Chinese);
                    string originalLoot = string.Format(lootFormat,
                        reward.BonusSupplyNameZh, reward.BonusSupplyQuantity);
                    string actualLoot = granted > 0
                        ? string.Format(lootFormat, reward.BonusSupplyNameZh, granted)
                        : owned >= item.MaxStock
                            ? RpgUiLocalization.Get("map.danger.reward.loot_full", RpgUiLocalization.Chinese)
                            : RpgUiLocalization.Get("map.danger.reward.loot_unconfirmed", RpgUiLocalization.Chinese);
                    reward = new RpgMapDangerVictoryReward(
                        reward.MapId, reward.MarkerId, reward.EnemyNameZh, reward.Tier,
                        reward.IsFirstClear, reward.LockBreakAchieved, reward.SaltSilverReward,
                        reward.ReputationGain, granted > 0 ? reward.BonusSupplyId : string.Empty,
                        granted > 0 ? reward.BonusSupplyNameZh : string.Empty, granted,
                        reward.SummaryBannerZh.Replace(originalLoot, actualLoot));
                }
            }

            if (campHaven != null)
            {
                campHaven.Reputation.AddPoints(mapId, reward.ReputationGain);
            }

            bootstrapper.StatusHud.SyncFromDriver(bootstrapper.Driver);
            return reward;
        }

        private static bool TryFindSupply(string itemId, out RpgMapCampSupplyItemDef found)
        {
            found = default;
            if (string.IsNullOrEmpty(itemId))
            {
                return false;
            }

            IReadOnlyList<RpgMapCampSupplyItemDef> supplies =
                RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            for (int i = 0; i < supplies.Count; i++)
            {
                if (string.Equals(supplies[i].Id, itemId, StringComparison.Ordinal))
                {
                    found = supplies[i];
                    return true;
                }
            }

            return false;
        }

        private static string ResolveSupplyNameZh(string itemId)
        {
            return TryFindSupply(itemId, out RpgMapCampSupplyItemDef item)
                ? item.DisplayNameZh
                : itemId;
        }
    }
}
