using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCoastalSeaBreezePetalsDirectorTests
    {
        [Test]
        public void SeaBreezePetalsDirector_StartsInactiveAndNonBlockingWithRootSortingOrder()
        {
            using (var director = new RpgCoastalSeaBreezePetalsDirector())
            {
                Assert.IsFalse(director.IsVisible);
                Assert.IsFalse(director.RootObject.activeSelf);
                Assert.IsNotNull(director.OverlayCanvas);
                Assert.IsTrue(director.OverlayCanvas.isRootCanvas);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, director.OverlayCanvas.renderMode);
                Assert.AreEqual(RpgCoastalSeaBreezePetalsDirector.DefaultSortingOrder, director.OverlayCanvas.sortingOrder);
                Assert.IsTrue(director.OverlayCanvas.pixelPerfect);
                Assert.IsNull(director.RootObject.GetComponent<GraphicRaycaster>());

                Graphic[] graphics = director.RootObject.GetComponentsInChildren<Graphic>(true);
                Assert.AreEqual(RpgCoastalSeaBreezePetalsDirector.ParticleCount, graphics.Length);

                for (int i = 0; i < graphics.Length; i++)
                {
                    Assert.IsFalse(graphics[i].raycastTarget, "Windborne particle graphics must never block UI input.");
                    if (graphics[i] is Image img && img.sprite != null && img.sprite.texture != null)
                    {
                        Assert.AreEqual(FilterMode.Point, img.sprite.texture.filterMode);
                    }
                }
            }
        }

        [Test]
        public void SeaBreezePetalsDirector_ShowAndStepDriftsParticlesAcrossPresets()
        {
            using (var director = new RpgCoastalSeaBreezePetalsDirector())
            {
                director.Show(RpgSeaBreezePreset.HarborSaltSpray, 1f);
                Assert.IsTrue(director.IsVisible);
                Assert.IsTrue(director.RootObject.activeSelf);

                Vector2 initialAnchor = director.GetParticleAnchor(0);
                for (int i = 0; i < 4; i++)
                {
                    director.Step(0.2f);
                }

                Assert.Greater(director.CurrentIntensity, 0.95f);
                Assert.Greater(director.GetParticleColor(0).a, 0.35f);
                Assert.Greater(Vector2.Distance(initialAnchor, director.GetParticleAnchor(0)), 0.02f);

                Color sprayColor = director.GetParticleColor(0);

                director.Show(RpgSeaBreezePreset.BellridgeReedFluff, 0.9f);
                director.Step(0.2f);
                Color reedColor = director.GetParticleColor(0);
                Assert.AreNotEqual(sprayColor.b, reedColor.b);

                director.Show(RpgSeaBreezePreset.MemorialBlossomDrift, 0.85f);
                director.Step(0.2f);
                Color blossomColor = director.GetParticleColor(0);
                Assert.AreNotEqual(sprayColor.g, blossomColor.g);
                Assert.AreEqual(RpgSeaBreezePreset.MemorialBlossomDrift, director.ActivePreset);
            }
        }

        [Test]
        public void SeaBreezePetalsDirector_HideFadesOutCleanlyAndDeactivatesRoot()
        {
            using (var director = new RpgCoastalSeaBreezePetalsDirector())
            {
                director.Show(RpgSeaBreezePreset.MemorialBlossomDrift, 1f);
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

                director.Show(RpgSeaBreezePreset.HarborSaltSpray, 1f);
                director.Step(0.2f);
                Assert.IsTrue(director.RootObject.activeSelf);

                director.Hide(immediate: true);
                Assert.IsFalse(director.IsVisible);
                Assert.IsFalse(director.RootObject.activeSelf);
            }
        }

        [Test]
        public void SeaBreezePetalsDirector_ClampsPortraitLayoutAndDisposesCleanly()
        {
            var director = new RpgCoastalSeaBreezePetalsDirector();
            director.Show(RpgSeaBreezePreset.BellridgeReedFluff, 1f);
            director.ApplyViewportAspect(320f, 800f);

            for (int i = 0; i < 6; i++)
            {
                director.Step(0.2f);
            }

            for (int i = 0; i < RpgCoastalSeaBreezePetalsDirector.ParticleCount; i++)
            {
                Vector2 anchor = director.GetParticleAnchor(i);
                Assert.GreaterOrEqual(anchor.x, 0.03f);
                Assert.LessOrEqual(anchor.x, 0.97f);
                Assert.GreaterOrEqual(anchor.y, 0.11f);
                Assert.LessOrEqual(anchor.y, 0.89f);
            }

            director.ApplyViewportAspect(1280f, 720f);
            director.Step(0.2f);

            director.Dispose();
            Assert.IsTrue(director.IsDisposed);
            Assert.IsFalse(director.IsVisible);
        }
    }
}
