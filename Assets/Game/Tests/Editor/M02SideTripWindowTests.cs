using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M02's side-trip window (STORY_OUTLINE.md M02 "独立窗口"): while both
    /// Luting (ST-02) and Zhongling (ST-03, ST-04) can still be visited, one
    /// card names both, instead of three word cards in a row. After a trip
    /// only what is left is asked; going straight on writes nothing. The
    /// opening's own route through the card is walked by
    /// M03LiveCoastHandoffTests.SkipTheLanternWord.
    /// </summary>
    public sealed class M02SideTripWindowTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp() => root = new GameObject("M02 side trips tests");

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        private static Func<string, int> Read(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void BothPlacesShareOneCardAndGoingOnWritesNothing()
        {
            var values = new Dictionary<string, int>();
            var written = new List<string>();
            int goneOn = 0, leftTown = 0;
            var window = ReturnM02SideTripWindow.TryOpen(root.transform, Read(values),
                (key, value) => { written.Add(key); values[key] = value; }, () => leftTown++, () => goneOn++);
            Assert.That(window, Is.Not.Null, "A fresh save can still take both trips.");
            RpgStoryChoiceCardView card = window.Card;
            Assert.That(card, Is.Not.Null, "One card names both places.");
            Assert.That(window.Luting, Is.Null, "No word card of its own while both places wait.");
            Assert.That(window.Bathhouse, Is.Null);
            Assert.That(window.EchoValley, Is.Null);
            Assert.That(card.Choice(ReturnM02SideTripWindow.GoOnChoice).gameObject.activeSelf, Is.True);

            card.Choice(ReturnM02SideTripWindow.GoOnChoice).onClick.Invoke();
            card.Choice(ReturnM02SideTripWindow.GoOnChoice).onClick.Invoke();
            Assert.That(goneOn, Is.EqualTo(1), "Going on reaches Lu Jun's camp exactly once.");
            Assert.That(leftTown, Is.Zero, "Nobody set off.");
            Assert.That(written, Is.Empty, "Going straight on is not a saved fact.");
            Assert.That(window.IsActive, Is.False);
            Assert.That(card.IsDisposed, Is.True);
        }

        [Test]
        public void OnlyWhatIsLeftIsAskedOnceAndNothingLeftOpensNothing()
        {
            // Luting settled: Zhongling's own word cards ask, bathhouse then road.
            var values = new Dictionary<string, int>();
            Func<string, int> read = Read(values);
            Assert.That(ST02RiverLanternsFacts.TryRecord(new ST02RiverLanternsRecord(
                ST02InspectionFlags.All, true, true, ST02TrialDisclosure.PublishToBoth,
                ST02BidMode.JointBidWithWrittenTerms, ST02LockRescueMethod.BraceHullStressPoint),
                read, (k, v) => values[k] = v), Is.True);
            var written = new List<string>();
            int goneOn = 0;
            var window = ReturnM02SideTripWindow.TryOpen(root.transform, read,
                (key, value) => { written.Add(key); values[key] = value; }, () => { }, () => goneOn++);
            Assert.That(window, Is.Not.Null);
            Assert.That(window.Card, Is.Null, "With one place left, that place asks for itself.");
            Assert.That(window.Bathhouse, Is.Not.Null);
            Assert.That(window.Bathhouse.Card, Is.Not.Null, "The bathhouse's own word card asks.");
            window.Bathhouse.Card.Choice(ReturnZhonglingBathhouseDetour.SkipChoice).onClick.Invoke();
            Assert.That(window.Bathhouse, Is.Null);
            Assert.That(window.EchoValley, Is.Not.Null, "Then word of the road.");
            Assert.That(window.EchoValley.Card, Is.Not.Null);
            window.EchoValley.Card.Choice(ReturnZhonglingEchoValleyDetour.SkipChoice).onClick.Invoke();
            Assert.That(goneOn, Is.EqualTo(1), "Nothing is asked twice.");
            Assert.That(written, Is.Empty);
            Assert.That(window.IsActive, Is.False);

            // Zhongling done or half saved: only Luting's word card asks.
            values.Clear();
            values[ST03BathhouseFacts.PendingChoiceKey] = 1;
            values[ST04EchoValleyFacts.ConfirmedKey] = 1;
            goneOn = 0;
            window = ReturnM02SideTripWindow.TryOpen(root.transform, read,
                (k, v) => values[k] = v, () => { }, () => goneOn++);
            Assert.That(window, Is.Not.Null);
            Assert.That(window.Card, Is.Null);
            Assert.That(window.Luting, Is.Not.Null);
            Assert.That(window.Luting.Card, Is.Not.Null);
            window.Luting.Card.Choice(ReturnLutingLanternDetour.SkipChoice).onClick.Invoke();
            Assert.That(goneOn, Is.EqualTo(1));

            // Nothing left: no window, and the opening goes straight on.
            values[ST02RiverLanternsFacts.PendingSignatureKey] = 77;
            goneOn = 0;
            Assert.That(ReturnM02SideTripWindow.TryOpen(root.transform, read,
                (k, v) => values[k] = v, () => { }, () => goneOn++), Is.Null);
            Assert.That(goneOn, Is.Zero, "The caller goes on; the window does not.");
        }

        [UnityTest]
        public IEnumerator EachPlaceFromTheCardSetsOffAtOnceThenAsksWhatIsLeft()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Closures created before the reload would be lost: the trips run
            // in their own iterator.
            yield return RunTrips();
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunTrips()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("M02 side trips");
            string language = RpgUiLocalization.Language;
            ReturnM02SideTripWindow window = null;
            input.Setup();
            try
            {
                Gamepad pad = InputSystem.AddDevice<Gamepad>();
                EventSystem events = RpgInputAdapter.EnsureEventSystem(owner.transform);
                RpgInputAdapter.SetUiContext();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                // Zhongling from the card: the bathhouse opens without its
                // word card; leaving it unsettled brings word of the road,
                // then Luting asks for itself.
                var values = new Dictionary<string, int>();
                var written = new List<string>();
                int goneOn = 0, leftTown = 0;
                window = ReturnM02SideTripWindow.TryOpen(owner.transform, Read(values),
                    (key, value) => { written.Add(key); values[key] = value; },
                    () => leftTown++, () => goneOn++);
                RpgStoryChoiceCardView card = window.Card;
                Assert.That(card, Is.Not.Null);
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain("芦汀").And.Contain("钟岭"));
                Assert.That(card.Choice(ReturnM02SideTripWindow.GoOnChoice).GetComponentInChildren<Text>().text,
                    Is.EqualTo("去陆钧营地"));
                card.LayoutForViewportAspect(16f / 9f);
                yield return null;
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "m02-side-trips-card-zh-960x540", 960, 540);
                AssertBodyFits(card, "the side-trip card (zh)");
                card.LayoutForViewportAspect(320f / 568f);
                yield return null;
                AssertShortPortraitChoices(card, "zh");
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "m02-side-trips-card-zh-320x568", 320, 568);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                card.LayoutForViewportAspect(16f / 9f);
                yield return null;
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "m02-side-trips-card-en-960x540", 960, 540);
                AssertBodyFits(card, "the side-trip card (en)");
                card.LayoutForViewportAspect(320f / 568f);
                yield return null;
                AssertShortPortraitChoices(card, "en");
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "m02-side-trips-card-en-320x568", 320, 568);
                card.LayoutForViewportAspect(320f / 800f);
                Canvas.ForceUpdateCanvases();
                Assert.That(card.Choice(ReturnM02SideTripWindow.ZhonglingChoice).GetComponentInChildren<Text>()
                    .rectTransform.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f),
                    "The taller portrait layout keeps the centered label.");
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "m02-side-trips-card-en-320x800", 320, 800);
                card.LayoutForViewportAspect(320f / 568f);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return null;

                Assert.That(events.currentInputModule, Is.TypeOf<InputSystemUIInputModule>());
                Button first = card.Choice(ReturnM02SideTripWindow.LutingChoice);
                Button zhongling = card.Choice(ReturnM02SideTripWindow.ZhonglingChoice);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(first.gameObject),
                    "The short card starts on its first visible choice.");
                input.Press(pad.dpad.down);
                yield return null;
                yield return null;
                input.Release(pad.dpad.down);
                yield return null;
                Assert.That(events.currentSelectedGameObject, Is.SameAs(zhongling.gameObject),
                    "Down on the short portrait card moves focus to Zhongling.");
                input.Press(pad.buttonSouth);
                yield return null;
                yield return null;
                input.Release(pad.buttonSouth);
                yield return null;
                Assert.That(card.IsDisposed, Is.True);
                Assert.That(leftTown, Is.EqualTo(1), "Setting off lets Linchao go.");
                Assert.That(window.Bathhouse, Is.Not.Null);
                Assert.That(window.Bathhouse.Card, Is.Null, "The card already asked; no second word card.");
                Assert.That(window.Bathhouse.AtZhongling, Is.True);
                ST03BathhouseView bathhouse = window.Bathhouse.ActiveView;
                Assert.That(bathhouse, Is.Not.Null, "The bathhouse tale opens at once.");

                bathhouse.Dispose();
                window.Tick(0f);
                Assert.That(window.Bathhouse, Is.Null, "Leaving without a plan goes on.");
                Assert.That(window.EchoValley, Is.Not.Null, "Word of the road follows the bathhouse.");
                Assert.That(window.EchoValley.Card, Is.Not.Null);
                window.EchoValley.Card.Choice(ReturnZhonglingEchoValleyDetour.SkipChoice).onClick.Invoke();
                Assert.That(window.Card, Is.Null, "Only Luting is left, so it asks for itself.");
                Assert.That(window.Luting, Is.Not.Null);
                Assert.That(window.Luting.Card, Is.Not.Null);
                window.Luting.Card.Choice(ReturnLutingLanternDetour.SkipChoice).onClick.Invoke();
                Assert.That(goneOn, Is.EqualTo(1));
                Assert.That(written, Is.Empty, "No tale was settled.");
                Assert.That(window.IsActive, Is.False);

                // Luting from the card: the river tale opens without its word
                // card; leaving it unsettled lets Zhongling ask for itself.
                values.Clear();
                goneOn = 0;
                leftTown = 0;
                window = ReturnM02SideTripWindow.TryOpen(owner.transform, Read(values),
                    (key, value) => { written.Add(key); values[key] = value; },
                    () => leftTown++, () => goneOn++);
                window.Card.Choice(ReturnM02SideTripWindow.LutingChoice).onClick.Invoke();
                yield return null;
                Assert.That(leftTown, Is.EqualTo(1));
                Assert.That(window.Luting, Is.Not.Null);
                Assert.That(window.Luting.Card, Is.Null, "The card already asked; no second word card.");
                Assert.That(window.Luting.AtLuting, Is.True);
                ST02RiverLanternsView river = window.Luting.ActiveView;
                Assert.That(river, Is.Not.Null, "The river tale opens at once.");

                river.Dispose();
                window.Tick(0f);
                Assert.That(window.Luting, Is.Null);
                Assert.That(window.Card, Is.Null, "Only Zhongling is left, so it asks for itself.");
                Assert.That(window.Bathhouse, Is.Not.Null);
                Assert.That(window.Bathhouse.Card, Is.Not.Null);
                window.Bathhouse.Card.Choice(ReturnZhonglingBathhouseDetour.SkipChoice).onClick.Invoke();
                window.EchoValley.Card.Choice(ReturnZhonglingEchoValleyDetour.SkipChoice).onClick.Invoke();
                Assert.That(goneOn, Is.EqualTo(1));
                Assert.That(written, Is.Empty);
                Assert.That(window.IsActive, Is.False);
            }
            finally
            {
                window?.Dispose();
                Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
            }
        }

        private static void AssertShortPortraitChoices(RpgStoryChoiceCardView card, string locale)
        {
            AssertBodyFits(card, "the short portrait side-trip card (" + locale + ")");
            const float aspect = 320f / 568f;
            float pixelsPerUnit = 320f / RpgUiTheme.LogicalCanvasSize(aspect).x;
            float previousBottom = float.PositiveInfinity;
            var choices = new[] { ReturnM02SideTripWindow.LutingChoice,
                ReturnM02SideTripWindow.ZhonglingChoice, ReturnM02SideTripWindow.GoOnChoice };
            foreach (int choice in choices)
            {
                Button button = card.Choice(choice);
                Assert.That(button.gameObject.activeInHierarchy && button.IsInteractable(), Is.True);
                RectTransform hitBox = (RectTransform)button.transform;
                Assert.That(hitBox.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                    locale + " short choice " + choice + " must meet the 44px portrait target floor.");
                float top = hitBox.anchoredPosition.y + hitBox.rect.height * 0.5f;
                Assert.That(top, Is.LessThan(previousBottom), locale + " short choices must not overlap.");
                previousBottom = hitBox.anchoredPosition.y - hitBox.rect.height * 0.5f;
                Text label = button.GetComponentInChildren<Text>();
                Assert.That(label.text, Is.Not.Empty);
                Assert.That(label.rectTransform.anchoredPosition.y,
                    Is.EqualTo(0f).Within(0.01f), locale + " short choice " + choice);
                Assert.That(label.preferredHeight,
                    Is.LessThanOrEqualTo(hitBox.rect.height),
                    "The centered single line must keep breathing room inside its button.");
                Assert.That(label.preferredHeight,
                    Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                    locale + " choice " + choice + " shows its last line.");
            }
        }

        private static void AssertBodyFits(RpgStoryChoiceCardView card, string what)
        {
            Canvas.ForceUpdateCanvases();
            Assert.That(card.Body.preferredHeight,
                Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                what + " shows its last line.");
        }
    }
}
