using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgDistantSeabirdAndCloudDriftDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgDistantSeabirdAndCloudDriftDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgDistantSeabirdAndCloudDriftDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgDistantSeabirdAndCloudDriftDirector.CloudCount + RpgDistantSeabirdAndCloudDriftDirector.BirdCount));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void StartHorizon_AndStep_DriftsCloudsAndFlapsPointFilteredSeabirds()
        {
            using var director = new RpgDistantSeabirdAndCloudDriftDirector();
            var viewport = new Vector2(1280f, 720f);

            director.StartHorizon(RpgSkyHorizonPreset.LinchaoMorningGulls, 1f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgSkyHorizonPreset.LinchaoMorningGulls));

            Image cloud0 = director.OverlayCanvas.transform.Find("HorizonCloud_0").GetComponent<Image>();
            Image bird0 = director.OverlayCanvas.transform.Find("HorizonSeabird_0").GetComponent<Image>();

            Assert.That(cloud0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(bird0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));

            Sprite initialBirdSprite = bird0.sprite;
            float startBirdX = bird0.rectTransform.anchoredPosition.x;

            director.Step(0.20f, viewport);
            director.Step(0.20f, viewport);

            Assert.That(bird0.rectTransform.anchoredPosition.x, Is.GreaterThan(startBirdX));
            Assert.That(bird0.sprite, Is.Not.SameAs(initialBirdSprite));
        }

        [Test]
        public void NarrowPortraitViewport_KeepsHorizonInUpperSkyBandAndSupportsAllPresets()
        {
            using var director = new RpgDistantSeabirdAndCloudDriftDirector();
            var portrait = new Vector2(320f, 800f);

            director.StartHorizon(RpgSkyHorizonPreset.RedSaltGoldenHaze, 0.9f);
            director.Step(0.15f, portrait);

            RectTransform birdRect = director.OverlayCanvas.transform.Find("HorizonSeabird_0").GetComponent<RectTransform>();
            Assert.That(birdRect.anchoredPosition.x, Is.InRange(12f, portrait.x - 12f));
            Assert.That(birdRect.anchoredPosition.y, Is.InRange(portrait.y * 0.65f, portrait.y * 0.96f));

            director.StartHorizon(RpgSkyHorizonPreset.WhitewaterMistCanopy, 0.85f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgSkyHorizonPreset.WhitewaterMistCanopy));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgDistantSeabirdAndCloudDriftDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.StartHorizon(RpgSkyHorizonPreset.LinchaoMorningGulls, 1f);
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
