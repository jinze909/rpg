using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The M08 to M09 bridge: Shen Li's division is saved with the first
    /// world notice (and read for older saves by an explicit legacy rule),
    /// the waiting list is derived from saved facts (authored base 23, plus
    /// Lan Ruo when RC-03 queued her), the boat has the standard 18 berths,
    /// and the berth table opens only at Qi Que's warehouse door in the live
    /// day town of the current arrival. Every input fails closed on its own.
    /// </summary>
    public sealed class M09BerthTableInputsTests
    {
        private static readonly Type PauseType = typeof(RpgDialogueLog).Assembly.GetType(
            "Rpg.Runtime.RpgStoryPauseView", throwOnError: true);
        private static readonly FieldInfo OpenedFrameField = PauseType.GetField(
            "openedFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ConfirmFrameField = PauseType.GetField(
            "confirmFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo HostPauseField = typeof(M06MineCampSceneHost).GetField(
            "pause", BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject root;
        private string previousLanguage;
        private InputActionAsset controls;
        private readonly List<InputAction> previouslyEnabledActions = new List<InputAction>();
        private readonly HashSet<EventSystem> previousEventSystems = new HashSet<EventSystem>();

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            controls = Resources.Load<InputActionAsset>("Input/RpgControls");
            previouslyEnabledActions.Clear();
            if (controls != null)
                previouslyEnabledActions.AddRange(controls.Where(action => action.enabled));
            previousEventSystems.Clear();
            previousEventSystems.UnionWith(
                UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include));
            root = new GameObject("M09 berth table inputs test root");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            foreach (EventSystem system in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include))
                if (system != null && !previousEventSystems.Contains(system))
                    UnityEngine.Object.DestroyImmediate(system.gameObject);
            previousEventSystems.Clear();
            if (controls != null)
            {
                controls.Disable();
                foreach (InputAction action in previouslyEnabledActions)
                    action.Enable();
            }
            previouslyEnabledActions.Clear();
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        // ------------------------------------------------------------ seeds

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            M08LinchaoNightTownTests.Reader(values);

        private static Action<string, int> Writer(Dictionary<string, int> values) => (k, v) => values[k] = v;

        /// <summary>M07 done, the deposit paid and the first notice read (with its division).</summary>
        private static Dictionary<string, int> SeedAfterNotice(
            M07LiangChoice liang = M07LiangChoice.StayOnIsland)
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true, liang);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, Reader(values), Writer(values)), Is.True);
            return values;
        }

        private static void RecordRC03(Dictionary<string, int> values, RC03Resolution resolution)
        {
            bool amend = resolution == RC03Resolution.AmendCharterWithSuccessors;
            bool stay = resolution == RC03Resolution.StayOneYearByConsent;
            var record = new RC03BaijiMineRecord(RC03IslandVisits.All, resolution,
                pumpDiagramVerified: amend, successorTrainingSecured: amend,
                lanRuoConsentedToStay: stay, chairmanLuoRegisterNoteRecorded: true);
            Assert.That(RC03BaijiMineFacts.TryRecord(record, Reader(values), Writer(values)), Is.True);
            Assert.That(RC03BaijiMineFacts.TryRead(Reader(values), out RC03BaijiMineRecord? saved) && saved.HasValue,
                Is.True);
        }

        private M06MineCampSceneHost Resume(Dictionary<string, int> values, List<string> written, Action onExit)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) =>
            {
                written.Add(k);
                values[k] = v;
            };
            Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
            Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                ReturnStoryResumePoint.CampaignEntry, read, write, onExit, out M06MineCampSceneHost host), Is.True);
            return host;
        }

        private static M09BerthTableView SitDownWithQiQue(M06MineCampSceneHost host)
        {
            M08LinchaoNightTown town = host.ActiveNightTown;
            Assert.That(town, Is.Not.Null);
            Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.QiQueSpot), Is.True);
            Assert.That(town.Walk.SpotInReach, Is.EqualTo(M08LinchaoNightTown.QiQueSpot));
            Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
            return host.ActiveCampaignEntry.MidgameHub.ActiveBerthTableHost?.ActiveView;
        }

        private static void BackdatePauseFrames(M06MineCampSceneHost sceneHost)
        {
            object pause = HostPauseField.GetValue(sceneHost);
            Assert.That(pause, Is.Not.Null);
            OpenedFrameField.SetValue(pause, Time.frameCount - 2);
            ConfirmFrameField.SetValue(pause, Time.frameCount - 2);
        }

        private Button PauseButton(string name) =>
            root.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "Story pause canvas")
                .GetComponentsInChildren<Button>(true)
                .Single(b => b.name == name);

        [Test]
        public void SecondWorldNoticeAloneKeepsBerthTableAsTheNextRequiredStage()
        {
            Dictionary<string, int> values = SeedAfterNotice();
            Func<string, int> read = Reader(values);
            Action<string, int> write = Writer(values);
            Assert.That(M09SecondWorldNoticeFacts.TryRecord(read, write), Is.True);

            var flow = new ReturnMidgameFlowHost(root.transform,
                new ReturnMidgameFlowContext(), read, write);
            try
            {
                Assert.That(M09BerthTableFacts.HasAnyPersistedFacts(read), Is.True,
                    "The notice remains a persisted M09 fact.");
                Assert.That(M09BerthTableFacts.HasAnyBerthTableFacts(read), Is.False,
                    "The notice is not a berth-table negotiation payload.");
                Assert.That(flow.EvaluateNextRequiredStage(),
                    Is.EqualTo(ReturnMidgameStage.M09BerthTable));

                values[M09BerthTableFacts.PendingSignatureKey] = 1;
                Assert.That(flow.EvaluateNextRequiredStage(), Is.EqualTo(ReturnMidgameStage.None),
                    "A torn berth-table payload still fails closed.");
            }
            finally
            {
                flow.Dispose();
            }
        }

        // ------------------------------------------------- Shen Li's division

        [Test]
        public void NoticeWritesShenLiDivisionFirstThenTheNotice()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            var order = new List<string>();
            Action<string, int> write = (k, v) =>
            {
                order.Add(k);
                values[k] = v;
            };
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out _), Is.False,
                "No division before the notice.");
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            Assert.That(order, Is.EqualTo(new[]
            {
                M08FirstWorldNoticeFacts.ShenDivisionKey, M08FirstWorldNoticeFacts.ConfirmedKey
            }));
            Assert.That(read(M08FirstWorldNoticeFacts.ShenDivisionKey),
                Is.EqualTo((int)M08ShenDivision.ContinueTogether));
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division), Is.True);
            Assert.That(division, Is.EqualTo(M08ShenDivision.ContinueTogether));
            Assert.That(M08FirstWorldNoticeFacts.HasOrphanedShenDivision(read), Is.False);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.False, "Written once.");
        }

        [Test]
        public void ShenLiDivisionReadsPresentAbsentAndFailsClosedOnInvalidValues()
        {
            Dictionary<string, int> values = SeedAfterNotice();
            Func<string, int> read = Reader(values);

            values[M08FirstWorldNoticeFacts.ShenDivisionKey] = (int)M08ShenDivision.SplitPaths;
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision split), Is.True);
            Assert.That(split, Is.EqualTo(M08ShenDivision.SplitPaths));

            foreach (int invalid in new[] { 3, -1, 99 })
            {
                values[M08FirstWorldNoticeFacts.ShenDivisionKey] = invalid;
                Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision none), Is.False,
                    invalid.ToString());
                Assert.That(none, Is.EqualTo(M08ShenDivision.Unset));
            }
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(null, out _), Is.False);
        }

        [Test]
        public void LegacyNoticeWithoutDivisionReadsContinueTogetherBeforeAndAfterTheTable()
        {
            // Saved before the division key existed: notice confirmed, key 0.
            Dictionary<string, int> values = SeedAfterNotice();
            values[M08FirstWorldNoticeFacts.ShenDivisionKey] = 0;
            Func<string, int> read = Reader(values);
            var before = new Dictionary<string, int>(values);

            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision legacy), Is.True);
            Assert.That(legacy, Is.EqualTo(M08ShenDivision.ContinueTogether));
            Assert.That(values, Is.EquivalentTo(before), "The legacy default is never written back.");

            // A legacy save whose M09 table is already confirmed reads the
            // same: the table's lost-ack recovery and later chapters agree.
            Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                M09BerthTableFacts.DefaultBaseBerths, M09WaitingList.AuthoredBaseRows,
                M09BerthExchangeFlags.None, false, false), read, Writer(values)), Is.True);
            var afterTable = new Dictionary<string, int>(values);
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision later), Is.True);
            Assert.That(later, Is.EqualTo(M08ShenDivision.ContinueTogether));
            Assert.That(values, Is.EquivalentTo(afterTable), "Still never written back.");

            // An unknown value is not rescued by the legacy rule.
            values[M08FirstWorldNoticeFacts.ShenDivisionKey] = 5;
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out _), Is.False);

            // Without a valid notice there is no legacy default either.
            Dictionary<string, int> noNotice = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(Reader(noNotice), out _), Is.False);
        }

        [Test]
        public void DivisionWithoutAConfirmedNoticeIsOrphaned()
        {
            // Before the deposit: any division is a leftover of an older voyage.
            Dictionary<string, int> beforeDeposit = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: false);
            Func<string, int> early = Reader(beforeDeposit);
            beforeDeposit[M08FirstWorldNoticeFacts.ShenDivisionKey] = (int)M08ShenDivision.ContinueTogether;
            Assert.That(M08FirstWorldNoticeFacts.HasOrphanedShenDivision(early), Is.True);
            Assert.That(M08WorkshopDepositFacts.HasOrphanedDownstreamFacts(early), Is.True);
            Assert.That(M07ExtractionFacts.HasOrphanedM08SuccessorFacts(early), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(early, out _), Is.False);
            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, early, Writer(beforeDeposit)), Is.False,
                "No fresh deposit over an orphaned division.");

            // After the deposit, a division the notice never writes blocks it.
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            values[M08FirstWorldNoticeFacts.ShenDivisionKey] = (int)M08ShenDivision.SplitPaths;
            Assert.That(M08FirstWorldNoticeFacts.HasOrphanedShenDivision(read), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.HasIncompatibleShenDivision(read), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, Writer(values)), Is.False);
            using (var host = new M08FirstWorldNoticeHost(root.transform, () => true, read, Writer(values)))
                Assert.That(host.TryOpen(), Is.False);
            Assert.That(read(M08FirstWorldNoticeFacts.ConfirmedKey), Is.Zero);
            using (var flow = new ReturnMidgameFlowHost(root.transform, new ReturnMidgameFlowContext(),
                       read, Writer(values)))
            {
                Assert.That(flow.EvaluateNextRequiredStage(), Is.EqualTo(ReturnMidgameStage.None),
                    "The notice stage is blocked like its host.");
                values[M08FirstWorldNoticeFacts.ShenDivisionKey] = (int)M08ShenDivision.ContinueTogether;
                Assert.That(flow.EvaluateNextRequiredStage(), Is.EqualTo(ReturnMidgameStage.M08FirstWorldNotice),
                    "A torn write of the same division can still be retried.");
                values[M08FirstWorldNoticeFacts.ShenDivisionKey] = (int)M08ShenDivision.SplitPaths;
            }

            // An interrupted notice write (division saved, notice not) retries
            // with the same division and completes.
            values[M08FirstWorldNoticeFacts.ShenDivisionKey] = (int)M08ShenDivision.ContinueTogether;
            Assert.That(M08FirstWorldNoticeFacts.HasIncompatibleShenDivision(read), Is.False);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, Writer(values)), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.HasOrphanedShenDivision(read), Is.False);
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division), Is.True);
            Assert.That(division, Is.EqualTo(M08ShenDivision.ContinueTogether));
        }

        [Test]
        public void NewVoyageResetsClearTheDivision()
        {
            Dictionary<string, int> values = SeedAfterNotice();
            Assert.That(M08FirstWorldNoticeFacts.TryResetForNewVoyage(Writer(values)), Is.True);
            Assert.That(values[M08FirstWorldNoticeFacts.ShenDivisionKey], Is.Zero);
            Assert.That(values[M08FirstWorldNoticeFacts.ConfirmedKey], Is.Zero);

            Dictionary<string, int> again = SeedAfterNotice();
            Assert.That(ReturnStoryLedger.TryResetAllDownstreamVoyageFacts(Writer(again)), Is.True);
            Assert.That(again[M08FirstWorldNoticeFacts.ShenDivisionKey], Is.Zero);
        }

        [Test]
        public void NoticeViewShowsShenLiLineOnlyWhenSheContinuesTogether()
        {
            M08FirstWorldNoticeView together = null;
            M08FirstWorldNoticeView without = null;
            try
            {
                together = new M08FirstWorldNoticeView(root.transform, () => true, shenContinuesTogether: true);
                without = new M08FirstWorldNoticeView(root.transform, () => true);
                Assert.That(together.ShowsShenLine, Is.True);
                // Her line closes the evening page read before the notice.
                Assert.That(together.EveningPending, Is.True);
                Assert.That(without.EveningPending, Is.False);
                Assert.That(together.Evening.text, Does.EndWith(M08FirstWorldNoticeView.ShenLineEnglish));
                Assert.That(without.Notice.text, Does.Not.Contain("still going with you"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(together.Evening.text, Does.EndWith("沈砾：这一趟，我还跟你走。"));
                Assert.That(together.Notice.text, Does.Contain("回澜关加收通行税"));
                Assert.That(together.Notice.text, Does.Not.Contain("这一趟，我还跟你走"));
                Assert.That(without.Notice.text, Does.Not.Contain("这一趟，我还跟你走"));
            }
            finally
            {
                together?.Dispose();
                without?.Dispose();
            }

            // The live notice host shows it: the notice records ContinueTogether.
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            using (var host = new M08FirstWorldNoticeHost(root.transform, () => true, Reader(values), Writer(values)))
            {
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView.ShowsShenLine, Is.True);
            }
        }

        // ------------------------------------------------------ waiting list

        [Test]
        public void StandardWaitingListIsTheAuthoredTwentyThreeOnEighteenBerths()
        {
            Assert.That(M09WaitingList.AuthoredBaseRows, Is.EqualTo(M09BerthTableFacts.DefaultPendingNames));
            Assert.That(M09WaitingList.AuthoredBaseRows, Is.EqualTo(23));
            Assert.That(M09BerthTableFacts.DefaultBaseBerths, Is.EqualTo(18));
            Dictionary<string, int> values = SeedAfterNotice();
            Assert.That(M09WaitingList.Derive(Reader(values)), Is.EqualTo(23));
            Assert.That(M09WaitingList.DeriveBaseBerths(Reader(values)), Is.EqualTo(18));

            // M07's own choices are already outside the 23 (SCENE_SCRIPT_M09
            // line 31): Liang taken or persuaded, Tao Ji rescued, add nothing.
            foreach (M07LiangChoice liang in new[] { M07LiangChoice.PersuadedToLeave, M07LiangChoice.ForcedToBoard })
            {
                Dictionary<string, int> other = SeedAfterNotice(liang);
                Assert.That(M09WaitingList.Derive(Reader(other)), Is.EqualTo(23), liang.ToString());
                Assert.That(M09WaitingList.DeriveBaseBerths(Reader(other)), Is.EqualTo(18), liang.ToString());
            }
            Dictionary<string, int> taoJi = ReturnStoryResumeTests.SeedRollCall(taoJiRescued: true);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(Reader(taoJi), Writer(taoJi)), Is.True);
            Assert.That(M09WaitingList.Derive(Reader(taoJi)), Is.EqualTo(23));
        }

        [Test]
        public void RC03QueuedLanRuoAddsOneRowAndHerConsentedStayAddsNone()
        {
            // Hand-computed: 23 authored + 1 Lan Ruo = 24.
            Dictionary<string, int> evacuated = SeedAfterNotice();
            RecordRC03(evacuated, RC03Resolution.SecretlyEvacuateLanRuo);
            Assert.That(M09WaitingList.Derive(Reader(evacuated)), Is.EqualTo(24));

            Dictionary<string, int> amended = SeedAfterNotice();
            RecordRC03(amended, RC03Resolution.AmendCharterWithSuccessors);
            Assert.That(M09WaitingList.Derive(Reader(amended)), Is.EqualTo(24));

            // She stays a year on Baiji by her own consent: 23.
            Dictionary<string, int> stayed = SeedAfterNotice();
            RecordRC03(stayed, RC03Resolution.StayOneYearByConsent);
            Assert.That(M09WaitingList.Derive(Reader(stayed)), Is.EqualTo(23));
            Assert.That(M09WaitingList.DeriveBaseBerths(Reader(stayed)), Is.EqualTo(18));
        }

        [Test]
        public void MissingOrUnreadableFactsGiveNoRowsAndNoBerths()
        {
            Assert.That(M09WaitingList.Derive(null), Is.Zero);
            Assert.That(M09WaitingList.DeriveBaseBerths(null), Is.Zero);
            Assert.That(M09WaitingList.Derive(key => 0), Is.Zero, "No M07 record.");
            Assert.That(M09WaitingList.DeriveBaseBerths(key => 0), Is.Zero);

            // The roll call without its voyage home.
            Dictionary<string, int> rollCall = ReturnStoryResumeTests.SeedRollCall();
            Assert.That(M09WaitingList.Derive(Reader(rollCall)), Is.Zero);
            Assert.That(M09WaitingList.DeriveBaseBerths(Reader(rollCall)), Is.Zero);

            // A corrupt M07 record.
            Dictionary<string, int> corrupt = SeedAfterNotice();
            corrupt[M07ExtractionFacts.ConfirmedKey] = 7;
            Assert.That(M09WaitingList.Derive(Reader(corrupt)), Is.Zero);
            Assert.That(M09WaitingList.DeriveBaseBerths(Reader(corrupt)), Is.Zero);

            // A torn RC-03 write, and a confirmed RC-03 record that no longer reads.
            Dictionary<string, int> torn = SeedAfterNotice();
            torn[RC03BaijiMineFacts.PendingSignatureKey] = 12100;
            Assert.That(M09WaitingList.Derive(Reader(torn)), Is.Zero);
            Dictionary<string, int> unreadable = SeedAfterNotice();
            unreadable[RC03BaijiMineFacts.ConfirmedKey] = 1;
            Assert.That(M09WaitingList.Derive(Reader(unreadable)), Is.Zero);
        }

        // ------------------------------------------------------ the quay walk

        [Test]
        public void AtSecondBatchTableIsTrueOnlyAtQiQuesDoorInThisArrival()
        {
            Dictionary<string, int> values = SeedAfterNotice();
            Func<string, int> read = Reader(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(values, written, () => exits++);
            try
            {
                // A Continue after the notice starts on the day quay.
                M08LinchaoNightTown town = host.ActiveNightTown;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.IsAfterNotice, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(town.World.HasResidentAt(M08LinchaoNightTown.QiQueKey), Is.True);
                Assert.That(town.ShenLiOnQuay, Is.False);
                Assert.That(town.GoalKey, Is.EqualTo(M08LinchaoNightTown.QiQueGoalKey));
                Assert.That(town.Walk.ObjectiveText, Is.EqualTo(
                    "Find Qi Que on the quay, or head back to Aunt Jiang's gate for the ledger and the road out."));
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.QiQueSpot), Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.LedgerSpot), Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.NoticeBoardSpot), Is.False);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.RestSpot), Is.False);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.QuayStepsSpot), Is.False);
                Assert.That(entry.MidgameHub.EvaluateNextRequiredStage(), Is.EqualTo(ReturnMidgameStage.M09BerthTable));

                // Not before the player reaches her.
                Assert.That(town.AtSecondBatchTable, Is.False);
                for (int i = 0; i < 3; i++)
                    host.Tick(0.016f);
                Assert.That(entry.TryOpenNextMainStoryStage(), Is.False);
                Assert.That(entry.MidgameHub.ActiveBerthTableHost, Is.Null);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));

                M09BerthTableView table = SitDownWithQiQue(host);
                Assert.That(table, Is.Not.Null, "Qi Que's door opens the berth table.");
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Scene));
                Assert.That(town.AtSecondBatchTable, Is.True);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.MidgameFlow));

                // Another arrival never sits at this table.
                int arrival = read(M05LandingFacts.ArrivalSequenceKey);
                values[M05LandingFacts.ArrivalSequenceKey] = arrival + 1;
                Assert.That(town.AtSecondBatchTable, Is.False);
                values[M05LandingFacts.ArrivalSequenceKey] = arrival;
                Assert.That(town.AtSecondBatchTable, Is.True);

                host.Dispose();
                Assert.That(town.IsDisposed, Is.True);
                Assert.That(town.AtSecondBatchTable, Is.False);
                Assert.That(exits, Is.Zero);
                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                {
                    M09SecondWorldNoticeFacts.ConfirmedArrivalKey
                }), "Opening the table records the second notice once; walking itself writes nothing.");
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void QiQueOpensTheBerthTableWithDerivedInputsAndItSaves()
        {
            Dictionary<string, int> values = SeedAfterNotice();
            Func<string, int> read = Reader(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                M09BerthTableView table = SitDownWithQiQue(host);
                Assert.That(table, Is.Not.Null);
                M09BerthTableSession session = table.Session;
                Assert.That(session.BaseBerths, Is.EqualTo(18));
                Assert.That(session.PendingNames, Is.EqualTo(23));
                Assert.That(session.CurrentShortfall, Is.EqualTo(5));
                Assert.That(session.ShenLiPresent, Is.True);
                Assert.That(session.QiDebtPreviouslyKnown, Is.False);

                // The live inputs still match after reading the actual Olin exchange.
                M09BerthTableHostTests.AdvanceBerthOpeningForTableChecks(table);
                table.SettleButton.onClick.Invoke();
                Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? saved) && saved.HasValue,
                    Is.True);
                Assert.That(saved.Value.TotalBerths, Is.EqualTo(18));
                Assert.That(saved.Value.PendingNames, Is.EqualTo(23));
                Assert.That(written, Is.Not.Empty);
                Assert.That(written.All(k => k.StartsWith("rpg.story.m09.")), Is.True,
                    "Only the existing M09 table keys are written.");

                // The table is settled: the quay walk ends with it.
                host.Tick(0.016f);
                Assert.That(host.ActiveNightTown, Is.Null);
                Assert.That(town.IsDisposed, Is.True);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.Not.EqualTo(ReturnCampaignEntryMode.MidgameFlow));
                Assert.That(host.ActiveCampaignEntry.MidgameHub.EvaluateNextRequiredStage(),
                    Is.EqualTo(ReturnMidgameStage.ReadyForActThree));
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void TheTableReadsLanRuoSplitPathsAndTheLegacyDivisionFromSavedFacts()
        {
            // RC-03 queued Lan Ruo before the table: 24 names.
            Dictionary<string, int> lanRuo = SeedAfterNotice();
            RecordRC03(lanRuo, RC03Resolution.SecretlyEvacuateLanRuo);
            M06MineCampSceneHost host = Resume(lanRuo, new List<string>(), () => { });
            try
            {
                M09BerthTableView table = SitDownWithQiQue(host);
                Assert.That(table, Is.Not.Null);
                Assert.That(table.Session.PendingNames, Is.EqualTo(24));
                Assert.That(table.Session.ShenLiPresent, Is.True);
            }
            finally
            {
                host.Dispose();
            }

            // A divergent division: she is absent from the table.
            Dictionary<string, int> split = SeedAfterNotice();
            split[M08FirstWorldNoticeFacts.ShenDivisionKey] = (int)M08ShenDivision.SplitPaths;
            // This test isolates berth-table inputs after the split-route fee gate.
            Assert.That(M09BerthTableFacts.TryRecordShipwrightFeePaidInWorld(Reader(split), Writer(split)), Is.True,
                "A split route must settle the shipwright quote before reaching Qi Que's berth table.");
            host = Resume(split, new List<string>(), () => { });
            try
            {
                M09BerthTableView table = SitDownWithQiQue(host);
                Assert.That(table, Is.Not.Null);
                Assert.That(table.Session.ShenLiPresent, Is.False);
                Assert.That(table.Session.PendingNames, Is.EqualTo(23));
            }
            finally
            {
                host.Dispose();
            }

            // A legacy save (no division key): present, and nothing is written.
            Dictionary<string, int> legacy = SeedAfterNotice();
            legacy[M08FirstWorldNoticeFacts.ShenDivisionKey] = 0;
            var written = new List<string>();
            host = Resume(legacy, written, () => { });
            try
            {
                M09BerthTableView table = SitDownWithQiQue(host);
                Assert.That(table, Is.Not.Null);
                Assert.That(table.Session.ShenLiPresent, Is.True);
                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                {
                    M09SecondWorldNoticeFacts.ConfirmedArrivalKey
                }), "The legacy division is read without migration; the first table visit records only the notice.");
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void EachMissingOrInvalidInputKeepsTheTableClosed()
        {
            // An unknown division: AtSecondBatchTable fails closed.
            Dictionary<string, int> badDivision = SeedAfterNotice();
            badDivision[M08FirstWorldNoticeFacts.ShenDivisionKey] = 3;
            AssertQiQueOpensNothing(badDivision);

            // A torn RC-03 write: no waiting list.
            Dictionary<string, int> tornCase = SeedAfterNotice();
            tornCase[RC03BaijiMineFacts.PendingSignatureKey] = 12100;
            AssertQiQueOpensNothing(tornCase);

            // An unreadable confirmed RC-03 record: no waiting list.
            Dictionary<string, int> unreadableCase = SeedAfterNotice();
            unreadableCase[RC03BaijiMineFacts.ConfirmedKey] = 1;
            AssertQiQueOpensNothing(unreadableCase);

            // The default context (no scene) never opens the table.
            Dictionary<string, int> values = SeedAfterNotice();
            using (var flow = new ReturnMidgameFlowHost(root.transform, new ReturnMidgameFlowContext(),
                       Reader(values), Writer(values)))
            {
                Assert.That(flow.EvaluateNextRequiredStage(), Is.EqualTo(ReturnMidgameStage.M09BerthTable));
                Assert.That(flow.TryOpenNextRequiredStage(), Is.False);
            }
        }

        private void AssertQiQueOpensNothing(Dictionary<string, int> values)
        {
            var before = new Dictionary<string, int>(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null);
                Assert.That(SitDownWithQiQue(host), Is.Null, "The table stays closed.");
                Assert.That(town.IsWalking, Is.True, "The walk goes on.");
                Assert.That(town.AtSecondBatchTable, Is.False);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                host.Tick(0.016f);
                Assert.That(host.ActiveNightTown, Is.SameAs(town));
                Assert.That(exits, Is.Zero);
                Assert.That(written, Is.Empty);
                Assert.That(values, Is.EquivalentTo(before));
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void JiangShensGateLeavesForTheLedgerAndCloseWalksBackToTheQuay()
        {
            Dictionary<string, int> values = SeedAfterNotice();
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.LedgerSpot), Is.True);
                Assert.That(town.Walk.SpotInReach, Is.EqualTo(M08LinchaoNightTown.LedgerSpot));
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(town.WantsLedger, Is.True);
                Assert.That(town.AtSecondBatchTable, Is.False);

                host.Tick(0.016f);
                Assert.That(host.ActiveNightTown, Is.Null);
                Assert.That(town.IsDisposed, Is.True);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                ReturnStoryLedgerView ledger = entry.CommandHub.LedgerHost.ActiveView;
                Assert.That(ledger, Is.Not.Null);
                Assert.That(ledger.DepartureButton, Is.Not.Null, "The campaign map is reachable from here.");
                Assert.That(root.GetComponentsInChildren<LinchaoTownWalk>(true), Is.Empty);

                ledger.CloseButton.onClick.Invoke();
                Assert.That(exits, Is.Zero, "Closing the ledger walks back out, it does not leave.");
                M08LinchaoNightTown back = host.ActiveNightTown;
                Assert.That(back, Is.Not.Null);
                Assert.That(back, Is.Not.SameAs(town));
                Assert.That(back.IsWalking, Is.True);
                Assert.That(back.IsAfterNotice, Is.True);
                Assert.That(back.Walk.HasSpot(M08LinchaoNightTown.QiQueSpot), Is.True);
                Assert.That(SitDownWithQiQue(host), Is.Not.Null);
                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                {
                    M09SecondWorldNoticeFacts.ConfirmedArrivalKey
                }));
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void LosingTheTownBehindItsBerthTableFallsBackToTheLedger()
        {
            Dictionary<string, int> values = SeedAfterNotice();
            Func<string, int> read = Reader(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                M09BerthTableView table = SitDownWithQiQue(host);
                Assert.That(table, Is.Not.Null, "Qi Que's door opens the table over the town.");
                Assert.That(town.AtSecondBatchTable, Is.True);
                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                {
                    M09SecondWorldNoticeFacts.ConfirmedArrivalKey
                }), "The first visit is persisted before the town can be lost.");
                var savedAfterNotice = new Dictionary<string, int>(values);
                int writesAfterOpen = written.Count;

                // The town goes away behind its own table: the table reads Qi
                // Que's door from that town and could never be confirmed.
                town.World.Dispose();
                Assert.That(town.IsDisposed, Is.True);
                host.Tick(0.016f);
                Assert.That(host.ActiveNightTown, Is.Null);
                Assert.That(table.IsDisposed, Is.True, "The town's table closes with the town.");
                Assert.That(entry.MidgameHub.ActiveBerthTableHost, Is.Null);
                Assert.That(entry.MidgameHub.HasActiveHost, Is.False);
                Assert.That(read(M09BerthTableFacts.ConfirmedKey), Is.Zero, "Closing it does not settle the table.");
                Assert.That(written.Count, Is.EqualTo(writesAfterOpen), "Closing the retired table adds no writes.");
                Assert.That(values, Is.EquivalentTo(savedAfterNotice));
                Assert.That(exits, Is.Zero);

                // The ledger takes over; by day its Departure is the way out.
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                ReturnStoryLedgerView ledger = entry.CommandHub.LedgerHost.ActiveView;
                Assert.That(ledger, Is.Not.Null);
                Assert.That(ledger.DepartureButton, Is.Not.Null);
                Assert.That(entry.MidgameHub.EvaluateNextRequiredStage(),
                    Is.EqualTo(ReturnMidgameStage.M09BerthTable));

                // No town is rebuilt behind the ledger on later frames.
                host.Tick(0.016f);
                Assert.That(host.ActiveNightTown, Is.Null);
                Assert.That(entry.CommandHub.LedgerHost.ActiveView, Is.SameAs(ledger));
                Assert.That(written.Count, Is.EqualTo(writesAfterOpen),
                    "The ledger fallback does not add writes after the first-visit notice.");
                Assert.That(values, Is.EquivalentTo(savedAfterNotice));

                ledger.DepartureButton.onClick.Invoke();
                Assert.That(entry.DawnNotice, Is.Null, "The notice was already read: no second dawn.");
                Assert.That(entry.ActiveMap, Is.Not.Null, "By day Departure leaves for the campaign map.");
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.CampaignMap));
                Assert.That(read(M09BerthTableFacts.ConfirmedKey), Is.Zero);
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void PauseWorksOnTheWalkToQiQueAndOverTheTable()
        {
            Dictionary<string, int> values = SeedAfterNotice();
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(host.OpenPause(), Is.True);
                BackdatePauseFrames(host);
                PauseButton("Story pause continue").onClick.Invoke();
                Assert.That(host.IsPaused, Is.False);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True, "Resume hands the walk back.");
                Assert.That(town.IsWalking, Is.True);

                M09BerthTableView table = SitDownWithQiQue(host);
                Assert.That(table, Is.Not.Null);
                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                {
                    M09SecondWorldNoticeFacts.ConfirmedArrivalKey
                }));
                var savedAfterNotice = new Dictionary<string, int>(values);
                int writesAfterOpen = written.Count;
                Assert.That(host.OpenPause(), Is.True);
                BackdatePauseFrames(host);
                PauseButton("Story pause continue").onClick.Invoke();
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True, "The table keeps the UI input.");
                Assert.That(table.IsDisposed, Is.False);
                Assert.That(town.AtSecondBatchTable, Is.True);

                // Leaving from the pause over the table writes nothing.
                Assert.That(host.OpenPause(), Is.True);
                BackdatePauseFrames(host);
                Button leave = PauseButton("Story pause return");
                leave.onClick.Invoke();
                BackdatePauseFrames(host);
                leave.onClick.Invoke();
                Assert.That(exits, Is.EqualTo(1));
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(town.IsDisposed, Is.True);
                Assert.That(written.Count, Is.EqualTo(writesAfterOpen),
                    "Leaving from pause adds no writes after the first-visit notice.");
                Assert.That(values, Is.EquivalentTo(savedAfterNotice));
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void EnglishFirstOpeningNoticeOnTheLiveQuayHasNativePortraitEvidence()
            => AssertFirstOpeningNoticeOnTheLiveQuayHasNativePortraitEvidence(false);

        [Test]
        public void ChineseFirstOpeningNoticeOnTheLiveQuayHasNativePortraitEvidence()
            => AssertFirstOpeningNoticeOnTheLiveQuayHasNativePortraitEvidence(true);

        private void AssertFirstOpeningNoticeOnTheLiveQuayHasNativePortraitEvidence(bool chinese)
        {
            string language = chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English;
            string locale = chinese ? "zh" : "en";
            RpgUiLocalization.SetLanguage(language);
            Dictionary<string, int> values = SeedAfterNotice();
            var written = new List<string>();
            M06MineCampSceneHost host = Resume(values, written, () => { });
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.AtSecondBatchTable, Is.False);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));

                M09BerthTableView view = SitDownWithQiQue(host);
                Assert.That(view, Is.Not.Null);
                Assert.That(town.AtSecondBatchTable, Is.True);
                Assert.That(view.OpeningExchangePending, Is.True);
                string notice = RpgUiLocalization.Get("m09.berth_table.second_world_notice", language);
                Assert.That(notice, Is.Not.Empty);
                Assert.That(view.Summary.text, Does.Contain(notice));
                Assert.That(view.OpeningContinueButton.IsInteractable(), Is.True);
                Assert.That(view.SettleButton.gameObject.activeSelf, Is.False);

                Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
                Capture(320, 568, "opening");
                Capture(320, 800, "opening");

                M09BerthTableViewTests.ReadOpening(view);
                Assert.That(view.OpeningExchangePending, Is.False);
                Assert.That(view.Summary.text, Does.Not.Contain(notice));
                Assert.That(view.SettleButton.gameObject.activeSelf, Is.True);
                Assert.That(town.AtSecondBatchTable, Is.True);
                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                {
                    M09SecondWorldNoticeFacts.ConfirmedArrivalKey
                }));
                Capture(320, 568, "offers");

                void Capture(int width, int height, string stage)
                {
                    view.LayoutForViewportAspect((float)width / height);
                    Canvas.ForceUpdateCanvases();
                    RpgFrameCapture.CaptureWorldWithNativePixelCrop(town.World,
                        $"m09-live-berth-{stage}-{locale}-{width}x{height}", width, height,
                        overlayCanvas: canvas);
                    Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
                }
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void ContinueMidTableReopensTheSameTableFromQiQue()
        {
            Dictionary<string, int> values = SeedAfterNotice();
            var written = new List<string>();
            M06MineCampSceneHost host = Resume(values, written, () => { });
            M06MineCampSceneHost again = null;
            try
            {
                M09BerthTableView first = SitDownWithQiQue(host);
                Assert.That(first, Is.Not.Null);
                int baseBerths = first.Session.BaseBerths;
                int pending = first.Session.PendingNames;
                bool shen = first.Session.ShenLiPresent;
                bool debt = first.Session.QiDebtPreviouslyKnown;
                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                {
                    M09SecondWorldNoticeFacts.ConfirmedArrivalKey
                }));
                var savedAfterFirstOpen = new Dictionary<string, int>(values);
                int writesAfterFirstOpen = written.Count;
                host.Dispose();
                Assert.That(written.Count, Is.EqualTo(writesAfterFirstOpen));
                Assert.That(values, Is.EquivalentTo(savedAfterFirstOpen));

                again = Resume(values, written, () => { });
                M08LinchaoNightTown town = again.ActiveNightTown;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.IsAfterNotice, Is.True);
                Assert.That(town.AtSecondBatchTable, Is.False, "A new town has not reached her yet.");
                M09BerthTableView second = SitDownWithQiQue(again);
                Assert.That(second, Is.Not.Null);
                Assert.That(second.Session.BaseBerths, Is.EqualTo(baseBerths));
                Assert.That(second.Session.PendingNames, Is.EqualTo(pending));
                Assert.That(second.Session.ShenLiPresent, Is.EqualTo(shen));
                Assert.That(second.Session.QiDebtPreviouslyKnown, Is.EqualTo(debt));
                Assert.That(written.Count, Is.EqualTo(writesAfterFirstOpen),
                    "Reopening in the same arrival does not record the notice twice.");
                Assert.That(values, Is.EquivalentTo(savedAfterFirstOpen));
            }
            finally
            {
                host.Dispose();
                again?.Dispose();
            }
        }
    }
}
