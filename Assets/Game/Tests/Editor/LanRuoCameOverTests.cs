using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// RC-03 with the charter amended puts Lan Ruo on the M09 berth table.
    /// When that table left nobody behind she is in Linchao: she answers at the
    /// M15 roll call, and in M16 comes to the door instead of writing.
    /// </summary>
    public sealed class LanRuoCameOverTests
    {
        private const string RollCall = "m15.final_roll_call.rollcall.lan_ruo";
        private const string AtTheDoor = "m16.epilogue.letter.baiji_lan_ruo";
        private const string StillWaiting = "m16.epilogue.letter.baiji_charter";

        [Test]
        public void OnlyAFullTableWithHerNameBringsHerOver()
        {
            Assert.That(M09WaitingList.LanRuoCameOver(null), Is.False);
            Assert.That(M09WaitingList.LanRuoCameOver(_ => 0), Is.False);
            Assert.That(CameOver(RC03Resolution.AmendCharterWithSuccessors, 24, 24), Is.True);
            Assert.That(CameOver(RC03Resolution.AmendCharterWithSuccessors, 25, 24), Is.True);
            Assert.That(CameOver(RC03Resolution.AmendCharterWithSuccessors, 23, 24), Is.False,
                "One name short: the table does not say whose.");
            Assert.That(CameOver(RC03Resolution.AmendCharterWithSuccessors, 23, 23), Is.False,
                "Her row was never on this table.");
            Assert.That(CameOver(RC03Resolution.SecretlyEvacuateLanRuo, 24, 24), Is.False);
            Assert.That(CameOver(RC03Resolution.StayOneYearByConsent, 24, 24), Is.False);
        }

        private static bool CameOver(RC03Resolution resolution, int berths, int names) =>
            M09WaitingList.LanRuoCameOver(Reader(Seed(resolution, berths, names)));

        private static Dictionary<string, int> Seed(RC03Resolution resolution, int berths, int names)
        {
            var values = new Dictionary<string, int>();
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: (read, write) =>
            {
                Assert.That(RC03BaijiMineFacts.TryRecord(new RC03BaijiMineRecord(
                    RC03IslandVisits.All, resolution, true, true,
                    resolution == RC03Resolution.StayOneYearByConsent, true), read, write), Is.True);
                Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                    berths, names, M09BerthExchangeFlags.ShipwrightExtraBerths,
                    qiDebtDisclosedHere: false, shenReconciled: false), read, write), Is.True);
            });
            return values;
        }

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void SheAnswersAtTheRollCallBetweenChenYanAndDingYue()
        {
            InEveryLayout((root, language, aspect, label) =>
            {
                foreach (bool present in new[] { true, false })
                {
                    var view = new M15FinalRollCallView(root, new M15FinalRollCallSession(false, 0,
                        chenYanOutcome: RC01ChenYanOutcome.KeepMarkedDead,
                        dingYueResolution: RC04Resolution.BringDingYueBack,
                        lanRuoPresent: present), (r, i, s) => { });
                    try
                    {
                        view.LayoutForViewportAspect(aspect);
                        view.HanQiaoReaderButton.onClick.Invoke();
                        string text = view.Pager.FullText;
                        int here = text.IndexOf(RpgUiLocalization.Get(RollCall), StringComparison.Ordinal);
                        Assert.That(here >= 0, Is.EqualTo(present), label);
                        if (present)
                        {
                            Assert.That(here, Is.GreaterThan(text.IndexOf(RpgUiLocalization.Get(
                                "m15.final_roll_call.rollcall.chen_yan_unanswered"), StringComparison.Ordinal)), label);
                            Assert.That(here, Is.LessThan(text.IndexOf(RpgUiLocalization.Get(
                                "m15.final_roll_call.rollcall.ding_yue"), StringComparison.Ordinal)), label);
                        }
                        AssertPagesFit(view.Pager, view.Panel, label, present ? "m15" : null, language, aspect);
                    }
                    finally
                    {
                        view.Dispose();
                    }
                }
            });
        }

        [Test]
        public void InTheEpilogueSheComesToTheDoorInsteadOfWriting()
        {
            InEveryLayout((root, language, aspect, label) =>
            {
                foreach (int berths in new[] { 24, 23 })
                {
                    bool here = berths == 24;
                    var values = Seed(RC03Resolution.AmendCharterWithSuccessors, berths, 24);
                    using (var host = new M16EpilogueHost(root, () => true, () => true,
                        () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                        (key, value) => values[key] = value))
                    {
                        Assert.That(host.TryOpen(), Is.True, label);
                        Assert.That(host.Session.LanRuoInLinchao, Is.EqualTo(here), label);
                        M16EpilogueView view = host.ActiveView;
                        view.LayoutForViewportAspect(aspect);
                        view.ProceedToDeskButton.onClick.Invoke();
                        for (int i = 0; i < 12 && view.LastReadLetter != M16DeliveredLettersFlags.RC03Baiji; i++)
                            view.ReadNextLetterButton.onClick.Invoke();
                        Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.RC03Baiji), label);
                        Assert.That(view.Pager.FullText.Contains(RpgUiLocalization.Get(AtTheDoor)),
                            Is.EqualTo(here), label);
                        Assert.That(view.Pager.FullText.Contains(RpgUiLocalization.Get(StillWaiting)),
                            Is.EqualTo(!here), label);
                        AssertPagesFit(view.Pager, view.Panel, label, here ? "m16" : null, language, aspect);
                    }
                }
            });
        }

        private static void InEveryLayout(Action<Transform, string, float, string> check)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                {
                    var root = new GameObject("Lan Ruo came over");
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
            string capture, string language, float aspect)
        {
            int width = aspect < 1f ? 320 : 960;
            int height = aspect >= 1f ? 540 : aspect < 0.5f ? 800 : 568;
            bool chinese = language == RpgUiLocalization.Chinese;
            for (int page = 0; page < 80; page++)
            {
                // A new canvas takes its real scale here; the next Sync lays
                // the page out for it, as LateUpdate does in play.
                Canvas.ForceUpdateCanvases();
                pager.RevealPage();
                Assert.That(pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f), label + " page " + page);
                if (capture != null && pager.PageText.text.Contains(chinese ? "蓝箬" : "Lan Ruo"))
                    RpgFrameCapture.CaptureOverlayCanvasAt(panel.GetComponentInParent<Canvas>(),
                        $"lan-ruo-{capture}-{(chinese ? "zh" : "en")}-{width}x{height}", width, height);
                if (!pager.HasMorePages)
                    return;
                pager.Continue();
            }
            Assert.Fail(label + ": the passage never ended.");
        }
    }
}
