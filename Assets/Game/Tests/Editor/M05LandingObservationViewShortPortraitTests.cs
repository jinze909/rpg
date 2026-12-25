using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M05LandingObservationViewShortPortraitTests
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
            Dictionary<string, int> values)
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

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(
                    FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(fog.IsComplete && fog.Succeeded, Is.True);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M04DepartureFacts.TryRead(read,
                out M04DepartureRecord? departure), Is.True);
            Assert.That(departure.HasValue, Is.True);
            return departure.Value;
        }

        [Test]
        public void ShortPortraitLayoutKeepsAllControlsAtPhoneTouchFloorInChinese()
        {
            VerifyShortPortraitLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void ShortPortraitLayoutKeepsAllControlsAtPhoneTouchFloorInEnglish()
        {
            VerifyShortPortraitLayout(RpgUiLocalization.English);
        }

        [Test]
        public void InstructionsAndStatusFollowPlayerTextSizeAndRestoreStandard()
        {
            bool hadPref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            int savedPref = PlayerPrefs.GetInt(RpgTextSize.PreferenceKey, 0);
            string savedLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M05 landing observation text size");
            var values = new Dictionary<string, int>();
            M04DepartureRecord departure = SeedCompletedCrossing(values);
            M05LandingObservationView view = null;
            try
            {
                RpgTextSize.SetLarge(false);
                int grew = 0;
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    view?.Dispose();
                    view = new M05LandingObservationView(
                        root.transform, departure, Reader(values), _ => { });
                    var instructions = (RpgCjkText)view.Instructions;
                    var status = (RpgCjkText)view.Status;
                    Assert.That(instructions.FollowsTextSize, Is.True, lang);
                    Assert.That(status.FollowsTextSize, Is.True, lang);

                    foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                    {
                        string at = lang + " " + aspect;
                        view.LayoutForViewportAspect(aspect);
                        Canvas.ForceUpdateCanvases();
                        int instrStandard = DrawnSize(instructions);
                        int statusStandard = DrawnSize(status);

                        RpgTextSize.SetLarge(true);
                        Canvas.ForceUpdateCanvases();
                        int instrLarge = DrawnSize(instructions);
                        int statusLarge = DrawnSize(status);
                        Assert.That(instrLarge, Is.GreaterThanOrEqualTo(instrStandard), "instructions " + at);
                        Assert.That(instrLarge, Is.LessThanOrEqualTo(RpgTextSize.Scale(instrStandard) + 1), "instructions " + at);
                        Assert.That(statusLarge, Is.GreaterThanOrEqualTo(statusStandard), "status " + at);
                        Assert.That(statusLarge, Is.LessThanOrEqualTo(RpgTextSize.Scale(statusStandard) + 1), "status " + at);
                        if (instrLarge > instrStandard || statusLarge > statusStandard)
                            grew++;
                        Assert.That(instructions.DrawnText.Replace("\n", string.Empty),
                            Is.EqualTo(instructions.text.Replace("\n", string.Empty)), "instructions " + at);
                        Assert.That(status.DrawnText.Replace("\n", string.Empty),
                            Is.EqualTo(status.text.Replace("\n", string.Empty)), "status " + at);

                        RpgTextSize.SetLarge(false);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(DrawnSize(instructions), Is.EqualTo(instrStandard), "instructions back " + at);
                        Assert.That(DrawnSize(status), Is.EqualTo(statusStandard), "status back " + at);
                    }
                }
                Assert.That(grew, Is.GreaterThan(0), "Large text grows landing observation copy where it has room.");
            }
            finally
            {
                view?.Dispose();
                if (hadPref) PlayerPrefs.SetInt(RpgTextSize.PreferenceKey, savedPref);
                else PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static int DrawnSize(Text label)
        {
            if (!label.resizeTextForBestFit)
                return ((RpgCjkText)label).DrawnFontSize;
            label.cachedTextGenerator.Populate(RpgCjkText.DrawnTextOf(label),
                label.GetGenerationSettings(label.rectTransform.rect.size));
            return Mathf.RoundToInt(label.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.0001f, label.pixelsPerUnit));
        }

        private static void VerifyShortPortraitLayout(string language)
        {
            string savedLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M05 landing observation short portrait");
            var values = new Dictionary<string, int>();
            M04DepartureRecord departure = SeedCompletedCrossing(values);
            M05LandingObservationView view = null;
            M05LandingReport confirmed = default;
            int confirmCount = 0;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M05LandingObservationView(
                    root.transform, departure, Reader(values), report =>
                    {
                        confirmCount++;
                        confirmed = report;
                    });
                var canvas = root.GetComponentInChildren<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";

                var buttons = new[]
                {
                    view.CrewMinusButton, view.CrewPlusButton,
                    view.TenderButton, view.ReceiverButton,
                    view.BerthMinusButton, view.BerthPlusButton,
                    view.ConfirmButton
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

                // Initial 320x568 short-portrait state.
                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1620f)));
                foreach (var button in buttons)
                {
                    var rect = (RectTransform)button.transform;
                    Assert.That(rect.sizeDelta.y, Is.EqualTo(136f), button.name);
                    Assert.That(rect.sizeDelta.x, Is.GreaterThanOrEqualTo(136f), button.name);
                }
                AssertNativeShortPortraitRender(canvas, buttons, readableLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-landing-observation-short-initial" + suffix, 320, 568);

                // Interactive state ready to confirm at 320x568.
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
                AssertNativeShortPortraitRender(canvas, buttons, readableLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-landing-observation-short-ready" + suffix, 320, 568);

                // Switching to 320x800 restores tall-portrait metrics without losing recorded state.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(((RectTransform)view.CrewPlusButton.transform).sizeDelta.y, Is.EqualTo(90f));
                Assert.That(((RectTransform)view.TenderButton.transform).sizeDelta.y, Is.EqualTo(76f));
                Assert.That(((RectTransform)view.ConfirmButton.transform).sizeDelta.y, Is.EqualTo(88f));
                Assert.That(view.CanConfirm, Is.True);
                Assert.That(view.Report.CrewArrived, Is.EqualTo(2));
                Assert.That(view.Report.ReadyRescueBerths, Is.EqualTo(3));

                // Returning to 320x568 restores 44 px touch targets and delivers the report.
                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(((RectTransform)view.ConfirmButton.transform).sizeDelta.y, Is.EqualTo(136f));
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

        private static void AssertNativeShortPortraitRender(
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
            var probeObject = new GameObject("M05 320x568 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 568, 24);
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
                    568f / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                        high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                        Is.True, button.name + " must fit 320x568 and reach 44 px touch target floor.");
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
                        fieldName + " must render unclipped at 320x568.");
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
