using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgQuestObjectiveWaypointBeaconDirectorTests
    {
        [Test]
        public void StartsHidden_AndUsesNonBlockingRootCanvasWithRectTransform()
        {
            using var director = new RpgQuestObjectiveWaypointBeaconDirector();

            Canvas canvas = director.OverlayCanvas;
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(RpgQuestObjectiveWaypointBeaconDirector.DefaultSortingOrder));
            Assert.That(canvas.GetComponent<RectTransform>(), Is.Not.Null);
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            Assert.That(director.IsActive, Is.False);

            Image[] images = canvas.GetComponentsInChildren<Image>(true);
            Assert.That(images.Length, Is.EqualTo(RpgQuestObjectiveWaypointBeaconDirector.LayerCount));
            Assert.That(images.All(img => !img.raycastTarget), Is.True);
        }

        [Test]
        public void ShowWaypoint_AndStep_BobsPointFilteredCrestAboveBeacon()
        {
            using var director = new RpgQuestObjectiveWaypointBeaconDirector();
            var viewport = new Vector2(1280f, 720f);

            director.ShowWaypoint(RpgQuestWaypointPreset.MainStoryBeacon, new Vector2(0.5f, 0.32f), 1f);
            director.Step(0f, viewport);

            Assert.That(director.IsActive, Is.True);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgQuestWaypointPreset.MainStoryBeacon));

            Image beam = director.OverlayCanvas.transform.Find("WaypointLightBeam").GetComponent<Image>();
            Image crest = director.OverlayCanvas.transform.Find("WaypointDiamondCrest").GetComponent<Image>();

            Assert.That(beam.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(crest.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(crest.color.a, Is.GreaterThan(0.80f));

            float startY = crest.rectTransform.anchoredPosition.y;
            director.Step(0.30f, viewport);
            Assert.That(Mathf.Abs(crest.rectTransform.anchoredPosition.y - startY), Is.GreaterThan(1f));
        }

        [Test]
        public void NarrowPortraitViewport_ClampsBeaconAndSupportsAllPresets()
        {
            using var director = new RpgQuestObjectiveWaypointBeaconDirector();
            var portrait = new Vector2(320f, 800f);

            director.ShowWaypoint(RpgQuestWaypointPreset.SideBountyMarker, new Vector2(0.01f, 0.01f), 0.9f);
            director.Step(0.15f, portrait);

            RectTransform crestRect = director.OverlayCanvas.transform.Find("WaypointDiamondCrest").GetComponent<RectTransform>();
            Assert.That(crestRect.anchoredPosition.x, Is.InRange(16f, portrait.x - 16f));
            Assert.That(crestRect.anchoredPosition.y, Is.InRange(12f, portrait.y - 12f));

            director.ShowWaypoint(RpgQuestWaypointPreset.UrgentRescueFlare, new Vector2(0.5f, 0.35f), 1f);
            Assert.That(director.ActivePreset, Is.EqualTo(RpgQuestWaypointPreset.UrgentRescueFlare));
        }

        [Test]
        public void Hide_AndDispose_HidesRootAndCleansUpResources()
        {
            var director = new RpgQuestObjectiveWaypointBeaconDirector();
            GameObject root = director.OverlayCanvas.gameObject;

            director.ShowWaypoint(RpgQuestWaypointPreset.MainStoryBeacon, new Vector2(0.5f, 0.35f), 1f);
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
