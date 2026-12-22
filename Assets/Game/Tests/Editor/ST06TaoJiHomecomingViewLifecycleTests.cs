using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ST06TaoJiHomecomingViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static ST06TaoJiHomecomingSession CreateSession(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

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
                boardedFirstBatchCount: 300,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Arrested, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector,
                taoJiRescued: true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);

            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(
                read, out ST06TaoJiHomecomingSession session), Is.True);
            return session;
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("ST06 view partial teardown");
            var values = new Dictionary<string, int>();
            string previousLanguage = RpgUiLocalization.Language;
            ST06TaoJiHomecomingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                ST06TaoJiHomecomingSession session = CreateSession(values);
                int calls = 0;
                view = new ST06TaoJiHomecomingView(root.transform, session, _ => calls++);

                var refundBtn = view.RefundRebuildButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => refundBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.ResolveChair));
                Assert.That(view.Panel == null, Is.True);

                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidViewportAspectsAreIgnoredWithoutDistortingPanelScale()
        {
            var root = new GameObject("ST06 view invalid aspects");
            var values = new Dictionary<string, int>();
            ST06TaoJiHomecomingView view = null;
            try
            {
                ST06TaoJiHomecomingSession session = CreateSession(values);
                view = new ST06TaoJiHomecomingView(root.transform, session, _ => { });
                view.LayoutForViewportAspect(16f / 9f);
                Vector3 baselineScale = view.Panel.localScale;

                foreach (float invalidAspect in new[]
                    { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(invalidAspect));
                    Assert.That(view.Panel.localScale, Is.EqualTo(baselineScale));
                }
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EffectiveInputLockPreservesUnremediatedCoverUpWithoutDinner()
        {
            AssertEffectiveInputLockPreservesCoverUpAndDinnerFacts(false);
        }

        [Test]
        public void EffectiveInputLockAllowsExplicitRemediationAndDinnerAfterUnlock()
        {
            AssertEffectiveInputLockPreservesCoverUpAndDinnerFacts(true);
        }

        private static void AssertEffectiveInputLockPreservesCoverUpAndDinnerFacts(bool remediate)
        {
            var root = new GameObject("ST06 effective input lock");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            ST06TaoJiHomecomingView view = null;
            try
            {
                ST06TaoJiHomecomingSession session = CreateSession(values);
                int saves = 0;
                view = new ST06TaoJiHomecomingView(root.transform, session, s =>
                {
                    saves++;
                    Assert.That(s.TrySettle(read, (k, v) => values[k] = v), Is.True);
                });
                var group = root.AddComponent<CanvasGroup>();
                group.interactable = false;
                Assert.That(view.RefundRebuildButton.IsInteractable(), Is.False);
                view.RefundRebuildButton.onClick.Invoke();
                Assert.That(session.ChairResolution.HasValue, Is.False);
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.TeachJointButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.ResolveChair));
                Assert.That(session.ChairResolution.HasValue, Is.False);

                view.Panel.gameObject.SetActive(true);
                view.CoverUpButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.PostResolution));
                Assert.That(session.HasUnremediatedCoverUpTrustLoss, Is.True);

                group.interactable = false;
                view.RemediateCoverUpButton.onClick.Invoke();
                view.HoldWelcomeDinnerButton.onClick.Invoke();
                view.SettleButton.onClick.Invoke();
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.RemediateCoverUpButton.onClick.Invoke();
                view.HoldWelcomeDinnerButton.onClick.Invoke();
                view.SettleButton.onClick.Invoke();
                Assert.That(session.HasUnremediatedCoverUpTrustLoss, Is.True);
                Assert.That(session.WelcomeDinnerHeld, Is.False);
                Assert.That(session.IsSettled, Is.False);
                Assert.That(saves, Is.Zero);
                Assert.That(read(ST06TaoJiHomecomingFacts.ConfirmedKey), Is.Zero);

                view.Panel.gameObject.SetActive(true);
                if (remediate)
                {
                    view.RemediateCoverUpButton.onClick.Invoke();
                    view.HoldWelcomeDinnerButton.onClick.Invoke();
                }
                view.SettleButton.onClick.Invoke();
                view.SettleButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Completed));
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.ChairResolution, Is.EqualTo(ST06ChairResolution.CoverUp));
                Assert.That(saved.Value.CoverUpRemediated, Is.EqualTo(remediate));
                Assert.That(saved.Value.WelcomeDinnerHeld, Is.EqualTo(remediate));
                Assert.That(saved.Value.HasUnremediatedCoverUpTrustLoss, Is.EqualTo(!remediate));
                Assert.That(saved.Value.LetterStatus, Is.EqualTo(ST06LetterStatus.NotSent));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantSettleClickIsIgnoredDuringSettlementCallback()
        {
            var root = new GameObject("ST06 view reentrant settle");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ST06TaoJiHomecomingView view = null;
            try
            {
                ST06TaoJiHomecomingSession session = CreateSession(values);
                int invocations = 0;
                view = new ST06TaoJiHomecomingView(root.transform, session, activeSession =>
                {
                    invocations++;
                    Assert.That(view.SettleButton.interactable, Is.False);
                    view.SettleButton.onClick.Invoke();
                    Assert.That(activeSession.TrySettle(read, write), Is.True);
                });

                view.TeachJointButton.onClick.Invoke();
                view.SettleButton.onClick.Invoke();

                Assert.That(invocations, Is.EqualTo(1));
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Completed));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposingViewInsideThrowingCallbackDoesNotThrowOnFinallyRefresh()
        {
            var root = new GameObject("ST06 view dispose in callback");
            var values = new Dictionary<string, int>();
            ST06TaoJiHomecomingView view = null;
            try
            {
                ST06TaoJiHomecomingSession session = CreateSession(values);
                view = new ST06TaoJiHomecomingView(root.transform, session, _ =>
                {
                    view.Dispose();
                    throw new InvalidOperationException("Simulated ST06 teardown during settle");
                });

                view.RefundRebuildButton.onClick.Invoke();
                Assert.Throws<InvalidOperationException>(() => view.SettleButton.onClick.Invoke());
                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitHomecomingScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitHomecomingLayout(chinese: false);
        }

        [Test]
        public void PortraitHomecomingScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitHomecomingLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("ST06 missing border on resize");
            var values = new Dictionary<string, int>();
            ST06TaoJiHomecomingView view = null;
            try
            {
                ST06TaoJiHomecomingSession session = CreateSession(values);
                view = new ST06TaoJiHomecomingView(root.transform, session, _ => { });
                Transform border = view.Panel.Find("ST06 homecoming border");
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

        private static void AssertPortraitHomecomingLayout(bool chinese)
        {
            var root = new GameObject("ST06 portrait regression");
            var values = new Dictionary<string, int>();
            string savedLanguage = RpgUiLocalization.Language;
            ST06TaoJiHomecomingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                ST06TaoJiHomecomingSession session = CreateSession(values);
                view = new ST06TaoJiHomecomingView(root.transform, session, _ => { });
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var choices = new[]
                {
                    view.RefundRebuildButton,
                    view.TeachJointButton,
                    view.TaoJiExplainsButton,
                    view.CoverUpButton
                };
                var choiceLabels = new[]
                {
                    choices[0].GetComponentInChildren<Text>(true),
                    choices[1].GetComponentInChildren<Text>(true),
                    choices[2].GetComponentInChildren<Text>(true),
                    choices[3].GetComponentInChildren<Text>(true)
                };

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 132f)));
                foreach (var choice in choices)
                {
                    var group = choice.GetComponent<CanvasGroup>();
                    Assert.That(group.blocksRaycasts, Is.False, choice.name);
                }
                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[] { (view.Heading, 8, "Heading"), (nextLabel, 9, "NextLabel") },
                    320, 568, 43.9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st06-homecoming-short-reading" + suffix, 320, 568);
                view.LayoutForViewportAspect(320f / 800f);

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 860f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 316f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(1f, 1f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(view.Pager.IsReading, Is.True);

                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (nextLabel, 9, "NextLabel")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st06-homecoming-portrait-reading" + suffix, 320, 800);

                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                view.Pager.FinishAll();
                Assert.That(view.Pager.IsReading, Is.False);

                float previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < choices.Length; i++)
                {
                    var rect = (RectTransform)choices[i].transform;
                    Assert.That(choices[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                    Assert.That(choiceLabels[i].fontSize, Is.EqualTo(28));
                    Assert.That(choiceLabels[i].resizeTextMaxSize, Is.EqualTo(28));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    choices,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (choiceLabels[0], 8, "RefundRebuild"),
                        (choiceLabels[1], 8, "TeachJoint"),
                        (choiceLabels[2], 8, "TaoJiExplains"),
                        (choiceLabels[3], 8, "CoverUp")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st06-homecoming-portrait-choices" + suffix, 320, 800);

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1068f)));
                float shortPreviousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < choices.Length; i++)
                {
                    var rect = (RectTransform)choices[i].transform;
                    Assert.That(choices[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(842f, 132f)));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(shortPreviousBottom));
                    shortPreviousBottom = bottom;
                }
                Assert.That(shortPreviousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));
                AssertNativePortraitRender(canvas,
                    choices,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (choiceLabels[0], 8, "RefundRebuild"),
                        (choiceLabels[1], 8, "TeachJoint"),
                        (choiceLabels[2], 8, "TaoJiExplains"),
                        (choiceLabels[3], 8, "CoverUp")
                    },
                    320, 568, 43.9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st06-homecoming-short-choices" + suffix, 320, 568);

                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 84f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(15));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(15));
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                for (int i = 0; i < choices.Length; i++)
                {
                    Assert.That(((RectTransform)choices[i].transform).sizeDelta,
                        Is.EqualTo(new Vector2(414f, 36f)));
                    Assert.That(choiceLabels[i].fontSize, Is.EqualTo(14));
                    Assert.That(choiceLabels[i].resizeTextMaxSize, Is.EqualTo(14));
                }
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st06-homecoming-legacy-layout" + suffix, 960, 540);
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
            (Text label, int minRenderedPx, string fieldName)[] labels,
            int viewportWidth = 320,
            int viewportHeight = 800,
            float minButtonHeightPx = 23.5f)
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
            var probeObject = new GameObject($"ST06 {viewportWidth}x{viewportHeight} canvas raycast", typeof(Camera));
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
                canvas.scaleFactor = Mathf.Min((float)viewportWidth / scaler.referenceResolution.x,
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
                        $"{button.name} must fit {viewportWidth}x{viewportHeight} and meet the {minButtonHeightPx:0.#}px touch floor.");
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
