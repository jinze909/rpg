using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Soundwell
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

        private static readonly Color FogBackdropColor = new Color(0.04f, 0.07f, 0.09f, 0.98f);
        private static readonly Color FogPaperColor = SoundwellUiTheme.CardPaperColor;
        private static readonly Color FogInkColor = SoundwellUiTheme.CardInkColor;
        private static readonly Color FogButtonColor = SoundwellUiTheme.CardButtonColor;

        private readonly FogListeningSession session;
        private readonly GameObject canvasObject;
        private readonly RectTransform authored;
        private readonly Font latinFont;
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
        private readonly Button continueButton;
        private readonly Text continueLabel;
        private readonly FogSeaStage sea;
        private readonly Action<FogListeningSession> onFinished;
        private FogResolution? lastResolution;
        private bool delivered;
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
        public Button ContinueButton => continueButton;
        /// <summary>The sea the crossing is shown on (presentation only).</summary>
        public FogSeaStage Sea => sea;
        // After focus is spent or the passage ends, the gamepad must land on
        // a still-interactable button, not the just-disabled action.
        public Button PreferredFocusButton =>
            continueButton.IsActive() && continueButton.IsInteractable() ? continueButton :
            focusButton.IsActive() && focusButton.IsInteractable() ? focusButton :
            slowButton.IsActive() && slowButton.IsInteractable() ? slowButton : null;

        public FogListeningView(
            Transform parent,
            FogListeningSession session,
            Action<FogListeningSession> onFinished)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));

            latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            artManifest = RpgPixelArtManifest.LoadDefault();
            canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                parent, "Fog listening canvas", 131, out authored,
                FogBackdropColor, FogPaperColor);

            // The crossing is seen, not only read: a framed sea where the
            // boat runs east through drifting fog. The fog thins as the
            // sound clears; an identified reef or signal lamp appears on its
            // bearing (port above, ahead, starboard below), a faint sound
            // only as rings with no direction. The helm sits in a command
            // bar below the narration.
            heading = SoundwellUiTheme.CreateLabel(authored, 20, new Vector2(-200f, 228f), new Vector2(480f, 34f), SoundwellUiTheme.CardAccentColor);
            heading.alignment = TextAnchor.MiddleLeft;
            statusText = SoundwellUiTheme.CreateLabel(authored, 13, new Vector2(230f, 228f), new Vector2(420f, 40f), FogInkColor);
            statusText.alignment = TextAnchor.MiddleRight;
            sea = new FogSeaStage(authored, artManifest);
            cueIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(sea.Root,
                "M04 identified fog clue", FogSeaStage.BearingPosition(FogBearing.Ahead),
                new Vector2(96f, 96f), ResolveCueSprite());
            cueText = SoundwellUiTheme.CreateLabel(authored, 16, new Vector2(-110f, -102f), new Vector2(660f, 62f), FogInkColor);
            cueText.alignment = TextAnchor.UpperLeft;
            cueText.resizeTextForBestFit = true;
            cueText.resizeTextMinSize = 12;
            cueText.resizeTextMaxSize = 16;
            cueAudio = new FogListeningAudioCuePlayer(canvasObject.transform);

            portButton = SoundwellUiTheme.CreateButton(authored, "Fog helm port",
                new Vector2(-290f, -162f), new Vector2(270f, 40f), 16, out portLabel, FogButtonColor, FogInkColor);
            holdButton = SoundwellUiTheme.CreateButton(authored, "Fog helm hold",
                new Vector2(0f, -162f), new Vector2(270f, 40f), 16, out holdLabel, FogButtonColor, FogInkColor);
            starboardButton = SoundwellUiTheme.CreateButton(authored, "Fog helm starboard",
                new Vector2(290f, -162f), new Vector2(270f, 40f), 16, out starboardLabel, FogButtonColor, FogInkColor);

            focusButton = SoundwellUiTheme.CreateButton(authored, "Fog focus listen",
                new Vector2(-290f, -212f), new Vector2(270f, 40f), 16, out focusLabel, FogButtonColor, FogInkColor);
            slowButton = SoundwellUiTheme.CreateButton(authored, "Fog helm slow",
                new Vector2(0f, -212f), new Vector2(270f, 40f), 16, out slowLabel, FogButtonColor, FogInkColor);
            signalButton = SoundwellUiTheme.CreateButton(authored, "Fog helm signal",
                new Vector2(290f, -212f), new Vector2(270f, 40f), 16, out signalLabel, FogButtonColor, FogInkColor);

            continueButton = SoundwellUiTheme.CreateButton(authored, "Fog continue",
                new Vector2(330f, -102f), new Vector2(200f, 44f), 16, out continueLabel, FogButtonColor, FogInkColor);

            focusButton.onClick.AddListener(FocusListen);
            portButton.onClick.AddListener(() => Steer(FogHelmAction.TurnPort));
            holdButton.onClick.AddListener(() => Steer(FogHelmAction.HoldCourse));
            starboardButton.onClick.AddListener(() => Steer(FogHelmAction.TurnStarboard));
            slowButton.onClick.AddListener(() => Steer(FogHelmAction.SlowAndSound));
            signalButton.onClick.AddListener(() => Steer(FogHelmAction.AnswerSignal));
            continueButton.onClick.AddListener(Complete);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            SoundwellUiLocalization.Changed += Refresh;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed) return;
            if (IsDestroyedExternally()) return;
            SoundwellUiTheme.ApplyViewportAspectScale(authored, aspect);
        }

        public void Refresh()
        {
            if (disposed) return;
            if (IsDestroyedExternally()) return;
            bool zh = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            Font font = SoundwellUiLocalization.PresentationFont(latinFont);
            heading.font = statusText.font = cueText.font = font;
            focusLabel.font = holdLabel.font = slowLabel.font = font;
            portLabel.font = starboardLabel.font = signalLabel.font = continueLabel.font = font;

            heading.text = zh ? "航行听雾 · 辨声掌舵" : "FOG LISTENING · LISTEN AND STEER";
            statusText.text = FogListeningCopy.DescribeStatus(session, zh);
            cueText.text = FogListeningCopy.DescribeCurrentCue(session, lastResolution, zh);
            RpgStoryArtResolver.ApplyPixelSprite(cueIcon, ResolveCueSprite());
            if (!session.IsComplete)
                ((RectTransform)cueIcon.transform).anchoredPosition =
                    FogSeaStage.BearingPosition(session.CurrentCue.Bearing);
            sea.Show(session, cueIcon.gameObject.activeSelf);
            cueAudio.Sync(session);

            focusLabel.text = zh ? "凝神听雾" : "Focus listen";
            portLabel.text = zh ? "向左舷避让" : "Turn port";
            holdLabel.text = zh ? "保持航向" : "Hold course";
            starboardLabel.text = zh ? "向右舷避让" : "Turn starboard";
            slowLabel.text = zh ? "减速测水深" : "Slow and sound";
            signalLabel.text = zh ? "回应信号" : "Answer signal";
            // A failed leg is reported to the host, not represented as
            // another successful voyage step. Do not promise safe passage
            // after the hull has been exhausted.
            continueLabel.text = session.IsComplete && !session.Succeeded
                ? (zh ? "确认本段雾航失败" : "Acknowledge failed leg")
                : (zh ? "继续航程" : "Continue voyage");

            bool activeLeg = !delivered && !session.IsComplete;
            focusButton.interactable = activeLeg &&
                !session.CurrentCueFocused && session.RemainingFocus > 0;
            portButton.interactable = activeLeg;
            holdButton.interactable = activeLeg;
            starboardButton.interactable = activeLeg;
            slowButton.interactable = activeLeg;
            signalButton.interactable = activeLeg;
            continueButton.interactable = !delivered && session.IsComplete;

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
                SoundwellInputAdapter.KeepDialogFocus(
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
                continueButton == null || continueLabel == null;
        }

        private void FocusListen()
        {
            if (disposed || delivered || IsDestroyedExternally() || !session.TryFocusListen())
                return;
            Refresh();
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
            SoundwellUiLocalization.Changed -= Refresh;
            if (focusButton != null) focusButton.onClick.RemoveAllListeners();
            if (holdButton != null) holdButton.onClick.RemoveAllListeners();
            if (slowButton != null) slowButton.onClick.RemoveAllListeners();
            if (portButton != null) portButton.onClick.RemoveAllListeners();
            if (starboardButton != null) starboardButton.onClick.RemoveAllListeners();
            if (signalButton != null) signalButton.onClick.RemoveAllListeners();
            if (continueButton != null) continueButton.onClick.RemoveAllListeners();
            cueAudio.Dispose();
            SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    public static class FogListeningCopy
    {
        public static string DescribeStatus(FogListeningSession session, bool chinese)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            var copy = new StringBuilder();
            int shownStep = session.IsComplete ? session.CurrentStep : session.CurrentStep + 1;
            copy.Append(chinese ? "航段进度：" : "Leg step: ")
                .Append(shownStep).Append('/').Append(session.TotalSteps)
                .Append(chinese ? "；听雾专注：" : "; listen focus: ")
                .Append(session.RemainingFocus).Append('/').Append(session.MaxListenFocus)
                .Append(chinese ? "；船体完好：" : "; hull integrity: ")
                .Append(session.HullIntegrity)
                .AppendLine();
            copy.Append(chinese ? "避开暗礁：" : "Hazards avoided: ")
                .Append(session.AvoidedHazards)
                .Append(chinese ? "；接上信号：" : "; signals matched: ")
                .Append(session.MatchedSignals);
            return copy.ToString();
        }

        public static string DescribeCurrentCue(
            FogListeningSession session, FogResolution? lastResolution, bool chinese)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            var copy = new StringBuilder();
            if (lastResolution.HasValue)
            {
                copy.Append(chinese ? "上一步结果：" : "Last result: ")
                    .AppendLine(ResolutionText(lastResolution.Value, chinese));
            }
            if (session.IsComplete)
            {
                copy.Append(session.Succeeded
                    ? (chinese ? "本段迷雾已安全通过，可继续航程。" : "Cleared this fog leg safely. Continue the voyage.")
                    : (chinese ? "船体受损过重，被迫中止本段雾航。" : "Hull integrity exhausted. This fog leg failed."));
                return copy.ToString();
            }

            FogListeningCue cue = session.CurrentCue;
            int clarity = session.EffectiveClarity();
            // A low-clarity cue must not reveal the precise port/starboard
            // bearing before the player chooses to listen more closely.
            // Keep the clarity visible so focus remains an informed choice.
            bool canIdentifyBearing = clarity >= FogListeningView.ClearCueThreshold;
            copy.Append(chinese ? "方位：" : "Bearing: ")
                .Append(canIdentifyBearing
                    ? BearingText(cue.Bearing, chinese)
                    : (chinese ? "难辨" : "indistinct"))
                .Append(chinese ? "；清晰度：" : "; clarity: ")
                .Append(clarity).AppendLine("%");
            if (!canIdentifyBearing)
            {
                copy.Append(chinese
                    ? "雾中声响模糊难辨，可凝神听雾或减速测水深。"
                    : "Sound is faint in the fog; focus listen or slow and sound.");
            }
            else
            {
                copy.Append(CueKindText(cue.Kind, chinese));
                if (cue.RequiresReceiverLamp)
                {
                    copy.AppendLine();
                    copy.Append(chinese
                        ? "对方等待约定识别灯回应。"
                        : "Receiver awaits the pre-arranged signal lamp.");
                }
            }
            return copy.ToString();
        }

        public static string BearingText(FogBearing bearing, bool chinese)
        {
            switch (bearing)
            {
                case FogBearing.Port: return chinese ? "左舷" : "Port";
                case FogBearing.Ahead: return chinese ? "正前" : "Ahead";
                case FogBearing.Starboard: return chinese ? "右舷" : "Starboard";
                default: throw new ArgumentOutOfRangeException(nameof(bearing));
            }
        }

        public static string CueKindText(FogCueKind kind, bool chinese)
        {
            switch (kind)
            {
                case FogCueKind.ClearWater:
                    return chinese ? "水声平稳，前方暂无障碍。" : "Steady water; path appears clear.";
                case FogCueKind.ReefSurf:
                    return chinese ? "低沉礁浪拍击声，需及时避让或减速。" : "Low reef surf; check the bearing and evade or slow down.";
                case FogCueKind.FogBell:
                    return chinese ? "雾钟节律清晰，可回应确认方位。" : "Distinct fog bell; answer to confirm bearing.";
                case FogCueKind.SignalResponse:
                    return chinese ? "远处有接应信号回应。" : "Distant signal response detected.";
                case FogCueKind.FalseEcho:
                    return chinese ? "杂乱回声，谨防误判方位。" : "Scattered false echo; hold steady.";
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static string ResolutionText(FogResolution resolution, bool chinese)
        {
            switch (resolution)
            {
                case FogResolution.SafePassage: return chinese ? "平稳通过" : "Safe passage";
                case FogResolution.HazardAvoided: return chinese ? "避开暗礁" : "Hazard avoided";
                case FogResolution.SignalMatched: return chinese ? "信号对接成功" : "Signal matched";
                case FogResolution.HullScraped: return chinese ? "船体擦伤" : "Hull scraped";
                case FogResolution.LostBearing:
                    return chinese ? "方位判断失准；请再听雾或减速测深" :
                        "Lost bearing; listen again or slow and sound";
                default: throw new ArgumentOutOfRangeException(nameof(resolution));
            }
        }
    }
}
