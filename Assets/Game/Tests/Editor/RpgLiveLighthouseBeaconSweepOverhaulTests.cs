using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveLighthouseBeaconSweepOverhaulTests
    {
        [Test]
        public void SetBeaconActive_SweepsPointFilteredConeAndQuantizedMotes_AndDisablesCleanly()
        {
            var host = new GameObject("LighthouseBeaconSweepTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveLighthouseBeaconSweepOverhaul>();

                Assert.IsFalse(overhaul.IsBeaconActive);
                Assert.AreEqual(RpgLiveLighthouseBeaconSweepOverhaul.MistMoteCount, overhaul.MistMoteRendererCount);

                Vector3 origin = new Vector3(-4.0f, 3.0f, 0.0f);
                overhaul.SetBeaconActive(true, origin);

                Assert.IsTrue(overhaul.IsBeaconActive);
                Assert.IsNotNull(overhaul.BeaconConeRenderer);
                Assert.IsTrue(overhaul.BeaconConeRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.BeaconConeRenderer.sprite.texture.filterMode);

                float initialAngle = overhaul.CurrentSweepAngleDegrees;

                overhaul.AdvanceEffect(0.60f);

                Assert.AreNotEqual(initialAngle, overhaul.CurrentSweepAngleDegrees);
                AssertQuantized(overhaul.BeaconConeRenderer.transform.position);

                for (int i = 0; i < overhaul.MistMoteRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetMistMoteRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.SetBeaconActive(false, origin);

                Assert.IsFalse(overhaul.IsBeaconActive);
                Assert.IsFalse(overhaul.BeaconConeRenderer.enabled);
                for (int i = 0; i < overhaul.MistMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetMistMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveLighthouseBeaconSweepOverhaul.ReleaseCachedSprites();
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
