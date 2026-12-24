using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgDialoguePagerTests
    {
        private static readonly string LongScene = string.Join("\n", new[]
        {
            "Han Qiao works his abacus. 'I can vouch for one ship, but the dock needs stamped papers.'",
            "He slides over a ransom warrant from Mirror Bay: Rus is relabeling prisoners as bonded laborers and moving them before the inspection ship arrives.",
            "Ilei can arrange lawful landing, but cannot command private escorts.",
            "In West Lane you decided to restore your living registration. You still have the papers in hand, ready to present.",
            "Outside, the harbor bell rings the hour. Somebody is arguing about rope prices at the next window.",
        });

        [Test]
        public void TheChosenTextSpeedScalesTypingAndInstantShowsTheWholePage()
        {
            bool had = PlayerPrefs.HasKey(RpgTextSpeed.PreferenceKey);
            int saved = PlayerPrefs.GetInt(RpgTextSpeed.PreferenceKey, 1);
            try
            {
                RpgTextSpeed.Set(RpgTextSpeedLevel.Normal);
                Assert.That(RpgTextSpeed.Scale(40f), Is.EqualTo(40f));
                Assert.That(RpgTextSpeed.Caption(true), Is.EqualTo("文字速度：中"));
                Assert.That(RpgTextSpeed.Cycle(), Is.EqualTo(RpgTextSpeedLevel.Fast));
                Assert.That(RpgTextSpeed.Scale(40f), Is.EqualTo(80f));
                Assert.That(RpgTextSpeed.Cycle(), Is.EqualTo(RpgTextSpeedLevel.Instant));
                Assert.That(RpgTextSpeed.Scale(40f), Is.Zero);
                Assert.That(RpgTextSpeed.Caption(false), Is.EqualTo("Text speed: instant"));
                Assert.That(RpgTextSpeed.Cycle(), Is.EqualTo(RpgTextSpeedLevel.Slow),
                    "Instant wraps round to slow.");
                Assert.That(RpgTextSpeed.Scale(40f), Is.EqualTo(24f).Within(0.001f));
                Assert.That(RpgTextSpeed.Scale(0f), Is.Zero, "A base speed of zero stays instant.");
                PlayerPrefs.SetInt(RpgTextSpeed.PreferenceKey, 99);
                Assert.That(RpgTextSpeed.Current, Is.EqualTo(RpgTextSpeedLevel.Normal),
                    "A corrupt preference reads as normal.");

                // Instant: a new page is fully shown the moment it opens.
                RpgTextSpeed.Set(RpgTextSpeedLevel.Instant);
                var root = new GameObject("pager text speed test", typeof(RectTransform), typeof(Canvas));
                try
                {
                    var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                        .GetComponent<Text>();
                    text.transform.SetParent(root.transform, false);
                    text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                    text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                    text.fontSize = 17;
                    text.text = LongScene;
                    RpgDialoguePager pager = RpgDialoguePager.Attach(text);
                    Assert.That(pager.PageText.text, Does.Not.Contain("<color=#00000000>"),
                        "Instant text speed shows the whole page at once.");
                    Assert.That(pager.PageText.text, Is.Not.Empty);
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
            finally
            {
                if (had) PlayerPrefs.SetInt(RpgTextSpeed.PreferenceKey, saved);
                else PlayerPrefs.DeleteKey(RpgTextSpeed.PreferenceKey);
            }
        }

        [Test]
        public void SwitchingToInstantRevealsCurrentPageWithoutTurningIt()
        {
            bool had = PlayerPrefs.HasKey(RpgTextSpeed.PreferenceKey);
            int saved = PlayerPrefs.GetInt(RpgTextSpeed.PreferenceKey, 1);
            float previousSpeed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("live text speed test", typeof(RectTransform), typeof(Canvas));
            try
            {
                // A positive but very slow rate makes the partial-page fixture
                // independent of frame timing in both Editor and CI.
                RpgDialoguePager.CharactersPerSecond = 0.01f;
                RpgTextSpeed.Set(RpgTextSpeedLevel.Normal);
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = LongScene;
                var pager = RpgDialoguePager.Attach(text);
                Assert.That(pager.HasMorePages, Is.True);
                Assert.That(pager.PageText.text, Does.Contain("<color=#00000000>"));
                int pageIndex = pager.PageIndex;
                int pageCount = pager.PageCount;
                string current = pager.CurrentPage;

                RpgTextSpeed.Set(RpgTextSpeedLevel.Instant);
                pager.Sync();
                Assert.That(pager.PageText.text, Is.EqualTo(current));
                Assert.That(pager.PageIndex, Is.EqualTo(pageIndex));
                Assert.That(pager.PageCount, Is.EqualTo(pageCount));
                Assert.That(pager.FullText, Is.EqualTo(LongScene));
                Assert.That(pager.NextButton.gameObject.activeSelf, Is.True);

                RpgTextSpeed.Set(RpgTextSpeedLevel.Normal);
                pager.Sync();
                Assert.That(pager.PageText.text, Is.EqualTo(current),
                    "Changing back must not hide words already revealed.");
                pager.NextButton.onClick.Invoke();
                Assert.That(pager.PageIndex, Is.EqualTo(pageIndex + 1),
                    "The next press advances; it does not reveal the already finished page again.");
                Assert.That(pager.PageText.text, Does.Contain("<color=#00000000>"),
                    "Subsequent pages use the new non-instant speed.");
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = previousSpeed;
                if (had) PlayerPrefs.SetInt(RpgTextSpeed.PreferenceKey, saved);
                else PlayerPrefs.DeleteKey(RpgTextSpeed.PreferenceKey);
                RpgDialogueLog.Clear();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReflowKeepsTheReadersPassageAcrossBothWindowSizes()
        {
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager resize test", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = LongScene;
                var pager = RpgDialoguePager.Attach(text);
                Assert.That(pager.HasMorePages, Is.True);
                pager.NextButton.onClick.Invoke();
                int wideIndex = pager.PageIndex;
                string widePage = pager.CurrentPage;
                string Fold(string s) => new string(s.Where(c => !char.IsWhiteSpace(c)).ToArray());
                string full = Fold(LongScene);
                int anchor = full.IndexOf(Fold(widePage), System.StringComparison.Ordinal);
                Assert.That(anchor, Is.GreaterThan(0));

                text.rectTransform.sizeDelta = new Vector2(188f, 52f);
                pager.Sync();
                Assert.That(pager.PageIndex, Is.GreaterThan(wideIndex));
                string narrowPage = Fold(pager.CurrentPage);
                int narrowStart = full.IndexOf(narrowPage, System.StringComparison.Ordinal);
                Assert.That(narrowStart, Is.GreaterThanOrEqualTo(0));
                Assert.That(anchor, Is.InRange(narrowStart, narrowStart + narrowPage.Length - 1));

                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                pager.Sync();
                Assert.That(pager.PageIndex, Is.EqualTo(wideIndex));
                Assert.That(pager.CurrentPage, Is.EqualTo(widePage));
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                RpgDialogueLog.Clear();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EveryPageReadIsKeptForThePauseMenuDialogueLog()
        {
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager log test", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                RpgDialogueLog.Clear();
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = LongScene;
                RpgDialoguePager pager = RpgDialoguePager.Attach(text);
                Assert.That(pager.HasMorePages, Is.True);
                Assert.That(RpgDialogueLog.Entries.Count, Is.EqualTo(1), "The first page is in the log.");
                pager.Sync();
                Assert.That(RpgDialogueLog.Entries.Count, Is.EqualTo(1), "Re-showing a page is not a new line.");
                int pages = 1;
                while (pager.HasMorePages)
                {
                    pager.NextButton.onClick.Invoke();
                    pages++;
                }
                Assert.That(RpgDialogueLog.Entries.Count, Is.EqualTo(pages), "Every page read is kept, in order.");
                Assert.That(LongScene, Does.Contain(RpgDialogueLog.Entries[0].Text.Substring(0, 8)));

                RpgDialogueLog.Clear();
                for (int i = 0; i < RpgDialogueLog.Capacity + 5; i++)
                    RpgDialogueLog.Record(i % 2 == 0 ? "Han Qiao" : string.Empty, "Line " + i);
                Assert.That(RpgDialogueLog.Entries.Count, Is.EqualTo(RpgDialogueLog.Capacity));
                Assert.That(RpgDialogueLog.Entries[RpgDialogueLog.Capacity - 1].Text,
                    Is.EqualTo("Line " + (RpgDialogueLog.Capacity + 4)), "The newest line is last.");
                RpgDialogueLog.Record("x", "   ");
                Assert.That(RpgDialogueLog.Entries.Count, Is.EqualTo(RpgDialogueLog.Capacity),
                    "Blank lines are not kept.");
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                RpgDialogueLog.Clear();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PauseLanguageControlFitsPortrait() => AssertPauseLanguageControlFits(0.4f);

        [Test]
        public void PauseLanguageControlFitsStandardScreen() => AssertPauseLanguageControlFits(1.777778f);

        [Test]
        public void PauseLanguageControlFitsUltrawide() => AssertPauseLanguageControlFits(2.333333f);

        private static void AssertPauseLanguageControlFits(float aspect)
        {
            var pauseType = typeof(RpgDialogueLog).Assembly.GetType(
                "Rpg.Runtime.RpgStoryPauseView", throwOnError: true);
            var root = new GameObject("story pause language test");
            string previous = RpgUiLocalization.Language;
            System.IDisposable view = null;
            int resumed = 0;
            int exited = 0;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = (System.IDisposable)System.Activator.CreateInstance(pauseType,
                    BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { root.transform, aspect, (System.Action)(() => resumed++),
                        (System.Action)(() => exited++) }, null);
                Button Find(string name) => root.GetComponentsInChildren<Button>(true)
                    .Single(button => button.name == name);
                Button resume = Find("Story pause continue");
                Button language = Find("Story pause language");
                Button audio = Find("Story pause audio");
                var label = language.GetComponentInChildren<Text>();
                Assert.That(label.text, Is.EqualTo("Language: English"));
                Button dialogueLog = Find("Story pause dialogue log");
                Button exit = Find("Story pause return");
                Assert.That(resume.FindSelectableOnDown(), Is.SameAs(audio));
                Assert.That(dialogueLog.FindSelectableOnDown(), Is.SameAs(language));
                Assert.That(language.FindSelectableOnDown(), Is.SameAs(exit));
                Assert.That(exit.FindSelectableOnUp(), Is.SameAs(language));
                foreach (Button button in new[] { resume, language, audio,
                             Find("Story pause text speed"), Find("Story pause choice outcomes"),
                             Find("Story pause dialogue log"),
                             Find("Story pause return") })
                {
                    var rect = (RectTransform)button.transform;
                    Assert.That(Mathf.Abs(rect.anchoredPosition.y) + rect.sizeDelta.y / 2f,
                        Is.LessThanOrEqualTo(((RectTransform)rect.parent).sizeDelta.y / 2f));
                }
                language.onClick.Invoke();
                Assert.That(RpgUiLocalization.Language, Is.EqualTo(RpgUiLocalization.English),
                    "The opening input must not activate a newly opened modal.");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // The open pause view must react to the localization event itself;
                // the test deliberately does not call its private Refresh method.
                Text heading = (Text)pauseType.GetField("heading", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(view);
                Text detail = (Text)pauseType.GetField("detail", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(view);
                Assert.That(label.text, Is.EqualTo("语言：简体中文"));
                Assert.That(heading.text, Is.EqualTo("已暂停"));
                Assert.That(detail.text, Is.EqualTo("准备好后可以继续。"));
                Assert.That(resumed, Is.Zero);
                Assert.That(exited, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PauseCardUsesPortraitSpaceAndKeepsExitConfirmationReadableInEnglish()
        {
            AssertPauseCardPortrait(RpgUiLocalization.English, "en");
        }

        [Test]
        public void PauseCardUsesPortraitSpaceAndKeepsExitConfirmationReadableInChinese()
        {
            AssertPauseCardPortrait(RpgUiLocalization.Chinese, "zh");
        }

        private void AssertPauseCardPortrait(string language, string suffix)
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var pauseType = typeof(RpgDialogueLog).Assembly.GetType("Rpg.Runtime.RpgStoryPauseView", true);
            var root = new GameObject("Story pause card portrait test");
            string previous = RpgUiLocalization.Language;
            System.IDisposable view = null;
            int resumed = 0, exited = 0;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = (System.IDisposable)System.Activator.CreateInstance(pauseType, instance, null,
                    new object[] { root.transform, 16f / 9f, (System.Action)(() => resumed++),
                        (System.Action)(() => exited++) }, null);
                var canvas = root.GetComponentInChildren<Canvas>();
                var layout = pauseType.GetMethod("LayoutForViewportAspect", instance);
                Button Find(string name) => root.GetComponentsInChildren<Button>(true)
                    .Single(b => b.name == "Story pause " + name);
                var buttons = new[] { Find("continue"), Find("audio"), Find("text speed"), Find("text size"),
                    Find("choice outcomes"), Find("dialogue log"), Find("language"), Find("return") };
                const int exitIndex = 7;
                var card = (RectTransform)buttons[0].transform.parent;
                var fill = (RectTransform)card.Find("Pause card fill");
                var heading = (Text)pauseType.GetField("heading", instance).GetValue(view);
                var detail = (Text)pauseType.GetField("detail", instance).GetValue(view);
                var wideCard = card.sizeDelta;
                var wideFill = fill.sizeDelta;
                var wideButton = ((RectTransform)buttons[0].transform).sizeDelta;
                var wideHeading = heading.fontSize;
                var wideDetail = detail.fontSize;
                void Capture(string stage, int w, int h) => RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "pause-card-" + stage + "-" + suffix, w, h);
                Capture("320x800-before", 320, 800);
                layout.Invoke(view, new object[] { 0.4f });
                Assert.That(fill.sizeDelta, Is.EqualTo(new Vector2(820f, 1446f)));
                Assert.That(card.sizeDelta, Is.EqualTo(fill.sizeDelta + Vector2.one * 4f));
                Assert.That(heading.fontSize, Is.GreaterThan(wideHeading));
                Assert.That(detail.fontSize, Is.GreaterThan(wideDetail));
                float priorBottom = detail.rectTransform.anchoredPosition.y - detail.rectTransform.rect.height / 2f;
                foreach (var button in buttons)
                {
                    var rect = (RectTransform)button.transform;
                    var label = button.GetComponentInChildren<Text>();
                    Assert.That(rect.rect.width, Is.EqualTo(700f));
                    Assert.That(rect.rect.height * (320f / 960f), Is.GreaterThanOrEqualTo(44f),
                        button.name + " must present at least a 44-pixel touch height in the native phone frame.");
                    Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f, Is.LessThan(priorBottom));
                    priorBottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(priorBottom, Is.GreaterThan(-fill.rect.height / 2f));
                    Assert.That(label.resizeTextMinSize, Is.EqualTo(32));
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(42));
                    Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width));
                }
                for (int i = 0; i < buttons.Length; i++)
                    Assert.That(buttons[i].FindSelectableOnDown(), Is.SameAs(buttons[(i + 1) % buttons.Length]));
                Capture("320x800-readable", 320, 800);
                Assert.That(card.rect.height, Is.LessThan(RpgUiTheme.LogicalCanvasSize(0.60f).y),
                    "The tall pause card must still fit the shortest portrait layout that uses it.");

                // Invoke the actual return/cancel controls after the opening debounce.
                pauseType.GetField("openedFrame", instance).SetValue(view, Time.frameCount - 1);
                buttons[exitIndex].onClick.Invoke();
                Assert.That(buttons[1].gameObject.activeSelf, Is.False);
                Assert.That(buttons[3].gameObject.activeSelf, Is.False);
                Assert.That(buttons[0].FindSelectableOnDown(), Is.SameAs(buttons[exitIndex]));
                Assert.That(buttons[exitIndex].FindSelectableOnDown(), Is.SameAs(buttons[0]));
                Assert.That(((RectTransform)buttons[exitIndex].transform).anchoredPosition.y, Is.EqualTo(113f));
                Assert.That(exited, Is.Zero);
                Capture("320x800-confirm", 320, 800);
                buttons[0].onClick.Invoke();
                Assert.That(buttons[1].gameObject.activeSelf, Is.True);
                var exitRow = (RectTransform)buttons[exitIndex].transform;
                var languageRow = (RectTransform)buttons[exitIndex - 1].transform;
                Assert.That(exitRow.anchoredPosition.y, Is.LessThan(languageRow.anchoredPosition.y - exitRow.rect.height),
                    "Keep the return row below language with an actual gap after cancelling.");
                Assert.That(resumed, Is.Zero);
                layout.Invoke(view, new object[] { 16f / 9f });
                Assert.That(card.sizeDelta, Is.EqualTo(wideCard));
                Assert.That(fill.sizeDelta, Is.EqualTo(wideFill));
                Assert.That(((RectTransform)buttons[0].transform).sizeDelta, Is.EqualTo(wideButton));
                Assert.That(heading.fontSize, Is.EqualTo(wideHeading));
                Assert.That(detail.fontSize, Is.EqualTo(wideDetail));
                Assert.That(((RectTransform)buttons[exitIndex].transform).anchoredPosition.y, Is.EqualTo(-222f));
                foreach (var button in buttons)
                {
                    var rect = (RectTransform)button.transform;
                    Assert.That(Mathf.Abs(rect.anchoredPosition.y) + rect.sizeDelta.y / 2f,
                        Is.LessThanOrEqualTo(fill.sizeDelta.y / 2f), button.name);
                }
                Capture("960x540-restored", 960, 540);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DialogueLogNeverDropsTextWhenARecordDoesNotFitThePage()
        {
            // This assembly accesses the runtime's internal pause view without
            // making its test seam a public game API.
            var pauseType = typeof(RpgDialogueLog).Assembly.GetType(
                "Rpg.Runtime.RpgStoryPauseView", throwOnError: true);
            var paginate = pauseType.GetMethod(
                "PaginateDialogueLog", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(paginate, Is.Not.Null);
            System.Collections.Generic.List<string> Pages(
                RpgDialogueLog.Entry[] input, System.Func<string, bool> fits) =>
                (System.Collections.Generic.List<string>)paginate.Invoke(null, new object[] { input, fits });

            const string spoken = "矿道里的回声不会断。矿工把信交给了守夜人。";
            var pages = Pages(
                new[] { new RpgDialogueLog.Entry(string.Empty, spoken) },
                candidate => candidate.Length <= 9);
            Assert.That(pages.Count, Is.GreaterThan(1));
            foreach (string page in pages)
                Assert.That(page.Length, Is.LessThanOrEqualTo(9));
            Assert.That(string.Concat(pages), Is.EqualTo(spoken));
            var shortEntries = new[]
            {
                new RpgDialogueLog.Entry(string.Empty, "older"),
                new RpgDialogueLog.Entry(string.Empty, "middle"),
                new RpgDialogueLog.Entry(string.Empty, "newer")
            };
            Assert.That(Pages(shortEntries, text => text.Length <= 13),
                Is.EqualTo(new[] { "older\n\nmiddle", "newer" }));
        }

        [Test]
        public void EnglishPauseLogReflowsAtNativePortraitSizeWithoutLosingHistory() =>
            AssertPauseLogPortrait(RpgUiLocalization.English,
                "Night, in the warehouse south of the docks. Sacks and crates are stacked to the beams; the air smells of tung oil and salt fish. A lamp swings overhead and every shadow moves. Qi Que sits on a crate, drinking tea from a crooked clay cup with a handle like an ear. She glances up at you and doesn't get up.",
                "en");

        [Test]
        public void ChinesePauseLogReflowsAtNativePortraitSizeWithoutLosingHistory() =>
            AssertPauseLogPortrait(RpgUiLocalization.Chinese,
                "夜，码头以南的货仓里。麻袋与木箱一路堆到房梁，桐油和咸鱼的气味混在一起。油灯在头顶晃，影子也跟着晃起来。她抬眼看你，没有起身。",
                "zh");

        private static void AssertPauseLogPortrait(string language, string sample, string captureSuffix)
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var pauseType = typeof(RpgDialogueLog).Assembly.GetType("Rpg.Runtime.RpgStoryPauseView", true);
            var root = new GameObject("Story pause history portrait test");
            var previousEvents = UnityEngine.EventSystems.EventSystem.current;
            var eventsObject = new GameObject("Story pause history events", typeof(UnityEngine.EventSystems.EventSystem));
            var events = eventsObject.GetComponent<UnityEngine.EventSystems.EventSystem>();
            string previous = RpgUiLocalization.Language;
            var previousLog = RpgDialogueLog.Entries.ToArray();
            System.IDisposable view = null;
            bool registeredManually = false;
            try
            {
                // EventSystem.current only accepts an instance registered by OnEnable.
                // In a synchronous EditMode test that lifecycle may not have run.
                var registryField = typeof(UnityEngine.EventSystems.EventSystem)
                    .GetFields(BindingFlags.Static | BindingFlags.NonPublic)
                    .Single(field => field.FieldType == typeof(System.Collections.Generic.List<UnityEngine.EventSystems.EventSystem>));
                var registry = (System.Collections.Generic.List<UnityEngine.EventSystems.EventSystem>)registryField.GetValue(null);
                if (!registry.Contains(events))
                {
                    typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnEnable", instance).Invoke(events, null);
                    registeredManually = true;
                }
                UnityEngine.EventSystems.EventSystem.current = events;
                Assert.That(UnityEngine.EventSystems.EventSystem.current, Is.SameAs(events),
                    "The EditMode fixture must register its EventSystem before testing real focus.");
                RpgUiLocalization.SetLanguage(language);
                RpgDialogueLog.Clear();
                // Use a short one-page control for the geometry and focus checks;
                // the full passage is exercised below across real page boundaries.
                string shortRecord = language == RpgUiLocalization.Chinese
                    ? "她抬眼看你，没有起身。" : "She glances up.";
                RpgDialogueLog.Record(string.Empty, shortRecord);
                view = (System.IDisposable)System.Activator.CreateInstance(pauseType, instance, null,
                    new object[] { root.transform, 16f / 9f, (System.Action)(() => { }),
                        (System.Action)(() => { }) }, null);
                Button Find(string name) => root.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
                var open = Find("Story pause dialogue log");
                var close = Find("Story pause log close");
                var older = Find("Story pause log older");
                var newer = Find("Story pause log newer");
                var body = (Text)pauseType.GetProperty("LogBody", instance).GetValue(view);
                var canvas = root.GetComponentInChildren<Canvas>();
                // EditMode synchronous [Test]: issue the real button action
                // after the opening-frame debounce, without changing runtime input.
                var openedFrame = pauseType.GetField("openedFrame", instance);
                openedFrame.SetValue(view, Time.frameCount - 1);
                var layout = pauseType.GetMethod("LayoutForViewportAspect", instance);
                void ApplyAspect(float ratio) => layout.Invoke(view, new object[] { ratio });
                string StripSpace(string value) => new string(value.Where(c => !char.IsWhiteSpace(c)).ToArray());
                void Capture(string stage, int w, int h) => RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "pause-log-" + stage + "-" + captureSuffix, w, h);

                Assert.That(UnityEngine.EventSystems.EventSystem.current, Is.SameAs(events),
                    "The pause view must use the fixture EventSystem.");
                open.onClick.Invoke();
                Assert.That(body.text, Is.EqualTo(shortRecord));
                Assert.That(body.fontSize, Is.EqualTo(16));
                Assert.That(body.alignment, Is.EqualTo(TextAnchor.LowerLeft));
                Assert.That(events.currentSelectedGameObject, Is.SameAs(close.gameObject));
                Capture("320x800-before", 320, 800);
                Capture("960x540-before", 960, 540);
                ApplyAspect(0.4f);
                Assert.That(body.text, Is.EqualTo(shortRecord));
                Assert.That(body.fontSize, Is.EqualTo(36));
                Assert.That(body.resizeTextForBestFit, Is.False);
                Assert.That(body.alignment, Is.EqualTo(TextAnchor.UpperLeft));
                var title = (Text)pauseType.GetField("logTitle", instance).GetValue(view);
                RectTransform bodyBox = body.rectTransform;
                RectTransform titleBox = title.rectTransform;
                RectTransform buttonBox = (RectTransform)close.transform;
                RectTransform logBox = (RectTransform)buttonBox.parent;
                const float portraitScale = 320f / RpgUiTheme.ReferenceWidth;
                Assert.That(bodyBox.rect.height * portraitScale, Is.GreaterThanOrEqualTo(180f),
                    "A narrow window can display more history without decreasing text size.");
                Assert.That(bodyBox.anchoredPosition.y + bodyBox.rect.height / 2f,
                    Is.LessThan(titleBox.anchoredPosition.y - titleBox.rect.height / 2f));
                Assert.That(bodyBox.anchoredPosition.y - bodyBox.rect.height / 2f,
                    Is.GreaterThan(buttonBox.anchoredPosition.y + buttonBox.rect.height / 2f));
                Assert.That((logBox.rect.height / 2f + buttonBox.anchoredPosition.y -
                    buttonBox.rect.height / 2f) * portraitScale, Is.GreaterThanOrEqualTo(10f),
                    "Keep the whole footer above the rounded panel edge.");
                foreach (Button nav in new[] { older, newer, close })
                {
                    var label = nav.GetComponentInChildren<Text>();
                    Assert.That(((RectTransform)nav.transform).rect.height * portraitScale,
                        Is.GreaterThanOrEqualTo(44f), "Each log navigation control needs a 44px target at 320px.");
                    Assert.That(label.resizeTextMinSize, Is.EqualTo(30));
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(36));
                    Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width));
                }
                Assert.That(events.currentSelectedGameObject, Is.SameAs(close.gameObject));
                Capture("320x800-readable", 320, 800);
                ApplyAspect(320f / 568f);
                Assert.That(body.text, Is.EqualTo(shortRecord));
                Assert.That(events.currentSelectedGameObject, Is.SameAs(close.gameObject));
                var shortTargets = new[] { older, newer, close }
                    .Select(nav => (RectTransform)nav.transform).ToArray();
                float previousRight = -logBox.rect.width / 2f;
                foreach (var target in shortTargets)
                {
                    Assert.That(target.rect.height * portraitScale, Is.GreaterThanOrEqualTo(44f));
                    float left = target.anchoredPosition.x - target.rect.width / 2f;
                    float right = target.anchoredPosition.x + target.rect.width / 2f;
                    Assert.That(left, Is.GreaterThan(previousRight));
                    Assert.That(right, Is.LessThan(logBox.rect.width / 2f));
                    previousRight = right;
                }
                Capture("320x568-readable", 320, 568);
                ApplyAspect(16f / 9f);
                Assert.That(body.text, Is.EqualTo(shortRecord));
                Assert.That(body.fontSize, Is.EqualTo(16));
                Assert.That(body.resizeTextForBestFit, Is.True);
                Assert.That(body.alignment, Is.EqualTo(TextAnchor.LowerLeft));
                Assert.That(bodyBox.rect.height, Is.EqualTo(316f));
                Assert.That(buttonBox.rect.height, Is.EqualTo(40f));
                Capture("960x540-restored", 960, 540);

                close.onClick.Invoke();
                Assert.That(events.currentSelectedGameObject, Is.SameAs(open.gameObject));
                Assert.That(body.gameObject.activeInHierarchy, Is.False);

                // Three distinct entries include a single entry longer than
                // several pages. Drive the actual Earlier/Later controls.
                RpgDialogueLog.Clear();
                string longRecord = string.Join(" ", Enumerable.Range(1, 25)
                    .Select(i => i.ToString("D2") + " " + sample));
                string[] lines = { "Beginning " + sample, longRecord, "End " + sample };
                RpgDialogueLog.Record(string.Empty, lines[0]);
                RpgDialogueLog.Record(language == RpgUiLocalization.Chinese ? "祁雀" : "Qi Que", lines[1]);
                RpgDialogueLog.Record(string.Empty, lines[2]);

                ApplyAspect(0.4f);
                open.onClick.Invoke();
                Assert.That(newer.interactable, Is.False);
                events.SetSelectedGameObject(older.gameObject);
                var pagesNewestFirst = new System.Collections.Generic.List<string>();
                int safety = 0;
                do
                {
                    var size = body.rectTransform.rect.size;
                    var settings = body.GetGenerationSettings(size);
                    settings.scaleFactor = 1f;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    Assert.That(new TextGenerator().GetPreferredHeight(body.text, settings),
                        Is.LessThanOrEqualTo(size.y + 0.01f));
                    pagesNewestFirst.Add(body.text);
                    if (!older.interactable)
                        break;
                    Assert.That(++safety, Is.LessThan(100));
                    older.onClick.Invoke();
                } while (true);

                Assert.That(pagesNewestFirst.Count, Is.GreaterThan(3));
                Assert.That(pagesNewestFirst.Count(page => page.Contains("<color=#")), Is.GreaterThan(1));
                string actual = System.Text.RegularExpressions.Regex.Replace(
                    string.Concat(pagesNewestFirst.AsEnumerable().Reverse()),
                    @"<color=#[0-9A-Fa-f]{6}>[^<]*</color>  ", string.Empty);
                Assert.That(StripSpace(actual), Is.EqualTo(StripSpace(string.Concat(lines))));
                Assert.That(newer.interactable, Is.True);
                Assert.That(older.interactable, Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(newer.gameObject));
                Capture("320x800-oldest", 320, 800);
                newer.onClick.Invoke();
                string beforeRotation = body.text;
                ApplyAspect(16f / 9f);
                ApplyAspect(0.4f);
                Assert.That(body.text, Is.EqualTo(beforeRotation), "Rotation does not move the reading anchor.");
                close.onClick.Invoke();
                Assert.That(events.currentSelectedGameObject, Is.SameAs(open.gameObject));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                RpgDialogueLog.Clear();
                foreach (var entry in previousLog)
                    RpgDialogueLog.Record(entry.Speaker, entry.Text);
                if (registeredManually)
                    typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnDisable", instance).Invoke(events, null);
                Object.DestroyImmediate(eventsObject);
                if (previousEvents != null)
                    UnityEngine.EventSystems.EventSystem.current = previousEvents;
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChoicesWaitForTheLastPage()
        {
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager choice test", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = LongScene;
                Button choice = RpgUiTheme.CreateButton(root.transform, "choice", Vector2.zero,
                    new Vector2(200f, 40f), 15, out _);

                RpgDialoguePager pager = RpgDialoguePager.Attach(text);
                pager.HoldChoices(choice);
                var group = choice.GetComponent<CanvasGroup>();
                Assert.That(pager.HasMorePages, Is.True);
                Assert.That(group, Is.Not.Null);
                Assert.That(group.alpha, Is.Zero, "The question is not on screen yet.");
                Assert.That(group.blocksRaycasts, Is.False, "A hidden choice cannot be clicked.");
                Assert.That(choice.interactable, Is.True, "The scene still owns whether a choice exists.");

                while (pager.HasMorePages)
                    pager.NextButton.onClick.Invoke();
                Assert.That(group.alpha, Is.EqualTo(1f), "On the last page, once read, the choices are there.");
                Assert.That(group.blocksRaycasts, Is.True);

                text.text = LongScene + " Again.";
                pager.Sync();
                Assert.That(group.alpha, Is.Zero, "A new scene line holds them back again.");

                text.gameObject.SetActive(false);
                pager.Sync();
                Assert.That(group.alpha, Is.EqualTo(1f), "Without a line on screen nothing holds the choices.");
                Assert.That(group.blocksRaycasts, Is.True);
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChinesePageBreaksKeepClosingAndOpeningPunctuationWithTheirGlyphs()
        {
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("Chinese pagination fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(120f, 80f);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = "甲";
                var pager = RpgDialoguePager.Attach(text);
                var generator = new TextGenerator();
                float Height(float width, string value)
                {
                    var settings = pager.PageText.GetGenerationSettings(new Vector2(width, 100f));
                    settings.resizeTextForBestFit = false;
                    settings.scaleFactor = 1f;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    return generator.GetPreferredHeight(value, settings);
                }
                float boxWidth = 0f, boxHeight = 0f;
                for (float width = 18f; width <= 120f && boxWidth == 0f; width++)
                {
                    float line = Height(width, "甲乙");
                    if (Height(width, "甲") <= line + 0.5f &&
                        Height(width, "乙，") <= line + 0.5f &&
                        Height(width, "“戊") <= line + 0.5f &&
                        Height(width, "己”") <= line + 0.5f &&
                        Height(width, "辛。") <= line + 0.5f &&
                        Height(width, "甲乙，") > line + 0.5f)
                    {
                        boxWidth = width;
                        boxHeight = line;
                    }
                }
                Assert.That(boxWidth, Is.GreaterThan(0f), "Find a real font-measured page boundary before a comma.");
                const string scene = "甲乙，丙丁“戊己”庚辛。";
                text.rectTransform.sizeDelta = new Vector2(boxWidth, boxHeight);
                text.text = scene;
                pager.Sync();
                Assert.That(pager.PageCount, Is.GreaterThan(1));
                Assert.That(pager.CurrentPage, Is.EqualTo("甲"));
                var read = new System.Text.StringBuilder();
                for (int i = 0; i < pager.PageCount; i++)
                {
                    string page = pager.CurrentPage;
                    Assert.That(page, Is.Not.Empty);
                    Assert.That("，。”".IndexOf(page[0]), Is.EqualTo(-1));
                    Assert.That(page.EndsWith("“"), Is.False);
                    Assert.That(Height(boxWidth, page), Is.LessThanOrEqualTo(boxHeight + 0.5f));
                    read.Append(page);
                    if (pager.HasMorePages)
                        pager.NextButton.onClick.Invoke();
                }
                Assert.That(read.ToString(), Is.EqualTo(scene), "Every character survives in order.");
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                RpgDialogueLog.Clear();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MixedLanguageLongRunsFitEveryDialoguePageWithoutLosingCharacters()
        {
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("mixed language pagination", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                var size = new Vector2(120f, 64f);
                text.rectTransform.sizeDelta = size;
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = "Han " + string.Concat(Enumerable.Repeat("甲乙，丙丁", 24)) + " Qiao.";
                var pager = RpgDialoguePager.Attach(text);
                var bodySize = pager.PageText.rectTransform.rect.size;
                Assert.That(text.rectTransform.rect.size, Is.EqualTo(size),
                    "The panel keeps its original 120 x 64 logical size.");
                Assert.That(bodySize.x, Is.EqualTo(size.x));
                Assert.That(bodySize.y, Is.LessThan(size.y),
                    "Narrow default layouts reserve space for Next, not on top of text.");
                Assert.That(pager.PageText.fontSize, Is.EqualTo(17));
                var settings = pager.PageText.GetGenerationSettings(bodySize);
                settings.resizeTextForBestFit = false;
                settings.scaleFactor = 1f;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                var generator = new TextGenerator();
                Assert.That(generator.GetPreferredHeight(text.text, settings),
                    Is.GreaterThan(size.y + 0.5f), "Fixture must exceed one page.");
                Assert.That(pager.PageCount, Is.GreaterThan(1));
                var read = new System.Text.StringBuilder();
                var canvas = root.GetComponent<Canvas>();
                int middle = pager.PageCount / 2;
                int firstInk = -1, middleInk = -1, lastInk = -1;
                for (int i = 0; i < pager.PageCount; i++)
                {
                    string page = pager.CurrentPage;
                    // Observe the real pager in the unchanged 120 x 64
                    // panel at 17-point type; advance through its real button.
                    if (i == 0)
                        firstInk = CaptureMixedPagerPage(canvas, pager, "first");
                    if (i == middle)
                        middleInk = CaptureMixedPagerPage(canvas, pager, "middle");
                    if (i == pager.PageCount - 1)
                        lastInk = CaptureMixedPagerPage(canvas, pager, "last");
                    Assert.That(page, Is.Not.Empty);
                    Assert.That(generator.GetPreferredHeight(page, settings),
                        Is.LessThanOrEqualTo(bodySize.y + 0.5f), "Mixed-language page " + i + " must fit.");
                    Assert.That(page.StartsWith("，"), Is.False, "A comma stays with its preceding glyph.");
                    read.Append(page);
                    if (pager.HasMorePages)
                        pager.NextButton.onClick.Invoke();
                }
                string Fold(string value) => new string(value.Where(c => !char.IsWhiteSpace(c)).ToArray());
                Assert.That(Fold(read.ToString()), Is.EqualTo(Fold(text.text)));
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    Assert.Greater(firstInk, 8, "First mixed-dialogue page must paint glyphs.");
                    Assert.Greater(middleInk, 8, "Middle mixed-dialogue page must paint glyphs.");
                    Assert.Greater(lastInk, 8, "Last mixed-dialogue page must paint glyphs.");
                }
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                RpgDialogueLog.Clear();
                Object.DestroyImmediate(root);
            }
        }

        private static int CaptureMixedPagerPage(Canvas canvas, RpgDialoguePager pager, string pageName)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return -1;

            const int width = 320, height = 180;
            var oldMode = canvas.renderMode;
            var oldCanvasCamera = canvas.worldCamera;
            float oldPlane = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            var oldTarget = RenderTexture.active;
            var cameraObject = new GameObject("Mixed dialogue evidence camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            RenderTexture target = null;
            Texture2D frame = null;
            try
            {
                target = RenderTexture.GetTemporary(width, height, 24);
                camera.enabled = false;
                camera.targetTexture = target;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                canvas.scaleFactor = 1f;
                Canvas.ForceUpdateCanvases();

                RectInt PixelBounds(RectTransform rect)
                {
                    var corners = new Vector3[4];
                    rect.GetWorldCorners(corners);
                    var low = camera.WorldToViewportPoint(corners[0]);
                    var high = camera.WorldToViewportPoint(corners[2]);
                    int minX = Mathf.Clamp(Mathf.FloorToInt(low.x * width), 0, width);
                    int maxX = Mathf.Clamp(Mathf.CeilToInt(high.x * width), 0, width);
                    int minY = Mathf.Clamp(Mathf.FloorToInt(low.y * height), 0, height);
                    int maxY = Mathf.Clamp(Mathf.CeilToInt(high.y * height), 0, height);
                    return new RectInt(minX, minY, maxX - minX, maxY - minY);
                }
                var body = PixelBounds(pager.PageText.rectTransform);
                var next = pager.NextButton.gameObject.activeInHierarchy
                    ? PixelBounds((RectTransform)pager.NextButton.transform) : default;

                camera.Render();
                RenderTexture.active = target;
                frame = new Texture2D(width, height, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                frame.Apply();
                const string folder = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,
                    "dialogue-pager-mixed-overflow-" + pageName + "-320x180.png"), frame.EncodeToPNG());
                if (next.width > 0 && next.height > 0)
                    Assert.That(body.yMin, Is.GreaterThanOrEqualTo(next.yMax + 1),
                        pageName + " page body must stay at least one pixel above the Next control.");

                // Inspect every pixel in the actual page body, not sparse
                // color samples from unrelated UI or decorative filler.
                int ink = 0;
                Color32[] pixels = frame.GetPixels32();
                for (int y = body.yMin; y < body.yMax; y++)
                    for (int x = body.xMin; x < body.xMax; x++)
                    {
                        if (next.Contains(new Vector2Int(x, y)))
                            continue;
                        var pixel = pixels[x + y * width];
                        if (pixel.r >= 24 && pixel.g >= 24 && pixel.b >= 24)
                            ink++;
                    }
                TestContext.Out.WriteLine("Mixed pager " + pageName + " displayed body ink pixels: " + ink);
                return ink;
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCanvasCamera;
                canvas.planeDistance = oldPlane;
                canvas.scaleFactor = oldScale;
                RenderTexture.active = oldTarget;
                camera.targetTexture = null;
                if (frame != null)
                    Object.DestroyImmediate(frame);
                if (target != null)
                    RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(cameraObject);
                Canvas.ForceUpdateCanvases();
            }
        }

        [Test]
        public void LongTextIsReadAPageAtATimeAtFullSize()
        {
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager test", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.resizeTextForBestFit = false;
                text.text = LongScene;

                RpgDialoguePager pager = RpgDialoguePager.Attach(text);
                Assert.That(RpgDialoguePager.Attach(text), Is.SameAs(pager), "Attach is idempotent.");
                Assert.That(pager.PageCount, Is.GreaterThan(1), "The scene does not fit one box at 17px.");
                Assert.That(text.text, Is.EqualTo(LongScene), "The scene keeps its full text.");
                Assert.That(text.canvasRenderer.cull, Is.True, "Only the page is drawn.");
                Assert.That(pager.PageText.fontSize, Is.EqualTo(17), "Pages never shrink the type.");

                var settings = pager.PageText.GetGenerationSettings(text.rectTransform.rect.size);
                settings.resizeTextForBestFit = false;
                settings.scaleFactor = 1f;
                var generator = new TextGenerator();
                var seen = new System.Collections.Generic.List<string>();
                for (int i = 0; i < pager.PageCount; i++)
                {
                    Assert.That(pager.PageIndex, Is.EqualTo(i));
                    Assert.That(pager.CurrentPage, Is.Not.Empty);
                    Assert.That(generator.GetPreferredHeight(pager.CurrentPage, settings),
                        Is.LessThanOrEqualTo(90.5f), "Page " + i + " fits the box.");
                    Assert.That(pager.PageText.text, Is.EqualTo(pager.CurrentPage));
                    Assert.That(pager.NextButton.gameObject.activeSelf, Is.EqualTo(pager.HasMorePages),
                        "The next control shows only while another page waits.");
                    seen.Add(pager.CurrentPage);
                    if (pager.HasMorePages)
                        pager.NextButton.onClick.Invoke();
                }
                Assert.That(pager.IsReading, Is.False);
                string Squash(string s) => new string(s.Where(c => !char.IsWhiteSpace(c)).ToArray());
                Assert.That(Squash(string.Concat(seen)), Is.EqualTo(Squash(LongScene)),
                    "Every word is read once, in order.");

                // A new line from the scene starts again at page one.
                text.text = "Short reply.";
                pager.Sync();
                Assert.That(pager.PageCount, Is.EqualTo(1));
                Assert.That(pager.CurrentPage, Is.EqualTo("Short reply."));
                Assert.That(pager.NextButton.gameObject.activeSelf, Is.False);
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TheNameplateNamesOnlyTheSceneCastWhenTheyOpenAPageSpeaking()
        {
            var cast = new System.Collections.Generic.HashSet<string> { "Han Qiao", "韩峤" };
            Assert.That(RpgDialoguePager.SpeakerOf("Han Qiao: 'Qi Que's ship loan comes due.'", cast),
                Is.EqualTo("Han Qiao"));
            Assert.That(RpgDialoguePager.SpeakerOf("韩峤：“失踪归还的申请可以先递。”", cast), Is.EqualTo("韩峤"));
            Assert.That(RpgDialoguePager.SpeakerOf("韩峤拨了拨算盘：“第一条船我能作保，", cast), Is.Null,
                "Narration before a quotation is not a speaker.");
            Assert.That(RpgDialoguePager.SpeakerOf("He slides over a ransom warrant from Mirror Bay: Rus is", cast),
                Is.Null);
            Assert.That(RpgDialoguePager.SpeakerOf("Lu Jun: 'Fly the flag.'", cast), Is.Null,
                "Only the scene's cast is named.");
            Assert.That(RpgDialoguePager.SpeakerOf("Han Qiao: 'x'", null), Is.Null);
            var possessive = new[] { "Lu Jun's contact", "Miner's daughter" };
            Assert.That(RpgDialoguePager.SpeakerOf("Lu Jun's contact: \"Bring people back.\"", possessive),
                Is.EqualTo("Lu Jun's contact"), "A possessive in the cast list is a name.");
            Assert.That(RpgDialoguePager.SpeakerOf("Miner's daughter: \"You're the one?\"", possessive),
                Is.EqualTo("Miner's daughter"));
            Assert.That(RpgDialoguePager.SpeakerOf("Han Qiao's: \"x\"", cast), Is.Null,
                "Only the scene's cast is named, apostrophe or not.");
        }

        [Test]
        public void TypingPausesAfterPunctuation()
        {
            Assert.That(RpgDialoguePager.TypedCount("abc", 2f), Is.EqualTo(2));
            // "a." types 2, then the sentence pause holds the next character.
            Assert.That(RpgDialoguePager.TypedCount("a. b", 3f), Is.EqualTo(2));
            Assert.That(RpgDialoguePager.TypedCount("a. b", 2f + RpgDialoguePager.SentencePause + 2f),
                Is.EqualTo(4));
            Assert.That(RpgDialoguePager.TypedCount("在，修着呢。", 100f), Is.EqualTo(6));
            Assert.That(RpgDialoguePager.SpeakerColor("韩峤"), Is.EqualTo(RpgDialoguePager.SpeakerColor("Han Qiao")),
                "A speaker keeps one nameplate colour in both languages.");
        }

        [Test]
        public void RecurringCastHaveDistinctReadableNameplateColours()
        {
            string[][] cast =
            {
                new[] { "Han Qiao", "韩峤" }, new[] { "Qi Que", "祁雀" }, new[] { "Lu Jun", "陆钧" },
                new[] { "Shen Li", "沈砾" }, new[] { "Xiaodou", "小豆" }, new[] { "Aunt Jiang", "姜婶" },
                new[] { "Sergeant", "军士" }, new[] { "Oulin", "欧林" }, new[] { "Rus", "鲁斯" },
                new[] { "Yida", "易达" }, new[] { "Uncle Liang", "梁伯" }, new[] { "Tao Ji", "陶霁" },
                new[] { "Xiaoqi", "小七" }, new[] { "Yi Lei", "伊蕾" }, new[] { "A Yuan", "阿鸢" },
                new[] { "Lin Su", "林素" }, new[] { "Ruiya", "蕊亚" }, new[] { "Hao Lie", "郝烈" },
                new[] { "Chen Yan", "陈砚" }, new[] { "Zheng Yuan", "郑沅" }, new[] { "Ding Yue", "丁岳" },
                new[] { "Ma Xiaoliu", "马小六" },
            };
            // The dialogue panels' dark backing (#0f171c-#1a1f24).
            float panel = Luminance(new Color(0.10f, 0.12f, 0.14f));
            foreach (string[] names in cast)
            {
                Color? english = RpgDialoguePager.SpeakerColor(names[0]);
                Assert.That(english.HasValue, Is.True, names[0] + " has a nameplate colour.");
                Assert.That(RpgDialoguePager.SpeakerColor(names[1]), Is.EqualTo(english),
                    names[0] + " keeps one colour in both languages.");
                float contrast = (Luminance(english.Value) + 0.05f) / (panel + 0.05f);
                Assert.That(contrast, Is.GreaterThanOrEqualTo(5f), names[0] + " reads on the dark panel.");
            }
            for (int a = 0; a < cast.Length; a++)
                for (int b = a + 1; b < cast.Length; b++)
                {
                    Color x = RpgDialoguePager.SpeakerColor(cast[a][0]).Value;
                    Color y = RpgDialoguePager.SpeakerColor(cast[b][0]).Value;
                    Assert.That(DeltaE76(x, y), Is.GreaterThanOrEqualTo(15f),
                        cast[a][0] + " and " + cast[b][0] + " need different nameplate colours.");
                }
            Assert.That(RpgDialoguePager.SpeakerColor("Miner"), Is.Null,
                "Unnamed townsfolk keep the scene's own nameplate colour.");
        }

        private static float Linear(float v) =>
            v <= 0.04045f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);

        private static float Luminance(Color c) =>
            0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);

        // CIE76 colour difference between two sRGB colours (D65 white).
        private static float DeltaE76(Color a, Color b)
        {
            Vector3 x = Lab(a), y = Lab(b);
            return (x - y).magnitude;
        }

        private static Vector3 Lab(Color c)
        {
            float r = Linear(c.r), g = Linear(c.g), b = Linear(c.b);
            float X = (0.4124f * r + 0.3576f * g + 0.1805f * b) / 0.95047f;
            float Y = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            float Z = (0.0193f * r + 0.1192f * g + 0.9505f * b) / 1.08883f;
            float F(float t) => t > 0.008856f ? Mathf.Pow(t, 1f / 3f) : 7.787f * t + 16f / 116f;
            return new Vector3(116f * F(Y) - 16f, 500f * (F(X) - F(Y)), 200f * (F(Y) - F(Z)));
        }

        [Test]
        public void ATypedPageHidesItsRestWithoutReflowing()
        {
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager typing test", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgDialoguePager.CharactersPerSecond = 40f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 200f);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = "Han Qiao works his abacus.";
                RpgDialoguePager pager = RpgDialoguePager.Attach(text);
                Assert.That(pager.PageCount, Is.EqualTo(1));
                Assert.That(pager.PageText.text, Does.Contain("<color=#00000000>"),
                    "A fresh page types out; the untyped rest is transparent, not removed.");
                Assert.That(pager.PageText.text.Replace("<color=#00000000>", "").Replace("</color>", ""),
                    Is.EqualTo("Han Qiao works his abacus."));
                pager.Continue();
                Assert.That(pager.PageText.text, Is.EqualTo("Han Qiao works his abacus."));
                Assert.That(pager.IsReading, Is.False);
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ASpeakersConsecutiveLinesShareOnePageInEnglish() =>
            AssertConsecutiveLinesShareOnePage("Han Qiao", "Qi Que",
                new[]
                {
                    "The lamp swings over the desk.",
                    "Han Qiao: \"One ship.\"",
                    "Han Qiao (low): \"Only one.\"",
                    "Qi Que: \"Mine.\"",
                    "She sets down her cup.",
                    "Qi Que: \"Then sail.\"",
                },
                new[]
                {
                    "The lamp swings over the desk.",
                    "\"One ship.\"",
                    "(low) \"Only one.\"",
                    "\"Mine.\"",
                    "She sets down her cup.",
                    "\"Then sail.\"",
                },
                "Han Qiao: \"Thirty people, four days of flour, one ship fit to sail, and a dock that only takes papers this office has stamped.",
                "\"Thirty people, four days of flour, one ship fit to sail, and a dock that only takes papers this office has stamped.",
                " Choose who boards.\"");

        [Test]
        public void ASpeakersConsecutiveLinesShareOnePageInChinese() =>
            AssertConsecutiveLinesShareOnePage("韩峤", "祁雀",
                new[]
                {
                    "灯在桌上晃。",
                    "韩峤：“一条船。”",
                    "韩峤（压低声音）：“只有一条。”",
                    "祁雀：“我的。”",
                    "她放下杯子。",
                    "祁雀：“那就开。”",
                },
                new[]
                {
                    "灯在桌上晃。",
                    "“一条船。”",
                    "（压低声音）“只有一条。”",
                    "“我的。”",
                    "她放下杯子。",
                    "“那就开。”",
                },
                "韩峤：“一船三十个人，四天的面，一条能用的船，还有一个只认港务署盖过印的文书的船坞。",
                "“一船三十个人，四天的面，一条能用的船，还有一个只认港务署盖过印的文书的船坞。",
                "你来选谁上船。”");

        // lines: narration, speaker, speaker (with a stage direction), other,
        // narration, other. shown: each line as the page draws it. The
        // speaker's long line is longFirst + longTail (two sentences).
        private static void AssertConsecutiveLinesShareOnePage(string speaker, string other,
            string[] lines, string[] shown, string longFirst, string longFirstShown, string longTail)
        {
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager same speaker test", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                RpgDialogueLog.Clear();
                const float width = 420f, tall = 260f;
                string scene = string.Join("\n", lines);
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(width, tall);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = scene;
                var nameplate = new GameObject("nameplate", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                nameplate.transform.SetParent(root.transform, false);
                nameplate.font = text.font;
                nameplate.text = "DESK";
                Button choice = RpgUiTheme.CreateButton(root.transform, "choice", Vector2.zero,
                    new Vector2(200f, 40f), 15, out _);

                RpgDialoguePager pager = RpgDialoguePager.AttachScene(text, nameplate, null, null,
                    speaker, other);
                pager.HoldChoices(choice);
                var group = choice.GetComponent<CanvasGroup>();

                // Off: one page as written, only a first-line name would go.
                Assert.That(pager.SpeakerPages, Is.False);
                Assert.That(pager.PageCount, Is.EqualTo(1));
                Assert.That(pager.CurrentPage, Is.EqualTo(scene));
                Assert.That(pager.PageText.text, Is.EqualTo(scene), "A page opening on narration is drawn as written.");
                Assert.That(pager.CurrentSpeaker, Is.Null);

                var settings = pager.PageText.GetGenerationSettings(new Vector2(width, tall));
                settings.resizeTextForBestFit = false;
                settings.scaleFactor = 1f;
                var generator = new TextGenerator();
                float Height(string s) => generator.GetPreferredHeight(s, settings);
                string Squash(string s) => new string(s.Where(c => !char.IsWhiteSpace(c)).ToArray());
                float oneLine = lines.Max(candidate => Height(candidate));
                float bothLines = Height(lines[1] + "\n" + lines[2]);
                Assert.That(bothLines, Is.GreaterThan(oneLine + 1f), "Two lines are taller than one.");
                // A box that holds any one line but not the speaker's two together.
                float shortBox = (oneLine + bothLines) / 2f;

                // On: the speaker's two lines share a page; narration and the
                // other speaker each turn it (other, narration, other is 3 pages).
                pager.SpeakerPages = true;
                string[] pages = { lines[0], lines[1] + "\n" + lines[2], lines[3], lines[4], lines[5] };
                string[] drawn = { shown[0], shown[1] + "\n" + shown[2], shown[3], shown[4], shown[5] };
                string[] speakers = { null, speaker, other, null, other };
                Assert.That(pager.PageCount, Is.EqualTo(5));
                var read = new System.Text.StringBuilder();
                for (int i = 0; i < pages.Length; i++)
                {
                    Assert.That(pager.PageIndex, Is.EqualTo(i));
                    Assert.That(pager.CurrentPage, Is.EqualTo(pages[i]), "Pages keep the names as written.");
                    Assert.That(pager.PageText.text, Is.EqualTo(drawn[i]));
                    Assert.That(pager.CurrentSpeaker, Is.EqualTo(speakers[i]));
                    Assert.That(nameplate.text, Is.EqualTo(speakers[i] ?? "DESK"));
                    Assert.That(Height(pager.CurrentPage), Is.LessThanOrEqualTo(tall + 0.5f), "Page " + i + " fits.");
                    Assert.That(Height(pager.PageText.text), Is.LessThanOrEqualTo(tall + 0.5f));
                    var log = RpgDialogueLog.Entries;
                    RpgDialogueLog.Entry logged = log[log.Count - 1];
                    Assert.That(logged.Speaker, Is.EqualTo(speakers[i] ?? string.Empty));
                    Assert.That(logged.Text, Is.EqualTo(drawn[i]), "The log keeps the page as drawn.");
                    if (speakers[i] != null)
                        foreach (string line in pager.PageText.text.Split('\n'))
                            Assert.That(line, Does.Not.StartWith(speakers[i]), "No line repeats the nameplate.");
                    bool last = i == pages.Length - 1;
                    Assert.That(pager.HasMorePages, Is.EqualTo(!last));
                    Assert.That(pager.ChoiceAlpha, Is.EqualTo(last ? 1f : 0f));
                    Assert.That(group.alpha, Is.EqualTo(last ? 1f : 0f), "Choices wait for the last page.");

                    if (i == 1 || i == 3)
                    {
                        // Short box and back: the speaker's lines part, and the
                        // reader returns to the same page.
                        text.rectTransform.sizeDelta = new Vector2(width, shortBox);
                        pager.Sync();
                        Assert.That(pager.PageCount, Is.EqualTo(6));
                        Assert.That(pager.PageIndex, Is.EqualTo(i == 1 ? 1 : 4));
                        Assert.That(pager.CurrentPage, Is.EqualTo(i == 1 ? lines[1] : lines[4]));
                        Assert.That(pager.ChoiceAlpha, Is.Zero);
                        text.rectTransform.sizeDelta = new Vector2(width, tall);
                        pager.Sync();
                        Assert.That(pager.PageCount, Is.EqualTo(5));
                        Assert.That(pager.PageIndex, Is.EqualTo(i));
                        Assert.That(pager.CurrentPage, Is.EqualTo(pages[i]));
                    }
                    read.Append(pager.CurrentPage);
                    if (!last)
                        pager.NextButton.onClick.Invoke();
                }
                Assert.That(pager.IsReading, Is.False);
                Assert.That(Squash(read.ToString()), Is.EqualTo(Squash(scene)), "Every word is read once, in order.");

                // Lines that do not fit together still turn the page.
                text.text = string.Empty;
                pager.Sync();
                text.rectTransform.sizeDelta = new Vector2(width, shortBox);
                text.text = scene;
                pager.Sync();
                string[] narrowSpeakers = { null, speaker, speaker, other, null, other };
                Assert.That(pager.PageCount, Is.EqualTo(6));
                read.Clear();
                for (int i = 0; i < lines.Length; i++)
                {
                    Assert.That(pager.PageIndex, Is.EqualTo(i));
                    Assert.That(pager.CurrentPage, Is.EqualTo(lines[i]));
                    Assert.That(pager.PageText.text, Is.EqualTo(shown[i]));
                    Assert.That(pager.CurrentSpeaker, Is.EqualTo(narrowSpeakers[i]));
                    Assert.That(Height(pager.CurrentPage), Is.LessThanOrEqualTo(shortBox + 0.5f),
                        "Page " + i + " fits.");
                    Assert.That(Height(pager.PageText.text), Is.LessThanOrEqualTo(shortBox + 0.5f));
                    Assert.That(pager.ChoiceAlpha, Is.EqualTo(i == lines.Length - 1 ? 1f : 0f));
                    read.Append(pager.CurrentPage);
                    if (pager.HasMorePages)
                        pager.NextButton.onClick.Invoke();
                }
                Assert.That(Squash(read.ToString()), Is.EqualTo(Squash(scene)));

                // With speaker pages off a later line keeps its name, as before.
                text.rectTransform.sizeDelta = new Vector2(width, tall);
                text.text = lines[1] + "\n" + lines[2];
                pager.SpeakerPages = false;
                pager.Sync();
                Assert.That(pager.PageCount, Is.EqualTo(1));
                Assert.That(pager.PageText.text, Is.EqualTo(shown[1] + "\n" + lines[2]));
                pager.SpeakerPages = true;
                Assert.That(pager.PageCount, Is.EqualTo(1));
                Assert.That(pager.PageText.text, Is.EqualTo(shown[1] + "\n" + shown[2]));
                Assert.That(pager.CurrentSpeaker, Is.EqualTo(speaker));

                AssertSplitLineTailKeepsItsOwnPage(pager, text, speaker, longFirst, longFirstShown, longTail,
                    lines[1], shown[1]);

                // Only the page's speaker loses the name; other lines stay as written.
                var cast = new[] { speaker, other };
                Assert.That(RpgDialoguePager.Spoken(lines[1] + "\n" + lines[3] + "\n" + lines[4], cast),
                    Is.EqualTo(shown[1] + "\n" + lines[3] + "\n" + lines[4]));
                Assert.That(RpgDialoguePager.Spoken(lines[0] + "\n" + lines[1], cast),
                    Is.EqualTo(lines[0] + "\n" + lines[1]), "Narration first: drawn as written.");
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                RpgDialogueLog.Clear();
                Object.DestroyImmediate(root);
            }
        }

        // A line too tall for the box is split at its sentence end; the tail
        // page does not open with the speaker's name, so the speaker's next
        // short line gets its own page even though both would fit together.
        private static void AssertSplitLineTailKeepsItsOwnPage(RpgDialoguePager pager, Text text,
            string speaker, string longFirst, string longFirstShown, string longTail,
            string shortLine, string shortShown)
        {
            var generator = new TextGenerator();
            float Height(float boxWidth, string s)
            {
                var settings = pager.PageText.GetGenerationSettings(new Vector2(boxWidth, 100f));
                settings.resizeTextForBestFit = false;
                settings.scaleFactor = 1f;
                return generator.GetPreferredHeight(s, settings);
            }
            string Squash(string s) => new string(s.Where(c => !char.IsWhiteSpace(c)).ToArray());

            string longLine = longFirst + longTail;
            string tail = longTail.TrimStart();
            // Measure for a box as tall as the tail and the short line together
            // that holds the first sentence but not the whole long line.
            float width = 0f, box = 0f;
            for (float candidate = 80f; candidate <= 1000f && width == 0f; candidate += 1f)
            {
                float together = Height(candidate, tail + "\n" + shortLine);
                if (Height(candidate, longFirst) <= together + 0.5f && Height(candidate, longLine) > together + 0.5f)
                {
                    width = candidate;
                    box = together;
                }
            }
            Assert.That(width, Is.GreaterThan(0f), "Some box splits the long line after its first sentence.");
            Assert.That(Height(width, longLine), Is.GreaterThan(box + 0.5f), "The long line alone is taller than the box.");
            Assert.That(Height(width, longFirst), Is.LessThanOrEqualTo(box + 0.5f), "Its first sentence fits.");
            Assert.That(Height(width, tail + "\n" + shortLine), Is.LessThanOrEqualTo(box + 0.5f),
                "The tail and the short line would fit together; only the speaker rule parts them.");

            text.rectTransform.sizeDelta = new Vector2(width, box);
            string scene = longLine + "\n" + shortLine;
            text.text = scene;
            pager.Sync();
            Assert.That(pager.SpeakerPages, Is.True);
            Assert.That(pager.PageCount, Is.EqualTo(3));
            string[] pages = { longFirst, tail, shortLine };
            string[] drawn = { longFirstShown, tail, shortShown };
            string[] speakers = { speaker, null, speaker };
            var read = new System.Text.StringBuilder();
            for (int i = 0; i < pages.Length; i++)
            {
                Assert.That(pager.PageIndex, Is.EqualTo(i));
                Assert.That(pager.CurrentPage, Is.EqualTo(pages[i]));
                Assert.That(pager.PageText.text, Is.EqualTo(drawn[i]));
                Assert.That(pager.CurrentSpeaker, Is.EqualTo(speakers[i]));
                Assert.That(Height(width, pager.CurrentPage), Is.LessThanOrEqualTo(box + 0.5f), "Page " + i + " fits.");
                Assert.That(Height(width, pager.PageText.text), Is.LessThanOrEqualTo(box + 0.5f));
                read.Append(pager.CurrentPage);
                if (pager.HasMorePages)
                    pager.NextButton.onClick.Invoke();
            }
            Assert.That(pager.PageText.text, Does.Not.Contain(speaker), "The short line is drawn without the name.");
            Assert.That(pager.IsReading, Is.False);
            Assert.That(Squash(read.ToString()), Is.EqualTo(Squash(scene)), "Every word is read once, in order.");
        }
    }
}
