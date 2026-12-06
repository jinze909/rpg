using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborFerryBellRippleOverhaulTests
    {
        [Test]
        public void HarborBellChime_IsDormantByDefault_TriggersBellAndDualRings_SnapsToPixelGrid_AndClearsCleanly()
        {
            var host = new GameObject("HarborBellChimeTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveHarborFerryBellRippleOverhaul>();
                Assert.IsFalse(overhaul.IsChiming);
                Assert.IsNotNull(overhaul.BellRenderer);
                Assert.AreEqual(2, overhaul.RingRendererCount);
                Assert.IsFalse(overhaul.BellRenderer.enabled);

                overhaul.TriggerBellChime(new Vector3(-2.31f, 4.19f, 0f), 1.25f);
                Assert.IsTrue(overhaul.IsChiming);
                Assert.IsTrue(overhaul.BellRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.BellRenderer.sprite.texture.filterMode);

                overhaul.StepSimulation(0.40f);
                Vector3 pos = overhaul.BellRenderer.transform.position;
                Assert.AreEqual(Mathf.Round(pos.x * 16f) / 16f, pos.x, 1e-4f);
                Assert.AreEqual(Mathf.Round(pos.y * 16f) / 16f, pos.y, 1e-4f);

                overhaul.StepSimulation(1.0f);
                Assert.IsFalse(overhaul.IsChiming);
                Assert.IsFalse(overhaul.BellRenderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborFerryBellRippleOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
