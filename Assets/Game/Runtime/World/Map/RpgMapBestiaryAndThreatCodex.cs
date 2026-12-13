using System;
using System.Collections.Generic;

namespace Rpg.Runtime
{
    public enum RpgMapThreatTier : byte
    {
        Skirmisher = 1,
        ElitePatrol = 2,
        HazardBoss = 3
    }

    public readonly struct RpgMapThreatProfileDef
    {
        public RpgMapThreatProfileDef(
            string profileId,
            RpgWorldMapId mapId,
            string enemyNameZh,
            RpgMapThreatTier tier,
            string weaknessHintZh,
            string recommendedSupplyId,
            string counterplayNoteZh,
            int codexStudySilverBonus)
        {
            ProfileId = profileId;
            MapId = mapId;
            EnemyNameZh = enemyNameZh;
            Tier = tier;
            WeaknessHintZh = weaknessHintZh;
            RecommendedSupplyId = recommendedSupplyId;
            CounterplayNoteZh = counterplayNoteZh;
            CodexStudySilverBonus = codexStudySilverBonus;
        }

        public string ProfileId { get; }
        public RpgWorldMapId MapId { get; }
        public string EnemyNameZh { get; }
        public RpgMapThreatTier Tier { get; }
        public string WeaknessHintZh { get; }
        public string RecommendedSupplyId { get; }
        public string CounterplayNoteZh { get; }
        public int CodexStudySilverBonus { get; }
    }

    public readonly struct RpgMapDangerZoneDossier
    {
        public RpgMapDangerZoneDossier(
            RpgWorldMapId mapId,
            string markerId,
            RpgMapThreatProfileDef profile,
            bool isStudied)
        {
            MapId = mapId;
            MarkerId = markerId;
            Profile = profile;
            IsStudied = isStudied;
        }

        public RpgWorldMapId MapId { get; }
        public string MarkerId { get; }
        public RpgMapThreatProfileDef Profile { get; }
        public bool IsStudied { get; }
        public string CodexMakinomKey => "rpg.world.codex.threat." + MarkerId;
    }

    public readonly struct RpgMapCodexSummary
    {
        public RpgMapCodexSummary(
            RpgWorldMapId mapId,
            int totalDossiers,
            int studiedCount,
            int unstudiedCount,
            int remainingStudySilverBonus,
            IReadOnlyList<string> recommendedSupplyIds,
            string summaryZh)
        {
            MapId = mapId;
            TotalDossiers = totalDossiers;
            StudiedCount = studiedCount;
            UnstudiedCount = unstudiedCount;
            RemainingStudySilverBonus = remainingStudySilverBonus;
            RecommendedSupplyIds = recommendedSupplyIds ?? Array.Empty<string>();
            SummaryZh = summaryZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public int TotalDossiers { get; }
        public int StudiedCount { get; }
        public int UnstudiedCount { get; }
        public int RemainingStudySilverBonus { get; }
        public IReadOnlyList<string> RecommendedSupplyIds { get; }
        public string SummaryZh { get; }
    }

    /// <summary>
    /// Curated regional bestiary and DangerZone tactical prep catalog across all
    /// four world-map maps (12 distinct regional threat archetypes).
    /// </summary>
    public static class RpgMapBestiaryCatalog
    {
        private static readonly RpgMapThreatProfileDef[] EchoWellProfiles =
        {
            new RpgMapThreatProfileDef("sw_th_echo_stalker", RpgWorldMapId.EchoWell, "借声兽幼体",
                RpgMapThreatTier.Skirmisher, "畏惧低频钝响，奔跑声会立刻暴露方位", "damp_cloth",
                "贴墙慢行并用湿布包裹敲击工具，趁回声停歇绕后破防。", 20),
            new RpgMapThreatProfileDef("sw_th_bell_lurker", RpgWorldMapId.EchoWell, "钟壁伏影",
                RpgMapThreatTier.ElitePatrol, "受强光照射时行动迟滞", "lamp_oil",
                "先在避险石室添满矿灯灯油，诱入开阔石阶后再集火。", 30),
            new RpgMapThreatProfileDef("sw_th_deep_resonator", RpgWorldMapId.EchoWell, "深井共鸣体",
                RpgMapThreatTier.HazardBoss, "蓄力共鸣期间核心暴露，打断可造成高额破衡", "gauze",
                "保留打断技能应对长鸣前摇，随身备足止血纱布防震荡余波。", 45)
        };

        private static readonly RpgMapThreatProfileDef[] RedSaltHarborProfiles =
        {
            new RpgMapThreatProfileDef("rsh_th_salt_smuggler", RpgWorldMapId.RedSaltHarbor, "私盐打手",
                RpgMapThreatTier.Skirmisher, "雾天视野受限，单人脱队时易被突袭", "flare",
                "利用防波堤与货箱拐角逐个拉出，避免在盐市空地被包夹。", 22),
            new RpgMapThreatProfileDef("rsh_th_brine_hound", RpgWorldMapId.RedSaltHarbor, "盐滩猎犬",
                RpgMapThreatTier.ElitePatrol, "涉水涨潮时扑击速度明显下降", "gauze",
                "借外港涨潮漫堤拖慢其突进节奏，优先清掉吹哨驯犬人。", 32),
            new RpgMapThreatProfileDef("rsh_th_quay_captain", RpgWorldMapId.RedSaltHarbor, "税关稽查长",
                RpgMapThreatTier.HazardBoss, "重盾正面减伤高，侧翼破甲收益显著", "rations",
                "在泊位灯塔盲区抢占先手，破盾后连续压制其反击窗口。", 48)
        };

        private static readonly RpgMapThreatProfileDef[] WhitewaterProfiles =
        {
            new RpgMapThreatProfileDef("ww_th_river_raider", RpgWorldMapId.WhitewaterCrossing, "白水劫掠兵",
                RpgMapThreatTier.Skirmisher, "江雾起时弓弩命中率骤降", "flare",
                "趁白水江雾横扫浮桥时快速压近，近身瓦解其远程火力。", 24),
            new RpgMapThreatProfileDef("ww_th_pontoon_shield", RpgWorldMapId.WhitewaterCrossing, "浮桥重盾手",
                RpgMapThreatTier.ElitePatrol, "在狭窄桥面转身缓慢", "iron_clamps",
                "先抢通南北便桥形成包抄，或以破防技击溃盾阵。", 34),
            new RpgMapThreatProfileDef("ww_th_watch_commander", RpgWorldMapId.WhitewaterCrossing, "东岸哨塔督战队",
                RpgMapThreatTier.HazardBoss, "依赖火盆与信号鼓协同增援", "gauze",
                "优先切断信号手，稳住东岸掩体再逐层清理残敌。", 50)
        };

        private static readonly RpgMapThreatProfileDef[] MineCampProfiles =
        {
            new RpgMapThreatProfileDef("mc_th_mine_enforcer", RpgWorldMapId.MineCamp, "护矿队巡逻班",
                RpgMapThreatTier.Skirmisher, "哨楼风灯转向瞬间存在照明盲区", "lamp_oil",
                "贴着盐煤堆场阴影推进，趁蒸汽烟柱遮蔽脚步声突袭。", 25),
            new RpgMapThreatProfileDef("mc_th_tunnel_sapper", RpgWorldMapId.MineCamp, "矿道爆破工兵",
                RpgMapThreatTier.ElitePatrol, "装填引信期间防御大幅下降", "gauze",
                "第一时间打断投掷动作，切忌站桩吃满范围震荡。", 36),
            new RpgMapThreatProfileDef("mc_th_pump_warden", RpgWorldMapId.MineCamp, "泵房铁甲监工",
                RpgMapThreatTier.HazardBoss, "重锤挥空后硬直极长", "rations",
                "围绕主泵房立柱周旋，抓准重锤落地后的破绽反打。", 55)
        };

        public static IReadOnlyList<RpgMapThreatProfileDef> GetProfiles(RpgWorldMapId mapId)
        {
            switch (mapId)
            {
                case RpgWorldMapId.EchoWell: return EchoWellProfiles;
                case RpgWorldMapId.RedSaltHarbor: return RedSaltHarborProfiles;
                case RpgWorldMapId.WhitewaterCrossing: return WhitewaterProfiles;
                case RpgWorldMapId.MineCamp: return MineCampProfiles;
                default: throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "Unknown map id.");
            }
        }

        public static RpgMapThreatProfileDef ResolveProfileForMarker(RpgWorldMapId mapId, string markerId)
        {
            IReadOnlyList<RpgMapThreatProfileDef> profiles = GetProfiles(mapId);
            if (string.IsNullOrEmpty(markerId))
            {
                return profiles[0];
            }

            unchecked
            {
                int hash = 17;
                for (int i = 0; i < markerId.Length; i++)
                {
                    hash = (hash * 31) + markerId[i];
                }

                int index = Math.Abs(hash) % profiles.Count;
                return profiles[index];
            }
        }
    }

    /// <summary>
    /// Tracks DangerZone threat codex unlocks across all four world-map maps, granting
    /// idempotent study bonuses when a DangerZone is cleared or researched.
    /// </summary>
    public sealed class RpgMapThreatCodexService
    {
        private readonly Func<string, int> _getInt;
        private readonly Action<string, int> _setInt;
        private readonly Action<RpgMapDangerZoneDossier> _onDossierStudied;
        // Codex instances may share the same persistent study keys. Reserve
        // synchronous settlement across instances on the current thread.
        [ThreadStatic] private static bool _studyInProgress;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _studyInProgress = false;
        }

        public RpgMapThreatCodexService(
            Func<string, int> getInt = null,
            Action<string, int> setInt = null,
            Action<RpgMapDangerZoneDossier> onDossierStudied = null)
        {
            _getInt = getInt ?? (_ => 0);
            _setInt = setInt;
            _onDossierStudied = onDossierStudied;
        }

        public static string CodexKey(string markerId) => "rpg.world.codex.threat." + markerId;

        public bool IsStudied(string markerId) =>
            !string.IsNullOrEmpty(markerId) && _getInt(CodexKey(markerId)) == 1;

        public RpgMapDangerZoneDossier GetDossier(RpgWorldMapId mapId, string markerId)
        {
            // A stale selection from another region is not a local dossier.
            // Reject it before consulting persisted study flags or a fallback profile.
            if (!IsRegionalDangerMarker(mapId, markerId))
                return default;

            return BuildValidatedDossier(mapId, markerId);
        }

        private static bool IsRegionalDangerMarker(RpgWorldMapId mapId, string markerId)
        {
            return Enum.IsDefined(typeof(RpgWorldMapId), mapId) &&
                !string.IsNullOrWhiteSpace(markerId) &&
                RpgWorldLandmarkCatalog.TryGetMarker(mapId, markerId, out RpgMapLandmarkMarker marker) &&
                marker.Category == RpgMapMarkerCategory.DangerZone;
        }

        private RpgMapDangerZoneDossier BuildValidatedDossier(RpgWorldMapId mapId, string markerId)
        {
            RpgMapThreatProfileDef profile = RpgMapBestiaryCatalog.ResolveProfileForMarker(mapId, markerId);
            return new RpgMapDangerZoneDossier(mapId, markerId, profile, IsStudied(markerId));
        }

        public bool TryRecordDangerZoneStudied(
            RpgWorldMapId mapId,
            string markerId,
            out RpgMapDangerZoneDossier dossier)
        {
            dossier = default;
            // Only real danger zones in the requested region can earn a study
            // reward, and a read-only codex cannot persist a study.
            if (_studyInProgress || _setInt == null || !IsRegionalDangerMarker(mapId, markerId))
            {
                return false;
            }

            // Reserve before calling external readers, writers or reward callbacks.
            _studyInProgress = true;
            try
            {
                dossier = BuildValidatedDossier(mapId, markerId);
                if (dossier.IsStudied)
                    return false;

                string key = CodexKey(markerId);
                _setInt(key, 1);
                if (_getInt(key) != 1)
                    return false;

                dossier = new RpgMapDangerZoneDossier(mapId, markerId, dossier.Profile, true);
                _onDossierStudied?.Invoke(dossier);
                return true;
            }
            finally
            {
                _studyInProgress = false;
            }
        }

        public List<RpgMapDangerZoneDossier> BuildMapDossiers(RpgMapLayout layout)
        {
            var result = new List<RpgMapDangerZoneDossier>();
            if (layout == null)
            {
                return result;
            }

            for (int i = 0; i < layout.Markers.Count; i++)
            {
                RpgMapLandmarkMarker marker = layout.Markers[i];
                if (marker.Category != RpgMapMarkerCategory.DangerZone)
                {
                    continue;
                }

                var dossier = GetDossier(layout.MapId, marker.Id);
                if (!string.IsNullOrEmpty(dossier.MarkerId))
                    result.Add(dossier);
            }

            return result;
        }

        public List<RpgMapDangerZoneDossier> FilterDossiers(
            RpgMapLayout layout,
            bool unstudiedOnly = false,
            RpgMapThreatTier? tierFilter = null)
        {
            List<RpgMapDangerZoneDossier> all = BuildMapDossiers(layout);
            var filtered = new List<RpgMapDangerZoneDossier>(all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                RpgMapDangerZoneDossier d = all[i];
                if (unstudiedOnly && d.IsStudied)
                {
                    continue;
                }

                if (tierFilter.HasValue && d.Profile.Tier != tierFilter.Value)
                {
                    continue;
                }

                filtered.Add(d);
            }

            return filtered;
        }

        public RpgMapCodexSummary BuildMapCodexSummary(RpgMapLayout layout)
        {
            if (layout == null)
            {
                return new RpgMapCodexSummary(
                    RpgWorldMapId.EchoWell, 0, 0, 0, 0,
                    Array.Empty<string>(),
                    RpgUiLocalization.Get("map.bestiary.summary.none", RpgUiLocalization.Chinese));
            }

            List<RpgMapDangerZoneDossier> dossiers = BuildMapDossiers(layout);
            int studied = 0;
            int remainingSilver = 0;
            var seenSupplies = new HashSet<string>(StringComparer.Ordinal);
            var recommendedSupplies = new List<string>();

            for (int i = 0; i < dossiers.Count; i++)
            {
                RpgMapDangerZoneDossier d = dossiers[i];
                if (d.IsStudied)
                {
                    studied++;
                    continue;
                }

                remainingSilver += Math.Max(0, d.Profile.CodexStudySilverBonus);
                if (!string.IsNullOrEmpty(d.Profile.RecommendedSupplyId) &&
                    seenSupplies.Add(d.Profile.RecommendedSupplyId))
                {
                    recommendedSupplies.Add(d.Profile.RecommendedSupplyId);
                }
            }

            int total = dossiers.Count;
            int unstudied = Math.Max(0, total - studied);
            string summaryZh = unstudied > 0
                ? string.Format(RpgUiLocalization.Get("map.bestiary.summary.progress", RpgUiLocalization.Chinese),
                    studied, total, unstudied, remainingSilver)
                : string.Format(RpgUiLocalization.Get("map.bestiary.summary.complete", RpgUiLocalization.Chinese),
                    studied, total);

            return new RpgMapCodexSummary(
                layout.MapId,
                total,
                studied,
                unstudied,
                remainingSilver,
                recommendedSupplies,
                summaryZh);
        }
    }
}
