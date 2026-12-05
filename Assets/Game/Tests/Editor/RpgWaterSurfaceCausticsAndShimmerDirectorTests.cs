using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWaterSurfaceCausticsAndShimmerDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgWaterSurfaceCausticsAndShimmerDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgWaterSurfaceCausticsAndShimmerDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            int expectedCount = RpgWaterSurfaceCausticsAndShimmerDirector.CausticBandCount
                                + RpgWaterSurfaceCausticsAndShimmerDirector.SparkleCount;
            Assert.That(images.Length, Is.EqualTo(expectedCount));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void StartCaustics_AndStep_DriftsPointFilteredBandsAndSparkles()
        {
            using var director = new RpgWaterSurfaceCausticsAndShimmerDirector();
            var viewport = new Vector2(1280f, 720f);

            director.StartCaustics(RpgWaterCausticsPreset.HarborSunlit, new Vector2(0.5f, 0.24f), 1f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgWaterCausticsPreset.HarborSunlit));

            Image band0 = director.OverlayCanvas.transform.Find("WaterCausticBand_0").GetComponent<Image>();
            Image sparkle0 = director.OverlayCanvas.transform.Find("WaterShimmerSparkle_0").GetComponent<Image>();

            Assert.That(band0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(sparkle0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(band0.color.a, Is.GreaterThan(0.20f));

            float startX = band0.rectTransform.anchoredPosition.x;
            director.Step(0.35f, viewport);
            Assert.That(Mathf.Abs(band0.rectTransform.anchoredPosition.x - startX), Is.GreaterThan(0.5f));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsWithinBoundsAndSupportsAllPresets()
        {
            using var director = new RpgWaterSurfaceCausticsAndShimmerDirector();
            var portrait = new Vector2(320f, 800f);

            director.StartCaustics(RpgWaterCausticsPreset.MoonlitTide, new Vector2(0.01f, 0.01f), 0.9f);
            director.Step(0.2f, portrait);

            RectTransform bandRect = director.OverlayCanvas.transform.Find("WaterCausticBand_0").GetComponent<RectTransform>();
            Assert.That(bandRect.anchoredPosition.x, Is.InRange(8f, portrait.x - 8f));
            Assert.That(bandRect.anchoredPosition.y, Is.InRange(8f, portrait.y - 8f));

            director.StartCaustics(RpgWaterCausticsPreset.ShallowLagoon, new Vector2(0.5f, 0.25f), 0.85f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgWaterCausticsPreset.ShallowLagoon));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgWaterSurfaceCausticsAndShimmerDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.StartCaustics(RpgWaterCausticsPreset.HarborSunlit, new Vector2(0.5f, 0.22f), 1f);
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
