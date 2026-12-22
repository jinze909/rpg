using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RC02ZhengYuanViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static RC02ZhengYuanSession CreateSession(Dictionary<string, int> values)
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

            Assert.That(RC02ZhengYuanSession.TryCreateFromSavedFacts(
                read, realZhengYuanFound: false, out RC02ZhengYuanSession session), Is.True);
            return session;
        }

        private static void AdvanceToDeskDecision(RC02ZhengYuanView view)
        {
            view.ToothCheckButton.onClick.Invoke();
            view.FlankQuestionButton.onClick.Invoke();
            view.HandQuestionButton.onClick.Invoke();
            view.HearConfessionButton.onClick.Invoke();
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("RC02 view partial teardown");
            var values = new Dictionary<string, int>();
            string previousLanguage = RpgUiLocalization.Language;
            RC02ZhengYuanView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                RC02ZhengYuanSession session = CreateSession(values);
                int calls = 0;
                view = new RC02ZhengYuanView(root.transform, session, () => true, _ => calls++);

                var toothBtn = view.ToothCheckButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => toothBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
                Assert.That(session.ChecksCompleted, Is.EqualTo(RC02IntakeChecks.None));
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
            var root = new GameObject("RC02 view invalid aspects");
            var values = new Dictionary<string, int>();
            RC02ZhengYuanView view = null;
            try
            {
                RC02ZhengYuanSession session = CreateSession(values);
                view = new RC02ZhengYuanView(root.transform, session, () => true, _ => { });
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
            RC02ZhengYuanView view, CanvasGroup group, Dictionary<string, int> values,
            Func<int> willingnessCalls, Func<int> submissions)
        {
            var session = view.Session;
            var stage = session.Stage;
            var checks = session.ChecksCompleted;
            bool confession = session.RoofConfessionHeard;
            bool motherCalled = session.MotherCalledShiLeng;
            bool consented = session.ShiLengConsented;
            int beforeWillingness = willingnessCalls();
            int beforeSubmissions = submissions();
            var before = new Dictionary<string, int>(values);
            Action clickAll = () =>
            {
                view.ToothCheckButton.onClick.Invoke();
                view.FlankQuestionButton.onClick.Invoke();
                view.HandQuestionButton.onClick.Invoke();
            };
            Action assertUnchanged = () =>
            {
                Assert.That(session.Stage, Is.EqualTo(stage));
                Assert.That(session.ChecksCompleted, Is.EqualTo(checks));
                Assert.That(session.RoofConfessionHeard, Is.EqualTo(confession));
                Assert.That(session.MotherCalledShiLeng, Is.EqualTo(motherCalled));
                Assert.That(session.ShiLengConsented, Is.EqualTo(consented));
                Assert.That(willingnessCalls(), Is.EqualTo(beforeWillingness));
                Assert.That(submissions(), Is.EqualTo(beforeSubmissions));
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
        public void EffectiveInputLockPreservesConsentAndExplicitAdoptionRegistration()
        {
            var root = new GameObject("RC02 effective input lock");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC02ZhengYuanView view = null;
            try
            {
                RC02ZhengYuanSession session = CreateSession(values);
                bool willing = false;
                int willingnessCalls = 0;
                int submissions = 0;
                view = new RC02ZhengYuanView(root.transform, session,
                    () => { willingnessCalls++; return willing; },
                    resolution =>
                    {
                        submissions++;
                        Assert.That(session.TrySettleResolution(resolution, read, write), Is.True);
                    });
                var group = root.AddComponent<CanvasGroup>();
                Action assertLocked = () => AssertEffectiveInputLock(
                    view, group, values, () => willingnessCalls, () => submissions);

                assertLocked();
                view.ToothCheckButton.onClick.Invoke();
                assertLocked();
                view.FlankQuestionButton.onClick.Invoke();
                view.HandQuestionButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(RC02Stage.RoofConfession));
                assertLocked();
                view.HearConfessionButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(RC02Stage.DeskDecision));
                assertLocked();

                view.BeginAdoptionButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(RC02Stage.AdoptionNameMoment));
                assertLocked();
                view.WaitQuietlyButton.onClick.Invoke();
                Assert.That(willingnessCalls, Is.EqualTo(1));
                Assert.That(session.Stage, Is.EqualTo(RC02Stage.DeskDecision));
                Assert.That(session.MotherCalledShiLeng, Is.False);
                Assert.That(session.ShiLengConsented, Is.False);
                Assert.That(read(RC02ZhengYuanFacts.ConfirmedKey), Is.Zero);

                willing = true;
                assertLocked();
                view.BeginAdoptionButton.onClick.Invoke();
                assertLocked();
                view.WaitQuietlyButton.onClick.Invoke();
                Assert.That(willingnessCalls, Is.EqualTo(2));
                Assert.That(session.MotherCalledShiLeng, Is.True);
                Assert.That(session.ShiLengConsented, Is.True);
                assertLocked();
                Assert.That(submissions, Is.Zero);
                Assert.That(read(RC02ZhengYuanFacts.ConfirmedKey), Is.Zero);

                view.ConfirmAdoptionButton.onClick.Invoke();
                view.ExposeButton.onClick.Invoke();
                Assert.That(submissions, Is.EqualTo(1));
                Assert.That(session.IsResolved, Is.True);
                Assert.That(RC02ZhengYuanFacts.TryRead(read, out RC02ZhengYuanRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.ChecksCompleted, Is.EqualTo(RC02IntakeChecks.All));
                Assert.That(saved.Value.RoofConfessionHeard, Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC02Resolution.AdoptAsShiLeng));
                Assert.That(saved.Value.MotherCalledShiLeng, Is.True);
                Assert.That(saved.Value.ShiLengConsented, Is.True);
                Assert.That(saved.Value.RealZhengYuanFound, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantResolutionSubmitClickIsIgnoredDuringSubmissionCallback()
        {
            var root = new GameObject("RC02 view reentrant submit");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC02ZhengYuanView view = null;
            try
            {
                RC02ZhengYuanSession session = CreateSession(values);
                int invocations = 0;
                view = new RC02ZhengYuanView(root.transform, session, () => true, resolution =>
                {
                    invocations++;
                    Assert.That(view.ExceptionButton.interactable, Is.False);
                    view.ExceptionButton.onClick.Invoke();
                    Assert.That(session.TrySettleResolution(resolution, read, write), Is.True);
                });

                AdvanceToDeskDecision(view);
                view.ExceptionButton.onClick.Invoke();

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
            var root = new GameObject("RC02 view dispose in callback");
            var values = new Dictionary<string, int>();
            RC02ZhengYuanView view = null;
            try
            {
                RC02ZhengYuanSession session = CreateSession(values);
                view = new RC02ZhengYuanView(root.transform, session, () => true, _ =>
                {
                    view.Dispose();
                    throw new InvalidOperationException("Simulated RC02 teardown during submit");
                });

                AdvanceToDeskDecision(view);
                Assert.Throws<InvalidOperationException>(() => view.ExposeButton.onClick.Invoke());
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
        public void PortraitZhengYuanScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitZhengYuanLayout(chinese: false);
        }

        [Test]
        public void PortraitZhengYuanScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitZhengYuanLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("RC02 missing border on resize");
            var values = new Dictionary<string, int>();
            RC02ZhengYuanView view = null;
            try
            {
                RC02ZhengYuanSession session = CreateSession(values);
                view = new RC02ZhengYuanView(root.transform, session, () => true, _ => { });
                Transform border = view.Panel.Find("RC02 zheng yuan border");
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

        private static void AssertPortraitZhengYuanLayout(bool chinese)
        {
            var root = new GameObject("RC02 portrait regression");
            var values = new Dictionary<string, int>();
            string savedLanguage = RpgUiLocalization.Language;
            RC02ZhengYuanView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                RC02ZhengYuanSession session = CreateSession(values);
                view = new RC02ZhengYuanView(root.transform, session, () => true, _ => { });
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var choices = new[]
                {
                    view.ToothCheckButton,
                    view.FlankQuestionButton,
                    view.HandQuestionButton
                };
                var choiceLabels = new[]
                {
                    choices[0].GetComponentInChildren<Text>(true),
                    choices[1].GetComponentInChildren<Text>(true),
                    choices[2].GetComponentInChildren<Text>(true)
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 780f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 320f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(view.Pager.PageIndex, Is.EqualTo(0));

                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (nextLabel, 9, "NextLabel")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc02-zheng-yuan-portrait-reading" + suffix, 320, 800);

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
                        (choiceLabels[0], 8, "ToothCheck"),
                        (choiceLabels[1], 8, "FlankQuestion"),
                        (choiceLabels[2], 8, "HandQuestion")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc02-zheng-yuan-portrait-choices" + suffix, 320, 800);

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 88f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(15));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(15));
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
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc02-zheng-yuan-legacy-layout" + suffix, 960, 540);

                // Return to portrait and verify intake check advances cleanly.
                view.LayoutForViewportAspect(320f / 800f);
                view.Pager.FinishAll();
                view.ToothCheckButton.onClick.Invoke();
                Assert.That((session.ChecksCompleted & RC02IntakeChecks.UpperLeftToothCheck) != 0, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ShortIntakeButtonsReach44PxInEnglish()
        {
            AssertShortIntake(false);
        }

        [Test]
        public void ShortIntakeButtonsReach44PxInChinese()
        {
            AssertShortIntake(true);
        }

        private static void AssertShortIntake(bool chinese)
        {
            var root = new GameObject("RC02 short intake");
            var values = new Dictionary<string, int>();
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                RC02ZhengYuanSession session = CreateSession(values);
                var before = new Dictionary<string, int>(values);
                using (var view = new RC02ZhengYuanView(root.transform, session, () => true,
                    _ => Assert.Fail("Intake checks cannot submit a resolution.")))
                {
                    Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                    view.LayoutForViewportAspect(320f / 568f);
                    Assert.That(view.Pager.IsReading, Is.True);
                    var nextRect = (RectTransform)view.Pager.NextButton.transform;
                    Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 132f)));
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "rc02-reading-320x568-" + (chinese ? "zh" : "en"), 320, 568);
                    AssertNativePortraitRender(canvas, new[] { view.Pager.NextButton }, new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.NextButton.GetComponentInChildren<Text>(true), 9, "NextLabel")
                    }, 568, 43.9f);

                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                    view.Pager.FinishAll();
                    view.LayoutForViewportAspect(320f / 568f);
                    Assert.That(view.Pager.IsReading, Is.False);
                    Assert.That(session.Stage, Is.EqualTo(RC02Stage.IntakeVerification));
                    var controls = new[]
                    {
                        view.ToothCheckButton,
                        view.FlankQuestionButton,
                        view.HandQuestionButton
                    };
                    foreach (var button in controls)
                    {
                        Assert.That(button.IsInteractable(), Is.True);
                        Assert.That(((RectTransform)button.transform).rect.height, Is.EqualTo(132f));
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "rc02-intake-320x568-" + (chinese ? "zh" : "en"), 320, 568);
                    AssertNativePortraitRender(canvas, controls, new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (controls[0].GetComponentInChildren<Text>(true), 8, "ToothCheck"),
                        (controls[1].GetComponentInChildren<Text>(true), 8, "FlankQuestion"),
                        (controls[2].GetComponentInChildren<Text>(true), 8, "HandQuestion")
                    }, 568, 43.9f, hit =>
                    {
                        hit(controls[0]);
                        Assert.That((session.ChecksCompleted & RC02IntakeChecks.UpperLeftToothCheck) != 0, Is.True);
                        Assert.That(session.Stage, Is.EqualTo(RC02Stage.IntakeVerification));
                    });
                    CollectionAssert.AreEquivalent(before, values, "Intake checks must not write final case facts.");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels, int height = 800,
            float minHitHeight = 23.5f, Action<Action<Button>> drive = null)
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
            var probeObject = new GameObject("RC02 320x800 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, height, 24);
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
                    height / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= height &&
                        high.y - low.y >= minHitHeight, Is.True, button.name + " must fit the evidence viewport.");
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
                drive?.Invoke(button =>
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    data.position = new Vector2((low.x + high.x) * 0.5f, low.y + 1f);
                    hits.Clear();
                    raycaster.Raycast(data, hits);
                    Assert.That(hits, Is.Not.Empty);
                    Assert.That(ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data,
                        ExecuteEvents.pointerClickHandler), Is.SameAs(button.gameObject));
                });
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
