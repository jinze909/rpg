using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveAtlasCompassRoseTravelOverhaulTests
    {
        [Test]
        public void AtlasCompassRose_IsDormantByDefault_AlignsCompassAndMotes_SnapsToPixelGrid_AndClearsCleanly()
        {
            var host = new GameObject("AtlasCompassTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveAtlasCompassRoseTravelOverhaul>();
                Assert.IsFalse(overhaul.IsPlayingCompass);
                Assert.AreEqual(4, overhaul.MoteRendererCount);

                overhaul.TriggerAtlasCompass(new Vector3(-1.89f, 2.33f, 0f), 1.25f);
                Assert.IsTrue(overhaul.IsPlayingCompass);
                Assert.IsNotNull(overhaul.CompassRenderer);
                Assert.IsTrue(overhaul.CompassRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CompassRenderer.sprite.texture.filterMode);

                overhaul.StepSimulation(0.55f);
                Vector3 pos = overhaul.CompassRenderer.transform.position;
                Assert.AreEqual(Mathf.Round(pos.x * 16f) / 16f, pos.x, 1e-4f);
                Assert.AreEqual(Mathf.Round(pos.y * 16f) / 16f, pos.y, 1e-4f);

                for (int i = 0; i < overhaul.MoteRendererCount; i++)
                {
                    var mote = overhaul.GetMoteRenderer(i);
                    Assert.IsNotNull(mote);
                    Assert.IsTrue(mote.enabled);
                    Assert.AreEqual(FilterMode.Point, mote.sprite.texture.filterMode);
                }

                overhaul.StepSimulation(0.85f);
                Assert.IsFalse(overhaul.IsPlayingCompass);
                Assert.IsFalse(overhaul.CompassRenderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveAtlasCompassRoseTravelOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
