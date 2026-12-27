using System;
using System.Collections;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    public sealed class FogListeningViewTests
    {
        [Test]
        public void M04AuditoryCluesRespectFogClarityPanMixerAndSessionCompletion()
        {
            var root = new GameObject("M04 fog audible direction test");
            FogListeningView view = null;
            string oldLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var leg = new FogListeningSession(new[]
                {
                    new FogListeningCue(FogBearing.Port, FogCueKind.ReefSurf, 30),
                    new FogListeningCue(FogBearing.Starboard, FogCueKind.SignalResponse, 80),
                    new FogListeningCue(FogBearing.Ahead, FogCueKind.FalseEcho, 80)
                }, maxListenFocus: 1, maxHullIntegrity: 2);
                view = new FogListeningView(root.transform, leg, _ => { });
                AudioSource source = view.CueAudioSource;

                Assert.That(source, Is.Not.Null);
                Assert.That(source.playOnAwake, Is.False);
                Assert.That(source.loop, Is.False);
                Assert.That(source.spatialBlend, Is.Zero);
                Assert.That(source.clip, Is.Not.Null);
                Assert.That(source.panStereo, Is.Zero,
                    "Faint sound cannot leak the hidden port bearing via stereo pan.");
                Assert.That(view.CueAudioLowPass.cutoffFrequency, Is.LessThan(1000f));
                Assert.That(leg.RemainingFocus, Is.EqualTo(1));
                Assert.That(view.ReplayButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(view.ContinueButton.gameObject.activeSelf, Is.False);
                Assert.That(view.ReplayButton.GetComponentInChildren<Text>().text, Is.EqualTo("Replay sound"));
                AudioClip faint = source.clip;
                view.ReplayButton.onClick.Invoke();
                Assert.That(source.clip, Is.SameAs(faint));
                Assert.That(source.panStereo, Is.Zero);
                Assert.That(view.CueAudioLowPass.cutoffFrequency, Is.LessThan(1000f));
                Assert.That(leg.CurrentStep, Is.Zero);
                Assert.That(leg.RemainingFocus, Is.EqualTo(1));
                Assert.That(leg.HullIntegrity, Is.EqualTo(2));
                RpgFrameCapture.CaptureStoryCanvas(root.GetComponentInChildren<Canvas>(), "m04-fog-replay-faint-en");

                view.FocusButton.onClick.Invoke();
                Assert.That(leg.RemainingFocus, Is.Zero);
                Assert.That(source.panStereo, Is.LessThan(-0.5f),
                    "Only an identified port sound can be panned left.");
                Assert.That(view.CueAudioLowPass.cutoffFrequency, Is.GreaterThan(4000f));
                AudioClip identified = source.clip;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(source.clip, Is.SameAs(identified),
                    "Switching language must not replay/regenerate the same sound.");
                Assert.That(view.ReplayButton.GetComponentInChildren<Text>().text, Is.EqualTo("重听声音"));
                view.ReplayButton.onClick.Invoke();
                Assert.That(source.clip, Is.SameAs(identified));
                Assert.That(source.panStereo, Is.LessThan(-0.5f));
                Assert.That(leg.CurrentStep, Is.Zero);
                Assert.That(leg.RemainingFocus, Is.Zero);
                RpgFrameCapture.CaptureStoryCanvas(root.GetComponentInChildren<Canvas>(), "m04-fog-replay-identified-zh");

                view.SlowButton.onClick.Invoke();
                Assert.That(leg.CurrentStep, Is.EqualTo(1));
                Assert.That(source.panStereo, Is.GreaterThan(0.5f),
                    "The next identified starboard signal is a new right-side cue.");
                Assert.That(source.clip.name, Does.Contain("SignalResponse"));
                view.SignalButton.onClick.Invoke();
                Assert.That(leg.CurrentStep, Is.EqualTo(2));
                Assert.That(source.panStereo, Is.Zero);
                Assert.That(source.clip.name, Does.Contain("FalseEcho"));
                Assert.That(leg.MatchedSignals, Is.EqualTo(1));
                Assert.That(leg.HullIntegrity, Is.EqualTo(2));

                view.HoldButton.onClick.Invoke();
                Assert.That(leg.Succeeded, Is.True);
                Assert.That(view.ReplayButton.gameObject.activeSelf, Is.False);
                Assert.That(view.ContinueButton.gameObject.activeInHierarchy, Is.True);
                view.ReplayButton.onClick.Invoke();
                Assert.That(source.clip, Is.Null,
                    "Completed voyages cannot keep playing the previous fog clue.");
                Assert.That(leg.HullIntegrity, Is.EqualTo(2),
                    "Procedural audio changes neither ORK nor Makinom voyage facts.");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(oldLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PixelCueOnlyAppearsWhenListeningIdentifiesARealReefOrSignal()
        {
            var root = new GameObject("M04 clarity gated fog pixel icon");
            FogListeningView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgPixelArtManifest manifest = RpgPixelArtManifest.LoadDefault();
                Assert.That(manifest, Is.Not.Null);
                Assert.That(manifest.FogReefHintSubmerged, Is.Not.Null);
                Assert.That(manifest.FogSignalLanternOn, Is.Not.Null);

                var session = new FogListeningSession(new[]
                {
                    new FogListeningCue(FogBearing.Starboard, FogCueKind.ReefSurf, 30),
                    new FogListeningCue(FogBearing.Port, FogCueKind.SignalResponse, 80,
                        requiresReceiverLamp: true),
                    new FogListeningCue(FogBearing.Ahead, FogCueKind.FalseEcho, 85)
                }, maxListenFocus: 1, maxHullIntegrity: 2);
                view = new FogListeningView(root.transform, session, _ => { });
                Assert.That(view.CueIcon, Is.Not.Null);
                Assert.That(view.CueIcon.gameObject.activeSelf, Is.False,
                    "Faint unidentified sounds cannot reveal a hidden reef.");
                Assert.That(view.CueText.text, Does.Not.Contain("Starboard"));
                Assert.That(view.CueIcon.raycastTarget, Is.False);

                view.FocusButton.onClick.Invoke();
                Assert.That(view.CueText.text, Does.Contain("Starboard"));
                Assert.That(view.CueIcon.gameObject.activeSelf, Is.True);
                Assert.That(view.CueIcon.sprite, Is.EqualTo(manifest.FogReefHintSubmerged));
                Assert.That(view.CueIcon.preserveAspect, Is.True);
                Assert.That(view.CueIcon.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(view.CueIcon.sprite.pixelsPerUnit,
                    Is.EqualTo(RpgWorldMapScale.PixelsPerUnit));
                Assert.That(session.HullIntegrity, Is.EqualTo(2),
                    "Presenting a pixel clue must not resolve or damage the voyage.");

                view.SlowButton.onClick.Invoke();
                Assert.That(session.CurrentStep, Is.EqualTo(1));
                Assert.That(view.CueIcon.sprite, Is.EqualTo(manifest.FogSignalLanternOn));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.CueIcon.sprite, Is.EqualTo(manifest.FogSignalLanternOn));
                Assert.That(view.CueIcon.raycastTarget, Is.False);

                view.SignalButton.onClick.Invoke();
                Assert.That(session.MatchedSignals, Is.EqualTo(1));
                Assert.That(session.CurrentStep, Is.EqualTo(2));
                Assert.That(view.CueIcon.gameObject.activeSelf, Is.False,
                    "A false echo must not reuse the preceding real signal image.");
                view.HoldButton.onClick.Invoke();
                Assert.That(session.Succeeded, Is.True);
                Assert.That(view.CueIcon.gameObject.activeSelf, Is.False,
                    "Completing the fog leg must clear the last clue image.");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TheSeaShowsTheCrossingWithoutGivingAwayAFaintBearing()
        {
            var root = new GameObject("Fog view sea");
            FogListeningView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new FogListeningSession(new[]
                {
                    new FogListeningCue(FogBearing.Starboard, FogCueKind.ReefSurf, 30),
                    new FogListeningCue(FogBearing.Port, FogCueKind.SignalResponse, 80,
                        requiresReceiverLamp: true),
                    new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 85)
                }, maxListenFocus: 1, maxHullIntegrity: 2);
                view = new FogListeningView(root.transform, session, _ => { });
                FogSeaStage sea = view.Sea;
                Assert.That(sea, Is.Not.Null);
                Assert.That(sea.Ship.sprite, Is.SameAs(RpgPixelArtManifest.LoadDefault().OfficialVoyageDeck),
                    "The crossing is shown with the voyage ship.");
                Assert.That(sea.FogBanks.Length, Is.EqualTo(FogSeaStage.FogBankCount));
                Assert.That(view.CueIcon.transform.parent, Is.SameAs(sea.Root), "Clues appear on the sea.");

                // A faint sound: thick fog and rings ahead, no bearing.
                Assert.That(sea.FaintSound.gameObject.activeSelf, Is.True);
                Assert.That(view.CueIcon.gameObject.activeSelf, Is.False);
                float faintFog = sea.FogDensity;
                Assert.That(faintFog, Is.GreaterThan(0.6f));

                // Listening clears the fog and places the reef to starboard.
                view.FocusButton.onClick.Invoke();
                Assert.That(sea.FaintSound.gameObject.activeSelf, Is.False);
                Assert.That(view.CueIcon.gameObject.activeSelf, Is.True);
                Assert.That(((RectTransform)view.CueIcon.transform).anchoredPosition,
                    Is.EqualTo(FogSeaStage.BearingPosition(FogBearing.Starboard)));
                Assert.That(FogSeaStage.BearingPosition(FogBearing.Starboard).y, Is.LessThan(0f),
                    "Starboard is below the ship running east.");
                Assert.That(FogSeaStage.BearingPosition(FogBearing.Port).y, Is.GreaterThan(0f));
                Assert.That(sea.FogDensity, Is.LessThan(faintFog));
                Assert.That(sea.ReefSurf.gameObject.activeSelf, Is.True, "Surf breaks over the reef once it is placed.");
                Assert.That(sea.ReefSurf.rectTransform.anchoredPosition,
                    Is.EqualTo(FogSeaStage.BearingPosition(FogBearing.Starboard)));
                Assert.That(sea.ReefSurf.transform.GetSiblingIndex(),
                    Is.LessThan(view.CueIcon.transform.GetSiblingIndex()), "The reef marker sits on its surf.");
                Assert.That(sea.ShipLamp.gameObject.activeSelf, Is.False);

                view.SlowButton.onClick.Invoke();
                Assert.That(((RectTransform)view.CueIcon.transform).anchoredPosition,
                    Is.EqualTo(FogSeaStage.BearingPosition(FogBearing.Port)));
                Assert.That(sea.ReefSurf.gameObject.activeSelf, Is.False, "A signal lamp has no surf.");
                view.SignalButton.onClick.Invoke();
                Assert.That(session.MatchedSignals, Is.EqualTo(1));
                Assert.That(sea.ShipLamp.gameObject.activeSelf, Is.True, "An answered signal lights the ship's lamp.");

                // Every control stays clear of the sea.
                var seaRect = new Rect(sea.Root.anchoredPosition - sea.Root.sizeDelta * 0.5f, sea.Root.sizeDelta);
                foreach (Button button in new[] { view.FocusButton, view.HoldButton, view.SlowButton,
                    view.PortButton, view.StarboardButton, view.SignalButton, view.ContinueButton })
                {
                    var rect = (RectTransform)button.transform;
                    var r = new Rect(rect.anchoredPosition - rect.sizeDelta * 0.5f, rect.sizeDelta);
                    Assert.That(r.Overlaps(seaRect), Is.False, button.name + " covers the sea.");
                }
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GamepadFocusRecoveryCapturesRealBilingualFogCanvasStates()
        {
            var root = new GameObject("M04 fog gamepad visual evidence root");
            FogListeningView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new FogListeningSession(new[]
                {
                    new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 35)
                }, maxListenFocus: 1, maxHullIntegrity: 2);
                view = new FogListeningView(root.transform, session, _ => { });
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                Assert.That(canvas, Is.Not.Null);
                Assert.That(canvas.gameObject.name, Is.EqualTo("Fog listening canvas"));
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.PreferredFocusButton, Is.SameAs(view.FocusButton));
                RpgFrameCapture.CaptureStoryCanvas(
                    canvas, "m04-fog-gamepad-focus-start-zh");

                view.FocusButton.onClick.Invoke();
                Assert.That(session.RemainingFocus, Is.Zero);
                Assert.That(view.FocusButton.IsInteractable(), Is.False);
                Assert.That(view.PreferredFocusButton, Is.SameAs(view.SlowButton));
                Assert.That(view.SlowButton.IsInteractable(), Is.True);
                RpgFrameCapture.CaptureStoryCanvas(
                    canvas, "m04-fog-gamepad-focus-exhausted-zh");
                CaptureAndCheckPortraitStatus(view, canvas, "focus-exhausted-zh");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(session.IsComplete, Is.False);
                Assert.That(view.SlowButton.IsInteractable(), Is.True);
                CaptureAndCheckPortraitStatus(view, canvas, "focus-exhausted-en");
                view.SlowButton.onClick.Invoke();
                Assert.That(session.IsComplete, Is.True);
                Assert.That(view.PreferredFocusButton, Is.SameAs(view.ContinueButton));
                Assert.That(view.ContinueButton.IsInteractable(), Is.True);
                RpgFrameCapture.CaptureStoryCanvas(
                    canvas, "m04-fog-gamepad-continue-en");
                CaptureAndCheckPortraitStatus(view, canvas, "continue-en");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CaptureAndCheckPortraitStatus(FogListeningView view, Canvas canvas, string state)
        {
            Text status = view.StatusText;
            RectTransform statusRect = status.rectTransform;
            RectTransform sea = view.Sea.Root;
            var heading = Array.Find(canvas.GetComponentsInChildren<Text>(),
                text => text.transform.parent == status.transform.parent &&
                    text.text == RpgUiLocalization.Get("m04.fog.heading"));
            Assert.That(heading, Is.Not.Null);
            RectTransform headingRect = heading.rectTransform;
            Button preferred = view.PreferredFocusButton;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            var focusRect = (RectTransform)preferred.transform;
            Vector2 focusPosition = focusRect.anchoredPosition, focusSize = focusRect.sizeDelta;
            Vector2 seaPosition = sea.anchoredPosition, seaSize = sea.sizeDelta;
            Vector2 headingPosition = headingRect.anchoredPosition, headingSize = headingRect.sizeDelta;
            string exactStatus = status.text;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Assert.That(exactStatus, Is.EqualTo(FogListeningCopy.DescribeStatus(view.Session, zh)));

            // Same real UGUI at 320x800, with desktop status geometry as the
            // prior-style control. The target is not a rescaled screenshot.
            view.LayoutForViewportAspect(4f / 3f);
            AssertDesktopFogStatus(status);
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                "m04-fog-status-320x800-control-" + state, 320, 800);
            view.LayoutForViewportAspect(320f / 800f);
            AssertHelmCaptionsFit(view, portrait: true);
            Assert.That(status.fontSize, Is.EqualTo(23));
            Assert.That(status.resizeTextForBestFit, Is.False);
            Assert.That(status.lineSpacing, Is.EqualTo(0.75f));
            Assert.That(status.text, Is.EqualTo(exactStatus));
            Assert.That(status.alignment, Is.EqualTo(TextAnchor.MiddleRight));
            Assert.That(status.raycastTarget, Is.False);
            Assert.That(view.PreferredFocusButton, Is.SameAs(preferred));
            if (EventSystem.current != null)
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(selected));
            if (preferred == view.ContinueButton)
                AssertPortraitCompletionTarget(view, canvas, focusRect, focusPosition, focusSize);
            else
            {
                Assert.That(focusRect.anchoredPosition, Is.EqualTo(focusPosition));
                Assert.That(focusRect.sizeDelta, Is.EqualTo(focusSize));
                Assert.That(view.ContinueButton.gameObject.activeSelf, Is.False);
                Assert.That(view.ReplayButton.gameObject.activeSelf, Is.True);
            }
            Assert.That(sea.anchoredPosition, Is.EqualTo(seaPosition));
            Assert.That(sea.sizeDelta, Is.EqualTo(seaSize));
            Assert.That(headingRect.anchoredPosition, Is.EqualTo(headingPosition));
            Assert.That(headingRect.sizeDelta, Is.EqualTo(headingSize));

            Vector2 size = statusRect.rect.size;
            var measure = new TextGenerator();
            TextGenerationSettings settings = status.GetGenerationSettings(size);
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.scaleFactor = 1f;
            string[] lines = exactStatus.Split('\n');
            Assert.That(lines.Length, Is.EqualTo(2));
            foreach (string line in lines)
                Assert.That(measure.GetPreferredWidth(line, settings), Is.LessThan(size.x),
                    "Every label and value must fit on its original line without truncation.");
            Assert.That(measure.GetPreferredHeight(exactStatus, settings), Is.LessThanOrEqualTo(size.y),
                "Both lines have to fit without reducing the portrait font size.");
            float headingRight = headingRect.anchoredPosition.x + headingRect.rect.xMin + heading.preferredWidth;
            Assert.That(statusRect.anchoredPosition.x + statusRect.rect.xMin, Is.GreaterThan(headingRight));
            Assert.That(statusRect.anchoredPosition.y + statusRect.rect.yMin,
                Is.GreaterThan(sea.anchoredPosition.y + sea.rect.yMax + 2f));
            Assert.That(statusRect.anchoredPosition.y + statusRect.rect.yMax,
                Is.LessThanOrEqualTo(RpgUiTheme.ReferenceHeight * 0.5f - 12.5f));
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                "m04-fog-status-320x800-readable-" + state, 320, 800);

            view.LayoutForViewportAspect(4f / 3f);
            AssertDesktopFogStatus(status);
            view.LayoutForViewportAspect(16f / 9f);
            AssertDesktopFogStatus(status);
            AssertHelmCaptionsFit(view, portrait: false);
            Assert.That(focusRect.anchoredPosition, Is.EqualTo(focusPosition));
            Assert.That(focusRect.sizeDelta, Is.EqualTo(focusSize));
            Assert.That(status.text, Is.EqualTo(exactStatus));
            Assert.That(view.PreferredFocusButton, Is.SameAs(preferred));
            if (preferred == view.ContinueButton)
            {
                Assert.That(((RectTransform)view.PortButton.transform).anchoredPosition.y, Is.EqualTo(-162f));
                Assert.That(((RectTransform)view.FocusButton.transform).anchoredPosition.y, Is.EqualTo(-212f));
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(focusRect.sizeDelta.y, Is.EqualTo(84f));
                Assert.That(view.PreferredFocusButton, Is.SameAs(preferred));
                view.LayoutForViewportAspect(16f / 9f);
            }
        }

        private static void AssertHelmCaptionsFit(FogListeningView view, bool portrait)
        {
            foreach (Button button in new[] { view.PortButton, view.HoldButton, view.StarboardButton,
                view.FocusButton, view.SlowButton, view.SignalButton })
            {
                Text label = button.GetComponentInChildren<Text>(true);
                Assert.That(label, Is.Not.Null, button.name);
                Assert.That(label.text, Is.Not.Empty, button.name);
                Assert.That(label.raycastTarget, Is.False, button.name);
                Assert.That(label.fontSize, Is.EqualTo(portrait ? 26 : 16), button.name);
                Assert.That(label.resizeTextForBestFit, Is.EqualTo(!portrait), button.name);
                Assert.That(((RectTransform)button.transform).sizeDelta, Is.EqualTo(new Vector2(270f, 40f)));
                if (!portrait)
                    continue;

                Vector2 size = label.rectTransform.rect.size;
                var measure = new TextGenerator();
                TextGenerationSettings settings = label.GetGenerationSettings(size);
                settings.resizeTextForBestFit = false;
                settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                settings.scaleFactor = 1f;
                Assert.That(measure.GetPreferredWidth(label.text, settings), Is.LessThanOrEqualTo(size.x), label.text);
                Assert.That(measure.GetPreferredHeight(label.text, settings), Is.LessThanOrEqualTo(size.y), label.text);
            }
        }

        private static void AssertPortraitCompletionTarget(FogListeningView view, Canvas canvas,
            RectTransform target, Vector2 oldPosition, Vector2 oldSize)
        {
            Assert.That(oldPosition, Is.EqualTo(new Vector2(330f, -102f)));
            Assert.That(oldSize, Is.EqualTo(new Vector2(200f, 44f)));
            Assert.That(target.sizeDelta.y * 320f / 960f, Is.GreaterThanOrEqualTo(28f));
            Rect Bounds(RectTransform rect)
            {
                Rect bounds = rect.rect;
                bounds.position += rect.anchoredPosition;
                return bounds;
            }
            Rect enlarged = Bounds(target);
            Assert.That(enlarged.yMax, Is.LessThanOrEqualTo(Bounds(view.Sea.Root).yMin - 2f));
            Assert.That(enlarged.xMin, Is.GreaterThan(Bounds(view.CueText.rectTransform).xMax));
            foreach (Button button in new[] { view.PortButton, view.HoldButton, view.StarboardButton,
                         view.FocusButton, view.SlowButton, view.SignalButton })
            {
                Assert.That(button.gameObject.activeSelf && !button.interactable, Is.True);
                Rect helm = Bounds((RectTransform)button.transform);
                Assert.That(helm.yMax, Is.LessThan(enlarged.yMin));
                Assert.That(helm.yMin, Is.GreaterThan(-258f));
            }
            Assert.That(view.ReplayButton.gameObject.activeSelf, Is.False);
            Assert.That(view.ContinueButton.IsInteractable(), Is.True);
            Text caption = view.ContinueButton.GetComponentInChildren<Text>();
            Assert.That(caption.preferredWidth, Is.LessThanOrEqualTo(caption.rectTransform.rect.width));
            Assert.That(caption.preferredHeight, Is.LessThanOrEqualTo(caption.rectTransform.rect.height));

            // Project the real Image through the real GraphicRaycaster. This
            // point is in the new bottom margin, outside the old hit area.
            var cameraObject = new GameObject("Fog completion hit evidence", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            EventSystem previousEvents = EventSystem.current;
            var eventSource = previousEvents == null ? new GameObject("Fog hit event source", typeof(EventSystem)) : null;
            RenderTexture render = RenderTexture.GetTemporary(320, 800, 24);
            RenderMode previousMode = canvas.renderMode;
            Camera previousCamera = canvas.worldCamera;
            float previousPlane = canvas.planeDistance;
            try
            {
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = render;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                var raycaster = canvas.GetComponent<GraphicRaycaster>();
                var pointer = new PointerEventData(previousEvents != null ? previousEvents : eventSource.GetComponent<EventSystem>());
                var hits = new System.Collections.Generic.List<RaycastResult>();
                bool HitsContinue(float y)
                {
                    hits.Clear();
                    pointer.position = RectTransformUtility.WorldToScreenPoint(camera,
                        target.TransformPoint(new Vector3(0f, y, 0f)));
                    raycaster.Raycast(pointer, hits);
                    return hits.Count > 0 && hits[0].gameObject == view.ContinueButton.gameObject;
                }
                float PixelY(float y) => RectTransformUtility.WorldToScreenPoint(camera,
                    target.TransformPoint(new Vector3(0f, y, 0f))).y;
                Assert.That(PixelY(target.rect.yMax) - PixelY(target.rect.yMin),
                    Is.EqualTo(28f).Within(0.15f), "Use the actual 320x800 render target scale.");
                float edge = target.rect.yMin + 4f;
                Assert.That(target.anchoredPosition.y + edge, Is.LessThan(oldPosition.y - oldSize.y * .5f));
                Assert.That(HitsContinue(edge), Is.True, "The enlarged edge is a real pointer target.");
                Assert.That(HitsContinue(target.rect.yMin - 2f), Is.False);
            }
            finally
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousPlane;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(render);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(eventSource);
            }
        }

        private static void AssertDesktopFogStatus(Text status)
        {
            Assert.That(status.fontSize, Is.EqualTo(13));
            Assert.That(status.resizeTextMaxSize, Is.EqualTo(13));
            Assert.That(status.resizeTextForBestFit, Is.True);
            Assert.That(status.lineSpacing, Is.EqualTo(1f));
            Assert.That(status.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(230f, 228f)));
            Assert.That(status.rectTransform.sizeDelta, Is.EqualTo(new Vector2(420f, 40f)));
        }

        [UnityTest]
        public IEnumerator GamepadCanListenSteerAndCompleteWithoutReusingOnePress()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;

            var input = new InputTestFixture();
            input.Setup();
            var owner = new GameObject("M04 fog live gamepad");
            string oldLanguage = RpgUiLocalization.Language;
            FogListeningView view = null;
            try
            {
                Gamepad pad = InputSystem.AddDevice<Gamepad>();
                EventSystem events = RpgInputAdapter.EnsureEventSystem(owner.transform);
                RpgInputAdapter.SetUiContext();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                int deliveries = 0;
                var session = new FogListeningSession(new[]
                {
                    new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 35)
                }, maxListenFocus: 1, maxHullIntegrity: 2);
                view = new FogListeningView(owner.transform, session, _ => deliveries++);
                yield return null;
                yield return null;
                Assert.That(events.currentInputModule, Is.TypeOf<InputSystemUIInputModule>());
                Assert.That(events.currentSelectedGameObject, Is.SameAs(view.FocusButton.gameObject));

                input.Press(pad.buttonSouth);
                yield return null;
                yield return null;
                Assert.That(session.RemainingFocus, Is.Zero);
                Assert.That(session.IsComplete, Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(view.SlowButton.gameObject));
                input.Release(pad.buttonSouth);
                // Capture the steady selected state rather than the outgoing
                // button's temporary pressed tint.
                yield return new WaitForSecondsRealtime(0.25f);
                RpgFrameCapture.CaptureStoryCanvas(owner.GetComponentInChildren<Canvas>(),
                    "m04-fog-physical-pad-after-listening");

                input.Press(pad.buttonSouth);
                yield return null;
                yield return null;
                Assert.That(session.IsComplete, Is.True);
                Assert.That(deliveries, Is.Zero);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(view.ContinueButton.gameObject));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(view.ContinueButton.gameObject),
                    "A language refresh must not move gamepad focus away from Continue.");
                input.Release(pad.buttonSouth);
                // Capture the steady selected state rather than the outgoing
                // button's temporary pressed tint.
                yield return new WaitForSecondsRealtime(0.25f);
                RpgFrameCapture.CaptureStoryCanvas(owner.GetComponentInChildren<Canvas>(),
                    "m04-fog-physical-pad-ready-to-continue-en");

                input.Press(pad.buttonSouth);
                yield return null;
                yield return null;
                Assert.That(deliveries, Is.EqualTo(1));
                input.Release(pad.buttonSouth);
                yield return null;
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(oldLanguage);
                input.TearDown();
            }

            yield return new ExitPlayMode();
        }

        // Found by the gamepad playthrough: with listening spent and the one
        // slow sounding used, nothing had focus and A did nothing.
        [Test]
        public void GamepadFocusStaysOnTheHelmWhenListeningAndSlowingAreSpent()
        {
            var root = new GameObject("Fog view spent aids");
            FogListeningView view = null;
            try
            {
                var session = new FogListeningSession(new[]
                {
                    new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 35),
                    new FogListeningCue(FogBearing.Port, FogCueKind.ClearWater, 35),
                    new FogListeningCue(FogBearing.Starboard, FogCueKind.ClearWater, 35)
                }, maxListenFocus: 1, maxHullIntegrity: 3, maxSlowAndSound: 1);
                view = new FogListeningView(root.transform, session, _ => { });

                view.FocusButton.onClick.Invoke();
                view.SlowButton.onClick.Invoke();
                Assert.That(session.IsComplete, Is.False);
                Assert.That(view.FocusButton.IsInteractable(), Is.False);
                Assert.That(view.SlowButton.IsInteractable(), Is.False);
                Assert.That(view.PreferredFocusButton, Is.SameAs(view.HoldButton),
                    "With both aids spent, the helm keeps the focus so A still steers.");
                Assert.That(view.PreferredFocusButton.IsInteractable(), Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FocusListenButtonClarifiesLowClarityCueAndDisablesWhenExhausted()
        {
            var root = new GameObject("Fog view focus");
            FogListeningView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new FogListeningSession(
                    new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 35) },
                    maxListenFocus: 1,
                    maxHullIntegrity: 2);

                view = new FogListeningView(root.transform, session, _ => { });
                Assert.That(view.FocusButton.interactable, Is.True);
                Assert.That(view.PreferredFocusButton, Is.SameAs(view.FocusButton));
                Assert.That(view.CueText.text, Does.Contain("Sound is faint in the fog"));

                view.FocusButton.onClick.Invoke();
                Assert.That(session.RemainingFocus, Is.Zero);
                Assert.That(view.FocusButton.interactable, Is.False);
                Assert.That(view.PreferredFocusButton, Is.SameAs(view.SlowButton),
                    "After focus is exhausted, gamepad focus must return to an enabled helm action.");
                Assert.That(view.PreferredFocusButton.IsInteractable(), Is.True);
                Assert.That(view.CueText.text, Does.Contain("Low reef surf"));

                view.SlowButton.onClick.Invoke();
                Assert.That(session.IsComplete, Is.True);
                Assert.That(view.PreferredFocusButton, Is.SameAs(view.ContinueButton),
                    "After the last helm action, focus must advance to the enabled result button.");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FaintFogCueHidesPreciseBearingUntilFocusMakesItIdentifiable()
        {
            var root = new GameObject("Fog bearing uncertainty");
            FogListeningView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new FogListeningSession(
                    new[] { new FogListeningCue(FogBearing.Starboard, FogCueKind.ReefSurf, 30) },
                    maxListenFocus: 1,
                    maxHullIntegrity: 2);
                view = new FogListeningView(root.transform, session, _ => { });

                Assert.That(view.CueText.text, Does.Contain("Bearing: indistinct"));
                Assert.That(view.CueText.text, Does.Not.Contain("Starboard"));
                Assert.That(view.CueText.text, Does.Not.Contain("Low reef surf"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.CueText.text, Does.Contain("方位：难辨"));
                Assert.That(view.CueText.text, Does.Not.Contain("右舷"));

                view.FocusButton.onClick.Invoke();
                Assert.That(session.EffectiveClarity(), Is.EqualTo(65));
                Assert.That(view.CueText.text, Does.Contain("方位：右舷"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.CueText.text, Does.Contain("Bearing: Starboard"));
                Assert.That(view.CueText.text, Does.Contain("Low reef surf"));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReefSurfDescriptionDoesNotContradictTheResolvedBearing()
        {
            var root = new GameObject("Fog reef bearing copy");
            FogListeningView view = null;
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new FogListeningSession(
                    new[]
                    {
                        new FogListeningCue(FogBearing.Port, FogCueKind.ReefSurf, 85),
                        new FogListeningCue(FogBearing.Starboard, FogCueKind.ReefSurf, 85),
                        new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 85)
                    }, maxListenFocus: 1, maxHullIntegrity: 3);
                view = new FogListeningView(root.transform, session, _ => { });
                foreach (string bearing in new[] { "Port", "Starboard", "Ahead" })
                {
                    Assert.That(view.CueText.text, Does.Contain("Bearing: " + bearing));
                    Assert.That(view.CueText.text, Does.Contain("Low reef surf"));
                    Assert.That(view.CueText.text, Does.Contain("check the bearing"));
                    Assert.That(view.CueText.text, Does.Not.Contain("reef surf ahead"),
                        "A reef on either side cannot be announced as straight ahead.");
                    if (bearing != "Ahead")
                        view.SlowButton.onClick.Invoke();
                }

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.CueText.text, Does.Contain("方位：正前"));
                Assert.That(view.CueText.text, Does.Contain("低沉礁浪拍击声"));
                Assert.That(session.AvoidedHazards, Is.EqualTo(2));
                Assert.That(session.HullIntegrity, Is.EqualTo(3));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(originalLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ContinueButtonStaysBlockedUntilSessionCompletesEvenOnDirectClick()
        {
            var root = new GameObject("Fog view continue guard");
            FogListeningView view = null;
            try
            {
                var session = new FogListeningSession(
                    new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                    maxListenFocus: 1,
                    maxHullIntegrity: 2);

                int finished = 0;
                view = new FogListeningView(root.transform, session, _ => finished++);
                Assert.That(view.ContinueButton.interactable, Is.False);

                view.ContinueButton.onClick.Invoke();
                Assert.That(finished, Is.Zero);
                Assert.That(session.IsComplete, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WrongSignalCannotCompleteFogLegAndSlowSoundRecoversSameCue()
        {
            var root = new GameObject("Fog wrong-heading recovery");
            FogListeningView view = null;
            string priorLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new FogListeningSession(
                    new[] { new FogListeningCue(FogBearing.Ahead,
                        FogCueKind.ClearWater, 80) },
                    maxListenFocus: 1, maxHullIntegrity: 2);
                int saved = 0;
                view = new FogListeningView(root.transform, session, _ => saved++);

                view.SignalButton.onClick.Invoke();
                Assert.That(session.CurrentStep, Is.Zero);
                Assert.That(session.IsComplete, Is.False);
                Assert.That(view.ContinueButton.interactable, Is.False);
                Assert.That(view.CueText.text,
                    Does.Contain("Lost bearing; listen again or slow and sound"));
                view.ContinueButton.onClick.Invoke();
                Assert.That(saved, Is.Zero);

                view.SlowButton.onClick.Invoke();
                Assert.That(session.CurrentStep, Is.EqualTo(1));
                Assert.That(session.Succeeded, Is.True);
                Assert.That(view.ContinueButton.interactable, Is.True);
                view.ContinueButton.onClick.Invoke();
                Assert.That(saved, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(priorLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HelmButtonsResolveHazardSignalAndDeliverCompletedSessionOnce()
        {
            var root = new GameObject("Fog view helm");
            FogListeningView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new FogListeningSession(
                    new[]
                    {
                        new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 70),
                        new FogListeningCue(FogBearing.Starboard, FogCueKind.SignalResponse, 80, requiresReceiverLamp: true)
                    },
                    maxListenFocus: 2,
                    maxHullIntegrity: 2);

                int delivered = 0;
                FogListeningSession result = null;
                view = new FogListeningView(root.transform, session, s => { delivered++; result = s; });

                view.PortButton.onClick.Invoke();
                Assert.That(session.AvoidedHazards, Is.EqualTo(1));
                Assert.That(view.CueText.text, Does.Contain("signal lamp"));

                view.SignalButton.onClick.Invoke();
                Assert.That(session.MatchedSignals, Is.EqualTo(1));
                Assert.That(session.Succeeded, Is.True);
                Assert.That(view.ContinueButton.interactable, Is.True);
                Assert.That(view.ContinueButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("Continue voyage"));
                Assert.That(view.HoldButton.interactable, Is.False);

                view.ContinueButton.onClick.Invoke();
                Assert.That(delivered, Is.EqualTo(1));
                Assert.That(result, Is.SameAs(session));
                view.ContinueButton.onClick.Invoke();
                Assert.That(delivered, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedSaveAllowsRetryOfExactCompletedLegWithoutReplayingHelm()
        {
            foreach (bool safePassage in new[] { true, false })
            {
                var root = new GameObject("Fog host retry " + safePassage);
                FogListeningView view = null;
                try
                {
                    var session = new FogListeningSession(
                        new[]
                        {
                            new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 70),
                            new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 95)
                        }, maxListenFocus: 1, maxHullIntegrity: 1);

                    int attempts = 0;
                    int recorded = 0;
                    bool interrupt = true;
                    view = new FogListeningView(root.transform, session, completed =>
                    {
                        attempts++;
                        Assert.That(completed, Is.SameAs(session));
                        Assert.That(completed.IsComplete, Is.True);
                        Assert.That(completed.Succeeded, Is.EqualTo(safePassage));
                        Assert.That(view.ContinueButton.interactable, Is.False);
                        // Direct onClick bypasses the disabled button state.
                        view.ContinueButton.onClick.Invoke();
                        view.HoldButton.onClick.Invoke();
                        if (interrupt)
                            throw new InvalidOperationException("Interrupted fog outcome save");
                        recorded++;
                    });

                    if (safePassage)
                    {
                        view.PortButton.onClick.Invoke();
                        view.HoldButton.onClick.Invoke();
                    }
                    else
                        view.HoldButton.onClick.Invoke();

                    Assert.That(session.IsComplete, Is.True);
                    Assert.That(session.Succeeded, Is.EqualTo(safePassage));
                    int completedSteps = session.CurrentStep;
                    int hull = session.HullIntegrity;
                    Assert.Throws<InvalidOperationException>(() =>
                        view.ContinueButton.onClick.Invoke());
                    Assert.That(attempts, Is.EqualTo(1));
                    Assert.That(recorded, Is.Zero);
                    Assert.That(view.ContinueButton.interactable, Is.True);
                    Assert.That(session.CurrentStep, Is.EqualTo(completedSteps));
                    Assert.That(session.HullIntegrity, Is.EqualTo(hull));

                    interrupt = false;
                    view.ContinueButton.onClick.Invoke();
                    Assert.That(attempts, Is.EqualTo(2));
                    Assert.That(recorded, Is.EqualTo(1));
                    Assert.That(view.ContinueButton.interactable, Is.False);
                    view.ContinueButton.onClick.Invoke();
                    Assert.That(attempts, Is.EqualTo(2));
                    Assert.That(session.CurrentStep, Is.EqualTo(completedSteps));
                    Assert.That(session.HullIntegrity, Is.EqualTo(hull));
                }
                finally
                {
                    view?.Dispose();
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ChangingLocaleUpdatesHeadingsAndCueReadoutWithoutMutatingSession()
        {
            var root = new GameObject("Fog view locale");
            FogListeningView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new FogListeningSession(
                    new[] { new FogListeningCue(FogBearing.Port, FogCueKind.FogBell, 75) },
                    maxListenFocus: 2,
                    maxHullIntegrity: 2);

                view = new FogListeningView(root.transform, session, _ => { });
                Assert.That(view.CueText.text, Does.Contain("Distinct fog bell"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.StatusText.text, Does.Contain("听雾专注：2/2"));
                Assert.That(view.CueText.text, Does.Contain("雾钟节律清晰"));
                Assert.That(session.CurrentStep, Is.Zero);
                Assert.That(session.RemainingFocus, Is.EqualTo(2));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HullFailureEndsSessionAndViewportAspectScalingStaysSafe()
        {
            var root = new GameObject("Fog view hull failure");
            FogListeningView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new FogListeningSession(
                    new[]
                    {
                        new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 70),
                        new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 90)
                    },
                    maxListenFocus: 1,
                    maxHullIntegrity: 1);

                view = new FogListeningView(root.transform, session, _ => { });
                foreach (float ratio in new[] { 9f / 16f, 32f / 9f, 16f / 9f })
                    view.LayoutForViewportAspect(ratio);

                view.HoldButton.onClick.Invoke();
                Assert.That(session.IsComplete, Is.True);
                Assert.That(session.Succeeded, Is.False);
                Assert.That(view.CueText.text, Does.Contain("船体受损过重"));
                Assert.That(view.ContinueButton.interactable, Is.True);
                Assert.That(view.ContinueButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("退出这片雾"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.ContinueButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("Back out of the fog"));
                Assert.That(session.Succeeded, Is.False,
                    "Changing the acknowledgement text cannot turn damage into success.");
                view.LayoutForViewportAspect(320f / 800f);
                var exitLabel = view.ContinueButton.GetComponentInChildren<Text>();
                Assert.That(exitLabel.preferredWidth, Is.LessThanOrEqualTo(exitLabel.rectTransform.rect.width));
                Assert.That(exitLabel.preferredHeight, Is.LessThanOrEqualTo(exitLabel.rectTransform.rect.height));
                Assert.That(view.PreferredFocusButton, Is.SameAs(view.ContinueButton));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(exitLabel.text, Is.EqualTo("退出这片雾"));
                Assert.That(exitLabel.preferredWidth, Is.LessThanOrEqualTo(exitLabel.rectTransform.rect.width));
                Assert.That(exitLabel.preferredHeight, Is.LessThanOrEqualTo(exitLabel.rectTransform.rect.height));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedViewCannotReceiveStaleLocaleChangesOrFailOnDispose()
        {
            var root = new GameObject("Fog view destroyed");
            FogListeningView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new FogListeningSession(
                    new[] { new FogListeningCue(FogBearing.Port, FogCueKind.FogBell, 75) },
                    maxListenFocus: 1,
                    maxHullIntegrity: 2);
                view = new FogListeningView(root.transform, session, _ => { });

                UnityEngine.Object.DestroyImmediate(root);
                root = null;

                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(9f / 16f));
                Assert.DoesNotThrow(() => view.Dispose());
                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedViewRejectsStaleFocusHelmAndCompletionCallbacks()
        {
            var activeRoot = new GameObject("Fog view destroyed active");
            var completedRoot = new GameObject("Fog view destroyed completed");
            FogListeningView activeView = null;
            FogListeningView completedView = null;
            try
            {
                var activeSession = new FogListeningSession(
                    new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 35) },
                    maxListenFocus: 1,
                    maxHullIntegrity: 2);
                activeView = new FogListeningView(activeRoot.transform, activeSession, _ => { });
                UnityEngine.Object.DestroyImmediate(activeRoot);
                activeRoot = null;

                Assert.DoesNotThrow(() => activeView.FocusButton.onClick.Invoke());
                Assert.DoesNotThrow(() => activeView.HoldButton.onClick.Invoke());
                Assert.That(activeSession.RemainingFocus, Is.EqualTo(1));
                Assert.That(activeSession.CurrentStep, Is.Zero);
                Assert.That(activeSession.HullIntegrity, Is.EqualTo(2));

                int delivered = 0;
                var completedSession = new FogListeningSession(
                    new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                    maxListenFocus: 1,
                    maxHullIntegrity: 2);
                completedView = new FogListeningView(
                    completedRoot.transform, completedSession, _ => delivered++);
                completedView.HoldButton.onClick.Invoke();
                Assert.That(completedSession.IsComplete, Is.True);

                UnityEngine.Object.DestroyImmediate(completedRoot);
                completedRoot = null;

                Assert.DoesNotThrow(() => completedView.ContinueButton.onClick.Invoke());
                Assert.That(delivered, Is.Zero);
            }
            finally
            {
                activeView?.Dispose();
                completedView?.Dispose();
                if (activeRoot != null)
                    UnityEngine.Object.DestroyImmediate(activeRoot);
                if (completedRoot != null)
                    UnityEngine.Object.DestroyImmediate(completedRoot);
            }
        }
    }
}
