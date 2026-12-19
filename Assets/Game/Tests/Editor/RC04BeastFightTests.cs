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
    /// RC-04's decoy-ambush story battle (docs/gameplay/STORY_ENCOUNTERS.md
    /// "RC-04 杀兽"): on Qi Que's boat the decoy-kill choice opens an ORK
    /// fight against the voice mimic; only a won fight lets the reef's
    /// existing commit record the kill, with exactly the keys and values the
    /// prepared-ambush route always wrote. These fixtures do not establish
    /// whether the fight is fun, or any hardware navigation.
    /// </summary>
    public sealed class RC04BeastFightTests
    {
        private const int You = RC04BeastFight.You;
        private const int Pole = RC04BeastFight.PoleHand;
        private const int Harp = RC04BeastFight.Harpooner;
        private const int Beast = RC04BeastFight.Beast;
        private const int Left = RC04BeastFight.LeftClaw;
        private const int Right = RC04BeastFight.RightClaw;

        private static RpgSkirmishCommand S(int enemy) => RpgSkirmishCommand.Strike(enemy);
        private static RpgSkirmishCommand Sp(int target = -1) => RpgSkirmishCommand.Special(target);

        private static Func<string, int> Read(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private sealed class FakeFight : IDisposable
        {
            public bool Disposed;
            public Action<bool> Report;
            public void Dispose() => Disposed = true;
        }

        // ---- Rules ----------------------------------------------------------

        /// <summary>
        /// Call the opening lunge at the harpooner, cut both claws loose,
        /// then everyone on the beast.
        /// </summary>
        public static RpgSkirmishCommand[] PlannedLine(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            switch (state.Round)
            {
                case 0: return new[] { Sp(Beast), S(Right), S(Left) };
                case 1: return new[] { S(Right), S(Right), S(Left) };
                default: return new[] { S(Beast), S(Beast), S(Beast) };
            }
        }

        /// <summary>Everyone strikes the weaker claw, then the beast; nobody calls or covers.</summary>
        public static RpgSkirmishCommand[] AllStrike(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            int target = Beast;
            for (int e = 0; e < state.EnemyCount; e++)
                if (e != Beast && state.IsEnemyUp(e) &&
                    (target == Beast || state.EnemyHp(e) < state.EnemyHp(target)))
                    target = e;
            return new[] { S(target), S(target), S(target) };
        }

        public static RpgSkirmishCommand[] AllOnTheBeast(RpgSkirmishRules rules, RpgSkirmishState state) =>
            new[] { S(Beast), S(Beast), S(Beast) };

        /// <summary>Only defend: call the beast, the pole covers the harpooner, the harpooner counts.</summary>
        public static RpgSkirmishCommand[] Passive(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            var commands = new[]
            {
                Sp(Beast), Sp(state.IsAllyUp(Harp) ? Harp : You), Sp()
            };
            if (state.IsAllyUp(You) && !rules.IsLegal(state, You, commands[You])) commands[You] = S(Beast);
            if (state.IsAllyUp(Pole) && !rules.IsLegal(state, Pole, commands[Pole])) commands[Pole] = S(Beast);
            return commands;
        }

        private static RpgSkirmishState Play(RpgSkirmishRules rules,
            Func<RpgSkirmishRules, RpgSkirmishState, RpgSkirmishCommand[]> line, out int rounds)
        {
            RpgSkirmishState state = rules.Initial();
            rounds = 0;
            while (rules.OutcomeOf(state) == RpgSkirmishOutcome.Ongoing && rounds < 30)
            {
                RpgSkirmishStep step = rules.Step(state, line(rules, state));
                // Every uncovered, uncalled hit lands as its card said (less
                // one when the harpooner counted off; capped by what is left).
                int countedOff = 0;
                foreach (RpgSkirmishEvent e in step.Events)
                    if (e.Kind == RpgSkirmishEventKind.Special && e.ByAlly &&
                        rules.Allies[e.Actor].Special == RpgSkirmishSpecial.CountOff)
                        countedOff = 1;
                var left = new int[state.AllyCount];
                for (int i = 0; i < left.Length; i++) left[i] = state.AllyHp(i);
                foreach (RpgSkirmishEvent e in step.Events)
                {
                    if (e.Kind != RpgSkirmishEventKind.Hit) continue;
                    if (!e.Covered)
                        Assert.That(e.Amount, Is.EqualTo(Math.Min(
                            Math.Max(0, rules.BeatFor(state, e.Actor).Damage - countedOff), left[e.Target])));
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
        public void TheRosterFitsOrkAndTheBeastOpensOnTheHarpooner()
        {
            RpgSkirmishRules rules = RC04BeastFight.CreateRules();
            Assert.That(rules.Allies.Count, Is.EqualTo(3));
            Assert.That(rules.Allies.Count, Is.LessThanOrEqualTo(OrkPartyRoster.MaxPartySize));
            Assert.That(rules.Enemies.Count, Is.EqualTo(3));
            Assert.That(rules.Enemies.Count, Is.LessThanOrEqualTo(OrkPartyRoster.MaxEnemySize));
            Assert.That(rules.Leader, Is.EqualTo(Beast), "Killing the beast ends the fight.");
            Assert.That(rules.Allies[You].Special, Is.EqualTo(RpgSkirmishSpecial.CallOut),
                "You call the early reply you learned to hear in the fog.");
            Assert.That(rules.Allies[Pole].Special, Is.EqualTo(RpgSkirmishSpecial.Cover));
            Assert.That(rules.Allies[Harp].Special, Is.EqualTo(RpgSkirmishSpecial.CountOff));
            RpgSkirmishState start = rules.Initial();
            Assert.That(rules.IsLeaderScreened(start), Is.True, "The claws grip the rock in front of it.");
            RpgSkirmishBeat opening = rules.BeatFor(start, Beast);
            Assert.That(opening.Target, Is.EqualTo(Harp));
            Assert.That(opening.Damage, Is.GreaterThanOrEqualTo(rules.Allies[Harp].MaxHp),
                "The first card shows the lunge that would drive the harpooner back.");
            foreach (RpgSkirmishEnemy enemy in rules.Enemies)
                foreach (RpgSkirmishBeat beat in enemy.Beats)
                    Assert.That(beat.Kind, Is.EqualTo(RpgSkirmishBeatKind.Hit),
                        "No shouted orders: the shared Rally card reads as a bailiff's.");
        }

        [Test]
        public void ThePlannedAmbushWinsInFourRoundsWithEveryoneStanding()
        {
            RpgSkirmishRules rules = RC04BeastFight.CreateRules();
            RpgSkirmishState end = Play(rules, PlannedLine, out int rounds);
            Assert.That(rules.OutcomeOf(end), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(rounds, Is.EqualTo(4));
            Assert.That(end.AllyHp(You), Is.EqualTo(7));
            Assert.That(end.AllyHp(Pole), Is.EqualTo(6));
            Assert.That(end.AllyHp(Harp), Is.EqualTo(5));
        }

        [Test]
        public void StrikingWithoutReadingTheCardsIsSlowerOrLoses()
        {
            RpgSkirmishRules rules = RC04BeastFight.CreateRules();
            RpgSkirmishState clawsFirst = Play(rules, AllStrike, out int rounds);
            Assert.That(rules.OutcomeOf(clawsFirst), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(rounds, Is.EqualTo(7), "Slower than the planned four rounds.");
            Assert.That(clawsFirst.IsAllyUp(Harp), Is.False, "The opening lunge drives the harpooner back.");

            RpgSkirmishState headOn = Play(rules, AllOnTheBeast, out _);
            Assert.That(rules.OutcomeOf(headOn), Is.EqualTo(RpgSkirmishOutcome.Lost),
                "Half blows on a screened beast do not get there.");
        }

        [Test]
        public void OnlyDefendingLoses()
        {
            RpgSkirmishRules rules = RC04BeastFight.CreateRules();
            Assert.That(rules.OutcomeOf(Play(rules, Passive, out _)), Is.EqualTo(RpgSkirmishOutcome.Lost));
        }

        // ---- Routing (no ORK) -----------------------------------------------

        private static void Press(RpgDialoguePager pager, Button button)
        {
            pager.FinishAll();
            pager.Sync();
            Assert.That(button.IsActive() && button.IsInteractable(), Is.True, button.name);
            button.onClick.Invoke();
        }

        private static RC04DingYueReefHost OpenReef(Transform parent, Dictionary<string, int> values,
            List<string> written, bool offerBeastFight)
        {
            Action<string, int> write = (key, value) =>
            {
                written?.Add(key);
                values[key] = value;
            };
            var host = offerBeastFight
                ? new RC04DingYueReefHost(parent, () => true, _ => true, Read(values), write, true)
                : new RC04DingYueReefHost(parent, () => true, _ => true, Read(values), write);
            Assert.That(host.TryOpenListening(), Is.True);
            RC04ReefListeningView listening = host.ActiveListeningView;
            for (int i = 0; i < RC04DingYueReefFacts.RequiredListeningRounds; i++)
                Press(listening.Pager, listening.SlowEchoButton);
            Press(listening.Pager, listening.ApproachButton);
            Assert.That(host.ActiveResolutionView, Is.Not.Null);
            return host;
        }

        private static Dictionary<string, int> SeededValues()
        {
            var values = new Dictionary<string, int>();
            RC05ThirdSquadViewHostTests.SeedM08RosterCasesAvailable(values);
            return values;
        }

        /// <summary>The decoy kill as the reef always recorded it: ambush prepared and verified, then the button.</summary>
        private static Dictionary<string, int> PreparedAmbushWithoutAFight()
        {
            var root = new GameObject("RC04 prepared ambush");
            Dictionary<string, int> values = SeededValues();
            RC04DingYueReefHost host = null;
            try
            {
                host = OpenReef(root.transform, values, null, offerBeastFight: false);
                Assert.That(host.Session.TryPrepareConsentedDecoyAmbush(true, true, true, true), Is.True);
                Assert.That(host.Session.TryConfirmDecoyBeastDefeat(true), Is.True);
                host.ActiveResolutionView.Refresh();
                Press(host.ActiveResolutionView.Pager, host.ActiveResolutionView.DecoyKillButton);
                Assert.That(host.IsResolved, Is.True);
                return values;
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AWonFightWritesExactlyWhatThePreparedAmbushWrites()
        {
            Dictionary<string, int> expected = PreparedAmbushWithoutAFight();

            var root = new GameObject("RC04 fought ambush");
            Dictionary<string, int> values = SeededValues();
            var before = new Dictionary<string, int>(values);
            var written = new List<string>();
            RC04DingYueReefHost host = null;
            try
            {
                host = OpenReef(root.transform, values, written, offerBeastFight: true);
                var fight = new FakeFight();
                host.BeastFightFactory = (parent, finished) =>
                {
                    Assert.That(parent, Is.SameAs(root.transform));
                    fight.Report = finished;
                    return fight;
                };
                RC04ReefResolutionView reef = host.ActiveResolutionView;
                Assert.That(reef.OffersBeastFight, Is.True);
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithPreparedDecoy), Is.True);

                Press(reef.Pager, reef.DecoyKillButton);
                Assert.That(fight.Report, Is.Not.Null, "The decoy kill opens the fight.");
                Assert.That(reef.BeastFightActive, Is.True);
                Assert.That(reef.Panel.gameObject.activeInHierarchy, Is.False, "The fight replaces the reef panel.");
                Assert.That(reef.CanChoose(RC04Resolution.BringDingYueBack), Is.False, "No choice under the fight.");
                Assert.That(host.Session.DecoyAmbushPrepared, Is.False, "Nothing is prepared before it is won.");
                Assert.That(written, Is.Empty, "Nothing is written while the fight runs.");

                fight.Report(true);
                Assert.That(host.IsResolved, Is.True, "A won fight goes on to the existing commit.");
                Assert.That(host.ActiveResolutionView, Is.Null);
                Assert.That(RC04DingYueReefFacts.TryRead(Read(values), out RC04ReefRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC04Resolution.KillMimicBeastWithPreparedDecoy));
                Assert.That(saved.Value.DecoyAmbushPrepared, Is.True);
                Assert.That(saved.Value.AyuanSongUsed, Is.False, "Nobody sings for A Yuan.");

                CollectionAssert.AreEquivalent(expected.Keys, values.Keys, "The fight adds no save key.");
                foreach (KeyValuePair<string, int> pair in expected)
                    Assert.That(values[pair.Key], Is.EqualTo(pair.Value), pair.Key);
                foreach (string key in written)
                {
                    Assert.That(key, Does.StartWith("rpg.story.rc04."), "Only RC-04's own facts are written.");
                    Assert.That(before.ContainsKey(key), Is.False, key);
                }
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FallingBackWritesNothingAndLeavesEveryChoiceAsItWas()
        {
            var root = new GameObject("RC04 ambush fallback");
            Dictionary<string, int> values = SeededValues();
            var before = new Dictionary<string, int>(values);
            var written = new List<string>();
            RC04DingYueReefHost host = null;
            try
            {
                host = OpenReef(root.transform, values, written, offerBeastFight: true);
                var fights = new List<FakeFight>();
                host.BeastFightFactory = (parent, finished) =>
                {
                    var fight = new FakeFight { Report = finished };
                    fights.Add(fight);
                    return fight;
                };
                RC04ReefResolutionView reef = host.ActiveResolutionView;

                // A lost fight, retried in the battle panel and finally left:
                // the panel reports false however often it was fought.
                Press(reef.Pager, reef.DecoyKillButton);
                Assert.That(fights.Count, Is.EqualTo(1));
                fights[0].Report(false);
                Assert.That(reef.BeastFightActive, Is.False);
                Assert.That(reef.Panel.gameObject.activeInHierarchy, Is.True, "Back to the reef.");
                Assert.That(host.Session.DecoyAmbushPrepared, Is.False);
                Assert.That(host.Session.DecoyBeastDefeatVerified, Is.False);
                Assert.That(written, Is.Empty);
                CollectionAssert.AreEquivalent(before, values);
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithPreparedDecoy), Is.True,
                    "The ambush can be fought again.");
                Assert.That(reef.CanChoose(RC04Resolution.BringDingYueBack), Is.True);
                Assert.That(reef.CanChoose(RC04Resolution.LeaveWithSignalBeacon), Is.True);
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithAyuanSong), Is.False);

                // A late second report from the same fight changes nothing.
                fights[0].Report(true);
                Assert.That(host.Session.DecoyAmbushPrepared, Is.False);
                Assert.That(written, Is.Empty);

                // Choosing the beacon afterwards records no ambush.
                Press(reef.Pager, reef.BeaconButton);
                Assert.That(host.IsResolved, Is.True);
                Assert.That(RC04DingYueReefFacts.TryRead(Read(values), out RC04ReefRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC04Resolution.LeaveWithSignalBeacon));
                Assert.That(saved.Value.DecoyAmbushPrepared, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposingTheHostEndsTheFightAndWritesNothing()
        {
            var root = new GameObject("RC04 ambush dispose");
            Dictionary<string, int> values = SeededValues();
            var before = new Dictionary<string, int>(values);
            RC04DingYueReefHost host = null;
            try
            {
                host = OpenReef(root.transform, values, null, offerBeastFight: true);
                var fight = new FakeFight();
                host.BeastFightFactory = (parent, finished) => { fight.Report = finished; return fight; };
                RC04ReefResolutionView reef = host.ActiveResolutionView;
                Press(reef.Pager, reef.DecoyKillButton);
                Assert.That(reef.BeastFightActive, Is.True);

                host.Dispose();
                Assert.That(fight.Disposed, Is.True, "Leaving the reef ends the fight.");
                Assert.That(reef.IsDisposed, Is.True);
                fight.Report(true); // a fight that outlived the reef proves nothing
                CollectionAssert.AreEquivalent(before, values);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WithoutTheBoatTheDecoyKillStaysShutAndOpensNoFight()
        {
            var root = new GameObject("RC04 no fight offered");
            Dictionary<string, int> values = SeededValues();
            RC04DingYueReefHost host = null;
            try
            {
                host = OpenReef(root.transform, values, null, offerBeastFight: false);
                RC04ReefResolutionView reef = host.ActiveResolutionView;
                Assert.That(reef.OffersBeastFight, Is.False);
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithPreparedDecoy), Is.False);
                Assert.That(reef.DecoyKillButton.interactable, Is.False);
                Assert.That(host.ActiveBeastFight, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }

            root = new GameObject("RC04 song played");
            values = SeededValues();
            host = null;
            try
            {
                host = OpenReef(root.transform, values, null, offerBeastFight: true);
                Assert.That(host.Session.TryPlayAyuanVaryingSong(), Is.True);
                host.ActiveResolutionView.Refresh();
                Assert.That(host.ActiveResolutionView.CanChoose(RC04Resolution.KillMimicBeastWithPreparedDecoy),
                    Is.False, "A Yuan's song and the decoy ambush are separate ways.");
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WithoutAnOrkSceneTheFightIsUnavailableAndFallingBackWritesNothing()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("RC04 ambush without ORK");
            Dictionary<string, int> values = SeededValues();
            var before = new Dictionary<string, int>(values);
            RC04DingYueReefHost host = null;
            try
            {
                host = OpenReef(root.transform, values, null, offerBeastFight: true);
                RC04ReefResolutionView reef = host.ActiveResolutionView;
                LogAssert.Expect(UnityEngine.LogType.Warning,
                    new System.Text.RegularExpressions.Regex("Story skirmish unavailable"));
                Press(reef.Pager, reef.DecoyKillButton);
                RC04BeastFight fight = host.ActiveBeastFight;
                Assert.That(fight, Is.Not.Null);
                Assert.That(fight.Runner.Phase, Is.EqualTo(RpgSkirmishPhase.Unavailable));
                Assert.That(fight.View.Commands[0].gameObject.activeSelf, Is.True);
                Assert.That(fight.View.Commands[1].gameObject.activeSelf, Is.False);

                fight.View.Commands[0].onClick.Invoke(); // back to the boat
                Assert.That(fight.IsDisposed, Is.True);
                Assert.That(fight.Won, Is.False);
                Assert.That(host.ActiveBeastFight, Is.Null);
                Assert.That(reef.Panel.gameObject.activeInHierarchy, Is.True);
                Assert.That(host.Session.DecoyAmbushPrepared, Is.False);
                CollectionAssert.AreEquivalent(before, values);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ---- Real ORK -------------------------------------------------------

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

        private static List<int> PartyExperience(Group group)
        {
            var result = new List<int>();
            if (group == null) return result;
            foreach (Combatant member in group.GetGroup())
                result.Add(member == null ? -1 : member.Status[OrkPartyBridge.ExperienceStatus].GetValue());
            return result;
        }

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
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, $"rc04-beast-fight-{stage}-{suffix}-16x9", 960, 540);
                    view.LayoutForViewportAspect(450f / 1000f);
                    view.Refresh();
                    Canvas.ForceUpdateCanvases();
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, $"rc04-beast-fight-{stage}-{suffix}-portrait", 450, 1000);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                view.LayoutForViewportAspect(originalAspect);
                view.Refresh();
            }
        }

        private static IEnumerator BeginRealFight(RC04DingYueReefHost host)
        {
            RC04ReefResolutionView reef = host.ActiveResolutionView;
            Press(reef.Pager, reef.DecoyKillButton);
            RC04BeastFight fight = host.ActiveBeastFight;
            Assert.That(fight, Is.Not.Null);
            Assert.That(reef.Panel.gameObject.activeInHierarchy, Is.False);
            RpgSkirmishRunner runner = fight.Runner;
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading, 45,
                "the ORK party", runner);
            Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                "the first chooser");
        }

        [UnityTest]
        public IEnumerator TheDecoyAmbushIsAnOrkFightThatOnlyLetsTheKillBeRecorded()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("RC04 ambush ORK");
            Dictionary<string, int> values = SeededValues();
            var written = new List<string>();
            string language = RpgUiLocalization.Language;
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            List<int> experience = PartyExperience(previous);
            RC04DingYueReefHost host = null;
            try
            {
                host = OpenReef(root.transform, values, written, offerBeastFight: true);
                RC04ReefResolutionView reef = host.ActiveResolutionView;
                yield return BeginRealFight(host);
                RC04BeastFight fight = host.ActiveBeastFight;
                RpgSkirmishRunner runner = fight.Runner;
                yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[0].gameObject.activeSelf, 5,
                    "the first commands", runner);
                Assert.That(fight.View.EnemyLine(Beast), Does.Contain("10"),
                    "The opening card shows the lunge at the harpooner.");
                Capture(fight.View, "opening");

                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => PlannedLine(rules, state)[ally], 6, fight.View);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight");
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won));
                Assert.That(runner.Director.History.Count, Is.EqualTo(4));
                Assert.That(runner.Director.State.AllyHp(You), Is.EqualTo(7));
                Assert.That(runner.Director.State.AllyHp(Pole), Is.EqualTo(6));
                Assert.That(runner.Director.State.AllyHp(Harp), Is.EqualTo(5));
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous), "ORK keeps the story's own party.");
                CollectionAssert.AreEqual(experience, PartyExperience(previous), "The fight grants no experience.");
                Assert.That(written, Is.Empty, "Nothing is written before the player goes on.");
                Capture(fight.View, "won");

                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]); // go on
                Assert.That(fight.IsDisposed, Is.True);
                Assert.That(fight.Won, Is.True);
                Assert.That(host.IsResolved, Is.True, "The won ambush goes on to the existing commit.");
                Assert.That(reef.IsDisposed, Is.True);
                Assert.That(RC04DingYueReefFacts.TryRead(Read(values), out RC04ReefRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC04Resolution.KillMimicBeastWithPreparedDecoy));
                Assert.That(saved.Value.DecoyAmbushPrepared, Is.True);
                Assert.That(saved.Value.AyuanSongUsed, Is.False);
                foreach (string key in written)
                    Assert.That(key, Does.StartWith("rpg.story.rc04."), "Only RC-04's own facts are written.");
                yield return null;
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RpgStoryBattleBridge>(), Is.Null);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                host?.Dispose();
                UnityEngine.Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator ALostAmbushRetriesThenFallsBackWithoutWriting()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("RC04 ambush ORK retry");
            Dictionary<string, int> values = SeededValues();
            var before = new Dictionary<string, int>(values);
            string language = RpgUiLocalization.Language;
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            RC04DingYueReefHost host = null;
            try
            {
                host = OpenReef(root.transform, values, null, offerBeastFight: true);
                RC04ReefResolutionView reef = host.ActiveResolutionView;
                yield return BeginRealFight(host);
                RC04BeastFight fight = host.ActiveBeastFight;
                RpgSkirmishRunner runner = fight.Runner;

                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => Passive(rules, state)[ally], 30);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight");
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Lost));
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous));
                yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[1].gameObject.activeSelf, 5,
                    "the lost commands", runner);
                Assert.That(fight.View.Commands[0].gameObject.activeSelf, Is.True, "Try again");
                Capture(fight.View, "lost");

                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]); // try again
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Fighting, 30,
                    "the retry");
                Assert.That(runner.Attempts, Is.EqualTo(2));
                Assert.That(runner.Director.State, Is.EqualTo(runner.Rules.Initial()));
                CollectionAssert.AreEquivalent(before, values, "A lost attempt writes nothing.");

                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => Passive(rules, state)[ally], 30);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Lost, 20,
                    "the second loss");
                yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[1].gameObject.activeSelf, 5,
                    "the lost commands", runner);
                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[1]); // back to the boat
                Assert.That(fight.IsDisposed, Is.True);
                Assert.That(host.ActiveBeastFight, Is.Null);
                Assert.That(reef.IsDisposed, Is.False);
                Assert.That(reef.Panel.gameObject.activeInHierarchy, Is.True, "Back on the reef.");
                Assert.That(host.Session.DecoyAmbushPrepared, Is.False);
                Assert.That(reef.CanChoose(RC04Resolution.BringDingYueBack), Is.True);
                CollectionAssert.AreEquivalent(before, values, "Falling back writes nothing.");
                yield return null;
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous));
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RpgStoryBattleBridge>(), Is.Null);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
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
