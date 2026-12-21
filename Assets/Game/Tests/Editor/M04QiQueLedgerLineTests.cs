using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    // SCENE_SCRIPT_M04 section 4: on her own boat Qi Que checks the ledger
    // three times before she says "I've done the sums".
    public sealed class M04QiQueLedgerLineTests
    {
        private static M04DepartureManifest Ready(M03VoyageChoice route, bool ready = true)
        {
            bool stamp = route == M03VoyageChoice.HanQiaoOfficial ||
                route == M03VoyageChoice.MixedWithOfficial;
            return new M04DepartureManifest(route, ready ? "Inspected hull" : null,
                ready ? "Named pilot" : null, ready ? 3 : 0, ready ? "Shallow tender" : null,
                ready, ready ? 18 : 0, 13, ready ? "Landing receiver" : null, stamp,
                route == M03VoyageChoice.LuJunEscort);
        }

        [Test]
        public void QiQueCountsTheBerthsOnHerOwnBoat()
        {
            foreach (M03VoyageChoice route in new[]
                { M03VoyageChoice.QiQueMerchant, M03VoyageChoice.MixedWithCivilian })
            {
                string zh = M04DepartureReadinessCopy.Describe(Ready(route), true);
                string en = M04DepartureReadinessCopy.Describe(Ready(route), false);
                Assert.That(zh, Does.Contain("给要接的人留出来的位置，就这么多。我算过了。")
                    .And.Contain("翻了三遍"), route.ToString());
                Assert.That(en, Does.Contain("I've done the sums").And.Contain("three times")
                    .And.Not.Contain("算过"), route.ToString());
                Assert.That(zh.IndexOf("可以合上账本"), Is.LessThan(zh.IndexOf("我算过了")),
                    "Her line follows the tally, before the vessel lines.");
                Assert.That(zh.IndexOf("我算过了"), Is.LessThan(zh.IndexOf("船只：")));
            }
        }

        [Test]
        public void QiQueLineStaysAfterTheLedgerIsShut()
        {
            M04DepartureManifest manifest = Ready(M03VoyageChoice.QiQueMerchant);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            string zh = M04DepartureReadinessCopy.Describe(manifest, true);
            Assert.That(zh, Does.Contain("账本合上了").And.Contain("我算过了"));
        }

        [Test]
        public void QiQueIsSilentWhenSheIsNotAboard()
        {
            foreach (M03VoyageChoice route in new[]
                { M03VoyageChoice.HanQiaoOfficial, M03VoyageChoice.LuJunEscort,
                  M03VoyageChoice.MixedWithOfficial })
            {
                Assert.That(M04DepartureReadinessCopy.Describe(Ready(route), true),
                    Does.Not.Contain("我算过了"), route.ToString());
                Assert.That(M04DepartureReadinessCopy.Describe(Ready(route), false),
                    Does.Not.Contain("done the sums"), route.ToString());
            }
        }

        [Test]
        public void QiQueDoesNotClaimTheSumsWhileTheLedgerIsBlocked()
        {
            string zh = M04DepartureReadinessCopy.Describe(
                Ready(M03VoyageChoice.QiQueMerchant, ready: false), true);
            Assert.That(zh, Does.Not.Contain("我算过了"));
        }
    }
}
