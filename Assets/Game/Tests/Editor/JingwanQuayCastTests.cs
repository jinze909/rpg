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

        [Test]
        public void NoTwoFiguresShownTogetherShareASprite()
        {
            RpgPixelArtManifest art = Art();
            for (int mask = 0; mask < 16; mask++)
            {
                bool liuLing = (mask & 1) != 0, window = (mask & 2) != 0;
                bool shack = (mask & 4) != 0, chengWuAway = (mask & 8) != 0;
                var quay = new RpgJingwanQuayPlace(() => null, () => liuLing, () => window,
                    () => shack, () => chengWuAway);
                RpgCampaignPlace.Figure[] shown = quay.Cast(art)
                    .Where(f => f.Shown == null || f.Shown()).ToArray();
                Assert.That(shown.Length, Is.GreaterThan(1), "mask " + mask);
                var seen = new Dictionary<Sprite, string>();
                foreach (RpgCampaignPlace.Figure figure in shown)
                {
                    Assert.That(figure.Sprite, Is.Not.Null, figure.Name + ", mask " + mask);
                    Assert.That(seen.TryGetValue(figure.Sprite, out string other), Is.False,
                        $"{figure.Name} and {other} share a sprite (Liu Ling at door {liuLing}, " +
                        $"Yi Lei at window {window}, pair at shack {shack}, Cheng Wu away {chengWuAway}).");
                    seen[figure.Sprite] = figure.Name;
                }
            }
        }
    }
}
