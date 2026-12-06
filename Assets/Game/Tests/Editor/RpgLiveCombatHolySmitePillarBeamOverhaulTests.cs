using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatHolySmitePillarBeamOverhaulTests
    {
        [Test]
        public void HolySmitePillar_StartsDormant_RisesPixelSnappedSparks_AndReturnsDormant()
        {
            GameObject host = new GameObject("HolySmitePillarTestHost");
            try
            {
                RpgLiveCombatHolySmitePillarBeamOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatHolySmitePillarBeamOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsHolySmiteActive);
                Assert.AreEqual(RpgLiveCombatHolySmitePillarBeamOverhaul.SparkCount, overhaul.SparkRendererCount);
                Assert.AreEqual(0, overhaul.ActiveSparkCount);

                Vector3 rawTarget = new Vector3(1.89f, -0.61f, 0f);
                overhaul.TriggerHolySmite(rawTarget, 0.65f);

                Assert.IsTrue(overhaul.IsHolySmiteActive);
                Assert.NotNull(overhaul.PillarBeamRenderer);
                Assert.IsTrue(overhaul.PillarBeamRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.PillarBeamRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatHolySmitePillarBeamOverhaul.SparkCount, overhaul.ActiveSparkCount);

                float initialSparkY = overhaul.SparkRenderers[0].transform.position.y;

                overhaul.StepHolySmite(0.30f);

                Assert.IsTrue(overhaul.IsHolySmiteActive);
                Assert.Greater(overhaul.SparkRenderers[0].transform.position.y, initialSparkY);

                for (int i = 0; i < overhaul.SparkRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.SparkRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatHolySmitePillarBeamOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepHolySmite(0.40f);

                Assert.IsFalse(overhaul.IsHolySmiteActive);
                Assert.IsFalse(overhaul.PillarBeamRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveSparkCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatHolySmitePillarBeamOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
