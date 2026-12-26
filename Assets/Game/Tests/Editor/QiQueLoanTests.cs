using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// CHARACTERS.md 祁雀: her ship is mortgaged on Han Qiao's ledger and she
    /// is pressed first if you fall out with him. M13 shows the demand, and
    /// M16's ledger remembers it and the payment she missed for you in M09.
    /// </summary>
    public sealed class QiQueLoanTests
    {
        private const string Notice = "m13.departure_risk.scene.qi_que.loan_notice";
        private const string Answer = "m13.departure_risk.scene.qi_que.loan_answer";
        private const string PaidLate = "m16.epilogue.afternoon.warehouse_paid_late";
        private const string CalledIn = "m16.epilogue.afternoon.warehouse_loan_called_in";

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void SheIsPressedOnlyWhenYouKnowOfTheLoanAndHanQiaoLostHisPost()
        {
            foreach (bool known in new[] { true, false })
            foreach (var ledger in new[] { M10HanLedgerUse.PublishDraft, M10HanLedgerUse.KeepConfidential })
            {
                var values = M13PreparationTableTests.Seed(ledger);
                if (known)
                    values[M02QiQueDebtFacts.DebtKnownKey] = 1;
                string label = known + " " + ledger;
                Assert.That(M13CompanionPresence.Read(Reader(values)).QiQueLoanCalledIn,
                    Is.EqualTo(known && ledger == M10HanLedgerUse.PublishDraft), label);
                Assert.That(M09QiQueLoan.PaidLate(Reader(values)), Is.False, label);
            }
            Assert.That(M13CompanionPresence.Read(Reader(new Dictionary<string, int>())).QiQueLoanCalledIn,
                Is.False, "An empty save knows nothing.");
        }

        [Test]
        public void TheDemandLiesUnderHerRosterAndTheShipStillSails()
        {
            InEveryLayout((root, language, aspect, label) =>
            {
                foreach (bool calledIn in new[] { false, true })
                {
                    var view = new M13DepartureRiskView(root, new M13DepartureRiskSession(), _ => { },
                        new M13CompanionPresence(true, true, M09RuiyaOutcome.Rescued, qiQueLoanCalledIn: calledIn));
                    try
                    {
                        view.LayoutForViewportAspect(aspect);
                        string full = view.Pager.FullText;
                        Assert.That(full.Contains(RpgUiLocalization.Get(Notice)), Is.EqualTo(calledIn), label);
                        Assert.That(full.Contains(RpgUiLocalization.Get(Answer)), Is.EqualTo(calledIn), label);
                        AssertPagesFit(view.Pager, view.Panel, label, calledIn ? "m13" : null, language, aspect,
                            language == RpgUiLocalization.Chinese ? "催款单" : "demand");
                    }
                    finally
                    {
                        view.Dispose();
                    }
                }
            });
        }

        [Test]
        public void HerLedgerInTheEpilogueKeepsBothSheets()
        {
            InEveryLayout((root, language, aspect, label) =>
            {
                AssertLedger(root, language, aspect, label, M09BerthExchangeFlags.QiQueCargoVoyage,
                    M10HanLedgerUse.PublishDraft, PaidLate, CalledIn);
                AssertLedger(root, language, aspect, label, M09BerthExchangeFlags.QiQueCargoVoyage,
                    M10HanLedgerUse.KeepConfidential, PaidLate);
                AssertLedger(root, language, aspect, label, M09BerthExchangeFlags.ShipwrightExtraBerths,
                    M10HanLedgerUse.PublishDraft);
            });
        }

        private static void AssertLedger(Transform root, string language, float aspect, string label,
            M09BerthExchangeFlags exchange, M10HanLedgerUse use, params string[] expected)
        {
            label += $" {exchange} {use}";
            bool cargo = exchange == M09BerthExchangeFlags.QiQueCargoVoyage;
            var values = new Dictionary<string, int>();
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: (read, write) =>
            {
                Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                    23, 23, exchange, qiDebtDisclosedHere: cargo, shenReconciled: false), read, write), Is.True, label);
                ReturnFinaleFlowHostTests.RecordM10AndM11(read, write, true, use);
                Assert.That(M12BridgeTruthFacts.TryRecord(new M12BridgeTruthRecord(
                    false, false, M12LuConfrontationReply.YouTookTheirRoad, true, M12StatementFlags.AllWithShenLi,
                    false, use == M10HanLedgerUse.PublishDraft, M12TruthDisclosure.WillingKnowersLedger,
                    M12JiangShenPresence.InPerson, true), read, write), Is.True, label);
            });
            using (var host = new M16EpilogueHost(root, () => true, () => true,
                () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                (key, value) => values[key] = value))
            {
                Assert.That(host.TryOpen(), Is.True, label);
                M16EpilogueView view = host.ActiveView;
                view.LayoutForViewportAspect(aspect);
                view.VisitQiQueButton.onClick.Invoke();
                foreach (string key in new[] { PaidLate, CalledIn })
                    Assert.That(view.Pager.FullText.Contains(RpgUiLocalization.Get(key)),
                        Is.EqualTo(Array.IndexOf(expected, key) >= 0), label + " " + key);
                AssertPagesFit(view.Pager, view.Panel, label, expected.Length == 2 ? "m16" : null, language, aspect,
                    language == RpgUiLocalization.Chinese ? "船贷" : "boat loan");
            }
        }

        private static void InEveryLayout(Action<Transform, string, float, string> check)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                {
                    var root = new GameObject("Qi Que's loan");
                    try
                    {
                        RpgUiLocalization.SetLanguage(language);
                        check(root.transform, language, aspect, $"{language} {aspect}");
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

        private static void AssertPagesFit(RpgDialoguePager pager, RectTransform panel, string label,
            string capture, string language, float aspect, string captureWhen)
        {
            int width = aspect < 1f ? 320 : 960;
            int height = aspect >= 1f ? 540 : aspect < 0.5f ? 800 : 568;
            for (int page = 0; page < 60; page++)
            {
                pager.RevealPage();
                Canvas.ForceUpdateCanvases();
                Assert.That(pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f), label + " page " + page);
                if (capture != null && pager.PageText.text.Contains(captureWhen))
                    RpgFrameCapture.CaptureOverlayCanvasAt(panel.GetComponentInParent<Canvas>(),
                        $"qi-que-loan-{capture}-{(language == RpgUiLocalization.Chinese ? "zh" : "en")}-{width}x{height}",
                        width, height);
                if (!pager.HasMorePages)
                    return;
                pager.Continue();
            }
            Assert.Fail(label + ": the passage never ended.");
        }
    }
}
