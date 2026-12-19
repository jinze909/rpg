using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBellResonanceRippleDirectorTests
    {
        [Test]
        public void BellResonanceDirector_StartsInactiveAndNonBlockingWithRootSortingOrder()
        {
            using (var director = new RpgBellResonanceRippleDirector())
            {
                Assert.IsFalse(director.IsActive);
                Assert.IsFalse(director.RootObject.activeSelf);
                Assert.IsNotNull(director.OverlayCanvas);
                Assert.IsTrue(director.OverlayCanvas.isRootCanvas);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, director.OverlayCanvas.renderMode);
                Assert.AreEqual(RpgBellResonanceRippleDirector.DefaultSortingOrder, director.OverlayCanvas.sortingOrder);
                Assert.IsTrue(director.OverlayCanvas.pixelPerfect);
                Assert.IsNull(director.RootObject.GetComponent<GraphicRaycaster>());

                Graphic[] graphics = director.RootObject.GetComponentsInChildren<Graphic>(true);
                Assert.AreEqual(
                    RpgBellResonanceRippleDirector.RingCount + RpgBellResonanceRippleDirector.SparkCount,
                    graphics.Length);

                for (int i = 0; i < graphics.Length; i++)
                {
                    Assert.IsFalse(graphics[i].raycastTarget, "Bell resonance visuals must never block UI input.");
                    if (graphics[i] is Image img && img.sprite != null && img.sprite.texture != null)
                    {
                        Assert.AreEqual(FilterMode.Point, img.sprite.texture.filterMode);
                    }
                }
            }
        }

        [Test]
        public void BellResonanceDirector_TriggerPulseExpandsRingsAndRisesSparksAcrossPresets()
        {
            using (var director = new RpgBellResonanceRippleDirector())
            {
                director.TriggerPulse(RpgBellResonancePreset.EchoWellBronzeChime, new Vector2(0.5f, 0.5f), 1f);
                Assert.IsTrue(director.IsActive);
                Assert.IsTrue(director.RootObject.activeSelf);

                float initialRingSize = director.GetRingSize(0);
                Vector2 initialSparkAnchor = director.GetSparkAnchor(0);

                director.Step(0.25f);
                director.Step(0.25f);

                Assert.Greater(director.GetRingSize(0), initialRingSize + 20f);
                Assert.Greater(director.GetRingColor(0).a, 0.25f);
                Assert.Greater(director.GetSparkAnchor(0).y, initialSparkAnchor.y + 0.01f);

                Color bronzeColor = director.GetRingColor(0);

                director.TriggerPulse(RpgBellResonancePreset.HarborFogHornPulse, new Vector2(0.4f, 0.6f), 0.9f);
                director.Step(0.25f);
                Color fogHornColor = director.GetRingColor(0);
                Assert.AreNotEqual(bronzeColor.r, fogHornColor.r);

                director.TriggerPulse(RpgBellResonancePreset.ShrineResonanceEcho, new Vector2(0.6f, 0.55f), 0.95f);
                director.Step(0.25f);
                Color shrineColor = director.GetRingColor(0);
                Assert.AreNotEqual(bronzeColor.b, shrineColor.b);
                Assert.AreEqual(RpgBellResonancePreset.ShrineResonanceEcho, director.ActivePreset);
            }
        }

        [Test]
        public void BellResonanceDirector_PulseCompletesAndAutoDeactivatesRootCleanly()
        {
            using (var director = new RpgBellResonanceRippleDirector())
            {
                director.TriggerPulse(RpgBellResonancePreset.EchoWellBronzeChime);
                Assert.IsTrue(director.IsActive);

                for (int i = 0; i < 6; i++)
                {
                    director.Step(0.25f);
                }

                Assert.IsFalse(director.IsActive);
                Assert.IsFalse(director.RootObject.activeSelf);
                Assert.AreEqual(0f, director.PulseProgress, 0.001f);

                director.TriggerPulse(RpgBellResonancePreset.HarborFogHornPulse);
                director.Step(0.2f);
                Assert.IsTrue(director.RootObject.activeSelf);

                director.Stop(immediate: true);
                Assert.IsFalse(director.IsActive);
                Assert.IsFalse(director.RootObject.activeSelf);
            }
        }

        [Test]
        public void BellResonanceDirector_ClampsOriginForNarrowPortraitAndDisposesCleanly()
        {
            var director = new RpgBellResonanceRippleDirector();
            director.ApplyViewportAspect(320f, 800f);
            director.TriggerPulse(RpgBellResonancePreset.ShrineResonanceEcho, new Vector2(0.02f, 0.98f), 1f);

            Assert.GreaterOrEqual(director.OriginAnchor.x, 0.14f);
            Assert.LessOrEqual(director.OriginAnchor.y, 0.82f);

            director.Step(0.25f);
            float portraitRingSize = director.GetRingSize(0);

            director.ApplyViewportAspect(1280f, 720f);
            float landscapeRingSize = director.GetRingSize(0);
            Assert.Greater(landscapeRingSize, portraitRingSize);

            for (int i = 0; i < RpgBellResonanceRippleDirector.SparkCount; i++)
            {
                Vector2 anchor = director.GetSparkAnchor(i);
                Assert.GreaterOrEqual(anchor.x, 0.05f);
                Assert.LessOrEqual(anchor.x, 0.95f);
                Assert.GreaterOrEqual(anchor.y, 0.10f);
                Assert.LessOrEqual(anchor.y, 0.95f);
            }

            director.Dispose();
            Assert.IsTrue(director.IsDisposed);
            Assert.IsFalse(director.IsActive);
        }

        [Test]
        public void PixelAmbientOverlaysUseExpandFitReferenceArea()
        {
            using (var bell = new RpgBellResonanceRippleDirector())
            using (var petals = new RpgCoastalSeaBreezePetalsDirector())
            using (var firefly = new RpgFireflyAndMistWispDirector())
            using (var starlight = new RpgStarlightAndMoonHaloDirector())
            {
                CanvasScaler[] scalers =
                {
                    bell.OverlayCanvas.GetComponent<CanvasScaler>(),
                    petals.OverlayCanvas.GetComponent<CanvasScaler>(),
                    firefly.OverlayCanvas.GetComponent<CanvasScaler>(),
                    starlight.OverlayCanvas.GetComponent<CanvasScaler>()
                };

                for (int i = 0; i < scalers.Length; i++)
                {
                    Assert.That(scalers[i], Is.Not.Null);
                    Assert.That(scalers[i].uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                    Assert.That(scalers[i].screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                    Assert.That(scalers[i].referenceResolution, Is.EqualTo(new Vector2(320f, 180f)));
                }
            }
        }
    }
}
