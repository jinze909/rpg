using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// UGUI conversation over M02's harbor-desk choices. It emits one
    /// observed result to its host, which is responsible for Makinom saves.
    /// </summary>
    public sealed class M02HarborDeskView : IDisposable
    {
        private readonly M02HarborDesk desk;
        private readonly GameObject canvasObject;
        private readonly RectTransform authoredView;
        private readonly RectTransform backdrop;
        private readonly RectTransform paper;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text title;
        private readonly Text dialogue;
        private readonly Text[] actionLabels = new Text[4];
        private readonly Button[] actionButtons = new Button[4];
        private readonly Button leaveButton;
        private readonly Text leaveLabel;
        private Action<M02HarborDeskOutcome> onFinished;
        private bool disposed;
        private bool delivered;
        // On location only (see BuildOnLocationLayout).
        private Image dialogueBox;
        private Image portraitFrame;
        private Image nameplate;
        private Image choicePanel;
        private Image choicePanelFill;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        /// <summary>On location: reads Han Qiao's lines a page at a time (null on the card).</summary>
        public RpgDialoguePager Pager => pager;

        /// <summary>True when the desk scene plays at the harbor office door instead of a paper card.</summary>
        public bool OnLocation { get; }
        /// <summary>Smallest body text size on location (best fit never goes below it).</summary>
        public const int OnLocationMinTextSize = 14;
        /// <summary>Body text size on location, in both languages.</summary>
        public const int OnLocationTextSize = 17;
        // At 320px the reference canvas is displayed at one third scale.
        public const int OnLocationPortraitTextSize = 30;
        private const float NarrowPortraitAspect = 0.60f;
        private const float ShortPortraitMinAspect = 0.50f;
        private const float PhonePrimaryControlHeight = 136f;
        private const float PortraitChoiceHeight = 96f;
        private const float PortraitChoiceSpacing = 10f;
        private const int PortraitChoiceTextSize = 21;
        private int onLocationBodySize = OnLocationTextSize;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool onLocationShortPortraitLayout;

        public M02HarborDesk Desk => desk;
        public RectTransform AuthoredPanel => authoredView;
        public Text TitleText => title;
        public Text Dialogue => dialogue;
        public Image StageIcon => stageIcon;
        public Button LeaveButton => leaveButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        // Prefer subjects the player has not heard yet. Everything remains
        // independently selectable for revisits, but default focus should
        // not make keyboard/gamepad users repeat one already-heard response.
        public Button PreferredFocusTarget
        {
            get
            {
                if (disposed || delivered || CanvasDestroyed())
                    return null;
                // Read on before choosing: the next page comes first.
                if (pager != null && pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                    return pager.NextButton;
                for (int i = 0; i < actionButtons.Length; i++)
                    if (actionButtons[i] != null &&
                        actionButtons[i].gameObject.activeInHierarchy &&
                        !ActionAlreadyDiscussed((M02HarborDeskAction)i))
                        return actionButtons[i];
                return leaveButton != null && leaveButton.gameObject.activeInHierarchy
                    ? leaveButton : null;
            }
        }

        private bool ActionAlreadyDiscussed(M02HarborDeskAction action)
        {
            switch (action)
            {
                case M02HarborDeskAction.PresentLivingRegistration:
                    return desk.LivingRegistryStamped;
                case M02HarborDeskAction.AskAboutQiQueShip:
                    return desk.QiQueDebtDiscovered;
                case M02HarborDeskAction.AskAboutLuJunEscort:
                    return desk.LuJunEscortDiscussed;
                case M02HarborDeskAction.AssistTransferList:
                    return desk.TransferAssistanceAccepted;
                default:
                    return false;
            }
        }

        public M02HarborDeskView(Transform parent, M01PensionChoice pensionChoice,
            Action<M02HarborDeskOutcome> onFinished, bool onLocation = false)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (onFinished == null)
                throw new ArgumentNullException(nameof(onFinished));
            desk = new M02HarborDesk(pensionChoice);
            desk.Begin();
            this.onFinished = onFinished;
            OnLocation = onLocation;
            artManifest = RpgPixelArtManifest.LoadDefault();

            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M02 harbor desk canvas", 123, out authoredView,
                new Color(0.05f, 0.07f, 0.09f, 0.98f));
            backdrop = canvasObject.transform.Find(
                "M02 harbor desk canvas backdrop") as RectTransform;
            paper = authoredView.Find(
                "M02 harbor desk canvas paper") as RectTransform;

            stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authoredView, "M02 harbor desk stage icon",
                new Vector2(-346f, 74f), new Vector2(112f, 112f),
                ResolveStageSprite());
            title = RpgUiTheme.CreateLabel(authoredView, 24,
                new Vector2(0f, 216f), new Vector2(840f, 45f));
            dialogue = RpgUiTheme.CreateLabel(authoredView, 18,
                new Vector2(72f, 74f), new Vector2(696f, 206f));
            dialogue.alignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < actionButtons.Length; i++)
            {
                int selected = i;
                actionButtons[i] = RpgUiTheme.CreateButton(authoredView,
                    "M02 office action " + i, new Vector2(0f, -58f - i * 43f),
                    new Vector2(825f, 39f), 16, out actionLabels[i]);
                actionButtons[i].onClick.AddListener(() => Choose((M02HarborDeskAction)selected));
            }
            leaveButton = RpgUiTheme.CreateButton(authoredView,
                "M02 harbor leave", new Vector2(0f, -230f),
                new Vector2(400f, 40f), 16, out leaveLabel);
            leaveButton.onClick.AddListener(Leave);

            if (onLocation)
                BuildOnLocationLayout();
            LayoutForViewportAspect((float)Mathf.Max(Screen.width, 1) /
                Mathf.Max(Screen.height, 1));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public Button GetActionButton(int index)
        {
            if (index < 0 || index >= actionButtons.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            return actionButtons[index];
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
            if (!OnLocation)
            {
                ApplyCardLayout(portrait, shortPortrait);
                return;
            }
            int bodySize = portrait ? OnLocationPortraitTextSize : OnLocationTextSize;
            if (bodySize == onLocationBodySize && shortPortrait == onLocationShortPortraitLayout)
                return;
            string passageKey = CurrentPassageKey();
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));

            onLocationBodySize = bodySize;
            onLocationShortPortraitLayout = shortPortrait;
            ApplyOnLocationGeometry(shortPortrait, bodySize);
            ApplyOnLocationNextControlLayout(shortPortrait);
            if (pager != null)
                pager.ReserveNextControlFooter = !shortPortrait;
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
            }
            else
            {
                pager?.Sync();
            }
            RefreshVisibleChoiceColumn();
            if (!delivered)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, PreferredFocusTarget);
        }

        private void ApplyCardLayout(bool portrait, bool shortPortrait)
        {
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, shortPortrait ? 1696f : portrait ? 1840f : 530f);
            authoredView.sizeDelta = new Vector2(960f, shortPortrait ? 1680f : portrait ? 1800f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, shortPortrait ? 1652f : portrait ? 1760f : 515f);

            if (stageIcon != null)
                SetRect(stageIcon.rectTransform,
                    portrait ? -344f : -346f,
                    shortPortrait ? 756f : portrait ? 770f : 74f,
                    shortPortrait ? 100f : portrait ? 120f : 112f,
                    shortPortrait ? 100f : portrait ? 120f : 112f);

            SetRect(title.rectTransform,
                portrait ? 72f : 0f,
                shortPortrait ? 756f : portrait ? 770f : 216f,
                portrait ? 680f : 840f,
                shortPortrait ? 84f : portrait ? 100f : 45f);
            SetType(title, portrait ? 32 : 24, !portrait);

            SetRect(dialogue.rectTransform,
                portrait ? 0f : 72f,
                shortPortrait ? 300f : portrait ? 240f : 74f,
                shortPortrait ? 864f : portrait ? 840f : 696f,
                shortPortrait ? 792f : portrait ? 880f : 206f);
            dialogue.alignment = portrait ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            dialogue.resizeTextMinSize = shortPortrait ? 21 : 10;
            SetType(dialogue, portrait ? 26 : 18, shortPortrait || !portrait);
            if (!portrait)
            {
                bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                dialogue.resizeTextMaxSize = chinese ? 26 : 18;
            }

            float actionHeight = shortPortrait ? PhonePrimaryControlHeight : portrait ? 96f : 39f;
            for (int i = 0; i < actionButtons.Length; i++)
            {
                float y = shortPortrait
                    ? -174f - 142f * i
                    : portrait ? -292f - 114f * i : -58f - i * 43f;
                SetRect((RectTransform)actionButtons[i].transform,
                    0f, y, portrait ? 840f : 825f, actionHeight);
                SetType(actionLabels[i], portrait ? 26 : 16, !portrait);
            }

            SetRect((RectTransform)leaveButton.transform,
                0f, shortPortrait ? -742f : portrait ? -760f : -230f,
                portrait ? 840f : 400f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 96f : 40f);
            SetType(leaveLabel, shortPortrait ? 28 : portrait ? 28 : 16, !portrait);
        }

        private void ApplyOnLocationGeometry(bool shortPortrait, int bodySize)
        {
            if (shortPortrait)
            {
                // Short 16:9 phones (320x568) expand the on-location dialogue
                // box and stacked choice column so every tap target clears 44 px
                // while keeping the upper harbor office band visible.
                SetBorderedPanelRect(dialogueBox, 0f, -588f, 900f, 496f);
                SetBorderedPanelRect(portraitFrame, -382f, -432f, 102f, 102f);
                if (stageIcon != null)
                    SetRect(stageIcon.rectTransform, -382f, -432f, 96f, 96f);
                SetBorderedPanelRect(nameplate, -140f, -338f, 600f, 44f);
                SetRect(title.rectTransform, -140f, -338f, 584f, 40f);
                title.fontSize = title.resizeTextMaxSize = 24;

                SetRect(dialogue.rectTransform, 56f, -514f, 740f, 296f);
                dialogue.fontSize = dialogue.resizeTextMaxSize = bodySize;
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
            Vector2 titleSize = RpgUiTheme.NameplateSize - new Vector2(16f, 2f);
            SetRect(title.rectTransform, RpgUiTheme.NameplatePosition.x,
                RpgUiTheme.NameplatePosition.y, titleSize.x, titleSize.y);
            title.fontSize = title.resizeTextMaxSize = OnLocationTextSize;

            Place(dialogue.rectTransform, OnLocationTextAreaPosition, OnLocationTextArea);
            dialogue.fontSize = dialogue.resizeTextMaxSize = bodySize;
        }

        private void ApplyOnLocationNextControlLayout(bool shortPortrait)
        {
            if (pager == null || pager.NextButton == null)
                return;
            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = shortPortrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : new Vector2(64f, 26f);
            var nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            if (nextLabel != null)
            {
                SetType(nextLabel, shortPortrait ? 28 : 14, !shortPortrait);
                nextLabel.rectTransform.offsetMin = shortPortrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
                nextLabel.rectTransform.offsetMax = shortPortrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            }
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

        private static void SetType(Text label, int size, bool bestFit)
        {
            label.resizeTextForBestFit = bestFit;
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        private string CurrentPassageKey() =>
            $"{delivered}:{desk.CanPresentLivingPapers}:{desk.LastAction}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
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
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            title.font = dialogue.font = leaveLabel.font = font;
            // Give the pinned CJK face more room for dense glyphs; best-fit still wraps long replies.
            if (!portraitLayout)
                dialogue.resizeTextMaxSize = chinese ? 26 : 18;
            title.text = RpgUiLocalization.Get("m02.harbor_desk.title");
            string intro = M02HarborDeskDialogue.Introduction(desk, chinese);
            // On location the box reads the clerk's answer on its own, so the
            // player is not paged back through the opening after each
            // question; the card layout keeps the whole exchange.
            if (OnLocation && desk.LastAction.HasValue)
                dialogue.text = M02HarborDeskDialogue.Result(desk.LastAction.Value, chinese);
            else
                dialogue.text = intro + (desk.LastAction.HasValue
                    ? "\n\n" + M02HarborDeskDialogue.Result(desk.LastAction.Value, chinese)
                    : string.Empty);
            // M9: labels live in tools/localization/strings/m02_harbor_desk.json.
            string[] actionKeys =
            {
                "m02.harbor_desk.action.present_petition",
                "m02.harbor_desk.action.qi_que_ship",
                "m02.harbor_desk.action.lu_jun_escort",
                "m02.harbor_desk.action.transfer_list",
            };
            for (int i = 0; i < actionButtons.Length; i++)
            {
                actionLabels[i].font = font;
                actionLabels[i].text = RpgUiLocalization.Get(actionKeys[i]) +
                    (ActionAlreadyDiscussed((M02HarborDeskAction)i)
                        ? RpgUiLocalization.Get("m02.harbor_desk.action.discussed") : string.Empty);
                actionButtons[i].gameObject.SetActive(!delivered &&
                    (i != 0 || desk.CanPresentLivingPapers));
            }
            leaveLabel.text = RpgUiLocalization.Get("m02.harbor_desk.leave");
            leaveButton.gameObject.SetActive(!delivered);
            if (OnLocation)
                RefreshOnLocation(chinese);
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (OnLocation)
                RefreshVisibleChoiceColumn();
            if (!delivered)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                    PreferredFocusTarget);
        }

        // On location the harbor office door stays on screen behind the
        // desk scene: the card's backdrop and paper turn transparent, the
        // text and portrait move into a dark dialogue box along the bottom
        // and the topics and the way out into a column on the right, clear
        // of the player framed above the box. The card layout above is
        // left as it is; this only moves the same controls.
        private void BuildOnLocationLayout()
        {
            RpgUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
            dialogueBox = RpgUiTheme.CreateBorderedPanel(authoredView, "M02 harbor desk dialogue box",
                RpgUiTheme.DialogueBoxPosition, RpgUiTheme.DialogueBoxSize);
            portraitFrame = RpgUiTheme.CreateBorderedPanel(authoredView, "M02 harbor desk portrait frame",
                RpgUiTheme.DialoguePortraitPosition,
                RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                RpgUiTheme.DialoguePortraitColor);
            nameplate = RpgUiTheme.CreateBorderedPanel(authoredView, "M02 harbor desk nameplate",
                RpgUiTheme.NameplatePosition, RpgUiTheme.NameplateSize);
            int rows = actionButtons.Length + 1;
            choicePanel = RpgUiTheme.CreateBorderedPanel(authoredView, "M02 harbor desk choice panel",
                RpgUiTheme.ChoiceColumnPosition(rows), RpgUiTheme.ChoiceColumnSize(rows));
            Transform fill = choicePanel.transform.Find("M02 harbor desk choice panel fill");
            choicePanelFill = fill != null ? fill.GetComponent<Image>() : null;
            // The panels go behind the scene's own portrait, text and buttons
            // (right after the transparent paper).
            int sibling = 1;
            foreach (Image panel in new[] { dialogueBox, portraitFrame, nameplate, choicePanel })
                panel.transform.SetSiblingIndex(sibling++);

            Place(stageIcon.rectTransform, RpgUiTheme.DialoguePortraitPosition,
                RpgUiTheme.DialoguePortraitSize);
            Place(title.rectTransform, RpgUiTheme.NameplatePosition,
                RpgUiTheme.NameplateSize - new Vector2(16f, 2f));
            title.fontSize = title.resizeTextMaxSize = OnLocationTextSize;
            title.color = RpgUiTheme.NameplateTextColor;
            title.alignment = TextAnchor.MiddleLeft;
            // No action row under the text: the way out is the last row of
            // the column, so Han Qiao's opening has the box's full height.
            Place(dialogue.rectTransform, OnLocationTextAreaPosition, OnLocationTextArea);
            dialogue.fontSize = dialogue.resizeTextMaxSize = OnLocationTextSize;
            dialogue.resizeTextMinSize = OnLocationMinTextSize;
            dialogue.color = RpgUiTheme.DefaultPaperColor;
            dialogue.alignment = TextAnchor.UpperLeft;
            for (int i = 0; i < actionButtons.Length; i++)
                PlaceChoice(actionButtons[i], actionLabels[i], i, rows);
            PlaceChoice(leaveButton, leaveLabel, actionButtons.Length, rows);
            // Han Qiao's lines are read a page at a time at full size rather
            // than shrunk to fit the box.
            pager = RpgDialoguePager.AttachScene(dialogue, title, stageIcon, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Han Qiao", "韩峤");
            // Each spoken line gets its own page, so the nameplate and
            // portrait turn to Han Qiao while he speaks.
            pager.SpeakerPages = true;
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(actionButtons);
        }

        // The full height of the dialogue box beside the portrait.
        private static readonly Vector2 OnLocationTextArea = new Vector2(
            RpgUiTheme.DialogueTextSize.x, 162f);
        private static readonly Vector2 OnLocationTextAreaPosition = new Vector2(
            RpgUiTheme.DialogueTextPosition.x, -171f);

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void PlaceChoice(Button button, Text label, int row, int rows)
        {
            Place((RectTransform)button.transform, RpgUiTheme.ChoicePosition(row, rows),
                RpgUiTheme.ChoiceSize);
            label.fontSize = label.resizeTextMaxSize = 16;
        }

        // The box shows what Han Qiao says now: his opening, then his answer
        // to the topic just raised. The column fits the topics on offer plus
        // the way out, top to bottom, above the box.
        private void RefreshOnLocation(bool chinese)
        {
            if (portraitFrame != null)
                portraitFrame.gameObject.SetActive(stageIcon != null && stageIcon.gameObject.activeSelf);
            dialogue.fontSize = dialogue.resizeTextMaxSize = onLocationBodySize;
            if (desk.LastAction.HasValue)
                dialogue.text = M02HarborDeskDialogue.Result(desk.LastAction.Value, chinese);
        }

        private void RefreshVisibleChoiceColumn()
        {
            var rowsShown = new System.Collections.Generic.List<Button>(actionButtons.Length + 1);
            // The pager hides answer controls on earlier pages, but Leave stays
            // available. Size the backing to what is actually rendered.
            if (pager == null || !pager.HasMorePages)
            {
                foreach (Button button in actionButtons)
                    if (button.gameObject.activeSelf)
                        rowsShown.Add(button);
            }
            if (leaveButton.gameObject.activeSelf)
                rowsShown.Add(leaveButton);
            int rows = rowsShown.Count;
            // Keep the original right edge and bottom clear of the dialogue.
            // A phone-width viewport otherwise scales the 44-unit desktop rows
            // to about 15 pixels, making adjacent topics easy to confuse.
            bool portrait = onLocationBodySize == OnLocationPortraitTextSize;
            bool shortPortrait = onLocationShortPortraitLayout;
            float height = shortPortrait ? PhonePrimaryControlHeight : portrait ? PortraitChoiceHeight : RpgUiTheme.ChoiceHeight;
            float gap = shortPortrait ? 10f : portrait ? PortraitChoiceSpacing : RpgUiTheme.ChoiceSpacing;
            float pad = shortPortrait ? 14f : RpgUiTheme.ChoiceColumnPadding;
            float columnX = shortPortrait ? 0f : RpgUiTheme.ChoiceColumnX;
            float columnBottom = shortPortrait ? -296f : RpgUiTheme.ChoiceColumnBottom;
            float columnWidth = shortPortrait ? 872f : RpgUiTheme.ChoiceColumnSize(rows).x;
            float buttonWidth = shortPortrait ? 840f : RpgUiTheme.ChoiceSize.x;
            Vector2 size = new Vector2(columnWidth,
                rows * height + Mathf.Max(0, rows - 1) * gap + 2f * pad);
            if (choicePanel != null)
            {
                choicePanel.gameObject.SetActive(rows > 0);
                if (rows > 0)
                {
                    if (shortPortrait)
                    {
                        SetBorderedPanelRect(choicePanel, columnX,
                            columnBottom + size.y * 0.5f, size.x, size.y);
                    }
                    else
                    {
                        choicePanel.rectTransform.sizeDelta = size + new Vector2(
                            2f * RpgUiTheme.DialogueBorderWidth, 2f * RpgUiTheme.DialogueBorderWidth);
                        choicePanel.rectTransform.anchoredPosition = new Vector2(columnX,
                            columnBottom + size.y * 0.5f);
                        if (choicePanelFill != null)
                            choicePanelFill.rectTransform.sizeDelta = size;
                    }
                }
            }
            int labelSize = shortPortrait ? 26 : portrait ? PortraitChoiceTextSize : 16;
            foreach (Text label in actionLabels)
                label.fontSize = label.resizeTextMaxSize = labelSize;
            leaveLabel.fontSize = leaveLabel.resizeTextMaxSize = shortPortrait ? 28 : labelSize;

            float top = columnBottom + size.y - pad;
            for (int row = 0; row < rows; row++)
            {
                float y = top - height * 0.5f - row * (height + gap);
                Place((RectTransform)rowsShown[row].transform, new Vector2(columnX, y),
                    new Vector2(buttonWidth, height));
            }
        }

        private Sprite ResolveStageSprite()
        {
            if (delivered)
                return null;
            if (desk.LastAction.HasValue)
            {
                switch (desk.LastAction.Value)
                {
                    case M02HarborDeskAction.PresentLivingRegistration:
                        return RpgStoryArtResolver.ResolveM02OfficialSeal(artManifest);
                    case M02HarborDeskAction.AskAboutQiQueShip:
                        return RpgStoryArtResolver.ResolveM02LedgerSprite(artManifest);
                    case M02HarborDeskAction.AskAboutLuJunEscort:
                        return RpgStoryArtResolver.ResolveM03StandardSprite(false, 0, artManifest);
                    case M02HarborDeskAction.AssistTransferList:
                        return RpgStoryArtResolver.ResolveM07PassSprite(false, artManifest);
                    default:
                        return null;
                }
            }
            return desk.CanPresentLivingPapers
                ? RpgStoryArtResolver.ResolveM02DocumentSprite(false, artManifest)
                : RpgStoryArtResolver.ResolveM02OfficialSeal(artManifest);
        }

        private void Choose(M02HarborDeskAction action)
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            // UnityEvent.Invoke can still call an inactive button. Re-check
            // the domain gate to prevent a second or unauthorized stamp.
            if (action == M02HarborDeskAction.PresentLivingRegistration &&
                !desk.CanPresentLivingPapers)
                return;
            bool newlyDiscussed = desk.Act(action);
            Refresh();
            // The chosen button remains available to reread its dialogue, so
            // KeepDialogFocus intentionally keeps it selected. After a new
            // answer, shift a pad/keyboard user to the next unheard subject
            // without silently activating it or changing any story facts.
            if (newlyDiscussed && Application.isPlaying &&
                EventSystem.current != null && !EventSystem.current.alreadySelecting &&
                EventSystem.current.currentSelectedGameObject ==
                    actionButtons[(int)action].gameObject)
            {
                Button next = PreferredFocusTarget;
                if (next != null && next.gameObject.activeInHierarchy)
                    EventSystem.current.SetSelectedGameObject(next.gameObject);
            }
        }

        private void Leave()
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            // Lock against reentrant UGUI submits before persisting through the
            // host. A failed write must keep the harbor desk retryable instead
            // of discarding the player's stamped papers and discoveries.
            delivered = true;
            Refresh();
            try
            {
                desk.Finish(onFinished);
                onFinished = null;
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

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            onFinished = null;
            RpgUiLocalization.Changed -= Refresh;
            foreach (Button b in actionButtons)
                if (b != null)
                    b.onClick.RemoveAllListeners();
            if (leaveButton != null)
                leaveButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || authoredView == null || title == null ||
                dialogue == null || leaveButton == null || leaveLabel == null)
                return true;
            for (int i = 0; i < actionButtons.Length; i++)
            {
                if (actionButtons[i] == null || actionLabels[i] == null)
                    return true;
            }
            return false;
        }
    }
}
