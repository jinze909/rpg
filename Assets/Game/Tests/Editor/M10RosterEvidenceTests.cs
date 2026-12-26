using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M10.md 一·补: the roster cases the player settled lie on
    /// Yi Lei's table in the hall (RC-01/03/04), and the witness bench shows
    /// the Third Squad's choice (RC-05). Unsettled, torn or other outcomes
    /// show nothing; reading them writes nothing and changes no bargaining.
    /// </summary>
    public sealed class M10RosterEvidenceTests
    {
        private const string Lead = "m10.assembly.one_name.evidence_lead";
        private const string Restored = "m10.assembly.one_name.rc01_restored";
        private const string NewName = "m10.assembly.one_name.rc01_new_name";
        private const string Charter = "m10.assembly.one_name.rc03_charter";
        private const string Statement = "m10.assembly.one_name.rc04_statement";
        private const string EmptyBench = "m10.assembly.one_name.rc05_empty_bench";
        private const string Enlisted = "m10.assembly.one_name.rc05_enlisted";
        private static readonly string[] AllEvidenceKeys =
            { Lead, Restored, NewName, Charter, Statement, EmptyBench, Enlisted };

        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static readonly string[] Cast = { "Yi Lei", "伊蕾", "Han Qiao", "韩峤" };

        private static string Text(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private static Dictionary<string, int> SeedThroughM09()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover, true,
                    M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(new M07ExtractionRecord(
                M07ExecutedRoute.OfficialHandover,
                M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.HarborSupplyDebt,
                boardedFirstBatchCount: 10,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Arrested, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector,
                taoJiRescued: false), read, write), Is.True);

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);

            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);
            return values;
        }

        private static void RecordRC03(Dictionary<string, int> values, RC03Resolution resolution)
        {
            bool stay = resolution == RC03Resolution.StayOneYearByConsent;
            Assert.That(RC03BaijiMineFacts.TryRecord(new RC03BaijiMineRecord(
                RC03IslandVisits.All, resolution, true, true, stay, true),
                Reader(values), (k, v) => values[k] = v), Is.True);
        }

        private static void RecordRC04(Dictionary<string, int> values, RC04Resolution resolution)
        {
            bool song = resolution == RC04Resolution.KillMimicBeastWithAyuanSong;
            bool decoy = resolution == RC04Resolution.KillMimicBeastWithPreparedDecoy;
            Assert.That(RC04DingYueReefFacts.TryRecord(new RC04ReefRecord(
                RC04DingYueReefFacts.RequiredListeningRounds, song, resolution, decoy),
                Reader(values), (k, v) => values[k] = v), Is.True);
        }

        private static void RecordRC05(Dictionary<string, int> values, RC05Resolution resolution)
        {
            Assert.That(RC05ThirdSquadFacts.TryRecord(new RC05ThirdSquadRecord(
                trialDeliveryVerified: true, resolution,
                skirmishOccurred: false, realZhengYuanVerified: false,
                oldWomanStoneMentioned: false), Reader(values), (k, v) => values[k] = v), Is.True);
        }

        private static Dictionary<string, int> SeedAllOnTable()
        {
            var values = SeedThroughM09();
            RC01TestFacts.SeedCompleted(Reader(values), (k, v) => values[k] = v,
                RC01ChenYanOutcome.RestoreLivingName);
            RecordRC03(values, RC03Resolution.AmendCharterWithSuccessors);
            RecordRC04(values, RC04Resolution.BringDingYueBack);
            RecordRC05(values, RC05Resolution.ContinueSmuggling);
            return values;
        }

        [Test]
        public void EachRosterOutcomeMapsToItsEvidenceLine()
        {
            var rc01 = new Dictionary<RC01ChenYanOutcome, M10RosterEvidence>
            {
                { RC01ChenYanOutcome.RestoreLivingName, M10RosterEvidence.RC01RestoredName },
                { RC01ChenYanOutcome.IssueNewReturneeName, M10RosterEvidence.RC01NewName },
                { RC01ChenYanOutcome.KeepMarkedDead, M10RosterEvidence.None },
            };
            foreach (var pair in rc01)
            {
                var values = SeedThroughM09();
                RC01TestFacts.SeedCompleted(Reader(values), (k, v) => values[k] = v, pair.Key);
                Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(values)), Is.EqualTo(pair.Value), pair.Key.ToString());
            }

            var rc03 = new Dictionary<RC03Resolution, M10RosterEvidence>
            {
                { RC03Resolution.AmendCharterWithSuccessors, M10RosterEvidence.RC03RevisedCharter },
                { RC03Resolution.SecretlyEvacuateLanRuo, M10RosterEvidence.None },
                { RC03Resolution.StayOneYearByConsent, M10RosterEvidence.None },
            };
            foreach (var pair in rc03)
            {
                var values = SeedThroughM09();
                RecordRC03(values, pair.Key);
                Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(values)), Is.EqualTo(pair.Value), pair.Key.ToString());
            }

            var rc04 = new Dictionary<RC04Resolution, M10RosterEvidence>
            {
                { RC04Resolution.BringDingYueBack, M10RosterEvidence.RC04DingYueStatement },
                { RC04Resolution.KillMimicBeastWithAyuanSong, M10RosterEvidence.None },
                { RC04Resolution.KillMimicBeastWithPreparedDecoy, M10RosterEvidence.None },
                { RC04Resolution.LeaveWithSignalBeacon, M10RosterEvidence.None },
            };
            foreach (var pair in rc04)
            {
                var values = SeedThroughM09();
                RecordRC04(values, pair.Key);
                Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(values)), Is.EqualTo(pair.Value), pair.Key.ToString());
            }

            var rc05 = new Dictionary<RC05Resolution, M10RosterEvidence>
            {
                { RC05Resolution.ContinueSmuggling, M10RosterEvidence.RC05EmptyWitnessBench },
                { RC05Resolution.EnlistUnderLuJun, M10RosterEvidence.RC05CountedUnderLuJun },
                { RC05Resolution.CivilianPardon, M10RosterEvidence.None },
            };
            foreach (var pair in rc05)
            {
                var values = SeedThroughM09();
                RecordRC05(values, pair.Key);
                Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(values)), Is.EqualTo(pair.Value), pair.Key.ToString());
            }

            var all = SeedAllOnTable();
            Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(all)), Is.EqualTo(
                M10RosterEvidence.RC01RestoredName | M10RosterEvidence.RC03RevisedCharter |
                M10RosterEvidence.RC04DingYueStatement | M10RosterEvidence.RC05EmptyWitnessBench));
        }

        [Test]
        public void EvidenceTextIsTheCanonText()
        {
            // SCENE_SCRIPT_M10 一·补 (CD 2026-12-20): each line verbatim, zh
            // and en on the same table row; nothing beyond the script.
            string path = Path.Combine(Directory.GetCurrentDirectory(), "docs", "narrative", "SCENE_SCRIPT_M10.md");
            Assert.That(File.Exists(path), Is.True, path);
            string[] rows = File.ReadAllLines(path);
            foreach (string key in AllEvidenceKeys)
            {
                string zh = Text(key, true), en = Text(key, false);
                Assert.That(zh, Is.Not.EqualTo(key), key);
                Assert.That(en, Is.Not.EqualTo(key), key);
                Assert.That(zh.Contains("\n") || en.Contains("\n"), Is.False, key + " is one line");
                string row = Array.Find(rows, r => r.StartsWith("|") && r.Contains("| " + zh + "（暂定"));
                Assert.That(row, Is.Not.Null, key + " zh is in the script table");
                Assert.That(row, Does.Contain("| " + en + " (provisional) |"), key + " en is on the same row");
            }
        }

        [Test]
        public void UnplayedOrTornCasesShowNothing()
        {
            Assert.That(M10AssemblyFacts.ReadRosterEvidence(null), Is.EqualTo(M10RosterEvidence.None));
            Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(SeedThroughM09())),
                Is.EqualTo(M10RosterEvidence.None), "No roster case played.");

            // Unreadable confirmations (TryRead false).
            var unreadable = SeedAllOnTable();
            unreadable[RC01ChenYanFacts.ConfirmedKey] = 2;
            unreadable[RC03BaijiMineFacts.ConfirmedKey] = 2;
            unreadable[RC04DingYueReefFacts.ConfirmedKey] = 2;
            unreadable[RC05ThirdSquadFacts.ConfirmedKey] = 2;
            Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(unreadable)), Is.EqualTo(M10RosterEvidence.None));

            // Confirmed but damaged payloads (TryRead true, empty record).
            var damaged = SeedAllOnTable();
            damaged[RC01ChenYanFacts.OutcomeKey] = 99;
            damaged[RC03BaijiMineFacts.ResolutionKey] = 99;
            damaged[RC04DingYueReefFacts.ResolutionKey] = 99;
            damaged[RC05ThirdSquadFacts.ResolutionKey] = 99;
            Assert.That(RC04DingYueReefFacts.TryRead(Reader(damaged), out RC04ReefRecord? rc04), Is.True);
            Assert.That(rc04.HasValue, Is.False);
            Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(damaged)), Is.EqualTo(M10RosterEvidence.None));

            // Torn (unconfirmed) payloads.
            var torn = SeedAllOnTable();
            torn[RC01ChenYanFacts.ConfirmedKey] = 0;
            torn[RC03BaijiMineFacts.ConfirmedKey] = 0;
            torn[RC04DingYueReefFacts.ConfirmedKey] = 0;
            torn[RC05ThirdSquadFacts.ConfirmedKey] = 0;
            Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(torn)), Is.EqualTo(M10RosterEvidence.None));

            foreach (bool chinese in new[] { false, true })
            {
                string body = Text("m10.assembly.one_name.body", chinese);
                Assert.That(M10AssemblyView.ComposeReconciliationBody(body, M10RosterEvidence.None, chinese, Cast),
                    Is.EqualTo(body));
            }
        }

        [Test]
        public void EvidenceFollowsDeathCertificateLineWithLead()
        {
            var values = SeedAllOnTable();
            var root = new GameObject("M10 roster evidence order");
            string language = RpgUiLocalization.Language;
            M10AssemblyHost host = null;
            try
            {
                host = new M10AssemblyHost(root.transform, () => true, () => true, () => false,
                    Reader(values), (k, v) => values[k] = v);
                Assert.That(host.TryOpen(), Is.True);
                host.ActiveView.ObserveNoticeButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M10AssemblyPhase.ThreeRecordReconciliation));

                foreach (bool chinese in new[] { false, true })
                {
                    RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                    host.ActiveView.Refresh();
                    string[] lines = host.ActiveView.Body.text.Split('\n');
                    int death = Array.FindIndex(lines, l =>
                        l.Contains(chinese ? "附件是他的死亡证明" : "The attachment is his death certificate"));
                    Assert.That(death, Is.GreaterThanOrEqualTo(0));
                    string[] expected =
                    {
                        Text(Lead, chinese), Text(Restored, chinese), Text(Charter, chinese),
                        Text(Statement, chinese), Text(EmptyBench, chinese)
                    };
                    for (int i = 0; i < expected.Length; i++)
                        Assert.That(lines[death + 1 + i], Is.EqualTo(expected[i]), (chinese ? "zh " : "en ") + i);
                    Assert.That(lines[death + 1 + expected.Length],
                        Does.StartWith(chinese ? "登记台前" : "At the registry desk"));
                    Assert.That(host.ActiveView.Body.text, Does.Not.Contain(Text(NewName, chinese)));
                    Assert.That(host.ActiveView.Body.text, Does.Not.Contain(Text(Enlisted, chinese)));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RC05AloneShowsNoLead()
        {
            foreach (bool chinese in new[] { false, true })
            {
                string body = Text("m10.assembly.one_name.body", chinese);
                string enlisted = M10AssemblyView.ComposeReconciliationBody(
                    body, M10RosterEvidence.RC05CountedUnderLuJun, chinese, Cast);
                Assert.That(enlisted, Does.Contain(Text(Enlisted, chinese) + "\n"));
                Assert.That(enlisted, Does.Not.Contain(Text(Lead, chinese)));

                string newName = M10AssemblyView.ComposeReconciliationBody(
                    body, M10RosterEvidence.RC01NewName, chinese, Cast);
                Assert.That(newName, Does.Contain(Text(Lead, chinese) + "\n" + Text(NewName, chinese) + "\n"));
            }
        }

        [Test]
        public void RetryPageDoesNotRepeatEvidence()
        {
            var values = SeedAllOnTable();
            var root = new GameObject("M10 roster evidence retry");
            string language = RpgUiLocalization.Language;
            M10AssemblyHost host = null;
            try
            {
                host = new M10AssemblyHost(root.transform, () => true, () => false, () => false,
                    Reader(values), (k, v) => values[k] = v);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.ObserveNoticeButton.onClick.Invoke();
                view.ReconcileRecordsButton.onClick.Invoke();
                Assert.That(host.Session.HadReconciliationDelay, Is.True);
                Assert.That(host.Session.Phase, Is.EqualTo(M10AssemblyPhase.ThreeRecordReconciliation));
                foreach (bool chinese in new[] { false, true })
                {
                    RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                    view.Refresh();
                    Assert.That(view.Body.text, Is.EqualTo(Text("m10.assembly.one_name.delay", chinese)));
                    foreach (string key in AllEvidenceKeys)
                        Assert.That(view.Body.text, Does.Not.Contain(Text(key, chinese)), key);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static (M10AssemblyRecord record, List<string> writes) PlayAssembly(Dictionary<string, int> values)
        {
            var writes = new List<string>();
            var root = new GameObject("M10 roster evidence play");
            M10AssemblyHost host = null;
            try
            {
                host = new M10AssemblyHost(root.transform, () => true, () => true, () => false,
                    Reader(values), (k, v) => { writes.Add(k); values[k] = v; });
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.ObserveNoticeButton.onClick.Invoke();
                view.Refresh();
                view.ReconcileRecordsButton.onClick.Invoke();
                Assert.That(writes, Is.Empty, "Reading the hall's evidence writes nothing.");
                view.RetrieveArchiveCopyButton.onClick.Invoke();
                view.TradeForConcessionsButton.onClick.Invoke();
                view.SignFullCoverageButton.onClick.Invoke();
                view.HearBellTowerReportButton.onClick.Invoke();
                view.ConfirmAssemblyButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(M10AssemblyFacts.TryRead(Reader(values), out M10AssemblyRecord? saved), Is.True);
                return (saved.Value, writes);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReadingEvidenceWritesNothingAndKeepsAssemblyOutcome()
        {
            // No roster case played versus every case on the table. RC-05
            // enlisted (not the pardon) keeps the supply contract unchanged,
            // so both runs differ only in the evidence shown.
            var plain = SeedThroughM09();
            Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(plain)), Is.EqualTo(M10RosterEvidence.None));
            var withEvidence = SeedThroughM09();
            RC01TestFacts.SeedCompleted(Reader(withEvidence), (k, v) => withEvidence[k] = v,
                RC01ChenYanOutcome.IssueNewReturneeName);
            RecordRC03(withEvidence, RC03Resolution.AmendCharterWithSuccessors);
            RecordRC04(withEvidence, RC04Resolution.BringDingYueBack);
            RecordRC05(withEvidence, RC05Resolution.EnlistUnderLuJun);
            Assert.That(M10AssemblyFacts.ReadRosterEvidence(Reader(withEvidence)), Is.EqualTo(
                M10RosterEvidence.RC01NewName | M10RosterEvidence.RC03RevisedCharter |
                M10RosterEvidence.RC04DingYueStatement | M10RosterEvidence.RC05CountedUnderLuJun));
            var before = new Dictionary<string, int>(withEvidence);

            var (plainRecord, plainWrites) = PlayAssembly(plain);
            var (evidenceRecord, evidenceWrites) = PlayAssembly(withEvidence);

            Assert.That(evidenceWrites, Is.EquivalentTo(plainWrites));
            foreach (string key in evidenceWrites)
                Assert.That(key, Does.StartWith("rpg.story.m10."), key);
            foreach (var pair in before)
                Assert.That(withEvidence[pair.Key], Is.EqualTo(pair.Value), pair.Key);

            Assert.That(evidenceRecord.RosterAccuracy, Is.EqualTo(plainRecord.RosterAccuracy));
            Assert.That(evidenceRecord.BattleReportSource, Is.EqualTo(plainRecord.BattleReportSource));
            Assert.That(evidenceRecord.HanLedgerUse, Is.EqualTo(plainRecord.HanLedgerUse));
            Assert.That(evidenceRecord.SupplyContract, Is.EqualTo(plainRecord.SupplyContract));
            Assert.That(evidenceRecord.LeverageWeakenedByRC02, Is.EqualTo(plainRecord.LeverageWeakenedByRC02));
            Assert.That(evidenceRecord.CoversRC05MountainFamilies, Is.EqualTo(plainRecord.CoversRC05MountainFamilies));
        }

        [Test]
        public void EvidencePagesFitBodyAt16x9AndPortrait()
        {
            string language = RpgUiLocalization.Language;
            try
            {
                foreach (bool chinese in new[] { false, true })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                foreach (bool alternative in new[] { false, true })
                    AssertEvidencePagesFit(chinese, aspect, alternative);
            }
            finally { RpgUiLocalization.SetLanguage(language); }
        }

        [Test]
        public void SmuggledSaltLeavesAGapInTheTaxBookAtTheContractTable()
        {
            string language = RpgUiLocalization.Language;
            try
            {
                foreach (bool chinese in new[] { false, true })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                {
                    AssertTaxBook(chinese, aspect, RC05Resolution.ContinueSmuggling, true);
                    AssertTaxBook(chinese, aspect, RC05Resolution.CivilianPardon, false);
                    AssertTaxBook(chinese, aspect, RC05Resolution.EnlistUnderLuJun, false);
                    AssertTaxBook(chinese, aspect, null, false);
                }
            }
            finally { RpgUiLocalization.SetLanguage(language); }
        }

        private static void AssertTaxBook(bool chinese, float aspect, RC05Resolution? squad, bool untaxed)
        {
            string label = (chinese ? "zh " : "en ") + aspect.ToString("0.00") + " " + squad;
            RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
            var values = SeedThroughM09();
            if (squad.HasValue)
                RecordRC05(values, squad.Value);
            var root = new GameObject("M10 tax book " + label);
            M10AssemblyHost host = null;
            try
            {
                host = new M10AssemblyHost(root.transform, () => true, () => true, () => false,
                    Reader(values), (k, v) => values[k] = v);
                Assert.That(host.TryOpen(), Is.True, label);
                M10AssemblyView view = host.ActiveView;
                view.LayoutForViewportAspect(aspect);
                view.ObserveNoticeButton.onClick.Invoke();
                view.ReconcileRecordsButton.onClick.Invoke();
                view.RetrieveArchiveCopyButton.onClick.Invoke();
                view.TradeForConcessionsButton.onClick.Invoke();
                Assert.That(view.Body.text.Contains(Text("m10.assembly.supply.rc05_untaxed", chinese)),
                    Is.EqualTo(untaxed), label);
                Assert.That(view.Body.text.Contains(Text("m10.assembly.supply.rc05_note", chinese)),
                    Is.EqualTo(squad == RC05Resolution.CivilianPardon), label);

                int width = aspect < 1f ? 320 : 960;
                int height = aspect >= 1f ? 540 : aspect < 0.5f ? 800 : 568;
                bool ended = false;
                for (int page = 0; page < 40 && !ended; page++)
                {
                    // The canvas takes its real scale first; the page is then
                    // laid out for it, as LateUpdate does in play.
                    Canvas.ForceUpdateCanvases();
                    view.Pager.RevealPage();
                    Assert.That(view.Pager.PageText.preferredHeight,
                        Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f),
                        label + " page " + page);
                    if (untaxed && view.Pager.PageText.text.Contains(chinese ? "税册" : "tax book"))
                        RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                            $"m10-salt-tax-{(chinese ? "zh" : "en")}-{width}x{height}", width, height);
                    ended = !view.Pager.HasMorePages;
                    if (!ended)
                        view.Pager.Continue();
                }
                Assert.That(ended, Is.True, label + ": the contract page never ended.");
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // The longest bodies: every case on the table, with either RC-01
        // registration and either witness-bench line.
        private static Dictionary<string, int> SeedAllOnTableAlternative()
        {
            var values = SeedThroughM09();
            RC01TestFacts.SeedCompleted(Reader(values), (k, v) => values[k] = v,
                RC01ChenYanOutcome.IssueNewReturneeName);
            RecordRC03(values, RC03Resolution.AmendCharterWithSuccessors);
            RecordRC04(values, RC04Resolution.BringDingYueBack);
            RecordRC05(values, RC05Resolution.EnlistUnderLuJun);
            return values;
        }

        private static void AssertEvidencePagesFit(bool chinese, float aspect, bool alternative)
        {
            string label = (chinese ? "zh " : "en ") + aspect.ToString("0.00") + (alternative ? " alt" : "");
            RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
            var values = alternative ? SeedAllOnTableAlternative() : SeedAllOnTable();
            var root = new GameObject("M10 roster evidence fit " + label);
            M10AssemblyHost host = null;
            try
            {
                host = new M10AssemblyHost(root.transform, () => true, () => true, () => false,
                    Reader(values), (k, v) => values[k] = v);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.LayoutForViewportAspect(aspect);
                view.ObserveNoticeButton.onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                view.Pager.Sync();

                RpgDialoguePager pager = view.Pager;
                Text page = pager.PageText;
                Vector2 size = page.rectTransform.rect.size;
                var settings = page.GetGenerationSettings(size);
                settings.resizeTextForBestFit = false;
                settings.fontSize = page.fontSize;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                settings.scaleFactor = 1f;
                var generator = new TextGenerator();

                var pages = new List<string>();
                bool captureShortPortrait = !alternative && Mathf.Approximately(aspect, 320f / 568f);
                string[] capturedEvidence = captureShortPortrait
                    ? new[] { Lead, Restored, Charter, Statement, EmptyBench }
                    : Array.Empty<string>();
                string locale = chinese ? "zh" : "en";
                Canvas canvas = captureShortPortrait ? page.GetComponentInParent<Canvas>() : null;
                if (captureShortPortrait)
                    Assert.That(canvas, Is.Not.Null, label);
                int count = pager.PageCount;
                Assert.That(count, Is.GreaterThan(1), label);
                for (int i = 0; i < count; i++)
                {
                    pages.Add(pager.CurrentPage);
                    float height = generator.GetPreferredHeight(pager.CurrentPage, settings);
                    Assert.That(height, Is.LessThanOrEqualTo(size.y + 0.5f),
                        label + " page " + i + " overflows the body: " + pager.CurrentPage);
                    pager.RevealPage();
                    if (captureShortPortrait && Array.Exists(capturedEvidence, key =>
                        pager.CurrentPage.Contains(Text(key, chinese))))
                    {
                        Canvas.ForceUpdateCanvases();
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            $"m10-roster-evidence-{locale}-320x568-page-{i + 1}", 320, 568);
                    }
                    pager.Continue();
                }

                // Each evidence line is read whole on one page, never split.
                string[] shown = alternative
                    ? new[] { Lead, NewName, Charter, Statement, Enlisted }
                    : new[] { Lead, Restored, Charter, Statement, EmptyBench };
                foreach (string key in shown)
                {
                    string line = Text(key, chinese);
                    Assert.That(pages.Exists(p => p.Contains(line)), Is.True, label + " " + key);
                }
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
