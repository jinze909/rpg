using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionItineraryMatrixE2ETests
    {
        [Test]
        public void AllFourRegions_ShortestAndSafestItinerariesAreReachableContiguousAndWeatherAware()
        {
            RpgWorldMapId[] regions =
            {
                RpgWorldMapId.Soundwell,
                RpgWorldMapId.RedSaltHarbor,
                RpgWorldMapId.WhitewaterCrossing,
                RpgWorldMapId.MineCamp
            };

            var clearAtmosphere = new RpgMapWeatherAndTimeOfDayService(initialMinutes: 600f);
            var stormAtmosphere = new RpgMapWeatherAndTimeOfDayService(initialMinutes: 600f);
            for (int r = 0; r < regions.Length; r++)
            {
                clearAtmosphere.SetWeather(regions[r], RpgMapWeatherKind.Clear);
                stormAtmosphere.SetWeather(regions[r], RpgMapWeatherKind.GaleStorm);
            }

            // Unknown endpoints fail closed against every valid region for both modes.
            var unknown = (RpgWorldMapId)255;
            for (int r = 0; r < regions.Length; r++)
            {
                foreach (bool safest in new[] { false, true })
                {
                    var fromUnknown = safest
                        ? RpgMapFastTravelItineraryService.PlanSafestItinerary(unknown, regions[r], clearAtmosphere)
                        : RpgMapFastTravelItineraryService.PlanShortestItinerary(unknown, regions[r], clearAtmosphere);
                    var toUnknown = safest
                        ? RpgMapFastTravelItineraryService.PlanSafestItinerary(regions[r], unknown, clearAtmosphere)
                        : RpgMapFastTravelItineraryService.PlanShortestItinerary(regions[r], unknown, clearAtmosphere);

                    Assert.IsFalse(fromUnknown.IsReachable);
                    Assert.IsFalse(toUnknown.IsReachable);
                    StringAssert.Contains("未找到有效区域路径", fromUnknown.SummaryZh);
                    StringAssert.Contains("未找到有效区域路径", toUnknown.SummaryZh);
                }
            }

            // All 16 ordered pairs across the 4 regions are reachable and contiguous.
            for (int i = 0; i < regions.Length; i++)
            {
                for (int j = 0; j < regions.Length; j++)
                {
                    RpgWorldMapId from = regions[i];
                    RpgWorldMapId to = regions[j];

                    var shortestClear = RpgMapFastTravelItineraryService.PlanShortestItinerary(from, to, clearAtmosphere);
                    var safestClear = RpgMapFastTravelItineraryService.PlanSafestItinerary(from, to, clearAtmosphere);
                    var shortestStorm = RpgMapFastTravelItineraryService.PlanShortestItinerary(from, to, stormAtmosphere);

                    Assert.IsTrue(shortestClear.IsReachable);
                    Assert.IsTrue(safestClear.IsReachable);
                    Assert.IsTrue(shortestStorm.IsReachable);
                    Assert.GreaterOrEqual(safestClear.TotalTravelMinutesInGame, shortestClear.TotalTravelMinutesInGame);

                    // Campfire stop is recommended on Hazardous risk or long journeys (>= 240 in-game minutes).
                    Assert.AreEqual(RpgMapTravelRiskLevel.Safe, shortestClear.HighestRiskLevel);
                    Assert.AreEqual(shortestClear.TotalTravelMinutesInGame >= 240, shortestClear.RecommendCampfireStop);
                    Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, shortestStorm.HighestRiskLevel);
                    Assert.IsTrue(shortestStorm.RecommendCampfireStop);

                    if (from == to)
                    {
                        Assert.AreEqual(0, shortestClear.HopCount);
                        Assert.AreEqual(0, shortestClear.TotalTravelMinutesInGame);
                        Assert.IsEmpty(shortestClear.Legs);
                        StringAssert.Contains("当前已在目的地", shortestClear.SummaryZh);
                    }
                    else
                    {
                        Assert.GreaterOrEqual(shortestClear.HopCount, 1);
                        Assert.AreEqual(shortestClear.HopCount, shortestClear.Legs.Count);
                        Assert.Greater(shortestClear.TotalTravelMinutesInGame, 0);
                        Assert.AreEqual(from, shortestClear.Legs[0].Route.FromMap);
                        for (int h = 0; h + 1 < shortestClear.Legs.Count; h++)
                        {
                            Assert.AreEqual(shortestClear.Legs[h].Route.ToMap, shortestClear.Legs[h + 1].Route.FromMap);
                        }
                        Assert.AreEqual(to, shortestClear.Legs[shortestClear.Legs.Count - 1].Route.ToMap);
                    }
                }
            }
        }
    }
}
