using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// The M02 night fight at Qi Que's warehouse (FUN-001,
    /// docs/gameplay/STORY_ENCOUNTERS.md). The counts are the ones
    /// tools/gameplay/m02_warehouse_fight_sim.py prints; they say how many
    /// ways there are to win, not whether the fight is fun.
    /// </summary>
    public sealed class M02WarehouseFightTests
    {
        private const int You = M02WarehouseFight.You;
        private const int Qi = M02WarehouseFight.QiQue;
        private const int Lead = M02WarehouseFight.ThiefLead;
        private const int A = M02WarehouseFight.ThiefA;
        private const int B = M02WarehouseFight.ThiefB;

        private static RpgSkirmishCommand S(int enemy) => RpgSkirmishCommand.Strike(enemy);
        private static RpgSkirmishCommand Sp(int target) => RpgSkirmishCommand.Special(target);

        // ---- Rules ----------------------------------------------------------

        /// <summary>Clear both thieves, call the lead's heavy swings, then drive him off.</summary>
        public static RpgSkirmishCommand[] ClearFirst(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            switch (state.Round)
            {
                case 0: return new[] { S(A), S(A) };
                case 1: return new[] { S(B), Sp(Lead) };
                case 2: return new[] { S(B), S(B) };
                case 3: return new[] { S(Lead), Sp(Lead) };
                default: return new[] { S(Lead), S(Lead) };
            }
        }

        /// <summary>Open on the screened lead, then the same calls.</summary>
        public static RpgSkirmishCommand[] LeadFirst(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            switch (state.Round)
            {
                case 0: return new[] { S(Lead), S(A) };
                case 1: return new[] { S(A), Sp(Lead) };
                case 2: return new[] { S(B), S(B) };
                case 3: return new[] { S(Lead), Sp(Lead) };
                default: return new[] { S(Lead), S(Lead) };
            }
        }

        /// <summary>Stand in front of Qi Que for the second heavy swing instead of calling it.</summary>
        public static RpgSkirmishCommand[] CoverHer(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            switch (state.Round)
            {
                case 0: return new[] { S(A), S(A) };
                case 1: return new[] { S(Lead), Sp(Lead) };
                case 2: return new[] { S(B), S(B) };
                case 3: return new[] { Sp(Qi), S(Lead) };
                default: return new[] { S(Lead), S(Lead) };
            }
        }

        /// <summary>Both strike the first thief standing: the lead, screened.</summary>
        public static RpgSkirmishCommand[] FirstInSight(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            int first = 0;
            while (!state.IsEnemyUp(first)) first++;
            return new[] { S(first), S(first) };
        }

        private static RpgSkirmishState Play(RpgSkirmishRules rules,
            Func<RpgSkirmishRules, RpgSkirmishState, RpgSkirmishCommand[]> line)
        {
            RpgSkirmishState state = rules.Initial();
            while (rules.OutcomeOf(state) == RpgSkirmishOutcome.Ongoing && state.Round < 30)
            {
                RpgSkirmishCommand[] commands = line(rules, state);
                for (int ally = 0; ally < commands.Length; ally++)
                    if (state.IsAllyUp(ally))
                        Assert.That(rules.IsLegal(state, ally, commands[ally]), Is.True,
                            $"{commands[ally]} for ally {ally} in {state}");
                state = rules.Step(state, commands).Next;
            }
            return state;
        }

        [Test]
        public void YouAndQiQueFaceThreeThievesWithALead()
        {
            RpgSkirmishRules rules = M02WarehouseFight.CreateRules();
            Assert.That(rules.Allies.Count, Is.EqualTo(2));
            Assert.That(rules.Enemies.Count, Is.EqualTo(3));
            Assert.That(rules.Enemies.Count, Is.LessThanOrEqualTo(OrkPartyRoster.MaxEnemySize));
            Assert.That(rules.Leader, Is.EqualTo(Lead));
            Assert.That(rules.Allies[You].Special, Is.EqualTo(RpgSkirmishSpecial.Cover),
                "Standing in front of someone is the move the bridgehead taught.");
            Assert.That(rules.Allies[Qi].Special, Is.EqualTo(RpgSkirmishSpecial.CallOut));
            RpgSkirmishState start = rules.Initial();
            Assert.That(rules.BeatFor(start, Lead).Kind, Is.EqualTo(RpgSkirmishBeatKind.Rally),
                "The lead winds up on the first card, so the heavy swing can be read a round ahead.");
            RpgSkirmishState second = new RpgSkirmishState(1, new[] { 12, 7 }, new[] { 9, 5, 5 }, new[] { -2, -2 });
            Assert.That(rules.BeatFor(second, Lead).Target, Is.EqualTo(Qi));
            Assert.That(rules.BeatFor(second, Lead).Damage, Is.GreaterThan(rules.Allies[Qi].MaxHp),
                "Unanswered, the heavy swing drives Qi Que off.");
        }

        [Test]
        public void ClearingTheThievesFirstWinsInFiveWithEveryoneStanding()
        {
            RpgSkirmishRules rules = M02WarehouseFight.CreateRules();
            RpgSkirmishState end = Play(rules, ClearFirst);
            Assert.That(rules.OutcomeOf(end), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(end.Round, Is.EqualTo(5));
            Assert.That(end.AllyHp(You), Is.EqualTo(8));
            Assert.That(end.AllyHp(Qi), Is.EqualTo(3));
        }

        [Test]
        public void PressingTheLeadFirstAlsoWinsButCostsYouMore()
        {
            RpgSkirmishRules rules = M02WarehouseFight.CreateRules();
            RpgSkirmishState end = Play(rules, LeadFirst);
            Assert.That(rules.OutcomeOf(end), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(end.Round, Is.EqualTo(5));
            Assert.That(end.AllyHp(You), Is.EqualTo(4));
            Assert.That(end.AllyHp(Qi), Is.EqualTo(3));
        }

        [Test]
        public void StandingInFrontOfQiQueIsAThirdWay()
        {
            RpgSkirmishRules rules = M02WarehouseFight.CreateRules();
            RpgSkirmishState end = Play(rules, CoverHer);
            Assert.That(rules.OutcomeOf(end), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(end.Round, Is.EqualTo(5));
            Assert.That(end.AllyHp(You), Is.EqualTo(3));
            Assert.That(end.AllyHp(Qi), Is.EqualTo(3));
        }

        [Test]
        public void StrikingTheFirstThiefInSightLosesOnRoundThree()
        {
            RpgSkirmishRules rules = M02WarehouseFight.CreateRules();
            RpgSkirmishState end = Play(rules, FirstInSight);
            Assert.That(rules.OutcomeOf(end), Is.EqualTo(RpgSkirmishOutcome.Lost));
            Assert.That(end.Round, Is.EqualTo(3));
        }

        // Every strike-only sequence for eight rounds: some win, none with Qi Que still up.
        [Test]
        public void WithoutACallOrCoverQiQueIsAlwaysDrivenOff()
        {
            RpgSkirmishRules rules = M02WarehouseFight.CreateRules();
            int wins = 0, winsWithBoth = 0;
            var stack = new Stack<RpgSkirmishState>();
            var seen = new HashSet<RpgSkirmishState>();
            stack.Push(rules.Initial());
            while (stack.Count > 0)
            {
                RpgSkirmishState state = stack.Pop();
                if (state.Round >= 8 || !seen.Add(state)) continue;
                foreach (RpgSkirmishCommand you in Strikes(state))
                {
                    var qiOptions = state.IsAllyUp(Qi) ? Strikes(state) : new List<RpgSkirmishCommand> { S(0) };
                    foreach (RpgSkirmishCommand qi in qiOptions)
                    {
                        RpgSkirmishStep step = rules.Step(state, new[] { you, qi });
                        if (step.Outcome == RpgSkirmishOutcome.Won)
                        {
                            wins++;
                            if (step.Next.IsAllyUp(You) && step.Next.IsAllyUp(Qi)) winsWithBoth++;
                        }
                        else if (step.Outcome == RpgSkirmishOutcome.Ongoing)
                        {
                            stack.Push(step.Next);
                        }
                    }
                }
            }
            Assert.That(wins, Is.GreaterThan(0), "Plain strikes can still win, the hard way.");
            Assert.That(winsWithBoth, Is.Zero, "Keeping Qi Que on her feet takes a call or standing in front of her.");
        }

        private static List<RpgSkirmishCommand> Strikes(RpgSkirmishState state)
        {
            var list = new List<RpgSkirmishCommand>();
            for (int e = 0; e < state.EnemyCount; e++)
                if (state.IsEnemyUp(e)) list.Add(S(e));
            return list;
        }

        [Test]
        public void EveryNameAndLineIsTranslated()
        {
            RpgSkirmishCopy copy = M02WarehouseFight.Copy;
            var keys = new List<string> { copy.TitleKey, copy.ObjectiveKey, copy.WonKey, copy.LostKey, copy.BackOffKey, copy.CancelKey };
            RpgSkirmishRules rules = M02WarehouseFight.CreateRules();
            foreach (RpgSkirmishAlly ally in rules.Allies) keys.Add(ally.NameKey);
            foreach (RpgSkirmishEnemy enemy in rules.Enemies) keys.Add(enemy.NameKey);
            foreach (string key in keys)
            {
                string zh = RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);
                string en = RpgUiLocalization.Get(key, RpgUiLocalization.English);
                Assert.That(zh, Is.Not.EqualTo(key), key);
                Assert.That(en, Is.Not.EqualTo(key), key);
                Assert.That(zh, Is.Not.EqualTo(en), key);
            }
        }

        [Test]
        public void WithoutAnOrkSceneTheFightIsUnavailableAndTheNightGoesOn()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("M02 warehouse without ORK");
            M02WarehouseFight fight = null;
            var outcomes = new List<M02WarehouseFightOutcome>();
            try
            {
                LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("Story skirmish unavailable"));
                fight = new M02WarehouseFight(root.transform, outcomes.Add);
                Assert.That(fight.IsAvailable, Is.False, "The opening host skips a fight that cannot run.");
                Assert.That(fight.Runner.Phase, Is.EqualTo(RpgSkirmishPhase.Unavailable));
                fight.View.Commands[0].onClick.Invoke();
                Assert.That(fight.IsDisposed, Is.True);
                CollectionAssert.AreEqual(new[] { M02WarehouseFightOutcome.Cancelled }, outcomes);
            }
            finally
            {
                fight?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ---- Real ORK -------------------------------------------------------

        internal static void CaptureFight(RpgSkirmishView view, string stage)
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
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, $"m02-warehouse-fight-{stage}-{suffix}-16x9", 960, 540);
                    view.LayoutForViewportAspect(450f / 1000f);
                    view.Refresh();
                    Canvas.ForceUpdateCanvases();
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, $"m02-warehouse-fight-{stage}-{suffix}-portrait", 450, 1000);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                view.LayoutForViewportAspect(originalAspect);
                view.Refresh();
            }
        }

        private static UnityEngine.UI.Text[] Popups(RpgSkirmishView view) =>
            view.Arena.GetComponentsInChildren<UnityEngine.UI.Text>().Where(t => t.gameObject.name == "Skirmish popup").ToArray();

        [Test]
        public void TheWarehouseIsDrawnFromTheTownArtNotPlainBlocks()
        {
            RpgStageAtlas town = RpgStageAtlas.Load(RpgStageAtlas.LinchaoTexturePath, RpgStageAtlas.LinchaoDataPath);
            try
            {
                Assert.That(town, Is.Not.Null);
                RpgSkirmishArena arena = M02WarehouseFight.CreateArena(RpgPixelArtManifest.LoadDefault(), town);
                Assert.That(arena.BackWall, Is.Not.Null, "the warehouse front");
                Assert.That(arena.GroundTile, Is.Not.Null, "the plank floor");
                Assert.That(arena.Overhead, Is.Not.Null, "the lanterns");
                Assert.That(arena.PropSprites, Has.All.Not.Null, "barrel and sacks");
                Assert.That(arena.Sheltered, Has.Length.EqualTo(1).And.All.Not.Null, "Qi Que's marked crates");
                Assert.That(arena.Cover, Is.Not.Null);
                Assert.That(arena.Goal, Is.Not.Null, "the lane's lantern pole");
                Assert.That(arena.EnemySprites, Has.All.Not.Null);
                Assert.That(arena.EnemySprites[Lead], Is.Not.SameAs(arena.EnemySprites[A]), "The lead looks unlike his two hands.");
                Assert.That(arena.EnemySprites[A], Is.Not.SameAs(arena.EnemySprites[B]));
                Assert.That(arena.EnemySprites, Has.None.SameAs(RpgPixelArtManifest.LoadDefault().BridgeGuardIdle),
                    "Night thieves are not armoured spearmen.");
            }
            finally
            {
                town?.Dispose();
            }
        }

        private static IEnumerator WaitForFrameworks()
        {
            Assert.That(EditorApplication.isPlaying, Is.True, "Enter Play Mode from the test method itself.");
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

        /// <summary>Waits for the fight to start, then plays <paramref name="line"/> until ORK ends it.</summary>
        internal static IEnumerator FightThrough(M02WarehouseFight fight,
            Func<RpgSkirmishRules, RpgSkirmishState, RpgSkirmishCommand[]> line, bool viaUi)
        {
            RpgSkirmishRunner runner = fight.Runner;
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading,
                45, "the ORK party", runner);
            Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                "the first chooser", runner);
            yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[0].gameObject.activeSelf, 5,
                "the first commands", runner);
            yield return RC05MountainSkirmishTests.Fight(runner,
                (rules, state, ally) => line(rules, state)[ally], 10, viaUi ? fight.View : null);
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                "ORK to end the fight", runner);
        }

        [UnityTest]
        public IEnumerator ClearingTheThievesIsAnOrkFightThatGrantsNothing()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("M02 warehouse ORK");
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            var outcomes = new List<M02WarehouseFightOutcome>();
            M02WarehouseFight fight = null;
            try
            {
                fight = new M02WarehouseFight(root.transform, outcomes.Add);
                Assert.That(fight.IsAvailable, Is.True);
                RpgSkirmishRunner runner = fight.Runner;
                // Lambdas capture only locals made after Play Mode starts: a local
                // declared before the domain reload (fight) lives in a closure that
                // the reload drops, which threw a NullReferenceException here.
                RpgSkirmishView view = fight.View;
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading,
                    45, "the ORK party", runner);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                    "the first chooser", runner);
                AssertOrkHolds(runner.Director, runner.Rules.Initial());
                yield return RC05MountainSkirmishTests.WaitFor(() => view.Commands[0].gameObject.activeSelf, 5,
                    "the first commands", runner);
                CaptureFight(fight.View, "opening");

                // The first round lands where you can see it: the thief you hit
                // flashes and the damage floats up from him (presentation only).
                string language = RpgUiLocalization.Language;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(16f / 9f);
                // The thieves stand left to right in the order of their cards, the
                // lead at the back behind his two hands, and picking a target
                // names each one over his head.
                float leadX = view.ArenaFighters[2 + Lead].anchoredPosition.x;
                float aX = view.ArenaFighters[2 + A].anchoredPosition.x;
                float bX = view.ArenaFighters[2 + B].anchoredPosition.x;
                Assert.That(aX < bX && bX < leadX, Is.True, $"A {aX}, B {bX}, lead {leadX}");
                RC05MountainSkirmishTests.SubmitBattleButton(view.Commands[0]); // strike: pick a target
                Assert.That(view.EnemyTags.All(t => t.gameObject.activeSelf), Is.True, "Every thief is named while you pick.");
                Assert.That(view.EnemyTags[Lead].text, Is.EqualTo(RpgUiLocalization.Get("m02.warehouse_fight.unit.lead", RpgUiLocalization.Chinese)));
                CaptureFight(view, "picking");
                RC05MountainSkirmishTests.SubmitBattleButton(view.Commands[3]); // back
                Assert.That(view.EnemyTags.Any(t => t.gameObject.activeSelf), Is.False);
                view.LayoutForViewportAspect(16f / 9f);
                Vector2[] rest = view.ArenaFighters.Select(f => f.anchoredPosition).ToArray();
                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => ClearFirst(rules, state)[ally], 1, view);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.History.Count == 1, 10,
                    "the first round", runner);
                yield return null;
                yield return null;
                UnityEngine.UI.Text[] popups = Popups(view);
                Assert.That(popups.Select(p => p.text), Does.Contain("-4"), "Your strike on the first thief floats up.");
                Assert.That(view.ArenaFighters[2 + A].GetComponent<UnityEngine.UI.Image>().color.g, Is.LessThan(0.99f),
                    "The thief you hit flashes.");
                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                    "m02-warehouse-fight-hit-zh-16x9", 960, 540);
                RpgUiLocalization.SetLanguage(language);
                float settle = Time.realtimeSinceStartup + RpgSkirmishFeedback.PopupSeconds + 0.3f;
                while (Time.realtimeSinceStartup < settle)
                    yield return null;
                Assert.That(Popups(view), Is.Empty, "The numbers fade and go.");
                CollectionAssert.AreEqual(rest, view.ArenaFighters.Select(f => f.anchoredPosition).ToArray(),
                    "Whoever stepped in to strike is back in place.");
                foreach (RectTransform fighter in view.ArenaFighters)
                {
                    Color c = fighter.GetComponent<UnityEngine.UI.Image>().color;
                    Assert.That(c.r == 1f && c.g == 1f && c.b == 1f, Is.True, fighter.name + " is back to its own colours.");
                }

                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => ClearFirst(rules, state)[ally], 10, view);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won));
                Assert.That(runner.Director.History.Count, Is.EqualTo(5));
                AssertOrkHolds(runner.Director, runner.Director.State);
                Assert.That(runner.Director.State.AllyHp(Qi), Is.EqualTo(3), "Qi Que is still on her feet.");
                CaptureFight(fight.View, "won");
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous), "ORK keeps the story's own party.");

                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]); // go on
                Assert.That(fight.IsDisposed, Is.True);
                CollectionAssert.AreEqual(new[] { M02WarehouseFightOutcome.Won }, outcomes);
                yield return null;
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RpgStoryBattleBridge>(), Is.Null);
            }
            finally
            {
                fight?.Dispose();
                UnityEngine.Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator ALostFightRetriesThenLetsThemGo()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("M02 warehouse ORK loss");
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            var outcomes = new List<M02WarehouseFightOutcome>();
            M02WarehouseFight fight = null;
            try
            {
                fight = new M02WarehouseFight(root.transform, outcomes.Add);
                RpgSkirmishRunner runner = fight.Runner;
                // Lambdas capture only locals made after Play Mode starts: a local
                // declared before the domain reload (fight) lives in a closure that
                // the reload drops, which threw a NullReferenceException here.
                RpgSkirmishView view = fight.View;
                yield return FightThrough(fight, FirstInSight, viaUi: false);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Lost));
                Assert.That(runner.Director.History.Count, Is.EqualTo(3));
                yield return RC05MountainSkirmishTests.WaitFor(() => view.Commands[1].gameObject.activeSelf, 5,
                    "the loss choices", runner);
                CaptureFight(fight.View, "lost");

                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]); // try again
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Fighting, 30,
                    "the retry", runner);
                Assert.That(runner.Attempts, Is.EqualTo(2));
                Assert.That(runner.Director.State, Is.EqualTo(runner.Rules.Initial()));
                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => FirstInSight(rules, state)[ally], 10);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Lost, 20,
                    "the second loss", runner);
                yield return RC05MountainSkirmishTests.WaitFor(() => view.Commands[1].gameObject.activeSelf, 5,
                    "the loss choices", runner);
                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[1]); // let them go
                Assert.That(fight.IsDisposed, Is.True);
                CollectionAssert.AreEqual(new[] { M02WarehouseFightOutcome.LetThemGo }, outcomes);
                yield return null;
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous));
            }
            finally
            {
                fight?.Dispose();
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
