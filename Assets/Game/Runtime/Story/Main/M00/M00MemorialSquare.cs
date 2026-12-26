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

        // M9: copy lives in tools/localization/strings/m00_memorial_square.json
        // and the saved "Rpg UI" tables; these arrays only name the keys.
        private static readonly string[] StatueReactionKeys =
        {
            "m00.memorial.statue.reaction.nose",
            "m00.memorial.statue.reaction.cloak",
            "m00.memorial.statue.reaction.take_down",
            "m00.memorial.statue.reaction.who_paid"
        };
        // What the square does with each reaction (narration after the choice).
        private static readonly string[] StatueAftermathKeys =
        {
            "m00.memorial.statue.aftermath.nose",
            "m00.memorial.statue.aftermath.cloak",
            "m00.memorial.statue.aftermath.take_down",
            "m00.memorial.statue.aftermath.who_paid"
        };
        private static readonly string[] XiaodouChoiceKeys =
        {
            "m00.memorial.xiaodou.choice.prompt",
            "m00.memorial.xiaodou.choice.find_someone",
            "m00.memorial.xiaodou.choice.stay"
        };

        private Canvas canvas;
        private RectTransform authoredView;
        private float lastViewAspect = -1f;
        // The phone aspect the HUD is laid out for, or 0 for the authored layout.
        private float phoneAspect;
        // The shape the pause card was last laid out for (0 until laid out).
        private float pauseAspect;
        private int shownChoiceRows = 4;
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
        private RectTransform pauseCard;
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
                "M00 old woman wiping Hao Lie's name", new Vector2(OldWomanX, LaneY),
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
                RpgUiLocalization.Get("m00.memorial.chapter.title"),
                27, RpgUiTheme.NameplateTextColor, ChapterCardPosition + new Vector2(0f, 12f),
                new Vector2(ChapterCardSize.x - 24f, 36f));
            titleLabel.gameObject.name = "M00 chapter title";
            subtitleLabel = Label(authoredView,
                RpgUiLocalization.Get("m00.memorial.chapter.subtitle"),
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
                RpgUiLocalization.Get("m00.memorial.opening"),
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
            ShowStory(RpgUiLocalization.Get("m00.memorial.nameplate.square_day"), artManifest?.M00MemorialStele);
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
            rollCaption.text = RpgUiLocalization.Get("m00.memorial.roll_call.caption");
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
            shownChoiceRows = rows;
            var rect = choicePanel.rectTransform;
            bool phone = phoneAspect > 0f;
            Vector2 inner = phone ? NarrowPortraitChoiceColumn(phoneAspect, rows).size : RpgUiTheme.ChoiceColumnSize(rows);
            rect.anchoredPosition = phone ? NarrowPortraitChoiceColumn(phoneAspect, rows).center
                : RpgUiTheme.ChoiceColumnPosition(rows);
            rect.sizeDelta = inner + new Vector2(2f * RpgUiTheme.DialogueBorderWidth,
                2f * RpgUiTheme.DialogueBorderWidth);
            var fill = (RectTransform)rect.Find("M00 choice panel fill");
            if (fill != null)
                fill.sizeDelta = inner;
            for (int i = 0; i < choices.Length; i++)
                ((RectTransform)choices[i].transform).anchoredPosition = phone
                    ? NarrowPortraitChoice(phoneAspect, i, rows).center
                    : RpgUiTheme.ChoicePosition(i, rows);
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
            ApplyHudLayout(aspect);
            PlaceObjectivePlate(ObjectivePlateCenter(aspect, scale));
            lastViewAspect = aspect;
        }

        // Phone or authored places and type for every story panel. The
        // narrow view is drawn at scale 1, so authored units are canvas units.
        private void ApplyHudLayout(float aspect)
        {
            bool phone = NarrowPortrait(aspect);
            phoneAspect = phone ? aspect : 0f;
            pauseAspect = aspect;
            PhoneHud hud = phone ? NarrowPortraitHud(aspect) : default;
            int text = NarrowPortraitTextSize;

            SetBordered(storyBox, phone ? hud.Box.center : RpgUiTheme.DialogueBoxPosition,
                phone ? hud.Box.size : RpgUiTheme.DialogueBoxSize);
            SetBordered(storyNameplate, phone ? hud.Nameplate.center : RpgUiTheme.NameplatePosition,
                phone ? hud.Nameplate.size : RpgUiTheme.NameplateSize);
            Vector2 portrait = phone ? hud.Portrait.center : RpgUiTheme.DialoguePortraitPosition;
            SetBordered(storyPortraitFrame, portrait, RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f));
            if (storyPortrait != null)
                storyPortrait.rectTransform.anchoredPosition = portrait;
            Place(storyNameLabel, phone ? hud.Nameplate.center : RpgUiTheme.NameplatePosition,
                (phone ? hud.Nameplate.size : RpgUiTheme.NameplateSize) - new Vector2(16f, 2f),
                phone ? text : 16, phone);
            Place(narration, phone ? hud.Narration.center : NarrationPosition,
                phone ? hud.Narration.size : NarrationSize, phone ? text : 16, phone);
            Place(inscription, phone ? hud.Narration.center : NarrationPosition,
                phone ? hud.Narration.size : NarrationSize, phone ? text : 16, phone);
            if (stageDialoguePanel != null)
            {
                Vector2 size = phone ? hud.StageLinePanel.size : StageLinePanelSize;
                stageDialoguePanel.rectTransform.anchoredPosition =
                    phone ? hud.StageLinePanel.center : StageLinePanelPosition;
                stageDialoguePanel.rectTransform.sizeDelta = size;
                var backing = (RectTransform)stageDialoguePanel.transform.Find("M00 stage dialogue backing");
                if (backing != null)
                    backing.sizeDelta = size - new Vector2(2f, 2f);
            }
            Place(childLine, phone ? hud.ChildLine.center : StageLinePanelPosition + new Vector2(0f, 11f),
                phone ? hud.ChildLine.size : new Vector2(StageLinePanelSize.x - 24f, 22f), phone ? text : 16, phone);
            Place(crowdLine, phone ? hud.CrowdLine.center : StageLinePanelPosition + new Vector2(0f, -13f),
                phone ? hud.CrowdLine.size : new Vector2(StageLinePanelSize.x - 24f, 18f), phone ? text : 13, phone);

            SetBordered(titlePlate, phone ? hud.ChapterCard.center : ChapterCardPosition,
                phone ? hud.ChapterCard.size : ChapterCardSize);
            Place(titleLabel, phone ? hud.Title.center : ChapterCardPosition + new Vector2(0f, 12f),
                phone ? hud.Title.size : new Vector2(ChapterCardSize.x - 24f, 36f),
                phone ? NarrowPortraitTitleSize : 27, phone);
            Place(subtitleLabel, phone ? hud.Subtitle.center : ChapterCardPosition + new Vector2(0f, -19f),
                phone ? hud.Subtitle.size : new Vector2(ChapterCardSize.x - 24f, 24f), phone ? text : 15, phone);

            // The objective plate: its size here, its corner in PlaceObjectivePlate.
            Vector2 plate = ObjectivePlateSizeFor(aspect);
            SetBordered(objectivePlate != null ? objectivePlate.GetComponent<Image>() : null,
                objectivePlate != null ? objectivePlate.anchoredPosition : Vector2.zero, plate);
            SetType(instructions, phone ? text : 14, phone);
            if (instructions != null && !phone)
                instructions.resizeTextMinSize = 11;
            if (instructions != null)
                instructions.rectTransform.sizeDelta = phone ? new Vector2(plate.x - 20f, 68f) : new Vector2(plate.x - 20f, 34f);
            SetType(controlsLabel, phone ? NarrowPortraitControlsSize : 11, phone);
            if (controlsLabel != null)
                controlsLabel.rectTransform.sizeDelta = phone ? new Vector2(plate.x - 20f, 40f) : new Vector2(plate.x - 20f, 16f);

            Vector2 choiceSize = phone ? NarrowPortraitChoice(aspect, 0, 1).size : RpgUiTheme.ChoiceSize;
            foreach (Button button in choices)
                SizeButton(button, choiceSize, phone ? text : 15, phone);
            SizeButton(rollCallButton, choiceSize, phone ? text : 16, phone);
            if (rollCallButton != null)
                ((RectTransform)rollCallButton.transform).anchoredPosition =
                    phone ? NarrowPortraitChoice(aspect, 0, 1).center : RpgUiTheme.ChoicePosition(0, 1);
            if (choicePanel != null)
                FitChoiceColumn(shownChoiceRows);
            // The pause card is on the canvas, not the scaled view: it is
            // laid out in canvas units here and keeps the confirm state.
            ApplyPauseLayout();
        }

        private static void SetBordered(Image border, Vector2 center, Vector2 inner)
        {
            if (border == null)
                return;
            border.rectTransform.anchoredPosition = center;
            border.rectTransform.sizeDelta = inner + new Vector2(2f * RpgUiTheme.DialogueBorderWidth,
                2f * RpgUiTheme.DialogueBorderWidth);
            var fill = (RectTransform)border.transform.Find(border.gameObject.name + " fill");
            if (fill != null)
                fill.sizeDelta = inner;
        }

        private static void Place(Text label, Vector2 center, Vector2 size, int fontSize, bool phone)
        {
            if (label == null)
                return;
            label.rectTransform.anchoredPosition = center;
            label.rectTransform.sizeDelta = size;
            SetType(label, fontSize, phone);
        }

        // Best fit may shrink a long line only a little on a phone.
        private static void SetType(Text label, int fontSize, bool phone)
        {
            if (label == null)
                return;
            label.fontSize = fontSize;
            label.resizeTextMaxSize = fontSize;
            label.resizeTextMinSize = phone ? fontSize - 6 : Mathf.Max(10, fontSize - 4);
        }

        private static void SizeButton(Button button, Vector2 size, int fontSize, bool phone)
        {
            if (button == null)
                return;
            ((RectTransform)button.transform).sizeDelta = size;
            Text caption = button.GetComponentInChildren<Text>(true);
            if (caption == null)
                return;
            caption.fontSize = fontSize;
            caption.resizeTextMaxSize = fontSize;
            caption.resizeTextMinSize = phone ? fontSize - 6 : 11;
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
            Vector2 size = ObjectivePlateSizeFor(aspect);
            return new Vector2(
                half.x / viewScale - ObjectivePlateRightMargin - 0.5f * size.x,
                half.y / viewScale - ObjectivePlateTopMargin - 0.5f * size.y);
        }

        // ------------------------------------------------------ phones
        // At 320x800 the canvas is 960x2400 logical units and the authored
        // view is drawn at full canvas scale, so its 960x540 type came out
        // at a third of its size (16pt narration was about 5px). At this
        // aspect and narrower the story box, its nameplate, the stage line,
        // the answers and the objective plate use 30pt type, about 10px on
        // a 320x800 screen, the same as M12 and S00 on a phone. The story box
        // stands on the bottom edge of the screen over the harbour water,
        // and the answers stack in a full-width column right above it.
        public const float NarrowPortraitAspect = 0.60f;
        public const int NarrowPortraitTextSize = 30;
        public const int NarrowPortraitTitleSize = 40;
        public const int NarrowPortraitControlsSize = 24;
        public static readonly Vector2 NarrowPortraitObjectivePlateSize = new Vector2(640f, 132f);

        public static bool NarrowPortrait(float aspect) =>
            aspect > 0f && !float.IsInfinity(aspect) && aspect <= NarrowPortraitAspect;

        /// <summary>Inner size of the objective plate for a screen shape.</summary>
        public static Vector2 ObjectivePlateSizeFor(float aspect) =>
            NarrowPortrait(aspect) ? NarrowPortraitObjectivePlateSize : ObjectivePlateSize;

        /// <summary>Where each story panel sits on a phone, in authored units from the centre (inner sizes for bordered panels).</summary>
        public struct PhoneHud
        {
            public Rect Box, Nameplate, Portrait, Narration, StageLinePanel, ChildLine, CrowdLine;
            public Rect ChapterCard, Title, Subtitle;
        }

        public static PhoneHud NarrowPortraitHud(float aspect)
        {
            float boxTop = PhoneBoxTop(aspect);
            const float boxHeight = 400f;
            var hud = new PhoneHud
            {
                Box = Centered(new Vector2(0f, boxTop - 2f - 0.5f * boxHeight), new Vector2(916f, boxHeight)),
                Nameplate = Centered(new Vector2(-270f, boxTop + 20f), new Vector2(356f, 48f)),
                Portrait = Centered(new Vector2(-386f, boxTop - 92f), RpgUiTheme.DialoguePortraitSize),
                // Five 30pt lines beside the portrait.
                Narration = Centered(new Vector2(62f, boxTop - 133f), new Vector2(764f, 190f)),
                StageLinePanel = Centered(new Vector2(0f, boxTop - 298f), new Vector2(880f, 116f)),
                ChapterCard = Centered(new Vector2(0f, 150f), new Vector2(760f, 124f)),
            };
            hud.ChildLine = Centered(hud.StageLinePanel.center + new Vector2(0f, 26f), new Vector2(856f, 46f));
            hud.CrowdLine = Centered(hud.StageLinePanel.center + new Vector2(0f, -28f), new Vector2(856f, 44f));
            hud.Title = Centered(hud.ChapterCard.center + new Vector2(0f, 24f), new Vector2(736f, 56f));
            hud.Subtitle = Centered(hud.ChapterCard.center + new Vector2(0f, -32f), new Vector2(736f, 40f));
            return hud;
        }

        /// <summary>An answer on a phone: full width, two 30pt lines, first answer on top.</summary>
        public static Rect NarrowPortraitChoice(float aspect, int index, int count)
        {
            int rows = Mathf.Max(1, count);
            float bottom = PhoneBoxTop(aspect) + 66f;
            return Centered(new Vector2(0f, bottom + 38f + (rows - 1 - index) * 88f), new Vector2(880f, 76f));
        }

        /// <summary>Inner rect of the panel behind the answers on a phone.</summary>
        public static Rect NarrowPortraitChoiceColumn(float aspect, int count)
        {
            int rows = Mathf.Max(1, count);
            Rect top = NarrowPortraitChoice(aspect, 0, rows);
            Rect bottom = NarrowPortraitChoice(aspect, rows - 1, rows);
            return Rect.MinMaxRect(top.xMin - 12f, bottom.yMin - 12f, top.xMax + 12f, top.yMax + 12f);
        }

        /// <summary>
        /// The pause card on one screen shape, in canvas units from the
        /// screen centre (the card is centred, so also from its own centre).
        /// Rows lists the visible rows top to bottom: Continue, Sound, Text
        /// speed and Return, or Cancel and Confirm return while confirming.
        /// </summary>
        public struct PauseLayout
        {
            public bool Phone;
            public Rect Card, Heading, Message;
            public Rect[] Rows;
            public int HeadingSize, MessageSize, RowTextSize;
        }

        // At 320x800 the canvas is 960x2400, so 132 units are 44 real
        // pixels: each row is a full thumb-height touch target.
        public static readonly Vector2 PhonePauseRowSize = new Vector2(700f, 134f);
        public const float PhonePauseRowGap = 18f;
        public const float PhonePauseCardWidth = 820f;

        // Between a phone and a square (a tablet held upright, a tall
        // desktop window) the canvas is 960 units wide, so a 768-wide
        // tablet draws a unit at 0.8 px and the 46-unit rows came out about
        // 37 px tall. The 16:9 card, a quarter larger, keeps its look and
        // gives 57-unit rows: 46 px there.
        public const float TabletPauseScale = 1.25f;

        public static bool TabletPortrait(float aspect) =>
            aspect > NarrowPortraitAspect && aspect < 1f;

        /// <summary>
        /// The pause card for a screen shape. A phone held upright
        /// (NarrowPortrait) gets M00's phone type and full-height rows; an
        /// upright tablet or tall window (TabletPortrait) gets the 16:9 card
        /// a quarter larger; any wider shape gets the 480x388 card used on 16:9.
        /// </summary>
        public static PauseLayout NarrowPortraitPause(float aspect, bool confirming = false)
        {
            int count = confirming ? 2 : 4;
            var layout = new PauseLayout { Rows = new Rect[count] };
            if (!NarrowPortrait(aspect))
            {
                float k = TabletPortrait(aspect) ? TabletPauseScale : 1f;
                layout.Card = Centered(Vector2.zero, k * new Vector2(480f, 388f));
                layout.Heading = Centered(k * new Vector2(0f, 124f), k * new Vector2(426f, 42f));
                layout.Message = Centered(k * new Vector2(0f, 70f), k * new Vector2(426f, 46f));
                float[] ys = confirming ? new[] { 3f, -57f } : new[] { 3f, -52f, -107f, -162f };
                for (int i = 0; i < count; i++)
                    layout.Rows[i] = Centered(k * new Vector2(0f, ys[i]), k * new Vector2(326f, 46f));
                layout.HeadingSize = Mathf.RoundToInt(29 * k);
                layout.MessageSize = Mathf.RoundToInt(19 * k);
                layout.RowTextSize = Mathf.RoundToInt(21 * k);
                return layout;
            }

            const float pad = 44f, headingHeight = 64f, headingGap = 12f;
            const float messageHeight = 100f, messageGap = 36f;
            float rows = count * PhonePauseRowSize.y + (count - 1) * PhonePauseRowGap;
            float height = 2f * pad + headingHeight + headingGap + messageHeight + messageGap + rows;
            float top = 0.5f * height;
            float textWidth = PhonePauseCardWidth - 60f;
            layout.Phone = true;
            layout.Card = Centered(Vector2.zero, new Vector2(PhonePauseCardWidth, height));
            layout.Heading = Centered(new Vector2(0f, top - pad - 0.5f * headingHeight),
                new Vector2(textWidth, headingHeight));
            layout.Message = Centered(new Vector2(0f, top - pad - headingHeight - headingGap - 0.5f * messageHeight),
                new Vector2(textWidth, messageHeight));
            float firstRowTop = top - pad - headingHeight - headingGap - messageHeight - messageGap;
            for (int i = 0; i < count; i++)
                layout.Rows[i] = Centered(new Vector2(0f, firstRowTop - 0.5f * PhonePauseRowSize.y -
                    i * (PhonePauseRowSize.y + PhonePauseRowGap)), PhonePauseRowSize);
            layout.HeadingSize = NarrowPortraitTitleSize;
            layout.MessageSize = NarrowPortraitTextSize;
            layout.RowTextSize = NarrowPortraitTextSize;
            return layout;
        }

        // Top edge of the story box (its border) on a phone: the box keeps
        // 36 units above the bottom edge of the screen.
        private static float PhoneBoxTop(float aspect)
        {
            if (!NarrowPortrait(aspect))
                aspect = 9f / 16f;
            return -0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y + 36f + 404f;
        }

        private static Rect Centered(Vector2 center, Vector2 size) =>
            new Rect(center - 0.5f * size, size);

        // Move the plate and the two lines printed on it together.
        private void PlaceObjectivePlate(Vector2 center)
        {
            if (objectivePlate == null)
                return;
            objectivePlate.anchoredPosition = center;
            bool phone = phoneAspect > 0f;
            if (instructions != null)
                instructions.rectTransform.anchoredPosition = center + new Vector2(0f, phone ? 24f : 8f);
            if (controlsLabel != null)
                controlsLabel.rectTransform.anchoredPosition = center + new Vector2(0f, phone ? -40f : -18f);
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
                childLine.text = RpgUiLocalization.Get("m00.memorial.stage.forgot_line");
                crowdLine.text = RpgUiLocalization.Get("m00.memorial.stage.crowd_laughs");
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
                movement = RpgUiLocalization.Get("m00.memorial.controls.fallback.move");
            if (string.IsNullOrEmpty(keyboard))
                keyboard = RpgUiLocalization.Get("m00.memorial.controls.fallback.interact");
            if (string.IsNullOrEmpty(gamepad))
                gamepad = RpgUiLocalization.Get("m00.memorial.controls.fallback.confirm");
            string controls = string.Format(RpgUiLocalization.Get("m00.memorial.controls"),
                movement, keyboard, gamepad);
            if (controlsLabel != null && controlsLabel.text != controls)
                controlsLabel.text = controls;

            string objective;
            if (phase == 0)
                objective = CanInspectStatue
                    ? RpgUiLocalization.Get("m00.memorial.objective.statue_near")
                    : RpgUiLocalization.Get("m00.memorial.objective.statue_far");
            else if (phase == 2)
                objective = CanInspectOldWoman
                    ? RpgUiLocalization.Get("m00.memorial.objective.old_woman_near")
                    : RpgUiLocalization.Get("m00.memorial.objective.old_woman_far");
            else if (CanPromptChild)
                objective = RpgUiLocalization.Get("m00.memorial.objective.stage_near");
            else if (NearStage && !childForgotLine)
                objective = RpgUiLocalization.Get("m00.memorial.objective.stage_wait");
            else
                objective = RpgUiLocalization.Get("m00.memorial.objective.stage_far");

            string text = "◆ " + objective;
            if (instructions.text != text)
                instructions.text = text;
        }

        private void InspectStatue()
        {
            phase = 1;
            inscription.text = RpgUiLocalization.Get("m00.memorial.statue.inscription");
            narration.gameObject.SetActive(false);
            narration.text = RpgUiLocalization.Get("m00.memorial.statue.narration");
            ShowStory(RpgUiLocalization.Get("m00.memorial.nameplate.epitaph"), artManifest?.M00MemorialStele);
            inscription.gameObject.SetActive(true);
            SetChoices(StatueReactionKeys, 4);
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
            childLine.text = RpgUiLocalization.Get("m00.memorial.stage.loud_line");
            stageDialoguePanel.gameObject.SetActive(true);
            childLine.gameObject.SetActive(true);
            crowdLine.gameObject.SetActive(false);
            childImage.color = Color.white;
            narration.text = RpgUiLocalization.Get("m00.memorial.old_woman.narration");
            ShowStory(RpgUiLocalization.Get("m00.memorial.nameplate.old_woman"), artManifest?.M00MemorialWoman);
            RefreshObjective();
        }

        private void ShowXiaodouChoices()
        {
            phase = 4;
            narration.text = RpgUiLocalization.Get("m00.memorial.stage.stuck");
            // The walk's "press interact" prompt no longer applies once the
            // answers are up (it stayed over the choices on phones).
            if (instructions != null)
                instructions.text = "◆ " + RpgUiLocalization.Get("m00.memorial.objective.stage_choose");
            ShowStory(RpgUiLocalization.Get("m00.memorial.nameplate.xiaodou"), artManifest?.M00Xiaodou);
            SetChoices(XiaodouChoiceKeys, 3);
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

        private void SetChoices(string[] keys, int count)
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
                label.text = RpgUiLocalization.Get(keys[i]);
            }
            if (EventSystem.current != null && count > 0)
                EventSystem.current.SetSelectedGameObject(choices[0].gameObject);
        }

        private void SelectChoice(int index)
        {
            if (pauseOverlay != null && pauseOverlay.gameObject.activeSelf)
                return;
            if (phase == 1 && index >= 0 && index < StatueReactionKeys.Length)
            {
                statueReaction = index;
                inscription.gameObject.SetActive(false);
                phase = 2;
                HideChoices();
                RpgInputAdapter.SetGameplayContext();
                narration.text = RpgUiLocalization.Get(StatueAftermathKeys[index]);
                ShowStory(RpgUiLocalization.Get("m00.memorial.nameplate.statue_reaction"), artManifest?.M00MemorialStatue);
                RefreshObjective();
                return;
            }

            if (phase != 4 || index < 0 || index >= XiaodouChoiceKeys.Length)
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
                ? RpgUiLocalization.Get("m00.memorial.xiaodou.outcome.prompt")
                : index == 1
                    ? RpgUiLocalization.Get("m00.memorial.xiaodou.outcome.find_someone")
                    : RpgUiLocalization.Get("m00.memorial.xiaodou.outcome.stay");
            instructions.text = "◆ " + RpgUiLocalization.Get("m00.memorial.roll_call.instruction");
            ShowStory(RpgUiLocalization.Get("m00.memorial.nameplate.square"), artManifest?.M00MemorialStele);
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
            pauseCard = Panel(pauseOverlay.transform, "M00 pause card", Vector2.zero,
                new Vector2(480f, 388f), RpgUiTheme.DialogueBoxColor).rectTransform;
            Transform panel = pauseCard;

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
            // Built on first open: a phone held upright gets its layout now,
            // not at the next rotation.
            ApplyPauseLayout();
        }

        // The card and its rows for the current screen shape and state.
        // Sound and Text speed keep their places while hidden for the
        // exit confirmation.
        private void ApplyPauseLayout()
        {
            if (pauseCard == null)
                return;
            bool phone = phoneAspect > 0f;
            float aspect = phone ? phoneAspect : pauseAspect > 0f ? pauseAspect : 16f / 9f;
            PauseLayout layout = NarrowPortraitPause(aspect, exitConfirmArmed);
            PauseLayout full = exitConfirmArmed ? NarrowPortraitPause(aspect, false) : layout;
            pauseCard.anchoredPosition = layout.Card.center;
            pauseCard.sizeDelta = layout.Card.size;
            Place(pauseHeading, layout.Heading.center - layout.Card.center, layout.Heading.size,
                layout.HeadingSize, phone);
            Place(pauseMessage, layout.Message.center - layout.Card.center, layout.Message.size,
                layout.MessageSize, phone);
            PlacePauseRow(pauseResume, layout.Rows[0], layout, phone);
            PlacePauseRow(pauseAudio, full.Rows[1], layout, phone);
            PlacePauseRow(pauseTextSpeed, full.Rows[2], layout, phone);
            PlacePauseRow(pauseExit, layout.Rows[layout.Rows.Length - 1], layout, phone);
        }

        private static void PlacePauseRow(Button button, Rect row, PauseLayout layout, bool phone)
        {
            if (button == null)
                return;
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = row.center - layout.Card.center;
            rect.sizeDelta = row.size;
            Text caption = button.GetComponentInChildren<Text>(true);
            if (caption == null)
                return;
            caption.fontSize = layout.RowTextSize;
            caption.resizeTextMaxSize = layout.RowTextSize;
            // RpgUiTheme.CreateLabel's landscape minimum is 10.
            caption.resizeTextMinSize = phone ? layout.RowTextSize - 6 : 10;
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
                ? RpgUiLocalization.Get("m00.memorial.pause.heading.confirm")
                : RpgUiLocalization.Get("m00.memorial.pause.heading");
            pauseMessage.text = exitConfirmArmed
                ? RpgUiLocalization.Get("m00.memorial.pause.message.confirm")
                : RpgUiLocalization.Get("m00.memorial.pause.message");
            pauseResumeLabel.text = exitConfirmArmed
                ? RpgUiLocalization.Get("m00.memorial.pause.cancel")
                : RpgUiLocalization.Get("m00.memorial.pause.continue");
            pauseExitLabel.text = exitConfirmArmed
                ? RpgUiLocalization.Get("m00.memorial.pause.confirm_return")
                : RpgUiLocalization.Get("m00.memorial.pause.return");
            pauseAudioLabel.text = RpgAudioBus.IsMuted
                ? RpgUiLocalization.Get("m00.memorial.pause.sound_off")
                : RpgUiLocalization.Get("m00.memorial.pause.sound_on");
            pauseTextSpeedLabel.text = RpgTextSpeed.Caption(
                RpgUiLocalization.Language == RpgUiLocalization.Chinese);
            pauseAudio.gameObject.SetActive(!exitConfirmArmed);
            pauseTextSpeed.gameObject.SetActive(!exitConfirmArmed);
            ApplyPauseLayout();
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
