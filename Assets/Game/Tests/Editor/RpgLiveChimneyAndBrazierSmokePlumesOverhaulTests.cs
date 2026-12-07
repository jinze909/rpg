using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveChimneyAndBrazierSmokePlumesOverhaulTests
    {
        [Test]
        public void ProceduralSmokeSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var large = RpgLiveChimneyAndBrazierSmokePlumesOverhaul.GetOrCreateLargePuffSprite();
                var small = RpgLiveChimneyAndBrazierSmokePlumesOverhaul.GetOrCreateSmallPuffSprite();

                Assert.IsNotNull(large);
                Assert.IsNotNull(small);
                Assert.AreEqual(FilterMode.Point, large.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, small.texture.filterMode);
                Assert.AreEqual(9, large.texture.width);
                Assert.AreEqual(7, large.texture.height);
                Assert.AreEqual(7, small.texture.width);
                Assert.AreEqual(5, small.texture.height);
            }
            finally
            {
                RpgLiveChimneyAndBrazierSmokePlumesOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void MatchesSmokeSourceName_FiltersExpectedProps()
        {
            Assert.IsTrue(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName("Harbor_Chimney_01"));
            Assert.IsTrue(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName("pier_brazier_east"));
            Assert.IsTrue(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName("InnHearthStone"));
            Assert.IsTrue(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName("VillageSmithyRoof"));

            Assert.IsFalse(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName("grass_tile_04"));
            Assert.IsFalse(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName("PlayerHero"));
            Assert.IsFalse(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName(""));
        }

        [Test]
        public void AuthoredWhitewaterBraziersOnlyRegisterTheirSolidPropsForSmoke()
        {
            var stage = new GameObject("Whitewater smoke source fixture");
            WhitewaterCrossingWorld world = null;
            try
            {
                world = WhitewaterCrossingWorld.Attach(stage.transform, null);
                Assert.IsNotNull(world, "The real prologue stage must load.");
                int bodies = 0;
                int overlays = 0;
                foreach (var renderer in world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    string objectName = renderer.gameObject.name;
                    if (objectName == "Whitewater prop brazier")
                    {
                        bodies++;
                        Assert.IsTrue(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName(objectName));
                    }
                    else if (objectName == "Whitewater brazier flame")
                    {
                        overlays++;
                        Assert.IsFalse(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName(objectName),
                            "The flame overlay must not consume another emitter for the same brazier.");
                    }
                }

                Assert.Greater(bodies, 0, "Use actual authored braziers, not fabricated names.");
                Assert.Greater(overlays, 0, "The real detachable flame overlays must be inspected.");
            }
            finally
            {
                world?.Dispose();
                Object.DestroyImmediate(stage);
            }
        }

        [Test]
        public void GeneratedFireEffectRenderersCannotConsumeSmokeEmitterSlots()
        {
            var hearth = new GameObject("OldGuard_Campfire", typeof(SpriteRenderer));
            var campfireFx = new GameObject("Campfire effect host");
            var tavernFx = new GameObject("Tavern effect host");
            try
            {
                var source = hearth.GetComponent<SpriteRenderer>();
                Assert.IsTrue(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.IsSmokeSourceRenderer(source));
                Assert.IsTrue(RpgLiveCampfireEmbersAndHearthGlowOverhaul.AttachEmberPool(
                    hearth.transform, new Bounds(Vector3.zero, Vector3.one), emberCount: 3));

                var campfire = campfireFx.AddComponent<RpgLiveCampfireEmberSmokeOverhaul>();
                campfire.SetCampfireActive(true, Vector3.zero);
                var tavern = tavernFx.AddComponent<RpgLiveTavernHearthFireflyMoteOverhaul>();
                tavern.SetHearthGlowActive(true, Vector3.zero);

                var pool = hearth.transform.Find(RpgLiveCampfireEmbersAndHearthGlowOverhaul.EmberContainerName);
                foreach (var root in new[] { pool, campfireFx.transform, tavernFx.transform })
                {
                    var generated = root.GetComponentsInChildren<SpriteRenderer>(true);
                    Assert.Greater(generated.Length, 0);
                    foreach (var renderer in generated)
                    {
                        Assert.IsTrue(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName(renderer.name),
                            "Exercise the real generated names which would otherwise match the scanner.");
                        // The source filter must reject even currently visible particles.
                        renderer.enabled = true;
                        Assert.IsFalse(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.IsSmokeSourceRenderer(renderer),
                            renderer.name + " is presentation, not a second smoke source.");
                    }
                }

                Assert.IsTrue(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.IsSmokeSourceRenderer(source),
                    "Do not suppress the authored hearth itself.");
                source.enabled = false;
                Assert.IsFalse(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.IsSmokeSourceRenderer(source));
            }
            finally
            {
                Object.DestroyImmediate(hearth);
                Object.DestroyImmediate(campfireFx);
                Object.DestroyImmediate(tavernFx);
                RpgLiveCampfireEmbersAndHearthGlowOverhaul.ReleaseCachedSprites();
                RpgLiveCampfireEmberSmokeOverhaul.ReleaseCachedSprites();
                RpgLiveTavernHearthFireflyMoteOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ScannedSmokeSourceReleasesSlotWhenHiddenOrDestroyedEvenDuringCombat()
        {
            var host = new GameObject("Smoke lifecycle fixture");
            var prop = new GameObject("Town_Chimney_Lifecycle", typeof(SpriteRenderer));
            try
            {
                var overhaul = host.AddComponent<RpgLiveChimneyAndBrazierSmokePlumesOverhaul>();
                var renderer = prop.GetComponent<SpriteRenderer>();
                Assert.IsTrue(overhaul.RegisterSmokeSource(renderer));
                overhaul.AdvancePlumes(0.25f);
                Assert.AreEqual(1, overhaul.ActiveEmitterCount);
                Assert.AreEqual(3, host.GetComponentsInChildren<SpriteRenderer>(true).Length);

                renderer.enabled = false;
                overhaul.AdvancePlumes(0f);
                Assert.AreEqual(0, overhaul.ActiveEmitterCount);
                Assert.AreEqual(0, host.GetComponentsInChildren<SpriteRenderer>(true).Length);
                Assert.IsFalse(overhaul.RegisterSmokeSource(renderer));

                renderer.enabled = true;
                Assert.IsTrue(overhaul.RegisterSmokeSource(renderer), "A restored prop must be eligible again.");
                Assert.IsFalse(overhaul.RegisterSmokeSource(renderer), "Do not duplicate the restored source.");
                prop.SetActive(false);
                overhaul.AdvancePlumes(0f);
                Assert.AreEqual(0, overhaul.ActiveEmitterCount);
                prop.SetActive(true);
                Assert.IsTrue(overhaul.RegisterSmokeSource(renderer));

                overhaul.SetCombatPaused(true);
                Object.DestroyImmediate(renderer);
                overhaul.AdvancePlumes(0f);
                Assert.AreEqual(0, overhaul.ActiveEmitterCount, "A destroyed renderer must release its slot even during combat.");
                Assert.AreEqual(0, host.GetComponentsInChildren<SpriteRenderer>(true).Length);
                renderer = prop.AddComponent<SpriteRenderer>();
                Assert.IsTrue(overhaul.RegisterSmokeSource(renderer), "The original transform must not remain in the deduplication set.");
                Object.DestroyImmediate(prop);
                overhaul.AdvancePlumes(0f);
                Assert.AreEqual(0, overhaul.ActiveEmitterCount);
                Assert.AreEqual(0, host.GetComponentsInChildren<SpriteRenderer>(true).Length);
            }
            finally
            {
                if (prop != null) Object.DestroyImmediate(prop);
                Object.DestroyImmediate(host);
                RpgLiveChimneyAndBrazierSmokePlumesOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void RegisterEmitter_AnimatesPuffsAndPausesDuringCombat()
        {
            var hostGo = new GameObject("TestSmokePlumesOverhaul");
            var chimneyGo = new GameObject("Town_Chimney_01");
            try
            {
                chimneyGo.transform.position = new Vector3(2f, 3f, 0f);
                var overhaul = hostGo.AddComponent<RpgLiveChimneyAndBrazierSmokePlumesOverhaul>();

                Assert.IsTrue(overhaul.RegisterEmitter(chimneyGo.transform, new Vector3(0f, 0.5f, 0f)));
                Assert.IsFalse(overhaul.RegisterEmitter(chimneyGo.transform, new Vector3(0f, 0.5f, 0f)));
                Assert.AreEqual(1, overhaul.ActiveEmitterCount);

                overhaul.AdvancePlumes(0.5f);
                var renderers = hostGo.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(3, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                    Assert.GreaterOrEqual(renderers[i].transform.position.y, 3.4f);
                }

                overhaul.SetCombatPaused(true);
                overhaul.AdvancePlumes(0.2f);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(chimneyGo);
                Object.DestroyImmediate(hostGo);
                RpgLiveChimneyAndBrazierSmokePlumesOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
