using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// UGUI presentation for M00's authored three-call ritual. The sequence
    /// remains the sole authority for when another call is allowed; the host
    /// advances the pause between unanswered calls through AdvanceAfterUnansweredCall.
    /// </summary>
    public sealed class M00RollCallView : IDisposable
    {
        private static readonly Color Ink = SoundwellUiTheme.CardInkColor;
        private static readonly Color Paper = SoundwellUiTheme.CardPaperColor;
        private static readonly Color Gold = SoundwellUiTheme.CardAccentColor;
        private static readonly Color ButtonInk = SoundwellUiTheme.CardInkColor;
        private static readonly Color ButtonFill = SoundwellUiTheme.CardButtonColor;

        private readonly M00RollCallSequence sequence;
        private readonly GameObject canvasObject;
        private readonly RectTransform authoredView;
        private readonly Font englishFont;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text title;
        private readonly Text speaker;
        private readonly Text guidance;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly Button continueButton;
        private readonly Text continueLabel;
        private Action<M00RollCallOutcome> onContinue;
        private bool delivered;
        private bool disposed;
        private float lastViewAspect = -1f;

        public M00RollCallBeat CurrentBeat { get; private set; }
        public bool IsComplete => sequence.IsComplete;
        public bool IsWaitingForNextCall =>
            CurrentBeat != null && !CurrentBeat.Finished && !CurrentBeat.CanRespond;
        public int CallsMade => sequence.CallsMade;
        public Button ContinueButton => continueButton;
        public Image StageIcon => stageIcon;
        public Text SpeakerText => speaker;
        public Text GuidanceText => guidance;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M00RollCallView(Transform parent, M00RollCallSequence sequence,
            Action<M00RollCallOutcome> onContinue)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (sequence == null)
                throw new ArgumentNullException(nameof(sequence));
            if (!sequence.IsStarted)
                throw new InvalidOperationException("Begin the M00 roll call before creating its view.");

            this.sequence = sequence;
            this.onContinue = onContinue;
            englishFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            artManifest = RpgPixelArtManifest.LoadDefault();

            canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                parent, "M00 twelfth-year roll call canvas", 120, out authoredView,
                new Color(0.035f, 0.055f, 0.065f, 0.94f), Paper);

            stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authoredView, "M00 roll call stage icon",
                new Vector2(-346f, 95f), new Vector2(96f, 96f),
                ResolveStageSprite());

            title = SoundwellUiTheme.CreateLabel(authoredView, 25,
                new Vector2(0f, 184f), new Vector2(820f, 42f), Gold);

            speaker = SoundwellUiTheme.CreateLabel(authoredView, 23,
                new Vector2(72f, 91f), new Vector2(676f, 110f), Ink);
            speaker.alignment = TextAnchor.MiddleCenter;

            guidance = SoundwellUiTheme.CreateLabel(authoredView, 16,
                new Vector2(0f, 14f), new Vector2(820f, 54f), ButtonInk);
            guidance.alignment = TextAnchor.MiddleCenter;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                int choiceIndex = i;
                Vector2 position = new Vector2(0f, -66f - i * 61f);
                choiceButtons[i] = SoundwellUiTheme.CreateButton(authoredView,
                    "M00 roll call choice " + (i + 1), position,
                    new Vector2(720f, 46f), 17, out choiceLabels[i],
                    ButtonFill, Ink);
                choiceButtons[i].onClick.AddListener(() => Choose(choiceIndex));
                choiceButtons[i].gameObject.SetActive(false);
            }

            continueButton = SoundwellUiTheme.CreateButton(authoredView,
                "M00 roll call continue", new Vector2(0f, -188f),
                new Vector2(340f, 48f), 17, out continueLabel,
                ButtonFill, Ink);
            continueLabel.text = Copy("Continue", "继续");
            continueButton.onClick.AddListener(Continue);
            continueButton.gameObject.SetActive(false);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            // The active roll call must follow the existing global UI language
            // immediately, including its persistent heading and finish button.
            SoundwellUiLocalization.Changed += Refresh;
        }

        public Button GetChoiceButton(int index)
        {
            if (index < 0 || index >= choiceButtons.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            return choiceButtons[index];
        }

        /// <summary>
        /// Called by the owning scene after its authored pause between names.
        /// Returns true only when the next call opens another response window.
        /// </summary>
        public bool AdvanceAfterUnansweredCall()
        {
            ThrowIfDisposed();
            if (CanvasDestroyed())
            {
                Dispose();
                return false;
            }
            if (!IsWaitingForNextCall)
                throw new InvalidOperationException("The roll call is not waiting between unanswered calls.");

            bool canRespond = sequence.AdvanceAfterUnansweredCall();
            Refresh();
            return canRespond;
        }

        public void Refresh()
        {
            ThrowIfDisposed();
            // A Unity GameObject may be destroyed outside this view's Dispose
            // method (notably by a scene unload or an EditMode test fixture).
            // Detach the global locale listener before touching dead UGUI Text.
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (stageIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(stageIcon, ResolveStageSprite());
            bool chinese = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            CurrentBeat = M00RollCallDialogue.Describe(sequence, chinese);
            title.text = Copy("THE TWELFTH-YEAR ROLL CALL", "第十二年的点名");
            continueLabel.text = Copy("Continue", "继续");
            // Use the pinned CJK font for Chinese and restore the real Latin
            // font on EN, rather than passing a previously selected CJK font
            // back as the English fallback on the next locale change.
            Font font = SoundwellUiLocalization.PresentationFont(englishFont);
            title.font = font;
            speaker.font = font;
            guidance.font = font;
            continueLabel.font = font;
            speaker.text = CurrentBeat.SpeakerLine;
            guidance.text = CurrentBeat.Guidance;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool visible = i < CurrentBeat.Choices.Length;
                choiceLabels[i].font = font;
                choiceButtons[i].gameObject.SetActive(!delivered && visible);
                if (visible)
                {
                    choiceLabels[i].text = CurrentBeat.Choices[i];
                    choiceButtons[i].interactable = true;
                }
            }

            continueButton.gameObject.SetActive(!delivered && CurrentBeat.Finished);
            if (!delivered)
                SoundwellInputAdapter.KeepDialogFocus(canvasObject.transform,
                    CurrentBeat.Finished ? continueButton : CurrentBeat.CanRespond ? choiceButtons[0] : null);
        }

        private Sprite ResolveStageSprite()
        {
            if (delivered)
                return null;
            if (!sequence.IsComplete)
            {
                return sequence.HasLeftCrowd
                    ? RpgStoryArtResolver.ResolveM04LanternSprite(false, artManifest)
                    : RpgStoryArtResolver.ResolveM02LedgerSprite(artManifest);
            }
            switch (sequence.Outcome)
            {
                case M00RollCallOutcome.AnsweredFirst:
                case M00RollCallOutcome.AnsweredSecond:
                case M00RollCallOutcome.AnsweredThird:
                    return RpgStoryArtResolver.ResolveM02DocumentSprite(false, artManifest);
                case M00RollCallOutcome.Silent:
                    return RpgStoryArtResolver.ResolveM02DocumentSprite(true, artManifest);
                case M00RollCallOutcome.LeftCrowd:
                    return RpgStoryArtResolver.ResolveM04LanternSprite(false, artManifest);
                default:
                    return null;
            }
        }

        /// <summary>
        /// Fits the authored 960x540 composition inside portrait and ultrawide
        /// viewports without moving the logical scene or changing the call state.
        /// </summary>
        public void LayoutForViewportAspect(float aspect)
        {
            // Resize callbacks may arrive after scene handoff or Dispose.
            // Layout is presentation-only; stale callbacks must be harmless.
            if (disposed)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (!(aspect > 0f) || float.IsNaN(aspect) || float.IsInfinity(aspect))
                return;

            SoundwellUiTheme.ApplyViewportAspectScale(authoredView, aspect);
            lastViewAspect = aspect;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            SoundwellUiLocalization.Changed -= Refresh;
            onContinue = null;
            foreach (Button button in choiceButtons)
                if (button != null)
                    button.onClick.RemoveAllListeners();
            if (continueButton != null)
                continueButton.onClick.RemoveAllListeners();
            SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
        }

        private void Choose(int index)
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (CurrentBeat == null || !CurrentBeat.CanRespond ||
                index < 0 || index >= CurrentBeat.Choices.Length)
                return;

            switch (index)
            {
                case 0: sequence.Respond(M00RollCallChoice.Answer); break;
                case 1: sequence.Respond(M00RollCallChoice.RemainSilent); break;
                case 2: sequence.Respond(M00RollCallChoice.LeaveCrowd); break;
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
            Refresh();
        }

        private void Continue()
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (!sequence.IsComplete)
                return;

            delivered = true;
            Refresh();
            try
            {
                onContinue?.Invoke(sequence.Outcome);
                onContinue = null;
            }
            catch
            {
                if (!disposed)
                {
                    delivered = false;
                    Refresh();
                }
                throw;
            }
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || authoredView == null || title == null ||
                speaker == null || guidance == null ||
                continueButton == null || continueLabel == null)
                return true;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] == null || choiceLabels[i] == null)
                    return true;
            }
            return false;
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(M00RollCallView));
        }

        private static string Copy(string english, string chinese) =>
            SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese
                ? chinese : english;
    }
}
