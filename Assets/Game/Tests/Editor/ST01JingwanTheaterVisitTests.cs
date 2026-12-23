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
    /// ST-01's second encounter on the Jingwan quay (ST01JingwanTheaterVisit):
    /// every step is earned at its own stop in order, each way through needs
    /// its own errands, the boycott is confirmed and closes the other two,
    /// nothing is written before the final choice, and the evidence is gone
    /// once the player is off this arrival's quay.
    /// </summary>
    public sealed class ST01JingwanTheaterVisitTests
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
            root = new GameObject("ST01 Jingwan theater test root");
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

        private ST01JingwanTheaterVisit Visit() =>
            new ST01JingwanTheaterVisit(root.transform, Read, Write, () => live, () => stop);

        private static string En(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.English);

        private static string[] Labels(RpgStoryChoiceCardView card) =>
            Enumerable.Range(0, card.ChoiceCount)
                .Select(i => card.Choice(i).GetComponentInChildren<Text>().text).ToArray();

        private static bool Offers(RpgStoryChoiceCardView card, string key) => Labels(card).Contains(En(key));

        private static void Press(RpgStoryChoiceCardView card, string key)
        {
            int index = Array.IndexOf(Labels(card), En(key));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "No choice " + key + " on the card.");
            card.Choice(index).onClick.Invoke();
        }

        /// <summary>Open the stop's card, press each choice in turn, and leave.</summary>
        private void Do(ST01JingwanTheaterVisit visit, string at, params string[] keys)
        {
            stop = at;
            Assert.That(visit.Open(at), Is.Not.Null, at);
            RpgStoryChoiceCardView card = visit.ActiveCard;
            foreach (string key in keys)
                Press(card, key);
            if (visit.ActiveCard != null)
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
            Assert.That(visit.ActiveCard, Is.Null, "Go On closes the card.");
        }

        private void ThroughTheArgument(ST01JingwanTheaterVisit visit)
        {
            Do(visit, ST01JingwanTheaterVisit.StepsStop, ST01JingwanTheaterVisit.HearKey);
            Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.OriginalKey);
            Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.CutKey);
            Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.RehearsalKey);
            Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.DoorplatesLineKey);
            Assert.That(visit.Argued, Is.True);
        }

        [Test]
        public void EachStepIsEarnedInOrderAtItsOwnStopAndNothingIsWritten()
        {
            using (ST01JingwanTheaterVisit visit = Visit())
            {
                // Backstage first: the door stays half shut until the boatmen are heard.
                stop = ST01JingwanTheaterVisit.BackstageStop;
                Assert.That(visit.Open(stop), Is.Not.Null);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.BackstageClosedKey));
                Assert.That(visit.ActiveCard.ChoiceCount, Is.EqualTo(1));
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);

                // The warehouse and the portrait have nothing to do before the argument.
                stop = ST01JingwanTheaterVisit.WarehouseStop;
                visit.Open(stop);
                Assert.That(Offers(visit.ActiveCard, ST01JingwanTheaterVisit.BookKey), Is.False);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
                stop = ST01JingwanTheaterVisit.PortraitStop;
                visit.Open(stop);
                Assert.That(Offers(visit.ActiveCard, ST01JingwanTheaterVisit.ReadAloudKey), Is.False);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);

                Do(visit, ST01JingwanTheaterVisit.StepsStop, ST01JingwanTheaterVisit.HearKey);
                Assert.That(visit.DisplacedResidentsHeard, Is.True);
                Assert.That(visit.OriginalScriptRead || visit.RevisedScriptRead || visit.RehearsalObserved, Is.False);

                stop = ST01JingwanTheaterVisit.BackstageStop;
                visit.Open(stop);
                Assert.That(Offers(visit.ActiveCard, ST01JingwanTheaterVisit.RehearsalKey), Is.False,
                    "The rehearsal waits for both scripts.");
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.OriginalKey);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.OriginalReadKey));
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
                Do(visit, stop, ST01JingwanTheaterVisit.CutKey);
                Assert.That(visit.OriginalScriptRead && visit.RevisedScriptRead, Is.True);
                Assert.That(visit.LiuLingAtStageDoor, Is.False, "She is on stage until the rehearsal.");

                Do(visit, stop, ST01JingwanTheaterVisit.RehearsalKey);
                Assert.That(visit.RehearsalObserved, Is.True);
                Assert.That(visit.LiuLingAtStageDoor && visit.LiuLingPresent, Is.True);
                stop = ST01JingwanTheaterVisit.StepsStop;
                Assert.That(visit.LiuLingPresent, Is.False, "She is at the stage door, not on the steps.");

                // Without the White Reed night her old departure is not hers to be asked about.
                stop = ST01JingwanTheaterVisit.BackstageStop;
                visit.Open(stop);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.ArgueBodyKey));
                Assert.That(Offers(visit.ActiveCard, ST01JingwanTheaterVisit.WhiteReedLineKey), Is.False);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.DoorplatesLineKey);
                Assert.That(visit.Argued, Is.True);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);

                // No way through yet: the stage door asks for something real.
                visit.Open(stop);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.PrepareKey));
                Assert.That(Offers(visit.ActiveCard, ST01JingwanTheaterVisit.DecideKey), Is.False);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
                Assert.That(visit.ActiveChoiceView, Is.Null);
                Assert.That(written, Is.Empty, "Nothing on the way is saved.");
            }
        }

        [Test]
        public void TheWhiteReedLineIsOfferedOnlyAfterThatNightWasSaved()
        {
            Assert.That(ST01RegionalStoryFacts.TryRecordDeparture(ST01DepartureChoice.TalkTogether, Read, Write),
                Is.True);
            written.Clear();
            using (ST01JingwanTheaterVisit visit = Visit())
            {
                Do(visit, ST01JingwanTheaterVisit.StepsStop, ST01JingwanTheaterVisit.HearKey);
                Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.OriginalKey);
                Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.CutKey);
                Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.RehearsalKey);
                stop = ST01JingwanTheaterVisit.BackstageStop;
                visit.Open(stop);
                Assert.That(Offers(visit.ActiveCard, ST01JingwanTheaterVisit.DoorplatesLineKey), Is.True);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.WhiteReedLineKey);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.WhiteReedAfterKey));
                Assert.That(written, Is.Empty);
            }
        }

        [Test]
        public void EachWayThroughNeedsItsOwnErrands()
        {
            using (ST01JingwanTheaterVisit visit = Visit())
            {
                ThroughTheArgument(visit);

                // Rewrite: the neighbours are asked only once a stage is booked.
                stop = ST01JingwanTheaterVisit.StepsStop;
                visit.Open(stop);
                Assert.That(Offers(visit.ActiveCard, ST01JingwanTheaterVisit.TicketsKey), Is.False);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
                Do(visit, ST01JingwanTheaterVisit.WarehouseStop, ST01JingwanTheaterVisit.BookKey);
                Assert.That(visit.AlternateStageAndFundingPrepared, Is.False);
                Do(visit, ST01JingwanTheaterVisit.StepsStop, ST01JingwanTheaterVisit.TicketsKey);
                Assert.That(visit.AlternateStageAndFundingPrepared, Is.True);

                // Keep the contract: the boatmen and the manager, each at their own door.
                Do(visit, ST01JingwanTheaterVisit.StepsStop, ST01JingwanTheaterVisit.ForumKey);
                Assert.That(visit.PostshowResidentsForumArranged, Is.False);
                Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.ManagerKey);
                Assert.That(visit.PostshowResidentsForumArranged, Is.True);
                Assert.That(visit.PublicBoycottActuallyDeclared, Is.False);
                Assert.That(written, Is.Empty);
            }
        }

        [Test]
        public void TheBoycottIsConfirmedThenClosesTheOtherTwoWays()
        {
            using (ST01JingwanTheaterVisit visit = Visit())
            {
                ThroughTheArgument(visit);
                Do(visit, ST01JingwanTheaterVisit.WarehouseStop, ST01JingwanTheaterVisit.BookKey);
                Do(visit, ST01JingwanTheaterVisit.StepsStop, ST01JingwanTheaterVisit.TicketsKey);
                Assert.That(visit.AlternateStageAndFundingPrepared, Is.True);

                stop = ST01JingwanTheaterVisit.PortraitStop;
                visit.Open(stop);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.ReadAloudKey);
                Assert.That(visit.PublicBoycottActuallyDeclared, Is.False, "The first press only warns.");
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.ReadAloudConfirmKey));
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
                Assert.That(visit.PublicBoycottActuallyDeclared, Is.False, "Walking away reads nothing.");

                Do(visit, stop, ST01JingwanTheaterVisit.ReadAloudKey, ST01JingwanTheaterVisit.ReadAloudKey);
                Assert.That(visit.PublicBoycottActuallyDeclared, Is.True);
                Assert.That(visit.AlternateStageAndFundingPrepared, Is.False, "A boycott ends the rewrite.");
                stop = ST01JingwanTheaterVisit.StepsStop;
                visit.Open(stop);
                Assert.That(Offers(visit.ActiveCard, ST01JingwanTheaterVisit.ForumKey), Is.False);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
                stop = ST01JingwanTheaterVisit.BackstageStop;
                visit.Open(stop);
                Assert.That(Offers(visit.ActiveCard, ST01JingwanTheaterVisit.ManagerKey), Is.False);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
                Assert.That(visit.PublicBoycottActuallyDeclared, Is.True, "Nothing takes it back.");
                Assert.That(written, Is.Empty);
            }
        }

        [Test]
        public void TheStageDoorOpensTheChoiceWithOnlyThePreparedWayAndOnlyItIsSaved()
        {
            using (ST01JingwanTheaterVisit visit = Visit())
            {
                ThroughTheArgument(visit);
                Do(visit, ST01JingwanTheaterVisit.StepsStop, ST01JingwanTheaterVisit.ForumKey);
                Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.ManagerKey);

                stop = ST01JingwanTheaterVisit.BackstageStop;
                IRpgCampaignStopView held = visit.Open(stop);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.ReadyKey));
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.DecideKey);
                ST01TheaterChoiceView view = visit.ActiveChoiceView;
                Assert.That(view, Is.Not.Null);
                Assert.That(visit.ActiveCard, Is.Null, "The choice replaces the card.");
                Assert.That(held.IsDisposed, Is.False, "The stop stays open on the choice.");
                Assert.That(held.Panel, Is.SameAs(view.Panel));
                view.Pager.FinishAll();
                Assert.That(view.RewriteButton.interactable, Is.False);
                Assert.That(view.BoycottButton.interactable, Is.False);
                Assert.That(view.ContractButton.interactable, Is.True);
                Assert.That(written, Is.Empty);

                view.ContractButton.onClick.Invoke();
                Assert.That(written, Is.EqualTo(new[]
                {
                    ST01RegionalStoryFacts.TheaterChoiceKey, ST01RegionalStoryFacts.TheaterConfirmedKey
                }));
                Assert.That(ST01RegionalStoryFacts.TryRead(Read, out ST01RegionalOutcome outcome), Is.True);
                Assert.That(outcome.Theater, Is.EqualTo(ST01TheaterChoice.KeepContractAndHearResidents));
                Assert.That(held.IsDisposed, Is.True, "Choosing closes the stop.");

                // Settled: the stage door only says so.
                visit.Open(stop);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.SettledKey));
            }
        }

        [Test]
        public void AHalfSavedChoiceOpensOnlyWithItsOwnWayReady()
        {
            // An earlier attempt saved the boycott but not its confirmation.
            values[ST01RegionalStoryFacts.TheaterChoiceKey] = (int)ST01TheaterChoice.PublicBoycott;
            using (ST01JingwanTheaterVisit visit = Visit())
            {
                ThroughTheArgument(visit);
                Do(visit, ST01JingwanTheaterVisit.StepsStop, ST01JingwanTheaterVisit.ForumKey);
                Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.ManagerKey);
                Assert.That(visit.PostshowResidentsForumArranged, Is.True);
                Assert.That(visit.ChoosableWayReady, Is.False,
                    "The choice screen has no way back: it opens only when the saved choice can be finished.");
                stop = ST01JingwanTheaterVisit.BackstageStop;
                visit.Open(stop);
                Assert.That(Offers(visit.ActiveCard, ST01JingwanTheaterVisit.DecideKey), Is.False);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
                Assert.That(written, Is.Empty);
            }
        }

        [Test]
        public void OffThisArrivalsQuayNothingCountsAndNoStopOpens()
        {
            using (ST01JingwanTheaterVisit visit = Visit())
            {
                ThroughTheArgument(visit);
                Do(visit, ST01JingwanTheaterVisit.StepsStop, ST01JingwanTheaterVisit.ForumKey);
                Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.ManagerKey);
                live = false;
                Assert.That(visit.DisplacedResidentsHeard || visit.OriginalScriptRead || visit.RevisedScriptRead ||
                    visit.RehearsalObserved || visit.LiuLingPresent || visit.PostshowResidentsForumArranged ||
                    visit.AtJingwanTheater, Is.False);
                Assert.That(visit.Open(ST01JingwanTheaterVisit.BackstageStop), Is.Null);
                Assert.That(visit.Regional.TryOpenStory(ReturnRegionalStoryId.ST01JingwanTheater), Is.False);

                // Back on the quay (a ferry trip in the same arrival) the steps are remembered.
                live = true;
                Assert.That(visit.PostshowResidentsForumArranged, Is.True);
            }
            using (ST01JingwanTheaterVisit fresh = Visit())
                Assert.That(fresh.DisplacedResidentsHeard || fresh.PostshowResidentsForumArranged, Is.False,
                    "A new arrival plays the theater again.");
            Assert.That(written, Is.Empty);
        }

        [Test]
        public void StepsAndArgueCardsKeep44PxTargetsInShortPortrait()
        {
            Assert.That(ST01RegionalStoryFacts.TryRecordDeparture(ST01DepartureChoice.TalkTogether, Read, Write),
                Is.True);
            written.Clear();
            using (ST01JingwanTheaterVisit visit = Visit())
            {
                stop = ST01JingwanTheaterVisit.StepsStop;
                Assert.That(visit.Open(stop), Is.Not.Null);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.StepsBodyKey));
                AssertShortPortraitChoices(visit, visit.ActiveCard, "st01-jingwan-steps", 2);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.HearKey);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);

                Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.OriginalKey);
                Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.CutKey);
                Do(visit, ST01JingwanTheaterVisit.BackstageStop, ST01JingwanTheaterVisit.RehearsalKey);

                stop = ST01JingwanTheaterVisit.BackstageStop;
                Assert.That(visit.Open(stop), Is.Not.Null);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST01JingwanTheaterVisit.ArgueBodyKey));
                AssertShortPortraitChoices(visit, visit.ActiveCard, "st01-jingwan-argue", 3);
                Press(visit.ActiveCard, ST01JingwanTheaterVisit.CloseKey);
            }
        }

        private static void AssertShortPortraitChoices(ST01JingwanTheaterVisit visit,
            RpgStoryChoiceCardView card, string stage, int choiceCount)
        {
            const float portraitAspect = 320f / 568f;
            float pixelsPerUnit = 568f / RpgUiTheme.LogicalCanvasSize(portraitAspect).y;
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    visit.LayoutForViewportAspect(portraitAspect);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(card.Body.preferredHeight,
                        Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                        $"{stage} ({lang}) portrait body must fit.");
                    float previousBottom = float.PositiveInfinity;
                    for (int i = 0; i < choiceCount; i++)
                    {
                        Button choice = card.Choice(i);
                        Assert.That(choice.gameObject.activeInHierarchy && choice.IsInteractable(), Is.True,
                            $"{stage} ({lang}) choice {i} must be active and interactable.");
                        var rect = (RectTransform)choice.transform;
                        Assert.That(rect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                            $"{stage} ({lang}) choice {i} must meet the 44px portrait target floor.");
                        float top = rect.anchoredPosition.y + rect.rect.height * 0.5f;
                        Assert.That(top, Is.LessThan(previousBottom),
                            $"{stage} ({lang}) choice targets must not overlap.");
                        previousBottom = rect.anchoredPosition.y - rect.rect.height * 0.5f;
                        Text label = choice.GetComponentInChildren<Text>();
                        Assert.That(label, Is.Not.Null);
                        Assert.That(label.text, Is.Not.Empty);
                        Assert.That(label.preferredHeight,
                            Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                            $"{stage} ({lang}) choice {i} label must fit inside its button.");
                    }
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, $"{stage}-{suffix}-320x568", 320, 568);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                visit.LayoutForViewportAspect(16f / 9f);
            }
        }
    }
}
