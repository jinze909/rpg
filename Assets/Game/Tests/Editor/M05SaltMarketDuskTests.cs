using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // SCENE_SCRIPT_M05 section 3 ends the day after the salt market: the walk
    // back in the dark, Qi Que's soup when she sailed, and the island lamps.
    public sealed class M05SaltMarketDuskTests
    {
        private const string Soup = "祁雀在船边等你，看见你的脸色，没有问，只把一碗热汤塞到你手里。";
        private const string Lamps = "沈砾就在那些灯底下的某个地方，在点工具，在骂一把漏油的扳手。";

        [Test]
        public void TheLastStopClosesTheDay()
        {
            string withQiQue = M05HarborWalkCopy.Describe(M05HarborBeat.MarketAccusation, true, true, true);
            Assert.That(withQiQue, Does.Contain("再也没看你一眼。\n天黑透了。你拿着那包干粮走回码头。" + Soup));
            Assert.That(withQiQue, Does.EndWith(Lamps + "\n而你逃走的那个月，那里发生过一件你还不知道的事。"));

            string alone = M05HarborWalkCopy.Describe(M05HarborBeat.MarketAccusation, true, true, false);
            Assert.That(alone, Does.Contain("走回码头。\n岛上的灯").And.Not.Contain("热汤"));

            string en = M05HarborWalkCopy.Describe(M05HarborBeat.MarketAccusation, false, true, true);
            Assert.That(en, Does.Contain("bowl of hot soup").And.Contain("something happened over there"));
        }

        [Test]
        public void AnEarlierMarketVisitLeavesTheDayOpen()
        {
            Assert.That(M05HarborWalkCopy.Describe(M05HarborBeat.MarketAccusation, true),
                Does.Not.Contain("天黑透了"));
            Assert.That(M05HarborWalkCopy.Describe(M05HarborBeat.RepairStall, true, true, true),
                Does.Not.Contain("天黑透了"), "Only the market closes the day.");
        }

        [Test]
        public void TheViewShowsTheDuskOnlyWhenItsHostSaysTheMarketIsLast()
        {
            var root = new GameObject("M05 market dusk");
            string saved = RpgUiLocalization.Language;
            M05HarborWalkView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new M05HarborWalkView(root.transform, () => { }, M05HarborBeat.MarketAccusation);
                Assert.That(view.ClosesTheDay, Is.False);
                Assert.That(view.Dialogue.text, Does.Not.Contain("天黑透了"));
                view.CloseTheDayAfterTheMarket(qiQueAboard: true);
                Assert.That(view.ClosesTheDay, Is.True);
                Assert.That(view.Dialogue.text, Does.Contain(Soup).And.Contain(Lamps));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(saved);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void QiQueIsAboardOnlyOnHerOwnBoat()
        {
            Assert.That(M05HarborDusk.QiQueAboard(_ => 0), Is.False, "No departure record, no soup.");
            Assert.That(M05HarborDusk.MarketIsTheLastStop(_ => 0), Is.False);
            foreach (M03VoyageChoice route in System.Enum.GetValues(typeof(M03VoyageChoice)))
            {
                var vars = new Dictionary<string, int>();
                bool stamp = route == M03VoyageChoice.HanQiaoOfficial || route == M03VoyageChoice.MixedWithOfficial;
                var manifest = new M04DepartureManifest(route, "Verified hull", "A Yuan", 4,
                    "Shallow tender", true, 15, 9, "Landing receiver", stamp,
                    route == M03VoyageChoice.LuJunEscort);
                Assert.That(manifest.ConfirmDeparture(), Is.True, route.ToString());
                Assert.That(M04DepartureFacts.TryRecord(manifest, (k, v) => vars[k] = v), Is.True, route.ToString());
                bool expected = route == M03VoyageChoice.QiQueMerchant || route == M03VoyageChoice.MixedWithCivilian;
                Assert.That(M05HarborDusk.QiQueAboard(k => vars.TryGetValue(k, out int v) ? v : 0),
                    Is.EqualTo(expected), route.ToString());
            }
        }
    }
}
