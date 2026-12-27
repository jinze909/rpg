using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M05LandingObservationViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static Action<string, int> Writer(Dictionary<string, int> values)
        {
            return (key, value) => values[key] = value;
        }

        private static M04DepartureRecord SeedCompletedCrossing(
            Dictionary<string, int> values, bool scraped = false)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = Writer(values);
            var encounter = new M03LuJunEncounter(M02BridgeEvidence.None, true);
            encounter.Begin();
            encounter.ObserveRollCall();
            encounter.Ask(M03LuJunOpening.NeedAShip);
            encounter.ChooseVoyage(M03VoyageChoice.QiQueMerchant);
            Assert.That(M03LuJunFacts.TryRecord(encounter, write), Is.True);

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant, "Verified civilian hull",
                "A Yuan", 4, "Shallow tender", true,
                16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var cues = scraped
                ? new[]
                {
                    new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 45),
                    new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80)
                }
                : new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) };
            var fog = new FogListeningSession(cues, maxListenFocus: 1,
                maxHullIntegrity: ReturnOpeningContinuation.SailedFogLegHull);
            while (!fog.IsComplete)
                fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(fog.HullIntegrity, Is.EqualTo(scraped
                ? ReturnOpeningContinuation.SailedFogLegHull - 1
                : ReturnOpeningContinuation.SailedFogLegHull));
            Assert.That(fog.IsComplete && fog.Succeeded, Is.True);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M04DepartureFacts.TryRead(read,
                out M04DepartureRecord? departure), Is.True);
            Assert.That(departure.HasValue, Is.True);
            return departure.Value;
        }

        [Test]
        public void StartsUnverifiedAndDoesNotCopyDeparturePlanIntoArrivalFacts()
        {
            var root = new GameObject("M05 actual arrival observation defaults");
            var values = new Dictionary<string, int>();
            M04DepartureRecord departure = SeedCompletedCrossing(values);
            M05LandingObservationView view = null;
            int callbacks = 0;
            try
            {
                view = new M05LandingObservationView(root.transform, departure,
                    Reader(values), _ => callbacks++);

                Assert.That(view.CrewArrived, Is.Zero);
                Assert.That(view.ReadyRescueBerths, Is.Zero);
                Assert.That(view.TenderArrived, Is.False);
                Assert.That(view.ReceiverMet, Is.False);
                Assert.That(view.CanConfirm, Is.False);
                Assert.That(view.ConfirmButton.interactable, Is.False);
                Assert.That(M05LandingFacts.TryRead(Reader(values),
                    out M05LandingReport? saved), Is.True);
                Assert.That(saved, Is.Null);

                view.ConfirmButton.onClick.Invoke();
                Assert.That(callbacks, Is.Zero);
                Assert.That(values.ContainsKey(M05LandingFacts.ConfirmedKey), Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ConfirmsOnlyTheCrewTenderReceiverAndBerthsThePlayerActuallySelected()
        {
            var root = new GameObject("M05 actual arrival observation confirm");
            var values = new Dictionary<string, int>();
            M04DepartureRecord departure = SeedCompletedCrossing(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = Writer(values);
            M05LandingObservationView view = null;
            int callbacks = 0;
            try
            {
                var expected = new M05LandingReport(2, 3, true, true);
                view = new M05LandingObservationView(root.transform, departure,
                    read, report =>
                    {
                        callbacks++;
                        Assert.That(report.CrewArrived, Is.EqualTo(expected.CrewArrived));
                        Assert.That(report.ReadyRescueBerths, Is.EqualTo(expected.ReadyRescueBerths));
                        Assert.That(report.TenderArrived, Is.EqualTo(expected.TenderArrived));
                        Assert.That(report.ReceiverMet, Is.EqualTo(expected.ReceiverMet));
                        Assert.That(M05LandingFacts.TryRecord(report, read, write), Is.True);
                    });

                view.CrewPlusButton.onClick.Invoke();
                view.CrewPlusButton.onClick.Invoke();
                view.TenderButton.onClick.Invoke();
                view.ReceiverButton.onClick.Invoke();
                view.BerthPlusButton.onClick.Invoke();
                view.BerthPlusButton.onClick.Invoke();
                view.BerthPlusButton.onClick.Invoke();

                Assert.That(view.CanConfirm, Is.True);
                Assert.That(view.Report.CrewArrived, Is.EqualTo(2));
                Assert.That(view.Report.ReadyRescueBerths, Is.EqualTo(3));
                view.ConfirmButton.onClick.Invoke();
                view.ConfirmButton.onClick.Invoke();

                Assert.That(callbacks, Is.EqualTo(1));
                Assert.That(M05LandingFacts.TryRead(read,
                    out M05LandingReport? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.CrewArrived, Is.EqualTo(2));
                Assert.That(saved.Value.ReadyRescueBerths, Is.EqualTo(3));
                Assert.That(saved.Value.TenderArrived, Is.True);
                Assert.That(saved.Value.ReceiverMet, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AScrapeInTheFogFloodsTheBottomTierAndCostsTwoBerths()
        {
            foreach (bool scraped in new[] { false, true })
            {
                var root = new GameObject("M05 arrival after the fog, scraped " + scraped);
                var values = new Dictionary<string, int>();
                M04DepartureRecord departure = SeedCompletedCrossing(values, scraped);
                Func<string, int> read = Reader(values);
                Action<string, int> write = Writer(values);
                M05LandingObservationView view = null;
                string previous = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view = new M05LandingObservationView(root.transform, departure, read,
                        report => Assert.That(M05LandingFacts.TryRecord(report, read, write), Is.True));
                    int cap = scraped
                        ? departure.AvailableBerths - M05LandingObservationView.ScrapedHullBerthLoss
                        : departure.AvailableBerths;
                    Assert.That(view.HullScraped, Is.EqualTo(scraped));
                    Assert.That(view.BerthCap, Is.EqualTo(cap));
                    Assert.That(view.BerthLabel.text, Does.Contain(cap.ToString()));
                    string line = RpgUiLocalization.Get("m05.landing_observation.status.hull_scraped");
                    Assert.That(view.Status.text.Contains(line), Is.EqualTo(scraped),
                        "The player sees why the hold is short.");

                    view.CrewPlusButton.onClick.Invoke();
                    view.TenderButton.onClick.Invoke();
                    view.ReceiverButton.onClick.Invoke();
                    for (int i = 0; i < departure.AvailableBerths + 2; i++)
                        view.BerthPlusButton.onClick.Invoke();
                    Assert.That(view.ReadyRescueBerths, Is.EqualTo(cap));
                    Assert.That(view.BerthPlusButton.interactable, Is.False);
                    Assert.That(view.BerthValue.text, Is.EqualTo(cap + " / " + cap));
                    view.ConfirmButton.onClick.Invoke();
                    Assert.That(M05LandingFacts.TryRead(read, out M05LandingReport? saved), Is.True);
                    Assert.That(saved.HasValue, Is.True);
                    Assert.That(saved.Value.ReadyRescueBerths, Is.EqualTo(cap));
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previous);
                    view?.Dispose();
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void MissingTenderOrReceiverLocksUsableBerthsAtZeroButStillAllowsAccurateLanding()
        {
            var root = new GameObject("M05 delayed tender arrival observation");
            var values = new Dictionary<string, int>();
            M04DepartureRecord departure = SeedCompletedCrossing(values);
            M05LandingObservationView view = null;
            M05LandingReport received = default;
            try
            {
                view = new M05LandingObservationView(root.transform, departure,
                    Reader(values), report => received = report);
                view.CrewPlusButton.onClick.Invoke();
                view.TenderButton.onClick.Invoke();
                view.ReceiverButton.onClick.Invoke();
                for (int i = 0; i < 4; i++)
                    view.BerthPlusButton.onClick.Invoke();
                Assert.That(view.ReadyRescueBerths, Is.EqualTo(4));

                view.TenderButton.onClick.Invoke();
                Assert.That(view.ReadyRescueBerths, Is.Zero);
                Assert.That(view.BerthPlusButton.interactable, Is.False);
                view.ConfirmButton.onClick.Invoke();

                Assert.That(received.CrewArrived, Is.EqualTo(1));
                Assert.That(received.ReadyRescueBerths, Is.Zero);
                Assert.That(received.TenderArrived, Is.False);
                Assert.That(received.ReceiverMet, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedLandingHandoffCanRetryTheSameAlreadySavedObservation()
        {
            var root = new GameObject("M05 saved landing handoff retry");
            var values = new Dictionary<string, int>();
            M04DepartureRecord departure = SeedCompletedCrossing(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = Writer(values);
            M05LandingObservationView view = null;
            int attempts = 0;
            try
            {
                view = new M05LandingObservationView(root.transform, departure,
                    read, report =>
                    {
                        attempts++;
                        if (attempts == 1)
                        {
                            Assert.That(M05LandingFacts.TryRecord(report, read, write), Is.True);
                            throw new InvalidOperationException("M05 arrival session unavailable");
                        }
                        Assert.That(M05LandingFacts.TryRead(read,
                            out M05LandingReport? saved), Is.True);
                        Assert.That(saved.HasValue, Is.True);
                        Assert.That(saved.Value.CrewArrived, Is.EqualTo(report.CrewArrived));
                    });

                view.CrewPlusButton.onClick.Invoke();
                view.TenderButton.onClick.Invoke();
                view.ReceiverButton.onClick.Invoke();
                view.BerthPlusButton.onClick.Invoke();

                Assert.Throws<InvalidOperationException>(() =>
                    view.ConfirmButton.onClick.Invoke());
                Assert.That(view.ConfirmButton.interactable, Is.True,
                    "The same confirmed observation must remain retryable after a failed scene handoff.");
                view.ConfirmButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CountsStayWithinVerifiedDepartureLimitsAndLocaleAndAspectCanChange()
        {
            var root = new GameObject("M05 actual arrival observation layout");
            var values = new Dictionary<string, int>();
            M04DepartureRecord departure = SeedCompletedCrossing(values);
            string previousLanguage = RpgUiLocalization.Language;
            M05LandingObservationView view = null;
            try
            {
                view = new M05LandingObservationView(root.transform, departure,
                    Reader(values), _ => { });
                for (int i = 0; i < 8; i++)
                    view.CrewPlusButton.onClick.Invoke();
                Assert.That(view.CrewArrived, Is.EqualTo(departure.AssignedCrew));
                view.TenderButton.onClick.Invoke();
                view.ReceiverButton.onClick.Invoke();
                for (int i = 0; i < 20; i++)
                    view.BerthPlusButton.onClick.Invoke();
                Assert.That(view.ReadyRescueBerths, Is.EqualTo(departure.AvailableBerths));
                Assert.That(view.CrewPlusButton.interactable, Is.False);
                Assert.That(view.BerthPlusButton.interactable, Is.False);
                Assert.That(view.CrewValue.text, Is.EqualTo("4 / 4"));
                Assert.That(view.BerthValue.text, Is.EqualTo("16 / 16"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Instructions.text, Does.Contain("到了的才算数"));
                Assert.That(view.Status.text, Does.Contain("当前可用救援舱位 16"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                Assert.That(view.CanConfirm, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CorruptOrChangedVoyageCannotConfirmAndDisposalBlocksLateCallbacks()
        {
            var root = new GameObject("M05 stale arrival observation");
            var values = new Dictionary<string, int>();
            M04DepartureRecord departure = SeedCompletedCrossing(values);
            Func<string, int> read = Reader(values);
            M05LandingObservationView view = null;
            int callbacks = 0;
            try
            {
                view = new M05LandingObservationView(root.transform, departure,
                    read, _ => callbacks++);
                view.CrewPlusButton.onClick.Invoke();
                view.TenderButton.onClick.Invoke();
                view.ReceiverButton.onClick.Invoke();
                view.BerthPlusButton.onClick.Invoke();
                Assert.That(view.CanConfirm, Is.True);

                values[M03LuJunFacts.VoyageKey] = 999;
                view.Refresh();
                Assert.That(view.CanConfirm, Is.False);
                Assert.That(view.ConfirmButton.interactable, Is.False);
                view.ConfirmButton.onClick.Invoke();
                Assert.That(callbacks, Is.Zero);

                var staleButton = view.ConfirmButton;
                view.Dispose();
                staleButton.onClick.Invoke();
                Assert.That(callbacks, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutChinese()
        {
            AssertPortraitLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void PortraitLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutEnglish()
        {
            AssertPortraitLayout(RpgUiLocalization.English);
        }

        private static void AssertPortraitLayout(string language)
        {
            var root = new GameObject("M05 portrait layout " + language);
            var values = new Dictionary<string, int>();
            M04DepartureRecord departure = SeedCompletedCrossing(values);
            string savedLanguage = RpgUiLocalization.Language;
            M05LandingObservationView view = null;
            M05LandingReport confirmed = default;
            int confirmCount = 0;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M05LandingObservationView(root.transform, departure,
                    Reader(values), report =>
                    {
                        confirmCount++;
                        confirmed = report;
                    });

                string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);

                var buttons = new[]
                {
                    view.CrewMinusButton,
                    view.CrewPlusButton,
                    view.TenderButton,
                    view.ReceiverButton,
                    view.BerthMinusButton,
                    view.BerthPlusButton,
                    view.ConfirmButton
                };
                var countAdjusters = new[]
                {
                    view.CrewMinusButton, view.CrewPlusButton,
                    view.BerthMinusButton, view.BerthPlusButton
                };
                var crewMinusLabel = view.CrewMinusButton.GetComponentInChildren<Text>();
                var crewPlusLabel = view.CrewPlusButton.GetComponentInChildren<Text>();
                var tenderButtonLabel = view.TenderButton.GetComponentInChildren<Text>();
                var receiverButtonLabel = view.ReceiverButton.GetComponentInChildren<Text>();
                var berthMinusLabel = view.BerthMinusButton.GetComponentInChildren<Text>();
                var berthPlusLabel = view.BerthPlusButton.GetComponentInChildren<Text>();
                var confirmLabel = view.ConfirmButton.GetComponentInChildren<Text>();

                var readableLabels = new[]
                {
                    (view.Heading, 12, "Heading"),
                    (view.Instructions, 11, "Instructions"),
                    (view.CrewLabel, 11, "CrewLabel"),
                    (view.CrewValue, 12, "CrewValue"),
                    (crewMinusLabel, 12, "CrewMinus"),
                    (crewPlusLabel, 12, "CrewPlus"),
                    (view.TenderLabel, 11, "TenderLabel"),
                    (tenderButtonLabel, 11, "TenderButton"),
                    (view.ReceiverLabel, 11, "ReceiverLabel"),
                    (receiverButtonLabel, 11, "ReceiverButton"),
                    (view.BerthLabel, 11, "BerthLabel"),
                    (view.BerthValue, 12, "BerthValue"),
                    (berthMinusLabel, 12, "BerthMinus"),
                    (berthPlusLabel, 12, "BerthPlus"),
                    (view.Status, 11, "Status"),
                    (confirmLabel, 12, "ConfirmButton")
                };

                // Initial portrait state.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1620f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(40));
                Assert.That(view.Instructions.fontSize, Is.EqualTo(35));
                Assert.That(((RectTransform)view.ConfirmButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 88f)));
                AssertNativePortraitRender(canvas, buttons, countAdjusters, readableLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-landing-observation-portrait-initial" + suffix, 320, 800);

                // Interactive state ready to confirm.
                view.CrewPlusButton.onClick.Invoke();
                view.CrewPlusButton.onClick.Invoke();
                view.TenderButton.onClick.Invoke();
                view.ReceiverButton.onClick.Invoke();
                view.BerthPlusButton.onClick.Invoke();
                view.BerthPlusButton.onClick.Invoke();
                view.BerthPlusButton.onClick.Invoke();
                Assert.That(view.CanConfirm, Is.True);
                Assert.That(view.Report.CrewArrived, Is.EqualTo(2));
                Assert.That(view.Report.ReadyRescueBerths, Is.EqualTo(3));
                AssertNativePortraitRender(canvas, buttons, countAdjusters, readableLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-landing-observation-portrait-ready" + suffix, 320, 800);

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
                Assert.That(view.Heading.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 214f)));
                Assert.That(view.Heading.rectTransform.sizeDelta, Is.EqualTo(new Vector2(840f, 42f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(24));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(24));
                Assert.That(view.Instructions.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 163f)));
                Assert.That(view.Instructions.rectTransform.sizeDelta, Is.EqualTo(new Vector2(840f, 52f)));
                Assert.That(view.Instructions.fontSize, Is.EqualTo(16));
                Assert.That(view.CrewLabel.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-285f, 91f)));
                Assert.That(view.CrewLabel.fontSize, Is.EqualTo(18));
                Assert.That(view.CrewValue.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-20f, 91f)));
                Assert.That(view.CrewValue.fontSize, Is.EqualTo(20));
                Assert.That(((RectTransform)view.CrewMinusButton.transform).sizeDelta, Is.EqualTo(new Vector2(52f, 40f)));
                Assert.That(((RectTransform)view.CrewPlusButton.transform).sizeDelta, Is.EqualTo(new Vector2(52f, 40f)));
                Assert.That(((RectTransform)view.TenderButton.transform).sizeDelta, Is.EqualTo(new Vector2(220f, 40f)));
                Assert.That(tenderButtonLabel.fontSize, Is.EqualTo(16));
                Assert.That(((RectTransform)view.ReceiverButton.transform).sizeDelta, Is.EqualTo(new Vector2(220f, 40f)));
                Assert.That(receiverButtonLabel.fontSize, Is.EqualTo(16));
                Assert.That(((RectTransform)view.BerthMinusButton.transform).sizeDelta, Is.EqualTo(new Vector2(52f, 40f)));
                Assert.That(((RectTransform)view.BerthPlusButton.transform).sizeDelta, Is.EqualTo(new Vector2(52f, 40f)));
                Assert.That(view.Status.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, -145f)));
                Assert.That(view.Status.fontSize, Is.EqualTo(15));
                Assert.That(((RectTransform)view.ConfirmButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -207f)));
                Assert.That(((RectTransform)view.ConfirmButton.transform).sizeDelta, Is.EqualTo(new Vector2(300f, 44f)));
                Assert.That(confirmLabel.fontSize, Is.EqualTo(18));
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-landing-observation-legacy-layout" + suffix, 960, 540);

                // Return to portrait and confirm report delivery.
                view.LayoutForViewportAspect(320f / 800f);
                view.ConfirmButton.onClick.Invoke();
                Assert.That(confirmCount, Is.EqualTo(1));
                Assert.That(confirmed.CrewArrived, Is.EqualTo(2));
                Assert.That(confirmed.ReadyRescueBerths, Is.EqualTo(3));
                Assert.That(confirmed.TenderArrived, Is.True);
                Assert.That(confirmed.ReceiverMet, Is.True);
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
            Button[] countAdjusters,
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
            var probeObject = new GameObject("M05 320x800 canvas raycast", typeof(Camera));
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
                        high.y - low.y >= (System.Array.IndexOf(countAdjusters, button) >= 0 ? 29.5f : 23.5f),
                        Is.True, button.name + " must fit the evidence viewport and its allocated hit height.");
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
