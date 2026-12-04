using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgHeroPresentationJuiceTests
    {
        [Test]
        public void ProceduralShadowAndDustSpritesArePointFilteredNonRectangles()
        {
            Sprite shadow = RpgHeroPresentationJuice.ContactShadowSprite();
            Sprite dust = RpgHeroPresentationJuice.DustPuffSprite();

            foreach (Sprite s in new[] { shadow, dust })
            {
                Assert.That(s, Is.Not.Null);
                Assert.That(s.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(s.texture.GetPixel(0, 0).a, Is.EqualTo(0f));
            }
        }

        [Test]
        public void WalkCycleAttachesFloorShadowLanternAuraAndFootstepDustWithoutRaycastBlocking()
        {
            var canvasObj = new GameObject("HeroJuiceCanvas", typeof(RectTransform), typeof(Canvas));
            var heroObj = new GameObject("HeroStageImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            heroObj.transform.SetParent(canvasObj.transform, false);
            var heroRect = heroObj.GetComponent<RectTransform>();
            heroRect.sizeDelta = new Vector2(48f, 72f);

            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            var cycle = new RpgHeroWalkCycle(art != null ? art.FerryGuideIdle : null, heroObj.transform);
            try
            {
                var juice = heroObj.GetComponent<RpgHeroPresentationJuice>();
                Assert.That(juice, Is.Not.Null);
                Assert.That(juice.ContactShadow, Is.Not.Null);
                Assert.That(juice.LanternAura, Is.Not.Null);

                Transform floor = canvasObj.transform.Find("Hero presentation floor");
                Assert.That(floor, Is.Not.Null);
                Assert.That(floor.GetSiblingIndex(), Is.LessThan(heroObj.transform.GetSiblingIndex()),
                    "Shadow and dust floor must render behind the hero sprite.");
                foreach (Graphic g in floor.GetComponentsInChildren<Graphic>(true))
                    Assert.That(g.raycastTarget, Is.False);

                // Side-facing lantern glow is warmer/brighter than Up-facing (tucked behind cloak).
                cycle.Step(Vector2.right, true, 0f);
                float sideAlpha = juice.LanternAura.color.a;
                cycle.Step(Vector2.up, false, 0.05f);
                float upAlpha = juice.LanternAura.color.a;
                Assert.That(sideAlpha, Is.GreaterThan(upAlpha));

                // Walking across stride cadence spawns footstep dust puffs, which decay cleanly.
                cycle.Step(Vector2.right, true, 0.10f);
                cycle.Step(Vector2.right, true, 0.35f);
                Assert.That(juice.ActiveDustCount, Is.GreaterThan(0),
                    "Walking across a stride cadence should kick up pixel footstep dust.");

                cycle.Step(Vector2.zero, false, 0.55f);
                cycle.Step(Vector2.zero, false, 0.78f);
                cycle.Step(Vector2.zero, false, 1.00f);
                Assert.That(juice.ActiveDustCount, Is.Zero,
                    "Footstep dust puffs must expire cleanly without leaking GameObjects.");
            }
            finally
            {
                cycle.Dispose();
                Assert.That(canvasObj.transform.Find("Hero presentation floor"), Is.Null,
                    "Disposing the walk cycle must clean up the presentation floor container.");
                Object.DestroyImmediate(canvasObj);
            }
        }
    }
}
