using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgMapTravelRiskLevel : byte
    {
        Safe = 0,
        StealthAdvantage = 1,
        Caution = 2,
        Hazardous = 3
    }

    public readonly struct RpgMapAmbientWindowForecast
    {
        public RpgMapAmbientWindowForecast(
            string zoneId,
            RpgAmbientMicroEventKind kind,
            string captionZh,
            bool isCurrentlyActive,
            float secondsUntilNextChange)
        {
            ZoneId = zoneId ?? string.Empty;
            Kind = kind;
            CaptionZh = captionZh ?? string.Empty;
            IsCurrentlyActive = isCurrentlyActive;
            SecondsUntilNextChange = secondsUntilNextChange;
        }

        public string ZoneId { get; }
        public RpgAmbientMicroEventKind Kind { get; }
        public string CaptionZh { get; }
        public bool IsCurrentlyActive { get; }
        public float SecondsUntilNextChange { get; }
    }

    public readonly struct RpgMapTravelAdvisoryReport
    {
        public RpgMapTravelAdvisoryReport(
            RpgWorldMapId mapId,
            RpgMapTravelRiskLevel riskLevel,
            string riskLabelZh,
            string tacticalAdvisoryZh,
            bool recommendCampfireRest,
            RpgMapTimePhase nextPhase,
            string nextPhaseNameZh,
            int minutesUntilNextPhase,
            IReadOnlyList<RpgMapAmbientWindowForecast> ambientWindows)
        {
            MapId = mapId;
            RiskLevel = riskLevel;
            RiskLabelZh = riskLabelZh ?? string.Empty;
            TacticalAdvisoryZh = tacticalAdvisoryZh ?? string.Empty;
            RecommendCampfireRest = recommendCampfireRest;
            NextPhase = nextPhase;
            NextPhaseNameZh = nextPhaseNameZh ?? string.Empty;
            MinutesUntilNextPhase = minutesUntilNextPhase;
            AmbientWindows = ambientWindows ?? Array.Empty<RpgMapAmbientWindowForecast>();
        }

        public RpgWorldMapId MapId { get; }
        public RpgMapTravelRiskLevel RiskLevel { get; }
        public string RiskLabelZh { get; }
        public string TacticalAdvisoryZh { get; }
        public bool RecommendCampfireRest { get; }
        public RpgMapTimePhase NextPhase { get; }
        public string NextPhaseNameZh { get; }
        public int MinutesUntilNextPhase { get; }
        public IReadOnlyList<RpgMapAmbientWindowForecast> AmbientWindows { get; }
    }

    public readonly struct RpgMapWorldWeatherDigest
    {
        public RpgMapWorldWeatherDigest(
            IReadOnlyList<RpgMapTravelAdvisoryReport> regionReports,
            int hazardousRegionCount,
            int stealthWindowRegionCount,
            RpgWorldMapId safestMapId,
            string worldBulletinZh)
        {
            RegionReports = regionReports ?? Array.Empty<RpgMapTravelAdvisoryReport>();
            HazardousRegionCount = hazardousRegionCount;
            StealthWindowRegionCount = stealthWindowRegionCount;
            SafestMapId = safestMapId;
            WorldBulletinZh = worldBulletinZh ?? string.Empty;
        }

        public IReadOnlyList<RpgMapTravelAdvisoryReport> RegionReports { get; }
        public int HazardousRegionCount { get; }
        public int StealthWindowRegionCount { get; }
        public RpgWorldMapId SafestMapId { get; }
        public string WorldBulletinZh { get; }
    }

    /// <summary>
    /// Computes deterministic travel risk ratings, next phase countdowns, campfire-rest
    /// recommendations, cross-region weather digests, and per-zone ambient micro-event
    /// active/cooldown window forecasts for all four world-map RPG maps.
    /// </summary>
    public static class RpgMapWeatherTravelAdvisoryService
    {
        public static RpgMapWorldWeatherDigest BuildWorldWeatherDigest(
            RpgMapWeatherAndTimeOfDayService atmosphere,
            float elapsedSeconds = 0f)
        {
            if (atmosphere == null)
            {
                throw new ArgumentNullException(nameof(atmosphere));
            }

            return BuildWorldWeatherDigest(
                (spec, _) => atmosphere.GetSnapshot(spec.MapId), elapsedSeconds);
        }

        internal static RpgMapWorldWeatherDigest BuildWorldWeatherDigest(
            IReadOnlyList<RpgMapAtmosphereSnapshot> snapshots,
            float elapsedSeconds,
            RpgMapTravelAdvisoryReport currentReport)
        {
            return BuildWorldWeatherDigest(
                (spec, index) => snapshots[index], elapsedSeconds, currentReport);
        }

        private static RpgMapWorldWeatherDigest BuildWorldWeatherDigest(
            Func<RpgExpandedMapSpec, int, RpgMapAtmosphereSnapshot> getSnapshot,
            float elapsedSeconds,
            RpgMapTravelAdvisoryReport? currentReport = null)
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            var reports = new List<RpgMapTravelAdvisoryReport>(specs.Count);
            int hazardousCount = 0;
            int stealthCount = 0;
            RpgWorldMapId safestMapId = specs.Count > 0 ? specs[0].MapId : RpgWorldMapId.EchoWell;
            int lowestRiskRank = int.MaxValue;
            var sb = new StringBuilder(192);
            sb.Append(CopyZh("map.weather.digest.header"));

            for (int i = 0; i < specs.Count; i++)
            {
                RpgExpandedMapSpec spec = specs[i];
                RpgMapTravelAdvisoryReport report = currentReport.HasValue &&
                    currentReport.Value.MapId == spec.MapId
                        ? currentReport.Value
                        : BuildAdvisory(getSnapshot(spec, i), elapsedSeconds);
                reports.Add(report);

                if (report.RiskLevel == RpgMapTravelRiskLevel.Hazardous)
                {
                    hazardousCount++;
                }
                else if (report.RiskLevel == RpgMapTravelRiskLevel.StealthAdvantage)
                {
                    stealthCount++;
                }

                int rank = (int)report.RiskLevel;
                if (rank < lowestRiskRank)
                {
                    lowestRiskRank = rank;
                    safestMapId = spec.MapId;
                }

                if (i > 0)
                {
                    sb.Append(CopyZh("map.weather.digest.separator"));
                }

                sb.Append(spec.DisplayNameZh).Append('(').Append(report.RiskLabelZh).Append(')');
            }

            return new RpgMapWorldWeatherDigest(
                reports,
                hazardousCount,
                stealthCount,
                safestMapId,
                sb.ToString());
        }

        public static RpgMapTravelAdvisoryReport BuildAdvisory(
            RpgMapAtmosphereSnapshot snapshot,
            float elapsedSeconds = 0f)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            RpgMapTravelRiskLevel risk = ClassifyRisk(snapshot);
            bool recommendRest = risk == RpgMapTravelRiskLevel.Hazardous ||
                (snapshot.Phase == RpgMapTimePhase.Night &&
                 (snapshot.Weather == RpgMapWeatherKind.GaleStorm ||
                  snapshot.Weather == RpgMapWeatherKind.AshHaze));

            ResolveNextPhase(snapshot.TimeOfDayMinutes, out RpgMapTimePhase nextPhase, out int minutesToNext);
            string nextPhaseName = RpgMapWeatherAndTimeOfDayService.GetPhaseDisplayName(nextPhase);
            string riskLabel = GetRiskLabelZh(risk);
            string advisory = BuildAdvisoryTextZh(snapshot, risk, recommendRest, nextPhaseName, minutesToNext);
            List<RpgMapAmbientWindowForecast> windows = ForecastAmbientWindows(snapshot.MapId, elapsedSeconds);

            return new RpgMapTravelAdvisoryReport(
                snapshot.MapId,
                risk,
                riskLabel,
                advisory,
                recommendRest,
                nextPhase,
                nextPhaseName,
                minutesToNext,
                windows);
        }

        public static RpgMapTravelRiskLevel ClassifyRisk(RpgMapAtmosphereSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return RpgMapTravelRiskLevel.Safe;
            }

            if (snapshot.Weather == RpgMapWeatherKind.GaleStorm ||
                snapshot.EncounterTensionMultiplier >= 1.25f)
            {
                return RpgMapTravelRiskLevel.Hazardous;
            }

            if (snapshot.Weather == RpgMapWeatherKind.AshHaze ||
                snapshot.Phase == RpgMapTimePhase.Night)
            {
                return RpgMapTravelRiskLevel.Caution;
            }

            if (snapshot.Weather == RpgMapWeatherKind.MistFog ||
                snapshot.PatrolDetectionMultiplier <= 0.85f)
            {
                return RpgMapTravelRiskLevel.StealthAdvantage;
            }

            return RpgMapTravelRiskLevel.Safe;
        }

        public static void ResolveNextPhase(
            float timeOfDayMinutes,
            out RpgMapTimePhase nextPhase,
            out int minutesUntilNext)
        {
            // Use the same half-open clock domain as the live atmosphere.
            float normalized = RpgMapWeatherAndTimeOfDayService.NormalizeMinutes(timeOfDayMinutes);

            if (normalized < 300f)
            {
                nextPhase = RpgMapTimePhase.Dawn;
                minutesUntilNext = Mathf.CeilToInt(300f - normalized);
            }
            else if (normalized < 480f)
            {
                nextPhase = RpgMapTimePhase.Day;
                minutesUntilNext = Mathf.CeilToInt(480f - normalized);
            }
            else if (normalized < 1020f)
            {
                nextPhase = RpgMapTimePhase.Dusk;
                minutesUntilNext = Mathf.CeilToInt(1020f - normalized);
            }
            else if (normalized < 1200f)
            {
                nextPhase = RpgMapTimePhase.Night;
                minutesUntilNext = Mathf.CeilToInt(1200f - normalized);
            }
            else
            {
                nextPhase = RpgMapTimePhase.Dawn;
                minutesUntilNext = Mathf.CeilToInt((1440f - normalized) + 300f);
            }
        }

        public static List<RpgMapAmbientWindowForecast> ForecastAmbientWindows(
            RpgWorldMapId mapId,
            float elapsedSeconds)
        {
            // Match the live ambient evaluator: an invalid clock does not
            // establish any active or upcoming window. Do not invent phase zero.
            if (!IsValidAmbientClock(elapsedSeconds))
                return new List<RpgMapAmbientWindowForecast>();

            IReadOnlyList<RpgAmbientMicroEventZoneDef> zones = RpgMapLivingWorldCatalog.GetAmbientZones(mapId);
            var list = new List<RpgMapAmbientWindowForecast>(zones.Count);

            for (int i = 0; i < zones.Count; i++)
            {
                RpgAmbientMicroEventZoneDef z = zones[i];
                float phase = z.CycleSeconds > 0f ? (elapsedSeconds % z.CycleSeconds) : 0f;
                bool active = phase < z.ActiveSeconds;
                float secondsUntilChange = active
                    ? Mathf.Max(0f, z.ActiveSeconds - phase)
                    : Mathf.Max(0f, z.CycleSeconds - phase);

                list.Add(new RpgMapAmbientWindowForecast(
                    z.Id,
                    z.Kind,
                    z.CaptionZh,
                    active,
                    secondsUntilChange));
            }

            return list;
        }

        public static bool IsValidAmbientClock(float elapsedSeconds) =>
            !float.IsNaN(elapsedSeconds) && !float.IsInfinity(elapsedSeconds) && elapsedSeconds >= 0f;

        // The report's *Zh fields are Chinese records; the HUD badge picks the
        // English copy itself. Read the zh-Hans table whatever the language.
        private static string CopyZh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        public static string GetRiskLabelZh(RpgMapTravelRiskLevel level)
        {
            switch (level)
            {
                case RpgMapTravelRiskLevel.Hazardous: return CopyZh("map.weather.risk.hazardous");
                case RpgMapTravelRiskLevel.Caution: return CopyZh("map.weather.risk.caution");
                case RpgMapTravelRiskLevel.StealthAdvantage: return CopyZh("map.weather.risk.stealth");
                case RpgMapTravelRiskLevel.Safe:
                default: return CopyZh("map.weather.risk.safe");
            }
        }

        private static string BuildAdvisoryTextZh(
            RpgMapAtmosphereSnapshot snapshot,
            RpgMapTravelRiskLevel risk,
            bool recommendRest,
            string nextPhaseName,
            int minutesToNext)
        {
            string key = recommendRest
                ? "map.weather.advisory.rest"
                : risk == RpgMapTravelRiskLevel.StealthAdvantage
                    ? "map.weather.advisory.stealth"
                    : risk == RpgMapTravelRiskLevel.Caution
                        ? "map.weather.advisory.caution"
                        : "map.weather.advisory.safe";
            return string.Format(CopyZh(key), GetRiskLabelZh(risk), snapshot.FormattedClock,
                snapshot.PhaseDisplayName, snapshot.WeatherDisplayName, nextPhaseName, minutesToNext);
        }
    }
}
