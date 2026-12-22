using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Plain story and HUD labels (not the paged dialogue or the choice
    /// card) wrapped Chinese with UGUI alone, so about one wrapped line in
    /// seven opened with "，" or "。". The shared label now draws its copy
    /// with the pager's rules and leaves <see cref="Text.text"/> as written.
    /// </summary>
    public sealed class RpgCjkTextTests
    {
        private const string Closing = "，。！？、；：）】》〉」』〕］｝”’…—";
        private const string Scene = "甲乙丙丁，戊己庚辛。甲乙丙丁，戊己庚辛。甲乙丙丁，戊己庚辛。";

        private static bool OpensALineWithClosing(string value, TextGenerator generator)
        {
            for (int i = 1; i < generator.lineCount; i++)
            {
                int start = generator.lines[i].startCharIdx;
                if (start <= 0 || start >= value.Length || value[start - 1] == '\n')
                    continue;
                if (Closing.IndexOf(value[start]) >= 0)
                    return true;
            }
            return false;
        }

        private static Text Label(GameObject root, int fontSize)
        {
            Text label = RpgUiTheme.CreateLabel(root.transform, fontSize, Vector2.zero, new Vector2(200f, 240f));
            label.resizeTextForBestFit = false;
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        private static float WidthThatOpensALineWithAComma(Text label, string value, float height)
        {
            var generator = new TextGenerator();
            for (float width = 60f; width <= 260f; width++)
            {
                var settings = label.GetGenerationSettings(new Vector2(width, height));
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                generator.Populate(value, settings);
                if (OpensALineWithClosing(value, generator))
                    return width;
            }
            return 0f;
        }

        [Test]
        public void SharedLabelDrawsChineseWithoutAClosingMarkAtALineStart()
        {
            var root = new GameObject("CJK label fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                Text label = Label(root, 17);
                Assert.That(label, Is.InstanceOf<RpgCjkText>(), "RpgUiTheme labels draw with the line-break rules.");
                float width = WidthThatOpensALineWithAComma(label, Scene, 240f);
                Assert.That(width, Is.GreaterThan(0f), "Find a width where plain UGUI opens a line with a closing mark.");

                label.rectTransform.sizeDelta = new Vector2(width, 240f);
                label.text = Scene;
                Canvas.ForceUpdateCanvases();

                Assert.That(label.text, Is.EqualTo(Scene), "The label keeps its copy as written.");
                string drawn = ((RpgCjkText)label).DrawnText;
                Assert.That(drawn, Is.Not.EqualTo(Scene));
                Assert.That(drawn.Replace("\n", string.Empty), Is.EqualTo(Scene), "Every character is drawn, in order.");
                Assert.That(label.cachedTextGenerator.characterCountVisible, Is.GreaterThan(0), "The label drew.");
                Assert.That(OpensALineWithClosing(drawn, label.cachedTextGenerator), Is.False, drawn);
                Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(240f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AFullLabelHangsTheMarkRatherThanLoseALine()
        {
            var root = new GameObject("Full CJK label fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                Text label = Label(root, 17);
                label.verticalOverflow = VerticalWrapMode.Truncate;
                float width = WidthThatOpensALineWithAComma(label, Scene, 240f);
                Assert.That(width, Is.GreaterThan(0f));
                var generator = new TextGenerator();
                var plain = label.GetGenerationSettings(new Vector2(width, 240f));
                plain.verticalOverflow = VerticalWrapMode.Overflow;
                float full = generator.GetPreferredHeight(Scene, plain);
                int plainLines = generator.lineCount;

                // Exactly as tall as the lines UGUI makes: no room to carry a
                // character down with the comma.
                label.rectTransform.sizeDelta = new Vector2(width, full);
                label.text = Scene;
                Canvas.ForceUpdateCanvases();

                string drawn = ((RpgCjkText)label).DrawnText;
                Assert.That(drawn.Replace("\n", string.Empty), Is.EqualTo(Scene), "Nothing is truncated away.");
                Assert.That(label.cachedTextGenerator.lineCount, Is.LessThanOrEqualTo(plainLines));
                Assert.That(OpensALineWithClosing(drawn, label.cachedTextGenerator), Is.False, drawn);
                Assert.That(label.cachedTextGenerator.characterCountVisible,
                    Is.GreaterThanOrEqualTo(Scene.Length), "Every character is drawn inside the box.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EnglishAndPlainCopyDrawUnchanged()
        {
            var root = new GameObject("Plain label fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                Text label = Label(root, 17);
                label.rectTransform.sizeDelta = new Vector2(90f, 240f);
                const string english = "Han Qiao checks the ledger, then closes it.";
                label.text = english;
                Canvas.ForceUpdateCanvases();
                Assert.That(((RpgCjkText)label).DrawnText, Is.SameAs(english));

                const string noPunctuation = "甲乙丙丁戊己庚辛壬癸甲乙丙丁戊己庚辛壬癸";
                label.text = noPunctuation;
                Canvas.ForceUpdateCanvases();
                Assert.That(((RpgCjkText)label).DrawnText, Is.SameAs(noPunctuation));

                label.supportRichText = true;
                const string rich = "<color=#ff0000>甲乙丙丁，戊己庚辛。</color>甲乙丙丁，戊己庚辛。";
                label.text = rich;
                Canvas.ForceUpdateCanvases();
                Assert.That(((RpgCjkText)label).DrawnText, Is.SameAs(rich), "Rich text is left to UGUI.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
