using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bilingual UGUI panel for restricted fog-listening sailing backed strictly
    /// by an existing FogListeningSession. Preserves clarity uncertainty, focus
    /// limits, and completion guards without inventing omniscient sonar or a
    /// parallel save authority.
    /// </summary>
    public sealed class FogListeningView : IDisposable
    {
        public const int ClearCueThreshold = 60;

        private const float NarrowPortraitAspect = 0.60f;
        private const float ShortPortraitMinAspect = 0.50f;
        private const float PhonePrimaryControlHeight = 136f;
        private const int DesktopStatusFontSize = 13;
        private const int PortraitStatusFontSize = 23;
        private const float PortraitStatusLineSpacing = 0.75f;
        private static readonly Vector2 DesktopStatusPosition = new Vector2(230f, 228f);
        private static readonly Vector2 DesktopStatusSize = new Vector2(420f, 40f);
        // Keep the original right edge. Grow into unused header space, not the sea.
        private static readonly Vector2 PortraitStatusPosition = new Vector2(140f, 229.5f);
        private static readonly Vector2 PortraitStatusSize = new Vector2(600f, 56f);

        private static readonly Color FogBackdropColor = new Color(0.04f, 0.07f, 0.09f, 0.98f);
        private static readonly Color FogPaperColor = RpgUiTheme.CardPaperColor;
        private static readonly Color FogInkColor = RpgUiTheme.CardInkColor;
        private static readonly Color FogButtonColor = RpgUiTheme.CardButtonColor;

        private readonly FogListeningSession session;
        private readonly GameObject canvasObject;
        private readonly RectTransform authored;
        private readonly RectTransform backdrop;
        private readonly RectTransform paper;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image cueIcon;
        private readonly FogListeningAudioCuePlayer cueAudio;
        private readonly Text heading;
        private readonly Text statusText;
        private readonly Text cueText;
        private readonly Button focusButton;
        private readonly Text focusLabel;
        private readonly Button holdButton;
        private readonly Text holdLabel;
        private readonly Button slowButton;
        private readonly Text slowLabel;
        private readonly Button portButton;
        private readonly Text portLabel;
        private readonly Button starboardButton;
        private readonly Text starboardLabel;
        private readonly Button signalButton;
        private readonly Text signalLabel;
        private readonly Button replayButton;
        private readonly Text replayLabel;
        private readonly Button continueButton;
        private readonly Text continueLabel;
        private readonly FogSeaStage sea;
        private readonly Action<FogListeningSession> onFinished;
        private FogResolution? lastResolution;
        private bool delivered;
        private bool narrowPortrait;
        private bool shortPortrait;
        private bool disposed;

        public FogListeningSession Session => session;
        public bool IsDisposed => disposed || CanvasDestroyed();
        public Text StatusText => statusText;
        public Text CueText => cueText;
        public Image CueIcon => cueIcon;
        public AudioSource CueAudioSource => cueAudio.Source;
        public AudioLowPassFilter CueAudioLowPass => cueAudio.LowPass;
        public Button FocusButton => focusButton;
        public Button HoldButton => holdButton;
        public Button SlowButton => slowButton;
        public Button PortButton => portButton;
        public Button StarboardButton => starboardButton;
        public Button SignalButton => signalButton;
        public Button ReplayButton => replayButton;
        public Button ContinueButton => continueButton;
        /// <summary>The sea the crossing is shown on (presentation only).</summary>
        public FogSeaStage Sea => sea;
        // After focus is spent or the passage ends, the gamepad must land on
        // a still-interactable button, not the just-disabled action. Once
        // both listening and the slow sounding are used up, the helm itself
        // (hold course first) keeps the focus, or a controller has nothing
        // to press.
        public Button PreferredFocusButton =>
            Usable(continueButton) ?? Usable(focusButton) ?? Usable(slowButton) ??
            Usable(holdButton) ?? Usable(portButton) ?? Usable(starboardButton) ??
            Usable(signalButton) ?? Usable(replayButton);

        private static Button Usable(Button button) =>
            button != null && button.IsActive() && button.IsInteractable() ? button : null;

        public FogListeningView(
            Transform parent,
            FogListeningSession session,
            Action<FogListeningSession> onFinished)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));

            artManifest = RpgPixelArtManifest.LoadDefault();
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "Fog listening canvas", 131, out authored,
                FogBackdropColor, FogPaperColor);
            backdrop = canvasObject.transform.Find(
                "Fog listening canvas backdrop") as RectTransform;
            paper = authored.Find(
                "Fog listening canvas paper") as RectTransform;

            // The crossing is seen, not only read: a framed sea where the
            // boat runs east through drifting fog. The fog thins as the
            // sound clears; an identified reef or signal lamp appears on its
            // bearing (port above, ahead, starboard below), a faint sound
            // only as rings with no direction. The helm sits in a command
            // bar below the narration.
            heading = RpgUiTheme.CreateLabel(authored, 20, new Vector2(-200f, 228f), new Vector2(480f, 34f), RpgUiTheme.CardAccentColor);
            heading.alignment = TextAnchor.MiddleLeft;
            statusText = RpgUiTheme.CreateLabel(authored, DesktopStatusFontSize,
                DesktopStatusPosition, DesktopStatusSize, FogInkColor);
            statusText.alignment = TextAnchor.MiddleRight;
            sea = new FogSeaStage(authored, artManifest);
            cueIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(sea.Root,
                "M04 identified fog clue", FogSeaStage.BearingPosition(FogBearing.Ahead),
                new Vector2(96f, 96f), ResolveCueSprite());
            cueText = RpgUiTheme.CreateLabel(authored, 16, new Vector2(-110f, -102f), new Vector2(660f, 62f), FogInkColor);
            cueText.alignment = TextAnchor.UpperLeft;
            cueText.resizeTextForBestFit = true;
            cueText.resizeTextMinSize = 12;
            cueText.resizeTextMaxSize = 16;
            RpgCjkText.FollowTextSize(cueText);
            cueAudio = new FogListeningAudioCuePlayer(canvasObject.transform);

            portButton = RpgUiTheme.CreateButton(authored, "Fog helm port",
                new Vector2(-290f, -162f), new Vector2(270f, 40f), 16, out portLabel, FogButtonColor, FogInkColor);
            holdButton = RpgUiTheme.CreateButton(authored, "Fog helm hold",
                new Vector2(0f, -162f), new Vector2(270f, 40f), 16, out holdLabel, FogButtonColor, FogInkColor);
            starboardButton = RpgUiTheme.CreateButton(authored, "Fog helm starboard",
                new Vector2(290f, -162f), new Vector2(270f, 40f), 16, out starboardLabel, FogButtonColor, FogInkColor);

            focusButton = RpgUiTheme.CreateButton(authored, "Fog focus listen",
                new Vector2(-290f, -212f), new Vector2(270f, 40f), 16, out focusLabel, FogButtonColor, FogInkColor);
            slowButton = RpgUiTheme.CreateButton(authored, "Fog helm slow",
                new Vector2(0f, -212f), new Vector2(270f, 40f), 16, out slowLabel, FogButtonColor, FogInkColor);
            signalButton = RpgUiTheme.CreateButton(authored, "Fog helm signal",
                new Vector2(290f, -212f), new Vector2(270f, 40f), 16, out signalLabel, FogButtonColor, FogInkColor);

            replayButton = RpgUiTheme.CreateButton(authored, "Fog replay heard cue",
                new Vector2(330f, -102f), new Vector2(200f, 44f), 16, out replayLabel, FogButtonColor, FogInkColor);
            continueButton = RpgUiTheme.CreateButton(authored, "Fog continue",
                new Vector2(330f, -102f), new Vector2(200f, 44f), 16, out continueLabel, FogButtonColor, FogInkColor);

            focusButton.onClick.AddListener(FocusListen);
            portButton.onClick.AddListener(() => Steer(FogHelmAction.TurnPort));
            holdButton.onClick.AddListener(() => Steer(FogHelmAction.HoldCourse));
            starboardButton.onClick.AddListener(() => Steer(FogHelmAction.TurnStarboard));
            slowButton.onClick.AddListener(() => Steer(FogHelmAction.SlowAndSound));
            signalButton.onClick.AddListener(() => Steer(FogHelmAction.AnswerSignal));
            replayButton.onClick.AddListener(ReplayCue);
            continueButton.onClick.AddListener(Complete);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed) return;
            if (IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            RpgUiTheme.ApplyViewportAspectScale(authored, aspect);

            bool portrait = aspect <= NarrowPortraitAspect;
            bool compactPortrait = portrait && aspect >= ShortPortraitMinAspect;
            if (narrowPortrait != portrait || shortPortrait != compactPortrait)
            {
                narrowPortrait = portrait;
                shortPortrait = compactPortrait;
                if (backdrop != null)
                    backdrop.sizeDelta = new Vector2(950f, compactPortrait ? 1200f : 530f);
                authored.sizeDelta = new Vector2(960f, compactPortrait ? 1160f : 540f);
                if (paper != null)
                    paper.sizeDelta = new Vector2(920f, compactPortrait ? 1120f : 515f);
                SetHelmCaptionSize(portLabel, portrait);
                SetHelmCaptionSize(holdLabel, portrait);
                SetHelmCaptionSize(starboardLabel, portrait);
                SetHelmCaptionSize(focusLabel, portrait);
                SetHelmCaptionSize(slowLabel, portrait);
                SetHelmCaptionSize(signalLabel, portrait);
                LayoutCompletionControls();
            }
            int fontSize = portrait ? PortraitStatusFontSize : DesktopStatusFontSize;
            if (statusText.fontSize == fontSize)
                return;
            statusText.fontSize = statusText.resizeTextMaxSize = fontSize;
            // The two status lines are given a larger measured box in portrait;
            // do not shrink the numbers silently back to the desktop minimum.
            statusText.resizeTextForBestFit = !portrait;
            statusText.lineSpacing = portrait ? PortraitStatusLineSpacing : 1f;
            statusText.rectTransform.anchoredPosition = portrait ? PortraitStatusPosition : DesktopStatusPosition;
            statusText.rectTransform.sizeDelta = portrait ? PortraitStatusSize : DesktopStatusSize;
        }

        private static void SetHelmCaptionSize(Text label, bool portrait)
        {
            label.fontSize = label.resizeTextMaxSize = portrait ? 26 : 16;
            label.resizeTextForBestFit = !portrait;
        }

        private void LayoutCompletionControls()
        {
            // The strip between the cue and the first helm row is only 71
            // authored units. Move the already disabled rows together so the
            // completion target can grow without covering the sea or feedback.
            var target = (RectTransform)continueButton.transform;
            var replay = (RectTransform)replayButton.transform;
            if (shortPortrait)
            {
                target.anchoredPosition = new Vector2(330f, -142f);
                target.sizeDelta = new Vector2(200f, PhonePrimaryControlHeight);
                replay.anchoredPosition = new Vector2(330f, -142f);
                replay.sizeDelta = new Vector2(200f, PhonePrimaryControlHeight);
                SetHelmRow(portButton, holdButton, starboardButton, -298f, PhonePrimaryControlHeight);
                SetHelmRow(focusButton, slowButton, signalButton, -454f, PhonePrimaryControlHeight);
                return;
            }
            bool taller = narrowPortrait && session.IsComplete;
            target.anchoredPosition = new Vector2(330f, taller ? -115f : -102f);
            target.sizeDelta = new Vector2(200f, taller ? 84f : 44f);
            replay.anchoredPosition = new Vector2(330f, -102f);
            replay.sizeDelta = new Vector2(200f, 44f);
            SetHelmRow(portButton, holdButton, starboardButton, taller ? -182f : -162f, 40f);
            SetHelmRow(focusButton, slowButton, signalButton, taller ? -232f : -212f, 40f);
        }

        private static void SetHelmRow(Button left, Button middle, Button right, float y, float height)
        {
            SetButtonGeometry(left, y, height);
            SetButtonGeometry(middle, y, height);
            SetButtonGeometry(right, y, height);
        }

        private static void SetButtonGeometry(Button button, float y, float height)
        {
            var rect = (RectTransform)button.transform;
            if (rect.anchoredPosition.y != y)
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
            if (rect.sizeDelta.y != height)
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        }

        public void Refresh()
        {
            if (disposed) return;
            if (IsDestroyedExternally()) return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = statusText.font = cueText.font = font;
            focusLabel.font = holdLabel.font = slowLabel.font = font;
            portLabel.font = starboardLabel.font = signalLabel.font = continueLabel.font = replayLabel.font = font;

            heading.text = RpgUiLocalization.Get("m04.fog.heading");
            statusText.text = FogListeningCopy.DescribeStatus(session, zh);
            cueText.text = FogListeningCopy.DescribeCurrentCue(session, lastResolution, zh);
            RpgStoryArtResolver.ApplyPixelSprite(cueIcon, ResolveCueSprite());
            if (!session.IsComplete)
                ((RectTransform)cueIcon.transform).anchoredPosition =
                    FogSeaStage.BearingPosition(session.CurrentCue.Bearing);
            sea.Show(session, cueIcon.gameObject.activeSelf);
            cueAudio.Sync(session);

            focusLabel.text = RpgUiLocalization.Get("m04.fog.helm.focus");
            portLabel.text = RpgUiLocalization.Get("m04.fog.helm.port");
            holdLabel.text = RpgUiLocalization.Get("m04.fog.helm.hold");
            starboardLabel.text = RpgUiLocalization.Get("m04.fog.helm.starboard");
            slowLabel.text = session.RemainingSlowAndSound < 0
                ? RpgUiLocalization.Get("m04.fog.helm.slow")
                : string.Format(RpgUiLocalization.Get("m04.fog.helm.slow_left"), session.RemainingSlowAndSound);
            signalLabel.text = RpgUiLocalization.Get("m04.fog.helm.signal");
            replayLabel.text = RpgUiLocalization.Get("m04.fog.helm.replay");
            // A failed leg is reported to the host, not represented as
            // another successful voyage step. Do not promise safe passage
            // after the hull has been exhausted.
            continueLabel.text = RpgUiLocalization.Get(
                session.IsComplete && !session.Succeeded
                    ? "m04.fog.continue_failed"
                    : "m04.fog.continue");

            bool activeLeg = !delivered && !session.IsComplete;
            focusButton.interactable = activeLeg &&
                !session.CurrentCueFocused && session.RemainingFocus > 0;
            portButton.interactable = activeLeg;
            holdButton.interactable = activeLeg;
            starboardButton.interactable = activeLeg;
            slowButton.interactable = activeLeg && session.CanSlowAndSound;
            signalButton.interactable = activeLeg;
            replayButton.gameObject.SetActive(!session.IsComplete);
            replayButton.interactable = activeLeg;
            // Both controls occupy the same slot, but they are never visible
            // together. Completion cannot replay a prior heard cue.
            continueButton.gameObject.SetActive(session.IsComplete);
            continueButton.interactable = !delivered && session.IsComplete;
            LayoutCompletionControls();

            if (!delivered)
            {
                // KeepDialogFocus preserves an active in-dialog selection.
                // A disabled Button is still active, however: when focus
                // listening spends its last point, gamepad Submit would
                // remain on a button which cannot respond to the next press.
                EventSystem events = EventSystem.current;
                if (Application.isPlaying && events != null && !events.alreadySelecting)
                {
                    GameObject selected = events.currentSelectedGameObject;
                    if (selected != null &&
                        selected.transform.IsChildOf(canvasObject.transform))
                    {
                        Selectable control = selected.GetComponent<Selectable>();
                        if (control == null || !control.IsActive() || !control.IsInteractable())
                            events.SetSelectedGameObject(null);
                    }
                }
                RpgInputAdapter.KeepDialogFocus(
                    canvasObject.transform, PreferredFocusButton);
            }
        }

        // Visual clues are gated by the same effective clarity as the
        // written bearing. An unidentified sound, a false echo, or a
        // completed leg must never expose a reef/signal identity early.
        // This icon is display-only and has no ORK/Makinom authority.
        private Sprite ResolveCueSprite()
        {
            if (session.IsComplete ||
                session.EffectiveClarity() < ClearCueThreshold)
                return null;

            switch (session.CurrentCue.Kind)
            {
                case FogCueKind.ReefSurf:
                    return RpgStoryArtResolver.ResolveM04ReefSprite(
                        exposed: false, withWash: false, manifest: artManifest);
                case FogCueKind.FogBell:
                case FogCueKind.SignalResponse:
                    return RpgStoryArtResolver.ResolveM04LanternSprite(
                        lit: true, manifest: artManifest);
                default:
                    // A real signal lantern must not appear for a false echo.
                    return null;
            }
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed())
                return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || authored == null || heading == null ||
                statusText == null || cueText == null || cueIcon == null ||
                focusButton == null || focusLabel == null || holdButton == null ||
                holdLabel == null || slowButton == null || slowLabel == null ||
                portButton == null || portLabel == null || starboardButton == null ||
                starboardLabel == null || signalButton == null || signalLabel == null ||
                replayButton == null || replayLabel == null || continueButton == null || continueLabel == null;
        }

        private void FocusListen()
        {
            if (disposed || delivered || IsDestroyedExternally() || !session.TryFocusListen())
                return;
            Refresh();
        }

        private void ReplayCue()
        {
            if (disposed || delivered || IsDestroyedExternally() || session.IsComplete ||
                !replayButton.IsActive() || !replayButton.IsInteractable())
                return;
            cueAudio.PlayCurrentCue();
        }

        private void Steer(FogHelmAction action)
        {
            if (disposed || delivered || IsDestroyedExternally() || session.IsComplete)
                return;
            lastResolution = session.ApplyHelmAction(action);
            Refresh();
        }

        private void Complete()
        {
            if (disposed || delivered || IsDestroyedExternally() || !session.IsComplete)
                return;

            // Keep the exact finished fog leg while its outcome is recorded
            // through the existing Makinom host. Lock first so even direct
            // onClick invokes cannot deliver the same outcome reentrantly.
            delivered = true;
            Refresh();
            try
            {
                onFinished(session);
            }
            catch
            {
                // Interrupted host persistence cannot consume Continue.
                // The player may retry the identical completed leg without
                // replaying navigation or changing the outcome.
                delivered = false;
                Refresh();
                throw;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RpgUiLocalization.Changed -= Refresh;
            if (focusButton != null) focusButton.onClick.RemoveAllListeners();
            if (holdButton != null) holdButton.onClick.RemoveAllListeners();
            if (slowButton != null) slowButton.onClick.RemoveAllListeners();
            if (portButton != null) portButton.onClick.RemoveAllListeners();
            if (starboardButton != null) starboardButton.onClick.RemoveAllListeners();
            if (signalButton != null) signalButton.onClick.RemoveAllListeners();
            if (replayButton != null) replayButton.onClick.RemoveAllListeners();
            if (continueButton != null) continueButton.onClick.RemoveAllListeners();
            cueAudio.Dispose();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    // M9: every word of the fog crossing comes from the saved EchoWell
    // StringTables (keys m04.fog.*). The bool parameter keeps the public API
    // used by the view and tests; it only picks which saved locale to read.
    public static class FogListeningCopy
    {
        private static string L(string key, bool chinese)
        {
            return RpgUiLocalization.Get(key, chinese
                ? RpgUiLocalization.Chinese
                : RpgUiLocalization.English);
        }

        public static string DescribeStatus(FogListeningSession session, bool chinese)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            var copy = new StringBuilder();
            int shownStep = session.IsComplete ? session.CurrentStep : session.CurrentStep + 1;
            copy.AppendLine(string.Format(L("m04.fog.status.progress", chinese),
                shownStep, session.TotalSteps,
                session.RemainingFocus, session.MaxListenFocus,
                session.HullIntegrity));
            copy.Append(string.Format(L("m04.fog.status.tally", chinese),
                session.AvoidedHazards, session.MatchedSignals));
            return copy.ToString();
        }

        public static string DescribeCurrentCue(
            FogListeningSession session, FogResolution? lastResolution, bool chinese)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            var copy = new StringBuilder();
            if (lastResolution.HasValue)
            {
                copy.AppendLine(string.Format(L("m04.fog.cue.last_result", chinese),
                    ResolutionText(lastResolution.Value, chinese)));
            }
            if (session.IsComplete)
            {
                copy.Append(L(session.Succeeded
                    ? "m04.fog.cue.leg_cleared"
                    : "m04.fog.cue.leg_failed", chinese));
                return copy.ToString();
            }

            FogListeningCue cue = session.CurrentCue;
            int clarity = session.EffectiveClarity();
            // A low-clarity cue must not reveal the precise port/starboard
            // bearing before the player chooses to listen more closely.
            // Keep the clarity visible so focus remains an informed choice.
            bool canIdentifyBearing = clarity >= FogListeningView.ClearCueThreshold;
            copy.AppendLine(string.Format(L("m04.fog.cue.bearing", chinese),
                canIdentifyBearing
                    ? BearingText(cue.Bearing, chinese)
                    : L("m04.fog.bearing.indistinct", chinese),
                clarity));
            if (!canIdentifyBearing)
            {
                copy.Append(L("m04.fog.cue.faint", chinese));
            }
            else
            {
                copy.Append(CueKindText(cue.Kind, chinese));
                if (cue.RequiresReceiverLamp)
                {
                    copy.AppendLine();
                    copy.Append(L("m04.fog.cue.receiver_lamp", chinese));
                }
            }
            return copy.ToString();
        }

        public static string BearingText(FogBearing bearing, bool chinese)
        {
            switch (bearing)
            {
                case FogBearing.Port: return L("m04.fog.bearing.port", chinese);
                case FogBearing.Ahead: return L("m04.fog.bearing.ahead", chinese);
                case FogBearing.Starboard: return L("m04.fog.bearing.starboard", chinese);
                default: throw new ArgumentOutOfRangeException(nameof(bearing));
            }
        }

        public static string CueKindText(FogCueKind kind, bool chinese)
        {
            switch (kind)
            {
                case FogCueKind.ClearWater: return L("m04.fog.cue_kind.clear_water", chinese);
                case FogCueKind.ReefSurf: return L("m04.fog.cue_kind.reef_surf", chinese);
                case FogCueKind.FogBell: return L("m04.fog.cue_kind.fog_bell", chinese);
                case FogCueKind.SignalResponse: return L("m04.fog.cue_kind.signal_response", chinese);
                case FogCueKind.FalseEcho: return L("m04.fog.cue_kind.false_echo", chinese);
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static string ResolutionText(FogResolution resolution, bool chinese)
        {
            switch (resolution)
            {
                case FogResolution.SafePassage: return L("m04.fog.result.safe_passage", chinese);
                case FogResolution.HazardAvoided: return L("m04.fog.result.hazard_avoided", chinese);
                case FogResolution.SignalMatched: return L("m04.fog.result.signal_matched", chinese);
                case FogResolution.HullScraped: return L("m04.fog.result.hull_scraped", chinese);
                case FogResolution.LostBearing: return L("m04.fog.result.lost_bearing", chinese);
                default: throw new ArgumentOutOfRangeException(nameof(resolution));
            }
        }
    }
}
