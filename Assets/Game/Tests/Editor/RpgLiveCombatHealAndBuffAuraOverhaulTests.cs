using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatHealAndBuffAuraOverhaulTests
    {
        [Test]
        public void SpawnAuraCreatesPointFilteredRingAndSparklesAndExpiresCleanly()
        {
            var host = new GameObject("HealAuraHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatHealAndBuffAuraOverhaul>();
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(0));

                Assert.That(overhaul.SpawnAura(new Vector3(1f, 2f, 0f), RpgSupportAuraKind.Heal, 0, 14, 0.6f), Is.True);
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(1));

                SpriteRenderer[] renderers = host.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(renderers.Length, Is.EqualTo(1 + RpgLiveCombatHealAndBuffAuraOverhaul.SparklesPerBurst));
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.That(renderers[i].sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                }

                float startY = renderers[0].transform.position.y;
                overhaul.StepAuras(0.30f);
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(1));
                Assert.That(renderers[0].transform.position.y, Is.GreaterThan(startY));

                overhaul.StepAuras(0.40f);
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatHealAndBuffAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void PoolCapsAtMaxPooledBurstsAndClearActiveAurasHidesAllSlots()
        {
            var host = new GameObject("HealAuraPoolHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatHealAndBuffAuraOverhaul>();
                for (int i = 0; i < RpgLiveCombatHealAndBuffAuraOverhaul.MaxPooledBursts + 3; i++)
                {
                    Assert.That(overhaul.SpawnAura(new Vector3(i, 0f, 0f), RpgSupportAuraKind.Buff), Is.True);
                }

                Assert.That(overhaul.PooledSlotCount, Is.EqualTo(RpgLiveCombatHealAndBuffAuraOverhaul.MaxPooledBursts));
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(RpgLiveCombatHealAndBuffAuraOverhaul.MaxPooledBursts));

                overhaul.ClearActiveAuras();
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatHealAndBuffAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TintMappingAndQuantizedAlphaFollowDistinctPalettesAndFadeOut()
        {
            Color heal = RpgLiveCombatHealAndBuffAuraOverhaul.GetTintForKind(RpgSupportAuraKind.Heal);
            Color shield = RpgLiveCombatHealAndBuffAuraOverhaul.GetTintForKind(RpgSupportAuraKind.ShieldWard);
            Color buff = RpgLiveCombatHealAndBuffAuraOverhaul.GetTintForKind(RpgSupportAuraKind.Buff);

            Assert.That(heal.g, Is.GreaterThan(heal.r));
            Assert.That(shield.b, Is.GreaterThan(shield.r));
            Assert.That(buff.r, Is.GreaterThan(buff.b));

            Assert.That(RpgLiveCombatHealAndBuffAuraOverhaul.EvaluateQuantizedAuraAlpha(0.25f), Is.EqualTo(1.0f));
            Assert.That(RpgLiveCombatHealAndBuffAuraOverhaul.EvaluateQuantizedAuraAlpha(1.0f), Is.EqualTo(0.0f));
        }
    }
}
