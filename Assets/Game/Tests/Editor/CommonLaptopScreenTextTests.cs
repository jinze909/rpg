using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The evidence frames are taken at 960x540 and phone shapes, where the
    /// canvas draws at a whole scale. Common laptop screens (1366x768,
    /// 1536x864, 1600x900) draw it at 1.42x, 1.6x, 1.67x, where UGUI's own
    /// wrapping can put "，" at a line start (UI-KINSOKU-SCALE-001). A long
    /// Chinese story notice is checked at those scales and captured.
    /// </summary>
    public sealed class CommonLaptopScreenTextTests
    {
        private const string Closing = "，。！？、；：）】》〉」』〕］｝”’…—";
        private static readonly (int Width, int Height)[] Screens =
            { (1280, 720), (1366, 768), (1536, 864), (1600, 900) };

        [Test]
        public void TheM10NoticeKeepsClosingMarksOffLineStartsOnLaptopScreens()
        {
            string language = RpgUiLocalization.Language;
            var root = new GameObject("Laptop screen text fixture");
            M10WorldNoticeThreeView view = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    view?.Dispose();
                    view = new M10WorldNoticeThreeView(root.transform, () => true);
                    view.LayoutForViewportAspect(16f / 9f);
                    Canvas canvas = view.Notice.GetComponentInParent<Canvas>();
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    foreach (var (width, height) in Screens)
                    {
                        float scale = Mathf.Min(width / (float)RpgUiTheme.ReferenceWidth,
                            height / (float)RpgUiTheme.ReferenceHeight);
                        float previous = canvas.scaleFactor;
                        canvas.scaleFactor = scale;
                        Canvas.ForceUpdateCanvases();
                        foreach (RpgCjkText label in canvas.GetComponentsInChildren<RpgCjkText>())
                        {
                            if (string.IsNullOrEmpty(label.text))
                                continue;
                            string drawn = label.DrawnText;
                            Assert.That(drawn.Replace("\n", string.Empty),
                                Is.EqualTo(label.text.Replace("\n", string.Empty)), label.name);
                            TextGenerator lines = label.cachedTextGenerator;
                            for (int i = 1; i < lines.lineCount; i++)
                            {
                                int start = lines.lines[i].startCharIdx;
                                if (start <= 0 || start >= drawn.Length || drawn[start - 1] == '\n')
                                    continue;
                                Assert.That(Closing.IndexOf(drawn[start]), Is.LessThan(0),
                                    $"{suffix} {width}x{height} (scale {scale:0.###}) {label.name} line {i} " +
                                    $"opens with '{drawn[start]}': {drawn}");
                            }
                        }
                        canvas.scaleFactor = previous;
                        Canvas.ForceUpdateCanvases();
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            $"laptop-m10-notice-{suffix}-{width}x{height}", width, height);
                    }
                }
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }
    }
}
