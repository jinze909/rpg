using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveSaveSealAndJournalToastOverhaulTests
    {
        [Test]
        public void TriggerToastShowsNonRaycastBlockingPointFilteredBadgeAndExpiresCleanly()
        {
            var host = new GameObject("SaveSealToastHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveSaveSealAndJournalToastOverhaul>();
                Assert.That(overhaul.IsToastVisible, Is.False);

                Assert.That(overhaul.TriggerToast("已封存记录", RpgToastCrestKind.SaveSeal, 1.0f), Is.True);
                overhaul.StepToast(0.25f);
                Assert.That(overhaul.IsToastVisible, Is.True);
                Assert.That(overhaul.CurrentLabel, Is.EqualTo("已封存记录"));

                Graphic[] graphics = host.GetComponentsInChildren<Graphic>(true);
                Assert.That(graphics.Length, Is.GreaterThanOrEqualTo(3));
                for (int i = 0; i < graphics.Length; i++)
                    Assert.That(graphics[i].raycastTarget, Is.False);

                Image[] images = host.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < images.Length; i++)
                    Assert.That(images[i].sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));

                overhaul.StepToast(0.85f);
                Assert.That(overhaul.IsToastVisible, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveSaveSealAndJournalToastOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void JournalQuillToastRejectsBlankLabelsAndClearToastHidesImmediately()
        {
            var host = new GameObject("JournalToastHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveSaveSealAndJournalToastOverhaul>();
                Assert.That(overhaul.TriggerToast("   ", RpgToastCrestKind.JournalQuill), Is.False);
                Assert.That(overhaul.TriggerToast("行记已更新", RpgToastCrestKind.JournalQuill, 2.0f), Is.True);

                overhaul.StepToast(0.40f);
                Assert.That(overhaul.IsToastVisible, Is.True);

                overhaul.ClearToast();
                Assert.That(overhaul.IsToastVisible, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveSaveSealAndJournalToastOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void EvaluateQuantizedToastAlphaHoldsFullMidLifecycleAndFadesToZero()
        {
            Assert.That(RpgLiveSaveSealAndJournalToastOverhaul.EvaluateQuantizedToastAlpha(0.50f), Is.EqualTo(1.0f));
            Assert.That(RpgLiveSaveSealAndJournalToastOverhaul.EvaluateQuantizedToastAlpha(1.00f), Is.EqualTo(0.0f));
        }
    }
}
