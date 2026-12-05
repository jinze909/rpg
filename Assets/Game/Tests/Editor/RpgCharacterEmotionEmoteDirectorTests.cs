using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCharacterEmotionEmoteDirectorTests
    {
        private GameObject _host;
        private RpgCharacterEmotionEmoteDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("CharacterEmotionEmoteTestHost");
            _director = _host.AddComponent<RpgCharacterEmotionEmoteDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_director != null)
            {
                _director.CleanupVisuals();
            }

            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        [Test]
        public void ShowEmote_BuildsNonBlockingRootOverlayWithPointFilteredSpritesForAllKinds()
        {
            CharacterEmoteKind[] kinds =
            {
                CharacterEmoteKind.Alert,
                CharacterEmoteKind.Question,
                CharacterEmoteKind.Sweatdrop,
                CharacterEmoteKind.Resolve,
                CharacterEmoteKind.Heartbeat
            };

            foreach (CharacterEmoteKind kind in kinds)
            {
                _director.ShowEmoteAtViewport(kind, new Vector2(0.5f, 0.6f));
                Assert.That(_director.IsEmoteVisible, Is.True);
                Assert.That(_director.CurrentEmoteTexture, Is.Not.Null);
                Assert.That(_director.CurrentEmoteTexture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(_director.CurrentEmoteTexture.width, Is.EqualTo(11));
                Assert.That(_director.CurrentEmoteTexture.height, Is.EqualTo(11));
            }

            Assert.That(_director.CachedTextureCount, Is.EqualTo(5));
            Assert.That(_director.EmoteCanvas, Is.Not.Null);
            Assert.That(_director.EmoteCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.EmoteCanvas.isRootCanvas, Is.True);
            Assert.That(_director.EmoteCanvas.sortingOrder, Is.EqualTo(158));
            Assert.That(_director.EmoteCanvas.GetComponent<GraphicRaycaster>(), Is.Null);

            Graphic[] graphics = _director.EmoteCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThan(0));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }
        }

        [Test]
        public void StepEmote_BouncesScaleHoldsFadesAndDismisses()
        {
            _director.ShowEmoteAtViewport(CharacterEmoteKind.Resolve, new Vector2(0.5f, 0.55f), durationSeconds: 1.0f);

            _director.StepEmote(0.14f, 1280f, 720f);
            Assert.That(_director.IsEmoteVisible, Is.True);
            Assert.That(_director.CurrentScale, Is.GreaterThan(1.05f));

            _director.StepEmote(0.20f, 1280f, 720f);
            Assert.That(_director.CurrentScale, Is.EqualTo(1.0f).Within(0.01f));
            Assert.That(_director.CurrentAlpha, Is.EqualTo(1.0f).Within(0.01f));

            _director.StepEmote(0.25f, 1280f, 720f);
            _director.StepEmote(0.25f, 1280f, 720f);
            Assert.That(_director.IsEmoteVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.LessThan(0.65f));

            _director.StepEmote(0.25f, 1280f, 720f);
            Assert.That(_director.IsEmoteVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void ViewportClampAndNonFiniteInputs_RemainWithinSafeBounds()
        {
            Vector2 portraitLow = RpgCharacterEmotionEmoteDirector.ClampBubbleScreenPosition(
                new Vector2(-0.5f, -0.5f), 320f, 800f);
            Vector2 portraitHigh = RpgCharacterEmotionEmoteDirector.ClampBubbleScreenPosition(
                new Vector2(1.5f, 1.5f), 320f, 800f);

            Assert.That(portraitLow.x, Is.GreaterThanOrEqualTo(18f));
            Assert.That(portraitLow.y, Is.GreaterThanOrEqualTo(18f));
            Assert.That(portraitHigh.x, Is.LessThanOrEqualTo(302f));
            Assert.That(portraitHigh.y, Is.LessThanOrEqualTo(782f));

            _director.ShowEmoteAtViewport(
                CharacterEmoteKind.Alert,
                new Vector2(float.NaN, float.PositiveInfinity),
                durationSeconds: float.NaN);
            _director.StepEmote(float.PositiveInfinity, float.NaN, float.NegativeInfinity);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);
            Assert.That(float.IsNaN(_director.CurrentScale), Is.False);
        }

        [Test]
        public void CleanupVisuals_DisposesCanvasAndCachedTexturesSafely()
        {
            _director.ShowEmoteAtViewport(CharacterEmoteKind.Heartbeat, new Vector2(0.5f, 0.6f));
            Assert.That(_director.CachedTextureCount, Is.EqualTo(1));

            _director.CleanupVisuals();
            Assert.That(_director.EmoteCanvas, Is.Null);
            Assert.That(_director.CurrentEmoteTexture, Is.Null);
            Assert.That(_director.CachedTextureCount, Is.EqualTo(0));
            Assert.That(_director.IsEmoteVisible, Is.False);
        }
    }
}
