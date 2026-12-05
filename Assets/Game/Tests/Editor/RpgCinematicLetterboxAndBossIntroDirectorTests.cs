using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCinematicLetterboxAndBossIntroDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgCinematicLetterboxAndBossIntroDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgCinematicLetterboxAndBossIntroDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);
            Assert.That(director.OpenProgress, Is.EqualTo(0f));

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(4));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void ShowAndDismissLetterbox_EasesBarsInAndAutoHidesOnRetract()
        {
            using var director = new RpgCinematicLetterboxAndBossIntroDirector();
            var viewport = new Vector2(1280f, 720f);

            director.ShowLetterbox(RpgCinematicFramePreset.StoryCutsceneGold, 0.12f);
            director.Step(0.15f, viewport);
            director.Step(0.20f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.OpenProgress, Is.EqualTo(1f).Within(0.001f));

            Image topBar = director.OverlayCanvas.transform.Find("CinematicTopBar").GetComponent<Image>();
            Image topTrim = director.OverlayCanvas.transform.Find("CinematicTopTrim").GetComponent<Image>();
            Assert.That(topBar.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(topBar.rectTransform.sizeDelta.y, Is.GreaterThanOrEqualTo(70f));
            Assert.That(topTrim.color.a, Is.GreaterThan(0.5f));

            director.DismissLetterbox();
            director.Step(0.15f, viewport);
            director.Step(0.15f, viewport);

            Assert.That(director.IsActive, Is.False);
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.False);
            Assert.That(director.OpenProgress, Is.EqualTo(0f));
        }

        [Test]
        public void NarrowPortraitViewport_CapsBarHeightAndSupportsAllPresets()
        {
            using var director = new RpgCinematicLetterboxAndBossIntroDirector();
            var portrait = new Vector2(320f, 800f);

            director.ShowLetterbox(RpgCinematicFramePreset.BossEncounterCrimson, 0.16f);
            director.Step(0.25f, portrait);
            director.Step(0.15f, portrait);

            RectTransform topBarRect = director.OverlayCanvas.transform.Find("CinematicTopBar").GetComponent<RectTransform>();
            Assert.That(topBarRect.sizeDelta.y, Is.LessThanOrEqualTo(74f));

            director.ShowLetterbox(RpgCinematicFramePreset.MemoryVigilIvory, 0.10f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgCinematicFramePreset.MemoryVigilIvory));
        }

        [Test]
        public void StopImmediate_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgCinematicLetterboxAndBossIntroDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.ShowLetterbox(RpgCinematicFramePreset.StoryCutsceneGold);
            Assert.That(root.activeSelf, Is.True);

            director.StopImmediate();
            Assert.That(director.IsActive, Is.False);
            Assert.That(root.activeSelf, Is.False);

            director.Dispose();
            director.Dispose();
            Assert.That(root == null, Is.True);
        }
    }
}
