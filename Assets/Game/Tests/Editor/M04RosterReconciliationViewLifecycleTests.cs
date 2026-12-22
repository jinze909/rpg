using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04RosterReconciliationViewLifecycleTests
    {
        [Test]
        public void DestroyingCoreChildControlMarksDisposedDetachesLocaleAndBlocksActions()
        {
            var root = new GameObject("M04 roster partial teardown");
            M04RosterReconciliationView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var ledger = new M04RosterLedger();
                ledger.AddEntry("dock-1", "Confirmed returnee", M04RosterStatus.ConfirmedAtDock);
                int finished = 0;
                int back = 0;

                view = new M04RosterReconciliationView(
                    root.transform, ledger, 1, _ => finished++, () => back++);
                Assert.That(view.IsDisposed, Is.False);

                // Destroy a core child control while leaving canvasObject and heading alive.
                UnityEngine.Object.DestroyImmediate(view.FinishButton.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => view.BookButton.onClick.Invoke());
                Assert.DoesNotThrow(() => view.BackButton.onClick.Invoke());
                Assert.Throws<ObjectDisposedException>(() => view.SetVerifiedBerths(2));

                Assert.That(ledger.BookedCount, Is.Zero);
                Assert.That(finished, Is.Zero);
                Assert.That(back, Is.Zero);
                Assert.DoesNotThrow(() => view.Dispose());
                Assert.That(view.IsDisposed, Is.True);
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
            var root = new GameObject("M04 roster aspect guard");
            M04RosterReconciliationView view = null;
            try
            {
                var ledger = new M04RosterLedger();
                view = new M04RosterReconciliationView(
                    root.transform, ledger, 1, _ => { }, () => { });

                view.LayoutForViewportAspect(16f / 9f);
                Vector3 expectedScale = view.Summary.transform.parent.localScale;

                foreach (float badAspect in new[]
                {
                    0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity
                })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(badAspect));
                    Assert.That(view.Summary.transform.parent.localScale, Is.EqualTo(expectedScale));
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
        public void ThrowingOnFinishedAfterDisposingViewDoesNotResurrectView()
        {
            var root = new GameObject("M04 roster dispose-then-throw finish");
            M04RosterReconciliationView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var ledger = new M04RosterLedger();
                ledger.AddEntry("dock-1", "Confirmed returnee", M04RosterStatus.ConfirmedAtDock);

                view = new M04RosterReconciliationView(
                    root.transform, ledger, 1, _ =>
                    {
                        view.Dispose();
                        throw new InvalidOperationException("Host disposed view before throwing");
                    }, () => { });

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
        public void ThrowingOnBackAfterDisposingViewDoesNotResurrectView()
        {
            var root = new GameObject("M04 roster dispose-then-throw back");
            M04RosterReconciliationView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var ledger = new M04RosterLedger();
                ledger.AddEntry("dock-1", "Confirmed returnee", M04RosterStatus.ConfirmedAtDock);

                view = new M04RosterReconciliationView(
                    root.transform, ledger, 1, _ => { }, () =>
                    {
                        view.Dispose();
                        throw new InvalidOperationException("Host disposed view before throwing on back");
                    });

                Assert.Throws<InvalidOperationException>(() =>
                    view.BackButton.onClick.Invoke());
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
        public void PortraitViewportAdaptsRosterReconciliationAndRestoresLandscapeInChinese()
        {
            AssertPortraitViewportAdaptsAndRestoresLandscape(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void PortraitViewportAdaptsRosterReconciliationAndRestoresLandscapeInEnglish()
        {
            AssertPortraitViewportAdaptsAndRestoresLandscape(RpgUiLocalization.English, "-en");
        }

        private static void AssertPortraitViewportAdaptsAndRestoresLandscape(
            string language, string suffix)
        {
            var root = new GameObject("M04 roster portrait test" + suffix);
            M04RosterReconciliationView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var ledger = new M04RosterLedger();
                ledger.AddEntry("dead-1", language == RpgUiLocalization.Chinese ? "陈砚" : "Chen Yan",
                    M04RosterStatus.ListedDead);
                ledger.MarkConfirmedAtDock("dead-1");
                ledger.AddEntry("booked-1", language == RpgUiLocalization.Chinese ? "周明" : "Zhou Ming",
                    M04RosterStatus.ConfirmedAtDock);
                ledger.AddEntry("booked-2", language == RpgUiLocalization.Chinese ? "林安" : "Lin An",
                    M04RosterStatus.ConfirmedAtDock);
                Assert.That(ledger.TryBookForVoyage("booked-1", 2), Is.True);
                Assert.That(ledger.TryBookForVoyage("booked-2", 2), Is.True);

                int completions = 0;
                view = new M04RosterReconciliationView(
                    root.transform, ledger, 1, _ => completions++, () => { });

                Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
                Button[] allButtons =
                {
                    view.PrevButton,
                    view.NextButton,
                    view.ConfirmDockButton,
                    view.ResolveRollButton,
                    view.BookButton,
                    view.UnbookButton,
                    view.DeclineButton,
                    view.FinishButton,
                    view.BackButton
                };

                (Text label, int minRenderedPx, string fieldName)[] allLabels =
                {
                    (view.Heading, 10, "heading"),
                    (view.Summary, 9, "summary"),
                    (view.SelectedDetails, 9, "selectedDetails"),
                    (view.PrevButton.GetComponentInChildren<Text>(), 9, "prevLabel"),
                    (view.NextButton.GetComponentInChildren<Text>(), 9, "nextLabel"),
                    (view.ConfirmDockButton.GetComponentInChildren<Text>(), 9, "confirmDockLabel"),
                    (view.ResolveRollButton.GetComponentInChildren<Text>(), 9, "resolveRollLabel"),
                    (view.BookButton.GetComponentInChildren<Text>(), 9, "bookLabel"),
                    (view.UnbookButton.GetComponentInChildren<Text>(), 9, "unbookLabel"),
                    (view.DeclineButton.GetComponentInChildren<Text>(), 9, "declineLabel"),
                    (view.FinishButton.GetComponentInChildren<Text>(), 9, "finishLabel"),
                    (view.BackButton.GetComponentInChildren<Text>(), 9, "backLabel")
                };

                // Portrait state 1: dead-roll discrepancy + overbooked summary.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1480f)));
                Assert.That(view.ResolveRollButton.interactable, Is.True);
                Assert.That(view.FinishButton.interactable, Is.False);
                AssertNativePortraitRender(canvas, allButtons, allLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-roster-portrait-discrepancy" + suffix, 320, 800);

                // Resolve discrepancy and unbook excess berth in portrait mode.
                view.ResolveRollButton.onClick.Invoke();
                view.NextButton.onClick.Invoke();
                view.UnbookButton.onClick.Invoke();
                Assert.That(view.FinishButton.interactable, Is.True);
                AssertNativePortraitRender(canvas, allButtons, allLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-roster-portrait-ready" + suffix, 320, 800);

                // Restore landscape layout cleanly and verify authored geometry.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
                Assert.That(view.Heading.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 215f)));
                Assert.That(view.Heading.rectTransform.sizeDelta, Is.EqualTo(new Vector2(840f, 42f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(23));
                Assert.That(view.RosterIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-382f, 108f)));
                Assert.That(view.RosterIcon.rectTransform.sizeDelta, Is.EqualTo(new Vector2(68f, 68f)));
                Assert.That(view.Summary.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(44f, 150f)));
                Assert.That(view.Summary.rectTransform.sizeDelta, Is.EqualTo(new Vector2(752f, 72f)));
                Assert.That(view.Summary.fontSize, Is.EqualTo(17));
                Assert.That(view.SelectedDetails.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(44f, 52f)));
                Assert.That(view.SelectedDetails.rectTransform.sizeDelta, Is.EqualTo(new Vector2(752f, 108f)));
                Assert.That(view.SelectedDetails.fontSize, Is.EqualTo(18));
                Assert.That(((RectTransform)view.PrevButton.transform).anchoredPosition, Is.EqualTo(new Vector2(-290f, -38f)));
                Assert.That(((RectTransform)view.NextButton.transform).anchoredPosition, Is.EqualTo(new Vector2(290f, -38f)));
                Assert.That(((RectTransform)view.ConfirmDockButton.transform).anchoredPosition, Is.EqualTo(new Vector2(-280f, -92f)));
                Assert.That(((RectTransform)view.ResolveRollButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -92f)));
                Assert.That(((RectTransform)view.DeclineButton.transform).anchoredPosition, Is.EqualTo(new Vector2(280f, -92f)));
                Assert.That(((RectTransform)view.BookButton.transform).anchoredPosition, Is.EqualTo(new Vector2(-210f, -146f)));
                Assert.That(((RectTransform)view.UnbookButton.transform).anchoredPosition, Is.EqualTo(new Vector2(210f, -146f)));
                Assert.That(((RectTransform)view.FinishButton.transform).anchoredPosition, Is.EqualTo(new Vector2(-210f, -206f)));
                Assert.That(((RectTransform)view.BackButton.transform).anchoredPosition, Is.EqualTo(new Vector2(210f, -206f)));
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-roster-legacy-layout" + suffix, 960, 540);

                // Return to portrait and complete reconciliation cleanly.
                view.LayoutForViewportAspect(320f / 800f);
                view.FinishButton.onClick.Invoke();
                Assert.That(completions, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels)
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
            var probeObject = new GameObject("M04Roster 320x800 canvas raycast", typeof(Camera));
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
                        high.y - low.y >= 23.5f, Is.True, button.name + " must fit the evidence viewport.");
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

                foreach (var (label, minRenderedPx, fieldName) in labels)
                {
                    var actual = label.cachedTextGenerator;
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * canvas.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        fieldName + " rendered font size must reach portrait readability floor.");
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit
                        ? Mathf.RoundToInt(renderedFontPx / settings.scaleFactor)
                        : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var unclipped = new TextGenerator();
                    Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, fieldName);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0), fieldName);
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        fieldName + " must render unclipped at portrait size.");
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
