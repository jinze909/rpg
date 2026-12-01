using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionAtmosphereOverrideAndPersistenceE2ETests
    {
        [Test]
        public void AllFourRegions_AtmosphereNormalizesTinyNegativeMinutesBeforeMidnight()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                foreach (float minutes in new[] { -0.00001f, -float.Epsilon })
                {
                    var service = new RpgWorld500xWeatherAndTimeOfDayService(
                        initialMinutes: minutes, initialDay: 3, gameMinutesPerRealSecond: 1f);
                    var before = service.GetSnapshot(spec.MapId);
                    Assert.Greater(before.TimeOfDayMinutes, 1439f);
                    Assert.Less(before.TimeOfDayMinutes, 1440f);
                    Assert.AreEqual("23:59", before.FormattedClock);
                    Assert.AreEqual(RpgWorld500xTimePhase.Night, before.Phase);
                    Assert.AreEqual(3, before.DayCount);
                    RpgWorld500xWeatherTravelAdvisoryService.ResolveNextPhase(
                        minutes, out var next, out var remaining);
                    var report = RpgWorld500xWeatherTravelAdvisoryService.BuildAdvisory(before);
                    Assert.AreEqual(RpgWorld500xTimePhase.Dawn, next);
                    Assert.AreEqual(301, remaining);
                    Assert.AreEqual(next, report.NextPhase);
                    Assert.AreEqual(remaining, report.MinutesUntilNextPhase);

                    var saved = service.ExportPersistenceState();
                    var restored = new RpgWorld500xWeatherAndTimeOfDayService(gameMinutesPerRealSecond: 1f);
                    restored.ImportPersistenceState(saved);
                    CollectionAssert.AreEquivalent(saved, restored.ExportPersistenceState());

                    // Also accept legacy negative inputs without serializing an
                    // out-of-range time or advancing the saved day.
                    saved[RpgWorld500xWeatherAndTimeOfDayService.TimeMinutesKey] =
                        minutes.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                    restored.ImportPersistenceState(saved);
                    Assert.AreEqual(before.TimeOfDayMinutes, restored.TimeOfDayMinutes);
                    Assert.AreEqual(3, restored.DayCount);

                    var after = service.AdvanceRealSeconds(1f, spec.MapId);
                    restored.AdvanceRealSeconds(1f, spec.MapId);
                    Assert.AreEqual(4, after.DayCount);
                    Assert.Greater(after.TimeOfDayMinutes, 0f);
                    Assert.Less(after.TimeOfDayMinutes, 1f);
                    CollectionAssert.AreEquivalent(service.ExportPersistenceState(), restored.ExportPersistenceState());
                }
                Assert.AreEqual("00:00", RpgWorld500xWeatherAndTimeOfDayService.FormatClock(1440f));
            }
        }

        [Test]
        public void FourRegion_WeatherAndTimeOfDayService_RejectsUndefinedOverridesAndPreservesForecastParity()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            for (int r = 0; r < specs.Count; r++)
            {
                RpgWorldMapId region = specs[r].MapId;
                var service = new RpgWorld500xWeatherAndTimeOfDayService(
                    initialMinutes: 600f + (r * 45f),
                    initialDay: 2,
                    gameMinutesPerRealSecond: 1f);

                service.SetWeather(region, RpgWorld500xWeatherKind.GaleStorm);
                RpgWorld500xAtmosphereSnapshot before = service.GetSnapshot(region);
                Dictionary<string, string> saved = service.ExportPersistenceState();

                // Undefined weather and map IDs must not mutate live forecast or persistence state.
                service.SetWeather(region, (RpgWorld500xWeatherKind)999);
                service.SetWeather((RpgWorldMapId)255, RpgWorld500xWeatherKind.AshHaze);

                RpgWorld500xAtmosphereSnapshot after = service.GetSnapshot(region);
                Assert.AreEqual(before.Weather, after.Weather);
                Assert.AreEqual(before.WeatherDisplayName, after.WeatherDisplayName);
                Assert.AreEqual(before.MovementSpeedMultiplier, after.MovementSpeedMultiplier, 0.0001f);
                Assert.AreEqual(before.EncounterTensionMultiplier, after.EncounterTensionMultiplier, 0.0001f);
                Assert.AreEqual(RpgWorld500xWeatherKind.Clear, service.GetWeather((RpgWorldMapId)255));
                CollectionAssert.AreEquivalent(saved, service.ExportPersistenceState());

                // Restored instance advances along the exact same forecast schedule.
                var restored = new RpgWorld500xWeatherAndTimeOfDayService(gameMinutesPerRealSecond: 1f);
                restored.ImportPersistenceState(saved);
                Assert.AreEqual(before.Weather, restored.GetSnapshot(region).Weather);
                Assert.AreEqual(
                    restored.AdvanceRealSeconds(180f, region).Weather,
                    service.AdvanceRealSeconds(180f, region).Weather);

                service.SetWeather(region, RpgWorld500xWeatherKind.Clear);
                Assert.AreEqual(RpgWorld500xWeatherKind.Clear, service.GetWeather(region));
            }
        }

        [Test]
        public void AllFourRegions_InvalidAtmosphereRegionCannotAdvanceClockOrRestAndValidCallsRecover()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            foreach (var spec in specs)
            {
                var service = new RpgWorld500xWeatherAndTimeOfDayService(
                    initialMinutes: 1380f, initialDay: 3, gameMinutesPerRealSecond: 1f);
                foreach (var map in specs)
                    service.SetWeather(map.MapId, RpgWorld500xWeatherKind.GaleStorm);
                var before = service.ExportPersistenceState();

                foreach (var invalid in new[] { (RpgWorldMapId)0, (RpgWorldMapId)255 })
                {
                    service.AdvanceRealSeconds(180f, invalid);
                    CollectionAssert.AreEquivalent(before, service.ExportPersistenceState());
                    service.RestAtCampfire(invalid);
                    CollectionAssert.AreEquivalent(before, service.ExportPersistenceState());
                    Assert.AreEqual(3, service.DayCount);
                    Assert.AreEqual(1380f, service.TimeOfDayMinutes, 0.001f);
                    foreach (var map in specs)
                        Assert.AreEqual(RpgWorld500xWeatherKind.GaleStorm, service.GetWeather(map.MapId));
                }

                // Invalid requests must also leave automatic weather scheduling
                // unchanged. Compare against a fresh service loaded from the preimage.
                var control = new RpgWorld500xWeatherAndTimeOfDayService(gameMinutesPerRealSecond: 1f);
                control.ImportPersistenceState(before);
                service.AdvanceRealSeconds(180f, spec.MapId);
                control.AdvanceRealSeconds(180f, spec.MapId);
                Assert.AreEqual(4, service.DayCount);
                Assert.AreEqual(120f, service.TimeOfDayMinutes, 0.001f);
                CollectionAssert.AreEquivalent(control.ExportPersistenceState(), service.ExportPersistenceState());

                service.SetWeather(spec.MapId, RpgWorld500xWeatherKind.GaleStorm);
                control.SetWeather(spec.MapId, RpgWorld500xWeatherKind.GaleStorm);
                var rested = service.RestAtCampfire(spec.MapId);
                control.RestAtCampfire(spec.MapId);
                Assert.AreEqual(4, service.DayCount);
                Assert.AreEqual(RpgWorld500xWeatherAndTimeOfDayService.DefaultDawnMinutes,
                    service.TimeOfDayMinutes, 0.001f);
                Assert.AreNotEqual(RpgWorld500xWeatherKind.GaleStorm, rested.Weather);
                CollectionAssert.AreEquivalent(control.ExportPersistenceState(), service.ExportPersistenceState());
            }
        }

        [Test]
        public void FourRegion_WeatherAndTimeOfDayService_RestAtCampfireCalmsStormsAndPersistsAcrossAllFourRegions()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            for (int r = 0; r < specs.Count; r++)
            {
                RpgWorldMapId region = specs[r].MapId;
                var service = new RpgWorld500xWeatherAndTimeOfDayService(
                    initialMinutes: 1320f,
                    initialDay: 1,
                    gameMinutesPerRealSecond: 1f);

                service.SetWeather(region, RpgWorld500xWeatherKind.GaleStorm);
                Assert.AreEqual(RpgWorld500xWeatherKind.GaleStorm, service.GetWeather(region));

                RpgWorld500xAtmosphereSnapshot afterRest = service.RestAtCampfire(region);
                Assert.AreNotEqual(RpgWorld500xWeatherKind.GaleStorm, afterRest.Weather);
                Assert.IsFalse(string.IsNullOrEmpty(afterRest.FormattedClock));
                Assert.IsFalse(string.IsNullOrEmpty(afterRest.PhaseDisplayName));
                Assert.IsFalse(string.IsNullOrEmpty(afterRest.WeatherDisplayName));

                Dictionary<string, string> persisted = service.ExportPersistenceState();
                var reloaded = new RpgWorld500xWeatherAndTimeOfDayService(gameMinutesPerRealSecond: 1f);
                reloaded.ImportPersistenceState(persisted);
                RpgWorld500xAtmosphereSnapshot reloadedSnap = reloaded.GetSnapshot(region);
                Assert.AreEqual(afterRest.Weather, reloadedSnap.Weather);
                Assert.AreEqual(afterRest.FormattedClock, reloadedSnap.FormattedClock);
            }
        }
    }
}
