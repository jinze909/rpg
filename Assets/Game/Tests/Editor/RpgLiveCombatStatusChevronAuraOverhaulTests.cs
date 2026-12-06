using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatStatusChevronAuraOverhaulTests
    {
        [Test]
        public void TriggerStatusChevrons_BuffRisesPointFilteredQuantized_AndExpiresCleanly()
        {
            var host = new GameObject("CombatStatusChevronBuffTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatStatusChevronAuraOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveCombatStatusChevronAuraOverhaul.ChevronCount, overhaul.ChevronRendererCount);

                Vector3 origin = new Vector3(1.0f, 1.0f, 0.0f);
                overhaul.TriggerStatusChevrons(origin, CombatStatusDirection.BuffUp, 0.80f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(CombatStatusDirection.BuffUp, overhaul.ActiveDirection);
                float initialY = overhaul.GetChevronRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.GetChevronRenderer(0).transform.position.y, initialY);

                for (int i = 0; i < overhaul.ChevronRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetChevronRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsFalse(sr.flipY);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.65f);

                Assert.IsFalse(overhaul.IsEffectActive);
                for (int i = 0; i < overhaul.ChevronRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetChevronRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatStatusChevronAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerStatusChevrons_DebuffDescendsFlippedWithDistinctTint_AndStopsCleanly()
        {
            var host = new GameObject("CombatStatusChevronDebuffTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatStatusChevronAuraOverhaul>();

                overhaul.TriggerStatusChevrons(Vector3.zero, CombatStatusDirection.DebuffDown, 0.80f);
                float initialY = overhaul.GetChevronRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.25f);

                SpriteRenderer sr0 = overhaul.GetChevronRenderer(0);
                Assert.Less(sr0.transform.position.y, initialY);
                Assert.IsTrue(sr0.flipY);
                Assert.Greater(sr0.color.r, sr0.color.g);

                overhaul.StopEffect();
                Assert.IsFalse(overhaul.IsEffectActive);
                for (int i = 0; i < overhaul.ChevronRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetChevronRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatStatusChevronAuraOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 pos)
        {
            const float step = 1f / 16f;
            float snappedX = Mathf.Round(pos.x / step) * step;
            float snappedY = Mathf.Round(pos.y / step) * step;
            Assert.AreEqual(snappedX, pos.x, 1e-4f);
            Assert.AreEqual(snappedY, pos.y, 1e-4f);
        }
    }
}
