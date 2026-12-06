using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatElementalImpactBurstOverhaulTests
    {
        [Test]
        public void ProceduralElementalSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var lightning = RpgLiveCombatElementalImpactBurstOverhaul.GetOrCreateLightningSprite();
                var tide = RpgLiveCombatElementalImpactBurstOverhaul.GetOrCreateTideSprite();
                var gale = RpgLiveCombatElementalImpactBurstOverhaul.GetOrCreateGaleSprite();
                var mote = RpgLiveCombatElementalImpactBurstOverhaul.GetOrCreateMoteSprite();

                Assert.IsNotNull(lightning);
                Assert.IsNotNull(tide);
                Assert.IsNotNull(gale);
                Assert.IsNotNull(mote);

                Assert.AreEqual(FilterMode.Point, lightning.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, tide.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, gale.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, mote.texture.filterMode);

                Assert.AreEqual(9, lightning.texture.width);
                Assert.AreEqual(24, lightning.texture.height);
                Assert.AreEqual(17, tide.texture.width);
                Assert.AreEqual(13, tide.texture.height);
                Assert.AreEqual(16, gale.texture.width);
                Assert.AreEqual(14, gale.texture.height);
            }
            finally
            {
                RpgLiveCombatElementalImpactBurstOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerElementalImpact_AnimatesAllElementsAndCompletesCleanly()
        {
            var go = new GameObject("TestElementalImpactOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatElementalImpactBurstOverhaul>();
                Assert.IsFalse(overhaul.IsImpactActive);

                overhaul.TriggerElementalImpact(new Vector3(1f, 0.5f, 0f), RpgLiveCombatElementalImpactBurstOverhaul.ElementKind.Lightning, 0.4f);
                Assert.IsTrue(overhaul.IsImpactActive);
                Assert.AreEqual(RpgLiveCombatElementalImpactBurstOverhaul.ElementKind.Lightning, overhaul.ActiveElement);

                overhaul.AdvanceImpact(0.2f);
                Assert.IsTrue(overhaul.IsImpactActive);

                overhaul.AdvanceImpact(0.25f);
                Assert.IsFalse(overhaul.IsImpactActive);

                overhaul.TriggerElementalImpact(Vector3.zero, RpgLiveCombatElementalImpactBurstOverhaul.ElementKind.Gale, 0.35f);
                Assert.IsTrue(overhaul.IsImpactActive);
                overhaul.AdvanceImpact(0.4f);
                Assert.IsFalse(overhaul.IsImpactActive);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatElementalImpactBurstOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
