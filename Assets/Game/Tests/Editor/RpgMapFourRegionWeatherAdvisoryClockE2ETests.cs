using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionWeatherAdvisoryClockE2ETests
    {
        [Test]
        public void AllFourRegions_WeatherAdvisoryPhaseCountdownsMatchLiveClockAcrossAllBoundaries()
        {
            float[] before = { 299.99997f, 479.99997f, 1019.99994f, 1199.9999f };
            float[] at = { 300f, 480f, 1020f, 1200f };
            RpgMapTimePhase[] next =
            {
                RpgMapTimePhase.Dawn,
                RpgMapTimePhase.Day,
                RpgMapTimePhase.Dusk,
                RpgMapTimePhase.Night
            };

            int verifiedRegions = 0;
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                for (int i = 0; i < before.Length; i++)
                {
                    var clock = new RpgMapWeatherAndTimeOfDayService(initialMinutes: before[i]);
                    var report = RpgMapWeatherTravelAdvisoryService.BuildAdvisory(
                        clock.GetSnapshot(spec.MapId));

                    Assert.AreNotEqual(next[i], clock.CurrentPhase,
                        "Expected phase before boundary in " + spec.MapId);
                    Assert.AreEqual(next[i], report.NextPhase,
                        "Expected next phase countdown in " + spec.MapId);
                    Assert.AreEqual(1, report.MinutesUntilNextPhase,
                        "Expected 1 minute until boundary in " + spec.MapId);
                    Assert.IsFalse(string.IsNullOrEmpty(report.TacticalAdvisoryZh));

                    RpgMapWeatherTravelAdvisoryService.ResolveNextPhase(
                        at[i], out var following, out int minutes);
                    Assert.AreEqual(next[(i + 1) % next.Length], following);
                    Assert.Greater(minutes, 1);
                }

                verifiedRegions++;
            }

            Assert.AreEqual(4, verifiedRegions);

            // Negative wraparound and non-finite inputs normalize deterministically.
            RpgMapWeatherTravelAdvisoryService.ResolveNextPhase(-60f, out var wrapped, out int wrappedMinutes);
            Assert.AreEqual(RpgMapTimePhase.Dawn, wrapped);
            Assert.AreEqual(360, wrappedMinutes);

            RpgMapWeatherTravelAdvisoryService.ResolveNextPhase(float.NaN, out var nanPhase, out int nanMinutes);
            Assert.AreEqual(RpgMapTimePhase.Dawn, nanPhase);
            Assert.AreEqual(300, nanMinutes);

            RpgMapWeatherTravelAdvisoryService.ResolveNextPhase(
                float.PositiveInfinity, out var infPhase, out int infMinutes);
            Assert.AreEqual(RpgMapTimePhase.Dawn, infPhase);
            Assert.AreEqual(300, infMinutes);
        }
    }
}
