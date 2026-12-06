using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class SoundwellDialoguePagerTests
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
            bool had = PlayerPrefs.HasKey(SoundwellTextSpeed.PreferenceKey);
            int saved = PlayerPrefs.GetInt(SoundwellTextSpeed.PreferenceKey, 1);
            try
            {
                SoundwellTextSpeed.Set(SoundwellTextSpeedLevel.Normal);
                Assert.That(SoundwellTextSpeed.Scale(40f), Is.EqualTo(40f));
                Assert.That(SoundwellTextSpeed.Caption(true), Is.EqualTo("文字速度：中"));
                Assert.That(SoundwellTextSpeed.Cycle(), Is.EqualTo(SoundwellTextSpeedLevel.Fast));
                Assert.That(SoundwellTextSpeed.Scale(40f), Is.EqualTo(80f));
                Assert.That(SoundwellTextSpeed.Cycle(), Is.EqualTo(SoundwellTextSpeedLevel.Instant));
                Assert.That(SoundwellTextSpeed.Scale(40f), Is.Zero);
                Assert.That(SoundwellTextSpeed.Caption(false), Is.EqualTo("Text speed: instant"));
                Assert.That(SoundwellTextSpeed.Cycle(), Is.EqualTo(SoundwellTextSpeedLevel.Slow),
                    "Instant wraps round to slow.");
                Assert.That(SoundwellTextSpeed.Scale(40f), Is.EqualTo(24f).Within(0.001f));
                Assert.That(SoundwellTextSpeed.Scale(0f), Is.Zero, "A base speed of zero stays instant.");
                PlayerPrefs.SetInt(SoundwellTextSpeed.PreferenceKey, 99);
                Assert.That(SoundwellTextSpeed.Current, Is.EqualTo(SoundwellTextSpeedLevel.Normal),
                    "A corrupt preference reads as normal.");

                // Instant: a new page is fully shown the moment it opens.
                SoundwellTextSpeed.Set(SoundwellTextSpeedLevel.Instant);
                var root = new GameObject("pager text speed test", typeof(RectTransform), typeof(Canvas));
                try
                {
                    var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                        .GetComponent<Text>();
                    text.transform.SetParent(root.transform, false);
                    text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                    text.font = SoundwellUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                    text.fontSize = 17;
                    text.text = LongScene;
                    SoundwellDialoguePager pager = SoundwellDialoguePager.Attach(text);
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
                if (had) PlayerPrefs.SetInt(SoundwellTextSpeed.PreferenceKey, saved);
                else PlayerPrefs.DeleteKey(SoundwellTextSpeed.PreferenceKey);
            }
        }

        [Test]
        public void ReflowKeepsTheReadersPassageAcrossBothWindowSizes()
        {
            float speed = SoundwellDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager resize test", typeof(RectTransform), typeof(Canvas));
            try
            {
                SoundwellDialoguePager.CharactersPerSecond = 0f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                text.font = SoundwellUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = LongScene;
                var pager = SoundwellDialoguePager.Attach(text);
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
                SoundwellDialoguePager.CharactersPerSecond = speed;
                SoundwellDialogueLog.Clear();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EveryPageReadIsKeptForThePauseMenuDialogueLog()
        {
            float speed = SoundwellDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager log test", typeof(RectTransform), typeof(Canvas));
            try
            {
                SoundwellDialoguePager.CharactersPerSecond = 0f;
                SoundwellDialogueLog.Clear();
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                text.font = SoundwellUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = LongScene;
                SoundwellDialoguePager pager = SoundwellDialoguePager.Attach(text);
                Assert.That(pager.HasMorePages, Is.True);
                Assert.That(SoundwellDialogueLog.Entries.Count, Is.EqualTo(1), "The first page is in the log.");
                pager.Sync();
                Assert.That(SoundwellDialogueLog.Entries.Count, Is.EqualTo(1), "Re-showing a page is not a new line.");
                int pages = 1;
                while (pager.HasMorePages)
                {
                    pager.NextButton.onClick.Invoke();
                    pages++;
                }
                Assert.That(SoundwellDialogueLog.Entries.Count, Is.EqualTo(pages), "Every page read is kept, in order.");
                Assert.That(LongScene, Does.Contain(SoundwellDialogueLog.Entries[0].Text.Substring(0, 8)));

                SoundwellDialogueLog.Clear();
                for (int i = 0; i < SoundwellDialogueLog.Capacity + 5; i++)
                    SoundwellDialogueLog.Record(i % 2 == 0 ? "Han Qiao" : string.Empty, "Line " + i);
                Assert.That(SoundwellDialogueLog.Entries.Count, Is.EqualTo(SoundwellDialogueLog.Capacity));
                Assert.That(SoundwellDialogueLog.Entries[SoundwellDialogueLog.Capacity - 1].Text,
                    Is.EqualTo("Line " + (SoundwellDialogueLog.Capacity + 4)), "The newest line is last.");
                SoundwellDialogueLog.Record("x", "   ");
                Assert.That(SoundwellDialogueLog.Entries.Count, Is.EqualTo(SoundwellDialogueLog.Capacity),
                    "Blank lines are not kept.");
            }
            finally
            {
                SoundwellDialoguePager.CharactersPerSecond = speed;
                SoundwellDialogueLog.Clear();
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
            var pauseType = typeof(SoundwellDialogueLog).Assembly.GetType(
                "Rpg.Soundwell.RpgStoryPauseView", throwOnError: true);
            var root = new GameObject("story pause language test");
            string previous = SoundwellUiLocalization.Language;
            System.IDisposable view = null;
            int resumed = 0;
            int exited = 0;
            try
            {
                SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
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
                             Find("Story pause text speed"), Find("Story pause dialogue log"),
                             Find("Story pause return") })
                {
                    var rect = (RectTransform)button.transform;
                    Assert.That(Mathf.Abs(rect.anchoredPosition.y) + rect.sizeDelta.y / 2f,
                        Is.LessThanOrEqualTo(((RectTransform)rect.parent).sizeDelta.y / 2f));
                }
                language.onClick.Invoke();
                Assert.That(SoundwellUiLocalization.Language, Is.EqualTo(SoundwellUiLocalization.English),
                    "The opening input must not activate a newly opened modal.");
                SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                pauseType.GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(view, null);
                Assert.That(label.text, Is.EqualTo("语言：简体中文"));
                Assert.That(resumed, Is.Zero);
                Assert.That(exited, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                SoundwellUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DialogueLogNeverDropsTextWhenARecordDoesNotFitThePage()
        {
            // This assembly accesses the runtime's internal pause view without
            // making its test seam a public game API.
            var pauseType = typeof(SoundwellDialogueLog).Assembly.GetType(
                "Rpg.Soundwell.RpgStoryPauseView", throwOnError: true);
            var paginate = pauseType.GetMethod(
                "PaginateDialogueLog", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(paginate, Is.Not.Null);
            System.Collections.Generic.List<string> Pages(
                SoundwellDialogueLog.Entry[] input, System.Func<string, bool> fits) =>
                (System.Collections.Generic.List<string>)paginate.Invoke(null, new object[] { input, fits });

            const string spoken = "矿道里的回声不会断。矿工把信交给了守夜人。";
            var pages = Pages(
                new[] { new SoundwellDialogueLog.Entry(string.Empty, spoken) },
                candidate => candidate.Length <= 9);
            Assert.That(pages.Count, Is.GreaterThan(1));
            foreach (string page in pages)
                Assert.That(page.Length, Is.LessThanOrEqualTo(9));
            Assert.That(string.Concat(pages), Is.EqualTo(spoken));
            var shortEntries = new[]
            {
                new SoundwellDialogueLog.Entry(string.Empty, "older"),
                new SoundwellDialogueLog.Entry(string.Empty, "middle"),
                new SoundwellDialogueLog.Entry(string.Empty, "newer")
            };
            Assert.That(Pages(shortEntries, text => text.Length <= 13),
                Is.EqualTo(new[] { "older\n\nmiddle", "newer" }));
        }

        [Test]
        public void ChoicesWaitForTheLastPage()
        {
            float speed = SoundwellDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager choice test", typeof(RectTransform), typeof(Canvas));
            try
            {
                SoundwellDialoguePager.CharactersPerSecond = 0f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                text.font = SoundwellUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = LongScene;
                Button choice = SoundwellUiTheme.CreateButton(root.transform, "choice", Vector2.zero,
                    new Vector2(200f, 40f), 15, out _);

                SoundwellDialoguePager pager = SoundwellDialoguePager.Attach(text);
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
                SoundwellDialoguePager.CharactersPerSecond = speed;
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LongTextIsReadAPageAtATimeAtFullSize()
        {
            float speed = SoundwellDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager test", typeof(RectTransform), typeof(Canvas));
            try
            {
                SoundwellDialoguePager.CharactersPerSecond = 0f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                text.font = SoundwellUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.resizeTextForBestFit = false;
                text.text = LongScene;

                SoundwellDialoguePager pager = SoundwellDialoguePager.Attach(text);
                Assert.That(SoundwellDialoguePager.Attach(text), Is.SameAs(pager), "Attach is idempotent.");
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
                SoundwellDialoguePager.CharactersPerSecond = speed;
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TheNameplateNamesOnlyTheSceneCastWhenTheyOpenAPageSpeaking()
        {
            var cast = new System.Collections.Generic.HashSet<string> { "Han Qiao", "韩峤" };
            Assert.That(SoundwellDialoguePager.SpeakerOf("Han Qiao: 'Qi Que's ship loan comes due.'", cast),
                Is.EqualTo("Han Qiao"));
            Assert.That(SoundwellDialoguePager.SpeakerOf("韩峤：“失踪归还的申请可以先递。”", cast), Is.EqualTo("韩峤"));
            Assert.That(SoundwellDialoguePager.SpeakerOf("韩峤拨了拨算盘：“第一条船我能作保，", cast), Is.Null,
                "Narration before a quotation is not a speaker.");
            Assert.That(SoundwellDialoguePager.SpeakerOf("He slides over a ransom warrant from Mirror Bay: Rus is", cast),
                Is.Null);
            Assert.That(SoundwellDialoguePager.SpeakerOf("Lu Jun: 'Fly the flag.'", cast), Is.Null,
                "Only the scene's cast is named.");
            Assert.That(SoundwellDialoguePager.SpeakerOf("Han Qiao: 'x'", null), Is.Null);
            var possessive = new[] { "Lu Jun's contact", "Miner's daughter" };
            Assert.That(SoundwellDialoguePager.SpeakerOf("Lu Jun's contact: \"Bring people back.\"", possessive),
                Is.EqualTo("Lu Jun's contact"), "A possessive in the cast list is a name.");
            Assert.That(SoundwellDialoguePager.SpeakerOf("Miner's daughter: \"You're the one?\"", possessive),
                Is.EqualTo("Miner's daughter"));
            Assert.That(SoundwellDialoguePager.SpeakerOf("Han Qiao's: \"x\"", cast), Is.Null,
                "Only the scene's cast is named, apostrophe or not.");
        }

        [Test]
        public void TypingPausesAfterPunctuation()
        {
            Assert.That(SoundwellDialoguePager.TypedCount("abc", 2f), Is.EqualTo(2));
            // "a." types 2, then the sentence pause holds the next character.
            Assert.That(SoundwellDialoguePager.TypedCount("a. b", 3f), Is.EqualTo(2));
            Assert.That(SoundwellDialoguePager.TypedCount("a. b", 2f + SoundwellDialoguePager.SentencePause + 2f),
                Is.EqualTo(4));
            Assert.That(SoundwellDialoguePager.TypedCount("在，修着呢。", 100f), Is.EqualTo(6));
            Assert.That(SoundwellDialoguePager.SpeakerColor("韩峤"), Is.EqualTo(SoundwellDialoguePager.SpeakerColor("Han Qiao")),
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
                Color? english = SoundwellDialoguePager.SpeakerColor(names[0]);
                Assert.That(english.HasValue, Is.True, names[0] + " has a nameplate colour.");
                Assert.That(SoundwellDialoguePager.SpeakerColor(names[1]), Is.EqualTo(english),
                    names[0] + " keeps one colour in both languages.");
                float contrast = (Luminance(english.Value) + 0.05f) / (panel + 0.05f);
                Assert.That(contrast, Is.GreaterThanOrEqualTo(5f), names[0] + " reads on the dark panel.");
            }
            for (int a = 0; a < cast.Length; a++)
                for (int b = a + 1; b < cast.Length; b++)
                {
                    Color x = SoundwellDialoguePager.SpeakerColor(cast[a][0]).Value;
                    Color y = SoundwellDialoguePager.SpeakerColor(cast[b][0]).Value;
                    Assert.That(DeltaE76(x, y), Is.GreaterThanOrEqualTo(15f),
                        cast[a][0] + " and " + cast[b][0] + " need different nameplate colours.");
                }
            Assert.That(SoundwellDialoguePager.SpeakerColor("Miner"), Is.Null,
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
            float speed = SoundwellDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager typing test", typeof(RectTransform), typeof(Canvas));
            try
            {
                SoundwellDialoguePager.CharactersPerSecond = 40f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 200f);
                text.font = SoundwellUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = "Han Qiao works his abacus.";
                SoundwellDialoguePager pager = SoundwellDialoguePager.Attach(text);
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
                SoundwellDialoguePager.CharactersPerSecond = speed;
                Object.DestroyImmediate(root);
            }
        }
    }
}
