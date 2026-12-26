using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Plays the S00 bridgehead tutorial against the real ORK battle in
    /// Bootstrap: each turn's previewed numbers are the damage ORK applies,
    /// the hero acts first, defeat retries from the start of the lost turn,
    /// and Stop leaves no tutorial state in ORK.
    /// </summary>
    public sealed class S00BridgeheadTutorialOrkTests
    {
        private const float WaitSeconds = 10f;
        private const string HudName = "S00 ORK bridgehead defence HUD";

        // The language when the test entered Play Mode; restored in teardown.
        private static string languageBeforeTest;

        private static readonly S00TutorialAction[] OptimalLine =
        {
            S00TutorialAction.Attack(0),
            S00TutorialAction.Shield,
            S00TutorialAction.Attack(0),
            S00TutorialAction.Steady,
            S00TutorialAction.Attack(1),
            S00TutorialAction.Shield,
            S00TutorialAction.Attack(2),
        };

        // The hero's HP at the end of each optimal turn: only 1 of T6's
        // shielded heavy thrust lands (6 - 5).
        private static readonly int[] OptimalHeroHp = { 10, 10, 10, 10, 10, 9, 9 };

        [UnityTest]
        public IEnumerator OptimalLineWinsAndEveryPreviewIsTheOrkDamage()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworkInitialization();
            yield return RunOptimalLine();
        }

        private static IEnumerator RunRearSpearmanHit()
        {
            var session = new Session();
            yield return session.Begin();
            bool observed = false;
            try
            {
                var rear = S00TutorialAction.Attack(2);
                yield return session.WaitUntilLegal(rear, "rear target on the opening turn");
                CollectionAssert.AreEqual(new[] { 7, 7, 7 }, session.EnemyHp());
                Assert.That(session.Defence.AttackTarget, Is.Zero);
                session.Defence.CycleAttackTarget(-1);
                Assert.That(session.Defence.AttackTarget, Is.EqualTo(2));
                Assert.That(session.Tutorial.HasCommitted, Is.False, "Changing target must not use a turn.");
                CollectionAssert.AreEqual(new[] { 7, 7, 7 }, session.EnemyHp());
                var attack = session.Hud.transform.Find("S00 ORK attack").GetComponent<Button>();
                Assert.That(attack.IsInteractable(), Is.True);
                attack.onClick.Invoke();
                yield return session.WaitForRecord(0);
                AssertRecord(session.Tutorial, 0, 0, rear);
                CollectionAssert.AreEqual(new[] { 7, 7, 5 }, session.EnemyHp(),
                    "The real attack button must hit only the selected rear spearman, even with both front ranks alive.");
                Debug.Log("S00_REAR_HIT_REGRESSION front=7 middle=7 rear=5 turn=0");
                observed = true;
            }
            finally
            {
                // Cleanup on assertion failure as well as on the completed probe.
                if (!observed)
                    session.Defence.Stop();
            }
            yield return session.StopAndAssertCleanup();
        }

        [UnityTest]
        public IEnumerator AttackOnlyLosesAndRetryRestoresTheTurnStart()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworkInitialization();
            yield return RunAttackOnlyWithRetries();
        }

        [UnityTest]
        public IEnumerator StopMidBattleLeavesNoTutorialStateInOrk()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworkInitialization();
            yield return RunRearSpearmanHit();
            yield return RunStopMidBattle();
        }

        [UnityTest]
        public IEnumerator StopWhileSpearmenSpawnReleasesThemAndAllowsReentry()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworkInitialization();
            yield return RunStopDuringSpawn();
        }

        private static IEnumerator RunStopDuringSpawn()
        {
            var entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(entrance != null, Is.True, "Bootstrap must expose its saved S00 entrance.");
            var party = entrance.GetComponent<OrkPartyBridge>();
            var defence = entrance.GetComponent<WhitewaterDefenseEncounter>();
            if (!party.enabled)
                party.enabled = true;
            float deadline = Time.realtimeSinceStartup + 35f;
            while (!party.IsReady && string.IsNullOrEmpty(party.InitializationError) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(party.IsReady, Is.True,
                "The ORK party must initialize: " + (party.InitializationError ?? "timeout"));
            Assert.That(party.Enemies.Count, Is.EqualTo(1));
            int registeredBefore = ORK.Game.Combatants.GetAll().Count;
            bool? completed = null;

            // Stop in the same frame in which Begin started spawning spearmen.
            Assert.That(defence.Begin(victory => completed = victory, null), Is.True);
            bool spawningAtStop = party.RosterChanging;
            defence.Stop();
            yield return AssertSpawnReleased(party, registeredBefore, $"same-frame stop (spawning={spawningAtStop})");

            // Stop once the first extra spearman is in, while the next one spawns.
            Assert.That(defence.Begin(victory => completed = victory, null), Is.True);
            deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (party.Enemies.Count < 2 && party.RosterChanging && Time.realtimeSinceStartup < deadline)
                yield return null;
            string midSpawn = $"enemies={party.Enemies.Count} spawning={party.RosterChanging}";
            defence.Stop();
            yield return AssertSpawnReleased(party, registeredBefore, "mid-spawn stop (" + midSpawn + ")");
            Assert.That(completed, Is.Null, "A stop never reports a result.");

            // Re-entry well inside the old 32 s roster lease starts the real battle.
            var session = new Session();
            yield return session.Begin();
            yield return session.StopAndAssertCleanup();
        }

        private static IEnumerator AssertSpawnReleased(OrkPartyBridge party, int registeredBefore, string context)
        {
            Assert.That(party.RosterChanging, Is.False, "Stop ends the abandoned roster change: " + context);
            Assert.That(party.Enemies.Count, Is.EqualTo(1), context);
            Assert.That(party.Enemies[0], Is.SameAs(party.Beast), context);
            Assert.That(party.EnemyGroup.GetGroup().Count, Is.EqualTo(1), context);
            CollectionAssert.AreEqual(new[] { party.Beast }, party.EnemyGroup.GetBattle(), context);
            Assert.That(party.BattleStarted, Is.False, context);
            // The half-spawned actor is destroyed with the others.
            yield return null;
            yield return null;
            for (int i = 1; i < OrkPartyBridge.MaxEnemyRoster; i++)
                Assert.That(GameObject.Find("ORK extra enemy " + i), Is.Null, context);
            Assert.That(ORK.Game.Combatants.GetAll().Count, Is.EqualTo(registeredBefore),
                "No spearman stays registered in ORK: " + context);
        }

        private static IEnumerator RunOptimalLine()
        {
            var session = new Session();
            yield return session.Begin();
            S00BridgeheadTutorial tutorial = session.Tutorial;
            var order = new HeroFirstRecorder(tutorial);
            var turnIndicator = new TurnIndicatorObserver(session);
            try
            {
                for (int turn = 0; turn < OptimalLine.Length; turn++)
                {
                    S00TutorialAction action = OptimalLine[turn];
                    yield return session.WaitUntilLegal(action, $"T{turn + 1}");
                    Assert.That(tutorial.State.Turn, Is.EqualTo(turn));
                    Assert.That(session.Readout.text,
                        Is.EqualTo(RpgUiLocalization.Get(tutorial.Rules.HintFor(tutorial.State))));
                    Assert.That(CombatLockBreakRuntimeDirector.Instance == null ||
                        !CombatLockBreakRuntimeDirector.Instance.IsBattleAttached, Is.True,
                        "The lock-break HUD never attaches to the bridgehead.");
                    if (turn == 1)
                    {
                        // A language switch in the middle of a turn re-renders the hint.
                        try
                        {
                            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                            // The spearman cards switch in the same call, not
                            // on the battle loop's next exchange.
                            Text cardName = session.Hud.transform
                                .Find("S00 enemy card 0/S00 enemy card 0 name").GetComponent<Text>();
                            Assert.That(cardName.text, Does.StartWith(string.Format(
                                RpgUiLocalization.Get("s00.tutorial.card.enemy", RpgUiLocalization.Chinese), 1)));
                            yield return null;
                            yield return null;
                            Assert.That(session.Readout.text, Is.EqualTo(
                                RpgUiLocalization.Get("s00.tutorial.hint.t2", RpgUiLocalization.Chinese)));
                            Assert.That(cardName.text, Does.StartWith(string.Format(
                                RpgUiLocalization.Get("s00.tutorial.card.enemy", RpgUiLocalization.Chinese), 1)));
                            turnIndicator.Sample("T2 chinese chooser");
                            float chineseDeadline = Time.realtimeSinceStartup + 5f;
                            while (turnIndicator.ChinesePlayerFrames == 0 &&
                                Time.realtimeSinceStartup < chineseDeadline)
                            {
                                yield return null;
                                turnIndicator.Sample("T2 chinese chooser");
                            }
                        }
                        finally
                        {
                            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        }
                        yield return null;
                        yield return null;
                        Assert.That(session.Readout.text, Is.EqualTo(
                            RpgUiLocalization.Get("s00.tutorial.hint.t2", RpgUiLocalization.English)));
                        Assert.That(tutorial.State.Turn, Is.EqualTo(1), "Switching language does not end the turn.");
                    }
                    if (turn == 3)
                        Assert.That(session.Shout.text,
                            Is.EqualTo(RpgUiLocalization.Get(tutorial.Rules.ShenLiTurn4ShoutKey)));
                    turnIndicator.Sample($"T{turn + 1} chooser");
                    int records = tutorial.History.Count;
                    Assert.That(session.Commit(action), Is.True, $"T{turn + 1} {action} must be accepted.");
                    yield return session.WaitForRecord(records, () => turnIndicator.Sample($"T{turn + 1} exchange"));
                    S00TutorialTurnRecord played = AssertRecord(tutorial, records, turn, action);
                    Assert.That(session.Hp(session.Hero), Is.EqualTo(OptimalHeroHp[turn]), played.LogLine);
                }

                yield return session.WaitForResult();
                Assert.That(session.Party.EncounterWon, Is.True, "Native ORK victory after the seventh turn.");
                Assert.That(session.Enemies.All(enemy => enemy.Status.IsDead), Is.True);
                // Read the real cards on the first presented frame, not after
                // the legacy pale trail would have had time to decay.
                yield return null;
                for (int i = 0; i < session.Enemies.Length; i++)
                {
                    string name = $"S00 enemy card {i}";
                    var track = (RectTransform)session.Hud.transform.Find($"{name}/{name} track");
                    Assert.That(track.sizeDelta.x, Is.GreaterThan(0f), $"Spearman {i + 1}: health track");
                    Assert.That(((RectTransform)track.Find($"{name} fill")).sizeDelta.x, Is.Zero,
                        $"Spearman {i + 1}: Down must clear the live fill");
                    Assert.That(((RectTransform)track.Find($"{name} lag")).sizeDelta.x, Is.Zero,
                        $"Spearman {i + 1}: Down must clear the delayed fill too");
                }
                Assert.That(tutorial.History.Last().Outcome, Is.EqualTo(S00TutorialOutcome.Win));
                Assert.That(tutorial.FallbackCount, Is.Zero, "Every spearman ran its scripted intent.");
                Assert.That(tutorial.DesyncCount, Is.Zero);
                order.AssertHeroFirst();
                turnIndicator.AssertObservedTransitions();
            }
            finally
            {
                order.Detach();
                turnIndicator.Detach();
            }

            yield return session.StopAndAssertCleanup();
            turnIndicator.AssertHiddenAfterCleanup();
        }

        private static IEnumerator RunAttackOnlyWithRetries()
        {
            var session = new Session();
            yield return session.Begin();
            S00BridgeheadTutorial tutorial = session.Tutorial;
            var order = new HeroFirstRecorder(tutorial);
            try
            {
                // Attack every turn and take the T4 sway instead of steadying:
                // the hero is left on 2, and on T5 the front spearman's thrust
                // knocks them off (tools/gameplay/s00_bridgehead_sim.py attack_only).
                for (int turn = 0; turn < 4; turn++)
                {
                    S00TutorialAction action = S00TutorialAction.Attack(turn < 3 ? 0 : 1);
                    yield return session.WaitUntilLegal(action, $"T{turn + 1}");
                    int records = tutorial.History.Count;
                    Assert.That(session.Commit(action), Is.True);
                    yield return session.WaitForRecord(records);
                    AssertRecord(tutorial, records, turn, action);
                }

                var expectedStart = new S00TutorialState(4, 2, 1, 5, 7, 0, 0);
                // Lose T5 three times; each retry restarts ORK at the same turn start.
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    S00TutorialAction losing = S00TutorialAction.Attack(1);
                    yield return session.WaitUntilLegal(losing, $"T5 attempt {attempt + 1}");
                    Assert.That(tutorial.State, Is.EqualTo(expectedStart),
                        $"Attempt {attempt + 1} starts at the T5 snapshot.");
                    Assert.That(session.Hp(session.Hero), Is.EqualTo(2));
                    CollectionAssert.AreEqual(new[] { 1, 5, 7 }, session.EnemyHp(),
                        $"ORK holds the snapshot HP on attempt {attempt + 1}.");
                    Assert.That(session.Enemies.All(enemy => !enemy.Status.IsDead), Is.True);
                    Assert.That(session.Party.Enemies.Count, Is.EqualTo(3), "A retry does not spawn spearmen.");
                    Assert.That(session.Party.EnemyGroup.GetGroup().Count, Is.EqualTo(3));
                    CollectionAssert.AreEqual(new[] { session.Hero }, session.Party.PlayerGroup.GetBattle());
                    CollectionAssert.AreEquivalent(new[] { session.Hero }.Concat(session.Enemies),
                        ORK.Game.Combatants.GetInBattle());

                    int records = tutorial.History.Count;
                    Assert.That(session.Commit(losing), Is.True);
                    yield return session.WaitForResult();
                    Assert.That(session.Party.EncounterFailed, Is.True, "ORK owns the defeat.");
                    yield return session.WaitForRecord(records);
                    S00TutorialTurnRecord lost = AssertRecord(tutorial, records, 4, losing);
                    Assert.That(lost.Outcome, Is.EqualTo(S00TutorialOutcome.Defeat), lost.LogLine);
                    Assert.That(tutorial.History.Count, Is.EqualTo(records + 1),
                        "One record per played turn, however often the turn is retried.");
                    yield return session.PressRetry();
                }

                // The fourth try reads the thrust and raises the shield.
                yield return session.WaitUntilLegal(S00TutorialAction.Shield, "T5 shield after retries");
                Assert.That(tutorial.State, Is.EqualTo(expectedStart));
                int beforeShield = tutorial.History.Count;
                Assert.That(session.Commit(S00TutorialAction.Shield), Is.True);
                yield return session.WaitForRecord(beforeShield);
                AssertRecord(tutorial, beforeShield, 4, S00TutorialAction.Shield);
                Assert.That(session.Hp(session.Hero), Is.EqualTo(2), "The shield stops the whole thrust.");
                Assert.That(tutorial.FallbackCount, Is.Zero);
                Assert.That(tutorial.DesyncCount, Is.Zero);
                order.AssertHeroFirst();
            }
            finally
            {
                order.Detach();
            }

            yield return session.StopAndAssertCleanup();
        }

        private static IEnumerator RunStopMidBattle()
        {
            var session = new Session();
            yield return session.Begin();
            S00BridgeheadTutorial tutorial = session.Tutorial;
            foreach (S00TutorialAction action in OptimalLine.Take(2))
            {
                yield return session.WaitUntilLegal(action, action.ToString());
                int records = tutorial.History.Count;
                Assert.That(session.Commit(action), Is.True);
                yield return session.WaitForRecord(records);
            }
            yield return session.WaitUntilLegal(S00TutorialAction.Attack(0), "T3");
            // The shielded thrust left spearman 1 off balance: an ORK variable,
            // not a copy in the HUD.
            Assert.That(session.Enemies[0].Variables.GetBool(S00BridgeheadTutorial.OffBalanceKey), Is.True);
            Assert.That(tutorial.State.IsOffBalance(0), Is.True);
            Assert.That(session.Party.BattleInProgress, Is.True);
            yield return session.StopAndAssertCleanup();
        }

        private static S00TutorialTurnRecord AssertRecord(S00BridgeheadTutorial tutorial, int index, int turn,
            S00TutorialAction action)
        {
            Assert.That(tutorial.History.Count, Is.GreaterThan(index), $"T{turn + 1} must finish in ORK.");
            S00TutorialTurnRecord played = tutorial.History[index];
            string context = played.LogLine;
            StringAssert.StartsWith(S00BridgeheadTutorial.TurnLogMarker + " t=" + (turn + 1) + " intents=", context);
            Assert.That(played.Turn, Is.EqualTo(turn), context);
            Assert.That(played.Action, Is.EqualTo(action.ToString()), context);
            // A lethal preview sums every hit, so it may exceed the HP the hero had left.
            if (played.Outcome == S00TutorialOutcome.Defeat)
                Assert.That(played.Preview, Is.GreaterThanOrEqualTo(played.HeroDelta), context);
            else
                Assert.That(played.HeroDelta, Is.EqualTo(played.Preview), "Preview == ORK hero delta: " + context);
            Assert.That(played.HeroDelta, Is.EqualTo(played.ExpectedHeroDelta), context);
            CollectionAssert.AreEqual(played.ExpectedEnemyDeltas, played.EnemyDeltas,
                "Rules == ORK enemy deltas: " + context);
            return played;
        }

        /// <summary>One bridgehead attempt on the Bootstrap entrance, without the prologue stage.</summary>
        private sealed class Session
        {
            public OrkPartyBridge Party;
            public WhitewaterDefenseEncounter Defence;
            public Combatant Hero;
            public Combatant[] Enemies;
            public S00BridgeheadTutorial Tutorial;
            public Canvas Hud;
            public Text Readout;
            public Text Shout;
            public bool? Completed;

            private int heroHpBefore;
            private int heroMaxBefore;
            private int beastHpBefore;
            private bool keepPrefabBefore;
            private int[] experienceBefore;
            private int inventoryBefore;
            private Combatant[] extras;
            private GameObject[] extraActors;

            public IEnumerator Begin()
            {
                var entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(entrance != null, Is.True, "Bootstrap must expose its saved S00 entrance.");
                Party = entrance.GetComponent<OrkPartyBridge>();
                Defence = entrance.GetComponent<WhitewaterDefenseEncounter>();
                Assert.That(Party, Is.Not.Null);
                Assert.That(Defence, Is.Not.Null);
                if (!Party.enabled)
                    Party.enabled = true;
                float deadline = Time.realtimeSinceStartup + 35f;
                while (!Party.IsReady && string.IsNullOrEmpty(Party.InitializationError) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Party.IsReady, Is.True,
                    "The ORK party must initialize: " + (Party.InitializationError ?? "timeout"));
                Assert.That(Party.Enemies.Count, Is.EqualTo(1), "Bootstrap starts with the saved spearman only.");

                Hero = Party.Members[0];
                heroHpBefore = Hero.Status[OrkPartyBridge.HealthStatusIndex].GetValue();
                heroMaxBefore = Hero.Status[OrkPartyBridge.HealthStatusIndex].GetMaxValue();
                beastHpBefore = Party.Beast.Status[OrkPartyBridge.HealthStatusIndex].GetValue();
                keepPrefabBefore = Party.Beast.Setting.Death.deathKeepPrefab;
                experienceBefore = Party.Members
                    .Select(member => member.Status[OrkPartyBridge.ExperienceStatus].GetValue()).ToArray();
                inventoryBefore = InventoryQuantity(Hero);

                Assert.That(Defence.Begin(victory => Completed = victory, null), Is.True);
                Tutorial = Defence.Tutorial;
                Assert.That(Tutorial, Is.Not.Null, "Begin creates the tutorial director.");
                Hud = entrance.GetComponentsInChildren<Canvas>(true).Single(canvas => canvas.name == HudName);
                Readout = Hud.transform.Find("S00 bridge defence readout").GetComponent<Text>();
                Shout = Hud.transform.Find("S00 tutorial shout").GetComponent<Text>();

                deadline = Time.realtimeSinceStartup + 20f;
                while (!Party.BattleInProgress && Defence.IsActive && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Party.BattleInProgress, Is.True, "The three-spearman ORK battle must start.");
                Assert.That(Party.Enemies.Count, Is.EqualTo(3));
                Enemies = Party.Enemies.ToArray();

                // Exercise the production ORK-to-turn-snapshot path, not only a
                // fake IRpgBattleTurnSource: all three spawned spearmen must be
                // represented in the count consumed by the turn banner.
                RpgBattleTurn liveTurn = RpgBattleTurn.FromParty(Party, -1);
                Assert.That(liveTurn.EnemyCount, Is.EqualTo(S00TutorialState.EnemyCount),
                    "The live ORK turn snapshot must count every S00 spearman.");
                extras = Enemies.Skip(1).ToArray();
                extraActors = extras.Select(enemy => enemy.GameObject).ToArray();
                CollectionAssert.AreEquivalent(new[] { Hero }.Concat(Enemies), ORK.Game.Combatants.GetInBattle());
                CollectionAssert.AreEqual(new[] { Hero }, Party.PlayerGroup.GetBattle(), "S00 is a solo fight.");
                Assert.That(Tutorial.IsAttached && Tutorial.IsPrepared, Is.True);
            }

            public int Hp(Combatant combatant) => combatant.Status.IsDead
                ? 0 : combatant.Status[OrkPartyBridge.HealthStatusIndex].GetValue();

            public int[] EnemyHp() => Enemies.Select(Hp).ToArray();

            private bool CanCommit(S00TutorialAction action)
            {
                switch (action.Kind)
                {
                    case S00TutorialActionKind.Shield: return Defence.CanShield;
                    case S00TutorialActionKind.Steady: return Defence.CanSteady;
                    default: return Defence.CanAttackTarget(action.Target);
                }
            }

            public bool Commit(S00TutorialAction action)
            {
                switch (action.Kind)
                {
                    case S00TutorialActionKind.Shield: return Defence.TryShield();
                    case S00TutorialActionKind.Steady: return Defence.TrySteady();
                    default: return Defence.TryAttackTarget(action.Target);
                }
            }

            public IEnumerator WaitUntilLegal(S00TutorialAction action, string context)
            {
                float deadline = Time.realtimeSinceStartup + WaitSeconds;
                while (!CanCommit(action) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                // The HUD refreshes its hint in the frame after the chooser opens.
                yield return null;
                Assert.That(CanCommit(action), Is.True,
                    $"{action} must be a live command at {context}. InProgress={Party.BattleInProgress}, " +
                    $"Choosing={Party.ChoosingRescuerIndex}, State={Tutorial.State}.");
            }

            public IEnumerator WaitForRecord(int countBefore, System.Action onFrame = null)
            {
                float deadline = Time.realtimeSinceStartup + WaitSeconds;
                while (Tutorial.History.Count <= countBefore && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    onFrame?.Invoke();
                }
            }

            public IEnumerator WaitForResult()
            {
                float deadline = Time.realtimeSinceStartup + WaitSeconds;
                while (!Party.EncounterWon && !Party.EncounterFailed && Time.realtimeSinceStartup < deadline)
                    yield return null;
            }

            public IEnumerator PressRetry()
            {
                Button retry = Hud.transform.Find("S00 ORK retry").GetComponent<Button>();
                float deadline = Time.realtimeSinceStartup + WaitSeconds;
                while (!(retry.gameObject.activeInHierarchy && retry.IsInteractable()) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(retry.gameObject.activeInHierarchy, Is.True, "A defeat offers Retry.");
                retry.onClick.Invoke();
                yield return null;
                Assert.That(retry.gameObject.activeSelf, Is.False, "Retry is consumed once.");
            }

            public IEnumerator StopAndAssertCleanup()
            {
                Defence.Stop();
                yield return null;
                yield return null;
                Assert.That(Completed, Is.Null, "An external stop must not report a result.");
                Assert.That(Defence.IsActive, Is.False);
                Assert.That(Defence.Tutorial, Is.Null);
                Assert.That(Party.BattleStarted, Is.False);
                Assert.That(ORK.Game.Combatants.GetInBattle().Count, Is.EqualTo(0));
                Assert.That(Party.Enemies.Count, Is.EqualTo(1), "Stop releases the extra spearmen.");
                Assert.That(Party.Enemies[0], Is.SameAs(Party.Beast));
                Assert.That(Party.EnemyGroup.GetGroup().Count, Is.EqualTo(1));
                CollectionAssert.AreEqual(new[] { Party.Beast }, Party.EnemyGroup.GetBattle(),
                    "The enemy battle group is the saved spearman again.");
                List<Combatant> registered = ORK.Game.Combatants.GetAll();
                foreach (Combatant extra in extras)
                    Assert.That(registered.Contains(extra), Is.False, "A released spearman leaves ORK.");
                foreach (GameObject actor in extraActors)
                    Assert.That(actor == null, Is.True, "A released spearman's actor is destroyed.");
                Assert.That(Party.PlayerGroup.GetBattle().Count, Is.EqualTo(3), "Stop restores the native party.");
                Assert.That(Hero.Status.IsDead || Party.Beast.Status.IsDead, Is.False);
                Assert.That(Hero.Status[OrkPartyBridge.HealthStatusIndex].GetMaxValue(), Is.EqualTo(heroMaxBefore));
                Assert.That(Hero.Status[OrkPartyBridge.HealthStatusIndex].GetValue(), Is.EqualTo(heroHpBefore));
                Assert.That(Party.Beast.Status[OrkPartyBridge.HealthStatusIndex].GetValue(), Is.EqualTo(beastHpBefore));
                Assert.That(Party.Beast.Setting.Death.deathKeepPrefab, Is.EqualTo(keepPrefabBefore));
                CollectionAssert.AreEqual(experienceBefore, Party.Members
                    .Select(member => member.Status[OrkPartyBridge.ExperienceStatus].GetValue()).ToArray(),
                    "The tutorial must not change ORK experience.");
                Assert.That(InventoryQuantity(Hero), Is.EqualTo(inventoryBefore),
                    "The tutorial must not change the ORK inventory.");
                foreach (Combatant combatant in Party.Members.Concat(Enemies))
                    Assert.That(S00VariableKeys(combatant), Is.Empty,
                        "No rpg.combat.s00.* variable may survive the encounter.");
                Assert.That(Hud == null, Is.True, "Stop retires the bridgehead HUD.");
            }
        }

        /// <summary>
        /// Records the order the tutorial resolves actions in: the hero's
        /// command must land before any spearman's intent every turn, and
        /// each spearman lands at most one hit. The spearmen's own order is
        /// logged, not asserted: ORK may run them in its turn order, and
        /// ResolveEnemy gives the same result in any order (see there).
        /// </summary>
        private sealed class HeroFirstRecorder
        {
            private readonly S00BridgeheadTutorial tutorial;
            private readonly List<List<string>> turns = new List<List<string>> { new List<string>() };

            public HeroFirstRecorder(S00BridgeheadTutorial tutorial)
            {
                this.tutorial = tutorial;
                tutorial.TurnStarted += OnTurnStarted;
                tutorial.HeroActed += OnHeroActed;
                tutorial.EnemyActed += OnEnemyActed;
            }

            public void Detach()
            {
                tutorial.TurnStarted -= OnTurnStarted;
                tutorial.HeroActed -= OnHeroActed;
                tutorial.EnemyActed -= OnEnemyActed;
            }

            private void OnTurnStarted() => turns.Add(new List<string>());
            private void OnHeroActed(S00TutorialAction action) => turns[turns.Count - 1].Add("H");
            private void OnEnemyActed(int index, S00TutorialEnemyResolution resolution) =>
                turns[turns.Count - 1].Add("E" + index);

            public void AssertHeroFirst()
            {
                var played = turns.Where(tokens => tokens.Count > 0).ToList();
                bool enemiesInIndexOrder = played.All(tokens =>
                {
                    var enemyOrder = tokens.Where(token => token[0] == 'E').ToList();
                    return enemyOrder.SequenceEqual(enemyOrder.OrderBy(token => token, System.StringComparer.Ordinal));
                });
                // Evidence first, so a failed assertion still leaves the order in the log.
                Debug.Log($"RPG_S00_TUTORIAL_ORDER enemiesInIndexOrder={enemiesInIndexOrder} " +
                    string.Join(" | ", played.Select(tokens => string.Join(",", tokens))));
                Assert.That(played, Is.Not.Empty);
                foreach (List<string> tokens in played)
                {
                    string label = string.Join(",", tokens);
                    Assert.That(tokens[0], Is.EqualTo("H"), $"The hero acts first: [{label}]");
                    Assert.That(tokens.Count(token => token == "H"), Is.EqualTo(1), $"One hero action: [{label}]");
                    Assert.That(tokens.Where(token => token[0] == 'E').Distinct().Count(),
                        Is.EqualTo(tokens.Count(token => token[0] == 'E')), $"One hit per spearman: [{label}]");
                }
            }
        }

        /// <summary>
        /// Passively observes what <see cref="RpgBattleTurnIndicatorDirector"/>
        /// actually renders across live S00 frames without calling
        /// RefreshLiveBattleState(), correlating each frame against independent
        /// ORK chooser/action state, <see cref="S00BridgeheadTutorial.EnemyActed"/>,
        /// and <see cref="RpgBattleCinematicsOverlayDirector.IsPlayingStinger"/>.
        /// </summary>
        private sealed class TurnIndicatorObserver
        {
            private readonly Session session;
            private readonly RpgBattleTurnIndicatorDirector indicator;
            private readonly HashSet<int> observedEnemySlots = new HashSet<int>();
            private readonly HashSet<string> observedEnemyLabels = new HashSet<string>(System.StringComparer.Ordinal);
            private int lastActedEnemySlot = -1;
            private bool hasAcquiredEncounter;
            private bool prevStingerPlaying;
            private int sampledFrames;
            private int stingerFrames;
            private int stingerHiddenFrames;
            private int playerPhaseFrames;
            private int chinesePlayerFrames;

            public int ChinesePlayerFrames => chinesePlayerFrames;
            private bool observedPlayerPhaseAfterEnemy;

            public TurnIndicatorObserver(Session session)
            {
                this.session = session;
                indicator = RpgBattleTurnIndicatorDirector.Instance;
                Assert.That(indicator, Is.Not.Null,
                    "Bootstrap Play Mode must initialize RpgBattleTurnIndicatorDirector.");
                session.Tutorial.EnemyActed += OnEnemyActed;
                session.Tutorial.HeroActed += OnHeroActed;
                session.Tutorial.TurnStarted += OnTurnStarted;
            }

            public void Detach()
            {
                session.Tutorial.EnemyActed -= OnEnemyActed;
                session.Tutorial.HeroActed -= OnHeroActed;
                session.Tutorial.TurnStarted -= OnTurnStarted;
            }

            private void OnEnemyActed(int enemyIndex, S00TutorialEnemyResolution resolution) =>
                lastActedEnemySlot = enemyIndex;

            private void OnHeroActed(S00TutorialAction action) => lastActedEnemySlot = -1;

            private void OnTurnStarted() => lastActedEnemySlot = -1;

            public void Sample(string context)
            {
                sampledFrames++;

                var cinematics = RpgBattleCinematicsOverlayDirector.Instance;
                bool stingerPlaying = cinematics != null && cinematics.IsPlayingStinger;
                if (stingerPlaying)
                {
                    stingerFrames++;
                    if (prevStingerPlaying)
                    {
                        Assert.That(indicator.CurrentPhase, Is.EqualTo(BattleTurnPhase.Hidden),
                            $"Turn indicator must stay hidden during battle stinger ({context}).");
                        Assert.That(indicator.IsIndicatorVisible, Is.False,
                            $"Turn indicator canvas must stay hidden during battle stinger ({context}).");
                        stingerHiddenFrames++;
                    }
                    prevStingerPlaying = true;
                    return;
                }

                prevStingerPlaying = false;

                if (!session.Defence.isActiveAndEnabled || !session.Defence.IsActive ||
                    !session.Defence.BattleInProgress)
                {
                    if (hasAcquiredEncounter)
                    {
                        Assert.That(indicator.CurrentPhase, Is.EqualTo(BattleTurnPhase.Hidden),
                            $"Turn indicator must hide once S00 battle is no longer in progress ({context}).");
                        Assert.That(indicator.IsIndicatorVisible, Is.False,
                            $"Turn indicator canvas must hide once S00 battle is no longer in progress ({context}).");
                    }
                    return;
                }

                if (indicator.IsIndicatorVisible)
                    hasAcquiredEncounter = true;

                int liveOrkEnemySlot = ObserveLiveActingEnemySlot(session.Enemies);
                int expectedEnemySlot = liveOrkEnemySlot;
                if (expectedEnemySlot < 0 && session.Defence.ChoosingRescuerIndex < 0 &&
                    lastActedEnemySlot >= 0 && lastActedEnemySlot < session.Enemies.Length &&
                    session.Enemies[lastActedEnemySlot] != null && !session.Enemies[lastActedEnemySlot].Status.IsDead)
                {
                    expectedEnemySlot = lastActedEnemySlot;
                }

                if (indicator.CurrentPhase == BattleTurnPhase.EnemyPhase)
                {
                    Assert.That(indicator.IsIndicatorVisible, Is.True,
                        $"Turn indicator canvas must be visible during EnemyPhase ({context}).");
                    for (int i = 0; i < session.Enemies.Length; i++)
                    {
                        if (session.Enemies[i] != null && session.Enemies[i].Status.IsDead)
                        {
                            string deadLabel = $"ENEMY {i + 1}/{session.Enemies.Length}";
                            Assert.That(indicator.CurrentLabel, Is.Not.EqualTo(deadLabel),
                                $"Dead spearman slot {i + 1} must never own the displayed EnemyPhase ({context}).");
                        }
                    }

                    Assert.That(expectedEnemySlot, Is.GreaterThanOrEqualTo(0),
                        $"Displayed EnemyPhase '{indicator.CurrentLabel}' must correspond to a live enemy slot ({context}).");
                    string expectedLabel = $"ENEMY {expectedEnemySlot + 1}/{session.Enemies.Length}";
                    Assert.That(indicator.CurrentLabel, Is.EqualTo(expectedLabel),
                        $"Turn indicator label must match live S00 enemy slot ({context}).");
                    observedEnemySlots.Add(expectedEnemySlot);
                    observedEnemyLabels.Add(expectedLabel);
                }
                else if (indicator.CurrentPhase == BattleTurnPhase.PlayerPhase)
                {
                    Assert.That(indicator.IsIndicatorVisible, Is.True,
                        $"Turn indicator canvas must be visible during PlayerPhase ({context}).");
                    Assert.That(session.Defence.ChoosingRescuerIndex, Is.GreaterThanOrEqualTo(0),
                        $"PlayerPhase must only appear while the hero chooser is active ({context}).");
                    bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                    string expectedPlayerLabel = chinese ? "我方行动" : "PLAYER PHASE";
                    Assert.That(indicator.CurrentLabel, Is.EqualTo(expectedPlayerLabel),
                        $"Turn indicator PlayerPhase label must respect active language ({context}).");
                    playerPhaseFrames++;
                    if (chinese)
                        chinesePlayerFrames++;
                    if (observedEnemySlots.Count > 0)
                        observedPlayerPhaseAfterEnemy = true;
                }
                else if (hasAcquiredEncounter)
                {
                    Assert.That(expectedEnemySlot, Is.LessThan(0),
                        $"Acquired turn indicator must not stay Hidden while enemy slot {expectedEnemySlot + 1} is active ({context}).");
                    Assert.That(session.Defence.ChoosingRescuerIndex, Is.LessThan(0),
                        $"Acquired turn indicator must not stay Hidden while hero chooser is open ({context}).");
                }
            }

            public void AssertObservedTransitions()
            {
                string labels = string.Join(", ",
                    observedEnemyLabels.OrderBy(label => label, System.StringComparer.Ordinal));
                Debug.Log($"RPG_S00_TURN_INDICATOR_SAMPLES frames={sampledFrames} stingerFrames={stingerFrames} " +
                    $"stingerHiddenFrames={stingerHiddenFrames} playerFrames={playerPhaseFrames} " +
                    $"chinesePlayerFrames={chinesePlayerFrames} playerAfterEnemy={observedPlayerPhaseAfterEnemy} " +
                    $"enemyLabels=[{labels}]");
                Assert.That(stingerHiddenFrames, Is.GreaterThan(0),
                    "S00 optimal line must positively exercise battle stinger suppression.");
                Assert.That(chinesePlayerFrames, Is.GreaterThan(0),
                    $"S00 optimal line must positively observe the Chinese PlayerPhase label during T2; " +
                    $"playerFrames={playerPhaseFrames}, stingerFrames={stingerFrames}, stingerHiddenFrames={stingerHiddenFrames}.");
                Assert.That(observedEnemyLabels, Is.Not.Empty,
                    "S00 optimal line must display at least one live EnemyPhase turn indicator label.");
                Assert.That(observedEnemySlots.Any(slot => slot > 0), Is.True,
                    $"S00 optimal line must display a later enemy slot beyond ENEMY 1/3; observed=[{labels}].");
                Assert.That(observedPlayerPhaseAfterEnemy, Is.True,
                    $"S00 optimal line must naturally return to PlayerPhase after an EnemyPhase; " +
                    $"playerFrames={playerPhaseFrames}, enemyLabels=[{labels}].");
            }

            public void AssertHiddenAfterCleanup()
            {
                Assert.That(indicator.CurrentPhase, Is.EqualTo(BattleTurnPhase.Hidden),
                    "Turn indicator must naturally return to Hidden after S00 encounter cleanup.");
                Assert.That(indicator.IsIndicatorVisible, Is.False,
                    "Turn indicator canvas must naturally hide after S00 encounter cleanup.");
                Assert.That(indicator.CurrentLabel, Is.Empty,
                    "Turn indicator label must clear after S00 encounter cleanup.");
            }

            private static int ObserveLiveActingEnemySlot(Combatant[] enemies)
            {
                if (enemies == null)
                    return -1;
                for (int i = 0; i < enemies.Length; i++)
                {
                    Combatant enemy = enemies[i];
                    if (enemy != null && !enemy.Status.IsDead && enemy.Actions != null && enemy.Actions.IsChoosing)
                        return i;
                }
                for (int i = 0; i < enemies.Length; i++)
                {
                    Combatant enemy = enemies[i];
                    if (enemy != null && !enemy.Status.IsDead && enemy.Actions != null &&
                        IsLiveEnemyTurnAction(enemy.Actions.Current))
                        return i;
                }
                return -1;
            }

            private static bool IsLiveEnemyTurnAction(BaseAction action)
            {
                return action != null &&
                    !action.IsType(ActionType.Death) &&
                    !action.IsType(ActionType.Join) &&
                    !action.IsType(ActionType.ChangeMember) &&
                    !action.IsType(ActionType.GridMove);
            }
        }

        private static int InventoryQuantity(Combatant combatant)
        {
            var inventory = combatant.Inventory;
            int total = 0;
            foreach (IShortcut item in inventory.Items.GetAll())
                total += item.Quantity;
            foreach (IShortcut item in inventory.Equipment.GetAll())
                total += item.Quantity;
            foreach (IShortcut item in inventory.Currencies.GetAll())
                total += item.Quantity;
            return total;
        }

        private static List<string> S00VariableKeys(Combatant combatant)
        {
            var keys = new List<string>();
            VariableHandler variables = combatant.Variables;
            keys.AddRange(variables.GetIntKeys());
            keys.AddRange(variables.GetFloatKeys());
            keys.AddRange(variables.GetBoolKeys());
            keys.AddRange(variables.GetStringKeys());
            return keys.Where(key => key != null && key.StartsWith(S00BridgeheadTutorial.VariablePrefix)).ToList();
        }

        private static IEnumerator WaitForFrameworkInitialization()
        {
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized, Is.True, "Makinom did not finish loading the saved project.");
            Assert.That(ORK.Initialized, Is.True, "ORK did not initialize from the saved Bootstrap scene.");
            languageBeforeTest = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
        }

        [UnityTearDown]
        public IEnumerator RestoreEditMode()
        {
            if (EditorApplication.isPlaying && languageBeforeTest != null)
            {
                RpgUiLocalization.SetLanguage(languageBeforeTest);
                languageBeforeTest = null;
            }
            if (EditorApplication.isPlaying)
            {
                var entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
                var defence = entrance != null ? entrance.GetComponent<WhitewaterDefenseEncounter>() : null;
                var party = entrance != null ? entrance.GetComponent<OrkPartyBridge>() : null;
                try
                {
                    if (defence != null && defence.IsActive)
                        defence.Stop();
                }
                catch (System.Exception error)
                {
                    Debug.LogWarning("S00 tutorial teardown could not stop the defence: " + error.Message);
                }
                try
                {
                    if (party != null && party.IsReady && !party.BattleStarted && !party.RosterChanging)
                        party.ReleaseExtraEnemies();
                }
                catch (System.Exception error)
                {
                    Debug.LogWarning("S00 tutorial teardown could not release enemies: " + error.Message);
                }
            }

            if (EditorApplication.isPlaying && ORK.Initialized &&
                ORK.Game.Combatants.GetInBattle().Count > 0)
            {
                ORK.Game.Combatants.EndBattle();
                yield return null;
            }

            if (EditorApplication.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
