using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBattleCritSlashAndImpactFrameDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgBattleCritSlashAndImpactFrameDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgBattleCritSlashAndImpactFrameDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(6));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void TriggerSlash_AndStep_AnimatesPointFilteredSlashAndAutoHidesWhenComplete()
        {
            using var director = new RpgBattleCritSlashAndImpactFrameDirector();
            var viewport = new Vector2(1280f, 720f);

            director.TriggerSlash(RpgBattleSlashPreset.CriticalGoldSlash, new Vector2(0.55f, 0.52f), 0.30f);
            director.Step(0.05f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgBattleSlashPreset.CriticalGoldSlash));
            Assert.That(director.RemainingDuration, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.True);

            Image slash = director.OverlayCanvas.transform.Find("CritSlashArc").GetComponent<Image>();
            Image burst = director.OverlayCanvas.transform.Find("CritImpactStarburst").GetComponent<Image>();
            Image rimTop = director.OverlayCanvas.transform.Find("ImpactRimTop").GetComponent<Image>();

            Assert.That(slash.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(burst.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(slash.color.a, Is.GreaterThan(0.5f));
            Assert.That(burst.color.a, Is.GreaterThan(0.4f));
            Assert.That(rimTop.color.a, Is.GreaterThan(0.1f));

            director.Step(0.25f, viewport);
            director.Step(0.05f, viewport);

            Assert.That(director.IsActive, Is.False);
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void NarrowPortraitViewport_ClampsImpactAnchorAndSupportsAllPresets()
        {
            using var director = new RpgBattleCritSlashAndImpactFrameDirector();
            var portrait = new Vector2(320f, 800f);

            director.TriggerSlash(RpgBattleSlashPreset.ResonanceBreakBurst, new Vector2(0.02f, 0.99f), 0.25f);
            director.Step(0.04f, portrait);

            RectTransform slashRect = director.OverlayCanvas.transform.Find("CritSlashArc").GetComponent<RectTransform>();
            Assert.That(slashRect.anchoredPosition.x, Is.InRange(20f, portrait.x - 20f));
            Assert.That(slashRect.anchoredPosition.y, Is.InRange(24f, portrait.y - 24f));

            director.TriggerSlash(RpgBattleSlashPreset.CrimsonHazardStrike, new Vector2(0.5f, 0.5f), 0.25f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgBattleSlashPreset.CrimsonHazardStrike));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgBattleCritSlashAndImpactFrameDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.TriggerSlash(RpgBattleSlashPreset.CriticalGoldSlash, new Vector2(0.5f, 0.5f), 0.30f);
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
