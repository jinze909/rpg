using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// On the Jingwan quay every named figure standing there at the same time
    /// looks different, so the actress at the theater door is never taken for
    /// Ruiya at the registry desk.
    /// </summary>
    public sealed class JingwanQuayCastTests
    {
        private static RpgPixelArtManifest Art()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            Assert.That(art, Is.Not.Null);
            return art;
        }

        private static RpgCampaignPlace.Figure Only(IEnumerable<RpgCampaignPlace.Figure> cast, string name)
        {
            RpgCampaignPlace.Figure[] found = cast.Where(f => f.Name == name).ToArray();
            Assert.That(found.Length, Is.EqualTo(1), name);
            return found[0];
        }

        [Test]
        public void LiuLingKeepsHerWhiteReedLook()
        {
            RpgPixelArtManifest art = Art();
            var quay = new RpgJingwanQuayPlace(() => null, () => true);
            RpgCampaignPlace.Figure liuLing = Only(quay.Cast(art), "Liu Ling");
            Assert.That(liuLing.Sprite, Is.Not.Null);
            Assert.That(liuLing.Sprite, Is.SameAs(art.SeranLetterCarrier),
                "Liu Ling looks as she did on the White Reed road.");
        }

        [Test]
        public void RuiyaHasHerOwnLookAtTheRegistry()
        {
            RpgPixelArtManifest art = Art();
            var quay = new RpgJingwanQuayPlace(() => null);
            RpgCampaignPlace.Figure ruiya = Only(quay.Cast(art), "Ruiya");
            Assert.That(ruiya.Sprite, Is.Not.Null);
            Assert.That(ruiya.Sprite, Is.Not.SameAs(art.SeranLetterCarrier), "Ruiya is not the actress.");
        }

        // Every flag combination: liuLing, window, shack, chengWuAway,
        // shiLengShown, oldWomanAtWindow, m16, Ruiya not on this crossing.
        private const int Masks = 256;
        private static RpgJingwanQuayPlace Quay(int mask) =>
            new RpgJingwanQuayPlace(() => null, () => (mask & 1) != 0, () => (mask & 2) != 0,
                () => (mask & 4) != 0, () => (mask & 8) != 0, () => (mask & 16) != 0,
                () => (mask & 32) != 0, (mask & 64) != 0, ruiyaShown: () => (mask & 128) == 0);

        private static string[] ShownNames(RpgJingwanQuayPlace quay, RpgPixelArtManifest art) =>
            quay.Cast(art).Where(f => f.Shown == null || f.Shown()).Select(f => f.Name).OrderBy(n => n).ToArray();

        [Test]
        public void NoTwoFiguresShownTogetherShareASprite()
        {
            RpgPixelArtManifest art = Art();
            for (int mask = 0; mask < Masks; mask++)
            {
                RpgCampaignPlace.Figure[] shown = Quay(mask).Cast(art)
                    .Where(f => f.Shown == null || f.Shown()).ToArray();
                Assert.That(shown.Length, Is.GreaterThan(1), "mask " + mask);
                var seen = new Dictionary<Sprite, string>();
                foreach (RpgCampaignPlace.Figure figure in shown)
                {
                    Assert.That(figure.Sprite, Is.Not.Null, figure.Name + ", mask " + mask);
                    Assert.That(seen.TryGetValue(figure.Sprite, out string other), Is.False,
                        $"{figure.Name} and {other} share a sprite (mask {mask}: Liu Ling at door, " +
                        "Yi Lei at window, pair at shack, Cheng Wu away, Shi Leng shown, " +
                        "old woman at window, M16, Ruiya not fetched).");
                    seen[figure.Sprite] = figure.Name;
                }
            }
        }

        [Test]
        public void NoFigureWearsTheHerosSprite()
        {
            RpgPixelArtManifest art = Art();
            Assert.That(art.FerryGuideIdle, Is.Not.Null);
            var hero = new[] { art.FerryGuideIdle, art.FerryGuideWalk1, art.FerryGuideWalk2 };
            for (int mask = 0; mask < Masks; mask++)
                foreach (RpgCampaignPlace.Figure figure in Quay(mask).Cast(art))
                    Assert.That(hero, Has.No.Member(figure.Sprite),
                        $"{figure.Name} (mask {mask}) looks like the player.");
            RpgCampaignPlace.Figure yuHe = Only(new RpgJingwanQuayPlace(() => null).Cast(art), "Yu He");
            Assert.That(yuHe.Sprite, Is.SameAs(art.M00Veteran), "Yu He's placeholder look.");
        }

        [Test]
        public void DefaultsKeepTheM10Cast()
        {
            RpgPixelArtManifest art = Art();
            for (int mask = 0; mask < 16; mask++)
            {
                bool liuLing = (mask & 1) != 0, window = (mask & 2) != 0;
                bool shack = (mask & 4) != 0, chengWuAway = (mask & 8) != 0;
                var quay = new RpgJingwanQuayPlace(() => null, () => liuLing, () => window,
                    () => shack, () => chengWuAway);
                var expected = new List<string>
                {
                    "Registry clerk", "Ruiya", "Yu He", "Qi Que", "Old boatman", "Old boatman 2", "Warehouse owner",
                    window ? "Yi Lei at the window" : "Yi Lei"
                };
                if (shack) expected.Add("Shi Leng at the shack");
                else expected.AddRange(new[] { "Shi Leng", "Old woman" });
                if (!chengWuAway) expected.Add("Cheng Wu");
                if (liuLing) expected.Add("Liu Ling");
                Assert.That(ShownNames(quay, art), Is.EqualTo(expected.OrderBy(n => n).ToArray()), "mask " + mask);
            }
        }

        [Test]
        public void TheM16QuayHasNoLinchaoPeople()
        {
            RpgPixelArtManifest art = Art();
            for (int mask = 0; mask < Masks; mask++)
            {
                if ((mask & 64) == 0) continue;
                string[] shown = ShownNames(Quay(mask), art);
                foreach (string away in new[] { "Ruiya", "Stopped miner", "Yi Lei", "Yi Lei at the window", "Qi Que" })
                    Assert.That(shown, Has.No.Member(away), "mask " + mask);
                foreach (string resident in new[]
                    { "Registry clerk", "Old boatman", "Old boatman 2", "Warehouse owner", "Yu He" })
                    Assert.That(shown, Has.Member(resident), "mask " + mask);
            }
        }

        [Test]
        public void TheRegistryFigureFollowsRuiyasOutcome()
        {
            // SCENE_SCRIPT_M10 二·补: Ruiya stands at the registry only when M09
            // brought her over; otherwise the miner held there stands in her place.
            RpgPixelArtManifest art = Art();
            Assert.That(art.M03VeteranStandardBearer, Is.Not.Null);
            foreach (bool aboard in new[] { true, false })
            {
                RpgCampaignPlace.Figure[] cast = new RpgJingwanQuayPlace(() => null, ruiyaShown: () => aboard)
                    .Cast(art).ToArray();
                RpgCampaignPlace.Figure ruiya = Only(cast, "Ruiya");
                RpgCampaignPlace.Figure miner = Only(cast, "Stopped miner");
                Assert.That(miner.Sprite, Is.SameAs(art.M03VeteranStandardBearer), "Placeholder: a Third Brigade veteran.");
                Assert.That(miner.Spot, Is.EqualTo(ruiya.Spot), "The miner waits where Ruiya would.");
                string[] shown = cast.Where(f => f.Shown == null || f.Shown()).Select(f => f.Name).ToArray();
                Assert.That(shown.Contains("Ruiya"), Is.EqualTo(aboard), "aboard " + aboard);
                Assert.That(shown.Contains("Stopped miner"), Is.EqualTo(!aboard), "aboard " + aboard);
            }
            // A year on, neither is on the quay.
            foreach (bool aboard in new[] { true, false })
            {
                string[] m16 = ShownNames(new RpgJingwanQuayPlace(() => null, m16: true, ruiyaShown: () => aboard), art);
                Assert.That(m16, Has.No.Member("Ruiya").And.No.Member("Stopped miner"), "aboard " + aboard);
            }
        }
    }
}
