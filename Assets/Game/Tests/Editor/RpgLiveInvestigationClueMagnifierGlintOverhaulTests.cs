using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveInvestigationClueMagnifierGlintOverhaulTests
    {
        [Test]
        public void ClueMagnifier_IsDormantByDefault_SweepsLensAndGlints_SnapsToPixelGrid_AndClearsCleanly()
        {
            var host = new GameObject("ClueMagnifierTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveInvestigationClueMagnifierGlintOverhaul>();
                Assert.IsFalse(overhaul.IsDiscovering);
                Assert.AreEqual(3, overhaul.GlintRendererCount);

                overhaul.TriggerClueDiscovery(new Vector3(0.73f, 3.19f, 0f), 1.2f);
                Assert.IsTrue(overhaul.IsDiscovering);
                Assert.IsNotNull(overhaul.LensRenderer);
                Assert.IsTrue(overhaul.LensRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.LensRenderer.sprite.texture.filterMode);

                overhaul.StepSimulation(0.50f);
                Vector3 lensPos = overhaul.LensRenderer.transform.position;
                Assert.AreEqual(Mathf.Round(lensPos.x * 16f) / 16f, lensPos.x, 1e-4f);
                Assert.AreEqual(Mathf.Round(lensPos.y * 16f) / 16f, lensPos.y, 1e-4f);

                for (int i = 0; i < overhaul.GlintRendererCount; i++)
                {
                    var glint = overhaul.GetGlintRenderer(i);
                    Assert.IsNotNull(glint);
                    Assert.IsTrue(glint.enabled);
                    Assert.AreEqual(FilterMode.Point, glint.sprite.texture.filterMode);
                }

                overhaul.StepSimulation(0.95f);
                Assert.IsFalse(overhaul.IsDiscovering);
                Assert.IsFalse(overhaul.LensRenderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveInvestigationClueMagnifierGlintOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
