using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M11: with the third squad under Lu Jun, you tell Hao Lie to leave the
    /// tickets or stay out of it. His M16 letter answers that choice, and says
    /// nothing about tickets when the save holds no night at Huilan.
    /// </summary>
    public sealed class M16HaoLieLetterTests
    {
        private const string Left = "m16.epilogue.letter.third_squad_left_tickets";
        private const string Took = "m16.epilogue.letter.third_squad_took_tickets";

        [Test]
        public void HisLetterAnswersWhatYouSaidAtTheTicketTable()
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                {
                    RpgUiLocalization.SetLanguage(language);
                    AssertLetter(language, aspect, M11ThirdSquadConscriptionStance.RefusedForcedConscription, Left);
                    AssertLetter(language, aspect, M11ThirdSquadConscriptionStance.ParticipatedInEnforcement, Took);
                    AssertLetter(language, aspect, M11ThirdSquadConscriptionStance.NotInPass, null);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        // NotInPass here means M11 was never saved: an enlisted squad is
        // always at the pass, so a saved M11 record cannot hold it.
        private static void AssertLetter(string language, float aspect,
            M11ThirdSquadConscriptionStance stance, string expected)
        {
            string label = $"{language} {aspect} {stance}";
            var values = new Dictionary<string, int>();
            Func<string, int> reader = key => values.TryGetValue(key, out int value) ? value : 0;
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: (read, write) =>
            {
                Assert.That(RC05ThirdSquadFacts.TryRecord(new RC05ThirdSquadRecord(
                    true, RC05Resolution.EnlistUnderLuJun, false, false, false), read, write), Is.True, label);
                if (stance != M11ThirdSquadConscriptionStance.NotInPass)
                    RecordHuilan(stance, read, write, label);
            });
            var root = new GameObject("Hao Lie's letter");
            try
            {
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, reader,
                    (key, value) => values[key] = value))
                {
                    Assert.That(host.TryOpen(), Is.True, label);
                    Assert.That(host.Session.ThirdSquadAtHuilan, Is.EqualTo(stance), label);
                    M16EpilogueView view = host.ActiveView;
                    view.LayoutForViewportAspect(aspect);
                    view.ProceedToDeskButton.onClick.Invoke();
                    for (int i = 0; i < 12 && view.LastReadLetter != M16DeliveredLettersFlags.RC05ThirdSquad; i++)
                        view.ReadNextLetterButton.onClick.Invoke();
                    Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.RC05ThirdSquad), label);
                    foreach (string key in new[] { Left, Took })
                        Assert.That(view.Pager.FullText.Contains(RpgUiLocalization.Get(key)),
                            Is.EqualTo(key == expected), label + " " + key);
                    AssertPagesFit(view, label, expected, language, aspect);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RecordHuilan(M11ThirdSquadConscriptionStance stance,
            Func<string, int> read, Action<string, int> write, string label)
        {
            Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                23, 23, M09BerthExchangeFlags.ShipwrightExtraBerths,
                qiDebtDisclosedHere: false, shenReconciled: false), read, write), Is.True, label);
            Assert.That(M10AssemblyFacts.TryEvaluateRC05SupplyNeed(read, out bool families), Is.True, label);
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.KeepConfidential, M10SupplyContractStatus.SignedFullCoverage,
                false, families, true), read, write), Is.True, label);
            Assert.That(M11ReverseRescueFacts.TryRecord(new M11ReverseRescueRecord(
                true, M11PassEntryMethod.LandGateNegotiation, true, stance,
                M11RescueProvider.ShenLiShallowBoat, 3, true,
                M11ShenDivisionPact.MutualConsultAndDivision), read, write), Is.True, label);
        }

        private static void AssertPagesFit(M16EpilogueView view, string label, string expected,
            string language, float aspect)
        {
            int width = aspect < 1f ? 320 : 960;
            int height = aspect >= 1f ? 540 : aspect < 0.5f ? 800 : 568;
            bool chinese = language == RpgUiLocalization.Chinese;
            for (int page = 0; page < 20; page++)
            {
                // A new canvas takes its real scale here; the next Sync lays
                // the page out for it, as LateUpdate does in play.
                Canvas.ForceUpdateCanvases();
                view.Pager.RevealPage();
                Assert.That(view.Pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f),
                    label + " page " + page);
                if (expected != null && view.Pager.PageText.text.Contains(chinese ? "码头那天" : "That day"))
                    RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                        $"m16-hao-lie-{(expected == Left ? "left" : "took")}-{(chinese ? "zh" : "en")}-{width}x{height}",
                        width, height);
                if (!view.Pager.HasMorePages)
                    return;
                view.Pager.Continue();
            }
            Assert.Fail(label + ": the letter never ended.");
        }
    }
}
