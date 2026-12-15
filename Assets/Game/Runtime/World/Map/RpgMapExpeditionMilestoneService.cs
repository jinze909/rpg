using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgMapMilestoneMetric : byte
    {
        LootedCaches = 0,
        UnlockedShortcuts = 1,
        HeardRumors = 2,
        InspectedStorySpots = 3,
        ClaimedBounties = 4,
        ClaimedCartographyMilestones = 5,
        SwornFactions = 6
    }

    public readonly struct RpgMapExpeditionMilestoneDef
    {
        public RpgMapExpeditionMilestoneDef(
            string id,
            string titleZh,
            string descriptionZh,
            RpgMapMilestoneMetric metric,
            int targetCount,
            int saltSilverReward)
        {
            Id = id;
            TitleZh = titleZh;
            DescriptionZh = descriptionZh;
            Metric = metric;
            TargetCount = targetCount;
            SaltSilverReward = saltSilverReward;
        }

        public string Id { get; }
        public string TitleZh { get; }
        public string DescriptionZh { get; }
        public RpgMapMilestoneMetric Metric { get; }
        public int TargetCount { get; }
        public int SaltSilverReward { get; }
        public string MakinomKey => "rpg.world.milestone." + Id;
    }

    public readonly struct RpgMapCrossMapProgressSnapshot
    {
        public RpgMapCrossMapProgressSnapshot(
            int lootedCaches,
            int totalCaches,
            int unlockedShortcuts,
            int totalShortcuts,
            int heardRumors,
            int totalFieldNpcs,
            int inspectedStorySpots,
            int totalStorySpots,
            int claimedBounties,
            int totalBounties,
            int claimedCartographyMilestones,
            int totalCartographyMilestones,
            int swornFactions,
            int totalFactions)
        {
            LootedCaches = lootedCaches;
            TotalCaches = totalCaches;
            UnlockedShortcuts = unlockedShortcuts;
            TotalShortcuts = totalShortcuts;
            HeardRumors = heardRumors;
            TotalFieldNpcs = totalFieldNpcs;
            InspectedStorySpots = inspectedStorySpots;
            TotalStorySpots = totalStorySpots;
            ClaimedBounties = claimedBounties;
            TotalBounties = totalBounties;
            ClaimedCartographyMilestones = claimedCartographyMilestones;
            TotalCartographyMilestones = totalCartographyMilestones;
            SwornFactions = swornFactions;
            TotalFactions = totalFactions;
        }

        public int LootedCaches { get; }
        public int TotalCaches { get; }
        public int UnlockedShortcuts { get; }
        public int TotalShortcuts { get; }
        public int HeardRumors { get; }
        public int TotalFieldNpcs { get; }
        public int InspectedStorySpots { get; }
        public int TotalStorySpots { get; }
        public int ClaimedBounties { get; }
        public int TotalBounties { get; }
        public int ClaimedCartographyMilestones { get; }
        public int TotalCartographyMilestones { get; }
        public int SwornFactions { get; }
        public int TotalFactions { get; }

        public int TotalCompletedItems =>
            LootedCaches + UnlockedShortcuts + HeardRumors + InspectedStorySpots +
            ClaimedBounties + ClaimedCartographyMilestones + SwornFactions;

        public int TotalWorldItems =>
            TotalCaches + TotalShortcuts + TotalFieldNpcs + TotalStorySpots +
            TotalBounties + TotalCartographyMilestones + TotalFactions;

        public int OverallWorldCompletionPercent => TotalWorldItems > 0
            ? Mathf.Clamp(Mathf.RoundToInt(((float)TotalCompletedItems / TotalWorldItems) * 100f), 0, 100)
            : 0;

        public int GetMetricValue(RpgMapMilestoneMetric metric)
        {
            switch (metric)
            {
                case RpgMapMilestoneMetric.LootedCaches: return LootedCaches;
                case RpgMapMilestoneMetric.UnlockedShortcuts: return UnlockedShortcuts;
                case RpgMapMilestoneMetric.HeardRumors: return HeardRumors;
                case RpgMapMilestoneMetric.InspectedStorySpots: return InspectedStorySpots;
                case RpgMapMilestoneMetric.ClaimedBounties: return ClaimedBounties;
                case RpgMapMilestoneMetric.ClaimedCartographyMilestones: return ClaimedCartographyMilestones;
                case RpgMapMilestoneMetric.SwornFactions: return SwornFactions;
                default: return 0;
            }
        }
    }

    public readonly struct RpgMapMilestoneStatus
    {
        public RpgMapMilestoneStatus(
            RpgMapExpeditionMilestoneDef definition,
            int currentCount,
            bool isClaimed)
        {
            Definition = definition;
            CurrentCount = currentCount;
            IsClaimed = isClaimed;
        }

        public RpgMapExpeditionMilestoneDef Definition { get; }
        public int CurrentCount { get; }
        public bool IsClaimed { get; }
        public bool IsSatisfied => CurrentCount >= Definition.TargetCount;
    }

    public readonly struct RpgMapMilestoneSummary
    {
        public RpgMapMilestoneSummary(
            RpgMapCrossMapProgressSnapshot progress,
            int totalMilestones,
            int claimedCount,
            int claimableCount,
            int unclaimedSaltSilverReward,
            bool hasNextMilestone,
            RpgMapMilestoneStatus nextMilestone,
            string summaryLineZh)
        {
            Progress = progress;
            TotalMilestones = totalMilestones;
            ClaimedCount = claimedCount;
            ClaimableCount = claimableCount;
            UnclaimedSaltSilverReward = unclaimedSaltSilverReward;
            HasNextMilestone = hasNextMilestone;
            NextMilestone = nextMilestone;
            SummaryLineZh = summaryLineZh ?? string.Empty;
        }

        public RpgMapCrossMapProgressSnapshot Progress { get; }
        public int TotalMilestones { get; }
        public int ClaimedCount { get; }
        public int ClaimableCount { get; }
        public int UnclaimedSaltSilverReward { get; }
        public bool HasNextMilestone { get; }
        public RpgMapMilestoneStatus NextMilestone { get; }
        public string SummaryLineZh { get; }
    }

    /// <summary>
    /// Aggregates cross-map exploration completion across all four world-map maps
    /// (42 caches, 16 shortcuts, 24 field NPC rumors, 16 story spots, 12 bounties,
    /// 12 cartography milestones, and 4 Sworn regional factions) and idempotently
    /// awards global expedition milestone bonuses under rpg.world.milestone.*.
    /// </summary>
    public sealed class RpgMapExpeditionMilestoneService
    {
        private static readonly RpgMapExpeditionMilestoneDef[] MilestoneDefs =
        {
            new RpgMapExpeditionMilestoneDef(
                "first_cache_sweep", "寻踪觅迹", "累计开启 10 处野外暗藏补给箱。",
                RpgMapMilestoneMetric.LootedCaches, 10, 60),
            new RpgMapExpeditionMilestoneDef(
                "master_scavenger", "踏遍秘藏", "开启四境全部 42 处暗藏补给与遗物箱。",
                RpgMapMilestoneMetric.LootedCaches, 42, 220),
            new RpgMapExpeditionMilestoneDef(
                "pathfinder_shortcuts", "逢山开路", "打通 8 条大世界可解锁捷径通道。",
                RpgMapMilestoneMetric.UnlockedShortcuts, 8, 90),
            new RpgMapExpeditionMilestoneDef(
                "rumor_network", "四境耳目", "向 12 位野外行商或哨探打听见闻传闻。",
                RpgMapMilestoneMetric.HeardRumors, 12, 80),
            new RpgMapExpeditionMilestoneDef(
                "chronicle_keeper", "盐道行纪", "勘察 8 处四境风物轶事点。",
                RpgMapMilestoneMetric.InspectedStorySpots, 8, 90),
            new RpgMapExpeditionMilestoneDef(
                "bounty_veteran", "赏格老手", "累计领取 6 项区域野外悬赏赏金。",
                RpgMapMilestoneMetric.ClaimedBounties, 6, 120),
            new RpgMapExpeditionMilestoneDef(
                "cartography_pioneer", "山河初绘", "在四境累计领取 4 项堪舆探索里程碑。",
                RpgMapMilestoneMetric.ClaimedCartographyMilestones, 4, 100),
            new RpgMapExpeditionMilestoneDef(
                "four_regions_sworn", "四境生死托付", "声井、赤盐港、白水渡与矿营声望皆达生死托付。",
                RpgMapMilestoneMetric.SwornFactions, 4, 300)
        };

        // The summary is the service's Chinese record; read zh-Hans whatever the language.
        private static string CopyZh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        private readonly Func<string, int> _getInt;
        private readonly Action<string, int> _setInt;
        private readonly Action<RpgMapExpeditionMilestoneDef> _onMilestoneUnlocked;
        // Multiple HUD/service instances may share the same persisted claim keys.
        // Serialize synchronous claim callbacks on this thread across instances.
        [ThreadStatic] private static bool _claimInProgress;
        private RpgMapCrossMapProgressSnapshot _claimProgress;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _claimInProgress = false;
        }

        public RpgMapExpeditionMilestoneService(
            Func<string, int> getInt = null,
            Action<string, int> setInt = null,
            Action<RpgMapExpeditionMilestoneDef> onMilestoneUnlocked = null)
        {
            _getInt = getInt ?? (_ => 0);
            _setInt = setInt;
            _onMilestoneUnlocked = onMilestoneUnlocked;
        }

        public static IReadOnlyList<RpgMapExpeditionMilestoneDef> AllMilestones => MilestoneDefs;

        public RpgMapCrossMapProgressSnapshot ComputeCrossMapProgress()
        {
            int lootedCaches = 0;
            int totalCaches = 0;
            int unlockedShortcuts = 0;
            int totalShortcuts = 0;
            int heardRumors = 0;
            int totalFieldNpcs = 0;
            int inspectedStorySpots = 0;
            int totalStorySpots = 0;
            int claimedBounties = 0;
            int totalBounties = 0;
            int claimedCartography = 0;
            int totalCartography = 0;
            int swornFactions = 0;

            var repService = new RpgMapRegionalReputationService(_getInt);
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;

            for (int s = 0; s < specs.Count; s++)
            {
                RpgWorldMapId mapId = specs[s].MapId;

                IReadOnlyList<RpgSupplyCacheDef> caches = RpgMapContentCatalog.GetCaches(mapId);
                totalCaches += caches.Count;
                for (int i = 0; i < caches.Count; i++)
                {
                    if (_getInt(caches[i].MakinomKey) == 1)
                    {
                        lootedCaches++;
                    }
                }

                IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgMapContentCatalog.GetShortcuts(mapId);
                totalShortcuts += shortcuts.Count;
                for (int i = 0; i < shortcuts.Count; i++)
                {
                    if (_getInt(shortcuts[i].MakinomKey) == 1)
                    {
                        unlockedShortcuts++;
                    }
                }

                IReadOnlyList<RpgFieldNpcDef> npcs = RpgMapLivingWorldCatalog.GetFieldNpcs(mapId);
                totalFieldNpcs += npcs.Count;
                for (int i = 0; i < npcs.Count; i++)
                {
                    if (_getInt(npcs[i].RumorMakinomKey) == 1)
                    {
                        heardRumors++;
                    }
                }

                IReadOnlyList<RpgStorySpotDef> spots = RpgMapLivingWorldCatalog.GetStorySpots(mapId);
                totalStorySpots += spots.Count;
                for (int i = 0; i < spots.Count; i++)
                {
                    if (_getInt(spots[i].MakinomKey) == 1)
                    {
                        inspectedStorySpots++;
                    }
                }

                IReadOnlyList<RpgMapFieldBountyDef> bounties = RpgMapBountyAndSupplyCatalog.GetBounties(mapId);
                totalBounties += bounties.Count;
                for (int i = 0; i < bounties.Count; i++)
                {
                    if (_getInt(bounties[i].MakinomKey) == 1)
                    {
                        claimedBounties++;
                    }
                }

                RpgMapCartographyMilestone[] carto = RpgMapDistrictCatalog.GetMilestones(mapId);
                totalCartography += carto.Length;
                for (int i = 0; i < carto.Length; i++)
                {
                    if (_getInt(carto[i].MakinomKey) == 1)
                    {
                        claimedCartography++;
                    }
                }

                if (repService.GetSnapshot(mapId).Rank == RpgRegionalReputationRank.Sworn)
                {
                    swornFactions++;
                }
            }

            return new RpgMapCrossMapProgressSnapshot(
                lootedCaches, totalCaches,
                unlockedShortcuts, totalShortcuts,
                heardRumors, totalFieldNpcs,
                inspectedStorySpots, totalStorySpots,
                claimedBounties, totalBounties,
                claimedCartography, totalCartography,
                swornFactions, specs.Count);
        }

        public List<RpgMapExpeditionMilestoneDef> EvaluateAndClaimAll(
            out RpgMapCrossMapProgressSnapshot progress)
        {
            // Reserve before any external read, write or reward callback. A nested
            // evaluation must not settle through any other service instance.
            // A different instance has no in-flight progress of its own.
            if (_claimInProgress)
            {
                progress = _claimProgress;
                return new List<RpgMapExpeditionMilestoneDef>();
            }

            _claimInProgress = true;
            try
            {
                progress = ComputeCrossMapProgress();
                _claimProgress = progress;
                var newlyClaimed = new List<RpgMapExpeditionMilestoneDef>();

                // A read-only progress view cannot persist a claim. Never emit a
                // reward callback for a claim that would remain claimable next time.
                if (_setInt == null)
                {
                    return newlyClaimed;
                }

                for (int i = 0; i < MilestoneDefs.Length; i++)
                {
                    RpgMapExpeditionMilestoneDef def = MilestoneDefs[i];
                    if (_getInt(def.MakinomKey) == 1)
                    {
                        continue;
                    }

                    if (progress.GetMetricValue(def.Metric) >= def.TargetCount)
                    {
                        _setInt(def.MakinomKey, 1);
                        // A writable delegate alone does not prove the claim was
                        // recorded. Do not grant a repeatable reward on rejected writes.
                        if (_getInt(def.MakinomKey) != 1)
                        {
                            continue;
                        }

                        _onMilestoneUnlocked?.Invoke(def);
                        newlyClaimed.Add(def);
                    }
                }

                return newlyClaimed;
            }
            finally
            {
                _claimProgress = default;
                _claimInProgress = false;
            }
        }

        public List<RpgMapMilestoneStatus> BuildStatusList(
            out RpgMapCrossMapProgressSnapshot progress)
        {
            progress = ComputeCrossMapProgress();
            var list = new List<RpgMapMilestoneStatus>(MilestoneDefs.Length);

            for (int i = 0; i < MilestoneDefs.Length; i++)
            {
                RpgMapExpeditionMilestoneDef def = MilestoneDefs[i];
                int current = progress.GetMetricValue(def.Metric);
                bool claimed = _getInt(def.MakinomKey) == 1;
                list.Add(new RpgMapMilestoneStatus(def, current, claimed));
            }

            return list;
        }

        public RpgMapMilestoneSummary BuildMilestoneSummary()
        {
            List<RpgMapMilestoneStatus> statuses = BuildStatusList(out RpgMapCrossMapProgressSnapshot progress);
            int claimedCount = 0;
            int claimableCount = 0;
            int unclaimedSilver = 0;
            bool hasNext = false;
            RpgMapMilestoneStatus bestNext = default;
            float bestRatio = -1f;

            for (int i = 0; i < statuses.Count; i++)
            {
                RpgMapMilestoneStatus st = statuses[i];
                if (st.IsClaimed)
                {
                    claimedCount++;
                    continue;
                }

                if (st.IsSatisfied)
                {
                    claimableCount++;
                    unclaimedSilver += st.Definition.SaltSilverReward;
                    if (!hasNext || bestRatio < 1f)
                    {
                        hasNext = true;
                        bestNext = st;
                        bestRatio = 1f;
                    }

                    continue;
                }

                float ratio = st.Definition.TargetCount > 0
                    ? (float)st.CurrentCount / st.Definition.TargetCount
                    : 0f;
                if (!hasNext || ratio > bestRatio)
                {
                    hasNext = true;
                    bestNext = st;
                    bestRatio = ratio;
                }
            }

            string summary;
            if (claimableCount > 0)
            {
                summary = string.Format(CopyZh("map.expedition.milestones.summary_claimable"),
                    claimedCount, statuses.Count, claimableCount, unclaimedSilver);
            }
            else if (hasNext)
            {
                summary = string.Format(CopyZh("map.expedition.milestones.summary_next"),
                    claimedCount, statuses.Count, bestNext.Definition.TitleZh,
                    bestNext.CurrentCount, bestNext.Definition.TargetCount);
            }
            else
            {
                summary = string.Format(CopyZh("map.expedition.milestones.summary_done"), claimedCount, statuses.Count);
            }

            return new RpgMapMilestoneSummary(
                progress,
                statuses.Count,
                claimedCount,
                claimableCount,
                unclaimedSilver,
                hasNext,
                bestNext,
                summary);
        }
    }
}
