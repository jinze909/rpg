using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionFogAndSavePersistenceE2ETests
    {
        [Test]
        public void FourRegionTraversal_PersistsDistrictFogWeatherAndEconomyAcrossSaveReloadWithZeroLeak()
        {
            // Warm up one-time runtime caches before steady-state leak baseline.
            using (var warmup = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.EchoWell,
                overrideTileSlices: new Sprite[] { null }))
            {
                warmup.Driver.TickFrame(Vector2.right, 0.1f);
            }

            int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

            string savedJson;
            int echoWellChunksBefore;
            int mineCampChunksBefore;

            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.EchoWell,
                overrideTileSlices: new Sprite[] { null }))
            {
                var facade = boot.Driver.Facade;
                facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);
                facade.Atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.AshHaze);

                boot.Driver.TickFrame(Vector2.right, 0.25f);
                echoWellChunksBefore = facade.DistrictTracker.VisitedChunkCount;
                Assert.Greater(echoWellChunksBefore, 0);

                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                boot.Driver.TickFrame(Vector2.right, 0.25f);
                Assert.Greater(boot.Driver.Facade.DistrictTracker.VisitedChunkCount, 0);

                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.WhitewaterCrossing));
                boot.Driver.TickFrame(Vector2.right, 0.25f);
                Assert.Greater(boot.Driver.Facade.DistrictTracker.VisitedChunkCount, 0);

                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.MineCamp));
                boot.Driver.TickFrame(Vector2.right, 0.25f);
                mineCampChunksBefore = boot.Driver.Facade.DistrictTracker.VisitedChunkCount;
                Assert.Greater(mineCampChunksBefore, 0);

                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(175);
                savedJson = boot.ExportSaveJson();
                Assert.IsTrue(
                    RpgMapSaveSnapshotSerializer.TryDeserialize(savedJson, out _, out string deserErr),
                    deserErr);
            }

            using (var restored = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.EchoWell,
                overrideTileSlices: new Sprite[] { null }))
            {
                Assert.IsTrue(restored.TryImportSaveJson(savedJson, out string importErr), importErr);
                var facade = restored.Driver.Facade;
                Assert.AreEqual(RpgWorldMapId.MineCamp, facade.CurrentMapId);
                Assert.AreEqual(175, facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(RpgMapWeatherKind.GaleStorm, facade.Atmosphere.GetWeather(RpgWorldMapId.RedSaltHarbor));
                Assert.AreEqual(RpgMapWeatherKind.AshHaze, facade.Atmosphere.GetWeather(RpgWorldMapId.MineCamp));
                Assert.GreaterOrEqual(facade.DistrictTracker.VisitedChunkCount, mineCampChunksBefore);

                Assert.IsTrue(restored.SwitchMap(RpgWorldMapId.EchoWell));
                Assert.GreaterOrEqual(restored.Driver.Facade.DistrictTracker.VisitedChunkCount, echoWellChunksBefore);
            }

            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
        }
    }
}
