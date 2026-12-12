using System;
using GamingIsLove.Makinom;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The first playable M00 slice: inspect the memorial, observe Hao Lie's
    /// mother, and decide whether to prompt Xiaodou. Makinom stores only the
    /// two authored facts; transient scene presentation stays local.
    /// </summary>
    public sealed class M00MemorialSquare : MonoBehaviour
    {
        public const string OldWomanStoneKey = "rpg.story.m00.old-woman-stone";
        public const string XiaodouPromptedKey = "rpg.story.m00.xiaodou-prompted";

        private const float WalkSpeed = 175f;
        private const float LaneY = 12f;
        private const float ReachX = 40f;
        private const float ReachY = 28f;
        private const float StatueX = 70f;
        private const float OldWomanX = 210f;
        private const float StageX = -45f;
        private const float ChildForgetsAfter = 1.8f;

        private static readonly string[] StatueReactionEnglish =
        {
            "The nose is too straight.",
            "Who picked the cloak? I didn’t even have a blanket back then.",
            "Take it down.",
            "Who paid for this?"
        };
        private static readonly string[] StatueReactionChinese =
        {
            "鼻子雕得太直了。",
            "谁给挑的披风？我那会儿连被子都没有。",
            "拆了吧。",
            "这钱是谁捐的？"
        };
        // What the square does with each reaction (narration after the choice).
        private static readonly string[] StatueAftermathEnglish =
        {
            "You: “The nose is too straight.”\nA sugar-figure seller glances back, doesn’t follow, and goes back to calling his wares.",
            "You: “Who picked the cloak? I didn’t even have a blanket back then.”\nA child in the queue looks up at the statue, then at you.",
            "You: “Take it down.”\nThe sea wind carries it off. The children keep queuing to touch the stone.",
            "You: “Who paid for this?”\nNobody answers. The sugar-figure seller only calls louder."
        };
        private static readonly string[] StatueAftermathChinese =
        {
            "你：“鼻子雕得太直了。”\n旁边一个卖糖人的听见了，回头看你一眼，没听懂，又转回去吆喝。",
            "你：“谁给挑的披风？我那会儿连被子都没有。”\n排队的孩子抬头看看雕像，又看看你。",
            "你：“拆了吧。”\n话被海风吹散了。孩子们还在排队摸碑。",
            "你：“这钱是谁捐的？”\n没人回答。卖糖人吆喝得更响了。"
        };
        private static readonly string[] XiaodouChoiceEnglish =
        {
            "Step forward and prompt: “Who has spare rope?”",
            "Turn away and go look for someone.",
            "Stay where you are."
        };
        private static readonly string[] XiaodouChoiceChinese =
        {
            "上前提词：“谁带了多余的绳子。”",
            "绕开，去找人",
            "留在原地"
        };

        private Canvas canvas;
        private RectTransform authoredView;
        private float lastViewAspect = -1f;
        private Image playerImage;
        private RpgPixelArtManifest artManifest;
        private RpgHeroWalkCycle heroWalk;
        private Image oldWomanImage;
        private Image childImage;
        private Text narration;
        private Text instructions;
        private Text inscription;
        private Text childLine;
        private Text crowdLine;
        private Image stageDialoguePanel;
        private Button[] choices = new Button[4];
        private Button rollCallButton;
        private Image choicePanel;
        private Action onExit;
        private Image pauseOverlay;
        private Text pauseHeading;
        private Text pauseMessage;
        private Button pauseResume;
        private Text pauseResumeLabel;
        private Button pauseAudio;
        private Text pauseAudioLabel;
        private Button pauseTextSpeed;
        private Text pauseTextSpeedLabel;
        private Button pauseExit;
        private Text pauseExitLabel;
        private GameObject focusBeforePause;
        private bool uiContextBeforePause;
        private float pauseStartedAt;
        private int pauseOpenedFrame;
        private int exitConfirmFrame;
        private bool exitConfirmArmed;
        private Vector2 walker = new Vector2(-360f, 0f);
        private float stageStartedAt;
        private int phase;
        private int statueReaction = -1;
        private bool childForgotLine;
        private bool oldWomanStoneObserved;
        private bool xiaodouPrompted;
        private bool closing;
        private LinchaoSquareWorld townWorld;
        private Transform xiaodouEmoteTarget;
        private Text titleLabel;
        private Text subtitleLabel;
        private Image titlePlate;
        private Text controlsLabel;
        private RectTransform objectivePlate;
        private Image storyBox;
        private Image storyNameplate;
        private Text storyNameLabel;
        private Image storyPortraitFrame;
        private Image storyPortrait;
        private float titleShownAt = float.NegativeInfinity;
        private Vector2 beatOrigin;

        // ------------------------------------------------------------ HUD
        // M00 plays where the player walks, so its HUD keeps to the edges of
        // the authored 960x540 view like every on-location scene: a chapter
        // card that fades, a small objective plate top-right (over the choice
        // column, so whoever the player faces stays clear of both), the story box
        // (nameplate, portrait, narration and the stage line) along the
        // bottom, and the choice column on the right above it. While a choice
        // is open the camera slides the player left of the column.
        public static readonly Vector2 ChapterCardPosition = new Vector2(0f, 150f);
        public static readonly Vector2 ChapterCardSize = new Vector2(540f, 74f);
        public static readonly Vector2 ObjectivePlatePosition = new Vector2(280f, 228f);
        public static readonly Vector2 ObjectivePlateSize = new Vector2(380f, 58f);
        // The objective plate is HUD, so it keeps to the real top-right corner
        // of the screen, not of the 960x540 view: on 21:9 and 32:9 it no
        // longer sits inside the picture and on 4:3 or portrait it does not
        // hang over the square. At 16:9 this is ObjectivePlatePosition.
        public const float ObjectivePlateRightMargin = 10f;
        public const float ObjectivePlateTopMargin = 13f;
        private static readonly Vector2 NarrationPosition = new Vector2(56f, -116f);
        private static readonly Vector2 NarrationSize = new Vector2(740f, 58f);
        private static readonly Vector2 StageLinePanelPosition = new Vector2(56f, -186f);
        private static readonly Vector2 StageLinePanelSize = new Vector2(748f, 52f);
        private static readonly Color StageLineFill = new Color(0.09f, 0.12f, 0.13f, 1f);
        private static readonly Color MutedPaper = new Color(0.74f, 0.72f, 0.66f, 1f);
        public const float ChapterCardSeconds = 4.5f;
        private const float ChapterCardFadeSeconds = 0.8f;
        /// <summary>Stage pixels the player walks before a read beat steps aside.</summary>
        public const float StoryStepsAsideAfter = 90f;
        /// <summary>Camera shift (cells) right of the player while a choice is open.</summary>
        public const float ChoiceFocusShift = 3f;
        /// <summary>Camera drop below the player while a choice is open (keeps the stage in view).</summary>
        public const float ChoiceFocusDrop = 0.6f;

        // 0: approach statue; 1: statue reaction; 2: approach old woman;
        // 3: approach Xiaodou; 4: prompt/leave/stay choice; 5: before roll call; 6: continuation.
        public int Phase => phase;
        public Vector2 WalkerPosition => walker;
        public LinchaoSquareWorld TownWorld => townWorld;
        /// <summary>True when the player can roam the plaza instead of one lane.</summary>
        public bool FreeRoam => townWorld != null && townWorld.Map != null && townWorld.Map.HasWalkMask;
        public bool OldWomanStoneObserved => oldWomanStoneObserved;
        public bool XiaodouPrompted => xiaodouPrompted;
        public int StatueReaction => statueReaction;
        public string ChildLineText => childLine != null ? childLine.text : string.Empty;
        public string CurrentNarration => narration != null ? narration.text : string.Empty;
        public string CurrentInstructions => instructions != null ? instructions.text : string.Empty;
        public bool CanInspectStatue => phase == 0 && WithinReach(StatueX);
        public bool CanInspectOldWoman => phase == 2 && WithinReach(OldWomanX);
        public bool CanPromptChild => phase == 3 && childForgotLine && WithinReach(StageX);

        public void Begin(Action exitAction)
        {
            if (canvas != null)
                throw new InvalidOperationException("M00 memorial square has already begun.");
            onExit = exitAction;
            phase = 0;
            RpgInputAdapter.EnsureEventSystem(transform);
            RpgInputAdapter.SetGameplayContext();
            BuildScene();
            RefreshObjective();
        }

        private void BuildScene()
        {
            artManifest = RpgPixelArtManifest.LoadDefault();
            canvas = RpgUiTheme.CreateScreenCanvas(transform, "M00 memorial square canvas", 90);

            // Fit the authored 960x540 logical scene inside portrait and ultrawide
            // viewports without changing player motion or Makinom facts.
            var viewObject = new GameObject("M00 responsive authored view",
                typeof(RectTransform));
            viewObject.transform.SetParent(canvas.transform, false);
            authoredView = (RectTransform)viewObject.transform;
            authoredView.anchorMin = authoredView.anchorMax = new Vector2(0.5f, 0.5f);
            authoredView.anchoredPosition = Vector2.zero;
            authoredView.sizeDelta = new Vector2(960f, 540f);

            Panel(authoredView, "M00 daylight harbor sky",
                Vector2.zero, new Vector2(960f, 540f),
                new Color(0.69f, 0.78f, 0.77f));
            TiledArt("M00 distant harbor water", new Vector2(0f, 34f),
                new Vector2(960f, 115f), artManifest?.M00DayWater);
            TiledArt("M00 memorial square paving", new Vector2(0f, -112f),
                new Vector2(960f, 220f), artManifest?.M00SquarePaving);

            // The polished memorial stone and the statue remain visible from
            // the start. The epitaph is revealed only after a real approach.
            RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, "M00 memorial stone",
                new Vector2(StatueX, 29f), new Vector2(96f, 96f), artManifest?.M00MemorialStele);
            RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, "M00 memorial statue",
                new Vector2(StatueX, 87f), new Vector2(64f, 64f), artManifest?.M00MemorialStatue);

            var actorSize = new Vector2(32f, 48f);
            oldWomanImage = RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView,
                "M00 old woman wiping Hao Lie’s name", new Vector2(OldWomanX, LaneY),
                actorSize, artManifest?.M00MemorialWoman);
            // The blue-cuffed former soldiers watch from the crowd edge.
            RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, "M00 blue-cuffed watcher left",
                new Vector2(-275f, LaneY), actorSize, artManifest?.M00Veteran);
            Image rightWatcher = RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView,
                "M00 blue-cuffed watcher right", new Vector2(-230f, LaneY),
                actorSize, artManifest?.M00Veteran);
            rightWatcher.color = new Color(0.88f, 0.93f, 0.95f);

            RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, "M00 small stage",
                new Vector2(StageX, 23f), new Vector2(96f, 96f), artManifest?.M00SmallStage);
            childImage = RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView,
                "M00 Xiaodou in oversized uniform", new Vector2(StageX, 62f),
                actorSize, artManifest?.M00Xiaodou);
            playerImage = RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, "M00 player",
                new Vector2(walker.x, LaneY), actorSize, artManifest?.FerryGuideIdle);

            BuildChapterCard();
            BuildObjectivePlate();
            BuildStoryBox();
            BuildChoiceColumn();
            RefreshViewLayout();
            AttachTownWorld();
        }

        // The town is presentation plus a walk mask. If it cannot be built,
        // M00 keeps its flat stage and its single promenade lane.
        private void AttachTownWorld()
        {
            try
            {
                townWorld = LinchaoSquareWorld.Attach(this, authoredView);
            }
            catch (Exception error)
            {
                townWorld = null;
                Debug.LogWarning("M00 keeps its flat stage; the Linchao world failed to build: " + error);
            }
        }

        private void BuildChapterCard()
        {
            titlePlate = RpgUiTheme.CreateBorderedPanel(authoredView, "M00 title backing",
                ChapterCardPosition, ChapterCardSize);
            titleLabel = Label(authoredView,
                Copy("Your Name Carved in Stone", "你的名字刻在石头上"),
                27, RpgUiTheme.NameplateTextColor, ChapterCardPosition + new Vector2(0f, 12f),
                new Vector2(ChapterCardSize.x - 24f, 36f));
            titleLabel.gameObject.name = "M00 chapter title";
            subtitleLabel = Label(authoredView,
                Copy("Twelve years later · Linchao Harbor Memorial Day", "十二年后 · 临潮港纪念日"),
                15, RpgUiTheme.DefaultPaperColor, ChapterCardPosition + new Vector2(0f, -19f),
                new Vector2(ChapterCardSize.x - 24f, 24f));
            subtitleLabel.gameObject.name = "M00 chapter subtitle";
            titleShownAt = Time.unscaledTime;
        }

        private void BuildObjectivePlate()
        {
            Image plate = RpgUiTheme.CreateBorderedPanel(authoredView, "M00 objective plate",
                ObjectivePlatePosition, ObjectivePlateSize);
            plate.raycastTarget = false;
            objectivePlate = plate.rectTransform;
            instructions = Label(authoredView, "", 14, RpgUiTheme.NameplateTextColor,
                ObjectivePlatePosition + new Vector2(0f, 8f), new Vector2(ObjectivePlateSize.x - 20f, 34f));
            instructions.gameObject.name = "M00 objective";
            instructions.alignment = TextAnchor.MiddleLeft;
            instructions.resizeTextMinSize = 11;
            controlsLabel = Label(authoredView, "", 11, MutedPaper,
                ObjectivePlatePosition + new Vector2(0f, -18f), new Vector2(ObjectivePlateSize.x - 20f, 16f));
            controlsLabel.gameObject.name = "M00 objective controls";
            controlsLabel.alignment = TextAnchor.MiddleLeft;
            controlsLabel.resizeTextMinSize = 10;
        }

        private void BuildStoryBox()
        {
            storyBox = RpgUiTheme.CreateBorderedPanel(authoredView, "M00 story box",
                RpgUiTheme.DialogueBoxPosition, RpgUiTheme.DialogueBoxSize);
            storyPortraitFrame = RpgUiTheme.CreateBorderedPanel(authoredView, "M00 story portrait frame",
                RpgUiTheme.DialoguePortraitPosition,
                RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                RpgUiTheme.DialoguePortraitColor);
            storyPortrait = RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, "M00 story portrait",
                RpgUiTheme.DialoguePortraitPosition, RpgUiTheme.DialoguePortraitSize,
                artManifest?.M00MemorialStele);
            storyNameplate = RpgUiTheme.CreateBorderedPanel(authoredView, "M00 story nameplate",
                RpgUiTheme.NameplatePosition, RpgUiTheme.NameplateSize);
            storyNameLabel = Label(authoredView, "", 16, RpgUiTheme.NameplateTextColor,
                RpgUiTheme.NameplatePosition, RpgUiTheme.NameplateSize - new Vector2(16f, 2f));
            storyNameLabel.gameObject.name = "M00 story name";
            storyNameLabel.alignment = TextAnchor.MiddleLeft;

            narration = Label(authoredView,
                Copy("Daytime. Linchao Harbor. The sea wind carries a vendor’s call for “hero sugar figures.” Children line up to touch the memorial; one patch of stone has been polished bright.",
                    "白天。临潮港。海风里有人叫卖“英雄糖人”。孩子们排着队，摸石碑上刻的字，那一块已经摸得发亮。"),
                16, RpgUiTheme.DefaultPaperColor, NarrationPosition, NarrationSize);
            narration.gameObject.name = "M00 scene narration";
            narration.alignment = TextAnchor.UpperLeft;
            inscription = Label(authoredView, "", 16, RpgUiTheme.DefaultPaperColor,
                NarrationPosition, NarrationSize);
            inscription.gameObject.name = "M00 memorial inscription";
            inscription.alignment = TextAnchor.UpperLeft;
            inscription.gameObject.SetActive(false);

            // Xiaodou's stage line and the crowd's reaction share one inset
            // strip under the narration, each on its own line.
            stageDialoguePanel = Panel(authoredView, "M00 stage dialogue panel",
                StageLinePanelPosition, StageLinePanelSize, RpgUiTheme.DialogueBorderColor * 0.6f);
            Panel(stageDialoguePanel.rectTransform, "M00 stage dialogue backing",
                Vector2.zero, StageLinePanelSize - new Vector2(2f, 2f), StageLineFill);
            stageDialoguePanel.gameObject.SetActive(false);
            childLine = Label(authoredView, "", 16, RpgUiTheme.DefaultPaperColor,
                StageLinePanelPosition + new Vector2(0f, 11f), new Vector2(StageLinePanelSize.x - 24f, 22f));
            childLine.gameObject.name = "M00 Xiaodou stage line";
            childLine.alignment = TextAnchor.MiddleLeft;
            childLine.gameObject.SetActive(false);
            crowdLine = Label(authoredView, "", 13, MutedPaper,
                StageLinePanelPosition + new Vector2(0f, -13f), new Vector2(StageLinePanelSize.x - 24f, 18f));
            crowdLine.gameObject.name = "M00 crowd reaction";
            crowdLine.alignment = TextAnchor.MiddleLeft;
            crowdLine.gameObject.SetActive(false);
            ShowStory(Copy("Linchao Harbor · Memorial Day", "临潮港 · 纪念日"), artManifest?.M00MemorialStele);
        }

        private void BuildChoiceColumn()
        {
            int rows = choices.Length;
            choicePanel = RpgUiTheme.CreateBorderedPanel(authoredView, "M00 choice panel",
                RpgUiTheme.ChoiceColumnPosition(rows), RpgUiTheme.ChoiceColumnSize(rows));
            choicePanel.gameObject.SetActive(false);
            for (int i = 0; i < rows; i++)
            {
                int index = i;
                choices[i] = RpgUiTheme.CreateButton(authoredView, "M00 choice " + i,
                    RpgUiTheme.ChoicePosition(i, rows), RpgUiTheme.ChoiceSize, 15, out Text caption);
                caption.font = RpgUiLocalization.PresentationFont(caption.font);
                caption.resizeTextMinSize = 11;
                HighlightSelection(choices[i]);
                choices[i].onClick.AddListener(() => SelectChoice(index));
                choices[i].gameObject.AddComponent<RpgActionMenuCancelHandler>().Initialize(OpenPause);
                choices[i].gameObject.SetActive(false);
            }
            rollCallButton = RpgUiTheme.CreateButton(authoredView, "M00 begin roll call",
                RpgUiTheme.ChoicePosition(0, 1), RpgUiTheme.ChoiceSize, 16, out Text rollCaption);
            rollCaption.font = RpgUiLocalization.PresentationFont(rollCaption.font);
            rollCaption.text = Copy("Go to the stone for the roll call", "到碑前听点名");
            HighlightSelection(rollCallButton);
            rollCallButton.onClick.AddListener(BeginRollCall);
            rollCallButton.gameObject.AddComponent<RpgActionMenuCancelHandler>().Initialize(OpenPause);
            rollCallButton.gameObject.SetActive(false);
        }

        // The theme's button tint already glows brass on focus
        // (RpgUiTheme.ButtonTint); keep pad navigation automatic.
        private static void HighlightSelection(Button button)
        {
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
        }

        // Size the choice column to the rows it shows (the roll call is one).
        private void FitChoiceColumn(int rows)
        {
            var rect = choicePanel.rectTransform;
            Vector2 inner = RpgUiTheme.ChoiceColumnSize(rows);
            rect.anchoredPosition = RpgUiTheme.ChoiceColumnPosition(rows);
            rect.sizeDelta = inner + new Vector2(2f * RpgUiTheme.DialogueBorderWidth,
                2f * RpgUiTheme.DialogueBorderWidth);
            var fill = (RectTransform)rect.Find("M00 choice panel fill");
            if (fill != null)
                fill.sizeDelta = inner;
            for (int i = 0; i < choices.Length; i++)
                ((RectTransform)choices[i].transform).anchoredPosition =
                    RpgUiTheme.ChoicePosition(i, rows);
        }

        /// <summary>Show a read beat in the story box: who or where it is, and its picture.</summary>
        private void ShowStory(string name, Sprite portrait)
        {
            beatOrigin = walker;
            SetStoryVisible(true);
            if (storyNameLabel != null)
                storyNameLabel.text = name;
            if (storyPortrait != null && portrait != null)
                RpgStoryArtResolver.ApplyPixelSprite(storyPortrait, portrait);
        }

        private void SetStoryVisible(bool visible)
        {
            foreach (Graphic part in new Graphic[]
                     {
                         storyBox, storyPortraitFrame, storyPortrait, storyNameplate, storyNameLabel,
                     })
                if (part != null && part.gameObject.activeSelf != visible)
                    part.gameObject.SetActive(visible);
            Text body = phase == 1 ? inscription : narration;
            if (body != null && body.gameObject.activeSelf != visible)
                body.gameObject.SetActive(visible);
        }

        /// <summary>Whether the story box is on screen (a read beat or the stage).</summary>
        public bool StoryBoxVisible => storyBox != null && storyBox.gameObject.activeSelf;

        /// <summary>Whether the chapter title card is still on screen.</summary>
        public bool ChapterCardVisible => titlePlate != null && titlePlate.gameObject.activeSelf;

        // The chapter card fades after a few seconds, or at once when the
        // first beat needs the top of the screen.
        private void UpdateChapterCard(bool dismiss)
        {
            if (titlePlate == null || !titlePlate.gameObject.activeSelf)
                return;
            float age = Time.unscaledTime - titleShownAt;
            float alpha = dismiss ? 0f
                : Mathf.Clamp01(1f - (age - ChapterCardSeconds) / ChapterCardFadeSeconds);
            if (alpha <= 0f)
            {
                foreach (Graphic part in new Graphic[] { titlePlate, titleLabel, subtitleLabel })
                    if (part != null)
                        part.gameObject.SetActive(false);
                return;
            }
            titlePlate.canvasRenderer.SetAlpha(alpha);
            foreach (Transform child in titlePlate.transform)
            {
                Graphic graphic = child.GetComponent<Graphic>();
                if (graphic != null)
                    graphic.canvasRenderer.SetAlpha(alpha);
            }
            titleLabel.canvasRenderer.SetAlpha(alpha);
            subtitleLabel.canvasRenderer.SetAlpha(alpha);
        }

        // While a choice is open the camera slides right so the player and
        // whoever they face stand left of the choice column.
        private void FrameForChoice(bool open)
        {
            if (townWorld == null || townWorld.IsDisposed)
                return;
            if (open)
                townWorld.FrameForScene(ChoiceFocusDrop, ChoiceFocusShift);
            else
                townWorld.FrameForScene(null);
        }

        // Free roam across the plaza: the walker stays in the scene's stage
        // coordinates, slides along blocked cells (stalls, houses, the stage
        // platform, the quay edge) and never leaves the walkable town.
        private Vector2 MoveWalker(Vector2 delta)
        {
            if (!FreeRoam)
                return new Vector2(
                    Mathf.Clamp(walker.x + delta.x, -430f, 430f),
                    Mathf.Clamp(walker.y + delta.y, -42f, 42f));
            Vector2 target = walker + delta;
            if (WalkableAt(target))
                return target;
            var alongX = new Vector2(target.x, walker.y);
            if (delta.x != 0f && WalkableAt(alongX))
                return alongX;
            var alongY = new Vector2(walker.x, target.y);
            if (delta.y != 0f && WalkableAt(alongY))
                return alongY;
            return walker;
        }

        // The walker is offset from the stage lane; the player stands at
        // (walker.x, LaneY + walker.y) in stage coordinates.
        private bool WalkableAt(Vector2 walkerPoint) =>
            townWorld.IsWalkableStage(new Vector2(walkerPoint.x, LaneY + walkerPoint.y));

        /// <summary>Whether the player may stand at this walker position (tests and tools).</summary>
        public bool CanStandAt(Vector2 walkerPoint) =>
            !FreeRoam
                ? Mathf.Abs(walkerPoint.x) <= 430f && Mathf.Abs(walkerPoint.y) <= 42f
                : WalkableAt(walkerPoint);

        private void TiledArt(string name, Vector2 position, Vector2 size, Sprite tile)
        {
            Image image = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authoredView, name, position, size, tile);
            image.preserveAspect = false;
            image.type = Image.Type.Tiled;
            // A 16-pixel, 16-PPU tile occupies 64 authored canvas pixels.
            image.pixelsPerUnitMultiplier = canvas.referencePixelsPerUnit / 64f;
        }

        private static Image Panel(Transform parent, string name,
            Vector2 position, Vector2 size, Color color)
        {
            var obj = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(parent, false);
            var image = obj.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return image;
        }

        private static Text Label(Transform parent, string value, int fontSize,
            Color color, Vector2 position, Vector2 size)
        {
            Text label = RpgUiLabels.AddLabel(parent, value, fontSize,
                color, position, size);
            label.font = RpgUiLocalization.PresentationFont(label.font);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(10, fontSize - 4);
            label.resizeTextMaxSize = fontSize;
            return label;
        }

        private bool WithinReach(float targetX) =>
            Mathf.Abs(walker.x - targetX) <= ReachX &&
            Mathf.Abs(walker.y) <= ReachY &&
            Mathf.Abs(walker.y - LaneY) <= ReachY;

        private bool NearStage => WithinReach(StageX);

        // The shared screen fit (RpgUiTheme.LogicalCanvasSize) keeps
        // the whole 960x540 view on screen. Scale only the view, never the
        // stored actor coordinates or Makinom facts.
        public void LayoutForViewportAspect(float aspect)
        {
            if (authoredView == null || !(aspect > 0f) ||
                float.IsNaN(aspect) || float.IsInfinity(aspect))
                return;
            float width = RpgUiTheme.LogicalCanvasSize(aspect).x;
            float height = RpgUiTheme.LogicalCanvasSize(aspect).y;
            float scale = Mathf.Min(1f, Mathf.Min(width / 960f, height / 540f));
            if (scale < 1f)
                scale *= 0.95f;
            authoredView.localScale = new Vector3(scale, scale, 1f);
            PlaceObjectivePlate(ObjectivePlateCenter(aspect, scale));
            lastViewAspect = aspect;
        }

        /// <summary>
        /// Centre of the objective plate in the authored view for a screen
        /// shape: its top-right corner sits at the real screen corner. The
        /// view is centred, so the screen corner is half the logical canvas
        /// away, divided by the view's scale.
        /// </summary>
        public static Vector2 ObjectivePlateCenter(float aspect, float viewScale)
        {
            if (!(viewScale > 0f))
                viewScale = 1f;
            Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
            return new Vector2(
                half.x / viewScale - ObjectivePlateRightMargin - 0.5f * ObjectivePlateSize.x,
                half.y / viewScale - ObjectivePlateTopMargin - 0.5f * ObjectivePlateSize.y);
        }

        // Move the plate and the two lines printed on it together.
        private void PlaceObjectivePlate(Vector2 center)
        {
            if (objectivePlate == null)
                return;
            objectivePlate.anchoredPosition = center;
            if (instructions != null)
                instructions.rectTransform.anchoredPosition = center + new Vector2(0f, 8f);
            if (controlsLabel != null)
                controlsLabel.rectTransform.anchoredPosition = center + new Vector2(0f, -18f);
        }

        private void RefreshViewLayout()
        {
            if (authoredView == null)
                return;
            float aspect = (float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height);
            if (Mathf.Abs(aspect - lastViewAspect) > 0.001f)
                LayoutForViewportAspect(aspect);
        }

        private void Update()
        {
            RefreshViewLayout();
            if (pauseOverlay != null && pauseOverlay.gameObject.activeSelf)
            {
                if (RpgInputAdapter.ToggleMenuPressed())
                    ResumeFromPause();
                return;
            }
            // Once handed off, the continuation owns the pause shortcut.
            if (!closing && phase < 6 && RpgInputAdapter.ToggleMenuPressed())
            {
                OpenPause();
                return;
            }

            UpdateChapterCard(phase != 0);
            if (phase != 0 && phase != 2 && phase != 3)
                return;

            if (phase == 3 && !childForgotLine &&
                Time.unscaledTime - stageStartedAt >= ChildForgetsAfter)
            {
                childForgotLine = true;
                childLine.text = Copy(
                    "Xiaodou: “...the bridge...”",
                    "小豆：“……桥……”");
                crowdLine.text = Copy(
                    "Someone in the crowd laughs. The child reddens.",
                    "台下有人笑，孩子红了脸。");
                crowdLine.gameObject.SetActive(true);
                childImage.color = new Color(1f, 0.80f, 0.78f);
                // The box still tells the old woman's beat; Xiaodou's
                // faltering line plays in its own strip. The nameplate turns
                // to Xiaodou when the player reaches the stage.
            }

            var frame = RpgInputAdapter.ReadGameplay();
            if (frame.Back)
            {
                OpenPause();
                return;
            }

            Vector2 delta = Vector2.ClampMagnitude(frame.Movement, 1f) *
                WalkSpeed * Time.unscaledDeltaTime;
            Vector2 previousWalker = walker;
            walker = MoveWalker(delta);
            bool moved = (walker - previousWalker).sqrMagnitude > 1e-6f;
            playerImage.rectTransform.anchoredPosition = new Vector2(
                Mathf.Round(walker.x), Mathf.Round(LaneY + walker.y));
            if (artManifest != null)
            {
                Sprite sprite;
                heroWalk = heroWalk ?? new RpgHeroWalkCycle(artManifest.FerryGuideIdle, playerImage.transform);
                if (heroWalk.HasSheet)
                {
                    // Face the way the player walks: up the plaza, down to
                    // the quay, or sideways along the promenade.
                    sprite = heroWalk.Step(delta, moved, Time.unscaledTime);
                    playerImage.rectTransform.localScale = new Vector3(heroWalk.ScaleX, 1f, 1f);
                }
                else
                {
                    sprite = artManifest.FerryGuideIdle;
                    if (delta.sqrMagnitude > 0f)
                        sprite = (Mathf.FloorToInt(Time.unscaledTime * 7f) & 1) == 0
                            ? artManifest.FerryGuideWalk1 : artManifest.FerryGuideWalk2;
                }
                RpgStoryArtResolver.ApplyPixelSprite(playerImage,
                    sprite != null ? sprite : artManifest.FerryGuideIdle);
            }
            // A read beat steps aside once the player walks on; the stage
            // line stays while Xiaodou performs.
            if (StoryBoxVisible && !stageDialoguePanel.gameObject.activeSelf &&
                (walker - beatOrigin).magnitude > StoryStepsAsideAfter)
                SetStoryVisible(false);
            RefreshObjective();

            if (!frame.Ring)
                return;

            if (phase == 0)
            {
                if (CanInspectStatue)
                    InspectStatue();
                else
                    RefreshObjective();
            }
            else if (phase == 2)
            {
                if (CanInspectOldWoman)
                    InspectOldWoman();
                else
                    RefreshObjective();
            }
            else if (phase == 3)
            {
                if (CanPromptChild)
                    ShowXiaodouChoices();
                else
                    RefreshObjective();
            }
        }

        private void RefreshObjective()
        {
            if (instructions == null)
                return;
            string movement = RpgInputAdapter.GameplayKeyboardMovementLabel();
            string keyboard = RpgInputAdapter.GameplayKeyboardInteractionLabel();
            string gamepad = RpgInputAdapter.GameplayGamepadInteractionLabel();
            if (string.IsNullOrEmpty(movement))
                movement = Copy("move", "移动");
            if (string.IsNullOrEmpty(keyboard))
                keyboard = Copy("Interact", "互动");
            if (string.IsNullOrEmpty(gamepad))
                gamepad = Copy("confirm", "确认");
            string controls = Copy(
                "Move " + movement + " / left stick · Interact " + keyboard + " / Pad " + gamepad,
                "移动 " + movement + "／左摇杆 · 互动 " + keyboard + "／手柄 " + gamepad);
            if (controlsLabel != null && controlsLabel.text != controls)
                controlsLabel.text = controls;

            string objective;
            if (phase == 0)
                objective = CanInspectStatue
                    ? Copy("At the statue: interact to read the inscription.", "已到雕像旁：按互动键阅读碑文。")
                    : Copy("Approach the statue and read the name carved in stone.", "走近石碑，看看刻在石头上的名字。");
            else if (phase == 2)
                objective = CanInspectOldWoman
                    ? Copy("Observe the old woman wiping the name beside the stone.", "观察石碑旁擦拭名字的老妇人。")
                    : Copy("Approach the old woman beside the memorial stone.", "走近纪念碑旁擦拭名字的老妇人。");
            else if (CanPromptChild)
                objective = Copy("At the stage: press interact to respond to Xiaodou’s forgotten line.", "已到高台旁：按互动键回应小豆忘掉的台词。");
            else if (NearStage && !childForgotLine)
                objective = Copy("Wait a moment. Xiaodou is in the middle of her lines.", "稍等，台上的小豆正背着词。");
            else
                objective = Copy("Approach the stage. Xiaodou is performing for the crowd.", "走近高台，小豆正在为人群表演。");

            string text = "◆ " + objective;
            if (instructions.text != text)
                instructions.text = text;
        }

        private void InspectStatue()
        {
            phase = 1;
            inscription.text = Copy(
                "The stone is warm from the sun. It reads:\n“The enemy burned the pontoon bridge. The Third Brigade held the bridgehead; all perished.”\nName after name below. Yours is there, cut deep, its edges worn round by children’s fingers.",
                "石头被太阳晒得温热。上面刻着：\n“敌军火攻浮桥，第三旅死守桥头，全员殉国。”\n下面一行行是名字。你的名字也在其中，刻得很深，边上被孩子的手指磨圆了。");
            narration.gameObject.SetActive(false);
            narration.text = Copy(
                "Beside the Third Brigade’s stone stands a statue. The you in stone is taller than you, and cleaner: chin up, cloak carved as if into the wind.",
                "第三旅的石碑旁立着一尊雕像。石头上的你比你高，比你干净，下巴抬着，披风被雕成迎风的样子。");
            ShowStory(Copy("The memorial · the epitaph", "纪念碑 · 碑文"), artManifest?.M00MemorialStele);
            inscription.gameObject.SetActive(true);
            SetChoices(StatueReactionEnglish, StatueReactionChinese, 4);
        }

        private void InspectOldWoman()
        {
            oldWomanStoneObserved = true;
            oldWomanImage.color = new Color(1f, 0.93f, 0.82f);
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(OldWomanStoneKey, 1);
            phase = 3;
            childForgotLine = false;
            stageStartedAt = Time.unscaledTime;
            childLine.text = Copy(
                "Xiaodou (loudly): “While the bridge stands, so do I!”",
                "小豆（背得很响）：“桥在我在！”");
            stageDialoguePanel.gameObject.SetActive(true);
            childLine.gameObject.SetActive(true);
            crowdLine.gameObject.SetActive(false);
            childImage.color = Color.white;
            narration.text = Copy(
                "She is wiping “3rd Brigade, 1st Battalion, 3rd Squad · Hao Lie,” stroke by stroke, as if the name could hurt. Someone shoves past; she gives half a step without a word, then goes back to it.",
                "她擦的名字是“第三旅一营三班·郝烈”，一笔一画地擦，像是怕把字擦疼了。有人挤过来，她不争，只往旁边让了半步，等那人走了又继续擦。");
            ShowStory(Copy("The old woman at the stone", "碑旁的老妇人"), artManifest?.M00MemorialWoman);
            RefreshObjective();
        }

        private void ShowXiaodouChoices()
        {
            phase = 4;
            narration.text = Copy(
                "Xiaodou stands with her mouth open, the wooden sword held up. Someone laughs; she flushes and looks to the wings for a grown-up. No one gives her the line.",
                "小豆张着嘴，木刀举在半空。台下有人笑，孩子红了脸，眼睛往台边找大人，台边没有人提她。");
            ShowStory(Copy("Xiaodou · on the stage", "小豆 · 高台上"), artManifest?.M00Xiaodou);
            SetChoices(XiaodouChoiceEnglish, XiaodouChoiceChinese, 3);
            var child = townWorld?.XiaodouStageActor;
            var reactions = RpgCharacterEmotionEmoteDirector.Instance;
            if (child != null && child.enabled && child.gameObject.activeInHierarchy &&
                townWorld.WorldCamera != null && reactions != null)
            {
                xiaodouEmoteTarget = child.transform;
                float aboveHead = child.bounds.max.y - child.transform.position.y + 0.18f;
                reactions.ShowEmoteAboveTarget(CharacterEmoteKind.Sweatdrop, xiaodouEmoteTarget,
                    townWorld.WorldCamera, Vector3.up * aboveHead, durationSeconds: 1.5f);
            }
        }

        private void ClearXiaodouEmote()
        {
            RpgCharacterEmotionEmoteDirector.Existing?.DismissAboveTarget(xiaodouEmoteTarget);
            xiaodouEmoteTarget = null;
        }

        private void SetChoices(string[] english, string[] chinese, int count)
        {
            UpdateChapterCard(true);
            FitChoiceColumn(count);
            choicePanel.gameObject.SetActive(true);
            FrameForChoice(true);
            RpgInputAdapter.SetUiContext();
            for (int i = 0; i < choices.Length; i++)
            {
                bool active = i < count;
                choices[i].gameObject.SetActive(active);
                if (!active)
                    continue;
                Text label = choices[i].GetComponentInChildren<Text>(true);
                label.font = RpgUiLocalization.PresentationFont(label.font);
                label.text = Copy(english[i], chinese[i]);
            }
            if (EventSystem.current != null && count > 0)
                EventSystem.current.SetSelectedGameObject(choices[0].gameObject);
        }

        private void SelectChoice(int index)
        {
            if (pauseOverlay != null && pauseOverlay.gameObject.activeSelf)
                return;
            if (phase == 1 && index >= 0 && index < StatueReactionEnglish.Length)
            {
                statueReaction = index;
                inscription.gameObject.SetActive(false);
                phase = 2;
                HideChoices();
                RpgInputAdapter.SetGameplayContext();
                narration.text = Copy(StatueAftermathEnglish[index], StatueAftermathChinese[index]);
                ShowStory(Copy("You, at the memorial", "你，站在碑前"), artManifest?.M00MemorialStatue);
                RefreshObjective();
                return;
            }

            if (phase != 4 || index < 0 || index >= XiaodouChoiceEnglish.Length)
                return;
            xiaodouPrompted = index == 0;
            if (xiaodouPrompted)
            {
                RpgStoryArtResolver.ApplyPixelSprite(childImage,
                    artManifest?.M00XiaodouPrompted ?? artManifest?.M00Xiaodou);
                childImage.color = Color.white;
            }
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(XiaodouPromptedKey, xiaodouPrompted ? 1 : 0);
            phase = 5;
            HideChoices();
            HideStageDialogue();
            FitChoiceColumn(1);
            choicePanel.gameObject.SetActive(true);
            FrameForChoice(true);
            RpgInputAdapter.SetUiContext();
            narration.text = index == 0
                ? Copy("You push two steps closer and say it low, toward the stage: “Who has spare rope?”\nXiaodou blinks at you. She doesn’t repeat it, but the sword comes down and the red fades. She nods, and finds the rest on her own.",
                    "你往前挤了两步，压低声音朝台上说：“谁带了多余的绳子。”\n小豆愣了一下。她没有照着念，可是刀放下来了，脸也没那么红了。她冲你点点头，自己想起了后半段。")
                : index == 1
                    ? Copy("You skirt the stage and push out through the crowd to find someone. Behind you, the laughter hasn’t stopped.",
                        "你绕开高台，从人群里挤出去，去找人。身后，台下的笑声还没停。")
                    : Copy("You stay where you are. On the stage, the child still holds the wooden sword up, looking to the wings.",
                        "你留在原地。台上，孩子还举着木刀，眼睛往台边找。");
            instructions.text = "◆ " + Copy(
                "The play breaks up and the crowd drifts to the stone. Han Qiao is reading the last page of names.",
                "小戏散场，人群往碑前聚拢。韩峤在念最后一页名单。");
            ShowStory(Copy("The memorial square", "纪念广场"), artManifest?.M00MemorialStele);
            rollCallButton.gameObject.SetActive(true);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(rollCallButton.gameObject);
        }

        private void BeginRollCall()
        {
            if (closing || phase != 5 || (pauseOverlay != null && pauseOverlay.gameObject.activeSelf))
                return;

            phase = 6;
            FrameForChoice(false);
            canvas.gameObject.SetActive(false);
            if (townWorld != null)
                townWorld.gameObject.SetActive(false);
            gameObject.AddComponent<ReturnOpeningContinuation>().Begin(Close);
        }

        private void OpenPause()
        {
            if (closing || authoredView == null ||
                (pauseOverlay != null && pauseOverlay.gameObject.activeSelf))
                return;

            ClearXiaodouEmote();
            if (pauseOverlay == null)
                BuildPause();
            focusBeforePause = EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject : null;
            uiContextBeforePause = RpgInputAdapter.IsUiContextActive;
            pauseStartedAt = Time.unscaledTime;
            pauseOpenedFrame = Time.frameCount;
            exitConfirmArmed = false;
            pauseOverlay.transform.SetAsLastSibling();
            pauseOverlay.gameObject.SetActive(true);
            RefreshPauseCopy();
            RpgInputAdapter.SetUiContext();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(pauseResume.gameObject);
        }

        private void BuildPause()
        {
            pauseOverlay = Panel(canvas.transform, "M00 pause menu", Vector2.zero,
                Vector2.zero, new Color(0.025f, 0.035f, 0.045f, 0.78f));
            // Block the full viewport, while the pause card remains centered.
            pauseOverlay.rectTransform.anchorMin = Vector2.zero;
            pauseOverlay.rectTransform.anchorMax = Vector2.one;
            pauseOverlay.rectTransform.offsetMin = Vector2.zero;
            pauseOverlay.rectTransform.offsetMax = Vector2.zero;
            pauseOverlay.raycastTarget = true;
            Transform panel = Panel(pauseOverlay.transform, "M00 pause card", Vector2.zero,
                new Vector2(480f, 388f), RpgUiTheme.DialogueBoxColor).transform;

            pauseHeading = Label(panel, "", 29, RpgUiTheme.NameplateTextColor,
                new Vector2(0f, 124f), new Vector2(426f, 42f));
            pauseMessage = Label(panel, "", 19, Color.white,
                new Vector2(0f, 70f), new Vector2(426f, 46f));
            pauseHeading.alignment = pauseMessage.alignment = TextAnchor.MiddleCenter;
            pauseResume = RpgUiTheme.CreateButton(panel, "M00 pause resume",
                new Vector2(0f, 3f), new Vector2(326f, 46f), 21, out pauseResumeLabel);
            pauseAudio = RpgUiTheme.CreateButton(panel, "M00 pause audio",
                new Vector2(0f, -52f), new Vector2(326f, 46f), 21, out pauseAudioLabel);
            pauseTextSpeed = RpgUiTheme.CreateButton(panel, "M00 pause text speed",
                new Vector2(0f, -107f), new Vector2(326f, 46f), 21, out pauseTextSpeedLabel);
            pauseExit = RpgUiTheme.CreateButton(panel, "M00 pause return",
                new Vector2(0f, -162f), new Vector2(326f, 46f), 21, out pauseExitLabel);
            pauseResumeLabel.alignment = pauseAudioLabel.alignment = pauseTextSpeedLabel.alignment =
                pauseExitLabel.alignment = TextAnchor.MiddleCenter;

            BindPauseButton(pauseResume, ResumeFromPause);
            BindPauseButton(pauseAudio, TogglePauseAudio);
            BindPauseButton(pauseTextSpeed, CyclePauseTextSpeed);
            BindPauseButton(pauseExit, ReturnFromPause);
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(panel);
        }

        private void BindPauseButton(Button button, UnityEngine.Events.UnityAction action)
        {
            button.onClick.AddListener(action);
            button.gameObject.AddComponent<RpgActionMenuCancelHandler>().Initialize(ResumeFromPause);
        }

        private static void LinkPauseButtons(Button button, Button up, Button down)
        {
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.Explicit;
            navigation.selectOnUp = up;
            navigation.selectOnDown = down;
            button.navigation = navigation;
        }

        private void CyclePauseTextSpeed()
        {
            if (closing || exitConfirmArmed || !pauseOverlay.gameObject.activeSelf ||
                Time.frameCount == pauseOpenedFrame)
                return;
            RpgTextSpeed.Cycle();
            RefreshPauseCopy();
        }

        private void TogglePauseAudio()
        {
            if (closing || exitConfirmArmed || !pauseOverlay.gameObject.activeSelf ||
                Time.frameCount == pauseOpenedFrame)
                return;
            if (RpgAudioBus.ToggleMuted())
                RefreshPauseCopy();
        }

        private void RefreshPauseCopy()
        {
            pauseHeading.text = exitConfirmArmed
                ? Copy("Return to title?", "返回标题界面？") : Copy("Paused", "已暂停");
            pauseMessage.text = exitConfirmArmed
                ? Copy("Unsaved progress in this scene will be lost.", "本场景尚未保存的进度将丢失。")
                : Copy("Continue whenever you’re ready.", "准备好后可以继续。");
            pauseResumeLabel.text = exitConfirmArmed ? Copy("Cancel", "取消") : Copy("Continue", "继续游戏");
            pauseExitLabel.text = exitConfirmArmed
                ? Copy("Confirm return", "确认返回") : Copy("Return to title…", "返回标题界面…");
            pauseAudioLabel.text = RpgAudioBus.IsMuted
                ? Copy("Sound effects: off", "音效：关闭") : Copy("Sound effects: on", "音效：开启");
            pauseTextSpeedLabel.text = RpgTextSpeed.Caption(
                RpgUiLocalization.Language == RpgUiLocalization.Chinese);
            pauseAudio.gameObject.SetActive(!exitConfirmArmed);
            pauseTextSpeed.gameObject.SetActive(!exitConfirmArmed);
            ((RectTransform)pauseExit.transform).anchoredPosition =
                new Vector2(0f, exitConfirmArmed ? -57f : -162f);
            LinkPauseButtons(pauseResume, pauseExit, exitConfirmArmed ? pauseExit : pauseAudio);
            LinkPauseButtons(pauseAudio, pauseResume, pauseTextSpeed);
            LinkPauseButtons(pauseTextSpeed, pauseAudio, pauseExit);
            LinkPauseButtons(pauseExit, exitConfirmArmed ? pauseResume : pauseTextSpeed, pauseResume);
        }

        private void ReturnFromPause()
        {
            if (closing || !pauseOverlay.gameObject.activeSelf || Time.frameCount == pauseOpenedFrame)
                return;

            if (!exitConfirmArmed)
            {
                exitConfirmArmed = true;
                exitConfirmFrame = Time.frameCount;
                RefreshPauseCopy();
                // Require a deliberate move back to the destructive option.
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(pauseResume.gameObject);
                return;
            }

            if (Time.frameCount != exitConfirmFrame)
                Close();
        }

        private void ResumeFromPause()
        {
            if (closing || !pauseOverlay.gameObject.activeSelf || Time.frameCount == pauseOpenedFrame)
                return;

            if (exitConfirmArmed)
            {
                exitConfirmArmed = false;
                RefreshPauseCopy();
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(pauseResume.gameObject);
                return;
            }

            float duration = Time.unscaledTime - pauseStartedAt;
            stageStartedAt += duration;
            titleShownAt += duration;
            pauseOverlay.gameObject.SetActive(false);
            if (uiContextBeforePause)
                RpgInputAdapter.SetUiContext();
            else
                RpgInputAdapter.SetGameplayContext();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(
                    focusBeforePause != null && focusBeforePause.activeInHierarchy ? focusBeforePause : null);
            focusBeforePause = null;
        }

        private void HideChoices()
        {
            ClearXiaodouEmote();
            foreach (Button choice in choices)
                choice.gameObject.SetActive(false);
            if (choicePanel != null)
                choicePanel.gameObject.SetActive(false);
            FrameForChoice(false);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void HideStageDialogue()
        {
            if (stageDialoguePanel != null)
                stageDialoguePanel.gameObject.SetActive(false);
            if (childLine != null)
                childLine.gameObject.SetActive(false);
            if (crowdLine != null)
                crowdLine.gameObject.SetActive(false);
        }

        private static string Copy(string english, string chinese) =>
            RpgUiLocalization.Language == RpgUiLocalization.Chinese
                ? chinese : english;

        public void Close()
        {
            if (closing)
                return;
            closing = true;
            ClearXiaodouEmote();
            gameObject.SetActive(false);
            RpgInputAdapter.SetEntryContext();
            Action callback = onExit;
            onExit = null;
            callback?.Invoke();
            Destroy(gameObject);
        }
    }
}
