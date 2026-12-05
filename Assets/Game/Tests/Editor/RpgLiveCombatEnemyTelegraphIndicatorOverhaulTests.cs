using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatEnemyTelegraphIndicatorOverhaulTests
    {
        [Test]
        public void SpawnTelegraphCreatesPointFilteredBadgeAndContractingRingAndExpiresCleanly()
        {
            var host = new GameObject("TelegraphHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatEnemyTelegraphIndicatorOverhaul>();
                Assert.That(overhaul.ActiveTelegraphCount, Is.EqualTo(0));

                Assert.That(overhaul.SpawnTelegraph(new Vector3(-1f, 0.5f, 0f), RpgTelegraphThreatKind.LungeStrike, 0.80f), Is.True);
                Assert.That(overhaul.ActiveTelegraphCount, Is.EqualTo(1));

                SpriteRenderer[] renderers = host.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(renderers.Length, Is.EqualTo(2));
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.That(renderers[i].sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                }

                Transform ringTf = host.transform.Find("EnemyTelegraph_0/ThreatGroundRing");
                float startScale = ringTf.localScale.x;

                overhaul.StepTelegraphs(0.40f);
                Assert.That(overhaul.ActiveTelegraphCount, Is.EqualTo(1));
                Assert.That(ringTf.localScale.x, Is.LessThan(startScale));

                overhaul.StepTelegraphs(0.50f);
                Assert.That(overhaul.ActiveTelegraphCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatEnemyTelegraphIndicatorOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void PoolCapsAtMaxPooledTelegraphsAndClearActiveTelegraphsHidesAll()
        {
            var host = new GameObject("TelegraphPoolHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatEnemyTelegraphIndicatorOverhaul>();
                for (int i = 0; i < RpgLiveCombatEnemyTelegraphIndicatorOverhaul.MaxPooledTelegraphs + 3; i++)
                {
                    Assert.That(overhaul.SpawnTelegraph(new Vector3(i, 0f, 0f), RpgTelegraphThreatKind.SonicHowl), Is.True);
                }

                Assert.That(overhaul.PooledSlotCount, Is.EqualTo(RpgLiveCombatEnemyTelegraphIndicatorOverhaul.MaxPooledTelegraphs));
                Assert.That(overhaul.ActiveTelegraphCount, Is.EqualTo(RpgLiveCombatEnemyTelegraphIndicatorOverhaul.MaxPooledTelegraphs));

                overhaul.ClearActiveTelegraphs();
                Assert.That(overhaul.ActiveTelegraphCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatEnemyTelegraphIndicatorOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ThreatPalettesAndQuantizedPulseAlphaStayValidAcrossLifecycle()
        {
            Color lunge = RpgLiveCombatEnemyTelegraphIndicatorOverhaul.GetTintForKind(RpgTelegraphThreatKind.LungeStrike);
            Color howl = RpgLiveCombatEnemyTelegraphIndicatorOverhaul.GetTintForKind(RpgTelegraphThreatKind.SonicHowl);
            Color heavy = RpgLiveCombatEnemyTelegraphIndicatorOverhaul.GetTintForKind(RpgTelegraphThreatKind.HeavyArea);

            Assert.That(lunge.r, Is.GreaterThan(lunge.b));
            Assert.That(howl.b, Is.GreaterThan(howl.g));
            Assert.That(heavy.r, Is.GreaterThan(heavy.b));

            Assert.That(RpgLiveCombatEnemyTelegraphIndicatorOverhaul.EvaluateQuantizedPulseAlpha(0.25f), Is.GreaterThan(0.25f));
            Assert.That(RpgLiveCombatEnemyTelegraphIndicatorOverhaul.EvaluateQuantizedPulseAlpha(1.0f), Is.EqualTo(0.0f));
        }
    }
}
