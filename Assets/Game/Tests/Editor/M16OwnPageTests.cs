using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M15 ends on the last page of the roster: your own name, read out or
    /// closed. The M16 register shows that page as you left it, in the hand of
    /// whoever read the names.
    /// </summary>
    public sealed class M16OwnPageTests
    {
        private const string Prefix = "m16.epilogue.desk.own_page_";
        private static readonly string[] Pages = { "self", "han", "jiang", "private" };

        [Test]
        public void TheRegisterEndsOnYourOwnPageAsYouLeftIt()
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                {
                    RpgUiLocalization.SetLanguage(language);
                    AssertPage(language, aspect, M15RollCallReader.Protagonist,
                        M15FinalIdentityResponse.PublicTrueName, "self");
                    AssertPage(language, aspect, M15RollCallReader.HanQiao,
                        M15FinalIdentityResponse.PublicTrueName, "han");
                    AssertPage(language, aspect, M15RollCallReader.AuntJiang,
                        M15FinalIdentityResponse.PublicTrueName, "jiang");
                    AssertPage(language, aspect, M15RollCallReader.HanQiao,
                        M15FinalIdentityResponse.PrivateCustodianResponse, "private");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        private static void AssertPage(string language, float aspect, M15RollCallReader reader,
            M15FinalIdentityResponse identity, string expected)
        {
            string label = $"{language} {aspect} {expected}";
            var values = new Dictionary<string, int>();
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, identity: identity,
                pension: identity == M15FinalIdentityResponse.PublicTrueName
                    ? M15PensionClosure.StoppedAndReconciled
                    : M15PensionClosure.UnchangedOrPrivate,
                reader: reader);
            var root = new GameObject("M16 own page");
            try
            {
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices,
                    key => values.TryGetValue(key, out int value) ? value : 0,
                    (key, value) => values[key] = value))
                {
                    Assert.That(host.TryOpen(), Is.True, label);
                    M16EpilogueView view = host.ActiveView;
                    view.LayoutForViewportAspect(aspect);
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.ReviewRegisterButton.onClick.Invoke();
                    foreach (string page in Pages)
                        Assert.That(view.Pager.FullText.Contains(RpgUiLocalization.Get(Prefix + page)),
                            Is.EqualTo(page == expected), label + " shows " + page);
                    AssertPagesFit(view, label, expected, language, aspect);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPagesFit(M16EpilogueView view, string label, string expected,
            string language, float aspect)
        {
            int width = aspect < 1f ? 320 : 960;
            int height = aspect >= 1f ? 540 : aspect < 0.5f ? 800 : 568;
            bool chinese = language == RpgUiLocalization.Chinese;
            for (int page = 0; page < 20; page++)
            {
                // A new canvas takes its real scale here; the next Sync lays
                // the page out for it, as LateUpdate does in play.
                Canvas.ForceUpdateCanvases();
                view.Pager.RevealPage();
                Assert.That(view.Pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f),
                    label + " page " + page);
                if (view.Pager.PageText.text.Contains(chinese ? "最后一页" : "The last page"))
                    RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                        $"m16-own-page-{expected}-{(chinese ? "zh" : "en")}-{width}x{height}", width, height);
                if (!view.Pager.HasMorePages)
                    return;
                view.Pager.Continue();
            }
            Assert.Fail(label + ": the register never ended.");
        }
    }
}
