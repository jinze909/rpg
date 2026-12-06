using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatHealLeafHaloOverhaulTests
    {
        [Test]
        public void HealLeafHalo_StartsDormant_RisesPixelSnappedSparkles_AndReturnsDormant()
        {
            GameObject host = new GameObject("HealLeafHaloTestHost");
            try
            {
                RpgLiveCombatHealLeafHaloOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatHealLeafHaloOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsHealHaloActive);
                Assert.AreEqual(RpgLiveCombatHealLeafHaloOverhaul.SparkleCount, overhaul.SparkleRendererCount);
                Assert.AreEqual(0, overhaul.ActiveSparkleCount);

                Vector3 rawOrigin = new Vector3(0.41f, 2.13f, 0f);
                overhaul.TriggerHealHalo(rawOrigin, 0.7f);

                Assert.IsTrue(overhaul.IsHealHaloActive);
                Assert.NotNull(overhaul.HaloRingRenderer);
                Assert.IsTrue(overhaul.HaloRingRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.HaloRingRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatHealLeafHaloOverhaul.SparkleCount, overhaul.ActiveSparkleCount);

                float initialSparkleY = overhaul.SparkleRenderers[0].transform.position.y;

                overhaul.StepHealHalo(0.32f);

                Assert.IsTrue(overhaul.IsHealHaloActive);
                Assert.Greater(overhaul.SparkleRenderers[0].transform.position.y, initialSparkleY);

                for (int i = 0; i < overhaul.SparkleRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.SparkleRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatHealLeafHaloOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepHealHalo(0.45f);

                Assert.IsFalse(overhaul.IsHealHaloActive);
                Assert.IsFalse(overhaul.HaloRingRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveSparkleCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatHealLeafHaloOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
