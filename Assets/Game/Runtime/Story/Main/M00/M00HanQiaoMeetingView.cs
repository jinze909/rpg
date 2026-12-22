using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// UGUI conversation for the authored M00 meeting behind the memorial.
    /// The sequence owns branch decisions. This view only presents the current
    /// dialogue beat and forwards player choices; later scene logic owns saves.
    /// </summary>
    public sealed class M00HanQiaoMeetingView : IDisposable
    {
        private static readonly Color Ink = RpgUiTheme.CardInkColor;
        private static readonly Color Paper = RpgUiTheme.CardPaperColor;
        private static readonly Color Brass = RpgUiTheme.CardAccentColor;
        private static readonly Color ButtonFill = RpgUiTheme.CardButtonColor;

        private readonly M00HanQiaoMeetingSequence sequence;
        private readonly GameObject canvasObject;
        private readonly RectTransform backdrop;
        private readonly RectTransform authoredView;
        private readonly RectTransform paper;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Button[] choices = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly Button continueButton;
        private readonly Text continueLabel;
        private readonly Text nextLabel;
        private Action<M00HanQiaoMeetingSequence> onFinished;
        private Action onRansomCountShown;
        private bool delivered;
        private bool disposed;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private string lastRenderedPassageKey;
        private bool restoringFinishedPager;
        // Expand draws the 960-wide reference canvas at one third scale on a 320px phone.
        private const float PhonePrimaryControlHeight = 136f;
        private RpgDialoguePager pager;

        public M00HanQiaoMeetingBeat CurrentBeat { get; private set; }
        public Text DialogueText => dialogue;
        public Text HeadingText => heading;
        public Image StageIcon => stageIcon;
        public Button ContinueButton => continueButton;
        public RectTransform AuthoredPanel => authoredView;
        /// <summary>Reads Han Qiao's lines a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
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
            artManifest = RpgPixelArtManifest.LoadDefault();
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M00 Han Qiao meeting canvas", 122, out authoredView,
                new Color(0.03f, 0.06f, 0.07f, 0.96f), Paper);
            backdrop = canvasObject.transform.Find(
                "M00 Han Qiao meeting canvas backdrop") as RectTransform;
            paper = authoredView.Find(
                "M00 Han Qiao meeting canvas paper") as RectTransform;

            stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authoredView, "M00 Han Qiao stage icon",
                new Vector2(-346f, 65f), new Vector2(112f, 112f),
                ResolveStageSprite());
            heading = RpgUiTheme.CreateLabel(authoredView, 25,
                new Vector2(0f, 225f), new Vector2(840f, 46f), Brass);
            dialogue = RpgUiTheme.CreateLabel(authoredView, 19,
                new Vector2(72f, 65f), new Vector2(688f, 275f), Ink);
            dialogue.alignment = TextAnchor.MiddleLeft;
            dialogue.resizeTextMinSize = 11;

            for (int i = 0; i < choices.Length; i++)
            {
                int clicked = i;
                choices[i] = RpgUiTheme.CreateButton(authoredView,
                    "M00 Han Qiao choice " + i,
                    Vector2.zero,
                    new Vector2(830f, 46f), 17, out choiceLabels[i],
                    ButtonFill, Ink);
                choices[i].onClick.AddListener(() => Choose(clicked));
            }

            continueButton = RpgUiTheme.CreateButton(authoredView,
                "M00 Han Qiao continue", new Vector2(0f, -213f),
                new Vector2(300f, 46f), 17, out continueLabel,
                ButtonFill, Ink);
            continueButton.onClick.AddListener(Continue);

            // The meeting is read a page at a time at its own size rather
            // than best-fit shrunk; the choices and Continue wait for the
            // last page. The heading names the place, not the speaker, so
            // there is no nameplate to follow.
            pager = RpgDialoguePager.AttachScene(dialogue, null, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            });
            pager.HoldChoices(choices);
            pager.HoldChoices(continueButton);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>()
                : null;

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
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
            string passageKey = CurrentPassageKey();
            bool keepFinished = lastRenderedPassageKey == passageKey && pager != null && !pager.IsReading;
            if (stageIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(stageIcon, ResolveStageSprite());

            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            CurrentBeat = M00HanQiaoMeetingDialogue.Describe(sequence, chinese);
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = font;
            dialogue.font = font;
            continueLabel.font = font;
            heading.text = RpgUiLocalization.Get("m00.meeting.heading");
            dialogue.text = CurrentBeat.Text;
            continueLabel.text = RpgUiLocalization.Get("m00.meeting.continue");

            for (int i = 0; i < choices.Length; i++)
            {
                bool visible = i < CurrentBeat.Choices.Length;
                choiceLabels[i].font = font;
                choiceLabels[i].text = visible ? CurrentBeat.Choices[i] : string.Empty;
                choices[i].gameObject.SetActive(!delivered && visible);
            }
            continueButton.gameObject.SetActive(!delivered && CurrentBeat.CanContinue);
            lastRenderedPassageKey = passageKey;
            if (pager != null)
            {
                pager.Sync();
                if (keepFinished)
                    RestoreFinishedPager();
            }
            Button firstVisible = CurrentBeat.CanContinue ? continueButton : null;
            if (CurrentBeat.Choices.Length != 0)
                firstVisible = choices[0];
            // Read on before choosing: the next page comes first.
            if (pager != null && pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                firstVisible = pager.NextButton;
            if (!delivered)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, firstVisible);
        }

        // FinishAll raises PageTurned synchronously. A layout/localization
        // restore must not re-enter Refresh through our own page callback.
        private void RestoreFinishedPager()
        {
            restoringFinishedPager = true;
            try
            {
                if (pager.IsReading)
                    pager.FinishAll();
                pager.RevealPage();
            }
            finally
            {
                restoringFinishedPager = false;
            }
        }

        private string CurrentPassageKey() =>
            $"{(int)sequence.Stage}:{(sequence.OpeningChoice.HasValue ? (int)sequence.OpeningChoice.Value : -1)}:" +
            $"{(sequence.NextStepChoice.HasValue ? (int)sequence.NextStepChoice.Value : -1)}:{(delivered ? 1 : 0)}";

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
            RpgUiTheme.ApplyViewportAspectScale(authoredView, aspect);

            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool keepFinished = lastRenderedPassageKey != null && pager != null && !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, shortPortrait ? 1620f : portrait ? 1580f : 530f);
            authoredView.sizeDelta = new Vector2(960f, shortPortrait ? 1600f : portrait ? 1540f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, shortPortrait ? 1560f : portrait ? 1500f : 515f);

            if (stageIcon != null)
                SetRect(stageIcon.rectTransform,
                    portrait ? -346f : -346f, shortPortrait ? 680f : portrait ? 650f : 65f,
                    112f, 112f);

            SetRect(heading.rectTransform,
                portrait ? 74f : 0f, shortPortrait ? 680f : portrait ? 650f : 225f,
                portrait ? 692f : 840f, portrait ? 92f : 46f);
            SetType(heading, portrait ? 34 : 25, !portrait);

            SetRect(dialogue.rectTransform,
                portrait ? 0f : 72f, shortPortrait ? 320f : portrait ? 280f : 65f,
                portrait ? 840f : 688f, portrait ? 560f : 275f);
            dialogue.alignment = portrait ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            SetType(dialogue, portrait ? 30 : 19, !portrait);

            float choiceHeight = shortPortrait ? PhonePrimaryControlHeight : portrait ? 100f : 46f;
            float step = choiceHeight + (portrait ? 20f : 7f);
            float firstChoice = shortPortrait ? -100f : portrait ? -190f :
                RpgUiTheme.CardFooterY(paper, choiceHeight) + (choices.Length - 1) * step;
            for (int i = 0; i < choices.Length; i++)
            {
                SetRect((RectTransform)choices[i].transform,
                    0f, firstChoice - step * i,
                    portrait ? 840f : 830f, choiceHeight);
                SetType(choiceLabels[i], portrait ? 34 : 17, !portrait);
            }

            SetRect((RectTransform)continueButton.transform,
                0f, shortPortrait ? -610f : portrait ? -560f : -213f,
                portrait ? 840f : 300f, portrait ? PhonePrimaryControlHeight : 46f);
            SetType(continueLabel, portrait ? 30 : 17, !portrait);

            if (pager != null && pager.NextButton != null)
            {
                var nextRect = (RectTransform)pager.NextButton.transform;
                nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
                nextRect.sizeDelta = portrait
                    ? new Vector2(200f, PhonePrimaryControlHeight)
                    : new Vector2(64f, 26f);
                // The larger control straddles the original text box edge; keep ink out of its target.
                pager.ReserveNextControlFooter = portrait;
                if (nextLabel != null)
                    SetType(nextLabel, portrait ? 30 : 14, !portrait);
                pager.Sync();
                if (keepFinished)
                    RestoreFinishedPager();
            }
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
            onFinished = null;
            onRansomCountShown = null;
            foreach (Button button in choices)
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
