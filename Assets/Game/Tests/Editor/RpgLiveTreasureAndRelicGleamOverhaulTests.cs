using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveTreasureAndRelicGleamOverhaulTests
    {
        [Test]
        public void IsRelicGleamNameRecognizesCacheAndRelicTokensAndIgnoresUiAndWalls()
        {
            Assert.That(RpgLiveTreasureAndRelicGleamOverhaul.IsRelicGleamName("Harbor_SupplyCache_01"), Is.True);
            Assert.That(RpgLiveTreasureAndRelicGleamOverhaul.IsRelicGleamName("OldGuard_Chest"), Is.True);
            Assert.That(RpgLiveTreasureAndRelicGleamOverhaul.IsRelicGleamName("Soundwell_Shrine"), Is.True);
            Assert.That(RpgLiveTreasureAndRelicGleamOverhaul.IsRelicGleamName("TitleScreenCanvas"), Is.False);
            Assert.That(RpgLiveTreasureAndRelicGleamOverhaul.IsRelicGleamName("CobblestoneFloor"), Is.False);
        }

        [Test]
        public void AttachGleamCreatesPointFilteredStarAndIsIdempotentWithRecursionGuard()
        {
            var chest = new GameObject("HarborChest");
            try
            {
                var bounds = new Bounds(new Vector3(1f, 0.5f, 0f), new Vector3(1f, 1f, 0f));
                Assert.That(RpgLiveTreasureAndRelicGleamOverhaul.AttachGleam(chest.transform, bounds, 0, 7), Is.True);
                Assert.That(RpgLiveTreasureAndRelicGleamOverhaul.AttachGleam(chest.transform, bounds, 0, 7), Is.False);

                Transform gleamTf = chest.transform.Find(RpgLiveTreasureAndRelicGleamOverhaul.GleamNodeName);
                Assert.That(gleamTf, Is.Not.Null);

                var sr = gleamTf.GetComponent<SpriteRenderer>();
                Assert.That(sr, Is.Not.Null);
                Assert.That(sr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(sr.sortingOrder, Is.EqualTo(7));
                Assert.That(RpgLiveTreasureAndRelicGleamOverhaul.AttachGleam(gleamTf, sr.bounds), Is.False);

                var anim = gleamTf.GetComponent<RpgLiveTreasureGleamAnimator>();
                Assert.That(anim, Is.Not.Null);
                anim.StepGleam(0.30f);
                Assert.That(sr.color.a, Is.GreaterThanOrEqualTo(0f).And.LessThanOrEqualTo(1f));
            }
            finally
            {
                Object.DestroyImmediate(chest);
                RpgLiveTreasureAndRelicGleamOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AnchorPhaseDoesNotRequireSessionSpecificObjectIds()
        {
            var anchor = new Vector2(-4f, 2f);
            float phase = RpgLiveTreasureAndRelicGleamOverhaul.ComputeAnchorPhase(anchor);
            Assert.That(phase, Is.GreaterThanOrEqualTo(0f).And.LessThanOrEqualTo(2.4f));
            Assert.That(RpgLiveTreasureAndRelicGleamOverhaul.ComputeAnchorPhase(anchor + Vector2.right * 0.01f),
                Is.EqualTo(phase));
            Assert.That(RpgLiveTreasureAndRelicGleamOverhaul.ComputeAnchorPhase(anchor + Vector2.right / 16f),
                Is.Not.EqualTo(phase));
        }

        [Test]
        public void EvaluateFlashIntensityPeaksAtMidWindowAndStaysZeroOutsideWindow()
        {
            float peak = RpgLiveTreasureGleamAnimator.EvaluateFlashIntensity(RpgLiveTreasureGleamAnimator.FlashWindowSeconds * 0.5f);
            float quiet = RpgLiveTreasureGleamAnimator.EvaluateFlashIntensity(1.5f);

            Assert.That(peak, Is.EqualTo(1.0f));
            Assert.That(quiet, Is.EqualTo(0.0f));
        }
    }
}
