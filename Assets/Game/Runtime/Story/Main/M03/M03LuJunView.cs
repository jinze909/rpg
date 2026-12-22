using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Optional playable M03 camp panel. Rendering reflects the exact
    /// state-machine gates. Host persists the completed choices through Makinom.
    ///
    /// With onLocation the conversation plays over the live old guard camp
    /// (OldGuardCampWorld): no paper card, a dark dialogue box along the
    /// bottom and a choice column on the right, clear of the player framed
    /// above the box. On location the host may also send the player to the
    /// informant's tent on foot (InformantWalk / ArriveAtInformant); the
    /// encounter state is exactly the one the informant button produces.
    /// </summary>
    public sealed class M03LuJunView : IDisposable
    {
        private readonly M03LuJunEncounter encounter;
        private readonly GameObject canvasObject;
        private readonly RectTransform authoredView;
        private readonly RectTransform backdrop;
        private readonly RectTransform paper;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image dialogueBox;
        private readonly Image portraitFrame;
        private readonly Image nameplate;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Button[] choices = new Button[5];
        private readonly Text[] choiceLabels = new Text[5];
        private readonly Button advance;
        private readonly Text advanceLabel;
        private readonly Button informantButton;
        private readonly Text informantLabel;
        private readonly Image choicePanel;
        private readonly Image choicePanelFill;
        private Action<M03LuJunEncounter> onFinished;
        private bool disposed;
        private bool delivered;
        private int rollCallBeat;
        private bool informantVisited;
        private bool showingInformant;
        private bool walkingToInformant;
        private int onLocationBodySize = OnLocationBodySize;
        private bool onLocationShortPortraitLayout;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;

        public M03LuJunEncounter Encounter => encounter;
        public RectTransform AuthoredPanel => authoredView;
        public Text HeadingText => heading;
        public Text Dialogue => dialogue;
        public Image StageIcon => stageIcon;
        public Button AdvanceButton => advance;
        public Button InformantButton => informantButton;
        public bool InformantVisited => informantVisited;
        public int RollCallBeat => rollCallBeat;
        public bool IsDisposed => disposed || CanvasDestroyed();
        /// <summary>True when the conversation plays over the live camp instead of a paper card.</summary>
        private RpgDialoguePager pager;

        /// <summary>On location: reads the scene a page at a time (null on the card).</summary>
        public RpgDialoguePager Pager => pager;
        public bool OnLocation { get; }
        /// <summary>True while the player walks to the informant's tent (the panel is hidden).</summary>
        public bool WalkingToInformant => walkingToInformant;

        /// <summary>
        /// On location only: start the walk to the informant's tent. Return
        /// true when a walk started; the panel then hides until the host calls
        /// ArriveAtInformant. Without a hook (or when it returns false) the
        /// informant button asks the informant directly, as on the card.
        /// </summary>
        public Func<bool> InformantWalk { get; set; }

        /// <summary>On location only: the player leaves the informant to rejoin the roll call.</summary>
        public Action InformantLeft { get; set; }

        private Button PreferredFocusTarget
        {
            get
            {
                if (disposed || delivered || CanvasDestroyed())
                    return null;
                if (advance.gameObject.activeInHierarchy)
                    return advance;
                foreach (Button option in choices)
                    if (option != null && option.gameObject.activeInHierarchy &&
                        option.IsActive() && option.IsInteractable())
                        return option;
                return null;
            }
        }

        public M03LuJunView(Transform parent, M02BridgeEvidence evidence,
            bool officialRegistrationEffective, Action<M03LuJunEncounter> onFinished,
            bool onLocation = false)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (onFinished == null) throw new ArgumentNullException(nameof(onFinished));
            encounter = new M03LuJunEncounter(evidence, officialRegistrationEffective);
            encounter.Begin();
            this.onFinished = onFinished;
            artManifest = RpgPixelArtManifest.LoadDefault();
            OnLocation = onLocation;
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M03 Lu Jun camp canvas", 126, out authoredView);
            backdrop = canvasObject.transform.Find(
                "M03 Lu Jun camp canvas backdrop") as RectTransform;
            paper = authoredView.Find(
                "M03 Lu Jun camp canvas paper") as RectTransform;
            if (onLocation)
            {
                // The camp stays on screen: no paper, a dialogue box along the
                // bottom and a choice column on the right, clear of the player.
                RpgUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
                dialogueBox = RpgUiTheme.CreateBorderedPanel(authoredView, "M03 Lu Jun dialogue box",
                    RpgUiTheme.DialogueBoxPosition, RpgUiTheme.DialogueBoxSize);
                portraitFrame = RpgUiTheme.CreateBorderedPanel(authoredView, "M03 Lu Jun portrait frame",
                    RpgUiTheme.DialoguePortraitPosition,
                    RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    RpgUiTheme.DialoguePortraitColor);
                nameplate = RpgUiTheme.CreateBorderedPanel(authoredView, "M03 Lu Jun nameplate",
                    RpgUiTheme.NameplatePosition, RpgUiTheme.NameplateSize);
                choicePanel = RpgUiTheme.CreateBorderedPanel(authoredView,
                    "M03 Lu Jun choice panel",
                    RpgUiTheme.ChoiceColumnPosition(choices.Length),
                    RpgUiTheme.ChoiceColumnSize(choices.Length));
                Transform fill = choicePanel.transform.Find("M03 Lu Jun choice panel fill");
                choicePanelFill = fill != null ? fill.GetComponent<Image>() : null;
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M03 Lu Jun stage icon",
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
                // Long roll-call and confession copy may shrink, but never
                // below a readable body size.
                dialogue.resizeTextMinSize = OnLocationMinTextSize;
                for (int i = 0; i < choices.Length; i++)
                {
                    int index = i;
                    choices[i] = RpgUiTheme.CreateButton(authoredView,
                        "M03 Lu Jun option " + i,
                        RpgUiTheme.ChoicePosition(i, choices.Length),
                        RpgUiTheme.ChoiceSize, 16, out choiceLabels[i]);
                    choices[i].onClick.AddListener(() => Choose(index));
                }
                advance = RpgUiTheme.CreateButton(authoredView,
                    "M03 Lu Jun advance", RpgUiTheme.DialogueAdvancePosition,
                    RpgUiTheme.DialogueAdvanceSize, 16, out advanceLabel);
                advance.onClick.AddListener(Advance);
                informantButton = RpgUiTheme.CreateButton(authoredView,
                    "M03 miner informant", OnLocationInformantPosition,
                    RpgUiTheme.DialogueAdvanceSize, 16, out informantLabel);
                informantButton.onClick.AddListener(PressInformant);
            }
            else
            {
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M03 Lu Jun stage icon",
                    new Vector2(-346f, 106f), new Vector2(112f, 112f),
                    ResolveStageSprite());
                heading = RpgUiTheme.CreateLabel(authoredView, 23,
                    new Vector2(0f, 218f), new Vector2(835f, 48f));
                dialogue = RpgUiTheme.CreateLabel(authoredView, 19,
                    new Vector2(72f, 106f), new Vector2(690f, 151f));
                dialogue.alignment = TextAnchor.MiddleLeft;
                for (int i = 0; i < choices.Length; i++)
                {
                    int index = i;
                    choices[i] = RpgUiTheme.CreateButton(authoredView,
                        "M03 Lu Jun option " + i, new Vector2(0f, -29f - i * 42f),
                        new Vector2(825f, 39f), 17, out choiceLabels[i]);
                    choices[i].onClick.AddListener(() => Choose(index));
                }
                advance = RpgUiTheme.CreateButton(authoredView,
                    "M03 Lu Jun advance", Vector2.zero,
                    new Vector2(405f, 38f), 17, out advanceLabel);
                advance.onClick.AddListener(Advance);
                informantButton = RpgUiTheme.CreateButton(authoredView,
                    "M03 miner informant", Vector2.zero,
                    new Vector2(400f, 38f), 17, out informantLabel);
                informantButton.onClick.AddListener(PressInformant);
            }
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            // On location the scene is read a page at a time at full size,
            // the nameplate following whoever speaks (RpgDialoguePager).
            if (OnLocation)
            {
                pager = RpgDialoguePager.AttachScene(dialogue, heading, stageIcon, Refresh, "Lu Jun", "陆钧", "A voice", "有人",
                    "Veteran", "老兵", "Informant", "线人", "You", "你");
                // Each spoken line gets its own page so the nameplate and
                // portrait follow whoever is talking.
                pager.SpeakerPages = true;
                bool portrait = onLocationBodySize == OnLocationPortraitBodySize;
                pager.ReserveNextControlFooter = portrait && !onLocationShortPortraitLayout;
                ApplyOnLocationNextControlLayout(portrait, onLocationShortPortraitLayout);
                pager.HoldChoices(choices);
                pager.HoldChoices(advance, informantButton);
            }
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        /// <summary>Smallest body text size on location (best fit never goes below it).</summary>
        public const int OnLocationMinTextSize = 14;
        private const int OnLocationBodySize = 18;
        private const int OnLocationPortraitBodySize = 24;
        private const float NarrowPortraitAspect = 0.60f;
        private const float ShortPortraitMinAspect = 0.50f;
        private const float PhonePrimaryControlHeight = 136f;
        private const float PortraitChoiceHeight = 96f;
        private const float PortraitChoiceSpacing = 10f;
        private const float PortraitVoyageChoiceWidth = 444f;
        private const int PortraitVoyageChoiceMinText = 30;

        // Without the action row (the answer stages) the text may use the
        // full height of the dialogue box: the confession and the voyage
        // terms are the longest copy.
        private static readonly Vector2 OnLocationTallTextSize = new Vector2(
            RpgUiTheme.DialogueTextSize.x, 162f);
        private static readonly Vector2 OnLocationTallTextPosition = new Vector2(
            RpgUiTheme.DialogueTextPosition.x, -171f);

        // On location the informant button shares the dialogue box's action
        // row, left of the advance button.
        private static Vector2 OnLocationInformantPosition =>
            RpgUiTheme.DialogueAdvancePosition -
            new Vector2(RpgUiTheme.DialogueAdvanceSize.x + 12f, 0f);

        public Button GetChoiceButton(int index)
        {
            if (index < 0 || index >= choices.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            return choices[index];
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed)
                return;
            // The scene owner can destroy the canvas before calling Dispose.
            // Detach the locale listener instead of laying out dead Unity UI.
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(authoredView, aspect);
            bool portrait = aspect <= NarrowPortraitAspect;
            bool shortPortrait = portrait && aspect > ShortPortraitMinAspect;
            if (!OnLocation)
            {
                ApplyCardLayout(portrait, shortPortrait);
                return;
            }

            int bodySize = portrait
                ? OnLocationPortraitBodySize : OnLocationBodySize;
            if (bodySize == onLocationBodySize && shortPortrait == onLocationShortPortraitLayout)
                return;

            bool preserveFinishedPager = pager != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal) &&
                !pager.IsReading;
            onLocationBodySize = bodySize;
            onLocationShortPortraitLayout = shortPortrait;
            ApplyOnLocationGeometry(shortPortrait, bodySize);
            // The active pager reflows from its reading anchor; the choices stay gated.
            if (pager != null)
            {
                // In tall portrait the larger type must never run under the Next
                // control. Short 16:9 portrait places a 44 px Next button below
                // the reading area inside the taller dialogue box.
                pager.ReserveNextControlFooter = portrait && !shortPortrait;
                ApplyOnLocationNextControlLayout(portrait, shortPortrait);
                Refresh(preserveFinishedPager);
            }
        }

        private void ApplyOnLocationGeometry(bool shortPortrait, int bodySize)
        {
            if (shortPortrait)
            {
                // Short 16:9 phones (320x568) expand the on-location dialogue
                // box and stacked choice panel so every tap target clears 44 px
                // while keeping the upper camp band visible.
                SetBorderedPanelRect(dialogueBox, 0f, -550f, 900f, 560f);
                SetBorderedPanelRect(portraitFrame, -382f, -370f, 102f, 102f);
                if (stageIcon != null)
                    SetRect(stageIcon.rectTransform, -382f, -370f, 96f, 96f);
                SetBorderedPanelRect(nameplate, -140f, -268f, 600f, 48f);
                SetRect(heading.rectTransform, -140f, -268f, 584f, 44f);
                heading.fontSize = heading.resizeTextMaxSize = OnLocationPortraitBodySize;

                SetRect(dialogue.rectTransform, 56f, -460f, 740f, 320f);
                dialogue.fontSize = dialogue.resizeTextMaxSize = bodySize;
                dialogue.resizeTextMinSize = OnLocationMinTextSize;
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

            dialogue.fontSize = dialogue.resizeTextMaxSize = bodySize;
            dialogue.resizeTextMinSize = OnLocationMinTextSize;

            SetRect((RectTransform)advance.transform, RpgUiTheme.DialogueAdvancePosition.x,
                RpgUiTheme.DialogueAdvancePosition.y, RpgUiTheme.DialogueAdvanceSize.x,
                RpgUiTheme.DialogueAdvanceSize.y);
            SetType(advanceLabel, 16, true);
            advanceLabel.resizeTextMinSize = 10;

            Vector2 informantPos = OnLocationInformantPosition;
            SetRect((RectTransform)informantButton.transform, informantPos.x, informantPos.y,
                RpgUiTheme.DialogueAdvanceSize.x, RpgUiTheme.DialogueAdvanceSize.y);
            SetType(informantLabel, 16, true);
            informantLabel.resizeTextMinSize = 10;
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
                SetType(nextLabel, size, !portrait);
                nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
                nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            }
        }

        private void ApplyCardLayout(bool portrait, bool shortPortrait)
        {
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f,
                    shortPortrait ? 1660f : portrait ? 1840f : 530f);
            authoredView.sizeDelta = new Vector2(960f,
                shortPortrait ? 1620f : portrait ? 1800f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f,
                    shortPortrait ? 1580f : portrait ? 1760f : 515f);

            if (stageIcon != null)
                SetRect(stageIcon.rectTransform,
                    portrait ? -344f : -346f,
                    shortPortrait ? 706f : portrait ? 770f : 106f,
                    shortPortrait ? 112f : portrait ? 120f : 112f,
                    shortPortrait ? 112f : portrait ? 120f : 112f);

            SetRect(heading.rectTransform,
                portrait ? 72f : 0f,
                shortPortrait ? 706f : portrait ? 770f : 218f,
                portrait ? 680f : 835f,
                portrait ? 100f : 48f);
            SetType(heading, shortPortrait ? 30 : portrait ? 32 : 23, !portrait);

            if (!portrait)
            {
                dialogue.resizeTextMinSize = 10;
                for (int i = 0; i < choices.Length; i++)
                {
                    ((RectTransform)choices[i].transform).sizeDelta = new Vector2(825f, 39f);
                    SetType(choiceLabels[i], 17, true);
                    choiceLabels[i].resizeTextMinSize = 10;
                }
                ((RectTransform)advance.transform).sizeDelta = new Vector2(405f, 38f);
                SetType(advanceLabel, 17, true);
                advanceLabel.resizeTextMinSize = 10;
                ((RectTransform)informantButton.transform).sizeDelta = new Vector2(400f, 38f);
                SetType(informantLabel, 17, true);
                informantLabel.resizeTextMinSize = 10;
            }
            if (heading.font != null)
                Refresh();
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
            $"{encounter.Stage}:{showingInformant}:{rollCallBeat}:{delivered}";

        public void Refresh() => Refresh(preserveFinishedPager: false);

        private void Refresh(bool preserveFinishedPager)
        {
            if (disposed || restoringFinishedPager) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (stageIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(stageIcon, ResolveStageSprite());
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = dialogue.font = advanceLabel.font = informantLabel.font = font;
            heading.text = showingInformant
                ? RpgUiLocalization.Get("m03.lu_jun.title.informant")
                : RpgUiLocalization.Get("m03.lu_jun.title.camp");
            dialogue.text = encounter.Stage == M03LuJunStage.VisitingVeterans
                ? (showingInformant ? M03LuJunCopy.MineInformantReport(chinese)
                    : M03LuJunCopy.RollCallMoment(rollCallBeat, chinese))
                : M03LuJunCopy.Narration(encounter, chinese);
            string[] options = M03LuJunCopy.Choices(encounter, chinese);
            bool keepStampNoticeTogether = OnLocation &&
                onLocationBodySize == OnLocationPortraitBodySize && encounter.Stage == M03LuJunStage.ChoosingVoyage;
            for (int i = 0; i < choices.Length; i++)
            {
                choiceLabels[i].font = font;
                string option = i < options.Length ? options[i] : string.Empty;
                // Keep the whole stamp prerequisite on its own line in each locale.
                var openingBracket = chinese ? '（' : '(';
                int stampNotice = keepStampNoticeTogether ? option.IndexOf(openingBracket) : -1;
                choiceLabels[i].text = stampNotice > 0
                    ? option.Substring(0, stampNotice).TrimEnd() + "\n" + option.Substring(stampNotice) : option;
                bool visible = i < options.Length && !delivered;
                bool eligible = visible &&
                    (encounter.Stage != M03LuJunStage.ChoosingVoyage ||
                     encounter.CanChoose((M03VoyageChoice)i));
                // Keep the stamped official routes visible as locked choices.
                // Players can discover the prerequisite without being granted
                // a voyage or bypassing M02's authoritative registration.
                choices[i].gameObject.SetActive(visible);
                choices[i].interactable = eligible;
            }
            advanceLabel.text = showingInformant
                ? RpgUiLocalization.Get("m03.lu_jun.action.return_to_roll")
                : rollCallBeat < 3
                    ? RpgUiLocalization.Get("m03.lu_jun.action.next_name")
                    : RpgUiLocalization.Get("m03.lu_jun.action.approach_lu_jun");
            bool atRollCall = !delivered &&
                encounter.Stage == M03LuJunStage.VisitingVeterans;
            if (OnLocation)
                RefreshOnLocation(atRollCall, options.Length, chinese, font);
            else if (portraitLayout)
                RefreshPortraitCard(atRollCall, options.Length, chinese, font);
            else
            {
                // The roll call has no choice rows: use that space for readable
                // fixed-size dialogue instead of shrinking long CJK copy to 10 pt.
                bool atConfession = encounter.Stage == M03LuJunStage.RespondingToConfession;
                // The three confession answers leave room below the original
                // card. Move them down and give the long account more height,
                // rather than forcing the entire speech into tiny best-fit text.
                // Reserve a bottom inset inside the paper border for all three answers.
                dialogue.resizeTextForBestFit = !atRollCall && !atConfession;
                float textHeight = atRollCall ? 240f : atConfession ? 300f : 151f;
                dialogue.rectTransform.sizeDelta = new Vector2(atConfession ? 716f : 690f, textHeight);
                dialogue.rectTransform.anchoredPosition = new Vector2(atConfession ? 78f : 72f,
                    181.5f - textHeight / 2f);
                dialogue.alignment = atRollCall || atConfession ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
                dialogue.horizontalOverflow = HorizontalWrapMode.Wrap;
                if (atConfession)
                    FitConfessionBody(chinese);
                else
                    dialogue.fontSize = 19;
                for (int i = 0; i < choices.Length; i++)
                    ((RectTransform)choices[i].transform).anchoredPosition =
                        new Vector2(0f, atConfession ? -146f - i * 41f : -29f - i * 42f);
                advance.gameObject.SetActive(atRollCall);
                informantLabel.font = font;
                informantLabel.text = RpgUiLocalization.Get("m03.lu_jun.action.ask_informant");
                informantButton.gameObject.SetActive(atRollCall && !informantVisited);
                // Share the existing bottom action row; never cover the story text.
                float footer = RpgUiTheme.CardFooterY(paper, 38f);
                ((RectTransform)informantButton.transform).anchoredPosition = new Vector2(-210f, footer);
                ((RectTransform)advance.transform).anchoredPosition = new Vector2(
                    informantButton.gameObject.activeSelf ? 210f : 0f, footer);
            }
            if (pager != null)
            {
                string passageKey = CurrentPassageKey();
                bool restoreFinishedPager =
                    string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal) &&
                    (preserveFinishedPager || !pager.IsReading);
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
                // The answer buttons are held by the pager until the final
                // page. Do not leave an empty backing over the live camp.
                choicePanel.gameObject.SetActive(!pager.HasMorePages && options.Length > 0 && !delivered);
            }
            if (!delivered)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, PreferredFocusTarget);
        }

        private void RefreshPortraitCard(bool atRollCall, int optionCount, bool chinese, Font font)
        {
            dialogue.alignment = TextAnchor.UpperLeft;
            dialogue.horizontalOverflow = HorizontalWrapMode.Wrap;
            if (shortPortraitLayout)
            {
                if (atRollCall)
                {
                    SetRect(dialogue.rectTransform, 0f, 94f, 840f, 1080f);
                    SetType(dialogue, 28, true);
                    dialogue.resizeTextMinSize = 24;
                }
                else if (optionCount > 3)
                {
                    SetRect(dialogue.rectTransform, 0f, 307f, 840f, 640f);
                    SetType(dialogue, 28, true);
                    dialogue.resizeTextMinSize = 24;
                    for (int i = 0; i < choices.Length; i++)
                    {
                        SetRect((RectTransform)choices[i].transform, 0f, -104f - 148f * i,
                            840f, PhonePrimaryControlHeight);
                        SetType(choiceLabels[i], 28, true);
                        choiceLabels[i].resizeTextMinSize = 24;
                    }
                }
                else
                {
                    SetRect(dialogue.rectTransform, 0f, 166f, 840f, 920f);
                    SetType(dialogue, 28, true);
                    dialogue.resizeTextMinSize = 24;
                    for (int i = 0; i < choices.Length; i++)
                    {
                        SetRect((RectTransform)choices[i].transform, 0f, -386f - 152f * i,
                            840f, PhonePrimaryControlHeight);
                        SetType(choiceLabels[i], 28, true);
                        choiceLabels[i].resizeTextMinSize = 24;
                    }
                }

                advance.gameObject.SetActive(atRollCall);
                SetRect((RectTransform)advance.transform, 0f, -690f, 840f, PhonePrimaryControlHeight);
                SetType(advanceLabel, 28, true);
                advanceLabel.resizeTextMinSize = 24;

                informantLabel.font = font;
                informantLabel.text = RpgUiLocalization.Get("m03.lu_jun.action.ask_informant");
                informantButton.gameObject.SetActive(atRollCall && !informantVisited);
                SetRect((RectTransform)informantButton.transform, 0f, -538f, 840f, PhonePrimaryControlHeight);
                SetType(informantLabel, 28, true);
                informantLabel.resizeTextMinSize = 24;
                return;
            }

            if (atRollCall)
            {
                SetRect(dialogue.rectTransform, 0f, 75f, 840f, 1210f);
                SetType(dialogue, 30, false);
            }
            else if (optionCount > 3)
            {
                SetRect(dialogue.rectTransform, 0f, 220f, 840f, 920f);
                SetType(dialogue, 30, false);
                for (int i = 0; i < choices.Length; i++)
                {
                    SetRect((RectTransform)choices[i].transform, 0f, -320f - 110f * i, 840f, 96f);
                    SetType(choiceLabels[i], 30, false);
                }
            }
            else
            {
                SetRect(dialogue.rectTransform, 0f, 125f, 840f, 1110f);
                SetType(dialogue, 30, false);
                for (int i = 0; i < choices.Length; i++)
                {
                    SetRect((RectTransform)choices[i].transform, 0f, -514f - 118f * i, 840f, 100f);
                    SetType(choiceLabels[i], 30, false);
                }
            }

            advance.gameObject.SetActive(atRollCall);
            SetRect((RectTransform)advance.transform, 0f, -750f, 840f, 104f);
            SetType(advanceLabel, 30, false);

            informantLabel.font = font;
            informantLabel.text = RpgUiLocalization.Get("m03.lu_jun.action.ask_informant");
            informantButton.gameObject.SetActive(atRollCall && !informantVisited);
            SetRect((RectTransform)informantButton.transform, 0f, -626f, 840f, 104f);
            SetType(informantLabel, 30, false);
        }

        // Page-break rules in the shared pager do not control physical lines
        // in this non-paged card. Do not let UGUI soft-wrap the measured Chinese
        // lines a second time, or it can put the same comma at the left edge.
        private const string ConfessionNoLineStart = "，。！？、；：）】》〉」』〕］｝”’…—";
        private const string ConfessionNoLineEnd = "（【《〈「『〔［｛“‘";

        private void FitConfessionBody(bool chinese)
        {
            string source = dialogue.text;
            var area = dialogue.rectTransform.rect;
            var settings = dialogue.GetGenerationSettings(area.size);
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            bool safeManualWrap = chinese && source.IndexOf('<') < 0 && source.IndexOf('\r') < 0;
            foreach (char c in source)
                if (char.IsSurrogate(c))
                    safeManualWrap = false;
            settings.horizontalOverflow = safeManualWrap ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            settings.scaleFactor = 1f;
            var generator = new TextGenerator();
            for (int size = 19; size >= 16; size--)
            {
                settings.fontSize = size;
                string measured = safeManualWrap ? WrapConfessionLines(source, area.width, generator, settings) : source;
                if (measured == null ||
                    (size != 16 && generator.GetPreferredHeight(measured, settings) > area.height + 0.5f))
                    continue;
                dialogue.fontSize = size;
                dialogue.horizontalOverflow = settings.horizontalOverflow;
                dialogue.text = measured;
                return;
            }
            // An unbreakable group or unsupported text keeps the original
            // rendering instead of dropping or splitting a source symbol.
            dialogue.fontSize = 16;
            dialogue.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private static string WrapConfessionLines(string source, float maxWidth,
            TextGenerator generator, TextGenerationSettings settings)
        {
            var layout = new StringBuilder(source.Length);
            var authoredLines = source.Split('\n');
            for (int lineIndex = 0; lineIndex < authoredLines.Length; lineIndex++)
            {
                if (lineIndex > 0)
                    layout.Append('\n');
                string line = authoredLines[lineIndex];
                for (int start = 0; start < line.Length;)
                {
                    int end = start + 1;
                    if (generator.GetPreferredWidth(line.Substring(start, 1), settings) > maxWidth)
                        return null;
                    while (end < line.Length &&
                        generator.GetPreferredWidth(line.Substring(start, end + 1 - start), settings) <= maxWidth)
                        end++;
                    while (end < line.Length && end > start + 1 &&
                        (ConfessionNoLineEnd.IndexOf(line[end - 1]) >= 0 ||
                         ConfessionNoLineStart.IndexOf(line[end]) >= 0))
                        end--;
                    if (end < line.Length && (ConfessionNoLineEnd.IndexOf(line[end - 1]) >= 0 ||
                        ConfessionNoLineStart.IndexOf(line[end]) >= 0))
                        return null;
                    if (start > 0)
                        layout.Append('\n');
                    layout.Append(line, start, end - start);
                    start = end;
                }
            }
            return layout.ToString();
        }

        // The dialogue box keeps the bottom band: text on the left, the
        // action row along its bottom edge, and the choice column sized to
        // the visible answers on the right above it.
        private void RefreshOnLocation(bool atRollCall, int optionCount, bool chinese, Font font)
        {
            int rows = 0;
            for (int i = 0; i < choices.Length; i++)
                if (choices[i].gameObject.activeSelf)
                    rows = i + 1;

            if (onLocationShortPortraitLayout)
            {
                const float shortChoiceWidth = 840f;
                const float shortPanelWidth = 872f;
                const float shortGap = 12f;
                const float shortPadding = 16f;
                const float shortBottom = -224f;
                int shortSlots = Mathf.Max(1, Mathf.Max(rows, optionCount));
                float PanelHeight(int count) =>
                    count * PhonePrimaryControlHeight + (count - 1) * shortGap + 2f * shortPadding;

                if (choicePanel != null)
                {
                    choicePanel.gameObject.SetActive(rows > 0);
                    if (rows > 0)
                    {
                        float height = PanelHeight(rows);
                        SetBorderedPanelRect(choicePanel, 0f, shortBottom + height * 0.5f,
                            shortPanelWidth, height);
                    }
                }
                float shortTop = shortBottom + PanelHeight(shortSlots);
                for (int i = 0; i < choices.Length; i++)
                {
                    SetRect((RectTransform)choices[i].transform, 0f,
                        shortTop - shortPadding - PhonePrimaryControlHeight * 0.5f -
                        i * (PhonePrimaryControlHeight + shortGap),
                        shortChoiceWidth, PhonePrimaryControlHeight);
                    var label = choiceLabels[i];
                    SetType(label, 27, true);
                    label.resizeTextMinSize = 24;
                }

                SetRect(dialogue.rectTransform, 56f, -460f, 740f, 320f);
                advance.gameObject.SetActive(atRollCall);
                informantLabel.font = font;
                informantLabel.text = InformantWalk != null
                    ? RpgUiLocalization.Get("m03.lu_jun.action.walk_to_informant")
                    : RpgUiLocalization.Get("m03.lu_jun.action.ask_informant");
                bool showInformant = atRollCall && !informantVisited && !walkingToInformant;
                informantButton.gameObject.SetActive(showInformant);
                if (showInformant)
                {
                    SetRect((RectTransform)informantButton.transform, -216f, -736f,
                        408f, PhonePrimaryControlHeight);
                    SetRect((RectTransform)advance.transform, 216f, -736f,
                        408f, PhonePrimaryControlHeight);
                }
                else
                {
                    SetRect((RectTransform)advance.transform, 0f, -736f,
                        840f, PhonePrimaryControlHeight);
                }
                SetType(advanceLabel, 27, true);
                advanceLabel.resizeTextMinSize = 24;
                SetType(informantLabel, 27, true);
                informantLabel.resizeTextMinSize = 24;
                return;
            }

            bool portrait = onLocationBodySize == OnLocationPortraitBodySize;
            int slots = Mathf.Max(1, Mathf.Max(rows, optionCount));
            float rowHeight = portrait ? PortraitChoiceHeight : RpgUiTheme.ChoiceHeight;
            float gap = portrait ? PortraitChoiceSpacing : RpgUiTheme.ChoiceSpacing;
            bool portraitVoyage = portrait && encounter.Stage == M03LuJunStage.ChoosingVoyage;
            float choiceWidth = portraitVoyage ? PortraitVoyageChoiceWidth : RpgUiTheme.ChoiceColumnWidth;
            // Keep the established right edge; use the empty centerward
            // space above the dialogue for longer ship names and stamp notices.
            float columnX = RpgUiTheme.ChoiceColumnX + (RpgUiTheme.ChoiceColumnWidth - choiceWidth) * 0.5f;
            Vector2 ColumnSize(int count) => new Vector2(
                choiceWidth + 2f * RpgUiTheme.ChoiceColumnPadding,
                count * rowHeight + (count - 1) * gap + 2f * RpgUiTheme.ChoiceColumnPadding);
            if (choicePanel != null)
            {
                choicePanel.gameObject.SetActive(rows > 0);
                if (rows > 0)
                {
                    Vector2 size = ColumnSize(rows);
                    choicePanel.rectTransform.sizeDelta = size + new Vector2(
                        2f * RpgUiTheme.DialogueBorderWidth, 2f * RpgUiTheme.DialogueBorderWidth);
                    choicePanel.rectTransform.anchoredPosition = new Vector2(columnX,
                        RpgUiTheme.ChoiceColumnBottom + size.y * 0.5f);
                    if (choicePanelFill != null)
                        choicePanelFill.rectTransform.sizeDelta = size;
                }
            }
            // Grow upward only; keep the column's original side and the
            // reserved gap above the dialogue, including the five ship choices.
            float top = RpgUiTheme.ChoiceColumnBottom + ColumnSize(slots).y;
            for (int i = 0; i < choices.Length; i++)
            {
                var rect = (RectTransform)choices[i].transform;
                rect.anchoredPosition = new Vector2(columnX,
                    top - RpgUiTheme.ChoiceColumnPadding - rowHeight * 0.5f - i * (rowHeight + gap));
                rect.sizeDelta = new Vector2(choiceWidth, rowHeight);
                var label = choiceLabels[i];
                label.fontSize = label.resizeTextMaxSize = portrait ? 34 : 16;
                label.resizeTextMinSize = portraitVoyage ? PortraitVoyageChoiceMinText : portrait ? 24 : 10;
            }
            advance.gameObject.SetActive(atRollCall);
            dialogue.rectTransform.sizeDelta = atRollCall
                ? RpgUiTheme.DialogueTextSize : OnLocationTallTextSize;
            dialogue.rectTransform.anchoredPosition = atRollCall
                ? RpgUiTheme.DialogueTextPosition : OnLocationTallTextPosition;
            informantLabel.font = font;
            informantLabel.text = InformantWalk != null
                ? RpgUiLocalization.Get("m03.lu_jun.action.walk_to_informant")
                : RpgUiLocalization.Get("m03.lu_jun.action.ask_informant");
            informantButton.gameObject.SetActive(atRollCall && !informantVisited && !walkingToInformant);
        }

        private Sprite ResolveStageSprite()
        {
            if (delivered || encounter.Stage == M03LuJunStage.Complete)
                return null;
            if (showingInformant &&
                encounter.Stage == M03LuJunStage.VisitingVeterans)
                return RpgStoryArtResolver.ResolveM03TidalChartSprite(true, artManifest);
            switch (encounter.Stage)
            {
                case M03LuJunStage.VisitingVeterans:
                    return rollCallBeat == 0
                        ? RpgStoryArtResolver.ResolveM03CampCoalsSprite(artManifest)
                        : RpgStoryArtResolver.ResolveM03LuJunSprite(true, artManifest);
                case M03LuJunStage.ChoosingOpening:
                    return RpgStoryArtResolver.ResolveM03LuJunSprite(false, artManifest);
                case M03LuJunStage.RespondingToConfession:
                    return RpgStoryArtResolver.ResolveM02EvidenceSprite(
                        M02BridgeEvidence.WarReportDraft, artManifest);
                case M03LuJunStage.ReplyingToSecrecyRequest:
                    return RpgStoryArtResolver.ResolveM03StandardSprite(false, 0, artManifest);
                case M03LuJunStage.ChoosingVoyage:
                    return RpgStoryArtResolver.ResolveM03TidalChartSprite(true, artManifest);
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
            switch (encounter.Stage)
            {
                case M03LuJunStage.ChoosingOpening:
                    if (index >= 3) return;
                    encounter.Ask((M03LuJunOpening)index);
                    break;
                case M03LuJunStage.RespondingToConfession:
                    if (index >= 3) return;
                    encounter.Respond((M03ConfessionResponse)index);
                    break;
                case M03LuJunStage.ReplyingToSecrecyRequest:
                    if (index >= 3) return;
                    encounter.AnswerSecrecy((M03SecrecyAnswer)(index + 1));
                    break;
                case M03LuJunStage.ChoosingVoyage:
                    if (!encounter.CanChoose((M03VoyageChoice)index)) return;
                    // Lock UGUI before host persistence to reject repeated
                    // or reentrant Submit. Retain the callback on failure.
                    delivered = true;
                    Refresh();
                    try
                    {
                        encounter.ChooseVoyage((M03VoyageChoice)index, onFinished);
                        onFinished = null;
                        // A successful host write can keep this camp view alive.
                        // Show the completed passage plan rather than leaving
                        // the pre-selection dialogue on screen.
                        Refresh();
                    }
                    catch
                    {
                        // The encounter has restored ChoosingVoyage and
                        // cleared its provisional choice for a safe retry.
                        if (!disposed)
                        {
                            delivered = false;
                            Refresh();
                        }
                        throw;
                    }
                    return;
                default:
                    return;
            }
            Refresh();
            FocusFirstActionAfterStageChange();
        }

        private void PressInformant()
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (encounter.Stage != M03LuJunStage.VisitingVeterans || informantVisited ||
                walkingToInformant)
                return;
            Func<bool> walk = OnLocation ? InformantWalk : null;
            if (walk != null)
            {
                // The informant is a place in the camp: hide the conversation
                // while the player walks to the tent. Block re-entry first.
                walkingToInformant = true;
                bool started;
                try
                {
                    started = walk();
                }
                catch
                {
                    walkingToInformant = false;
                    throw;
                }
                if (started && !disposed && !CanvasDestroyed())
                {
                    canvasObject.SetActive(false);
                    return;
                }
                walkingToInformant = false;
                if (disposed || CanvasDestroyed())
                    return;
            }
            AskInformant();
        }

        /// <summary>
        /// The host's walk reached the informant's tent: show the panel again
        /// with exactly the report the informant button gives on the card.
        /// </summary>
        public void ArriveAtInformant()
        {
            if (disposed || !walkingToInformant)
                return;
            walkingToInformant = false;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            canvasObject.SetActive(true);
            AskInformant();
        }

        /// <summary>The host could not finish the walk: show the roll call again unvisited.</summary>
        public void CancelInformantWalk()
        {
            if (disposed || !walkingToInformant)
                return;
            walkingToInformant = false;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            canvasObject.SetActive(true);
            Refresh();
        }

        private void AskInformant()
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (encounter.Stage != M03LuJunStage.VisitingVeterans || informantVisited)
                return;
            // The camp contact provides optional route context, not a stamped
            // registration, booked ship or shortcut past the three missing names.
            informantVisited = true;
            showingInformant = true;
            Refresh();
            FocusFirstActionAfterStageChange();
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
            if (encounter.Stage != M03LuJunStage.VisitingVeterans)
                return;
            if (showingInformant)
            {
                showingInformant = false;
                Refresh();
                FocusFirstActionAfterStageChange();
                // On location the scene cuts back from the tent to the
                // player's place in the front rank before the next name is
                // read; the host moves the player and cuts the camera.
                if (OnLocation)
                    InformantLeft?.Invoke();
                return;
            }
            // The third unanswered name must actually be heard before the
            // opening questions become available.
            if (rollCallBeat < 3)
                rollCallBeat++;
            else
                encounter.ObserveRollCall();
            Refresh();
            FocusFirstActionAfterStageChange();
        }

        // The same UGUI button index carries a different answer after each
        // dialogue stage. Retaining its focus can turn a second pad Submit
        // into an unintended ship booking rather than a deliberate choice.
        private void FocusFirstActionAfterStageChange()
        {
            if (disposed || CanvasDestroyed())
                return;
            EventSystem system = EventSystem.current;
            if (system == null || system.alreadySelecting)
                return;
            GameObject selected = system.currentSelectedGameObject;
            if (selected == null || !selected.transform.IsChildOf(canvasObject.transform))
                return;
            Button first = PreferredFocusTarget;
            if (first != null && first.gameObject.activeInHierarchy &&
                selected != first.gameObject)
                system.SetSelectedGameObject(first.gameObject);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onFinished = null;
            InformantWalk = null;
            InformantLeft = null;
            RpgUiLocalization.Changed -= Refresh;
            foreach (Button button in choices)
                if (button != null)
                    button.onClick.RemoveAllListeners();
            if (advance != null)
                advance.onClick.RemoveAllListeners();
            if (informantButton != null)
                informantButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || authoredView == null || heading == null ||
                dialogue == null || advance == null || advanceLabel == null ||
                informantButton == null || informantLabel == null)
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
