using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatVictoryAndLevelUpBannerOverhaulTests
    {
        [Test]
        public void ProceduralSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var crown = RpgLiveCombatVictoryAndLevelUpBannerOverhaul.GetOrCreateCrownSprite();
                var pillar = RpgLiveCombatVictoryAndLevelUpBannerOverhaul.GetOrCreatePillarSprite();
                var sparkle = RpgLiveCombatVictoryAndLevelUpBannerOverhaul.GetOrCreateSparkleSprite();

                Assert.IsNotNull(crown);
                Assert.IsNotNull(pillar);
                Assert.IsNotNull(sparkle);

                Assert.AreEqual(FilterMode.Point, crown.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, pillar.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, sparkle.texture.filterMode);

                Assert.AreEqual(15, crown.texture.width);
                Assert.AreEqual(11, crown.texture.height);
                Assert.AreEqual(10, pillar.texture.width);
                Assert.AreEqual(28, pillar.texture.height);
                Assert.AreEqual(5, sparkle.texture.width);
                Assert.AreEqual(5, sparkle.texture.height);
            }
            finally
            {
                RpgLiveCombatVictoryAndLevelUpBannerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerVictoryAndLevelUp_AnimatesAndCompletesCleanly()
        {
            var go = new GameObject("TestVictoryBannerOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatVictoryAndLevelUpBannerOverhaul>();
                Assert.IsFalse(overhaul.IsCelebrationActive);

                overhaul.TriggerVictoryCelebration(new Vector3(4f, 2f, 0f), 1.2f);
                Assert.IsTrue(overhaul.IsCelebrationActive);

                overhaul.AdvanceCelebration(0.5f);
                Assert.IsTrue(overhaul.IsCelebrationActive);
                Assert.Greater(overhaul.CelebrationElapsed, 0.4f);

                overhaul.AdvanceCelebration(0.8f);
                Assert.IsFalse(overhaul.IsCelebrationActive);

                overhaul.TriggerLevelUpBurst(new Vector3(-3f, 1f, 0f), 1.0f);
                Assert.IsTrue(overhaul.IsCelebrationActive);

                overhaul.AdvanceCelebration(1.1f);
                Assert.IsFalse(overhaul.IsCelebrationActive);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatVictoryAndLevelUpBannerOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
