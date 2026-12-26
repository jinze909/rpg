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
    /// The M08 night town (M08LinchaoNightTown) between the workshop and the
    /// first world notice: the walk starts on the quay with Shen Li on the
    /// steps; turning in while the dock truth can still open stops at the
    /// gate (decided by the saved facts and Shen Li on the quay, never by the
    /// player's distance from her); turning in afterwards breaks the day; the
    /// notice board opens the notice only by day; after the notice the day
    /// goes on with Qi Que at her warehouse door (the M09 berth table,
    /// M09BerthTableInputsTests). Daybreak and Shen Li's presence are
    /// in-memory scene events of one town and one arrival; the walk writes
    /// no save key, never opens the ledger or leaves on its own, and pauses
    /// like any other scene.
    /// </summary>
    public sealed class M08LinchaoNightTownTests
    {
        // RpgStageWalk.LaneY: the walker's stage y is relative to this lane.
        private const float WalkLaneY = 12f;

        private static readonly Type PauseType = typeof(RpgDialogueLog).Assembly.GetType(
            "Rpg.Runtime.RpgStoryPauseView", throwOnError: true);
        private static readonly FieldInfo OpenedFrameField = PauseType.GetField(
            "openedFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ConfirmFrameField = PauseType.GetField(
            "confirmFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo HostPauseField = typeof(M06MineCampSceneHost).GetField(
            "pause", BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject root;
        private RpgSceneTransitionCurtainDirector curtainDirector;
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
            root = new GameObject("M08 night town test root");
        }

        [TearDown]
        public void TearDown()
        {
            M08LinchaoNightTown.CurtainSource = M08LinchaoNightTown.DefaultCurtainSource;
            if (curtainDirector != null)
                curtainDirector.CleanupVisuals();
            curtainDirector = null;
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

        internal static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        /// <summary>A save whose voyage home closed its roster (M07 done), optionally with the M08 deposit paid.</summary>
        // SCENE_SCRIPT_M08 一·小院饭桌: once the workshop is paid the courtyard
        // supper opens before night falls; read it, answer Xiaoqi, finish it.
        internal static void EatCourtyardDinner(M06MineCampSceneHost host,
            M08XiaoqiNameAdvice answer = M08XiaoqiNameAdvice.OfferedSomeNames)
        {
            host.Tick(0.016f);
            M08CourtyardDinnerView dinner = host.ActiveCourtyardDinner;
            Assert.That(dinner, Is.Not.Null, "The courtyard supper comes before night falls.");
            Assert.That(host.ActiveNightTown.Phase, Is.EqualTo(M08NightTownPhase.Backdrop),
                "Night waits for the supper.");
            dinner.Pager.FinishAll();
            (answer == M08XiaoqiNameAdvice.NoRush ? dinner.NoRushButton : dinner.OfferNamesButton).onClick.Invoke();
            Assert.That(dinner.Answer, Is.EqualTo(answer));
            dinner.Pager.FinishAll();
            dinner.FinishButton.onClick.Invoke();
            Assert.That(host.ActiveCourtyardDinner, Is.Null);
        }

        internal static Dictionary<string, int> SeedAfterVoyage(bool payDeposit,
            M07LiangChoice liang = M07LiangChoice.StayOnIsland)
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ReturnStoryResumeTests.SeedVerifiedM06(read, write, M06RescuePlan.OfficialHandover);
            Assert.That(M07ExtractionFacts.TryRecord(ReturnStoryResumeTests.RecordFor(
                M06RescuePlan.OfficialHandover, liang, false, 120), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
            if (payDeposit)
                PayWorkshopDeposit(read, write);
            return values;
        }

        internal static void PayWorkshopDeposit(Func<string, int> read, Action<string, int> write)
        {
            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
        }

        internal static void CompleteM08Winch(M08FirstWinchOrderView view)
        {
            view.PrimaryButton.onClick.Invoke();
            view.SecondaryButton.onClick.Invoke();
            view.PrimaryButton.onClick.Invoke();
            view.SecondaryButton.onClick.Invoke();
            view.PrimaryButton.onClick.Invoke();
            Assert.That(view.Session.IsCompleted, Is.True);
        }

        private static M06MineCampSceneHost Resume(GameObject owner, Dictionary<string, int> values,
            List<string> written, Action onExit)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) =>
            {
                written.Add(k);
                values[k] = v;
            };
            Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
            Assert.That(M06MineCampSceneHost.TryCreateResume(owner.transform,
                ReturnStoryResumePoint.CampaignEntry, read, write, onExit, out M06MineCampSceneHost host), Is.True);
            return host;
        }

        private static string En(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.English);

        private static Vector2Int Marker(RpgStageMap map, string name)
        {
            Assert.That(map.TryGetMarker(name, out Vector2Int cell), Is.True, name);
            return cell;
        }

        // Weeks after the memorial day the festival is over: by day only the
        // stall-keepers and a few passers-by are out, never the full crowd.
        private static void AssertOrdinaryDay(LinchaoSquareWorld world)
        {
            Assert.That(world.FestivalOver, Is.True, "M08 is an ordinary day, not the memorial festival.");
            Assert.That(world.VisibleTownspersonCount, Is.EqualTo(world.OrdinaryDayTownspersonCount));
            Assert.That(world.VisibleTownspersonCount, Is.GreaterThan(0).And.LessThan(world.TownspersonCount));
        }

        private static Vector2Int WalkerCell(M08LinchaoNightTown town)
        {
            Vector2 feet = town.World.Map.StageToWorld(
                new Vector2(town.Walk.WalkerPosition.x, WalkLaneY + town.Walk.WalkerPosition.y));
            return new Vector2Int(Mathf.FloorToInt(feet.x), Mathf.FloorToInt(feet.y));
        }

        private static void BackdatePauseFrames(M06MineCampSceneHost sceneHost)
        {
            object pause = HostPauseField.GetValue(sceneHost);
            Assert.That(pause, Is.Not.Null);
            OpenedFrameField.SetValue(pause, Time.frameCount - 2);
            ConfirmFrameField.SetValue(pause, Time.frameCount - 2);
        }

        private static Button PauseButton(GameObject owner, string name) =>
            owner.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "Story pause canvas")
                .GetComponentsInChildren<Button>(true)
                .Single(b => b.name == name);

        // ------------------------------------------------------------ tests

        [Test]
        public void NightTownStartsOnTheQuayWithShenLiOnTheStepsOnEveryRoute()
        {
            foreach (M07LiangChoice liang in new[]
                     {
                         M07LiangChoice.StayOnIsland, M07LiangChoice.PersuadedToLeave, M07LiangChoice.ForcedToBoard
                     })
            {
                Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true, liang);
                var written = new List<string>();
                var owner = new GameObject("Night town route " + liang);
                owner.transform.SetParent(root.transform, false);
                M06MineCampSceneHost host = null;
                try
                {
                    int exits = 0;
                    host = Resume(owner, values, written, () => exits++);
                    M08LinchaoNightTown town = host.ActiveNightTown;
                    Assert.That(town, Is.Not.Null, liang.ToString());
                    Assert.That(town.IsWalking, Is.True);
                    Assert.That(town.World, Is.Not.Null);
                    Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                    Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True, "The player walks.");
                    Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None),
                        "No campaign panel opens over the walk.");

                    RpgStageMap map = town.World.Map;
                    Vector2Int steps = Marker(map, M08LinchaoNightTown.QuayStepsMarker);
                    Assert.That(steps, Is.EqualTo(new Vector2Int(42, 12)));
                    Assert.That(town.ShenLiOnQuay, Is.True, liang + ": Shen Li waits on the steps.");
                    Assert.That(town.World.IsOccupied(steps), Is.True);
                    Assert.That(WalkerCell(town), Is.EqualTo(steps + M08LinchaoNightTown.SpawnOffset),
                        "The player starts on the quay.");
                    Assert.That(map.GroundCode(WalkerCell(town).x, WalkerCell(town).y), Is.EqualTo('q'));
                    Assert.That(town.Walk.SpotInReach, Is.Null, "Nothing is in reach at the start.");
                    Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.QuayStepsSpot), Is.True);
                    Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.RestSpot), Is.True);
                    Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.NoticeBoardSpot), Is.False);
                    // The goal points home; no marker sends the player to the quay.
                    Assert.That(town.GoalKey, Is.EqualTo(M08LinchaoNightTown.NightGoalKey));
                    Assert.That(town.Walk.ObjectiveText, Is.EqualTo(En(M08LinchaoNightTown.NightGoalKey)));
                    Assert.That(town.Walk.ObjectiveText, Does.Not.Contain("quay"));
                    Assert.That(written, Is.Empty);
                    Assert.That(exits, Is.Zero);
                }
                finally
                {
                    host?.Dispose();
                    UnityEngine.Object.DestroyImmediate(owner);
                }
            }
        }

        [Test]
        public void LosingOnlyTheTownWorldWhileWalkingReleasesTheTown()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root, values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.IsWalking, Is.True);

                // Only the world goes; the walk component stays alive.
                town.World.Dispose();
                Assert.That(town.Walk, Is.Not.Null);
                Assert.That(town.IsDisposed, Is.True, "A town without its world is gone.");
                Assert.That(town.IsWalking, Is.False);

                host.Tick(0.016f);
                Assert.That(host.ActiveNightTown, Is.Null,
                    "The host releases the lost town instead of waiting on it every frame.");
                Assert.That(exits, Is.Zero);

                // Without the town the ledger opens and its Departure rests
                // until dawn: the fallback that ends the night without the town.
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                ReturnStoryLedgerView ledger = entry.CommandHub.LedgerHost.ActiveView;
                Assert.That(ledger, Is.Not.Null);
                Assert.That(ledger.DepartureButton, Is.Not.Null, "The ledger offers to rest until dawn.");
                Assert.That(entry.MidgameHub.EvaluateNextRequiredStage(),
                    Is.EqualTo(ReturnMidgameStage.M08FirstWorldNotice));
                Assert.That(entry.DawnNotice, Is.Null);
                Assert.That(written, Is.Empty);

                ledger.DepartureButton.onClick.Invoke();
                M08FirstWorldNoticeView dawn = entry.DawnNotice;
                Assert.That(dawn, Is.Not.Null, "Departure at night rests until dawn and shows the notice.");
                Assert.That(entry.ActiveMap, Is.Null, "No journey starts before the notice is read.");
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.MidgameFlow));
                Assert.That(read(M08FirstWorldNoticeFacts.ConfirmedKey), Is.Zero, "Dawn alone writes nothing.");
                Assert.That(entry.CommandHub.RosterHub.IsCaseAvailable(ReturnRosterCaseId.RC01ChenYan), Is.False);
                Assert.That(written, Is.Empty);

                dawn.AcknowledgeButton.onClick.Invoke();
                Assert.That(entry.DawnNotice, Is.Null);
                Assert.That(dawn.IsDisposed, Is.True);
                Assert.That(M08FirstWorldNoticeFacts.TryRead(read, out bool noticeRead) && noticeRead, Is.True);
                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                    {
                        M08FirstWorldNoticeFacts.ShenDivisionKey, M08FirstWorldNoticeFacts.ConfirmedKey
                    }),
                    "Only the notice and Shen Li's division, written with it, are recorded.");
                Assert.That(entry.MidgameHub.EvaluateNextRequiredStage(),
                    Is.EqualTo(ReturnMidgameStage.M09BerthTable));
                Assert.That(entry.CommandHub.RosterHub.IsCaseAvailable(ReturnRosterCaseId.RC01ChenYan), Is.True);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger),
                    "Reading the notice returns to the same ledger.");
                Assert.That(entry.CommandHub.LedgerHost.ActiveView, Is.SameAs(ledger));
                Assert.That(ledger.DepartureButton, Is.Not.Null);

                // By day the same Departure button leaves for the campaign map.
                ledger.DepartureButton.onClick.Invoke();
                RpgMapPlayModeController map = entry.ActiveMap;
                Assert.That(map, Is.Not.Null);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.CampaignMap));
                Assert.That(exits, Is.Zero);

                host.Dispose();
                Assert.That(entry.ActiveMap, Is.Null);
                Assert.That(map == null, Is.True, "Disposing the scene closes the map.");
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void LosingTheTownBehindItsNoticeFallsBackToTheLedger()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            Action<string, int> seed = (k, v) => values[k] = v;
            // The dock truth was answered earlier; the night can end.
            Assert.That(M08DockTruthFacts.TryRecord(M08DockTruthResponse.AdmitSharedFear, true, read, seed), Is.True);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root, values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.RestSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                town.ActiveCard.ContinueButton.onClick.Invoke();
                Assert.That(town.RealDaybreakObserved, Is.True);
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.NoticeBoardSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                M08FirstWorldNoticeView notice = entry.MidgameHub.ActiveFirstNoticeHost.ActiveView;
                Assert.That(notice, Is.Not.Null, "The board opens the notice over the town.");

                // The town goes away behind its own notice: the notice reads
                // daybreak from that town and could never be confirmed.
                town.World.Dispose();
                Assert.That(town.IsDisposed, Is.True);
                host.Tick(0.016f);
                Assert.That(host.ActiveNightTown, Is.Null);
                Assert.That(notice.IsDisposed, Is.True, "The town's notice closes with the town.");
                Assert.That(entry.MidgameHub.HasActiveHost, Is.False);
                Assert.That(read(M08FirstWorldNoticeFacts.ConfirmedKey), Is.Zero, "Closing it writes nothing.");
                Assert.That(written, Is.Empty);
                Assert.That(exits, Is.Zero);

                // The ledger takes over and its Departure rests until dawn.
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                ReturnStoryLedgerView ledger = entry.CommandHub.LedgerHost.ActiveView;
                Assert.That(ledger, Is.Not.Null);
                Assert.That(ledger.DepartureButton, Is.Not.Null);
                Assert.That(entry.MidgameHub.EvaluateNextRequiredStage(),
                    Is.EqualTo(ReturnMidgameStage.M08FirstWorldNotice));
                ledger.DepartureButton.onClick.Invoke();
                Assert.That(entry.DawnNotice, Is.Not.Null, "The player is not stuck: the ledger ends the night.");
                entry.DawnNotice.AcknowledgeButton.onClick.Invoke();
                Assert.That(M08FirstWorldNoticeFacts.TryRead(read, out bool noticeRead) && noticeRead, Is.True);
                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                {
                    M08FirstWorldNoticeFacts.ShenDivisionKey, M08FirstWorldNoticeFacts.ConfirmedKey
                }));
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void LosingTheTownBehindItsDockTruthFallsBackToTheLedger()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root, values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.QuayStepsSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                M08DockTruthView dock = entry.MidgameHub.ActiveDockTruthHost.ActiveView;
                Assert.That(dock, Is.Not.Null);

                // Shen Li on the quay is a fact of the lost town: the dock
                // truth could never be answered, so it closes with the town.
                town.World.Dispose();
                host.Tick(0.016f);
                Assert.That(host.ActiveNightTown, Is.Null);
                Assert.That(dock.IsDisposed, Is.True);
                Assert.That(entry.MidgameHub.HasActiveHost, Is.False);
                Assert.That(read(M08DockTruthFacts.ConfirmedKey), Is.Zero);
                Assert.That(read(M08DockTruthFacts.ShenRelationResponseKey), Is.Zero);
                Assert.That(written, Is.Empty, "Closing the dock truth writes nothing.");
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                Assert.That(entry.CommandHub.LedgerHost.ActiveView.DepartureButton, Is.Not.Null);
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void RestBeforeTheDockTruthStopsAtTheGateWhereverThePlayerStands()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            var saved = new Dictionary<string, int>(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root, values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                ReturnMidgameFlowHost midgame = host.ActiveCampaignEntry.MidgameHub;

                // F1: the gate is decided by the saved facts and Shen Li on
                // the quay. The player is at the far end of town from her.
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.RestSpot), Is.True);
                Assert.That(town.Walk.SpotInReach, Is.EqualTo(M08LinchaoNightTown.RestSpot));
                Vector2Int steps = Marker(town.World.Map, M08LinchaoNightTown.QuayStepsMarker);
                Assert.That((WalkerCell(town) - steps).magnitude, Is.GreaterThan(20f));
                Assert.That(midgame.CanOpenOptionalDockTruth(), Is.True,
                    "The dock truth stays open while the player is far from the quay.");
                Assert.That(town.Walk.ObjectiveText, Does.StartWith("Aunt Jiang's gate."));

                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Card));
                M08NightTownCardView card = town.ActiveCard;
                Assert.That(card, Is.Not.Null);
                Assert.That(card.BodyKey, Is.EqualTo(M08LinchaoNightTown.RefusalBodyKey));
                Assert.That(card.Body.text, Is.EqualTo(
                    "You reach the gate and stop. Shen Li is still sitting alone on the quay steps. " +
                    "When you packed up, she said: \"Come and sit on the quay with me a while.\""));
                Assert.That(card.Heading.gameObject.activeSelf, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(card.Body.text, Is.EqualTo(
                    "你走到院门口，又停下了。沈砾还一个人坐在码头的石阶上。收工的时候她说过：“陪我去码头坐会儿。”"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night), "Time does not move on.");
                Assert.That(town.RealDaybreakObserved, Is.False);

                // F2: the card is play, not an empty screen.
                for (int i = 0; i < 3; i++)
                    host.Tick(0.016f);
                Assert.That(town.ActiveCard, Is.SameAs(card));
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                Assert.That(exits, Is.Zero);

                card.ContinueButton.onClick.Invoke();
                Assert.That(card.IsDisposed, Is.True);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                Assert.That(town.IsDay, Is.False);
                Assert.That(town.RefusalShown, Is.True);
                Assert.That(town.GoalKey, Is.EqualTo(M08LinchaoNightTown.QuayGoalKey));
                Assert.That(town.Walk.PlaceAtCell(steps + M08LinchaoNightTown.SpawnOffset), Is.True);
                Assert.That(town.Walk.ObjectiveText, Is.EqualTo("Shen Li is still sitting on the quay steps."));

                // Turning in again stops at the gate again.
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.RestSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(town.ActiveCard.BodyKey, Is.EqualTo(M08LinchaoNightTown.RefusalBodyKey));
                town.ActiveCard.ContinueButton.onClick.Invoke();

                Assert.That(written, Is.Empty, "The gate writes no save key.");
                Assert.That(values, Is.EquivalentTo(saved));
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void SilenceOnTheStepsThenRestBreaksTheDayAndOnlyTheBoardOpensTheNotice()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root, values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;

                // The quay steps open the existing dock truth, unchanged.
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.QuayStepsSpot), Is.True);
                Assert.That(town.Walk.SpotInReach, Is.EqualTo(M08LinchaoNightTown.QuayStepsSpot));
                Assert.That(town.Walk.ObjectiveText, Does.StartWith("The quay steps."));
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Scene));
                Assert.That(town.Walk.IsHolding, Is.True);
                Assert.That(town.World.HostsScene, Is.True);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.MidgameFlow));
                M08DockTruthView dock = entry.MidgameHub.ActiveDockTruthHost.ActiveView;
                Assert.That(dock, Is.Not.Null);
                host.Tick(0.016f);
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Scene));

                dock.HearButton.onClick.Invoke();
                dock.SecondResponseButton.onClick.Invoke();
                dock.FinishButton.onClick.Invoke();
                Assert.That(M08DockTruthFacts.TryRead(read, out M08DockTruthResponse? reply), Is.True);
                Assert.That(reply, Is.EqualTo(M08DockTruthResponse.StaySilent), "Silence is a valid answer.");
                Assert.That(entry.HasAnyActivePanel, Is.False);

                host.Tick(0.016f);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.ShenLiOnQuay, Is.False, "She gets up and heads back too.");
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.QuayStepsSpot), Is.False);
                Assert.That(entry.MidgameHub.CanOpenOptionalDockTruth(), Is.False);
                Assert.That(town.GoalKey, Is.EqualTo(M08LinchaoNightTown.NightGoalKey));
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                int writesAfterTruth = written.Count;

                // Turning in now: the rest card, then daybreak.
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.RestSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                M08NightTownCardView card = town.ActiveCard;
                Assert.That(card.BodyKey, Is.EqualTo(M08LinchaoNightTown.RestBodyKey));
                Assert.That(card.HeadingKey, Is.EqualTo(M08LinchaoNightTown.RestTitleKey));
                Assert.That(card.Heading.text, Is.EqualTo("Aunt Jiang's · Daybreak"));
                Assert.That(card.Body.text, Is.EqualTo(
                    "The yard lamp goes out. You lie down to the sound of the tide and sleep until it is light."));
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                Assert.That(town.RealDaybreakObserved, Is.False, "Not before the player has slept.");
                card.ContinueButton.onClick.Invoke();

                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(town.RealDaybreakObserved, Is.True);
                Assert.That(town.GoalKey, Is.EqualTo(M08LinchaoNightTown.BoardGoalKey));
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.RestSpot), Is.False);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.NoticeBoardSpot), Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.QiQueSpot), Is.False, "Nothing at Qi Que's before the notice.");
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.LedgerSpot), Is.False);
                Assert.That(town.IsAfterNotice, Is.False);
                Assert.That(town.AtSecondBatchTable, Is.False);
                foreach (string boatman in M08LinchaoNightTown.BoatmanKeys)
                    Assert.That(town.World.HasResidentAt(boatman), Is.True, boatman);
                // Daybreak brings back an ordinary working morning, not the festival.
                AssertOrdinaryDay(town.World);
                Vector2Int board = Marker(town.World.Map, M08LinchaoNightTown.NoticeBoardMarker);
                Assert.That(town.World.IsOccupied(board), Is.False, "The board front stays open.");
                Assert.That(town.Walk.PlaceAtCell(board + new Vector2Int(0, -2)), Is.True);
                Assert.That(town.Walk.ObjectiveText, Is.EqualTo(
                    "Morning. A few boatmen are crowded round the quay notice board, reading out a fresh notice."));
                for (int i = 0; i < 3; i++)
                    host.Tick(0.016f);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None),
                    "Daylight alone opens nothing.");
                Assert.That(written.Count, Is.EqualTo(writesAfterTruth), "Rest and daybreak write nothing.");

                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.NoticeBoardSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Scene));
                M08FirstWorldNoticeView notice = entry.MidgameHub.ActiveFirstNoticeHost.ActiveView;
                Assert.That(notice, Is.Not.Null);
                Assert.That(notice.ShowsShenLine, Is.True, "Shen Li goes on with the player this run.");
                notice.AcknowledgeButton.onClick.Invoke();
                Assert.That(M08FirstWorldNoticeFacts.TryRead(read, out bool noticeRead) && noticeRead, Is.True);
                Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division) &&
                    division == M08ShenDivision.ContinueTogether, Is.True);

                // The day goes on in the same town: Qi Que waits at her
                // warehouse door with the M09 berth table; no ledger yet.
                host.Tick(0.016f);
                Assert.That(host.ActiveNightTown, Is.SameAs(town));
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.IsAfterNotice, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(town.World.HasResidentAt(M08LinchaoNightTown.QiQueKey), Is.True);
                AssertOrdinaryDay(town.World);
                Assert.That(town.GoalKey, Is.EqualTo(M08LinchaoNightTown.QiQueGoalKey));
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.NoticeBoardSpot), Is.False);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.QiQueSpot), Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.LedgerSpot), Is.True);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                Assert.That(town.AtSecondBatchTable, Is.False);
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.QiQueSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(town.AtSecondBatchTable, Is.True);
                M09BerthTableView table = entry.MidgameHub.ActiveBerthTableHost?.ActiveView;
                Assert.That(table, Is.Not.Null, "Qi Que's door opens the berth table.");
                Assert.That(table.Session.BaseBerths, Is.EqualTo(M09BerthTableFacts.DefaultBaseBerths));
                Assert.That(table.Session.PendingNames, Is.EqualTo(M09WaitingList.AuthoredBaseRows));
                Assert.That(table.Session.ShenLiPresent, Is.True);
                Assert.That(exits, Is.Zero);

                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                {
                    M08DockTruthFacts.ConfirmedKey, M08DockTruthFacts.ShenRelationResponseKey,
                    M08FirstWorldNoticeFacts.ShenDivisionKey, M08FirstWorldNoticeFacts.ConfirmedKey,
                    M09SecondWorldNoticeFacts.ConfirmedArrivalKey
                }), "Only the dock-truth facts, Shen Li's division, and the first-visit M09 notice are written.");
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void DaybreakBelongsToThisTownAndThisArrival()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            // The dock truth was answered earlier; the night can end.
            Assert.That(M08DockTruthFacts.TryRecord(M08DockTruthResponse.AdmitSharedFear, true, read, write), Is.True);
            var written = new List<string>();
            M06MineCampSceneHost host = Resume(root, values, written, () => { });
            M06MineCampSceneHost again = null;
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town.ShenLiOnQuay, Is.False, "She is not waiting once she has had her say.");
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.QuayStepsSpot), Is.False);
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.RestSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(town.ActiveCard.BodyKey, Is.EqualTo(M08LinchaoNightTown.RestBodyKey));
                town.ActiveCard.ContinueButton.onClick.Invoke();
                Assert.That(town.RealDaybreakObserved, Is.True);

                // Another arrival (a new voyage) never sees this morning.
                int arrival = read(M05LandingFacts.ArrivalSequenceKey);
                values[M05LandingFacts.ArrivalSequenceKey] = arrival + 1;
                Assert.That(town.RealDaybreakObserved, Is.False);
                values[M05LandingFacts.ArrivalSequenceKey] = arrival;
                Assert.That(town.RealDaybreakObserved, Is.True);

                // A new town (title Continue) starts at night again.
                host.Dispose();
                Assert.That(town.IsDisposed, Is.True);
                Assert.That(town.RealDaybreakObserved, Is.False);
                again = Resume(root, values, written, () => { });
                M08LinchaoNightTown next = again.ActiveNightTown;
                Assert.That(next, Is.Not.Null);
                Assert.That(next.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                Assert.That(next.RealDaybreakObserved, Is.False);
                Assert.That(again.ActiveCampaignEntry.TryOpenNextMainStoryStage(), Is.False,
                    "The notice needs this town's own daybreak.");
                Assert.That(written, Is.Empty, "Daybreak is never saved.");
            }
            finally
            {
                host.Dispose();
                again?.Dispose();
            }
        }

        [Test]
        public void NoticeBoardStaysClosedAtNight()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            var written = new List<string>();
            M06MineCampSceneHost host = Resume(root, values, written, () => { });
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                Vector2Int board = Marker(town.World.Map, M08LinchaoNightTown.NoticeBoardMarker);
                Assert.That(town.Walk.PlaceAtCell(board), Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.NoticeBoardSpot), Is.False);
                Assert.That(town.Walk.SpotInReach, Is.Null);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.False);
                Assert.That(town.Walk.ObjectiveText, Is.EqualTo(En(M08LinchaoNightTown.NightGoalKey)));
                Assert.That(host.ActiveCampaignEntry.TryOpenNextMainStoryStage(), Is.False);
                Assert.That(host.ActiveCampaignEntry.MidgameHub.ActiveFirstNoticeHost?.ActiveView, Is.Null);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(written, Is.Empty);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void ATornDockTruthSaveLetsThePlayerTurnIn()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            // The reply was written but its confirmation was not.
            values[M08DockTruthFacts.ShenRelationResponseKey] = (int)M08DockTruthResponse.StaySilent;
            var written = new List<string>();
            M06MineCampSceneHost host = Resume(root, values, written, () => { });
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.ShenLiOnQuay, Is.False);
                Assert.That(host.ActiveCampaignEntry.MidgameHub.CanOpenOptionalDockTruth(), Is.False);
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.RestSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(town.ActiveCard.BodyKey, Is.EqualTo(M08LinchaoNightTown.RestBodyKey));
                town.ActiveCard.ContinueButton.onClick.Invoke();
                Assert.That(town.RealDaybreakObserved, Is.True);
                Assert.That(written, Is.Empty);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void WorkshopPlaysOverTheTownByDayThenNightFallsAndTheWalkBegins()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: false);
            Func<string, int> read = Reader(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root, values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null, "The workshop has a backdrop, not a black screen.");
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Backdrop));
                Assert.That(town.IsWalking, Is.False);
                Assert.That(town.Walk.IsHolding, Is.True);
                Assert.That(town.World.HostsScene, Is.True);
                // The workshop narration is a day in town, Shen Li at the bench.
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                AssertOrdinaryDay(town.World);
                Assert.That(town.ShenLiOnQuay, Is.False);
                Assert.That(town.IsDay, Is.False, "A daytime backdrop is not a daybreak.");
                Assert.That(town.RealDaybreakObserved, Is.False);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                M08FirstWinchOrderView workshop = host.ActiveCampaignEntry.MidgameHub.ActiveWorkshopHost.ActiveView;
                Assert.That(workshop, Is.Not.Null);
                Assert.That(host.ActiveCampaignEntry.MidgameHub.CanOpenOptionalDockTruth(), Is.False,
                    "No dock truth before the deposit is paid.");
                host.Tick(0.016f);
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Backdrop));

                CompleteM08Winch(workshop);
                workshop.FinishButton.onClick.Invoke();
                EatCourtyardDinner(host);
                Assert.That(M08WorkshopDepositFacts.TryRead(read, out bool paid) && paid, Is.True);
                host.Tick(0.016f);
                Assert.That(host.ActiveNightTown, Is.SameAs(town));
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.World.HostsScene, Is.False);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night), "Night falls once it is paid.");
                Assert.That(town.World.FestivalOver, Is.True);
                Assert.That(town.World.VisibleTownspersonCount, Is.Zero, "The quay at night is empty.");
                Assert.That(town.ShenLiOnQuay, Is.True, "She waits on the quay steps.");
                Assert.That(town.RealDaybreakObserved, Is.False);
                Assert.That(host.ActiveCampaignEntry.MidgameHub.CanOpenOptionalDockTruth(), Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.QuayStepsSpot), Is.True);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                Assert.That(town.Walk.ObjectiveText, Is.EqualTo(En(M08LinchaoNightTown.NightGoalKey)));
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void TheWalkNeverOpensTheLedgerOrLeavesAndPausesLikeAScene()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            var saved = new Dictionary<string, int>(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root, values, written, () => exits++);
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                for (int i = 0; i < 5; i++)
                    host.Tick(0.016f);
                MethodInfo advance = typeof(M06MineCampSceneHost).GetMethod(
                    "AdvanceCampaignEntry", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(advance, Is.Not.Null);
                advance.Invoke(host, null);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None),
                    "F2: the walk never opens the story ledger.");
                Assert.That(exits, Is.Zero, "F2: the walk never leaves on its own.");
                Assert.That(host.IsDisposed, Is.False);
                Assert.That(town.IsWalking, Is.True);

                // Pause over the walk, resume: the world input comes back.
                Assert.That(host.OpenPause(), Is.True);
                Assert.That(host.IsPaused, Is.True);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                BackdatePauseFrames(host);
                PauseButton(root, "Story pause continue").onClick.Invoke();
                Assert.That(host.IsPaused, Is.False);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True,
                    "Resuming hands the walk back to the player.");
                Assert.That(town.IsWalking, Is.True);

                // Pause over a town card too.
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.RestSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(host.OpenPause(), Is.True);
                BackdatePauseFrames(host);
                PauseButton(root, "Story pause continue").onClick.Invoke();
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True, "The card keeps the UI input.");
                town.ActiveCard.ContinueButton.onClick.Invoke();
                Assert.That(town.IsWalking, Is.True);

                // Leaving from the pause writes nothing.
                Assert.That(host.OpenPause(), Is.True);
                BackdatePauseFrames(host);
                Button leave = PauseButton(root, "Story pause return");
                leave.onClick.Invoke();
                Assert.That(exits, Is.Zero, "The first press asks to confirm.");
                BackdatePauseFrames(host);
                leave.onClick.Invoke();
                Assert.That(exits, Is.EqualTo(1));
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(town.IsDisposed, Is.True);
                Assert.That(host.ActiveNightTown, Is.Null);
                Assert.That(written, Is.Empty);
                Assert.That(values, Is.EquivalentTo(saved));
                Assert.That(RpgInputAdapter.IsEntryContextActive, Is.True);
                Assert.That(ReturnStoryResume.Evaluate(Reader(values)), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void NightTownMarkersAreWalkableReachableAndLeaveTheOldMapAlone()
        {
            RpgStageMap map = RpgStageMap.Load(RpgStageMap.LinchaoSquarePath);
            Assert.That(map, Is.Not.Null);
            Assert.That(map.HasWalkMask, Is.True);
            Vector2Int steps = Marker(map, M08LinchaoNightTown.QuayStepsMarker);
            Vector2Int board = Marker(map, M08LinchaoNightTown.NoticeBoardMarker);
            Vector2Int rest = Marker(map, M08LinchaoNightTown.RestMarker);
            Assert.That(steps, Is.EqualTo(new Vector2Int(42, 12)));
            Assert.That(board, Is.EqualTo(new Vector2Int(73, 15)));
            // Existing story markers keep their cells.
            Assert.That(rest, Is.EqualTo(new Vector2Int(5, 42)));
            Assert.That(Marker(map, "warehouse_door"), Is.EqualTo(new Vector2Int(79, 13)));
            Assert.That(Marker(map, "ferry_warehouse_door"), Is.EqualTo(new Vector2Int(21, 13)));
            Assert.That(Marker(map, "bridge_keeper"), Is.EqualTo(new Vector2Int(23, 13)));
            Assert.That(Marker(map, "player_start"), Is.Not.EqualTo(steps));

            foreach (Vector2Int cell in new[] { steps, board, steps + M08LinchaoNightTown.SpawnOffset })
            {
                Assert.That(map.IsBlocked(cell.x, cell.y), Is.False, cell.ToString());
                Assert.That(map.IsWater(cell.x, cell.y), Is.False, cell.ToString());
                Assert.That(map.IsBridge(cell.x, cell.y), Is.False, cell + " is not on a pier.");
                Assert.That(map.GroundCode(cell.x, cell.y), Is.EqualTo('q'), cell + " is on the quay.");
                Assert.That(cell.y == 13 && cell.x >= 21 && cell.x <= 23, Is.False,
                    cell + " stays off the bridge keeper's step.");
            }
            // The board itself is the reused notice_board prop just north of where the player stands.
            TextAsset source = Resources.Load<TextAsset>(RpgStageMap.LinchaoSquarePath);
            Assert.That(source, Is.Not.Null);
            Assert.That(source.text, Does.Contain(
                "{\"x\":" + board.x + ",\"y\":" + (board.y + 1) + ",\"t\":\"notice_board\"}"));
            Assert.That(map.IsBlocked(board.x, board.y + 1), Is.True);

            // Everything the night asks for is reachable on foot from the spawn.
            var seen = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            Vector2Int spawn = steps + M08LinchaoNightTown.SpawnOffset;
            queue.Enqueue(spawn);
            seen.Add(spawn);
            Vector2Int[] steps4 = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int step in steps4)
                {
                    Vector2Int next = cell + step;
                    // Shen Li fills the steps cell at runtime.
                    if (next == steps || !map.InBounds(next.x, next.y) || map.IsBlocked(next.x, next.y) ||
                        !seen.Add(next))
                        continue;
                    queue.Enqueue(next);
                }
            }
            Assert.That(seen.Contains(rest), Is.True, "Aunt Jiang's gate is reachable.");
            Assert.That(seen.Contains(board), Is.True, "The notice board front is reachable.");
            Assert.That(steps4.Any(step => seen.Contains(steps + step)), Is.True,
                "A cell beside Shen Li is reachable.");
        }

        [Test]
        public void SpotWalksAreAdditiveAndLeaveSingleTargetWalksAsTheyWere()
        {
            LinchaoTownWalk single = null;
            LinchaoTownWalk spots = null;
            int arrivals = 0;
            try
            {
                single = LinchaoTownWalk.Begin(root.transform, "Single target walk", "player_start",
                    "harbor_archive_door", "Reach the archive", "前往档案室", () => arrivals++);
                Assert.That(single, Is.Not.Null);
                Assert.That(single.IsSpotWalk, Is.False);
                Assert.That(single.SpotCount, Is.Zero);
                Assert.That(single.AddSpot("extra", "jiang_house_door", Vector2Int.zero, "x {0}", "x {0}",
                    () => Assert.Fail("A single-target walk has no spots.")), Is.False);
                Assert.That(single.SpotCount, Is.Zero);
                Assert.That(single.HoldHere(), Is.False);
                Assert.That(single.ResumeWalk("a", "b"), Is.False);
                Assert.That(single.SpotInReach, Is.Null);
                Assert.That(single.TryArriveAtSpot(), Is.False);
                Assert.That(single.ObjectiveText, Is.EqualTo("Reach the archive"));
                Assert.That(single.CanArrive, Is.False);
                single.PlaceAtTarget();
                Assert.That(single.CanArrive, Is.True);
                Assert.That(single.ObjectiveText, Does.StartWith("You are there. Press "));
                Assert.That(single.TryArrive(), Is.True);
                Assert.That(arrivals, Is.EqualTo(1));
                single = null;

                spots = LinchaoTownWalk.BeginAtSpots(root.transform, "Spot walk",
                    M08LinchaoNightTown.QuayStepsMarker, M08LinchaoNightTown.SpawnOffset, "Walk", "走");
                Assert.That(spots, Is.Not.Null);
                Assert.That(spots.IsSpotWalk, Is.True);
                spots.PlaceAtTarget();
                Assert.That(spots.CanArrive, Is.False, "A spot walk has no single target.");
                Assert.That(spots.TryArrive(), Is.False);
                int a = 0, b = 0;
                Assert.That(spots.AddSpot("a", "jiang_house_door", Vector2Int.zero, "A {0}", "甲 {0}", () => a++), Is.True);
                Assert.That(spots.AddSpot("b", M08LinchaoNightTown.NoticeBoardMarker, Vector2Int.zero,
                    "B {0}", "乙 {0}", () => b++), Is.True);
                Assert.That(spots.AddSpot("c", "no_such_marker", Vector2Int.zero, "C", "丙", () => { }), Is.False);
                Assert.That(spots.SpotCount, Is.EqualTo(2), "Several spots are open at once.");
                Assert.That(spots.PlaceAtSpot("b"), Is.True);
                Assert.That(spots.SpotInReach, Is.EqualTo("b"));
                Assert.That(spots.ObjectiveText, Does.StartWith("B "));
                Assert.That(spots.TryArriveAtSpot(), Is.True);
                Assert.That(b, Is.EqualTo(1));
                Assert.That(a, Is.Zero);
                Assert.That(spots.ArrivedSpotKey, Is.EqualTo("b"));
                Assert.That(spots.IsHolding, Is.True, "A used spot holds the world for its scene.");
                Assert.That(spots.TryArriveAtSpot(), Is.False, "Once per use.");
                Assert.That(spots.ContinueTo("warehouse_door", Vector2Int.zero, "x", "x", () => { }), Is.False,
                    "Spot walks resume instead of walking on to one target.");
                Assert.That(spots.ResumeWalk("Again", "再走"), Is.True);
                Assert.That(spots.IsHolding, Is.False);
                Assert.That(spots.ArrivedSpotKey, Is.Null);
                Assert.That(spots.RemoveSpot("b"), Is.True);
                Assert.That(spots.SpotInReach, Is.Null);
                Assert.That(spots.ObjectiveText, Is.EqualTo("Again"));
                Assert.That(spots.HoldHere(), Is.True);
                Assert.That(spots.IsHolding, Is.True);
                Assert.That(spots.HoldHere(), Is.False);
            }
            finally
            {
                single?.Release();
                spots?.Release();
            }
        }

        [Test]
        public void ResumedCampaignEntryAfterTheNoticeStartsOnTheDayQuayWithQiQue()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M06MineCampSceneHost host = null;
            try
            {
                Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
                int exits = 0;
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => exits++, out host), Is.True);
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null, "Before the M09 table the day quay walk goes on.");
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.IsAfterNotice, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                AssertOrdinaryDay(town.World);
                Assert.That(town.RealDaybreakObserved, Is.False, "No daybreak is fabricated.");
                Assert.That(town.Walk.ObjectiveText, Is.EqualTo(En(M08LinchaoNightTown.QiQueGoalKey)));
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host?.Dispose();
            }
        }
        [Test]
        public void MissingQiQuePortraitDoesNotRemoveWarehouseDoorStopOrBlockM09Table()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);

            int opened = 0;
            M08LinchaoNightTown town = null;
            try
            {
                town = M08LinchaoNightTown.Begin(
                    root.transform, read,
                    dockTruthOpenable: () => false,
                    openDockTruth: () => false,
                    openNotice: () => false,
                    holdAsBackdrop: false,
                    openBerthTable: () =>
                    {
                        Assert.That(town.AtSecondBatchTable, Is.True,
                            "The live door scene must be valid before the berth-table host opens.");
                        opened++;
                        return true;
                    },
                    noticeAlreadyRead: true);
                Assert.That(town, Is.Not.Null);
                town.RefreshSpots();

                // A failed/missing sprite leaves no resident, but the map's
                // warehouse door remains a real, reachable interaction point.
                town.World.RemoveResident(M08LinchaoNightTown.QiQueKey);
                Assert.That(town.World.HasResidentAt(M08LinchaoNightTown.QiQueKey), Is.False);
                town.RefreshSpots();
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.QiQueSpot), Is.True);
                Assert.That(town.AtSecondBatchTable, Is.False);

                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.QiQueSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(opened, Is.EqualTo(1));
                Assert.That(town.AtSecondBatchTable, Is.True);
            }
            finally
            {
                town?.Dispose();
            }
        }

            // ---------------------------------------------------------- curtain

        // A curtain director the test steps by hand (edit mode has no Instance).
        private RpgSceneTransitionCurtainDirector AddCurtain()
        {
            var host = new GameObject("M08 test transition curtain");
            host.transform.SetParent(root.transform, false);
            curtainDirector = host.AddComponent<RpgSceneTransitionCurtainDirector>();
            RpgSceneTransitionCurtainDirector director = curtainDirector;
            M08LinchaoNightTown.CurtainSource = () => director;
            return director;
        }

        // 16 ms frames: the curtain sweeps, then the town is ticked with the
        // same step (the host passes the editor's own unscaled delta, which
        // edit mode does not control).
        private static void RunCurtainWhile(Func<bool> condition, RpgSceneTransitionCurtainDirector director,
            M08LinchaoNightTown town)
        {
            for (int frame = 0; condition(); frame++)
            {
                Assert.That(frame, Is.LessThan(200), "The curtain finishes within a few seconds.");
                director.StepTransition(0.016f);
                town?.TickCurtain(0.016f);
            }
        }

        private static Dictionary<string, int> SeedReadyToRest()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            Assert.That(M08DockTruthFacts.TryRecord(M08DockTruthResponse.AdmitSharedFear, true, Reader(values),
                (k, v) => values[k] = v), Is.True);
            return values;
        }

        private static void TurnIn(M08LinchaoNightTown town)
        {
            Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.RestSpot), Is.True);
            Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
            Assert.That(town.ActiveCard.BodyKey, Is.EqualTo(M08LinchaoNightTown.RestBodyKey));
            town.ActiveCard.ContinueButton.onClick.Invoke();
        }

        [Test]
        public void WorkshopNightfallWaitsBehindTheCurtainAndHoldsTheWalk()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: false);
            Func<string, int> read = Reader(values);
            var written = new List<string>();
            RpgSceneTransitionCurtainDirector director = AddCurtain();
            M06MineCampSceneHost host = Resume(root, values, written, () => { });
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Backdrop));
                Assert.That(director.IsTransitioning, Is.False, "The workshop backdrop opens without a curtain.");
                M08FirstWinchOrderView workshop = host.ActiveCampaignEntry.MidgameHub.ActiveWorkshopHost.ActiveView;
                CompleteM08Winch(workshop);
                workshop.FinishButton.onClick.Invoke();
                EatCourtyardDinner(host);
                Assert.That(M08WorkshopDepositFacts.TryRead(read, out bool paid) && paid, Is.True);
                int writesAfterDeposit = written.Count;
                Vector2 standing = town.Walk.WalkerPosition;

                host.Tick(0.016f);
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Curtain));
                Assert.That(town.IsInCurtain, Is.True);
                Assert.That(director.IsTransitioning, Is.True);
                Assert.That(director.Phase, Is.EqualTo(TransitionCurtainPhase.Closing));
                Assert.That(director.ActiveMood, Is.EqualTo(TransitionCurtainMood.TideMist));
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day),
                    "Night waits until the curtain hides the town.");
                Assert.That(town.ShenLiOnQuay, Is.False);
                Assert.That(town.IsWalking, Is.False);
                Assert.That(town.Walk.IsHolding, Is.True, "The walk takes no input under the curtain.");
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.False);
                Assert.That(host.OpenPause(), Is.False, "No pause under the curtain.");
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));

                RunCurtainWhile(() => director.Phase == TransitionCurtainPhase.Closing, director, town);
                Assert.That(director.ClosedProgress, Is.EqualTo(1f));
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night), "Night falls while it is shut.");
                Assert.That(town.ShenLiOnQuay, Is.True);
                Assert.That(town.IsInCurtain, Is.True);
                Assert.That(town.Walk.IsHolding, Is.True);

                // The owner's next frame after the curtain opened gives the walk back.
                RunCurtainWhile(() => director.IsTransitioning, director, null);
                Assert.That(town.IsInCurtain, Is.True);
                host.Tick(0.016f);
                Assert.That(town.IsInCurtain, Is.False, "The walk resumes once the curtain has opened.");
                Assert.That(director.IsCanvasActive, Is.False);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Walking));
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                Assert.That(town.Walk.ObjectiveText, Is.EqualTo(En(M08LinchaoNightTown.NightGoalKey)));
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.QuayStepsSpot), Is.True);
                Assert.That(town.Walk.WalkerPosition, Is.EqualTo(standing));
                Assert.That(written.Count, Is.EqualTo(writesAfterDeposit), "The curtain writes nothing.");
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void RestDaybreakWaitsBehindTheCurtainAndWritesNothing()
        {
            Dictionary<string, int> values = SeedReadyToRest();
            var written = new List<string>();
            RpgSceneTransitionCurtainDirector director = AddCurtain();
            M06MineCampSceneHost host = Resume(root, values, written, () => { });
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                TurnIn(town);
                Assert.That(town.ActiveCard, Is.Null, "The rest card closes before the curtain.");
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Curtain));
                Assert.That(director.IsTransitioning, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                Assert.That(town.IsDay, Is.False);
                Assert.That(town.RealDaybreakObserved, Is.False);
                foreach (string boatman in M08LinchaoNightTown.BoatmanKeys)
                    Assert.That(town.World.HasResidentAt(boatman), Is.False, boatman);
                Assert.That(town.Walk.IsHolding, Is.True);
                host.Tick(0.016f);
                Assert.That(town.IsInCurtain, Is.True);
                Assert.That(town.HasCard, Is.False);

                RunCurtainWhile(() => director.Phase == TransitionCurtainPhase.Closing, director, town);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day), "Dawn breaks while it is shut.");
                Assert.That(town.RealDaybreakObserved, Is.True);
                foreach (string boatman in M08LinchaoNightTown.BoatmanKeys)
                    Assert.That(town.World.HasResidentAt(boatman), Is.True, boatman);
                AssertOrdinaryDay(town.World);
                Assert.That(town.IsInCurtain, Is.True);

                RunCurtainWhile(() => town.IsInCurtain, director, town);
                Assert.That(director.IsTransitioning, Is.False);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.GoalKey, Is.EqualTo(M08LinchaoNightTown.BoardGoalKey));
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.NoticeBoardSpot), Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.RestSpot), Is.False);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                Assert.That(written, Is.Empty, "Rest, curtain and daybreak write nothing.");
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void TitleContinueAtNightPlaysNoCurtain()
        {
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: true);
            RpgSceneTransitionCurtainDirector director = AddCurtain();
            M06MineCampSceneHost host = Resume(root, values, new List<string>(), () => { });
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Walking));
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                Assert.That(director.IsTransitioning, Is.False, "Continue starts at night with no curtain.");
                host.Tick(0.016f);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(director.IsTransitioning, Is.False);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void WithoutACurtainDirectorTimeChangesAtOnce()
        {
            // No director at all, as in edit mode or if it failed to start.
            M08LinchaoNightTown.CurtainSource = () => null;
            M06MineCampSceneHost host = Resume(root, SeedReadyToRest(), new List<string>(), () => { });
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                TurnIn(town);
                Assert.That(town.IsInCurtain, Is.False);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(town.RealDaybreakObserved, Is.True);
            }
            finally
            {
                host.Dispose();
            }

            // A director that is switched off never gets stepped: also at once.
            RpgSceneTransitionCurtainDirector director = AddCurtain();
            director.enabled = false;
            host = Resume(root, SeedReadyToRest(), new List<string>(), () => { });
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                TurnIn(town);
                Assert.That(director.IsTransitioning, Is.False);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void LostOrStalledCurtainStillGivesTheWalkBack()
        {
            // The director is destroyed mid-sweep, before it ever shut.
            Dictionary<string, int> values = SeedAfterVoyage(payDeposit: false);
            RpgSceneTransitionCurtainDirector director = AddCurtain();
            M06MineCampSceneHost host = Resume(root, values, new List<string>(), () => { });
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                M08FirstWinchOrderView workshop = host.ActiveCampaignEntry.MidgameHub.ActiveWorkshopHost.ActiveView;
                CompleteM08Winch(workshop);
                workshop.FinishButton.onClick.Invoke();
                EatCourtyardDinner(host);
                host.Tick(0.016f);
                Assert.That(town.IsInCurtain, Is.True);
                director.StepTransition(0.016f);
                director.CleanupVisuals();
                UnityEngine.Object.DestroyImmediate(director.gameObject);
                curtainDirector = null;
                host.Tick(0.016f);
                Assert.That(town.IsInCurtain, Is.False);
                Assert.That(town.IsWalking, Is.True, "A lost curtain never strands the player.");
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                Assert.That(town.ShenLiOnQuay, Is.True);
            }
            finally
            {
                host.Dispose();
            }

            // A curtain that never shuts (nothing steps it): the town waits
            // CurtainTimeoutSeconds, then changes the time and walks on.
            director = AddCurtain();
            host = Resume(root, SeedReadyToRest(), new List<string>(), () => { });
            try
            {
                M08LinchaoNightTown town = host.ActiveNightTown;
                TurnIn(town);
                Assert.That(town.IsInCurtain, Is.True);
                int frames = Mathf.CeilToInt(M08LinchaoNightTown.CurtainTimeoutSeconds / 0.05f);
                for (int i = 0; i < frames - 1; i++)
                    town.TickCurtain(1f);
                Assert.That(town.IsInCurtain, Is.True, "A long hitch counts as one short frame.");
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                // Rounding may leave the sum a hair short: one spare frame.
                town.TickCurtain(0.05f);
                town.TickCurtain(0.05f);
                Assert.That(town.IsInCurtain, Is.False);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(town.RealDaybreakObserved, Is.True);
                Assert.That(director.Phase, Is.EqualTo(TransitionCurtainPhase.Closing),
                    "The stalled curtain is left to its owner.");
            }
            finally
            {
                host.Dispose();
            }
        }
    }
}
