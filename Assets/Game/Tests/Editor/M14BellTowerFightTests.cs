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
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M14 route B on the tower stairs (docs/gameplay/STORY_ENCOUNTERS.md,
    /// M14): the tuned numbers, the panel hand-over with a stand-in fight, and
    /// the fight itself won and lost in the Bootstrap scene with real ORK.
    /// </summary>
    public sealed class M14BellTowerFightTests
    {
        private const int You = M14BellTowerFight.You;
        private const int Boatman = M14BellTowerFight.Boatman;
        private const int Lookout = M14BellTowerFight.Lookout;
        private const int Lead = M14BellTowerFight.GarrisonLead;
        private const int A = M14BellTowerFight.SoldierA;
        private const int B = M14BellTowerFight.SoldierB;

        private static RpgSkirmishCommand S(int enemy) => RpgSkirmishCommand.Strike(enemy);
        private static RpgSkirmishCommand Sp(int target = -1) => RpgSkirmishCommand.Special(target);
        private static string Zh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);
        private static string Label(Button button) => button.GetComponentInChildren<Text>(true).text;

        private static RpgSkirmishCommand WinningLine(RpgSkirmishRules rules, RpgSkirmishState state, int ally)
        {
            switch (state.Round)
            {
                case 0: return S(A);
                case 1: return ally == Lookout ? Sp(Lead) : S(B); // the swing at you misses
                case 2: return ally == You ? S(B) : S(Lead);
                default: return S(Lead);
            }
        }

        private static RpgSkirmishCommand RushLeadLine(RpgSkirmishRules rules, RpgSkirmishState state, int ally) =>
            S(Lead);

        private static RpgSkirmishState Play(RpgSkirmishRules rules,
            Func<RpgSkirmishRules, RpgSkirmishState, int, RpgSkirmishCommand> line)
        {
            RpgSkirmishState state = rules.Initial();
            while (state.Round < 12 && rules.OutcomeOf(state) == RpgSkirmishOutcome.Ongoing)
            {
                var commands = new RpgSkirmishCommand[rules.Allies.Count];
                for (int ally = 0; ally < commands.Length; ally++)
                    commands[ally] = state.IsAllyUp(ally) ? line(rules, state, ally) : S(Lead);
                state = rules.Step(state, commands).Next;
            }
            return state;
        }

        [Test]
        public void AnsweringTheShownSwingKeepsEveryoneUpIgnoringItDoesNot()
        {
            RpgSkirmishRules rules = M14BellTowerFight.CreateRules();
            RpgSkirmishState read = Play(rules, WinningLine);
            Assert.That(rules.OutcomeOf(read), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(read.Round, Is.EqualTo(4));
            Assert.That(new[] { read.AllyHp(You), read.AllyHp(Boatman), read.AllyHp(Lookout) },
                Is.EqualTo(new[] { 11, 9, 9 }));

            RpgSkirmishState weakest = Play(rules, (r, s, ally) =>
            {
                int target = -1;
                for (int e = 0; e < s.EnemyCount; e++)
                    if (s.IsEnemyUp(e) && (target < 0 || s.EnemyHp(e) < s.EnemyHp(target))) target = e;
                return S(target);
            });
            Assert.That(rules.OutcomeOf(weakest), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(weakest.IsAllyUp(You) || weakest.IsAllyUp(Lookout), Is.False,
                "Both shown swings land when nobody answers them.");

            Assert.That(rules.OutcomeOf(Play(rules, RushLeadLine)), Is.EqualTo(RpgSkirmishOutcome.Lost),
                "Rushing the lead past his men loses the stairs.");
            foreach (RpgSkirmishEnemy enemy in rules.Enemies)
            {
                var targets = new HashSet<int>();
                foreach (RpgSkirmishBeat beat in enemy.Beats)
                    if (beat.Kind == RpgSkirmishBeatKind.Hit) targets.Add(beat.Target);
                Assert.That(targets.Count, Is.GreaterThan(1), enemy.NameKey + " never swings at empty air all fight.");
            }
        }

        private sealed class FakeFight : IDisposable
        {
            public Action<M14BellTowerFightOutcome> Report;
            public bool Disposed;
            public void Dispose() => Disposed = true;
        }

        /// <summary>One route-B or route-C night with a recorded save.</summary>
        private sealed class Night : IDisposable
        {
            public readonly GameObject Root = new GameObject("M14 tower fight night");
            public readonly Dictionary<string, int> Values = new Dictionary<string, int>();
            public readonly List<string> Writes = new List<string>();
            public readonly List<FakeFight> Fights = new List<FakeFight>();
            public readonly M14FinalPassageHost Host;
            public M14FinalPassageView View => Host.ActiveView;
            public bool Bells = true;

            public Night(M13ApproachRoute route, bool offer, bool fake = true, bool highRisk = false)
            {
                Func<string, int> read = key => Values.TryGetValue(key, out int value) ? value : 0;
                Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                    route, !highRisk, highRisk, highRisk, route == M13ApproachRoute.RouteBBellTowerAssault),
                    read, (key, value) => Values[key] = value), Is.True);
                Host = new M14FinalPassageHost(Root.transform, () => true, () => false, () => false,
                    () => Bells, () => true, () => false, () => new M14CivilianCounts(18, 3, 1),
                    read, (key, value) => { Writes.Add(key); Values[key] = value; })
                {
                    OfferBellTowerFight = offer
                };
                if (fake)
                    Host.BellTowerFightFactory = (parent, finished) =>
                    {
                        var fight = new FakeFight { Report = finished };
                        Fights.Add(fight);
                        return fight;
                    };
                Assert.That(Host.TryOpen(), Is.True);
            }

            public void Press(Button button)
            {
                View.Pager.FinishAll();
                button.onClick.Invoke();
            }

            public void Dispose()
            {
                Host.Dispose();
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
        public void OnlyTheTowerNightIsFoughtForAndOnlyWhereTheSceneOffersIt() => InChinese(() =>
        {
            using (var canal = new Night(M13ApproachRoute.RouteCOldCanalNightRun, offer: true))
                Assert.That(canal.View.OffersTowerFight, Is.False);
            using (var plain = new Night(M13ApproachRoute.RouteBBellTowerAssault, offer: false))
            {
                Assert.That(plain.View.OffersTowerFight, Is.False);
                Assert.That(plain.View.Pager.FullText, Does.StartWith("夜里。你带人突入钟楼"));
            }
            using (var night = new Night(M13ApproachRoute.RouteBBellTowerAssault, offer: true))
            {
                Assert.That(night.View.OffersTowerFight, Is.True);
                Assert.That(night.View.Pager.FullText, Is.EqualTo(Zh("m14.tower_fight.stairs")));
                Assert.That(Label(night.View.StormTowerButton), Is.EqualTo("冲上楼梯"));
                night.View.Pager.FinishAll();
                Assert.That(night.View.PursueWarehousesButton.gameObject.activeSelf, Is.False,
                    "Whether to pursue is asked only after the bell.");
                night.Bells = false;
                night.Press(night.View.StormTowerButton);
                Assert.That(night.Fights, Is.Empty, "No signal agreed: nobody fights for a bell that means nothing.");
            }
        });

        [Test]
        public void EveryEndingLeadsToTheBellAndTheSameSave() => InChinese(() =>
        {
            foreach (bool highRisk in new[] { false, true })
            {
                using var before = new Night(M13ApproachRoute.RouteBBellTowerAssault, offer: false, highRisk: highRisk);
                string canon = before.View.Pager.FullText;
                Settle(before, highRisk);
                foreach (M14BellTowerFightOutcome outcome in Enum.GetValues(typeof(M14BellTowerFightOutcome)))
                {
                    using var night = new Night(M13ApproachRoute.RouteBBellTowerAssault, offer: true, highRisk: highRisk);
                    M14FinalPassageView view = night.View;
                    night.Press(view.StormTowerButton);
                    Assert.That(night.Fights.Count, Is.EqualTo(1));
                    Assert.That(view.TowerFightActive, Is.True);
                    Assert.That(view.Panel.gameObject.activeInHierarchy, Is.False);
                    night.Fights[0].Report(outcome);
                    Assert.That(view.TowerFightActive, Is.False);
                    Assert.That(view.Panel.gameObject.activeInHierarchy, Is.True);
                    Assert.That(night.Host.Session.Phase, Is.EqualTo(M14Phase.RouteExecution));
                    Assert.That(night.Writes, Is.Empty, "The fight is not a story fact.");
                    string relief = Zh("m14.tower_fight.relieved") + "\n";
                    Assert.That(view.Pager.FullText.Contains(relief),
                        Is.EqualTo(outcome == M14BellTowerFightOutcome.Relieved), outcome.ToString());
                    Assert.That(view.Pager.FullText.Replace(relief, ""), Is.EqualTo(canon), outcome.ToString());
                    night.Fights[0].Report(M14BellTowerFightOutcome.Won);
                    Assert.That(night.Fights.Count, Is.EqualTo(1));
                    Settle(night, highRisk);
                    Assert.That(night.Values, Is.EquivalentTo(before.Values), outcome.ToString());
                }
            }
        });

        private static void Settle(Night night, bool highRisk)
        {
            M14FinalPassageView view = night.View;
            night.Press(view.StopAtEscortButton);
            night.Press(view.VerifyCivilianExitButton);
            Assert.That(night.Host.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
            view.Pager.FinishAll();
            Assert.That(view.SettleAyuanLostButton.gameObject.activeSelf, Is.EqualTo(highRisk),
                "A Yuan's last choice depends on M13, never on the fight.");
            night.Press(highRisk ? view.SettleAyuanInjuredButton : view.SettleAyuanSafeButton);
            Assert.That(night.Host.IsCompleted, Is.True);
        }

        [Test]
        public void LeavingMidFightEndsItAndWritesNothing()
        {
            var night = new Night(M13ApproachRoute.RouteBBellTowerAssault, offer: true);
            try
            {
                night.Press(night.View.StormTowerButton);
                night.Host.Dispose();
                Assert.That(night.Fights[0].Disposed, Is.True);
                Assert.DoesNotThrow(() => night.Fights[0].Report(M14BellTowerFightOutcome.Won));
                Assert.That(night.Writes, Is.Empty);
            }
            finally
            {
                night.Dispose();
            }
        }

        // ---- In ORK, with frames ------------------------------------------

        private static void Capture(RpgSkirmishView view, string stage)
        {
            Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
            string language = RpgUiLocalization.Language;
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            try
            {
                foreach (string locale in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    foreach (var size in new[] { (w: 960, h: 540), (w: 320, h: 800), (w: 320, h: 568) })
                    {
                        view.LayoutForViewportAspect((float)size.w / size.h);
                        view.Refresh();
                        Canvas.ForceUpdateCanvases();
                        string context = $"{stage}-{(locale == RpgUiLocalization.Chinese ? "zh" : "en")}-{size.w}x{size.h}";
                        Assert.That(view.Objective.preferredHeight,
                            Is.LessThanOrEqualTo(view.Objective.rectTransform.rect.height + 0.5f), context + ": objective");
                        Assert.That(view.Log.preferredHeight,
                            Is.LessThanOrEqualTo(view.Log.rectTransform.rect.height + 0.5f), context + ": log");
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m14-tower-fight-" + context, size.w, size.h);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                view.LayoutForViewportAspect(aspect);
                view.Refresh();
            }
        }

        private static IEnumerator BeginInOrk(Night night)
        {
            RpgDialoguePager.CharactersPerSecond = 0f;
            yield return RC05MountainSkirmishTests.WaitFor(() => Maki.Initialized && ORK.Initialized, 30, "the frameworks");
            night.Press(night.View.StormTowerButton);
            RpgSkirmishRunner runner = night.Host.ActiveBellTowerFight.Runner;
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading, 45,
                "the ORK party", runner);
            Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0 &&
                night.Host.ActiveBellTowerFight.View.Commands[0].gameObject.activeSelf, 30, "the first commands", runner);
        }

        [UnityTest]
        public IEnumerator WinningTheStairsInOrkLeadsToTheBell()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            string language = RpgUiLocalization.Language;
            Night night = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                night = new Night(M13ApproachRoute.RouteBBellTowerAssault, offer: true, fake: false);
                Canvas stairs = night.View.Panel.GetComponentInParent<Canvas>();
                foreach (var size in new[] { (w: 960, h: 540), (w: 320, h: 800) })
                {
                    night.View.LayoutForViewportAspect((float)size.w / size.h);
                    night.View.Pager.FinishAll();
                    RpgFrameCapture.CaptureOverlayCanvasAt(stairs, $"m14-tower-fight-stairs-zh-{size.w}x{size.h}", size.w, size.h);
                }
                yield return BeginInOrk(night);
                M14BellTowerFight fight = night.Host.ActiveBellTowerFight;
                RpgSkirmishRunner runner = fight.Runner;
                yield return RC05MountainSkirmishTests.Fight(runner, WinningLine, 1, fight.View);
                yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[0].gameObject.activeSelf, 10,
                    "the second round's commands", runner);
                Capture(fight.View, "mid");
                yield return RC05MountainSkirmishTests.Fight(runner, WinningLine, 8, fight.View);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won));
                Assert.That(runner.Director.History.Count, Is.EqualTo(4));
                Assert.That(runner.Director.DesyncCount, Is.Zero);
                Assert.That(RpgSkirmishOrkDirector.Hp(runner.Director.Ally(You)), Is.EqualTo(11), "ORK holds the HP.");
                Capture(fight.View, "victory");
                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]);
                Assert.That(night.View.Panel.gameObject.activeInHierarchy, Is.True);
                Assert.That(night.View.Pager.FullText, Does.Contain("当——当——当——"));
                Assert.That(night.Writes, Is.Empty);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                night?.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator LosingTheStairsInOrkOffersAnotherTryOrTheOtherCrew()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            string language = RpgUiLocalization.Language;
            Night night = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                night = new Night(M13ApproachRoute.RouteBBellTowerAssault, offer: true, fake: false);
                yield return BeginInOrk(night);
                M14BellTowerFight fight = night.Host.ActiveBellTowerFight;
                RpgSkirmishRunner runner = fight.Runner;
                for (int attempt = 1; attempt <= 2; attempt++)
                {
                    yield return RC05MountainSkirmishTests.Fight(runner, RushLeadLine, 12, fight.View);
                    yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                        "ORK to end the fight", runner);
                    Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Lost));
                    Assert.That(runner.Attempts, Is.EqualTo(attempt));
                    if (attempt == 2) break;
                    Capture(fight.View, "defeat");
                    Assert.That(Label(fight.View.Commands[0]), Is.EqualTo("再冲一次"));
                    RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]);
                    yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Fighting &&
                        runner.Director.ChoosingAlly >= 0, 30, "the second try", runner);
                    Assert.That(runner.Director.State, Is.EqualTo(runner.Rules.Initial()));
                }
                Assert.That(Label(fight.View.Commands[1]), Is.EqualTo("叫水道那队人上来"));
                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[1]);
                Assert.That(night.View.Pager.FullText, Does.Contain(Zh("m14.tower_fight.relieved")));
                Assert.That(night.Writes, Is.Empty);
                yield return null;
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                night?.Dispose();
            }
        }
    }
}
