using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // The ferry guide faces the way the player walks. The generated sheet
    // must load with every frame, keep the authored sprite's pivot and
    // scale, and the cycle must pick facing and frames from movement.
    public sealed class RpgHeroWalkCycleTests
    {
        private static RpgHeroWalkCycle NewCycle()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            Assert.That(art, Is.Not.Null);
            var cycle = new RpgHeroWalkCycle(art.FerryGuideIdle);
            Assert.That(cycle.HasSheet, Is.True, "World/Characters/hero_walk must load from Resources.");
            return cycle;
        }

        [Test]
        public void EveryDirectionHasAnIdleAndAFourFrameWalkAtTheAuthoredScale()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            RpgHeroWalkCycle cycle = NewCycle();
            foreach (Vector2 move in new[] { Vector2.down, Vector2.up, Vector2.right })
            {
                var seen = new System.Collections.Generic.HashSet<Sprite>();
                for (int i = 0; i < 4; i++)
                {
                    Sprite frame = cycle.Step(move, (i + 0.5f) / RpgHeroWalkCycle.FramesPerSecond);
                    Assert.That(frame, Is.Not.Null);
                    Assert.That(frame.rect.width, Is.EqualTo(16f));
                    Assert.That(frame.rect.height, Is.EqualTo(24f));
                    Assert.That(frame.pixelsPerUnit, Is.EqualTo(art.FerryGuideIdle.pixelsPerUnit));
                    Assert.That(frame.pivot.y / frame.rect.height,
                        Is.EqualTo(art.FerryGuideIdle.pivot.y / art.FerryGuideIdle.rect.height).Within(0.01f),
                        "New frames must stand on the same feet as the authored sprite.");
                    seen.Add(frame);
                }
                Assert.That(seen.Count, Is.EqualTo(4), $"{move} plays four distinct frames.");
            }
            Assert.That(cycle.Step(Vector2.zero, 0f).name, Is.EqualTo("hero_side_idle"),
                "After walking, stopping sideways uses the sheet's matching idle.");
            Assert.That(new RpgHeroWalkCycle(art.FerryGuideIdle).Step(Vector2.zero, 0f),
                Is.SameAs(art.FerryGuideIdle), "Before the first step the authored idle shows.");
        }

        [Test]
        public void FacingFollowsTheDominantMovementAndPersistsWhenStopped()
        {
            RpgHeroWalkCycle cycle = NewCycle();
            Assert.That(cycle.Facing, Is.EqualTo(RpgHeroFacing.Side));

            cycle.Step(new Vector2(0.2f, 1f), 0f);
            Assert.That(cycle.Facing, Is.EqualTo(RpgHeroFacing.Up));
            Assert.That(cycle.ScaleX, Is.EqualTo(1f));
            Sprite upIdle = cycle.Step(Vector2.zero, 0f);
            Assert.That(cycle.Facing, Is.EqualTo(RpgHeroFacing.Up), "Stopping keeps the facing.");
            Assert.That(upIdle.name, Is.EqualTo("hero_up_idle"));

            cycle.Step(new Vector2(0.1f, -1f), 0f);
            Assert.That(cycle.Facing, Is.EqualTo(RpgHeroFacing.Down));
            Assert.That(cycle.Step(Vector2.zero, 0f).name, Is.EqualTo("hero_down_idle"));

            cycle.Step(new Vector2(-1f, 0.3f), 0f);
            Assert.That(cycle.Facing, Is.EqualTo(RpgHeroFacing.Side));
            Assert.That(cycle.FacingLeft, Is.True);
            Assert.That(cycle.ScaleX, Is.EqualTo(-1f), "Walking left mirrors the side frames.");
            Assert.That(cycle.Current(0f).name, Does.StartWith("hero_side_walk"));

            // Pushing into a wall turns the hero but does not walk in place.
            Sprite blocked = cycle.Step(Vector2.up, false, 0.3f);
            Assert.That(cycle.Facing, Is.EqualTo(RpgHeroFacing.Up));
            Assert.That(cycle.IsMoving, Is.False);
            Assert.That(blocked.name, Is.EqualTo("hero_up_idle"));
        }
    }
}
