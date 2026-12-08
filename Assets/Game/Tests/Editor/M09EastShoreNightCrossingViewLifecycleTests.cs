using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M09EastShoreNightCrossingViewLifecycleTests
    {
        private static M09EastShoreNightCrossingSession CompletedRescuedSession()
        {
            var session = new M09EastShoreNightCrossingSession(3);
            Assert.That(session.TryListenForOars(), Is.True);
            Assert.That(session.TryHoldSilent(), Is.True);
            Assert.That(session.TryRowToJetty(), Is.True);
            Assert.That(session.TryRecordRuiyaConsent(true, 2), Is.True);
            Assert.That(session.TryConfirmActualBoarding(2), Is.True);
            Assert.That(session.IsComplete, Is.True);
            return session;
        }

        [Test]
        public void InsufficientBerthsAreExplainedBeforeAndAfterConsentWithoutBoarding()
        {
            var root = new GameObject("M09 ferry full household");
            string savedLanguage = RpgUiLocalization.Language;
            M09EastShoreNightCrossingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M09EastShoreNightCrossingSession(1);
                int checks = 0;
                view = new M09EastShoreNightCrossingView(
                    root.transform, session, 3, _ => { checks++; return true; }, _ => { });
                view.ListenOrProceedButton.onClick.Invoke();
                view.ListenOrProceedButton.onClick.Invoke();
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.JettyRollCall));
                Assert.That(view.Body.text, Does.Contain("Household: 3. Free berths: 1."));
                Assert.That(view.Pager.FullText, Does.Contain("Not enough berths")
                    .And.Contain("take the next ferry").And.Not.Contain("come on this boat"));
                Assert.That(view.ListenOrProceedButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("She agrees to the next ferry"));
                Assert.That(view.DeferButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("Leave her answer open"));
                view.Pager.FinishAll();
                EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m09-ferry-berth-shortfall");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.FullText, Does.Contain("愿不愿等下一班").And.Not.Contain("这班船，走不走"));
                Assert.That(view.ListenOrProceedButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("她愿等下一班"));
                Assert.That(view.DeferButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("先不记答复，保留名单"));
                view.Pager.FinishAll();
                EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m09-ferry-berth-shortfall-zh");
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Outcome, Is.EqualTo(M09RuiyaOutcome.Deferred));
                Assert.That(session.RuiyaConsented, Is.True);
                Assert.That(session.ActuallyBoardedCount, Is.Zero);
                Assert.That(checks, Is.Zero);
                Assert.That(view.Pager.FullText, Does.Contain("这班铺位不足").And.Contain("陆钧的招募人")
                    .And.Not.Contain("刚上船的青壮"));
                view.Pager.FinishAll();
                EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m09-ferry-berth-deferred-zh");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Pager.FullText, Does.Contain("aren't enough berths").And.Contain("rejoin the ranks")
                    .And.Not.Contain("just came aboard"));
                view.Pager.FinishAll();
                EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m09-ferry-berth-deferred-en");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyingCoreChildControlDetachesLocaleAndBlocksClicks()
        {
            var root = new GameObject("M09 night ferry partial teardown");
            string savedLanguage = RpgUiLocalization.Language;
            M09EastShoreNightCrossingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M09EastShoreNightCrossingSession(3);
                int deliveries = 0;

                view = new M09EastShoreNightCrossingView(
                    root.transform, session, 2, _ => true, _ => deliveries++);
                Assert.That(view.IsDisposed, Is.False);

                // Destroy a core child control while leaving canvas and panel alive.
                UnityEngine.Object.DestroyImmediate(view.FinishButton.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => view.ListenOrProceedButton.onClick.Invoke());
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.FogApproach));
                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => view.Dispose());
                Assert.That(deliveries, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EffectiveInputLockBlocksPatrolConsentBoardingAndDelivery()
        {
            var root = new GameObject("M09 night ferry input lock");
            M09EastShoreNightCrossingView view = null;
            try
            {
                var session = new M09EastShoreNightCrossingSession(3);
                int boardChecks = 0, deliveries = 0;
                view = new M09EastShoreNightCrossingView(
                    root.transform, session, 2,
                    count => { boardChecks++; return count == 2; },
                    _ => deliveries++);
                var group = view.Panel.gameObject.AddComponent<CanvasGroup>();

                group.interactable = false;
                Assert.That(view.ListenOrProceedButton.IsInteractable(), Is.False);
                view.ListenOrProceedButton.onClick.Invoke();
                view.RiskOrRefuseButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.FogApproach));
                Assert.That(session.PatrolAlerts, Is.Zero);

                group.interactable = true;
                view.ListenOrProceedButton.onClick.Invoke();
                group.interactable = false;
                view.ListenOrProceedButton.onClick.Invoke();
                view.RiskOrRefuseButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.PatrolPassing));
                Assert.That(session.PatrolAlerts, Is.Zero);
                group.interactable = true;
                view.ListenOrProceedButton.onClick.Invoke();
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.JettyRollCall));

                group.interactable = false;
                view.ListenOrProceedButton.onClick.Invoke();
                view.RiskOrRefuseButton.onClick.Invoke();
                view.DeferButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.JettyRollCall));
                Assert.That(session.ConfirmedHouseholdSize, Is.Zero);
                group.interactable = true;
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.AwaitingActualBoarding));

                group.interactable = false;
                view.ListenOrProceedButton.onClick.Invoke();
                view.RiskOrRefuseButton.onClick.Invoke();
                Assert.That(boardChecks, Is.Zero);
                Assert.That(session.ActuallyBoardedCount, Is.Zero);
                Assert.That(session.IsComplete, Is.False);
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.Zero);
                view.Panel.gameObject.SetActive(true);
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.EqualTo(1));
                Assert.That(session.ActuallyBoardedCount, Is.EqualTo(2));
                Assert.That(session.Outcome, Is.EqualTo(M09RuiyaOutcome.Rescued));

                group.interactable = false;
                view.FinishButton.onClick.Invoke();
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.FinishButton.onClick.Invoke();
                Assert.That(deliveries, Is.Zero);
                view.Panel.gameObject.SetActive(true);
                view.FinishButton.onClick.Invoke();
                view.FinishButton.onClick.Invoke();
                Assert.That(deliveries, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidViewportAspectsAreIgnoredWithoutThrowing()
        {
            var root = new GameObject("M09 night ferry aspect guard");
            M09EastShoreNightCrossingView view = null;
            try
            {
                var session = new M09EastShoreNightCrossingSession(3);
                view = new M09EastShoreNightCrossingView(
                    root.transform, session, 2, _ => true, _ => { });

                view.LayoutForViewportAspect(16f / 9f);
                Vector3 expectedScale = view.Panel.localScale;

                foreach (float badAspect in new[]
                {
                    0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity
                })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(badAspect));
                    Assert.That(view.Panel.localScale, Is.EqualTo(expectedScale));
                }

                Assert.That(view.IsDisposed, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantFinishClickIsBlockedWhileHostCallbackIsInFlight()
        {
            var root = new GameObject("M09 night ferry reentrant finish");
            M09EastShoreNightCrossingView view = null;
            try
            {
                var session = CompletedRescuedSession();
                int deliveries = 0;

                view = new M09EastShoreNightCrossingView(
                    root.transform, session, 2, _ => true, _ =>
                    {
                        deliveries++;
                        Assert.That(view.FinishButton.interactable, Is.False);
                        view.FinishButton.onClick.Invoke();
                    });

                view.FinishButton.onClick.Invoke();
                Assert.That(deliveries, Is.EqualTo(1));
                Assert.That(view.FinishButton.interactable, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ThrowingOnCompletedAfterDisposingViewDoesNotResurrectView()
        {
            var root = new GameObject("M09 night ferry dispose-then-throw");
            string savedLanguage = RpgUiLocalization.Language;
            M09EastShoreNightCrossingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = CompletedRescuedSession();

                view = new M09EastShoreNightCrossingView(
                    root.transform, session, 2, _ => true, _ =>
                    {
                        view.Dispose();
                        throw new InvalidOperationException("Host disposed view before throwing");
                    });

                Assert.Throws<InvalidOperationException>(() =>
                    view.FinishButton.onClick.Invoke());
                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
