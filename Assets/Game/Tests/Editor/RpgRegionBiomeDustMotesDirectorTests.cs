using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgRegionBiomeDustMotesDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgRegionBiomeDustMotesDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgRegionBiomeDustMotesDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgRegionBiomeDustMotesDirector.MoteCount * 2));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void StartMotes_AndStep_DriftsPointFilteredSpritesDeterministically()
        {
            using var director = new RpgRegionBiomeDustMotesDirector();
            var viewport = new Vector2(1280f, 720f);

            director.StartMotes(RpgBiomeDustMotePreset.RedSaltCrystalHaze, 1f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgBiomeDustMotePreset.RedSaltCrystalHaze));
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.True);

            Image core0 = director.OverlayCanvas.transform.Find("BiomeMoteCore_0").GetComponent<Image>();
            Image glow0 = director.OverlayCanvas.transform.Find("BiomeMoteGlow_0").GetComponent<Image>();

            Assert.That(core0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(glow0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(core0.color.a, Is.GreaterThan(0.35f));
            Assert.That(glow0.color.a, Is.GreaterThan(0.12f));

            Vector2 initialPos = core0.rectTransform.anchoredPosition;
            director.Step(0.25f, viewport);
            director.Step(0.25f, viewport);
            director.Step(0.25f, viewport);
            Vector2 movedPos = core0.rectTransform.anchoredPosition;

            Assert.That(Vector2.Distance(initialPos, movedPos), Is.GreaterThan(2f));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsAllMotesAndSupportsPresetSwitching()
        {
            using var director = new RpgRegionBiomeDustMotesDirector();
            var portrait = new Vector2(320f, 800f);

            director.StartMotes(RpgBiomeDustMotePreset.WhitewaterMistSpray, 0.9f);
            director.Step(0.2f, portrait);

            for (int i = 0; i < RpgRegionBiomeDustMotesDirector.MoteCount; i++)
            {
                RectTransform coreRect = director.OverlayCanvas.transform.Find($"BiomeMoteCore_{i}").GetComponent<RectTransform>();
                Assert.That(coreRect.anchoredPosition.x, Is.InRange(10f, portrait.x - 10f));
                Assert.That(coreRect.anchoredPosition.y, Is.InRange(16f, portrait.y - 16f));
            }

            director.StartMotes(RpgBiomeDustMotePreset.SoundwellMineralDust, 0.7f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgBiomeDustMotePreset.SoundwellMineralDust));
            Assert.That(director.ActiveIntensity, Is.EqualTo(0.7f).Within(0.001f));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgRegionBiomeDustMotesDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.StartMotes(RpgBiomeDustMotePreset.RedSaltCrystalHaze, 1f);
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
