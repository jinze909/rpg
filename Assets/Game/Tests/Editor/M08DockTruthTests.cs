using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M08DockTruthTests
    {
        [Test]
        public void AbsentShenOrUnfinishedCommissionNeverStartsNightDockConversation()
        {
            foreach (bool present in new[] { false, true })
            foreach (bool winch in new[] { false, true })
            {
                var session = new M08DockTruthSession(present, winch);
                Assert.That(session.CanConverse, Is.EqualTo(present && winch));
                Assert.That(session.TryHearTruth(), Is.EqualTo(present && winch));
            }
        }

        [Test]
        public void AllThreeRepliesAreDistinctAndCannotBeOverwritten()
        {
            foreach (M08DockTruthResponse choice in new[] {
                M08DockTruthResponse.AngerAtBeingShielded,
                M08DockTruthResponse.StaySilent,
                M08DockTruthResponse.AdmitSharedFear })
            {
                var session = new M08DockTruthSession(true, true);
                Assert.That(session.TryRespond(choice), Is.False);
                Assert.That(session.TryAcknowledge(_ => true), Is.False);
                Assert.That(session.TryHearTruth(), Is.True);
                Assert.That(session.TryHearTruth(), Is.False);
                Assert.That(session.TryRespond((M08DockTruthResponse)99), Is.False);
                Assert.That(session.TryRespond(choice), Is.True);
                Assert.That(session.SelectedResponse, Is.EqualTo(choice));
                Assert.That(session.TryRespond(M08DockTruthResponse.StaySilent), Is.False);
                Assert.That(session.TryAcknowledge(null), Is.False);
                M08DockTruthResponse recorded = 0;
                Assert.That(session.TryAcknowledge(response => {
                    recorded = response;
                    return true;
                }), Is.True);
                Assert.That(recorded, Is.EqualTo(choice));
                Assert.That(session.IsCompleted, Is.True);
                Assert.That(session.TryAcknowledge(_ => true), Is.False);
            }
        }

        [Test]
        public void RefusedAndInterruptedHostWriteCanRetryTheSameResponse()
        {
            var session = new M08DockTruthSession(true, true);
            session.TryHearTruth();
            session.TryRespond(M08DockTruthResponse.AdmitSharedFear);
            int calls = 0;
            Assert.That(session.TryAcknowledge(_ => { calls++; return false; }), Is.False);
            Assert.Throws<InvalidOperationException>(() =>
                session.TryAcknowledge(_ => {
                    calls++;
                    throw new InvalidOperationException("Makinom write interrupted");
                }));
            Assert.That(session.Stage, Is.EqualTo(M08DockTruthStage.AwaitingHost));
            Assert.That(session.SelectedResponse,
                Is.EqualTo(M08DockTruthResponse.AdmitSharedFear));
            Assert.That(session.TryAcknowledge(_ => { calls++; return true; }), Is.True);
            Assert.That(calls, Is.EqualTo(3));
        }

        [Test]
        public void LocalizedDockViewOffersCanonChoicesAndRetriesRefusedSave()
        {
            var root = new GameObject("M08 night dock view test");
            var session = new M08DockTruthSession(true, true);
            M08DockTruthView view = null;
            int writes = 0;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new M08DockTruthView(root.transform, session, response => {
                    Assert.That(response,
                        Is.EqualTo(M08DockTruthResponse.AngerAtBeingShielded));
                    return ++writes > 1;
                });
                Assert.That(view.Body.text, Does.Contain("断缆"));
                Assert.That(view.HearButton.interactable, Is.True);
                Assert.That(view.FinishButton.interactable, Is.False);
                view.HearButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08DockTruthStage.AwaitingResponse));
                Assert.That(view.Body.text, Does.Contain("工兵刀"));
                view.FirstResponseButton.onClick.Invoke();
                Assert.That(session.SelectedResponse,
                    Is.EqualTo(M08DockTruthResponse.AngerAtBeingShielded));
                Assert.That(view.Body.text, Does.Contain("往后我不替你瞒了"));
                view.FinishButton.onClick.Invoke();
                Assert.That(session.IsCompleted, Is.False);
                Assert.That(view.FinishButton.interactable, Is.True);
                view.FinishButton.onClick.Invoke();
                Assert.That(session.IsCompleted, Is.True);
                Assert.That(writes, Is.EqualTo(2));
                view.FinishButton.onClick.Invoke();
                Assert.That(writes, Is.EqualTo(2));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Body.text, Does.Contain("Neither of you"));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void NightDockDialogueAndResponsesReservePaginationFooterInBothLanguages()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (var language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    var root = new GameObject("M08 dock footer test");
                    M08DockTruthView view = null;
                    try
                    {
                        var session = new M08DockTruthSession(true, true);
                        view = new M08DockTruthView(root.transform, session, _ => true);
                        string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                        AssertAndCaptureFooter(view, "m08-dock-truth-opening-footer" + suffix);
                        view.HearButton.onClick.Invoke();
                        Assert.That(session.Stage, Is.EqualTo(M08DockTruthStage.AwaitingResponse));
                        AssertAndCaptureFooter(view, "m08-dock-truth-response-footer" + suffix);
                    }
                    finally
                    {
                        view?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally { RpgUiLocalization.SetLanguage(previousLanguage); }
        }

        private static void AssertAndCaptureFooter(M08DockTruthView view, string capture)
        {
            var pager = view.Pager;
            Assert.That(pager.ReserveNextControlFooter, Is.True);
            pager.RevealPage();
            Assert.That(pager.HasMorePages, Is.True);
            Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Canvas.ForceUpdateCanvases();
            var page = new Vector3[4];
            var next = new Vector3[4];
            var action = new Vector3[4];
            var panel = new Vector3[4];
            Assert.That(pager.PageText.rectTransform.rect.height, Is.EqualTo(88f).Within(0.5f));
            pager.PageText.rectTransform.GetWorldCorners(page);
            ((RectTransform)pager.NextButton.transform).GetWorldCorners(next);
            view.Panel.GetWorldCorners(panel);
            Assert.That(page[0].y, Is.GreaterThan(next[1].y),
                "The next-page control must clear the dialogue.");
            foreach (var button in new[] { view.HearButton, view.FirstResponseButton,
                view.SecondResponseButton, view.ThirdResponseButton, view.FinishButton })
            {
                ((RectTransform)button.transform).GetWorldCorners(action);
                Assert.That(next[0].y, Is.GreaterThan(action[1].y),
                    "The next-page control must clear every action.");
                Assert.That(action[0].y, Is.GreaterThan(panel[0].y),
                    "Every action must stay inside the panel.");
            }
            EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
        }

        [Test]
        public void AbsentShenCannotOpenVisualsOrImplyReconciliation()
        {
            var root = new GameObject("M08 absent Shen test");
            try
            {
                Assert.Throws<InvalidOperationException>(() =>
                    new M08DockTruthView(root.transform,
                        new M08DockTruthSession(false, true), _ => true));
                Assert.Throws<InvalidOperationException>(() =>
                    new M08DockTruthView(root.transform,
                        new M08DockTruthSession(true, false), _ => true));
                Assert.That(root.transform.childCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
