using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCampfireEmberRiseAndWarmGlowDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgCampfireEmberRiseAndWarmGlowDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgCampfireEmberRiseAndWarmGlowDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgCampfireEmberRiseAndWarmGlowDirector.EmberCount + 1));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void StartEmbers_AndStep_RisesPointFilteredEmbersAboveHearth()
        {
            using var director = new RpgCampfireEmberRiseAndWarmGlowDirector();
            var viewport = new Vector2(1280f, 720f);

            director.StartEmbers(RpgCampfireEmberPreset.HearthAmberEmbers, new Vector2(0.5f, 0.25f), 1f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgCampfireEmberPreset.HearthAmberEmbers));

            Image glow = director.OverlayCanvas.transform.Find("CampfireWarmGlowPool").GetComponent<Image>();
            Image ember0 = director.OverlayCanvas.transform.Find("CampfireEmber_0").GetComponent<Image>();

            Assert.That(glow.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(ember0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(glow.color.a, Is.GreaterThan(0.20f));

            float startY = ember0.rectTransform.anchoredPosition.y;
            director.Step(0.25f, viewport);
            Assert.That(ember0.rectTransform.anchoredPosition.y, Is.GreaterThan(startY));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsHearthAndSupportsAllPresets()
        {
            using var director = new RpgCampfireEmberRiseAndWarmGlowDirector();
            var portrait = new Vector2(320f, 800f);

            director.StartEmbers(RpgCampfireEmberPreset.BrazierCoalSparks, new Vector2(0.01f, 0.01f), 0.9f);
            director.Step(0.15f, portrait);

            RectTransform glowRect = director.OverlayCanvas.transform.Find("CampfireWarmGlowPool").GetComponent<RectTransform>();
            Assert.That(glowRect.anchoredPosition.x, Is.InRange(16f, portrait.x - 16f));
            Assert.That(glowRect.anchoredPosition.y, Is.InRange(18f, portrait.y - 18f));

            director.StartEmbers(RpgCampfireEmberPreset.DriftwoodWatchFire, new Vector2(0.5f, 0.3f), 0.85f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgCampfireEmberPreset.DriftwoodWatchFire));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgCampfireEmberRiseAndWarmGlowDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.StartEmbers(RpgCampfireEmberPreset.HearthAmberEmbers, new Vector2(0.5f, 0.3f), 1f);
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
