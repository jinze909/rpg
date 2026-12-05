using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgFireflyAndMistWispDirectorTests
    {
        [Test]
        public void FireflyAndMistWispDirector_StartsInactiveAndNonBlockingWithRootSortingOrder()
        {
            using (var director = new RpgFireflyAndMistWispDirector())
            {
                Assert.IsFalse(director.IsVisible);
                Assert.IsFalse(director.RootObject.activeSelf);
                Assert.IsNotNull(director.OverlayCanvas);
                Assert.IsTrue(director.OverlayCanvas.isRootCanvas);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, director.OverlayCanvas.renderMode);
                Assert.AreEqual(RpgFireflyAndMistWispDirector.DefaultSortingOrder, director.OverlayCanvas.sortingOrder);
                Assert.IsTrue(director.OverlayCanvas.pixelPerfect);
                Assert.IsNull(director.RootObject.GetComponent<GraphicRaycaster>());

                Graphic[] graphics = director.RootObject.GetComponentsInChildren<Graphic>(true);
                Assert.AreEqual(
                    RpgFireflyAndMistWispDirector.WispCount + RpgFireflyAndMistWispDirector.MistBandCount,
                    graphics.Length);

                for (int i = 0; i < graphics.Length; i++)
                {
                    Assert.IsFalse(graphics[i].raycastTarget, "Ambient particle graphics must never intercept input.");
                    if (graphics[i] is Image img && img.sprite != null && img.sprite.texture != null)
                    {
                        Assert.AreEqual(FilterMode.Point, img.sprite.texture.filterMode);
                    }
                }
            }
        }

        [Test]
        public void FireflyAndMistWispDirector_ShowAndStepDriftsWispsAndPulsesAlphaAcrossPresets()
        {
            using (var director = new RpgFireflyAndMistWispDirector())
            {
                director.Show(RpgFireflyMistPreset.SoundwellDusk, 1f);
                Assert.IsTrue(director.IsVisible);
                Assert.IsTrue(director.RootObject.activeSelf);

                Vector2 initialAnchor = director.GetWispAnchor(0);
                for (int i = 0; i < 4; i++)
                {
                    director.Step(0.2f);
                }

                Assert.Greater(director.CurrentIntensity, 0.95f);
                Assert.Greater(director.GetWispColor(0).a, 0.25f);
                Vector2 driftedAnchor = director.GetWispAnchor(0);
                Assert.Greater(Vector2.Distance(initialAnchor, driftedAnchor), 0.002f);

                Color duskColor = director.GetWispColor(0);

                director.Show(RpgFireflyMistPreset.HarborFog, 0.9f);
                director.Step(0.2f);
                Color fogColor = director.GetWispColor(0);
                Assert.AreNotEqual(duskColor.r, fogColor.r);

                director.Show(RpgFireflyMistPreset.ShrineMoonlight, 0.85f);
                director.Step(0.2f);
                Color moonlightColor = director.GetWispColor(0);
                Assert.AreNotEqual(duskColor.b, moonlightColor.b);
                Assert.AreEqual(RpgFireflyMistPreset.ShrineMoonlight, director.ActivePreset);
            }
        }

        [Test]
        public void FireflyAndMistWispDirector_HideFadesOutCleanlyAndDeactivatesRoot()
        {
            using (var director = new RpgFireflyAndMistWispDirector())
            {
                director.Show(RpgFireflyMistPreset.ShrineMoonlight, 1f);
                for (int i = 0; i < 4; i++)
                {
                    director.Step(0.2f);
                }

                Assert.IsTrue(director.IsVisible);
                director.Hide(immediate: false);

                for (int i = 0; i < 4; i++)
                {
                    director.Step(0.2f);
                }

                Assert.IsFalse(director.IsVisible);
                Assert.IsFalse(director.RootObject.activeSelf);
                Assert.AreEqual(0f, director.CurrentIntensity, 0.001f);

                director.Show(RpgFireflyMistPreset.HarborFog, 1f);
                director.Step(0.2f);
                Assert.IsTrue(director.RootObject.activeSelf);

                director.Hide(immediate: true);
                Assert.IsFalse(director.IsVisible);
                Assert.IsFalse(director.RootObject.activeSelf);
            }
        }

        [Test]
        public void FireflyAndMistWispDirector_ClampsLayoutForNarrowPortraitAndDisposesCleanly()
        {
            var director = new RpgFireflyAndMistWispDirector();
            director.Show(RpgFireflyMistPreset.SoundwellDusk, 1f);
            director.ApplyViewportAspect(320f, 800f);

            for (int i = 0; i < 5; i++)
            {
                director.Step(0.2f);
            }

            for (int i = 0; i < RpgFireflyAndMistWispDirector.WispCount; i++)
            {
                Vector2 anchor = director.GetWispAnchor(i);
                Assert.GreaterOrEqual(anchor.x, 0.05f);
                Assert.LessOrEqual(anchor.x, 0.95f);
                Assert.GreaterOrEqual(anchor.y, 0.15f);
                Assert.LessOrEqual(anchor.y, 0.85f);
            }

            for (int i = 0; i < RpgFireflyAndMistWispDirector.MistBandCount; i++)
            {
                Vector2 anchor = director.GetMistBandAnchor(i);
                Assert.GreaterOrEqual(anchor.x, 0.05f);
                Assert.LessOrEqual(anchor.x, 0.95f);
                Assert.GreaterOrEqual(anchor.y, 0.10f);
                Assert.LessOrEqual(anchor.y, 0.45f);
            }

            director.ApplyViewportAspect(1280f, 720f);
            director.Step(0.2f);

            director.Dispose();
            Assert.IsTrue(director.IsDisposed);
            Assert.IsFalse(director.IsVisible);
        }
    }
}
