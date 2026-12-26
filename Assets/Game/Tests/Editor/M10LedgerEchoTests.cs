using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M10 三·选择: trading Han Qiao's battle-report draft or
    /// keeping it for him each promise something. M12, M13 and M16 show it:
    /// his public notice and early berths, or the explanation owed to Aunt
    /// Jiang and the favour owed to him. Publishing keeps its own outcome.
    /// </summary>
    public sealed class M10LedgerEchoTests
    {
        private const string Bargain = "m12.bridge_truth.han.kept_bargain";
        private const string OwedInPerson = "m12.bridge_truth.jiang.owed_in_person";
        private const string OwedLetter = "m12.bridge_truth.jiang.owed_letter";
        private const string Notice = "m16.epilogue.afternoon.office_han_notice";
        private const string Favour = "m16.epilogue.afternoon.office_han_favour";

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void TheBellTowerNightShowsWhatTheDraftBought()
        {
            AssertStatements(M10HanLedgerUse.TradeForConcessions, M12JiangShenPresence.InPerson, Bargain);
            AssertStatements(M10HanLedgerUse.KeepConfidential, M12JiangShenPresence.InPerson, OwedInPerson);
            AssertStatements(M10HanLedgerUse.KeepConfidential, M12JiangShenPresence.LetterDelivered, OwedLetter);
            AssertStatements(M10HanLedgerUse.KeepConfidential, M12JiangShenPresence.None, null);
            AssertStatements(M10HanLedgerUse.PublishDraft, M12JiangShenPresence.InPerson, null);
        }

        private static void AssertStatements(M10HanLedgerUse use, M12JiangShenPresence jiang, string expected)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                {
                    string label = $"{use} {jiang} {language} {aspect}";
                    var root = new GameObject("M10 ledger echo in M12");
                    try
                    {
                        RpgUiLocalization.SetLanguage(language);
                        var values = new Dictionary<string, int>();
                        Func<string, int> read = Reader(values);
                        Action<string, int> write = (key, value) => values[key] = value;
                        ReturnFinaleFlowHostTests.SeedThroughM09(values);
                        ReturnFinaleFlowHostTests.RecordM10AndM11(read, write, true, use);
                        using (var host = new M12BridgeTruthHost(root.transform, () => true,
                            () => false, () => false, () => true, () => false, () => jiang, () => true, read, write))
                        {
                            Assert.That(host.TryOpen(), Is.True, label);
                            M12BridgeTruthView view = host.ActiveView;
                            view.LayoutForViewportAspect(aspect);
                            view.SomeWantNoMoreWarButton.onClick.Invoke();
                            view.Pager.FinishAll();
                            view.HearJiangShenButton.onClick.Invoke();
                            string heard = view.Pager.FullText;
                            AssertPagesFit(view, label + " Jiang",
                                expected == OwedInPerson || expected == OwedLetter, expected, language, aspect);
                            view.Pager.FinishAll();
                            view.HearHanAndYiLeiButton.onClick.Invoke();
                            heard += view.Pager.FullText;
                            AssertPagesFit(view, label + " Han", expected == Bargain, expected, language, aspect);
                            foreach (string key in new[] { Bargain, OwedInPerson, OwedLetter })
                                Assert.That(heard.Contains(RpgUiLocalization.Get(key).Trim()),
                                    Is.EqualTo(key == expected), label + " " + key);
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
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        private static void AssertPagesFit(M12BridgeTruthView view, string label, bool capture,
            string key, string language, float aspect)
        {
            bool portrait = aspect < 1f;
            int height = !portrait ? 540 : aspect < 0.5f ? 800 : 568;
            string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
            Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
            for (int page = 0; page < 40; page++)
            {
                view.Pager.RevealPage();
                Canvas.ForceUpdateCanvases();
                Assert.That(view.Pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f),
                    label + " page " + page);
                if (capture)
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        $"m10-echo-{key.Split('.').Last()}-{suffix}-{(portrait ? 320 : 960)}x{height}-p{page + 1}",
                        portrait ? 320 : 960, height);
                if (!view.Pager.HasMorePages)
                    return;
                view.Pager.Continue();
            }
            Assert.Fail(label + ": the passage never ended.");
        }

        [Test]
        public void TheTradedBerthsAreReadyBeforeTheOthers()
        {
            M13PreparationTable? traded = M13PreparationTable.Read(
                Reader(M13PreparationTableTests.Seed(M10HanLedgerUse.TradeForConcessions)));
            Assert.That(traded.HasValue, Is.True);
            Assert.That(traded.Value.LineKeys[1], Is.EqualTo(M13PreparationTable.BerthsHanEarlyKey));
            Assert.That(RpgUiLocalization.Get(M13PreparationTable.BerthsHanEarlyKey, RpgUiLocalization.Chinese),
                Does.StartWith("第一项，"));

            M13PreparationTable? kept = M13PreparationTable.Read(
                Reader(M13PreparationTableTests.Seed(M10HanLedgerUse.KeepConfidential)));
            Assert.That(kept.Value.LineKeys[1], Is.EqualTo(M13PreparationTable.BerthsKey));
            M13PreparationTable? published = M13PreparationTable.Read(
                Reader(M13PreparationTableTests.Seed(M10HanLedgerUse.PublishDraft)));
            Assert.That(published.Value.LineKeys[1], Is.EqualTo(M13PreparationTable.BerthsHanOutKey));
        }

        [Test]
        public void TheHarborOfficeRemembersTheDraftWhileHeKeepsHisChair()
        {
            AssertOffice(M10HanLedgerUse.TradeForConcessions, Notice);
            AssertOffice(M10HanLedgerUse.KeepConfidential, Favour);
            AssertOffice(M10HanLedgerUse.PublishDraft, null);
        }

        private static void AssertOffice(M10HanLedgerUse use, string expected)
        {
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("M10 ledger echo in M16");
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    var values = new Dictionary<string, int>();
                    M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: (read, write) =>
                    {
                        M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);
                        Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                            true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                            use, M10SupplyContractStatus.SignedFullCoverage, false, false, true), read, write), Is.True);
                    });
                    using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                        () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                        (key, value) => values[key] = value))
                    {
                        Assert.That(host.TryOpen(), Is.True);
                        M16EpilogueView view = host.ActiveView;
                        view.VisitOulinAndWestLaneButton.onClick.Invoke();
                        view.VisitOulinAndWestLaneButton.onClick.Invoke();
                        foreach (string key in new[] { Notice, Favour })
                            Assert.That(view.Pager.FullText.Contains(RpgUiLocalization.Get(key).Trim()),
                                Is.EqualTo(key == expected), $"{use} {language} {key}");
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
