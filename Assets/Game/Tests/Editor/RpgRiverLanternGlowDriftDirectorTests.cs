using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgRiverLanternGlowDriftDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgRiverLanternGlowDriftDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgRiverLanternGlowDriftDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgRiverLanternGlowDriftDirector.LanternCount * 3));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void StartDrift_AndStep_AnimatesLanternsAndReflectionsWithPointFilteredSprites()
        {
            using var director = new RpgRiverLanternGlowDriftDirector();
            var viewport = new Vector2(1280f, 720f);

            director.StartDrift(RpgRiverLanternPreset.M16VigilAmber, 1f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgRiverLanternPreset.M16VigilAmber));
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.True);

            Image body0 = director.OverlayCanvas.transform.Find("RiverLanternBody_0").GetComponent<Image>();
            Image halo0 = director.OverlayCanvas.transform.Find("RiverLanternHalo_0").GetComponent<Image>();
            Image refl0 = director.OverlayCanvas.transform.Find("RiverLanternReflection_0").GetComponent<Image>();

            Assert.That(body0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(halo0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(refl0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(body0.color.a, Is.GreaterThan(0.5f));
            Assert.That(halo0.color.a, Is.GreaterThan(0.2f));
            Assert.That(refl0.color.a, Is.GreaterThan(0.15f));

            Vector2 initialBodyPos = body0.rectTransform.anchoredPosition;
            director.Step(0.25f, viewport);
            director.Step(0.25f, viewport);
            director.Step(0.25f, viewport);
            Vector2 advancedBodyPos = body0.rectTransform.anchoredPosition;

            Assert.That(advancedBodyPos.x, Is.GreaterThan(initialBodyPos.x));
            Assert.That(refl0.rectTransform.anchoredPosition.y, Is.LessThan(body0.rectTransform.anchoredPosition.y));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsLanternsAndReflectionsInsideBounds()
        {
            using var director = new RpgRiverLanternGlowDriftDirector();
            var portrait = new Vector2(320f, 800f);

            director.StartDrift(RpgRiverLanternPreset.LinchaoHarborFerry, 0.9f);
            director.Step(0.2f, portrait);

            for (int i = 0; i < RpgRiverLanternGlowDriftDirector.LanternCount; i++)
            {
                RectTransform bodyRect = director.OverlayCanvas.transform.Find($"RiverLanternBody_{i}").GetComponent<RectTransform>();
                RectTransform reflRect = director.OverlayCanvas.transform.Find($"RiverLanternReflection_{i}").GetComponent<RectTransform>();

                Assert.That(bodyRect.anchoredPosition.x, Is.InRange(10f, portrait.x - 10f));
                Assert.That(bodyRect.anchoredPosition.y, Is.InRange(10f, portrait.y * 0.40f));
                Assert.That(reflRect.anchoredPosition.y, Is.GreaterThanOrEqualTo(6f));
            }

            director.StartDrift(RpgRiverLanternPreset.MemorialSquareDusk, 0.75f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgRiverLanternPreset.MemorialSquareDusk));
            Assert.That(director.ActiveIntensity, Is.EqualTo(0.75f).Within(0.001f));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgRiverLanternGlowDriftDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.StartDrift(RpgRiverLanternPreset.M16VigilAmber, 1f);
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
