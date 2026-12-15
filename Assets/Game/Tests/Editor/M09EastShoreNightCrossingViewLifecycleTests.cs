using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
                Assert.That(view.Pager.FullText, Does.Contain("There are not enough berths tonight")
                    .And.Contain("wait for the next ferry").And.Not.Contain("come on this boat"));
                Assert.That(view.ListenOrProceedButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("She agrees to the next ferry"));
                Assert.That(view.DeferButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("Leave her answer open"));
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m09-ferry-berth-shortfall");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.FullText, Does.Contain("可以等下一班").And.Not.Contain("这班船，走不走"));
                Assert.That(view.ListenOrProceedButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("她愿等下一班"));
                Assert.That(view.DeferButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("先不记答复，保留名单"));
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m09-ferry-berth-shortfall-zh");
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Outcome, Is.EqualTo(M09RuiyaOutcome.Deferred));
                Assert.That(session.RuiyaConsented, Is.True);
                Assert.That(session.ActuallyBoardedCount, Is.Zero);
                Assert.That(checks, Is.Zero);
                Assert.That(view.Pager.FullText, Does.Contain("这班铺位不足").And.Contain("陆钧的招募人")
                    .And.Not.Contain("刚上船的青壮"));
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m09-ferry-berth-deferred-zh");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Pager.FullText, Does.Contain("aren't enough berths").And.Contain("rejoin the ranks")
                    .And.Not.Contain("just came aboard"));
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m09-ferry-berth-deferred-en");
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

        [Test]
        public void PortraitNightCrossingStacksChoicesAndFinishCleanlyInEnglish()
        {
            AssertPortraitNightCrossingLayout(chinese: false);
        }

        [Test]
        public void PortraitNightCrossingStacksChoicesAndFinishCleanlyInChinese()
        {
            AssertPortraitNightCrossingLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("M09 night ferry missing border on resize");
            M09EastShoreNightCrossingView view = null;
            try
            {
                var session = new M09EastShoreNightCrossingSession(3);
                view = new M09EastShoreNightCrossingView(
                    root.transform, session, 2, _ => true, _ => { });
                Transform border = view.Panel.Find("M09 night ferry border");
                Assert.That(border, Is.Not.Null);
                UnityEngine.Object.DestroyImmediate(border.gameObject);

                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f));
                Assert.That(view.Panel == null, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitNightCrossingLayout(bool chinese)
        {
            var root = new GameObject("M09 night crossing portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            M09EastShoreNightCrossingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = new M09EastShoreNightCrossingSession(3);
                int deliveries = 0;
                view = new M09EastShoreNightCrossingView(
                    root.transform, session, 2, _ => true, _ => deliveries++);
                view.LayoutForViewportAspect(320f / 800f);

                // Walk to JettyRollCall (3 simultaneous choices).
                view.Pager.FinishAll();
                view.ListenOrProceedButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.ListenOrProceedButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.JettyRollCall));

                Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var choices = new[]
                {
                    view.ListenOrProceedButton,
                    view.RiskOrRefuseButton,
                    view.DeferButton
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 760f)));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                view.Pager.FinishAll();
                var bodyRect = view.Body.rectTransform;
                float lowerEdge = bodyRect.anchoredPosition.y - bodyRect.rect.height / 2f;
                foreach (Button button in choices)
                {
                    var rect = (RectTransform)button.transform;
                    var label = button.GetComponentInChildren<Text>();
                    Assert.That(button.IsInteractable(), Is.True, button.name);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f), button.name);
                    Assert.That(rect.anchoredPosition.x, Is.Zero, button.name);
                    Assert.That(label.fontSize, Is.EqualTo(28), button.name);
                    Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f,
                        Is.LessThan(lowerEdge), button.name);
                    lowerEdge = rect.anchoredPosition.y - rect.rect.height / 2f;
                }

                Assert.That(choices[0].FindSelectableOnDown(), Is.SameAs(choices[1]));
                Assert.That(choices[1].FindSelectableOnDown(), Is.SameAs(choices[2]));
                AssertNativePortraitEdges(canvas, choices);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m09-ferry-portrait-choices" + suffix, 320, 800);

                // Restore 16:9 legacy geometry and verify all exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                var legacyNextLabel = view.Pager.NextButton.GetComponentInChildren<Text>();
                Assert.That(legacyNextLabel.fontSize, Is.EqualTo(14));
                Assert.That(legacyNextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(legacyNextLabel.resizeTextForBestFit, Is.True);
                Assert.That(legacyNextLabel.rectTransform.offsetMin, Is.EqualTo(new Vector2(10f, 2f)));
                Assert.That(legacyNextLabel.rectTransform.offsetMax, Is.EqualTo(new Vector2(-10f, -2f)));
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 248f)));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15));
                Assert.That(((RectTransform)choices[0].transform).sizeDelta, Is.EqualTo(new Vector2(270f, 36f)));
                Assert.That(((RectTransform)view.FinishButton.transform).sizeDelta, Is.EqualTo(new Vector2(320f, 36f)));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m09-ferry-legacy-layout" + suffix, 320, 800);

                // Return to portrait, complete boarding, and verify FinishButton geometry and commit.
                view.LayoutForViewportAspect(320f / 800f);
                view.Pager.FinishAll();
                view.ListenOrProceedButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.Completed));

                // The rescued family's real arrival includes separate Ruiya lines in
                // both languages. Advancing must keep that original copy through Refresh.
                Assert.That(session.Outcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
                string arrival = view.Pager.FullText;
                StringAssert.Contains(chinese ? "蕊亚" : "Ruiya", arrival);
                view.Pager.RevealPage();
                Assert.That(view.Pager.HasMorePages, Is.True, "The native Next assertion must not be skipped.");
                Assert.That(view.Pager.PageIndex, Is.Zero);
                var next = view.Pager.NextButton;
                var nextRect = (RectTransform)next.transform;
                var copy = view.Pager.PageText.rectTransform;
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(124f, 38f)));
                var nextLabel = next.GetComponentInChildren<Text>();
                Assert.That(nextLabel.fontSize, Is.EqualTo(24));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(nextLabel.rectTransform.offsetMin, Is.EqualTo(new Vector2(6f, 1f)));
                Assert.That(nextLabel.rectTransform.offsetMax, Is.EqualTo(new Vector2(-6f, -1f)));
                Assert.That(nextRect.anchoredPosition.y + nextRect.rect.height / 2f,
                    Is.LessThan(copy.anchoredPosition.y - copy.rect.height / 2f));
                Assert.That(view.FinishButton.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
                AssertNativePortraitEdges(canvas, new[] { next });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m09-ferry-portrait-arrival-reading" + suffix, 320, 800);
                next.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                Assert.That(view.Pager.FullText, Is.EqualTo(arrival));
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.Completed));
                Assert.That(deliveries, Is.Zero);

                view.Pager.FinishAll();
                var finishRect = (RectTransform)view.FinishButton.transform;
                Assert.That(finishRect.sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
                Assert.That(view.FinishButton.GetComponentInChildren<Text>().fontSize, Is.EqualTo(28));
                AssertNativePortraitEdges(canvas, new[] { view.FinishButton });
                view.FinishButton.onClick.Invoke();
                Assert.That(deliveries, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitEdges(Canvas canvas, Button[] controls)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("M09 ferry 320x800 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 800, 24);
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(320f / scaler.referenceResolution.x,
                    800f / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 800f &&
                        high.y - low.y > 2f, Is.True, button.name + " must fit the evidence viewport.");
                    foreach (float y in new[] { low.y + 1f, high.y - 1f })
                    {
                        data.position = new Vector2((low.x + high.x) * 0.5f, y);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        Assert.That(hits, Is.Not.Empty, button.name + " at y=" + y);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name + " at y=" + y);
                    }
                }
            }
            finally
            {
                RenderTexture.active = oldActive;
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                Canvas.ForceUpdateCanvases();
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probeObject);
            }
        }
    }
}
