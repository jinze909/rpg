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
    /// RC-04's two ways of killing the voice mimic (SCENE_SCRIPT_RC04 四·杀兽).
    /// On the reef the kill that fits the boat opens: with A Yuan aboard
    /// (the outbound voyage sailed on Qi Que's merchant route) you ask him to
    /// sing in the bow; without him you ask who will lie in wait behind the
    /// rocks with a second decoy. Either way the crew then fight the beast in
    /// ORK, and only a won fight lets the kill be chosen and saved.
    /// </summary>
    public sealed class RC04BeastBranchesTests
    {
        private const int You = RC04ReefSkirmish.You;
        private const int Beast = RC04ReefSkirmish.Beast;
        private const int LeftEcho = RC04ReefSkirmish.LeftEcho;
        private const int RightEcho = RC04ReefSkirmish.RightEcho;

        private static Dictionary<string, int> SeedM09Day(bool withAyuan)
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, (k, v) => values[k] = v), Is.True);
            if (!withAyuan)
                // The same confirmed departure, on a civilian convoy without Qi Que's helmsman.
                values[M04DepartureFacts.RouteKey] = (int)M03VoyageChoice.MixedWithCivilian + 1;
            Assert.That(RC04DingYueVoyage.AyuanAboard(read), Is.EqualTo(withAyuan));
            Assert.That(RC04DingYueVoyage.Offered(read), Is.True);
            return values;
        }

        // ---- Rules ------------------------------------------------------------

        internal static RpgSkirmishCommand SongLine(RpgSkirmishRules rules, RpgSkirmishState state, int ally) =>
            RpgSkirmishCommand.Strike(Beast);

        /// <summary>Clear the echoes, call out the beast's heavy blow, then strike it.</summary>
        internal static RpgSkirmishCommand DecoyLine(RpgSkirmishRules rules, RpgSkirmishState state, int ally)
        {
            RpgSkirmishCommand[] plan;
            switch (state.Round)
            {
                case 0:
                    plan = new[] { RpgSkirmishCommand.Strike(LeftEcho), RpgSkirmishCommand.Strike(LeftEcho),
                        RpgSkirmishCommand.Strike(RightEcho) };
                    break;
                case 1:
                    plan = new[] { RpgSkirmishCommand.Special(Beast), RpgSkirmishCommand.Strike(RightEcho),
                        RpgSkirmishCommand.Strike(Beast) };
                    break;
                case 3:
                    plan = new[] { RpgSkirmishCommand.Special(Beast), RpgSkirmishCommand.Strike(Beast),
                        RpgSkirmishCommand.Strike(Beast) };
                    break;
                default:
                    plan = new[] { RpgSkirmishCommand.Strike(Beast), RpgSkirmishCommand.Strike(Beast),
                        RpgSkirmishCommand.Strike(Beast) };
                    break;
            }
            return plan[ally];
        }

        private static RpgSkirmishState Play(RpgSkirmishRules rules,
            Func<RpgSkirmishRules, RpgSkirmishState, int, RpgSkirmishCommand> line, int maxRounds)
        {
            RpgSkirmishState state = rules.Initial();
            for (int round = 0; round < maxRounds && rules.OutcomeOf(state) == RpgSkirmishOutcome.Ongoing; round++)
            {
                var commands = new RpgSkirmishCommand[rules.Allies.Count];
                for (int ally = 0; ally < commands.Length; ally++)
                    commands[ally] = line(rules, state, ally);
                state = rules.Step(state, commands).Next;
            }
            return state;
        }

        [Test]
        public void WithTheSongTheBeastFightsAloneAndWithoutItTheEchoesMustGoFirst()
        {
            RpgSkirmishRules song = RC04ReefSkirmish.CreateRules(ayuanSinging: true);
            Assert.That(song.Enemies.Count, Is.EqualTo(1), "The beast cannot copy the song: no echoes.");
            RpgSkirmishState sung = Play(song, SongLine, 3);
            Assert.That(song.OutcomeOf(sung), Is.EqualTo(RpgSkirmishOutcome.Won));

            RpgSkirmishRules decoy = RC04ReefSkirmish.CreateRules(ayuanSinging: false);
            Assert.That(decoy.Enemies.Count, Is.EqualTo(3));
            Assert.That(decoy.IsLeaderScreened(decoy.Initial()), Is.True, "Two echoes shield the beast.");
            RpgSkirmishState rushed = Play(decoy, SongLine, 8);
            Assert.That(decoy.OutcomeOf(rushed), Is.EqualTo(RpgSkirmishOutcome.Lost),
                "Striking only the shielded beast loses the ambush.");
            RpgSkirmishState planned = Play(decoy, DecoyLine, 5);
            Assert.That(decoy.OutcomeOf(planned), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(planned.AllyHp(RC04ReefSkirmish.OldHand), Is.EqualTo(12),
                "Calling out the heavy blow keeps the old hand whole.");
        }

        // ---- The voyage without ORK ------------------------------------------

        private sealed class Voyage : IDisposable
        {
            public readonly GameObject Root = new GameObject("RC04 beast branches");
            public readonly Dictionary<string, int> Facts;
            public readonly List<string> Written = new List<string>();
            public RC04DingYueVoyage Boat;

            public Voyage(bool withAyuan)
            {
                Facts = SeedM09Day(withAyuan);
                Func<string, int> read = M08LinchaoNightTownTests.Reader(Facts);
                Action<string, int> write = (key, value) =>
                {
                    Written.Add(key);
                    Facts[key] = value;
                };
                Assert.That(RC04DingYueVoyage.TryBegin(Root.transform, read, write, () => { }, () => { },
                    out Boat), Is.True);
            }

            public Func<string, int> Read => M08LinchaoNightTownTests.Reader(Facts);

            public RC04ReefResolutionView SailToTheReef()
            {
                Boat.ActiveCard.Choice(0).onClick.Invoke(); // board
                Boat.ActiveCard.Choice(0).onClick.Invoke(); // into the fog
                RC04ReefListeningView listening = Boat.ActiveListening;
                Assert.That(listening, Is.Not.Null);
                for (int round = 0; round < RC04DingYueReefFacts.RequiredListeningRounds; round++)
                    listening.SlowEchoButton.onClick.Invoke();
                listening.ApproachButton.onClick.Invoke();
                RC04ReefResolutionView reef = Boat.ActiveReef;
                Assert.That(reef, Is.Not.Null, "The slow voice leads to the reef.");
                Boat.Tick();
                Assert.That(reef.AwaitingQuestion, Is.True, "Ding Yue is asked first.");
                Press(reef, reef.AskAboutTheBeastButton);
                Assert.That(reef.AwaitingQuestion, Is.False);
                Assert.That(Written, Is.Empty, "The boat, the fog and the question write nothing.");
                return reef;
            }

            public void Dispose()
            {
                Boat?.Dispose();
                UnityEngine.Object.DestroyImmediate(Root);
            }
        }

        internal static void Press(RC04ReefResolutionView reef, Button button)
        {
            reef.Pager.FinishAll();
            reef.Pager.Sync();
            button.onClick.Invoke();
        }

        [Test]
        public void TheBoatShowsAYuanAtTheTillerOnlyWhenHeSailsWithIt()
        {
            using (var aboard = new Voyage(withAyuan: true))
            {
                Assert.That(aboard.Boat.WithAyuan, Is.True);
                Assert.That(aboard.Boat.ActiveCard.BodyKey, Is.EqualTo(RC04DingYueVoyage.BoatBodyWithAyuanKey));
            }
            using (var without = new Voyage(withAyuan: false))
            {
                Assert.That(without.Boat.WithAyuan, Is.False);
                Assert.That(without.Boat.ActiveCard.BodyKey, Is.EqualTo(RC04DingYueVoyage.BoatBodyKey));
            }
            var none = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            none[M04DepartureFacts.ConfirmedKey] = 0;
            Assert.That(RC04DingYueVoyage.AyuanAboard(M08LinchaoNightTownTests.Reader(none)), Is.False,
                "No confirmed departure, no A Yuan.");
        }

        [Test]
        public void WithAYuanAboardAskingHimToSingLeadsToAFightAndNothingDiesUntilItIsWon()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            using (var voyage = new Voyage(withAyuan: true))
            {
                RC04ReefResolutionView reef = voyage.SailToTheReef();
                Assert.That(reef.SongKillButton.interactable, Is.True, "A Yuan is aboard: ask him.");
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithAyuanSong), Is.False,
                    "Nothing is killed yet.");
                Assert.That(reef.DecoyKillButton.interactable, Is.False, "The decoy is for a boat without him.");

                Press(reef, reef.SongKillButton);
                RpgStoryChoiceCardView card = voyage.Boat.ActiveCard;
                Assert.That(card, Is.Not.Null, "The song is asked for on a card first.");
                Assert.That(card.BodyKey, Is.EqualTo(RC04DingYueVoyage.SongBodyKey));
                Assert.That(card.ChoiceCount, Is.EqualTo(2));
                Assert.That(reef.Panel.gameObject.activeInHierarchy, Is.False, "The reef is set aside.");

                card.Choice(1).onClick.Invoke(); // leave it
                Assert.That(voyage.Boat.ActiveCard, Is.Null);
                Assert.That(reef.Panel.gameObject.activeInHierarchy, Is.True);
                Assert.That(reef.BringDingYueButton.interactable, Is.True);

                Press(reef, reef.SongKillButton);
                LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("Story skirmish unavailable"));
                voyage.Boat.ActiveCard.Choice(0).onClick.Invoke(); // let him sing
                RC04ReefSkirmish fight = voyage.Boat.ActiveFight;
                Assert.That(fight, Is.Not.Null);
                Assert.That(fight.AyuanSinging, Is.True);
                Assert.That(fight.Runner.Phase, Is.EqualTo(RpgSkirmishPhase.Unavailable));
                Assert.That(voyage.Boat.IsDisposed, Is.False, "The reef waits under the fight.");

                fight.View.Commands[0].onClick.Invoke(); // back to the boat
                Assert.That(voyage.Boat.ActiveFight, Is.Null);
                Assert.That(voyage.Boat.BeastKilledWith, Is.Null);
                Assert.That(voyage.Boat.Case.Session.AyuanSongPlayed, Is.False);
                Assert.That(reef.Panel.gameObject.activeInHierarchy, Is.True);
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithAyuanSong), Is.False);
                Assert.That(reef.CanChoose(RC04Resolution.LeaveWithSignalBeacon), Is.True);
                Assert.That(voyage.Written, Is.Empty, "Backing off writes nothing.");

                Press(reef, reef.BeaconButton);
                Assert.That(RC04DingYueReefFacts.TryRead(voyage.Read, out RC04ReefRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC04Resolution.LeaveWithSignalBeacon));
                Assert.That(saved.Value.AyuanSongUsed, Is.False);
            }
        }

        [Test]
        public void WithoutAYuanTheCrewMustBeAskedBeforeTheAmbushAndAFightThatDidNotHappenKillsNothing()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            using (var voyage = new Voyage(withAyuan: false))
            {
                RC04ReefResolutionView reef = voyage.SailToTheReef();
                Assert.That(reef.SongKillButton.interactable, Is.False, "Nobody aboard can sing it off.");
                Assert.That(reef.DecoyKillButton.interactable, Is.True);

                Press(reef, reef.DecoyKillButton);
                RpgStoryChoiceCardView card = voyage.Boat.ActiveCard;
                Assert.That(card.BodyKey, Is.EqualTo(RC04DingYueVoyage.DecoyBodyKey));
                Assert.That(card.ChoiceCount, Is.EqualTo(2), "Ask the crew, or leave it.");
                card.Choice(0).onClick.Invoke(); // ask who will fight
                card = voyage.Boat.ActiveCard;
                Assert.That(card.BodyKey, Is.EqualTo(RC04DingYueVoyage.CrewBodyKey));
                Assert.That(voyage.Boat.ActiveFight, Is.Null, "Asking is not yet fighting.");

                LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("Story skirmish unavailable"));
                card.Choice(0).onClick.Invoke(); // rig the decoy, lie in wait
                RC04ReefSkirmish fight = voyage.Boat.ActiveFight;
                Assert.That(fight, Is.Not.Null);
                Assert.That(fight.AyuanSinging, Is.False);
                fight.View.Commands[0].onClick.Invoke(); // back to the boat

                RC04DingYueReefSession session = voyage.Boat.Case.Session;
                Assert.That(session.DecoyAmbushPrepared, Is.False, "An ambush that was not fought proves nothing.");
                Assert.That(session.DecoyBeastDefeatVerified, Is.False);
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithPreparedDecoy), Is.False);
                Assert.That(reef.DecoyKillButton.interactable, Is.True, "It can be tried again.");
                Assert.That(voyage.Written, Is.Empty);

                Press(reef, reef.BringDingYueButton);
                Assert.That(RC04DingYueReefFacts.TryRead(voyage.Read, out RC04ReefRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC04Resolution.BringDingYueBack));
                Assert.That(saved.Value.DecoyAmbushPrepared, Is.False);
            }
        }

        // ---- Real ORK: both kills, from the quay -----------------------------

        [UnityTest]
        public IEnumerator BothWaysOfKillingTheBeastAreFoughtInOrkAndSaved()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            yield return SongFromTheQuay();
            yield return DecoyAtSea();
            yield return new ExitPlayMode();
        }

        private static IEnumerator WaitForFrameworks()
        {
            Assert.That(EditorApplication.isPlaying, Is.True);
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);
        }

        private static IEnumerator Frames(M06MineCampSceneHost host, RC04DingYueVoyage voyage, int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
                if (host != null && !host.IsDisposed)
                    host.Tick(Time.unscaledDeltaTime);
                else if (voyage != null && !voyage.IsDisposed)
                    voyage.Tick();
            }
        }

        private static void Capture(Canvas canvas, string name)
        {
            Canvas.ForceUpdateCanvases();
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas, name, 960, 540);
        }

        private static void Capture(RpgStoryChoiceCardView card, string name)
        {
            card.LayoutForViewportAspect(16f / 9f);
            Capture(card.Canvas, name);
        }

        // Read the pager to its last page, wait for the held choice to fade
        // in, then press it: the clicks a player makes, without timing guesses.
        private static IEnumerator ClickWhenReady(M06MineCampSceneHost host, RC04DingYueVoyage voyage,
            RpgDialoguePager pager, Func<Button> button)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                Button target = button();
                if (pager != null)
                {
                    pager.RevealPage();
                    if (pager.HasMorePages)
                    {
                        pager.NextButton.onClick.Invoke();
                        yield return Frames(host, voyage, 1);
                        continue;
                    }
                }
                if (target != null && target.IsActive() && target.IsInteractable())
                    break;
                yield return Frames(host, voyage, 1);
            }
            Button ready = button();
            Assert.That(ready != null && ready.IsActive() && ready.IsInteractable(), Is.True,
                "The choice " + (ready != null ? ready.name : "(none)") + " never became pressable.");
            ready.onClick.Invoke();
            yield return Frames(host, voyage, 1);
        }

        private static IEnumerator ListenAndLand(M06MineCampSceneHost host, RC04DingYueVoyage voyage)
        {
            RC04ReefListeningView listening = voyage.ActiveListening;
            Assert.That(listening, Is.Not.Null, "Into the fog: the listening opens.");
            for (int round = 0; round < RC04DingYueReefFacts.RequiredListeningRounds; round++)
                yield return ClickWhenReady(host, voyage, listening.Pager, () => listening.SlowEchoButton);
            Assert.That(listening.Session.TidalWindowLocated, Is.True);
            yield return ClickWhenReady(host, voyage, listening.Pager, () => listening.ApproachButton);
            yield return Frames(host, voyage, 2);
            RC04ReefResolutionView reef = voyage.ActiveReef;
            Assert.That(reef, Is.Not.Null, "The slow voice leads to the reef.");
            Assert.That(reef.AwaitingQuestion, Is.True, "Ding Yue is asked first.");
            yield return ClickWhenReady(host, voyage, reef.Pager, () => reef.AskAboutTheBeastButton);
            Assert.That(reef.AwaitingQuestion, Is.False);
        }

        private static IEnumerator FightAndWin(RC04DingYueVoyage voyage, M06MineCampSceneHost host,
            Func<RpgSkirmishRules, RpgSkirmishState, int, RpgSkirmishCommand> line, string frame)
        {
            RC04ReefSkirmish fight = voyage.ActiveFight;
            Assert.That(fight, Is.Not.Null);
            RpgSkirmishRunner runner = fight.Runner;
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading, 45,
                "the ORK party", runner);
            Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                "the first chooser", runner);
            yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[0].gameObject.activeSelf, 5,
                "the first commands", runner);
            fight.View.LayoutForViewportAspect(16f / 9f);
            fight.View.Refresh();
            Capture(fight.View.Panel.GetComponentInParent<Canvas>(), frame + "-fight-zh-960x540");
            yield return RC05MountainSkirmishTests.Fight(runner, line, 6, fight.View);
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                "ORK to end the fight", runner);
            Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won));
            Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
            fight.View.Refresh();
            Capture(fight.View.Panel.GetComponentInParent<Canvas>(), frame + "-won-zh-960x540");
            RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]); // go on
            yield return Frames(host, voyage, 2);
            Assert.That(voyage.ActiveFight, Is.Null);
        }

        private static IEnumerator SongFromTheQuay()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var owner = new GameObject("RC04 song from the quay");
            string language = RpgUiLocalization.Language;
            Group party = ORK.Game.PlayerHandler.GetGroup(0);
            M06MineCampSceneHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Dictionary<string, int> facts = SeedM09Day(withAyuan: true);
                Func<string, int> read = M08LinchaoNightTownTests.Reader(facts);
                var written = new List<string>();
                bool recording = false;
                Action<string, int> write = (key, value) =>
                {
                    if (recording) written.Add(key);
                    facts[key] = value;
                };
                Assert.That(M06MineCampSceneHost.TryCreateResume(owner.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out host), Is.True);
                yield return Frames(host, null, 2);

                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.ReefBoatSpot), Is.True);
                recording = true;
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.ReefBoatSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, null, 2);

                RC04DingYueVoyage voyage = host.ActiveReefVoyage;
                Assert.That(voyage, Is.Not.Null);
                Assert.That(voyage.ActiveCard.Body.text.Replace("\n", ""), Does.Contain("阿鸢在船尾试舵"));
                voyage.ActiveCard.Choice(0).onClick.Invoke(); // board
                yield return Frames(host, voyage, 2);
                voyage.ActiveCard.Choice(0).onClick.Invoke(); // into the fog
                yield return Frames(host, voyage, 2);
                yield return ListenAndLand(host, voyage);

                RC04ReefResolutionView reef = voyage.ActiveReef;
                Assert.That(reef, Is.Not.Null);
                reef.LayoutForViewportAspect(16f / 9f);
                voyage.LayoutForViewportAspect(16f / 9f);
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithAyuanSong), Is.False);
                Assert.That(reef.CanPrepare(RC04Resolution.KillMimicBeastWithAyuanSong), Is.True);
                Assert.That(reef.CanPrepare(RC04Resolution.KillMimicBeastWithPreparedDecoy), Is.False);
                yield return ClickWhenReady(host, voyage, reef.Pager, () => reef.SongKillButton);
                yield return Frames(host, voyage, 1);

                RpgStoryChoiceCardView card = voyage.ActiveCard;
                Assert.That(card, Is.Not.Null);
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain("旧琴"));
                Capture(card, "rc04-beast-song-card-zh-960x540");
                Assert.That(written, Is.Empty, "Asking A Yuan writes nothing.");
                card.Choice(0).onClick.Invoke(); // let him sing
                yield return Frames(host, voyage, 2);
                yield return FightAndWin(voyage, host, SongLine, "rc04-beast-song");
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(party), "ORK keeps the story's own party.");
                Assert.That(written, Is.Empty, "The fight writes nothing.");

                Assert.That(voyage.BeastKilledWith, Is.EqualTo(RC04Resolution.KillMimicBeastWithAyuanSong));
                Assert.That(reef.Panel.gameObject.activeInHierarchy, Is.True, "Back on the reef.");
                Assert.That(reef.Story.text.Replace("\n", ""), Does.Contain("阿鸢已经站上了船头"));
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithAyuanSong), Is.True);
                Assert.That(reef.BringDingYueButton.interactable, Is.False, "A dead beast cannot be lured off.");
                Assert.That(reef.BeaconButton.interactable, Is.False);
                yield return Frames(host, voyage, 1);
                Capture(reef.Panel.GetComponentInParent<Canvas>(), "rc04-beast-song-reef-zh-960x540");

                yield return ClickWhenReady(host, voyage, reef.Pager, () => reef.SongKillButton);
                yield return Frames(host, voyage, 1);
                Assert.That(RC04DingYueReefFacts.TryRead(read, out RC04ReefRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC04Resolution.KillMimicBeastWithAyuanSong));
                Assert.That(saved.Value.AyuanSongUsed, Is.True);
                Assert.That(saved.Value.MimicBeastKilled, Is.True);
                foreach (string key in written)
                    Assert.That(key, Does.StartWith("rpg.story.rc04."), "Only RC-04's own facts are written.");

                RpgStoryChoiceCardView ending = voyage.ActiveCard;
                Assert.That(ending, Is.Not.Null);
                Assert.That(ending.Body.text.Replace("\n", ""), Does.Contain("那就在雾外唱"));
                Capture(ending, "rc04-beast-song-ending-zh-960x540");
                Canvas.ForceUpdateCanvases();
                Assert.That(ending.Body.preferredHeight,
                    Is.LessThanOrEqualTo(ending.Body.rectTransform.rect.height + 0.5f), "The ending shows its last line.");
                ending.Choice(0).onClick.Invoke(); // sail back
                yield return Frames(host, null, 2);
                Assert.That(host.ActiveReefVoyage, Is.Null);
                Assert.That(host.ActiveNightTown, Is.Not.Null, "Back at the Linchao quay.");
                Assert.That(host.ActiveNightTown.Walk.HasSpot(M08LinchaoNightTown.ReefBoatSpot), Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
            }
        }

        private static IEnumerator DecoyAtSea()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var owner = new GameObject("RC04 decoy at sea");
            string language = RpgUiLocalization.Language;
            RC04DingYueVoyage voyage = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Dictionary<string, int> facts = SeedM09Day(withAyuan: false);
                Func<string, int> read = M08LinchaoNightTownTests.Reader(facts);
                var written = new List<string>();
                bool finished = false;
                Assert.That(RC04DingYueVoyage.TryBegin(owner.transform, read, (key, value) =>
                {
                    written.Add(key);
                    facts[key] = value;
                }, () => { }, () => finished = true, out voyage), Is.True);
                Assert.That(voyage.ActiveCard.Body.text.Replace("\n", ""), Does.Not.Contain("阿鸢"));
                voyage.ActiveCard.Choice(0).onClick.Invoke(); // board
                voyage.ActiveCard.Choice(0).onClick.Invoke(); // into the fog
                yield return Frames(null, voyage, 2);
                yield return ListenAndLand(null, voyage);

                RC04ReefResolutionView reef = voyage.ActiveReef;
                Assert.That(reef.CanPrepare(RC04Resolution.KillMimicBeastWithAyuanSong), Is.False);
                yield return ClickWhenReady(null, voyage, reef.Pager, () => reef.DecoyKillButton);
                Capture(voyage.ActiveCard, "rc04-beast-decoy-card-zh-960x540");
                voyage.ActiveCard.Choice(0).onClick.Invoke(); // ask who will fight
                yield return Frames(null, voyage, 1);
                Assert.That(voyage.ActiveCard.Body.text.Replace("\n", ""), Does.Contain("站了起来"));
                Capture(voyage.ActiveCard, "rc04-beast-decoy-crew-zh-960x540");
                voyage.ActiveCard.Choice(0).onClick.Invoke(); // rig the decoy, lie in wait
                yield return Frames(null, voyage, 2);
                yield return FightAndWin(voyage, null, DecoyLine, "rc04-beast-decoy");
                Assert.That(written, Is.Empty, "The crew's word and the fight write nothing.");

                RC04DingYueReefSession session = voyage.Case.Session;
                Assert.That(session.DecoyAmbushPrepared && session.DecoyBeastDefeatVerified, Is.True);
                Assert.That(session.AyuanSongPlayed, Is.False);
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithPreparedDecoy), Is.True);
                Assert.That(reef.BringDingYueButton.interactable, Is.False);
                yield return ClickWhenReady(null, voyage, reef.Pager, () => reef.DecoyKillButton);
                yield return Frames(null, voyage, 1);

                Assert.That(RC04DingYueReefFacts.TryRead(read, out RC04ReefRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC04Resolution.KillMimicBeastWithPreparedDecoy));
                Assert.That(saved.Value.DecoyAmbushPrepared, Is.True);
                Assert.That(saved.Value.AyuanSongUsed, Is.False);
                foreach (string key in written)
                    Assert.That(key, Does.StartWith("rpg.story.rc04."));
                RpgStoryChoiceCardView ending = voyage.ActiveCard;
                Assert.That(ending.Body.text.Replace("\n", ""), Does.Contain("船工伏在礁后动了手"));
                Capture(ending, "rc04-beast-decoy-ending-zh-960x540");
                ending.Choice(0).onClick.Invoke();
                Assert.That(finished, Is.True, "The boat sails home.");
            }
            finally
            {
                voyage?.Dispose();
                UnityEngine.Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
            }
        }
    }
}
