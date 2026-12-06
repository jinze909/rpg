using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCoastalBreezePetalsAndLeavesOverhaulTests
    {
        [Test]
        public void ProceduralLeafAndPetalSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var leaf = RpgLiveCoastalBreezePetalsAndLeavesOverhaul.GetOrCreateLeafSprite();
                var petal = RpgLiveCoastalBreezePetalsAndLeavesOverhaul.GetOrCreatePetalSprite();

                Assert.IsNotNull(leaf);
                Assert.IsNotNull(petal);
                Assert.AreEqual(FilterMode.Point, leaf.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, petal.texture.filterMode);
                Assert.AreEqual(5, leaf.texture.width);
                Assert.AreEqual(4, leaf.texture.height);
                Assert.AreEqual(4, petal.texture.width);
                Assert.AreEqual(3, petal.texture.height);
            }
            finally
            {
                RpgLiveCoastalBreezePetalsAndLeavesOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceDrift_UpdatesPooledParticlesAndHidesWhenPaused()
        {
            var go = new GameObject("TestCoastalPetalsOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCoastalBreezePetalsAndLeavesOverhaul>();
                overhaul.EnsurePoolInitialized();
                Assert.AreEqual(10, overhaul.PooledParticleCount);

                overhaul.SetExplorationVisible(true);
                overhaul.AdvanceDrift(0.5f, Vector3.zero, 8f, 5f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(10, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.SetExplorationVisible(false);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCoastalBreezePetalsAndLeavesOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
