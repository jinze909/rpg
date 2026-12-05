using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgEnemyTelegraphDangerArrowDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgEnemyTelegraphDangerArrowDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgEnemyTelegraphDangerArrowDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgEnemyTelegraphDangerArrowDirector.CornerBracketCount + 1));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void ShowTelegraph_AndStep_PulsesPointFilteredArrowAndBrackets()
        {
            using var director = new RpgEnemyTelegraphDangerArrowDirector();
            var viewport = new Vector2(1280f, 720f);

            director.ShowTelegraph(RpgEnemyTelegraphPreset.StrikeLockOn, new Vector2(0.5f, 0.45f), 1f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgEnemyTelegraphPreset.StrikeLockOn));

            Image arrow = director.OverlayCanvas.transform.Find("TelegraphDangerArrow").GetComponent<Image>();
            Image bracket0 = director.OverlayCanvas.transform.Find("TelegraphLockBracket_0").GetComponent<Image>();

            Assert.That(arrow.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(bracket0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(arrow.color.a, Is.GreaterThan(0.50f));

            float startY = arrow.rectTransform.anchoredPosition.y;
            director.Step(0.20f, viewport);
            Assert.That(Mathf.Abs(arrow.rectTransform.anchoredPosition.y - startY), Is.GreaterThan(1f));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsIndicatorsAndSupportsAllPresets()
        {
            using var director = new RpgEnemyTelegraphDangerArrowDirector();
            var portrait = new Vector2(320f, 800f);

            director.ShowTelegraph(RpgEnemyTelegraphPreset.BossSweepWarning, new Vector2(0.01f, 0.01f), 0.9f);
            director.Step(0.15f, portrait);

            RectTransform arrowRect = director.OverlayCanvas.transform.Find("TelegraphDangerArrow").GetComponent<RectTransform>();
            Assert.That(arrowRect.anchoredPosition.x, Is.InRange(12f, portrait.x - 12f));
            Assert.That(arrowRect.anchoredPosition.y, Is.InRange(12f, portrait.y - 12f));

            director.ShowTelegraph(RpgEnemyTelegraphPreset.GuardBreakHazard, new Vector2(0.5f, 0.45f), 1f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgEnemyTelegraphPreset.GuardBreakHazard));
        }

        [Test]
        public void Hide_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgEnemyTelegraphDangerArrowDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.ShowTelegraph(RpgEnemyTelegraphPreset.StrikeLockOn, new Vector2(0.5f, 0.45f), 1f);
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
