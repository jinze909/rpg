using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveQuestScrollSealSparkleOverhaulTests
    {
        [Test]
        public void QuestScrollSealBloom_StartsDormant_RisesPixelSnappedMotes_AndReturnsDormant()
        {
            GameObject host = new GameObject("QuestScrollSealTestHost");
            try
            {
                RpgLiveQuestScrollSealSparkleOverhaul overhaul =
                    host.AddComponent<RpgLiveQuestScrollSealSparkleOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsQuestSealActive);
                Assert.AreEqual(RpgLiveQuestScrollSealSparkleOverhaul.MoteCount, overhaul.MoteRendererCount);
                Assert.AreEqual(0, overhaul.ActiveMoteCount);

                Vector3 rawOrigin = new Vector3(1.13f, -1.87f, 0f);
                overhaul.TriggerQuestSealBloom(rawOrigin, 0.8f);

                Assert.IsTrue(overhaul.IsQuestSealActive);
                Assert.NotNull(overhaul.SealCrestRenderer);
                Assert.IsTrue(overhaul.SealCrestRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.SealCrestRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveQuestScrollSealSparkleOverhaul.MoteCount, overhaul.ActiveMoteCount);

                float initialMoteY = overhaul.MoteRenderers[0].transform.position.y;

                overhaul.StepQuestSealBloom(0.35f);

                Assert.IsTrue(overhaul.IsQuestSealActive);
                Assert.Greater(overhaul.MoteRenderers[0].transform.position.y, initialMoteY);

                for (int i = 0; i < overhaul.MoteRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.MoteRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveQuestScrollSealSparkleOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepQuestSealBloom(0.50f);

                Assert.IsFalse(overhaul.IsQuestSealActive);
                Assert.IsFalse(overhaul.SealCrestRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveMoteCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveQuestScrollSealSparkleOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
