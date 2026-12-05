using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgFootprintAndWetSplashTrailDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgFootprintAndWetSplashTrailDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgFootprintAndWetSplashTrailDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgFootprintAndWetSplashTrailDirector.TrailMarkCount * 2));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void RecordStep_AndStep_ExpandsPointFilteredSplashRingAndFadesOut()
        {
            using var director = new RpgFootprintAndWetSplashTrailDirector();
            var viewport = new Vector2(1280f, 720f);

            director.RecordStep(RpgFootprintTrailPreset.HarborRainPuddle, new Vector2(0.5f, 0.4f), new Vector2(1f, 0f), 1f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.LastPreset, Is.EqualTo(RpgFootprintTrailPreset.HarborRainPuddle));

            Image print0 = director.OverlayCanvas.transform.Find("FootprintMark_0").GetComponent<Image>();
            Image splash0 = director.OverlayCanvas.transform.Find("FootprintSplash_0").GetComponent<Image>();

            Assert.That(print0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(splash0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));

            float startWidth = splash0.rectTransform.sizeDelta.x;
            float startAlpha = splash0.color.a;
            Assert.That(startAlpha, Is.GreaterThan(0.50f));

            director.Step(0.25f, viewport);
            Assert.That(splash0.rectTransform.sizeDelta.x, Is.GreaterThan(startWidth));
            Assert.That(splash0.color.a, Is.LessThan(startAlpha));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsTrailMarksAndSupportsAllPresets()
        {
            using var director = new RpgFootprintAndWetSplashTrailDirector();
            var portrait = new Vector2(320f, 800f);

            director.RecordStep(RpgFootprintTrailPreset.CoastalSandbar, new Vector2(0.01f, 0.01f), Vector2.up, 0.9f);
            director.Step(0.1f, portrait);

            RectTransform printRect = director.OverlayCanvas.transform.Find("FootprintMark_0").GetComponent<RectTransform>();
            Assert.That(printRect.anchoredPosition.x, Is.InRange(12f, portrait.x - 12f));
            Assert.That(printRect.anchoredPosition.y, Is.InRange(12f, portrait.y - 12f));

            director.RecordStep(RpgFootprintTrailPreset.MeadowDewPath, new Vector2(0.5f, 0.4f), Vector2.right, 1f);
            Assert.That(director.LastPreset, Is.EqualTo(RpgFootprintTrailPreset.MeadowDewPath));
        }

        [Test]
        public void ClearTrail_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgFootprintAndWetSplashTrailDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.RecordStep(RpgFootprintTrailPreset.HarborRainPuddle, new Vector2(0.5f, 0.4f), Vector2.right, 1f);
            Assert.That(root.activeSelf, Is.True);

            director.ClearTrail();
            Assert.That(director.IsActive, Is.False);
            Assert.That(root.activeSelf, Is.False);

            director.Dispose();
            director.Dispose();
            Assert.That(root == null, Is.True);
        }
    }
}
