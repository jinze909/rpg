using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgMapReadinessGrade : byte
    {
        Critical = 0,
        Underprepared = 1,
        Ready = 2,
        WellPrepared = 3
    }

    public readonly struct RpgMapExpeditionReadinessReport
    {
        public RpgMapExpeditionReadinessReport(
            RpgWorldMapId mapId,
            string mapDisplayNameZh,
            int score,
            RpgMapReadinessGrade grade,
            string gradeLabelZh,
            RpgMapTravelRiskLevel travelRiskLevel,
            bool hasHealingStock,
            bool hasVisibilityPrep,
            bool hasStealthOrFlarePrep,
            bool hasShortcutTools,
            int lockedShortcutCount,
            IReadOnlyList<string> recommendedSupplyIds,
            string checklistSummaryZh)
        {
            MapId = mapId;
            MapDisplayNameZh = mapDisplayNameZh ?? string.Empty;
            Score = score;
            Grade = grade;
            GradeLabelZh = gradeLabelZh ?? string.Empty;
            TravelRiskLevel = travelRiskLevel;
            HasHealingStock = hasHealingStock;
            HasVisibilityPrep = hasVisibilityPrep;
            HasStealthOrFlarePrep = hasStealthOrFlarePrep;
            HasShortcutTools = hasShortcutTools;
            LockedShortcutCount = lockedShortcutCount;
            RecommendedSupplyIds = recommendedSupplyIds ?? Array.Empty<string>();
            ChecklistSummaryZh = checklistSummaryZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public string MapDisplayNameZh { get; }
        public int Score { get; }
        public RpgMapReadinessGrade Grade { get; }
        public string GradeLabelZh { get; }
        public RpgMapTravelRiskLevel TravelRiskLevel { get; }
        public bool HasHealingStock { get; }
        public bool HasVisibilityPrep { get; }
        public bool HasStealthOrFlarePrep { get; }
        public bool HasShortcutTools { get; }
        public int LockedShortcutCount { get; }
        public IReadOnlyList<string> RecommendedSupplyIds { get; }
        public string ChecklistSummaryZh { get; }
    }

    /// <summary>
    /// Evaluates pre-departure expedition readiness across live world-map weather risk,
    /// owned camp supplies, active timed buffs, remaining locked shortcuts, and
    /// regional faction standing for the current or any target destination region,
    /// emitting a 0-100 readiness score and prioritized camp shopping recommendations.
    /// </summary>
    public static class RpgMapExpeditionReadinessService
    {
        public static RpgMapExpeditionReadinessReport EvaluateReadiness(
            RpgMapSceneBootstrapper bootstrapper,
            float elapsedSeconds = 0f,
            RpgMapFieldSupplyUseService supplyUseService = null)
        {
            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                throw new ArgumentNullException(nameof(bootstrapper));
            }

            return EvaluateReadinessForMap(
                bootstrapper,
                bootstrapper.Driver.Facade.CurrentMapId,
                elapsedSeconds,
                supplyUseService);
        }

        public static RpgMapExpeditionReadinessReport EvaluateReadinessForMap(
            RpgMapSceneBootstrapper bootstrapper,
            RpgWorldMapId targetMapId,
            float elapsedSeconds = 0f,
            RpgMapFieldSupplyUseService supplyUseService = null)
        {
            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                throw new ArgumentNullException(nameof(bootstrapper));
            }

            // Unknown destinations have no authoritative weather or shortcut data.
            if (!IsSupportedMap(targetMapId))
                throw new ArgumentOutOfRangeException(nameof(targetMapId), targetMapId, "Unknown expedition region.");

            RpgMapGrandRuntimeFacade facade = bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = targetMapId;
            string mapNameZh = ResolveMapDisplayNameZh(mapId, facade);
            RpgMapAtmosphereSnapshot atmo = facade.Atmosphere.GetSnapshot(mapId);
            RpgMapTravelAdvisoryReport advisory =
                RpgMapWeatherTravelAdvisoryService.BuildAdvisory(atmo, elapsedSeconds);

            IReadOnlyDictionary<string, int> store = bootstrapper.Store;
            Func<string, int> read = k => (store != null && store.TryGetValue(k, out int v)) ? v : 0;

            RpgMapFieldBountyAndSupplyService shop = facade.BountyAndSupply;
            int gauze = shop.GetOwnedSupplyCount("gauze");
            int rations = shop.GetOwnedSupplyCount("rations");
            int lampOil = shop.GetOwnedSupplyCount("lamp_oil");
            int dampCloth = shop.GetOwnedSupplyCount("damp_cloth");
            int flare = shop.GetOwnedSupplyCount("flare");
            int ironClamps = shop.GetOwnedSupplyCount("iron_clamps");

            bool lampOilActive = supplyUseService != null && supplyUseService.GetRemainingBuffSeconds("lamp_oil", elapsedSeconds) > 0f;
            bool dampClothActive = supplyUseService != null && supplyUseService.GetRemainingBuffSeconds("damp_cloth", elapsedSeconds) > 0f;
            bool flareActive = supplyUseService != null && supplyUseService.GetRemainingBuffSeconds("flare", elapsedSeconds) > 0f;
            bool clampsActive = supplyUseService != null && supplyUseService.GetRemainingBuffSeconds("iron_clamps", elapsedSeconds) > 0f;

            IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgMapContentCatalog.GetShortcuts(mapId);
            int lockedShortcuts = 0;
            for (int i = 0; i < shortcuts.Count; i++)
            {
                if (read(shortcuts[i].MakinomKey) != 1)
                {
                    lockedShortcuts++;
                }
            }

            var repService = new RpgMapRegionalReputationService(read);
            RpgRegionalReputationSnapshot rep = repService.GetSnapshot(mapId);

            bool hasHealing = gauze > 0 || rations > 0;
            bool hasVisibility = lampOil > 0 || lampOilActive;
            bool hasStealthOrFlare = dampCloth > 0 || flare > 0 || dampClothActive || flareActive;
            bool hasShortcutTools = lockedShortcuts == 0 || ironClamps > 0 || clampsActive;

            int score = ResolveBaseScore(advisory.RiskLevel);
            if (hasHealing)
            {
                score += 20;
                if (gauze > 0 && rations > 0)
                {
                    score += 5;
                }
            }

            if (hasVisibility)
            {
                score += 15;
            }

            if (hasStealthOrFlare)
            {
                score += 15;
            }

            if (hasShortcutTools)
            {
                score += 10;
            }

            if (rep.CampSupplyDiscountPercent > 0)
            {
                score += 5;
            }

            score = Mathf.Clamp(score, 0, 100);
            RpgMapReadinessGrade grade = ClassifyGrade(score);
            string gradeLabel = GetGradeLabelZh(grade);

            var recommended = new List<string>(5);
            if (gauze == 0)
            {
                recommended.Add("gauze");
            }

            if (rations == 0)
            {
                recommended.Add("rations");
            }

            bool lowVisibilityCondition =
                atmo.Phase == RpgMapTimePhase.Night ||
                atmo.Weather == RpgMapWeatherKind.MistFog ||
                atmo.Weather == RpgMapWeatherKind.AshHaze ||
                atmo.Weather == RpgMapWeatherKind.GaleStorm;
            if (lowVisibilityCondition && !hasVisibility)
            {
                recommended.Add("lamp_oil");
            }

            if ((advisory.RiskLevel == RpgMapTravelRiskLevel.Hazardous ||
                 advisory.RiskLevel == RpgMapTravelRiskLevel.Caution) &&
                flare == 0 && !flareActive)
            {
                recommended.Add("flare");
            }

            if (lockedShortcuts > 0 && ironClamps == 0 && !clampsActive)
            {
                recommended.Add("iron_clamps");
            }

            var sb = new StringBuilder(192);
            sb.Append(string.Format(CopyZh("map.expedition.readiness.summary_head"),
                mapNameZh, score, gradeLabel, advisory.RiskLabelZh));

            if (recommended.Count > 0)
            {
                sb.Append(CopyZh("map.expedition.readiness.summary_buy"));
                for (int i = 0; i < recommended.Count; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(CopyZh("map.expedition.readiness.list_separator"));
                    }

                    sb.Append(ResolveSupplyNameZh(recommended[i]));
                }
            }
            else
            {
                // No required purchases for the current conditions does not
                // imply that every optional preparation category is stocked.
                bool allPrepCategoriesReady = hasHealing && hasVisibility &&
                    hasStealthOrFlare && hasShortcutTools;
                sb.Append(allPrepCategoriesReady
                    ? CopyZh("map.expedition.readiness.summary_all_ready")
                    : CopyZh("map.expedition.readiness.summary_optional"));
                if (!advisory.RecommendCampfireRest)
                    sb.Append(CopyZh("map.expedition.readiness.summary_depart"));
            }

            // Supply readiness does not override hazardous weather guidance.
            // Even a fully stocked player should see the existing rest advisory.
            if (advisory.RecommendCampfireRest)
            {
                sb.Append(CopyZh("map.expedition.readiness.summary_rest"));
            }

            return new RpgMapExpeditionReadinessReport(
                mapId,
                mapNameZh,
                score,
                grade,
                gradeLabel,
                advisory.RiskLevel,
                hasHealing,
                hasVisibility,
                hasStealthOrFlare,
                hasShortcutTools,
                lockedShortcuts,
                recommended,
                sb.ToString());
        }

        internal static bool IsSupportedMap(RpgWorldMapId mapId)
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                if (specs[i].MapId == mapId)
                    return true;
            }
            return false;
        }

        public static RpgMapReadinessGrade ClassifyGrade(int score)
        {
            if (score >= 80) return RpgMapReadinessGrade.WellPrepared;
            if (score >= 55) return RpgMapReadinessGrade.Ready;
            if (score >= 30) return RpgMapReadinessGrade.Underprepared;
            return RpgMapReadinessGrade.Critical;
        }

        // The report's *Zh fields are Chinese records; read zh-Hans whatever the language.
        private static string CopyZh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        public static string GetGradeLabelZh(RpgMapReadinessGrade grade)
        {
            switch (grade)
            {
                case RpgMapReadinessGrade.WellPrepared: return CopyZh("map.expedition.readiness.grade.well_prepared");
                case RpgMapReadinessGrade.Ready: return CopyZh("map.expedition.readiness.grade.ready");
                case RpgMapReadinessGrade.Underprepared: return CopyZh("map.expedition.readiness.grade.underprepared");
                default: return CopyZh("map.expedition.readiness.grade.critical");
            }
        }

        private static int ResolveBaseScore(RpgMapTravelRiskLevel risk)
        {
            switch (risk)
            {
                case RpgMapTravelRiskLevel.Hazardous: return 5;
                case RpgMapTravelRiskLevel.Caution: return 20;
                default: return 35;
            }
        }

        private static string ResolveMapDisplayNameZh(
            RpgWorldMapId mapId,
            RpgMapGrandRuntimeFacade facade)
        {
            if (facade != null && facade.CurrentMapId == mapId)
            {
                return facade.Session.Host.Layout.Spec.DisplayNameZh;
            }

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                if (specs[i].MapId == mapId)
                {
                    return specs[i].DisplayNameZh;
                }
            }

            return mapId.ToString();
        }

        private static string ResolveSupplyNameZh(string supplyId)
        {
            switch (supplyId)
            {
                case "gauze": return "止血纱布";
                case "rations": return "行军干粮";
                case "lamp_oil": return "矿灯灯油";
                case "damp_cloth": return "防潮湿布";
                case "flare": return "应急信号弹";
                case "iron_clamps": return "便携修桥铁件";
                default: return supplyId;
            }
        }
    }
}
