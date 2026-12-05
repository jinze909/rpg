using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgStormLightningAndRainStreakDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgStormLightningAndRainStreakDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgStormLightningAndRainStreakDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgStormLightningAndRainStreakDirector.StreakCount + 1));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void StartStorm_AndTriggerLightningFlash_AnimatesPointFilteredStreaksAndDecaysCappedFlash()
        {
            using var director = new RpgStormLightningAndRainStreakDirector();
            var viewport = new Vector2(1280f, 720f);

            director.StartStorm(RpgStormWeatherPreset.LinchaoSquallRain, 1f);
            director.TriggerLightningFlash(0.50f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgStormWeatherPreset.LinchaoSquallRain));
            Assert.That(director.LightningFlashAlpha, Is.LessThanOrEqualTo(0.22f));

            Image veil = director.OverlayCanvas.transform.Find("StormLightningVeil").GetComponent<Image>();
            Image streak0 = director.OverlayCanvas.transform.Find("StormRainStreak_0").GetComponent<Image>();

            Assert.That(streak0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(veil.color.a, Is.InRange(0.15f, 0.22f));

            Vector2 posBefore = streak0.rectTransform.anchoredPosition;
            director.Step(0.15f, viewport);
            Vector2 posAfter = streak0.rectTransform.anchoredPosition;

            Assert.That(Vector2.Distance(posBefore, posAfter), Is.GreaterThan(5f));
            Assert.That(director.LightningFlashAlpha, Is.LessThan(0.10f));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsStreaksAndSupportsAllPresets()
        {
            using var director = new RpgStormLightningAndRainStreakDirector();
            var portrait = new Vector2(320f, 800f);

            director.StartStorm(RpgStormWeatherPreset.WhitewaterDownpour, 0.9f);
            director.Step(0.12f, portrait);

            for (int i = 0; i < RpgStormLightningAndRainStreakDirector.StreakCount; i++)
            {
                RectTransform rect = director.OverlayCanvas.transform.Find($"StormRainStreak_{i}").GetComponent<RectTransform>();
                Assert.That(rect.anchoredPosition.x, Is.InRange(8f, portrait.x - 8f));
                Assert.That(rect.anchoredPosition.y, Is.InRange(12f, portrait.y - 12f));
            }

            director.StartStorm(RpgStormWeatherPreset.RedSaltDryLightning, 0.8f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgStormWeatherPreset.RedSaltDryLightning));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgStormLightningAndRainStreakDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.StartStorm(RpgStormWeatherPreset.LinchaoSquallRain, 1f);
            Assert.That(root.activeSelf, Is.True);

            director.Stop();
            Assert.That(director.IsActive, Is.False);
            Assert.That(root.activeSelf, Is.False);

            director.Dispose();
            director.Dispose();
            Assert.That(root == null, Is.True);
        }
    }
}
