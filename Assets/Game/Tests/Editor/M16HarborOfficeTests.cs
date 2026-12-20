using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 一·港务署和案卷: Han Qiao keeps his chair under an
    /// oversight register unless M10 published his battle-report draft; Yi Lei
    /// sorts Rus's and Lu Jun's files, Rus's by his M07 fate, with Yida's
    /// statement only when M07 handed him to the inspector.
    /// </summary>
    public sealed class M16HarborOfficeTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static void PublishHanDraft(Func<string, int> read, Action<string, int> write)
        {
            Assert.That(M09BerthTableFacts.TryRecord(M09SplitCommitTestFacts.StandardTable, read, write),
                Is.True);
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.PublishDraft, M10SupplyContractStatus.SignedFullCoverage,
                leverageWeakenedByRC02: false, coversRC05MountainFamilies: false,
                bellTowerSeizureHeard: true), read, write), Is.True);
        }

        [Test]
        public void HanQiaoKeepsHisChairUnlessM10PublishedTheDraft()
        {
            AssertOffice(null, M07RusFate.Arrested, M07YidaChoice.HandToInspector,
                false, "鲁斯被捕了", true, "m16-harbor-office-han");
            AssertOffice(PublishHanDraft, M07RusFate.Fled, M07YidaChoice.LeaveBehind,
                true, "鲁斯跑了", false, "m16-harbor-office-empty-desk");
        }

        [Test]
        public void RusFileFollowsHisM07Fate()
        {
            AssertOffice(null, M07RusFate.LostContract, M07YidaChoice.LeaveBehind,
                false, "鲁斯丢了合同", false, null);
            AssertOffice(null, M07RusFate.Sheltered, M07YidaChoice.HandToInspector,
                false, "鲁斯有人护着", true, null);
        }

        private static void AssertOffice(Action<Func<string, int>, Action<string, int>> record,
            M07RusFate rus, M07YidaChoice yida, bool emptyDesk, string rusZh, bool yidaInFile,
            string capture)
        {
            var root = new GameObject("M16 harbor office");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                    moreCases: record, rusFate: rus, yida: yida);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    Assert.That(host.Session.HanQiaoLostHisSeat, Is.EqualTo(emptyDesk));
                    Assert.That(host.Session.RusFate, Is.EqualTo(rus));
                    Assert.That(host.Session.YidaTestimonyInFile, Is.EqualTo(yidaInFile));
                    var view = host.ActiveView;
                    view.VisitOulinAndWestLaneButton.onClick.Invoke();
                    view.VisitOulinAndWestLaneButton.onClick.Invoke();
                    string zh = view.Pager.FullText.Replace("\n", "");
                    Assert.That(zh.Contains("监察的登记册"), Is.EqualTo(!emptyDesk));
                    Assert.That(zh.Contains("办公桌空了出来"), Is.EqualTo(emptyDesk));
                    StringAssert.Contains("一摞是鲁斯的，一摞是陆钧的", zh);
                    StringAssert.Contains(rusZh, zh);
                    Assert.That(zh.Contains("易达的证词"), Is.EqualTo(yidaInFile));
                    StringAssert.Contains("账不会因为结局就消掉。我会一直留着。", zh);
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    string en = view.Pager.FullText.Replace("\n", " ");
                    Assert.That(en.Contains("oversight register"), Is.EqualTo(!emptyDesk));
                    Assert.That(en.Contains("old desk stands empty"), Is.EqualTo(emptyDesk));
                    StringAssert.Contains("I'll keep them, always.", en);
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
