using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RC01ChenYanViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static RC01ChenYanSession CreateSession(Dictionary<string, int> values)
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
                boardedFirstBatchCount: 10,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Arrested, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector,
                taoJiRescued: false), read, write), Is.True);

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);

            Assert.That(RC01ChenYanSession.TryCreateFromSavedFacts(read, out RC01ChenYanSession session), Is.True);
            return session;
        }

        private static void AdvanceToRosterDecision(RC01ChenYanView view)
        {
            view.WristScarButton.onClick.Invoke();
            view.DoughTuneButton.onClick.Invoke();
            view.ShrineTabletButton.onClick.Invoke();
            view.ConfrontButton.onClick.Invoke();
            view.TalkLinSuButton.onClick.Invoke();
            view.TalkQiuniangButton.onClick.Invoke();
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("RC01 view partial teardown");
            var values = new Dictionary<string, int>();
            string previousLanguage = RpgUiLocalization.Language;
            RC01ChenYanView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                RC01ChenYanSession session = CreateSession(values);
                int calls = 0;
                view = new RC01ChenYanView(root.transform, session, _ => calls++);

                var scarBtn = view.WristScarButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => scarBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
                Assert.That(session.CluesFound, Is.EqualTo(RC01FerryClues.None));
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
            var root = new GameObject("RC01 view invalid aspects");
            var values = new Dictionary<string, int>();
            RC01ChenYanView view = null;
            try
            {
                RC01ChenYanSession session = CreateSession(values);
                view = new RC01ChenYanView(root.transform, session, _ => { });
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

        private static void AssertEffectiveInputLock(
            RC01ChenYanView view, CanvasGroup group, Dictionary<string, int> values)
        {
            var session = view.Session;
            var stage = session.Stage;
            var clues = session.CluesFound;
            var order = session.TalkOrder;
            bool admitted = session.IdentityAdmitted;
            bool linSu = session.LinSuTalked;
            bool qiuniang = session.QiuniangTalked;
            var before = new Dictionary<string, int>(values);
            Action clickAll = () =>
            {
                view.WristScarButton.onClick.Invoke();
                view.DoughTuneButton.onClick.Invoke();
                view.ShrineTabletButton.onClick.Invoke();
            };
            Action assertUnchanged = () =>
            {
                Assert.That(session.Stage, Is.EqualTo(stage));
                Assert.That(session.CluesFound, Is.EqualTo(clues));
                Assert.That(session.TalkOrder, Is.EqualTo(order));
                Assert.That(session.IdentityAdmitted, Is.EqualTo(admitted));
                Assert.That(session.LinSuTalked, Is.EqualTo(linSu));
                Assert.That(session.QiuniangTalked, Is.EqualTo(qiuniang));
                CollectionAssert.AreEquivalent(before, values);
            };

            group.interactable = false;
            clickAll();
            assertUnchanged();
            group.interactable = true;
            view.Panel.gameObject.SetActive(false);
            clickAll();
            assertUnchanged();
            view.Panel.gameObject.SetActive(true);
        }

        [Test]
        public void EffectiveInputLockPreservesQiuniangFirstAndExplicitRosterDecision()
        {
            AssertEffectiveInputLockPreservesInterviewOrderAndExplicitRosterDecision(true);
        }

        [Test]
        public void EffectiveInputLockPreservesLinSuFirstAndExplicitRosterDecision()
        {
            AssertEffectiveInputLockPreservesInterviewOrderAndExplicitRosterDecision(false);
        }

        private static void AssertEffectiveInputLockPreservesInterviewOrderAndExplicitRosterDecision(bool qiuniangFirst)
        {
            var root = new GameObject("RC01 effective input lock");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC01ChenYanView view = null;
            try
            {
                RC01ChenYanSession session = CreateSession(values);
                RC01TestFacts.ApproveIdentityRegistration(read, write, RC01ChenYanOutcome.IssueNewReturneeName, RC01Registrar.YiLei);
                int submissions = 0;
                view = new RC01ChenYanView(root.transform, session, outcome =>
                {
                    submissions++;
                    Assert.That(session.TrySettleRosterEntry(outcome, read, write), Is.True);
                });
                var group = root.AddComponent<CanvasGroup>();

                AssertEffectiveInputLock(view, group, values);
                view.WristScarButton.onClick.Invoke();
                AssertEffectiveInputLock(view, group, values);
                view.DoughTuneButton.onClick.Invoke();
                view.ShrineTabletButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(RC01InvestigationStage.IdentityConfrontation));
                AssertEffectiveInputLock(view, group, values);
                view.ConfrontButton.onClick.Invoke();

                Assert.That(session.Stage, Is.EqualTo(RC01InvestigationStage.TwoHomesTalk));
                AssertEffectiveInputLock(view, group, values);
                if (qiuniangFirst)
                    view.TalkQiuniangButton.onClick.Invoke();
                else
                    view.TalkLinSuButton.onClick.Invoke();
                AssertEffectiveInputLock(view, group, values);
                if (qiuniangFirst)
                    view.TalkLinSuButton.onClick.Invoke();
                else
                    view.TalkQiuniangButton.onClick.Invoke();

                Assert.That(session.Stage, Is.EqualTo(RC01InvestigationStage.RosterDecision));
                AssertEffectiveInputLock(view, group, values);
                Assert.That(submissions, Is.Zero);
                Assert.That(read(RC01ChenYanFacts.ConfirmedKey), Is.Zero);
                Assert.That(view.NewReturneeNameButton.IsInteractable(), Is.True);
                view.NewReturneeNameButton.onClick.Invoke();
                view.ConfirmChenYanButton.onClick.Invoke();
                view.RestoreLivingButton.onClick.Invoke();

                Assert.That(submissions, Is.EqualTo(1));
                Assert.That(session.IsResolved, Is.True);
                Assert.That(RC01ChenYanFacts.TryRead(read, out RC01ChenYanRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.CluesFound, Is.EqualTo(RC01FerryClues.All));
                Assert.That(saved.Value.TalkOrder, Is.EqualTo(qiuniangFirst
                    ? RC01TalkOrder.QiuniangFirst : RC01TalkOrder.LinSuFirst));
                Assert.That(saved.Value.Atmosphere, Is.EqualTo(qiuniangFirst
                    ? RC01TalkAtmosphere.CalmWithLinSu : RC01TalkAtmosphere.GuardedWithQiuniang));
                Assert.That(saved.Value.Outcome, Is.EqualTo(RC01ChenYanOutcome.IssueNewReturneeName));
                Assert.That(saved.Value.LinSuRegisterNoteRecorded, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantOutcomeSubmitClickIsIgnoredDuringSubmissionCallback()
        {
            var root = new GameObject("RC01 view reentrant submit");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC01ChenYanView view = null;
            try
            {
                RC01ChenYanSession session = CreateSession(values);
                RC01TestFacts.ApproveIdentityRegistration(read, write, RC01ChenYanOutcome.RestoreLivingName);
                int invocations = 0;
                view = new RC01ChenYanView(root.transform, session, outcome =>
                {
                    invocations++;
                    Assert.That(view.ConfirmChenYanButton.interactable, Is.False);
                    view.ConfirmChenYanButton.onClick.Invoke();
                    Assert.That(session.TrySettleRosterEntry(outcome, read, write), Is.True);
                });

                AdvanceToRosterDecision(view);
                view.RestoreLivingButton.onClick.Invoke();
                view.ConfirmChenYanButton.onClick.Invoke();

                Assert.That(invocations, Is.EqualTo(1));
                Assert.That(session.IsResolved, Is.True);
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
            var root = new GameObject("RC01 view dispose in callback");
            var values = new Dictionary<string, int>();
            RC01ChenYanView view = null;
            try
            {
                RC01ChenYanSession session = CreateSession(values);
                view = new RC01ChenYanView(root.transform, session, _ =>
                {
                    view.Dispose();
                    throw new InvalidOperationException("Simulated RC01 teardown during submit");
                });

                AdvanceToRosterDecision(view);
                view.KeepDeadButton.onClick.Invoke();
                Assert.Throws<InvalidOperationException>(() => view.ConfirmChenYanButton.onClick.Invoke());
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
        public void PortraitChenYanScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitChenYanLayout(chinese: false);
        }

        [Test]
        public void PortraitChenYanScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitChenYanLayout(chinese: true);
        }

        [Test]
        public void ShortPortraitChenYanFerryCluesReach44PxInEnglish()
        {
            AssertPortraitChenYanLayout(chinese: false, shortCase: true);
        }

        [Test]
        public void ShortPortraitChenYanFerryCluesReach44PxInChinese()
        {
            AssertPortraitChenYanLayout(chinese: true, shortCase: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("RC01 missing border on resize");
            var values = new Dictionary<string, int>();
            RC01ChenYanView view = null;
            try
            {
                RC01ChenYanSession session = CreateSession(values);
                view = new RC01ChenYanView(root.transform, session, _ => { });
                Transform border = view.Panel.Find("RC01 chen yan border");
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

        private static void AssertPortraitChenYanLayout(bool chinese, bool shortCase = false)
        {
            var root = new GameObject("RC01 portrait regression");
            var values = new Dictionary<string, int>();
            string savedLanguage = RpgUiLocalization.Language;
            RC01ChenYanView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                RC01ChenYanSession session = CreateSession(values);
                view = new RC01ChenYanView(root.transform, session, _ => { });
                int height = shortCase ? 568 : 800;
                float targetPx = shortCase ? 44f : 24f;
                view.LayoutForViewportAspect(320f / height);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var choices = new[]
                {
                    view.WristScarButton,
                    view.DoughTuneButton,
                    view.ShrineTabletButton
                };
                var choiceLabels = new[]
                {
                    choices[0].GetComponentInChildren<Text>(true),
                    choices[1].GetComponentInChildren<Text>(true),
                    choices[2].GetComponentInChildren<Text>(true)
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, shortCase ? 1000f : 780f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 320f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(1f, 1f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, shortCase ? 132f : 72f)));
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
                    }, viewportHeight: height, minButtonHeight: targetPx - 0.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, (shortCase ? "rc01-chenyan-short-reading" : "rc01-chenyan-portrait-reading") + suffix, 320, height);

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
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(targetPx));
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
                        (choiceLabels[0], 8, "WristScar"),
                        (choiceLabels[1], 8, "DoughTune"),
                        (choiceLabels[2], 8, "ShrineTablet")
                    }, viewportHeight: height, minButtonHeight: targetPx - 0.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, (shortCase ? "rc01-chenyan-short-choices" : "rc01-chenyan-portrait-choices") + suffix, 320, height);

                if (shortCase)
                {
                    var beforeClues = session.CluesFound;
                    view.WristScarButton.onClick.Invoke();
                    Assert.That(session.CluesFound, Is.EqualTo(beforeClues | RC01FerryClues.WristScar));
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(((RectTransform)choices[0].transform).sizeDelta.y, Is.EqualTo(72f));
                    view.Pager.FinishAll();
                }

                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 88f)));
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
                        Is.EqualTo(new Vector2(272f, 38f)));
                    Assert.That(choiceLabels[i].fontSize, Is.EqualTo(13));
                    Assert.That(choiceLabels[i].resizeTextMaxSize, Is.EqualTo(13));
                }
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, (shortCase ? "rc01-chenyan-after-short-legacy" : "rc01-chenyan-legacy-layout") + suffix, 960, 540);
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
            int viewportHeight = 800, float minButtonHeight = 23.5f)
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
            var probeObject = new GameObject("RC01 320x800 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, viewportHeight, 24);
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
                    viewportHeight / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= viewportHeight &&
                        high.y - low.y >= minButtonHeight, Is.True,
                        button.name + " must fit the evidence viewport and meet the expected touch floor.");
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
