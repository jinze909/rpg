using NUnit.Framework;
using Rpg.Runtime;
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
        public void BakeryMineAndForgeEffectsDoNotConsumeAuthoredSmokeCapacity()
        {
            var host = new GameObject("Smoke capacity fixture");
            var bakeryFx = new GameObject("Bakery effect host");
            var mineFx = new GameObject("Mine effect host");
            var forgeFx = new GameObject("Forge effect host");
            var anvilSlamFx = new GameObject("Amber anvil slam effect host");
            var props = new GameObject("Authored smoke props");
            try
            {
                var overhaul = host.AddComponent<RpgLiveChimneyAndBrazierSmokePlumesOverhaul>();
                var bakery = bakeryFx.AddComponent<RpgLiveBakeryChimneySmokeOverhaul>();
                bakery.SetBakerySmokeActive(true, Vector3.zero);
                var mine = mineFx.AddComponent<RpgLiveMineCampBrazierEmberGlowOverhaul>();
                mine.ActivateBrazierGlow(Vector3.zero);
                var forge = forgeFx.AddComponent<RpgLiveForgeAnvilSparkShowerOverhaul>();
                forge.TriggerAnvilStrike(Vector3.zero);
                var anvilSlam = anvilSlamFx.AddComponent<RpgLiveCombatAmberAnvilSlamOverhaul>();
                anvilSlam.TriggerAnvilSlam(Vector3.zero);

                var bakeryRenderers = bakeryFx.GetComponentsInChildren<SpriteRenderer>(true);
                var mineRenderers = mineFx.GetComponentsInChildren<SpriteRenderer>(true);
                var forgeRenderers = forgeFx.GetComponentsInChildren<SpriteRenderer>(true);
                var anvilSlamRenderers = anvilSlamFx.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(RpgLiveBakeryChimneySmokeOverhaul.SmokeCloudCount, bakeryRenderers.Length);
                Assert.AreEqual(RpgLiveMineCampBrazierEmberGlowOverhaul.EmberSparkCount + 2, mineRenderers.Length);
                Assert.AreEqual(RpgLiveForgeAnvilSparkShowerOverhaul.SparkCount + 1, forgeRenderers.Length);
                Assert.AreEqual(RpgLiveCombatAmberAnvilSlamOverhaul.ForgeSparkCount + 2, anvilSlamRenderers.Length);
                foreach (var renderers in new[] { bakeryRenderers, mineRenderers, forgeRenderers })
                {
                    foreach (var renderer in renderers)
                    {
                        renderer.enabled = true;
                        Assert.IsTrue(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName(renderer.name));
                        Assert.IsFalse(overhaul.RegisterSmokeSource(renderer), renderer.name);
                    }
                }
                int anvilForgeKeywordHits = 0;
                foreach (var renderer in anvilSlamRenderers)
                {
                    renderer.enabled = true;
                    if (RpgLiveChimneyAndBrazierSmokePlumesOverhaul.MatchesSmokeSourceName(renderer.name))
                    {
                        anvilForgeKeywordHits++;
                    }
                    Assert.IsFalse(overhaul.RegisterSmokeSource(renderer), renderer.name);
                }
                Assert.AreEqual(RpgLiveCombatAmberAnvilSlamOverhaul.ForgeSparkCount + 1, anvilForgeKeywordHits,
                    "Exercise the real AnvilForgeFlash and AnvilForgeSpark_* names that match the forge keyword.");
                Assert.AreEqual(0, overhaul.ActiveEmitterCount);

                // Generated effects must leave the entire 16-slot budget to real props.
                for (int i = 0; i < 16; i++)
                {
                    var prop = new GameObject("Town_Chimney_" + i, typeof(SpriteRenderer));
                    prop.transform.SetParent(props.transform, false);
                    Assert.IsTrue(overhaul.RegisterSmokeSource(prop.GetComponent<SpriteRenderer>()));
                }
                Assert.AreEqual(16, overhaul.ActiveEmitterCount);
                var overflow = new GameObject("Town_Chimney_Overflow", typeof(SpriteRenderer));
                overflow.transform.SetParent(props.transform, false);
                Assert.IsFalse(overhaul.RegisterSmokeSource(overflow.GetComponent<SpriteRenderer>()));
                Assert.AreEqual(48, host.GetComponentsInChildren<SpriteRenderer>(true).Length);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(props);
                Object.DestroyImmediate(bakeryFx);
                Object.DestroyImmediate(mineFx);
                Object.DestroyImmediate(forgeFx);
                Object.DestroyImmediate(anvilSlamFx);
                RpgLiveChimneyAndBrazierSmokePlumesOverhaul.ReleaseCachedSprites();
                RpgLiveBakeryChimneySmokeOverhaul.ReleaseCachedSprites();
                RpgLiveMineCampBrazierEmberGlowOverhaul.ReleaseCachedSprites();
                RpgLiveForgeAnvilSparkShowerOverhaul.ReleaseCachedSprites();
                RpgLiveCombatAmberAnvilSlamOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ScannedSmokeSourceReleasesSlotWhenHiddenOrDestroyedEvenDuringCombat()
        {
            var host = new GameObject("Smoke lifecycle fixture");
            var prop = new GameObject("Town_Chimney_Lifecycle", typeof(SpriteRenderer));
            Sprite bottomPivotSprite = null;
            try
            {
                var overhaul = host.AddComponent<RpgLiveChimneyAndBrazierSmokePlumesOverhaul>();
                var renderer = prop.GetComponent<SpriteRenderer>();
                var texture = RpgLiveChimneyAndBrazierSmokePlumesOverhaul.GetOrCreateLargePuffSprite().texture;
                bottomPivotSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    Vector2.zero, 16f);
                renderer.sprite = bottomPivotSprite;
                prop.transform.localScale = new Vector3(4f, 4f, 1f);
                Assert.IsTrue(overhaul.RegisterSmokeSource(renderer));
                overhaul.AdvancePlumes(0.25f);
                Assert.AreEqual(1, overhaul.ActiveEmitterCount);
                Assert.AreEqual(3, host.GetComponentsInChildren<SpriteRenderer>(true).Length);
                AssertPuffsAboveVisibleProp(host, renderer);

                // A scanned emitter follows its current geometry, not the bounds
                // or transform offset captured at registration.
                prop.transform.position = new Vector3(3f, 5f, 0f);
                prop.transform.localScale = new Vector3(6f, 8f, 1f);
                overhaul.AdvancePlumes(0f);
                AssertPuffsAboveVisibleProp(host, renderer);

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
                if (bottomPivotSprite != null) Object.DestroyImmediate(bottomPivotSprite);
                RpgLiveChimneyAndBrazierSmokePlumesOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertPuffsAboveVisibleProp(GameObject host, SpriteRenderer source)
        {
            Bounds bounds = source.bounds;
            foreach (var puff in host.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Assert.IsTrue(puff.enabled);
                Assert.GreaterOrEqual(puff.transform.position.y, bounds.max.y - 0.032f,
                    "Smoke must start above the visible prop, allowing half a pixel of rounding.");
                Assert.GreaterOrEqual(puff.transform.position.x, bounds.center.x - 0.125f,
                    "The plume must originate at the visible center, not the sprite pivot.");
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
