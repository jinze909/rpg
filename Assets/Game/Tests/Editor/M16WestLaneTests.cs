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

        [Test]
        public void TheTwoIronBoxOutcomesSurviveShortPortraitPagination()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (bool chinese in new[] { true, false })
                foreach (bool reconciled in new[] { true, false })
                {
                    string language = chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English;
                    RpgUiLocalization.SetLanguage(language);
                    var values = new Dictionary<string, int>();
                    M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                        identity: reconciled ? M15FinalIdentityResponse.PublicTrueName :
                            M15FinalIdentityResponse.PrivateCustodianResponse,
                        pension: reconciled ? M15PensionClosure.StoppedAndReconciled :
                            M15PensionClosure.UnchangedOrPrivate);
                    values[M04XiaodouFarewellFacts.RealLineKey] = reconciled ? 1 : 2;
                    var root = new GameObject("M16 short portrait iron box");
                    try
                    {
                        using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                            () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                            (key, value) => values[key] = value))
                        {
                            Assert.That(host.TryOpen(), Is.True);
                            Assert.That(host.Session.PensionReconciled, Is.EqualTo(reconciled));
                            var view = host.ActiveView;
                            view.VisitOulinAndWestLaneButton.onClick.Invoke();
                            view.VisitOulinAndWestLaneButton.onClick.Invoke();
                            view.LayoutForViewportAspect(320f / 568f);
                            var pager = view.Pager;
                            var canvas = view.Body.GetComponentInParent<Canvas>();
                            var visible = new System.Text.StringBuilder();
                            int pageCount = pager.PageCount;
                            Assert.That(pager.PageIndex, Is.Zero);
                            for (int page = 0; page < pageCount; page++)
                            {
                                pager.RevealPage();
                                Assert.That(pager.PageIndex, Is.EqualTo(page));
                                Assert.That(pager.PageText.text, Is.Not.Empty);
                                visible.Append(pager.PageText.text);
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    $"m16-west-lane-iron-box-{(reconciled ? "reconciled" : "closed")}-320x568-p{page + 1}-{(chinese ? "zh" : "en")}",
                                    320, 568);
                                if (!pager.HasMorePages) break;
                                Assert.That(pager.NextButton.gameObject.activeInHierarchy &&
                                    pager.NextButton.IsInteractable(), Is.True);
                                pager.NextButton.onClick.Invoke();
                            }
                            Assert.That(pager.PageIndex, Is.EqualTo(pageCount - 1));
                            string read = Compact(visible.ToString());
                            Assert.That(read, Is.EqualTo(Compact(pager.FullText)));
                            string present = reconciled ? "reconciled" : "closed";
                            string absent = reconciled ? "closed" : "reconciled";
                            string box = Compact(RpgUiLocalization.Get("m16.epilogue.afternoon.west_lane_box_" + present, language));
                            string other = Compact(RpgUiLocalization.Get("m16.epilogue.afternoon.west_lane_box_" + absent, language));
                            Assert.That(box, Is.Not.Empty);
                            Assert.That(other, Is.Not.Empty);
                            string opening = Compact(RpgUiLocalization.Get("m16.epilogue.afternoon.west_lane_quilts", language));
                            int turnsToBox = read.IndexOf(box, StringComparison.Ordinal);
                            Assert.That(opening, Is.Not.Empty);
                            Assert.That(read, Does.StartWith(opening).And.Not.Contain(other));
                            Assert.That(turnsToBox, Is.EqualTo(opening.Length));
                            string line = Compact(chinese ? (reconciled ? "谁带了多余的绳子" : "桥在我在") :
                                (reconciled ? "who has spare rope!" : "While the bridge stands, so do I!"));
                            Assert.That(read.IndexOf(line, StringComparison.Ordinal), Is.GreaterThan(turnsToBox));
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        private static string Compact(string text)
            => System.Text.RegularExpressions.Regex.Replace(text, @"\s+", "");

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
