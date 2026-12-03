using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWeatherTravelAdvisoryTests
    {
        [Test]
        public void BuildAdvisory_ClassifiesClearFogAndGaleStormWithAccuratePhaseCountdowns()
        {
            var svc = new RpgMapWeatherAndTimeOfDayService(initialMinutes: 600f, initialDay: 1);

            // Clear Day (10:00 -> 420 minutes until Dusk at 17:00)
            svc.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
            RpgMapTravelAdvisoryReport safe =
                RpgMapWeatherTravelAdvisoryService.BuildAdvisory(svc.GetSnapshot(RpgWorldMapId.Soundwell), elapsedSeconds: 5f);
            Assert.AreEqual(RpgMapTravelRiskLevel.Safe, safe.RiskLevel);
            Assert.IsFalse(safe.RecommendCampfireRest);
            Assert.AreEqual(RpgMapTimePhase.Dusk, safe.NextPhase);
            Assert.AreEqual(420, safe.MinutesUntilNextPhase);
            Assert.AreEqual(3, safe.AmbientWindows.Count);

            // MistFog Day -> StealthAdvantage
            svc.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.MistFog);
            RpgMapTravelAdvisoryReport stealth =
                RpgMapWeatherTravelAdvisoryService.BuildAdvisory(svc.GetSnapshot(RpgWorldMapId.WhitewaterCrossing), elapsedSeconds: 5f);
            Assert.AreEqual(RpgMapTravelRiskLevel.StealthAdvantage, stealth.RiskLevel);
            Assert.IsFalse(stealth.RecommendCampfireRest);
            Assert.IsTrue(stealth.TacticalAdvisoryZh.Contains("潜行"));

            // GaleStorm Night -> Hazardous + RecommendCampfireRest
            var nightSvc = new RpgMapWeatherAndTimeOfDayService(initialMinutes: 1380f, initialDay: 2);
            nightSvc.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);
            RpgMapTravelAdvisoryReport hazard =
                RpgMapWeatherTravelAdvisoryService.BuildAdvisory(nightSvc.GetSnapshot(RpgWorldMapId.RedSaltHarbor), elapsedSeconds: 20f);
            Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, hazard.RiskLevel);
            Assert.IsTrue(hazard.RecommendCampfireRest);
            Assert.AreEqual(RpgMapTimePhase.Dawn, hazard.NextPhase);
            Assert.AreEqual(360, hazard.MinutesUntilNextPhase); // 60 min to midnight + 300 min to 05:00 Dawn
            Assert.IsTrue(hazard.TacticalAdvisoryZh.Contains("营火休整"));
        }

        [Test]
        public void NextPhaseCountdownMatchesLiveClockImmediatelyBeforeAndAtBoundaries()
        {
            float[] before = { 299.99997f, 479.99997f, 1019.99994f, 1199.9999f };
            float[] at = { 300f, 480f, 1020f, 1200f };
            RpgMapTimePhase[] next =
            {
                RpgMapTimePhase.Dawn, RpgMapTimePhase.Day,
                RpgMapTimePhase.Dusk, RpgMapTimePhase.Night
            };
            for (int i = 0; i < before.Length; i++)
            {
                var clock = new RpgMapWeatherAndTimeOfDayService(initialMinutes: before[i]);
                var report = RpgMapWeatherTravelAdvisoryService.BuildAdvisory(
                    clock.GetSnapshot(RpgWorldMapId.Soundwell));
                Assert.AreNotEqual(next[i], clock.CurrentPhase);
                Assert.AreEqual(next[i], report.NextPhase);
                Assert.AreEqual(1, report.MinutesUntilNextPhase);

                RpgMapWeatherTravelAdvisoryService.ResolveNextPhase(at[i], out var following, out int minutes);
                Assert.AreEqual(next[(i + 1) % next.Length], following);
                Assert.Greater(minutes, 1);
            }

            RpgMapWeatherTravelAdvisoryService.ResolveNextPhase(-60f, out var wrapped, out int wrappedMinutes);
            Assert.AreEqual(RpgMapTimePhase.Dawn, wrapped);
            Assert.AreEqual(360, wrappedMinutes);
        }

        [Test]
        public void ForecastAmbientWindows_TracksActiveAndCooldownSecondsDeterministically()
        {
            // Whitewater pontoon FogGust: cycle=38s, active=12s.
            var activeList = RpgMapWeatherTravelAdvisoryService.ForecastAmbientWindows(
                RpgWorldMapId.WhitewaterCrossing, elapsedSeconds: 5f);
            Assert.AreEqual(3, activeList.Count);
            Assert.IsTrue(activeList[0].IsCurrentlyActive);
            Assert.AreEqual(7f, activeList[0].SecondsUntilNextChange, 0.01f);

            var cooldownList = RpgMapWeatherTravelAdvisoryService.ForecastAmbientWindows(
                RpgWorldMapId.WhitewaterCrossing, elapsedSeconds: 20f);
            Assert.IsFalse(cooldownList[0].IsCurrentlyActive);
            Assert.AreEqual(18f, cooldownList[0].SecondsUntilNextChange, 0.01f);
        }

        [Test]
        public void BuildWorldWeatherDigest_SummarizesAllFourRegionsCountsHazardsAndIdentifiesSafestMap()
        {
            var svc = new RpgMapWeatherAndTimeOfDayService(initialMinutes: 600f, initialDay: 1);
            svc.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.GaleStorm);
            svc.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.AshHaze);
            svc.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.MistFog);
            svc.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.Clear);

            RpgMapWorldWeatherDigest digest =
                RpgMapWeatherTravelAdvisoryService.BuildWorldWeatherDigest(svc, elapsedSeconds: 5f);
            Assert.AreEqual(4, digest.RegionReports.Count);
            Assert.AreEqual(1, digest.HazardousRegionCount);
            Assert.AreEqual(1, digest.StealthWindowRegionCount);
            Assert.AreEqual(RpgWorldMapId.MineCamp, digest.SafestMapId);
            Assert.IsTrue(digest.WorldBulletinZh.Contains("【四境气象速报】"));
            Assert.IsTrue(digest.WorldBulletinZh.Contains("高危预警"));
            Assert.IsTrue(digest.WorldBulletinZh.Contains("潜行良机"));
            Assert.IsTrue(digest.WorldBulletinZh.Contains("行路平稳"));
        }
    }
}
