using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatRevivePhoenixHaloOverhaulTests
    {
        [Test]
        public void ProceduralReviveSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var halo = RpgLiveCombatRevivePhoenixHaloOverhaul.GetOrCreateHaloSprite();
                var feather = RpgLiveCombatRevivePhoenixHaloOverhaul.GetOrCreateFeatherSprite();
                var ember = RpgLiveCombatRevivePhoenixHaloOverhaul.GetOrCreateEmberSprite();

                Assert.IsNotNull(halo);
                Assert.IsNotNull(feather);
                Assert.IsNotNull(ember);

                Assert.AreEqual(FilterMode.Point, halo.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, feather.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, ember.texture.filterMode);

                Assert.AreEqual(15, halo.texture.width);
                Assert.AreEqual(9, halo.texture.height);
                Assert.AreEqual(9, feather.texture.width);
                Assert.AreEqual(13, feather.texture.height);
                Assert.AreEqual(3, ember.texture.width);
                Assert.AreEqual(3, ember.texture.height);
            }
            finally
            {
                RpgLiveCombatRevivePhoenixHaloOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerReviveHalo_AnimatesAndCompletesCleanly()
        {
            var go = new GameObject("TestRevivePhoenixHaloOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatRevivePhoenixHaloOverhaul>();
                Assert.IsFalse(overhaul.IsReviveActive);

                overhaul.TriggerReviveHalo(new Vector3(-1f, 0.5f, 0f), 1.0f);
                Assert.IsTrue(overhaul.IsReviveActive);

                overhaul.AdvanceRevive(0.4f);
                Assert.IsTrue(overhaul.IsReviveActive);
                Assert.Greater(overhaul.ReviveElapsed, 0.35f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(8, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.AdvanceRevive(0.7f);
                Assert.IsFalse(overhaul.IsReviveActive);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatRevivePhoenixHaloOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
