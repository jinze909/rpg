using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCompassWindVaneRibbonDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgCompassWindVaneRibbonDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgCompassWindVaneRibbonDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(3));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void ShowRibbon_AndSetHeading_SmoothlyTracksBearingWithPointFilteredSprites()
        {
            using var director = new RpgCompassWindVaneRibbonDirector();
            var viewport = new Vector2(1280f, 720f);

            director.ShowRibbon(RpgWindVanePreset.HarborEastBreeze, 45f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgWindVanePreset.HarborEastBreeze));
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.True);

            Image ribbon = director.OverlayCanvas.transform.Find("WindVaneRibbonBackdrop").GetComponent<Image>();
            Image ticks = director.OverlayCanvas.transform.Find("WindVaneCompassTicks").GetComponent<Image>();
            Image needle = director.OverlayCanvas.transform.Find("WindVaneBearingNeedle").GetComponent<Image>();

            Assert.That(ribbon.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(ticks.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(needle.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));

            float startNeedleX = needle.rectTransform.anchoredPosition.x;
            director.SetHeading(270f);
            director.Step(0.25f, viewport);
            director.Step(0.25f, viewport);
            float movedNeedleX = needle.rectTransform.anchoredPosition.x;

            Assert.That(movedNeedleX, Is.GreaterThan(startNeedleX));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsRibbonWidthAndSupportsPresetSwitching()
        {
            using var director = new RpgCompassWindVaneRibbonDirector();
            var portrait = new Vector2(320f, 800f);

            director.ShowRibbon(RpgWindVanePreset.RedSaltDryGust, 180f);
            director.Step(0.15f, portrait);

            RectTransform ribbonRect = director.OverlayCanvas.transform.Find("WindVaneRibbonBackdrop").GetComponent<RectTransform>();
            Assert.That(ribbonRect.sizeDelta.x, Is.LessThanOrEqualTo(portrait.x - 32f));

            director.ShowRibbon(RpgWindVanePreset.SoundwellCalmDraft, 315f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgWindVanePreset.SoundwellCalmDraft));
            Assert.That(director.TargetHeadingDegrees, Is.EqualTo(315f).Within(0.001f));
        }

        [Test]
        public void Hide_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgCompassWindVaneRibbonDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.ShowRibbon(RpgWindVanePreset.HarborEastBreeze, 90f);
            Assert.That(root.activeSelf, Is.True);

            director.Hide();
            Assert.That(director.IsActive, Is.False);
            Assert.That(root.activeSelf, Is.False);

            director.Dispose();
            director.Dispose();
            Assert.That(root == null, Is.True);
        }
    }
}
