using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M13 二·独立确认: at the chart table the player can ask who
    /// holds the bell-tower rope and the canal gate. Qi Que warns, A Yuan
    /// offers, and only a second, separate answer lets A Yuan go without backup.
    /// That answer is what opens the last choice in M14.
    /// </summary>
    public sealed class M13NightPostsTests
    {
        [Test]
        public void AskingWarnsFirstAndCommitsToNothing()
        {
            var root = new GameObject("M13 night posts");
            string previous = RpgUiLocalization.Language;
            M13DepartureRiskHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Dictionary<string, int> facts = M13PreparationTableTests.Seed(M10HanLedgerUse.KeepConfidential);
                var before = new Dictionary<string, int>(facts);
                bool walked = false;
                host = new M13DepartureRiskHost(root.transform, () => true, () => walked, () => true,
                    Reader(facts), (key, value) => facts[key] = value, () => walked = true);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.Pager.FinishAll();
                Assert.That(view.AskNightPostsButton.IsInteractable(), Is.True);
                Assert.That(view.AcceptRiskConsentButton.gameObject.activeSelf, Is.False,
                    "Nobody can agree before hearing the risk.");

                view.AskNightPostsButton.onClick.Invoke();
                Assert.That(host.Session.QiQueWarningGiven, Is.True);
                Assert.That(host.Session.ExplicitHighRiskConsent, Is.False, "Asking is not agreeing.");
                string text = view.Pager.FullText;
                Assert.That(text, Does.Contain("钟楼下层的一根信号绳").And.Contain("会有人回不来")
                    .And.Contain("阿鸢自己开口，说他去。"));
                Assert.That(text, Does.Not.Contain("第一项，"));
                view.Pager.FinishAll();
                Assert.That(view.AskNightPostsButton.gameObject.activeSelf, Is.False);
                Assert.That(view.AcceptRiskConsentButton.IsInteractable(), Is.True);
                Assert.That(view.RouteCButton.IsInteractable(), Is.False);
                Assert.That(facts, Is.EquivalentTo(before));

                // Going back for the backup is still open, and keeps A Yuan safe.
                view.CompletePrepButton.onClick.Invoke();
                Assert.That(host.Session.SafetyPreparationComplete, Is.True);
                text = view.Pager.FullText;
                Assert.That(text, Does.Contain("把人手和接应船排好"));
                Assert.That(text, Does.Not.Contain("会有人回不来"), "The warning is not told twice.");
                view.Pager.FinishAll();
                Assert.That(view.AskNightPostsButton.gameObject.activeSelf, Is.False);
                Assert.That(view.AcceptRiskConsentButton.gameObject.activeSelf, Is.False);
                Assert.That(view.RouteCButton.IsInteractable(), Is.True);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CheckingTheSixStillStopsOnTheTwoPosts()
        {
            string script = System.IO.File.ReadAllText(System.IO.Path.Combine(
                System.IO.Directory.GetCurrentDirectory(), "docs", "narrative", "SCENE_SCRIPT_M13.md"));
            foreach (string key in new[] { "two_posts", "prepared_answer" })
                foreach (string line in RpgUiLocalization.Get("m13.departure_risk.risk." + key,
                    RpgUiLocalization.Chinese).Replace("你说：", string.Empty).Split('\n'))
                    Assert.That(script, Does.Contain(line), key);

            var root = new GameObject("M13 night posts after the six");
            string previous = RpgUiLocalization.Language;
            M13DepartureRiskView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M13DepartureRiskSession();
                view = new M13DepartureRiskView(root.transform, session, _ => { },
                    onPreparationVerificationRequested: () => session.TryConfirmSafetyPreparation(true),
                    preparations: new M13PreparationTable(true, true, true, true, true, true));
                Assert.That(view.AskNightPostsButton.gameObject.activeSelf, Is.False,
                    "A table with nobody to answer does not offer the question.");
                view.CompletePrepButton.onClick.Invoke();
                string text = view.Pager.FullText;
                int last = -1;
                foreach (string token in new[] { "第六项，", "你的手指停在海图上的两个点上", "会有人回不来",
                    "这趟回来我要把第三段唱完", "你上次也这么说", "把人手和接应船排好", "六项准备都核完了" })
                {
                    int index = text.IndexOf(token, StringComparison.Ordinal);
                    Assert.That(index, Is.GreaterThan(last), token);
                    last = index;
                }
                view.AgreeThreeBellsButton.onClick.Invoke();
                Assert.That(view.Pager.FullText, Does.Not.Contain("会有人回不来"), "Read once.");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TheQuestionAndTheWarningFitEveryScreen()
        {
            foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                    AssertFits(language, aspect);
        }

        private static void AssertFits(string language, float aspect)
        {
            string label = language + " " + aspect;
            string file = "m13-night-posts-" + (language == RpgUiLocalization.Chinese ? "zh" : "en") + "-" +
                (aspect > 1f ? "960x540" : aspect < 0.5f ? "320x800" : "320x568");
            int width = aspect > 1f ? 960 : 320;
            int height = aspect > 1f ? 540 : aspect < 0.5f ? 800 : 568;
            var root = new GameObject("M13 night posts layout");
            string previous = RpgUiLocalization.Language;
            M13DepartureRiskView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = new M13DepartureRiskSession();
                view = new M13DepartureRiskView(root.transform, session, _ => { },
                    onPreparationVerificationRequested: () => session.TryConfirmSafetyPreparation(true),
                    onNightPostsAsked: () =>
                    {
                        session.DeliverQiQueWarning();
                        return true;
                    });
                view.LayoutForViewportAspect(aspect);
                view.Pager.FinishAll();
                Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                Canvas.ForceUpdateCanvases();
                var ask = (RectTransform)view.AskNightPostsButton.transform;
                var consent = (RectTransform)view.AcceptRiskConsentButton.transform;
                Assert.That(ask.anchoredPosition, Is.EqualTo(consent.anchoredPosition), label);
                Assert.That(ask.sizeDelta, Is.EqualTo(consent.sizeDelta), label);
                var caption = view.AskNightPostsButton.GetComponentInChildren<UnityEngine.UI.Text>();
                Assert.That(caption.preferredWidth, Is.LessThanOrEqualTo(caption.rectTransform.rect.width + 1f), label);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, file + "-ask", width, height);

                view.AskNightPostsButton.onClick.Invoke();
                for (int page = 0; page < 30; page++)
                {
                    view.Pager.RevealPage();
                    Canvas.ForceUpdateCanvases();
                    Assert.That(view.Pager.PageText.preferredHeight,
                        Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f),
                        label + " page " + page);
                    if (!view.Pager.HasMorePages)
                        break;
                    view.Pager.NextButton.onClick.Invoke();
                }
                Assert.That(view.Pager.HasMorePages, Is.False, label);
                Assert.That(view.AcceptRiskConsentButton.IsInteractable(), Is.True, label);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, file + "-consent", width, height);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LettingAYuanGoLeadsToTheLastChoiceAtTheCanalGate()
        {
            CheckLastChoice(M14AyuanOutcome.SeverelyInjuredRetired);
            CheckLastChoice(M14AyuanOutcome.Lost);
        }

        // The whole way through the real story host: boatyard, ask, agree,
        // sail, canal, and the one choice no battle retry can change.
        private static void CheckLastChoice(M14AyuanOutcome outcome)
        {
            var root = new GameObject("M13 to M14 last choice");
            Dictionary<string, int> facts = M13PreparationTableTests.Seed(M10HanLedgerUse.KeepConfidential);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            string previous = RpgUiLocalization.Language;
            M06MineCampSceneHost story = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out story), Is.True);
                var eve = story.ActiveDockEveCard;
                ReturnFinaleFlowHostTests.TurnToDockEveCall(eve);
                eve.Choice(0).onClick.Invoke();
                var table = story.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM13Host.ActiveView;
                table.Pager.FinishAll();
                table.AskNightPostsButton.onClick.Invoke();
                table.Pager.FinishAll();
                table.AcceptRiskConsentButton.onClick.Invoke();
                table.Pager.FinishAll();
                Assert.That(table.RouteBButton.IsInteractable(), Is.False, "The tower still needs its signal.");
                table.RouteCButton.onClick.Invoke();
                Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? departure), Is.True);
                Assert.That(departure.HasValue && departure.Value.CanAyuanSufferHighRiskOutcome, Is.True);

                // Continue from the save, as after quitting on the voyage.
                story.Dispose();
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out story), Is.True);
                var strait = story.ActiveStraitCard;
                Assert.That(strait, Is.Not.Null);
                Assert.That(strait.BodyKey, Does.Not.Contain(M14StraitArrival.AyuanHumsKey),
                    "Tonight A Yuan does have a post to hold.");
                ReturnFinaleFlowHostTests.SailOutOfTheYard(strait);
                strait.Choice(0).onClick.Invoke();
                var passage = story.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM14Host;
                var view = passage.ActiveView;
                view.Pager.FinishAll();
                view.CompleteFogRelayButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(passage.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                Assert.That(view.Heading.text, Does.Contain("阿鸢的岗位"));
                Assert.That(view.Pager.FullText, Does.Contain("运渠口的那道闸"));
                view.Pager.FinishAll();
                (outcome == M14AyuanOutcome.Lost ? view.SettleAyuanLostButton : view.SettleAyuanInjuredButton)
                    .onClick.Invoke();
                Assert.That(M13DepartureRiskFacts.TryReadAyuanOutcome(read, out M14AyuanOutcome? saved), Is.True);
                Assert.That(saved, Is.EqualTo(outcome));
            }
            finally
            {
                story?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;
    }
}
