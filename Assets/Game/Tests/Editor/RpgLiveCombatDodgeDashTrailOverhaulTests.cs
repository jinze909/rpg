using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatDodgeDashTrailOverhaulTests
    {
        [Test]
        public void TriggerDodgeTrail_RendersPointFilteredQuantizedEchoes_AndExpiresCleanly()
        {
            var host = new GameObject("CombatDodgeDashTrailTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatDodgeDashTrailOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveCombatDodgeDashTrailOverhaul.EchoCount, overhaul.EchoRendererCount);

                Vector3 origin = new Vector3(1.5f, 0.0f, 0.0f);
                overhaul.TriggerDodgeTrail(origin, -1f, 0.45f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(-1f, overhaul.DashDirectionX, 1e-4f);

                overhaul.AdvanceEffect(0.15f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.GetEchoRenderer(0).color.a, overhaul.GetEchoRenderer(2).color.a);

                for (int i = 0; i < overhaul.EchoRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetEchoRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.40f);

                Assert.IsFalse(overhaul.IsEffectActive);
                for (int i = 0; i < overhaul.EchoRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetEchoRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatDodgeDashTrailOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesAllEchoes()
        {
            var host = new GameObject("CombatDodgeStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatDodgeDashTrailOverhaul>();

                overhaul.TriggerDodgeTrail(Vector3.zero, 1f, 0.45f);
                overhaul.AdvanceEffect(0.10f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                for (int i = 0; i < overhaul.EchoRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetEchoRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatDodgeDashTrailOverhaul.ReleaseCachedSprites();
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
