using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rpg.Runtime
{
    public readonly struct RpgMapExpeditionDigest
    {
        public RpgMapExpeditionDigest(
            RpgWorldMapId mapId,
            string mapDisplayNameZh,
            string districtDisplayNameZh,
            int dayCount,
            string formattedClock,
            string weatherDisplayNameZh,
            RpgMapTravelRiskLevel travelRiskLevel,
            string factionNameZh,
            string reputationRankZh,
            int campDiscountPercent,
            int saltSilverBalance,
            int totalOwnedSupplyItems,
            int activeMapCompletionPercent,
            int globalWorldCompletionPercent,
            int claimableMilestoneCount,
            string nextObjectiveHintZh,
            string formattedDigestZh,
            int readinessScore = 0,
            string readinessGradeLabelZh = "",
            int hazardousRegionCount = 0,
            string worldWeatherBulletinZh = "",
            string worldReputationSummaryZh = "",
            string milestoneSummaryZh = "",
            bool totalOwnedSupplyItemsOverflowed = false)
        {
            MapId = mapId;
            MapDisplayNameZh = mapDisplayNameZh ?? string.Empty;
            DistrictDisplayNameZh = districtDisplayNameZh ?? string.Empty;
            DayCount = dayCount;
            FormattedClock = formattedClock ?? string.Empty;
            WeatherDisplayNameZh = weatherDisplayNameZh ?? string.Empty;
            TravelRiskLevel = travelRiskLevel;
            FactionNameZh = factionNameZh ?? string.Empty;
            ReputationRankZh = reputationRankZh ?? string.Empty;
            CampDiscountPercent = campDiscountPercent;
            SaltSilverBalance = saltSilverBalance;
            TotalOwnedSupplyItems = totalOwnedSupplyItems;
            TotalOwnedSupplyItemsOverflowed = totalOwnedSupplyItemsOverflowed;
            ActiveMapCompletionPercent = activeMapCompletionPercent;
            GlobalWorldCompletionPercent = globalWorldCompletionPercent;
            ClaimableMilestoneCount = claimableMilestoneCount;
            NextObjectiveHintZh = nextObjectiveHintZh ?? string.Empty;
            FormattedDigestZh = formattedDigestZh ?? string.Empty;
            ReadinessScore = readinessScore;
            ReadinessGradeLabelZh = readinessGradeLabelZh ?? string.Empty;
            HazardousRegionCount = hazardousRegionCount;
            WorldWeatherBulletinZh = worldWeatherBulletinZh ?? string.Empty;
            WorldReputationSummaryZh = worldReputationSummaryZh ?? string.Empty;
            MilestoneSummaryZh = milestoneSummaryZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public string MapDisplayNameZh { get; }
        public string DistrictDisplayNameZh { get; }
        public int DayCount { get; }
        public string FormattedClock { get; }
        public string WeatherDisplayNameZh { get; }
        public RpgMapTravelRiskLevel TravelRiskLevel { get; }
        public string FactionNameZh { get; }
        public string ReputationRankZh { get; }
        public int CampDiscountPercent { get; }
        public int SaltSilverBalance { get; }
        public int TotalOwnedSupplyItems { get; }
        public bool TotalOwnedSupplyItemsOverflowed { get; }
        public string TotalOwnedSupplyItemsDisplayZh =>
            FormatOwnedSupplyCount(TotalOwnedSupplyItems, TotalOwnedSupplyItemsOverflowed);

        internal static string FormatOwnedSupplyCount(int cappedCount, bool overflowed) =>
            cappedCount.ToString() + (overflowed ? "+" : string.Empty);
        public int ActiveMapCompletionPercent { get; }
        public int GlobalWorldCompletionPercent { get; }
        public int ClaimableMilestoneCount { get; }
        public string NextObjectiveHintZh { get; }
        public string FormattedDigestZh { get; }
        public int ReadinessScore { get; }
        public string ReadinessGradeLabelZh { get; }
        public int HazardousRegionCount { get; }
        public string WorldWeatherBulletinZh { get; }
        public string WorldReputationSummaryZh { get; }
        public string MilestoneSummaryZh { get; }
    }

    /// <summary>
    /// Synthesizes a concise, deterministic Chinese campfire &amp; expedition recap
    /// digest across all world-map world subsystems (active map &amp; district, weather risk,
    /// cross-region weather bulletin, faction standing &amp; world reputation overview,
    /// Salt-Silver &amp; supply stock, expedition readiness &amp; camp provisioning cost,
    /// map/global completion, milestone summary, and prioritized next objective hint).
    /// </summary>
    public static class RpgMapCampfireJournalDigestService
    {
        public static RpgMapExpeditionDigest BuildDigest(
            RpgMapSceneBootstrapper bootstrapper,
            float elapsedSeconds = 0f,
            RpgMapFieldSupplyUseService supplyUseService = null)
        {
            return BuildDigest(bootstrapper, elapsedSeconds, supplyUseService, out _);
        }

        internal static RpgMapExpeditionDigest BuildDigest(
            RpgMapSceneBootstrapper bootstrapper,
            float elapsedSeconds,
            RpgMapFieldSupplyUseService supplyUseService,
            out string formattedDigestEn)
        {
            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                throw new ArgumentNullException(nameof(bootstrapper));
            }

            RpgMapGrandRuntimeFacade facade = bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = facade.CurrentMapId;
            string mapNameZh = facade.Session.Host.Layout.Spec.DisplayNameZh;
            Vector2 playerPos = facade.Session.Host.PlayerPosition;
            var playerTile = new Vector2Int(Mathf.FloorToInt(playerPos.x), Mathf.FloorToInt(playerPos.y));

            string districtNameZh = mapNameZh;
            if (RpgMapDistrictCatalog.TryResolveDistrictAtTile(mapId, playerTile, out RpgMapDistrictDef district))
            {
                districtNameZh = district.DisplayNameZh;
            }

            RpgMapAtmosphereSnapshot atmo = facade.Atmosphere.GetSnapshot(mapId);
            RpgMapTravelAdvisoryReport advisory =
                RpgMapWeatherTravelAdvisoryService.BuildAdvisory(atmo, elapsedSeconds);
            RpgMapWorldWeatherDigest worldWeather =
                RpgMapWeatherTravelAdvisoryService.BuildWorldWeatherDigest(facade.Atmosphere, elapsedSeconds);

            IReadOnlyDictionary<string, int> store = bootstrapper.Store;
            Func<string, int> read = k => (store != null && store.TryGetValue(k, out int v)) ? v : 0;

            var repService = new RpgMapRegionalReputationService(read);
            RpgRegionalReputationSnapshot rep = repService.GetSnapshot(mapId);
            RpgMapWorldReputationOverview worldRep = repService.BuildWorldOverview();

            int saltSilver = facade.BountyAndSupply.SaltSilverBalance;
            // Save-backed individual counts can exceed shop stock limits. Sum
            // in a wider type and preserve the public int summary without wraparound.
            long totalSupplyCount = 0;
            IReadOnlyList<RpgMapCampSupplyItemDef> supplyDefs =
                RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            for (int i = 0; i < supplyDefs.Count; i++)
            {
                totalSupplyCount += facade.BountyAndSupply.GetOwnedSupplyCount(supplyDefs[i].Id);
            }
            int totalSupplies = (int)Math.Min(int.MaxValue, totalSupplyCount);
            bool supplyCountOverflowed = totalSupplyCount > int.MaxValue;
            string supplyCountZh = RpgMapExpeditionDigest.FormatOwnedSupplyCount(
                totalSupplies, supplyCountOverflowed);

            RpgMapCompletionSummary mapComp = facade.GetCompletionSummary();

            var milestoneService = new RpgMapExpeditionMilestoneService(read);
            RpgMapMilestoneSummary milestoneSummary = milestoneService.BuildMilestoneSummary();
            RpgMapCrossMapProgressSnapshot globalComp = milestoneSummary.Progress;
            int claimableMilestones = milestoneSummary.ClaimableCount;

            RpgMapExpeditionReadinessReport readiness =
                RpgMapExpeditionReadinessService.EvaluateReadiness(
                    bootstrapper, elapsedSeconds, supplyUseService);
            RpgMapProvisioningPlan localPlan =
                RpgMapCampProvisioningService.BuildProvisioningPlan(
                    bootstrapper, mapId, elapsedSeconds, supplyUseService);

            string activeBuffCaption = string.Empty;
            if (supplyUseService != null)
            {
                RpgMapActiveSupplyBuffModifiers mods = supplyUseService.EvaluateActiveModifiers(elapsedSeconds);
                if (mods.ActiveBuffCount > 0)
                {
                    activeBuffCaption = mods.ActiveBuffSummaryZh;
                }
            }

            string nextHint = ResolveNextObjectiveHint(
                mapId,
                playerPos,
                read,
                advisory,
                claimableMilestones,
                RpgUiLocalization.Chinese);
            string nextHintEn = ResolveNextObjectiveHint(
                mapId,
                playerPos,
                read,
                advisory,
                claimableMilestones,
                RpgUiLocalization.English);

            string formattedZh = FormatDigestBody(
                RpgUiLocalization.Chinese,
                mapNameZh,
                districtNameZh,
                atmo,
                advisory.RiskLabelZh,
                rep,
                saltSilver,
                supplyCountZh,
                readiness,
                readiness.GradeLabelZh,
                localPlan,
                mapComp.OverallCompletionPercent,
                globalComp.OverallWorldCompletionPercent,
                claimableMilestones,
                worldWeather.WorldBulletinZh,
                worldRep.SummaryLineZh,
                milestoneSummary.SummaryLineZh,
                activeBuffCaption,
                nextHint);

            formattedDigestEn = FormatDigestBody(
                RpgUiLocalization.English,
                mapNameZh,
                districtNameZh,
                atmo,
                LocalizedRiskLabel(advisory.RiskLevel, RpgUiLocalization.English),
                rep,
                saltSilver,
                supplyCountZh,
                readiness,
                LocalizedGradeLabel(readiness.Grade, RpgUiLocalization.English),
                localPlan,
                mapComp.OverallCompletionPercent,
                globalComp.OverallWorldCompletionPercent,
                claimableMilestones,
                worldWeather.WorldBulletinZh,
                worldRep.SummaryLineZh,
                milestoneSummary.SummaryLineZh,
                activeBuffCaption,
                nextHintEn);

            return new RpgMapExpeditionDigest(
                mapId,
                mapNameZh,
                districtNameZh,
                atmo.DayCount,
                atmo.FormattedClock,
                atmo.WeatherDisplayName,
                advisory.RiskLevel,
                rep.FactionNameZh,
                rep.RankNameZh,
                rep.CampSupplyDiscountPercent,
                saltSilver,
                totalSupplies,
                mapComp.OverallCompletionPercent,
                globalComp.OverallWorldCompletionPercent,
                claimableMilestones,
                nextHint,
                formattedZh,
                readiness.Score,
                readiness.GradeLabelZh,
                worldWeather.HazardousRegionCount,
                worldWeather.WorldBulletinZh,
                worldRep.SummaryLineZh,
                milestoneSummary.SummaryLineZh,
                supplyCountOverflowed);
        }

        private static string FormatDigestBody(
            string language,
            string mapNameZh,
            string districtNameZh,
            RpgMapAtmosphereSnapshot atmo,
            string riskLabel,
            RpgRegionalReputationSnapshot rep,
            int saltSilver,
            string supplyCountDisplay,
            RpgMapExpeditionReadinessReport readiness,
            string gradeLabel,
            RpgMapProvisioningPlan localPlan,
            int activeCompletionPercent,
            int globalCompletionPercent,
            int claimableMilestones,
            string worldBulletinZh,
            string worldRepSummaryZh,
            string milestoneSummaryZh,
            string activeBuffCaption,
            string nextHint)
        {
            var sb = new StringBuilder(640);
            sb.AppendLine(string.Format(RpgUiLocalization.Get("map.camp.digest.title", language), mapNameZh, districtNameZh));
            sb.AppendLine(string.Format(RpgUiLocalization.Get("map.camp.digest.time", language),
                atmo.DayCount, atmo.FormattedClock, atmo.PhaseDisplayName, atmo.WeatherDisplayName,
                riskLabel));
            sb.AppendLine(string.Format(RpgUiLocalization.Get("map.camp.digest.reputation", language),
                rep.FactionNameZh, rep.RankNameZh, rep.CampSupplyDiscountPercent, saltSilver, supplyCountDisplay));
            sb.AppendFormat(RpgUiLocalization.Get("map.camp.digest.readiness", language), readiness.Score, gradeLabel);
            if (localPlan.Lines.Count > 0)
            {
                sb.AppendLine(string.Format(RpgUiLocalization.Get("map.camp.digest.local_plan", language),
                    localPlan.Lines.Count, localPlan.TotalRequiredSaltSilver));
            }
            else
            {
                // No purchase is required for the current conditions, but
                // optional preparation categories may still be missing.
                bool allPrepCategoriesReady = readiness.HasHealingStock && readiness.HasVisibilityPrep &&
                    readiness.HasStealthOrFlarePrep && readiness.HasShortcutTools;
                sb.AppendLine(allPrepCategoriesReady
                    ? RpgUiLocalization.Get("map.camp.digest.pack_ready", language)
                    : RpgUiLocalization.Get("map.camp.digest.optional_only", language));
            }

            sb.AppendLine(string.Format(RpgUiLocalization.Get("map.camp.digest.cartography", language),
                activeCompletionPercent, globalCompletionPercent, claimableMilestones));
            sb.AppendLine(worldBulletinZh);
            sb.AppendLine(worldRepSummaryZh);
            sb.AppendLine(milestoneSummaryZh);
            if (!string.IsNullOrEmpty(activeBuffCaption))
            {
                sb.AppendLine(string.Format(RpgUiLocalization.Get("map.camp.digest.buffs", language), activeBuffCaption));
            }

            sb.AppendFormat(RpgUiLocalization.Get("map.camp.digest.next", language), nextHint);
            return sb.ToString();
        }

        private static string LocalizedRiskLabel(RpgMapTravelRiskLevel level, string language)
        {
            switch (level)
            {
                case RpgMapTravelRiskLevel.Hazardous:
                    return RpgUiLocalization.Get("map.weather.risk.hazardous", language);
                case RpgMapTravelRiskLevel.Caution:
                    return RpgUiLocalization.Get("map.weather.risk.caution", language);
                case RpgMapTravelRiskLevel.StealthAdvantage:
                    return RpgUiLocalization.Get("map.weather.risk.stealth", language);
                case RpgMapTravelRiskLevel.Safe:
                default:
                    return RpgUiLocalization.Get("map.weather.risk.safe", language);
            }
        }

        private static string LocalizedGradeLabel(RpgMapReadinessGrade grade, string language)
        {
            switch (grade)
            {
                case RpgMapReadinessGrade.WellPrepared:
                    return RpgUiLocalization.Get("map.expedition.readiness.grade.well_prepared", language);
                case RpgMapReadinessGrade.Ready:
                    return RpgUiLocalization.Get("map.expedition.readiness.grade.ready", language);
                case RpgMapReadinessGrade.Underprepared:
                    return RpgUiLocalization.Get("map.expedition.readiness.grade.underprepared", language);
                default:
                    return RpgUiLocalization.Get("map.expedition.readiness.grade.critical", language);
            }
        }

        private static string ResolveNextObjectiveHint(
            RpgWorldMapId mapId,
            Vector2 playerPos,
            Func<string, int> read,
            RpgMapTravelAdvisoryReport advisory,
            int claimableMilestones,
            string language)
        {
            if (claimableMilestones > 0)
            {
                return string.Format(RpgUiLocalization.Get("map.camp.digest.hint.milestones", language), claimableMilestones);
            }

            if (advisory.RecommendCampfireRest)
            {
                return RpgUiLocalization.Get("map.camp.digest.hint.rest", language);
            }

            var scanner = new RpgMapFieldReconScannerService(read, cooldownSeconds: 0f);
            // Ambient zones are repeatable scenery/events, not completion-tracked POIs.
            // Keep the scanner's distance/ID order, but do not let an ambient ping
            // hide the nearest actionable target or block the adjacent-region hint.
            if (TryFindActionablePing(scanner, mapId, playerPos, 900f, out var nearby))
            {
                return string.Format(RpgUiLocalization.Get("map.camp.digest.hint.nearby", language), nearby.FormattedPingZh);
            }

            // Finish the current region's tracked objectives before sending the player away.
            RpgExpandedMapSpec currentSpec = RpgExpandedWorldScale.GetSpec(mapId);
            if (TryFindActionablePing(scanner, mapId, playerPos,
                currentSpec.ExpandedWidth + currentSpec.ExpandedHeight, out var distant))
            {
                return string.Format(RpgUiLocalization.Get("map.camp.digest.hint.distant", language), distant.FormattedPingZh);
            }

            // Choose the shortest existing itinerary to a region that actually has
            // unfinished field objectives. Completed regions may be transit stops,
            // but must not be presented as the final exploration destination.
            bool found = false;
            RpgMapTravelItinerary best = default;
            string destinationName = string.Empty;
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                if (spec.MapId == mapId || !TryFindActionablePing(scanner, spec.MapId, Vector2.zero,
                    spec.ExpandedWidth + spec.ExpandedHeight, out _))
                {
                    continue;
                }

                RpgMapTravelItinerary itinerary =
                    RpgMapFastTravelItineraryService.PlanShortestItinerary(mapId, spec.MapId);
                if (itinerary.IsReachable && itinerary.Legs.Count > 0 &&
                    (!found || itinerary.TotalTravelMinutesInGame < best.TotalTravelMinutesInGame))
                {
                    found = true;
                    best = itinerary;
                    destinationName = spec.DisplayNameZh;
                }
            }

            if (found)
            {
                string routeName = best.Legs[0].Route.RouteNameZh;
                return best.HopCount == 1
                    ? string.Format(RpgUiLocalization.Get("map.camp.digest.hint.adjacent", language), routeName, destinationName)
                    : string.Format(RpgUiLocalization.Get("map.camp.digest.hint.via", language), routeName, destinationName);
            }

            return RpgUiLocalization.Get("map.camp.digest.hint.world_clear", language);
        }

        private static bool TryFindActionablePing(
            RpgMapFieldReconScannerService scanner,
            RpgWorldMapId mapId,
            Vector2 playerPos,
            float radius,
            out RpgMapReconPing ping)
        {
            ping = default;
            if (!scanner.TryPulseScan(mapId, playerPos, 0f, out var pings, out _,
                baseRadiusTiles: radius, visibilityMultiplier: 1f, maxResults: int.MaxValue))
            {
                return false;
            }

            foreach (var candidate in pings)
            {
                if (candidate.Kind != RpgMapReconPingKind.AmbientEventZone)
                {
                    ping = candidate;
                    return true;
                }
            }

            return false;
        }
    }
}
