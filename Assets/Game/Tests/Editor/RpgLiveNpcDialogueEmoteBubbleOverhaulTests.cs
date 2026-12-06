using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveNpcDialogueEmoteBubbleOverhaulTests
    {
        [Test]
        public void EmoteBubble_IsDormantByDefault_TriggersAllFiveEmotes_SnapsToPixelGrid_AndClearsCleanly()
        {
            var host = new GameObject("EmoteBubbleTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveNpcDialogueEmoteBubbleOverhaul>();
                Assert.IsFalse(overhaul.IsPlayingEmote);
                // Edit Mode's AddComponent does not run Awake here. A dormant
                // component may have no renderers yet; if created, both must
                // be hidden until the real trigger allocates and shows them.
                Assert.That(overhaul.BubbleRenderer == null || !overhaul.BubbleRenderer.enabled, Is.True);
                Assert.That(overhaul.GlyphRenderer == null || !overhaul.GlyphRenderer.enabled, Is.True);

                var kinds = new[]
                {
                    RpgLiveNpcDialogueEmoteBubbleOverhaul.EmoteKind.Alert,
                    RpgLiveNpcDialogueEmoteBubbleOverhaul.EmoteKind.Question,
                    RpgLiveNpcDialogueEmoteBubbleOverhaul.EmoteKind.Heart,
                    RpgLiveNpcDialogueEmoteBubbleOverhaul.EmoteKind.Ellipsis,
                    RpgLiveNpcDialogueEmoteBubbleOverhaul.EmoteKind.Sparkle
                };

                foreach (var kind in kinds)
                {
                    overhaul.TriggerEmote(new Vector3(1.23f, 2.47f, 0f), kind, 1.2f);
                    Assert.IsTrue(overhaul.IsPlayingEmote);
                    Assert.AreEqual(kind, overhaul.ActiveKind);
                    Assert.IsTrue(overhaul.BubbleRenderer.enabled);
                    Assert.IsTrue(overhaul.GlyphRenderer.enabled);
                    Assert.AreEqual(FilterMode.Point, overhaul.BubbleRenderer.sprite.texture.filterMode);
                    Assert.AreEqual(FilterMode.Point, overhaul.GlyphRenderer.sprite.texture.filterMode);

                    overhaul.StepSimulation(0.25f);
                    Vector3 pos = overhaul.BubbleRenderer.transform.position;
                    Assert.AreEqual(Mathf.Round(pos.x * 16f) / 16f, pos.x, 1e-4f);
                    Assert.AreEqual(Mathf.Round(pos.y * 16f) / 16f, pos.y, 1e-4f);
                }

                // Advance past duration and verify automatic fade-out & cleanup
                overhaul.StepSimulation(1.1f);
                Assert.IsFalse(overhaul.IsPlayingEmote);
                Assert.IsFalse(overhaul.BubbleRenderer.enabled);
                Assert.IsFalse(overhaul.GlyphRenderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveNpcDialogueEmoteBubbleOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
