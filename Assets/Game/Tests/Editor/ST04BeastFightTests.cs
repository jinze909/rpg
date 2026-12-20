using System;
using System.Collections;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// ST-04's adult-beast story battle (docs/gameplay/STORY_ENCOUNTERS.md):
    /// the player chooses how to deal with the two adults, the ORK fight
    /// decides whether that choice holds, and the session writes
    /// ST04BeastHandling exactly as the world-settled button always did.
    /// These fixtures do not establish a valley world, a map entrance, or
    /// whether the fight is fun.
    /// </summary>
    public sealed class ST04BeastFightTests
    {
        private const int You = ST04BeastFight.You;
        private const int Sang = ST04BeastFight.SangJing;
        private const int Meng = ST04BeastFight.MengHui;
        private const int Larger = ST04BeastFight.LargerBeast;
        private const int Smaller = ST04BeastFight.SmallerBeast;

        private static RpgSkirmishCommand S(int enemy) => RpgSkirmishCommand.Strike(enemy);
        private static RpgSkirmishCommand Sp(int target = -1) => RpgSkirmishCommand.Special(target);

        private static Func<string, int> Read(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static Action<string, int> Write(Dictionary<string, int> values) =>
            (key, value) => values[key] = value;

        private sealed class ValleyWorld : IST04EchoValleyWorldEvidence
        {
            public bool AtValley { get; set; } = true;
            public bool SangJingAndMengHuiPresent => true;
            public ST04BeastHandling? SettledBeasts { get; set; }
            public ST04RoadResolution? Road { get; set; }
            public bool HasInspected(ST04RoadClue clue) => true;
            public bool HasEnteredVia(ST04ValleyEntry approach) => true;
            public int SurveyorsActuallyRescued => 2;
            public bool ClearContinuousEchoAttractsBeasts => true;
            public bool LowVoicesDoNotAttractBeasts => true;
            public bool WetBellLosesBeastTarget => true;
            public bool AncientRainAmplifierIdentified => true;
            public bool QuarryWaterDiversionConfirmed => true;
            public bool HasEnteredChamberVia(ST04ChamberEntry approach) => true;
            public bool CompanionsMarkedBeforeDrain => true;
            public bool DrainActuallyOpened => true;
            public bool HasResolvedBeastsAs(ST04BeastHandling outcome) => SettledBeasts == outcome;
            public bool RoadOutcomeActuallyEstablished(ST04RoadResolution outcome) => Road == outcome;
            public bool LongRoadActuallyFunded => Road == ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad;
            public bool AlternativeWorksiteActuallyArranged => Road == ST04RoadResolution.PreserveRainWallAndCloseRoad;
        }

        private sealed class FakeFight : IDisposable
        {
            public bool Disposed;
            public void Dispose() => Disposed = true;
        }

        private static ST04RoadResolution RoadFor(ST04BeastHandling handling) =>
            handling == ST04BeastHandling.Slain ? ST04RoadResolution.KillAdultsAndCloseWell
            : handling == ST04BeastHandling.LedBackToOldHabitat
                ? ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad
                : ST04RoadResolution.PreserveRainWallAndCloseRoad;

        private static UnityEngine.UI.Button Option(ST04EchoValleyView view, int index) =>
            index == 0 ? view.FirstOption : index == 1 ? view.SecondOption : view.ThirdOption;

        // The panel types its text and holds its choices until the page is read.
        private static void Press(ST04EchoValleyView view, UnityEngine.UI.Button button)
        {
            view.Pager.FinishAll();
            view.Pager.Sync();
            button.onClick.Invoke();
        }

        private static void ReachBeasts(ST04EchoValleyView view)
        {
            Press(view, view.FirstOption);
            Press(view, view.SecondOption);
            Press(view, view.ThirdOption);
            Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.ChooseValleyEntry));
            Press(view, view.SecondOption); // the standard ridge approach
            Press(view, view.FirstOption);  // lead the two surveyors out
            Press(view, view.FirstOption);  // the sound rules, tested
            Press(view, view.SecondOption); // lure the guard beast past
            Press(view, view.FirstOption);  // mark everyone, open the drain
            Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
        }

        // ---- Rules ----------------------------------------------------------

        public static RpgSkirmishCommand[] HuntLine(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            // Call the larger adult's opening lunge at Meng Hui, cut the
            // smaller one down, then everyone on the larger.
            switch (state.Round)
            {
                case 0: return new[] { Sp(Larger), S(Smaller), S(Larger) };
                case 1: return new[] { S(Smaller), S(Smaller), S(Smaller) };
                default: return new[] { S(Larger), S(Larger), S(Larger) };
            }
        }

        public static RpgSkirmishCommand[] DriveOffLine(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            // Both open on Meng Hui: call one, stand in front of the other.
            switch (state.Round)
            {
                case 0: return new[] { Sp(Larger), Sp(Meng), S(Smaller) };
                case 1: return new[] { S(Smaller), S(Smaller), S(Smaller) };
                case 2: return new[] { Sp(Larger), S(Larger), S(Larger) };
                default: return new[] { S(Larger), S(Larger), S(Larger) };
            }
        }

        private static int Weakest(RpgSkirmishState state)
        {
            int low = -1;
            for (int e = 0; e < state.EnemyCount; e++)
                if (state.IsEnemyUp(e) && (low < 0 || state.EnemyHp(e) < state.EnemyHp(low)))
                    low = e;
            return low;
        }

        /// <summary>Everyone strikes the weakest adult; nobody calls or covers.</summary>
        public static RpgSkirmishCommand[] AllStrike(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            int target = Weakest(state);
            return new[] { S(target), S(target), S(target) };
        }

        /// <summary>Only defend: call the heaviest lunge, cover Meng Hui; she throws stones.</summary>
        public static RpgSkirmishCommand[] Passive(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            int low = Weakest(state);
            int threat = -1;
            for (int e = 0; e < state.EnemyCount; e++)
                if (state.IsEnemyUp(e) && (threat < 0 ||
                    rules.BeatFor(state, e).Damage > rules.BeatFor(state, threat).Damage))
                    threat = e;
            var commands = new[] { Sp(threat), Sp(state.IsAllyUp(Meng) ? Meng : You), S(low) };
            if (state.IsAllyUp(You) && !rules.IsLegal(state, You, commands[You])) commands[You] = S(low);
            if (state.IsAllyUp(Sang) && !rules.IsLegal(state, Sang, commands[Sang])) commands[Sang] = S(low);
            return commands;
        }

        private static RpgSkirmishState Play(RpgSkirmishRules rules,
            Func<RpgSkirmishRules, RpgSkirmishState, RpgSkirmishCommand[]> line, out int rounds)
        {
            RpgSkirmishState state = rules.Initial();
            rounds = 0;
            while (rules.OutcomeOf(state) == RpgSkirmishOutcome.Ongoing && rounds < 30)
            {
                RpgSkirmishCommand[] commands = line(rules, state);
                RpgSkirmishStep step = rules.Step(state, commands);
                // Every uncovered, unmissed hit lands exactly as its card said
                // (capped only by what the target has left).
                var left = new int[state.AllyCount];
                for (int i = 0; i < left.Length; i++) left[i] = state.AllyHp(i);
                foreach (RpgSkirmishEvent e in step.Events)
                {
                    if (e.Kind != RpgSkirmishEventKind.Hit) continue;
                    if (!e.Covered)
                        Assert.That(e.Amount, Is.EqualTo(Math.Min(rules.BeatFor(state, e.Actor).Damage,
                            left[e.Target])));
                    left[e.Target] -= e.Amount;
                }
                for (int i = 0; i < left.Length; i++)
                    Assert.That(step.Next.AllyHp(i), Is.EqualTo(left[i]));
                state = step.Next;
                rounds++;
            }
            return state;
        }

        [Test]
        public void TheRosterIsTheValleyTrioAgainstTwoAdults()
        {
            foreach (ST04BeastFightKind kind in new[] { ST04BeastFightKind.Hunt, ST04BeastFightKind.DriveOff })
            {
                RpgSkirmishRules rules = ST04BeastFight.CreateRules(kind);
                Assert.That(rules.Allies.Count, Is.EqualTo(3));
                Assert.That(rules.Allies.Count, Is.LessThanOrEqualTo(OrkPartyRoster.MaxPartySize));
                Assert.That(rules.Enemies.Count, Is.EqualTo(2));
                Assert.That(rules.Enemies.Count, Is.LessThanOrEqualTo(OrkPartyRoster.MaxEnemySize));
                Assert.That(rules.Leader, Is.EqualTo(-1), "Both adults must go down or back off.");
                Assert.That(rules.Allies[You].Special, Is.EqualTo(RpgSkirmishSpecial.CallOut));
                Assert.That(rules.Allies[Sang].Special, Is.EqualTo(RpgSkirmishSpecial.Cover));
                Assert.That(rules.Allies[Meng].Special, Is.EqualTo(RpgSkirmishSpecial.None));
                RpgSkirmishState start = rules.Initial();
                Assert.That(rules.BeatFor(start, Larger).Target, Is.EqualTo(Meng),
                    "The opening card shows the larger adult going for Meng Hui.");
            }
            Assert.That(ST04BeastFight.KindFor(ST04BeastHandling.Slain), Is.EqualTo(ST04BeastFightKind.Hunt));
            Assert.That(ST04BeastFight.KindFor(ST04BeastHandling.LedBackToOldHabitat),
                Is.EqualTo(ST04BeastFightKind.DriveOff));
            Assert.That(ST04BeastFight.KindFor(ST04BeastHandling.ContainedAwayFromClosedRoad),
                Is.EqualTo(ST04BeastFightKind.DriveOff));
        }

        [Test]
        public void ThePlannedHuntWinsInFourRoundsAndCostsSangJingNearlyEverything()
        {
            RpgSkirmishRules rules = ST04BeastFight.CreateRules(ST04BeastFightKind.Hunt);
            RpgSkirmishState end = Play(rules, HuntLine, out int rounds);
            Assert.That(rules.OutcomeOf(end), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(rounds, Is.EqualTo(4));
            Assert.That(end.AllyHp(You), Is.EqualTo(9));
            Assert.That(end.AllyHp(Sang), Is.EqualTo(1));
            Assert.That(end.AllyHp(Meng), Is.EqualTo(8));
        }

        [Test]
        public void ThePlannedDriveOffKeepsMengHuiUntouched()
        {
            RpgSkirmishRules rules = ST04BeastFight.CreateRules(ST04BeastFightKind.DriveOff);
            RpgSkirmishState end = Play(rules, DriveOffLine, out int rounds);
            Assert.That(rules.OutcomeOf(end), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(rounds, Is.EqualTo(4));
            Assert.That(end.AllyHp(You), Is.EqualTo(8));
            Assert.That(end.AllyHp(Sang), Is.EqualTo(10));
            Assert.That(end.AllyHp(Meng), Is.EqualTo(8));
        }

        [Test]
        public void StrikingWithoutReadingTheCardsDrivesMengHuiBack()
        {
            RpgSkirmishRules hunt = ST04BeastFight.CreateRules(ST04BeastFightKind.Hunt);
            RpgSkirmishState huntEnd = Play(hunt, AllStrike, out int huntRounds);
            Assert.That(hunt.OutcomeOf(huntEnd), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(huntRounds, Is.EqualTo(5), "Slower than the planned four rounds.");
            Assert.That(huntEnd.IsAllyUp(Meng), Is.False);

            RpgSkirmishRules drive = ST04BeastFight.CreateRules(ST04BeastFightKind.DriveOff);
            RpgSkirmishState driveEnd = Play(drive, AllStrike, out _);
            Assert.That(drive.OutcomeOf(driveEnd), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(driveEnd.IsAllyUp(Meng), Is.False, "The person carrying the bell is driven back.");
        }

        [Test]
        public void OnlyDefendingLosesBothFights()
        {
            foreach (ST04BeastFightKind kind in new[] { ST04BeastFightKind.Hunt, ST04BeastFightKind.DriveOff })
            {
                RpgSkirmishRules rules = ST04BeastFight.CreateRules(kind);
                RpgSkirmishState end = Play(rules, Passive, out _);
                Assert.That(rules.OutcomeOf(end), Is.EqualTo(RpgSkirmishOutcome.Lost), kind.ToString());
            }
        }

        // ---- Routing (no ORK) -----------------------------------------------

        private static Dictionary<string, int> SettleThroughWorld(ST04BeastHandling handling)
        {
            var root = new GameObject("ST04 world-settled beasts");
            var values = new Dictionary<string, int>();
            ST04EchoValleyHost host = null;
            try
            {
                var world = new ValleyWorld { SettledBeasts = handling, Road = RoadFor(handling) };
                host = new ST04EchoValleyHost(root.transform, world, Read(values), Write(values));
                Assert.That(host.TryOpen(), Is.True);
                ST04EchoValleyView view = host.ActiveView;
                ReachBeasts(view);
                Assert.That(view.OffersBeastFight, Is.False, "The world already settled the beasts.");
                Press(view, Option(view, (int)handling - 1));
                Assert.That(host.ActiveBeastFight, Is.Null);
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.DecideRoadAndRainWall));
                Press(view, Option(view, (int)RoadFor(handling) - 1));
                Assert.That(host.IsCommitted, Is.True);
                return values;
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AWonFightWritesExactlyWhatTheWorldSettledHandlingWrites()
        {
            foreach (ST04BeastHandling handling in new[]
            {
                ST04BeastHandling.Slain, ST04BeastHandling.LedBackToOldHabitat,
                ST04BeastHandling.ContainedAwayFromClosedRoad
            })
            {
                Dictionary<string, int> expected = SettleThroughWorld(handling);

                var root = new GameObject("ST04 fought beasts " + handling);
                var values = new Dictionary<string, int>();
                ST04EchoValleyView view = null;
                try
                {
                    var world = new ValleyWorld { Road = RoadFor(handling) };
                    Assert.That(ST04EchoValleySession.TryCreate(Read(values), out ST04EchoValleySession session), Is.True);
                    ST04BeastHandling? started = null;
                    Action<bool> report = null;
                    var fight = new FakeFight();
                    view = new ST04EchoValleyView(root.transform, session, world,
                        road => world.RoadOutcomeActuallyEstablished(road),
                        road =>
                        {
                            Assert.That(session.TryChooseResolution(road, world.LongRoadActuallyFunded,
                                world.AlternativeWorksiteActuallyArranged), Is.True);
                            Assert.That(session.TryCommit(Read(values), Write(values)), Is.True);
                        },
                        (chosen, finished) => { started = chosen; report = finished; return fight; });
                    ReachBeasts(view);
                    Assert.That(view.OffersBeastFight, Is.True);
                    Assert.That(Option(view, (int)handling - 1).interactable, Is.True);

                    Press(view, Option(view, (int)handling - 1));
                    Assert.That(started, Is.EqualTo(handling), "The fight is for the handling the player chose.");
                    Assert.That(view.BeastFightActive, Is.True);
                    Assert.That(view.Panel.gameObject.activeInHierarchy, Is.False, "The fight replaces the panel.");
                    Assert.That(session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
                    Assert.That(values, Is.Empty, "Nothing is written while the fight runs.");

                    report(true);
                    Assert.That(view.BeastFightActive, Is.False);
                    Assert.That(view.Panel.gameObject.activeInHierarchy, Is.True);
                    Assert.That(session.Phase, Is.EqualTo(ST04EchoValleyPhase.DecideRoadAndRainWall));
                    Assert.That(values, Is.Empty, "Winning settles nothing until the road is chosen.");
                    Press(view, Option(view, (int)RoadFor(handling) - 1));
                    Assert.That(session.Phase, Is.EqualTo(ST04EchoValleyPhase.Completed));

                    Assert.That(values[ST04EchoValleyFacts.HandlingKey], Is.EqualTo((int)handling));
                    CollectionAssert.AreEquivalent(expected, values,
                        "The fight adds no fact and changes no value the session writes.");
                }
                finally
                {
                    view?.Dispose();
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void FallingBackWritesNothingAndOpensTheChoicesAgain()
        {
            var root = new GameObject("ST04 fell back");
            var values = new Dictionary<string, int>();
            ST04EchoValleyView view = null;
            string language = RpgUiLocalization.Language;
            try
            {
                var world = new ValleyWorld();
                Assert.That(ST04EchoValleySession.TryCreate(Read(values), out ST04EchoValleySession session), Is.True);
                Action<bool> report = null;
                int fights = 0;
                view = new ST04EchoValleyView(root.transform, session, world, _ => false, _ => { },
                    (chosen, finished) => { fights++; report = finished; return new FakeFight(); });
                ReachBeasts(view);
                Press(view, view.FirstOption);
                Assert.That(fights, Is.EqualTo(1));
                // While fighting, the hidden panel cannot start a second fight.
                view.SecondOption.onClick.Invoke();
                Assert.That(fights, Is.EqualTo(1));

                report(false);
                Assert.That(view.BeastFightActive, Is.False);
                Assert.That(session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
                Assert.That(values, Is.Empty);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Body.text, Does.Contain("退回狭道"));
                view.Pager.FinishAll();
                view.Pager.Sync();
                Assert.That(view.FirstOption.interactable && view.SecondOption.interactable &&
                    view.ThirdOption.interactable, Is.True, "Every way of dealing with them is open again.");

                Press(view, view.SecondOption);
                Assert.That(fights, Is.EqualTo(2));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AWorldThatSettledTheBeastsKeepsItsOwnButtonsAndNoFight()
        {
            var root = new GameObject("ST04 world beats the fight");
            var values = new Dictionary<string, int>();
            ST04EchoValleyView view = null;
            try
            {
                var world = new ValleyWorld { SettledBeasts = ST04BeastHandling.LedBackToOldHabitat };
                Assert.That(ST04EchoValleySession.TryCreate(Read(values), out ST04EchoValleySession session), Is.True);
                int fights = 0;
                view = new ST04EchoValleyView(root.transform, session, world, _ => false, _ => { },
                    (chosen, finished) => { fights++; return new FakeFight(); });
                ReachBeasts(view);
                Assert.That(view.OffersBeastFight, Is.False);
                Assert.That(view.FirstOption.interactable, Is.False);
                view.FirstOption.onClick.Invoke();
                Assert.That(fights, Is.Zero);
                Assert.That(session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
                Press(view, view.SecondOption);
                Assert.That(fights, Is.Zero);
                Assert.That(session.Phase, Is.EqualTo(ST04EchoValleyPhase.DecideRoadAndRainWall));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ClosingThePanelEndsTheFight()
        {
            var root = new GameObject("ST04 close mid-fight");
            var values = new Dictionary<string, int>();
            try
            {
                Assert.That(ST04EchoValleySession.TryCreate(Read(values), out ST04EchoValleySession session), Is.True);
                var fight = new FakeFight();
                Action<bool> report = null;
                var view = new ST04EchoValleyView(root.transform, session, new ValleyWorld(), _ => false, _ => { },
                    (chosen, finished) => { report = finished; return fight; });
                ReachBeasts(view);
                Press(view, view.FirstOption);
                view.Dispose();
                Assert.That(fight.Disposed, Is.True);
                report(true); // a late report from a closed panel settles nothing
                Assert.That(session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
                Assert.That(values, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WithoutAnOrkSceneTheFightIsUnavailableAndFallingBackWritesNothing()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("ST04 beasts without ORK");
            var values = new Dictionary<string, int>();
            ST04EchoValleyHost host = null;
            try
            {
                host = new ST04EchoValleyHost(root.transform, new ValleyWorld(), Read(values), Write(values));
                Assert.That(host.TryOpen(), Is.True);
                ST04EchoValleyView view = host.ActiveView;
                ReachBeasts(view);
                Assert.That(view.OffersBeastFight, Is.True);
                LogAssert.Expect(UnityEngine.LogType.Warning,
                    new System.Text.RegularExpressions.Regex("Story skirmish unavailable"));
                Press(view, view.FirstOption);
                ST04BeastFight fight = host.ActiveBeastFight;
                Assert.That(fight, Is.Not.Null);
                Assert.That(fight.Handling, Is.EqualTo(ST04BeastHandling.Slain));
                Assert.That(fight.Kind, Is.EqualTo(ST04BeastFightKind.Hunt));
                Assert.That(view.BeastFightActive, Is.True);
                Assert.That(view.Panel.gameObject.activeInHierarchy, Is.False);
                Assert.That(fight.Runner.Phase, Is.EqualTo(RpgSkirmishPhase.Unavailable));
                Assert.That(fight.View.Commands[0].gameObject.activeSelf, Is.True);
                Assert.That(fight.View.Commands[1].gameObject.activeSelf, Is.False);

                fight.View.Commands[0].onClick.Invoke(); // fall back to the narrows
                Assert.That(fight.IsDisposed, Is.True);
                Assert.That(fight.Won, Is.False);
                Assert.That(host.ActiveBeastFight, Is.Null);
                Assert.That(view.Panel.gameObject.activeInHierarchy, Is.True);
                Assert.That(host.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
                Assert.That(values, Is.Empty);

                // Leaving mid-fight ends it as well.
                LogAssert.Expect(UnityEngine.LogType.Warning,
                    new System.Text.RegularExpressions.Regex("Story skirmish unavailable"));
                Press(view, view.SecondOption);
                ST04BeastFight second = host.ActiveBeastFight;
                Assert.That(second, Is.Not.Null);
                Assert.That(second.Kind, Is.EqualTo(ST04BeastFightKind.DriveOff));
                host.Dispose();
                host = null;
                Assert.That(second.IsDisposed, Is.True);
                Assert.That(values, Is.Empty);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ---- Real ORK -------------------------------------------------------

        private static void CaptureFight(RpgSkirmishView view, string stage)
        {
            Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
            string originalLanguage = RpgUiLocalization.Language;
            float originalAspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    view.LayoutForViewportAspect(16f / 9f);
                    view.Refresh();
                    Canvas.ForceUpdateCanvases();
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, $"st04-beast-fight-{stage}-{suffix}-16x9", 960, 540);
                    view.LayoutForViewportAspect(450f / 1000f);
                    view.Refresh();
                    Canvas.ForceUpdateCanvases();
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, $"st04-beast-fight-{stage}-{suffix}-portrait", 450, 1000);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                view.LayoutForViewportAspect(originalAspect);
                view.Refresh();
            }
        }

        private static IEnumerator WaitForFrameworks()
        {
            Assert.That(EditorApplication.isPlaying, Is.True, "Enter Play Mode from the test method itself.");
            // The domain reload reset the suite's instant typing.
            RpgDialoguePager.CharactersPerSecond = 0f;
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);
        }

        private static void AssertOrkHolds(RpgSkirmishOrkDirector director, RpgSkirmishState state)
        {
            for (int i = 0; i < state.AllyCount; i++)
                Assert.That(RpgSkirmishOrkDirector.Hp(director.Ally(i)), Is.EqualTo(state.AllyHp(i)), "ally " + i);
            for (int i = 0; i < state.EnemyCount; i++)
                Assert.That(RpgSkirmishOrkDirector.Hp(director.Enemy(i)), Is.EqualTo(state.EnemyHp(i)), "enemy " + i);
        }

        private static List<int> PartyExperience(Group group)
        {
            var result = new List<int>();
            if (group == null) return result;
            foreach (Combatant member in group.GetGroup())
                result.Add(member == null ? -1 : member.Status[OrkPartyBridge.ExperienceStatus].GetValue());
            return result;
        }

        [UnityTest]
        public IEnumerator HuntingTheAdultsIsAnOrkFightThatWritesOnlyTheChosenHandling()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("ST04 hunt ORK");
            var values = new Dictionary<string, int>();
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            List<int> experience = PartyExperience(previous);
            ST04EchoValleyHost host = null;
            try
            {
                var world = new ValleyWorld { Road = ST04RoadResolution.KillAdultsAndCloseWell };
                host = new ST04EchoValleyHost(root.transform, world, Read(values), Write(values));
                Assert.That(host.TryOpen(), Is.True);
                ST04EchoValleyView view = host.ActiveView;
                ReachBeasts(view);
                Assert.That(view.OffersBeastFight, Is.True);
                Press(view, view.FirstOption); // hunt down both adults
                ST04BeastFight fight = host.ActiveBeastFight;
                Assert.That(fight, Is.Not.Null);
                RpgSkirmishRunner runner = fight.Runner;
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading,
                    45, "the ORK party", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                    "the first chooser", runner);
                AssertOrkHolds(runner.Director, runner.Rules.Initial());
                yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[0].gameObject.activeSelf, 5,
                    "the first commands", runner);
                Assert.That(fight.View.EnemyLine(Larger), Does.Contain("9"), "The opening card shows the lunge at Meng Hui.");
                CaptureFight(fight.View, "hunt-opening");

                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => HuntLine(rules, state)[ally], 6, fight.View);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won));
                Assert.That(runner.Director.History.Count, Is.EqualTo(4));
                CaptureFight(fight.View, "hunt-won");
                AssertOrkHolds(runner.Director, runner.Director.State);
                Assert.That(runner.Director.State.AllyHp(Sang), Is.EqualTo(1));
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous), "ORK saves the story's own party.");
                CollectionAssert.AreEqual(experience, PartyExperience(previous), "The fight grants no experience.");
                Assert.That(values, Is.Empty, "Winning writes nothing by itself.");

                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]); // go on
                Assert.That(fight.IsDisposed, Is.True);
                Assert.That(host.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.DecideRoadAndRainWall));
                Assert.That(view.Panel.gameObject.activeInHierarchy, Is.True);
                Press(view, view.FirstOption); // kill the adults and close the well
                Assert.That(host.IsCommitted, Is.True);
                Assert.That(values[ST04EchoValleyFacts.HandlingKey], Is.EqualTo((int)ST04BeastHandling.Slain));
                Assert.That(values[ST04EchoValleyFacts.ResolutionKey],
                    Is.EqualTo((int)ST04RoadResolution.KillAdultsAndCloseWell));
                foreach (string key in values.Keys)
                    Assert.That(key, Does.StartWith("rpg.story.st04."), "The fight adds no fact outside ST-04.");
                yield return null;
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RpgStoryBattleBridge>(), Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator ALostDriveOffRetriesThenFallsBackWithoutWriting()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("ST04 drive-off ORK loss");
            var values = new Dictionary<string, int>();
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            ST04EchoValleyHost host = null;
            try
            {
                host = new ST04EchoValleyHost(root.transform, new ValleyWorld(), Read(values), Write(values));
                Assert.That(host.TryOpen(), Is.True);
                ST04EchoValleyView view = host.ActiveView;
                ReachBeasts(view);
                Press(view, view.SecondOption); // lead them home up the ridge
                ST04BeastFight fight = host.ActiveBeastFight;
                Assert.That(fight, Is.Not.Null);
                Assert.That(fight.Kind, Is.EqualTo(ST04BeastFightKind.DriveOff));
                RpgSkirmishRunner runner = fight.Runner;
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading,
                    45, "the ORK party", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());

                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => Passive(rules, state)[ally], 30);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Lost));
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous));
                yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[1].gameObject.activeSelf, 5,
                    "the loss choices", runner);
                Assert.That(fight.View.Commands[0].gameObject.activeSelf, Is.True, "Try again");
                Assert.That(fight.View.Commands[1].gameObject.activeSelf, Is.True, "Fall back");
                CaptureFight(fight.View, "drive-lost");

                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]); // try again
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Fighting, 30,
                    "the retry", runner);
                Assert.That(runner.Attempts, Is.EqualTo(2));
                Assert.That(runner.Director.State, Is.EqualTo(runner.Rules.Initial()));
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                    "the first chooser of the retry", runner);
                AssertOrkHolds(runner.Director, runner.Rules.Initial());

                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => Passive(rules, state)[ally], 30);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Lost, 20,
                    "the second loss", runner);
                yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[1].gameObject.activeSelf, 5,
                    "the loss choices", runner);
                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[1]); // fall back to the narrows
                Assert.That(fight.IsDisposed, Is.True);
                Assert.That(host.ActiveBeastFight, Is.Null);
                Assert.That(view.Panel.gameObject.activeInHierarchy, Is.True);
                Assert.That(host.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
                Assert.That(values, Is.Empty, "Losing and falling back writes nothing.");
                yield return null;
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous));
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RpgStoryBattleBridge>(), Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.Destroy(root);
            }
        }

        [UnityTearDown]
        public IEnumerator ExitPlay()
        {
            if (EditorApplication.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
