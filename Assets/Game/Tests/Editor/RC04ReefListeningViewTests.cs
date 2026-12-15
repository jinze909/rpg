using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RC04ReefListeningViewTests
    {
        [Test]
        public void RealThreeRoundEchoDiscriminationRequiresSlowHumanReplyEachTime()
        {
            var root = new GameObject("RC04 UGUI three rounds");
            var session = new RC04DingYueReefSession();
            RC04ReefListeningView view = null;
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                int approaches = 0;
                view = new RC04ReefListeningView(root.transform,
                    session, _ => { approaches++; return true; });
                Assert.That(view.Body.text, Does.Contain("第一声"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                Assert.That(view.ApproachButton.gameObject.activeSelf, Is.False);
                view.FastEchoButton.onClick.Invoke();
                Assert.That(session.FalseMimicPicks, Is.EqualTo(1));
                Assert.That(session.CompletedListeningRounds, Is.Zero);
                Assert.That(view.Body.text, Does.Contain("兽在抢答"));

                view.SlowEchoButton.onClick.Invoke();
                Assert.That(session.CompletedListeningRounds, Is.EqualTo(1));
                Assert.That(view.Body.text, Does.Contain("第二声"));
                view.SlowEchoButton.onClick.Invoke();
                Assert.That(session.CompletedListeningRounds, Is.EqualTo(2));
                Assert.That(view.Body.text, Does.Contain("第三次"));
                Assert.That(view.ApproachButton.interactable, Is.False);
                view.SlowEchoButton.onClick.Invoke();
                Assert.That(session.TidalWindowLocated, Is.True);
                Assert.That(view.ApproachButton.interactable, Is.True);
                Assert.That(view.Body.text, Does.Contain("还在雾里"));
                Assert.That(approaches, Is.Zero);
                view.ApproachButton.onClick.Invoke();
                Assert.That(approaches, Is.EqualTo(1));
                Assert.That(view.ApproachDelivered, Is.True);
                view.ApproachButton.onClick.Invoke();
                Assert.That(approaches, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PhysicalApproachRejectionAndThrownCallbackAreRetryable()
        {
            var root = new GameObject("RC04 UGUI tide gate");
            var session = new RC04DingYueReefSession();
            for (int i = 0; i < 3; i++)
                Assert.That(session.SubmitEchoDiscrimination(RC04EchoChoice.SlowHumanEcho), Is.True);
            RC04ReefListeningView view = null;
            try
            {
                int attempts = 0;
                view = new RC04ReefListeningView(root.transform, session, _ =>
                {
                    attempts++;
                    if (attempts == 1) return false; // No agreed short-tide boat yet.
                    if (attempts == 2) throw new InvalidOperationException("Interrupted scene handoff");
                    return true;
                });
                view.ApproachButton.onClick.Invoke();
                Assert.That(view.ApproachDelivered, Is.False);
                Assert.That(view.ApproachButton.interactable, Is.True);
                Assert.Throws<InvalidOperationException>(() =>
                    view.ApproachButton.onClick.Invoke());
                Assert.That(view.ApproachDelivered, Is.False);
                view.ApproachButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(3));
                Assert.That(view.ApproachDelivered, Is.True);
                Assert.That(session.IsResolved, Is.False,
                    "Requesting a reef approach never invents a saved RC04 resolution.");
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EnglishLocalizationAspectAndDisposeGuardsKeepExistingFactsUntouched()
        {
            var root = new GameObject("RC04 UGUI accessibility");
            var session = new RC04DingYueReefSession();
            RC04ReefListeningView view = null;
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new RC04ReefListeningView(root.transform, session, _ => true);
                Assert.That(view.Heading.text, Does.Contain("REPLIES IN THE SALT FOG"));
                Assert.That(view.Body.text, Does.Contain("first shout"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Body.text, Does.Contain("第一声"));
                var echo = view.SlowEchoButton;
                view.Dispose();
                echo.onClick.Invoke();
                Assert.That(session.CompletedListeningRounds, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AlreadyResolvedSessionDoesNotPermitReplayOrApproach()
        {
            var root = new GameObject("RC04 already complete");
            var session = new RC04DingYueReefSession();
            for (int i = 0; i < 3; i++)
                session.SubmitEchoDiscrimination(RC04EchoChoice.SlowHumanEcho);
            var values = new Dictionary<string, int>();
            Func<string, int> read = k => values.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(session.TryResolveReef(
                RC04Resolution.BringDingYueBack, read, write), Is.True);
            int calls = 0;
            RC04ReefListeningView view = null;
            try
            {
                view = new RC04ReefListeningView(root.transform, session,
                    _ => { calls++; return true; });
                Assert.That(view.ApproachButton.gameObject.activeSelf, Is.False);
                Assert.That(view.SlowEchoButton.gameObject.activeSelf, Is.False);
                Assert.That(view.FastEchoButton.gameObject.activeSelf, Is.False);
                string expected = RpgUiLocalization.Language == RpgUiLocalization.Chinese
                    ? "丁岳那一页已经落了笔"
                    : "Ding Yue's page is already written";
                Assert.That(view.Body.text, Does.Contain(expected));
                view.ApproachButton.onClick.Invoke();
                Assert.That(calls, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedReefListeningControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("RC04 listening choice persistence");
            var session = new RC04DingYueReefSession();
            string prevLang = RpgUiLocalization.Language;
            RC04ReefListeningView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new RC04ReefListeningView(root.transform, session, _ => true);
                Assert.That(view.Pager, Is.Not.Null);

                // Round 1: slow/fast echo controls persist across locale & aspect changes.
                view.Pager.FinishAll();
                AssertControlVisible(view.SlowEchoButton);
                AssertControlVisible(view.FastEchoButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.SlowEchoButton);
                AssertControlVisible(view.FastEchoButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.SlowEchoButton);
                AssertControlVisible(view.FastEchoButton);

                // Advancing through the 3 rounds resets paging per round and unlocks ApproachButton.
                for (int round = 0; round < 3; round++)
                {
                    view.SlowEchoButton.onClick.Invoke();
                    Assert.That(view.Pager.PageIndex, Is.Zero);
                    view.Pager.FinishAll();
                }

                Assert.That(session.TidalWindowLocated, Is.True);
                AssertControlVisible(view.ApproachButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ApproachButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ApproachButton);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertControlVisible(Button button)
        {
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
