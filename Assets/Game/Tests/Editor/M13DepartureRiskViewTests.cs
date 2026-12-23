using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class M13DepartureRiskViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        [Test]
        public void UnpreparedRouteBAndCStayDisabledUntilWarningAndConsentOrPrepCompleted()
        {
            var root = new GameObject("M13 view risk gate");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            M13DepartureRiskView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M13DepartureRiskSession(safetyPreparationComplete: false);
                view = new M13DepartureRiskView(root.transform, session, route =>
                {
                    Assert.That(session.TryConfirmDeparture(route, read, write), Is.True);
                });

                Assert.That(view.RouteAButton.interactable, Is.True);
                Assert.That(view.RouteBButton.interactable, Is.False);
                Assert.That(view.RouteCButton.interactable, Is.False);
                Assert.That(view.AcceptRiskConsentButton.gameObject.activeSelf, Is.False);

                session.DeliverQiQueWarning();
                view.Refresh();
                Assert.That(view.AcceptRiskConsentButton.gameObject.activeSelf, Is.True);
                Assert.That(view.RouteCButton.interactable, Is.False);

                view.AcceptRiskConsentButton.onClick.Invoke();
                Assert.That(view.RouteCButton.interactable, Is.True);
                Assert.That(view.RouteBButton.interactable, Is.False,
                    "Route B still requires 3-bell reverse signal agreement.");

                view.RouteCButton.onClick.Invoke();
                Assert.That(session.IsDeparted, Is.True);
                Assert.That(session.ConfirmedRoute, Is.EqualTo(M13ApproachRoute.RouteCOldCanalNightRun));
                Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? saved), Is.True);
                Assert.That(saved.Value.CanAyuanSufferHighRiskOutcome, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NarrowChartTableKeepsConsentSeparateAndRoutesLockedUntilEarned()
        {
            var root = new GameObject("M13 portrait chart table proof");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    var values = new Dictionary<string, int>();
                    Func<string, int> read = Reader(values);
                    var session = new M13DepartureRiskSession();
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                    int writes = 0;
                    using (var view = new M13DepartureRiskView(root.transform, session, route =>
                        Assert.That(session.TryConfirmDeparture(route, read, (key, value) =>
                        {
                            values[key] = value;
                            writes++;
                        }), Is.True)))
                    {
                        Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                        var prep = new[] { view.CompletePrepButton, view.AgreeThreeBellsButton, view.AcceptRiskConsentButton };
                        var routes = new[] { view.RouteAButton, view.RouteBButton, view.RouteCButton };
                        view.LayoutForViewportAspect(320f / 800f);
                        session.DeliverQiQueWarning();
                        view.Refresh();
                        view.Pager.RevealPage();
                        Assert.That(view.Pager.HasMorePages, Is.True);
                        string fullWarning = view.Pager.FullText;
                        Assert.That(fullWarning, Does.Contain(language == RpgUiLocalization.Chinese
                            ? "会有人回不来" : "won't come back"));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                        var body = view.Pager.PageText.rectTransform;
                        var next = (RectTransform)view.Pager.NextButton.transform;
                        Assert.That(next.anchoredPosition.y + next.rect.yMax,
                            Is.LessThan(body.anchoredPosition.y + body.rect.yMin));
                        Assert.That(view.AcceptRiskConsentButton.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
                        TapPortraitButton(canvas, view.AcceptRiskConsentButton, expectedInteractable: false);
                        Assert.That(session.ExplicitHighRiskConsent, Is.False, "A read-locked row cannot consent.");
                        Assert.That(writes, Is.Zero, "The locked consent row cannot hit a departure action.");
                        Assert.That(session.SafetyPreparationComplete || session.ThreeBellReverseSignalAgreed, Is.False);
                        var nextButton = view.Pager.NextButton;
                        var nextCaption = nextButton.GetComponentInChildren<Text>(true);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(next.rect.size, Is.EqualTo(new Vector2(124f, 72f)),
                            "The portrait pager needs a 24-pixel tall real target at 320px width.");
                        Assert.That(nextCaption.fontSize, Is.EqualTo(30));
                        Vector2 captionSize = nextCaption.rectTransform.rect.size;
                        Assert.That(captionSize, Is.EqualTo(new Vector2(116f, 42f)));
                        Assert.That(nextCaption.raycastTarget, Is.False);
                        Assert.That(nextCaption.text, Does.Match(@"^▼ \d+/\d+$"));
                        var captionBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                            view.Panel, nextCaption.rectTransform);
                        var pageBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(view.Panel, body);
                        var prepBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                            view.Panel, (RectTransform)prep[0].transform);
                        Assert.That(captionBounds.max.y, Is.LessThan(pageBounds.min.y));
                        Assert.That(captionBounds.min.y, Is.GreaterThan(prepBounds.max.y));
                        var nextBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(view.Panel, next);
                        Assert.That(nextBounds.min.y, Is.GreaterThan(prepBounds.max.y),
                            "The expanded target cannot cover the top preparation action.");
                        Assert.That(view.Panel.rect.Contains(captionBounds.min, true) &&
                            view.Panel.rect.Contains(captionBounds.max, true), Is.True);
                        int EffectiveFontSize(Vector2 dimensions)
                        {
                            var settings = nextCaption.GetGenerationSettings(dimensions);
                            settings.scaleFactor = 1f;
                            Assert.That(settings.resizeTextForBestFit, Is.True);
                            using (var generator = new TextGenerator())
                            {
                                Assert.That(generator.Populate(nextCaption.text, settings), Is.True);
                                return generator.fontSizeUsedForBestFit;
                            }
                        }
                        int oldEffective = EffectiveFontSize(new Vector2(104f, 34f));
                        int currentEffective = EffectiveFontSize(captionSize);
                        Assert.That(currentEffective, Is.GreaterThan(oldEffective),
                            "The actual best-fit size must grow, not only the authored ceiling.");
                        // Same page, caption, and footer alpha in the previous label rectangle.
                        RectTransform captionRect = nextCaption.rectTransform;
                        Vector2 grownMin = captionRect.offsetMin;
                        Vector2 grownMax = captionRect.offsetMax;
                        try
                        {
                            captionRect.offsetMin = new Vector2(10f, 36f);
                            captionRect.offsetMax = new Vector2(-10f, -2f);
                            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                "m13-chart-portrait-reading-label-control" + suffix, 320, 800);
                        }
                        finally
                        {
                            captionRect.offsetMin = grownMin;
                            captionRect.offsetMax = grownMax;
                        }
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m13-chart-portrait-reading" + suffix, 320, 800);

                        Assert.That(view.Pager.PageIndex, Is.Zero);
                        TapPortraitButton(canvas, nextButton, expectedInteractable: true);
                        Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                        Assert.That(view.Pager.FullText, Is.EqualTo(fullWarning));
                        Assert.That(session.ExplicitHighRiskConsent, Is.False);
                        Assert.That(writes, Is.Zero);
                        view.Pager.FinishAll();
                        Assert.That(view.AcceptRiskConsentButton.IsInteractable(), Is.True);
                        Assert.That(view.RouteAButton.IsInteractable(), Is.True);
                        Assert.That(view.RouteBButton.IsInteractable(), Is.False);
                        Assert.That(view.RouteCButton.IsInteractable(), Is.False);
                        string locked = language == RpgUiLocalization.Chinese ? "（未解锁）" : " [locked]";
                        Text towerCaption = view.RouteBButton.GetComponentInChildren<Text>();
                        Text canalCaption = view.RouteCButton.GetComponentInChildren<Text>();
                        StringAssert.EndsWith(locked, towerCaption.text);
                        StringAssert.EndsWith(locked, canalCaption.text);
                        foreach (Button action in new[] {
                            prep[0], prep[1], view.AcceptRiskConsentButton,
                            view.RouteAButton, view.RouteBButton, view.RouteCButton })
                        {
                            Text caption = action.GetComponentInChildren<Text>(true);
                            var settings = caption.GetGenerationSettings(caption.rectTransform.rect.size);
                            settings.scaleFactor = 1f;
                            Assert.That(caption.fontSize, Is.EqualTo(34));
                            Assert.That(caption.resizeTextMaxSize, Is.EqualTo(34));
                            Assert.That(caption.preferredWidth,
                                Is.LessThanOrEqualTo(caption.rectTransform.rect.width),
                                caption.text);
                            Assert.That(caption.preferredHeight,
                                Is.LessThanOrEqualTo(caption.rectTransform.rect.height),
                                caption.text);
                            using (var generator = new TextGenerator())
                            {
                                Assert.That(generator.Populate(caption.text, settings), Is.True, caption.text);
                                if (settings.resizeTextForBestFit)
                                    Assert.That(generator.fontSizeUsedForBestFit, Is.GreaterThan(28),
                                        caption.text + " still shrinks to the previous portrait ceiling.");
                            }
                        }
                        var lockedInk = new Color(0.98f, 0.80f, 0.53f, 1f);
                        Assert.That(view.RouteAButton.GetComponentInChildren<Text>().color,
                            Is.EqualTo(RpgUiTheme.CardInkColor));
                        Assert.That(towerCaption.color, Is.EqualTo(lockedInk));
                        Assert.That(canalCaption.color, Is.EqualTo(lockedInk));
                        Assert.That(towerCaption.preferredWidth, Is.LessThanOrEqualTo(towerCaption.rectTransform.rect.width));
                        Assert.That(canalCaption.preferredWidth, Is.LessThanOrEqualTo(canalCaption.rectTransform.rect.width));
                        float bottom = next.anchoredPosition.y + next.rect.yMin;
                        foreach (Button button in new[] { prep[0], prep[1], prep[2], routes[0], routes[1], routes[2] })
                        {
                            var rect = (RectTransform)button.transform;
                            Assert.That(rect.rect.height / 3f, Is.EqualTo(24f).Within(0.1f));
                            Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f, Is.LessThan(bottom));
                            bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                        }
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m13-chart-portrait-locked" + suffix, 320, 800);

                        view.LayoutForViewportAspect(16f / 9f);
                        view.Pager.FinishAll();
                        Assert.That(view.Pager.FullText, Is.EqualTo(fullWarning));
                        Assert.That(((RectTransform)view.AcceptRiskConsentButton.transform).sizeDelta,
                            Is.EqualTo(new Vector2(272f, 34f)));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15));
                        Assert.That(nextCaption.fontSize, Is.EqualTo(14));
                        Assert.That(next.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                        Assert.That(next.rect.size, Is.EqualTo(new Vector2(64f, 26f)));
                        Assert.That(nextCaption.rectTransform.rect.size, Is.EqualTo(new Vector2(44f, 22f)));
                        StringAssert.DoesNotContain(locked, towerCaption.text);
                        StringAssert.DoesNotContain(locked, canalCaption.text);
                        Assert.That(towerCaption.color, Is.EqualTo(RpgUiTheme.CardInkColor));
                        Assert.That(canalCaption.color, Is.EqualTo(RpgUiTheme.CardInkColor));
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m13-chart-legacy-layout" + suffix, 320, 800);

                        view.LayoutForViewportAspect(320f / 800f);
                        view.Pager.FinishAll();
                        TapPortraitButton(canvas, view.RouteCButton, expectedInteractable: false);
                        Assert.That(writes, Is.Zero);
                        Assert.That(session.IsDeparted, Is.False);
                        Assert.That(session.ExplicitHighRiskConsent, Is.False, "A locked route cannot hit consent.");
                        Assert.That(session.SafetyPreparationComplete || session.ThreeBellReverseSignalAgreed, Is.False);
                        TapPortraitButton(canvas, view.AcceptRiskConsentButton, expectedInteractable: true);
                        view.Pager.FinishAll();
                        Assert.That(session.ExplicitHighRiskConsent, Is.True);
                        Assert.That(view.RouteBButton.IsInteractable(), Is.False);
                        Assert.That(view.RouteCButton.IsInteractable(), Is.True);
                        StringAssert.EndsWith(locked, towerCaption.text);
                        StringAssert.DoesNotContain(locked, canalCaption.text);
                        Assert.That(towerCaption.color, Is.EqualTo(lockedInk));
                        Assert.That(canalCaption.color, Is.EqualTo(RpgUiTheme.CardInkColor));
                        Assert.That(writes, Is.Zero, "Consent is not departure.");
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m13-chart-portrait-consented" + suffix, 320, 800);
                        view.LayoutForViewportAspect(320f / 568f);
                        view.Pager.FinishAll();
                        Assert.That(session.ExplicitHighRiskConsent, Is.True);
                        Assert.That(session.IsDeparted, Is.False);
                        Assert.That(writes, Is.Zero, "Short portrait reflow must not depart or persist consent alone.");
                        string switched = language == RpgUiLocalization.Chinese
                            ? RpgUiLocalization.English : RpgUiLocalization.Chinese;
                        string switchedLocked = RpgUiLocalization.Get("m13.departure_risk.route.locked", switched);
                        RpgUiLocalization.SetLanguage(switched);
                        Assert.That(view.Pager.IsReading, Is.False, "The risk warning was already read.");
                        StringAssert.EndsWith(switchedLocked, towerCaption.text);
                        StringAssert.DoesNotContain(switchedLocked, canalCaption.text);
                        Assert.That(canalCaption.text, Is.EqualTo(
                            RpgUiLocalization.Get("m13.departure_risk.route.c", switched)));
                        Assert.That(session.ExplicitHighRiskConsent, Is.True);
                        Assert.That(session.IsDeparted, Is.False);
                        Assert.That(writes, Is.Zero, "Translating an approved chart must not depart.");
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            "m13-chart-short-portrait-consented-switch-from" + suffix, 320, 568);
                        RpgUiLocalization.SetLanguage(language);
                        Assert.That(view.Pager.IsReading, Is.False);
                        TapPortraitButton(canvas, view.RouteBButton, expectedInteractable: false, viewportHeight: 568);
                        Assert.That(writes, Is.Zero, "The adjacent locked row must not leak a route press.");
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m13-chart-short-portrait-consented" + suffix, 320, 568);
                        TapPortraitButton(canvas, view.RouteCButton, expectedInteractable: true,
                            expectedHeight: 44f, viewportHeight: 568);
                        Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? saved), Is.True);
                        Assert.That(saved.HasValue, Is.True);
                        Assert.That(session.ConfirmedRoute, Is.EqualTo(M13ApproachRoute.RouteCOldCanalNightRun));
                        Assert.That(saved.Value.CanAyuanSufferHighRiskOutcome, Is.True);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MissingLayoutChildRetiresTheChartTableOnResize()
        {
            foreach (string child in new[] { "border", "backing", "next", "next-label" })
            {
                var root = new GameObject("M13 missing portrait child");
                try
                {
                    using (var view = new M13DepartureRiskView(root.transform, new M13DepartureRiskSession(), _ => { }))
                    {
                        view.LayoutForViewportAspect(16f / 9f);
                        GameObject missing = child == "border" ? view.Panel.Find("M13 departure border").gameObject :
                            child == "backing" ? view.Panel.Find("M13 departure backing").gameObject :
                            child == "next" ? view.Pager.NextButton.gameObject :
                            view.Pager.NextButton.GetComponentInChildren<Text>(true).gameObject;
                        UnityEngine.Object.DestroyImmediate(missing);
                        Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f), child);
                        Assert.That(view.IsDisposed, Is.True, child);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static void TapPortraitButton(Canvas canvas, Button button, bool expectedInteractable,
            float expectedHeight = 24f, int viewportHeight = 800)
        {
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            // Null renderers can prove click semantics but not screen geometry; the native artifact gate checks that.
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.That(button.isActiveAndEnabled && button.IsInteractable(), Is.EqualTo(expectedInteractable));
                ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
                return;
            }

            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var priorMode = canvas.renderMode;
            var priorCamera = canvas.worldCamera;
            float priorDistance = canvas.planeDistance;
            float priorScale = canvas.scaleFactor;
            bool priorScaler = scaler.enabled;
            var priorTarget = RenderTexture.active;
            var probe = new GameObject("M13 phone pointer probe", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, viewportHeight, 24);
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(320f / scaler.referenceResolution.x, viewportHeight / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var result = new List<RaycastResult>();
                var rect = (RectTransform)button.transform;
                GameObject Receiver(Vector2 at)
                {
                    data.position = at;
                    result.Clear();
                    raycaster.Raycast(data, result);
                    return result.Count == 0 ? null :
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(result[0].gameObject);
                }
                Vector2 center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
                if (expectedInteractable)
                {
                    var corners = new Vector3[4];
                    rect.GetWorldCorners(corners);
                    Vector2 topLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[1]);
                    Vector2 bottomRight = RectTransformUtility.WorldToScreenPoint(camera, corners[3]);
                    Assert.That(topLeft.x >= 0f && bottomRight.x <= 320f && bottomRight.y >= 0f && topLeft.y <= viewportHeight,
                        Is.True, button.name);
                    Assert.That(topLeft.y - bottomRight.y, Is.EqualTo(expectedHeight).Within(0.5f), button.name);
                    Assert.That(Receiver(new Vector2(center.x, topLeft.y - 1f)), Is.SameAs(button.gameObject));
                    GameObject edge = Receiver(new Vector2(center.x, bottomRight.y + 1f));
                    Assert.That(edge, Is.SameAs(button.gameObject), "The actual portrait raycast must reach the intended action at its edge.");
                    Assert.That(ExecuteEvents.Execute(edge, data, ExecuteEvents.pointerClickHandler), Is.True);
                    return;
                }

                GameObject receiver = Receiver(center);
                if (receiver != null)
                {
                    // A disabled button can still be hit. Dispatch whatever actually received the tap
                    // so a neighboring action cannot slip through without exercising its handler.
                    if (receiver == button.gameObject)
                        Assert.That(button.IsInteractable(), Is.False);
                    ExecuteEvents.Execute(receiver, data, ExecuteEvents.pointerClickHandler);
                }
            }
            finally
            {
                RenderTexture.active = priorTarget;
                canvas.renderMode = priorMode;
                canvas.worldCamera = priorCamera;
                canvas.planeDistance = priorDistance;
                scaler.enabled = priorScaler;
                canvas.scaleFactor = priorScale;
                camera.targetTexture = null;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probe);
                Canvas.ForceUpdateCanvases();
            }
        }

        [Test]
        public void RiskWarningNamesBothConsequencesBeforeConsentInBothLanguages()
        {
            var root = new GameObject("M13 explicit risk disclosure");
            string previousLanguage = RpgUiLocalization.Language;
            M13DepartureRiskView view = null;
            using (new ChoiceConsequencesSetting(true))
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M13DepartureRiskSession();
                view = new M13DepartureRiskView(root.transform, session, _ => { },
                    onPreparationVerificationRequested: () => session.TryConfirmSafetyPreparation(true));
                Assert.That(view.AcceptRiskConsentButton.gameObject.activeSelf, Is.False);

                session.DeliverQiQueWarning();
                view.Refresh();
                Assert.That(view.Summary.text, Does.Contain("badly injured"));
                Assert.That(view.Summary.text, Does.Contain("never return"));
                Assert.That(view.RouteCButton.interactable, Is.False);
                Assert.That(session.ExplicitHighRiskConsent, Is.False);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Summary.text, Does.Contain("重伤离船"));
                Assert.That(view.Summary.text, Does.Contain("再也回不来"));
                view.AcceptRiskConsentButton.onClick.Invoke();
                Assert.That(session.ExplicitHighRiskConsent, Is.True);
                Assert.That(view.RouteCButton.interactable, Is.True);
                Assert.That(view.Summary.text, Does.Contain("再也回不来"));

                view.CompletePrepButton.onClick.Invoke();
                Assert.That(session.ExplicitHighRiskConsent, Is.False);
                Assert.That(view.Summary.text, Does.Not.Contain("再也回不来"));
                Assert.That(view.AcceptRiskConsentButton.gameObject.activeSelf, Is.False);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChoiceConsequencesToggleControlsRiskSummaryOutcomeSpoilers()
        {
            var root = new GameObject("M13 choice consequences toggle");
            string previousLanguage = RpgUiLocalization.Language;
            M13DepartureRiskView view = null;
            using (new ChoiceConsequencesSetting(false))
            {
                try
                {
                    var session = new M13DepartureRiskSession();
                    view = new M13DepartureRiskView(root.transform, session, _ => { });
                    session.DeliverQiQueWarning();
                    view.Refresh();

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(view.Summary.text, Does.Contain("会有人回不来"));
                    Assert.That(view.Summary.text, Does.Not.Contain("重伤离船"));
                    Assert.That(view.Summary.text, Does.Not.Contain("再也回不来"));

                    RpgChoiceConsequences.Set(true);
                    Assert.That(view.Summary.text, Does.Contain("重伤离船"));
                    Assert.That(view.Summary.text, Does.Contain("再也回不来"));

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(view.Summary.text, Does.Contain("badly injured"));
                    Assert.That(view.Summary.text, Does.Contain("never return"));

                    RpgChoiceConsequences.Set(false);
                    Assert.That(view.Summary.text, Does.Contain("won't come back"));
                    Assert.That(view.Summary.text, Does.Not.Contain("badly injured"));
                    Assert.That(view.Summary.text, Does.Not.Contain("never return"));

                    view.AcceptRiskConsentButton.onClick.Invoke();
                    Assert.That(view.Summary.text, Does.Not.Contain("badly injured"));
                    Assert.That(view.Summary.text, Does.Not.Contain("never return"));

                    RpgChoiceConsequences.Set(true);
                    Assert.That(view.Summary.text, Does.Contain("badly injured"));
                    Assert.That(view.Summary.text, Does.Contain("never return"));

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(view.Summary.text, Does.Contain("重伤离船"));
                    RpgChoiceConsequences.Set(false);
                    Assert.That(view.Summary.text, Does.Not.Contain("重伤离船"));
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void RouteBUnlocksAfterSafetyPrepAndThreeBellAgreementAndSettlesOnce()
        {
            var root = new GameObject("M13 view route B");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M13DepartureRiskView view = null;
            try
            {
                var session = new M13DepartureRiskSession(safetyPreparationComplete: false);
                int saves = 0;
                view = new M13DepartureRiskView(root.transform, session, route =>
                {
                    saves++;
                    Assert.That(session.TryConfirmDeparture(route, read, write), Is.True);
                }, onPreparationVerificationRequested: () => session.TryConfirmSafetyPreparation(true));

                view.CompletePrepButton.onClick.Invoke();
                Assert.That(view.RouteCButton.interactable, Is.True);
                Assert.That(view.RouteBButton.interactable, Is.False);

                view.AgreeThreeBellsButton.onClick.Invoke();
                Assert.That(view.RouteBButton.interactable, Is.True);

                view.RouteBButton.onClick.Invoke();
                view.RouteBButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(view.RouteBButton.gameObject.activeSelf, Is.False);
                Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? saved), Is.True);
                Assert.That(saved.Value.CanAyuanSufferHighRiskOutcome, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EffectiveInputLockBlocksPreparationSignalAndSafeDeparture()
        {
            var root = new GameObject("M13 safe departure input lock");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M13DepartureRiskView view = null;
            try
            {
                var session = new M13DepartureRiskSession();
                int saves = 0;
                view = new M13DepartureRiskView(root.transform, session, route =>
                {
                    saves++;
                    Assert.That(session.TryConfirmDeparture(route, read, write), Is.True);
                }, onPreparationVerificationRequested: () => session.TryConfirmSafetyPreparation(true));
                var group = view.Panel.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                Assert.That(view.CompletePrepButton.IsInteractable(), Is.False);
                view.CompletePrepButton.onClick.Invoke();
                view.AgreeThreeBellsButton.onClick.Invoke();
                view.RouteAButton.onClick.Invoke();
                Assert.That(session.SafetyPreparationComplete, Is.False);
                Assert.That(session.ThreeBellReverseSignalAgreed, Is.False);
                Assert.That(saves, Is.Zero);

                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.CompletePrepButton.onClick.Invoke();
                view.AgreeThreeBellsButton.onClick.Invoke();
                view.RouteAButton.onClick.Invoke();
                Assert.That(session.SafetyPreparationComplete, Is.False);
                Assert.That(session.ThreeBellReverseSignalAgreed, Is.False);
                Assert.That(saves, Is.Zero);

                view.Panel.gameObject.SetActive(true);
                view.CompletePrepButton.onClick.Invoke();
                view.AgreeThreeBellsButton.onClick.Invoke();
                Assert.That(session.SafetyPreparationComplete, Is.True);
                Assert.That(session.ThreeBellReverseSignalAgreed, Is.True);

                group.interactable = false;
                view.RouteAButton.onClick.Invoke();
                view.RouteBButton.onClick.Invoke();
                view.RouteCButton.onClick.Invoke();
                Assert.That(saves, Is.Zero);
                Assert.That(session.IsDeparted, Is.False);
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.RouteBButton.onClick.Invoke();
                view.RouteCButton.onClick.Invoke();
                Assert.That(saves, Is.Zero);

                view.Panel.gameObject.SetActive(true);
                view.RouteBButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(session.ConfirmedRoute, Is.EqualTo(M13ApproachRoute.RouteBBellTowerAssault));
                Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? saved), Is.True);
                Assert.That(saved.Value.CanAyuanSufferHighRiskOutcome, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EffectiveInputLockBlocksExplicitRiskConsentAndHighRiskDeparture()
        {
            var root = new GameObject("M13 high risk consent input lock");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M13DepartureRiskView view = null;
            try
            {
                var session = new M13DepartureRiskSession();
                int saves = 0;
                view = new M13DepartureRiskView(root.transform, session, route =>
                {
                    saves++;
                    Assert.That(session.TryConfirmDeparture(route, read, write), Is.True);
                });
                session.DeliverQiQueWarning();
                view.Refresh();
                var group = view.Panel.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                view.AcceptRiskConsentButton.onClick.Invoke();
                Assert.That(session.ExplicitHighRiskConsent, Is.False);
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.AcceptRiskConsentButton.onClick.Invoke();
                Assert.That(session.ExplicitHighRiskConsent, Is.False);
                view.Panel.gameObject.SetActive(true);
                view.RouteCButton.onClick.Invoke();
                Assert.That(saves, Is.Zero);

                view.AcceptRiskConsentButton.onClick.Invoke();
                Assert.That(session.ExplicitHighRiskConsent, Is.True);
                group.interactable = false;
                view.RouteCButton.onClick.Invoke();
                Assert.That(saves, Is.Zero);
                Assert.That(session.IsDeparted, Is.False);
                group.interactable = true;
                view.RouteCButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(session.ConfirmedRoute, Is.EqualTo(M13ApproachRoute.RouteCOldCanalNightRun));
                Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? saved), Is.True);
                Assert.That(saved.Value.CanAyuanSufferHighRiskOutcome, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedDepartureSaveRetainsRouteButtonsForCleanRetry()
        {
            var root = new GameObject("M13 view retry");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M13DepartureRiskView view = null;
            try
            {
                var session = new M13DepartureRiskSession(safetyPreparationComplete: true);
                int attempts = 0;
                view = new M13DepartureRiskView(root.transform, session, route =>
                {
                    attempts++;
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted M13 write");
                    Assert.That(session.TryConfirmDeparture(route, read, write), Is.True);
                });

                Assert.Throws<InvalidOperationException>(() => view.RouteAButton.onClick.Invoke());
                Assert.That(session.IsDeparted, Is.False);
                Assert.That(view.RouteAButton.interactable, Is.True);

                view.RouteAButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(session.IsDeparted, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleSwitchAspectScalingAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("M13 view locale");
            string previousLanguage = RpgUiLocalization.Language;
            M13DepartureRiskView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M13DepartureRiskSession(safetyPreparationComplete: false);
                view = new M13DepartureRiskView(root.transform, session, _ => { });
                Assert.That(view.Heading.text, Does.Contain("CHART TABLE"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Heading.text, Does.Contain("海图桌"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                var btn = view.CompletePrepButton;
                view.Dispose();
                btn.onClick.Invoke();
                Assert.That(session.SafetyPreparationComplete, Is.False);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // --- M13 companion scene (SCENE_SCRIPT_M13.md section 1) ---

        // What each language must (or must not) show; shared by the
        // Chinese and English tests below.
        private sealed class CompanionLines
        {
            public string Language;
            public string ChartTable;
            public string QiQue, ShenLi, Oulin;
            public string[] XiaoqiTokens;
            public string QiDraft;
            public string ShenLine;
            public string[] ShenTokens;
            public string OulinRepresents;
            public string OulinFollowup;
            public string[] RuiyaHomeTokens;
            public string[] TaoJiTokens;
            public string[] OpeningTokens;
            public string ChartStatus;
        }

        private static readonly CompanionLines Zh = new CompanionLines
        {
            Language = RpgUiLocalization.Chinese,
            ChartTable = "海图桌",
            QiQue = "祁雀", ShenLi = "沈砾", Oulin = "欧林",
            XiaoqiTokens = new[] { "小七", "手摇泵", "递扳手" },
            QiDraft = "得按我的吃水线来",
            ShenLine = "不接受拿工匠和伤员去填路的命令",
            ShenTokens = new[] { "沈砾", "水闸", "机械", "填路", "工坊" },
            OulinRepresents = "我代表自愿跟来的工匠与家属出力，不替全体东岸人发言。",
            OulinFollowup = "接应的事还没办完。",
            RuiyaHomeTokens = new[] { "回家吃饭", "蕊亚" },
            TaoJiTokens = new[] { "陶霁", "舵榫", "木楔" },
            OpeningTokens = new[] { "倒扣的木箱", "船坞", "所有人都说完了" },
            ChartStatus = "海图上，钟楼的信号绳"
        };

        private static readonly CompanionLines En = new CompanionLines
        {
            Language = RpgUiLocalization.English,
            ChartTable = "CHART TABLE",
            QiQue = "Qi Que", ShenLi = "Shen Li", Oulin = "Oulin",
            XiaoqiTokens = new[] { "Xiaoqi", "hand pump", "pass him a wrench" },
            QiDraft = "we go by my draft",
            ShenLine = "spends craftsmen or the wounded to clear the way",
            ShenTokens = new[] { "Shen Li", "sluice", "machinery", "clear the way", "workshop" },
            OulinRepresents = "I don't speak for the whole east shore.",
            OulinFollowup = "The rescue still needs arranging.",
            RuiyaHomeTokens = new[] { "take Ruiya home", "Ruiya" },
            TaoJiTokens = new[] { "Tao Ji", "rudder", "wedges" },
            OpeningTokens = new[] { "upturned crate", "boatyard", "Everyone has had their say" },
            ChartStatus = "On the chart, nobody can yet back up"
        };

        private static M13CompanionPresence Everyone(M09RuiyaOutcome? ruiya) =>
            new M13CompanionPresence(true, true, ruiya);

        // Reads the summary page by page as a player would (reveal, then
        // next), checking the heading on each page: the speaker's name on a
        // spoken line, the chart-table title on narration. Returns every
        // page read; speakers in reading order (consecutive repeats
        // collapsed) go to speakerOrder. With a capture name, captures the
        // first page spoken by captureSpeaker (any speaker when null).
        private static string ReadCompanionScene(M13DepartureRiskView view, CompanionLines lines,
            List<string> speakerOrder, string captureName = null, string captureSpeaker = null,
            string captureText = null)
        {
            RpgDialoguePager pager = view.Pager;
            Assert.That(pager, Is.Not.Null);
            pager.Sync();
            Assert.That(pager.PageIndex, Is.Zero);
            Assert.That(pager.CurrentSpeaker, Is.Null, "The scene opens on narration.");
            StringAssert.Contains(lines.ChartTable, view.Heading.text);

            var read = new StringBuilder();
            bool captured = captureName == null;
            for (int guard = 0; guard < 200; guard++)
            {
                string speaker = pager.CurrentSpeaker;
                read.Append(pager.CurrentPage).Append('\n');
                if (speaker != null)
                {
                    Assert.That(view.Heading.text, Is.EqualTo(speaker), pager.CurrentPage);
                    if (speakerOrder.Count == 0 || speakerOrder[speakerOrder.Count - 1] != speaker)
                        speakerOrder.Add(speaker);
                    if (!captured && (captureSpeaker == null || captureSpeaker == speaker) &&
                        (captureText == null || pager.CurrentPage.Contains(captureText)))
                    {
                        pager.RevealPage();
                        RpgFrameCapture.CaptureStoryCanvas(
                            view.Panel.GetComponentInParent<Canvas>(), captureName);
                        captured = true;
                        Assert.That(pager.CurrentSpeaker, Is.EqualTo(speaker));
                        Assert.That(view.Heading.text, Is.EqualTo(speaker));
                    }
                }
                else
                {
                    StringAssert.Contains(lines.ChartTable, view.Heading.text, pager.CurrentPage);
                }
                if (!pager.HasMorePages)
                {
                    Assert.That(captured, Is.True, "No page to capture for " + captureName);
                    return read.ToString();
                }
                pager.RevealPage();
                pager.Continue();
            }
            Assert.Fail("The companion scene never reached its last page.");
            return null;
        }

        private static void AssertNone(string text, IEnumerable<string> tokens, string because)
        {
            foreach (string token in tokens)
                StringAssert.DoesNotContain(token, text, because + ": " + token);
        }

        private static void AssertChartTableFooter(M13DepartureRiskView view, CompanionLines lines)
        {
            var pager = view.Pager;
            Assert.That(pager.ReserveNextControlFooter, Is.True);
            pager.RevealPage();
            Assert.That(pager.PageIndex, Is.Zero);
            Assert.That(pager.HasMorePages, Is.True);
            Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Canvas.ForceUpdateCanvases();

            var page = new Vector3[4];
            var next = new Vector3[4];
            var panel = new Vector3[4];
            var choice = new Vector3[4];
            var pageRect = pager.PageText.rectTransform;
            Assert.That(pageRect.rect.height, Is.EqualTo(78f).Within(0.5f),
                "The footer must not shrink the original reading area.");
            pageRect.GetWorldCorners(page);
            ((RectTransform)pager.NextButton.transform).GetWorldCorners(next);
            view.Panel.GetWorldCorners(panel);
            Assert.That(page[0].y, Is.GreaterThan(next[1].y),
                "The page control must be below the readable text.");
            foreach (var button in new[] { view.CompletePrepButton, view.AgreeThreeBellsButton,
                view.AcceptRiskConsentButton, view.RouteAButton, view.RouteBButton, view.RouteCButton })
            {
                ((RectTransform)button.transform).GetWorldCorners(choice);
                Assert.That(next[0].y, Is.GreaterThan(choice[1].y),
                    "The page control must clear each choice row.");
                Assert.That(choice[0].y, Is.GreaterThan(panel[0].y),
                    "The choices must remain inside the chart-table panel.");
            }
            RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                lines == Zh ? "m13-chart-table-footer-zh" : "m13-chart-table-footer-en");
        }

        private static void AssertEveryoneKeptPlaysEachLine(CompanionLines lines)
        {
            var root = new GameObject("M13 companions everyone " + lines.Language);
            string previousLanguage = RpgUiLocalization.Language;
            M13DepartureRiskView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(lines.Language);
                var session = new M13DepartureRiskSession();
                view = new M13DepartureRiskView(root.transform, session, _ => { },
                    Everyone(M09RuiyaOutcome.Rescued));
                Assert.That(view.ShowsCompanionScene, Is.True);
                AssertChartTableFooter(view, lines);

                var speakers = new List<string>();
                string read = ReadCompanionScene(view, lines, speakers,
                    lines == Zh ? "m13-companions-full-zh" : null);

                StringAssert.Contains(lines.ShenLine, read);
                StringAssert.Contains(lines.QiDraft, read);
                StringAssert.Contains(lines.OulinRepresents, read);
                StringAssert.Contains(lines.RuiyaHomeTokens[0], read);
                StringAssert.DoesNotContain(lines.OulinFollowup, read);
                foreach (string token in lines.OpeningTokens)
                    StringAssert.Contains(token, read);
                AssertNone(read, lines.XiaoqiTokens, "Xiaoqi is not seated in this presence");
                AssertNone(read, lines.TaoJiTokens, "Tao Ji is not seated in this presence");
                Assert.That(speakers, Is.EqualTo(new[] { lines.ShenLi, lines.QiQue, lines.Oulin }),
                    "The heading turns to each speaker in turn.");
                // Before any choice, the chart table's current state still
                // follows the scene, after everyone has spoken.
                int closing = read.IndexOf(lines.OpeningTokens[2], StringComparison.Ordinal);
                int chart = read.IndexOf(lines.ChartStatus, StringComparison.Ordinal);
                Assert.That(closing, Is.GreaterThanOrEqualTo(0));
                Assert.That(chart, Is.GreaterThan(closing));
                Assert.That(view.RouteAButton.interactable, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CompanionSceneWithEveryoneKeptPlaysEachLineInChinese()
        {
            AssertEveryoneKeptPlaysEachLine(Zh);
        }

        [Test]
        public void CompanionSceneWithEveryoneKeptPlaysEachLineInEnglish()
        {
            AssertEveryoneKeptPlaysEachLine(En);
        }

        private static void AssertRuiyaNotHomeKeepsOulinWithoutReunion(CompanionLines lines)
        {
            var root = new GameObject("M13 companions ruiya not home " + lines.Language);
            string previousLanguage = RpgUiLocalization.Language;
            var views = new List<M13DepartureRiskView>();
            try
            {
                RpgUiLocalization.SetLanguage(lines.Language);
                foreach (M09RuiyaOutcome? outcome in new M09RuiyaOutcome?[]
                    { M09RuiyaOutcome.Deferred, M09RuiyaOutcome.NotRescued, null })
                {
                    var view = new M13DepartureRiskView(root.transform,
                        new M13DepartureRiskSession(), _ => { }, Everyone(outcome));
                    views.Add(view);
                    var speakers = new List<string>();
                    string capture = outcome == M09RuiyaOutcome.Deferred
                        ? (lines == Zh ? "m13-ruiya-followup-zh" : "m13-ruiya-deferred-en") : null;
                    string read = ReadCompanionScene(view, lines, speakers, capture, lines.Oulin,
                        lines.OulinFollowup);
                    StringAssert.Contains(lines.OulinRepresents, read, outcome.ToString());
                    StringAssert.Contains(lines.OulinRepresents, view.Summary.text);
                    AssertNone(read, lines.RuiyaHomeTokens, "No reunion unless Ruiya was brought out");
                    AssertNone(view.Summary.text, lines.RuiyaHomeTokens, "No reunion unless Ruiya was brought out");
                    if (outcome.HasValue)
                    {
                        StringAssert.Contains(lines.OulinFollowup, read);
                        StringAssert.Contains(lines.OulinFollowup, view.Summary.text);
                    }
                    else
                    {
                        StringAssert.DoesNotContain(lines.OulinFollowup, read);
                        StringAssert.DoesNotContain(lines.OulinFollowup, view.Summary.text);
                    }
                    StringAssert.Contains(lines.ShenLine, read);
                    StringAssert.Contains(lines.QiDraft, read);
                    AssertNone(read, lines.XiaoqiTokens, "Xiaoqi has no presence fact");
                    AssertNone(read, lines.TaoJiTokens, "Tao Ji has no presence fact");
                    Assert.That(speakers, Is.EqualTo(new[] { lines.ShenLi, lines.QiQue, lines.Oulin }));
                    view.Dispose();
                }
            }
            finally
            {
                foreach (var view in views)
                    view.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RuiyaNotBroughtOutKeepsOulinWithoutReunionInChinese()
        {
            AssertRuiyaNotHomeKeepsOulinWithoutReunion(Zh);
        }

        [Test]
        public void RuiyaNotBroughtOutKeepsOulinWithoutReunionInEnglish()
        {
            AssertRuiyaNotHomeKeepsOulinWithoutReunion(En);
        }

        private static void AssertAbsentCompanionsStaySilent(CompanionLines lines)
        {
            var root = new GameObject("M13 companions absent " + lines.Language);
            string previousLanguage = RpgUiLocalization.Language;
            var views = new List<M13DepartureRiskView>();
            try
            {
                RpgUiLocalization.SetLanguage(lines.Language);

                // Oulin did not join: not a word from him, nor of Ruiya.
                var noOulin = new M13DepartureRiskView(root.transform, new M13DepartureRiskSession(),
                    _ => { }, new M13CompanionPresence(true, false, M09RuiyaOutcome.Rescued));
                views.Add(noOulin);
                var speakers = new List<string>();
                string read = ReadCompanionScene(noOulin, lines, speakers);
                AssertNone(noOulin.Summary.text, new[] { lines.Oulin, lines.OulinRepresents }, "Oulin absent");
                AssertNone(noOulin.Summary.text, lines.RuiyaHomeTokens, "Oulin absent");
                StringAssert.Contains(lines.ShenLine, read);
                Assert.That(speakers, Is.EqualTo(new[] { lines.ShenLi, lines.QiQue }));

                var noOulinDeferred = new M13DepartureRiskView(root.transform,
                    new M13DepartureRiskSession(), _ => { },
                    new M13CompanionPresence(true, false, M09RuiyaOutcome.Deferred));
                views.Add(noOulinDeferred);
                speakers = new List<string>();
                read = ReadCompanionScene(noOulinDeferred, lines, speakers);
                StringAssert.DoesNotContain(lines.OulinFollowup, read);
                StringAssert.DoesNotContain(lines.OulinFollowup, noOulinDeferred.Summary.text);
                Assert.That(speakers, Is.EqualTo(new[] { lines.ShenLi, lines.QiQue }));

                // Shen Li not with us: no line, and no one takes the
                // sluices and machinery in her name.
                var noShen = new M13DepartureRiskView(root.transform, new M13DepartureRiskSession(),
                    _ => { }, new M13CompanionPresence(false, true, M09RuiyaOutcome.Rescued));
                views.Add(noShen);
                speakers = new List<string>();
                read = ReadCompanionScene(noShen, lines, speakers);
                AssertNone(noShen.Summary.text, lines.ShenTokens, "Shen Li absent");
                StringAssert.Contains(lines.OulinRepresents, read);
                StringAssert.Contains(lines.RuiyaHomeTokens[0], read);
                Assert.That(speakers, Is.EqualTo(new[] { lines.QiQue, lines.Oulin }));

                // Default construction: Qi Que alone, opening on narration
                // under the chart-table heading.
                var qiQueOnly = new M13DepartureRiskView(root.transform, new M13DepartureRiskSession(), _ => { });
                views.Add(qiQueOnly);
                Assert.That(qiQueOnly.Companions.ShenLiPresent, Is.False);
                Assert.That(qiQueOnly.Companions.OulinPresent, Is.False);
                Assert.That(qiQueOnly.Companions.RuiyaOutcome, Is.Null);
                speakers = new List<string>();
                read = ReadCompanionScene(qiQueOnly, lines,
                    speakers, lines == Zh ? "m13-companions-none-zh" : null);
                Assert.That(speakers, Is.EqualTo(new[] { lines.QiQue }));
                StringAssert.Contains(lines.QiDraft, read);
                foreach (string token in lines.OpeningTokens)
                    StringAssert.Contains(token, read);
                AssertNone(qiQueOnly.Summary.text, lines.ShenTokens, "Qi Que only");
                AssertNone(qiQueOnly.Summary.text, new[] { lines.Oulin, lines.OulinRepresents }, "Qi Que only");
                AssertNone(qiQueOnly.Summary.text, lines.RuiyaHomeTokens, "Qi Que only");

                // Xiaoqi and Tao Ji are never written in, and Qi Que is always there.
                foreach (var view in views)
                {
                    AssertNone(view.Summary.text, lines.XiaoqiTokens, "Xiaoqi has no presence fact");
                    AssertNone(view.Summary.text, lines.TaoJiTokens, "Tao Ji has no presence fact");
                    StringAssert.Contains(lines.QiDraft, view.Summary.text);
                }
            }
            finally
            {
                foreach (var view in views)
                    view.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AbsentCompanionsStaySilentAndQiQueAlwaysSpeaksInChinese()
        {
            AssertAbsentCompanionsStaySilent(Zh);
        }

        [Test]
        public void AbsentCompanionsStaySilentAndQiQueAlwaysSpeaksInEnglish()
        {
            AssertAbsentCompanionsStaySilent(En);
        }

        private static void AssertAnswerReplacesCompanionScene(CompanionLines lines)
        {
            var root = new GameObject("M13 companions answered " + lines.Language);
            string previousLanguage = RpgUiLocalization.Language;
            var views = new List<M13DepartureRiskView>();
            try
            {
                RpgUiLocalization.SetLanguage(lines.Language);
                CompanionLines other = lines == Zh ? En : Zh;

                // Any choice: the summary shows only this answer, in either language.
                var answerSession = new M13DepartureRiskSession();
                var view = new M13DepartureRiskView(root.transform, answerSession,
                    _ => { }, Everyone(M09RuiyaOutcome.Rescued),
                    () => answerSession.TryConfirmSafetyPreparation(true));
                views.Add(view);
                foreach (string token in lines.OpeningTokens)
                    StringAssert.Contains(token, view.Summary.text);
                view.CompletePrepButton.onClick.Invoke();
                Assert.That(view.ShowsCompanionScene, Is.False);
                AssertNone(view.Summary.text, lines.OpeningTokens, "Answered");
                AssertNone(view.Summary.text, new[] { lines.ShenLine, lines.OulinRepresents }, "Answered");
                Assert.That(view.Pager.PageIndex, Is.Zero);
                if (lines == Zh)
                {
                    view.Pager.RevealPage();
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                        "m13-response-only-zh");
                }
                RpgUiLocalization.SetLanguage(other.Language);
                AssertNone(view.Summary.text, other.OpeningTokens, "Answered, language switched");
                RpgUiLocalization.SetLanguage(lines.Language);
                AssertNone(view.Summary.text, lines.OpeningTokens, "Answered, language switched back");
                view.AgreeThreeBellsButton.onClick.Invoke();
                AssertNone(view.Summary.text, lines.OpeningTokens, "Second answer");

                // The other choices and Qi Que's warning do the same.
                var bells = new M13DepartureRiskView(root.transform, new M13DepartureRiskSession(),
                    _ => { }, Everyone(M09RuiyaOutcome.Rescued));
                views.Add(bells);
                bells.AgreeThreeBellsButton.onClick.Invoke();
                AssertNone(bells.Summary.text, lines.OpeningTokens, "Three bells answered");

                var warnedSession = new M13DepartureRiskSession();
                var warned = new M13DepartureRiskView(root.transform, warnedSession,
                    _ => { }, Everyone(M09RuiyaOutcome.Rescued));
                views.Add(warned);
                warnedSession.DeliverQiQueWarning();
                warned.Refresh();
                AssertNone(warned.Summary.text, lines.OpeningTokens, "Warning delivered");
                warned.AcceptRiskConsentButton.onClick.Invoke();
                AssertNone(warned.Summary.text, lines.OpeningTokens, "Consent answered");
                RpgUiLocalization.SetLanguage(other.Language);
                AssertNone(warned.Summary.text, other.OpeningTokens, "Consent answered, language switched");
                RpgUiLocalization.SetLanguage(lines.Language);

                var routeSession = new M13DepartureRiskSession(safetyPreparationComplete: true);
                M13DepartureRiskView route = null;
                route = new M13DepartureRiskView(root.transform, routeSession, _ =>
                    AssertNone(route.Summary.text, lines.OpeningTokens, "Route chosen"),
                    Everyone(M09RuiyaOutcome.Rescued));
                views.Add(route);
                foreach (string token in lines.OpeningTokens)
                    StringAssert.Contains(token, route.Summary.text);
                route.RouteAButton.onClick.Invoke();
                AssertNone(route.Summary.text, lines.OpeningTokens, "Route chosen");
            }
            finally
            {
                foreach (var view in views)
                    view.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AnswerReplacesCompanionSceneAcrossLanguageSwitchInChinese()
        {
            AssertAnswerReplacesCompanionScene(Zh);
        }

        [Test]
        public void AnswerReplacesCompanionSceneAcrossLanguageSwitchInEnglish()
        {
            AssertAnswerReplacesCompanionScene(En);
        }

        [Test]
        public void FinishedDepartureRiskChoicesStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M13 departure risk choice persistence");
            string previousLanguage = RpgUiLocalization.Language;
            M13DepartureRiskView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M13DepartureRiskSession(safetyPreparationComplete: true);
                view = new M13DepartureRiskView(root.transform, session, _ => { },
                    Everyone(M09RuiyaOutcome.Rescued));
                Assert.That(view.Pager, Is.Not.Null);

                view.Pager.FinishAll();
                AssertControlVisible(view.AgreeThreeBellsButton);
                AssertControlVisible(view.RouteAButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.AgreeThreeBellsButton);
                AssertControlVisible(view.RouteAButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.AgreeThreeBellsButton);
                AssertControlVisible(view.RouteAButton);

                // Agreeing to three bells advances the table passage and resets paging to page 0.
                view.AgreeThreeBellsButton.onClick.Invoke();
                Assert.That(session.ThreeBellReverseSignalAgreed, Is.True);
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                AssertControlVisible(view.RouteAButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.RouteAButton);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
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

        // SCENE_SCRIPT_M13 二·对白: A Yuan's "这趟回来我要把第三段唱完。"
        // is answered by Qi Que, "你上次也这么说。", and he lets it go.
        [Test]
        public void QiQueAnswersAfterAYuansVerseOnTheActualShortPortraitWarningPages()
        {
            const int width = 320;
            const int height = 568;
            var root = new GameObject("M13 risk responses on a short phone");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (bool explicitConsequences in new[] { false, true })
                using (new ChoiceConsequencesSetting(explicitConsequences))
                foreach (bool zh in new[] { true, false })
                {
                    RpgUiLocalization.SetLanguage(zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                    var session = new M13DepartureRiskSession();
                    int departures = 0;
                    using (var view = new M13DepartureRiskView(root.transform, session, _ => departures++))
                    {
                        view.LayoutForViewportAspect((float)width / height);
                        session.DeliverQiQueWarning();
                        view.Refresh();
                        var pager = view.Pager;
                        var canvas = view.Panel.GetComponentInParent<Canvas>();
                        Assert.That(canvas, Is.Not.Null);
                        string verse = zh ? "第三段唱完" : "finish the third verse";
                        string reply = zh ? "你上次也这么说" : "You said that last time";
                        int versePage = -1;
                        int replyPage = -1;
                        for (int i = 0, count = pager.PageCount; i < count; i++)
                        {
                            pager.RevealPage();
                            Assert.That(pager.PageIndex, Is.EqualTo(i));
                            Canvas.ForceUpdateCanvases();
                            var text = pager.PageText;
                            Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f));
                            if (text.text.Contains(verse))
                            {
                                Assert.That(versePage, Is.EqualTo(-1));
                                Assert.That(view.Heading.text, Is.EqualTo(zh ? "阿鸢" : "A Yuan"));
                                versePage = i;
                            }
                            if (text.text.Contains(reply))
                            {
                                Assert.That(replyPage, Is.EqualTo(-1));
                                Assert.That(view.Heading.text, Is.EqualTo(zh ? "祁雀" : "Qi Que"));
                                replyPage = i;
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    "m13-warning-qi-que-reply-" + (explicitConsequences ? "explicit" : "soft") +
                                    "-" + (zh ? "zh" : "en") + "-320x568", width, height);
                            }
                            if (!pager.HasMorePages)
                                break;
                            Assert.That(pager.NextButton.IsInteractable(), Is.True);
                            if (versePage == i)
                            {
                                var nextRect = (RectTransform)pager.NextButton.transform;
                                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(144f, 132f)));
                                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(110f / 144f, 113f / 132f)));
                                var pageCorners = new Vector3[4];
                                var nextCorners = new Vector3[4];
                                var prepCorners = new Vector3[4];
                                pager.PageText.rectTransform.GetWorldCorners(pageCorners);
                                nextRect.GetWorldCorners(nextCorners);
                                ((RectTransform)view.CompletePrepButton.transform).GetWorldCorners(prepCorners);
                                Assert.That(pageCorners[0].y, Is.GreaterThan(nextCorners[1].y),
                                    "Short-portrait Next must stay below the revealed page.");
                                Assert.That(nextCorners[0].y, Is.GreaterThan(prepCorners[1].y),
                                    "Short-portrait Next must stay clear above the preparation group.");
                                if (explicitConsequences)
                                {
                                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                        "m13-warning-short-next-" + (zh ? "zh" : "en") + "-320x568", width, height);
                                }
                                // Exercise the actual lower edge of Next on the transition into the reply.
                                TapPortraitButton(canvas, pager.NextButton, expectedInteractable: true,
                                    expectedHeight: 44f, viewportHeight: height);
                                Assert.That(pager.PageIndex, Is.EqualTo(i + 1), "One edge tap advances once.");
                                Assert.That(session.ExplicitHighRiskConsent, Is.False, "Next is not consent.");
                            }
                            else
                            {
                                pager.NextButton.onClick.Invoke();
                            }
                        }
                        Assert.That(versePage, Is.GreaterThanOrEqualTo(0));
                        Assert.That(replyPage, Is.GreaterThan(versePage));
                        Assert.That(session.ExplicitHighRiskConsent, Is.False);
                        Assert.That(session.IsDeparted, Is.False);
                        Assert.That(departures, Is.Zero);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void QiQueAnswersAYuanAfterHerWarning()
        {
            foreach (string key in new[]
                     {
                         "m13.departure_risk.risk.warning.soft",
                         "m13.departure_risk.risk.warning.explicit"
                     })
            {
                string zh = RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);
                int verse = zh.IndexOf("阿鸢：“这趟回来我要把第三段唱完。”", StringComparison.Ordinal);
                int answer = zh.IndexOf("祁雀：“你上次也这么说。”", StringComparison.Ordinal);
                Assert.That(verse, Is.GreaterThanOrEqualTo(0), key);
                Assert.That(answer, Is.GreaterThan(verse), key + ": she answers after his line.");
                Assert.That(zh, Does.Contain("阿鸢笑了一下，没有再说什么。"), key);
                Assert.That(RpgUiLocalization.Get(key, RpgUiLocalization.English),
                    Does.Contain("Qi Que: \"You said that last time.\""), key);
            }
        }
    }
}
