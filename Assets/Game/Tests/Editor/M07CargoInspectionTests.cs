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
    /// M07 「货运掩护」 crate inspection (FUN-001, 暂定，待 John 确认). The
    /// counts are the ones tools/gameplay/m07_cargo_inspection_sim.py prints;
    /// they say how many ways there are to win, not whether the fight is fun.
    /// The night tests use a fake fight; the last tests fight it in ORK.
    /// </summary>
    public sealed class M07CargoInspectionTests
    {
        private const int You = M07CargoInspection.You;
        private const int Boat = M07CargoInspection.Boatman;
        private const int Lead = M07CargoInspection.InspectorLead;
        private const int A = M07CargoInspection.GuardA;
        private const int B = M07CargoInspection.GuardB;

        private const string LoadZh = "照计划走，装箱上船";
        private const string SetupZh = "船工压低声音：“箱子都封好了。查验的那三个这会儿该过来了，别让他们撬开箱子。”";
        private const string CanonZh = "谈妥的承运人用盐箱、夜间货单和浅艇分批倒运，你亲自核对舱容和藏身的位置，欧林清掉货道上的锁；主泵不停。货物给人让了位，这一趟的运费和载货量都赔了进去。";

        private static RpgSkirmishCommand S(int enemy) => RpgSkirmishCommand.Strike(enemy);
        private static RpgSkirmishCommand Sp(int target) => RpgSkirmishCommand.Special(target);

        // ---- Rules ----------------------------------------------------------

        /// <summary>Clear guard A, call the lead's heavy swing, clear guard B, then drive the lead off.</summary>
        public static RpgSkirmishCommand[] CallTheSwing(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            switch (state.Round)
            {
                case 0: return new[] { S(A), S(A) };
                case 1: return new[] { S(Lead), Sp(Lead) };
                case 2: return new[] { S(B), S(B) };
                default: return new[] { S(Lead), S(Lead) };
            }
        }

        /// <summary>Stand in front of the boatman for the heavy swing instead of calling it.</summary>
        public static RpgSkirmishCommand[] CoverTheBoatman(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            switch (state.Round)
            {
                case 0: return new[] { S(A), S(A) };
                case 1: return new[] { Sp(Boat), S(Lead) };
                case 2: return new[] { S(B), S(B) };
                default: return new[] { S(Lead), S(Lead) };
            }
        }

        /// <summary>Both go straight for the lead while his guards still screen him.</summary>
        public static RpgSkirmishCommand[] RushTheLead(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            int target = Lead;
            if (!state.IsEnemyUp(target))
            {
                target = 0;
                while (!state.IsEnemyUp(target)) target++;
            }
            return new[] { S(target), S(target) };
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
        public void YouAndTheBoatmanFaceAnInspectorAndTwoGuards()
        {
            RpgSkirmishRules rules = M07CargoInspection.CreateRules();
            Assert.That(rules.Allies.Count, Is.EqualTo(2));
            Assert.That(rules.Enemies.Count, Is.EqualTo(3));
            Assert.That(rules.Enemies.Count, Is.LessThanOrEqualTo(OrkPartyRoster.MaxEnemySize));
            Assert.That(rules.Leader, Is.EqualTo(Lead));
            Assert.That(rules.Allies[You].Special, Is.EqualTo(RpgSkirmishSpecial.Cover));
            Assert.That(rules.Allies[Boat].Special, Is.EqualTo(RpgSkirmishSpecial.CallOut));
            Assert.That(rules.BeatFor(rules.Initial(), Lead).Kind, Is.EqualTo(RpgSkirmishBeatKind.Rally),
                "The inspector winds up first, so the heavy swing can be read a round ahead.");
        }

        [Test]
        public void CallingTheSwingOrCoveringTheBoatmanBothWinInFiveWithBothStanding()
        {
            RpgSkirmishRules rules = M07CargoInspection.CreateRules();

            RpgSkirmishState called = Play(rules, CallTheSwing);
            Assert.That(rules.OutcomeOf(called), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(called.Round, Is.EqualTo(5));
            Assert.That(called.AllyHp(You), Is.EqualTo(5));
            Assert.That(called.AllyHp(Boat), Is.EqualTo(5));

            RpgSkirmishState covered = Play(rules, CoverTheBoatman);
            Assert.That(rules.OutcomeOf(covered), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(covered.Round, Is.EqualTo(5));
            Assert.That(covered.AllyHp(You), Is.EqualTo(1), "Taking the swing for him costs you nearly everything.");
            Assert.That(covered.AllyHp(Boat), Is.EqualTo(5));
        }

        [Test]
        public void RushingTheScreenedLeadLosesInThree()
        {
            RpgSkirmishRules rules = M07CargoInspection.CreateRules();
            Assert.That(rules.Leader, Is.EqualTo(rules.Enemies.Count - 1), "The lead stands behind his two guards.");
            RpgSkirmishState state = Play(rules, RushTheLead);
            Assert.That(rules.OutcomeOf(state), Is.EqualTo(RpgSkirmishOutcome.Lost));
            Assert.That(state.Round, Is.EqualTo(3));
        }

        [Test]
        public void TheDockIsDrawnFromExistingArtNotPlainBlocks()
        {
            RpgStageAtlas night = RpgStageAtlas.Load(RpgStageAtlas.TexturePath, RpgStageAtlas.DataPath);
            try
            {
                Assert.That(night, Is.Not.Null);
                RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
                RpgSkirmishArena arena = M07CargoInspection.CreateArena(art, night);
                Assert.That(arena.BackWall, Is.Not.Null, "the sea mist");
                Assert.That(arena.GroundTile, Is.Not.Null, "the dock planks");
                Assert.That(arena.PropSprites, Has.Length.EqualTo(2).And.All.Not.Null, "lantern post and barrel");
                Assert.That(arena.Sheltered, Has.Length.EqualTo(2).And.All.SameAs(art.M07CargoCoverCrateClosed),
                    "the salt crates with people inside");
                Assert.That(arena.Cover, Is.Not.Null);
                Assert.That(arena.Goal, Is.Not.Null, "the shallow boat");
                Assert.That(arena.AllySprites, Has.Length.EqualTo(2).And.All.Not.Null);
                Assert.That(arena.EnemySprites, Has.Length.EqualTo(3).And.All.Not.Null);
                Assert.That(arena.EnemySprites[Lead], Is.Not.SameAs(arena.EnemySprites[A]), "The lead looks unlike his guards.");
                Assert.That(arena.EnemySprites[A], Is.Not.SameAs(arena.EnemySprites[B]));
                Assert.That(arena.EnemySprites[Lead], Is.SameAs(art.HarborRepairer),
                    "The lead is the unarmoured man with the bar, behind his two spear guards.");
            }
            finally
            {
                night?.Dispose();
            }
        }

        // ---- The night, with a fake fight ----------------------------------

        private sealed class Night : IDisposable
        {
            public readonly GameObject Root;
            public readonly Dictionary<string, int> Values = new Dictionary<string, int>();
            public readonly List<M07PierBattleTests.FakeBattle> Fights = new List<M07PierBattleTests.FakeBattle>();
            public readonly M07ExtractionNightHost Host;

            public Night(M06RescuePlan plan, bool offerCargoInspection)
            {
                Root = new GameObject("M07 cargo inspection night " + plan);
                M07PierBattleTests.SeedVerifiedM06(Values, plan);
                Host = new M07ExtractionNightHost(Root.transform, () => true, () => true,
                    M07PierBattleTests.Reader(Values), (key, value) => Values[key] = value,
                    offerPierBattle: true, offerCargoInspection: offerCargoInspection);
                Host.CargoInspectionFactory = (parent, finished) =>
                {
                    var fight = new M07PierBattleTests.FakeBattle { Report = finished };
                    Fights.Add(fight);
                    return fight;
                };
                Host.PierBattleFactory = (parent, finished) =>
                {
                    Assert.Fail("Only 强行突围 opens the pier battle.");
                    return null;
                };
                Assert.That(Host.TryOpen(), Is.True);
            }

            public M07ExtractionNightView View => Host.ActiveView;
            public M07ExtractionNightSession Session => Host.Session;

            public void Dispose()
            {
                Host?.Dispose();
                UnityEngine.Object.DestroyImmediate(Root);
            }
        }

        private static void InChinese(Action body)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                body();
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        [Test]
        public void OnlyCargoCoverOffersTheInspection()
        {
            InChinese(() =>
            {
                foreach (M06RescuePlan plan in new[]
                {
                    M06RescuePlan.OfficialHandover, M06RescuePlan.CargoCover,
                    M06RescuePlan.MinerShutdown
                })
                {
                    using (var night = new Night(plan, offerCargoInspection: true))
                    {
                        bool cargo = plan == M06RescuePlan.CargoCover;
                        Assert.That(night.View.OffersCargoInspection, Is.EqualTo(cargo), plan.ToString());
                        Assert.That(night.View.OffersPierBattle, Is.False, plan.ToString());
                        Assert.That(M07PierBattleTests.Label(night.View.ExecutePlanButton),
                            Is.EqualTo(cargo ? LoadZh : "照计划走，动手。"), plan.ToString());
                        Assert.That(M07PierBattleTests.Label(night.View.PivotFallbackButton),
                            Is.EqualTo(M07PierBattleTests.HandoverZh), plan.ToString());
                        Assert.That(night.View.Pager.FullText.Contains(SetupZh), Is.EqualTo(cargo), plan.ToString());
                        Assert.That(night.Fights, Is.Empty);
                    }
                }
            });
        }

        [Test]
        public void GettingPastTheInspectionCommitsTheUnchangedCargoCoverRoute()
        {
            InChinese(() =>
            {
                using (var before = new Night(M06RescuePlan.CargoCover, offerCargoInspection: false))
                using (var now = new Night(M06RescuePlan.CargoCover, offerCargoInspection: true))
                {
                    Assert.That(before.View.OffersCargoInspection, Is.False);
                    M07PierBattleTests.Press(before.View, before.View.ExecutePlanButton);
                    M07PierBattleTests.Press(now.View, now.View.ExecutePlanButton);
                    Assert.That(now.Fights, Has.Count.EqualTo(1));
                    Assert.That(now.View.PierBattleActive, Is.True);
                    Assert.That(now.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution),
                        "Nothing is recorded while the crates are being inspected.");

                    now.Fights[0].Report(M07PierBattleOutcome.Won);
                    Assert.That(now.View.PierBattleActive, Is.False);
                    Assert.That(now.View.CargoCleared, Is.True);
                    Assert.That(now.Session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.CargoCover));
                    Assert.That(now.Session.ExecutedRoute, Is.EqualTo(before.Session.ExecutedRoute));
                    Assert.That(now.Session.RouteCosts, Is.EqualTo(M07RouteCostFlags.FreightCapacityLoss));
                    Assert.That(now.Session.BoardedFirstBatchCount, Is.EqualTo(before.Session.BoardedFirstBatchCount));
                    Assert.That(now.Session.PumpState, Is.EqualTo(M07PumpShutdownState.KeptRunning));
                    string text = now.View.Pager.FullText;
                    Assert.That(text, Does.Contain(CanonZh), "The scene script's cargo-cover sentence follows the inspection.");
                    Assert.That(text, Does.Not.Contain("主泵由留守工匠维持运转"), "The canon sentence already says the pump runs.");

                    M07PierBattleTests.RunToRollCall(before.View);
                    M07PierBattleTests.RunToRollCall(now.View);
                    CollectionAssert.AreEquivalent(before.Values, now.Values,
                        "The inspection writes nothing of its own.");
                }
            });
        }

        [Test]
        public void AfterALossTheHandoverIsTheExistingFallback()
        {
            InChinese(() =>
            {
                using (var before = new Night(M06RescuePlan.CargoCover, offerCargoInspection: false))
                using (var now = new Night(M06RescuePlan.CargoCover, offerCargoInspection: true))
                {
                    M07PierBattleTests.Press(before.View, before.View.PivotFallbackButton);
                    M07PierBattleTests.Press(now.View, now.View.ExecutePlanButton);
                    now.Fights[0].Report(M07PierBattleOutcome.Handover);
                    Assert.That(now.View.CargoCleared, Is.False);
                    Assert.That(now.Session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.FallbackOfficialHandover));
                    Assert.That(now.Session.RouteCosts, Is.EqualTo(
                        M07RouteCostFlags.FreightCapacityLoss | M07RouteCostFlags.FallbackTransferCost));
                    Assert.That(now.Session.BoardedFirstBatchCount, Is.EqualTo(180));
                    Assert.That(now.View.Pager.FullText, Is.EqualTo(before.View.Pager.FullText));
                    Assert.That(now.View.Pager.FullText, Does.Not.Contain(CanonZh));
                    M07PierBattleTests.RunToRollCall(before.View);
                    M07PierBattleTests.RunToRollCall(now.View);
                    CollectionAssert.AreEquivalent(before.Values, now.Values);
                }
            });
        }

        [Test]
        public void WithoutOrkTheNightGoesOnAsBefore()
        {
            InChinese(() =>
            {
                using (var before = new Night(M06RescuePlan.CargoCover, offerCargoInspection: false))
                using (var now = new Night(M06RescuePlan.CargoCover, offerCargoInspection: true))
                {
                    M07PierBattleTests.Press(now.View, now.View.ExecutePlanButton);
                    now.Fights[0].Report(M07PierBattleOutcome.Cancelled);
                    Assert.That(now.View.PierBattleActive, Is.False);
                    Assert.That(now.View.OffersCargoInspection, Is.False, "ORK could not run it here: no second try.");
                    Assert.That(now.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
                    Assert.That(M07PierBattleTests.Label(now.View.ExecutePlanButton), Is.EqualTo("照计划走，动手。"));
                    M07PierBattleTests.Press(before.View, before.View.ExecutePlanButton);
                    M07PierBattleTests.Press(now.View, now.View.ExecutePlanButton);
                    Assert.That(now.Fights, Has.Count.EqualTo(1));
                    Assert.That(now.Session.ExecutedRoute, Is.EqualTo(before.Session.ExecutedRoute));
                    Assert.That(now.Session.RouteCosts, Is.EqualTo(before.Session.RouteCosts));
                    Assert.That(now.View.Pager.FullText, Is.EqualTo(before.View.Pager.FullText));
                }
            });
        }

        // ---- Real ORK -------------------------------------------------------

        private static void Capture(RpgSkirmishView view, string stage)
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
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, $"m07-cargo-inspection-{stage}-{suffix}-16x9", 960, 540);
                    view.LayoutForViewportAspect(450f / 1000f);
                    view.Refresh();
                    Canvas.ForceUpdateCanvases();
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, $"m07-cargo-inspection-{stage}-{suffix}-portrait", 450, 1000);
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
            RpgDialoguePager.CharactersPerSecond = 0f;
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);
        }

        [UnityTest]
        public IEnumerator GettingTheCratesPastIsAnOrkFightThatWritesNothing()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("M07 cargo inspection ORK");
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            var outcomes = new List<M07PierBattleOutcome>();
            M07CargoInspection fight = null;
            try
            {
                fight = new M07CargoInspection(root.transform, outcomes.Add);
                // Lambdas capture only locals made after Play Mode starts.
                RpgSkirmishRunner runner = fight.Runner;
                RpgSkirmishView view = fight.View;
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading,
                    45, "the ORK party", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                    "the first chooser", runner);
                yield return RC05MountainSkirmishTests.WaitFor(() => view.Commands[0].gameObject.activeSelf, 5,
                    "the first commands", runner);
                Capture(view, "opening");

                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => CallTheSwing(rules, state)[ally], 10, view);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won));
                Assert.That(runner.Director.History.Count, Is.EqualTo(5));
                Assert.That(runner.Director.State.AllyHp(Boat), Is.EqualTo(5), "The boatman is still on his feet.");
                Capture(view, "won");
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous), "ORK keeps the story's own party.");

                RC05MountainSkirmishTests.SubmitBattleButton(view.Commands[0]); // go on
                Assert.That(fight.IsDisposed, Is.True);
                CollectionAssert.AreEqual(new[] { M07PierBattleOutcome.Won }, outcomes);
            }
            finally
            {
                fight?.Dispose();
                UnityEngine.Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator ALostInspectionOffersAnotherTryOrTheHandover()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("M07 cargo inspection ORK loss");
            var outcomes = new List<M07PierBattleOutcome>();
            M07CargoInspection fight = null;
            try
            {
                fight = new M07CargoInspection(root.transform, outcomes.Add);
                RpgSkirmishRunner runner = fight.Runner;
                RpgSkirmishView view = fight.View;
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading,
                    45, "the ORK party", runner);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                    "the first chooser", runner);
                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => RushTheLead(rules, state)[ally], 10);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Lost, 20,
                    "the loss", runner);
                Assert.That(runner.Director.History.Count, Is.EqualTo(3));
                yield return RC05MountainSkirmishTests.WaitFor(() => view.Commands[1].gameObject.activeSelf, 5,
                    "the loss choices", runner);
                Capture(view, "lost");

                RC05MountainSkirmishTests.SubmitBattleButton(view.Commands[0]); // another try
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Fighting, 30,
                    "the retry", runner);
                Assert.That(runner.Attempts, Is.EqualTo(2));
                Assert.That(runner.Director.State, Is.EqualTo(runner.Rules.Initial()));
                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => RushTheLead(rules, state)[ally], 10);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Lost, 20,
                    "the second loss", runner);
                yield return RC05MountainSkirmishTests.WaitFor(() => view.Commands[1].gameObject.activeSelf, 5,
                    "the loss choices", runner);
                RC05MountainSkirmishTests.SubmitBattleButton(view.Commands[1]); // the handover
                Assert.That(fight.IsDisposed, Is.True);
                CollectionAssert.AreEqual(new[] { M07PierBattleOutcome.Handover }, outcomes);
                yield return null;
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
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
