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
        public void ShortPortraitEnglishMarketDuskPagesShowOnlyTheApplicableEvents()
            => CheckShortDuskPages(RpgUiLocalization.English, "fully dark", "hot soup",
                "lights come up", "happened over there", "en");

        [Test]
        public void ShortPortraitChineseMarketDuskPagesShowOnlyTheApplicableEvents()
            => CheckShortDuskPages(RpgUiLocalization.Chinese, "天黑透了", "热汤",
                "岛上的灯", "还不知道的事", "zh");

        private static void CheckShortDuskPages(string language, string dark, string soup,
            string lamps, string ending, string locale)
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M05 native short market dusk");
            try
            {
                RpgUiLocalization.SetLanguage(language);
                foreach (bool aboard in new[] { false, true })
                {
                    int exitCount = 0;
                    using var view = new M05HarborWalkView(root.transform,
                        () => exitCount++, M05HarborBeat.MarketAccusation);
                    view.LayoutForViewportAspect(320f / 568f);
                    Assert.That(view.Pager.FullText, Does.Not.Contain(dark),
                        "An early salt-market visit cannot close the day.");
                    view.CloseTheDayAfterTheMarket(aboard);
                    Assert.That(view.ClosesTheDay, Is.True);

                    var pager = view.Pager;
                    string route = aboard ? "with-qi-que" : "without-qi-que";
                    var seen = new List<string>();
                    for (int page = 0; page < 24; page++)
                    {
                        pager.RevealPage();
                        string shown = pager.PageText.text;
                        seen.Add(shown);
                        if (shown.Contains(dark) || shown.Contains(soup) ||
                            shown.Contains(lamps) || shown.Contains(ending))
                        {
                            Canvas.ForceUpdateCanvases();
                            Assert.That(pager.PageText.preferredHeight,
                                Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f),
                                $"Dusk text overflows on {locale}/{route}/{page}.");
                            RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                                $"m05-salt-market-dusk-{locale}-{route}-320x568-p{page + 1}", 320, 568);
                        }

                        if (!pager.HasMorePages)
                            break;
                        pager.NextButton.onClick.Invoke();
                    }

                    string dialogue = string.Join(" ", seen);
                    int walkAt = dialogue.IndexOf(dark, System.StringComparison.Ordinal);
                    int soupAt = dialogue.IndexOf(soup, System.StringComparison.Ordinal);
                    int lampsAt = dialogue.IndexOf(lamps, System.StringComparison.Ordinal);
                    int endingAt = dialogue.IndexOf(ending, System.StringComparison.Ordinal);
                    Assert.That(walkAt, Is.GreaterThanOrEqualTo(0));
                    Assert.That(lampsAt, Is.GreaterThan(walkAt));
                    Assert.That(endingAt, Is.GreaterThan(lampsAt));
                    if (aboard)
                        Assert.That(soupAt, Is.GreaterThan(walkAt).And.LessThan(lampsAt));
                    else
                        Assert.That(soupAt, Is.EqualTo(-1));
                    Assert.That(exitCount, Is.Zero, "Turning pages must not leave the market.");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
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
