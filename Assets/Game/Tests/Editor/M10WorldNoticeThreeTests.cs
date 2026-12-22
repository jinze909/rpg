using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class M10WorldNoticeThreeTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        internal static void SeedThroughM09BerthTable(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover, true,
                    M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(new M07ExtractionRecord(
                M07ExecutedRoute.OfficialHandover,
                M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.HarborSupplyDebt,
                boardedFirstBatchCount: 10,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Arrested, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector,
                taoJiRescued: false), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);
        }

        [Test]
        public void LinchaoNoticeIsRecordedBeforeAssemblyAndAssemblyResumesPastNotice()
        {
            var values = new Dictionary<string, int>();
            SeedThroughM09BerthTable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            var root = new GameObject("M10 third notice flow test");
            string previousLanguage = RpgUiLocalization.Language;
            bool atLinchao = true;
            bool atJingwan = false;
            var context = new ReturnFinaleFlowContext
            {
                AtLinchaoFerry = () => atLinchao,
                AtJingwanAssembly = () => atJingwan,
                ThreeRecordsMatched = () => true,
                CarriesM02BattleReport = () => false
            };
            var flow = new ReturnFinaleFlowHost(root.transform, context, read, write);

            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(flow.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M10Assembly));
                Assert.That(flow.TryOpenNextStage(), Is.True);
                Assert.That(flow.ActiveM10Host, Is.Not.Null);
                var notice = flow.ActiveM10Host.ActiveWorldNoticeView;
                Assert.That(notice, Is.Not.Null);
                StringAssert.Contains("陆钧", notice.Notice.text);
                foreach (string locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    Assert.That(notice.Heading.text, Is.EqualTo(RpgUiLocalization.Get("m10.notice.heading", locale)));
                    Assert.That(notice.Notice.text, Is.EqualTo(RpgUiLocalization.Get("m10.notice.body", locale)));
                    Assert.That(notice.AcknowledgeButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                        Is.EqualTo(RpgUiLocalization.Get("m10.notice.acknowledge", locale)));
                    Assert.That(notice.IsDelivered, Is.False);
                    Assert.That(M10WorldNoticeThreeFacts.TryReadForCurrentArrival(read, out bool observedBeforeClick), Is.True);
                    Assert.That(observedBeforeClick, Is.False);
                }

                // A hidden or interaction-locked notice must not persist acknowledgement.
                var group = notice.Panel.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                Assert.That(notice.AcknowledgeButton.IsInteractable(), Is.False);
                notice.AcknowledgeButton.onClick.Invoke();
                Assert.That(M10WorldNoticeThreeFacts.TryReadForCurrentArrival(
                    read, out bool lockedObserved), Is.True);
                Assert.That(lockedObserved, Is.False);
                Assert.That(flow.HasActiveHost, Is.True);
                Assert.That(notice.IsDelivered, Is.False);

                group.interactable = true;
                notice.Panel.gameObject.SetActive(false);
                notice.AcknowledgeButton.onClick.Invoke();
                Assert.That(M10WorldNoticeThreeFacts.TryReadForCurrentArrival(
                    read, out bool hiddenObserved), Is.True);
                Assert.That(hiddenObserved, Is.False);
                Assert.That(flow.HasActiveHost, Is.True);
                Assert.That(notice.IsDelivered, Is.False);

                notice.Panel.gameObject.SetActive(true);
                notice.AcknowledgeButton.onClick.Invoke();
                Assert.That(M10WorldNoticeThreeFacts.TryReadForCurrentArrival(
                    read, out bool observed), Is.True);
                Assert.That(observed, Is.True);
                Assert.That(flow.HasActiveHost, Is.False);

                atLinchao = false;
                atJingwan = true;
                Assert.That(flow.TryOpenNextStage(), Is.True);
                Assert.That(flow.ActiveM10Host.Session.Phase,
                    Is.EqualTo(M10AssemblyPhase.ThreeRecordReconciliation));
            }
            finally
            {
                flow.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StaleArrivalCannotAcknowledgeTheOpenNotice()
        {
            var values = new Dictionary<string, int>();
            SeedThroughM09BerthTable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            var root = new GameObject("M10 stale notice test");
            bool atLinchao = true;
            var host = new M10AssemblyHost(
                root.transform, () => false, () => true, () => false,
                read, write, () => atLinchao);

            try
            {
                Assert.That(host.TryOpen(), Is.True);
                var notice = host.ActiveWorldNoticeView;
                Assert.That(notice, Is.Not.Null);
                values[M05LandingFacts.ArrivalSequenceKey] =
                    values[M05LandingFacts.ArrivalSequenceKey] + 1;

                notice.AcknowledgeButton.onClick.Invoke();
                Assert.That(M10WorldNoticeThreeFacts.TryReadForCurrentArrival(
                    read, out bool observed), Is.True);
                Assert.That(observed, Is.False);
                Assert.That(host.ActiveWorldNoticeView, Is.Not.Null);
            }
            finally
            {
                host.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ConfirmedWriteLostAcknowledgementIsIdempotentlyRecovered()
        {
            var values = new Dictionary<string, int>();
            SeedThroughM09BerthTable(values);
            Func<string, int> read = Reader(values);
            int lostAcknowledgements = 0;
            Action<string, int> unstable = (key, value) =>
            {
                values[key] = value;
                if (key == M10WorldNoticeThreeFacts.ConfirmedKey &&
                    value == 1 && lostAcknowledgements++ == 0)
                    throw new InvalidOperationException("Lost acknowledgement after notice commit");
            };

            Assert.Throws<InvalidOperationException>(() =>
                M10WorldNoticeThreeFacts.TryRecord(read, unstable));
            Assert.That(M10WorldNoticeThreeFacts.TryReadForCurrentArrival(
                read, out bool observed), Is.True);
            Assert.That(observed, Is.True);
            Assert.That(M10WorldNoticeThreeFacts.TryRecord(
                read, unstable), Is.True);
        }

        [Test]
        public void ResetInvalidatesNoticeBeforeClearingItsVoyageIdentity()
        {
            var values = new Dictionary<string, int>();
            SeedThroughM09BerthTable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            Assert.That(M10WorldNoticeThreeFacts.TryRecord(read, write), Is.True);

            Assert.That(M10WorldNoticeThreeFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(M10WorldNoticeThreeFacts.TryReadForCurrentArrival(
                read, out bool observed), Is.True);
            Assert.That(observed, Is.False);
            Assert.That(values[M10WorldNoticeThreeFacts.ConfirmedKey], Is.Zero);
            Assert.That(values[M10WorldNoticeThreeFacts.ArrivalIdentityKey], Is.Zero);
        }

        [Test]
        public void PortraitWorldNoticeThreeIsLegibleAndClickableInEnglish()
        {
            AssertPortraitWorldNoticeThreeLayout(chinese: false);
        }

        [Test]
        public void PortraitWorldNoticeThreeIsLegibleAndClickableInChinese()
        {
            AssertPortraitWorldNoticeThreeLayout(chinese: true);
        }

        [Test]
        public void ShortPortraitWorldNoticeThreeMeets44PxTouchTargetInEnglish()
        {
            AssertShortPortraitWorldNoticeThreeLayout(chinese: false);
        }

        [Test]
        public void ShortPortraitWorldNoticeThreeMeets44PxTouchTargetInChinese()
        {
            AssertShortPortraitWorldNoticeThreeLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("M10 notice three missing border on resize");
            M10WorldNoticeThreeView view = null;
            try
            {
                view = new M10WorldNoticeThreeView(root.transform, () => true);
                Transform border = view.Panel.Find("M10 notice border");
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

        private static void AssertPortraitWorldNoticeThreeLayout(bool chinese)
        {
            var root = new GameObject("M10 notice three portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            M10WorldNoticeThreeView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                int acknowledges = 0;
                view = new M10WorldNoticeThreeView(root.transform, () =>
                {
                    acknowledges++;
                    return true;
                });
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Notice.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";

                var headingRect = view.Heading.rectTransform;
                var noticeRect = view.Notice.rectTransform;
                var buttonRect = (RectTransform)view.AcknowledgeButton.transform;
                var buttonLabel = view.AcknowledgeButton.GetComponentInChildren<Text>();

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 620f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Notice.fontSize, Is.EqualTo(29));
                Assert.That(view.Notice.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(buttonRect.sizeDelta, Is.EqualTo(new Vector2(838f, 90f)));
                Assert.That(buttonRect.rect.height / 3f, Is.GreaterThanOrEqualTo(30f));
                Assert.That(buttonRect.anchoredPosition.y - buttonRect.rect.height / 2f,
                    Is.GreaterThanOrEqualTo(view.Panel.rect.yMin + 16f));
                Assert.That(buttonLabel.fontSize, Is.EqualTo(28));
                Assert.That(buttonLabel.resizeTextMaxSize, Is.EqualTo(28));

                // Verify strict top-to-bottom non-overlapping stack inside the portrait panel.
                Assert.That(noticeRect.anchoredPosition.y + noticeRect.rect.height / 2f,
                    Is.LessThan(headingRect.anchoredPosition.y - headingRect.rect.height / 2f));
                Assert.That(buttonRect.anchoredPosition.y + buttonRect.rect.height / 2f,
                    Is.LessThan(noticeRect.anchoredPosition.y - noticeRect.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    new[] { view.AcknowledgeButton },
                    new[] { (view.Heading, 9), (view.Notice, 9), (buttonLabel, 8) });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m10-notice3-portrait" + suffix, 320, 800);

                // Restore 16:9 legacy geometry and capture at actual 960x540 resolution.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 230f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(20));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(20));
                Assert.That(view.Notice.fontSize, Is.EqualTo(18));
                Assert.That(view.Notice.resizeTextMaxSize, Is.EqualTo(18));
                Assert.That(buttonRect.sizeDelta, Is.EqualTo(new Vector2(474f, 42f)));
                Assert.That(buttonLabel.fontSize, Is.EqualTo(16));
                Assert.That(buttonLabel.resizeTextMaxSize, Is.EqualTo(16));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m10-notice3-legacy-layout" + suffix, 960, 540);

                // Return to portrait and verify clicking acknowledge records once and retires cleanly.
                view.LayoutForViewportAspect(320f / 800f);
                view.AcknowledgeButton.onClick.Invoke();
                Assert.That(acknowledges, Is.EqualTo(1));
                Assert.That(view.IsDelivered, Is.True);
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertShortPortraitWorldNoticeThreeLayout(bool chinese)
        {
            var root = new GameObject("M10 notice three short portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            M10WorldNoticeThreeView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                int acknowledges = 0;
                view = new M10WorldNoticeThreeView(root.transform, () =>
                {
                    acknowledges++;
                    return true;
                });
                view.LayoutForViewportAspect(320f / 568f);

                Canvas canvas = view.Notice.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";

                var headingRect = view.Heading.rectTransform;
                var noticeRect = view.Notice.rectTransform;
                var buttonRect = (RectTransform)view.AcknowledgeButton.transform;
                var buttonLabel = view.AcknowledgeButton.GetComponentInChildren<Text>();

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 664f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Notice.fontSize, Is.EqualTo(29));
                Assert.That(buttonRect.sizeDelta, Is.EqualTo(new Vector2(838f, 134f)));
                Assert.That(buttonRect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
                Assert.That(buttonRect.anchoredPosition.y - buttonRect.rect.height / 2f,
                    Is.GreaterThanOrEqualTo(view.Panel.rect.yMin + 16f));
                Assert.That(buttonLabel.fontSize, Is.EqualTo(28));

                // Verify strict top-to-bottom non-overlapping stack inside the short-portrait panel.
                Assert.That(noticeRect.anchoredPosition.y + noticeRect.rect.height / 2f,
                    Is.LessThan(headingRect.anchoredPosition.y - headingRect.rect.height / 2f));
                Assert.That(buttonRect.anchoredPosition.y + buttonRect.rect.height / 2f,
                    Is.LessThan(noticeRect.anchoredPosition.y - noticeRect.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    new[] { view.AcknowledgeButton },
                    new[] { (view.Heading, 9), (view.Notice, 9), (buttonLabel, 8) },
                    viewportWidth: 320,
                    viewportHeight: 568,
                    minButtonHeightPx: 44f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m10-notice3-short-portrait" + suffix, 320, 568);

                // Switching between tall portrait and short portrait must keep each geometry distinct.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 620f)));
                Assert.That(buttonRect.sizeDelta, Is.EqualTo(new Vector2(838f, 90f)));

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 664f)));
                Assert.That(buttonRect.sizeDelta, Is.EqualTo(new Vector2(838f, 134f)));

                view.AcknowledgeButton.onClick.Invoke();
                Assert.That(acknowledges, Is.EqualTo(1));
                Assert.That(view.IsDelivered, Is.True);
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx)[] labels,
            int viewportWidth = 320,
            int viewportHeight = 800,
            float minButtonHeightPx = 29.5f)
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
            var probeObject = new GameObject(
                $"M10 notice three {viewportWidth}x{viewportHeight} canvas raycast",
                typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(viewportWidth, viewportHeight, 24);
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
                canvas.scaleFactor = Mathf.Min(
                    (float)viewportWidth / scaler.referenceResolution.x,
                    (float)viewportHeight / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= viewportWidth && low.y >= 0f && high.y <= viewportHeight &&
                        high.y - low.y >= minButtonHeightPx, Is.True,
                        button.name + $" must fit the {viewportWidth}x{viewportHeight} viewport and meet the {minButtonHeightPx}px touch floor.");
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

                foreach (var (label, minRenderedPx) in labels)
                {
                    var actual = label.cachedTextGenerator;
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * canvas.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        label.name + " rendered font size must reach portrait readability floor.");
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit
                        ? Mathf.RoundToInt(renderedFontPx / settings.scaleFactor)
                        : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var unclipped = new TextGenerator();
                    Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, label.name);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0), label.name);
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        label.name + " must render unclipped at portrait size.");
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
