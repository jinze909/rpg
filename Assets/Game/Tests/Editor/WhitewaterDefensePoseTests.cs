using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // M4: the S00 bridge fight shows its own strike, guard and hurt frames
    // instead of walk frames and a tint.
    public sealed class WhitewaterDefensePoseTests
    {
        [Test]
        public void HeroPosesFollowTheExchange()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            Assert.That(art, Is.Not.Null);
            Assert.That(WhitewaterPrelude.HeroDefensePose(art, 0f, false, false), Is.SameAs(art.S00PlayerReady),
                "Between blows the hero holds a fighting stance.");
            Assert.That(WhitewaterPrelude.HeroDefensePose(art, 1f, false, false), Is.SameAs(art.S00PlayerSlash),
                "Contact shows the slash.");
            Assert.That(WhitewaterPrelude.HeroDefensePose(art, WhitewaterPrelude.DefenseContactReach / 2f, false,
                false), Is.SameAs(art.S00PlayerRecover), "Falling back from contact shows the recovery.");
            Assert.That(WhitewaterPrelude.HeroDefensePose(art, 0f, true, false), Is.SameAs(art.S00PlayerHold),
                "Shield and Steady hold the shield up.");
            Assert.That(WhitewaterPrelude.HeroDefensePose(art, 0f, true, true), Is.SameAs(art.S00PlayerHold),
                "A braced hero takes the blow on the shield.");
            Assert.That(WhitewaterPrelude.HeroDefensePose(art, 1f, false, true), Is.SameAs(art.S00PlayerHit),
                "An unguarded hit shows the hero struck, even mid-swing.");
            Assert.That(WhitewaterPrelude.HeroDefensePose(null, 1f, false, false), Is.Null);
        }

        [Test]
        public void SlashReachesEachRankAndReturnsToTheSamePost()
        {
            // Front, middle, rear. Rear ranks stand lower on the actual deck.
            var feet = new[] { new Vector2(28, 15), new Vector2(3, 5), new Vector2(-22, 10) };
            for (int target = 0; target < feet.Length; target++)
            {
                Vector2 contact = WhitewaterPrelude.HeroDefensePosition(target, 1f);
                Assert.That(contact.x - feet[target].x, Is.InRange(16f, 20f), "Blade reach, rank " + target);
                Assert.That(contact.y, Is.EqualTo(feet[target].y).Within(1f));
                Assert.That(WhitewaterPrelude.HeroDefensePosition(target, WhitewaterPrelude.DefenseContactReach),
                    Is.EqualTo(contact), "The blade stays on this rank until the recovery pose.");
                Vector2 rest = WhitewaterPrelude.HeroDefensePosition(target, 0f);
                Assert.That(rest, Is.EqualTo(new Vector2(130, 14)));
                Assert.That(WhitewaterPrelude.HeroDefensePosition(target, 0.3f).x,
                    Is.GreaterThan(contact.x).And.LessThan(rest.x));
                if (target > 0)
                {
                    Vector2 around = WhitewaterPrelude.HeroDefensePosition(target, 1f, true);
                    Assert.That(around.y, Is.LessThan(feet[target - 1].y), "Pass in front of the blocking rank.");
                    Assert.That(Vector2.Distance(around, feet[target]), Is.LessThan(20f));
                    Assert.That(WhitewaterPrelude.HeroDefensePosition(target, 0f, true), Is.EqualTo(rest));
                }
            }
        }

        [Test]
        public void SpearmanPosesFollowTheExchange()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            Assert.That(WhitewaterPrelude.EnemyDefensePose(art, 0f, false), Is.SameAs(art.BridgeGuardIdle));
            Assert.That(WhitewaterPrelude.EnemyDefensePose(art, 1f, false), Is.SameAs(art.BridgeGuardThrust));
            Assert.That(WhitewaterPrelude.EnemyDefensePose(art, WhitewaterPrelude.DefenseContactReach / 2f, false),
                Is.SameAs(art.BridgeGuardAdvance), "Pulling back from the thrust shows the advance stance.");
            Assert.That(WhitewaterPrelude.EnemyDefensePose(art, 0f, true), Is.SameAs(art.BridgeGuardHurt));
            Assert.That(WhitewaterPrelude.EnemyDefensePose(art, 1f, true), Is.SameAs(art.BridgeGuardHurt),
                "A spearman hit mid-thrust reels.");
        }

        [Test]
        public void SpearmanHurtFrameMatchesTheSpearmanSheet()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            Sprite hurt = art.BridgeGuardHurt;
            Sprite idle = art.BridgeGuardIdle;
            Assert.That(hurt, Is.Not.Null, "battle_poses.png bridge_guard_hurt must be wired into the manifest.");
            Assert.That(hurt.rect.size, Is.EqualTo(idle.rect.size));
            Assert.That(hurt.pixelsPerUnit, Is.EqualTo(idle.pixelsPerUnit));
            Assert.That(hurt.pivot / hurt.rect.size, Is.EqualTo(idle.pivot / idle.rect.size));
            Assert.That(hurt.texture.filterMode, Is.EqualTo(FilterMode.Point));
        }
    }
}
