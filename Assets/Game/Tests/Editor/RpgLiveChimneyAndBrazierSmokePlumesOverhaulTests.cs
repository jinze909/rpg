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
