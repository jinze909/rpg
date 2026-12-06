using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveForageLeafDewBurstOverhaulTests
    {
        [Test]
        public void TriggerForageBurst_ArcsPointFilteredQuantizedLeavesAndDewdrops_AndExpiresCleanly()
        {
            var host = new GameObject("ForageLeafDewBurstTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveForageLeafDewBurstOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveForageLeafDewBurstOverhaul.LeafCount, overhaul.LeafRendererCount);
                Assert.AreEqual(RpgLiveForageLeafDewBurstOverhaul.DewdropCount, overhaul.DewdropRendererCount);

                Vector3 origin = new Vector3(1.5f, 2.0f, 0.0f);
                overhaul.TriggerForageBurst(origin, 0.85f);

                Assert.IsTrue(overhaul.IsEffectActive);
                float initialLeaf0Y = overhaul.GetLeafRenderer(0).transform.position.y;
                float initialDew1Y = overhaul.GetDewdropRenderer(1).transform.position.y;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.GetLeafRenderer(0).transform.position.y, initialLeaf0Y);
                Assert.Greater(overhaul.GetDewdropRenderer(1).transform.position.y, initialDew1Y);

                for (int i = 0; i < overhaul.LeafRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetLeafRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                for (int i = 0; i < overhaul.DewdropRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetDewdropRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.75f);

                Assert.IsFalse(overhaul.IsEffectActive);
                for (int i = 0; i < overhaul.LeafRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetLeafRenderer(i).enabled);
                }

                for (int i = 0; i < overhaul.DewdropRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetDewdropRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveForageLeafDewBurstOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyHidesLeavesAndDewdrops()
        {
            var host = new GameObject("ForageLeafDewStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveForageLeafDewBurstOverhaul>();

                overhaul.TriggerForageBurst(Vector3.zero, 0.85f);
                overhaul.AdvanceEffect(0.15f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                for (int i = 0; i < overhaul.LeafRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetLeafRenderer(i).enabled);
                }

                for (int i = 0; i < overhaul.DewdropRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetDewdropRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveForageLeafDewBurstOverhaul.ReleaseCachedSprites();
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
