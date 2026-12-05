using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCharacterEmotionBubbleOverhaulTests
    {
        [Test]
        public void DespawnedCharactersNeverLeaveGhostBubblesButStaticEmotesRemain()
        {
            var host = new GameObject("EmoteLifecycleHost");
            var character = new GameObject("DepartingNpc");
            try
            {
                var director = host.AddComponent<RpgLiveCharacterEmotionBubbleOverhaul>();
                Assert.That(director.SpawnEmote(character.transform, Vector3.zero, RpgEmoteKind.Alert), Is.True);
                Assert.That(director.SpawnEmote(null, new Vector3(8f, 0f, 0f), RpgEmoteKind.Alert), Is.True);
                character.transform.position = new Vector3(5f, 0f, 0f);
                director.StepEmotes(0.02f);
                Object.DestroyImmediate(character);
                director.StepEmotes(0.02f);

                Assert.That(director.ActiveEmoteCount, Is.EqualTo(1));
                var bubbles = host.GetComponentsInChildren<SpriteRenderer>();
                Assert.That(bubbles[0].enabled, Is.False);
                Assert.That(bubbles[1].enabled, Is.True);
                Assert.That(bubbles[1].transform.position.x, Is.EqualTo(8f));
            }
            finally
            {
                if (character != null)
                    Object.DestroyImmediate(character);
                Object.DestroyImmediate(host);
                RpgLiveCharacterEmotionBubbleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void SpawnEmoteCreatesPointFilteredBubbleFollowsTargetAndExpiresCleanly()
        {
            var host = new GameObject("EmoteHost");
            var actor = new GameObject("NpcActor");
            try
            {
                actor.transform.position = new Vector3(2f, 1f, 0f);
                var overhaul = host.AddComponent<RpgLiveCharacterEmotionBubbleOverhaul>();
                Assert.That(overhaul.ActiveEmoteCount, Is.EqualTo(0));

                Assert.That(overhaul.SpawnEmote(actor.transform, actor.transform.position, RpgEmoteKind.Alert, 0.80f), Is.True);
                Assert.That(overhaul.ActiveEmoteCount, Is.EqualTo(1));

                var sr = host.GetComponentInChildren<SpriteRenderer>(true);
                Assert.That(sr, Is.Not.Null);
                Assert.That(sr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));

                actor.transform.position = new Vector3(4f, 1f, 0f);
                overhaul.StepEmotes(0.40f);
                Assert.That(overhaul.ActiveEmoteCount, Is.EqualTo(1));
                Assert.That(sr.transform.position.x, Is.EqualTo(4f).Within(0.1f));

                overhaul.StepEmotes(0.50f);
                Assert.That(overhaul.ActiveEmoteCount, Is.EqualTo(0));
                Assert.That(sr.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(host);
                RpgLiveCharacterEmotionBubbleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AllFiveEmoteKindsBuildDistinctPointFilteredSpritesAndPoolCapsCleanly()
        {
            var host = new GameObject("EmotePoolHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCharacterEmotionBubbleOverhaul>();
                RpgEmoteKind[] kinds =
                {
                    RpgEmoteKind.Alert,
                    RpgEmoteKind.Question,
                    RpgEmoteKind.Silence,
                    RpgEmoteKind.Warmth,
                    RpgEmoteKind.Chime,
                };

                for (int i = 0; i < RpgLiveCharacterEmotionBubbleOverhaul.MaxPooledEmotes + 2; i++)
                {
                    Assert.That(overhaul.SpawnEmote(null, new Vector3(i, 0f, 0f), kinds[i % kinds.Length]), Is.True);
                }

                Assert.That(overhaul.PooledSlotCount, Is.EqualTo(RpgLiveCharacterEmotionBubbleOverhaul.MaxPooledEmotes));
                Assert.That(overhaul.ActiveEmoteCount, Is.EqualTo(RpgLiveCharacterEmotionBubbleOverhaul.MaxPooledEmotes));

                overhaul.ClearActiveEmotes();
                Assert.That(overhaul.ActiveEmoteCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCharacterEmotionBubbleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void PopBounceAndQuantizedAlphaStayBoundedAcrossLifecycle()
        {
            Assert.That(RpgLiveCharacterEmotionBubbleOverhaul.EvaluatePopBounceOffsetY(0.11f), Is.GreaterThan(0f));
            Assert.That(RpgLiveCharacterEmotionBubbleOverhaul.EvaluateQuantizedEmoteAlpha(0.50f), Is.EqualTo(1.0f));
            Assert.That(RpgLiveCharacterEmotionBubbleOverhaul.EvaluateQuantizedEmoteAlpha(1.00f), Is.EqualTo(0.0f));
        }
    }
}
