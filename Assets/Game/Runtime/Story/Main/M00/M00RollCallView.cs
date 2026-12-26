using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// UGUI presentation for M00's authored three-call ritual. The sequence
    /// remains the sole authority for when another call is allowed; the host
    /// advances the pause between unanswered calls through AdvanceAfterUnansweredCall.
    /// </summary>
    public sealed class M00RollCallView : IDisposable
    {
        private static readonly Color Ink = RpgUiTheme.CardInkColor;
        private static readonly Color Paper = RpgUiTheme.CardPaperColor;
        private static readonly Color Gold = RpgUiTheme.CardAccentColor;
        private static readonly Color ButtonInk = RpgUiTheme.CardInkColor;
        private static readonly Color ButtonFill = RpgUiTheme.CardButtonColor;

        private readonly M00RollCallSequence sequence;
        private readonly GameObject canvasObject;
        private readonly RectTransform backdrop;
        private readonly RectTransform authoredView;
        private readonly RectTransform paper;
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
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private float lastViewAspect = -1f;

        public M00RollCallBeat CurrentBeat { get; private set; }
        public bool IsComplete => sequence.IsComplete;
        public bool IsWaitingForNextCall =>
            CurrentBeat != null && !CurrentBeat.Finished && !CurrentBeat.CanRespond;
        public int CallsMade => sequence.CallsMade;
        public Button ContinueButton => continueButton;
        public Image StageIcon => stageIcon;
        public Text TitleText => title;
        public Text SpeakerText => speaker;
        public Text GuidanceText => guidance;
        public RectTransform AuthoredPanel => authoredView;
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
            artManifest = RpgPixelArtManifest.LoadDefault();

            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M00 twelfth-year roll call canvas", 120, out authoredView,
                new Color(0.035f, 0.055f, 0.065f, 0.94f), Paper);
            backdrop = canvasObject.transform.Find(
                "M00 twelfth-year roll call canvas backdrop") as RectTransform;
            paper = authoredView.Find(
                "M00 twelfth-year roll call canvas paper") as RectTransform;

            stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authoredView, "M00 roll call stage icon",
                new Vector2(-346f, 95f), new Vector2(96f, 96f),
                ResolveStageSprite());

            title = RpgUiTheme.CreateLabel(authoredView, 25,
                new Vector2(0f, 184f), new Vector2(820f, 42f), Gold);

            speaker = RpgUiTheme.CreateLabel(authoredView, 23,
                new Vector2(72f, 91f), new Vector2(676f, 110f), Ink);
            speaker.alignment = TextAnchor.MiddleCenter;
            RpgCjkText.FollowTextSize(speaker);

            guidance = RpgUiTheme.CreateLabel(authoredView, 16,
                new Vector2(0f, 14f), new Vector2(820f, 54f), ButtonInk);
            guidance.alignment = TextAnchor.MiddleCenter;
            RpgCjkText.FollowTextSize(guidance);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                int choiceIndex = i;
                Vector2 position = new Vector2(0f, -66f - i * 61f);
                choiceButtons[i] = RpgUiTheme.CreateButton(authoredView,
                    "M00 roll call choice " + (i + 1), position,
                    new Vector2(720f, 46f), 17, out choiceLabels[i],
                    ButtonFill, Ink);
                choiceButtons[i].onClick.AddListener(() => Choose(choiceIndex));
                choiceButtons[i].gameObject.SetActive(false);
            }

            continueButton = RpgUiTheme.CreateButton(authoredView,
                "M00 roll call continue", new Vector2(0f, -188f),
                new Vector2(340f, 48f), 17, out continueLabel,
                ButtonFill, Ink);
            continueLabel.text = RpgUiLocalization.Get("m00.rollcall.continue");
            continueButton.onClick.AddListener(Continue);
            continueButton.gameObject.SetActive(false);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            // The active roll call must follow the existing global UI language
            // immediately, including its persistent heading and finish button.
            RpgUiLocalization.Changed += Refresh;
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
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            CurrentBeat = M00RollCallDialogue.Describe(sequence, chinese);
            title.text = RpgUiLocalization.Get("m00.rollcall.title");
            continueLabel.text = RpgUiLocalization.Get("m00.rollcall.continue");
            // Use the pinned CJK font for Chinese and restore the real Latin
            // font on EN, rather than passing a previously selected CJK font
            // back as the English fallback on the next locale change.
            Font font = RpgUiLocalization.ResolveUiTextFont();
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
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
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

            RpgUiTheme.ApplyViewportAspectScale(authoredView, aspect);
            lastViewAspect = aspect;

            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, shortPortrait ? 1600f : (portrait ? 1540f : 530f));
            authoredView.sizeDelta = new Vector2(960f, shortPortrait ? 1580f : (portrait ? 1500f : 540f));
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, shortPortrait ? 1540f : (portrait ? 1460f : 515f));

            if (stageIcon != null)
                SetRect(stageIcon.rectTransform,
                    -346f, shortPortrait ? 650f : (portrait ? 610f : 95f),
                    portrait ? 112f : 96f, portrait ? 112f : 96f);

            SetRect(title.rectTransform,
                portrait ? 74f : 0f, shortPortrait ? 650f : (portrait ? 610f : 184f),
                portrait ? 692f : 820f, portrait ? 100f : 42f);
            SetType(title, portrait ? 34 : 25, !portrait);

            SetRect(speaker.rectTransform,
                portrait ? 0f : 72f, shortPortrait ? 400f : (portrait ? 340f : 91f),
                portrait ? 840f : 676f, portrait ? 340f : 110f);
            SetType(speaker, portrait ? 32 : 23, !portrait);

            SetRect(guidance.rectTransform,
                0f, shortPortrait ? 110f : (portrait ? 40f : 14f),
                portrait ? 840f : 820f, portrait ? 200f : 54f);
            SetType(guidance, portrait ? 28 : 16, !portrait);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                float choiceY = shortPortrait
                    ? -110f - i * 154f
                    : (portrait ? -180f - i * 124f : -66f - i * 61f);
                float choiceHeight = shortPortrait ? 134f : (portrait ? 104f : 46f);
                SetRect((RectTransform)choiceButtons[i].transform,
                    0f, choiceY,
                    portrait ? 840f : 720f, choiceHeight);
                SetType(choiceLabels[i], portrait ? 28 : 17, !portrait);
            }

            SetRect((RectTransform)continueButton.transform,
                0f, shortPortrait ? -610f : (portrait ? -560f : -188f),
                portrait ? 840f : 340f, shortPortrait ? 134f : (portrait ? 104f : 48f));
            SetType(continueLabel, portrait ? 30 : 17, !portrait);
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetType(Text label, int size, bool bestFit)
        {
            label.resizeTextForBestFit = bestFit;
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            RpgUiLocalization.Changed -= Refresh;
            onContinue = null;
            foreach (Button button in choiceButtons)
                if (button != null)
                    button.onClick.RemoveAllListeners();
            if (continueButton != null)
                continueButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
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
    }
}
