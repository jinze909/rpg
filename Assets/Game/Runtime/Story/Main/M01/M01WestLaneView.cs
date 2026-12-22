using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum M01WestLaneStage
    {
        AtDoor,
        AtIronBox,
        ChoosingPension,
        Concluded
    }

    /// <summary>
    /// Scene-owned UGUI presentation for M01's West Lane door and iron box.
    /// M00 facts control Xiaodou's greeting; the scene host persists the
    /// selected pension path through Makinom. The view never approves a
    /// missing-return application or overwrites the M00 roll-call answer.
    /// </summary>
    public sealed class M01WestLaneView : IDisposable
    {
        private static readonly Color Ink = RpgUiTheme.CardInkColor;
        private static readonly Color Paper = RpgUiTheme.CardPaperColor;
        private static readonly Color Brass = RpgUiTheme.CardAccentColor;

        private readonly M00RollCallOutcome identity;
        private readonly bool xiaodouPrompted;
        private readonly GameObject canvasObject;
        private readonly RectTransform backdrop;
        private readonly RectTransform authoredView;
        private readonly RectTransform paper;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image dialogueBox;
        private readonly Image nameplate;
        private readonly Image stageIcon;
        // On location only: the dark frame behind the portrait, shown only
        // while the portrait itself has a sprite.
        private readonly Image portraitFrame;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Button progressButton;
        private readonly Text progressLabel;
        private readonly Button[] choices = new Button[4];
        private readonly Text[] choiceLabels = new Text[4];
        private readonly Image choicePanel;
        private Action<M01PensionChoice> onChosen;
        private const int OnLocationBodySize = 18;
        private const int OnLocationPortraitBodySize = 24;
        private const float NarrowPortraitAspect = 0.60f;
        private const float ShortPortraitMinAspect = 0.50f;
        private const float PhonePrimaryControlHeight = 136f;
        private const float WideChoiceFirstY = -72f;
        private const float WideChoiceRowStep = 52f;
        private const float WideChoiceHeight = 44f;
        private int onLocationBodySize = OnLocationBodySize;
        private bool onLocationShortPortraitLayout;
        private bool delivered;
        private bool disposed;
        private bool? portraitLayout;
        private bool shortPortraitLayout;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        public M01WestLaneStage Stage { get; private set; }
        public M01PensionChoice? Decision { get; private set; }
        public Text DialogueText => dialogue;
        public Text HeadingText => heading;
        public Image StageIcon => stageIcon;
        public Button ProgressButton => progressButton;
        public RectTransform AuthoredPanel => authoredView;
        public bool IsDisposed => disposed || CanvasDestroyed();
        /// <summary>True when the scene plays over the live town instead of a paper card.</summary>
        private RpgDialoguePager pager;

        /// <summary>On location: reads the scene a page at a time (null on the card).</summary>
        public RpgDialoguePager Pager => pager;
        public bool OnLocation { get; }

        public M01WestLaneView(
            Transform parent, M00RollCallOutcome identity, bool xiaodouPrompted,
            Action<M01PensionChoice> onChosen, bool onLocation = false)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (onChosen == null)
                throw new ArgumentNullException(nameof(onChosen));

            // Reject corrupted identity values instead of fabricating a
            // response from the crowd or silently recording a pension choice.
            M01HomecomingResponse.AnsweredAtMemorial(identity);
            this.identity = identity;
            this.xiaodouPrompted = xiaodouPrompted;
            this.onChosen = onChosen;
            Stage = M01WestLaneStage.AtDoor;
            artManifest = RpgPixelArtManifest.LoadDefault();

            OnLocation = onLocation;
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M01 West Lane canvas", 121, out authoredView,
                paperColor: Paper);
            backdrop = canvasObject.transform.Find(
                "M01 West Lane canvas backdrop") as RectTransform;
            paper = authoredView.Find(
                "M01 West Lane canvas paper") as RectTransform;
            if (onLocation)
            {
                // The town stays on screen: no paper, a dialogue box along the
                // bottom and a choice column on the right, clear of the player.
                RpgUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
                dialogueBox = RpgUiTheme.CreateBorderedPanel(authoredView, "M01 West Lane dialogue box",
                    RpgUiTheme.DialogueBoxPosition, RpgUiTheme.DialogueBoxSize);
                portraitFrame = RpgUiTheme.CreateBorderedPanel(authoredView, "M01 West Lane portrait frame",
                    RpgUiTheme.DialoguePortraitPosition,
                    RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    RpgUiTheme.DialoguePortraitColor);
                nameplate = RpgUiTheme.CreateBorderedPanel(authoredView, "M01 West Lane nameplate",
                    RpgUiTheme.NameplatePosition, RpgUiTheme.NameplateSize);
                choicePanel = RpgUiTheme.CreateBorderedPanel(authoredView,
                    "M01 West Lane choice panel",
                    RpgUiTheme.ChoiceColumnPosition(choices.Length),
                    RpgUiTheme.ChoiceColumnSize(choices.Length));
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M01 West Lane stage icon",
                    RpgUiTheme.DialoguePortraitPosition, RpgUiTheme.DialoguePortraitSize,
                    ResolveStageSprite());
                heading = RpgUiTheme.CreateLabel(authoredView, 17,
                    RpgUiTheme.NameplatePosition,
                    RpgUiTheme.NameplateSize - new Vector2(16f, 2f),
                    RpgUiTheme.NameplateTextColor);
                heading.alignment = TextAnchor.MiddleLeft;
                dialogue = RpgUiTheme.CreateLabel(authoredView, OnLocationBodySize,
                    RpgUiTheme.DialogueTextPosition, RpgUiTheme.DialogueTextSize,
                    RpgUiTheme.DefaultPaperColor);
                dialogue.alignment = TextAnchor.UpperLeft;
            }
            else
            {
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M01 West Lane stage icon",
                    new Vector2(-346f, 69f), new Vector2(112f, 112f),
                    ResolveStageSprite());
                heading = RpgUiTheme.CreateLabel(authoredView, 24,
                    new Vector2(0f, 216f), new Vector2(845f, 43f), Brass);
                dialogue = RpgUiTheme.CreateLabel(authoredView, 19,
                    new Vector2(72f, 69f), new Vector2(688f, 232f), Ink);
                dialogue.alignment = TextAnchor.MiddleLeft;
            }

            for (int i = 0; i < choices.Length; i++)
            {
                int selected = i;
                choices[i] = onLocation
                    ? RpgUiTheme.CreateButton(authoredView,
                        "M01 pension choice " + i,
                        RpgUiTheme.ChoicePosition(i, choices.Length),
                        RpgUiTheme.ChoiceSize, 16, out choiceLabels[i])
                    : RpgUiTheme.CreateButton(authoredView,
                        "M01 pension choice " + i,
                        new Vector2(0f, WideChoiceFirstY - WideChoiceRowStep * i),
                        new Vector2(830f, WideChoiceHeight), 17, out choiceLabels[i]);
                choices[i].onClick.AddListener(() => Choose((M01PensionChoice)selected));
            }

            progressButton = onLocation
                ? RpgUiTheme.CreateButton(authoredView,
                    "M01 West Lane continue", RpgUiTheme.DialogueAdvancePosition,
                    RpgUiTheme.DialogueAdvanceSize, 16, out progressLabel)
                : RpgUiTheme.CreateButton(authoredView,
                    "M01 West Lane continue", new Vector2(0f, -199f),
                    new Vector2(360f, 50f), 17, out progressLabel);
            progressButton.onClick.AddListener(Advance);

            LayoutForViewportAspect((float)Mathf.Max(Screen.width, 1) /
                Mathf.Max(Screen.height, 1));
            // On location the scene is read a page at a time at full size,
            // the nameplate following whoever speaks (RpgDialoguePager).
            if (OnLocation)
            {
                pager = RpgDialoguePager.AttachScene(dialogue, heading, stageIcon, OnPagerPageTurned, "Xiaodou", "小豆", "Aunt Jiang", "姜婶", "蒋婶", "You", "你");
                // Each spoken line gets its own page so the nameplate and
                // portrait follow whoever is talking.
                pager.SpeakerPages = true;
                bool portrait = onLocationBodySize == OnLocationPortraitBodySize;
                pager.ReserveNextControlFooter = portrait && !onLocationShortPortraitLayout;
                ApplyOnLocationNextControlLayout(portrait, onLocationShortPortraitLayout);
                pager.HoldChoices(choices);
                pager.HoldChoices(progressButton);
            }
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        private void OnPagerPageTurned()
        {
            if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
            {
                if (pager != null && !pager.IsReading)
                    completedPassageKey = CurrentPassageKey();
                Refresh();
            }
        }

        public Button GetChoiceButton(int index)
        {
            if (index < 0 || index >= choices.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            return choices[index];
        }

        internal void RestoreLostWorldBackdrop()
        {
            if (!IsDisposed && OnLocation)
                RpgUiTheme.RestoreDarkBackdrop(canvasObject);
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed)
                return;
            // West Lane can be unloaded before the host releases this view.
            // Do not resize a destroyed Unity canvas; detach locale events.
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(authoredView, aspect);
            bool portrait = aspect <= NarrowPortraitAspect;
            bool shortPortrait = portrait && aspect >= ShortPortraitMinAspect;
            if (OnLocation)
            {
                int bodySize = portrait ? OnLocationPortraitBodySize : OnLocationBodySize;
                if (bodySize == onLocationBodySize && shortPortrait == onLocationShortPortraitLayout)
                    return;

                string passageKey = CurrentPassageKey();
                bool wasFinishedBeforeLayout = pager != null &&
                    string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal) &&
                    (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                     (!pager.IsReading && pager.PageIndex > 0));
                onLocationBodySize = bodySize;
                onLocationShortPortraitLayout = shortPortrait;
                ApplyOnLocationGeometry(shortPortrait, bodySize);
                ApplyOnLocationNextControlLayout(portrait, shortPortrait);
                if (pager != null)
                {
                    // In tall portrait the larger type must never run under the Next
                    // control; in short portrait Next hangs cleanly below dialogue.
                    pager.ReserveNextControlFooter = portrait && !shortPortrait;
                    Refresh(wasFinishedBeforeLayout);
                }
                return;
            }

            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, shortPortrait ? 1660f : portrait ? 1840f : 530f);
            authoredView.sizeDelta = new Vector2(960f, shortPortrait ? 1620f : portrait ? 1800f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, shortPortrait ? 1580f : portrait ? 1760f : 515f);

            if (stageIcon != null)
                SetRect(stageIcon.rectTransform,
                    portrait ? -344f : -346f, shortPortrait ? 706f : portrait ? 770f : 69f,
                    shortPortrait ? 112f : portrait ? 120f : 112f,
                    shortPortrait ? 112f : portrait ? 120f : 112f);

            SetRect(heading.rectTransform,
                portrait ? 72f : 0f, shortPortrait ? 706f : portrait ? 770f : 216f,
                portrait ? 680f : 845f, portrait ? 100f : 43f);
            SetType(heading, shortPortrait ? 30 : portrait ? 32 : 24, !portrait);

            LayoutCardDialogueAndProgress(portrait, shortPortrait);
            dialogue.alignment = portrait ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            SetType(dialogue, portrait ? 26 : 19, shortPortrait || !portrait);
            dialogue.resizeTextMinSize = shortPortrait ? 24 : 10;

            // The last wide choice must sit inside the paper, rather than hiding its bottom frame.
            for (int i = 0; i < choices.Length; i++)
            {
                float y = shortPortrait
                    ? -252f - 148f * i
                    : portrait ? -270f - 124f * i : WideChoiceFirstY - WideChoiceRowStep * i;
                float h = shortPortrait ? PhonePrimaryControlHeight : portrait ? 104f : WideChoiceHeight;
                SetRect((RectTransform)choices[i].transform,
                    0f, y, portrait ? 840f : 830f, h);
                SetType(choiceLabels[i], shortPortrait ? 27 : portrait ? 28 : 17, shortPortrait || !portrait);
                choiceLabels[i].resizeTextMinSize = shortPortrait ? 24 : 10;
            }

            SetType(progressLabel, portrait ? 30 : 17, shortPortrait || !portrait);
            progressLabel.resizeTextMinSize = shortPortrait ? 24 : 10;
        }

        private void LayoutCardDialogueAndProgress(bool portrait, bool shortPortrait)
        {
            // Keep the two opening actions near the prose. Extend the reading area
            // at the iron box, with the next action below the previous hit zone.
            float bodyHeight = 232f;
            float bodyY = 69f;
            float progressY = -199f;
            if (shortPortrait)
            {
                bodyHeight = Stage == M01WestLaneStage.AtDoor ? 380f
                    : Stage == M01WestLaneStage.AtIronBox ? 520f
                    : Stage == M01WestLaneStage.ChoosingPension ? 800f : 860f;
                bodyY = 634f - bodyHeight / 2f;
                progressY = Stage == M01WestLaneStage.AtDoor ? 148f
                    : Stage == M01WestLaneStage.AtIronBox ? 16f : -660f;
            }
            else if (portrait)
            {
                bodyHeight = Stage == M01WestLaneStage.AtDoor ? 370f
                    : Stage == M01WestLaneStage.AtIronBox ? 470f : 860f;
                bodyY = 690f - bodyHeight / 2f;
                progressY = Stage == M01WestLaneStage.AtDoor ? 240f
                    : Stage == M01WestLaneStage.AtIronBox ? 118f : -642f;
            }
            SetRect(dialogue.rectTransform, portrait ? 0f : 72f, bodyY,
                portrait ? 840f : 688f, bodyHeight);
            SetRect((RectTransform)progressButton.transform, 0f, progressY,
                portrait ? 840f : 360f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 104f : 50f);
        }

        private void ApplyOnLocationGeometry(bool shortPortrait, int bodySize)
        {
            if (shortPortrait)
            {
                // Short 16:9 phones (320x568) expand the on-location dialogue
                // box and 4-row pension choice panel so every tap target clears
                // 44 px while keeping the upper West Lane scene unobstructed.
                SetBorderedPanelRect(dialogueBox, 0f, -560f, 900f, 540f);
                SetBorderedPanelRect(portraitFrame, -382f, -388f, 102f, 102f);
                if (stageIcon != null)
                    SetRect(stageIcon.rectTransform, -382f, -388f, 96f, 96f);
                SetBorderedPanelRect(nameplate, -140f, -288f, 600f, 48f);
                SetRect(heading.rectTransform, -140f, -288f, 584f, 44f);
                heading.fontSize = heading.resizeTextMaxSize = OnLocationPortraitBodySize;

                SetRect(dialogue.rectTransform, 56f, -472f, 740f, 300f);
                dialogue.fontSize = dialogue.resizeTextMaxSize = bodySize;

                SetBorderedPanelRect(choicePanel, 0f, 71f, 872f, 614f);
                for (int i = 0; i < choices.Length; i++)
                {
                    SetRect((RectTransform)choices[i].transform, 0f, 296f - i * 150f,
                        840f, PhonePrimaryControlHeight);
                    SetType(choiceLabels[i], 27, true);
                    choiceLabels[i].resizeTextMinSize = 24;
                }
                SetRect((RectTransform)progressButton.transform, 0f, -736f,
                    840f, PhonePrimaryControlHeight);
                SetType(progressLabel, 28, true);
                progressLabel.resizeTextMinSize = 24;
                return;
            }

            SetBorderedPanelRect(dialogueBox, RpgUiTheme.DialogueBoxPosition.x,
                RpgUiTheme.DialogueBoxPosition.y, RpgUiTheme.DialogueBoxSize.x,
                RpgUiTheme.DialogueBoxSize.y);
            Vector2 portraitFrameSize = RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f);
            SetBorderedPanelRect(portraitFrame, RpgUiTheme.DialoguePortraitPosition.x,
                RpgUiTheme.DialoguePortraitPosition.y, portraitFrameSize.x, portraitFrameSize.y);
            if (stageIcon != null)
                SetRect(stageIcon.rectTransform, RpgUiTheme.DialoguePortraitPosition.x,
                    RpgUiTheme.DialoguePortraitPosition.y, RpgUiTheme.DialoguePortraitSize.x,
                    RpgUiTheme.DialoguePortraitSize.y);
            SetBorderedPanelRect(nameplate, RpgUiTheme.NameplatePosition.x,
                RpgUiTheme.NameplatePosition.y, RpgUiTheme.NameplateSize.x,
                RpgUiTheme.NameplateSize.y);
            Vector2 headingSize = RpgUiTheme.NameplateSize - new Vector2(16f, 2f);
            SetRect(heading.rectTransform, RpgUiTheme.NameplatePosition.x,
                RpgUiTheme.NameplatePosition.y, headingSize.x, headingSize.y);
            heading.fontSize = heading.resizeTextMaxSize = 17;

            SetRect(dialogue.rectTransform, RpgUiTheme.DialogueTextPosition.x,
                RpgUiTheme.DialogueTextPosition.y, RpgUiTheme.DialogueTextSize.x,
                RpgUiTheme.DialogueTextSize.y);
            dialogue.fontSize = dialogue.resizeTextMaxSize = bodySize;

            Vector2 choicePos = RpgUiTheme.ChoiceColumnPosition(choices.Length);
            Vector2 choiceSize = RpgUiTheme.ChoiceColumnSize(choices.Length);
            SetBorderedPanelRect(choicePanel, choicePos.x, choicePos.y, choiceSize.x, choiceSize.y);
            for (int i = 0; i < choices.Length; i++)
            {
                Vector2 pos = RpgUiTheme.ChoicePosition(i, choices.Length);
                SetRect((RectTransform)choices[i].transform, pos.x, pos.y,
                    RpgUiTheme.ChoiceSize.x, RpgUiTheme.ChoiceSize.y);
                SetType(choiceLabels[i], 16, true);
                choiceLabels[i].resizeTextMinSize = 10;
            }
            SetRect((RectTransform)progressButton.transform, RpgUiTheme.DialogueAdvancePosition.x,
                RpgUiTheme.DialogueAdvancePosition.y, RpgUiTheme.DialogueAdvanceSize.x,
                RpgUiTheme.DialogueAdvanceSize.y);
            SetType(progressLabel, 16, true);
            progressLabel.resizeTextMinSize = 10;
        }

        private static void SetBorderedPanelRect(Image border, float x, float y, float w, float h)
        {
            if (border == null)
                return;
            float pad = 2f * RpgUiTheme.DialogueBorderWidth;
            border.rectTransform.anchoredPosition = new Vector2(x, y);
            border.rectTransform.sizeDelta = new Vector2(w + pad, h + pad);
            if (border.transform.childCount > 0 &&
                border.transform.GetChild(0) is RectTransform fill)
            {
                fill.anchoredPosition = Vector2.zero;
                fill.sizeDelta = new Vector2(w, h);
            }
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private void ApplyOnLocationNextControlLayout(bool portrait, bool shortPortrait)
        {
            if (pager == null || pager.NextButton == null)
                return;
            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = shortPortrait
                ? new Vector2(1f, 1f)
                : portrait ? new Vector2(0.75f, 0.65f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(124f, 36f) : new Vector2(64f, 26f);
            var nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            if (nextLabel != null)
            {
                SetType(nextLabel, shortPortrait ? 28 : portrait ? OnLocationPortraitBodySize : 14, !portrait);
                nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
                nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            }
        }

        private static void SetType(Text label, int size, bool bestFit)
        {
            label.resizeTextForBestFit = bestFit;
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        private string CurrentPassageKey() =>
            $"{Stage}:{Decision}:{delivered}";

        public void Refresh() => Refresh(preserveFinishedPager: false);

        private void Refresh(bool preserveFinishedPager)
        {
            if (disposed || restoringFinishedPager)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (stageIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(stageIcon, ResolveStageSprite());
            if (portraitFrame != null)
                portraitFrame.gameObject.SetActive(stageIcon != null && stageIcon.gameObject.activeSelf);

            if (!OnLocation && portraitLayout == true)
                LayoutCardDialogueAndProgress(portrait: true, shortPortrait: shortPortraitLayout);
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = font;
            dialogue.font = font;
            progressLabel.font = font;
            heading.text = RpgUiLocalization.Get("m01.west_lane.heading");

            foreach (Button choice in choices)
                choice.gameObject.SetActive(Stage == M01WestLaneStage.ChoosingPension);
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            progressButton.gameObject.SetActive(!delivered &&
                Stage != M01WestLaneStage.ChoosingPension);
            switch (Stage)
            {
                case M01WestLaneStage.AtDoor:
                    dialogue.text = RpgUiLocalization.Get("m01.west_lane.at_door");
                    progressLabel.text = RpgUiLocalization.Get("m01.west_lane.action.knock");
                    break;
                case M01WestLaneStage.AtIronBox:
                    dialogue.text = string.Format(RpgUiLocalization.Get("m01.west_lane.iron_box"),
                        M01HomecomingResponse.XiaodouGreeting(identity, xiaodouPrompted, chinese));
                    progressLabel.text = RpgUiLocalization.Get("m01.west_lane.action.open_box");
                    break;
                case M01WestLaneStage.ChoosingPension:
                    dialogue.text = RpgUiLocalization.Get("m01.west_lane.pension");
                    choiceLabels[0].text = RpgUiLocalization.Get("m01.west_lane.choice.register");
                    choiceLabels[1].text = RpgUiLocalization.Get("m01.west_lane.choice.keep_unregistered");
                    choiceLabels[2].text = RpgUiLocalization.Get("m01.west_lane.choice.missing_return");
                    choiceLabels[3].text = RpgUiLocalization.Get("m01.west_lane.choice.leave");
                    break;
                case M01WestLaneStage.Concluded:
                    dialogue.text = DecisionSummary();
                    progressLabel.text = RpgUiLocalization.Get("m01.west_lane.action.warehouse");
                    break;
                default:
                    throw new InvalidOperationException("Unknown West Lane scene stage.");
            }
            if (pager != null)
            {
                string passageKey = CurrentPassageKey();
                bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
                if (!samePassage)
                    completedPassageKey = null;
                bool finishedCurrentPassage =
                    samePassage &&
                    (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                     (!pager.IsReading && pager.PageIndex > 0));
                if (finishedCurrentPassage)
                    completedPassageKey = passageKey;
                bool restoreFinishedPager =
                    samePassage &&
                    (preserveFinishedPager || finishedCurrentPassage);
                pager.Sync();
                if (restoreFinishedPager && pager.IsReading)
                {
                    restoringFinishedPager = true;
                    try
                    {
                        pager.FinishAll();
                        pager.RevealPage();
                    }
                    finally
                    {
                        restoringFinishedPager = false;
                    }
                }
                lastPagerPassageKey = passageKey;
            }
            if (choicePanel != null)
            {
                // Choices are separate siblings. Hiding their controls alone
                // used to leave a blank opaque plate over West Lane while pages remain.
                choicePanel.gameObject.SetActive(Stage == M01WestLaneStage.ChoosingPension &&
                    (pager == null || !pager.HasMorePages));
            }
            if (!delivered)
            {
                Button target = Stage == M01WestLaneStage.ChoosingPension ? choices[0] : progressButton;
                if (pager != null && pager.IsReading && pager.NextButton != null &&
                    pager.NextButton.gameObject.activeInHierarchy)
                    target = pager.NextButton;
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, target);
            }
        }

        private Sprite ResolveStageSprite()
        {
            if (delivered)
                return null;
            switch (Stage)
            {
                case M01WestLaneStage.AtDoor:
                    return RpgStoryArtResolver.ResolveM04LanternSprite(true, artManifest);
                case M01WestLaneStage.AtIronBox:
                    return RpgStoryArtResolver.ResolveM07CargoCrateSprite(false, artManifest);
                case M01WestLaneStage.ChoosingPension:
                    return RpgStoryArtResolver.ResolveM07CargoCrateSprite(true, artManifest);
                case M01WestLaneStage.Concluded:
                    if (!Decision.HasValue)
                        return null;
                    switch (Decision.Value)
                    {
                        case M01PensionChoice.RegisterLivingIdentity:
                            return RpgStoryArtResolver.ResolveM02DocumentSprite(false, artManifest);
                        case M01PensionChoice.KeepIdentityUnregistered:
                            return RpgStoryArtResolver.ResolveM02DocumentSprite(true, artManifest);
                        case M01PensionChoice.RequestMissingReturnReview:
                            return RpgStoryArtResolver.ResolveM07PassSprite(false, artManifest);
                        case M01PensionChoice.LeaveWithoutDecision:
                            return RpgStoryArtResolver.ResolveM07CargoCrateSprite(false, artManifest);
                        default:
                            return null;
                    }
                default:
                    return null;
            }
        }

        private string DecisionSummary()
        {
            if (!Decision.HasValue)
                throw new InvalidOperationException("The conclusion requires a pension choice.");
            switch (Decision.Value)
            {
                case M01PensionChoice.RegisterLivingIdentity:
                    return RpgUiLocalization.Get("m01.west_lane.outcome.register");
                case M01PensionChoice.KeepIdentityUnregistered:
                    string warning = M01HomecomingResponse.ConcealmentHasPublicWitnesses(identity, Decision.Value)
                        ? RpgUiLocalization.Get("m01.west_lane.outcome.public_witness_warning")
                        : string.Empty;
                    return RpgUiLocalization.Get("m01.west_lane.outcome.keep_unregistered")
                        + (warning.Length == 0 ? string.Empty : "\n" + warning);
                case M01PensionChoice.RequestMissingReturnReview:
                    return RpgUiLocalization.Get("m01.west_lane.outcome.missing_return");
                case M01PensionChoice.LeaveWithoutDecision:
                    return RpgUiLocalization.Get("m01.west_lane.outcome.leave");
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        private void Choose(M01PensionChoice choice)
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (Stage != M01WestLaneStage.ChoosingPension)
                return;
            M01HomecomingResponse.PensionPathFor(choice);
            Decision = choice;
            Stage = M01WestLaneStage.Concluded;
            Refresh();
        }

        private void Advance()
        {
            if (disposed)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            switch (Stage)
            {
                case M01WestLaneStage.AtDoor:
                    Stage = M01WestLaneStage.AtIronBox;
                    Refresh();
                    break;
                case M01WestLaneStage.AtIronBox:
                    Stage = M01WestLaneStage.ChoosingPension;
                    Refresh();
                    break;
                case M01WestLaneStage.Concluded:
                    if (delivered || !Decision.HasValue)
                        return;
                    // A failed Makinom handoff must not permanently strand the
                    // chosen pension path. Lock UGUI while the host writes so
                    // a reentrant pad submit cannot dispatch it twice.
                    delivered = true;
                    Refresh();
                    try
                    {
                        onChosen?.Invoke(Decision.Value);
                        onChosen = null;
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
                    break;
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            RpgUiLocalization.Changed -= Refresh;
            onChosen = null;
            foreach (Button button in choices)
                if (button != null)
                    button.onClick.RemoveAllListeners();
            if (progressButton != null)
                progressButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || authoredView == null || heading == null ||
                dialogue == null || progressButton == null || progressLabel == null)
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
