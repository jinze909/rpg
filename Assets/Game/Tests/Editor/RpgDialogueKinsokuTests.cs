using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgDialogueKinsokuTests
    {
        [Test]
        public void ChineseLineWrapKinsokuKeepsClosingPunctuationOffLineStartAndOpeningOffLineEnd()
        {
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("Chinese kinsoku wrap fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                RpgDialogueLog.Clear();
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(120f, 160f);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = "甲";
                var pager = RpgDialoguePager.Attach(text);
                var generator = new TextGenerator();
                const string noStart = "，。！？、；：）】》〉」』〕］｝”’…—";
                const string noEnd = "（【《〈「『〔［｛“‘";

                TextGenerationSettings Settings(float width, float height)
                {
                    var settings = pager.PageText.GetGenerationSettings(new Vector2(width, height));
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = 17;
                    settings.scaleFactor = 1f;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    return settings;
                }

                bool HasWrapViolation(string value, float width, float height)
                {
                    var settings = Settings(width, height);
                    generator.Populate(value, settings);
                    var lines = generator.lines;
                    for (int i = 1; i < lines.Count; i++)
                    {
                        int start = lines[i].startCharIdx;
                        int prev = lines[i - 1].startCharIdx;
                        if (start <= prev || start >= value.Length)
                            continue;
                        if (value[start - 1] == '\n' || value[start - 1] == '\r')
                            continue;
                        if (noStart.IndexOf(value[start]) >= 0 || noEnd.IndexOf(value[start - 1]) >= 0)
                            return true;
                    }
                    return false;
                }

                float oneLine = generator.GetPreferredHeight("甲", Settings(240f, 240f));
                const string closingScene = "甲乙丙丁，戊己庚辛。";
                const string openingScene = "甲乙丙“丁戊己”庚辛（壬癸）";
                float closingWidth = 0f, openingWidth = 0f;
                for (float width = 48f; width <= 200f; width++)
                {
                    if (generator.GetPreferredHeight("甲乙丙", Settings(width, 240f)) > oneLine + 0.5f)
                        continue;
                    if (closingWidth == 0f && HasWrapViolation(closingScene, width, 240f))
                        closingWidth = width;
                    if (openingWidth == 0f && HasWrapViolation(openingScene, width, 240f))
                        openingWidth = width;
                }
                Assert.That(closingWidth, Is.GreaterThan(0f), "Find a width where raw UGUI puts closing punctuation at line start.");
                Assert.That(openingWidth, Is.GreaterThan(0f), "Find a width where raw UGUI puts opening punctuation at line end.");

                foreach (var pair in new[] { (closingScene, closingWidth), (openingScene, openingWidth) })
                {
                    const float tallBox = 240f;
                    text.rectTransform.sizeDelta = new Vector2(pair.Item2, tallBox);
                    text.text = pair.Item1;
                    pager.Sync();

                    Assert.That(pager.PageCount, Is.EqualTo(1));
                    Assert.That(pager.CurrentPage, Is.EqualTo(pair.Item1), "CurrentPage stays free of artificial wrap newlines.");
                    Assert.That(pager.PageText.text.Replace("\n", string.Empty), Is.EqualTo(pair.Item1),
                        "Every character survives in order.");
                    Assert.That(HasWrapViolation(pager.PageText.text, pair.Item2, tallBox), Is.False,
                        "Rendered text must not place Chinese closing punctuation at line start or opening punctuation at line end.");
                    Assert.That(generator.GetPreferredHeight(pager.PageText.text, Settings(pair.Item2, tallBox)),
                        Is.LessThanOrEqualTo(tallBox + 0.5f));
                }
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                RpgDialogueLog.Clear();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WrapChineseKinsokuLeavesEnglishAndTinyBoxSafe()
        {
            var root = new GameObject("Kinsoku edge cases", typeof(RectTransform), typeof(Canvas));
            try
            {
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                var generator = new TextGenerator();
                var settings = text.GetGenerationSettings(new Vector2(80f, 120f));
                settings.resizeTextForBestFit = false;
                settings.scaleFactor = 1f;
                settings.verticalOverflow = VerticalWrapMode.Overflow;

                const string english = "Han Qiao checks the ledger, then closes it.";
                Assert.That(RpgDialoguePager.WrapChineseKinsoku(english, generator, settings), Is.SameAs(english));
                Assert.That(RpgDialoguePager.WrapChineseKinsoku(string.Empty, generator, settings), Is.EqualTo(string.Empty));

                var tinySettings = text.GetGenerationSettings(new Vector2(12f, 120f));
                tinySettings.resizeTextForBestFit = false;
                tinySettings.scaleFactor = 1f;
                tinySettings.verticalOverflow = VerticalWrapMode.Overflow;
                const string dense = "甲乙，。！？“（丙丁）”";
                string wrapped = RpgDialoguePager.WrapChineseKinsoku(dense, generator, tinySettings);
                Assert.That(wrapped.Replace("\n", string.Empty), Is.EqualTo(dense));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PagerRewrapsOnCanvasResizeWhenTheSamePageStillFits()
        {
            var root = new GameObject("Page resize fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                Canvas canvas = root.GetComponent<Canvas>();
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                const string body = "甲乙丙丁，戊己庚辛。甲乙丙丁，戊己庚辛。";
                const float height = 240f;
                text.text = body;
                text.rectTransform.sizeDelta = new Vector2(120f, height);
                var pager = RpgDialoguePager.Attach(text);
                var generator = new TextGenerator();
                bool foundDifferentWrap = false;
                for (float scale = 0.55f; scale <= 1.45f && !foundDifferentWrap; scale += 0.1f)
                {
                    for (int width = 65; width <= 155; width++)
                    {
                        // Reproduce a resize without changing the dialogue
                        // content or its box in reference canvas units.
                        canvas.scaleFactor = 1f;
                        text.rectTransform.sizeDelta = new Vector2(width, height);
                        Canvas.ForceUpdateCanvases();
                        pager.RevealPage();
                        string before = pager.PageText.text;
                        canvas.scaleFactor = scale;
                        Canvas.ForceUpdateCanvases();
                        var actual = pager.PageText.GetGenerationSettings(pager.PageText.rectTransform.rect.size);
                        actual.verticalOverflow = VerticalWrapMode.Overflow;
                        actual.resizeTextForBestFit = false;
                        string expected = RpgDialoguePager.WrapChineseKinsoku(body, generator, actual);
                        if (expected == before)
                            continue;
                        generator.Populate(before, actual);
                        bool badBefore = false;
                        for (int n = 1; n < generator.lineCount; n++)
                        {
                            int start = generator.lines[n].startCharIdx;
                            if (start > 0 && start < before.Length && "，。".IndexOf(before[start]) >= 0)
                                badBefore = true;
                        }
                        if (!badBefore)
                            continue;
                        pager.RevealPage();
                        Assert.That(pager.CurrentPage, Is.EqualTo(body));
                        Assert.That(pager.PageCount, Is.EqualTo(1));
                        Assert.That(pager.PageText.text, Is.EqualTo(expected));
                        Assert.That(pager.PageText.text.Replace("\n", ""), Is.EqualTo(body));
                        Assert.That(pager.PageText.preferredHeight,
                            Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 0.5f));
                        generator.Populate(pager.PageText.text, actual);
                        for (int n = 1; n < generator.lineCount; n++)
                        {
                            int start = generator.lines[n].startCharIdx;
                            if (start > 0 && start < expected.Length)
                                Assert.That("，。".IndexOf(expected[start]), Is.LessThan(0));
                        }
                        foundDifferentWrap = true;
                        break;
                    }
                }
                Assert.That(foundDifferentWrap, Is.True, "Exercise an actual comma-at-start reproduction.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HangingMovesOnlyClosingMarksAndKeepsEveryLine()
        {
            var root = new GameObject("Hanging punctuation fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                var generator = new TextGenerator();
                const string closing = "，。！？、；：）】》〉」』〕］｝”’…—";

                TextGenerationSettings Settings(float width, HorizontalWrapMode wrap)
                {
                    var settings = text.GetGenerationSettings(new Vector2(width, 240f));
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = 17;
                    settings.scaleFactor = 1f;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    settings.horizontalOverflow = wrap;
                    return settings;
                }

                bool OpensALineWithClosing(string value, TextGenerationSettings settings)
                {
                    generator.Populate(value, settings);
                    for (int i = 1; i < generator.lineCount; i++)
                    {
                        int start = generator.lines[i].startCharIdx;
                        if (start <= 0 || start >= value.Length || value[start - 1] == '\n')
                            continue;
                        if (closing.IndexOf(value[start]) >= 0)
                            return true;
                    }
                    return false;
                }

                const string scene = "甲乙丙丁，戊己庚辛。甲乙丙丁，戊己庚辛。";
                float width = 0f;
                for (float w = 48f; w <= 200f && width == 0f; w++)
                    if (OpensALineWithClosing(scene, Settings(w, HorizontalWrapMode.Wrap)))
                        width = w;
                Assert.That(width, Is.GreaterThan(0f), "Find a width where raw UGUI opens a line with a closing mark.");

                generator.Populate(scene, Settings(width, HorizontalWrapMode.Wrap));
                int wrappedLines = generator.lineCount;
                string hung = RpgDialoguePager.HangChineseClosingPunctuation(scene, generator,
                    Settings(width, HorizontalWrapMode.Wrap));
                Assert.That(hung, Is.Not.Null);
                Assert.That(hung.Replace("\n", string.Empty), Is.EqualTo(scene), "Every character survives in order.");
                var flat = Settings(width, HorizontalWrapMode.Overflow);
                generator.Populate(hung, flat);
                Assert.That(generator.lineCount, Is.LessThanOrEqualTo(wrappedLines), "Hanging never adds a line.");
                Assert.That(OpensALineWithClosing(hung, flat), Is.False, hung);
                Assert.That(generator.GetPreferredWidth(hung, flat),
                    Is.LessThanOrEqualTo(width + RpgDialoguePager.MaxHangingPunctuation * 17f + 0.5f),
                    "Only the hung marks reach past the box.");

                Assert.That(RpgDialoguePager.HangChineseClosingPunctuation(
                    "Han Qiao checks the ledger, then closes it.", generator, Settings(80f, HorizontalWrapMode.Wrap)),
                    Is.Null, "English has nothing to hang.");
                Assert.That(RpgDialoguePager.HangChineseClosingPunctuation(
                    scene, generator, Settings(1000f, HorizontalWrapMode.Wrap)), Is.Null, "One line has nothing to hang.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AnOpeningMarkAtALineEndDoesNotStopTheCommasHanging()
        {
            var root = new GameObject("Hanging beside an opening mark", typeof(RectTransform), typeof(Canvas));
            try
            {
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                var generator = new TextGenerator();
                const string closing = "，。！？、；：）】》〉」』〕］｝”’…—";
                const string opening = "（【《〈「『〔［｛“‘";
                const string scene = "甲乙丙丁，戊己庚“辛壬癸”，甲乙丙丁，戊己“庚辛”。甲乙丙“丁戊”，己庚辛，壬癸。甲乙“丙丁”，戊己。";

                TextGenerationSettings Settings(float width, HorizontalWrapMode wrap)
                {
                    var settings = text.GetGenerationSettings(new Vector2(width, 240f));
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = 17;
                    settings.scaleFactor = 1f;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    settings.horizontalOverflow = wrap;
                    return settings;
                }

                (bool closingStart, bool openingEnd) Violations(string value, TextGenerationSettings settings)
                {
                    generator.Populate(value, settings);
                    bool c = false, o = false;
                    for (int i = 1; i < generator.lineCount; i++)
                    {
                        int start = generator.lines[i].startCharIdx;
                        if (start <= 0 || start >= value.Length || value[start - 1] == '\n')
                            continue;
                        c |= closing.IndexOf(value[start]) >= 0;
                        o |= opening.IndexOf(value[start - 1]) >= 0;
                    }
                    return (c, o);
                }

                float width = 0f;
                for (float w = 48f; w <= 300f && width == 0f; w++)
                {
                    var found = Violations(scene, Settings(w, HorizontalWrapMode.Wrap));
                    if (found.closingStart && found.openingEnd)
                        width = w;
                }
                Assert.That(width, Is.GreaterThan(0f), "Find a width with a comma opening one line and a quote ending another.");

                string hung = RpgDialoguePager.HangChineseClosingPunctuation(scene, generator,
                    Settings(width, HorizontalWrapMode.Wrap));
                Assert.That(hung, Is.Not.Null, "The commas still hang.");
                Assert.That(hung.Replace("\n", string.Empty), Is.EqualTo(scene));
                Assert.That(Violations(hung, Settings(width, HorizontalWrapMode.Overflow)).closingStart, Is.False, hung);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AnOpeningMarkAtALineEndMovesDownWhenTheNextLineHasRoom()
        {
            var root = new GameObject("Opening mark fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                var generator = new TextGenerator();
                const string opening = "（【《〈「『〔［｛“‘";
                // The quoted words make a short last line, so it has room.
                const string scene = "甲乙丙丁戊己庚辛壬癸甲乙丙丁“戊己”。";

                TextGenerationSettings Settings(float width, HorizontalWrapMode wrap)
                {
                    var settings = text.GetGenerationSettings(new Vector2(width, 240f));
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = 17;
                    settings.scaleFactor = 1f;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    settings.horizontalOverflow = wrap;
                    return settings;
                }

                bool EndsALineWithOpening(string value, TextGenerationSettings settings)
                {
                    generator.Populate(value, settings);
                    for (int i = 1; i < generator.lineCount; i++)
                    {
                        int start = generator.lines[i].startCharIdx;
                        if (start <= 0 || start >= value.Length || value[start - 1] == '\n')
                            continue;
                        if (opening.IndexOf(value[start - 1]) >= 0)
                            return true;
                    }
                    for (int i = 0; i < value.Length - 1; i++)
                        if (value[i + 1] == '\n' && opening.IndexOf(value[i]) >= 0)
                            return true;
                    return false;
                }

                // Wide enough that the line after the quote ("戊己”。") is short;
                // narrower boxes split it again and leave the quote no room.
                float width = 0f;
                for (float w = 170f; w <= 400f && width == 0f; w++)
                    if (EndsALineWithOpening(scene, Settings(w, HorizontalWrapMode.Wrap)))
                        width = w;
                Assert.That(width, Is.GreaterThan(0f), "Find a width where raw UGUI ends a line with an opening quote.");
                generator.Populate(scene, Settings(width, HorizontalWrapMode.Wrap));
                int wrappedLines = generator.lineCount;

                string moved = RpgDialoguePager.HangChineseClosingPunctuation(scene, generator,
                    Settings(width, HorizontalWrapMode.Wrap));
                Assert.That(moved, Is.Not.Null, "The quote moves down to the short line.");
                Assert.That(moved.Replace("\n", string.Empty), Is.EqualTo(scene));
                var flat = Settings(width, HorizontalWrapMode.Overflow);
                Assert.That(EndsALineWithOpening(moved, flat), Is.False, moved);
                generator.Populate(moved, flat);
                Assert.That(generator.lineCount, Is.LessThanOrEqualTo(wrappedLines));
                Assert.That(generator.GetPreferredWidth(moved, flat),
                    Is.LessThanOrEqualTo(width + RpgDialoguePager.MaxHangingPunctuation * 17f + 0.5f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // A page cut to the reference layout has no spare line, so at another
        // canvas scale the comma cannot take a character down with it. The
        // page hangs it at the end of the line above instead, and wraps
        // normally again once the scale no longer needs it.
        [Test]
        public void AFullPageHangsTheCommaInsteadOfOpeningALineWithIt()
        {
            var root = new GameObject("Full page hanging fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                Canvas canvas = root.GetComponent<Canvas>();
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                const string body = "甲乙丙丁戊己，庚辛壬癸。甲乙丙丁戊己，庚辛壬癸。甲乙丙丁戊己，庚辛壬癸。";
                text.text = body;
                text.rectTransform.sizeDelta = new Vector2(200f, 400f);
                var pager = RpgDialoguePager.Attach(text);
                var generator = new TextGenerator();
                const string closing = "，。";
                bool exercised = false;
                for (float scale = 0.5f; scale <= 1.6f && !exercised; scale += 0.05f)
                {
                    for (int width = 130; width <= 300 && !exercised; width++)
                    {
                        canvas.scaleFactor = 1f;
                        var reference = pager.PageText.GetGenerationSettings(new Vector2(width, 400f));
                        reference.resizeTextForBestFit = false;
                        reference.scaleFactor = 1f;
                        reference.verticalOverflow = VerticalWrapMode.Overflow;
                        reference.horizontalOverflow = HorizontalWrapMode.Wrap;
                        string wrapped = RpgDialoguePager.WrapChineseKinsoku(body, generator, reference);
                        float full = generator.GetPreferredHeight(wrapped, reference);
                        text.rectTransform.sizeDelta = new Vector2(width, full + 0.25f);
                        Canvas.ForceUpdateCanvases();
                        pager.RevealPage();
                        if (pager.PageCount != 1)
                            continue;
                        canvas.scaleFactor = scale;
                        Canvas.ForceUpdateCanvases();
                        pager.RevealPage();
                        if (pager.PageText.horizontalOverflow != HorizontalWrapMode.Overflow)
                            continue;

                        exercised = true;
                        string drawn = pager.PageText.text;
                        Assert.That(pager.CurrentPage, Is.EqualTo(body));
                        Assert.That(pager.PageCount, Is.EqualTo(1));
                        Assert.That(drawn.Replace("\n", string.Empty), Is.EqualTo(body));
                        Vector2 box = pager.PageText.rectTransform.rect.size;
                        var actual = pager.PageText.GetGenerationSettings(box);
                        actual.resizeTextForBestFit = false;
                        actual.verticalOverflow = VerticalWrapMode.Overflow;
                        generator.Populate(drawn, actual);
                        for (int n = 1; n < generator.lineCount; n++)
                        {
                            int start = generator.lines[n].startCharIdx;
                            if (start <= 0 || start >= drawn.Length)
                                continue;
                            Assert.That(closing.IndexOf(drawn[start]), Is.LessThan(0),
                                $"At scale {scale}, width {width}, line {n} opens with '{drawn[start]}': {drawn}");
                        }
                        Assert.That(generator.GetPreferredHeight(drawn, actual) / actual.scaleFactor,
                            Is.LessThanOrEqualTo(box.y + 0.5f), "The page keeps its lines.");
                        Assert.That(generator.GetPreferredWidth(drawn, actual) / actual.scaleFactor,
                            Is.LessThanOrEqualTo(box.x + RpgDialoguePager.MaxHangingPunctuation * 17f + 0.5f),
                            "Only the hung marks reach past the box.");

                        canvas.scaleFactor = 1f;
                        Canvas.ForceUpdateCanvases();
                        pager.RevealPage();
                        Assert.That(pager.PageText.horizontalOverflow, Is.EqualTo(HorizontalWrapMode.Wrap),
                            "Back at the reference scale the page wraps as authored.");
                        Assert.That(pager.PageText.text, Is.EqualTo(wrapped));
                    }
                }
                Assert.That(exercised, Is.True, "Exercise a full page that would open a line with a comma.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // The ST-03 word card from Zhongling showed "，" at the start of its
        // second line at 960x540: the card had wrapped at one canvas scale
        // and was drawn at another. Whatever scale the canvas settles at,
        // the drawn body keeps closing punctuation off a line start.
        [Test]
        public void StoryCardBodyRewrapsWhenTheCanvasScaleChanges()
        {
            string language = RpgUiLocalization.Language;
            var root = new GameObject("Story card scale fixture");
            RpgStoryChoiceCardView card = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                card = new RpgStoryChoiceCardView(root.transform, ReturnZhonglingBathhouseDetour.HeadingKey,
                    ReturnZhonglingBathhouseDetour.BodyKey,
                    (ReturnZhonglingBathhouseDetour.GoKey, () => { }),
                    (ReturnZhonglingBathhouseDetour.SkipKey, () => { }));
                card.LayoutForViewportAspect(16f / 9f);
                Canvas canvas = card.Canvas;
                Assert.That(canvas.isRootCanvas, Is.True);
                Text body = card.Body;
                const string closing = "，。！？、；：）」』”’…";
                for (float scale = 0.35f; scale <= 1.6f; scale += 0.05f)
                {
                    canvas.scaleFactor = scale;
                    Canvas.ForceUpdateCanvases();
                    Canvas.ForceUpdateCanvases();
                    var generator = new TextGenerator();
                    generator.Populate(body.text, body.GetGenerationSettings(body.rectTransform.rect.size));
                    Assert.That(generator.lineCount, Is.GreaterThan(1), "The body wraps at scale " + scale);
                    for (int i = 1; i < generator.lineCount; i++)
                    {
                        int start = generator.lines[i].startCharIdx;
                        if (start <= 0 || start >= body.text.Length || body.text[start - 1] == '\n')
                            continue;
                        Assert.That(closing.IndexOf(body.text[start]), Is.LessThan(0),
                            $"At scale {scale} line {i} starts with '{body.text[start]}': {body.text}");
                    }
                }
            }
            finally
            {
                card?.Dispose();
                Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }
    }
}
