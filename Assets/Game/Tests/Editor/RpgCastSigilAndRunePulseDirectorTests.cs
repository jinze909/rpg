using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCastSigilAndRunePulseDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgCastSigilAndRunePulseDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgCastSigilAndRunePulseDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgCastSigilAndRunePulseDirector.RunePipCount + 1));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void StartChannel_AndStep_SpinsPointFilteredSigilAndOrbitsRunes()
        {
            using var director = new RpgCastSigilAndRunePulseDirector();
            var viewport = new Vector2(1280f, 720f);

            director.StartChannel(RpgCastSigilPreset.SoundwellResonanceGold, new Vector2(0.5f, 0.5f), 0.25f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgCastSigilPreset.SoundwellResonanceGold));
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.True);

            Image sigil = director.OverlayCanvas.transform.Find("CastSigilRing").GetComponent<Image>();
            Image rune0 = director.OverlayCanvas.transform.Find("CastSigilRune_0").GetComponent<Image>();

            Assert.That(sigil.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(rune0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));

            float startSize = sigil.rectTransform.sizeDelta.x;
            Vector2 startRunePos = rune0.rectTransform.anchoredPosition;

            director.SetChannelProgress(0.95f);
            director.Step(0.25f, viewport);

            Assert.That(sigil.rectTransform.sizeDelta.x, Is.GreaterThan(startSize));
            Assert.That(Vector2.Distance(startRunePos, rune0.rectTransform.anchoredPosition), Is.GreaterThan(2f));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsSigilAndSupportsAllPresets()
        {
            using var director = new RpgCastSigilAndRunePulseDirector();
            var portrait = new Vector2(320f, 800f);

            director.StartChannel(RpgCastSigilPreset.TideBeaconAzure, new Vector2(0.01f, 0.99f), 0.6f);
            director.Step(0.10f, portrait);

            RectTransform sigilRect = director.OverlayCanvas.transform.Find("CastSigilRing").GetComponent<RectTransform>();
            Assert.That(sigilRect.anchoredPosition.x, Is.InRange(20f, portrait.x - 20f));
            Assert.That(sigilRect.anchoredPosition.y, Is.InRange(24f, portrait.y - 24f));

            director.StartChannel(RpgCastSigilPreset.SaltCurseCrimson, new Vector2(0.5f, 0.5f), 0.8f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgCastSigilPreset.SaltCurseCrimson));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgCastSigilAndRunePulseDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.StartChannel(RpgCastSigilPreset.SoundwellResonanceGold, new Vector2(0.5f, 0.5f), 0.5f);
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
