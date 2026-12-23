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
    /// ST-06 on the west road (ST06WhiteReedStageVisit): Tao Ji waits at the
    /// stage where Qiaoxi's well was only when she came home from Red Salt;
    /// the well card opens only at the stage, going with her hands the stop
    /// over to the ST-06 story, its own facts are the only writes, and the
    /// stop ends by the stage before she leaves the road.
    /// </summary>
    public sealed class ST06WhiteReedStageVisitTests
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
            root = new GameObject("ST06 White Reed stage test root");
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

        private ST06WhiteReedStageVisit Visit() =>
            new ST06WhiteReedStageVisit(root.transform, Read, Write, () => live, () => stop);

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

        private static void Click(ST06TaoJiHomecomingView view, Func<ST06TaoJiHomecomingView, Button> button)
        {
            view.Pager.FinishAll();
            Button target = button(view);
            Assert.That(target.gameObject.activeInHierarchy && target.interactable, Is.True);
            target.onClick.Invoke();
        }

        private IRpgCampaignStopView OpenWell(ST06WhiteReedStageVisit visit,
            string body = ST06WhiteReedStageVisit.WellBodyKey)
        {
            stop = ST06WhiteReedStageVisit.StageStop;
            IRpgCampaignStopView opened = visit.Open(stop);
            Assert.That(opened, Is.Not.Null);
            Assert.That(visit.ActiveCard, Is.Not.Null);
            Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(body));
            Assert.That(opened.Panel, Is.SameAs(visit.ActiveCard.Panel));
            return opened;
        }

        private void SeedTaoJiHome(M07TaoJiVesselAssignment? vessel = null) =>
            ST06TaoJiHomecomingTests.SeedM07(values, taoJiRescued: true,
                taoJiVesselAssignment: vessel,
                receiverVesselReadyBerths: vessel == M07TaoJiVesselAssignment.ReceiverVessel ? 3 : 0);

        [Test]
        public void TheWellOpensOnlyAtTheStageAndNotNowWritesNothing()
        {
            SeedTaoJiHome();
            written.Clear();
            using (ST06WhiteReedStageVisit visit = Visit())
            {
                Assert.That(visit.Offered && visit.TaoJiByTheStage, Is.True, "Tao Ji waits by the stage.");
                Assert.That(visit.SameBoat, Is.True);
                Assert.That(visit.Open(ST06WhiteReedStageVisit.StageStop), Is.Null, "Not at the stage.");
                stop = RpgCampaignRoute.HillPathStop;
                Assert.That(visit.Open(ST06WhiteReedStageVisit.StageStop), Is.Null);
                Assert.That(visit.AtStage, Is.False);

                IRpgCampaignStopView well = OpenWell(visit);
                Press(visit.ActiveCard, ST06WhiteReedStageVisit.NotNowKey);
                Assert.That(well.IsDisposed, Is.True, "Not now closes the stop.");
                Assert.That(visit.ActiveView, Is.Null);
                Assert.That(visit.Offered, Is.True, "She is still there.");

                live = false;
                Assert.That(visit.Open(ST06WhiteReedStageVisit.StageStop), Is.Null, "Off the road.");
                Assert.That(visit.TaoJiByTheStage, Is.False);
                Assert.That(written, Is.Empty);
            }
        }

        [Test]
        public void GoingHomeWithHerWritesOnlyHerOwnFactsThenEndsByTheStage()
        {
            SeedTaoJiHome();
            written.Clear();
            using (ST06WhiteReedStageVisit visit = Visit())
            {
                IRpgCampaignStopView well = OpenWell(visit);
                AssertShortPortraitChoices(visit, visit.ActiveCard, "st06-white-reed-well", 2);
                Press(visit.ActiveCard, ST06WhiteReedStageVisit.GoWithHerKey);
                ST06TaoJiHomecomingView view = visit.ActiveView;
                Assert.That(view, Is.Not.Null, "Going with her opens the ST-06 story.");
                Assert.That(visit.ActiveCard, Is.Null, "The story replaces the well card.");
                Assert.That(well.IsDisposed, Is.False);
                Assert.That(well.Panel, Is.SameAs(view.Panel), "The stop stays open on the story.");
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.ResolveChair));

                Click(view, v => v.TaoJiExplainsButton);
                Click(view, v => v.HoldWelcomeDinnerButton);
                Assert.That(written, Is.Empty, "Nothing is saved before she says goodbye.");
                Click(view, v => v.SettleButton);

                Assert.That(view.IsDisposed, Is.True);
                Assert.That(visit.IsSettled, Is.True);
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(Read, out ST06HomecomingRecord? saved) && saved.HasValue, Is.True);
                Assert.That(saved.Value.ChairResolution, Is.EqualTo(ST06ChairResolution.TaoJiExplainsHerself));
                Assert.That(saved.Value.WelcomeDinnerHeld, Is.True);
                Assert.That(written.All(key => key.StartsWith("rpg.story.st06.", StringComparison.Ordinal)), Is.True,
                    "Only ST-06's own facts are written: " + string.Join(", ", written));

                // The stop stays open by the stage, then closes to the road.
                Assert.That(well.IsDisposed, Is.False);
                Assert.That(visit.ActiveCard, Is.Not.Null);
                Assert.That(well.Panel, Is.SameAs(visit.ActiveCard.Panel));
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST06WhiteReedStageVisit.EndingBodyKey));
                Assert.That(visit.TaoJiByTheStage, Is.True, "She is beside you at the stage.");
                AssertShortPortraitChoices(visit, visit.ActiveCard, "st06-white-reed-ending", 1);
                Press(visit.ActiveCard, ST06WhiteReedStageVisit.CloseKey);
                Assert.That(well.IsDisposed, Is.True);

                int writes = written.Count;
                Assert.That(visit.Offered, Is.False, "A settled homecoming lists no entry on the road.");
                Assert.That(visit.TaoJiByTheStage, Is.False, "She has gone home.");
                Assert.That(visit.Open(ST06WhiteReedStageVisit.StageStop), Is.Null);
                Assert.That(written.Count, Is.EqualTo(writes));
            }
        }

        [Test]
        public void TaoJiHomeOnTheReceiverVesselAlsoWaitsByTheStage()
        {
            SeedTaoJiHome(M07TaoJiVesselAssignment.ReceiverVessel);
            Assert.That(M07ExtractionFacts.TryReadReturnVoyage(Read, out M07ReturnVoyageOutcome voyage) &&
                voyage == M07ReturnVoyageOutcome.PlayedWithTaoJiOnReceiverVessel, Is.True);
            using (ST06WhiteReedStageVisit visit = Visit())
            {
                Assert.That(visit.Offered, Is.True);
                Assert.That(visit.SameBoat, Is.False, "The player did not see her fix the rudder.");
                OpenWell(visit, ST06WhiteReedStageVisit.WellStrangerBodyKey);
                Press(visit.ActiveCard, ST06WhiteReedStageVisit.GoWithHerKey);
                Assert.That(visit.ActiveView, Is.Not.Null);
            }
        }

        [Test]
        public void WithoutTaoJiTheStageStaysEmpty()
        {
            ST06TaoJiHomecomingTests.SeedM07(values, taoJiRescued: false);
            written.Clear();
            using (ST06WhiteReedStageVisit visit = Visit())
            {
                stop = ST06WhiteReedStageVisit.StageStop;
                Assert.That(visit.Offered, Is.False);
                Assert.That(visit.TaoJiByTheStage, Is.False);
                Assert.That(visit.Open(ST06WhiteReedStageVisit.StageStop), Is.Null);
                Assert.That(written, Is.Empty);
            }
        }

        private static void AssertShortPortraitChoices(ST06WhiteReedStageVisit visit,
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
