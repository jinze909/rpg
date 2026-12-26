using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M10 on foot (M10JingwanArrival): after the M09 berth table the day
    /// goes on in Linchao; the ferry notice board opens the M10 notice, the
    /// Jingwan ferry waits behind a deadline card with no timer, Jiang
    /// Shen's gate still opens the ledger, and boarding crosses to the
    /// Jingwan quay, where the registry desk, Yi Lei's bench and the
    /// merchants' hall lead to the M10 assembly. The walk writes only the
    /// notice; the matched name is never saved.
    /// </summary>
    public sealed class M10JingwanArrivalTests
    {
        private const int PortraitWidth = 960;
        private const int PortraitHeight = 2400;

        private GameObject root;
        private string previousLanguage;
        private readonly HashSet<EventSystem> previousEventSystems = new HashSet<EventSystem>();

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            previousEventSystems.Clear();
            previousEventSystems.UnionWith(
                UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include));
            root = new GameObject("M10 Jingwan test root");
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
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        // ------------------------------------------------------------ seeds

        /// <summary>A save through the confirmed M09 berth table (Act 3 is next).</summary>
        internal static Dictionary<string, int> SeedThroughBerthTable()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);
            return values;
        }

        private static M06MineCampSceneHost Resume(Transform parent, Dictionary<string, int> values,
            List<string> written, Action onExit)
        {
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Action<string, int> write = (k, v) =>
            {
                written.Add(k);
                values[k] = v;
            };
            Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
            Assert.That(M06MineCampSceneHost.TryCreateResume(parent,
                ReturnStoryResumePoint.CampaignEntry, read, write, onExit, out M06MineCampSceneHost host), Is.True);
            return host;
        }

        private static string En(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.English);

        private static readonly string[] NoticeKeys =
        {
            M10WorldNoticeThreeFacts.ConfirmedKey, M10WorldNoticeThreeFacts.ArrivalIdentityKey
        };

        // ------------------------------------------------------------ tests

        [Test]
        public void TheDayAfterTheBerthTableOpensOnTheQuayWithTheFerryNoticeAndTheGate()
        {
            Dictionary<string, int> values = SeedThroughBerthTable();
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root.transform, values, written, () => exits++);
            try
            {
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                Assert.That(trip, Is.Not.Null, "After the M09 table, Act 3 starts on foot in Linchao.");
                Assert.That(host.ActiveNightTown, Is.Null);
                Assert.That(trip.IsWalkingTown, Is.True);
                Assert.That(trip.Walk.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(trip.Walk.HasSpot(M10JingwanArrival.NoticeSpot), Is.True);
                Assert.That(trip.Walk.HasSpot(M10JingwanArrival.LedgerSpot), Is.True);
                Assert.That(trip.Walk.HasSpot(M10JingwanArrival.FerrySpot), Is.False,
                    "The ferry waits until the notice is read.");
                Assert.That(trip.Walk.ObjectiveText, Is.EqualTo(En(M10JingwanArrival.BoardGoalKey)));
                Assert.That(trip.AtLinchaoFerry, Is.False);
                Assert.That(trip.ThreeRecordsMatched, Is.False);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                Assert.That(host.ActiveCampaignEntry.CommandHub.FinaleHub.EvaluateNextStage(),
                    Is.EqualTo(ReturnFinaleStage.M10Assembly));
                Assert.That(written, Is.Empty);
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void TheM10MorningIsAnOrdinaryDayWithTravellersAtTheNoticeBoard()
        {
            Dictionary<string, int> values = SeedThroughBerthTable();
            var written = new List<string>();
            M06MineCampSceneHost host = Resume(root.transform, values, written, () => { });
            try
            {
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                Assert.That(trip, Is.Not.Null);
                AssertOrdinaryMorningWithTravellers(trip);
                Assert.That(written, Is.Empty, "The travellers and the ordinary morning write nothing.");
            }
            finally
            {
                host.Dispose();
            }
        }

        // Weeks after the memorial day: daylight, no festival crowd, two
        // early travellers either side of the board front, and the board
        // front, the ferry steps and the spawn cell left open.
        private static void AssertOrdinaryMorningWithTravellers(M10JingwanArrival trip)
        {
            LinchaoSquareWorld world = trip.Walk.World;
            Assert.That(world.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
            Assert.That(world.FestivalOver, Is.True, "M10 is an ordinary morning, not the M00 festival.");
            Assert.That(world.VisibleTownspersonCount, Is.EqualTo(world.OrdinaryDayTownspersonCount));
            Assert.That(world.VisibleTownspersonCount, Is.GreaterThan(0).And.LessThan(world.TownspersonCount));
            Assert.That(world.Map.TryGetMarker(M10JingwanArrival.NoticeBoardMarker, out Vector2Int board), Is.True);
            Assert.That(world.Map.TryGetMarker(M10JingwanArrival.FerryMarker, out Vector2Int ferry), Is.True);
            Assert.That(M10JingwanArrival.TravellerKeys.Length, Is.EqualTo(2));
            for (int i = 0; i < M10JingwanArrival.TravellerKeys.Length; i++)
            {
                Assert.That(world.HasResidentAt(M10JingwanArrival.TravellerKeys[i]), Is.True,
                    M10JingwanArrival.TravellerKeys[i]);
                Vector2Int cell = board + M10JingwanArrival.TravellerOffsets[i];
                Assert.That(world.IsOccupied(cell), Is.True, "Traveller " + i + " stands beside the board.");
                Assert.That(Mathf.Abs(cell.x - board.x) + Mathf.Abs(cell.y - board.y), Is.LessThanOrEqualTo(2));
            }
            Assert.That(world.IsOccupied(board), Is.False, "The board front stays open.");
            Assert.That(world.IsOccupied(ferry), Is.False, "The ferry steps stay open.");
            Assert.That(world.IsOccupied(ferry + M10JingwanArrival.SpawnOffset), Is.False,
                "The player's spawn cell stays open.");
        }

        [Test]
        public void BeforeTheBerthTableThereIsNoJingwanFerry()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, M08LinchaoNightTownTests.Reader(values),
                (k, v) => values[k] = v), Is.True);
            var written = new List<string>();
            M06MineCampSceneHost host = Resume(root.transform, values, written, () => { });
            try
            {
                Assert.That(host.ActiveJingwanArrival, Is.Null);
                Assert.That(host.ActiveNightTown, Is.Not.Null, "Qi Que's table still comes first.");
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void TheNoticeThenTheFerryCardWithoutATimerAndBackFromTheQuay()
        {
            Dictionary<string, int> values = SeedThroughBerthTable();
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root.transform, values, written, () => exits++);
            try
            {
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                LinchaoTownWalk walk = trip.Walk;

                // The ferry notice board opens the third notice over the town.
                Assert.That(walk.PlaceAtSpot(M10JingwanArrival.NoticeSpot), Is.True);
                Assert.That(walk.TryArriveAtSpot(), Is.True);
                M10WorldNoticeThreeView notice = entry.CommandHub.FinaleHub.ActiveM10Host?.ActiveWorldNoticeView;
                Assert.That(notice, Is.Not.Null, "The board opens the M10 notice.");
                Assert.That(trip.IsHeldForNotice && trip.AtLinchaoFerry, Is.True);
                Assert.That(notice.IsDelivered, Is.False);
                notice.AcknowledgeButton.onClick.Invoke();
                Assert.That(notice.IsDisposed, Is.True);
                Assert.That(M10WorldNoticeThreeFacts.TryReadForCurrentArrival(read, out bool observed) && observed,
                    Is.True);
                host.Tick(0.016f);
                Assert.That(trip.IsWalkingTown, Is.True, "The walk goes on once the notice is read.");
                Assert.That(trip.AtLinchaoFerry, Is.False);
                Assert.That(trip.Walk, Is.SameAs(walk));
                Assert.That(walk.HasSpot(M10JingwanArrival.NoticeSpot), Is.False);
                Assert.That(walk.HasSpot(M10JingwanArrival.FerrySpot), Is.True);
                Assert.That(walk.ObjectiveText, Is.EqualTo(En(M10JingwanArrival.FerryGoalKey)));
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys), "Only the notice is written.");

                // The ferry: a deadline card with two choices and no timer.
                var before = new Dictionary<string, int>(values);
                Assert.That(walk.PlaceAtSpot(M10JingwanArrival.FerrySpot), Is.True);
                Assert.That(walk.TryArriveAtSpot(), Is.True);
                RpgStoryChoiceCardView card = trip.ActiveCard;
                Assert.That(card, Is.Not.Null);
                Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.FerryCard));
                Assert.That(card.ChoiceCount, Is.EqualTo(2));
                Assert.That(card.Choice(M10JingwanArrival.BoardChoice).GetComponentInChildren<Text>().text,
                    Is.EqualTo("Board for Jingwan"));
                Assert.That(card.Body.text, Does.Contain("whereabouts unknown"));
                for (int i = 0; i < 30; i++)
                    host.Tick(1f);
                Assert.That(trip.ActiveCard, Is.SameAs(card), "Waiting never closes the card.");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(card.Choice(M10JingwanArrival.BoardChoice).GetComponentInChildren<Text>().text,
                    Is.EqualTo("上船，去镜湾"));
                Assert.That(card.Choice(M10JingwanArrival.NotYetChoice).GetComponentInChildren<Text>().text,
                    Is.EqualTo("还有事要办"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

                card.Choice(M10JingwanArrival.NotYetChoice).onClick.Invoke();
                Assert.That(card.IsDisposed, Is.True);
                Assert.That(trip.IsWalkingTown, Is.True);
                Assert.That(trip.Walk, Is.SameAs(walk), "Not yet: the same town, still walking.");
                Assert.That(values, Is.EquivalentTo(before), "Turning back writes nothing.");

                // Board: the crossing card plays over the town the boat leaves.
                Assert.That(walk.PlaceAtSpot(M10JingwanArrival.FerrySpot), Is.True);
                Assert.That(walk.TryArriveAtSpot(), Is.True);
                trip.ActiveCard.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
                Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.Crossing));
                Assert.That(trip.Quay, Is.Null, "No Jingwan before the crossing.");
                Assert.That(trip.Walk, Is.Not.Null);
                trip.ActiveCard.Choice(0).onClick.Invoke();

                // The Jingwan quay: the berths, with the registry desk ahead.
                Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.Quay));
                Assert.That(trip.Walk, Is.Null, "The town is gone.");
                RpgCampaignRoute quay = trip.Quay;
                Assert.That(quay, Is.Not.Null);
                Assert.That(quay.HasTroupe, Is.False);
                Assert.That(quay.Hud.PlaceText, Is.EqualTo(En("m10.jingwan.place.berths")));
                Assert.That(quay.Hud.DirectionText, Is.EqualTo(En(M10JingwanArrival.RegistryGoalKey)));
                Assert.That(quay.Hud.ReturnText, Does.StartWith(En("m10.jingwan.return")));
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
                Assert.That(trip.AtJingwanAssembly, Is.False);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                host.Tick(0.016f);
                Assert.That(host.ActiveJingwanArrival, Is.SameAs(trip), "Walking the quay is play.");

                // Return ferries back to the Linchao quay steps.
                quay.Hud.ReturnButton.onClick.Invoke();
                Assert.That(trip.Quay, Is.Null);
                Assert.That(trip.IsWalkingTown, Is.True);
                Assert.That(trip.Walk.SpotInReach, Is.EqualTo(M10JingwanArrival.FerrySpot));
                AssertOrdinaryMorningWithTravellers(trip);
                Assert.That(UnityEngine.Object.FindObjectsByType<RpgMapPlayModeController>(FindObjectsInactive.Include)
                    .Count(map => map != null && map.CampaignRoute != null), Is.Zero);
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys));
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        private static M10JingwanArrival BoardForJingwan(M06MineCampSceneHost host)
        {
            M10JingwanArrival trip = host.ActiveJingwanArrival;
            LinchaoTownWalk walk = trip.Walk;
            Assert.That(walk.PlaceAtSpot(M10JingwanArrival.NoticeSpot), Is.True);
            Assert.That(walk.TryArriveAtSpot(), Is.True);
            host.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM10Host.ActiveWorldNoticeView
                .AcknowledgeButton.onClick.Invoke();
            host.Tick(0.016f);
            Assert.That(walk.PlaceAtSpot(M10JingwanArrival.FerrySpot), Is.True);
            Assert.That(walk.TryArriveAtSpot(), Is.True);
            trip.ActiveCard.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
            trip.ActiveCard.Choice(0).onClick.Invoke();
            Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.Quay));
            return trip;
        }

        [Test]
        public void TheHallDoorNamesTheCourtyardUntilTheCoupleHaveSettledIt()
        {
            // ST-05 pays off at the M15 banquet, so the hall door, which warns
            // that the assembly breaks up the quay, names doors 17 and 18 too.
            Dictionary<string, int> values = SeedThroughBerthTable();
            var written = new List<string>();
            M06MineCampSceneHost host = Resume(root.transform, values, written, () => { });
            try
            {
                M10JingwanArrival trip = BoardForJingwan(host);
                Assert.That(trip.Intake.YiLeiAtWindow, Is.False, "The name is not matched yet.");
                Assert.That(trip.Theater.IsOpen && trip.Courtyard.IsOpen, Is.True);
                Assert.That(trip.HallReminderKey, Is.EqualTo(M10JingwanArrival.HallTheaterCourtyardOpenKey));
                foreach (string key in new[]
                {
                    M10JingwanArrival.HallCourtyardOpenKey, M10JingwanArrival.HallIntakeCourtyardOpenKey,
                    M10JingwanArrival.HallTheaterCourtyardOpenKey, M10JingwanArrival.HallAllOpenKey
                })
                {
                    Assert.That(En(key), Does.Contain("doors 17 and 18"), key);
                    Assert.That(RpgUiLocalization.Get(key, RpgUiLocalization.Chinese), Does.Contain("十七号院"), key);
                }
            }
            finally
            {
                host.Dispose();
            }

            // A couple whose story is settled drops out of the reminder.
            values = SeedThroughBerthTable();
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(ST05TwoDoorsFacts.TryRecordHome(new ST05HouseholdRecord(
                ST05BedResolution.ConvertBedToCourtyardBenches,
                ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable, false), read, write), Is.True);
            Assert.That(ST05TwoDoorsFacts.TryRecordAssignment(ST05ChengAssignment.StayLocal, read, write), Is.True);
            written.Clear();
            host = Resume(root.transform, values, written, () => { });
            try
            {
                M10JingwanArrival trip = BoardForJingwan(host);
                Assert.That(trip.Courtyard.IsSettled, Is.True);
                Assert.That(trip.HallReminderKey, Is.EqualTo(M10JingwanArrival.HallTheaterOpenKey));
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void TheQuayGoalAfterTheMatchSaysBusinessIsLeftWhileAnErrandIsOpen()
        {
            string[] reminders =
            {
                M10JingwanArrival.HallIntakeOpenKey, M10JingwanArrival.HallTheaterOpenKey,
                M10JingwanArrival.HallBothOpenKey, M10JingwanArrival.HallCourtyardOpenKey,
                M10JingwanArrival.HallIntakeCourtyardOpenKey, M10JingwanArrival.HallTheaterCourtyardOpenKey,
                M10JingwanArrival.HallAllOpenKey
            };
            // Before the registry desk and before the match, the old goals stand.
            foreach (string reminder in reminders.Append(null))
            {
                Assert.That(M10JingwanArrival.QuayGoalFor(false, false, reminder),
                    Is.EqualTo(M10JingwanArrival.RegistryGoalKey), reminder);
                Assert.That(M10JingwanArrival.QuayGoalFor(true, false, reminder),
                    Is.EqualTo(M10JingwanArrival.BenchGoalKey), reminder);
            }
            // After it, any open case the hall door would warn about keeps the
            // player on the quay; with none open the goal is the hall itself.
            foreach (string reminder in reminders)
                Assert.That(M10JingwanArrival.QuayGoalFor(true, true, reminder),
                    Is.EqualTo(M10JingwanArrival.HallErrandsGoalKey), reminder);
            Assert.That(M10JingwanArrival.QuayGoalFor(true, true, null), Is.EqualTo(M10JingwanArrival.HallGoalKey));

            // The live trip reads the same: on landing, the registry desk.
            Dictionary<string, int> values = SeedThroughBerthTable();
            M06MineCampSceneHost host = Resume(root.transform, values, new List<string>(), () => { });
            try
            {
                M10JingwanArrival trip = BoardForJingwan(host);
                Assert.That(trip.HallReminderKey, Is.Not.Null);
                Assert.That(trip.QuayGoalKey, Is.EqualTo(M10JingwanArrival.RegistryGoalKey));
                Assert.That(trip.Quay.Hud.DirectionText, Is.EqualTo(En(M10JingwanArrival.RegistryGoalKey)));
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void TheQuayErrandsGoalNamesNoPlaceTheHallDoorWouldName()
        {
            // The goal only says business is left; which business, the
            // player finds on the quay or hears at the hall door.
            string en = En(M10JingwanArrival.HallErrandsGoalKey);
            string zh = RpgUiLocalization.Get(M10JingwanArrival.HallErrandsGoalKey, RpgUiLocalization.Chinese);
            Assert.That(en, Is.Not.EqualTo(M10JingwanArrival.HallErrandsGoalKey));
            Assert.That(zh, Is.Not.EqualTo(M10JingwanArrival.HallErrandsGoalKey));
            Assert.That(en, Does.Contain("merchants' hall"));
            Assert.That(zh, Does.Contain("商会大厅"));
            foreach (string place in new[] { "theater", "Theater", "intake", "Intake", "17", "Tide Road", "Zheng" })
                Assert.That(en, Does.Not.Contain(place), place);
            foreach (string place in new[] { "剧院", "戏院", "接纳", "十七", "潮路", "郑沅" })
                Assert.That(zh, Does.Not.Contain(place), place);
            // No longer than goal lines the walking HUD already fits.
            Assert.That(en.Length, Is.LessThanOrEqualTo(En("walk.m08.qi_que.goal").Length));
            Assert.That(zh.Length, Is.LessThanOrEqualTo(
                RpgUiLocalization.Get("walk.m08.qi_que.goal", RpgUiLocalization.Chinese).Length));
        }

        [Test]
        public void JiangShensGateStillOpensTheLedgerAndClosingItReturnsToTheFerryTown()
        {
            Dictionary<string, int> values = SeedThroughBerthTable();
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root.transform, values, written, () => exits++);
            try
            {
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.LedgerSpot), Is.True);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(trip.WantsLedger, Is.True);
                host.Tick(0.016f);
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                Assert.That(host.ActiveJingwanArrival, Is.Null);
                ReturnStoryLedgerView ledger = entry.CommandHub.LedgerHost.ActiveView;
                Assert.That(ledger, Is.Not.Null);
                ledger.CloseButton.onClick.Invoke();
                host.Tick(0.016f);
                Assert.That(host.ActiveJingwanArrival, Is.Not.Null, "Closing the ledger walks the town again.");
                Assert.That(host.ActiveJingwanArrival.IsWalkingTown, Is.True);
                Assert.That(written, Is.Empty);
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        // ------------------------------------------- Ruiya not on this crossing

        private static readonly M09RuiyaOutcome?[] RuiyaOutcomes =
        {
            null, M09RuiyaOutcome.Rescued, M09RuiyaOutcome.Deferred, M09RuiyaOutcome.NotRescued
        };

        /// <summary>Through the berth table, with Ruiya's M09 crossing settled (null: left unset).</summary>
        private static Dictionary<string, int> SeedWithRuiya(M09RuiyaOutcome? outcome)
        {
            Dictionary<string, int> values = SeedThroughBerthTable();
            if (outcome.HasValue)
                Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(outcome.Value,
                    M08LinchaoNightTownTests.Reader(values), (k, v) => values[k] = v), Is.True);
            return values;
        }

        private static string Zh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        private static string Label(RpgStoryChoiceCardView card, int index) =>
            card.Choice(index).GetComponentInChildren<Text>().text;

        // Whether the live quay (the only one) shows the named figure.
        private static bool FigureShown(string name)
        {
            Transform[] found = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t => t != null && t.name == name && t.root.name == "Jingwan quay").ToArray();
            Assert.That(found.Length, Is.EqualTo(1), name);
            return found[0].gameObject.activeSelf;
        }

        [Test]
        public void TheRegistryAndBenchFollowRuiyasM09Outcome()
        {
            foreach (M09RuiyaOutcome? outcome in RuiyaOutcomes)
            {
                string label = outcome?.ToString() ?? "unset";
                bool aboard = outcome == M09RuiyaOutcome.Rescued;
                Dictionary<string, int> values = SeedWithRuiya(outcome);
                var written = new List<string>();
                M06MineCampSceneHost host = Resume(root.transform, values, written, () => { });
                try
                {
                    M10JingwanArrival trip = BoardForJingwan(host);
                    Assert.That(trip.RuiyaOutcome, Is.EqualTo(outcome ?? M09RuiyaOutcome.Deferred), label);
                    Assert.That(trip.RuiyaAboard, Is.EqualTo(aboard), label);

                    // The quay: Ruiya at the registry only when she came over.
                    Assert.That(FigureShown("Ruiya"), Is.EqualTo(aboard), label);
                    Assert.That(FigureShown("Stopped miner"), Is.EqualTo(!aboard), label);

                    // The registry desk.
                    var registry = (RpgStoryChoiceCardView)trip.OpenRegistry();
                    string registryKey = outcome == M09RuiyaOutcome.Rescued ? M10JingwanArrival.RegistryBodyKey
                        : outcome == M09RuiyaOutcome.NotRescued ? M10JingwanArrival.RegistryNotRescuedBodyKey
                        : M10JingwanArrival.RegistryDeferredBodyKey;
                    Assert.That(registry.BodyKey, Is.EqualTo(registryKey), label);
                    Assert.That(registry.Body.text, Is.EqualTo(En(registryKey)), label);
                    if (!aboard)
                    {
                        Assert.That(registry.Body.text, Does.Contain("miner").And.Contain("war-dead roll"), label);
                        Assert.That(registry.Body.text, Does.EndWith(outcome == M09RuiyaOutcome.NotRescued
                            ? "\"not fetched this crossing.\"" : "\"to be fetched.\""), label);
                        Assert.That(Zh(registryKey), Does.EndWith(outcome == M09RuiyaOutcome.NotRescued
                            ? "“这班未接”。" : "“待接”。"), label);
                    }
                    registry.Choice(0).onClick.Invoke();
                    Assert.That(trip.RegistryVisited, Is.True, label);

                    // Yi Lei's bench: the same heading, three buttons in the same
                    // order, and only the second matches.
                    var bench = (RpgStoryChoiceCardView)trip.OpenBench();
                    Assert.That(bench.Heading.text, Is.EqualTo(En(M10JingwanArrival.BenchHeadingKey)), label);
                    Assert.That(bench.BodyKey, Is.EqualTo(
                        M10JingwanArrival.BenchBodyFor(aboard, shenLiAboard: true)), label);
                    Assert.That(bench.ChoiceCount, Is.EqualTo(3), label);
                    string[] choices = aboard
                        ? new[] { M10JingwanArrival.OwnNameKey, M10JingwanArrival.FamilyKey, M10JingwanArrival.BerthKey }
                        : new[] { M10JingwanArrival.MinerNameKey, M10JingwanArrival.CampTagKey, M10JingwanArrival.BerthKey };
                    for (int i = 0; i < choices.Length; i++)
                        Assert.That(Label(bench, i), Is.EqualTo(En(choices[i])), label + " choice " + i);
                    Assert.That(M10JingwanArrival.CampTagChoice, Is.EqualTo(M10JingwanArrival.FamilyChoice));

                    var beforeBench = new Dictionary<string, int>(values);
                    string mismatch = aboard ? M10JingwanArrival.MismatchKey : M10JingwanArrival.MinerMismatchKey;
                    foreach (int wrong in new[] { M10JingwanArrival.OwnNameChoice, M10JingwanArrival.BerthChoice })
                    {
                        bench.Choice(wrong).onClick.Invoke();
                        Assert.That(bench.BodyKey, Is.EqualTo(mismatch), label + " wrong " + wrong);
                        Assert.That(trip.ThreeRecordsMatched, Is.False, label);
                        Assert.That(bench.ChoiceCount, Is.EqualTo(3), label + ": the same three records, again.");
                    }
                    bench.Choice(M10JingwanArrival.FamilyChoice).onClick.Invoke();
                    string matched = aboard ? M10JingwanArrival.MatchedKey : M10JingwanArrival.MinerMatchedKey;
                    Assert.That(trip.ThreeRecordsMatched, Is.True, label);
                    Assert.That(bench.BodyKey, Is.EqualTo(matched), label);
                    Assert.That(bench.ChoiceCount, Is.EqualTo(1), label);
                    Assert.That(values, Is.EquivalentTo(beforeBench), label + ": matching is not saved.");
                    bench.Choice(0).onClick.Invoke();
                    host.Tick(0.016f);

                    // Back at the bench, the same settled exchange.
                    var again = (RpgStoryChoiceCardView)trip.OpenBench();
                    Assert.That(again.BodyKey, Is.EqualTo(matched), label);
                    again.Choice(0).onClick.Invoke();
                    Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys), label + ": only the notice is written.");
                }
                finally
                {
                    host.Dispose();
                }
            }
        }

        [Test]
        public void TheMinerIsClearedWithoutRuiyaAndNothingIsSaved()
        {
            // 落印: the miner and the verified people of his crossing are
            // cleared; nothing he is shown names Ruiya, and her clearance line
            // is not played. The hall then opens on the matched name as before.
            foreach (string key in new[]
            {
                M10JingwanArrival.MinerBenchBodyKey, M10JingwanArrival.MinerNameKey, M10JingwanArrival.CampTagKey,
                M10JingwanArrival.MinerMismatchKey, M10JingwanArrival.MinerMatchedKey
            })
            {
                Assert.That(En(key), Does.Not.Contain("Ruiya"), key);
                Assert.That(Zh(key), Does.Not.Contain("蕊亚"), key);
            }
            Assert.That(En(M10JingwanArrival.MinerMatchedKey), Does.Not.Contain("cleaner"));
            Assert.That(Zh(M10JingwanArrival.MinerMatchedKey), Does.Not.Contain("干净"));

            foreach (M09RuiyaOutcome outcome in new[] { M09RuiyaOutcome.Deferred, M09RuiyaOutcome.NotRescued })
            {
                Dictionary<string, int> values = SeedWithRuiya(outcome);
                var written = new List<string>();
                M06MineCampSceneHost host = Resume(root.transform, values, written, () => { });
                try
                {
                    M10JingwanArrival trip = BoardForJingwan(host);
                    Assert.That(trip.QuayGoalKey, Is.EqualTo(M10JingwanArrival.RegistryGoalKey), outcome.ToString());
                    ((RpgStoryChoiceCardView)trip.OpenRegistry()).Choice(0).onClick.Invoke();
                    Assert.That(trip.QuayGoalKey, Is.EqualTo(M10JingwanArrival.BenchGoalKey), outcome.ToString());
                    var bench = (RpgStoryChoiceCardView)trip.OpenBench();
                    bench.Choice(M10JingwanArrival.CampTagChoice).onClick.Invoke();
                    Assert.That(trip.ThreeRecordsMatched, Is.True, outcome.ToString());
                    Assert.That(bench.Body.text, Does.StartWith(En(M10JingwanArrival.MatchedKey).Split('\n')[0]));
                    Assert.That(bench.Body.text, Does.Contain("Miner: ").And.Contain("Yi Lei: "));
                    bench.Choice(0).onClick.Invoke();
                    host.Tick(0.016f);
                    Assert.That(trip.QuayGoalKey, Is.EqualTo(M10JingwanArrival.HallErrandsGoalKey), outcome.ToString());
                    Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys), outcome.ToString());
                    Assert.That(M09BerthTableFacts.ReadRuiyaOutcomeOrDeferred(M08LinchaoNightTownTests.Reader(values)),
                        Is.EqualTo(outcome), "The quay only reads Ruiya's outcome.");
                }
                finally
                {
                    host.Dispose();
                }
            }
        }

        [Test]
        public void TheMinerTextIsTheCanonText()
        {
            // SCENE_SCRIPT_M10 二·补 (CD 2026-12-19): new lines verbatim,
            // reused lines unchanged, zh and en.
            string path = Path.Combine(Directory.GetCurrentDirectory(), "docs", "narrative", "SCENE_SCRIPT_M10.md");
            Assert.That(File.Exists(path), Is.True, path);
            string script = File.ReadAllText(path);
            foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
            {
                string Get(string key) => RpgUiLocalization.Get(key, language);
                foreach (string key in new[]
                {
                    M10JingwanArrival.RegistryDeferredBodyKey, M10JingwanArrival.MinerBenchBodyKey,
                    M10JingwanArrival.MinerNameKey, M10JingwanArrival.CampTagKey, M10JingwanArrival.MinerMatchedKey
                })
                {
                    Assert.That(Get(key), Is.Not.EqualTo(key), key);
                    foreach (string line in Get(key).Split('\n'))
                        Assert.That(script, Does.Contain(line), $"{key} ({language})");
                }

                // Not fetched: the deferred text with only its last sentence changed.
                string deferred = Get(M10JingwanArrival.RegistryDeferredBodyKey);
                string notFetched = Get(M10JingwanArrival.RegistryNotRescuedBodyKey);
                string last = language == RpgUiLocalization.English
                    ? "At the bottom of the list, Ruiya's family is marked \"not fetched this crossing.\""
                    : "名单末尾，蕊亚一家那一行记着“这班未接”。";
                Assert.That(script, Does.Contain(last));
                Assert.That(notFetched, Does.EndWith(last), language);
                string head = notFetched.Substring(0, notFetched.Length - last.Length);
                Assert.That(head.Length, Is.GreaterThan(0));
                Assert.That(deferred, Does.StartWith(head), language);

                // A wrong match: the first three standard lines, then the new last line.
                string[] standard = Get(M10JingwanArrival.MismatchKey).Split('\n');
                string[] miner = Get(M10JingwanArrival.MinerMismatchKey).Split('\n');
                Assert.That(miner.Length, Is.EqualTo(standard.Length), language);
                Assert.That(miner.Take(3), Is.EqualTo(standard.Take(3)), language);
                Assert.That(miner.Last(), Is.Not.EqualTo(standard.Last()), language);
                Assert.That(script, Does.Contain(miner.Last()), language);

                // The match: the standard seal line, then the exchange.
                Assert.That(Get(M10JingwanArrival.MinerMatchedKey).Split('\n')[0],
                    Is.EqualTo(Get(M10JingwanArrival.MatchedKey).Split('\n')[0]), language);
            }
        }

        // ------------------------------------------------------- play mode

        [UnityTest]
        public IEnumerator LinchaoFerryToTheJingwanAssemblyCapturesGameView()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Lambdas' closures created before the reload would be lost:
            // the walk runs in its own iterator.
            yield return RunFerryToAssembly();
            // The prior host defers object destruction until the end of frame.
            // Keep the established P0 case and exercise a fresh resumed save.
            yield return null;
            yield return null;
            yield return RunFerryToAssembly(M09RuiyaOutcome.Rescued);
            yield return null;
            yield return null;
            yield return RunFerryToAssembly(M09RuiyaOutcome.NotRescued);
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunFerryToAssembly(M09RuiyaOutcome? outcome = null)
        {
            bool rescuedRuiya = outcome == M09RuiyaOutcome.Rescued;
            bool notFetched = outcome == M09RuiyaOutcome.NotRescued;
            bool defaultCrossing = !outcome.HasValue;
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("M10 Jingwan loop");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            input.Setup();
            try
            {
                InputSystem.AddDevice<Gamepad>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Dictionary<string, int> values = outcome.HasValue
                    ? SeedWithRuiya(outcome.Value) : SeedThroughBerthTable();
                Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
                var written = new List<string>();
                host = Resume(owner.transform, values, written, () => { });
                yield return Frames(host, 2);
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                Assert.That(trip, Is.Not.Null);
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;

                // The notice at the ferry board.
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.NoticeSpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                M10WorldNoticeThreeView notice = entry.CommandHub.FinaleHub.ActiveM10Host?.ActiveWorldNoticeView;
                Assert.That(notice, Is.Not.Null);
                if (defaultCrossing)
                    CaptureFrames(trip.Walk.World, notice.Panel.GetComponentInParent<Canvas>(), "m10-ferry-notice",
                    notice.LayoutForViewportAspect);
                notice.AcknowledgeButton.onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.IsWalkingTown, Is.True);

                // The ferry's deadline card, then the crossing over the town.
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.FerrySpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                RpgStoryChoiceCardView card = trip.ActiveCard;
                Assert.That(card, Is.Not.Null);
                if (defaultCrossing)
                    CaptureFrames(trip.Walk.World, card.Canvas, "m10-ferry-deadline-card", card.LayoutForViewportAspect);
                card.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView crossing = trip.ActiveCard;
                Assert.That(crossing, Is.Not.Null);
                // The crossing is read at the rail: the sea, not the town left behind.
                FogSeaCardBackdrop sea = trip.CrossingSea;
                Assert.That(sea, Is.Not.Null, "The crossing card shows the sea.");
                Assert.That(sea.Backing.transform.parent, Is.EqualTo(crossing.Canvas.transform));
                Assert.That(sea.Backing.transform.GetSiblingIndex(), Is.LessThan(crossing.Panel.GetSiblingIndex()),
                    "The sea is drawn under the card.");
                RectTransform backing = sea.Backing.rectTransform;
                Assert.That(backing.anchorMin, Is.EqualTo(Vector2.zero));
                Assert.That(backing.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(sea.Backing.color.a, Is.EqualTo(1f), "The town is hidden behind the sea.");
                Assert.That(sea.Sea.Root.gameObject.activeInHierarchy, Is.True);
                Assert.That(sea.Sea.Ship.gameObject.activeInHierarchy, Is.True, "The boat is on the sea.");
                foreach (float aspect in new[] { 16f / 9f, 4f / 3f, 21f / 9f, 0.4f, 0.5625f })
                {
                    crossing.LayoutForViewportAspect(aspect);
                    RectTransform root = sea.Sea.Root;
                    float seaBottom = root.anchoredPosition.y - FogSeaStage.Size.y * 0.5f * root.localScale.y;
                    Assert.That(seaBottom, Is.GreaterThanOrEqualTo(crossing.PanelTop),
                        $"The sea card sits above the crossing card at aspect {aspect}.");
                }
                if (defaultCrossing)
                    CaptureFrames(trip.Walk.World, crossing.Canvas, "m10-crossing-card", crossing.LayoutForViewportAspect);
                crossing.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.CrossingSea, Is.Null, "The sea goes with the crossing card.");

                RpgMapPlayModeController map = trip.Map;
                RpgCampaignRoute quay = trip.Quay;
                Assert.That(quay, Is.Not.Null);
                RpgCampaignMapHud hud = quay.Hud;
                if (defaultCrossing)
                    CaptureHud(hud, "m10-jingwan-quay");

                // The hall door before the name is matched: Yi Lei's line, no assembly.
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.HallStop,
                    new Vector2(38.5f, 18.5f));
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True);
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView locked = trip.ActiveCard;
                Assert.That(locked, Is.Not.Null);
                Assert.That(locked.Body.text, Does.Contain("empty-handed"));
                Assert.That(entry.CommandHub.FinaleHub.ActiveM10Host?.ActiveView, Is.Null);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                hud.LayoutCaseForViewportAspect(locked, 16f / 9f);
                hud.WorldCamera.Render();
                if (defaultCrossing)
                    RpgFrameCapture.CaptureOverlayCanvasAt(locked.Canvas, "m10-hall-locked-zh-960x540", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                locked.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                // The bench waits for the registry desk.
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.BenchStop,
                    new Vector2(26.5f, 16.5f));
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False,
                    "Yi Lei's bench opens after the registry desk.");
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.RegistryStop,
                    new Vector2(15.5f, 18.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                Assert.That(trip.ActiveCard.Body.text, Does.Contain("Ruiya"));
                if (rescuedRuiya)
                {
                    Assert.That(trip.ActiveCard.BodyKey, Is.EqualTo(M10JingwanArrival.RegistryBodyKey));
                    Assert.That(FigureShown("Ruiya"), Is.True);
                    Assert.That(FigureShown("Stopped miner"), Is.False);
                }
                if (notFetched)
                {
                    const string key = M10JingwanArrival.RegistryNotRescuedBodyKey;
                    Assert.That(FigureShown("Ruiya"), Is.False);
                    Assert.That(FigureShown("Stopped miner"), Is.True);
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        RpgStoryChoiceCardView registry = trip.ActiveCard;
                        hud.LayoutCaseForViewportAspect(registry, 320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(registry.BodyKey, Is.EqualTo(key));
                        Assert.That(registry.Body.text.Replace("\n", ""),
                            Is.EqualTo(RpgUiLocalization.Get(key).Replace("\n", "")));
                        Assert.That(registry.Body.text, Does.Contain(lang == RpgUiLocalization.Chinese
                            ? "这班未接" : "not fetched this crossing."));
                        Assert.That(registry.Body.preferredHeight,
                            Is.LessThanOrEqualTo(registry.Body.rectTransform.rect.height + 0.1f));
                        Button goOn = registry.Choice(0);
                        AssertChoiceControlVisibleAndFits(goOn, expectedInteractable: true);
                        float pixelsPerUnit = 320f / RpgUiTheme.LogicalCanvasSize(320f / 568f).x;
                        Assert.That(((RectTransform)goOn.transform).rect.height * pixelsPerUnit,
                            Is.GreaterThanOrEqualTo(44f - 0.01f),
                            "The only way from the registry to the bench must have a 44-pixel target.");
                        hud.WorldCamera.Render();
                        string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                        RpgFrameCapture.CaptureOverlayCanvasAt(registry.Canvas,
                            $"m10-registry-not-fetched-{suffix}-320x568", 320, 568);
                    }
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                }
                trip.ActiveCard.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.RegistryVisited, Is.True);
                Assert.That(hud.DirectionText, Is.EqualTo(En(M10JingwanArrival.BenchGoalKey)));

                // Yi Lei's bench: a wrong comparison retries at no cost.
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.BenchStop,
                    new Vector2(26.5f, 16.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView bench = trip.ActiveCard;
                Assert.That(bench.ChoiceCount, Is.EqualTo(3));
                if (defaultCrossing)
                {
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                        foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(320, 800) })
                        {
                            hud.LayoutCaseForViewportAspect(bench, (float)size.x / size.y);
                            hud.WorldCamera.Render();
                            RpgFrameCapture.CaptureOverlayCanvasAt(bench.Canvas,
                                $"m10-yilei-bench-{suffix}-{size.x}x{size.y}", size.x, size.y);
                        }
                    }
                }
                Assert.That(trip.RuiyaOutcome, Is.EqualTo(
                    outcome ?? M09RuiyaOutcome.Deferred));
                CaptureShortBench(hud, bench, M10JingwanArrival.BenchBodyFor(rescuedRuiya, shenLiAboard: true), rescuedRuiya ? "ruiya-first" : notFetched ? "not-fetched-first" : "first");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var beforeChoice = new Dictionary<string, int>(values);
                bench.Choice(M10JingwanArrival.BerthChoice).onClick.Invoke();
                Assert.That(trip.ThreeRecordsMatched, Is.False);
                Assert.That(bench.ChoiceCount, Is.EqualTo(3), "The same three records, again.");
                Assert.That(values, Is.EquivalentTo(beforeChoice), "A wrong comparison does not alter progress.");
                CaptureShortBench(hud, bench, rescuedRuiya ? M10JingwanArrival.MismatchKey
                    : M10JingwanArrival.MinerMismatchKey, rescuedRuiya ? "ruiya-retry" : notFetched ? "not-fetched-retry" : "retry");
                Assert.That(hud.DirectionText, Is.EqualTo(En(M10JingwanArrival.BenchGoalKey)),
                    "Wrong records do not unlock the hall.");
                bench.Choice(M10JingwanArrival.OwnNameChoice).onClick.Invoke();
                Assert.That(trip.ThreeRecordsMatched, Is.False);
                bench.Choice(M10JingwanArrival.FamilyChoice).onClick.Invoke();
                Assert.That(trip.ThreeRecordsMatched, Is.True);
                Assert.That(bench.ChoiceCount, Is.EqualTo(1));
                Assert.That(bench.Body.text, Does.Contain("seal"));
                hud.LayoutCaseForViewportAspect(bench, 320f / 568f);
                Canvas.ForceUpdateCanvases();
                Button settled = bench.Choice(0);
                AssertChoiceControlVisibleAndFits(settled, expectedInteractable: true);
                Assert.That(((RectTransform)settled.transform).rect.height, Is.EqualTo(72f).Within(0.01f),
                    "Settling the three-choice bench must keep its prior one-choice layout.");
                Assert.That(values, Is.EquivalentTo(beforeChoice), "Matching the name is not saved.");
                bench.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);
                // RC-02, ST-01 and ST-05 are still open: business is left before the hall.
                Assert.That(hud.DirectionText, Is.EqualTo(En(M10JingwanArrival.HallErrandsGoalKey)));
                if (defaultCrossing)
                    CaptureMatchedQuayGoal(host, hud);

                // The rescued case proves the alternative bench and its exit to the
                // hall. The separate default test retains the full assembly and ferry run.
                if (!defaultCrossing)
                    yield break;

                // RC-02, ST-01 and ST-05 are all open: the first push at the hall
                // door says the assembly ends them for this visit; nothing is written.
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.HallStop,
                    new Vector2(38.5f, 18.5f));
                Assert.That(trip.Intake.YiLeiAtWindow && !trip.Intake.IsSettled, Is.True);
                Assert.That(trip.Theater.IsOpen && !trip.Theater.IsSettled, Is.True);
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView reminder = trip.ActiveCard;
                Assert.That(reminder, Is.Not.Null);
                Assert.That(trip.Courtyard.IsOpen && !trip.Courtyard.IsSettled, Is.True);
                Assert.That(reminder.BodyKey, Is.EqualTo(M10JingwanArrival.HallAllOpenKey));
                Assert.That(reminder.Body.text, Does.Contain("intake window").And.Contain("theater")
                    .And.Contain("doors 17 and 18"));
                Assert.That(entry.CommandHub.FinaleHub.ActiveM10Host?.ActiveView, Is.Null,
                    "The reminder does not open the assembly.");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                hud.LayoutCaseForViewportAspect(reminder, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(reminder.Canvas, "m10-hall-intake-open-zh-960x540", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys));
                reminder.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                // The second push opens the M10 assembly over the quay.
                Assert.That(quay.StopHere, Is.EqualTo(M10JingwanArrival.HallStop));
                Assert.That(trip.AtJingwanAssembly, Is.True);
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 2);
                M10AssemblyView assembly = entry.CommandHub.FinaleHub.ActiveM10Host?.ActiveView;
                Assert.That(assembly, Is.Not.Null, "The hall door opens the assembly.");
                Assert.That(assembly.Session.Phase, Is.EqualTo(M10AssemblyPhase.ThreeRecordReconciliation),
                    "The notice read at the ferry is carried in.");
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.FinaleFlow));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                hud.LayoutCaseForViewportAspect(assembly, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(assembly.Panel.GetComponentInParent<Canvas>(),
                    "m10-assembly-at-hall-zh-960x540", 960, 540);
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys),
                    "Up to the assembly only the notice is written.");
                Assert.That(read(M10AssemblyFacts.ConfirmedKey), Is.Zero);

                void ChooseAssembly(Button choice)
                {
                    assembly.Pager.FinishAll();
                    Assert.That(choice.IsActive() && choice.IsInteractable(), Is.True, choice.name);
                    choice.onClick.Invoke();
                }
                // The bench already matched the names; the hall asks for that line.
                assembly.Pager.FinishAll();
                string handOver = assembly.ReconcileRecordsButton
                    .GetComponentInChildren<UnityEngine.UI.Text>().text;
                Assert.That(handOver,
                    Is.EqualTo(RpgUiLocalization.Get("m10.assembly.choice.hand_matched", RpgUiLocalization.Chinese))
                        .Or.EqualTo(RpgUiLocalization.Get("m10.assembly.choice.hand_matched", RpgUiLocalization.English)),
                    "The hall must not ask for a second name match after the bench.");
                ChooseAssembly(assembly.ReconcileRecordsButton);
                assembly.Pager.FinishAll();
                ChooseAssembly(assembly.PresentM02CopyButton.IsActive()
                    ? assembly.PresentM02CopyButton : assembly.RetrieveArchiveCopyButton);
                ChooseAssembly(assembly.KeepConfidentialButton);
                ChooseAssembly(assembly.SignFullCoverageButton);
                ChooseAssembly(assembly.HearBellTowerReportButton);
                ChooseAssembly(assembly.ConfirmAssemblyButton);
                yield return Frames(host, 2);
                Assert.That(M10AssemblyFacts.TryRead(read, out M10AssemblyRecord? savedAssembly), Is.True);
                Assert.That(savedAssembly.HasValue, Is.True);
                Assert.That(host.ActiveJingwanArrival, Is.Null);
                var ferry = host.ActiveHuilanFerryCard;
                Assert.That(ferry, Is.Not.Null, "Leaving the hall after confirming opens the coast ferry, not the ledger.");
                Assert.That(entry.CommandHub.FinaleHub.ActiveM11Host?.ActiveView, Is.Null);
                var beforeFerry = new Dictionary<string, int>(values);

                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    string lang = locale == RpgUiLocalization.Chinese ? "zh" : "en";
                    var label = ferry.Choice(0).GetComponentInChildren<Text>();
                    var button = (RectTransform)ferry.Choice(0).transform;
                    foreach (int height in new[] { 800, 568 })
                    {
                        ferry.LayoutForViewportAspect(320f / height);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(ferry.Heading.fontSize, Is.EqualTo(42));
                        Assert.That(ferry.Body.fontSize, Is.EqualTo(40));
                        Assert.That(label.fontSize, Is.EqualTo(40));
                        Assert.That(label.resizeTextForBestFit || ferry.Heading.resizeTextForBestFit, Is.False);
                        Assert.That(ferry.Body.preferredHeight, Is.LessThanOrEqualTo(ferry.Body.rectTransform.rect.height));
                        Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width));
                        Assert.That(button.rect.height * 320f / 960f, Is.GreaterThanOrEqualTo(44f));
                        string frame = height == 800 ? $"m11-huilan-coast-ferry-portrait-{lang}"
                            : $"m11-huilan-coast-ferry-short-{lang}";
                        RpgFrameCapture.CaptureOverlayCanvasAt(ferry.Canvas, frame, 320, height);
                    }
                    ferry.LayoutForViewportAspect(16f / 9f);
                    Assert.That(ferry.Body.fontSize, Is.EqualTo(16));
                    Assert.That(label.fontSize, Is.EqualTo(15));
                    Assert.That(label.resizeTextForBestFit, Is.True);
                }
                ferry.LayoutForViewportAspect(320f / 800f);
                ferry.Choice(0).onClick.Invoke();
                yield return Frames(host, 1);
                var rescue = entry.CommandHub.FinaleHub.ActiveM11Host?.ActiveView;
                Assert.That(rescue, Is.Not.Null, "The ferry lands outside Huilan Pass.");
                Assert.That(rescue.Session.Phase, Is.EqualTo(M11Phase.ThreeBellsAndEntry));
                Assert.That(values, Is.EquivalentTo(beforeFerry), "Moving to the shore cannot write an outcome.");
                rescue.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(rescue.Panel.GetComponentInParent<Canvas>(),
                    "m11-huilan-coast-arrival-portrait-zh", 320, 800);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
            }
        }

        [UnityTest]
        public IEnumerator JingwanTheaterStepsToTheST01ChoiceCapturesGameView()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return RunTheaterToChoice();
            yield return new ExitPlayMode();
        }

        // Land on the quay, then play ST-01's second encounter on foot:
        // the steps, the stage door three times, the argument, the old
        // warehouse and the neighbours, a look at the boycott, and the
        // choice at the stage door. Only the choice is written.
        private static IEnumerator RunTheaterToChoice()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("M10 Jingwan theater loop");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            input.Setup();
            try
            {
                InputSystem.AddDevice<Gamepad>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Dictionary<string, int> values = SeedThroughBerthTable();
                Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
                var written = new List<string>();
                host = Resume(owner.transform, values, written, () => { });
                yield return Frames(host, 2);
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.NoticeSpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                entry.CommandHub.FinaleHub.ActiveM10Host.ActiveWorldNoticeView.AcknowledgeButton.onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.FerrySpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                trip.ActiveCard.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
                yield return Frames(host, 1);
                trip.ActiveCard.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                RpgMapPlayModeController map = trip.Map;
                RpgCampaignRoute quay = trip.Quay;
                RpgCampaignMapHud hud = quay.Hud;
                ST01JingwanTheaterVisit theater = trip.Theater;
                Assert.That(theater, Is.Not.Null);

                // The boatmen on the steps, right off the ferry.
                yield return WalkTo(host, map, () => quay.StopHere == ST01JingwanTheaterVisit.StepsStop,
                    new Vector2(10.5f, 16.5f));
                Assert.That(hud.PlaceText, Is.EqualTo(En("m10.jingwan.place.theater")));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView steps = theater.ActiveCard;
                Assert.That(steps, Is.Not.Null);
                Assert.That(steps.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.StepsBodyKey));
                CaptureCase(hud, steps, steps.Canvas, "m10-st01-theater-steps", false);
                yield return Choose(host, theater, ST01JingwanTheaterVisit.HearKey);
                Assert.That(theater.DisplacedResidentsHeard, Is.True);

                // The stage door: both scripts, then the rehearsal.
                yield return WalkTo(host, map, () => quay.StopHere == ST01JingwanTheaterVisit.BackstageStop,
                    new Vector2(7.5f, 18.6f));
                foreach (string step in new[]
                {
                    ST01JingwanTheaterVisit.OriginalKey, ST01JingwanTheaterVisit.CutKey,
                    ST01JingwanTheaterVisit.RehearsalKey
                })
                {
                    hud.InvestigateButton.onClick.Invoke();
                    yield return Frames(host, 1);
                    yield return Choose(host, theater, step);
                }
                Assert.That(theater.RehearsalObserved && theater.LiuLingPresent, Is.True);

                // Liu Ling at the stage door with the cut script.
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView argue = theater.ActiveCard;
                Assert.That(argue.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.ArgueBodyKey));
                CaptureCase(hud, argue, argue.Canvas, "m10-st01-backstage-argument", true);
                yield return Choose(host, theater, ST01JingwanTheaterVisit.DoorplatesLineKey);
                Assert.That(theater.Argued, Is.True);

                // The old warehouse at the far end, then the neighbours on the steps.
                yield return WalkTo(host, map, () => quay.StopHere == ST01JingwanTheaterVisit.WarehouseStop,
                    new Vector2(43.5f, 18.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                yield return Choose(host, theater, ST01JingwanTheaterVisit.BookKey);
                yield return WalkTo(host, map, () => quay.StopHere == ST01JingwanTheaterVisit.StepsStop,
                    new Vector2(10.5f, 16.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                yield return Choose(host, theater, ST01JingwanTheaterVisit.TicketsKey);
                Assert.That(theater.AlternateStageAndFundingPrepared, Is.True);

                // Under her portrait the boycott is offered, and only warned of.
                yield return WalkTo(host, map, () => quay.StopHere == ST01JingwanTheaterVisit.PortraitStop,
                    new Vector2(4.5f, 17.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView portrait = theater.ActiveCard;
                Press(portrait, ST01JingwanTheaterVisit.ReadAloudKey);
                Assert.That(portrait.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.ReadAloudConfirmKey));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                hud.LayoutCaseForViewportAspect(portrait, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(portrait.Canvas, "m10-st01-portrait-confirm-zh-960x540", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                yield return Choose(host, theater, ST01JingwanTheaterVisit.CloseKey);
                Assert.That(theater.PublicBoycottActuallyDeclared, Is.False);

                // Back at the stage door: show her, and choose the rewrite.
                yield return WalkTo(host, map, () => quay.StopHere == ST01JingwanTheaterVisit.BackstageStop,
                    new Vector2(7.5f, 18.6f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                Press(theater.ActiveCard, ST01JingwanTheaterVisit.DecideKey);
                yield return Frames(host, 1);
                ST01TheaterChoiceView choice = theater.ActiveChoiceView;
                Assert.That(choice, Is.Not.Null, "The stage door opens the ST-01 choice.");
                CaptureCase(hud, choice, choice.Panel.GetComponentInParent<Canvas>(), "m10-st01-theater-choice", true,
                    beforeCapture: () =>
                    {
                        FinishPagerForChoiceCapture(choice.Pager);
                        AssertChoiceControlVisibleAndFits(choice.RewriteButton, expectedInteractable: true);
                        AssertChoiceControlVisibleAndFits(choice.ContractButton, expectedInteractable: false);
                        AssertChoiceControlVisibleAndFits(choice.BoycottButton, expectedInteractable: false);
                    });
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys), "Nothing of the theater is saved yet.");
                FinishPagerForChoiceCapture(choice.Pager);
                choice.RewriteButton.onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(ST01RegionalStoryFacts.TryRead(read, out ST01RegionalOutcome outcome), Is.True);
                Assert.That(outcome.Theater, Is.EqualTo(ST01TheaterChoice.RewritePlayWithFundingRisk));
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys.Concat(new[]
                {
                    ST01RegionalStoryFacts.TheaterChoiceKey, ST01RegionalStoryFacts.TheaterConfirmedKey
                })), "The choice writes only its own two facts.");
                Assert.That(trip.IsOnQuay, Is.True, "The quay goes on after the choice.");
                Assert.That(read(M10AssemblyFacts.ConfirmedKey), Is.Zero);
                Assert.That(trip.Theater.IsSettled, Is.True);
                Assert.That(trip.HallReminderKey, Is.EqualTo(trip.Intake.YiLeiAtWindow
                    ? M10JingwanArrival.HallIntakeCourtyardOpenKey : M10JingwanArrival.HallCourtyardOpenKey),
                    "A settled theater drops out of the hall reminder; the untouched courtyard stays.");
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
            }
        }

        [UnityTest]
        public IEnumerator JingwanIntakeWindowShackAndAdoptionCapturesGameView()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return RunIntakeToAdoption();
            yield return new ExitPlayMode();
        }

        // RC-02 on foot: match the name at the bench, the window's checks,
        // the night at Shi Leng's shack, and the adoption at the desk.
        private static IEnumerator RunIntakeToAdoption()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("M10 Jingwan intake loop");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            input.Setup();
            try
            {
                InputSystem.AddDevice<Gamepad>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Dictionary<string, int> values = SeedThroughBerthTable();
                Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
                var written = new List<string>();
                host = Resume(owner.transform, values, written, () => { });
                yield return Frames(host, 2);
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.NoticeSpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                entry.CommandHub.FinaleHub.ActiveM10Host.ActiveWorldNoticeView.AcknowledgeButton.onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.FerrySpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                trip.ActiveCard.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
                yield return Frames(host, 1);
                trip.ActiveCard.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                RpgMapPlayModeController map = trip.Map;
                RpgCampaignRoute quay = trip.Quay;
                RpgCampaignMapHud hud = quay.Hud;
                RC02JingwanIntakeVisit intake = trip.Intake;

                // Yi Lei is still at the bench: no one behind the window.
                yield return WalkTo(host, map, () => quay.StopHere == RC02JingwanIntakeVisit.WindowStop,
                    new Vector2(20.5f, 18.6f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                Assert.That(intake.ActiveCard.BodyKey, Is.EqualTo(RC02JingwanIntakeVisit.WindowEmptyKey));
                yield return Choose(host, intake.ActiveCard, M10JingwanArrival.CloseKey);

                // The registry, then the name at the bench.
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.RegistryStop,
                    new Vector2(15.5f, 18.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                yield return Choose(host, trip.ActiveCard, M10JingwanArrival.CloseKey);
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.BenchStop,
                    new Vector2(26.5f, 16.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                trip.ActiveCard.Choice(M10JingwanArrival.FamilyChoice).onClick.Invoke();
                yield return Choose(host, trip.ActiveCard, M10JingwanArrival.CloseKey);
                Assert.That(intake.YiLeiAtWindow, Is.True);

                // The window: three checks, then "come back tomorrow".
                yield return WalkTo(host, map, () => quay.StopHere == RC02JingwanIntakeVisit.WindowStop,
                    new Vector2(20.5f, 18.6f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RC02ZhengYuanView window = intake.ActiveView;
                Assert.That(window, Is.Not.Null, "The window opens the RC-02 case.");
                CaptureCase(hud, window, window.Panel.GetComponentInParent<Canvas>(), "m10-rc02-intake-window", true,
                    beforeCapture: () =>
                    {
                        FinishPagerForChoiceCapture(window.Pager);
                        AssertChoiceControlVisibleAndFits(window.ToothCheckButton, expectedInteractable: true);
                        AssertChoiceControlVisibleAndFits(window.FlankQuestionButton, expectedInteractable: true);
                        AssertChoiceControlVisibleAndFits(window.HandQuestionButton, expectedInteractable: true);
                    });
                foreach (Func<RC02ZhengYuanView, Button> check in new Func<RC02ZhengYuanView, Button>[]
                    { v => v.ToothCheckButton, v => v.FlankQuestionButton, v => v.HandQuestionButton })
                {
                    window.Pager.FinishAll();
                    check(window).onClick.Invoke();
                }
                window.Pager.FinishAll();
                window.LeaveForNowButton.onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(intake.SentHome && intake.ActiveView == null, Is.True);

                // The night at the shack by the net racks.
                yield return WalkTo(host, map, () => quay.StopHere == RC02JingwanIntakeVisit.ShackStop,
                    new Vector2(42.5f, 14.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView night = intake.ActiveCard;
                Assert.That(night.BodyKey, Is.EqualTo(RC02JingwanIntakeVisit.ShackNightKey));
                CaptureCase(hud, night, night.Canvas, "m10-rc02-shack-night", false);
                yield return Choose(host, night, RC02JingwanIntakeVisit.WhoKey);
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                yield return Choose(host, intake.ActiveCard, RC02JingwanIntakeVisit.WhyKey);
                Assert.That(intake.ShiLengWillingForAdoption, Is.True);

                // The desk: adopt, and she says his name.
                yield return WalkTo(host, map, () => quay.StopHere == RC02JingwanIntakeVisit.WindowStop,
                    new Vector2(20.5f, 18.6f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RC02ZhengYuanView desk = intake.ActiveView;
                Assert.That(desk.Session.Stage, Is.EqualTo(RC02Stage.DeskDecision));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                hud.LayoutCaseForViewportAspect(desk, 16f / 9f);
                FinishPagerForChoiceCapture(desk.Pager);
                AssertChoiceControlVisibleAndFits(desk.ExposeButton, expectedInteractable: true);
                AssertChoiceControlVisibleAndFits(desk.ExceptionButton, expectedInteractable: true);
                AssertChoiceControlVisibleAndFits(desk.BeginAdoptionButton, expectedInteractable: true);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(desk.Panel.GetComponentInParent<Canvas>(),
                    "m10-rc02-desk-zh-960x540", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys), "Nothing of the case is saved yet.");
                foreach (Func<RC02ZhengYuanView, Button> step in new Func<RC02ZhengYuanView, Button>[]
                    { v => v.BeginAdoptionButton, v => v.WaitQuietlyButton, v => v.ConfirmAdoptionButton })
                {
                    desk.Pager.FinishAll();
                    step(desk).onClick.Invoke();
                }
                yield return Frames(host, 2);
                Assert.That(RC02ZhengYuanFacts.TryRead(read, out RC02ZhengYuanRecord? saved) && saved.HasValue, Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC02Resolution.AdoptAsShiLeng));
                Assert.That(written.Except(NoticeKeys).All(key => key.StartsWith("rpg.story.rc02.", StringComparison.Ordinal)),
                    Is.True, "The adoption writes only RC-02's own facts.");
                Assert.That(trip.IsOnQuay, Is.True);
                Assert.That(read(M10AssemblyFacts.ConfirmedKey), Is.Zero);

                // With RC-02 settled, the hall door names the theater and the courtyard.
                Assert.That(intake.IsSettled, Is.True);
                Assert.That(trip.HallReminderKey, Is.EqualTo(M10JingwanArrival.HallTheaterCourtyardOpenKey));
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.HallStop,
                    new Vector2(38.5f, 18.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                Assert.That(trip.ActiveCard?.BodyKey, Is.EqualTo(M10JingwanArrival.HallTheaterCourtyardOpenKey));
                Assert.That(trip.ActiveCard.Body.text, Does.Not.Contain("intake window"));
                trip.ActiveCard.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.ActiveCard, Is.Null, "The door reminds once per arrival.");
                Assert.That(host.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM10Host?.ActiveView, Is.Not.Null,
                    "The second push opens the assembly.");
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
            }
        }

        [UnityTest]
        public IEnumerator JingwanCourtyardHousewarmingCapturesGameView()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return RunCourtyardHousewarming();
            yield return new ExitPlayMode();
        }

        // ST-05 on foot: the gate of doors 17 and 18 on the house row, the
        // housewarming inside, and how it ended. Only ST-05's own facts are
        // written, and the quay goes on.
        private static IEnumerator RunCourtyardHousewarming()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("M10 Jingwan courtyard loop");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            input.Setup();
            try
            {
                InputSystem.AddDevice<Gamepad>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Dictionary<string, int> values = SeedThroughBerthTable();
                Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
                var written = new List<string>();
                host = Resume(owner.transform, values, written, () => { });
                yield return Frames(host, 2);
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.NoticeSpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                entry.CommandHub.FinaleHub.ActiveM10Host.ActiveWorldNoticeView.AcknowledgeButton.onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.FerrySpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                trip.ActiveCard.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
                yield return Frames(host, 1);
                trip.ActiveCard.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                RpgMapPlayModeController map = trip.Map;
                RpgCampaignRoute quay = trip.Quay;
                RpgCampaignMapHud hud = quay.Hud;
                ST05JingwanCourtyardVisit courtyard = trip.Courtyard;
                Assert.That(courtyard, Is.Not.Null);

                // The gate on the house row: the crowd, and a way in.
                yield return WalkTo(host, map, () => quay.StopHere == ST05JingwanCourtyardVisit.CourtyardStop,
                    new Vector2(27.5f, 18.6f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView gate = courtyard.ActiveCard;
                Assert.That(gate, Is.Not.Null, "The courtyard gate answers on the quay.");
                Assert.That(gate.BodyKey, Is.EqualTo(ST05JingwanCourtyardVisit.GateBodyKey));
                CaptureCase(hud, gate, gate.Canvas, "m10-st05-courtyard-gate", false);
                Press(gate, ST05JingwanCourtyardVisit.GoInKey);
                yield return Frames(host, 2);

                ST05TwoDoorsView story = courtyard.ActiveView;
                Assert.That(story, Is.Not.Null, "Going in opens the housewarming.");
                Assert.That(story.Session.Phase, Is.EqualTo(ST05TwoDoorsPhase.UnblockStaircase));
                CaptureCase(hud, story, story.Panel.GetComponentInParent<Canvas>(), "m10-st05-stuck-bed", true,
                    beforeCapture: () =>
                    {
                        FinishPagerForChoiceCapture(story.Pager);
                        AssertChoiceControlVisibleAndFits(story.RemoveDoorFrameButton, expectedInteractable: true);
                        AssertChoiceControlVisibleAndFits(story.ConvertToBenchesButton, expectedInteractable: true);
                        AssertChoiceControlVisibleAndFits(story.ReturnBedButton, expectedInteractable: true);
                    });
                foreach (Func<ST05TwoDoorsView, Button> step in new Func<ST05TwoDoorsView, Button>[]
                {
                    v => v.ConvertToBenchesButton, v => v.TestMarketGiftsButton,
                    v => v.ResolveCourtyardButton, v => v.HearBothPartnersButton
                })
                {
                    story.Pager.FinishAll();
                    step(story).onClick.Invoke();
                    yield return Frames(host, 1);
                }
                Assert.That(story.Session.Phase, Is.EqualTo(ST05TwoDoorsPhase.AgreeHomeAndKeys));
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys), "Nothing of the housewarming is saved yet.");
                story.Pager.FinishAll();
                story.KeepTwoDoorsButton.onClick.Invoke();
                yield return Frames(host, 1);
                Assert.That(story.Session.Phase, Is.EqualTo(ST05TwoDoorsPhase.AwaitChengOwnJobDecision));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                hud.LayoutCaseForViewportAspect(story, 16f / 9f);
                FinishPagerForChoiceCapture(story.Pager);
                AssertChoiceControlVisibleAndFits(story.ChengStayLocalButton, expectedInteractable: true);
                AssertChoiceControlVisibleAndFits(story.ChengOutsideSurveyButton, expectedInteractable: true);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(story.Panel.GetComponentInParent<Canvas>(),
                    "m10-st05-letter-zh-960x540", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                story.Pager.FinishAll();
                story.ChengOutsideSurveyButton.onClick.Invoke();
                yield return Frames(host, 2);

                // He decides himself; the stop shows how it ended.
                Assert.That(story.IsDisposed, Is.True);
                Assert.That(courtyard.IsSettled && courtyard.ChengWuAway, Is.True);
                Assert.That(ST05TwoDoorsFacts.TryRead(read, out ST05TwoDoorsOutcome? saved) && saved.HasValue, Is.True);
                Assert.That(saved.Value.Assignment, Is.EqualTo(ST05ChengAssignment.AcceptOutsideSurvey));
                Assert.That(written.Except(NoticeKeys).All(key => key.StartsWith("rpg.story.st05.", StringComparison.Ordinal)),
                    Is.True, "The housewarming writes only ST-05's own facts.");
                RpgStoryChoiceCardView ending = courtyard.ActiveCard;
                Assert.That(ending, Is.Not.Null, "How it ended stays on screen.");
                Assert.That(ending.BodyKey, Is.EqualTo(ST05JingwanCourtyardVisit.EndingLeavesKey));
                CaptureCase(hud, ending, ending.Canvas, "m10-st05-ending", false);
                yield return Choose(host, ending, ST05JingwanCourtyardVisit.CloseKey);
                Assert.That(trip.IsOnQuay, Is.True, "The quay goes on after the housewarming.");
                Assert.That(read(M10AssemblyFacts.ConfirmedKey), Is.Zero);

                // Back at the gate, the yard only says how it is now.
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                Assert.That(courtyard.ActiveCard?.BodyKey, Is.EqualTo(ST05JingwanCourtyardVisit.LeftKey));
                yield return Choose(host, courtyard.ActiveCard, ST05JingwanCourtyardVisit.CloseKey);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
            }
        }

        // Press a choice on an open card, then Go On back to the quay.
        private static IEnumerator Choose(M06MineCampSceneHost host, RpgStoryChoiceCardView card, string key)
        {
            Press(card, key);
            yield return Frames(host, 1);
            if (!card.IsDisposed && card.ChoiceCount == 1 &&
                card.Choice(0).GetComponentInChildren<Text>().text == En(M10JingwanArrival.CloseKey))
                card.Choice(0).onClick.Invoke();
            yield return Frames(host, 2);
            Assert.That(card.IsDisposed, Is.True, key);
        }

        private static void Press(RpgStoryChoiceCardView card, string key)
        {
            Assert.That(card, Is.Not.Null, key);
            for (int i = 0; i < card.ChoiceCount; i++)
                if (card.Choice(i).GetComponentInChildren<Text>().text == En(key))
                {
                    card.Choice(i).onClick.Invoke();
                    return;
                }
            Assert.Fail("No choice " + key + " on the card.");
        }

        // Press a choice on the open theater card, then Go On back to the quay.
        private static IEnumerator Choose(M06MineCampSceneHost host, ST01JingwanTheaterVisit theater, string key)
        {
            Press(theater.ActiveCard, key);
            yield return Frames(host, 1);
            if (theater.ActiveCard != null)
                Press(theater.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
            yield return Frames(host, 2);
            Assert.That(theater.ActiveCard, Is.Null);
        }

        private static void CaptureCase(RpgCampaignMapHud hud, IRpgCampaignStopView view, Canvas canvas,
            string stage, bool portraitToo, Action beforeCapture = null)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    var sizes = portraitToo
                        ? new[] { new Vector2Int(960, 540), new Vector2Int(320, 800) }
                        : new[] { new Vector2Int(960, 540) };
                    foreach (Vector2Int size in sizes)
                    {
                        hud.LayoutCaseForViewportAspect(view, (float)size.x / size.y);
                        beforeCapture?.Invoke();
                        hud.WorldCamera.Render();
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            $"{stage}-{suffix}-{size.x}x{size.y}", size.x, size.y);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        private static void CaptureShortBench(RpgCampaignMapHud hud, RpgStoryChoiceCardView bench,
            string bodyKey, string stage)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    hud.LayoutCaseForViewportAspect(bench, 320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(bench.BodyKey, Is.EqualTo(bodyKey));
                    Assert.That(bench.Body.text.Replace("\n", ""), Is.EqualTo(
                        string.Concat(bodyKey.Split(RpgStoryChoiceCardView.BodyKeySeparator)
                            .Select(key => RpgUiLocalization.Get(key))).Replace("\n", "")),
                        "Wrapping must not suppress any of the selected passage.");
                    float pixelsPerUnit = 320f / RpgUiTheme.LogicalCanvasSize(320f / 568f).x;
                    float previousBottom = float.PositiveInfinity;
                    foreach (int index in new[] { 0, 1, 2 })
                    {
                        Button choice = bench.Choice(index);
                        AssertChoiceControlVisibleAndFits(choice, expectedInteractable: true);
                        var rect = (RectTransform)choice.transform;
                        Assert.That(rect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                            $"{choice.name} has a 44-pixel portrait target.");
                        float top = rect.anchoredPosition.y + rect.rect.height * 0.5f;
                        Assert.That(top, Is.LessThan(previousBottom), "Choice targets must not overlap.");
                        previousBottom = rect.anchoredPosition.y - rect.rect.height * 0.5f;
                    }
                    Assert.That(bench.Body.preferredHeight,
                        Is.LessThanOrEqualTo(bench.Body.rectTransform.rect.height + 0.1f),
                        "At 320 x 568 none of the three-record or retry text may be clipped.");
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    hud.WorldCamera.Render();
                    RpgFrameCapture.CaptureOverlayCanvasAt(bench.Canvas,
                        $"m10-yilei-bench-{stage}-{suffix}-320x568", 320, 568);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                hud.LayoutCaseForViewportAspect(bench, 320f / 800f);
            }
        }

        private static void FinishPagerForChoiceCapture(RpgDialoguePager pager)
        {
            Assert.That(pager, Is.Not.Null);
            pager.FinishAll();
            pager.RevealPage();
            Assert.That(pager.IsReading, Is.False);
            Assert.That(pager.HasMorePages, Is.False);
            if (pager.NextButton != null)
                Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.False);
        }

        private static void AssertChoiceControlVisibleAndFits(Button button, bool expectedInteractable)
        {
            Assert.That(button, Is.Not.Null);
            Assert.That(button.gameObject.activeInHierarchy, Is.True, button.name);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f), button.name);
                Assert.That(group.interactable, Is.True, button.name);
                Assert.That(group.blocksRaycasts, Is.True, button.name);
            }
            Assert.That(button.IsInteractable(), Is.EqualTo(expectedInteractable), button.name);

            Canvas.ForceUpdateCanvases();
            Text label = button.GetComponentInChildren<Text>(true);
            Assert.That(label, Is.Not.Null, button.name);
            Assert.That(label.text, Is.Not.Empty, button.name);
            Vector2 extent = label.rectTransform.rect.size;
            Assert.That(extent.x, Is.GreaterThan(0f), button.name);
            Assert.That(extent.y, Is.GreaterThan(0f), button.name);
            var actual = new TextGenerator();
            TextGenerationSettings actualSettings = label.GetGenerationSettings(extent);
            Assert.That(actual.Populate(RpgCjkText.DrawnTextOf(label), actualSettings), Is.True, button.name);
            Assert.That(actual.characterCountVisible, Is.GreaterThan(0), button.name);
            TextGenerationSettings unclippedSettings = label.GetGenerationSettings(extent);
            unclippedSettings.resizeTextForBestFit = false;
            unclippedSettings.fontSize = label.resizeTextForBestFit &&
                actual.fontSizeUsedForBestFit > 0 && unclippedSettings.scaleFactor > 0f
                ? Mathf.RoundToInt(actual.fontSizeUsedForBestFit / unclippedSettings.scaleFactor)
                : label.fontSize;
            unclippedSettings.verticalOverflow = VerticalWrapMode.Overflow;
            var unclipped = new TextGenerator();
            Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), unclippedSettings), Is.True, button.name);
            Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                button.name + " label must fit its actual bounds.");
        }

        // Drive the scene host as ReturnOpeningContinuation.Update does.
        private static IEnumerator Frames(M06MineCampSceneHost host, int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
                if (host != null && !host.IsDisposed)
                    host.Tick(Time.unscaledDeltaTime);
            }
        }

        // Walk the quay's real tiles toward a point: along the cobbled lane
        // (y 14.5) first, then across, until done or the walk stalls.
        private static IEnumerator WalkTo(M06MineCampSceneHost host, RpgMapPlayModeController map,
            Func<bool> done, Vector2 target)
        {
            const float dt = 1f / 30f;
            RpgCampaignRoute route = map.CampaignRoute;
            for (int leg = 0; leg < 3 && !done(); leg++)
            {
                for (int i = 0; i < 600 && !done(); i++)
                {
                    Vector2 at = route.Position;
                    Vector2 goal = leg == 0 ? new Vector2(at.x, 14.5f)
                        : leg == 1 ? new Vector2(target.x, 14.5f) : target;
                    Vector2 delta = goal - at;
                    if (delta.magnitude < 0.2f)
                        break;
                    map.ProcessInputFrame(new RpgMapInputFrame { Move = delta.normalized }, dt);
                }
                yield return Frames(host, 1);
            }
            Assert.That(done(), Is.True, $"Walking toward {target} stopped at {route.Position}.");
        }

        private static void CaptureMatchedQuayGoal(M06MineCampSceneHost host, RpgCampaignMapHud hud)
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    host.Tick(0.016f);
                    Assert.That(hud.DirectionText, Is.EqualTo(
                        RpgUiLocalization.Get(M10JingwanArrival.HallErrandsGoalKey, language)));
                    string locale = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(320, 568) })
                    {
                        hud.LayoutForViewportAspect((float)size.x / size.y);
                        Canvas.ForceUpdateCanvases();
                        hud.WorldCamera.Render();
                        RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas,
                            $"m10-jingwan-quay-matched-errands-{locale}-{size.x}x{size.y}", size.x, size.y);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                hud.LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                Canvas.ForceUpdateCanvases();
                host.Tick(0.016f);
            }
        }

        private static void CaptureHud(RpgCampaignMapHud hud, string stage)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(320, 800) })
                    {
                        hud.LayoutForViewportAspect((float)size.x / size.y);
                        hud.WorldCamera.Render();
                        RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas,
                            $"{stage}-{suffix}-{size.x}x{size.y}", size.x, size.y);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        private static void CaptureFrames(RpgStageWorld world, Canvas canvas, string stage, Action<float> layout)
        {
            Assert.That(world, Is.Not.Null, stage);
            Assert.That(canvas, Is.Not.Null, stage);
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureWorldWithCanvas(world, canvas, stage + "-" + suffix + "-16x9", 960, 540,
                        (width, height) => layout?.Invoke((float)width / height));
                    RpgFrameCapture.CaptureWorldWithCanvas(world, canvas, stage + "-" + suffix + "-portrait",
                        PortraitWidth, PortraitHeight, (width, height) => layout?.Invoke((float)width / height));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                layout?.Invoke((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
