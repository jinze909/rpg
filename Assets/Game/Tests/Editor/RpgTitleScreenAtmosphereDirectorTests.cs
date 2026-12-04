using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgTitleScreenAtmosphereDirectorTests
    {
        private GameObject _host;
        private RpgTitleScreenAtmosphereDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("TitleScreenAtmosphereTestHost");
            _director = _host.AddComponent<RpgTitleScreenAtmosphereDirector>();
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
        public void SetAtmosphereMood_BuildsNonBlockingLowOrderOverlayWithPointFilteredTextures()
        {
            _director.SetAtmosphereMood(TitleAtmosphereMood.HarborDusk, 1280f, 720f);

            Assert.That(_director.IsAtmosphereActive, Is.True);
            Assert.That(_director.AtmosphereCanvas, Is.Not.Null);
            Assert.That(_director.AtmosphereCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.AtmosphereCanvas.overrideSorting, Is.True);
            Assert.That(_director.AtmosphereCanvas.sortingOrder, Is.EqualTo(5));
            Assert.That(_director.AtmosphereCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.ActiveMoteCount, Is.EqualTo(RpgTitleScreenAtmosphereDirector.MotePoolSize));

            Graphic[] graphics = _director.AtmosphereCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.EqualTo(RpgTitleScreenAtmosphereDirector.MotePoolSize + 1));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.MoteTexture, Is.Not.Null);
            Assert.That(_director.MoteTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.GlowTexture, Is.Not.Null);
            Assert.That(_director.GlowTexture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void StepAtmosphere_KeepsSubtleHorizonAlphaAndClampsPortraitMotes()
        {
            _director.SetAtmosphereMood(TitleAtmosphereMood.SoundwellDawn, 320f, 800f);
            for (int i = 0; i < 12; i++)
            {
                _director.StepAtmosphere(0.15f, 320f, 800f);
            }

            Assert.That(_director.CurrentMood, Is.EqualTo(TitleAtmosphereMood.SoundwellDawn));
            Assert.That(_director.CurrentHorizonAlpha, Is.InRange(0.05f, 0.17f));

            RectTransform[] rects = _director.AtmosphereCanvas.GetComponentsInChildren<RectTransform>(includeInactive: false);
            foreach (RectTransform rect in rects)
            {
                if (rect.name.StartsWith("AtmosphereMote_"))
                {
                    Assert.That(Mathf.Abs(rect.anchoredPosition.x), Is.LessThanOrEqualTo(160f));
                    Assert.That(Mathf.Abs(rect.anchoredPosition.y), Is.LessThanOrEqualTo(400f));
                }
            }
        }

        [Test]
        public void NonFiniteInputsHideAndCleanup_RemainSafeAndDestroyResources()
        {
            _director.SetAtmosphereMood(TitleAtmosphereMood.WhitewaterStorm, float.NaN, float.PositiveInfinity);
            _director.StepAtmosphere(float.PositiveInfinity, float.NaN, float.NegativeInfinity);

            Assert.That(float.IsNaN(_director.CurrentHorizonAlpha), Is.False);

            _director.HideAtmosphere();
            Assert.That(_director.IsAtmosphereActive, Is.False);
            Assert.That(_director.ActiveMoteCount, Is.EqualTo(0));

            _director.CleanupVisuals();
            Assert.That(_director.AtmosphereCanvas, Is.Null);
            Assert.That(_director.MoteTexture, Is.Null);
            Assert.That(_director.GlowTexture, Is.Null);
        }
    }
}
