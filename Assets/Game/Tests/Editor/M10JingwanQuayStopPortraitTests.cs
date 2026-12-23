using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Short-portrait (320x568) touch-target checks for M10's Jingwan quay
    /// stop cards (pastry stall, locked hall door, reopened bench, and hall reminder).
    /// </summary>
    public sealed class M10JingwanQuayStopPortraitTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp() => root = new GameObject("M10 quay stop portrait tests");

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void QuayStopCardsKeep44PxTargetsInShortPortrait()
        {
            Dictionary<string, int> values = M10JingwanArrivalTests.SeedThroughBerthTable();
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M10WorldNoticeThreeFacts.TryRecord(read, write), Is.True);

            using (M10JingwanArrival trip = M10JingwanArrival.Begin(
                root.transform, read, write, () => true, () => null))
            {
                Assert.That(trip, Is.Not.Null);
                InvokePrivate(trip, "OnFerry");
                trip.ActiveCard.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
                Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.Crossing));
                trip.ActiveCard.Choice(0).onClick.Invoke();
                Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.Quay));

                InvokePrivate(trip, "OpenPastry");
                RpgStoryChoiceCardView pastry = trip.ActiveCard;
                Assert.That(pastry, Is.Not.Null);
                Assert.That(pastry.BodyKey, Is.EqualTo(M10JingwanArrival.PastryKey));
                AssertShortPortraitChoice(trip, pastry, "m10-pastry");
                pastry.Choice(0).onClick.Invoke();
                Assert.That(trip.ActiveCard, Is.Null);

                InvokePrivate(trip, "OpenHall");
                RpgStoryChoiceCardView locked = trip.ActiveCard;
                Assert.That(locked, Is.Not.Null);
                Assert.That(locked.BodyKey, Is.EqualTo(M10JingwanArrival.HallLockedKey));
                AssertShortPortraitChoice(trip, locked, "m10-hall-locked");
                locked.Choice(0).onClick.Invoke();
                Assert.That(trip.ActiveCard, Is.Null);

                ((RpgStoryChoiceCardView)trip.OpenRegistry()).Choice(0).onClick.Invoke();
                var bench = (RpgStoryChoiceCardView)trip.OpenBench();
                bench.Choice(M10JingwanArrival.FamilyChoice).onClick.Invoke();
                bench.Choice(0).onClick.Invoke();
                Assert.That(trip.ThreeRecordsMatched, Is.True);

                var reopenedBench = (RpgStoryChoiceCardView)trip.OpenBench();
                Assert.That(reopenedBench, Is.Not.Null);
                Assert.That(reopenedBench.BodyKey,
                    Is.EqualTo(M10JingwanArrival.MatchedFor(trip.RuiyaOutcome == M09RuiyaOutcome.Rescued)));
                AssertShortPortraitChoice(trip, reopenedBench, "m10-bench-reopen");
                reopenedBench.Choice(0).onClick.Invoke();
                Assert.That(trip.ActiveCard, Is.Null);

                string expectedReminder = trip.HallReminderKey;
                Assert.That(expectedReminder, Is.Not.Null);
                InvokePrivate(trip, "OpenHall");
                RpgStoryChoiceCardView reminder = trip.ActiveCard;
                Assert.That(reminder, Is.Not.Null);
                Assert.That(reminder.BodyKey, Is.EqualTo(expectedReminder));
                AssertShortPortraitChoice(trip, reminder, "m10-hall-reminder");
                reminder.Choice(0).onClick.Invoke();
                Assert.That(trip.ActiveCard, Is.Null);
            }
        }

        private static void InvokePrivate(M10JingwanArrival trip, string methodName) =>
            typeof(M10JingwanArrival)
                .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(trip, null);

        private static void AssertShortPortraitChoice(M10JingwanArrival trip,
            RpgStoryChoiceCardView card, string stage)
        {
            const float portraitAspect = 320f / 568f;
            float pixelsPerUnit = 568f / RpgUiTheme.LogicalCanvasSize(portraitAspect).y;
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    trip.LayoutForViewportAspect(portraitAspect);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(card.Body.preferredHeight,
                        Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                        $"{stage} ({lang}) portrait body must fit.");
                    Button choice = card.Choice(0);
                    Assert.That(choice.gameObject.activeInHierarchy && choice.IsInteractable(), Is.True,
                        $"{stage} ({lang}) choice 0 must be active and interactable.");
                    var rect = (RectTransform)choice.transform;
                    Assert.That(rect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                        $"{stage} ({lang}) choice 0 must meet the 44px portrait target floor.");
                    Text label = choice.GetComponentInChildren<Text>();
                    Assert.That(label, Is.Not.Null);
                    Assert.That(label.text, Is.Not.Empty);
                    Assert.That(label.preferredHeight,
                        Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                        $"{stage} ({lang}) choice 0 label must fit inside its button.");
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, $"{stage}-{suffix}-320x568", 320, 568);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                trip.LayoutForViewportAspect(16f / 9f);
            }
        }
    }
}
