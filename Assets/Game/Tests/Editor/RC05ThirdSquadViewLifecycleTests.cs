using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RC05ThirdSquadViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static RC05ThirdSquadSession CreateSession(Dictionary<string, int> values)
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

            Assert.That(RC05ThirdSquadSession.TryCreateFromSavedFacts(
                read, oldWomanStoneTriggered: false, out RC05ThirdSquadSession session), Is.True);
            return session;
        }

        private static void AdvanceToThreePartyDecision(RC05ThirdSquadView view)
        {
            view.ObserveRollCallButton.onClick.Invoke();
            view.DeliverSaltGrainButton.onClick.Invoke();
            view.ProceedTalksButton.onClick.Invoke();
        }

        [Test]
        public void EffectiveInputLockProtectsDeliveryIdentityAndExplicitSettlement()
        {
            var root = new GameObject("RC05 effective input lock");
            var group = root.AddComponent<CanvasGroup>();
            var values = new Dictionary<string, int>();
            RC05ThirdSquadView view = null;
            try
            {
                RC05ThirdSquadSession session = CreateSession(values);
                int boatCalls = 0, rosterCalls = 0, testimonyCalls = 0, talksCalls = 0, submits = 0;
                bool boatMatched = false, rosterChecked = false, testimonyConfirmed = false;
                view = new RC05ThirdSquadView(root.transform, session,
                    () => { boatCalls++; return boatMatched; },
                    () => { rosterCalls++; return rosterChecked; },
                    () => { testimonyCalls++; return testimonyConfirmed; },
                    () => { talksCalls++; return false; },
                    resolution =>
                    {
                        submits++;
                        Assert.That(session.TrySettleResolution(
                            resolution, Reader(values), (key, value) => values[key] = value), Is.True);
                    });

                void AssertBlockedClicks()
                {
                    var stage = session.Stage;
                    bool roll = session.RollCallObserved;
                    bool delivery = session.TrialDeliveryVerified;
                    bool stone = session.OldWomanStoneMentioned;
                    bool identity = session.RealZhengYuanVerified;
                    bool skirmish = session.SkirmishOccurred;
                    int[] counts = { boatCalls, rosterCalls, testimonyCalls, talksCalls, submits };
                    var before = new Dictionary<string, int>(values);
                    void InvokeAll()
                    {
                        view.ObserveRollCallButton.onClick.Invoke();
                        view.VerifyZhengYuanButton.onClick.Invoke();
                        view.ProceedTalksButton.onClick.Invoke();
                    }

                    group.interactable = false;
                    InvokeAll();
                    group.interactable = true;
                    view.Panel.gameObject.SetActive(false);
                    InvokeAll();
                    view.Panel.gameObject.SetActive(true);

                    Assert.That(session.Stage, Is.EqualTo(stage));
                    Assert.That(session.RollCallObserved, Is.EqualTo(roll));
                    Assert.That(session.TrialDeliveryVerified, Is.EqualTo(delivery));
                    Assert.That(session.OldWomanStoneMentioned, Is.EqualTo(stone));
                    Assert.That(session.RealZhengYuanVerified, Is.EqualTo(identity));
                    Assert.That(session.SkirmishOccurred, Is.EqualTo(skirmish));
                    Assert.That(new[] { boatCalls, rosterCalls, testimonyCalls, talksCalls, submits },
                        Is.EqualTo(counts));
                    CollectionAssert.AreEquivalent(before, values);
                }

                AssertBlockedClicks();
                view.ObserveRollCallButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(RC05Stage.SaltGrainBoatTrial));
                AssertBlockedClicks();
                view.DeliverSaltGrainButton.onClick.Invoke();
                Assert.That(session.TrialDeliveryVerified, Is.False);
                boatMatched = true;
                AssertBlockedClicks();
                view.DeliverSaltGrainButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(RC05Stage.MillMeeting));
                Assert.That(session.TrialDeliveryVerified, Is.True);

                AssertBlockedClicks();
                view.MentionStoneButton.onClick.Invoke();
                Assert.That(session.OldWomanStoneMentioned, Is.False);
                rosterChecked = true;
                view.VerifyZhengYuanButton.onClick.Invoke();
                Assert.That(session.RealZhengYuanVerified, Is.False);
                testimonyConfirmed = true;
                AssertBlockedClicks();
                view.VerifyZhengYuanButton.onClick.Invoke();
                Assert.That(session.RealZhengYuanVerified, Is.True);
                AssertBlockedClicks();
                view.ProceedTalksButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(RC05Stage.ThreePartyDecision));
                Assert.That(talksCalls, Is.EqualTo(1));
                Assert.That(session.SkirmishOccurred, Is.False);

                AssertBlockedClicks();
                Assert.That(values.ContainsKey(RC05ThirdSquadFacts.ConfirmedKey), Is.False);
                view.CivilianPardonButton.onClick.Invoke();
                Assert.That(submits, Is.EqualTo(1));
                Assert.That(session.IsResolved, Is.True);
                Assert.That(RC05ThirdSquadFacts.TryRead(Reader(values), out RC05ThirdSquadRecord? record), Is.True);
                Assert.That(record.HasValue, Is.True);
                Assert.That(record.Value.TrialDeliveryVerified, Is.True);
                Assert.That(record.Value.RealZhengYuanVerified, Is.True);
                Assert.That(record.Value.OldWomanStoneMentioned, Is.False);
                Assert.That(record.Value.SkirmishOccurred, Is.False);
                Assert.That(record.Value.NeedsM10SupplyContract, Is.True);
                AssertBlockedClicks();
                view.EnlistLuJunButton.onClick.Invoke();
                Assert.That(submits, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("RC05 view partial teardown");
            var values = new Dictionary<string, int>();
            string previousLanguage = RpgUiLocalization.Language;
            RC05ThirdSquadView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                RC05ThirdSquadSession session = CreateSession(values);
                int calls = 0;
                view = new RC05ThirdSquadView(
                    root.transform, session, () => true, () => true, () => true, () => false, _ => calls++);

                var rollCallBtn = view.ObserveRollCallButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => rollCallBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
                Assert.That(session.Stage, Is.EqualTo(RC05Stage.MountainPassTracking));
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
            var root = new GameObject("RC05 view invalid aspects");
            var values = new Dictionary<string, int>();
            RC05ThirdSquadView view = null;
            try
            {
                RC05ThirdSquadSession session = CreateSession(values);
                view = new RC05ThirdSquadView(
                    root.transform, session, () => true, () => true, () => true, () => false, _ => { });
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
        public void ReentrantResolutionSubmitClickIsIgnoredDuringSubmissionCallback()
        {
            var root = new GameObject("RC05 view reentrant submit");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC05ThirdSquadView view = null;
            try
            {
                RC05ThirdSquadSession session = CreateSession(values);
                int invocations = 0;
                view = new RC05ThirdSquadView(
                    root.transform, session, () => true, () => true, () => true, () => false, resolution =>
                    {
                        invocations++;
                        Assert.That(view.CivilianPardonButton.interactable, Is.False);
                        view.CivilianPardonButton.onClick.Invoke();
                        Assert.That(session.TrySettleResolution(resolution, read, write), Is.True);
                    });

                AdvanceToThreePartyDecision(view);
                view.CivilianPardonButton.onClick.Invoke();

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
            var root = new GameObject("RC05 view dispose in callback");
            var values = new Dictionary<string, int>();
            RC05ThirdSquadView view = null;
            try
            {
                RC05ThirdSquadSession session = CreateSession(values);
                view = new RC05ThirdSquadView(
                    root.transform, session, () => true, () => true, () => true, () => false, _ =>
                    {
                        view.Dispose();
                        throw new InvalidOperationException("Simulated RC05 teardown during submit");
                    });

                AdvanceToThreePartyDecision(view);
                Assert.Throws<InvalidOperationException>(() => view.EnlistLuJunButton.onClick.Invoke());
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
        public void PortraitThirdSquadScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitThirdSquadLayout(chinese: false);
        }

        [Test]
        public void PortraitThirdSquadScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitThirdSquadLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("RC05 missing border on resize");
            var values = new Dictionary<string, int>();
            RC05ThirdSquadView view = null;
            try
            {
                RC05ThirdSquadSession session = CreateSession(values);
                view = new RC05ThirdSquadView(
                    root.transform, session, () => true, () => true, () => true, () => false, _ => { });
                Transform border = view.Panel.Find("RC05 third squad border");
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

        private static void AssertPortraitThirdSquadLayout(bool chinese)
        {
            var root = new GameObject("RC05 portrait regression");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string savedLanguage = RpgUiLocalization.Language;
            RC05ThirdSquadView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                RC05ThirdSquadSession session = CreateSession(values);
                view = new RC05ThirdSquadView(
                    root.transform, session, () => true, () => true, () => true, () => false,
                    resolution => Assert.That(session.TrySettleResolution(resolution, read, write), Is.True));
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var buttons = new[]
                {
                    view.CivilianPardonButton,
                    view.EnlistLuJunButton,
                    view.ContinueSmugglingButton
                };
                var buttonLabels = new[]
                {
                    buttons[0].GetComponentInChildren<Text>(true),
                    buttons[1].GetComponentInChildren<Text>(true),
                    buttons[2].GetComponentInChildren<Text>(true)
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 906f)));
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
                        (view.Pager.PageText, 8, "PageText"),
                        (nextLabel, 9, "NextLabel")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc05-third-squad-portrait-reading" + suffix, 320, 800);

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.PageIndex, Is.Zero, "Resizing the page control must not advance the passage.");
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 132f)));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "rc05-third-squad-short-reading" + suffix, 320, 568);
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                    view.Pager.NextButton.onClick.Invoke();
                else
                    AssertNativePortraitRender(canvas,
                        new[] { view.Pager.NextButton },
                        new[]
                        {
                            (view.Heading, 8, "Heading"),
                            (view.Pager.PageText, 8, "PageText"),
                            (nextLabel, 9, "NextLabel")
                        }, viewportHeight: 568, clickLowerEdge: true);
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                Assert.That(session.IsResolved, Is.False, "Page advance is not a story choice.");
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                view.Pager.FinishAll();
                view.ObserveRollCallButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.DeliverSaltGrainButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.ProceedTalksButton.onClick.Invoke();
                view.Pager.FinishAll();
                Assert.That(session.Stage, Is.EqualTo(RC05Stage.ThreePartyDecision));
                Assert.That(view.Pager.IsReading, Is.False);

                float previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < buttons.Length; i++)
                {
                    var rect = (RectTransform)buttons[i].transform;
                    Assert.That(buttons[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.EqualTo(44f));
                    Assert.That(buttonLabels[i].fontSize, Is.EqualTo(28));
                    Assert.That(buttonLabels[i].resizeTextMaxSize, Is.EqualTo(28));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    buttons,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.PageText, 8, "PageText"),
                        (buttonLabels[0], 8, "CivilianPardon"),
                        (buttonLabels[1], 8, "EnlistLuJun"),
                        (buttonLabels[2], 8, "ContinueSmuggling")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc05-third-squad-portrait-choices" + suffix, 320, 800);

                // Native 320×568 is a separate read: labels and top/bottom tap edges must still fit.
                view.LayoutForViewportAspect(320f / 568f);
                AssertNativePortraitRender(canvas, buttons,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.PageText, 8, "PageText"),
                        (buttonLabels[0], 8, "CivilianPardon"),
                        (buttonLabels[1], 8, "EnlistLuJun"),
                        (buttonLabels[2], 8, "ContinueSmuggling")
                    }, viewportHeight: 568);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "rc05-third-squad-portrait-choices" + suffix + "-320x568", 320, 568);
                Assert.That(session.IsResolved, Is.False, "Inspection and portrait resize cannot choose a side.");

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 100f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(15));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(15));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                for (int i = 0; i < buttons.Length; i++)
                {
                    Assert.That(((RectTransform)buttons[i].transform).sizeDelta,
                        Is.EqualTo(new Vector2(272f, 38f)));
                    Assert.That(buttonLabels[i].fontSize, Is.EqualTo(13));
                    Assert.That(buttonLabels[i].resizeTextMaxSize, Is.EqualTo(13));
                }
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc05-third-squad-legacy-layout" + suffix, 960, 540);

                // Return to portrait and verify resolution choice settles cleanly.
                view.LayoutForViewportAspect(320f / 800f);
                view.Pager.FinishAll();
                view.CivilianPardonButton.onClick.Invoke();
                Assert.That(session.IsResolved, Is.True);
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
            (Text label, int minRenderedPx, string fieldName)[] labels, int viewportHeight = 800,
            bool clickLowerEdge = false)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            Assert.That(!clickLowerEdge || controls.Length == 1);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject($"RC05 320x{viewportHeight} canvas raycast", typeof(Camera));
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
                GameObject lowerEdgeHandler = null;
                Vector2 lowerEdgePosition = default;
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= viewportHeight &&
                        high.y - low.y >= (controls.Length == 1 && viewportHeight == 800 ? 23.5f : 43.99f), Is.True,
                        button.name + " must fit its portrait hit-area floor.");
                    foreach (float y in new[] { low.y + 1f, high.y - 1f })
                    {
                        data.position = new Vector2((low.x + high.x) * 0.5f, y);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        Assert.That(hits, Is.Not.Empty, button.name + " at y=" + y);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name + " at y=" + y);
                        if (clickLowerEdge && y == low.y + 1f)
                        {
                            lowerEdgeHandler = handler;
                            lowerEdgePosition = data.position;
                        }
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
                if (clickLowerEdge)
                {
                    Assert.That(lowerEdgeHandler, Is.Not.Null);
                    data.position = lowerEdgePosition;
                    Assert.That(ExecuteEvents.Execute(lowerEdgeHandler, data, ExecuteEvents.pointerClickHandler), Is.True);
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
