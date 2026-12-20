using NUnit.Framework;
using Rpg.Runtime;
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

        [Test]
        public void BeaconCanRebuildBothSpriteTexturesAfterItsHostAndCachesAreReleased()
        {
            var first = new GameObject("LighthouseBeforeRelease");
            GameObject next = null;
            try
            {
                var original = first.AddComponent<RpgLiveLighthouseBeaconSweepOverhaul>();
                original.SetBeaconActive(true, Vector3.zero);
                Sprite oldCone = original.BeaconConeRenderer.sprite;
                Sprite oldMote = original.GetMistMoteRenderer(0).sprite;
                Texture2D oldConeTexture = oldCone.texture;
                Texture2D oldMoteTexture = oldMote.texture;
                Vector2Int coneSize = new Vector2Int(oldConeTexture.width, oldConeTexture.height);
                Vector2Int moteSize = new Vector2Int(oldMoteTexture.width, oldMoteTexture.height);

                Object.DestroyImmediate(first);
                RpgLiveLighthouseBeaconSweepOverhaul.ReleaseCachedSprites();
                Assert.That(oldCone == null && oldMote == null, Is.True, "Both original sprites must be destroyed.");
                Assert.That(oldConeTexture == null && oldMoteTexture == null, Is.True, "Both original textures must be destroyed.");
                Assert.DoesNotThrow(RpgLiveLighthouseBeaconSweepOverhaul.ReleaseCachedSprites);

                next = new GameObject("LighthouseAfterRelease");
                var rebuilt = next.AddComponent<RpgLiveLighthouseBeaconSweepOverhaul>();
                rebuilt.SetBeaconActive(true, new Vector3(4f, 3f, 0f));
                Assert.That(rebuilt.BeaconConeRenderer.enabled, Is.True);
                AssertFreshTexture(rebuilt.BeaconConeRenderer.sprite, coneSize);
                SpriteRenderer mote = rebuilt.GetMistMoteRenderer(0);
                Assert.That(mote.enabled, Is.True);
                AssertFreshTexture(mote.sprite, moteSize);
                float angle = rebuilt.CurrentSweepAngleDegrees;
                rebuilt.AdvanceEffect(0.60f);
                Assert.That(rebuilt.CurrentSweepAngleDegrees, Is.Not.EqualTo(angle));
            }
            finally
            {
                if (next != null) Object.DestroyImmediate(next);
                if (first != null) Object.DestroyImmediate(first);
                RpgLiveLighthouseBeaconSweepOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertFreshTexture(Sprite sprite, Vector2Int size)
        {
            Assert.That(sprite != null && sprite.texture != null, Is.True);
            Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(new Vector2Int(sprite.texture.width, sprite.texture.height), Is.EqualTo(size));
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
