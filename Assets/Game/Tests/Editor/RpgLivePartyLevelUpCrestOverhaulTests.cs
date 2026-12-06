using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLivePartyLevelUpCrestOverhaulTests
    {
        [Test]
        public void TriggerLevelUpCrest_RendersPointFilteredHaloAndQuantizedStreaks_AndExpiresCleanly()
        {
            var host = new GameObject("PartyLevelUpCrestTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLivePartyLevelUpCrestOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLivePartyLevelUpCrestOverhaul.StreakCount, overhaul.StreakRendererCount);

                Vector3 origin = new Vector3(0.0f, 1.0f, 0.0f);
                overhaul.TriggerLevelUpCrest(origin, 1.05f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.CrestHaloRenderer);
                Assert.IsTrue(overhaul.CrestHaloRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CrestHaloRenderer.sprite.texture.filterMode);

                float initialHaloY = overhaul.CrestHaloRenderer.transform.position.y;
                float initialStreak0Y = overhaul.GetStreakRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.30f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.CrestHaloRenderer.transform.position.y, initialHaloY);
                Assert.Greater(overhaul.GetStreakRenderer(0).transform.position.y, initialStreak0Y);
                AssertQuantized(overhaul.CrestHaloRenderer.transform.position);

                int enabledStreaks = 0;
                for (int i = 0; i < overhaul.StreakRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetStreakRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    if (sr.enabled)
                    {
                        enabledStreaks++;
                        AssertQuantized(sr.transform.position);
                    }
                }

                Assert.GreaterOrEqual(enabledStreaks, 4);

                overhaul.AdvanceEffect(0.85f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.CrestHaloRenderer.enabled);
                for (int i = 0; i < overhaul.StreakRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetStreakRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLivePartyLevelUpCrestOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesHaloAndStreaks()
        {
            var host = new GameObject("PartyLevelUpCrestStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLivePartyLevelUpCrestOverhaul>();

                overhaul.TriggerLevelUpCrest(Vector3.zero, 1.05f);
                overhaul.AdvanceEffect(0.25f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.CrestHaloRenderer.enabled);
                for (int i = 0; i < overhaul.StreakRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetStreakRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLivePartyLevelUpCrestOverhaul.ReleaseCachedSprites();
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
