using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 一·陆钧: Yi Lei's file on Lu Jun says how M14 route A
    /// settled him at the pass; without a route-A settlement it keeps the
    /// plain line.
    /// </summary>
    public sealed class M16LuJunFileTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static Action<Func<string, int>, Action<string, int>> RouteA(M14LuJunDisposition lu) =>
            (read, write) =>
            {
                Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                    M13ApproachRoute.RouteASupervisedCivilian, true, false, false, false),
                    read, write), Is.True);
                Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var m14), Is.True);
                Assert.That(m14.TryResolveRouteASupervisedSquare(true, true, lu), Is.True);
                Assert.That(m14.TryVerifyCivilianExit(18, 4, 3), Is.True);
                Assert.That(m14.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, write), Is.True);
            };

        [Test]
        public void LuJunsFileFollowsHowM14SettledHim()
        {
            AssertFile(RouteA(M14LuJunDisposition.WithdrewWithVolunteers),
                M14LuJunDisposition.WithdrewWithVolunteers, "带着自愿留下的人走了", "m16-lu-jun-file-withdrew");
            AssertFile(RouteA(M14LuJunDisposition.RelievedOfCommand),
                M14LuJunDisposition.RelievedOfCommand, "被解除了指挥权", null);
            AssertFile(RouteA(M14LuJunDisposition.Detained),
                M14LuJunDisposition.Detained, "等着听证", null);
            AssertFile(null, M14LuJunDisposition.NotSettledInRouteA, "陆钧那一摞更厚，一页一页，都留着。", null);
        }

        [Test]
        public void LuJunRemembersOnlyAPromiseThatWasBroken()
        {
            M12BridgeTruthRecord Bridge(bool promised, M12TruthDisclosure disclosure) => new M12BridgeTruthRecord(
                false, promised, M12LuConfrontationReply.SomeWantNoMoreWar,
                false, M12StatementFlags.RequiredBase, false, false, disclosure);

            Assert.That(M16EpilogueSession.LuJunRemembersTheBrokenPromise(null), Is.False);
            Assert.That(M16EpilogueSession.LuJunRemembersTheBrokenPromise(
                Bridge(true, M12TruthDisclosure.PublishTruth)), Is.True);
            Assert.That(M16EpilogueSession.LuJunRemembersTheBrokenPromise(
                Bridge(true, M12TruthDisclosure.WillingKnowersLedger)), Is.True);
            Assert.That(M16EpilogueSession.LuJunRemembersTheBrokenPromise(
                Bridge(true, M12TruthDisclosure.SealTruth)), Is.False, "the promise was kept");
            Assert.That(M16EpilogueSession.LuJunRemembersTheBrokenPromise(
                Bridge(false, M12TruthDisclosure.PublishTruth)), Is.False, "no promise was made");
            Assert.That(RpgUiLocalization.Get("m16.epilogue.afternoon.office_lu_jun_promise"), Is.Not.Empty);
        }

        [Test]
        public void SavedSecrecyChoiceChangesTheVisibleLuJunFileInBothShortPortraitLocales()
        {
            const int width = 320;
            const int height = 568;
            string language = RpgUiLocalization.Language;
            var root = new GameObject("M16 promise from M12 save");
            try
            {
                foreach (bool zh in new[] { true, false })
                foreach (var scenario in new[]
                {
                    (Disclosure: M12TruthDisclosure.PublishTruth, Promised: true, Label: "publish-broken"),
                    (Disclosure: M12TruthDisclosure.WillingKnowersLedger, Promised: true, Label: "ledger-broken"),
                    (Disclosure: M12TruthDisclosure.SealTruth, Promised: true, Label: "seal-kept"),
                    (Disclosure: M12TruthDisclosure.PublishTruth, Promised: false, Label: "publish-no-promise")
                })
                {
                    bool broken = scenario.Promised && scenario.Disclosure != M12TruthDisclosure.SealTruth;
                    RpgUiLocalization.SetLanguage(zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                    var values = new Dictionary<string, int>();
                    var read = Reader(values);
                    Action<string, int> write = (k, v) => values[k] = v;
                    M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                        moreCases: (_, __) => RecordSecrecyBranch(scenario.Disclosure, scenario.Promised, read, write));
                    var before = new Dictionary<string, int>(values);
                    using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                        () => M16RespectAgencyTone.RespectedOthersChoices, read, write))
                    {
                        Assert.That(host.TryOpen(), Is.True);
                        Assert.That(host.Session.LuJunRemembersBrokenPromise, Is.EqualTo(broken));
                        var view = host.ActiveView;
                        view.VisitOulinAndWestLaneButton.onClick.Invoke();
                        view.VisitOulinAndWestLaneButton.onClick.Invoke();
                        view.LayoutForViewportAspect((float)width / height);
                        var pager = view.Pager;
                        var canvas = view.Body.GetComponentInParent<Canvas>();
                        var visible = new System.Text.StringBuilder();
                        string target = zh ? "答应过我守口" : "promised me they would keep it quiet";
                        string sameFile = zh ? "陆钧那一摞更厚" : "Lu Jun's pile is thicker.";
                        string locale = zh ? "zh" : "en";
                        int captures = 0;
                        for (int i = 0, pageCount = pager.PageCount; i < pageCount; i++)
                        {
                            pager.RevealPage();
                            Assert.That(pager.PageIndex, Is.EqualTo(i));
                            Canvas.ForceUpdateCanvases();
                            var page = pager.PageText;
                            Assert.That(page.preferredHeight, Is.LessThanOrEqualTo(page.rectTransform.rect.height + 1f));
                            visible.Append(page.text);
                            bool capturesThisPage = broken
                                ? CompactPromiseText(page.text).Contains(CompactPromiseText(target))
                                : CompactPromiseText(page.text).Contains(CompactPromiseText(sameFile));
                            if (capturesThisPage)
                            {
                                captures++;
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    "m16-lu-jun-promise-" + scenario.Label +
                                    "-" + locale + "-320x568", width, height);
                            }
                            if (!pager.HasMorePages)
                                break;
                            Assert.That(pager.NextButton.IsInteractable(), Is.True);
                            pager.NextButton.onClick.Invoke();
                        }
                        Assert.That(CompactPromiseText(visible.ToString()).Contains(CompactPromiseText(target)),
                            Is.EqualTo(broken), "The saved disclosure must control the rendered file.");
                        Assert.That(captures, Is.EqualTo(1), "Capture the actual changed file page, not a neighboring page.");
                        CollectionAssert.AreEquivalent(before, values, "Reading the file does not change the save.");
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static string CompactPromiseText(string text) =>
            System.Text.RegularExpressions.Regex.Replace(text, @"\s+", "");

        private static void RecordSecrecyBranch(M12TruthDisclosure disclosure, bool promised,
            Func<string, int> read, Action<string, int> write)
        {
            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.KeepConfidential, M10SupplyContractStatus.SignedFullCoverage,
                false, false, true), read, write), Is.True);
            Assert.That(M11ReverseRescueFacts.TryRecord(new M11ReverseRescueRecord(
                true, M11PassEntryMethod.LandGateNegotiation, true,
                M11ThirdSquadConscriptionStance.NotInPass,
                M11RescueProvider.FallbackPaidArtisans, 0, false,
                M11ShenDivisionPact.NoneShenAbsent), read, write), Is.True);
            Assert.That(M12BridgeTruthSession.TryCreateFromSavedFacts(read,
                m03PriorConfession: true, m03SecrecyPromised: promised,
                shenLiParticipating: false, linSuPresent: false, out var meeting), Is.True);
            Assert.That(meeting.TryConfrontLuJun(M12LuConfrontationReply.YouSaidThatLastTime), Is.True);
            Assert.That(meeting.TryHearStatement(M12StatementFlags.JiangShenHeard), Is.True);
            Assert.That(meeting.TryHearStatement(M12StatementFlags.HanAndYiLeiHeard), Is.True);
            Assert.That(meeting.TryDecideTruthAndCommit(disclosure, read, write), Is.True);
        }

        private static void AssertFile(Action<Func<string, int>, Action<string, int>> record,
            M14LuJunDisposition expected, string zhLine, string capture)
        {
            var root = new GameObject("M16 Lu Jun file");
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
                    Assert.That(host.Session.LuJunDisposition, Is.EqualTo(expected));
                    var view = host.ActiveView;
                    view.VisitOulinAndWestLaneButton.onClick.Invoke();
                    view.VisitOulinAndWestLaneButton.onClick.Invoke();
                    string zh = view.Pager.FullText.Replace("\n", "");
                    StringAssert.Contains(zhLine, zh);
                    StringAssert.Contains("账不会因为结局就消掉", zh);
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    string en = view.Pager.FullText.Replace("\n", " ");
                    StringAssert.Contains("Lu Jun's pile is thicker.", en);
                    Assert.That(en.Contains("handed over the pass"),
                        Is.EqualTo(expected == M14LuJunDisposition.WithdrewWithVolunteers));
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
