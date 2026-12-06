using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveDoorUnlockKeySparkleOverhaulTests
    {
        [Test]
        public void DoorUnlockKey_IsDormantByDefault_TurnsKeyAndBurstsGlints_SnapsToPixelGrid_AndClearsCleanly()
        {
            var host = new GameObject("DoorUnlockKeyTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveDoorUnlockKeySparkleOverhaul>();
                Assert.IsFalse(overhaul.IsUnlocking);
                Assert.AreEqual(4, overhaul.GlintRendererCount);

                overhaul.TriggerUnlockKey(new Vector3(4.11f, -2.29f, 0f), 1.2f);
                Assert.IsTrue(overhaul.IsUnlocking);
                Assert.IsNotNull(overhaul.KeyRenderer);
                Assert.IsTrue(overhaul.KeyRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.KeyRenderer.sprite.texture.filterMode);

                overhaul.StepSimulation(0.65f);
                Vector3 keyPos = overhaul.KeyRenderer.transform.position;
                Assert.AreEqual(Mathf.Round(keyPos.x * 16f) / 16f, keyPos.x, 1e-4f);
                Assert.AreEqual(Mathf.Round(keyPos.y * 16f) / 16f, keyPos.y, 1e-4f);

                for (int i = 0; i < overhaul.GlintRendererCount; i++)
                {
                    var glint = overhaul.GetGlintRenderer(i);
                    Assert.IsNotNull(glint);
                    Assert.IsTrue(glint.enabled);
                    Assert.AreEqual(FilterMode.Point, glint.sprite.texture.filterMode);
                }

                overhaul.StepSimulation(0.8f);
                Assert.IsFalse(overhaul.IsUnlocking);
                Assert.IsFalse(overhaul.KeyRenderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveDoorUnlockKeySparkleOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
