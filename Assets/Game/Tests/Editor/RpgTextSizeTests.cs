using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The pause menu's text size: standard or large. Large draws the
    /// dialogue pager's pages a quarter larger and re-pages them, so no word
    /// is lost; the scene's own Text and every other panel keep their type.
    /// </summary>
    public sealed class RpgTextSizeTests
    {
        private const string Scene =
            "外港很吵。盐市沿着堤岸一路摆开，盐块堆成小山，用草席盖着。等信的家属蹲在码头边，每有一条船靠岸，就有人站起来张望，看清不是自己等的那条，又蹲回去。\n" +
            "你在人堆里听了一会儿。他们说话的时候，总有一个名字绕不开：鲁斯。鲁斯定的“税”，鲁斯按时发的口粮。说起“税”的时候有人骂，说起口粮的时候，骂声就小了下去。\n" +
            "修船摊在堤岸尽头。两个矿工蹲在一条翻过来的小艇边上，正跟一颗螺母较劲。";

        private sealed class TextSizeSetting : IDisposable
        {
            private readonly bool had = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            private readonly int saved = PlayerPrefs.GetInt(RpgTextSize.PreferenceKey, 0);

            public TextSizeSetting(bool large) => RpgTextSize.SetLarge(large);

            public void Dispose()
            {
                if (had) PlayerPrefs.SetInt(RpgTextSize.PreferenceKey, saved);
                else PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
            }
        }

        [Test]
        public void CaptionsScaleAndAStoredChoice()
        {
            using (new TextSizeSetting(false))
            {
                Assert.That(RpgTextSize.Large, Is.False);
                Assert.That(RpgTextSize.Scale(16), Is.EqualTo(16));
                Assert.That(RpgTextSize.Caption(true), Is.EqualTo("文字大小：标准"));
                Assert.That(RpgTextSize.Caption(false), Is.EqualTo("Text size: standard"));
                Assert.That(RpgTextSize.Toggle(), Is.True);
                Assert.That(PlayerPrefs.GetInt(RpgTextSize.PreferenceKey), Is.EqualTo(1));
                Assert.That(RpgTextSize.Scale(16), Is.EqualTo(20));
                Assert.That(RpgTextSize.Scale(29), Is.EqualTo(36));
                Assert.That(RpgTextSize.Scale(0), Is.Zero);
                Assert.That(RpgTextSize.Caption(true), Is.EqualTo("文字大小：大"));
                Assert.That(RpgTextSize.Caption(false), Is.EqualTo("Text size: large"));
                Assert.That(RpgTextSize.Toggle(), Is.False);
            }
        }

        [Test]
        public void LargeTextRepagesAnOpenSceneWithoutLosingAWord()
        {
            using (new TextSizeSetting(false))
            {
                var root = new GameObject("text size pager test", typeof(RectTransform), typeof(Canvas));
                try
                {
                    var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                        .GetComponent<Text>();
                    text.transform.SetParent(root.transform, false);
                    text.rectTransform.sizeDelta = new Vector2(760f, 120f);
                    text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                    text.fontSize = 16;
                    text.text = Scene;
                    RpgDialoguePager pager = RpgDialoguePager.Attach(text);
                    pager.Sync();
                    Assert.That(pager.PageText.fontSize, Is.EqualTo(16));
                    List<string> standard = Read(pager);
                    // Back to the first page: the scene shows its text anew.
                    text.text = string.Empty;
                    pager.Sync();
                    text.text = Scene;
                    pager.Sync();
                    Assert.That(pager.PageIndex, Is.Zero);

                    RpgTextSize.SetLarge(true);
                    pager.Sync();
                    Assert.That(pager.PageText.fontSize, Is.EqualTo(20), "The page is drawn a quarter larger.");
                    Assert.That(text.fontSize, Is.EqualTo(16), "The scene's own Text keeps its size.");
                    Assert.That(pager.PageIndex, Is.Zero);
                    List<string> large = Read(pager);
                    Assert.That(large.Count, Is.GreaterThan(standard.Count), "Larger type takes more pages.");
                    Assert.That(Strip(string.Concat(large)), Is.EqualTo(Strip(Scene)), "Every word is still read.");

                    RpgTextSize.SetLarge(false);
                    pager.Sync();
                    Assert.That(pager.PageText.fontSize, Is.EqualTo(16));
                    Assert.That(pager.PageCount, Is.EqualTo(standard.Count));
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void PauseRowTogglesTextSizeBetweenSpeedAndChoiceOutcomes()
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var pauseType = typeof(RpgDialogueLog).Assembly.GetType("Rpg.Runtime.RpgStoryPauseView", true);
            var root = new GameObject("Story pause text size test");
            string previous = RpgUiLocalization.Language;
            IDisposable view = null;
            using (new TextSizeSetting(false))
            {
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view = (IDisposable)Activator.CreateInstance(pauseType, instance, null,
                        new object[] { root.transform, 16f / 9f, (Action)(() => { }), (Action)(() => { }) }, null);
                    Button Find(string name) => root.GetComponentsInChildren<Button>(true)
                        .Single(b => b.name == "Story pause " + name);
                    Button row = Find("text size");
                    Text label = row.GetComponentInChildren<Text>();
                    Assert.That(label.text, Is.EqualTo("文字大小：标准"));
                    Assert.That(Find("text speed").FindSelectableOnDown(), Is.SameAs(row));
                    Assert.That(row.FindSelectableOnUp(), Is.SameAs(Find("text speed")));
                    Assert.That(row.FindSelectableOnDown(), Is.SameAs(Find("choice outcomes")));

                    row.onClick.Invoke();
                    Assert.That(RpgTextSize.Large, Is.False, "The press that opened the menu must not change a setting.");
                    pauseType.GetField("openedFrame", instance).SetValue(view, Time.frameCount - 1);
                    row.onClick.Invoke();
                    Assert.That(RpgTextSize.Large, Is.True);
                    Assert.That(label.text, Is.EqualTo("文字大小：大"));

                    // Every row sits inside the card, one step apart, at 16:9 and on a phone.
                    var layout = pauseType.GetMethod("LayoutForViewportAspect", instance);
                    foreach (float aspect in new[] { 16f / 9f, 0.4f, 0.6f, 16f / 9f })
                    {
                        layout.Invoke(view, new object[] { aspect });
                        var fill = (RectTransform)row.transform.parent.Find("Pause card fill");
                        Button[] rows = { Find("continue"), Find("audio"), Find("text speed"), row,
                            Find("choice outcomes"), Find("dialogue log"), Find("language"), Find("return") };
                        for (int i = 0; i < rows.Length; i++)
                        {
                            var rect = (RectTransform)rows[i].transform;
                            Assert.That(Mathf.Abs(rect.anchoredPosition.y) + rect.sizeDelta.y / 2f,
                                Is.LessThanOrEqualTo(fill.sizeDelta.y / 2f), rows[i].name + " at " + aspect);
                            if (i > 0)
                                Assert.That(((RectTransform)rows[i - 1].transform).anchoredPosition.y - rect.anchoredPosition.y,
                                    Is.GreaterThanOrEqualTo(rect.sizeDelta.y), rows[i].name + " at " + aspect);
                            Text caption = rows[i].GetComponentInChildren<Text>();
                            Assert.That(caption.preferredWidth, Is.LessThanOrEqualTo(caption.rectTransform.rect.width + 0.5f),
                                rows[i].name + " at " + aspect);
                        }
                        Assert.That(fill.sizeDelta.y + 4f, Is.LessThan(RpgUiTheme.LogicalCanvasSize(Mathf.Max(aspect, 0.6f)).y),
                            "The card fits the screen at " + aspect);
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(root.GetComponentInChildren<Canvas>(),
                        "pause-card-text-size-zh", 960, 540);
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(previous);
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void StoryCardsDrawTheirBodyLargerOnlyWhereItStillFits()
        {
            var root = new GameObject("text size card test");
            string language = RpgUiLocalization.Language;
            RpgStoryChoiceCardView shortCard = null, longCard = null;
            string[] guests =
            {
                M15BanquetGuests.AwayBodyKey, "m15.banquet.guests.st01_ticket_thanks",
                M15BanquetGuests.LampsTwoKey, M15BanquetGuests.BathhouseCareHomeKey,
                M15BanquetGuests.TaoJiCoverUpKey
            };
            using (new TextSizeSetting(false))
            {
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    shortCard = new RpgStoryChoiceCardView(root.transform, "m15.banquet.heading",
                        M10JingwanArrival.PastryKey, (M15BanquetGuests.SeatLabelKey, () => { }));
                    longCard = new RpgStoryChoiceCardView(root.transform, "m15.banquet.heading",
                        RpgStoryChoiceCardView.JoinBodyKeys(guests), (M15BanquetGuests.SeatLabelKey, () => { }));
                    longCard.Tall = true;
                    foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                    {
                        shortCard.LayoutForViewportAspect(aspect);
                        int standard = shortCard.BodyStandardSize;
                        Assert.That(shortCard.Body.fontSize, Is.EqualTo(standard), "Standard at " + aspect);

                        // Switched while the card is open: the short body grows.
                        RpgTextSize.SetLarge(true);
                        Assert.That(shortCard.Body.fontSize, Is.EqualTo(RpgTextSize.Scale(standard)),
                            "A short body is drawn a quarter larger at " + aspect);
                        AssertBodyFits(shortCard, aspect);

                        // Five guests at once do not fit larger: the authored size stays.
                        longCard.LayoutForViewportAspect(aspect);
                        Assert.That(longCard.Body.fontSize, Is.EqualTo(longCard.BodyStandardSize),
                            "A full card keeps its authored size at " + aspect);
                        if (aspect < 1f && aspect > 0.5f)
                            RpgFrameCapture.CaptureOverlayCanvasAt(shortCard.Canvas, "story-card-text-size-large-en", 320, 800);

                        RpgTextSize.SetLarge(false);
                        Assert.That(shortCard.Body.fontSize, Is.EqualTo(standard), "Back to standard at " + aspect);
                        longCard.LayoutForViewportAspect(16f / 9f);
                    }
                }
                finally
                {
                    shortCard?.Dispose();
                    longCard?.Dispose();
                    RpgUiLocalization.SetLanguage(language);
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void NoticesGrowWhereTheyFitAndNeverLoseAWord()
        {
            var root = new GameObject("text size notice test");
            string language = RpgUiLocalization.Language;
            M10WorldNoticeThreeView m10 = null;
            M08FirstWorldNoticeView m08 = null;
            int grew = 0;
            using (new TextSizeSetting(false))
            {
                try
                {
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        m10?.Dispose();
                        m08?.Dispose();
                        m10 = new M10WorldNoticeThreeView(root.transform, () => true);
                        m08 = new M08FirstWorldNoticeView(root.transform, () => true);
                        foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                        {
                            m10.LayoutForViewportAspect(aspect);
                            m08.LayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            var labels = new[] { m10.Notice, m08.Notice, m08.CaseList };
                            int[] standard = labels.Select(DrawnSize).ToArray();

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            for (int i = 0; i < labels.Length; i++)
                            {
                                string at = lang + " " + aspect + " " + labels[i].name + " " + i;
                                var cjk = (RpgCjkText)labels[i];
                                Assert.That(cjk.FollowsTextSize, Is.True, at);
                                int large = DrawnSize(labels[i]);
                                Assert.That(large, Is.GreaterThanOrEqualTo(standard[i]), at);
                                Assert.That(large, Is.LessThanOrEqualTo(RpgTextSize.Scale(standard[i]) + 1), at);
                                Assert.That(cjk.DrawnText.Replace("\n", string.Empty),
                                    Is.EqualTo(labels[i].text.Replace("\n", string.Empty)), at);
                                if (!labels[i].resizeTextForBestFit)
                                    Assert.That(labels[i].preferredHeight,
                                        Is.LessThanOrEqualTo(labels[i].rectTransform.rect.height + 0.5f), at);
                            }
                            for (int i = 0; i < labels.Length; i++)
                                if (DrawnSize(labels[i]) > standard[i])
                                    grew++;
                            if (lang == RpgUiLocalization.Chinese && aspect < 0.5f)
                                RpgFrameCapture.CaptureOverlayCanvasAt(m10.Notice.GetComponentInParent<Canvas>(),
                                    "m10-notice-text-size-large-zh-320x800", 320, 800);

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            for (int i = 0; i < labels.Length; i++)
                                Assert.That(DrawnSize(labels[i]), Is.EqualTo(standard[i]), "Back at " + aspect);
                        }
                    }
                    Assert.That(grew, Is.GreaterThan(0), "Large text grows the notices that have room.");
                }
                finally
                {
                    m10?.Dispose();
                    m08?.Dispose();
                    RpgUiLocalization.SetLanguage(language);
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void TheBerthTableGrowsWhereItFitsAndNeverLosesAWord()
        {
            var root = new GameObject("text size berth table test");
            string language = RpgUiLocalization.Language;
            M09BerthTableView view = null;
            int grew = 0;
            using (new TextSizeSetting(false))
            {
                try
                {
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    foreach (bool shenLi in new[] { true, false })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        view?.Dispose();
                        var session = new M09BerthTableSession(
                            shenLiPresent: shenLi, officialRegistrationEffective: false);
                        view = new M09BerthTableView(root.transform, session, _ => { });
                        foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                        {
                            string at = lang + " Shen Li " + shenLi + " " + aspect;
                            view.LayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            var summary = (RpgCjkText)view.Summary;
                            Assert.That(summary.FollowsTextSize, Is.True, at);
                            int standard = DrawnSize(summary);

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            int large = DrawnSize(summary);
                            Assert.That(large, Is.GreaterThanOrEqualTo(standard), at);
                            Assert.That(large, Is.LessThanOrEqualTo(RpgTextSize.Scale(standard)), at);
                            if (large > standard)
                                grew++;
                            Assert.That(summary.DrawnText.Replace("\n", string.Empty),
                                Is.EqualTo(summary.text.Replace("\n", string.Empty)), at);
                            Assert.That(summary.preferredHeight,
                                Is.LessThanOrEqualTo(summary.rectTransform.rect.height + 0.5f), at);
                            if (lang == RpgUiLocalization.Chinese && shenLi && aspect < 0.5f)
                                RpgFrameCapture.CaptureOverlayCanvasAt(summary.GetComponentInParent<Canvas>(),
                                    "m09-berth-table-text-size-large-zh-320x800", 320, 800);

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(DrawnSize(summary), Is.EqualTo(standard), "Back at " + at);
                        }
                    }
                    Assert.That(grew, Is.GreaterThan(0), "Large text grows the table where it has room.");
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(language);
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void LandingReportNightCardAndLedgerGrowWhereTheyFit()
        {
            var root = new GameObject("text size scene panels test");
            string language = RpgUiLocalization.Language;
            var views = new List<IDisposable>();
            int grew = 0;
            using (new TextSizeSetting(false))
            {
                try
                {
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        foreach (IDisposable old in views)
                            old.Dispose();
                        views.Clear();
                        var landing = new M05LandingCheckView(root.transform,
                            new M05LandingReport(3, 8, true, true), _ => { });
                        var night = new M08NightTownCardView(root.transform,
                            M08LinchaoNightTown.RestTitleKey, M08LinchaoNightTown.RestBodyKey, () => { });
                        var values = new Dictionary<string, int>();
                        Assert.That(ReturnStoryLedger.TryBuildSnapshot(
                            k => values.TryGetValue(k, out int v) ? v : 0,
                            out ReturnStoryProgressSnapshot snapshot), Is.True);
                        var ledger = new ReturnStoryLedgerView(root.transform, snapshot);
                        views.Add(landing);
                        views.Add(night);
                        views.Add(ledger);

                        foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                        foreach (ReturnStoryLedgerTab tab in Enum.GetValues(typeof(ReturnStoryLedgerTab)))
                        {
                            landing.LayoutForViewportAspect(aspect);
                            night.LayoutForViewportAspect(aspect);
                            ledger.LayoutForViewportAspect(aspect);
                            ledger.SelectTab(tab);
                            Canvas.ForceUpdateCanvases();
                            var labels = new[] { landing.Summary, night.Body, ledger.Body };
                            int[] standard = labels.Select(DrawnSize).ToArray();

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            for (int i = 0; i < labels.Length; i++)
                            {
                                string at = lang + " " + aspect + " " + tab + " label " + i;
                                var cjk = (RpgCjkText)labels[i];
                                Assert.That(cjk.FollowsTextSize, Is.True, at);
                                int large = DrawnSize(labels[i]);
                                Assert.That(large, Is.GreaterThanOrEqualTo(standard[i]), at);
                                Assert.That(large, Is.LessThanOrEqualTo(RpgTextSize.Scale(standard[i]) + 1), at);
                                if (large > standard[i])
                                    grew++;
                                Assert.That(cjk.DrawnText.Replace("\n", string.Empty),
                                    Is.EqualTo(labels[i].text.Replace("\n", string.Empty)), at);
                                if (!labels[i].resizeTextForBestFit)
                                    Assert.That(labels[i].preferredHeight,
                                        Is.LessThanOrEqualTo(labels[i].rectTransform.rect.height + 0.5f), at);
                            }
                            if (lang == RpgUiLocalization.Chinese && aspect < 0.5f &&
                                tab == ReturnStoryLedgerTab.MainStory)
                            {
                                RpgFrameCapture.CaptureOverlayCanvasAt(landing.Summary.GetComponentInParent<Canvas>(),
                                    "m05-landing-text-size-large-zh-320x800", 320, 800);
                                RpgFrameCapture.CaptureOverlayCanvasAt(ledger.Body.GetComponentInParent<Canvas>(),
                                    "story-ledger-text-size-large-zh-320x800", 320, 800);
                            }

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            for (int i = 0; i < labels.Length; i++)
                                Assert.That(DrawnSize(labels[i]), Is.EqualTo(standard[i]),
                                    "Back at " + lang + " " + aspect + " " + tab + " label " + i);
                        }
                    }
                    Assert.That(grew, Is.GreaterThan(0), "Large text grows the panels that have room.");
                }
                finally
                {
                    foreach (IDisposable view in views)
                        view.Dispose();
                    RpgUiLocalization.SetLanguage(language);
                    Object.DestroyImmediate(root);
                }
            }
        }


        [Test]
        public void DialogueLogFollowsTextSizeAndRepagesWithoutLosingALine()
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var pauseType = typeof(RpgDialogueLog).Assembly.GetType("Rpg.Runtime.RpgStoryPauseView", true);
            var root = new GameObject("Story pause log text size test");
            string previous = RpgUiLocalization.Language;
            IDisposable view = null;
            using (new TextSizeSetting(false))
            {
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    RpgDialogueLog.Clear();
                    var expectedLines = new List<string>();
                    for (int i = 0; i < 24; i++)
                    {
                        string line = "第" + (i + 1) + "条记录：外港堤岸边上的盐块堆成小山，等信的家属蹲在码头边张望，雾灯在潮水里一明一暗地晃。";
                        expectedLines.Add(line);
                        RpgDialogueLog.Record("祁雀", line);
                    }

                    view = (IDisposable)Activator.CreateInstance(pauseType, instance, null,
                        new object[] { root.transform, 16f / 9f, (Action)(() => { }), (Action)(() => { }) }, null);
                    pauseType.GetField("openedFrame", instance).SetValue(view, Time.frameCount - 1);

                    Button Find(string name) => root.GetComponentsInChildren<Button>(true)
                        .Single(b => b.name == "Story pause " + name);
                    var logBody = (Text)pauseType.GetProperty("LogBody", instance).GetValue(view);
                    var layout = pauseType.GetMethod("LayoutForViewportAspect", instance);

                    Canvas.ForceUpdateCanvases();
                    Find("dialogue log").onClick.Invoke();
                    Canvas.ForceUpdateCanvases();
                    Assert.That(logBody.fontSize, Is.EqualTo(16));
                    Assert.That(logBody.resizeTextMaxSize, Is.EqualTo(16));

                    List<string> CollectPages()
                    {
                        Button newer = Find("log newer");
                        Button older = Find("log older");
                        for (int guard = 0; newer.interactable && guard < 100; guard++)
                            newer.onClick.Invoke();
                        var pages = new List<string> { logBody.text };
                        for (int guard = 0; older.interactable && guard < 100; guard++)
                        {
                            older.onClick.Invoke();
                            pages.Add(logBody.text);
                        }
                        pages.Reverse();
                        return pages;
                    }

                    List<string> standardPages = CollectPages();
                    Assert.That(standardPages.Count, Is.GreaterThanOrEqualTo(1));

                    RpgTextSize.SetLarge(true);
                    Assert.That(logBody.fontSize, Is.EqualTo(20));
                    Assert.That(logBody.resizeTextMaxSize, Is.EqualTo(20));
                    List<string> largePages = CollectPages();
                    Assert.That(largePages.Count, Is.GreaterThan(standardPages.Count),
                        "Larger log text takes more pages rather than clipping.");
                    string combinedLarge = Strip(string.Concat(largePages));
                    foreach (string line in expectedLines)
                        StringAssert.Contains(Strip(line), combinedLarge, "No logged line may be dropped.");

                    layout.Invoke(view, new object[] { 320f / 800f });
                    Assert.That(logBody.fontSize, Is.EqualTo(RpgTextSize.Scale(36)));
                    Assert.That(logBody.resizeTextMaxSize, Is.EqualTo(RpgTextSize.Scale(36)));

                    RpgTextSize.SetLarge(false);
                    Assert.That(logBody.fontSize, Is.EqualTo(36));
                    Assert.That(logBody.resizeTextMaxSize, Is.EqualTo(36));

                    layout.Invoke(view, new object[] { 16f / 9f });
                    Assert.That(logBody.fontSize, Is.EqualTo(16));
                    Assert.That(logBody.resizeTextMaxSize, Is.EqualTo(16));

                    view.Dispose();
                    view = null;
                    Assert.DoesNotThrow(() => RpgTextSize.SetLarge(true),
                        "Disposed pause view must unsubscribe from RpgTextSize.Changed.");
                }
                finally
                {
                    view?.Dispose();
                    RpgDialogueLog.Clear();
                    RpgUiLocalization.SetLanguage(previous);
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void LargeTextKeepsClosingMarksOffLineStartsAndFitsOnLaptopScreens()
        {
            const string closing = "，。！？、；：）】》〉」』〕］｝”’…—";
            var screens = new[] { (1280, 720), (1366, 768), (1536, 864), (1600, 900) };
            var root = new GameObject("Large text laptop scales fixture");
            string language = RpgUiLocalization.Language;
            var views = new List<IDisposable>();
            using (new TextSizeSetting(true))
            {
                try
                {
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                        foreach (IDisposable old in views)
                            old.Dispose();
                        views.Clear();

                        var m10 = new M10WorldNoticeThreeView(root.transform, () => true);
                        var m08 = new M08FirstWorldNoticeView(root.transform, () => true);
                        var berth = new M09BerthTableView(root.transform,
                            new M09BerthTableSession(shenLiPresent: true, officialRegistrationEffective: false), _ => { });
                        var landing = new M05LandingCheckView(root.transform,
                            new M05LandingReport(3, 8, true, true), _ => { });
                        views.Add(m10);
                        views.Add(m08);
                        views.Add(berth);
                        views.Add(landing);
                        m10.LayoutForViewportAspect(16f / 9f);
                        m08.LayoutForViewportAspect(16f / 9f);
                        berth.LayoutForViewportAspect(16f / 9f);
                        landing.LayoutForViewportAspect(16f / 9f);

                        var canvases = new[]
                        {
                            m10.Notice.GetComponentInParent<Canvas>(),
                            m08.Notice.GetComponentInParent<Canvas>(),
                            berth.Summary.GetComponentInParent<Canvas>(),
                            landing.Summary.GetComponentInParent<Canvas>()
                        };

                        foreach (Canvas canvas in canvases)
                        {
                            float previous = canvas.scaleFactor;
                            SetScaleAndRedraw(canvas, 1f);
                            var fitsAtReference = new List<RpgCjkText>();
                            foreach (RpgCjkText label in canvas.GetComponentsInChildren<RpgCjkText>())
                            {
                                if (!string.IsNullOrEmpty(label.text) && label.FollowsTextSize &&
                                    !label.resizeTextForBestFit &&
                                    label.horizontalOverflow == HorizontalWrapMode.Wrap &&
                                    label.preferredHeight <= label.rectTransform.rect.height + 0.5f)
                                    fitsAtReference.Add(label);
                            }

                            foreach (var (width, height) in screens)
                            {
                                float scale = Mathf.Min(width / (float)RpgUiTheme.ReferenceWidth,
                                    height / (float)RpgUiTheme.ReferenceHeight);
                                SetScaleAndRedraw(canvas, scale);
                                string context = $"{suffix} large {canvas.name} {width}x{height} (scale {scale:0.###})";
                                foreach (RpgCjkText label in canvas.GetComponentsInChildren<RpgCjkText>())
                                {
                                    if (string.IsNullOrEmpty(label.text) || !label.FollowsTextSize)
                                        continue;
                                    string drawn = label.DrawnText;
                                    Assert.That(drawn.Replace("\n", string.Empty),
                                        Is.EqualTo(label.text.Replace("\n", string.Empty)), context + " " + label.name);
                                    TextGenerator lines = label.cachedTextGenerator;
                                    for (int i = 1; i < lines.lineCount; i++)
                                    {
                                        int start = lines.lines[i].startCharIdx;
                                        if (start <= 0 || start >= drawn.Length || drawn[start - 1] == '\n')
                                            continue;
                                        Assert.That(closing.IndexOf(drawn[start]), Is.LessThan(0),
                                            $"{context} {label.name} line {i} opens with '{drawn[start]}': {drawn}");
                                    }
                                }
                                foreach (RpgCjkText label in fitsAtReference)
                                    Assert.That(label.preferredHeight,
                                        Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                                        $"{context} '{label.text.Substring(0, Mathf.Min(24, label.text.Length))}'");
                            }
                            SetScaleAndRedraw(canvas, previous);
                        }
                    }
                }
                finally
                {
                    foreach (IDisposable view in views)
                        view.Dispose();
                    RpgUiLocalization.SetLanguage(language);
                    Object.DestroyImmediate(root);
                }
            }
        }

        private static void SetScaleAndRedraw(Canvas canvas, float scale)
        {
            canvas.scaleFactor = scale;
            Canvas.ForceUpdateCanvases();
            foreach (Graphic graphic in canvas.GetComponentsInChildren<Graphic>())
                graphic.SetAllDirty();
            Canvas.ForceUpdateCanvases();
        }

        // The size a label is drawn at: best fit's choice, else its font size.
        private static int DrawnSize(Text label)
        {
            if (!label.resizeTextForBestFit)
                return ((RpgCjkText)label).DrawnFontSize;
            label.cachedTextGenerator.Populate(RpgCjkText.DrawnTextOf(label),
                label.GetGenerationSettings(label.rectTransform.rect.size));
            return Mathf.RoundToInt(label.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.0001f, label.pixelsPerUnit));
        }

        private static void AssertBodyFits(RpgStoryChoiceCardView card, float aspect)
        {
            Text body = card.Body;
            Vector2 size = body.rectTransform.rect.size;
            var generator = new TextGenerator();
            float height = generator.GetPreferredHeight(body.text,
                body.GetGenerationSettings(new Vector2(size.x, 0f))) / Mathf.Max(0.0001f, body.pixelsPerUnit);
            Assert.That(height, Is.LessThanOrEqualTo(size.y + 0.5f), "Body fits at " + aspect);
        }

        private static List<string> Read(RpgDialoguePager pager)
        {
            var pages = new List<string> { pager.CurrentPage };
            while (pager.HasMorePages)
            {
                pager.RevealPage();
                pager.Continue();
                pages.Add(pager.CurrentPage);
            }
            return pages;
        }

        private static string Strip(string text) =>
            new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray());
    }
}
