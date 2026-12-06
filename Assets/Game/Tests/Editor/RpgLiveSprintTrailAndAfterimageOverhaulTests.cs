using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveSprintTrailAndAfterimageOverhaulTests
    {
        [Test]
        public void ProceduralTrailSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var wisp = RpgLiveSprintTrailAndAfterimageOverhaul.GetOrCreateWispSprite();
                var speck = RpgLiveSprintTrailAndAfterimageOverhaul.GetOrCreateSpeckSprite();

                Assert.IsNotNull(wisp);
                Assert.IsNotNull(speck);
                Assert.AreEqual(FilterMode.Point, wisp.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, speck.texture.filterMode);
                Assert.AreEqual(7, wisp.texture.width);
                Assert.AreEqual(3, wisp.texture.height);
                Assert.AreEqual(3, speck.texture.width);
                Assert.AreEqual(2, speck.texture.height);
            }
            finally
            {
                RpgLiveSprintTrailAndAfterimageOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void SpawnTrailWisp_AnimatesAndExpiresCleanly()
        {
            var go = new GameObject("TestSprintTrailOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveSprintTrailAndAfterimageOverhaul>();
                Assert.AreEqual(0, overhaul.ActiveParticleCount);

                overhaul.SpawnTrailWisp(new Vector3(3f, 2f, 0f), Vector2.right);
                overhaul.SpawnTrailWisp(new Vector3(3.6f, 2f, 0f), Vector2.right);
                Assert.AreEqual(2, overhaul.ActiveParticleCount);

                overhaul.AdvanceParticles(0.2f);
                Assert.AreEqual(2, overhaul.ActiveParticleCount);

                overhaul.AdvanceParticles(0.3f);
                Assert.AreEqual(0, overhaul.ActiveParticleCount);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveSprintTrailAndAfterimageOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
