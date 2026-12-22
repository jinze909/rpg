using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M08FirstWinchOrderViewLifecycleTests
    {
        private static M08FirstWinchOrderSession CompletedSession()
        {
            var session = new M08FirstWinchOrderSession();
            Assert.That(session.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(session.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(session.TryAssemble(), Is.True);
            Assert.That(session.TryTightenCable(), Is.True);
            Assert.That(session.TryTestLift(), Is.True);
            Assert.That(session.IsCompleted, Is.True);
            return session;
        }

        [Test]
        public void EffectiveInputLockProtectsPartsRecoverableFaultAndDepositDelivery()
        {
            var root = new GameObject("M08 winch effective input lock");
            string savedLanguage = RpgUiLocalization.Language;
            M08FirstWinchOrderView view = null;
            try
            {
                var session = new M08FirstWinchOrderSession();
                int deliveries = 0;
                bool hostReady = false;
                view = new M08FirstWinchOrderView(root.transform, session, completed =>
                {
                    deliveries++;
                    Assert.That(completed, Is.SameAs(session));
                    Assert.That(completed.WorkshopDepositEarned, Is.True);
                    if (!hostReady)
                        throw new InvalidOperationException("Host write interrupted");
                });
                var group = view.Panel.gameObject.AddComponent<CanvasGroup>();

                void AssertBlockedClicks()
                {
                    var stage = session.Stage;
                    bool gear = session.HasScrapGear, cable = session.HasDockCable;
                    int tension = session.CableTension, attempts = session.TestAttempts;
                    int faults = session.RecoverableFaults, before = deliveries;
                    bool deposit = session.WorkshopDepositEarned;
                    void InvokeAll()
                    {
                        view.PrimaryButton.onClick.Invoke();
                        view.SecondaryButton.onClick.Invoke();
                        view.ThirdButton.onClick.Invoke();
                        view.FinishButton.onClick.Invoke();
                    }

                    group.interactable = false;
                    InvokeAll();
                    group.interactable = true;
                    view.Panel.gameObject.SetActive(false);
                    InvokeAll();
                    view.Panel.gameObject.SetActive(true);

                    Assert.That(session.Stage, Is.EqualTo(stage));
                    Assert.That(session.HasScrapGear, Is.EqualTo(gear));
                    Assert.That(session.HasDockCable, Is.EqualTo(cable));
                    Assert.That(session.CableTension, Is.EqualTo(tension));
                    Assert.That(session.TestAttempts, Is.EqualTo(attempts));
                    Assert.That(session.RecoverableFaults, Is.EqualTo(faults));
                    Assert.That(session.WorkshopDepositEarned, Is.EqualTo(deposit));
                    Assert.That(deliveries, Is.EqualTo(before));
                }

                AssertBlockedClicks();
                view.PrimaryButton.onClick.Invoke();
                Assert.That(session.HasScrapGear, Is.True);
                AssertBlockedClicks();
                view.SecondaryButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.Assemble));
                AssertBlockedClicks();
                view.PrimaryButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.TestLift));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Body.text, Does.Contain("钢索现在偏松"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Body.text, Does.Contain("The cable is loose"));
                Assert.That(view.SecondaryButton.gameObject.activeSelf, Is.True);
                Assert.That(session.TestAttempts, Is.Zero);
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m08-winch-loose-cable");
                AssertBlockedClicks();
                view.PrimaryButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.RepairLooseCable));
                Assert.That(session.RecoverableFaults, Is.EqualTo(1));
                Assert.That(session.WorkshopDepositEarned, Is.False);
                AssertBlockedClicks();
                view.PrimaryButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.TestLift));
                Assert.That(view.Body.text, Does.Contain("The cable is tight"));
                Assert.That(view.SecondaryButton.gameObject.activeSelf, Is.False);
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m08-winch-ready-to-lift");
                AssertBlockedClicks();
                view.PrimaryButton.onClick.Invoke();
                Assert.That(session.TestAttempts, Is.EqualTo(2));
                Assert.That(session.WorkshopDepositEarned, Is.True);
                Assert.That(deliveries, Is.Zero);
                AssertBlockedClicks();
                Assert.Throws<InvalidOperationException>(() => view.FinishButton.onClick.Invoke());
                Assert.That(deliveries, Is.EqualTo(1));
                Assert.That(view.FinishButton.interactable, Is.True);
                hostReady = true;
                AssertBlockedClicks();
                view.FinishButton.onClick.Invoke();
                Assert.That(deliveries, Is.EqualTo(2));
                AssertBlockedClicks();
                view.FinishButton.onClick.Invoke();
                Assert.That(deliveries, Is.EqualTo(2));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedWinchDeliverySurvivesShortPortraitAndLocaleChangeWithoutDoubleDeposit()
        {
            var root = new GameObject("M08 short portrait finished winch delivery");
            string originalLocale = RpgUiLocalization.Language;
            float originalSpeed = RpgDialoguePager.CharactersPerSecond;
            M08FirstWinchOrderView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgDialoguePager.CharactersPerSecond = 40f;
                var session = CompletedSession();
                int deliveries = 0;
                view = new M08FirstWinchOrderView(root.transform, session, finished =>
                {
                    Assert.That(finished, Is.SameAs(session));
                    Assert.That(finished.WorkshopDepositEarned, Is.True);
                    deliveries++;
                });
                view.LayoutForViewportAspect(16f / 9f);
                int guard = 0;
                while (view.Pager.IsReading && guard++ < 64)
                    view.Pager.Continue();
                Assert.That(view.Pager.IsReading, Is.False);
                view.Pager.RevealPage();
                Assert.That(view.FinishButton.interactable && view.FinishButton.gameObject.activeInHierarchy, Is.True);

                view.LayoutForViewportAspect(320f / 568f);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.IsReading, Is.False, "Reflow must not re-lock delivery after reading.");
                Assert.That(view.FinishButton.interactable && view.FinishButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(deliveries, Is.Zero, "Switching language does not record delivery.");

                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    ClickShortPortraitDeliveryEdge(root, view.FinishButton);
                else
                    view.FinishButton.onClick.Invoke();

                Assert.That(deliveries, Is.EqualTo(1));
                view.LayoutForViewportAspect(16f / 9f);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.FinishButton.onClick.Invoke();
                Assert.That(deliveries, Is.EqualTo(1), "Reopen/reflow cannot write a second workshop deposit.");
            }
            finally
            {
                view?.Dispose();
                RpgDialoguePager.CharactersPerSecond = originalSpeed;
                RpgUiLocalization.SetLanguage(originalLocale);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ShortPortraitWinchControlsAndPagerReach44PxTouchFloorInChinese()
        {
            AssertShortPortraitWinchTouchTargets(RpgUiLocalization.Chinese);
        }

        [Test]
        public void ShortPortraitWinchControlsAndPagerReach44PxTouchFloorInEnglish()
        {
            AssertShortPortraitWinchTouchTargets(RpgUiLocalization.English);
        }

        private static void AssertShortPortraitWinchTouchTargets(string language)
        {
            var root = new GameObject("M08 winch short portrait 44px");
            string savedLanguage = RpgUiLocalization.Language;
            M08FirstWinchOrderView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = new M08FirstWinchOrderSession();
                view = new M08FirstWinchOrderView(root.transform, session, _ => { });
                view.LayoutForViewportAspect(320f / 568f);

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1040f)));
                Assert.That(((RectTransform)view.PrimaryButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 136f)));
                Assert.That(((RectTransform)view.SecondaryButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 136f)));
                Assert.That(((RectTransform)view.FinishButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 136f)));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta, Is.EqualTo(new Vector2(200f, 136f)));

                bool captureNative = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
                string locale = language == RpgUiLocalization.Chinese ? "zh" : "en";
                Canvas canvas = view.PrimaryButton.GetComponentInParent<Canvas>();
                void CaptureShort(string stage) => RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "m08-winch-short-" + stage + "-320x568-" + locale, 320, 568);
                if (view.Pager.IsReading && captureNative)
                {
                    AssertShortPortraitButtonTargets(root, new[] { view.Pager.NextButton });
                    CaptureShort("reading");
                }

                view.Pager.FinishAll();
                if (captureNative)
                {
                    AssertShortPortraitButtonTargets(root, new[] { view.PrimaryButton, view.SecondaryButton });
                    CaptureShort("choices");
                }

                // Switching short (320x568) <-> tall (320x800) portrait updates button heights
                // without rewinding a finished pager back into reading mode.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 764f)));
                Assert.That(((RectTransform)view.PrimaryButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
                Assert.That(view.Pager.IsReading, Is.False);

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1040f)));
                Assert.That(((RectTransform)view.PrimaryButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 136f)));
                Assert.That(view.Pager.IsReading, Is.False);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertShortPortraitButtonTargets(GameObject root, Button[] buttons)
        {
            const int width = 320, height = 568;
            var canvas = buttons[0].GetComponentInParent<Canvas>();
            var probe = new GameObject("M08 winch short portrait raycast", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 0);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var old = (canvas.renderMode, canvas.worldCamera, canvas.planeDistance, canvas.scaleFactor, scaler.enabled);
            var click = new PointerEventData(EventSystem.current ?? root.AddComponent<EventSystem>())
                { button = PointerEventData.InputButton.Left };
            try
            {
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                var result = new List<RaycastResult>();
                var raycaster = canvas.GetComponent<GraphicRaycaster>();
                foreach (var button in buttons)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 lower = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 upper = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(upper.y - lower.y + 0.001f, Is.GreaterThanOrEqualTo(44f), button.name);
                    Assert.That(lower.x >= 0f && upper.x <= width && lower.y >= 0f && upper.y <= height, Is.True, button.name);
                    foreach (float y in new[] { lower.y + 1f, upper.y - 1f })
                    {
                        click.position = new Vector2((lower.x + upper.x) * 0.5f, y);
                        result.Clear();
                        raycaster.Raycast(click, result);
                        Assert.That(result, Is.Not.Empty, button.name);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(result[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name);
                    }
                }
            }
            finally
            {
                (canvas.renderMode, canvas.worldCamera, canvas.planeDistance, canvas.scaleFactor, scaler.enabled) = old;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }

        private static void ClickShortPortraitDeliveryEdge(GameObject root, Button button)
        {
            const int width = 320, height = 568;
            var canvas = button.GetComponentInParent<Canvas>();
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m08-winch-short-delivery-zh", width, height);
            var probe = new GameObject("M08 delivery raycast", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 0);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var old = (canvas.renderMode, canvas.worldCamera, canvas.planeDistance, canvas.scaleFactor, scaler.enabled);
            var click = new PointerEventData(EventSystem.current ?? root.AddComponent<EventSystem>())
                { button = PointerEventData.InputButton.Left };
            try
            {
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Vector2 lower = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 upper = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                Assert.That(upper.y - lower.y + 0.001f, Is.GreaterThanOrEqualTo(44f));
                Assert.That(lower.x >= 0f && upper.x <= width && lower.y >= 0f && upper.y <= height, Is.True);
                var result = new List<RaycastResult>();
                var raycaster = canvas.GetComponent<GraphicRaycaster>();
                GameObject At(Vector2 point)
                {
                    click.position = point;
                    result.Clear();
                    raycaster.Raycast(click, result);
                    return result.Count == 0 ? null :
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(result[0].gameObject);
                }

                Assert.That(At(new Vector2((lower.x + upper.x) * 0.5f, lower.y - 1f)), Is.Not.SameAs(button.gameObject));
                Assert.That(At(new Vector2(lower.x + 2f, lower.y + 1f)), Is.SameAs(button.gameObject));
                GameObject hit = At(new Vector2(upper.x - 2f, lower.y + 1f));
                Assert.That(hit, Is.SameAs(button.gameObject));
                Assert.That(ExecuteEvents.Execute(hit, click, ExecuteEvents.pointerClickHandler), Is.True);
            }
            finally
            {
                (canvas.renderMode, canvas.worldCamera, canvas.planeDistance, canvas.scaleFactor, scaler.enabled) = old;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }

        [Test]
        public void DestroyingCoreChildControlDetachesLocaleAndBlocksClicks()
        {
            var root = new GameObject("M08 winch partial teardown");
            string savedLanguage = RpgUiLocalization.Language;
            M08FirstWinchOrderView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M08FirstWinchOrderSession();
                int deliveries = 0;

                view = new M08FirstWinchOrderView(root.transform, session, _ => deliveries++);
                Assert.That(view.IsDisposed, Is.False);

                // Destroy a core child control while leaving canvas and panel alive.
                UnityEngine.Object.DestroyImmediate(view.FinishButton.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => view.PrimaryButton.onClick.Invoke());
                Assert.That(session.HasScrapGear, Is.False);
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
        public void InvalidViewportAspectsAreIgnoredWithoutThrowing()
        {
            var root = new GameObject("M08 winch aspect guard");
            M08FirstWinchOrderView view = null;
            try
            {
                var session = new M08FirstWinchOrderSession();
                view = new M08FirstWinchOrderView(root.transform, session, _ => { });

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
            var root = new GameObject("M08 winch reentrant finish");
            M08FirstWinchOrderView view = null;
            try
            {
                var session = CompletedSession();
                int deliveries = 0;

                view = new M08FirstWinchOrderView(root.transform, session, _ =>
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
            var root = new GameObject("M08 winch dispose-then-throw");
            string savedLanguage = RpgUiLocalization.Language;
            M08FirstWinchOrderView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = CompletedSession();

                view = new M08FirstWinchOrderView(root.transform, session, _ =>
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
