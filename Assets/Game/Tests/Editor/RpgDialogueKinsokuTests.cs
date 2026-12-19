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

        // Scene panels draw their pages at the canvas's scale, so a page
        // broken for scale 1 could still start a line with "，" in any other
        // window size. Whatever scale the canvas is at, the drawn page keeps
        // closing punctuation off a line start.
        [Test]
        public void PagerPageRewrapsForTheScaleItIsDrawnAt()
        {
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("Pager scale fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                RpgDialogueLog.Clear();
                Canvas canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(842f, 400f);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 16;
                text.text = "甲";
                var pager = RpgDialoguePager.Attach(text);
                const string body = "钟岭捎来口信。贺荻的澡堂关了半年，有人一直拿她已故师傅的旧纸给她留字条：" +
                    "“第三声钟，再开一次门。”她已经收了三封，一封都没回。去钟岭，要陪她待上一两晚；" +
                    "不去，那些字条就一直没人回。";
                text.text = body;
                const string closing = "，。！？、；：）」』”’…";
                var generator = new TextGenerator();
                for (float scale = 0.35f; scale <= 1.6f; scale += 0.05f)
                {
                    canvas.scaleFactor = scale;
                    pager.Sync();
                    Text page = pager.PageText;
                    string drawn = page.text;
                    Assert.That(drawn.Replace("\n", string.Empty), Is.EqualTo(body), "Every character survives in order.");
                    generator.Populate(drawn, page.GetGenerationSettings(page.rectTransform.rect.size));
                    Assert.That(generator.lineCount, Is.GreaterThan(1), "The page wraps at scale " + scale);
                    for (int i = 1; i < generator.lineCount; i++)
                    {
                        int start = generator.lines[i].startCharIdx;
                        if (start <= 0 || start >= drawn.Length || drawn[start - 1] == '\n')
                            continue;
                        Assert.That(closing.IndexOf(drawn[start]), Is.LessThan(0),
                            $"At scale {scale} line {i} starts with '{drawn[start]}': {drawn}");
                    }
                }
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                RpgDialogueLog.Clear();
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
