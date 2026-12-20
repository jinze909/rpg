using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 一·西巷: Aunt Jiang and Xiaodou airing quilts; the
    /// iron box shows crossed-out instalment slips only when M15 settled the
    /// pension, and Xiaodou teaches the real Whitewater line only when M04
    /// recorded that you taught it to her.
    /// </summary>
    public sealed class M16WestLaneTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void TheBoxAndXiaodousLineFollowTheSave()
        {
            AssertLane(M15FinalIdentityResponse.PublicTrueName, M15PensionClosure.StoppedAndReconciled,
                1, true, true, "m16-west-lane-rope");
            AssertLane(M15FinalIdentityResponse.PrivateCustodianResponse, M15PensionClosure.UnchangedOrPrivate,
                2, false, false, "m16-west-lane-stage");
            AssertLane(M15FinalIdentityResponse.PrivateCustodianResponse, M15PensionClosure.StoppedAndReconciled,
                0, true, false, null);
        }

        private static void AssertLane(M15FinalIdentityResponse identity, M15PensionClosure pension,
            int realLineRecorded, bool slips, bool rope, string capture)
        {
            var root = new GameObject("M16 West Lane");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                    identity: identity, pension: pension);
                values[M04XiaodouFarewellFacts.RealLineKey] = realLineRecorded;
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    Assert.That(host.Session.PensionReconciled, Is.EqualTo(slips));
                    Assert.That(host.Session.XiaodouKnowsTheRealLine, Is.EqualTo(rope));
                    var view = host.ActiveView;
                    view.VisitOulinAndWestLaneButton.onClick.Invoke();
                    view.VisitOulinAndWestLaneButton.onClick.Invoke();
                    Assert.That(host.Session.StopsVisited & M16WalkStops.WestLaneAndHarborOfficeStop,
                        Is.EqualTo(M16WalkStops.WestLaneAndHarborOfficeStop));
                    string zh = view.Pager.FullText.Replace("\n", "");
                    StringAssert.Contains("姜婶和小豆在晒被子", zh);
                    Assert.That(zh.Contains("最上面那张已经划掉了"), Is.EqualTo(slips));
                    Assert.That(zh.Contains("盒盖合着"), Is.EqualTo(!slips));
                    Assert.That(zh.Contains("谁带了多余的绳子"), Is.EqualTo(rope));
                    Assert.That(zh.Contains("谁带了多余的桌子"), Is.EqualTo(rope));
                    Assert.That(zh.Contains("桥在我在"), Is.EqualTo(!rope));
                    StringAssert.Contains("港务署那边", zh);
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    string en = view.Pager.FullText.Replace("\n", " ");
                    StringAssert.Contains("Aunt Jiang and Xiaodou are airing quilts", en);
                    Assert.That(en.Contains("the top one has been crossed out"), Is.EqualTo(slips));
                    Assert.That(en.Contains("who has spare rope!"), Is.EqualTo(rope));
                    Assert.That(en.Contains("While the bridge stands, so do I!"), Is.EqualTo(!rope));
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-en");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
