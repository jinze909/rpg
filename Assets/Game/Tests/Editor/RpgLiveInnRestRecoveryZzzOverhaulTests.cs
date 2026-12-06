using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveInnRestRecoveryZzzOverhaulTests
    {
        [Test]
        public void ProceduralRestSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var zGlyph = RpgLiveInnRestRecoveryZzzOverhaul.GetOrCreateZGlyphSprite();
                var mote = RpgLiveInnRestRecoveryZzzOverhaul.GetOrCreateMoteSprite();

                Assert.IsNotNull(zGlyph);
                Assert.IsNotNull(mote);
                Assert.AreEqual(FilterMode.Point, zGlyph.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, mote.texture.filterMode);
                Assert.AreEqual(7, zGlyph.texture.width);
                Assert.AreEqual(7, zGlyph.texture.height);
                Assert.AreEqual(5, mote.texture.width);
                Assert.AreEqual(5, mote.texture.height);
            }
            finally
            {
                RpgLiveInnRestRecoveryZzzOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerRestRecovery_AnimatesAndCompletesCleanly()
        {
            var go = new GameObject("TestInnRestOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveInnRestRecoveryZzzOverhaul>();
                Assert.IsFalse(overhaul.IsRestEffectActive);

                overhaul.TriggerRestRecovery(new Vector3(0f, 1f, 0f), 1.2f);
                Assert.IsTrue(overhaul.IsRestEffectActive);

                overhaul.AdvanceRestRecovery(0.5f);
                Assert.IsTrue(overhaul.IsRestEffectActive);
                Assert.Greater(overhaul.RestElapsed, 0.45f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(7, renderers.Length);

                overhaul.AdvanceRestRecovery(0.8f);
                Assert.IsFalse(overhaul.IsRestEffectActive);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveInnRestRecoveryZzzOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
