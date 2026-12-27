using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M05HarborSurveyModalSwitchTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static void SeedVerifiedLanding(
            Func<string, int> read, Action<string, int> write)
        {
            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Verified civilian hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(fog.IsComplete && fog.Succeeded, Is.True);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(2, 3, true, true), read, write), Is.True);
        }

        private static void WalkTo(RedSaltHarborExplorationHost host, Vector2 target)
        {
            for (int axis = 0; axis < 2; axis++)
            {
                for (int i = 0; i < 900; i++)
                {
                    float delta = axis == 0
                        ? target.x - host.PlayerPosition.x
                        : target.y - host.PlayerPosition.y;
                    if (Mathf.Abs(delta) <= 0.25f)
                        break;
                    Vector2 input = axis == 0
                        ? new Vector2(Mathf.Sign(delta), 0f)
                        : new Vector2(0f, Mathf.Sign(delta));
                    host.StepExploration(input, 0.03f);
                }
            }
            Assert.That(Vector2.Distance(host.PlayerPosition, target), Is.LessThan(0.5f));
        }

        [Test]
        public void SurveyModalHotkeysSwitchAnOpenJournalWithoutResumingMovement()
        {
            GameObject root = new GameObject("M05 survey modal-switch regression");
            GameObject cameraObject = new GameObject("M05 survey modal-switch camera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;

            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M05RedSaltHarborSceneHost scene = null;
            try
            {
                SeedVerifiedLanding(read, write);
                scene = new M05RedSaltHarborSceneHost(
                    root.transform, camera, read, write, _ => { }, () => { });

                WalkTo(scene.Exploration, new Vector2(22.5f, 24.5f));
                Assert.That(scene.Exploration.TryInteractAtCurrentPosition(), Is.True);
                RpgMapPlayableSession survey = scene.ActiveSurvey;
                Assert.That(survey, Is.Not.Null);
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);

                scene.StepSurvey(new RpgMapInputFrame { ToggleOverviewMapPressed = true }, 0f);
                Assert.That(survey.JournalPanel.IsVisible, Is.True);
                Assert.That(survey.JournalPanel.CurrentTab,
                    Is.EqualTo(RpgQuestJournalTab.ActiveQuests));

                Vector2 beforeTravelHotkey = survey.Host.PlayerPosition;
                scene.StepSurvey(new RpgMapInputFrame
                {
                    RequestedModalToggle = RpgMapModalKind.FastTravelBeacons,
                    Move = Vector2.right
                }, 0.5f);
                Assert.That(survey.JournalPanel.IsVisible, Is.True);
                Assert.That(survey.JournalPanel.CurrentTab,
                    Is.EqualTo(RpgQuestJournalTab.FastTravelBeacons));
                Assert.That(survey.StepMovement(Vector2.right, 0.5f), Is.False);
                Assert.That(survey.Host.PlayerPosition, Is.EqualTo(beforeTravelHotkey),
                    "Switching journal tabs must not leak the same input frame into movement.");

                scene.StepSurvey(new RpgMapInputFrame
                {
                    RequestedModalToggle = RpgMapModalKind.WorldAtlas
                }, 0f);
                Assert.That(survey.JournalPanel.IsVisible, Is.False);
                Assert.That(survey.MinimapHud.IsOverviewMode, Is.True);
                Assert.That(scene.ActiveSurvey, Is.SameAs(survey));

                scene.StepSurvey(new RpgMapInputFrame { CloseModalPressed = true }, 0f);
                Assert.That(survey.MinimapHud.IsOverviewMode, Is.False);
                Assert.That(scene.ActiveSurvey, Is.SameAs(survey));
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
            }
            finally
            {
                scene?.Dispose();
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
                if (cameraObject != null) UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        // Found by the gamepad playthrough: on landing the prompt said to go
        // to the west bollard while the guide pointed 125 tiles east.
        [Test]
        public void SurveyGuidePointsAtTheBerthUntilTheTenderIsMoored()
        {
            GameObject root = new GameObject("M05 survey guide");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M05HarborSurvey survey = null;
            try
            {
                SeedVerifiedLanding(read, write);
                survey = new M05HarborSurvey(root.transform, read, write);
                RpgMapExplorationHost host = survey.Session.Host;
                Assert.That(host.Tracker.TrackedQuestId, Is.EqualTo(M05HarborSurvey.Mooring));
                Assert.That(host.Tracker.TryGetWayfindingReading(host.PlayerPosition,
                    out RpgWayfindingReading reading), Is.True);
                Assert.That(Vector2.Distance(reading.TargetTile, RpgMapLayout.OuterBerth), Is.LessThan(8f),
                    "The guide points at the berth, not at a landmark far away.");
            }
            finally
            {
                survey?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SurveyHudScalesForPhonePortraitWithoutOverlappingMinimapAndRestoresLandscape()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    GameObject root = new GameObject("M05 survey phone HUD test " + lang);
                    var values = new Dictionary<string, int>();
                    Func<string, int> read = Reader(values);
                    Action<string, int> write = (key, value) => values[key] = value;
                    M05HarborSurvey survey = null;
                    try
                    {
                        SeedVerifiedLanding(read, write);
                        survey = new M05HarborSurvey(root.transform, read, write);

                        RectTransform journal = root.GetComponentsInChildren<RectTransform>(true)
                            .Single(rect => rect.gameObject.name == "M05 survey journal");
                        Text journalLabel = journal.GetComponentInChildren<Text>(true);
                        RectTransform back = root.GetComponentsInChildren<RectTransform>(true)
                            .Single(rect => rect.gameObject.name == "M05 return to quay");
                        Text backLabel = back.GetComponentInChildren<Text>(true);
                        Canvas hudCanvas = journal.GetComponentInParent<Canvas>();
                        Assert.That(hudCanvas, Is.Not.Null);
                        RectTransform promptPlate = root.GetComponentsInChildren<RectTransform>(true)
                            .Single(rect => rect.gameObject.name == "M05 survey hint");
                        Text promptLabel = promptPlate.GetComponentInChildren<Text>(true);
                        RectTransform minimap = survey.Session.MinimapHud.RootObject
                            .GetComponentsInChildren<RectTransform>(true)
                            .Single(rect => rect.gameObject.name == "MapPanel");
                        RectTransform compass = survey.Session.MinimapHud.RootObject
                            .GetComponentsInChildren<RectTransform>(true)
                            .Single(rect => rect.gameObject.name == "CompassBannerBounds");
                        CanvasScaler minimapScaler = survey.Session.MinimapHud.RootObject
                            .GetComponent<CanvasScaler>();
                        Assert.That(minimapScaler, Is.Not.Null);

                        foreach (float aspect in new[] { 320f / 800f, 320f / 568f, 9f / 16f })
                        {
                            Assert.That(M05HarborSurvey.IsNarrowPortrait(aspect), Is.True);
                            survey.LayoutForViewportAspect(aspect);
                            survey.Session.MinimapHud.LayoutCompassForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();

                            Assert.That(journal.sizeDelta, Is.EqualTo(new Vector2(560f, 132f)));
                            Assert.That(back.sizeDelta, Is.EqualTo(new Vector2(560f, 132f)));
                            Assert.That(journal.sizeDelta.y * 320f / 960f, Is.GreaterThanOrEqualTo(44f - 0.1f));
                            Assert.That(back.sizeDelta.y * 320f / 960f, Is.GreaterThanOrEqualTo(44f - 0.1f));
                            Assert.That(journalLabel.fontSize, Is.EqualTo(M05HarborSurvey.NarrowPortraitButtonFontSize));
                            Assert.That(backLabel.fontSize, Is.EqualTo(M05HarborSurvey.NarrowPortraitButtonFontSize));
                            Assert.That(promptPlate.sizeDelta, Is.EqualTo(new Vector2(880f, 168f)));
                            Assert.That(promptLabel.fontSize, Is.EqualTo(M05HarborSurvey.NarrowPortraitPromptFontSize));
                            Assert.That(journalLabel.fontSize * 320f / 960f, Is.GreaterThanOrEqualTo(12f));
                            Assert.That(promptLabel.fontSize * 320f / 960f, Is.GreaterThanOrEqualTo(12f));

                            Vector2 canvasSize = RpgUiTheme.LogicalCanvasSize(aspect);
                            Vector2 minimapCanvasSize = RpgUiTheme.LogicalCanvasSize(
                                aspect, minimapScaler.referenceResolution);
                            var screen = new Rect(Vector2.zero, canvasSize);
                            Rect journalRect = CanvasRect(journal, canvasSize);
                            Rect backRect = CanvasRect(back, canvasSize);
                            Rect promptRect = CanvasRect(promptPlate, canvasSize);
                            Rect journalViewport = NormalizeRect(journalRect, canvasSize);
                            Rect backViewport = NormalizeRect(backRect, canvasSize);
                            Rect promptViewport = NormalizeRect(promptRect, canvasSize);
                            Rect minimapViewport = NormalizeRect(
                                CanvasRect(minimap, minimapCanvasSize), minimapCanvasSize);
                            Rect compassViewport = NormalizeRect(
                                CanvasRect(compass, minimapCanvasSize), minimapCanvasSize);

                            Assert.That(ContainsRect(screen, journalRect), Is.True);
                            Assert.That(ContainsRect(screen, backRect), Is.True);
                            Assert.That(ContainsRect(screen, promptRect), Is.True);
                            Assert.That(journalRect.Overlaps(backRect), Is.False);
                            Assert.That(journalViewport.Overlaps(minimapViewport), Is.False);
                            Assert.That(backViewport.Overlaps(minimapViewport), Is.False);
                            Assert.That(journalViewport.Overlaps(compassViewport), Is.False);
                            Assert.That(backViewport.Overlaps(compassViewport), Is.False);
                            Assert.That(promptViewport.Overlaps(minimapViewport), Is.False);
                            Assert.That(promptViewport.Overlaps(compassViewport), Is.False);
                            Assert.That(journalRect.Overlaps(promptRect), Is.False);
                            Assert.That(backRect.Overlaps(promptRect), Is.False);

                            AssertLabelNotClipped(journalLabel, $"journal ({lang}, {aspect:F2})");
                            AssertLabelNotClipped(backLabel, $"back ({lang}, {aspect:F2})");
                            AssertLabelNotClipped(promptLabel, $"prompt ({lang}, {aspect:F2})");

                            if (Mathf.Approximately(aspect, 320f / 568f))
                            {
                                string locale = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                                RpgFrameCapture.CaptureOverlayCanvasAt(
                                    hudCanvas, "m05-harbor-survey-hud-" + locale + "-320x568", 320, 568);
                            }
                        }

                        foreach (float aspect in new[] { 16f / 9f, 21f / 9f, 4f / 3f })
                        {
                            Assert.That(M05HarborSurvey.IsNarrowPortrait(aspect), Is.False);
                            survey.LayoutForViewportAspect(aspect);
                            survey.Session.MinimapHud.LayoutCompassForViewportAspect(aspect);

                            Assert.That(journal.sizeDelta, Is.EqualTo(new Vector2(234f, 44f)));
                            Assert.That(back.sizeDelta, Is.EqualTo(new Vector2(234f, 44f)));
                            Assert.That(journalLabel.fontSize, Is.EqualTo(M05HarborSurvey.LandscapeButtonFontSize));
                            Assert.That(backLabel.fontSize, Is.EqualTo(M05HarborSurvey.LandscapeButtonFontSize));
                            Assert.That(promptPlate.sizeDelta, Is.EqualTo(new Vector2(744f, 68f)));
                            Assert.That(promptLabel.fontSize, Is.EqualTo(M05HarborSurvey.LandscapePromptFontSize));
                        }
                    }
                    finally
                    {
                        survey?.Dispose();
                        if (root != null) UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        private static void AssertLabelNotClipped(Text label, string context)
        {
            Rect labelRect = label.rectTransform.rect;
            Assert.That(labelRect.width, Is.GreaterThan(0f), context);
            Assert.That(labelRect.height, Is.GreaterThan(0f), context);
            TextGenerationSettings settings = label.GetGenerationSettings(labelRect.size);
            var actual = new TextGenerator();
            Assert.That(actual.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, context);
            Assert.That(actual.characterCountVisible, Is.GreaterThan(0), context);
            if (label.resizeTextForBestFit && actual.fontSizeUsedForBestFit > 0)
            {
                settings.resizeTextForBestFit = false;
                settings.fontSize = Mathf.RoundToInt(
                    actual.fontSizeUsedForBestFit / Mathf.Max(0.0001f, settings.scaleFactor));
            }
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            var unclipped = new TextGenerator();
            Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, context);
            Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible), context);
        }

        private static Rect CanvasRect(RectTransform rect, Vector2 canvasSize)
        {
            Vector2 anchorPos = Vector2.Scale(rect.anchorMin, canvasSize) + rect.anchoredPosition;
            Vector2 min = anchorPos - Vector2.Scale(rect.pivot, rect.sizeDelta);
            return new Rect(min, rect.sizeDelta);
        }

        private static Rect NormalizeRect(Rect rect, Vector2 canvasSize) =>
            new Rect(
                rect.xMin / canvasSize.x,
                rect.yMin / canvasSize.y,
                rect.width / canvasSize.x,
                rect.height / canvasSize.y);

        private static bool ContainsRect(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.01f && inner.xMax <= outer.xMax + 0.01f &&
            inner.yMin >= outer.yMin - 0.01f && inner.yMax <= outer.yMax + 0.01f;
    }
}
