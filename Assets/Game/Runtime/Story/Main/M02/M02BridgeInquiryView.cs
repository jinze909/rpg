using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-owned UGUI for M02's optional investigation. It only reports
    /// observed clues; the host may persist each new discovery immediately.
    ///
    /// With onLocation the inquiry plays over the live town (no paper card,
    /// a dark dialogue box along the bottom and the clues in a column on the
    /// right). On location the host may send the player from the ferry
    /// warehouse to the harbor archive on foot (ArchiveWalk /
    /// ArriveAtArchive); the inquiry state is exactly the one the continue
    /// button produces on the card.
    /// </summary>
    public sealed class M02BridgeInquiryView : IDisposable
    {
        private static readonly Color Ink = RpgUiTheme.CardInkColor;
        private static readonly Color ButtonFill = RpgUiTheme.CardButtonColor;
        private static readonly M02BridgeEvidence[] WarehouseClues =
        {
            M02BridgeEvidence.CleanCableCut,
            M02BridgeEvidence.FerrymanLog,
            M02BridgeEvidence.ThirdBellSignal
        };

        private readonly M02BridgeInquiry inquiry;
        private readonly GameObject canvasObject;
        private readonly RectTransform backdrop;
        private readonly RectTransform authoredView;
        private readonly RectTransform paper;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text narrative;
        private readonly Text[] clueLabels = new Text[3];
        private readonly Button[] clueButtons = new Button[3];
        private readonly Button continueButton;
        private readonly Text continueLabel;
        // On location only: the dark frames for the dialogue box, portrait,
        // nameplate, and clue column.
        private readonly Image dialogueBox;
        private readonly Image portraitFrame;
        private readonly Image nameplate;
        private readonly Image choicePanel;
        private readonly Image choicePanelFill;
        private Action<M02BridgeEvidence> onCompleted;
        private Action<M02BridgeEvidence> onObserved;
        private const int OnLocationTextSize = 17;
        private const int OnLocationPortraitTextSize = 24;
        private const float NarrowPortraitAspect = 0.60f;
        private const float ShortPortraitMinAspect = 0.50f;
        private const float PhonePrimaryControlHeight = 136f;
        // Keep full fixed-size English copy at 320×800. The added room is below
        // the narrative's unchanged top edge; move the clue and Leave rows
        // together so no button covers it or falls outside the paper.
        private const float PortraitNarrativeExtraHeight = 64f;
        private int onLocationBodySize = OnLocationTextSize;
        private bool disposed;
        private bool completed;
        private bool walkingToArchive;
        private bool? portraitLayout;
        private bool shortPortraitLayout;
        private bool onLocationShortPortraitLayout;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;

        /// <summary>Smallest body text size on location (best fit never goes below it).</summary>
        public const int OnLocationMinTextSize = 14;

        /// <summary>True when the inquiry plays over the live town instead of a paper card.</summary>
        private RpgDialoguePager pager;

        /// <summary>On location: reads the scene a page at a time (null on the card).</summary>
        public RpgDialoguePager Pager => pager;
        public bool OnLocation { get; }
        /// <summary>True while the player walks to the archive (the panel is hidden).</summary>
        public bool WalkingToArchive => walkingToArchive;

        /// <summary>
        /// On location only: start the walk from the ferry warehouse to the
        /// harbor archive. Return true when a walk started; the panel then
        /// hides until the host calls ArriveAtArchive. Without a hook (or when
        /// it returns false) continue enters the archive directly, as on the card.
        /// </summary>
        public Func<bool> ArchiveWalk { get; set; }

        public Button ContinueButton => continueButton;
        public Text Heading => heading;
        public Text Narrative => narrative;
        public Image StageIcon => stageIcon;
        public RectTransform AuthoredPanel => authoredView;
        public M02BridgeInquiry Inquiry => inquiry;
        public bool IsDisposed => disposed || CanvasDestroyed();

        // Prefer undiscovered evidence, not an already-read clue or a hidden
        // archive choice. A player can still deliberately skip via Continue.
        public Button PreferredFocusTarget
        {
            get
            {
                if (disposed || completed || CanvasDestroyed() ||
                    inquiry.Location == M02EvidenceLocation.Finished)
                    return null;
                if (inquiry.Location == M02EvidenceLocation.FerryWarehouse)
                {
                    for (int i = 0; i < WarehouseClues.Length; i++)
                        if (clueButtons[i] != null && clueButtons[i].gameObject.activeInHierarchy &&
                            !inquiry.Has(WarehouseClues[i]))
                            return clueButtons[i];
                }
                else if (inquiry.Location == M02EvidenceLocation.HarborArchive &&
                    clueButtons[0] != null && clueButtons[0].gameObject.activeInHierarchy &&
                    !inquiry.Has(M02BridgeEvidence.WarReportDraft))
                    return clueButtons[0];

                return continueButton != null && continueButton.gameObject.activeInHierarchy
                    ? continueButton : null;
            }
        }

        public M02BridgeInquiryView(Transform parent,
            M02BridgeInquiry inquiry, Action<M02BridgeEvidence> onCompleted,
            Action<M02BridgeEvidence> onObserved = null, bool onLocation = false)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (inquiry == null)
                throw new ArgumentNullException(nameof(inquiry));
            if (onCompleted == null)
                throw new ArgumentNullException(nameof(onCompleted));
            if (inquiry.Location != M02EvidenceLocation.FerryWarehouse)
                throw new InvalidOperationException("The host must start M02's inquiry first.");

            this.inquiry = inquiry;
            this.onCompleted = onCompleted;
            this.onObserved = onObserved;
            artManifest = RpgPixelArtManifest.LoadDefault();
            OnLocation = onLocation;
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M02 bridge evidence canvas", 122, out authoredView,
                new Color(0.05f, 0.08f, 0.09f, 0.98f));
            backdrop = canvasObject.transform.Find(
                "M02 bridge evidence canvas backdrop") as RectTransform;
            paper = authoredView.Find(
                "M02 bridge evidence canvas paper") as RectTransform;

            if (onLocation)
            {
                // The warehouse step (or the archive door) stays on screen: a
                // dialogue box along the bottom, the clues in a column on the
                // right, clear of the player and the old keeper above the box.
                RpgUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
                dialogueBox = RpgUiTheme.CreateBorderedPanel(authoredView, "M02 bridge inquiry dialogue box",
                    RpgUiTheme.DialogueBoxPosition, RpgUiTheme.DialogueBoxSize);
                portraitFrame = RpgUiTheme.CreateBorderedPanel(authoredView,
                    "M02 bridge inquiry portrait frame", RpgUiTheme.DialoguePortraitPosition,
                    RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    RpgUiTheme.DialoguePortraitColor);
                nameplate = RpgUiTheme.CreateBorderedPanel(authoredView, "M02 bridge inquiry nameplate",
                    RpgUiTheme.NameplatePosition, RpgUiTheme.NameplateSize);
                choicePanel = RpgUiTheme.CreateBorderedPanel(authoredView,
                    "M02 bridge inquiry choice panel",
                    RpgUiTheme.ChoiceColumnPosition(clueButtons.Length),
                    RpgUiTheme.ChoiceColumnSize(clueButtons.Length));
                // The backing is separate from the held choice buttons.
                var choiceBacking = choicePanel.gameObject.AddComponent<CanvasGroup>();
                choiceBacking.blocksRaycasts = false;
                choiceBacking.interactable = false;
                Transform fill = choicePanel.transform.Find("M02 bridge inquiry choice panel fill");
                choicePanelFill = fill != null ? fill.GetComponent<Image>() : null;
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 bridge inquiry stage icon",
                    RpgUiTheme.DialoguePortraitPosition, RpgUiTheme.DialoguePortraitSize,
                    ResolveStageSprite());
                heading = RpgUiTheme.CreateLabel(authoredView, 17,
                    RpgUiTheme.NameplatePosition,
                    RpgUiTheme.NameplateSize - new Vector2(16f, 2f),
                    RpgUiTheme.NameplateTextColor);
                heading.alignment = TextAnchor.MiddleLeft;
                narrative = RpgUiTheme.CreateLabel(authoredView, OnLocationTextSize,
                    RpgUiTheme.DialogueTextPosition, RpgUiTheme.DialogueTextSize,
                    RpgUiTheme.DefaultPaperColor);
                narrative.alignment = TextAnchor.UpperLeft;
                narrative.resizeTextMinSize = OnLocationMinTextSize;
                for (int i = 0; i < clueButtons.Length; i++)
                {
                    int captured = i;
                    clueButtons[i] = RpgUiTheme.CreateButton(authoredView,
                        "M02 evidence " + i, RpgUiTheme.ChoicePosition(i, clueButtons.Length),
                        RpgUiTheme.ChoiceSize, 16, out clueLabels[i],
                        ButtonFill, Ink);
                    clueButtons[i].onClick.AddListener(() => Examine(captured));
                }
                continueButton = RpgUiTheme.CreateButton(authoredView,
                    "M02 continue", RpgUiTheme.DialogueAdvancePosition,
                    RpgUiTheme.DialogueAdvanceSize, 16, out continueLabel,
                    ButtonFill, Ink);
                continueButton.onClick.AddListener(Advance);
            }
            else
            {
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 bridge inquiry stage icon",
                    new Vector2(-346f, 58f), new Vector2(112f, 112f),
                    ResolveStageSprite());
                heading = RpgUiTheme.CreateLabel(authoredView, 24,
                    new Vector2(0f, 215f), new Vector2(840f, 50f), Ink);
                narrative = RpgUiTheme.CreateLabel(authoredView, 19,
                    new Vector2(72f, 58f), new Vector2(692f, 205f), Ink);
                narrative.alignment = TextAnchor.MiddleLeft;

                for (int i = 0; i < clueButtons.Length; i++)
                {
                    int captured = i;
                    clueButtons[i] = RpgUiTheme.CreateButton(authoredView,
                        "M02 evidence " + i, new Vector2(0f, -69f - 53f * i),
                        new Vector2(820f, 46f), 17, out clueLabels[i],
                        ButtonFill, Ink);
                    clueButtons[i].onClick.AddListener(() => Examine(captured));
                }
                continueButton = RpgUiTheme.CreateButton(authoredView,
                    "M02 continue", new Vector2(0f, -225f),
                    new Vector2(450f, 46f), 17, out continueLabel,
                    ButtonFill, Ink);
                continueButton.onClick.AddListener(Advance);
            }

            foreach (var button in clueButtons)
                ApplyEvidenceFocusPalette(button);
            ApplyEvidenceFocusPalette(continueButton);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            // On location the scene is read a page at a time at full size,
            // the nameplate following whoever speaks (RpgDialoguePager).
            if (OnLocation)
            {
                pager = RpgDialoguePager.AttachScene(narrative, heading, null, Refresh,
                    "Old keeper", "老守桥人", "守桥老人");
                // Each spoken line gets its own page, so the nameplate
                // turns to the old keeper while he speaks.
                pager.SpeakerPages = true;
                pager.ReserveNextControlFooter = !onLocationShortPortraitLayout;
                ApplyOnLocationNextControlLayout(
                    onLocationBodySize == OnLocationPortraitTextSize,
                    onLocationShortPortraitLayout);
                pager.HoldChoices(clueButtons);
                pager.HoldChoices(continueButton);
            }
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        private static void ApplyEvidenceFocusPalette(Button button)
        {
            // Keep the brass cue without washing out the fixed pale label
            // when focus moves to the next unread clue with a controller.
            var colors = button.colors;
            colors.highlightedColor = Color.Lerp(ButtonFill, RpgUiTheme.CardAccentColor, 0.19f);
            colors.selectedColor = Color.Lerp(ButtonFill, RpgUiTheme.CardAccentColor, 0.29f);
            colors.pressedColor = Color.Lerp(ButtonFill, RpgUiTheme.CardAccentColor, 0.24f);
            button.colors = colors;
        }

        public Button GetEvidenceButton(int index)
        {
            if (index < 0 || index >= clueButtons.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            return clueButtons[index];
        }

        internal void RestoreLostWorldBackdrop()
        {
            if (!disposed && OnLocation)
                RpgUiTheme.RestoreDarkBackdrop(canvasObject);
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed)
                return;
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
                int bodySize = portrait ? OnLocationPortraitTextSize : OnLocationTextSize;
                if (bodySize == onLocationBodySize && shortPortrait == onLocationShortPortraitLayout)
                    return;

                onLocationBodySize = bodySize;
                onLocationShortPortraitLayout = shortPortrait;
                ApplyOnLocationGeometry(shortPortrait, bodySize);
                ApplyOnLocationNextControlLayout(portrait, shortPortrait);
                if (pager != null)
                {
                    pager.ReserveNextControlFooter = !shortPortrait;
                    SyncPagerPreservingFinishedState();
                    LayoutClueColumn();
                    if (!completed && !WalkingToArchive)
                        RpgInputAdapter.KeepDialogFocus(canvasObject.transform, PreferredFocusTarget);
                }
                return;
            }

            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, shortPortrait ? 1692f : portrait ? 1800f : 530f);
            authoredView.sizeDelta = new Vector2(960f, shortPortrait ? 1660f : portrait ? 1760f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, shortPortrait ? 1620f : portrait ? 1720f : 515f);

            if (stageIcon != null)
                SetRect(stageIcon.rectTransform,
                    -346f, shortPortrait ? 742f : portrait ? 740f : 58f,
                    shortPortrait ? 104f : 112f, shortPortrait ? 104f : 112f);

            SetRect(heading.rectTransform,
                portrait ? 74f : 0f, shortPortrait ? 742f : portrait ? 740f : 215f,
                portrait ? 692f : 840f, shortPortrait ? 88f : portrait ? 100f : 50f);
            SetType(heading, portrait ? 32 : 24, !portrait);

            SetRect(narrative.rectTransform,
                portrait ? 0f : 72f,
                shortPortrait ? 229f : portrait ? 234f - PortraitNarrativeExtraHeight * 0.5f : 58f,
                portrait ? 888f : 692f,
                shortPortrait ? 902f : portrait ? 868f + PortraitNarrativeExtraHeight : 205f);
            narrative.alignment = portrait ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            narrative.resizeTextMinSize = shortPortrait ? 24 : 10;
            SetType(narrative, shortPortrait ? 27 : portrait ? 30 : 19, shortPortrait || !portrait);

            float choiceHeight = shortPortrait ? PhonePrimaryControlHeight : portrait ? 104f : 46f;
            for (int i = 0; i < clueButtons.Length; i++)
            {
                float y = shortPortrait
                    ? -300f - 146f * i
                    : portrait ? -270f - PortraitNarrativeExtraHeight - 124f * i : -69f - 53f * i;
                SetRect((RectTransform)clueButtons[i].transform,
                    0f, y, portrait ? 840f : 820f, choiceHeight);
                SetType(clueLabels[i], shortPortrait ? 28 : portrait ? 32 : 17, !portrait);
            }

            LayoutCardContinue(portrait, shortPortrait, inquiry.Location);
            SetType(continueLabel, shortPortrait ? 30 : portrait ? 32 : 17, !portrait);
        }

        private void LayoutCardContinue(bool portrait, bool shortPortrait, M02EvidenceLocation location)
        {
            // The archive only offers one clue. Place Leave in its next row
            // instead of leaving two empty warehouse clue rows above it.
            float y = !portrait ? -225f :
                shortPortrait ? (location == M02EvidenceLocation.HarborArchive ? -446f : -738f) :
                (location == M02EvidenceLocation.HarborArchive ? -394f : -660f) - PortraitNarrativeExtraHeight;
            SetRect((RectTransform)continueButton.transform,
                0f, y, portrait ? 840f : 450f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 104f : 46f);
        }

        private void ApplyOnLocationGeometry(bool shortPortrait, int bodySize)
        {
            if (shortPortrait)
            {
                // Short 16:9 phones (320x568) expand the on-location dialogue
                // box and stacked clue column so every tap target clears 44 px
                // while leaving the upper scene unobstructed.
                SetBorderedPanelRect(dialogueBox, 0f, -550f, 900f, 560f);
                SetBorderedPanelRect(portraitFrame, -382f, -370f, 102f, 102f);
                if (stageIcon != null)
                    SetRect(stageIcon.rectTransform, -382f, -370f, 96f, 96f);
                SetBorderedPanelRect(nameplate, -140f, -268f, 600f, 48f);
                SetRect(heading.rectTransform, -140f, -268f, 584f, 44f);
                heading.fontSize = heading.resizeTextMaxSize = OnLocationPortraitTextSize;

                SetRect(narrative.rectTransform, 56f, -460f, 740f, 320f);
                narrative.fontSize = narrative.resizeTextMaxSize = bodySize;

                for (int i = 0; i < clueButtons.Length; i++)
                    clueLabels[i].fontSize = clueLabels[i].resizeTextMaxSize = 27;
                SetRect((RectTransform)continueButton.transform, 0f, -736f,
                    840f, PhonePrimaryControlHeight);
                continueLabel.fontSize = continueLabel.resizeTextMaxSize = 28;
                LayoutClueColumn();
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

            SetRect(narrative.rectTransform, RpgUiTheme.DialogueTextPosition.x,
                RpgUiTheme.DialogueTextPosition.y, RpgUiTheme.DialogueTextSize.x,
                RpgUiTheme.DialogueTextSize.y);
            narrative.fontSize = narrative.resizeTextMaxSize = bodySize;

            for (int i = 0; i < clueButtons.Length; i++)
                clueLabels[i].fontSize = clueLabels[i].resizeTextMaxSize = 16;
            SetRect((RectTransform)continueButton.transform, RpgUiTheme.DialogueAdvancePosition.x,
                RpgUiTheme.DialogueAdvancePosition.y, RpgUiTheme.DialogueAdvanceSize.x,
                RpgUiTheme.DialogueAdvanceSize.y);
            continueLabel.fontSize = continueLabel.resizeTextMaxSize = 16;
            LayoutClueColumn();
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
                SetType(nextLabel, shortPortrait ? 28 : portrait ? OnLocationPortraitTextSize : 14, !portrait);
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
            $"{inquiry.Location}:{inquiry.LastExamined}:{completed}";

        private void SyncPagerPreservingFinishedState()
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool restoreFinishedPager =
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal) &&
                !pager.IsReading;
            pager.Sync();
            if (restoreFinishedPager && pager.IsReading)
            {
                restoringFinishedPager = true;
                try
                {
                    pager.FinishAll();
                }
                finally
                {
                    restoringFinishedPager = false;
                }
            }
            lastPagerPassageKey = passageKey;
        }

        public void Refresh()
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

            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = narrative.font = continueLabel.font = font;
            heading.text = RpgUiLocalization.Get("m02.bridge_inquiry.title");
            M02EvidenceLocation location = inquiry.Location;
            string intro = M02BridgeInquiryCopy.Intro(location, chinese);
            // On location the box reads the clue just found on its own, so
            // the reader is not paged back through the arrival each time; the
            // card keeps the arrival above it.
            if (OnLocation && inquiry.LastExamined.HasValue)
                narrative.text = M02BridgeInquiryCopy.ClueText(inquiry.LastExamined.Value, chinese);
            else
                narrative.text = intro + (inquiry.LastExamined.HasValue
                    ? "\n\n" + M02BridgeInquiryCopy.ClueText(inquiry.LastExamined.Value, chinese)
                    : string.Empty);

            // M9: labels live in tools/localization/strings/m02_bridge_inquiry.json.
            string[] clueKeys =
            {
                "m02.bridge_inquiry.action.examine_cable",
                "m02.bridge_inquiry.action.read_log",
                "m02.bridge_inquiry.action.ask_bells",
            };
            for (int i = 0; i < clueButtons.Length; i++)
            {
                bool warehouse = location == M02EvidenceLocation.FerryWarehouse;
                bool archive = location == M02EvidenceLocation.HarborArchive && i == 0;
                clueButtons[i].gameObject.SetActive(!completed && (warehouse || archive));
                clueLabels[i].font = font;
                if (warehouse)
                    clueLabels[i].text = RpgUiLocalization.Get(clueKeys[i]) +
                        (inquiry.Has(WarehouseClues[i]) ? RpgUiLocalization.Get("m02.bridge_inquiry.action.seen") : string.Empty);
                else if (archive)
                    clueLabels[i].text = RpgUiLocalization.Get("m02.bridge_inquiry.action.read_draft") +
                        (inquiry.Has(M02BridgeEvidence.WarReportDraft) ? RpgUiLocalization.Get("m02.bridge_inquiry.action.seen") : string.Empty);
            }
            continueLabel.text = location == M02EvidenceLocation.FerryWarehouse
                ? (OnLocation && ArchiveWalk != null
                    ? RpgUiLocalization.Get("m02.bridge_inquiry.continue.walk_to_archive")
                    : RpgUiLocalization.Get("m02.bridge_inquiry.continue.to_archive"))
                : location == M02EvidenceLocation.HarborArchive
                ? RpgUiLocalization.Get("m02.bridge_inquiry.continue.leave_archive")
                : RpgUiLocalization.Get("m02.bridge_inquiry.continue.complete");
            continueButton.gameObject.SetActive(!completed && location != M02EvidenceLocation.Finished);
            if (OnLocation)
            {
                SyncPagerPreservingFinishedState();
                LayoutClueColumn();
            }
            else if (portraitLayout == true)
            {
                LayoutCardContinue(portrait: true, shortPortrait: shortPortraitLayout, location: location);
            }
            // While the player walks to the archive the canvas is hidden;
            // a language change then must not select inside it.
            if (!completed && !WalkingToArchive)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, PreferredFocusTarget);
        }

        // The column fits the clues on offer here (three at the warehouse,
        // the draft in the archive), top to bottom, above the dialogue box.
        private void LayoutClueColumn()
        {
            int rows = 0;
            foreach (Button button in clueButtons)
                if (button.gameObject.activeSelf)
                    rows++;
            if (choicePanel != null)
            {
                // Hide the entire backing while the pager is holding the choices.
                // Alpha alone left an empty column visible in the captured GameView.
                choicePanel.gameObject.SetActive(rows > 0 && (pager == null || !pager.HasMorePages));
                if (rows > 0)
                {
                    if (onLocationShortPortraitLayout)
                    {
                        float panelHeight = rows * 152f + 16f;
                        float panelCenterY = -219f + panelHeight * 0.5f;
                        SetBorderedPanelRect(choicePanel, 0f, panelCenterY, 872f, panelHeight);
                    }
                    else
                    {
                        Vector2 size = RpgUiTheme.ChoiceColumnSize(rows);
                        choicePanel.rectTransform.sizeDelta = size + new Vector2(
                            2f * RpgUiTheme.DialogueBorderWidth, 2f * RpgUiTheme.DialogueBorderWidth);
                        choicePanel.rectTransform.anchoredPosition = RpgUiTheme.ChoiceColumnPosition(rows);
                        if (choicePanelFill != null)
                            choicePanelFill.rectTransform.sizeDelta = size;
                    }
                }
            }
            int row = 0;
            foreach (Button button in clueButtons)
            {
                if (!button.gameObject.activeSelf)
                    continue;
                if (onLocationShortPortraitLayout)
                {
                    float panelHeight = rows * 152f + 16f;
                    float firstButtonY = -219f + panelHeight - 16f - PhonePrimaryControlHeight * 0.5f;
                    SetRect((RectTransform)button.transform, 0f, firstButtonY - row * 152f,
                        840f, PhonePrimaryControlHeight);
                }
                else
                {
                    Vector2 pos = RpgUiTheme.ChoicePosition(row, rows);
                    SetRect((RectTransform)button.transform, pos.x, pos.y,
                        RpgUiTheme.ChoiceSize.x, RpgUiTheme.ChoiceSize.y);
                }
                row++;
            }
        }

        private Sprite ResolveStageSprite()
        {
            if (completed || inquiry.Location == M02EvidenceLocation.Finished)
                return null;
            if (inquiry.LastExamined.HasValue)
            {
                switch (inquiry.LastExamined.Value)
                {
                    case M02BridgeEvidence.CleanCableCut:
                        return RpgStoryArtResolver.ResolveM02EvidenceSprite(
                            M02BridgeEvidence.CleanCableCut, artManifest);
                    case M02BridgeEvidence.FerrymanLog:
                        return RpgStoryArtResolver.ResolveM02LedgerSprite(artManifest);
                    case M02BridgeEvidence.ThirdBellSignal:
                        return RpgStoryArtResolver.ResolveM04LanternSprite(true, artManifest);
                    case M02BridgeEvidence.WarReportDraft:
                        return RpgStoryArtResolver.ResolveM02EvidenceSprite(
                            M02BridgeEvidence.WarReportDraft, artManifest);
                    default:
                        return null;
                }
            }
            switch (inquiry.Location)
            {
                case M02EvidenceLocation.FerryWarehouse:
                    return RpgStoryArtResolver.ResolveM07CargoCrateSprite(false, artManifest);
                case M02EvidenceLocation.HarborArchive:
                    return RpgStoryArtResolver.ResolveM02OfficialSeal(artManifest);
                default:
                    return null;
            }
        }

        private void Examine(int index)
        {
            if (disposed || completed || walkingToArchive)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            bool newlyObserved = false;
            if (inquiry.Location == M02EvidenceLocation.FerryWarehouse)
            {
                M02BridgeEvidence clue = WarehouseClues[index];
                newlyObserved = inquiry.Examine(clue);
                if (newlyObserved)
                    onObserved?.Invoke(clue);
            }
            else if (inquiry.Location == M02EvidenceLocation.HarborArchive && index == 0)
            {
                newlyObserved = inquiry.Examine(M02BridgeEvidence.WarReportDraft);
                if (newlyObserved)
                    onObserved?.Invoke(M02BridgeEvidence.WarReportDraft);
            }

            Refresh();
            // KeepDialogFocus intentionally respects an existing selected
            // button. After a fresh discovery, advance keyboard/gamepad
            // selection to the next unread clue (or Continue) instead.
            if (newlyObserved && !disposed && Application.isPlaying &&
                EventSystem.current != null && !EventSystem.current.alreadySelecting &&
                EventSystem.current.currentSelectedGameObject == clueButtons[index].gameObject)
            {
                Button next = PreferredFocusTarget;
                if (next != null && next != clueButtons[index])
                    EventSystem.current.SetSelectedGameObject(next.gameObject);
            }
        }

        private void Advance()
        {
            if (disposed || completed || walkingToArchive)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            bool enteringArchive = inquiry.Location == M02EvidenceLocation.FerryWarehouse;
            // On location the archive is a place in town: walk there first.
            if (enteringArchive && TryWalkToArchive())
                return;
            if (disposed || CanvasDestroyed())
                return;
            if (enteringArchive)
                inquiry.LeaveWarehouse();
            else if (inquiry.Location == M02EvidenceLocation.HarborArchive)
            {
                // Lock against reentrant UGUI submits before invoking the host
                // completion callback. A failed handoff must keep the archive
                // retryable rather than losing the observed evidence set.
                completed = true;
                Refresh();
                try
                {
                    inquiry.LeaveArchive(onCompleted);
                    onCompleted = null;
                }
                catch
                {
                    if (!disposed)
                    {
                        completed = false;
                        Refresh();
                    }
                    throw;
                }
            }
            Refresh();

            // Continue stays visible in both rooms. KeepDialogFocus preserves
            // the current selection, but a second gamepad Submit would
            // immediately leave the archive without showing its unread draft.
            // Direct focus to the new evidence, without reading it for free.
            if (enteringArchive && !disposed && Application.isPlaying)
            {
                EventSystem system = EventSystem.current;
                if (system != null && !system.alreadySelecting &&
                    system.currentSelectedGameObject == continueButton.gameObject)
                {
                    Button first = PreferredFocusTarget;
                    if (first != null && first != continueButton)
                        system.SetSelectedGameObject(first.gameObject);
                }
            }
        }

        // Hide the inquiry while the player walks from the warehouse to the
        // archive. Block re-entry first; a failed hook leaves the card path.
        private bool TryWalkToArchive()
        {
            Func<bool> walk = OnLocation ? ArchiveWalk : null;
            if (walk == null)
                return false;
            walkingToArchive = true;
            bool started;
            try
            {
                started = walk();
            }
            catch
            {
                walkingToArchive = false;
                throw;
            }
            if (!started)
            {
                walkingToArchive = false;
                return false;
            }
            // The host may already have arrived (ArriveAtArchive ran inside walk()).
            if (walkingToArchive && !disposed && !CanvasDestroyed())
                canvasObject.SetActive(false);
            return true;
        }

        /// <summary>
        /// The host's walk reached the archive: show the panel again, in the
        /// archive, exactly as continue enters it on the card.
        /// </summary>
        public void ArriveAtArchive()
        {
            if (disposed || !walkingToArchive)
                return;
            walkingToArchive = false;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            canvasObject.SetActive(true);
            if (inquiry.Location == M02EvidenceLocation.FerryWarehouse)
                inquiry.LeaveWarehouse();
            Refresh();
            // As on the card: a pad user lands on the unread draft, not on
            // the continue button that would leave the archive at once.
            EventSystem system = EventSystem.current;
            if (!disposed && Application.isPlaying && system != null && !system.alreadySelecting)
            {
                GameObject current = system.currentSelectedGameObject;
                Button first = PreferredFocusTarget;
                if (first != null && first != continueButton &&
                    (current == null || current == continueButton.gameObject || !current.activeInHierarchy))
                    system.SetSelectedGameObject(first.gameObject);
            }
        }

        /// <summary>The host could not finish the walk: show the warehouse again.</summary>
        public void CancelArchiveWalk()
        {
            if (disposed || !walkingToArchive)
                return;
            walkingToArchive = false;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            canvasObject.SetActive(true);
            Refresh();
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            onCompleted = null;
            onObserved = null;
            ArchiveWalk = null;
            RpgUiLocalization.Changed -= Refresh;
            foreach (Button button in clueButtons)
                if (button != null)
                    button.onClick.RemoveAllListeners();
            if (continueButton != null)
                continueButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || authoredView == null || heading == null ||
                narrative == null || continueButton == null || continueLabel == null)
                return true;
            for (int i = 0; i < clueButtons.Length; i++)
            {
                if (clueButtons[i] == null || clueLabels[i] == null)
                    return true;
            }
            return false;
        }
    }
}
