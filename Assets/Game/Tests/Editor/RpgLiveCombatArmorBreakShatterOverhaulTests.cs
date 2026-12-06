using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatArmorBreakShatterOverhaulTests
    {
        [Test]
        public void ProceduralArmorBreakSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var left = RpgLiveCombatArmorBreakShatterOverhaul.GetOrCreateLeftHalfSprite();
                var right = RpgLiveCombatArmorBreakShatterOverhaul.GetOrCreateRightHalfSprite();
                var splinter = RpgLiveCombatArmorBreakShatterOverhaul.GetOrCreateSplinterSprite();

                Assert.IsNotNull(left);
                Assert.IsNotNull(right);
                Assert.IsNotNull(splinter);

                Assert.AreEqual(FilterMode.Point, left.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, right.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, splinter.texture.filterMode);

                Assert.AreEqual(7, left.texture.width);
                Assert.AreEqual(13, left.texture.height);
                Assert.AreEqual(7, right.texture.width);
                Assert.AreEqual(13, right.texture.height);
                Assert.AreEqual(4, splinter.texture.width);
                Assert.AreEqual(4, splinter.texture.height);
            }
            finally
            {
                RpgLiveCombatArmorBreakShatterOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerArmorBreak_AnimatesSplitAndCompletesCleanly()
        {
            var go = new GameObject("TestArmorBreakShatterOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatArmorBreakShatterOverhaul>();
                Assert.IsFalse(overhaul.IsShatterActive);

                overhaul.TriggerArmorBreak(new Vector3(2f, 0f, 0f), 0.6f);
                Assert.IsTrue(overhaul.IsShatterActive);

                overhaul.AdvanceShatter(0.25f);
                Assert.IsTrue(overhaul.IsShatterActive);
                Assert.Greater(overhaul.ShatterElapsed, 0.2f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(6, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.AdvanceShatter(0.45f);
                Assert.IsFalse(overhaul.IsShatterActive);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatArmorBreakShatterOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
