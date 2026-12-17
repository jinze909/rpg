using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// ST-05 on the Jingwan quay (ST05JingwanCourtyardVisit): the gate
    /// opens only at the courtyard, going in hands the stop over to the
    /// ST-05 story, the household and Cheng Wu's own decision are the only
    /// writes, the stop then shows how it ended, and a household saved
    /// without his decision reopens at the letter.
    /// </summary>
    public sealed class ST05JingwanCourtyardVisitTests
    {
        private GameObject root;
        private string previousLanguage;
        private readonly HashSet<EventSystem> previousEventSystems = new HashSet<EventSystem>();
        private Dictionary<string, int> values;
        private List<string> written;
        private bool live;
        private string stop;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            previousEventSystems.Clear();
            previousEventSystems.UnionWith(
                UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include));
            root = new GameObject("ST05 Jingwan courtyard test root");
            values = new Dictionary<string, int>();
            written = new List<string>();
            live = true;
            stop = null;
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

        private int Read(string key) => values.TryGetValue(key, out int value) ? value : 0;

        private void Write(string key, int value)
        {
            written.Add(key);
            values[key] = value;
        }

        private ST05JingwanCourtyardVisit Visit() =>
            new ST05JingwanCourtyardVisit(root.transform, Read, Write, () => live, () => stop);

        private static string En(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.English);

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

        private static void Click(ST05TwoDoorsView view, Func<ST05TwoDoorsView, Button> button)
        {
            view.Pager.FinishAll();
            Button target = button(view);
            Assert.That(target.gameObject.activeInHierarchy && target.interactable, Is.True);
            target.onClick.Invoke();
        }

        private IRpgCampaignStopView OpenGate(ST05JingwanCourtyardVisit visit, string body)
        {
            stop = ST05JingwanCourtyardVisit.CourtyardStop;
            IRpgCampaignStopView opened = visit.Open(stop);
            Assert.That(opened, Is.Not.Null);
            Assert.That(visit.ActiveCard, Is.Not.Null);
            Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(body));
            Assert.That(opened.Panel, Is.SameAs(visit.ActiveCard.Panel));
            return opened;
        }

        private ST05TwoDoorsView GoIn(ST05JingwanCourtyardVisit visit, IRpgCampaignStopView stopPanel)
        {
            Press(visit.ActiveCard, ST05JingwanCourtyardVisit.GoInKey);
            ST05TwoDoorsView view = visit.ActiveView;
            Assert.That(view, Is.Not.Null, "Going in opens the ST-05 story.");
            Assert.That(visit.ActiveCard, Is.Null, "The story replaces the gate card.");
            Assert.That(stopPanel.IsDisposed, Is.False);
            Assert.That(stopPanel.Panel, Is.SameAs(view.Panel), "The stop stays open on the story.");
            return view;
        }

        [Test]
        public void TheGateOpensOnlyAtTheCourtyardAndNotNowWritesNothing()
        {
            using (ST05JingwanCourtyardVisit visit = Visit())
            {
                Assert.That(visit.Open(ST05JingwanCourtyardVisit.CourtyardStop), Is.Null, "Not at the gate.");
                stop = M10JingwanArrival.BenchStop;
                Assert.That(visit.Open(ST05JingwanCourtyardVisit.CourtyardStop), Is.Null);
                Assert.That(visit.AtJingwanCourtyard, Is.False);

                IRpgCampaignStopView gate = OpenGate(visit, ST05JingwanCourtyardVisit.GateBodyKey);
                Assert.That(visit.AtJingwanCourtyard && visit.IsOpen && !visit.IsSettled, Is.True);
                Press(visit.ActiveCard, ST05JingwanCourtyardVisit.NotNowKey);
                Assert.That(gate.IsDisposed, Is.True, "Not now closes the stop.");
                Assert.That(visit.ActiveView, Is.Null);

                live = false;
                Assert.That(visit.Open(ST05JingwanCourtyardVisit.CourtyardStop), Is.Null, "Off the quay.");
                Assert.That(written, Is.Empty);
            }
        }

        [Test]
        public void TheWholeHousewarmingWritesOnlyItsOwnFactsThenShowsHowItEnded()
        {
            using (ST05JingwanCourtyardVisit visit = Visit())
            {
                IRpgCampaignStopView gate = OpenGate(visit, ST05JingwanCourtyardVisit.GateBodyKey);
                ST05TwoDoorsView view = GoIn(visit, gate);
                Assert.That(view.Session.Phase, Is.EqualTo(ST05TwoDoorsPhase.UnblockStaircase));
                Assert.That(view.ReturnBedButton.interactable, Is.True, "Sending the bed back is a real choice.");

                Click(view, v => v.ConvertToBenchesButton);
                Click(view, v => v.TestMarketGiftsButton);
                Click(view, v => v.ResolveCourtyardButton);
                Click(view, v => v.HearBothPartnersButton);
                Assert.That(view.Session.Phase, Is.EqualTo(ST05TwoDoorsPhase.AgreeHomeAndKeys));
                view.Pager.FinishAll();
                Assert.That(view.KeepTwoDoorsButton.interactable && view.TrialSharedHomeButton.interactable, Is.True,
                    "Both ways of living are theirs to choose.");
                Assert.That(written, Is.Empty, "Nothing is saved before the household.");

                Click(view, v => v.KeepTwoDoorsButton);
                Assert.That(view.Session.Phase, Is.EqualTo(ST05TwoDoorsPhase.AwaitChengOwnJobDecision));
                Assert.That(visit.IsSettled, Is.False);
                Click(view, v => v.ChengOutsideSurveyButton);

                Assert.That(view.IsDisposed, Is.True);
                Assert.That(visit.IsSettled && visit.ChengWuAway, Is.True);
                Assert.That(ST05TwoDoorsFacts.TryRead(Read, out ST05TwoDoorsOutcome? saved) && saved.HasValue, Is.True);
                Assert.That(saved.Value.Home.Arrangement, Is.EqualTo(ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable));
                Assert.That(saved.Value.Assignment, Is.EqualTo(ST05ChengAssignment.AcceptOutsideSurvey));
                Assert.That(written.All(key => key.StartsWith("rpg.story.st05.", StringComparison.Ordinal)), Is.True,
                    "Only ST-05's own facts are written.");

                // The stop stays open on how it ended, then closes to the quay.
                Assert.That(gate.IsDisposed, Is.False);
                Assert.That(visit.ActiveCard, Is.Not.Null);
                Assert.That(gate.Panel, Is.SameAs(visit.ActiveCard.Panel));
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST05JingwanCourtyardVisit.EndingLeavesKey));
                Press(visit.ActiveCard, ST05JingwanCourtyardVisit.CloseKey);
                Assert.That(gate.IsDisposed, Is.True);

                int writes = written.Count;
                OpenGate(visit, ST05JingwanCourtyardVisit.LeftKey);
                Assert.That(visit.ActiveCard.ChoiceCount, Is.EqualTo(1), "A settled yard only says how it is.");
                Press(visit.ActiveCard, ST05JingwanCourtyardVisit.CloseKey);
                Assert.That(written.Count, Is.EqualTo(writes));
            }
        }

        [Test]
        public void AHouseholdSavedWithoutHisDecisionReopensAtTheLetter()
        {
            using (ST05JingwanCourtyardVisit visit = Visit())
            {
                ST05TwoDoorsView view = GoIn(visit, OpenGate(visit, ST05JingwanCourtyardVisit.GateBodyKey));
                Click(view, v => v.RemoveDoorFrameButton);
                Click(view, v => v.TestMarketGiftsButton);
                Click(view, v => v.ResolveCourtyardButton);
                Click(view, v => v.HearBothPartnersButton);
                Click(view, v => v.TrialSharedHomeButton);
                Assert.That(view.Session.Phase, Is.EqualTo(ST05TwoDoorsPhase.AwaitChengOwnJobDecision));

                // The player walks off before Cheng Wu decides.
                visit.Regional.CloseActiveStory();
                stop = null;
                Assert.That(visit.ActiveView, Is.Null);
                Assert.That(visit.IsSettled, Is.False);

                IRpgCampaignStopView gate = OpenGate(visit, ST05JingwanCourtyardVisit.LetterBodyKey);
                ST05TwoDoorsView letter = GoIn(visit, gate);
                Assert.That(letter.Session.Phase, Is.EqualTo(ST05TwoDoorsPhase.AwaitChengOwnJobDecision));
                Click(letter, v => v.ChengStayLocalButton);
                Assert.That(visit.IsSettled, Is.True);
                Assert.That(visit.ChengWuAway, Is.False);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST05JingwanCourtyardVisit.EndingStaysKey));
                Assert.That(ST05TwoDoorsFacts.TryRead(Read, out ST05TwoDoorsOutcome? saved) && saved.HasValue, Is.True);
                Assert.That(saved.Value.Home.Arrangement,
                    Is.EqualTo(ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio));
                Assert.That(saved.Value.Assignment, Is.EqualTo(ST05ChengAssignment.StayLocal));
                Press(visit.ActiveCard, ST05JingwanCourtyardVisit.CloseKey);
                OpenGate(visit, ST05JingwanCourtyardVisit.StayedKey);
            }
        }

        [Test]
        public void WalkingOffTheGateBeforeGoingInOpensNothing()
        {
            using (ST05JingwanCourtyardVisit visit = Visit())
            {
                OpenGate(visit, ST05JingwanCourtyardVisit.GateBodyKey);
                RpgStoryChoiceCardView gate = visit.ActiveCard;
                stop = null;
                Press(gate, ST05JingwanCourtyardVisit.GoInKey);
                Assert.That(visit.ActiveView, Is.Null, "The story opens only at the courtyard.");
                Assert.That(written, Is.Empty);
            }
        }
    }
}
