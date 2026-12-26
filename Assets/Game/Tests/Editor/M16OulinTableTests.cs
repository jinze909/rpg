using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 一·欧林家的饭桌: Oulin is home cursing at a lock and
    /// sets out a hot dish; Ruiya sits at the table with the fish market's
    /// accounts only when M09 actually got her out.
    /// </summary>
    public sealed class M16OulinTableTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static Action<Func<string, int>, Action<string, int>> Ruiya(M09RuiyaOutcome outcome) =>
            (read, write) =>
            {
                Assert.That(M09BerthTableFacts.TryRecord(M09SplitCommitTestFacts.StandardTable,
                    read, write), Is.True);
                Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(outcome, read, write), Is.True);
            };

        [Test]
        public void RuiyaSitsAtTheTableOnlyWhenSheWasGotOut()
        {
            AssertTable(null, false, null);
            AssertTable(Ruiya(M09RuiyaOutcome.Deferred), false, null);
            AssertTable(Ruiya(M09RuiyaOutcome.NotRescued), false, null);
            AssertTable(Ruiya(M09RuiyaOutcome.Rescued), true, "m16-oulin-table-ruiya");
        }

        private static void AssertTable(Action<Func<string, int>, Action<string, int>> record,
            bool ruiya, string capture)
        {
            var root = new GameObject("M16 Oulin table");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: record);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    Assert.That(host.Session.RuiyaAtOulinsTable, Is.EqualTo(ruiya));
                    var view = host.ActiveView;
                    view.VisitOulinAndWestLaneButton.onClick.Invoke();
                    Assert.That(host.Session.StopsVisited & M16WalkStops.OulinDinnerTableStop,
                        Is.EqualTo(M16WalkStops.OulinDinnerTableStop));
                    string zh = view.Pager.FullText.Replace("\n", "");
                    StringAssert.Contains("他正在里面骂一把锁", zh);
                    StringAssert.Contains("今天这把门锁我不打分", zh);
                    Assert.That(zh.Contains("你那份船钱，我记着呢"), Is.EqualTo(ruiya));
                    Assert.That(zh.Contains("盐煎鱼"), Is.False, "no M10 contract, so no ship brought the fish");
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    string en = view.Pager.FullText.Replace("\n", " ");
                    StringAssert.Contains("cursing at a lock", en);
                    Assert.That(en.Contains("I've got it written down."), Is.EqualTo(ruiya));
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
