using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatItemUseSparkleArcOverhaulTests
    {
        [Test]
        public void ProceduralItemSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var flask = RpgLiveCombatItemUseSparkleArcOverhaul.GetOrCreateFlaskSprite();
                var droplet = RpgLiveCombatItemUseSparkleArcOverhaul.GetOrCreateDropletSprite();

                Assert.IsNotNull(flask);
                Assert.IsNotNull(droplet);
                Assert.AreEqual(FilterMode.Point, flask.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, droplet.texture.filterMode);
                Assert.AreEqual(9, flask.texture.width);
                Assert.AreEqual(11, flask.texture.height);
                Assert.AreEqual(3, droplet.texture.width);
                Assert.AreEqual(3, droplet.texture.height);
            }
            finally
            {
                RpgLiveCombatItemUseSparkleArcOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerItemUseEffect_AnimatesAndCompletesCleanly()
        {
            var go = new GameObject("TestItemUseSparkleArcOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatItemUseSparkleArcOverhaul>();
                Assert.IsFalse(overhaul.IsItemEffectActive);

                overhaul.TriggerItemUseEffect(new Vector3(0.5f, 1.5f, 0f), RpgLiveCombatItemUseSparkleArcOverhaul.ItemVisualKind.SpiritElixir, 0.8f);
                Assert.IsTrue(overhaul.IsItemEffectActive);
                Assert.AreEqual(RpgLiveCombatItemUseSparkleArcOverhaul.ItemVisualKind.SpiritElixir, overhaul.ActiveKind);

                overhaul.AdvanceItemEffect(0.35f);
                Assert.IsTrue(overhaul.IsItemEffectActive);
                Assert.Greater(overhaul.ItemEffectElapsed, 0.3f);

                overhaul.AdvanceItemEffect(0.55f);
                Assert.IsFalse(overhaul.IsItemEffectActive);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatItemUseSparkleArcOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
