using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 五: names go on the stele only after the player has
    /// gone round with the list, and only for people this save brought home.
    /// </summary>
    public sealed class M15SteleConsentTests
    {
        [Test]
        public void OnlyPeopleThisSaveBroughtHomeCanBeAsked()
        {
            Assert.That(M15SteleConsent.Read(null).Count, Is.Zero);
            Assert.That(M15SteleConsent.Read(_ => 0).Count, Is.Zero);

            Dictionary<string, int> facts = ReturnFinaleFlowHostTests.SeedThroughM14();
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            Assert.That(M15SteleConsent.Read(read).LineKeys(), Is.EqualTo(new[] { M15SteleConsent.FirstManKey }));

            Assert.That(RC04DingYueReefFacts.TryRecord(new RC04ReefRecord(
                RC04DingYueReefFacts.RequiredListeningRounds, false,
                RC04Resolution.BringDingYueBack), read, write), Is.True);
            var before = new Dictionary<string, int>(facts);
            M15SteleConsent both = M15SteleConsent.Read(read);
            Assert.That(both.Count, Is.EqualTo(2));
            Assert.That(both.LineKeys(), Is.EqualTo(new[] {
                M15SteleConsent.FirstManKey, M15SteleConsent.DingYueKey }));
            Assert.That(facts, Is.EquivalentTo(before));
        }

        [Test]
        public void AskingLetsTheNamesBeCarved()
        {
            var root = new GameObject("M15 stele names");
            Dictionary<string, int> facts = ReturnFinaleFlowHostTests.SeedThroughM14();
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            var before = new Dictionary<string, int>(facts);
            string previous = RpgUiLocalization.Language;
            M06MineCampSceneHost story = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out story), Is.True);
                story.ActiveHomecomingCard.Choice(0).onClick.Invoke();
                var card = story.ActiveHomecomingCard;
                Assert.That(card.BodyKey, Is.EqualTo(M15SteleConsent.QuestionKey));
                Assert.That(card.ChoiceCount, Is.EqualTo(2));
                CaptureInEveryLayout(card, "question");
                card.Choice(0).onClick.Invoke();
                Assert.That(card.BodyKey, Is.EqualTo(M15SteleConsent.FirstManKey));
                Assert.That(facts, Is.EquivalentTo(before), "Asking is saved only with the roll call.");
                CaptureInEveryLayout(card, "asked");
                card.Choice(0).onClick.Invoke();

                Assert.That(story.ActiveHomecomingCard, Is.Null);
                var host = story.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM15Host;
                var view = host.ActiveView;
                view.Pager.FinishAll();
                view.ProtagonistReaderButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Pager.FullText, Does.Contain("有 1 个归来的人按了手印"));
                view.Pager.FinishAll();
                Assert.That(view.CarveNamesSteleButton.IsInteractable(), Is.True);
                view.CarveNamesSteleButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(view.Pager.FullText, Does.Contain("多刻一个小小的字：在").And.Contain("这两行，哪一行是真的"));
                Assert.That(M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.SteleInscription, Is.EqualTo(M15SteleInscription.CarveConsentedVerifiedNames));
                Assert.That(saved.Value.ConsentedVerifiedNamesCount, Is.EqualTo(1));
            }
            finally
            {
                story?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EveryoneAskedFitsTheCard()
        {
            var root = new GameObject("M15 stele names, everyone");
            string previous = RpgUiLocalization.Language;
            RpgStoryChoiceCardView card = null;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    card = new RpgStoryChoiceCardView(root.transform, M15SteleConsent.HeadingKey,
                        M15SteleConsent.QuestionKey, true, (M15SteleConsent.AskKey, () => { }));
                    string[] pages = card.PackBodyPages(M15SteleConsent.FirstManKey, M15SteleConsent.ChenYanKey,
                        M15SteleConsent.DingYueKey, M15SteleConsent.ThirdSquadKey);
                    card.ShowPages(pages, M15SteleConsent.DoneKey, () => { });
                    for (int i = 0; i < pages.Length; i++)
                    {
                        CaptureInCurrentLanguage(card, "everyone-" + (i + 1), language);
                        if (i < pages.Length - 1)
                            card.Choice(0).onClick.Invoke();
                    }
                    card.Dispose();
                    card = null;
                }
            }
            finally
            {
                card?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CaptureInEveryLayout(RpgStoryChoiceCardView card, string name)
        {
            foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
            {
                RpgUiLocalization.SetLanguage(language);
                CaptureInCurrentLanguage(card, name, language);
            }
        }

        private static void CaptureInCurrentLanguage(RpgStoryChoiceCardView card, string name, string language)
        {
            foreach (var (width, height) in new[] { (960, 540), (320, 800), (320, 568) })
            {
                card.LayoutForViewportAspect((float)width / height);
                Canvas.ForceUpdateCanvases();
                Assert.That(card.Body.preferredHeight,
                    Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 1f),
                    $"{name} {language} {width}x{height}");
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                    $"m15-names-{name}-{(language == RpgUiLocalization.Chinese ? "zh" : "en")}-{width}x{height}",
                    width, height);
            }
        }
    }
}
