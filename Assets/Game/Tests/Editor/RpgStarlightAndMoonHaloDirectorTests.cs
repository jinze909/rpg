using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgStarlightAndMoonHaloDirectorTests
    {
        [Test]
        public void StarlightAndMoonHaloDirector_StartsInactiveAndNonBlockingWithRootSortingOrder()
        {
            using (var director = new RpgStarlightAndMoonHaloDirector())
            {
                Assert.IsFalse(director.IsVisible);
                Assert.IsFalse(director.RootObject.activeSelf);
                Assert.IsNotNull(director.OverlayCanvas);
                Assert.IsTrue(director.OverlayCanvas.isRootCanvas);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, director.OverlayCanvas.renderMode);
                Assert.AreEqual(RpgStarlightAndMoonHaloDirector.DefaultSortingOrder, director.OverlayCanvas.sortingOrder);
                Assert.IsTrue(director.OverlayCanvas.pixelPerfect);
                Assert.IsNull(director.RootObject.GetComponent<GraphicRaycaster>());

                Graphic[] graphics = director.RootObject.GetComponentsInChildren<Graphic>(true);
                Assert.AreEqual(
                    RpgStarlightAndMoonHaloDirector.StarCount + RpgStarlightAndMoonHaloDirector.MoonLayerCount,
                    graphics.Length);

                for (int i = 0; i < graphics.Length; i++)
                {
                    Assert.IsFalse(graphics[i].raycastTarget, "Night sky visuals must never block UI input.");
                    if (graphics[i] is Image img && img.sprite != null && img.sprite.texture != null)
                    {
                        Assert.AreEqual(FilterMode.Point, img.sprite.texture.filterMode);
                    }
                }
            }
        }

        [Test]
        public void StarlightAndMoonHaloDirector_ShowAndStepTwinklesStarsAcrossPresets()
        {
            using (var director = new RpgStarlightAndMoonHaloDirector())
            {
                director.Show(RpgNightSkyPreset.LinchaoClearNight, 1f);
                Assert.IsTrue(director.IsVisible);
                Assert.IsTrue(director.RootObject.activeSelf);

                for (int i = 0; i < 4; i++)
                {
                    director.Step(0.2f);
                }

                Assert.Greater(director.CurrentIntensity, 0.95f);
                float alphaAtT1 = director.GetStarColor(0).a;
                Assert.Greater(alphaAtT1, 0.2f);
                Assert.Greater(director.GetMoonHaloColor(1).a, 0.25f);

                for (int i = 0; i < 4; i++)
                {
                    director.Step(0.2f);
                }

                float alphaAtT2 = director.GetStarColor(0).a;
                Assert.AreNotEqual(alphaAtT1, alphaAtT2);

                Color clearNightHalo = director.GetMoonHaloColor(0);

                director.Show(RpgNightSkyPreset.SoundwellAmberMoon, 0.9f);
                director.Step(0.2f);
                Color amberHalo = director.GetMoonHaloColor(0);
                Assert.AreNotEqual(clearNightHalo.r, amberHalo.r);

                director.Show(RpgNightSkyPreset.StormBreakMoonlight, 0.85f);
                director.Step(0.2f);
                Color stormHalo = director.GetMoonHaloColor(0);
                Assert.AreNotEqual(amberHalo.b, stormHalo.b);
                Assert.AreEqual(RpgNightSkyPreset.StormBreakMoonlight, director.ActivePreset);
            }
        }

        [Test]
        public void StarlightAndMoonHaloDirector_HideFadesOutCleanlyAndDeactivatesRoot()
        {
            using (var director = new RpgStarlightAndMoonHaloDirector())
            {
                director.Show(RpgNightSkyPreset.SoundwellAmberMoon, 1f);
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

                director.Show(RpgNightSkyPreset.LinchaoClearNight, 1f);
                director.Step(0.2f);
                Assert.IsTrue(director.RootObject.activeSelf);

                director.Hide(immediate: true);
                Assert.IsFalse(director.IsVisible);
                Assert.IsFalse(director.RootObject.activeSelf);
            }
        }

        [Test]
        public void StarlightAndMoonHaloDirector_ClampsPortraitLayoutAndDisposesCleanly()
        {
            var director = new RpgStarlightAndMoonHaloDirector();
            director.Show(RpgNightSkyPreset.LinchaoClearNight, 1f);
            director.ApplyViewportAspect(320f, 800f);

            for (int i = 0; i < 4; i++)
            {
                director.Step(0.2f);
            }

            Vector2 moonAnchor = director.GetMoonAnchor();
            Assert.GreaterOrEqual(moonAnchor.x, 0.14f);
            Assert.LessOrEqual(moonAnchor.x, 0.86f);

            for (int i = 0; i < RpgStarlightAndMoonHaloDirector.StarCount; i++)
            {
                Vector2 anchor = director.GetStarAnchor(i);
                Assert.GreaterOrEqual(anchor.x, 0.05f);
                Assert.LessOrEqual(anchor.x, 0.95f);
                Assert.GreaterOrEqual(anchor.y, 0.70f);
                Assert.LessOrEqual(anchor.y, 0.95f);
            }

            director.ApplyViewportAspect(1280f, 720f);
            director.Step(0.2f);

            director.Dispose();
            Assert.IsTrue(director.IsDisposed);
            Assert.IsFalse(director.IsVisible);
        }
    }
}
