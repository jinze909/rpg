using System;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M14FinalPassageViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static M14FinalPassageSession CreateVerifiedSession(bool highRisk = false)
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                highRisk ? M13ApproachRoute.RouteBBellTowerAssault : M13ApproachRoute.RouteASupervisedCivilian,
                safetyPreparationComplete: !highRisk,
                qiQueWarningGiven: highRisk,
                explicitHighRiskConsent: highRisk,
                threeBellReverseSignalAgreed: highRisk), read, write), Is.True);

            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            return session;
        }

        private static M14FinalPassageView CreateView(
            Transform parent,
            M14FinalPassageSession session,
            Action<M14AyuanOutcome> onAyuanSubmitted,
            bool bellsRung = false)
        {
            return new M14FinalPassageView(
                parent,
                session,
                () => true,
                () => true,
                () => bellsRung,
                () => false,
                () => false,
                () => new M14CivilianCounts(16, 4, 2),
                onAyuanSubmitted);
        }

        private static void AdvanceToAyuan(M14FinalPassageView view)
        {
            view.DetainLuJunButton.onClick.Invoke();
            view.VerifyCivilianExitButton.onClick.Invoke();
        }

        [Test]
        public void DestroyingCoreChildControlDetachesLocaleAndBlocksClicks()
        {
            var root = new GameObject("M14 view partial teardown");
            string savedLanguage = RpgUiLocalization.Language;
            M14FinalPassageView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = CreateVerifiedSession();
                int submissions = 0;

                view = CreateView(root.transform, session, _ => submissions++);
                Assert.That(view.IsDisposed, Is.False);

                // Destroy a core child control while leaving canvas and panel alive.
                UnityEngine.Object.DestroyImmediate(view.WithdrawLuJunButton.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => view.DetainLuJunButton.onClick.Invoke());
                Assert.That(session.Phase, Is.EqualTo(M14Phase.RouteExecution));
                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => view.Dispose());
                Assert.That(submissions, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EffectiveInputLockBlocksRouteCivilianVerificationAndAyuanSubmission()
        {
            var root = new GameObject("M14 final passage input lock");
            M14FinalPassageView view = null;
            try
            {
                var session = CreateVerifiedSession();
                int submissions = 0;
                view = CreateView(root.transform, session, outcome =>
                {
                    Assert.That(outcome, Is.EqualTo(M14AyuanOutcome.Safe));
                    submissions++;
                });
                var group = view.Panel.gameObject.AddComponent<CanvasGroup>();

                group.interactable = false;
                Assert.That(view.DetainLuJunButton.IsInteractable(), Is.False);
                view.RelieveLuJunButton.onClick.Invoke();
                view.DetainLuJunButton.onClick.Invoke();
                view.WithdrawLuJunButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M14Phase.RouteExecution));

                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.DetainLuJunButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M14Phase.RouteExecution));
                view.Panel.gameObject.SetActive(true);
                view.DetainLuJunButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));

                group.interactable = false;
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                view.Panel.gameObject.SetActive(true);
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));

                group.interactable = false;
                view.SettleAyuanSafeButton.onClick.Invoke();
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.SettleAyuanSafeButton.onClick.Invoke();
                Assert.That(submissions, Is.Zero);
                view.Panel.gameObject.SetActive(true);
                view.SettleAyuanSafeButton.onClick.Invoke();
                Assert.That(submissions, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EnglishPortraitFinalPassageKeepsThreeReachableDecisions()
        {
            AssertFinalPassagePortrait(false);
        }

        [Test]
        public void ChinesePortraitFinalPassageKeepsThreeReachableDecisions()
        {
            AssertFinalPassagePortrait(true);
        }

        [Test]
        public void DestroyingPortraitBackingSafelyDetachesFinalPassage()
        {
            var root = new GameObject("M14 portrait backing teardown");
            try
            {
                using (var view = CreateView(root.transform, CreateVerifiedSession(), _ => { }))
                {
                    var backing = view.Panel.Find("M14 final passage backing");
                    Assert.That(backing, Is.Not.Null);
                    UnityEngine.Object.DestroyImmediate(backing.gameObject);
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f));
                    Assert.That(view.IsDisposed, Is.True);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertFinalPassagePortrait(bool chinese)
        {
            var root = new GameObject("M14 320x800 route-choice portrait evidence");
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = CreateVerifiedSession();
                int writes = 0;
                string locale = chinese ? "zh" : "en";
                using (var view = CreateView(root.transform, session, _ => writes++))
                {
                    var canvas = view.Panel.GetComponentInParent<Canvas>();
                    view.LayoutForViewportAspect(16f / 9f);
                    view.Pager.FinishAll();
                    string originalText = view.Pager.FullText;
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m14-320x800-route-control-" + locale, 320, 800);

                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(view.Pager.FullText, Is.EqualTo(originalText));
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(36));
                    Assert.That(view.Heading.resizeTextMinSize, Is.EqualTo(30));
                    AssertPortraitDecisions(view, view.RelieveLuJunButton, view.DetainLuJunButton,
                        view.WithdrawLuJunButton);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m14-320x800-route-" + locale, 320, 800);

                    // At phone height, an edge tap on the middle row must not pick either neighbor.
                    view.LayoutForViewportAspect(320f / 568f);
                    Assert.That(view.Pager.FullText, Is.EqualTo(originalText));
                    AssertPortraitDecisions(view, view.RelieveLuJunButton, view.DetainLuJunButton,
                        view.WithdrawLuJunButton);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m14-320x568-route-" + locale, 320, 568);
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        CheckPortraitPassageEdges(canvas, canvas.gameObject, view.RelieveLuJunButton,
                            height: 568, readingControl: false);
                        CheckPortraitPassageEdges(canvas, canvas.gameObject, view.WithdrawLuJunButton,
                            height: 568, readingControl: false);
                        CheckPortraitPassageEdges(canvas, canvas.gameObject, view.DetainLuJunButton,
                            height: 568, readingControl: false, activateAction: true);
                    }
                    else
                    {
                        view.DetainLuJunButton.onClick.Invoke();
                    }
                    Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                    Assert.That(writes, Is.Zero, "Opening the next case step is not final settlement.");
                    view.Pager.FinishAll();
                    view.VerifyCivilianExitButton.onClick.Invoke();
                    Assert.That(session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                    view.Pager.FinishAll();
                    Assert.That(view.SettleAyuanSafeButton.IsInteractable(), Is.True);
                    Assert.That(view.SettleAyuanSafeButton.GetComponentInChildren<Text>(true).text,
                        Does.Not.Contain("badly hurt").And.Not.Contain("重伤"));
                    Assert.That(view.SettleAyuanLostButton.gameObject.activeSelf, Is.False,
                        "The supervised route must not offer high-risk A Yuan choices.");
                }

                var highRiskSession = CreateVerifiedSession(highRisk: true);
                Assert.That(highRiskSession.Departure.CanAyuanSufferHighRiskOutcome, Is.True);
                using (var view = CreateView(root.transform, highRiskSession, _ => writes++, bellsRung: true))
                {
                    var canvas = view.Panel.GetComponentInParent<Canvas>();
                    view.LayoutForViewportAspect(320f / 800f);
                    view.Pager.FinishAll();
                    view.StopAtEscortButton.onClick.Invoke();
                    Assert.That(highRiskSession.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                    view.Pager.FinishAll();
                    view.VerifyCivilianExitButton.onClick.Invoke();
                    Assert.That(highRiskSession.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                    view.Pager.FinishAll();
                    // The missed withdrawal window offers only the script's two outcomes.
                    AssertPortraitDecisions(view, view.SettleAyuanInjuredButton, view.SettleAyuanLostButton);
                    Assert.That(view.Panel.Find("M14 final passage choice 2").gameObject.activeSelf, Is.False);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m14-320x800-ayuan-" + locale, 320, 800);
                    AssertOptionalConsequencesFitShortPortrait(view, canvas, locale, chinese);
                    Assert.That(writes, Is.Zero, "Changing aspect, a display preference, or reading pages must not submit a choice.");

                    view.LayoutForViewportAspect(16f / 9f);
                    var first = (RectTransform)view.SettleAyuanInjuredButton.transform;
                    var second = (RectTransform)view.SettleAyuanLostButton.transform;
                    Assert.That(first.anchoredPosition, Is.EqualTo(new Vector2(-282f, -86f)));
                    Assert.That(second.anchoredPosition, Is.EqualTo(new Vector2(0f, -86f)));
                    Assert.That(first.rect.size, Is.EqualTo(new Vector2(272f, 46f)));
                    var desktopCaption = first.GetComponentInChildren<Text>();
                    Assert.That(desktopCaption.fontSize, Is.EqualTo(16));
                    Assert.That(desktopCaption.resizeTextForBestFit, Is.True);
                    Assert.That(desktopCaption.resizeTextMinSize, Is.EqualTo(14));
                    Assert.That(desktopCaption.resizeTextMaxSize, Is.EqualTo(16));
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(18));
                    Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(21));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertOptionalConsequencesFitShortPortrait(M14FinalPassageView view,
            Canvas canvas, string locale, bool chinese)
        {
            string key = RpgChoiceConsequences.PreferenceKey;
            bool hadKey = PlayerPrefs.HasKey(key);
            int oldValue = PlayerPrefs.GetInt(key, 0);
            try
            {
                // Use the test's live preference without flushing unrelated player settings.
                PlayerPrefs.SetInt(key, 1);
                RpgUiLocalization.RefreshDisplayedText();
                view.LayoutForViewportAspect(320f / 568f);
                view.Pager.FinishAll();
                Assert.That(view.SettleAyuanInjuredButton.GetComponentInChildren<Text>().text,
                    Does.Contain(chinese ? "重伤" : "badly hurt"));
                Assert.That(view.SettleAyuanLostButton.GetComponentInChildren<Text>().text,
                    Does.Contain(chinese ? "他回不来" : "he's lost"));
                AssertPortraitDecisions(view, view.SettleAyuanInjuredButton, view.SettleAyuanLostButton);
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    CheckPortraitPassageEdges(canvas, canvas.gameObject, view.SettleAyuanInjuredButton,
                        height: 568, readingControl: false);
                    CheckPortraitPassageEdges(canvas, canvas.gameObject, view.SettleAyuanLostButton,
                        height: 568, readingControl: false);
                }
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m14-320x568-ayuan-outcomes-" + locale, 320, 568);
            }
            finally
            {
                if (hadKey) PlayerPrefs.SetInt(key, oldValue);
                else PlayerPrefs.DeleteKey(key);
                RpgUiLocalization.RefreshDisplayedText();
            }
        }

        private static void AssertPortraitDecisions(M14FinalPassageView view, params Button[] buttons)
        {
            var backing = view.Panel.Find("M14 final passage backing") as RectTransform;
            Assert.That(backing, Is.Not.Null);
            var bodyRect = view.Body.rectTransform;
            var next = (RectTransform)view.Pager.NextButton.transform;
            // Reserve the actual next footprint even while the final page hides it.
            float priorBottom = bodyRect.anchoredPosition.y + bodyRect.rect.yMin + 12f + next.rect.yMin;
            int row = 0;
            foreach (Button button in buttons)
            {
                Assert.That(button.IsInteractable(), Is.True);
                var box = (RectTransform)button.transform;
                float boxTop = box.anchoredPosition.y + box.rect.yMax;
                float boxBottom = box.anchoredPosition.y + box.rect.yMin;
                Assert.That(boxTop, Is.LessThan(priorBottom));
                Assert.That(boxBottom, Is.GreaterThan(backing.rect.yMin + 8f),
                    "The lowest action must clear the actual panel border.");
                Assert.That(box.rect.height / 3f, Is.GreaterThanOrEqualTo(26f));
                float panelBottom = view.Panel.anchoredPosition.y - view.Panel.rect.height / 2f;
                // The text card grows upward; options still occupy the same
                // bottom-relative rows players could reach in the old layout.
                Assert.That(panelBottom, Is.EqualTo(10f));
                bool shortSheet = view.Panel.rect.height >= 800f;
                Assert.That(view.Panel.anchoredPosition.y + box.anchoredPosition.y,
                    Is.EqualTo(shortSheet ? 400f - 148f * row++ : 270f - 92f * row++));
                var label = button.GetComponentInChildren<Text>();
                Assert.That(label.text, Is.Not.Empty);
                Assert.That(label.fontSize, Is.EqualTo(view.Body.fontSize));
                Assert.That(label.fontSize, Is.EqualTo(36));
                Assert.That(label.resizeTextForBestFit, Is.False);
                var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                settings.fontSize = label.fontSize;
                settings.resizeTextForBestFit = false;
                settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                settings.scaleFactor = 1f;
                using (var generator = new TextGenerator())
                {
                    Assert.That(generator.GetPreferredWidth(label.text, settings),
                        Is.GreaterThan(0f).And.LessThanOrEqualTo(label.rectTransform.rect.width + 0.5f),
                        $"Full-size caption for {button.name} must fit without clipping on the portrait row.");
                    Assert.That(generator.GetPreferredHeight(label.text, settings),
                        Is.GreaterThan(0f).And.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                        $"Full-size caption for {button.name} must fit on the portrait row.");
                }
                priorBottom = boxBottom;
            }
        }

        [Test]
        public void EnglishPortraitReadingKeepsChoicesOutOfTheWayUntilTheLastPage()
            => AssertPortraitReading(false);

        [Test]
        public void ChinesePortraitReadingKeepsChoicesOutOfTheWayUntilTheLastPage()
            => AssertPortraitReading(true);

        private static void AssertPortraitReading(bool chinese)
        {
            var root = new GameObject("M14 portrait reading input");
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = CreateVerifiedSession();
                using (var view = CreateView(root.transform, session,
                    _ => Assert.Fail("Reading a page cannot settle A Yuan.")))
                {
                    view.LayoutForViewportAspect(320f / 800f);
                    string full = view.Pager.FullText;
                    Assert.That(view.Pager.PageIndex, Is.Zero);
                    Assert.That(view.Pager.HasMorePages, Is.True);
                    int visits = 1;
                    var canvas = view.Panel.GetComponentInParent<Canvas>();
                    var nextRect = (RectTransform)view.Pager.NextButton.transform;
                    Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(144f, 76f)));
                    var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                    Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                    while (view.Pager.HasMorePages)
                    {
                        view.Pager.RevealPage();
                        Assert.That(view.Pager.ChoiceAlpha, Is.Zero);
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(36));
                        Assert.That(view.Pager.CurrentPage, Is.Not.Empty);
                        if (visits == 1)
                        {
                            RectTransform panel = view.Panel;
                            var textBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                                panel, view.Pager.PageText.rectTransform);
                            var nextBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(panel, nextRect);
                            Assert.That(nextBounds.max.y + 1f, Is.LessThanOrEqualTo(textBounds.min.y));
                            Assert.That(nextBounds.min.x, Is.GreaterThanOrEqualTo(panel.rect.xMin));
                            Assert.That(nextBounds.max.x, Is.LessThanOrEqualTo(panel.rect.xMax));
                            Assert.That(nextBounds.min.y, Is.GreaterThanOrEqualTo(panel.rect.yMin));
                            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                            {
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    "m14-320x800-reading-" + (chinese ? "zh" : "en"), 320, 800);
                                ClickPortraitPassageNextEdge(canvas, root, view.Pager.NextButton);
                            }
                            else
                                view.Pager.NextButton.onClick.Invoke();
                        }
                        else
                            view.Pager.NextButton.onClick.Invoke();
                        Assert.That(view.Pager.PageIndex, Is.EqualTo(visits));
                        Assert.That(++visits, Is.LessThanOrEqualTo(20));
                    }
                    view.Pager.RevealPage();
                    Assert.That(view.Pager.FullText, Is.EqualTo(full));
                    Assert.That(view.Pager.ChoiceAlpha, Is.EqualTo(1f));
                    Assert.That(view.DetainLuJunButton.IsInteractable(), Is.True);
                    Assert.That(session.Phase, Is.EqualTo(M14Phase.RouteExecution));
                    view.LayoutForViewportAspect(16f / 9f);
                    Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                    Assert.That(nextLabel.fontSize, Is.EqualTo(14), "Landscape pager type must restore with its control.");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ClickPortraitPassageNextEdge(Canvas canvas, GameObject root, Button next)
            => CheckPortraitPassageEdges(canvas, root, next);

        private static void CheckPortraitPassageEdges(Canvas canvas, GameObject root, Button next,
            int height = 800, bool readingControl = true, bool activateAction = false)
        {
            const int width = 320;
            var cameraObject = new GameObject("M14 Next raycast probe", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 0);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var events = EventSystem.current ?? root.AddComponent<EventSystem>();
            RenderMode oldMode = canvas.renderMode;
            Camera oldCamera = canvas.worldCamera;
            float oldPlane = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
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
                if (!readingControl)
                    camera.Render(); // Populate native canvas renderer depth before checking button edges.
                var corners = new Vector3[4];
                ((RectTransform)next.transform).GetWorldCorners(corners);
                Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                Assert.That(high.y - low.y, Is.GreaterThanOrEqualTo(24f));
                Text caption = next.GetComponentInChildren<Text>(true);
                Assert.That(caption.fontSize * canvas.scaleFactor, Is.GreaterThanOrEqualTo(9.99f));
                Assert.That(caption.preferredWidth, Is.LessThanOrEqualTo(caption.rectTransform.rect.width + 0.5f));
                Assert.That(caption.preferredHeight, Is.LessThanOrEqualTo(caption.rectTransform.rect.height + 0.5f));
                if (readingControl)
                {
                    string actualCaption = caption.text;
                    try
                    {
                        caption.text = "▼ 12/12";
                        Assert.That(caption.preferredWidth, Is.LessThanOrEqualTo(caption.rectTransform.rect.width + 0.5f),
                            "The full two-digit counter must fit on one line without reducing its type.");
                        Assert.That(caption.preferredHeight, Is.LessThanOrEqualTo(caption.rectTransform.rect.height + 0.5f));
                    }
                    finally
                    {
                        caption.text = actualCaption;
                    }
                }
                Assert.That(low.x >= 0f && high.x <= width && low.y >= 0f && high.y <= height, Is.True);
                var probe = new PointerEventData(events) { button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>();
                foreach (float y in new[] { high.y - 1f, low.y + 1f })
                {
                    hits.Clear();
                    probe.position = new Vector2((low.x + high.x) * 0.5f, y);
                    raycaster.Raycast(probe, hits);
                    Assert.That(hits.Count, Is.GreaterThan(0));
                    Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),
                        Is.SameAs(next.gameObject));
                }
                if (readingControl || activateAction)
                    Assert.That(ExecuteEvents.Execute(next.gameObject, probe, ExecuteEvents.pointerClickHandler), Is.True);
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldPlane;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(cameraObject);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        [Test]
        public void InvalidViewportAspectsAreIgnoredWithoutThrowing()
        {
            var root = new GameObject("M14 view aspect guard");
            M14FinalPassageView view = null;
            try
            {
                var session = CreateVerifiedSession();
                view = CreateView(root.transform, session, _ => { });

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
        public void ReentrantAyuanSubmitClickIsBlockedWhileHostCallbackIsInFlight()
        {
            var root = new GameObject("M14 view reentrant submit");
            M14FinalPassageView view = null;
            try
            {
                var session = CreateVerifiedSession();
                int submissions = 0;

                view = CreateView(root.transform, session, _ =>
                {
                    submissions++;
                    Assert.That(view.SettleAyuanSafeButton.interactable, Is.False);
                    view.SettleAyuanSafeButton.onClick.Invoke();
                });

                AdvanceToAyuan(view);
                view.SettleAyuanSafeButton.onClick.Invoke();
                Assert.That(submissions, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ThrowingOnAyuanSubmitAfterDisposingViewDoesNotResurrectView()
        {
            var root = new GameObject("M14 view dispose-then-throw");
            string savedLanguage = RpgUiLocalization.Language;
            M14FinalPassageView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = CreateVerifiedSession();

                view = CreateView(root.transform, session, _ =>
                {
                    view.Dispose();
                    throw new InvalidOperationException("Host disposed view before throwing");
                });

                AdvanceToAyuan(view);
                Assert.Throws<InvalidOperationException>(() =>
                    view.SettleAyuanSafeButton.onClick.Invoke());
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
        public void ReentrantRouteChoiceCannotReplaceOriginalDecision()
        {
            var root = new GameObject("M14 reentrant route choice");
            M14FinalPassageView view = null;
            bool nested = false;
            try
            {
                var session = CreateVerifiedSession();
                view = new M14FinalPassageView(root.transform, session, () =>
                {
                    if (!nested)
                    {
                        nested = true;
                        view.WithdrawLuJunButton.onClick.Invoke();
                    }
                    return true;
                }, () => true, () => false, () => false, () => false,
                    () => new M14CivilianCounts(16, 4, 2), _ => { });
                view.DetainLuJunButton.onClick.Invoke();
                Assert.That(nested, Is.True);
                Assert.That(session.LuJunDisposition, Is.EqualTo(M14LuJunDisposition.Detained));
                Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RetiredRouteViewCannotApplyProofOrReadNextCredential()
        {
            var root = new GameObject("M14 retired route choice");
            M14FinalPassageView view = null;
            int guaranteeReads = 0;
            try
            {
                var session = CreateVerifiedSession();
                view = new M14FinalPassageView(root.transform, session, () =>
                {
                    view.Dispose();
                    return true;
                }, () => { guaranteeReads++; return true; }, () => false,
                    () => false, () => false, () => new M14CivilianCounts(16, 4, 2), _ => { });
                Assert.DoesNotThrow(() => view.DetainLuJunButton.onClick.Invoke());
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(guaranteeReads, Is.Zero);
                Assert.That(session.Phase, Is.EqualTo(M14Phase.RouteExecution));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantCountsCannotReplaceOriginalCensusAndExceptionAllowsRetry()
        {
            var root = new GameObject("M14 reentrant counts");
            M14FinalPassageView view = null;
            bool throwOnce = false;
            bool nested = false;
            try
            {
                var session = CreateVerifiedSession();
                view = new M14FinalPassageView(root.transform, session, () => true,
                    () => true, () => false, () => false, () => false, () =>
                    {
                        if (throwOnce)
                        {
                            throwOnce = false;
                            throw new InvalidOperationException("census read failed");
                        }
                        if (nested)
                            return new M14CivilianCounts(99, 0, 0);
                        if (session.Phase == M14Phase.CivilianExitVerification &&
                            view.VerifyCivilianExitButton.gameObject.activeSelf)
                        {
                            nested = true;
                            view.VerifyCivilianExitButton.onClick.Invoke();
                        }
                        return new M14CivilianCounts(16, 4, 2);
                    }, _ => { });
                view.DetainLuJunButton.onClick.Invoke();
                throwOnce = true;
                Assert.Throws<InvalidOperationException>(() => view.VerifyCivilianExitButton.onClick.Invoke());
                Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(nested, Is.True);
                Assert.That(session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                Assert.That(session.VerifiedDepartingCount, Is.EqualTo(16));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChangedCensusMustBeDisplayedBeforeItCanBeAccepted()
        {
            var root = new GameObject("M14 updated census confirmation");
            string language = RpgUiLocalization.Language;
            M14FinalPassageView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = CreateVerifiedSession();
                var counts = new M14CivilianCounts(16, 4, 2);
                view = new M14FinalPassageView(root.transform, session, () => true,
                    () => true, () => false, () => false, () => false, () => counts, _ => { });
                view.DetainLuJunButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("16 departing"));

                counts = new M14CivilianCounts(14, 6, 2);
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(session.CivilianExitVerified, Is.False);
                Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                Assert.That(view.Body.text, Does.Contain("14 departing, 6 staying"));
                Assert.That(view.Body.text, Does.Contain("Review these updated numbers"));
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m14-updated-civilian-count");
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(session.CivilianExitVerified, Is.True);
                Assert.That(session.VerifiedDepartingCount, Is.EqualTo(14));
                Assert.That(session.VerifiedStayingCount, Is.EqualTo(6));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedControlDuringCensusReadCannotAdvanceOldSession()
        {
            var root = new GameObject("M14 destroyed census choice");
            M14FinalPassageView view = null;
            bool destroy = false;
            try
            {
                var session = CreateVerifiedSession();
                view = new M14FinalPassageView(root.transform, session, () => true,
                    () => true, () => false, () => false, () => false, () =>
                    {
                        if (destroy)
                            UnityEngine.Object.DestroyImmediate(view.VerifyCivilianExitButton.gameObject);
                        return new M14CivilianCounts(16, 4, 2);
                    }, _ => { });
                view.DetainLuJunButton.onClick.Invoke();
                destroy = true;
                Assert.DoesNotThrow(() => view.VerifyCivilianExitButton.onClick.Invoke());
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                Assert.That(session.CivilianExitVerified, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposedDuringCensusRefreshDoesNotAccessDestroyedControls()
        {
            var root = new GameObject("M14 disposed census refresh");
            M14FinalPassageView view = null;
            try
            {
                var session = CreateVerifiedSession();
                view = new M14FinalPassageView(root.transform, session, () => true,
                    () => true, () => false, () => false, () => false, () =>
                    {
                        view.Dispose();
                        return new M14CivilianCounts(16, 4, 2);
                    }, _ => { });
                Assert.DoesNotThrow(() => view.DetainLuJunButton.onClick.Invoke());
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                Assert.DoesNotThrow(() => view.Refresh());
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
