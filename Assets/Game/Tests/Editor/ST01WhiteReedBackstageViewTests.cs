using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    // ST-01's first encounter panel (SCENE_SCRIPT_ST01.md section 一):
    // backstage, both voices, the departure choice and the curtain.
    public sealed class ST01WhiteReedBackstageViewTests
    {
        private sealed class Facts
        {
            public readonly Dictionary<string, int> Values = new Dictionary<string, int>();
            public readonly List<string> Writes = new List<string>();
            public int Read(string key) => Values.TryGetValue(key, out int value) ? value : 0;
            public void Write(string key, int value)
            {
                Writes.Add(key);
                Values[key] = value;
            }
        }

        private GameObject root;
        private string language;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("ST01 white reed view tests");
            language = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
        }

        [TearDown]
        public void TearDown()
        {
            RpgUiLocalization.SetLanguage(language);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private ST01WhiteReedBackstageHost Open(Facts facts)
        {
            var host = new ST01WhiteReedBackstageHost(() => true, () => true, () => true, () => true,
                facts.Read, facts.Write);
            Assert.That(host.TryOpen(root.transform), Is.True);
            Assert.That(host.ActiveView, Is.Not.Null);
            return host;
        }

        private static void Choose(ST01WhiteReedBackstageView view, Button choice)
        {
            view.Pager.FinishAll();
            Assert.That(choice.isActiveAndEnabled && choice.IsInteractable(), Is.True, choice.name);
            choice.onClick.Invoke();
        }

        private static void ReachChoice(ST01WhiteReedBackstageView view, bool liuManFirst)
        {
            Choose(view, view.LedgerButton);
            Choose(view, view.WastebasketButton);
            Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.InspectBackstage));
            Choose(view, view.RehearsalBookButton);
            Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.HearLiuLingAndLiuMan));
            Choose(view, liuManFirst ? view.AskLiuManButton : view.AskLiuLingButton);
            Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.HearLiuLingAndLiuMan));
            Choose(view, liuManFirst ? view.AskLiuLingButton : view.AskLiuManButton);
            Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.DecideDeparture));
        }

        private static void PlayCurtain(ST01WhiteReedBackstageView view)
        {
            Choose(view, view.SettleRefundButton);
            Choose(view, view.PassPropButton);
            Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.RescueAShaPerformance));
            Choose(view, view.WhisperLineButton);
        }

        [Test]
        public void TalkRouteSavesOnlyTheDepartureAfterTheCurtainAndKeepsTheFarewell()
        {
            var facts = new Facts();
            using var host = Open(facts);
            var view = host.ActiveView;
            int left = 0;
            view.LeaveAfterReading = () => left++;
            Assert.That(view.Body.text, Does.Contain("诸位看官"));
            ReachChoice(view, liuManFirst: true);
            Choose(view, view.TalkItOutButton);
            Assert.That(view.LeaveButton.gameObject.activeSelf, Is.False, "No backing out after the choice.");
            Assert.That(view.Body.text, Does.Contain("没有人吵"));
            Assert.That(facts.Writes, Is.Empty);
            PlayCurtain(view);
            Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.Completed));
            Assert.That(view.Session.PerformanceRescue, Is.EqualTo(ST01PerformanceRescue.UnnamedMaidOnStage));
            Assert.That(facts.Writes, Is.EqualTo(new[]
            {
                ST01RegionalStoryFacts.DepartureChoiceKey, ST01RegionalStoryFacts.DepartureConfirmedKey
            }));
            Assert.That(ST01RegionalStoryFacts.TryRead(facts.Read, out ST01RegionalOutcome saved), Is.True);
            Assert.That(saved.Departure, Is.EqualTo(ST01DepartureChoice.TalkTogether));
            view.Pager.FinishAll();
            Assert.That(view.Body.text, Does.Contain("青衣").And.Contain("先给我个准话").And.Contain("去镜湾的船天亮前开"));
            Assert.That(view.IsDisposed, Is.False);
            Choose(view, view.BackToPlainButton);
            Assert.That(left, Is.EqualTo(1));
            Assert.That(facts.Writes.Count, Is.EqualTo(2));
        }

        [Test]
        public void StagedRouteKeepsTheCostsAndSavesOnlyTheDeparture()
        {
            var facts = new Facts();
            using var host = Open(facts);
            var view = host.ActiveView;
            view.LeaveAfterReading = () => { };
            ReachChoice(view, liuManFirst: false);
            Choose(view, view.StageKidnappingButton);
            Assert.That(view.Body.text, Does.Not.Contain("没有人吵"));
            Assert.That(facts.Writes, Is.Empty);
            PlayCurtain(view);
            Assert.That(view.Session.PerformanceRescue, Is.EqualTo(ST01PerformanceRescue.VoiceBehindCurtain));
            Assert.That(facts.Writes, Is.EqualTo(new[]
            {
                ST01RegionalStoryFacts.DepartureChoiceKey, ST01RegionalStoryFacts.DepartureConfirmedKey
            }));
            Assert.That(ST01RegionalStoryFacts.TryRead(facts.Read, out ST01RegionalOutcome saved), Is.True);
            Assert.That(saved.Departure, Is.EqualTo(ST01DepartureChoice.StagedAbduction));
            view.Pager.FinishAll();
            Assert.That(view.Body.text, Does.Contain("到底谁把她带走了").And.Contain("还是要算")
                .And.Contain("去镜湾的船天亮前开"));
            Assert.That(view.BackToPlainButton.isActiveAndEnabled, Is.True);
        }

        [Test]
        public void LeavingBeforeTheChoiceWritesNothingAndRestartsAtTheHook()
        {
            var facts = new Facts();
            var host = Open(facts);
            var view = host.ActiveView;
            Assert.That(view.LeaveButton.gameObject.activeSelf, Is.False,
                "Without a way back there is no leave button.");
            view.LeaveAfterReading = host.Dispose;
            ReachChoice(view, liuManFirst: true);
            Assert.That(view.LeaveButton.isActiveAndEnabled, Is.True);
            view.LeaveButton.onClick.Invoke();
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(host.IsDisposed, Is.True);
            Assert.That(facts.Writes, Is.Empty);

            using var again = Open(facts);
            Assert.That(again.ActiveView.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.InspectBackstage));
            Assert.That(again.ActiveView.Body.text, Does.Contain("诸位看官"));

            // Closing the panel mid-curtain (an interruption) saves nothing either.
            ReachChoice(again.ActiveView, liuManFirst: false);
            Choose(again.ActiveView, again.ActiveView.TalkItOutButton);
            Choose(again.ActiveView, again.ActiveView.PassPropButton);
            again.Dispose();
            Assert.That(facts.Writes, Is.Empty);
            Assert.That(ST01WhiteReedBackstageSession.TryCreate(facts.Read, out _), Is.True);
        }

        [Test]
        public void RefusedSaveSaysNothingWasKept()
        {
            var facts = new Facts();
            bool atStop = true;
            using var host = new ST01WhiteReedBackstageHost(() => atStop, () => true, () => true, () => true,
                facts.Read, facts.Write);
            Assert.That(host.TryOpen(root.transform), Is.True);
            var view = host.ActiveView;
            int left = 0;
            view.LeaveAfterReading = () => left++;
            ReachChoice(view, liuManFirst: true);
            Choose(view, view.TalkItOutButton);
            atStop = false;
            PlayCurtain(view);
            Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.ReadyToCommit));
            Assert.That(facts.Writes, Is.Empty);
            view.Pager.FinishAll();
            Assert.That(view.Body.text, Does.Contain("这一晚没有记下来"));
            Choose(view, view.BackToPlainButton);
            Assert.That(left, Is.EqualTo(1));
        }

        [Test]
        public void HalfSavedChoiceLocksTheOtherOption()
        {
            var facts = new Facts();
            facts.Values[ST01RegionalStoryFacts.DepartureChoiceKey] = (int)ST01DepartureChoice.StagedAbduction;
            using var host = Open(facts);
            var view = host.ActiveView;
            ReachChoice(view, liuManFirst: true);
            view.Pager.FinishAll();
            Assert.That(view.TalkItOutButton.IsInteractable(), Is.False);
            Assert.That(view.StageKidnappingButton.IsInteractable(), Is.True);
            view.TalkItOutButton.onClick.Invoke();
            Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.DecideDeparture));
            Choose(view, view.StageKidnappingButton);
            PlayCurtain(view);
            Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.Completed));
            Assert.That(ST01RegionalStoryFacts.TryRead(facts.Read, out ST01RegionalOutcome saved), Is.True);
            Assert.That(saved.Departure, Is.EqualTo(ST01DepartureChoice.StagedAbduction));
        }

        [Test]
        public void LiuMansPageNeverShowsTheTicket()
        {
            var facts = new Facts();
            using var host = Open(facts);
            var view = host.ActiveView;
            Choose(view, view.WastebasketButton);
            Choose(view, view.RehearsalBookButton);
            Choose(view, view.LedgerButton);
            Assert.That(view.Body.text, Does.Not.Contain("船票"));
            Choose(view, view.AskLiuManButton);
            Assert.That(view.Body.text, Does.Contain("借伞人").And.Not.Contain("船票"));
            Assert.That(RpgUiLocalization.Get("st01.white_reed.liu_man", RpgUiLocalization.English),
                Does.Not.Contain("ticket"));
            Assert.That(RpgUiLocalization.Get("st01.white_reed.liu_man", RpgUiLocalization.Chinese),
                Does.Not.Contain("船票"));
            Choose(view, view.AskLiuLingButton);
            Assert.That(view.Body.text, Does.Contain("船票"));
        }

        [Test]
        public void EnglishCopySaysAShaoNeverASha()
        {
            var english = Resources.Load<StringTable>("Localization/RpgUI-en");
            Assert.That(english, Is.Not.Null);
            int checkedEntries = 0;
            foreach (var shared in english.SharedData.Entries)
            {
                if (!shared.Key.StartsWith("st01.white_reed.", StringComparison.Ordinal))
                    continue;
                string value = english.GetEntry(shared.Key)?.LocalizedValue ?? string.Empty;
                Assert.That(Regex.IsMatch(value, @"\bA Sha\b"), Is.False, shared.Key);
                checkedEntries++;
            }
            Assert.That(checkedEntries, Is.GreaterThan(30));
        }

        [Test]
        public void RouteStopsAreDistinctAndLabelledApart()
        {
            Assert.That(RpgCampaignRoute.TroupeStop, Is.Not.EqualTo(RpgCampaignRoute.FerryStop));
            foreach (string code in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                string ferry = RpgUiLocalization.Get("rc01.white_reed.map_label", code);
                string troupe = RpgUiLocalization.Get("st01.white_reed.map_label", code);
                Assert.That(troupe, Is.Not.EqualTo(ferry), code);
                Assert.That(troupe, Is.Not.EqualTo("st01.white_reed.map_label"), code);
                Assert.That(ferry, Is.Not.EqualTo("rc01.white_reed.map_label"), code);
            }
        }

        private static ReturnRegionalStoriesHubContext AtBackstage() => new ReturnRegionalStoriesHubContext
        {
            AtWhiteReedBackstage = () => true,
            LiuLingPresent = () => true,
            LiuManPresent = () => true,
            AShaoPerforming = () => true
        };

        [Test]
        public void HubOffersWhiteReedOnlyBeforeItsDepartureAndBeforeJingwan()
        {
            var facts = new Facts();
            using (var hub = new ReturnRegionalStoriesHubHost(root.transform,
                new ReturnRegionalStoriesHubContext(), facts.Read, facts.Write))
            {
                Assert.That(hub.IsStoryAvailable(ReturnRegionalStoryId.ST01WhiteReedBackstage), Is.True);
                Assert.That(hub.TryOpenStory(ReturnRegionalStoryId.ST01WhiteReedBackstage), Is.False,
                    "Availability is not proof of standing backstage.");
            }

            using (var hub = new ReturnRegionalStoriesHubHost(root.transform, AtBackstage(),
                facts.Read, facts.Write))
            {
                Assert.That(hub.TryOpenStory(ReturnRegionalStoryId.ST01WhiteReedBackstage), Is.True);
                Assert.That(hub.HasActiveStory, Is.True);
                Assert.That(hub.ActiveStory, Is.EqualTo(ReturnRegionalStoryId.ST01WhiteReedBackstage));
                var view = hub.ActiveST01WhiteReedHost.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(facts.Writes, Is.Empty);
                ReachChoice(view, liuManFirst: true);
                Choose(view, view.TalkItOutButton);
                PlayCurtain(view);
                Assert.That(hub.IsStorySettled(ReturnRegionalStoryId.ST01WhiteReedBackstage), Is.True);
                Assert.That(hub.IsStoryAvailable(ReturnRegionalStoryId.ST01WhiteReedBackstage), Is.False);
                Assert.That(hub.CountSettledStories(), Is.Zero, "White Reed is not a settled regional story.");
                Assert.That(hub.IsStorySettled(ReturnRegionalStoryId.ST01JingwanTheater), Is.False);
                hub.CloseActiveStory();
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(hub.TryOpenStory(ReturnRegionalStoryId.ST01WhiteReedBackstage), Is.False);
            }

            // Met first at Jingwan: White Reed can no longer happen.
            var jingwan = new Facts();
            Assert.That(ST01RegionalStoryFacts.TryRecordTheater(
                ST01TheaterChoice.KeepContractAndHearResidents, jingwan.Read, jingwan.Write), Is.True);
            using (var hub = new ReturnRegionalStoriesHubHost(root.transform, AtBackstage(),
                jingwan.Read, jingwan.Write))
            {
                Assert.That(hub.IsStoryAvailable(ReturnRegionalStoryId.ST01WhiteReedBackstage), Is.False);
                Assert.That(hub.TryOpenStory(ReturnRegionalStoryId.ST01WhiteReedBackstage), Is.False);
                Assert.That(hub.CountSettledStories(), Is.EqualTo(1));
            }
        }
    }
}
