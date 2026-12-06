using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCoastalSunlightShaftsAndDustMotesOverhaulTests
    {
        [Test]
        public void ProceduralSunShaftAndMoteSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var shaft = RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul.GetOrCreateShaftSprite();
                var mote = RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul.GetOrCreateMoteSprite();

                Assert.IsNotNull(shaft);
                Assert.IsNotNull(mote);
                Assert.AreEqual(FilterMode.Point, shaft.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, mote.texture.filterMode);
                Assert.AreEqual(12, shaft.texture.width);
                Assert.AreEqual(28, shaft.texture.height);
                Assert.AreEqual(3, mote.texture.width);
                Assert.AreEqual(3, mote.texture.height);
            }
            finally
            {
                RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceAtmosphere_RendersShaftsAndMotesAndHidesWhenPaused()
        {
            var go = new GameObject("TestSunShaftsOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul>();
                overhaul.EnsurePoolInitialized();
                Assert.AreEqual(3, overhaul.PooledShaftCount);
                Assert.AreEqual(6, overhaul.PooledMoteCount);

                overhaul.SetExplorationVisible(true);
                overhaul.AdvanceAtmosphere(0.5f, Vector3.zero, 8f, 5f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(9, renderers.Length);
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
                RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
