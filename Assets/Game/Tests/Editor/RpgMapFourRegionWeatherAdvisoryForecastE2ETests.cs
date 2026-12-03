using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionWeatherAdvisoryForecastE2ETests
    {
        [Test]
        public void WeatherTravelAdvisoryService_AcrossAllFourRegions_ClassifiesClearFogAndStormWithConsistentPhaseCountdowns()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.That(specs.Count, Is.EqualTo(4));

            for (int i = 0; i < specs.Count; i++)
            {
                var mapId = specs[i].MapId;
                var clock = new RpgMapWeatherAndTimeOfDayService(initialMinutes: 600f, initialDay: 1);

                clock.SetWeather(mapId, RpgMapWeatherKind.Clear);
                var clear = RpgMapWeatherTravelAdvisoryService.BuildAdvisory(
                    clock.GetSnapshot(mapId), elapsedSeconds: 5f);
                Assert.That(clear.RiskLevel, Is.EqualTo(RpgMapTravelRiskLevel.Safe));
                Assert.IsFalse(clear.RecommendCampfireRest);
                Assert.That(clear.NextPhase, Is.EqualTo(RpgMapTimePhase.Dusk));
                Assert.That(clear.MinutesUntilNextPhase, Is.GreaterThan(0));
                Assert.That(clear.AmbientWindows.Count, Is.GreaterThan(0));

                clock.SetWeather(mapId, RpgMapWeatherKind.MistFog);
                var fog = RpgMapWeatherTravelAdvisoryService.BuildAdvisory(
                    clock.GetSnapshot(mapId), elapsedSeconds: 5f);
                Assert.That(fog.RiskLevel, Is.EqualTo(RpgMapTravelRiskLevel.StealthAdvantage));
                Assert.IsFalse(fog.RecommendCampfireRest);

                clock.SetWeather(mapId, RpgMapWeatherKind.GaleStorm);
                var storm = RpgMapWeatherTravelAdvisoryService.BuildAdvisory(
                    clock.GetSnapshot(mapId), elapsedSeconds: 5f);
                Assert.That(storm.RiskLevel, Is.EqualTo(RpgMapTravelRiskLevel.Hazardous));
                Assert.IsTrue(storm.RecommendCampfireRest);
                StringAssert.Contains("营火休整", storm.TacticalAdvisoryZh);
            }
        }

        [Test]
        public void WeatherTravelAdvisoryService_AcrossAllFourRegions_MatchesClockAtAllFourPhaseBoundariesAndWrapsNegativeMinutes()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            float[] before = { 299.99997f, 479.99997f, 1019.99994f, 1199.9999f };
            float[] at = { 300f, 480f, 1020f, 1200f };
            RpgMapTimePhase[] next =
            {
                RpgMapTimePhase.Dawn,
                RpgMapTimePhase.Day,
                RpgMapTimePhase.Dusk,
                RpgMapTimePhase.Night
            };

            for (int r = 0; r < specs.Count; r++)
            {
                var mapId = specs[r].MapId;
                for (int i = 0; i < before.Length; i++)
                {
                    var clock = new RpgMapWeatherAndTimeOfDayService(initialMinutes: before[i], initialDay: 1);
                    var report = RpgMapWeatherTravelAdvisoryService.BuildAdvisory(clock.GetSnapshot(mapId));
                    Assert.That(clock.CurrentPhase, Is.Not.EqualTo(next[i]));
                    Assert.That(report.NextPhase, Is.EqualTo(next[i]));
                    Assert.That(report.MinutesUntilNextPhase, Is.EqualTo(1));

                    RpgMapWeatherTravelAdvisoryService.ResolveNextPhase(at[i], out var following, out int minutes);
                    Assert.That(following, Is.EqualTo(next[(i + 1) % next.Length]));
                    Assert.That(minutes, Is.GreaterThan(1));
                }
            }

            RpgMapWeatherTravelAdvisoryService.ResolveNextPhase(-60f, out var wrapped, out int wrappedMinutes);
            Assert.That(wrapped, Is.EqualTo(RpgMapTimePhase.Dawn));
            Assert.That(wrappedMinutes, Is.EqualTo(360));

            RpgMapWeatherTravelAdvisoryService.ResolveNextPhase(float.NaN, out var nanPhase, out int nanMinutes);
            Assert.That(nanPhase, Is.EqualTo(RpgMapTimePhase.Dawn));
            Assert.That(nanMinutes, Is.EqualTo(300));
        }
    }
}
