using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgTreasureGleamAndDiscoveryBurstDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgTreasureGleamAndDiscoveryBurstDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgTreasureGleamAndDiscoveryBurstDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgTreasureGleamAndDiscoveryBurstDirector.SparkCount + 1));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void TriggerDiscovery_AndStep_ExpandsPointFilteredSparksThenAutoHides()
        {
            using var director = new RpgTreasureGleamAndDiscoveryBurstDirector();
            var viewport = new Vector2(1280f, 720f);

            director.TriggerDiscovery(RpgDiscoveryGleamPreset.SupplyCacheGold, new Vector2(0.5f, 0.5f), 0.50f);
            director.Step(0.05f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgDiscoveryGleamPreset.SupplyCacheGold));
            Assert.That(director.RemainingDuration, Is.EqualTo(0.45f).Within(0.001f));
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.True);

            Image gleam = director.OverlayCanvas.transform.Find("DiscoveryGleamStar").GetComponent<Image>();
            Image spark0 = director.OverlayCanvas.transform.Find("DiscoveryBurstSpark_0").GetComponent<Image>();

            Assert.That(gleam.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(spark0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(gleam.color.a, Is.GreaterThan(0.5f));
            Assert.That(spark0.color.a, Is.GreaterThan(0.4f));

            Vector2 center = gleam.rectTransform.anchoredPosition;
            float distEarly = Vector2.Distance(center, spark0.rectTransform.anchoredPosition);
            director.Step(0.20f, viewport);
            float distLater = Vector2.Distance(center, spark0.rectTransform.anchoredPosition);
            Assert.That(distLater, Is.GreaterThan(distEarly));

            director.Step(0.25f, viewport);
            director.Step(0.05f, viewport);
            Assert.That(director.IsActive, Is.False);
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void NarrowPortraitViewport_ClampsAnchorAndSupportsAllPresets()
        {
            using var director = new RpgTreasureGleamAndDiscoveryBurstDirector();
            var portrait = new Vector2(320f, 800f);

            director.TriggerDiscovery(RpgDiscoveryGleamPreset.LandmarkBeaconCyan, new Vector2(0.01f, 0.99f), 0.50f);
            director.Step(0.10f, portrait);

            RectTransform gleamRect = director.OverlayCanvas.transform.Find("DiscoveryGleamStar").GetComponent<RectTransform>();
            Assert.That(gleamRect.anchoredPosition.x, Is.InRange(18f, portrait.x - 18f));
            Assert.That(gleamRect.anchoredPosition.y, Is.InRange(22f, portrait.y - 22f));

            director.TriggerDiscovery(RpgDiscoveryGleamPreset.StoryClueIvory, new Vector2(0.5f, 0.5f), 0.50f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgDiscoveryGleamPreset.StoryClueIvory));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgTreasureGleamAndDiscoveryBurstDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.TriggerDiscovery(RpgDiscoveryGleamPreset.SupplyCacheGold, new Vector2(0.5f, 0.5f), 0.55f);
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
