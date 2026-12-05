using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgHealingAuraAndShieldWardDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgHealingAuraAndShieldWardDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgHealingAuraAndShieldWardDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgHealingAuraAndShieldWardDirector.SparkCount + 1));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void TriggerAura_AndStep_AnimatesPointFilteredRingAndSparksThenAutoHides()
        {
            using var director = new RpgHealingAuraAndShieldWardDirector();
            var viewport = new Vector2(1280f, 720f);

            director.TriggerAura(RpgSupportAuraPreset.EmeraldHerbHeal, new Vector2(0.5f, 0.5f), 0.50f);
            director.Step(0.10f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgSupportAuraPreset.EmeraldHerbHeal));
            Assert.That(director.RemainingDuration, Is.EqualTo(0.40f).Within(0.001f));
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.True);

            Image ring = director.OverlayCanvas.transform.Find("SupportAuraRing").GetComponent<Image>();
            Image spark0 = director.OverlayCanvas.transform.Find("SupportAuraSpark_0").GetComponent<Image>();

            Assert.That(ring.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(spark0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(ring.color.a, Is.GreaterThan(0.4f));
            Assert.That(spark0.color.a, Is.GreaterThan(0.4f));

            float startY = spark0.rectTransform.anchoredPosition.y;
            director.Step(0.20f, viewport);
            Assert.That(spark0.rectTransform.anchoredPosition.y, Is.GreaterThan(startY));

            director.Step(0.25f, viewport);
            Assert.That(director.IsActive, Is.False);
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void NarrowPortraitViewport_ClampsAuraAndSupportsAllPresets()
        {
            using var director = new RpgHealingAuraAndShieldWardDirector();
            var portrait = new Vector2(320f, 800f);

            director.TriggerAura(RpgSupportAuraPreset.AmberWardBarrier, new Vector2(0.01f, 0.99f), 0.60f);
            director.Step(0.15f, portrait);

            RectTransform ringRect = director.OverlayCanvas.transform.Find("SupportAuraRing").GetComponent<RectTransform>();
            Assert.That(ringRect.anchoredPosition.x, Is.InRange(18f, portrait.x - 18f));
            Assert.That(ringRect.anchoredPosition.y, Is.InRange(22f, portrait.y - 22f));

            director.TriggerAura(RpgSupportAuraPreset.SeafoamCleansePulse, new Vector2(0.5f, 0.5f), 0.60f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgSupportAuraPreset.SeafoamCleansePulse));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgHealingAuraAndShieldWardDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.TriggerAura(RpgSupportAuraPreset.EmeraldHerbHeal, new Vector2(0.5f, 0.5f), 0.60f);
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
