using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLanternSweepAndShadowVignetteDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgLanternSweepAndShadowVignetteDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgLanternSweepAndShadowVignetteDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(5));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void StartLighting_AndSetFocus_MovesPointFilteredPoolAndCornerShadows()
        {
            using var director = new RpgLanternSweepAndShadowVignetteDirector();
            var viewport = new Vector2(1280f, 720f);

            director.StartLighting(RpgLanternShadowPreset.SoundwellWarmPool, new Vector2(0.35f, 0.45f), 1f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgLanternShadowPreset.SoundwellWarmPool));
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.True);

            Image pool = director.OverlayCanvas.transform.Find("LanternFocusPool").GetComponent<Image>();
            Image corner = director.OverlayCanvas.transform.Find("ShadowVignetteBottomLeft").GetComponent<Image>();

            Assert.That(pool.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(corner.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(pool.color.a, Is.GreaterThan(0.15f));
            Assert.That(corner.color.a, Is.GreaterThan(0.25f));

            float startX = pool.rectTransform.anchoredPosition.x;
            director.SetFocus(new Vector2(0.75f, 0.55f));
            director.Step(0.15f, viewport);
            Assert.That(pool.rectTransform.anchoredPosition.x, Is.GreaterThan(startX + 200f));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsPoolAndSupportsAllPresets()
        {
            using var director = new RpgLanternSweepAndShadowVignetteDirector();
            var portrait = new Vector2(320f, 800f);

            director.StartLighting(RpgLanternShadowPreset.MineShaftTorchCone, new Vector2(0.01f, 0.99f), 0.9f);
            director.Step(0.15f, portrait);

            RectTransform poolRect = director.OverlayCanvas.transform.Find("LanternFocusPool").GetComponent<RectTransform>();
            Assert.That(poolRect.anchoredPosition.x, Is.InRange(18f, portrait.x - 18f));
            Assert.That(poolRect.anchoredPosition.y, Is.InRange(22f, portrait.y - 22f));

            director.StartLighting(RpgLanternShadowPreset.LinchaoMoonlitMist, new Vector2(0.5f, 0.5f), 0.8f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgLanternShadowPreset.LinchaoMoonlitMist));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgLanternSweepAndShadowVignetteDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.StartLighting(RpgLanternShadowPreset.SoundwellWarmPool, new Vector2(0.5f, 0.5f), 1f);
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
