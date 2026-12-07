using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Soundwell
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
        private static readonly Color Ink = SoundwellUiTheme.CardInkColor;
        private static readonly Color ButtonFill = SoundwellUiTheme.CardButtonColor;
        private static readonly M02BridgeEvidence[] WarehouseClues =
        {
            M02BridgeEvidence.CleanCableCut,
            M02BridgeEvidence.FerrymanLog,
            M02BridgeEvidence.ThirdBellSignal
        };

        private readonly M02BridgeInquiry inquiry;
        private readonly GameObject canvasObject;
        private readonly RectTransform authoredView;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text narrative;
        private readonly Text[] clueLabels = new Text[3];
        private readonly Button[] clueButtons = new Button[3];
        private readonly Button continueButton;
        private readonly Text continueLabel;
        private readonly Font latinFont;
        // On location only: the dark frame behind the portrait (shown only
        // while the portrait has a sprite) and the clue column.
        private readonly Image portraitFrame;
        private readonly Image choicePanel;
        private readonly Image choicePanelFill;
        private Action<M02BridgeEvidence> onCompleted;
        private Action<M02BridgeEvidence> onObserved;
        private bool disposed;
        private bool completed;
        private bool walkingToArchive;

        /// <summary>Smallest body text size on location (best fit never goes below it).</summary>
        public const int OnLocationMinTextSize = 14;

        /// <summary>True when the inquiry plays over the live town instead of a paper card.</summary>
        private SoundwellDialoguePager pager;

        /// <summary>On location: reads the scene a page at a time (null on the card).</summary>
        public SoundwellDialoguePager Pager => pager;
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
        public Text Narrative => narrative;
        public Image StageIcon => stageIcon;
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
            latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            artManifest = RpgPixelArtManifest.LoadDefault();
            OnLocation = onLocation;
            canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                parent, "M02 bridge evidence canvas", 122, out authoredView,
                new Color(0.05f, 0.08f, 0.09f, 0.98f));

            if (onLocation)
            {
                // The warehouse step (or the archive door) stays on screen: a
                // dialogue box along the bottom, the clues in a column on the
                // right, clear of the player and the old keeper above the box.
                SoundwellUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
                SoundwellUiTheme.CreateBorderedPanel(authoredView, "M02 bridge inquiry dialogue box",
                    SoundwellUiTheme.DialogueBoxPosition, SoundwellUiTheme.DialogueBoxSize);
                portraitFrame = SoundwellUiTheme.CreateBorderedPanel(authoredView,
                    "M02 bridge inquiry portrait frame", SoundwellUiTheme.DialoguePortraitPosition,
                    SoundwellUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    SoundwellUiTheme.DialoguePortraitColor);
                SoundwellUiTheme.CreateBorderedPanel(authoredView, "M02 bridge inquiry nameplate",
                    SoundwellUiTheme.NameplatePosition, SoundwellUiTheme.NameplateSize);
                choicePanel = SoundwellUiTheme.CreateBorderedPanel(authoredView,
                    "M02 bridge inquiry choice panel",
                    SoundwellUiTheme.ChoiceColumnPosition(clueButtons.Length),
                    SoundwellUiTheme.ChoiceColumnSize(clueButtons.Length));
                // The backing is separate from the held choice buttons.
                var choiceBacking = choicePanel.gameObject.AddComponent<CanvasGroup>();
                choiceBacking.blocksRaycasts = false;
                choiceBacking.interactable = false;
                Transform fill = choicePanel.transform.Find("M02 bridge inquiry choice panel fill");
                choicePanelFill = fill != null ? fill.GetComponent<Image>() : null;
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 bridge inquiry stage icon",
                    SoundwellUiTheme.DialoguePortraitPosition, SoundwellUiTheme.DialoguePortraitSize,
                    ResolveStageSprite());
                heading = SoundwellUiTheme.CreateLabel(authoredView, 17,
                    SoundwellUiTheme.NameplatePosition,
                    SoundwellUiTheme.NameplateSize - new Vector2(16f, 2f),
                    SoundwellUiTheme.NameplateTextColor);
                heading.alignment = TextAnchor.MiddleLeft;
                narrative = SoundwellUiTheme.CreateLabel(authoredView, 17,
                    SoundwellUiTheme.DialogueTextPosition, SoundwellUiTheme.DialogueTextSize,
                    SoundwellUiTheme.DefaultPaperColor);
                narrative.alignment = TextAnchor.UpperLeft;
                narrative.resizeTextMinSize = OnLocationMinTextSize;
                for (int i = 0; i < clueButtons.Length; i++)
                {
                    int captured = i;
                    clueButtons[i] = SoundwellUiTheme.CreateButton(authoredView,
                        "M02 evidence " + i, SoundwellUiTheme.ChoicePosition(i, clueButtons.Length),
                        SoundwellUiTheme.ChoiceSize, 16, out clueLabels[i],
                        ButtonFill, Ink);
                    clueButtons[i].onClick.AddListener(() => Examine(captured));
                }
                continueButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M02 continue", SoundwellUiTheme.DialogueAdvancePosition,
                    SoundwellUiTheme.DialogueAdvanceSize, 16, out continueLabel,
                    ButtonFill, Ink);
                continueButton.onClick.AddListener(Advance);
            }
            else
            {
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 bridge inquiry stage icon",
                    new Vector2(-346f, 58f), new Vector2(112f, 112f),
                    ResolveStageSprite());
                heading = SoundwellUiTheme.CreateLabel(authoredView, 24,
                    new Vector2(0f, 215f), new Vector2(840f, 50f), Ink);
                narrative = SoundwellUiTheme.CreateLabel(authoredView, 19,
                    new Vector2(72f, 58f), new Vector2(692f, 205f), Ink);
                narrative.alignment = TextAnchor.MiddleLeft;

                for (int i = 0; i < clueButtons.Length; i++)
                {
                    int captured = i;
                    clueButtons[i] = SoundwellUiTheme.CreateButton(authoredView,
                        "M02 evidence " + i, new Vector2(0f, -69f - 53f * i),
                        new Vector2(820f, 46f), 17, out clueLabels[i],
                        ButtonFill, Ink);
                    clueButtons[i].onClick.AddListener(() => Examine(captured));
                }
                continueButton = SoundwellUiTheme.CreateButton(authoredView,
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
            // the nameplate following whoever speaks (SoundwellDialoguePager).
            if (OnLocation)
            {
                pager = SoundwellDialoguePager.AttachScene(narrative, heading, null, Refresh,
                    "Old keeper", "老守桥人", "守桥老人");
                // Each spoken line gets its own page, so the nameplate
                // turns to the old keeper while he speaks.
                pager.SpeakerPages = true;
                pager.HoldChoices(clueButtons);
                pager.HoldChoices(continueButton);
            }
            Refresh();
            SoundwellUiLocalization.Changed += Refresh;
        }

        private static void ApplyEvidenceFocusPalette(Button button)
        {
            // Keep the brass cue without washing out the fixed pale label
            // when focus moves to the next unread clue with a controller.
            var colors = button.colors;
            colors.highlightedColor = Color.Lerp(ButtonFill, SoundwellUiTheme.CardAccentColor, 0.19f);
            colors.selectedColor = Color.Lerp(ButtonFill, SoundwellUiTheme.CardAccentColor, 0.29f);
            colors.pressedColor = Color.Lerp(ButtonFill, SoundwellUiTheme.CardAccentColor, 0.24f);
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
                SoundwellUiTheme.RestoreDarkBackdrop(canvasObject);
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
            SoundwellUiTheme.ApplyViewportAspectScale(authoredView, aspect);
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
            if (portraitFrame != null)
                portraitFrame.gameObject.SetActive(stageIcon != null && stageIcon.gameObject.activeSelf);

            bool chinese = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            Font font = SoundwellUiLocalization.PresentationFont(latinFont);
            heading.font = narrative.font = continueLabel.font = font;
            heading.text = chinese ? "白水渡 · 断桥旧证" : "WHITEWATER · THE BROKEN BRIDGE";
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

            string[] en = { "Examine the severed cable", "Read the keeper's old log", "\"What did the bells mean?\"" };
            string[] zh = { "检查那截断缆", "翻看老人的记录册", "“那夜的三声钟是怎么回事？”" };
            for (int i = 0; i < clueButtons.Length; i++)
            {
                bool warehouse = location == M02EvidenceLocation.FerryWarehouse;
                bool archive = location == M02EvidenceLocation.HarborArchive && i == 0;
                clueButtons[i].gameObject.SetActive(!completed && (warehouse || archive));
                clueLabels[i].font = font;
                if (warehouse)
                    clueLabels[i].text = (chinese ? zh[i] : en[i]) +
                        (inquiry.Has(WarehouseClues[i]) ? (chinese ? "（已查）" : " (seen)") : string.Empty);
                else if (archive)
                    clueLabels[i].text = (chinese ? "调阅战报底稿" : "Read the draft battle report") +
                        (inquiry.Has(M02BridgeEvidence.WarReportDraft) ? (chinese ? "（已查）" : " (seen)") : string.Empty);
            }
            continueLabel.text = location == M02EvidenceLocation.FerryWarehouse
                ? (OnLocation && ArchiveWalk != null
                    ? (chinese ? "去港务署旧档案室" : "Walk to the harbor archive")
                    : (chinese ? "继续到港务署旧档案室" : "Continue to the harbor archive"))
                : location == M02EvidenceLocation.HarborArchive
                ? (chinese ? "离开档案室" : "Leave the archive")
                : (chinese ? "调查结束" : "Inquiry complete");
            continueButton.gameObject.SetActive(!completed && location != M02EvidenceLocation.Finished);
            if (OnLocation)
            {
                pager?.Sync();
                LayoutClueColumn();
            }
            // While the player walks to the archive the canvas is hidden;
            // a language change then must not select inside it.
            if (!completed && !WalkingToArchive)
                SoundwellInputAdapter.KeepDialogFocus(canvasObject.transform, PreferredFocusTarget);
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
                choicePanel.gameObject.SetActive(rows > 0);
                // Earlier pages hide the held buttons; do not leave an empty opaque column.
                choicePanel.GetComponent<CanvasGroup>().alpha = pager != null && pager.HasMorePages ? 0f : 1f;
                if (rows > 0)
                {
                    Vector2 size = SoundwellUiTheme.ChoiceColumnSize(rows);
                    choicePanel.rectTransform.sizeDelta = size + new Vector2(
                        2f * SoundwellUiTheme.DialogueBorderWidth, 2f * SoundwellUiTheme.DialogueBorderWidth);
                    choicePanel.rectTransform.anchoredPosition = SoundwellUiTheme.ChoiceColumnPosition(rows);
                    if (choicePanelFill != null)
                        choicePanelFill.rectTransform.sizeDelta = size;
                }
            }
            int row = 0;
            foreach (Button button in clueButtons)
                if (button.gameObject.activeSelf)
                    ((RectTransform)button.transform).anchoredPosition =
                        SoundwellUiTheme.ChoicePosition(row++, rows);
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
            SoundwellUiLocalization.Changed -= Refresh;
            foreach (Button button in clueButtons)
                if (button != null)
                    button.onClick.RemoveAllListeners();
            if (continueButton != null)
                continueButton.onClick.RemoveAllListeners();
            SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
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
