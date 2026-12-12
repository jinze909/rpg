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
        private const float WideChoiceFirstY = -72f;
        private const float WideChoiceRowStep = 52f;
        private const float WideChoiceHeight = 44f;
        private int onLocationBodySize = OnLocationBodySize;
        private bool delivered;
        private bool disposed;
        private bool? portraitLayout;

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
                RpgUiTheme.CreateBorderedPanel(authoredView, "M01 West Lane dialogue box",
                    RpgUiTheme.DialogueBoxPosition, RpgUiTheme.DialogueBoxSize);
                portraitFrame = RpgUiTheme.CreateBorderedPanel(authoredView, "M01 West Lane portrait frame",
                    RpgUiTheme.DialoguePortraitPosition,
                    RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    RpgUiTheme.DialoguePortraitColor);
                RpgUiTheme.CreateBorderedPanel(authoredView, "M01 West Lane nameplate",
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
                pager = RpgDialoguePager.AttachScene(dialogue, heading, stageIcon, Refresh, "Xiaodou", "小豆", "Aunt Jiang", "姜婶", "蒋婶", "You", "你");
                // Each spoken line gets its own page so the nameplate and
                // portrait follow whoever is talking.
                pager.SpeakerPages = true;
                bool portrait = onLocationBodySize == OnLocationPortraitBodySize;
                pager.ReserveNextControlFooter = portrait;
                ApplyOnLocationNextControlLayout(portrait);
                pager.HoldChoices(choices);
                pager.HoldChoices(progressButton);
            }
            Refresh();
            RpgUiLocalization.Changed += Refresh;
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
            if (OnLocation)
            {
                int bodySize = aspect <= NarrowPortraitAspect
                    ? OnLocationPortraitBodySize : OnLocationBodySize;
                if (bodySize == onLocationBodySize)
                    return;

                onLocationBodySize = bodySize;
                dialogue.fontSize = dialogue.resizeTextMaxSize = bodySize;
                if (pager != null)
                {
                    // In portrait the larger type must never run under the Next
                    // control. Preserve the original canvas and desktop layout.
                    bool onLocationPortrait = bodySize == OnLocationPortraitBodySize;
                    pager.ReserveNextControlFooter = onLocationPortrait;
                    ApplyOnLocationNextControlLayout(onLocationPortrait);
                    Refresh();
                }
                return;
            }

            bool portrait = aspect <= NarrowPortraitAspect;
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, portrait ? 1840f : 530f);
            authoredView.sizeDelta = new Vector2(960f, portrait ? 1800f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, portrait ? 1760f : 515f);

            if (stageIcon != null)
                SetRect(stageIcon.rectTransform,
                    portrait ? -344f : -346f, portrait ? 770f : 69f,
                    portrait ? 120f : 112f, portrait ? 120f : 112f);

            SetRect(heading.rectTransform,
                portrait ? 72f : 0f, portrait ? 770f : 216f,
                portrait ? 680f : 845f, portrait ? 100f : 43f);
            SetType(heading, portrait ? 32 : 24, !portrait);

            LayoutCardDialogueAndProgress(portrait);
            dialogue.alignment = portrait ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            SetType(dialogue, portrait ? 26 : 19, !portrait);

            // The last wide choice must sit inside the paper, rather than hiding its bottom frame.
            for (int i = 0; i < choices.Length; i++)
            {
                SetRect((RectTransform)choices[i].transform,
                    0f, portrait ? -270f - 124f * i : WideChoiceFirstY - WideChoiceRowStep * i,
                    portrait ? 840f : 830f, portrait ? 104f : WideChoiceHeight);
                SetType(choiceLabels[i], portrait ? 28 : 17, !portrait);
            }

            SetType(progressLabel, portrait ? 30 : 17, !portrait);
        }

        private void LayoutCardDialogueAndProgress(bool portrait)
        {
            // Keep the two opening actions near the prose. Extend the reading area
            // at the iron box, with the next action below the previous hit zone.
            float bodyHeight = 232f;
            float bodyY = 69f;
            float progressY = -199f;
            if (portrait)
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
                portrait ? 840f : 360f, portrait ? 104f : 50f);
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private void ApplyOnLocationNextControlLayout(bool portrait)
        {
            if (pager == null || pager.NextButton == null)
                return;
            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(0.75f, 0.65f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait ? new Vector2(124f, 36f) : new Vector2(64f, 26f);
            var nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            if (nextLabel != null)
            {
                SetType(nextLabel, portrait ? OnLocationPortraitBodySize : 14, !portrait);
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

            if (!OnLocation && portraitLayout == true)
                LayoutCardDialogueAndProgress(portrait: true);
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = font;
            dialogue.font = font;
            progressLabel.font = font;
            heading.text = chinese ? "西巷 · 铁盒" : "WEST LANE · THE IRON BOX";

            foreach (Button choice in choices)
                choice.gameObject.SetActive(Stage == M01WestLaneStage.ChoosingPension);
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            progressButton.gameObject.SetActive(!delivered &&
                Stage != M01WestLaneStage.ChoosingPension);
            if (!delivered)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                    Stage == M01WestLaneStage.ChoosingPension ? choices[0] : progressButton);
            switch (Stage)
            {
                case M01WestLaneStage.AtDoor:
                    dialogue.text = chinese
                        ? "傍晚，西巷。两边的屋檐几乎碰在一起，头顶只剩一条发红的天。\n" +
                          "巷子最里头是姜婶家。院里晒着洗净的粗布衣裳，屋里飘出面汤的味道，有葱，有一点猪油。\n" +
                          "你站在门前。手抬起来，又放下。"
                        : "Dusk in West Lane. The eaves almost touch overhead, leaving a thin strip of red sky.\n" +
                          "Aunt Jiang's house is at the far end. Coarse laundry turns slowly on the line; noodle soup with scallion and a little lard drifts from inside.\n" +
                          "You stand at the door. You raise your hand, then lower it.";
                    progressLabel.text = chinese ? "上前敲门" : "Knock on the door";
                    break;
                case M01WestLaneStage.AtIronBox:
                    dialogue.text = (chinese
                        ? "你敲了三下。屋里的擀面声停了。\n" +
                          "门开了。姜婶手里还拿着擀面杖，看着你的脸，愣了很久。\n" +
                          "她慢慢弯下腰，把擀面杖轻轻放在地上，转身进屋，抱出一只铁盒，搁在院里的石桌上。\n" +
                          "小豆从门后探出头，身上还是那件太长的军服，袖子挽了三道。\n" +
                          "小豆（小声）：“"
                        : "You knock three times. The rolling pin inside goes quiet.\n" +
                          "The door opens. Aunt Jiang stands there, rolling pin still in hand, staring at your face for a long time.\n" +
                          "Slowly she bends and lays the rolling pin on the ground, gently, then goes inside and comes back with an iron box. She sets it on the stone table in the yard.\n" +
                          "Xiaodou peeks out from behind the door, still in that too-long uniform, sleeves rolled three times.\n" +
                          "Xiaodou: \"")
                        + M01HomecomingResponse.XiaodouGreeting(identity, xiaodouPrompted, chinese)
                        + (chinese
                            ? "”\n姜婶没答她。她用围裙擦了擦铁盒的盖子，往你面前推了推。"
                            : "\"\nAunt Jiang doesn't answer her. She wipes the lid with her apron and pushes the box toward you.");
                    progressLabel.text = chinese ? "打开铁盒" : "Open the iron box";
                    break;
                case M01WestLaneStage.ChoosingPension:
                    dialogue.text = chinese
                        ? "盒盖有点锈，掀起来吱了一声。里面是十二年的抚恤单据，一年一沓，用麻绳捆着。旁边一个小布包，压着一张字条，字写得歪：“万一人回来要还。”\n" +
                          "你数了数。盒子里的数，远远不够十二年发下来的总数。\n" +
                          "姜婶：“十二年，抚恤一直发到我手里。我用这笔钱养大了小豆，让她上了学堂。每个月留出一点搁在盒子里……只是还差得远。”\n" +
                          "姜婶：“这钱你不来要，官府的账房也得算。你要是公开了活人身份，抚恤当月停发，前十二年的还得按律追缴。小豆下个月的学堂费，就断了。”\n" +
                          "姜婶：“你要是急着出海救人，盒子里这点现钱拿去买船票；要是想留在临潮做个没有名字的活人，婶子给你留碗饭。你定。”"
                        : "The lid is rusty and squeaks as it opens. Inside are twelve years of pension slips, one bundle per year, tied with hemp string. Beside them, a small cloth purse pinned under a note in crooked, careful handwriting: \"To pay back if the person comes home.\"\n" +
                          "You count it. What's in the box is nowhere near twelve years of payments.\n" +
                          "Aunt Jiang: \"Twelve years the pension came to me. I raised Xiaodou on it and sent her to school. I put a little aside every month... it's still far short.\"\n" +
                          "Aunt Jiang: \"Even if you don't ask for it, the office clerks will. Come back to life on paper and the pension stops that month, and they'll want the twelve years back by law. Xiaodou's school fees stop next month.\"\n" +
                          "Aunt Jiang: \"If you're in a hurry to sail and save someone, take the cash for passage. If you'd rather stay in Linchao with no name, I'll keep a bowl of noodles for you. Your call.\"";
                    choiceLabels[0].text = chinese
                        ? "用真名登记，追缴的账我扛"
                        : "I'll register. The debt is mine.";
                    choiceLabels[1].text = chinese
                        ? "暂不登记，钱留给小豆交学费"
                        : "Stay off the books; keep her fees";
                    choiceLabels[2].text = chinese
                        ? "铁盒先别动，去问“失踪归还”"
                        : "Leave the box; ask Han Qiao first";
                    choiceLabels[3].text = chinese
                        ? "今晚定不了，改天再来"
                        : "I can't decide tonight.";
                    break;
                case M01WestLaneStage.Concluded:
                    dialogue.text = DecisionSummary(chinese);
                    progressLabel.text = chinese ? "去码头货栈" : "Go to the warehouse";
                    break;
                default:
                    throw new InvalidOperationException("Unknown West Lane scene stage.");
            }
            if (choicePanel != null)
            {
                // Choices are separate siblings. Hiding their controls alone
                // used to leave a blank opaque plate over West Lane while pages remain.
                pager?.Sync();
                choicePanel.gameObject.SetActive(Stage == M01WestLaneStage.ChoosingPension &&
                    (pager == null || !pager.HasMorePages));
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

        private string DecisionSummary(bool chinese)
        {
            if (!Decision.HasValue)
                throw new InvalidOperationException("The conclusion requires a pension choice.");
            switch (Decision.Value)
            {
                case M01PensionChoice.RegisterLivingIdentity:
                    return chinese
                        ? "你：“我用自己的真名去登记。追缴的账我来扛，不能让你们祖孙俩替我担欺瞒官府的罪名。”\n" +
                          "姜婶叹了口气，把铁盒塞进你怀里。\n" +
                          "姜婶：“拿去吧。人活着回来，比刻在石头上强。”"
                        : "You: \"I'll register under my real name. The repayment is mine to carry. You two shouldn't answer for hiding me.\"\n" +
                          "Aunt Jiang sighs and presses the iron box into your arms.\n" +
                          "Aunt Jiang: \"Take it. Coming home alive beats a name carved in stone.\"";
                case M01PensionChoice.KeepIdentityUnregistered:
                    string warning = M01HomecomingResponse.ConcealmentHasPublicWitnesses(identity, Decision.Value)
                        ? (chinese
                            ? "姜婶（往巷口看了一眼）：“今天那么多人回过头，你当心点。”"
                            : "Aunt Jiang glances toward the mouth of the lane.\nAunt Jiang: \"So many heads turned in the square today. Be careful.\"")
                        : string.Empty;
                    return (chinese
                        ? "你把铁盒合上，推了回去。\n" +
                          "你：“碑上那个人已经死了。这盒子你收好，留给小豆交学堂费。”\n" +
                          "姜婶愣了愣，眼圈发红。\n" +
                          "姜婶：“那你往后在街上走，把帽檐压低些。官府要是查实，这笔账还得算。你一直不去官署登记，韩大人那边的船也借不成。”"
                        : "You close the box and push it back.\n" +
                          "You: \"The one on the memorial is dead. Keep this for Xiaodou's school fees.\"\n" +
                          "Aunt Jiang stares at you, eyes reddening.\n" +
                          "Aunt Jiang: \"Then keep your hat brim low in the street. If the office ever proves it, the debt comes due all the same. And if you never register, Lord Han won't lend you a ship.\"")
                        + (warning.Length == 0 ? string.Empty : "\n" + warning);
                case M01PensionChoice.RequestMissingReturnReview:
                    return chinese
                        ? "你把手按在铁盒的盖子上，没有打开，也没有推回去。\n" +
                          "你：“先别动铁盒。明天我去找韩峤谈，看能不能改登记成‘失踪归还’，这笔抚恤当成迟到的补偿，慢慢清算。”\n" +
                          "姜婶：“官面上的字哪那么容易改？你要走这条路，怕是得先拿到能跟韩大人讲条件的把柄。”\n" +
                          "她嘴上这么说，手却把盒盖轻轻合上，又把那张字条往里塞了塞，免得被风吹走。\n" +
                          "姜婶：“面要坨了。吃了再走。”\n" +
                          "你在院里吃了一碗面。小豆坐在门槛上，一直看你吃，看你左手护着碗沿。她没问，你也没解释。"
                        : "You rest your hand on the lid. You don't open it, and you don't push it back.\n" +
                          "You: \"Leave the box for now. Tomorrow I'll talk to Han Qiao about changing my record to 'missing, returned', and settle the pension slowly as back pay.\"\n" +
                          "Aunt Jiang: \"Words on official paper don't change that easily. Go that way and you'll need something to bargain with Lord Han first.\"\n" +
                          "Even as she says it, she closes the lid gently and tucks the note further in so the wind won't take it.\n" +
                          "Aunt Jiang: \"The noodles are going soggy. Eat before you go.\"\n" +
                          "You eat a bowl in the yard. Xiaodou sits on the doorstep watching you eat, watching your left hand guard the rim of the bowl. She doesn't ask, and you don't explain.";
                case M01PensionChoice.LeaveWithoutDecision:
                    return chinese
                        ? "你站起身，没有碰那只铁盒。\n" +
                          "姜婶：“想不好，就先回去睡一觉。盒子在这儿，跑不了。”\n" +
                          "你走出院门的时候，小豆还扒着门框看你。"
                        : "You stand up without touching the iron box.\n" +
                          "Aunt Jiang: \"If you can't decide, go and sleep on it. The box isn't going anywhere.\"\n" +
                          "When you step out of the yard, Xiaodou is still holding the door frame, watching you.";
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
