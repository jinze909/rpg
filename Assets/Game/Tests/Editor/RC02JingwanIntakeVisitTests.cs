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
    /// RC-02 on the Jingwan quay (RC02JingwanIntakeVisit): the window opens
    /// once Yi Lei is free, plays the three checks and sends the pair home;
    /// the night at the shack is walked to; staying to ask why is what makes
    /// Shi Leng willing; a naming that does not happen ends the sitting for
    /// another day; only the settled adoption is written.
    /// </summary>
    public sealed class RC02JingwanIntakeVisitTests
    {
        private GameObject root;
        private string previousLanguage;
        private readonly HashSet<EventSystem> previousEventSystems = new HashSet<EventSystem>();
        private Dictionary<string, int> values;
        private List<string> written;
        private bool live, matched;
        private string stop;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            previousEventSystems.Clear();
            previousEventSystems.UnionWith(
                UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include));
            root = new GameObject("RC02 Jingwan intake test root");
            values = M10JingwanArrivalTests.SeedThroughBerthTable();
            written = new List<string>();
            live = true;
            matched = false;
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

        private RC02JingwanIntakeVisit Visit() =>
            new RC02JingwanIntakeVisit(root.transform, Read, Write, () => live, () => stop, () => matched);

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

        private static void Click(RC02ZhengYuanView view, Func<RC02ZhengYuanView, Button> button)
        {
            view.Pager.FinishAll();
            Button target = button(view);
            Assert.That(target.gameObject.activeInHierarchy && target.interactable, Is.True);
            target.onClick.Invoke();
        }

        private RC02ZhengYuanView OpenWindow(RC02JingwanIntakeVisit visit)
        {
            stop = RC02JingwanIntakeVisit.WindowStop;
            IRpgCampaignStopView opened = visit.Open(stop);
            Assert.That(opened, Is.Not.Null);
            Assert.That(visit.ActiveView, Is.SameAs(opened), "The window opens the RC-02 case itself.");
            return visit.ActiveView;
        }

        private void AtShack(RC02JingwanIntakeVisit visit, string body, params string[] keys)
        {
            stop = RC02JingwanIntakeVisit.ShackStop;
            Assert.That(visit.Open(stop), Is.Not.Null);
            Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(body));
            foreach (string key in keys)
                Press(visit.ActiveCard, key);
            if (visit.ActiveCard != null)
                Press(visit.ActiveCard, RC02JingwanIntakeVisit.CloseKey);
            Assert.That(visit.ActiveCard, Is.Null);
        }

        [Test]
        public void TheWindowWaitsForYiLeiThenSendsThePairHomeWithoutWriting()
        {
            using (RC02JingwanIntakeVisit visit = Visit())
            {
                stop = RC02JingwanIntakeVisit.WindowStop;
                visit.Open(stop);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(RC02JingwanIntakeVisit.WindowEmptyKey));
                Assert.That(visit.ActiveView, Is.Null);
                Press(visit.ActiveCard, RC02JingwanIntakeVisit.CloseKey);
                AtShack(visit, RC02JingwanIntakeVisit.ShackShutKey);

                matched = true;
                Assert.That(visit.YiLeiAtWindow && visit.AtIntakeDesk, Is.False, "Not at the window yet.");
                RC02ZhengYuanView view = OpenWindow(visit);
                Assert.That(visit.AtIntakeDesk, Is.True);
                Click(view, v => v.ToothCheckButton);
                Click(view, v => v.FlankQuestionButton);
                Click(view, v => v.HandQuestionButton);
                Assert.That(view.Session.Stage, Is.EqualTo(RC02Stage.RoofConfession));
                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("Come back tomorrow"));
                Click(view, v => v.LeaveForNowButton);
                Assert.That(view.IsDisposed, Is.True, "The pair is sent home and the window closes.");
                Assert.That(visit.SentHome, Is.True);
                Assert.That(visit.RoofConfessionHeard, Is.False);

                // Tomorrow means after the night: the window only says so.
                stop = RC02JingwanIntakeVisit.WindowStop;
                visit.Open(stop);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(RC02JingwanIntakeVisit.WindowTomorrowKey));
                Press(visit.ActiveCard, RC02JingwanIntakeVisit.CloseKey);
                Assert.That(written, Is.Empty);
            }
        }

        [Test]
        public void TheNightAtTheShackThenAnotherDayThenTheAdoptionIsTheOnlyWrite()
        {
            matched = true;
            using (RC02JingwanIntakeVisit visit = Visit())
            {
                RC02ZhengYuanView first = OpenWindow(visit);
                Click(first, v => v.ToothCheckButton);
                Click(first, v => v.FlankQuestionButton);
                Click(first, v => v.HandQuestionButton);
                Click(first, v => v.LeaveForNowButton);

                // Every question at his door leads to who he is; leaving early keeps him unsure.
                AtShack(visit, RC02JingwanIntakeVisit.ShackNightKey, RC02JingwanIntakeVisit.RoofKey);
                Assert.That(visit.RoofConfessionHeard, Is.True);
                AtShack(visit, RC02JingwanIntakeVisit.AfterKey, RC02JingwanIntakeVisit.GoKey);
                Assert.That(visit.ShiLengWillingForAdoption, Is.False);

                // The next day the case opens at the desk.
                RC02ZhengYuanView desk = OpenWindow(visit);
                Assert.That(desk.Session.Stage, Is.EqualTo(RC02Stage.DeskDecision));
                desk.Pager.FinishAll();
                Assert.That(desk.Body.text, Does.Contain("three blank forms"));
                Click(desk, v => v.BeginAdoptionButton);
                Click(desk, v => v.WaitQuietlyButton);
                Assert.That(desk.Session.Stage, Is.EqualTo(RC02Stage.DeskDecision), "He asks for one more night.");
                desk.Pager.FinishAll();
                Assert.That(desk.LeaveForNowButton.GetComponentInChildren<Text>().text,
                    Is.EqualTo(En("rc02.zheng_yuan.choice.another_day")));
                Click(desk, v => v.LeaveForNowButton);
                Assert.That(desk.IsDisposed, Is.True);
                Assert.That(written, Is.Empty, "Another day writes nothing.");

                // Staying to ask why is what makes him willing.
                AtShack(visit, RC02JingwanIntakeVisit.AfterKey, RC02JingwanIntakeVisit.WhyKey);
                Assert.That(visit.ShiLengWillingForAdoption, Is.True);
                AtShack(visit, RC02JingwanIntakeVisit.QuietKey);

                RC02ZhengYuanView again = OpenWindow(visit);
                Click(again, v => v.BeginAdoptionButton);
                Click(again, v => v.WaitQuietlyButton);
                Assert.That(again.Session.MotherCalledShiLeng && again.Session.ShiLengConsented, Is.True);
                Assert.That(written, Is.Empty);
                Click(again, v => v.ConfirmAdoptionButton);
                Assert.That(RC02ZhengYuanFacts.TryRead(Read, out RC02ZhengYuanRecord? saved) && saved.HasValue, Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC02Resolution.AdoptAsShiLeng));
                Assert.That(saved.Value.RoofConfessionHeard, Is.True);
                Assert.That(written.All(key => key.StartsWith("rpg.", StringComparison.Ordinal)), Is.True);
                Assert.That(visit.IsSettled, Is.True);

                stop = RC02JingwanIntakeVisit.WindowStop;
                visit.Open(stop);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(RC02JingwanIntakeVisit.SettledKey));
            }
        }

        [Test]
        public void OffThisArrivalsQuayNothingCounts()
        {
            matched = true;
            using (RC02JingwanIntakeVisit visit = Visit())
            {
                RC02ZhengYuanView first = OpenWindow(visit);
                Click(first, v => v.ToothCheckButton);
                Click(first, v => v.FlankQuestionButton);
                Click(first, v => v.HandQuestionButton);
                Click(first, v => v.LeaveForNowButton);
                AtShack(visit, RC02JingwanIntakeVisit.ShackNightKey, RC02JingwanIntakeVisit.WhoKey);
                AtShack(visit, RC02JingwanIntakeVisit.AfterKey, RC02JingwanIntakeVisit.WhyKey);
                live = false;
                Assert.That(visit.SentHome || visit.RoofConfessionHeard || visit.ShiLengWillingForAdoption ||
                    visit.YiLeiAtWindow || visit.AtIntakeDesk, Is.False);
                Assert.That(visit.Open(RC02JingwanIntakeVisit.WindowStop), Is.Null);
                live = true;
                Assert.That(visit.ShiLengWillingForAdoption, Is.True, "A ferry trip in the same arrival keeps the night.");
            }
            using (RC02JingwanIntakeVisit fresh = Visit())
                Assert.That(fresh.SentHome || fresh.RoofConfessionHeard, Is.False, "A new arrival plays it again.");
            Assert.That(written, Is.Empty);
        }

        [Test]
        public void IntakeWindowAndDeskDecisionKeepChoiceControlsVisibleAcrossLanguageAndAspectChanges()
        {
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            matched = true;
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                using (RC02JingwanIntakeVisit visit = Visit())
                {
                    RC02ZhengYuanView window = OpenWindow(visit);
                    window.Pager.FinishAll();
                    window.Pager.RevealPage();

                    AssertChoiceControlsAcrossLocaleAndAspect(
                        window,
                        "RC-02 intake window",
                        new[] { window.ToothCheckButton, window.FlankQuestionButton, window.HandQuestionButton });

                    // Advancing to a new intake check passage must reset the pager back to page 1.
                    window.ToothCheckButton.onClick.Invoke();
                    Assert.That(window.Pager.IsReading, Is.True,
                        "Advancing to a new intake check passage must start at page 1.");

                    Click(window, v => v.FlankQuestionButton);
                    Click(window, v => v.HandQuestionButton);
                    Click(window, v => v.LeaveForNowButton);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    AtShack(visit, RC02JingwanIntakeVisit.ShackNightKey, RC02JingwanIntakeVisit.WhoKey);
                    AtShack(visit, RC02JingwanIntakeVisit.AfterKey, RC02JingwanIntakeVisit.WhyKey);

                    RC02ZhengYuanView desk = OpenWindow(visit);
                    Assert.That(desk.Session.Stage, Is.EqualTo(RC02Stage.DeskDecision));
                    Assert.That(desk.Pager.IsReading, Is.True,
                        "Opening the desk decision must start on page 1 before finishing.");
                    desk.Pager.FinishAll();
                    desk.Pager.RevealPage();

                    AssertChoiceControlsAcrossLocaleAndAspect(
                        desk,
                        "RC-02 desk decision",
                        new[] { desk.ExposeButton, desk.ExceptionButton, desk.BeginAdoptionButton });
                }
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = previousTyping;
            }
        }

        [Test]
        public void ShackAndWindowCardsKeep44PxTargetsInShortPortrait()
        {
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            try
            {
                using (RC02JingwanIntakeVisit visit = Visit())
                {
                    stop = RC02JingwanIntakeVisit.WindowStop;
                    Assert.That(visit.Open(stop), Is.Not.Null);
                    AssertShortPortraitChoices(visit, visit.ActiveCard, "rc02-jingwan-window-empty", 1);
                    Press(visit.ActiveCard, RC02JingwanIntakeVisit.CloseKey);

                    matched = true;
                    RC02ZhengYuanView window = OpenWindow(visit);
                    Click(window, v => v.ToothCheckButton);
                    Click(window, v => v.FlankQuestionButton);
                    Click(window, v => v.HandQuestionButton);
                    Click(window, v => v.LeaveForNowButton);

                    stop = RC02JingwanIntakeVisit.ShackStop;
                    Assert.That(visit.Open(stop), Is.Not.Null);
                    Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(RC02JingwanIntakeVisit.ShackNightKey));
                    AssertShortPortraitChoices(visit, visit.ActiveCard, "rc02-jingwan-shack-night", 3);

                    Press(visit.ActiveCard, RC02JingwanIntakeVisit.WhoKey);
                    Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(RC02JingwanIntakeVisit.ConfessionKey));
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        visit.LayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(visit.ActiveCard.Body.preferredHeight,
                            Is.LessThanOrEqualTo(visit.ActiveCard.Body.rectTransform.rect.height + 0.5f),
                            $"rc02-jingwan-shack-confession ({lang}) portrait body must fit.");
                    }
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Press(visit.ActiveCard, RC02JingwanIntakeVisit.CloseKey);

                    Assert.That(visit.Open(stop), Is.Not.Null);
                    Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(RC02JingwanIntakeVisit.AfterKey));
                    AssertShortPortraitChoices(visit, visit.ActiveCard, "rc02-jingwan-shack-after", 2);
                    Press(visit.ActiveCard, RC02JingwanIntakeVisit.GoKey);
                }
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = previousTyping;
            }
        }

        private static void AssertShortPortraitChoices(RC02JingwanIntakeVisit visit,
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

        private static void AssertChoiceControlsAcrossLocaleAndAspect(
            RC02ZhengYuanView view, string stageName, Button[] buttons)
        {
            var sizes = new[] { new Vector2Int(960, 540), new Vector2Int(320, 800) };
            foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                RpgUiLocalization.SetLanguage(lang);
                foreach (Vector2Int size in sizes)
                {
                    view.LayoutForViewportAspect((float)size.x / size.y);
                    Canvas.ForceUpdateCanvases();
                    string context = $"{stageName} ({lang}, {size.x}x{size.y})";

                    Assert.That(view.Pager.IsReading, Is.False,
                        context + " must keep finished choices visible after language/aspect changes.");
                    Assert.That(view.Pager.ChoiceAlpha, Is.EqualTo(1f).Within(0.001f),
                        context + " choices must stay at full opacity.");
                    Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.False,
                        context + " next button must stay hidden once choices are shown.");

                    for (int i = 0; i < buttons.Length; i++)
                    {
                        Button button = buttons[i];
                        Assert.That(button.gameObject.activeInHierarchy, Is.True,
                            context + " button " + i + " must be visible.");
                        Assert.That(button.interactable, Is.True,
                            context + " button " + i + " must be interactable.");

                        Text label = button.GetComponentInChildren<Text>();
                        Assert.That(label, Is.Not.Null, context + " label " + i);
                        Assert.That(string.IsNullOrEmpty(label.text), Is.False,
                            context + " label " + i + " must not be empty.");

                        Rect labelRect = label.rectTransform.rect;
                        Assert.That(labelRect.width, Is.GreaterThan(0f), context + " label " + i);
                        Assert.That(labelRect.height, Is.GreaterThan(0f), context + " label " + i);

                        TextGenerationSettings actualSettings = label.GetGenerationSettings(labelRect.size);
                        var actual = new TextGenerator();
                        Assert.That(actual.Populate(RpgCjkText.DrawnTextOf(label), actualSettings), Is.True,
                            context + " label " + i + " failed to populate.");
                        Assert.That(actual.characterCountVisible, Is.GreaterThan(0),
                            context + " label " + i + " must render visible characters.");

                        TextGenerationSettings settings = actualSettings;
                        if (label.resizeTextForBestFit && actual.fontSizeUsedForBestFit > 0)
                        {
                            settings.resizeTextForBestFit = false;
                            settings.fontSize = Mathf.RoundToInt(
                                actual.fontSizeUsedForBestFit / Mathf.Max(0.0001f, settings.scaleFactor));
                        }
                        settings.verticalOverflow = VerticalWrapMode.Overflow;
                        var unclipped = new TextGenerator();
                        Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True,
                            context + " label " + i + " failed to populate unclipped.");
                        Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                            context + " label " + i + " is clipped.");
                    }
                }
            }
        }
    }
}
