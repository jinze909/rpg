using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLevelUpCrownAndBannerSparkDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgLevelUpCrownAndBannerSparkDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgLevelUpCrownAndBannerSparkDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgLevelUpCrownAndBannerSparkDirector.SparkCount + 1));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void TriggerCelebration_AndStep_RisesPointFilteredCrownAndSparksThenAutoHides()
        {
            using var director = new RpgLevelUpCrownAndBannerSparkDirector();
            var viewport = new Vector2(1280f, 720f);

            director.TriggerCelebration(RpgCelebrationSparkPreset.PartyLevelUpGold, new Vector2(0.5f, 0.5f), 0.60f);
            director.Step(0.05f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgCelebrationSparkPreset.PartyLevelUpGold));
            Assert.That(director.RemainingDuration, Is.EqualTo(0.55f).Within(0.001f));
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.True);

            Image crown = director.OverlayCanvas.transform.Find("LevelUpCrownCrest").GetComponent<Image>();
            Image spark0 = director.OverlayCanvas.transform.Find("LevelUpSpark_0").GetComponent<Image>();

            Assert.That(crown.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(spark0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(crown.color.a, Is.GreaterThan(0.8f));

            float startY = spark0.rectTransform.anchoredPosition.y;
            director.Step(0.25f, viewport);
            Assert.That(spark0.rectTransform.anchoredPosition.y, Is.GreaterThan(startY));

            director.Step(0.25f, viewport);
            director.Step(0.10f, viewport);
            Assert.That(director.IsActive, Is.False);
            Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void NarrowPortraitViewport_ClampsCrownAndSupportsAllPresets()
        {
            using var director = new RpgLevelUpCrownAndBannerSparkDirector();
            var portrait = new Vector2(320f, 800f);

            director.TriggerCelebration(RpgCelebrationSparkPreset.SkillUnlockAzure, new Vector2(0.01f, 0.99f), 0.70f);
            director.Step(0.10f, portrait);

            RectTransform crownRect = director.OverlayCanvas.transform.Find("LevelUpCrownCrest").GetComponent<RectTransform>();
            Assert.That(crownRect.anchoredPosition.x, Is.InRange(20f, portrait.x - 20f));
            Assert.That(crownRect.anchoredPosition.y, Is.InRange(24f, portrait.y - 24f));

            director.TriggerCelebration(RpgCelebrationSparkPreset.ChapterMilestoneAmber, new Vector2(0.5f, 0.5f), 0.70f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgCelebrationSparkPreset.ChapterMilestoneAmber));
        }

        [Test]
        public void Stop_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgLevelUpCrownAndBannerSparkDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.TriggerCelebration(RpgCelebrationSparkPreset.PartyLevelUpGold, new Vector2(0.5f, 0.5f), 0.80f);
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
