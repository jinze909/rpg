using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatStatusAilmentAuraOverhaulTests
    {
        [Test]
        public void ProceduralStatusSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var poison = RpgLiveCombatStatusAilmentAuraOverhaul.GetOrCreatePoisonSprite();
                var burn = RpgLiveCombatStatusAilmentAuraOverhaul.GetOrCreateBurnSprite();
                var frost = RpgLiveCombatStatusAilmentAuraOverhaul.GetOrCreateFrostSprite();

                Assert.IsNotNull(poison);
                Assert.IsNotNull(burn);
                Assert.IsNotNull(frost);

                Assert.AreEqual(FilterMode.Point, poison.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, burn.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, frost.texture.filterMode);

                Assert.AreEqual(7, poison.texture.width);
                Assert.AreEqual(7, poison.texture.height);
                Assert.AreEqual(7, burn.texture.width);
                Assert.AreEqual(9, burn.texture.height);
                Assert.AreEqual(7, frost.texture.width);
                Assert.AreEqual(7, frost.texture.height);
            }
            finally
            {
                RpgLiveCombatStatusAilmentAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AttachStatus_AnimatesSwitchesAndExpiresCleanly()
        {
            var hostGo = new GameObject("TestStatusAilmentOverhaul");
            var targetGo = new GameObject("TestCombatant");
            try
            {
                targetGo.transform.position = new Vector3(2f, 1f, 0f);
                var overhaul = hostGo.AddComponent<RpgLiveCombatStatusAilmentAuraOverhaul>();
                Assert.AreEqual(0, overhaul.ActiveAilmentCount);

                Assert.IsTrue(overhaul.AttachStatus(targetGo.transform, RpgLiveCombatStatusAilmentAuraOverhaul.StatusKind.Poison, 1.0f));
                Assert.AreEqual(1, overhaul.ActiveAilmentCount);

                overhaul.AdvanceAilments(0.4f);
                Assert.AreEqual(1, overhaul.ActiveAilmentCount);
                Assert.AreEqual(3, hostGo.GetComponentsInChildren<SpriteRenderer>(true).Length);

                // Switching status on same target reuses existing slot
                Assert.IsTrue(overhaul.AttachStatus(targetGo.transform, RpgLiveCombatStatusAilmentAuraOverhaul.StatusKind.Frost, 0.5f));
                Assert.AreEqual(1, overhaul.ActiveAilmentCount);

                overhaul.AdvanceAilments(0.6f);
                Assert.AreEqual(0, overhaul.ActiveAilmentCount);
            }
            finally
            {
                Object.DestroyImmediate(targetGo);
                Object.DestroyImmediate(hostGo);
                RpgLiveCombatStatusAilmentAuraOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
