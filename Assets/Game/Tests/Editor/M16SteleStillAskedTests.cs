using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 石碑: once M12 published the bridge truth, people at
    /// the old stele still ask about the "all perished" line; otherwise the
    /// evening at the stele is unchanged.
    /// </summary>
    public sealed class M16SteleStillAskedTests
    {
        [Test]
        public void PublishedBridgeTruthKeepsPeopleAskingAtTheStele()
        {
            AssertEvening(M16HarborOfficeTests.PublishBridgeTruth, true, "m16-stele-still-asked");
            AssertEvening(null, false, null);
        }

        [Test]
        public void ShortChineseSteleShowsTheQuestionOnlyForThePublishedRecord()
        {
            AssertPortraitEvening(true, true);
            AssertPortraitEvening(true, false);
        }

        [Test]
        public void ShortEnglishSteleShowsTheQuestionOnlyForThePublishedRecord()
        {
            AssertPortraitEvening(false, true);
            AssertPortraitEvening(false, false);
        }

        private static void AssertPortraitEvening(bool chinese, bool published)
        {
            const int width = 320;
            const int height = 568;
            var root = new GameObject("M16 short stele");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                Action<Func<string, int>, Action<string, int>> record = null;
                if (published)
                    record = M16HarborOfficeTests.PublishBridgeTruth;
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                    inscription: M15SteleInscription.AddReturnedAliveLine, moreCases: record);
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices,
                    key => values.TryGetValue(key, out int value) ? value : 0,
                    (key, value) => values[key] = value))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.LayoutForViewportAspect((float)width / height);
                    view.Pager.FinishAll();
                    view.Pager.RevealPage();
                    ClickAvailable(view.ProceedToDeskButton);
                    view.Pager.FinishAll();
                    view.Pager.RevealPage();
                    ClickAvailable(view.StepOutsideButton);
                    Assert.That(host.Session.Phase, Is.EqualTo(M16Phase.FinalStandingAndFadeOut));
                    var pager = view.Pager;
                    Assert.That(pager.PageIndex, Is.EqualTo(0));
                    Assert.That(pager.HasMorePages, Is.True);
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    var standing = new[] { view.PierButton, view.SteleButton, view.WorkshopDoorButton };
                    var rendered = new System.Text.StringBuilder();
                    var before = new Dictionary<string, int>(values);
                    string branch = published ? "published" : "not-published";
                    string locale = chinese ? "zh" : "en";
                    int count = pager.PageCount;
                    for (int i = 0; i < count; i++)
                    {
                        pager.RevealPage();
                        Assert.That(pager.PageIndex, Is.EqualTo(i));
                        Canvas.ForceUpdateCanvases();
                        Assert.That(pager.PageText.preferredHeight,
                            Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f));
                        rendered.Append(' ').Append(pager.PageText.text);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            $"m16-stele-reading-{branch}-{locale}-320x568-p{i + 1}", width, height);
                        if (i == count - 1)
                            break;
                        foreach (Button choice in standing)
                        {
                            // EditMode can invoke a Selectable directly; the visible UI gate is the CanvasGroup.
                            var gate = choice.GetComponent<CanvasGroup>();
                            Assert.That(gate.alpha, Is.Zero, "Unread pages must hide standing choices.");
                            Assert.That(gate.blocksRaycasts, Is.False, "Do not skip unread pages by clicking.");
                        }
                        ClickAvailable(pager.NextButton);
                    }
                    AssertShortStandingTargets(view, standing, width);
                    // A resize cannot shrink the short targets by leaving a
                    // stale layout, or rewind an already finished passage.
                    view.LayoutForViewportAspect(320f / 800f);
                    foreach (Button choice in standing)
                        Assert.That(((RectTransform)choice.transform).rect.height, Is.EqualTo(72f));
                    Assert.That(pager.HasMorePages, Is.False);
                    view.LayoutForViewportAspect((float)width / height);
                    Assert.That(pager.HasMorePages, Is.False);
                    AssertShortStandingTargets(view, standing, width);
                    Assert.That(rendered.ToString().Replace("\n", " ").Replace(" ", "")
                        .Contains(chinese ? "问身边的人当年到底是怎么回事" : "askwhoeverisbesidethemwhatreallyhappened"),
                        Is.EqualTo(published));
                    CollectionAssert.AreEquivalent(before, values, "Turning pages must not settle the ending.");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertShortStandingTargets(M16EpilogueView view, Button[] choices, int width)
        {
            Canvas.ForceUpdateCanvases();
            RectTransform panel = (RectTransform)view.Body.transform.parent;
            float unitsToPixels = width / RpgUiTheme.LogicalCanvasSize(width / 568f).x;
            float previousBottom = view.Body.rectTransform.anchoredPosition.y - view.Body.rectTransform.rect.height / 2f;
            foreach (Button choice in choices)
            {
                Assert.That(choice.GetComponent<CanvasGroup>().blocksRaycasts, Is.True);
                Assert.That(choice.IsInteractable(), Is.True, "The final standing choices remain open.");
                var rect = (RectTransform)choice.transform;
                Assert.That(rect.rect.height * unitsToPixels, Is.GreaterThanOrEqualTo(43.9f));
                float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                Assert.That(top, Is.LessThan(previousBottom), "A target must not overlap the text or another target.");
                Assert.That(bottom, Is.GreaterThan(panel.rect.yMin), "The footer must not clip a target.");
                previousBottom = bottom;
            }
        }

        private static void ClickAvailable(Button button)
        {
            Assert.That(button.IsActive() && button.IsInteractable(), Is.True);
            var pointer = new PointerEventData(EventSystem.current)
                { button = PointerEventData.InputButton.Left };
            Assert.That(ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler),
                Is.True);
        }

        private static void AssertEvening(Action<Func<string, int>, Action<string, int>> record,
            bool expected, string capture)
        {
            var root = new GameObject("M16 stele still asked");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                    inscription: M15SteleInscription.AddReturnedAliveLine, moreCases: record);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices,
                    key => values.TryGetValue(key, out int value) ? value : 0,
                    (key, value) => values[key] = value))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    Assert.That(host.Session.BridgeTruthPublished, Is.EqualTo(expected));
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.StepOutsideButton.onClick.Invoke();
                    Assert.That(view.Session.Phase, Is.EqualTo(M16Phase.FinalStandingAndFadeOut));
                    string zh = view.Pager.FullText.Replace("\n", "");
                    Assert.That(zh.Contains("指着“全员殉国”那一行，问身边的人当年到底是怎么回事"),
                        Is.EqualTo(expected));
                    StringAssert.Contains("他们活着回来了", zh);
                    if (expected)
                        Assert.That(zh.IndexOf("当年到底是怎么回事", StringComparison.Ordinal),
                            Is.GreaterThan(zh.IndexOf("他们活着回来了", StringComparison.Ordinal)));
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    if (capture != null)
                    {
                        RevealLine(view.Pager, "全员殉国”那一行");
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                    }
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    string en = view.Pager.FullText.Replace("\n", " ");
                    Assert.That(en.Contains("ask whoever is beside them what really happened"), Is.EqualTo(expected));
                    if (capture != null)
                    {
                        RevealLine(view.Pager, "what really happened");
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-en");
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RevealLine(RpgDialoguePager pager, string target)
        {
            pager.Sync();
            pager.RevealPage();
            while (!pager.PageText.text.Replace("\n", "").Contains(target) && pager.HasMorePages)
            {
                pager.NextButton.onClick.Invoke();
                pager.RevealPage();
            }
            Assert.That(pager.PageText.text.Replace("\n", "").Contains(target), Is.True,
                "The captured page must actually show: " + target);
        }
    }
}
