using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveMailLetterEnvelopeArrivalOverhaulTests
    {
        [Test]
        public void MailEnvelopeArrival_IsDormantByDefault_FluttersEnvelopeAndGlints_SnapsToPixelGrid_AndClearsCleanly()
        {
            var host = new GameObject("MailEnvelopeTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveMailLetterEnvelopeArrivalOverhaul>();
                Assert.IsFalse(overhaul.IsPlayingArrival);
                Assert.AreEqual(2, overhaul.GlintRendererCount);

                overhaul.TriggerLetterArrival(new Vector3(-3.13f, 1.47f, 0f), 1.3f);
                Assert.IsTrue(overhaul.IsPlayingArrival);
                Assert.IsNotNull(overhaul.EnvelopeRenderer);
                Assert.IsTrue(overhaul.EnvelopeRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.EnvelopeRenderer.sprite.texture.filterMode);

                overhaul.StepSimulation(0.45f);
                Vector3 envPos = overhaul.EnvelopeRenderer.transform.position;
                Assert.AreEqual(Mathf.Round(envPos.x * 16f) / 16f, envPos.x, 1e-4f);
                Assert.AreEqual(Mathf.Round(envPos.y * 16f) / 16f, envPos.y, 1e-4f);

                for (int i = 0; i < overhaul.GlintRendererCount; i++)
                {
                    var glint = overhaul.GetGlintRenderer(i);
                    Assert.IsNotNull(glint);
                    Assert.IsTrue(glint.enabled);
                    Assert.AreEqual(FilterMode.Point, glint.sprite.texture.filterMode);
                }

                overhaul.StepSimulation(1.0f);
                Assert.IsFalse(overhaul.IsPlayingArrival);
                Assert.IsFalse(overhaul.EnvelopeRenderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveMailLetterEnvelopeArrivalOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
