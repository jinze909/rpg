using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// UGUI conversation for the authored M00 meeting behind the memorial.
    /// The sequence owns branch decisions. This view only presents the current
    /// dialogue beat and forwards player choices; later scene logic owns saves.
    /// </summary>
    public sealed class M00HanQiaoMeetingView : IDisposable
    {
        private static readonly Color Ink = SoundwellUiTheme.CardInkColor;
        private static readonly Color Paper = SoundwellUiTheme.CardPaperColor;
        private static readonly Color Brass = SoundwellUiTheme.CardAccentColor;
        private static readonly Color ButtonFill = SoundwellUiTheme.CardButtonColor;

        private readonly M00HanQiaoMeetingSequence sequence;
        private readonly GameObject canvasObject;
        private readonly RectTransform authoredView;
        private readonly Font latinFont;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Button[] choices = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly Button continueButton;
        private readonly Text continueLabel;
        private Action<M00HanQiaoMeetingSequence> onFinished;
        private Action onRansomCountShown;
        private bool delivered;
        private bool disposed;
        private SoundwellDialoguePager pager;

        public M00HanQiaoMeetingBeat CurrentBeat { get; private set; }
        public Text DialogueText => dialogue;
        public Text HeadingText => heading;
        public Image StageIcon => stageIcon;
        public Button ContinueButton => continueButton;
        /// <summary>Reads Han Qiao's lines a page at a time (presentation only).</summary>
        public SoundwellDialoguePager Pager => pager;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M00HanQiaoMeetingView(Transform parent,
            M00HanQiaoMeetingSequence sequence,
            Action<M00HanQiaoMeetingSequence> onFinished, Action onRansomCountShown = null)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (sequence == null)
                throw new ArgumentNullException(nameof(sequence));
            if (!sequence.IsStarted)
                throw new InvalidOperationException("Begin Han Qiao's meeting first.");

            this.sequence = sequence;
            this.onFinished = onFinished;
            this.onRansomCountShown = onRansomCountShown;
            latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            artManifest = RpgPixelArtManifest.LoadDefault();
            canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                parent, "M00 Han Qiao meeting canvas", 122, out authoredView,
                new Color(0.03f, 0.06f, 0.07f, 0.96f), Paper);

            stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authoredView, "M00 Han Qiao stage icon",
                new Vector2(-346f, 65f), new Vector2(112f, 112f),
                ResolveStageSprite());
            heading = SoundwellUiTheme.CreateLabel(authoredView, 25,
                new Vector2(0f, 225f), new Vector2(840f, 46f), Brass);
            dialogue = SoundwellUiTheme.CreateLabel(authoredView, 19,
                new Vector2(72f, 65f), new Vector2(688f, 275f), Ink);
            dialogue.alignment = TextAnchor.MiddleLeft;
            dialogue.resizeTextMinSize = 11;

            for (int i = 0; i < choices.Length; i++)
            {
                int clicked = i;
                choices[i] = SoundwellUiTheme.CreateButton(authoredView,
                    "M00 Han Qiao choice " + i,
                    new Vector2(0f, -132f - 53f * i),
                    new Vector2(830f, 46f), 17, out choiceLabels[i],
                    ButtonFill, Ink);
                choices[i].onClick.AddListener(() => Choose(clicked));
            }

            continueButton = SoundwellUiTheme.CreateButton(authoredView,
                "M00 Han Qiao continue", new Vector2(0f, -213f),
                new Vector2(300f, 46f), 17, out continueLabel,
                ButtonFill, Ink);
            continueButton.onClick.AddListener(Continue);

            // The meeting is read a page at a time at its own size rather
            // than best-fit shrunk; the choices and Continue wait for the
            // last page. The heading names the place, not the speaker, so
            // there is no nameplate to follow.
            pager = SoundwellDialoguePager.AttachScene(dialogue, null, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            });
            pager.HoldChoices(choices);
            pager.HoldChoices(continueButton);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            SoundwellUiLocalization.Changed += Refresh;
        }

        public Button GetChoiceButton(int index)
        {
            if (index < 0 || index >= choices.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            return choices[index];
        }

        public void Refresh()
        {
            if (disposed)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (stageIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(stageIcon, ResolveStageSprite());

            bool chinese = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            CurrentBeat = M00HanQiaoMeetingDialogue.Describe(sequence, chinese);
            Font font = SoundwellUiLocalization.PresentationFont(latinFont);
            heading.font = font;
            dialogue.font = font;
            continueLabel.font = font;
            heading.text = chinese ? "石碑后的小屋" : "BEHIND THE MEMORIAL";
            dialogue.text = CurrentBeat.Text;
            continueLabel.text = chinese ? "继续" : "Continue";

            for (int i = 0; i < choices.Length; i++)
            {
                bool visible = i < CurrentBeat.Choices.Length;
                choiceLabels[i].font = font;
                choiceLabels[i].text = visible ? CurrentBeat.Choices[i] : string.Empty;
                choices[i].gameObject.SetActive(!delivered && visible);
            }
            continueButton.gameObject.SetActive(!delivered && CurrentBeat.CanContinue);
            if (pager != null)
                pager.Sync();
            Button firstVisible = CurrentBeat.CanContinue ? continueButton : null;
            if (CurrentBeat.Choices.Length != 0)
                firstVisible = choices[0];
            // Read on before choosing: the next page comes first.
            if (pager != null && pager.HasMorePages && pager.NextButton.gameObject.activeInHierarchy)
                firstVisible = pager.NextButton;
            if (!delivered)
                SoundwellInputAdapter.KeepDialogFocus(canvasObject.transform, firstVisible);
        }

        private Sprite ResolveStageSprite()
        {
            switch (sequence.Stage)
            {
                case M00HanQiaoMeetingStage.AwaitingOpeningChoice:
                    return RpgStoryArtResolver.ResolveM02OfficialSeal(artManifest);
                case M00HanQiaoMeetingStage.RansomCount:
                    return RpgStoryArtResolver.ResolveM02LedgerSprite(artManifest);
                case M00HanQiaoMeetingStage.AwaitingNextStepChoice:
                    return RpgStoryArtResolver.ResolveM02EvidenceSprite(
                        M02BridgeEvidence.WarReportDraft, artManifest);
                case M00HanQiaoMeetingStage.Closing:
                    return RpgStoryArtResolver.ResolveM02LedgerSprite(artManifest);
                default:
                    return null;
            }
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed)
                return;
            // Scene unload can destroy this canvas before the host disposes
            // its meeting view. Unsubscribe locale updates on that path.
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            SoundwellUiTheme.ApplyViewportAspectScale(authoredView, aspect);
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            SoundwellUiLocalization.Changed -= Refresh;
            onFinished = null;
            onRansomCountShown = null;
            foreach (Button button in choices)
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
            if (CurrentBeat == null ||
                index < 0 || index >= CurrentBeat.Choices.Length)
                return;
            switch (sequence.Stage)
            {
                case M00HanQiaoMeetingStage.AwaitingOpeningChoice:
                    sequence.ChooseOpening((M00HanQiaoOpeningChoice)index);
                    break;
                case M00HanQiaoMeetingStage.AwaitingNextStepChoice:
                    sequence.ChooseNextStep((M00HanQiaoNextStepChoice)index);
                    break;
                default:
                    return;
            }
            Refresh();
            if (sequence.Stage == M00HanQiaoMeetingStage.RansomCount)
            {
                Action shown = onRansomCountShown;
                onRansomCountShown = null;
                shown?.Invoke();
            }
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
            if (CurrentBeat == null || !CurrentBeat.CanContinue)
                return;
            if (sequence.Stage != M00HanQiaoMeetingStage.Closing)
            {
                sequence.Continue();
                Refresh();
                return;
            }

            delivered = true;
            Refresh();
            try
            {
                if (onFinished != null)
                {
                    sequence.Continue(onFinished);
                    onFinished = null;
                }
                else
                {
                    sequence.Continue();
                }
                Refresh();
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
            if (canvasObject == null || authoredView == null || heading == null ||
                dialogue == null || continueButton == null || continueLabel == null)
                return true;
            for (int i = 0; i < choices.Length; i++)
            {
                if (choices[i] == null || choiceLabels[i] == null)
                    return true;
            }
            return false;
        }
    }
}
