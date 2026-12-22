using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Playable M01 dock meeting after West Lane. The player replies to Qi
    /// Que, accepts a cake, and freely compares three passage leads. This
    /// view does not award a vessel, register a pension or set voyage_path.
    /// </summary>
    public sealed class M01DockBriefingView : IDisposable
    {
        private readonly M01DockBriefing briefing;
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
        private readonly Button[] choices = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly Button advanceButton;
        private readonly Text advanceLabel;
        private readonly Image choicePanel;
        private Action onFinished;
        private const int OnLocationBodySize = 17;
        private const int OnLocationPortraitBodySize = 24;
        private const float NarrowPortraitAspect = 0.60f;
        private const float ShortPortraitMinAspect = 0.50f;
        private const float PhonePrimaryControlHeight = 136f;
        private int onLocationBodySize = OnLocationBodySize;
        private bool onLocationShortPortraitLayout;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool delivered;
        private bool disposed;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        public M01DockStage Stage => briefing.Stage;
        public M01VoyageLead? InspectedLead => briefing.InspectedLead;
        public RectTransform AuthoredPanel => authoredView;
        public Text Heading => heading;
        public Text Dialogue => dialogue;
        public Image StageIcon => stageIcon;
        public Button AdvanceButton => advanceButton;
        public bool IsDisposed => disposed || CanvasDestroyed();
        /// <summary>True when the scene plays over the live town instead of a paper card.</summary>
        private RpgDialoguePager pager;

        /// <summary>On location: reads the scene a page at a time (null on the card).</summary>
        public RpgDialoguePager Pager => pager;
        public bool OnLocation { get; }

        // When opening the route chart, prefer the first explorable lead.
        // Leaving is still allowed, but a repeated pad Submit must not
        // accidentally skip the offers without showing their choices.
        public Button PreferredFocusTarget
        {
            get
            {
                if (disposed || delivered || CanvasDestroyed())
                    return null;
                if (briefing.Stage == M01DockStage.AwaitingOpeningReply ||
                    briefing.Stage == M01DockStage.ReviewingRoutes)
                    return choices.Length > 0 && choices[0] != null ? choices[0] : null;
                return briefing.Stage == M01DockStage.OfferingCake && advanceButton != null
                    ? advanceButton : null;
            }
        }

        public M01DockBriefingView(Transform parent, Action onFinished, bool onLocation = false)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (onFinished == null)
                throw new ArgumentNullException(nameof(onFinished));
            this.onFinished = onFinished;
            briefing = new M01DockBriefing();
            briefing.Begin();
            artManifest = RpgPixelArtManifest.LoadDefault();

            OnLocation = onLocation;
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M01 dock briefing canvas", 122, out authoredView,
                new Color(0.05f, 0.07f, 0.08f, 0.98f));
            backdrop = canvasObject.transform.Find(
                "M01 dock briefing canvas backdrop") as RectTransform;
            paper = authoredView.Find(
                "M01 dock briefing canvas paper") as RectTransform;

            Color buttonColor = RpgUiTheme.CardButtonColor;
            if (onLocation)
            {
                // The warehouse door stays on screen behind the conversation:
                // a dialogue box along the bottom, replies on the right.
                RpgUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
                dialogueBox = RpgUiTheme.CreateBorderedPanel(authoredView, "M01 dock dialogue box",
                    RpgUiTheme.DialogueBoxPosition, RpgUiTheme.DialogueBoxSize);
                portraitFrame = RpgUiTheme.CreateBorderedPanel(authoredView, "M01 dock portrait frame",
                    RpgUiTheme.DialoguePortraitPosition,
                    RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    RpgUiTheme.DialoguePortraitColor);
                nameplate = RpgUiTheme.CreateBorderedPanel(authoredView, "M01 dock nameplate",
                    RpgUiTheme.NameplatePosition, RpgUiTheme.NameplateSize);
                choicePanel = RpgUiTheme.CreateBorderedPanel(authoredView,
                    "M01 dock choice panel",
                    RpgUiTheme.ChoiceColumnPosition(choices.Length),
                    RpgUiTheme.ChoiceColumnSize(choices.Length));
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M01 dock briefing stage icon",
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
                for (int i = 0; i < choices.Length; i++)
                {
                    int chosen = i;
                    choices[i] = RpgUiTheme.CreateButton(authoredView,
                        "M01 dock option " + i, RpgUiTheme.ChoicePosition(i, choices.Length),
                        RpgUiTheme.ChoiceSize, 16, out choiceLabels[i], buttonColor);
                    choices[i].onClick.AddListener(() => Choose(chosen));
                }
                advanceButton = RpgUiTheme.CreateButton(authoredView,
                    "M01 dock continue", RpgUiTheme.DialogueAdvancePosition,
                    RpgUiTheme.DialogueAdvanceSize, 16, out advanceLabel, buttonColor);
            }
            else
            {
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M01 dock briefing stage icon",
                    new Vector2(-346f, 76f), new Vector2(112f, 112f),
                    ResolveStageSprite());
                heading = RpgUiTheme.CreateLabel(authoredView, 25,
                    new Vector2(0f, 216f), new Vector2(830f, 50f));
                dialogue = RpgUiTheme.CreateLabel(authoredView, 20,
                    new Vector2(72f, 76f), new Vector2(686f, 235f));
                dialogue.alignment = TextAnchor.MiddleLeft;
                for (int i = 0; i < choices.Length; i++)
                {
                    int chosen = i;
                    choices[i] = RpgUiTheme.CreateButton(authoredView,
                        "M01 dock option " + i, new Vector2(0f, -72f - 59f * i),
                        new Vector2(820f, 48f), 17, out choiceLabels[i], buttonColor);
                    choices[i].onClick.AddListener(() => Choose(chosen));
                }
                advanceButton = RpgUiTheme.CreateButton(authoredView,
                    "M01 dock continue", new Vector2(0f, -227f),
                    new Vector2(440f, 45f), 17, out advanceLabel, buttonColor);
            }
            advanceButton.onClick.AddListener(Advance);
            LayoutForViewportAspect((float)Mathf.Max(Screen.width, 1) /
                Mathf.Max(Screen.height, 1));
            // On location the scene is read a page at a time at full size,
            // the nameplate following whoever speaks (RpgDialoguePager).
            if (OnLocation)
            {
                pager = RpgDialoguePager.AttachScene(dialogue, heading, stageIcon, OnPagerPageTurned, "Qi Que", "祁雀");
                // Each spoken line gets its own page so the nameplate and
                // portrait follow whoever is talking.
                pager.SpeakerPages = true;
                bool portrait = onLocationBodySize == OnLocationPortraitBodySize;
                pager.ReserveNextControlFooter = portrait && !onLocationShortPortraitLayout;
                ApplyOnLocationNextControlLayout(portrait, onLocationShortPortraitLayout);
                pager.HoldChoices(choices);
                pager.HoldChoices(advanceButton);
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
            // The dock scene can unload before its host disposes the panel.
            // Retire stale locale/focus callbacks instead of scaling dead UI.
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

                bool wasFinishedBeforeLayout = pager != null &&
                    lastPagerPassageKey != null &&
                    string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal) &&
                    !pager.IsReading;
                onLocationBodySize = bodySize;
                onLocationShortPortraitLayout = shortPortrait;
                ApplyOnLocationGeometry(shortPortrait, bodySize);
                ApplyOnLocationNextControlLayout(portrait, shortPortrait);
                if (pager != null)
                {
                    // In tall portrait the larger type must never run under the
                    // Next control; in short portrait Next hangs cleanly below
                    // the dialogue rect inside the taller dialogue box.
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
                backdrop.sizeDelta = new Vector2(950f, shortPortrait ? 1660f : portrait ? 1520f : 530f);
            authoredView.sizeDelta = new Vector2(960f, shortPortrait ? 1620f : portrait ? 1480f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, shortPortrait ? 1580f : portrait ? 1440f : 515f);

            if (stageIcon != null)
                SetRect(stageIcon.rectTransform, portrait ? -352f : -346f,
                    shortPortrait ? 690f : portrait ? 620f : 76f, 112f, 112f);

            SetRect(heading.rectTransform, portrait ? 74f : 0f,
                shortPortrait ? 690f : portrait ? 620f : 216f,
                portrait ? 692f : 830f, portrait ? 96f : 50f);
            SetType(heading, portrait ? 34 : 25);

            SetRect(dialogue.rectTransform, portrait ? 0f : 72f,
                shortPortrait ? 244f : portrait ? 240f : 76f,
                portrait ? 840f : 686f, shortPortrait ? 700f : portrait ? 590f : 235f);
            SetType(dialogue, portrait ? 27 : 20);
            dialogue.alignment = portrait ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;

            float choiceHeight = shortPortrait ? PhonePrimaryControlHeight : portrait ? 92f : 48f;
            for (int i = 0; i < choices.Length; i++)
            {
                float y = shortPortrait
                    ? -214f - i * 156f
                    : portrait ? -130f - i * 108f : -72f - 59f * i;
                SetRect((RectTransform)choices[i].transform, 0f, y,
                    portrait ? 840f : 820f, choiceHeight);
                SetType(choiceLabels[i], portrait ? 28 : 17);
            }

            SetRect((RectTransform)advanceButton.transform, 0f,
                shortPortrait ? -682f : portrait ? -520f : -227f,
                portrait ? 840f : 440f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 92f : 45f);
            SetType(advanceLabel, portrait ? 30 : 17);
        }

        private void ApplyOnLocationGeometry(bool shortPortrait, int bodySize)
        {
            if (shortPortrait)
            {
                // Short 16:9 phones (320x568) expand the on-location dialogue
                // box and stacked choice panel so every tap target clears 44 px
                // while leaving the upper warehouse band unobstructed.
                SetBorderedPanelRect(dialogueBox, 0f, -550f, 900f, 560f);
                SetBorderedPanelRect(portraitFrame, -382f, -370f, 102f, 102f);
                if (stageIcon != null)
                    SetRect(stageIcon.rectTransform, -382f, -370f, 96f, 96f);
                SetBorderedPanelRect(nameplate, -140f, -268f, 600f, 48f);
                SetRect(heading.rectTransform, -140f, -268f, 584f, 44f);
                heading.fontSize = heading.resizeTextMaxSize = OnLocationPortraitBodySize;

                SetRect(dialogue.rectTransform, 56f, -460f, 740f, 320f);
                dialogue.fontSize = dialogue.resizeTextMaxSize = bodySize;

                SetBorderedPanelRect(choicePanel, 0f, 17f, 872f, 472f);
                for (int i = 0; i < choices.Length; i++)
                {
                    SetRect((RectTransform)choices[i].transform, 0f, 169f - i * 152f,
                        840f, PhonePrimaryControlHeight);
                    choiceLabels[i].fontSize = choiceLabels[i].resizeTextMaxSize = 27;
                }
                SetRect((RectTransform)advanceButton.transform, 0f, -736f,
                    840f, PhonePrimaryControlHeight);
                advanceLabel.fontSize = advanceLabel.resizeTextMaxSize = 28;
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
                choiceLabels[i].fontSize = choiceLabels[i].resizeTextMaxSize = 16;
            }
            SetRect((RectTransform)advanceButton.transform, RpgUiTheme.DialogueAdvancePosition.x,
                RpgUiTheme.DialogueAdvancePosition.y, RpgUiTheme.DialogueAdvanceSize.x,
                RpgUiTheme.DialogueAdvanceSize.y);
            advanceLabel.fontSize = advanceLabel.resizeTextMaxSize = 16;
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

        private static void SetRect(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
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
                int size = shortPortrait ? 28 : portrait ? OnLocationPortraitBodySize : 14;
                nextLabel.resizeTextForBestFit = !portrait;
                nextLabel.fontSize = size;
                nextLabel.resizeTextMaxSize = size;
                nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
                nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            }
        }

        private static void SetType(Text label, int size)
        {
            label.resizeTextForBestFit = false;
            label.fontSize = size;
        }

        private string CurrentPassageKey() =>
            $"{briefing.Stage}:{briefing.InspectedLead}:{delivered}";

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
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            M01DockBeat beat = M01DockBriefingDialogue.Describe(briefing, chinese);
            heading.font = dialogue.font = advanceLabel.font = font;
            heading.text = RpgUiLocalization.Get("m01.dock.heading");
            // On location the pager starts over whenever the text changes, so
            // after asking about a route the box reads Qi Que's terms on their
            // own instead of paging back through her spreading the chart.
            if (OnLocation && briefing.Stage == M01DockStage.ReviewingRoutes &&
                briefing.InspectedLead.HasValue)
                dialogue.text = M01DockBriefing.TermsFor(briefing.InspectedLead.Value).Describe(chinese);
            else
                dialogue.text = beat.Text;
            bool anyChoice = false;
            for (int i = 0; i < choices.Length; i++)
            {
                bool active = !delivered && i < beat.Choices.Length;
                anyChoice |= active;
                choices[i].gameObject.SetActive(active);
                choiceLabels[i].font = font;
                choiceLabels[i].text = active ? beat.Choices[i] : string.Empty;
            }
            advanceLabel.text = briefing.Stage == M01DockStage.OfferingCake
                ? RpgUiLocalization.Get("m01.dock.action.take_cake")
                : RpgUiLocalization.Get("m01.dock.action.leave");
            advanceButton.gameObject.SetActive(!delivered && beat.CanContinue);
            if (pager != null)
            {
                string passageKey = CurrentPassageKey();
                bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
                if (!samePassage)
                    completedPassageKey = null;
                bool finishedCurrentPassage =
                    samePassage &&
                    (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                     !pager.IsReading);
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
                // used to leave a blank opaque plate over the warehouse.
                choicePanel.gameObject.SetActive(anyChoice && (pager == null || !pager.HasMorePages));
            }
            if (!delivered)
            {
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                    PreferredFocusTarget);
            }
        }

        private Sprite ResolveStageSprite()
        {
            if (delivered || briefing.Stage == M01DockStage.Complete)
                return null;
            switch (briefing.Stage)
            {
                case M01DockStage.AwaitingOpeningReply:
                    return RpgStoryArtResolver.ResolveM07CargoCrateSprite(false, artManifest);
                case M01DockStage.OfferingCake:
                    return RpgStoryArtResolver.ResolveM03TidalChartSprite(false, artManifest);
                case M01DockStage.ReviewingRoutes:
                    if (!briefing.InspectedLead.HasValue)
                        return RpgStoryArtResolver.ResolveM03TidalChartSprite(true, artManifest);
                    switch (briefing.InspectedLead.Value)
                    {
                        case M01VoyageLead.HanQiaoOfficialDock:
                            return RpgStoryArtResolver.ResolveM02OfficialSeal(artManifest);
                        case M01VoyageLead.LuJunOldGuard:
                            return RpgStoryArtResolver.ResolveM03StandardSprite(false, 0, artManifest);
                        case M01VoyageLead.QiQueMerchantRoute:
                            return RpgStoryArtResolver.ResolveM04LanternSprite(true, artManifest);
                        default:
                            return RpgStoryArtResolver.ResolveM03TidalChartSprite(true, artManifest);
                    }
                default:
                    return null;
            }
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
            if (index < 0 || index >= choices.Length)
                return;
            if (briefing.Stage == M01DockStage.AwaitingOpeningReply)
                briefing.Reply((M01DockReply)index);
            else if (briefing.Stage == M01DockStage.ReviewingRoutes)
                briefing.Inspect((M01VoyageLead)index);
            else
                return;
            Refresh();
        }

        private void Advance()
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (briefing.Stage == M01DockStage.OfferingCake)
            {
                briefing.ContinueAfterCake();
                Refresh();
                // KeepDialogFocus preserves an active selected control.
                // Continue remains active in ReviewingRoutes, so specifically
                // move keyboard/gamepad focus to the first route when the
                // player's last Submit came from Continue.
                EventSystem system = EventSystem.current;
                if (Application.isPlaying && system != null &&
                    !system.alreadySelecting &&
                    advanceButton != null &&
                    system.currentSelectedGameObject == advanceButton.gameObject &&
                    choices.Length > 0 && choices[0] != null &&
                    choices[0].gameObject.activeInHierarchy)
                    system.SetSelectedGameObject(choices[0].gameObject);
                return;
            }
            if (briefing.Stage != M01DockStage.ReviewingRoutes)
                return;
            // Lock against reentrant UGUI submits before handing off to the
            // scene host. A failed handoff must keep the route briefing
            // retryable rather than hiding the leave button.
            delivered = true;
            Refresh();
            try
            {
                briefing.EndConversation(onFinished);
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
            foreach (Button button in choices)
                if (button != null)
                    button.onClick.RemoveAllListeners();
            if (advanceButton != null)
                advanceButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || authoredView == null || heading == null ||
                dialogue == null || advanceButton == null || advanceLabel == null)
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
