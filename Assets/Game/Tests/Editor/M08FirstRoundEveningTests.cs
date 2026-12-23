using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M08 四: "第一轮归来，在这里完成了。" Before the dawn
    /// notice, Shen Li spreads the next boat's plan, points out Olin's
    /// family, pushes the book across and says she's still going with you.
    /// That page comes first; "第二天一早" turns to the toll notice and the
    /// five blank lines.
    /// </summary>
    public sealed class M08FirstRoundEveningTests
    {
        [Test]
        public void TheEveningBeforeIsReadThenTheDawnNotice()
        {
            var root = new GameObject("M08 first round evening");
            var values = new Dictionary<string, int>();
            M08FirstWorldNoticeTests.SeedVerifiedM08Winch(values);
            Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (k, v) => values[k] = v;
            string previous = RpgUiLocalization.Language;
            M08FirstWorldNoticeHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new M08FirstWorldNoticeHost(root.transform, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.EveningPending, Is.True);
                Assert.That(view.Heading.text, Is.EqualTo("临潮 · 小院"));
                Assert.That(view.Evening.text, Does.StartWith("第一轮归来，在这里完成了。"));
                Assert.That(view.Evening.text, Does.Contain("欧林家人那一行").And.Contain("推到你面前"));
                Assert.That(view.Evening.text, Does.EndWith("沈砾：这一趟，我还跟你走。"));
                Assert.That(view.Evening.gameObject.activeSelf, Is.True);
                Assert.That(view.Notice.gameObject.activeSelf, Is.False);
                Assert.That(view.AcknowledgeButton.gameObject.activeSelf, Is.False);
                Assert.That(view.ReadOnButton.gameObject.activeSelf, Is.True);

                foreach (float aspect in new[] { 16f / 9f, 9f / 16f, 320f / 568f })
                {
                    view.LayoutForViewportAspect(aspect);
                    foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(language);
                        AssertFits(view.Evening, (RectTransform)view.ReadOnButton.transform, language + " " + aspect);
                    }
                }
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m08-first-round-evening-zh");
                Assert.That(M08FirstWorldNoticeFacts.TryRead(read, out bool before) && !before, Is.True,
                    "Reading the evening records nothing.");

                view.ReadOnButton.onClick.Invoke();
                Assert.That(view.EveningPending, Is.False);
                Assert.That(view.Heading.text, Is.EqualTo("临潮码头 · 清晨"));
                Assert.That(view.Evening.gameObject.activeSelf, Is.False);
                Assert.That(view.Notice.gameObject.activeSelf, Is.True);
                Assert.That(view.Notice.text, Does.Contain("回澜关加收通行税").And.Not.Contain("这一趟"));
                Assert.That(view.AcknowledgeButton.gameObject.activeSelf, Is.True);
                Assert.That(view.ReadOnButton.gameObject.activeSelf, Is.False);
                view.AcknowledgeButton.onClick.Invoke();
                Assert.That(host.NoticeRead, Is.True);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertFits(UnityEngine.UI.Text text, RectTransform button, string context)
        {
            Canvas.ForceUpdateCanvases();
            Rect bounds = text.rectTransform.rect;
            var settings = text.GetGenerationSettings(bounds.size);
            settings.resizeTextForBestFit = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.scaleFactor = 1f;
            float needed = new TextGenerator().GetPreferredHeight(text.text, settings);
            Assert.That(needed, Is.GreaterThan(0f).And.LessThanOrEqualTo(bounds.height + 1f), context);
            Assert.That(text.rectTransform.anchoredPosition.y + bounds.yMin,
                Is.GreaterThan(button.anchoredPosition.y + button.rect.yMax), "Read-on stays clear: " + context);
        }
    }
}
