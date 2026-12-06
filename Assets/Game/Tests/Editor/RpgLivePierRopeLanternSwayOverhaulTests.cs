using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLivePierRopeLanternSwayOverhaulTests
    {
        [Test]
        public void SetPierLanternActive_SwingsPointFilteredLanternAndQuantizedReflection_AndDisablesCleanly()
        {
            var host = new GameObject("PierRopeLanternSwayTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLivePierRopeLanternSwayOverhaul>();

                Assert.IsFalse(overhaul.IsPierLanternActive);

                Vector3 origin = new Vector3(3.0f, 2.5f, 0.0f);
                overhaul.SetPierLanternActive(true, origin);

                Assert.IsTrue(overhaul.IsPierLanternActive);
                Assert.IsNotNull(overhaul.LanternRenderer);
                Assert.IsNotNull(overhaul.ReflectionRenderer);
                Assert.IsTrue(overhaul.LanternRenderer.enabled);
                Assert.IsTrue(overhaul.ReflectionRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.LanternRenderer.sprite.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, overhaul.ReflectionRenderer.sprite.texture.filterMode);

                float initialAngle = overhaul.CurrentSwingAngleDegrees;

                overhaul.AdvanceEffect(0.55f);

                Assert.AreNotEqual(initialAngle, overhaul.CurrentSwingAngleDegrees);
                AssertQuantized(overhaul.LanternRenderer.transform.position);
                AssertQuantized(overhaul.ReflectionRenderer.transform.position);

                overhaul.SetPierLanternActive(false, origin);

                Assert.IsFalse(overhaul.IsPierLanternActive);
                Assert.IsFalse(overhaul.LanternRenderer.enabled);
                Assert.IsFalse(overhaul.ReflectionRenderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLivePierRopeLanternSwayOverhaul.ReleaseCachedSprites();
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
