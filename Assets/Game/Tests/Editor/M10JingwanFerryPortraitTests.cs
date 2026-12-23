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
    /// Short-portrait (320x568) touch-target checks for M10's Linchao ferry
    /// deadline card and strait-crossing card.
    /// </summary>
    public sealed class M10JingwanFerryPortraitTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp() => root = new GameObject("M10 ferry portrait tests");

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void FerryAndCrossingCardsKeep44PxTargetsInShortPortrait()
        {
            Dictionary<string, int> values = M10JingwanArrivalTests.SeedThroughBerthTable();
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M10WorldNoticeThreeFacts.TryRecord(read, write), Is.True);

            using (M10JingwanArrival trip = M10JingwanArrival.Begin(
                root.transform, read, write, () => true, () => null))
            {
                Assert.That(trip, Is.Not.Null);
                typeof(M10JingwanArrival)
                    .GetMethod("OnFerry", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(trip, null);
                Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.FerryCard));
                RpgStoryChoiceCardView ferry = trip.ActiveCard;
                Assert.That(ferry, Is.Not.Null);
                AssertShortPortraitChoices(trip, ferry, "m10-ferry", 2);

                ferry.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
                Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.Crossing));
                RpgStoryChoiceCardView crossing = trip.ActiveCard;
                Assert.That(crossing, Is.Not.Null);
                AssertShortPortraitChoices(trip, crossing, "m10-crossing", 1);
            }
        }

        private static void AssertShortPortraitChoices(M10JingwanArrival trip,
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
                    trip.LayoutForViewportAspect(portraitAspect);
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
                trip.LayoutForViewportAspect(16f / 9f);
            }
        }
    }
}
