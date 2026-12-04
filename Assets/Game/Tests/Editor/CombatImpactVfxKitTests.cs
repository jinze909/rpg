using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class CombatImpactVfxKitTests
    {
        [Test]
        public void ProceduralPixelSpritesUsePointFilteringAndHaveRealSilhouettes()
        {
            Sprite[] sprites =
            {
                CombatImpactVfxKit.SlashArcSprite(),
                CombatImpactVfxKit.ImpactRingSprite(),
                CombatImpactVfxKit.GuardWardSprite(),
                CombatImpactVfxKit.SparkSprite(),
            };

            foreach (Sprite sprite in sprites)
            {
                Assert.That(sprite, Is.Not.Null);
                Assert.That(sprite.texture, Is.Not.Null);
                Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point),
                    sprite.name + " must remain point-filtered pixel art.");
                Assert.That(sprite.texture.GetPixel(0, 0).a, Is.EqualTo(0f),
                    sprite.name + " corner should be transparent rather than a flat solid rectangle.");
            }
        }

        [Test]
        public void SquashStretchConservesVolumeAndSettlesToExactUnitScale()
        {
            Vector2 peak = CombatImpactVfxKit.EvaluateSquashStretch(0.12f, new Vector2(18f, 0f));
            Assert.That(peak.x, Is.LessThan(0.95f), "Horizontal impact should compress along X.");
            Assert.That(peak.y, Is.GreaterThan(1.05f), "Horizontal impact should stretch along Y.");
            Assert.That(peak.x * peak.y, Is.EqualTo(1f).Within(0.02f), "Squash & stretch must conserve volume.");

            Assert.That(CombatImpactVfxKit.EvaluateSquashStretch(1f, new Vector2(18f, 0f)),
                Is.EqualTo(Vector2.one));
            Assert.That(CombatImpactVfxKit.EvaluateSquashStretch(float.NaN, new Vector2(18f, 0f)),
                Is.EqualTo(Vector2.one));
            Assert.That(CombatImpactVfxKit.EvaluateSquashStretch(0.1f, new Vector2(float.PositiveInfinity, 0f)),
                Is.EqualTo(Vector2.one));
        }

        [Test]
        public void HitFlashWeightHoldsPureWhiteOnImpactAndDecaysCleanly()
        {
            Assert.That(CombatImpactVfxKit.EvaluateHitFlashWeight(0f), Is.EqualTo(1f));
            Assert.That(CombatImpactVfxKit.EvaluateHitFlashWeight(0.15f), Is.EqualTo(1f));
            Assert.That(CombatImpactVfxKit.EvaluateHitFlashWeight(0.35f), Is.InRange(0.1f, 0.9f));
            Assert.That(CombatImpactVfxKit.EvaluateHitFlashWeight(0.6f), Is.Zero);
            Assert.That(CombatImpactVfxKit.EvaluateHitFlashWeight(float.NaN), Is.Zero);
        }

        [Test]
        public void BattleClashVfxDirectorSpawnsLayeredPixelSlashAndRestoresNonUnitCardScale()
        {
            var directorRoot = new GameObject("CombatJuiceIntegrationDirector");
            var cardObj = new GameObject("S00 enemy card",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var cardRect = cardObj.GetComponent<RectTransform>();
            var cardImg = cardObj.GetComponent<Image>();
            Vector2 restPos = new Vector2(322f, 144f);
            Vector3 restScale = new Vector3(0.92f, 1.08f, 1f);
            Color restColor = new Color(0.18f, 0.22f, 0.28f, 1f);
            cardRect.anchoredPosition = restPos;
            cardRect.localScale = restScale;
            cardImg.color = restColor;

            try
            {
                var director = directorRoot.AddComponent<BattleClashVfxDirector>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                MethodInfo buildOverlay = typeof(BattleClashVfxDirector).GetMethod("BuildOverlay", flags);
                MethodInfo spawnSlash = typeof(BattleClashVfxDirector).GetMethod("SpawnSlashArc", flags);
                MethodInfo triggerRecoil = typeof(BattleClashVfxDirector).GetMethod("TriggerNamedCardRecoil", flags);
                MethodInfo updateEffects = typeof(BattleClashVfxDirector).GetMethod("UpdateEffects", flags);
                MethodInfo updateRecoils = typeof(BattleClashVfxDirector).GetMethod("UpdateRecoils", flags);

                buildOverlay.Invoke(director, null);
                spawnSlash.Invoke(director, new object[] { restPos, -32f, new Color(1f, 0.88f, 0.48f, 0.95f) });
                triggerRecoil.Invoke(director, new object[] { "S00 enemy card", new Vector2(18f, 0f), Color.yellow });

                Image[] fxImages = directorRoot.GetComponentsInChildren<Image>(true);
                // 1 crescent arc + 1 hot core + 1 shockwave ring + 8 pixel sparks = 11 layered sprites.
                Assert.That(fxImages.Length, Is.EqualTo(11));
                foreach (Image fxImage in fxImages)
                {
                    Assert.That(fxImage.sprite, Is.Not.Null, fxImage.name + " should use a pixel VFX sprite.");
                    Assert.That(fxImage.raycastTarget, Is.False);
                }

                // Mid-impact frame: card should squash/stretch and flash toward white.
                updateEffects.Invoke(director, new object[] { 0.04f });
                updateRecoils.Invoke(director, new object[] { 0.04f });
                Assert.That(cardRect.localScale.x, Is.LessThan(restScale.x));
                Assert.That(cardRect.localScale.y, Is.GreaterThan(restScale.y));
                Assert.That(cardImg.color.r, Is.GreaterThan(0.75f));

                // Settlement: exact non-unit rest scale, position, and color restored.
                updateEffects.Invoke(director, new object[] { 0.5f });
                updateRecoils.Invoke(director, new object[] { 0.5f });
                Assert.That(cardRect.anchoredPosition, Is.EqualTo(restPos));
                Assert.That(cardRect.localScale, Is.EqualTo(restScale));
                Assert.That(cardImg.color, Is.EqualTo(restColor));
            }
            finally
            {
                Object.DestroyImmediate(directorRoot);
                Object.DestroyImmediate(cardObj);
            }
        }
    }
}
