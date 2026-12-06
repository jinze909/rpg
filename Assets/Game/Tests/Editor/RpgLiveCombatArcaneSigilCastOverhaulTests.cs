using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatArcaneSigilCastOverhaulTests
    {
        [Test]
        public void TriggerArcaneCast_ExpandsPointFilteredSigilAndLiftsQuantizedMotes_ThenExpiresCleanly()
        {
            var host = new GameObject("CombatArcaneSigilCastTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatArcaneSigilCastOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveCombatArcaneSigilCastOverhaul.ArcaneMoteCount, overhaul.ArcaneMoteRendererCount);

                Vector3 origin = new Vector3(-0.5f, 1.0f, 0.0f);
                overhaul.TriggerArcaneCast(origin, 0.85f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.SigilCircleRenderer);
                Assert.IsTrue(overhaul.SigilCircleRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.SigilCircleRenderer.sprite.texture.filterMode);

                float initialScale = overhaul.SigilCircleRenderer.transform.localScale.x;
                float initialMote0Y = overhaul.GetArcaneMoteRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.SigilCircleRenderer.transform.localScale.x, initialScale);
                Assert.Greater(overhaul.GetArcaneMoteRenderer(0).transform.position.y, initialMote0Y);
                AssertQuantized(overhaul.SigilCircleRenderer.transform.position);

                for (int i = 0; i < overhaul.ArcaneMoteRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetArcaneMoteRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.70f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.SigilCircleRenderer.enabled);
                for (int i = 0; i < overhaul.ArcaneMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetArcaneMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatArcaneSigilCastOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesSigilAndMotes()
        {
            var host = new GameObject("CombatArcaneSigilStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatArcaneSigilCastOverhaul>();

                overhaul.TriggerArcaneCast(Vector3.zero, 0.85f);
                overhaul.AdvanceEffect(0.18f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.SigilCircleRenderer.enabled);
                for (int i = 0; i < overhaul.ArcaneMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetArcaneMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatArcaneSigilCastOverhaul.ReleaseCachedSprites();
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
