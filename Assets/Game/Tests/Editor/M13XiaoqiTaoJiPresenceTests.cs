using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M13 一 and its notes: Xiaoqi and Tao Ji sit in only when
    /// they are actually here. Xiaoqi follows Shen Li ("师傅去哪儿修水闸，我就
    /// 去哪儿递扳手！"); Tao Ji, brought home aboard in M07 and not away on
    /// the road, knocks the rudder tenon tight. Her row is "neater than
    /// Xiaoqi's parts" only when his parts are on the ground.
    /// </summary>
    public sealed class M13XiaoqiTaoJiPresenceTests
    {
        [Test]
        public void XiaoqiFollowsShenLiAndTaoJiNeedsHerRescueAboard()
        {
            M13CompanionPresence both = M13CompanionPresence.Read(
                Reader(M13DepartureRiskHostTests.CompanionFacts(1, 1, 1, (int)M09RuiyaOutcome.Rescued, taoJiRescued: true)));
            Assert.That(both.XiaoqiPresent, Is.True);
            Assert.That(both.TaoJiPresent, Is.True);

            M13CompanionPresence noShen = M13CompanionPresence.Read(
                Reader(M13DepartureRiskHostTests.CompanionFacts(1, 0, 1, (int)M09RuiyaOutcome.Rescued, taoJiRescued: true)));
            Assert.That(noShen.XiaoqiPresent, Is.False, "Without Shen Li, nobody hands her the wrench.");
            Assert.That(noShen.TaoJiPresent, Is.True);

            M13CompanionPresence notRescued = M13CompanionPresence.Read(
                Reader(M13DepartureRiskHostTests.CompanionFacts(1, 1, 1, (int)M09RuiyaOutcome.Rescued)));
            Assert.That(notRescued.XiaoqiPresent, Is.True);
            Assert.That(notRescued.TaoJiPresent, Is.False, "Not brought home in M07, not at the boatyard.");

            Assert.That(M13CompanionPresence.Read(Reader(new Dictionary<string, int>())).XiaoqiPresent, Is.False);
            Assert.That(new M13CompanionPresence(false, true, null, xiaoqiPresent: true).XiaoqiPresent, Is.False);
        }

        [Test]
        public void TheShedHearsXiaoqiThenSeesTaoJiWork()
        {
            AssertScene(RpgUiLocalization.Chinese, true, true,
                "小七", "师傅去哪儿修水闸，我就去哪儿递扳手！", "比小七的零件还整齐。");
            AssertScene(RpgUiLocalization.English, true, true,
                "Xiaoqi", "hand her the wrench", "neater than Xiaoqi's parts");
            AssertScene(RpgUiLocalization.Chinese, false, true, null, null, "木楔按大小码齐，码成一排。");
        }

        private static void AssertScene(string language, bool xiaoqi, bool taoJi,
            string speaker, string line, string taoJiEnd)
        {
            var root = new GameObject("M13 Xiaoqi and Tao Ji " + language);
            string previous = RpgUiLocalization.Language;
            M13DepartureRiskView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M13DepartureRiskView(root.transform, new M13DepartureRiskSession(), _ => { },
                    new M13CompanionPresence(xiaoqi, true, M09RuiyaOutcome.Rescued, xiaoqi, taoJi));
                Assert.That(view.ShowsCompanionScene, Is.True);
                string full = view.Pager.FullText;
                if (line != null)
                {
                    StringAssert.Contains(line, full);
                    Assert.That(full.IndexOf(line, System.StringComparison.Ordinal),
                        Is.GreaterThan(full.IndexOf(language == RpgUiLocalization.Chinese ? "欧林：" : "Oulin:",
                            System.StringComparison.Ordinal)), "After Oulin, before A Yuan.");
                    bool spoke = false;
                    for (int guard = 0; guard < 200; guard++)
                    {
                        if (view.Pager.CurrentPage.Contains(line.Substring(0, 6)))
                        {
                            Assert.That(view.Pager.CurrentSpeaker, Is.EqualTo(speaker));
                            spoke = true;
                            break;
                        }
                        if (!view.Pager.HasMorePages) break;
                        view.Pager.RevealPage();
                        view.Pager.Continue();
                    }
                    Assert.That(spoke, Is.True, "Xiaoqi's line gets his nameplate.");
                }
                else
                {
                    StringAssert.DoesNotContain("小七：", full);
                }
                StringAssert.Contains(taoJiEnd, full);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }

        private static System.Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;
    }
}
