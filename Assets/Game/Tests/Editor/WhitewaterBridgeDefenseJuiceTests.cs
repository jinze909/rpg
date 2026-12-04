using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class WhitewaterBridgeDefenseJuiceTests
    {
        [Test]
        public void ProceduralBridgeVfxSpritesArePointFilteredReadableNonRectangles()
        {
            Sprite[] sprites =
            {
                WhitewaterBridgeDefenseJuiceDirector.SlashSprite(),
                WhitewaterBridgeDefenseJuiceDirector.RingSprite(),
                WhitewaterBridgeDefenseJuiceDirector.WardSprite(),
                WhitewaterBridgeDefenseJuiceDirector.SparkSprite(),
            };

            foreach (Sprite s in sprites)
            {
                Assert.That(s, Is.Not.Null);
                Assert.That(s.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(s.texture.GetPixel(0, 0).a, Is.EqualTo(0f));
            }
        }

        [Test]
        public void StrikeAndGuardBurstsAnimateSquashFlashAndRestoreExactFigureState()
        {
            var directorObj = new GameObject("BridgeJuiceTestDirector");
            var figureObj = new GameObject("MockBridgeHero",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var figure = figureObj.GetComponent<Image>();
            Vector3 restScale = new Vector3(-1.2f, 1.1f, 1f);
            Color restColor = new Color(0.88f, 0.86f, 0.90f, 1f);
            figure.rectTransform.localScale = restScale;
            figure.color = restColor;

            try
            {
                var director = directorObj.AddComponent<WhitewaterBridgeDefenseJuiceDirector>();
                director.EnsureOverlayForTest();
                director.TriggerStrikeBurst(new Vector2(120f, 10f), -26f, Color.yellow, figure);
                director.TriggerGuardWard(new Vector2(-120f, 10f));

                Assert.That(director.ActiveBurstCount, Is.EqualTo(2));
                Assert.That(director.ActiveFigureJuiceCount, Is.EqualTo(1));

                foreach (Graphic g in directorObj.GetComponentsInChildren<Graphic>(true))
                    Assert.That(g.raycastTarget, Is.False);

                // Mid-impact: figure flashes pure white and squashes along X / stretches along Y.
                director.StepEffects(0.03f, 0.03f);
                Assert.That(figure.color, Is.EqualTo(Color.white));
                Assert.That(Mathf.Abs(figure.rectTransform.localScale.x), Is.LessThan(Mathf.Abs(restScale.x)));
                Assert.That(figure.rectTransform.localScale.y, Is.GreaterThan(restScale.y));

                // Settlement: exact non-unit rest scale & color restored, zero leaked bursts.
                director.StepEffects(0.5f, 0.53f);
                Assert.That(director.ActiveBurstCount, Is.Zero);
                Assert.That(director.ActiveFigureJuiceCount, Is.Zero);
                Assert.That(figure.rectTransform.localScale, Is.EqualTo(restScale));
                Assert.That(figure.color, Is.EqualTo(restColor));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(directorObj);
                UnityEngine.Object.DestroyImmediate(figureObj);
            }
        }
    }
}
