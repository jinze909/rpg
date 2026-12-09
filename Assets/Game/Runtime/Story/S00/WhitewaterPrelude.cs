using System;
using System.Collections;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    // S00-01 is a deliberately small playable narrative scene inside the
    // existing Bootstrap. This is not a replacement RPG action/quest system:
    // transient presentation is local; dialogue outcomes use Makinom variables.
    public sealed class WhitewaterPrelude : MonoBehaviour
    {
        public const string RollCallKey = "rpg.story.s00.rollcall";
        public const string RepairKey = "rpg.story.s00.cable-repair";
        public const string WorkshopPromiseKey = "rpg.story.s00.workshop-promise";
        public const string HanQiaoRescueKey = "rpg.story.s00.hanqiao-rescue";
        public const string EvacueeEscortedKey = "rpg.story.s00.last-evacuee-escorted";
        public const string SpareRopeCallKey = "rpg.story.s00.spare-rope-call";
        public const string BridgePostKey = "rpg.story.s00.bridge-post";
        public const string SecondBellKey = "rpg.story.s00.second-bell";
        public const string FarBankWarningKey = "rpg.story.s00.far-bank-warning";
        public const string CableHoldKey = "rpg.story.s00.cable-hold";
        public const string ThirdBellKey = "rpg.story.s00.third-bell";
        // The post must be physically beside Shen Li (at ClampX + 58), not
        // a disconnected marker halfway across the bridge.
        private const float BridgePostX = ClampX + 30f;
        // A sightline forward of Shen Li's eastern clamp. Players must
        // approach it physically after the second warning bell.
        private const float FarBankLookoutX = 75f;
        // Warned soldiers advance visibly while the player returns to Shen Li,
        // but only a later ORK battle can resolve the encounter.
        private const float FarBankThreatApproach = 58f;
        // After the player actually braces Shen Li's cable, the three
        // figures close another short gap. They remain scenery, not a battle.
        private const float FarBankThreatAfterHold = 20f;
        private const float FarBankThreatSpeed = 24f;
        private const float WalkSpeed = 175f;
        private const float ClampX = 178f;
        private const float RepairReach = 44f;
        // The wounded civilian's 32px sprite must overlap the player's body
        // before an escort can begin; the wider clamp repair radius does not apply.
        private const float RescueStationReachY = 28f;
        // Two 32px-wide figures need at least one visible pixel of horizontal
        // overlap before the player can take the wounded civilian's arm.
        // The clamp's 44px tool radius would permit a visible gap.
        private const float EvacueeContactReachX = 31f;
        private const float EvacueeContactReachY = 28f;
        // These stage markers are only 26-35 pixels wide, and the player
        // sprite is 32 pixels wide. Do not award a bridge interaction when
        // the two visible bodies are no longer touching.
        private const float BridgeStationReachX = 27f;
        private const float BridgeStationReachY = 30f;
        private const float EvacueeStartX = -72f;
        private const float EvacueeSafeX = -265f;
        private const float SpareRopeTravelSeconds = 0.55f;
        private static readonly Vector2 SpareRopeDispatch = new Vector2(-290f, 51f);
        private static readonly Vector2 SpareRopeDock = new Vector2(ClampX + 30f, 51f);
        private static readonly Vector2 SpareRopeBrace = new Vector2(ClampX - 3f, 30f);
        private static readonly Vector2 DefenseHeroPost = new Vector2(130f, 14f);
        private static readonly Vector2 DefenseEnemyFront = new Vector2(28f, 15f);
        private static readonly Color DefenseImpactTint = new Color(1f, 0.59f, 0.47f);
        private static readonly Color Ink = new Color(0.87f, 0.90f, 0.88f);
        private static readonly Color Brass = new Color(0.91f, 0.72f, 0.40f);
        // A wounded follower needs visible readiness and separation feedback.
        private static readonly Color EvacueeFollowingTint = new Color(0.72f, 0.94f, 0.76f);
        private static readonly Color EvacueeWaitingTint = new Color(1f, 0.60f, 0.35f);
        private readonly Button[] choices = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        // Keep the authored options in both languages while a decision is open.
        // Switching locale is presentation only: it cannot submit a choice.
        private string[] openChoicesEnglish;
        private string[] openChoicesChinese;
        private string shownChoiceLanguage;
        private RpgPixelArtManifest art;
        private RectTransform marker;
        private Image playerFigure;
        private RectTransform sinkingFarSpan;
        private RectTransform stretcher;
        private RectTransform hanQiao;
        private RectTransform rescuePoint;
        private RectTransform shenLiRescueLine;
        private RectTransform soldierRescueHelper;
        private RectTransform lastBoat;
        private RectTransform evacuee;
        private Text evacueeEscortStatus;
        private RectTransform evacueeSafeLine;
        private RectTransform spareRope;
        private RectTransform bridgePost;
        private RectTransform farBankLanternLeft;
        private RectTransform farBankLanternRight;
        private RectTransform farBankLookout;
        private readonly Image[] farBankThreats = new Image[3];
        private AudioSource bellAudio;
        private AudioClip firstBellClip;
        private AudioClip secondBellClip;
        private AudioClip thirdBellClip;
        private AudioClip defenceImpactClip;
        private AudioClip defenceGuardClip;
        private CanvasScaler stageScaler;
        private Image shenLiFigure;
        private Image cable;
        private RectTransform bridgeWalkway;
        private RectTransform bridgeCable;
        private Text narration;
        private Text instructions;
        private Text title;
        private Text stageSubtitle;
        // The chapter title reads as a card that fades, not a caption left
        // floating over the bridge for the whole prologue.
        private Image chapterCard;
        private float chapterShownAt = float.NegativeInfinity;
        public const float ChapterCardSeconds = 5f;
        private const float ChapterCardFadeSeconds = 0.8f;
        /// <summary>The chapter card's current opacity (1 on arrival, 0 once faded).</summary>
        public float ChapterCardAlpha { get; private set; } = 1f;
        private GameObject dialogueBox;
        private Text speakerName;
        private RpgDialoguePager pager;

        /// <summary>Reads the prologue one speaker at a time (nameplate follows the speaker).</summary>
        public RpgDialoguePager Pager => pager;
        private GameObject speakerPlate;
        private float lastStageLayoutAspect = -1f;
        private Button exit;
        private Button next;
        private Button skipCompletedReplay;
        private Text skipCompletedReplayLabel;
        private Action onExit;
        private RpgStoryPauseView repairPause;
        private int repairPauseClosedFrame = -1;
        private WhitewaterDefenseEncounter defenseEncounter;
        private bool defenseStarted;
        private bool defenseWon;
        private bool thirdBellStarted;
        private int phase;
        // S00 station prompts are keyed only to physical reach, phase and
        // selected locale. They never grant actions or copy Makinom state.
        private int shownBridgeCuePhase = -1;
        private bool shownBridgeCueReachable;
        private string shownBridgeCueLanguage;
        private string shownBridgeCueBindings;
        // The S00 movement motor still polls reachability every frame, but
        // formatting five effective Input System binding labels is only
        // necessary after the underlying controls actually change.
        private bool stationBindingsDirty = true;
        private string cachedStationBindings;
        private int rescueMethod;
        // The v1.2 Tax Collector wrench beat consumes two separate earned
        // gameplay interactions; Makinom remains owner of the repair outcome.
        private int clampKnocks;
        // The v1.2 wrench questions are a UI substate of the clamp approach;
        // they do not advance the player's movement or repair phase.
        private bool wrenchQuestionsOpen;
        // Only the third earned safe-line handoff completes S00-04 in v1.2.
        // These are the cook, the straggling wounded soldier and the
        // shield-bearing young soldier, in that fixed authored order.
        private int evacueesRescued;
        private bool shownRescueCueReachable;
        private string shownRescueCueLanguage;
        private string shownRescueCueBindings;
        private bool evacueeWaiting;
        private bool evacueeWaitedOffLane;
        private bool shownEvacueePickupReachable;
        private bool shownEvacueePickupOffLane;
        private string shownEvacueePickupLanguage;
        private string shownEvacueePickupBindings;
        private bool shownEvacueeSafeLineReachable;
        private bool shownEvacueeSafeLineLaneAligned;
        private string shownEvacueeSafeLineLanguage;
        private string shownEvacueeSafeLineBindings;
        private Vector2 walker = new Vector2(-245f, 0f);
        private WhitewaterCrossingWorld crossingWorld;

        // 0: roll call; 1: walk; 2: cable decision; 3: stretcher crossing;
        // 4: workshop promise choice; 5: its response; 6: man overboard;
        // 7: rescue station; 8: Han Qiao boards the last boat;
        // 9: reach the stranded evacuee; 10: escort west; 11: confirm safe crossing;
        // 12: voluntary rope call, first bell and physical guard-post approach;
        // 13: reached bridge post; 14: second bell and the forward sightline;
        // 15: personally spotted troops and return to the cable;
        // 16: the player physically holds the cable beside Shen Li.
        // Phase 17 is the earned, fixed third-bell break after ORK victory;
        // phase 18 is the Twelve Years Later card, not a playable M00.
        public static string SceneTitle => Copy("s00.title");
        public int Phase => phase;
        public int EvacueesRescued => evacueesRescued;
        public bool ThirdBellStarted => thirdBellStarted;
        public Vector2 WalkerPosition => walker;
        public WhitewaterCrossingWorld CrossingWorld => crossingWorld;
        public string CurrentNarration => narration != null ? narration.text : string.Empty;
        public string CurrentInstructions => instructions != null ? instructions.text : string.Empty;
        public bool CanRepair => phase == 1 && Mathf.Abs(walker.x - ClampX) <= RepairReach &&
            Mathf.Abs(walker.y) <= RepairReach;
        public bool CanRescue => phase == 7 &&
            Mathf.Abs(walker.x - RescueStationX(rescueMethod)) <= RepairReach &&
            // The visible rescue station is on the bridge deck. A nearby
            // horizontal position from below the walkway is not a valid haul.
            Mathf.Abs(walker.y) <= RescueStationReachY;
        public Vector2 EvacueePosition => evacuee != null
            ? evacuee.anchoredPosition : Vector2.zero;
        public bool CanHelpEvacuee => phase == 9 && evacuee != null &&
            Mathf.Abs(walker.x - evacuee.anchoredPosition.x) <= EvacueeContactReachX &&
            // Stay on the bridge lane, and require actual sprite overlap in Y.
            // A player below the lane can otherwise touch X while remaining
            // visibly separated from the wounded civilian centered at Y=12.
            Mathf.Abs(walker.y) <= EvacueeContactReachY &&
            Mathf.Abs(walker.y - evacuee.anchoredPosition.y) <= EvacueeContactReachY;
        public bool CanDeliverEvacuee => phase == 10 && evacuee != null &&
            // Stopping near the line is not a rescue if the wounded follower
            // has lost the escort and is still waiting for the player to return.
            !evacueeWaiting && walker.x <= EvacueeSafeX &&
            evacuee.anchoredPosition.x <= EvacueeSafeX + 30f &&
            // A handoff is only valid when the player and the survivor are
            // physically on the same bridge lane, not merely within the
            // broad clamp-tool radius. Otherwise the next pickup can be
            // visibly unreachable from the previous off-lane handoff.
            Mathf.Abs(walker.y - evacuee.anchoredPosition.y) <= EvacueeContactReachY;
        public bool CanTakeBridgePost => phase == 12 && bridgePost != null &&
            Mathf.Abs(walker.x - BridgePostX) <= BridgeStationReachX &&
            Mathf.Abs(walker.y) <= BridgeStationReachY;
        public bool CanWarnFarBank => phase == 14 && farBankLookout != null &&
            Mathf.Abs(walker.x - FarBankLookoutX) <= BridgeStationReachX &&
            Mathf.Abs(walker.y) <= BridgeStationReachY;
        public bool CanHoldCable => phase == 15 && bridgePost != null &&
            Mathf.Abs(walker.x - BridgePostX) <= BridgeStationReachX &&
            Mathf.Abs(walker.y) <= BridgeStationReachY;

        private static float RescueStationX(int choice) =>
            choice == 0 ? 60f : choice == 1 ? ClampX : -70f;

        // A live binding can change without moving the actor or toggling
        // language. Keep station cues in sync with all controls they print:
        // walking, hauling and cancelling. This is UI-only and never writes
        // an input action, Makinom state or gameplay phase.
        private void OnEnable()
        {
            InputSystem.onActionChange += OnStationActionChanged;
            RpgUiLocalization.Changed += RefreshCompletedReplayLabel;
            stationBindingsDirty = true;
        }

        private void OnDisable()
        {
            InputSystem.onActionChange -= OnStationActionChanged;
            RpgUiLocalization.Changed -= RefreshCompletedReplayLabel;
        }

        private void RefreshCompletedReplayLabel()
        {
            if (skipCompletedReplayLabel != null)
                skipCompletedReplayLabel.text = Copy("s00.skip_replay");
        }

        private static bool HasEarnedThirdBell()
        {
            return Maki.Initialized && Maki.Game?.Variables != null &&
                Maki.Game.Variables.GetInt(ThirdBellKey) != 0;
        }

        private void OnStationActionChanged(object source, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged)
                stationBindingsDirty = true;
        }

        private string StationPromptBindingSignature()
        {
            if (!stationBindingsDirty && cachedStationBindings != null)
                return cachedStationBindings;
            cachedStationBindings = string.Concat(
                RpgInputAdapter.GameplayKeyboardMovementLabel(), "|",
                RpgInputAdapter.GameplayKeyboardInteractionLabel(), "|",
                RpgInputAdapter.GameplayGamepadInteractionLabel(), "|",
                RpgInputAdapter.GameplayKeyboardBackLabel(), "|",
                RpgInputAdapter.GameplayGamepadBackLabel());
            stationBindingsDirty = false;
            return cachedStationBindings;
        }

        private static bool Chinese => RpgUiLocalization.Language == RpgUiLocalization.Chinese;

        // M9: S00 copy lives in the saved EchoWell StringTables
        // (tools/localization/strings/s00_whitewater_prologue.json); only the
        // live control labels are substituted here, after the lookup.
        private static string Copy(string key) =>
            WithEffectiveBindings(RpgUiLocalization.Get(key));

        private static string CopyFormat(string key, params object[] args) =>
            WithEffectiveBindings(string.Format(RpgUiLocalization.Get(key), args));

        // Both authored labels of one key, for choices that must re-render
        // after a live language switch while the decision is still open.
        private static string EnglishCopy(string key) =>
            RpgUiLocalization.Get(key, RpgUiLocalization.English);

        private static string ChineseCopy(string key) =>
            RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        private static string WithEffectiveBindings(string message)
        {
            // The stage's two movement prompts must follow the effective
            // keyboard composite too. Saved alternate bindings (e.g. IJKL)
            // must not be advertised as WASD; the live stick is unchanged.
            if (message.Contains("WASD / left stick") ||
                message.Contains("WASD／左摇杆"))
            {
                string movement = RpgInputAdapter.GameplayKeyboardMovementLabel();
                message = Chinese
                    ? message.Replace("WASD／左摇杆",
                        string.IsNullOrEmpty(movement) ? "左摇杆" : movement + "／左摇杆")
                    : message.Replace("WASD / left stick",
                        string.IsNullOrEmpty(movement) ? "left stick" : movement + " / left stick");
            }
            // The two walkable S00 phases handle Gameplay/Back (not a
            // fixed Escape/Pad B shortcut). Saved remaps must update both
            // locale prompts without changing the original input owner.
            if (message.Contains("Esc / Pad B") ||
                message.Contains("Esc／手柄 B"))
            {
                string keyboardBack = RpgInputAdapter.GameplayKeyboardBackLabel();
                string gamepadBack = RpgInputAdapter.GameplayGamepadBackLabel();
                string padBack = string.IsNullOrEmpty(gamepadBack) ? string.Empty
                    : (Chinese ? "手柄 " : "Pad ") + gamepadBack;
                string backLabel = !string.IsNullOrEmpty(keyboardBack) && !string.IsNullOrEmpty(padBack)
                    ? keyboardBack + (Chinese ? "／" : " / ") + padBack
                    : !string.IsNullOrEmpty(keyboardBack) ? keyboardBack
                    : !string.IsNullOrEmpty(padBack) ? padBack
                    : Chinese ? "返回" : "Back";
                message = Chinese
                    ? message.Replace("Esc／手柄 B", backLabel)
                    : message.Replace("Esc / Pad B", backLabel);
            }
            // Only scripted instructions with the original action pair
            // are rewritten. Resolve both effective bindings from Gameplay/Ring
            // so neither keyboard nor gamepad hints lie after a saved remap.
            if (!message.Contains("E / Pad A") && !message.Contains("E／手柄 A"))
                return message;
            string key = RpgInputAdapter.GameplayKeyboardInteractionLabel();
            string pad = RpgInputAdapter.GameplayGamepadInteractionLabel();
            string padLabel = string.IsNullOrEmpty(pad) ? string.Empty
                : (Chinese ? "手柄 " : "Pad ") + pad;
            string separator = Chinese ? "／" : " / ";
            string prompt = !string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(padLabel)
                ? key + separator + padLabel
                : !string.IsNullOrEmpty(key) ? key
                : !string.IsNullOrEmpty(padLabel) ? padLabel
                : Chinese ? "互动" : "Interact";
            return Chinese
                ? message.Replace("E／手柄 A", prompt)
                : message.Replace("E / Pad A", prompt);
        }

        public void Begin(Action exitAction)
        {
            onExit = exitAction;
            defenseEncounter = GetComponentInParent<WhitewaterDefenseEncounter>();
            defenseStarted = false;
            defenseWon = false;
            thirdBellStarted = false;
            phase = 0;
            clampKnocks = 0;
            wrenchQuestionsOpen = false;
            // The existing InputSystemUIInputModule owns dialogue navigation.
            RpgInputAdapter.SetUiContext();
            RpgInputAdapter.EnsureEventSystem(transform);
            // UGUI Cancel goes to the focused control instead of bubbling to S00.
            // Forward it to the existing exit path without a second input owner.

            var canvas = new GameObject("S00 Whitewater playable canvas",
                typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            // S00 shares the existing saved M6 SFX mixer/mute preference with
            // the playable EchoWell trial; no parallel audio bus is created.
            bellAudio = canvas.gameObject.AddComponent<AudioSource>();
            bellAudio.playOnAwake = false;
            bellAudio.spatialBlend = 0f;
            RpgAudioBus.Route(bellAudio);
            stageScaler = canvas.gameObject.AddComponent<CanvasScaler>();
            stageScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            stageScaler.referenceResolution = new Vector2(960f, 540f);
            RpgUiTheme.FitReferenceArea(stageScaler);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            CreateFullCanvasNightBackdrop(canvas.transform);

            chapterCard = RpgUiTheme.CreateBorderedPanel(canvas.transform, "S00 chapter card",
                new Vector2(0f, 189f), new Vector2(600f, 92f));
            chapterShownAt = Time.unscaledTime;
            title = Label(canvas.transform, SceneTitle, 28,
                new Vector2(0f, 209f), new Vector2(740f, 48f), Brass);
            stageSubtitle = Label(canvas.transform, Copy("s00.subtitle"), 17,
                new Vector2(0f, 168f), new Vector2(750f, 34f), Ink);
            art = RpgPixelArtManifest.LoadDefault();
            AddTiledArt(canvas.transform, "S00 ferry water",
                new Vector2(0f, 34f), new Vector2(790f, 180f),
                HarborSprite(HarborTileKind.WaterCalm));
            AddTiledArt(canvas.transform, "S00 shallow water",
                new Vector2(-267f, 83f), new Vector2(224f, 32f),
                HarborSprite(HarborTileKind.WaterShallow));
            AddTiledArt(canvas.transform, "S00 bridge wash",
                new Vector2(0f, -19f), new Vector2(720f, 32f),
                HarborSprite(HarborTileKind.WaterFoam));
            bridgeWalkway = AddTiledArt(canvas.transform, "S00 bridge walkway",
                new Vector2(0f, 12f), new Vector2(720f, 32f),
                HarborSprite(HarborTileKind.BridgePlank)).rectTransform;
            sinkingFarSpan = AddTiledArt(canvas.transform, "S00 sinking far span",
                new Vector2(-180f, 12f), new Vector2(360f, 32f),
                art?.SinkingFarBridge).rectTransform;
            sinkingFarSpan.gameObject.SetActive(false);
            bridgeCable = AddTiledArt(canvas.transform, "S00 main cable",
                new Vector2(0f, 34f), new Vector2(690f, 4f),
                art?.WhitewaterBraidedLine, 1f).rectTransform;
            cable = AddArt(canvas.transform, "Loose cable clamp",
                new Vector2(ClampX, 12f), art?.ClampCableLoose);
            shenLiFigure = AddArt(canvas.transform, "S00 Shen Li",
                new Vector2(ClampX + 58f, 18f), art?.ShenLiBridgeIdle);
            stretcher = AddArt(canvas.transform, "S00 rescue stretcher",
                new Vector2(-320f, 23f), art?.RescueStretcher).rectTransform;

            // The last boat and Han Qiao stay hidden until the rescue opens.
            lastBoat = AddArt(canvas.transform, "S00 last boat",
                new Vector2(295f, 91f), art?.WhitewaterFerryDeck).rectTransform;
            hanQiao = AddArt(canvas.transform, "S00 Han Qiao in water",
                new Vector2(-70f, 92f), art?.HanQiaoInWater).rectTransform;
            rescuePoint = AddArt(canvas.transform, "S00 rescue station",
                new Vector2(ClampX, 12f), HarborSprite(HarborTileKind.MooringPost))
                .rectTransform;
            rescuePoint.GetComponent<Image>().color = Brass;
            soldierRescueHelper = AddArt(canvas.transform, "S00 soldier rescue helper",
                new Vector2(RescueStationX(2) - 38f, 12f), art?.WhitewaterRescuerReady)
                .rectTransform;
            soldierRescueHelper.gameObject.SetActive(false);
            shenLiRescueLine = AddTiledArt(canvas.transform, "S00 Shen Li thrown rescue line",
                new Vector2(83f, 55f), new Vector2(315f, 4f),
                art?.WhitewaterBraidedLine, 1f).rectTransform;
            shenLiRescueLine.localRotation = Quaternion.Euler(0f, 0f, -13.6f);
            shenLiRescueLine.gameObject.SetActive(false);
            lastBoat.gameObject.SetActive(false);
            hanQiao.gameObject.SetActive(false);
            rescuePoint.gameObject.SetActive(false);

            // Keep the safety line and follower status legible independently
            // of the character art and colour-dependent guidance.
            evacueeSafeLine = Panel(canvas.transform, "S00 evacuation safe line",
                new Vector2(EvacueeSafeX, 12f), new Vector2(14f, 62f),
                new Color(0.66f, 0.84f, 0.59f)).rectTransform;
            evacuee = AddArt(canvas.transform, "S00 last evacuee",
                new Vector2(EvacueeStartX, 12f), art?.WhitewaterRetreatCook).rectTransform;
            evacueeEscortStatus = Label(evacuee, "", 12,
                new Vector2(0f, 32f), new Vector2(82f, 20f), Ink);
            evacueeEscortStatus.gameObject.name = "S00 evacuee escort status";
            evacueeEscortStatus.raycastTarget = false;
            evacueeEscortStatus.gameObject.SetActive(false);
            evacueeSafeLine.gameObject.SetActive(false);
            evacuee.gameObject.SetActive(false);

            spareRope = AddArt(canvas.transform, "S00 spare rope at clamp",
                SpareRopeDock, art?.SpareRescueRope).rectTransform;
            spareRope.gameObject.SetActive(false);
            bridgePost = AddArt(canvas.transform, "S00 bridge defence post",
                new Vector2(BridgePostX, 12f), HarborSprite(HarborTileKind.MooringPost))
                .rectTransform;
            bridgePost.GetComponent<Image>().color = Brass;
            bridgePost.gameObject.SetActive(false);
            farBankLanternLeft = AddArt(canvas.transform, "S00 far bank lantern left",
                new Vector2(-293f, 90f), HarborSprite(HarborTileKind.LanternPost))
                .rectTransform;
            farBankLanternRight = AddArt(canvas.transform, "S00 far bank lantern right",
                new Vector2(-256f, 90f), HarborSprite(HarborTileKind.LanternPost))
                .rectTransform;
            farBankLanternLeft.gameObject.SetActive(false);
            farBankLanternRight.gameObject.SetActive(false);
            farBankLookout = AddArt(canvas.transform, "S00 forward lookout",
                new Vector2(FarBankLookoutX, 12f), HarborSprite(HarborTileKind.LanternPost))
                .rectTransform;
            farBankLookout.GetComponent<Image>().color = Brass;
            farBankLookout.gameObject.SetActive(false);
            playerFigure = AddArt(canvas.transform, "S00 player",
                new Vector2(walker.x, 12f), art?.FerryGuideIdle);
            marker = playerFigure.rectTransform;
            for (int i = 0; i < farBankThreats.Length; i++)
            {
                farBankThreats[i] = AddArt(canvas.transform, "S00 far-bank approaching figure " + i,
                    new Vector2(-283f + i * 34f, 22f), art?.BridgeGuardIdle);
                farBankThreats[i].gameObject.SetActive(false);
            }

            Image dialogueBoxImage = Panel(canvas.transform, "S00 dialogue box",
                new Vector2(0f, -112f), new Vector2(860f, 118f), new Color(0.06f, 0.08f, 0.11f, 0.90f));
            Outline dialogueBoxOutline = dialogueBoxImage.gameObject.AddComponent<Outline>();
            dialogueBoxOutline.effectColor = new Color(0.72f, 0.63f, 0.44f, 0.85f);
            dialogueBoxOutline.effectDistance = new Vector2(2f, -2f);
            dialogueBox = dialogueBoxImage.gameObject;
            Image speakerPlateImage = Panel(canvas.transform, "S00 speaker plate",
                new Vector2(-338f, -44f), new Vector2(184f, 28f), new Color(0.10f, 0.13f, 0.18f, 0.96f));
            Outline speakerPlateOutline = speakerPlateImage.gameObject.AddComponent<Outline>();
            speakerPlateOutline.effectColor = new Color(0.72f, 0.63f, 0.44f, 0.85f);
            speakerPlateOutline.effectDistance = new Vector2(2f, -2f);
            Text speakerPlateLabel = Label(speakerPlateImage.transform, Copy("s00.speaker_plate"), 15,
                Vector2.zero, new Vector2(176f, 24f), Brass);
            speakerPlateLabel.alignment = TextAnchor.MiddleCenter;
            speakerPlate = speakerPlateImage.gameObject;
            speakerName = speakerPlateLabel;
            narration = Label(canvas.transform, "", 18,
                new Vector2(0f, -98f), new Vector2(824f, 68f), Ink);
            narration.alignment = TextAnchor.UpperLeft;
            narration.lineSpacing = 1.25f;
            narration.horizontalOverflow = HorizontalWrapMode.Wrap;
            instructions = Label(canvas.transform, "", 14,
                new Vector2(0f, -149f), new Vector2(824f, 26f), Brass);
            instructions.alignment = TextAnchor.MiddleLeft;
            // One speaker per page: the sergeant, Shen Li, Han Qiao and the
            // two bit parts (Ma Xiaoliu at roll call, the stranded cook) each
            // get their own line with the nameplate turning to them.
            pager = RpgDialoguePager.AttachScene(narration, speakerPlateLabel, null, null,
                EnglishCopy("s00.speaker.sergeant"), ChineseCopy("s00.speaker.sergeant"),
                EnglishCopy("s00.speaker.shen_li"), ChineseCopy("s00.speaker.shen_li"),
                EnglishCopy("s00.speaker.han_qiao"), ChineseCopy("s00.speaker.han_qiao"),
                "Ma Xiaoliu", "马小六", "Cook", "炊事兵");
            pager.SpeakerPages = true;
            // Paging now supplies a focused control even during committed
            // walk beats. Route Cancel through their existing pause guard.
            pager.NextButton.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(RequestStageExit);
            for (int i = 0; i < choices.Length; i++)
            {
                int choice = i;
                choices[i] = Button(canvas.transform, "S00 choice " + i,
                    new Vector2((i - 1) * 250f, -192f), new Vector2(232f, 50f),
                    () => Choose(choice));
                choices[i].gameObject.AddComponent<RpgActionMenuCancelHandler>()
                    .Initialize(Close);
                choiceLabels[i] = Label(choices[i].transform, "", 17,
                    Vector2.zero, new Vector2(224f, 48f), Ink);
                pager.HoldChoices(choices[i]);
            }
            next = Button(canvas.transform, "S00 continue to workshop",
                new Vector2(145f, -245f), new Vector2(228f, 29f), ContinueScene);
            next.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(Close);
            Label(next.transform, Copy("s00.button.workshop"), 14,
                Vector2.zero, new Vector2(222f, 27f), Ink);
            next.gameObject.SetActive(false);
            pager.HoldChoices(next);
            exit = Button(canvas.transform, "S00 return to Bootstrap",
                new Vector2(388f, 232f), new Vector2(144f, 32f), RequestStageExit);
            exit.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(Close);
            Label(exit.transform, Copy("s00.button.back_to_entry"), 14,
                Vector2.zero, new Vector2(136f, 28f), Ink);

            // A completed S00 can be skipped on replay, but never resumed from
            // an unearned checkpoint. The existing Makinom third-bell fact is
            // the sole gate; this button grants no battle or quest reward.
            skipCompletedReplay = Button(canvas.transform,
                "S00 skip completed prologue", Vector2.zero,
                new Vector2(180f, 28f), SkipCompletedPrologue);
            skipCompletedReplay.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(Close);
            RectTransform skipRect = (RectTransform)skipCompletedReplay.transform;
            skipRect.anchorMin = skipRect.anchorMax = new Vector2(1f, 1f);
            skipRect.anchoredPosition = new Vector2(-18f, -18f);
            skipRect.sizeDelta = new Vector2(180f, 28f);
            skipCompletedReplayLabel = Label(skipCompletedReplay.transform, "", 13,
                Vector2.zero, new Vector2(176f, 26f), Ink);
            skipCompletedReplay.gameObject.SetActive(HasEarnedThirdBell());
            RefreshCompletedReplayLabel();
            ShowRollCall();
            RefreshStageLayout(true);
            AttachCrossingWorld(canvas);
        }

        // The tile-map world is presentation only. If it cannot be built the
        // flat stage remains fully playable, so a failure never blocks S00.
        private void AttachCrossingWorld(Canvas canvas)
        {
            try
            {
                crossingWorld = WhitewaterCrossingWorld.Attach(this, canvas);
            }
            catch (Exception error)
            {
                crossingWorld = null;
                Debug.LogWarning("S00 keeps its flat stage; the crossing world failed to build: " + error);
            }
        }

        // Keep real UGUI options reachable at extreme aspect ratios. The
        // original 960x540 positions put left/right dialogue choices outside
        // a portrait viewport and the lower action row below a 32:9 screen.
        // Layout is presentation only: the same callbacks, ORK authority and
        // Makinom choice outcomes remain wired to these exact buttons.
        private static Vector2[] StageLayoutSlots(float aspect)
        {
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                aspect = 16f / 9f;

            if (aspect <= 0.95f)
                return new[]
                {
                    new Vector2(0f, 209f), new Vector2(0f, 168f),
                    new Vector2(0f, -45f), new Vector2(0f, -105f),
                    new Vector2(0f, -150f), new Vector2(0f, -204f),
                    new Vector2(0f, -258f), new Vector2(0f, -300f),
                    new Vector2(0f, -343f)
                };

            if (aspect >= 2.55f)
            {
                float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y;
                return new[]
                {
                    new Vector2(0f, halfHeight - 30f),
                    new Vector2(0f, halfHeight - 75f),
                    new Vector2(0f, halfHeight - 136f),
                    new Vector2(0f, halfHeight - 198f),
                    new Vector2(-250f, halfHeight - 245f),
                    new Vector2(0f, halfHeight - 245f),
                    new Vector2(250f, halfHeight - 245f),
                    new Vector2(145f, halfHeight - 296f),
                    // The way back sits in the top-right corner, off the bridge.
                    new Vector2(400f, halfHeight - 22f)
                };
            }

            // Landscape uses the on-location layout every other scene uses:
            // the dialogue box along the bottom, the prompt in its lower
            // left, the answers in a column on the right above it, and the
            // continue control in the box's lower right.
            return new[]
            {
                new Vector2(0f, 238f), new Vector2(0f, 212f),
                // Keep the body below the 30px speaker plate and its 2px outline.
                new Vector2(0f, -140f), new Vector2(-130f, -232f),
                ChoiceSlot(0, 3), ChoiceSlot(1, 3), ChoiceSlot(2, 3),
                RpgUiTheme.DialogueAdvancePosition,
                // The way back sits in the top-right corner, off the bridge
                // and clear of the chapter card.
                new Vector2(396f, 240f)
            };
        }

        private static Vector2[] TwoChoiceLayoutSlots(float aspect)
        {
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                aspect = 16f / 9f;

            // Keep the two authored wrench questions balanced instead of
            // leaving the third, unused choice slot as an empty center gap.
            if (aspect <= 0.95f)
                return new[]
                {
                    new Vector2(0f, -150f), new Vector2(0f, -258f)
                };

            if (aspect >= 2.55f)
            {
                float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y;
                return new[]
                {
                    new Vector2(-125f, halfHeight - 245f),
                    new Vector2(125f, halfHeight - 245f)
                };
            }

            return new[] { ChoiceSlot(0, 2), ChoiceSlot(1, 2) };
        }

        private const float ChoiceColumnX = 300f;

        private static Vector2 ChoiceSlot(int index, int count) =>
            new Vector2(ChoiceColumnX, RpgUiTheme.ChoicePosition(index, count).y);

        private static bool LandscapeLayout(float aspect) => aspect > 0.95f && aspect < 2.55f;

        private void FadeChapterCard()
        {
            if (chapterCard == null || ChapterCardAlpha <= 0f)
                return;
            float age = Time.unscaledTime - chapterShownAt;
            ChapterCardAlpha = Mathf.Clamp01(1f - (age - ChapterCardSeconds) / ChapterCardFadeSeconds);
            foreach (Graphic part in chapterCard.GetComponentsInChildren<Graphic>(true))
                part.canvasRenderer.SetAlpha(ChapterCardAlpha);
            if (title != null)
                title.canvasRenderer.SetAlpha(ChapterCardAlpha);
            if (stageSubtitle != null)
                stageSubtitle.canvasRenderer.SetAlpha(ChapterCardAlpha);
        }

        // A screen shape to lay out for instead of the live screen's (the
        // capture matrix in tests); zero follows the screen.
        private float layoutAspectOverride;

        /// <summary>
        /// Lay the stage out for a screen of this shape (tests capture each
        /// supported shape); zero or less goes back to the live screen.
        /// </summary>
        public void LayoutForAspect(float aspect)
        {
            layoutAspectOverride = aspect > 0f && !float.IsInfinity(aspect) ? aspect : 0f;
            RefreshStageLayout(true);
        }

        private void RefreshStageLayout(bool force = false)
        {
            if (title == null || stageSubtitle == null || exit == null)
                return;
            float aspect = layoutAspectOverride > 0f ? layoutAspectOverride :
                (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            if (!force && Mathf.Abs(lastStageLayoutAspect - aspect) < 0.01f)
                return;
            lastStageLayoutAspect = aspect;
            repairPause?.LayoutForViewportAspect(aspect);
            Vector2[] slots = StageLayoutSlots(aspect);
            title.rectTransform.anchoredPosition = slots[0];
            stageSubtitle.rectTransform.anchoredPosition = slots[1];
            if (chapterCard != null)
                chapterCard.rectTransform.anchoredPosition = 0.5f * (slots[0] + slots[1]);
            narration.rectTransform.anchoredPosition = slots[2];
            instructions.rectTransform.anchoredPosition = slots[3];
            Vector2[] twoChoiceSlots = openChoicesEnglish != null &&
                openChoicesEnglish.Length == 2 ? TwoChoiceLayoutSlots(aspect) : null;
            for (int i = 0; i < choices.Length; i++)
            {
                Vector2 position = twoChoiceSlots != null && i < twoChoiceSlots.Length
                    ? twoChoiceSlots[i] : slots[i + 4];
                ((RectTransform)choices[i].transform).anchoredPosition = position;
            }
            ((RectTransform)next.transform).anchoredPosition = slots[7];
            ((RectTransform)exit.transform).anchoredPosition = slots[8];

            bool landscape = LandscapeLayout(aspect);
            var box = (RectTransform)dialogueBox.transform;
            var plate = (RectTransform)speakerPlate.transform;
            if (landscape)
            {
                box.anchoredPosition = RpgUiTheme.DialogueBoxPosition;
                box.sizeDelta = RpgUiTheme.DialogueBoxSize;
                plate.anchoredPosition = RpgUiTheme.NameplatePosition;
                plate.sizeDelta = RpgUiTheme.NameplateSize;
            }
            else
            {
                box.anchoredPosition = slots[2] + new Vector2(0f, -14f);
                box.sizeDelta = new Vector2(860f, 118f);
                plate.anchoredPosition = slots[2] + new Vector2(-338f, 54f);
                plate.sizeDelta = new Vector2(184f, 28f);
            }
            speakerName.rectTransform.sizeDelta = plate.sizeDelta - new Vector2(12f, 4f);
            Vector2 choiceSize = landscape ? RpgUiTheme.ChoiceSize : new Vector2(232f, 50f);
            for (int i = 0; i < choices.Length; i++)
            {
                ((RectTransform)choices[i].transform).sizeDelta = choiceSize;
                choiceLabels[i].rectTransform.sizeDelta = choiceSize - new Vector2(16f, 4f);
            }
            if (chapterCard != null)
                chapterCard.rectTransform.sizeDelta = landscape ? new Vector2(440f, 58f) : new Vector2(600f, 92f);

            // In portrait, constrain narrative copy to the actual Canvas
            // width instead of letting labels bleed behind the entry screen.
            float logicalWidth = RpgUiTheme.LogicalCanvasSize(aspect).x;
            bool portrait = aspect <= 0.95f;
            float textWidth = Mathf.Max(240f, logicalWidth - 30f);
            title.rectTransform.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal, portrait ? Mathf.Min(580f, textWidth) : 580f);
            stageSubtitle.rectTransform.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal, portrait ? Mathf.Min(580f, textWidth) : 580f);
            narration.rectTransform.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal, portrait ? Mathf.Min(840f, textWidth) : 840f);
            narration.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, landscape ? 96f : 68f);
            instructions.rectTransform.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal, portrait ? Mathf.Min(790f, textWidth) : landscape ? 560f : 790f);
        }

        private void ShowRollCall()
        {
            narration.text = Copy("s00.rollcall.narration");
            instructions.text = Copy("s00.rollcall.prompt");
            // v1.2 P0: each reply is audible. The third reply occurs only
            // after the sergeant calls the player's name a second time.
            ShowChoiceKeys("s00.rollcall.choice.here", "s00.rollcall.choice.nut",
                "s00.rollcall.choice.second_call");
        }

        private void Choose(int choice)
        {
            if (choice < 0 || choice > 2)
                return;
            if (phase == 0)
            {
                if (skipCompletedReplay != null)
                    skipCompletedReplay.gameObject.SetActive(false);
                if (Maki.Initialized && Maki.Game?.Variables != null)
                    Maki.Game.Variables.Set(RollCallKey, choice + 1);
                phase = 1;
                wrenchQuestionsOpen = true;
                HideChoices();
                RpgInputAdapter.SetUiContext();
                string replyKey = choice == 0 ? "s00.rollcall.reply.here"
                    : choice == 1 ? "s00.rollcall.reply.nut"
                    : "s00.rollcall.reply.second_call";
                // Keep the complete authored Ma Xiaoliu beat audible before
                // the wrench questions; the scene script includes his belt,
                // his latrine excuse and the soldiers' laugh.
                narration.text = CopyFormat("s00.rollcall.ma_xiaoliu", Copy(replyKey));
                instructions.text = Copy("s00.wrench.prompt");
                ShowChoiceKeys("s00.wrench.choice.why", "s00.wrench.choice.name");
            }
            else if (phase == 1 && wrenchQuestionsOpen)
            {
                // Both authored questions lead to the same instruction; the
                // second wrench's nickname is revealed after the two knocks.
                if (choice > 1)
                    return;
                wrenchQuestionsOpen = false;
                HideChoices();
                RpgInputAdapter.SetGameplayContext();
                narration.text = Copy("s00.wrench.knock_twice");
                instructions.text = Copy("s00.wrench.walk_prompt");
            }
            else if (phase == 2)
            {
                if (Maki.Initialized && Maki.Game?.Variables != null)
                    Maki.Game.Variables.Set(RepairKey, choice + 1);
                phase = 3;
                HideChoices();
                cable.color = new Color(0.82f, 0.97f, 0.80f);
                RpgStoryArtResolver.ApplyPixelSprite(cable, art?.ClampCableTaut);
                RpgStoryArtResolver.ApplyPixelSprite(shenLiFigure, art?.ShenLiTurnClamp);
                RpgInputAdapter.SetUiContext();
                narration.text = Copy(
                    choice == 2 ? "s00.clamp.result.demo"
                    : choice == 1 ? "s00.clamp.result.wedge"
                    : "s00.clamp.result.plate");
                instructions.text = Copy("s00.clamp.stretcher_prompt");
                StartCoroutine(CrossStretcher());
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(exit.gameObject);
            }
            else if (phase == 4)
            {
                if (Maki.Initialized && Maki.Game?.Variables != null)
                    Maki.Game.Variables.Set(WorkshopPromiseKey, choice + 1);
                phase = 5;
                HideChoices();
                // The workshop invitation remains a conversation choice,
                // not a hidden promise that changes rescue or battle outcomes.
                // These are the three authored reactions in v1.2 P0.
                narration.text = Copy(
                    choice == 0 ? "s00.workshop.reply.come"
                    : choice == 1 ? "s00.workshop.reply.later"
                    : "s00.workshop.reply.nut");
                // Do not expose internal S00 prototype numbering in playable prose.
                instructions.text = Copy("s00.workshop.river_cry");
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(exit.gameObject);
                next.gameObject.name = "S00 continue to last boat";
                Text nextLabel = next.GetComponentInChildren<Text>(true);
                if (nextLabel != null)
                    nextLabel.text = Copy("s00.button.last_boat");
                next.gameObject.SetActive(true);
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(next.gameObject);
            }
            else if (phase == 6)
            {
                // A method is not a rescue: the player must reach a real
                // station and confirm the physical interaction first.
                rescueMethod = choice;
                phase = 7;
                shownRescueCueLanguage = null;
                HideChoices();
                RpgInputAdapter.SetGameplayContext();
                rescuePoint.anchoredPosition = new Vector2(RescueStationX(choice), 12f);
                rescuePoint.gameObject.SetActive(true);
                shenLiRescueLine.gameObject.SetActive(choice == 1);
                soldierRescueHelper.gameObject.SetActive(choice == 2);
                if (choice == 2)
                    soldierRescueHelper.GetComponent<Image>().sprite = art?.WhitewaterRescuerReady;
                narration.text = Copy(
                    choice == 0 ? "s00.rescue.plan.self"
                    : choice == 1 ? "s00.rescue.plan.shen_li"
                    : "s00.rescue.plan.soldiers");
                instructions.text = Copy("s00.rescue.plan_prompt");
            }
        }

        private void ContinueScene()
        {
            if (phase == 3)
                ShowWorkshopPromise();
            else if (phase == 5)
                ShowLastBoat();
            else if (phase == 8)
                ShowFinalRetreat();
            else if (phase == 11)
                CallForSpareRope();
            else if (phase == 13)
                WitnessSecondBell();
        }

        private void ShowLastBoat()
        {
            if (phase != 5 || next == null || !next.gameObject.activeInHierarchy)
                return;
            phase = 6;
            next.gameObject.SetActive(false);
            RpgStoryArtResolver.ApplyPixelSprite(hanQiao.GetComponent<Image>(), art?.HanQiaoInWater);
            hanQiao.gameObject.SetActive(true);
            lastBoat.gameObject.SetActive(true);
            ShowRescueChoices();
        }

        // Picking a rescuer is reversible until the player has actually
        // reached their station and pulled Han Qiao free. The boat and
        // Makinom rescue result must never advance on a cancelled plan.
        private void ShowRescueChoices()
        {
            RpgInputAdapter.SetUiContext();
            narration.text = Copy("s00.rescue.splash");
            instructions.text = Copy("s00.rescue.choose_prompt");
            ShowChoiceKeys("s00.rescue.choice.self", "s00.rescue.choice.shen_li",
                "s00.rescue.choice.soldiers");
        }

        // A rescuer plan only places a station. Use the live player position
        // to explain when the physical hauling action becomes available,
        // including after a saved language or input-binding change. This is
        // presentation only and never performs the rescue automatically.
        private void RefreshRescueStationReachCue()
        {
            if (phase != 7 || instructions == null)
                return;
            bool canHaul = CanRescue;
            string language = RpgUiLocalization.Language;
            string bindings = StationPromptBindingSignature();
            if (shownRescueCueLanguage == language &&
                shownRescueCueReachable == canHaul &&
                shownRescueCueBindings == bindings)
                return;
            shownRescueCueReachable = canHaul;
            shownRescueCueLanguage = language;
            shownRescueCueBindings = bindings;
            instructions.text = canHaul
                ? Copy("s00.rescue.cue.at_station")
                : Copy("s00.rescue.cue.not_at_station");
        }

        private void CancelUncommittedRescue()
        {
            if (phase != 7)
                return;
            // Restore the choice without resetting the player's position,
            // progressing Han Qiao's boat, or writing the Makinom outcome.
            rescueMethod = -1;
            rescuePoint.gameObject.SetActive(false);
            shenLiRescueLine.gameObject.SetActive(false);
            soldierRescueHelper.gameObject.SetActive(false);
            phase = 6;
            ShowRescueChoices();
            // Returning from an uncommitted plan does not replay the orders the
            // player already read to reach those choices.
            pager?.FinishAll();
            RestoreReadyChoiceFocus();
        }

        private void FinishRescue()
        {
            if (!CanRescue)
                return;
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(HanQiaoRescueKey, rescueMethod + 1);
            phase = 8;
            RpgStoryArtResolver.ApplyPixelSprite(hanQiao.GetComponent<Image>(),
                art?.HanQiaoBeingHauled);
            rescuePoint.gameObject.SetActive(false);
            shenLiRescueLine.gameObject.SetActive(false);
            if (rescueMethod == 2)
                soldierRescueHelper.GetComponent<Image>().sprite = art?.WhitewaterRescuerHauling;
            else
                soldierRescueHelper.gameObject.SetActive(false);
            RpgInputAdapter.SetUiContext();
            narration.text = Copy(
                rescueMethod == 0
                    ? "s00.rescue.done.self"
                    : rescueMethod == 1
                        ? "s00.rescue.done.shen_li"
                        : "s00.rescue.done.soldiers");
            instructions.text = Copy("s00.rescue.medics");
            StartCoroutine(BoatTakesHanQiao());
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(exit.gameObject);
        }

        private IEnumerator BoatTakesHanQiao()
        {
            Vector2 start = hanQiao.anchoredPosition;
            float elapsed = 0f;
            while (elapsed < 2f && hanQiao != null)
            {
                elapsed += Time.unscaledDeltaTime;
                Vector2 next = Vector2.Lerp(start,
                    new Vector2(290f, 100f), Mathf.Clamp01(elapsed / 2f));
                // Both endpoints are authored on whole canvas pixels. The
                // initial rescue must show movement on its FIRST frame,
                // even when the first 2-second interpolation is below 0.5px.
                // Ceil preserves eastward progress and remains integer-only;
                // nearest rounding could leave the officer visibly frozen.
                hanQiao.anchoredPosition = new Vector2(
                    Mathf.Ceil(next.x), Mathf.Ceil(next.y));
                yield return null;
            }
            if (phase == 8 && next != null)
            {
                RpgStoryArtResolver.ApplyPixelSprite(hanQiao.GetComponent<Image>(), art?.HanQiaoOnShore);
                instructions.text = Copy("s00.rescue.boarded");
                next.gameObject.name = "S00 continue to final retreat";
                Text label = next.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.text = Copy("s00.button.help_cook");
                next.gameObject.SetActive(true);
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(next.gameObject);
            }
        }

        private void ShowFinalRetreat()
        {
            if (phase != 8 || next == null || !next.gameObject.activeInHierarchy)
                return;
            phase = 9;
            evacueesRescued = 0;
            shownEvacueePickupLanguage = null;
            shownEvacueePickupBindings = null;
            next.gameObject.SetActive(false);
            soldierRescueHelper.gameObject.SetActive(false);
            // The script says the last boat departs. Move the actual boat
            // and its rescued passenger out of the scene together instead
            // of leaving Han Qiao visible on a stationary boat.
            StartCoroutine(LastBoatDeparts());
            evacuee.anchoredPosition = new Vector2(EvacueeStartX, 12f);
            evacuee.GetComponent<Image>().sprite = art?.WhitewaterRetreatCook;
            evacuee.GetComponent<Image>().color = Color.white;
            evacueeEscortStatus.gameObject.SetActive(false);
            evacuee.gameObject.SetActive(true);
            evacueeSafeLine.gameObject.SetActive(true);
            RpgInputAdapter.SetGameplayContext();
            narration.text = Copy("s00.evac.cook_collapses");
            instructions.text = Copy("s00.evac.intro_prompt");
        }

        private IEnumerator LastBoatDeparts()
        {
            if (lastBoat == null || hanQiao == null)
                yield break;

            Vector2 boatDock = lastBoat.anchoredPosition;
            Vector2 passengerDock = hanQiao.anchoredPosition;
            const float travel = 320f;
            const float duration = 1.25f;
            float elapsed = 0f;
            // Unscaled time matches the preceding boarding animation.
            // This is presentation only: the Makinom rescue result was
            // already earned at the actual physical rescue interaction.
            while (elapsed < duration && lastBoat != null && hanQiao != null)
            {
                elapsed += Time.unscaledDeltaTime;
                // Round the ONE shared travel displacement, not each actor
                // separately: both point-filtered sprites stay on whole
                // canvas pixels without drifting apart while the boat sails.
                float displacement = Mathf.Round(
                    travel * Mathf.Clamp01(elapsed / duration));
                Vector2 move = new Vector2(displacement, 0f);
                lastBoat.anchoredPosition = boatDock + move;
                hanQiao.anchoredPosition = passengerDock + move;
                yield return null;
            }
            if (lastBoat != null)
                lastBoat.gameObject.SetActive(false);
            if (hanQiao != null)
                hanQiao.gameObject.SetActive(false);
        }

        // The amber civilian is a physical pickup, not a dialogue shortcut.
        // Show immediate on/off-lane reach feedback before a player presses E.
        // This is UI only: it never changes phase, follower state or Makinom.
        private void RefreshEvacueePickupReachCue()
        {
            if (phase != 9 || instructions == null || evacuee == null)
                return;
            bool reachable = CanHelpEvacuee;
            bool offLane = Mathf.Abs(walker.y) > EvacueeContactReachY ||
                Mathf.Abs(walker.y - evacuee.anchoredPosition.y) > EvacueeContactReachY;
            string locale = RpgUiLocalization.Language;
            string bindings = StationPromptBindingSignature();
            // The civilian can remain unreachable while the player changes
            // from distant-on-bridge to off-lane. Both hints must still refresh.
            if (shownEvacueePickupLanguage == locale &&
                shownEvacueePickupBindings == bindings &&
                shownEvacueePickupReachable == reachable &&
                shownEvacueePickupOffLane == offLane)
                return;
            shownEvacueePickupReachable = reachable;
            shownEvacueePickupOffLane = offLane;
            shownEvacueePickupLanguage = locale;
            shownEvacueePickupBindings = bindings;
            instructions.text = reachable
                ? Copy("s00.evac.pickup.beside")
                : offLane
                    ? Copy("s00.evac.pickup.return_lane")
                    : Copy("s00.evac.pickup.walk_beside");
        }

        private void HelpEvacuee()
        {
            if (!CanHelpEvacuee)
            {
                // Pressing E away from the last wounded civilian must not
                // silently discard the real input or grant an unearned escort.
                if (phase == 9 && instructions != null)
                    instructions.text = Mathf.Abs(walker.y) > EvacueeContactReachY ||
                        (evacuee != null &&
                         Mathf.Abs(walker.y - evacuee.anchoredPosition.y) > EvacueeContactReachY)
                        ? Copy("s00.evac.pickup.return_lane_help")
                        : Copy("s00.evac.pickup.too_far");
                return;
            }
            phase = 10;
            if (evacueesRescued == 2)
                // The player's shield grip, not the timer, pulls the young
                // soldier back onto the actual bridge lane.
                evacuee.anchoredPosition = new Vector2(evacuee.anchoredPosition.x, 12f);
            evacueeWaiting = false;
            evacueeWaitedOffLane = false;
            shownEvacueeSafeLineReachable = false;
            shownEvacueeSafeLineLaneAligned = false;
            shownEvacueeSafeLineLanguage = null;
            shownEvacueeSafeLineBindings = null;
            SetEvacueeEscortCue(false);
            narration.text = evacueesRescued == 0
                ? Copy("s00.evac.lift.cook")
                : evacueesRescued == 1
                    ? Copy("s00.evac.lift.wounded")
                    : Copy("s00.evac.lift.shield");
            instructions.text = Copy("s00.evac.lead_prompt");
        }

        private void UpdateEvacueeFollow()
        {
            if (phase != 10 || evacuee == null)
                return;
            float gap = Mathf.Abs(walker.x - evacuee.anchoredPosition.x);
            // The ordinary east/west escort retains its established pace.
            // Straying far off the bridge lane leaves a wounded follower
            // behind; return to the lane (with hysteresis) to reconnect.
            // This uses the same player position and follower state, not a
            // second quest timer or teleport.
            bool offLane = Mathf.Abs(walker.y) >
                (evacueeWaiting ? 20f : 33f);
            bool waiting = offLane || (evacueeWaiting
                ? gap > 65f : gap > 115f);
            // Explain why the escort stopped instead of always telling an
            // on-lane player to "return to the lane." If the cause changes
            // while still waiting, replace the stale hint immediately.
            // A language switch or saved input remap can happen while both
            // characters stand still. Refresh the visible escort instruction
            // and on-actor status without treating the change as movement.
            bool cueContextChanged = shownEvacueeSafeLineLanguage != null &&
                (shownEvacueeSafeLineLanguage != RpgUiLocalization.Language ||
                 shownEvacueeSafeLineBindings != StationPromptBindingSignature());
            if (waiting != evacueeWaiting ||
                (waiting && offLane != evacueeWaitedOffLane) ||
                cueContextChanged)
            {
                evacueeWaiting = waiting;
                evacueeWaitedOffLane = offLane;
                SetEvacueeEscortCue(waiting);
                instructions.text = waiting
                    ? offLane
                        ? Copy("s00.evac.follow.stopped")
                        : Copy("s00.evac.follow.fell_behind")
                    : Copy("s00.evac.follow.following");
            }
            if (evacueeWaiting)
                return;
            Vector2 at = evacuee.anchoredPosition;
            // Keep the wounded follower within a body-width in either
            // direction. Doubling back east to regroup must not abandon them
            // at their old position; an escort should recover without replay.
            // The waiting gap above still prevents teleporting a lost ally.
            // A soldier carried on the back should remain directly beside
            // the player rather than lag one whole sprite behind.
            float followOffset = evacueesRescued == 1 ? 12f : 24f;
            float followTarget = at.x;
            if (walker.x < at.x - followOffset)
                followTarget = walker.x + followOffset;
            else if (walker.x > at.x + followOffset)
                followTarget = walker.x - followOffset;
            // Keep the previously verified on-lane escort pace. Moving off
            // the bridge lane, not ordinary westward travel, breaks contact.
            float newX = Mathf.MoveTowards(at.x, followTarget, 220f * Time.unscaledDeltaTime);
            evacuee.anchoredPosition = new Vector2(newX, 12f);
        }

        private void SetEvacueeEscortCue(bool waiting)
        {
            if (evacuee != null && evacuee.TryGetComponent<Image>(out var graphic))
                graphic.color = waiting ? EvacueeWaitingTint : EvacueeFollowingTint;
            if (evacueeEscortStatus != null)
            {
                evacueeEscortStatus.text = waiting
                    ? Copy("s00.evac.status.wait") : Copy("s00.evac.status.follow");
                evacueeEscortStatus.gameObject.SetActive(true);
            }
        }

        private void DeliverEvacuee()
        {
            if (!CanDeliverEvacuee)
            {
                // An early E / Pad A must explain why the physical safe-line
                // handoff is unavailable, never silently count as evacuation.
                if (!evacueeWaiting && instructions != null)
                {
                    bool laneAligned = evacuee != null &&
                        Mathf.Abs(walker.y - evacuee.anchoredPosition.y) <= EvacueeContactReachY;
                    instructions.text = !laneAligned
                        ? Copy("s00.evac.deliver.return_lane")
                        : walker.x > EvacueeSafeX
                            ? Copy("s00.evac.deliver.not_at_line")
                            : Copy("s00.evac.deliver.wait");
                }
                return;
            }
            evacueesRescued++;
            evacueeEscortStatus.gameObject.SetActive(false);
            if (evacueesRescued < 3)
            {
                SpawnNextEvacuee();
                return;
            }
            // The shared Makinom result means the complete v1.2 group was
            // rescued. Neither a pickup nor an intermediate delivery writes
            // the final flag or advances the rope/bell history.
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(EvacueeEscortedKey, 1);
            phase = 11;
            RpgInputAdapter.SetUiContext();
            narration.text = Copy("s00.evac.all_across");
            instructions.text = Copy("s00.rope.prompt");
            next.gameObject.name = "S00 call for spare rope";
            Text label = next.GetComponentInChildren<Text>(true);
            if (label != null)
                label.text = Copy("s00.button.spare_rope");
            next.gameObject.SetActive(true);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(next.gameObject);
        }

        private void SpawnNextEvacuee()
        {
            // Stage 1 and 2 are distinct physical pickups using the same
            // gameplay input and safe-line follower. Reusing the already
            // tested lane avoids false instant rescues or another input owner.
            phase = 9;
            shownEvacueePickupLanguage = null;
            shownEvacueePickupBindings = null;
            shownEvacueePickupReachable = false;
            shownEvacueePickupOffLane = false;
            evacueeWaiting = false;
            evacueeWaitedOffLane = false;
            Image actor = evacuee.GetComponent<Image>();
            actor.color = Color.white;
            actor.sprite = evacueesRescued == 1
                ? art?.WhitewaterRescuerReady : art?.WhitewaterYoungShieldBearer;
            evacuee.anchoredPosition = evacueesRescued == 1
                ? new Vector2(-72f, 12f) : new Vector2(-15f, 12f);
            evacueeEscortStatus.gameObject.SetActive(false);
            RpgInputAdapter.SetGameplayContext();
            narration.text = evacueesRescued == 1
                ? Copy("s00.evac.next.wounded")
                : Copy("s00.evac.next.shield");
            instructions.text = Copy("s00.evac.next_prompt");
            if (evacueesRescued == 2)
                StartCoroutine(YoungSoldierSlips());
        }

        private IEnumerator YoungSoldierSlips()
        {
            // A visible, bounded slide toward the bridge edge. The actor
            // never falls or grants rescue on a timer; only a real Ring
            // press at the soldier ends this danger and begins the escort.
            float elapsed = 0f;
            while (phase == 9 && evacueesRescued == 2 &&
                evacuee != null && elapsed < 1.1f)
            {
                elapsed += Time.unscaledDeltaTime;
                evacuee.anchoredPosition = new Vector2(-15f,
                    Mathf.Round(Mathf.Lerp(12f, -18f, Mathf.Clamp01(elapsed / 1.1f))));
                yield return null;
            }
        }

        private void CallForSpareRope()
        {
            // The cue is player initiated and cannot be earned by choosing a
            // dialogue option, skipping the escort, or waiting out a timer.
            if (phase != 11 || next == null || !next.gameObject.activeInHierarchy)
                return;
            phase = 12;
            next.gameObject.SetActive(false);
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(SpareRopeCallKey, 1);
            spareRope.anchoredPosition = SpareRopeDispatch;
            spareRope.gameObject.SetActive(true);
            // The coil travels across the visible bridge to Shen Li's clamp.
            // Its presentation never advances the ORK battle or awards a quest.
            StartCoroutine(DeliverSpareRope());
            bridgePost.gameObject.SetActive(true);
            cable.color = new Color(0.78f, 0.43f, 0.28f);
            firstBellClip = CreateFirstBellCue();
            bellAudio.clip = firstBellClip;
            bellAudio.Play();
            narration.text = Copy("s00.rope.first_bell");
            instructions.text = Copy("s00.rope.post_prompt");
            RpgInputAdapter.SetGameplayContext();
        }

        private IEnumerator DeliverSpareRope()
        {
            float elapsed = 0f;
            while (elapsed < SpareRopeTravelSeconds && spareRope != null)
            {
                elapsed += Time.unscaledDeltaTime;
                spareRope.anchoredPosition = Vector2.Lerp(SpareRopeDispatch,
                    SpareRopeDock, Mathf.Clamp01(elapsed / SpareRopeTravelSeconds));
                yield return null;
            }
            if (spareRope != null)
                spareRope.anchoredPosition = SpareRopeDock;
        }

        private void TakeBridgePost()
        {
            // Reachability uses the same movement and physical proximity as
            // earlier rescues. A dialogue click or the first bell alone cannot
            // mark the player as posted or pretend an ORK battle was won.
            if (!CanTakeBridgePost)
                return;
            phase = 13;
            bridgePost.GetComponent<Image>().color = new Color(0.42f, 0.82f, 0.66f);
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(BridgePostKey, 1);
            RpgInputAdapter.SetUiContext();
            narration.text = Copy("s00.post.taken");
            instructions.text = Copy("s00.post.hold_prompt");
            farBankLanternLeft.gameObject.SetActive(true);
            farBankLanternRight.gameObject.SetActive(true);
            next.gameObject.name = "S00 watch opposite bank";
            Text buttonLabel = next.GetComponentInChildren<Text>(true);
            if (buttonLabel != null)
                buttonLabel.text = Copy("s00.button.watch_bank");
            next.gameObject.SetActive(true);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(next.gameObject);
        }

        private void WitnessSecondBell()
        {
            // The second bell belongs to the established S00 history, not a
            // cooldown or a reward for standing still. Only the player who
            // physically reached the post can advance this scene beat.
            if (phase != 13 || next == null || !next.gameObject.activeInHierarchy)
                return;
            phase = 14;
            next.gameObject.SetActive(false);
            farBankLookout.gameObject.SetActive(true);
            // Return control to the real gameplay InputAction, so spotting
            // the opposing troops cannot be granted by the bell or a click.
            RpgInputAdapter.SetGameplayContext();
            // The narration says the far-bank lamps disappear one by one.
            // Make the retreat legible on two visual beats; this is only
            // presentation, not a new battle timer or quest authority.
            StartCoroutine(ExtinguishFarBankLamps());
            secondBellClip = CreateSecondBellCue();
            bellAudio.clip = secondBellClip;
            bellAudio.Play();
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(SecondBellKey, 1);
            narration.text = Copy("s00.bell2.narration");
            instructions.text = Copy("s00.bell2.prompt");
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void WarnFarBank()
        {
            if (!CanWarnFarBank)
                return;
            phase = 15;
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(FarBankWarningKey, 1);
            farBankLookout.GetComponent<Image>().color =
                new Color(0.42f, 0.82f, 0.66f);
            foreach (Image threat in farBankThreats)
                threat.gameObject.SetActive(true);
            StartCoroutine(AdvanceFarBankThreats());
            // Shen Li is still at the real cable post. Returning to her is a
            // second player action, never an automatic follow-up to spotting.
            bridgePost.GetComponent<Image>().color =
                new Color(0.87f, 0.67f, 0.29f);
            RpgInputAdapter.SetGameplayContext();
            narration.text = Copy("s00.warn.narration");
            instructions.text = Copy("s00.warn.prompt");
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        // Distant visual cue only: no combatants, collisions, turns, rewards
        // or third-bell trigger. The figures stop short of the bridge post.
        private IEnumerator AdvanceFarBankThreats()
        {
            var destinations = new float[farBankThreats.Length];
            // Keep a continuous motor separate from pixel-snapped rendering.
            // At 60 FPS the 24px/s advance is below half a pixel each frame:
            // rounding the motor itself would freeze the approaching guards.
            var positions = new float[farBankThreats.Length];
            for (int i = 0; i < farBankThreats.Length; i++)
            {
                positions[i] = farBankThreats[i].rectTransform.anchoredPosition.x;
                destinations[i] = positions[i] + FarBankThreatApproach;
            }
            bool advancedAfterHold = false;
            // Hold at the first sighted position while the player is away.
            // A real interaction at Shen Li's post advances the same visual
            // motor exactly once, with no second enemy actor or combat state.
            while (phase == 15 || phase == 16)
            {
                if (phase == 16 && !advancedAfterHold)
                {
                    for (int i = 0; i < destinations.Length; i++)
                        destinations[i] += FarBankThreatAfterHold;
                    advancedAfterHold = true;
                }
                bool approaching = false;
                for (int i = 0; i < farBankThreats.Length; i++)
                {
                    RectTransform figure = farBankThreats[i].rectTransform;
                    float x = Mathf.MoveTowards(positions[i],
                        destinations[i], FarBankThreatSpeed * Time.unscaledDeltaTime);
                    positions[i] = x;
                    figure.anchoredPosition = new Vector2(
                        Mathf.Round(x), Mathf.Round(figure.anchoredPosition.y));
                    // Authored pixel footwork tracks the existing visual motor.
                    // No second velocity, AI turn or combatant is introduced.
                    // The displayed guard is snapped to whole pixels, but
                    // its authored motor must still complete the full step.
                    // Stop the walking sprite on the final visible pixel
                    // without cutting off the subpixel motor prematurely.
                    bool movingMotor = x < destinations[i] - 0.01f;
                    bool visibleMarch = Mathf.Round(x) < Mathf.Round(destinations[i]);
                    farBankThreats[i].sprite = visibleMarch &&
                        Mathf.FloorToInt(Time.unscaledTime / 0.16f) % 2 == 1
                            ? art?.BridgeGuardAdvance : art?.BridgeGuardIdle;
                    approaching |= movingMotor;
                }
                if (!approaching && advancedAfterHold)
                {
                    BeginWhitewaterDefense();
                    yield break;
                }
                yield return null;
            }
        }

        private void BeginWhitewaterDefense()
        {
            if (phase != 16 || defenseStarted || defenseWon)
                return;

            if (defenseEncounter == null)
                defenseEncounter = GetComponentInParent<WhitewaterDefenseEncounter>();
            if (defenseEncounter == null)
            {
                instructions.text = Copy("s00.defense.unavailable");
                return;
            }

            defenseStarted = defenseEncounter.Begin(OnWhitewaterDefenseCompleted, this);
            if (!defenseStarted)
            {
                instructions.text = Copy("s00.defense.not_started");
                return;
            }

            SetDefenseOverlayHidden(true);
            // Keep the cable and both fighters on-screen in a narrow window.
            FitDefenseStage();
            PresentDefenseIdle();
            narration.text = Copy("s00.defense.narration");
            instructions.text = Copy("s00.defense.prompt");
        }

        private void OnWhitewaterDefenseCompleted(bool victory)
        {
            // Only the active encounter may deliver this callback; a stage
            // presentation, stale input or repeated completion cannot ring it.
            if (phase != 16 || !defenseStarted)
                return;
            defenseStarted = false;
            if (!victory)
            {
                Close();
                return;
            }

            SetDefenseOverlayHidden(false);
            if (stageScaler != null)
                RpgUiTheme.FitReferenceArea(stageScaler);
            if (playerFigure != null)
            {
                playerFigure.color = Color.white;
                RpgStoryArtResolver.ApplyPixelSprite(playerFigure, art?.FerryGuideIdle);
            }
            defenseWon = true;
            StartCoroutine(PlayThirdBellCollapse());
        }

        private void FitDefenseStage()
        {
            if (stageScaler != null)
                RpgUiTheme.FitReferenceArea(stageScaler);
        }

        /// <summary>Number of spearman figures on the bridge; one per ORK enemy.</summary>
        public const int DefenseFigureCount = 3;

        /// <summary>
        /// The bridge figure that stands for ORK enemy <paramref name="enemyIndex"/>.
        /// Enemy 0 is the front figure (the last one created), so the first
        /// target stands closest to the hero.
        /// </summary>
        public static int DefenseFigureIndex(int enemyIndex) =>
            DefenseFigureCount - 1 - Mathf.Clamp(enemyIndex, 0, DefenseFigureCount - 1);

        public static string DefenseFigureName(int enemyIndex) =>
            "S00 far-bank approaching figure " + DefenseFigureIndex(enemyIndex);

        private void PresentDefenseIdle()
        {
            var none = new float[DefenseFigureCount];
            var no = new bool[DefenseFigureCount];
            PresentDefenseExchange(0f, false, false, false, none, no, no);
        }

        // ORK resolves the exchange. These positions and poses only affect
        // the sprites already on the bridge, including when the HUD is open.
        // Arrays are indexed by ORK enemy; each figure lunges, flinches and
        // falls on its own.
        internal void PresentDefenseExchange(float heroReach, bool guarding, bool heroHit,
            bool heroDefeated, IReadOnlyList<float> enemyReach, IReadOnlyList<bool> enemyHit,
            IReadOnlyList<bool> enemyDefeated)
        {
            if (playerFigure == null)
                return;

            FitDefenseStage();
            float gap = DefenseHeroPost.x - DefenseEnemyFront.x;
            float heroX = DefenseHeroPost.x - (gap - 24f) * heroReach + (heroHit ? 6f : 0f);
            marker.anchoredPosition = new Vector2(Mathf.Round(heroX), DefenseHeroPost.y);
            playerFigure.color = heroHit ? DefenseImpactTint : Color.white;
            SetDefensePose(playerFigure, guarding
                ? art?.FerryGuideBrace : heroReach > 0f ? art?.FerryGuideSideWalk1 : art?.FerryGuideSideIdle,
                !heroDefeated);

            for (int enemyIndex = 0; enemyIndex < DefenseFigureCount; enemyIndex++)
            {
                int figureIndex = DefenseFigureIndex(enemyIndex);
                Image enemy = farBankThreats[figureIndex];
                float reach = enemyReach != null && enemyIndex < enemyReach.Count ? enemyReach[enemyIndex] : 0f;
                bool hit = enemyHit != null && enemyIndex < enemyHit.Count && enemyHit[enemyIndex];
                bool down = enemyDefeated != null && enemyIndex < enemyDefeated.Count && enemyDefeated[enemyIndex];
                bool front = figureIndex == DefenseFigureCount - 1;
                float restX = DefenseEnemyFront.x - 25f * (DefenseFigureCount - 1 - figureIndex);
                float lungeTo = DefenseHeroPost.x - 24f;
                float x = restX + (lungeTo - restX) * reach - (hit ? 6f : 0f);
                enemy.rectTransform.anchoredPosition = new Vector2(Mathf.Round(x),
                    DefenseEnemyFront.y + (front ? 0f : 5f * (figureIndex + 1)));
                enemy.color = hit ? DefenseImpactTint : Color.white;
                SetDefensePose(enemy, reach > 0f ? art?.BridgeGuardThrust : art?.BridgeGuardIdle, !down);
            }
        }

        private static void SetDefensePose(Image image, Sprite frame, bool standing)
        {
            image.sprite = frame;
            bool visible = standing && frame != null;
            if (image.gameObject.activeSelf != visible)
                image.gameObject.SetActive(visible);
        }

        internal void PlayDefenseContact(bool braced)
        {
            if (bellAudio == null)
                return;
            if (braced && defenceGuardClip == null)
                defenceGuardClip = CreateContactClip("S00 wooden block", 340f);
            if (!braced && defenceImpactClip == null)
                defenceImpactClip = CreateContactClip("S00 bridge hit", 130f);
            bellAudio.PlayOneShot(braced ? defenceGuardClip : defenceImpactClip);
        }

        private static AudioClip CreateContactClip(string name, float pitch)
        {
            const int sampleRate = 22050;
            var samples = new float[sampleRate / 9];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / sampleRate;
                float ring = Mathf.Sin(t * pitch * 2f * Mathf.PI) +
                    0.28f * Mathf.Sin(t * pitch * 6.4f * Mathf.PI);
                samples[i] = 0.23f * ring * Mathf.Exp(-48f * t);
            }
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void SetDefenseOverlayHidden(bool hidden)
        {
            bool visible = !hidden;
            if (title != null)
                title.gameObject.SetActive(visible);
            if (stageSubtitle != null)
                stageSubtitle.gameObject.SetActive(visible);
            if (chapterCard != null)
                chapterCard.gameObject.SetActive(visible);
            if (dialogueBox != null)
                dialogueBox.SetActive(visible);
            if (speakerPlate != null)
                speakerPlate.SetActive(visible);
            if (narration != null)
                narration.gameObject.SetActive(visible);
            if (instructions != null)
                instructions.gameObject.SetActive(visible);
            if (exit != null)
                exit.gameObject.SetActive(visible);
        }

        // Historical S00 outcome is fixed, but never a reward for merely
        // watching the approaching soldiers or bracing the cable. It follows
        // only the live ORK encounter's accepted victory callback.
        private IEnumerator PlayThirdBellCollapse()
        {
            if (phase != 16 || !defenseWon || thirdBellStarted)
                yield break;
            thirdBellStarted = true;
            phase = 17;
            RpgInputAdapter.SetUiContext();
            if (next != null)
                next.gameObject.SetActive(false);
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(ThirdBellKey, 1);
            thirdBellClip = CreateThirdBellCue();
            bellAudio.Stop();
            bellAudio.clip = thirdBellClip;
            bellAudio.Play();
            narration.text = Copy("s00.bell3.narration");
            instructions.text = Copy("s00.bell3.prompt");

            yield return new WaitForSecondsRealtime(0.4f);
            if (phase != 17)
                yield break;
            RpgStoryArtResolver.ApplyPixelSprite(cable, art?.ClampCableSnapped);
            sinkingFarSpan.gameObject.SetActive(true);
            Image fallingArt = sinkingFarSpan.GetComponent<Image>();
            // Only the far (left) section sinks. The near clamp and the
            // original rescue interactions remain in the same scene graph.
            float elapsed = 0f;
            const float fallDuration = 1.1f;
            while (phase == 17 && elapsed < fallDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fallDuration);
                if (bridgeWalkway != null)
                {
                    bridgeWalkway.sizeDelta = new Vector2(
                        Mathf.Round(Mathf.Lerp(720f, 360f, t)), 32f);
                    bridgeWalkway.anchoredPosition = new Vector2(
                        Mathf.Round(180f * t), 12f);
                }
                if (bridgeCable != null)
                {
                    bridgeCable.sizeDelta = new Vector2(
                        Mathf.Round(Mathf.Lerp(690f, 330f, t)), 4f);
                    bridgeCable.anchoredPosition = new Vector2(
                        Mathf.Round(180f * t), 34f);
                }
                sinkingFarSpan.anchoredPosition = new Vector2(-180f, Mathf.Round(12f - 52f * t));
                fallingArt.color = new Color(1f, 1f, 1f, 1f - t);
                yield return null;
            }
            if (phase != 17)
                yield break;
            sinkingFarSpan.gameObject.SetActive(false);

            narration.text = Copy("s00.bell3.collapse");
            instructions.text = string.Empty;
            Transform canvasRoot = title.transform.parent;
            var torchPositions = new[]
            {
                new Vector2(-307f, 108f), new Vector2(304f, 105f),
                new Vector2(-293f, -25f), new Vector2(301f, -27f)
            };
            foreach (Vector2 torchPosition in torchPositions)
                AddArt(canvasRoot, "S00 encircling torch light",
                    torchPosition, HarborSprite(HarborTileKind.Brazier));
            yield return new WaitForSecondsRealtime(0.8f);
            if (phase != 17)
                yield break;

            Image blackout = CreateFullCanvasBlackout(canvasRoot);
            float fade = 0f;
            while (phase == 17 && fade < 0.5f)
            {
                fade += Time.unscaledDeltaTime;
                blackout.color = new Color(0f, 0f, 0f, Mathf.Clamp01(fade / 0.5f));
                yield return null;
            }
            if (phase != 17)
                yield break;
            blackout.color = Color.black;
            phase = 18;
            CreateResponsiveEpilogueCard(canvasRoot,
                Copy("s00.epilogue.card"));
            // M00 is still a separate playable story task. Reuse the real
            // exit control rather than claiming a scene that does not exist.
            exit.transform.SetAsLastSibling();
            RefreshEpilogueExitPosition();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(exit.gameObject);
        }

        // The ending must always offer a clickable return to the entry
        // screen, kept inside the logical canvas of every screen shape.
        private static Vector2 EpilogueExitPosition(float aspect)
        {
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                aspect = 16f / 9f;
            float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y;
            // A 29px button retains 12px of visible bottom breathing room.
            return new Vector2(0f, Mathf.Max(-190f,
                -halfHeight + 14.5f + 12f));
        }

        private void RefreshEpilogueExitPosition()
        {
            if (exit == null)
                return;
            float aspect = (float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height);
            ((RectTransform)exit.transform).anchoredPosition =
                EpilogueExitPosition(aspect);
        }

        // The title appears after the full-screen third-bell blackout. Its
        // former fixed 780px width exceeded portrait canvas bounds, leaving
        // the ending unreadable even though the blackout itself stretched.
        // Keep a safe margin without altering the scene or ORK result.
        private static Text CreateResponsiveEpilogueCard(
            Transform canvasRoot, string message)
        {
            Text card = Label(canvasRoot, message, 35,
                new Vector2(0f, 25f), new Vector2(-40f, 95f), Ink);
            card.gameObject.name = "S00 twelve years later";
            RectTransform rect = card.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 25f);
            rect.sizeDelta = new Vector2(-40f, 95f);
            card.horizontalOverflow = HorizontalWrapMode.Wrap;
            card.resizeTextMinSize = 12;
            return card;
        }

        // The prelude starts with a dark night sky. A fixed 960x540 panel
        // does not cover a portrait or ultrawide CanvasScaler viewport and
        // exposes the underlying entry screen around the walkable bridge.
        // Only the backdrop stretches; authored 16px actors remain pixel-snapped.
        private static Image CreateFullCanvasNightBackdrop(Transform canvasRoot)
        {
            Image backdrop = Panel(canvasRoot, "S00 night backdrop",
                Vector2.zero, Vector2.zero, new Color(0.045f, 0.070f, 0.095f));
            RectTransform bounds = backdrop.rectTransform;
            bounds.anchorMin = Vector2.zero;
            bounds.anchorMax = Vector2.one;
            bounds.offsetMin = Vector2.zero;
            bounds.offsetMax = Vector2.zero;
            return backdrop;
        }

        // The same third-bell fade must cover the entire playable canvas
        // on portrait and ultrawide screens. A fixed 960x540 center panel
        // exposes scene edges after CanvasScaler adjusts the viewport.
        // This is purely a visual overlay: it cannot affect the ORK victory.
        private static Image CreateFullCanvasBlackout(Transform canvasRoot)
        {
            Image blackout = Panel(canvasRoot, "S00 blackout after bridge collapse",
                Vector2.zero, Vector2.zero, Color.clear);
            RectTransform cover = blackout.rectTransform;
            cover.anchorMin = Vector2.zero;
            cover.anchorMax = Vector2.one;
            cover.offsetMin = Vector2.zero;
            cover.offsetMax = Vector2.zero;
            return blackout;
        }

        private void HoldCableAtPost()
        {
            if (!CanHoldCable)
                return;
            phase = 16;
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(CableHoldKey, 1);
            bridgePost.GetComponent<Image>().color =
                new Color(0.42f, 0.82f, 0.66f);
            // A visible attempt, not a way to rewrite the established third
            // bell or silently award a battle victory.
            cable.color = new Color(0.96f, 0.86f, 0.62f);
            RpgStoryArtResolver.ApplyPixelSprite(cable, art?.ClampCableTaut);
            // Spend the coil the player visibly called for: move that SAME
            // scene object onto the clamp, not an invented second rope or
            // an automatically completed ORK defence action.
            if (spareRope != null && spareRope.gameObject.activeInHierarchy)
                StartCoroutine(FastenSpareRopeAtClamp());
            // A real held-cable interaction changes Shen Li's arm and
            // wrench silhouette at the existing 2x pixel scale. Do not
            // borrow the ORK combat animator or auto-advance the history.
            RpgStoryArtResolver.ApplyPixelSprite(shenLiFigure, art?.ShenLiBraceCable);
            RpgInputAdapter.SetUiContext();
            narration.text = Copy("s00.cable.held");
            instructions.text = Copy("s00.cable.prompt");
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(exit.gameObject);
        }

        // Only a visual cable-brace action. Keep the 16px coil on exact
        // canvas pixels so the saved point-filtered sprite never shimmers.
        // This cannot fire the third bell, complete a quest or resolve ORK.
        private IEnumerator FastenSpareRopeAtClamp()
        {
            if (spareRope == null)
                yield break;
            Vector2 from = spareRope.anchoredPosition;
            const float duration = 0.42f;
            float elapsed = 0f;
            while (phase == 16 && spareRope != null && elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                Vector2 position = Vector2.Lerp(from, SpareRopeBrace,
                    Mathf.Clamp01(elapsed / duration));
                spareRope.anchoredPosition = new Vector2(
                    Mathf.Round(position.x), Mathf.Round(position.y));
                yield return null;
            }
            if (phase == 16 && spareRope != null)
                spareRope.anchoredPosition = SpareRopeBrace;
        }

        private IEnumerator ExtinguishFarBankLamps()
        {
            farBankLanternLeft.gameObject.SetActive(false);
            // ORK can pause scaled time; the historical scene cue must still
            // finish without waiting for the battle clock.
            yield return new WaitForSecondsRealtime(0.35f);
            if (farBankLanternRight != null)
                farBankLanternRight.gameObject.SetActive(false);
        }

        private static AudioClip CreateFirstBellCue() =>
            CreateWarningBellCue("PLACEHOLDER S00 first warning bell", 510f);

        private static AudioClip CreateSecondBellCue() =>
            CreateWarningBellCue("PLACEHOLDER S00 second warning bell", 440f);

        private static AudioClip CreateThirdBellCue() =>
            CreateWarningBellCue("PLACEHOLDER S00 third warning bell", 392f);

        private static AudioClip CreateWarningBellCue(string clipName, float frequency)
        {
            // An original short nonverbal scene cue, not a new encounter clock
            // or RPG authority. First/second bells use the same saved M6 SFX bus.
            const int sampleRate = 22050;
            const float duration = 1.3f;
            int sampleCount = Mathf.RoundToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float seconds = (float)i / sampleRate;
                float phase = seconds * frequency * Mathf.PI * 2f;
                // Bell metal has inharmonic overtones and a sharp strike,
                // not a flat dual-sine beep. A quieter, delayed reflection
                // gives the opposite bank a readable acoustic distance.
                float strike = Mathf.Min(seconds * 850f, 1f) *
                    Mathf.Exp(-4.6f * seconds / duration);
                float release = Mathf.Min((duration - seconds) * 28f, 1f);
                float metal = Mathf.Sin(phase) +
                    0.39f * Mathf.Sin(phase * 2.37f) +
                    0.17f * Mathf.Sin(phase * 3.78f);
                float echoSeconds = seconds - 0.19f;
                float echo = echoSeconds > 0f
                    ? 0.22f * Mathf.Exp(-5.3f * echoSeconds / duration) *
                      Mathf.Sin(echoSeconds * frequency * Mathf.PI * 2f)
                    : 0f;
                samples[i] = 0.15f * release * (strike * metal + echo);
            }
            AudioClip clip = AudioClip.Create(clipName,
                sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            repairPause?.Dispose();
            repairPause = null;
            defenseEncounter?.Stop();
            // AudioSource belongs to the scene canvas and stops with it.
            // Release the generated sample clip when the temporary scene ends.
            if (firstBellClip != null)
                Destroy(firstBellClip);
            if (secondBellClip != null)
                Destroy(secondBellClip);
            if (thirdBellClip != null)
                Destroy(thirdBellClip);
            if (defenceImpactClip != null)
                Destroy(defenceImpactClip);
            if (defenceGuardClip != null)
                Destroy(defenceGuardClip);
        }

        private void ShowWorkshopPromise()
        {
            if (phase != 3 || next == null || !next.gameObject.activeInHierarchy)
                return;
            phase = 4;
            next.gameObject.SetActive(false);
            RpgInputAdapter.SetUiContext();
            narration.text = Copy("s00.workshop.plan");
            instructions.text = Copy("s00.workshop.prompt");
            ShowChoiceKeys("s00.workshop.choice.come", "s00.workshop.choice.later",
                "s00.workshop.choice.nut");
        }

        private void ShowChoiceKeys(params string[] keys)
        {
            var english = new string[keys.Length];
            var chinese = new string[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                english[i] = EnglishCopy(keys[i]);
                chinese[i] = ChineseCopy(keys[i]);
            }
            ShowChoices(english, chinese);
        }

        private void ShowChoices(string[] english, string[] chinese)
        {
            if (english == null || chinese == null || english.Length == 0 ||
                english.Length != chinese.Length || english.Length > choices.Length)
                throw new ArgumentException("S00 dialogue choices require matching authored English/Chinese labels.");

            openChoicesEnglish = english;
            openChoicesChinese = chinese;
            shownChoiceLanguage = null;
            for (int i = 0; i < choices.Length; i++)
                choices[i].gameObject.SetActive(i < english.Length);
            RefreshOpenChoiceLanguage();
            RefreshStageLayout(true);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(choices[0].gameObject);
        }

        private void RestoreReadyChoiceFocus()
        {
            if (!Application.isPlaying || repairPause != null || pager == null || pager.IsReading ||
                !RpgInputAdapter.IsUiContextActive || openChoicesEnglish == null)
                return;
            EventSystem events = EventSystem.current;
            if (events == null || events.alreadySelecting)
                return;
            GameObject selected = events.currentSelectedGameObject;
            // Never steal a live selection elsewhere. A pager handoff can
            // leave nothing selected while its newly shown choices re-enable.
            if (selected != null && selected.activeInHierarchy)
                return;
            Button first = choices[0];
            if (first != null && first.IsActive() && first.IsInteractable())
                events.SetSelectedGameObject(first.gameObject);
        }

        private void RefreshOpenChoiceLanguage()
        {
            if (openChoicesEnglish == null || openChoicesChinese == null ||
                shownChoiceLanguage == RpgUiLocalization.Language)
                return;
            shownChoiceLanguage = RpgUiLocalization.Language;
            string[] labels = Chinese ? openChoicesChinese : openChoicesEnglish;
            for (int i = 0; i < choiceLabels.Length; i++)
            {
                bool visible = i < labels.Length;
                choices[i].gameObject.SetActive(visible);
                if (visible)
                    choiceLabels[i].text = labels[i];
            }
        }

        private void HideChoices()
        {
            openChoicesEnglish = null;
            openChoicesChinese = null;
            shownChoiceLanguage = null;
            foreach (Button choice in choices)
                choice.gameObject.SetActive(false);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        // An out-of-range interaction must explain what the amber station
        // requires instead of silently consuming the player's real E / Pad A.
        // This is only a UGUI hint: it cannot grant a post, warning or combat action.
        private void ShowBridgeStationOutOfReach()
        {
            if (instructions == null)
                return;
            switch (phase)
            {
                case 12:
                    instructions.text = Copy("s00.station.post.far");
                    break;
                case 14:
                    instructions.text = Copy("s00.station.lookout.far");
                    break;
                case 15:
                    instructions.text = Copy("s00.station.cable.far");
                    break;
            }
        }

        // Tell the player immediately when their REAL position makes the
        // amber station usable; stepping out again restores the approach cue.
        // The existing Ring action still decides whether the station is used.
        private void RefreshBridgeStationReachCue()
        {
            if (instructions == null || (phase != 12 && phase != 14 && phase != 15))
                return;
            bool reachable = phase == 12 ? CanTakeBridgePost :
                phase == 14 ? CanWarnFarBank : CanHoldCable;
            string locale = RpgUiLocalization.Language;
            string bindings = StationPromptBindingSignature();
            if (shownBridgeCuePhase == phase &&
                shownBridgeCueReachable == reachable &&
                shownBridgeCueLanguage == locale &&
                shownBridgeCueBindings == bindings)
                return;
            shownBridgeCuePhase = phase;
            shownBridgeCueReachable = reachable;
            shownBridgeCueLanguage = locale;
            shownBridgeCueBindings = bindings;
            if (!reachable)
            {
                ShowBridgeStationOutOfReach();
                return;
            }
            switch (phase)
            {
                case 12:
                    instructions.text = Copy("s00.station.post.near");
                    break;
                case 14:
                    instructions.text = Copy("s00.station.lookout.near");
                    break;
                case 15:
                    instructions.text = Copy("s00.station.cable.near");
                    break;
            }
        }

        // Preserve fractional world motor movement for accurate reach and
        // input; only the 16px actor's Canvas presentation snaps to pixels.
        // Rounding the motor each frame would freeze slow/short inputs.
        private static Vector2 PixelSnappedWalkerPosition(Vector2 motor) =>
            new Vector2(Mathf.Round(motor.x), Mathf.Round(12f + motor.y));

        private void Update()
        {
            FadeChapterCard();
            // Dialogue selection uses UI input, not the exploration motor.
            // Refresh visible options even when the player cannot walk.
            RefreshOpenChoiceLanguage();
            RestoreReadyChoiceFocus();
            if (phase < 17)
                RefreshStageLayout();
            if (phase == 18)
            {
                // Resizing after the final bell cannot hide the only exit.
                RefreshEpilogueExitPosition();
                return;
            }
            if (repairPause != null || Time.frameCount == repairPauseClosedFrame ||
                (phase == 1 && wrenchQuestionsOpen))
                return;
            if (!CanPauseWalk && phase != 7)
                return;
            RpgControlFrame frame = RpgInputAdapter.ReadGameplay();
            // During the repair walk, Back must not throw away the player's progress.
            // An uncommitted Han Qiao rescue plan still cancels back to its choices.
            if (frame.Back)
            {
                if (phase == 7)
                    CancelUncommittedRescue();
                else
                    RequestStageExit();
                return;
            }
            Vector2 delta = Vector2.ClampMagnitude(frame.Movement, 1f) *
                WalkSpeed * Time.unscaledDeltaTime;
            walker = new Vector2(Mathf.Clamp(walker.x + delta.x, -325f, 275f),
                Mathf.Clamp(walker.y + delta.y, -43f, 43f));
            marker.anchoredPosition = PixelSnappedWalkerPosition(walker);
            bool moving = delta.sqrMagnitude > 0f;
            if (delta.x != 0f)
                marker.localScale = new Vector3(Mathf.Sign(delta.x), 1f, 1f);
            Sprite pose = moving
                ? (((int)(Time.unscaledTime * 6f) & 1) == 0
                    ? art?.FerryGuideWalk1 : art?.FerryGuideWalk2)
                : art?.FerryGuideIdle;
            if (playerFigure.sprite != pose)
                RpgStoryArtResolver.ApplyPixelSprite(playerFigure, pose);
            RefreshBridgeStationReachCue();
            if (phase == 15)
            {
                if (frame.Ring)
                {
                    if (CanHoldCable) HoldCableAtPost();
                    else ShowBridgeStationOutOfReach();
                }
                return;
            }
            if (phase == 14)
            {
                if (frame.Ring)
                {
                    if (CanWarnFarBank) WarnFarBank();
                    else ShowBridgeStationOutOfReach();
                }
                return;
            }
            if (phase == 12)
            {
                if (frame.Ring)
                {
                    if (CanTakeBridgePost) TakeBridgePost();
                    else ShowBridgeStationOutOfReach();
                }
                return;
            }
            if (phase == 7)
            {
                RefreshRescueStationReachCue();
                if (frame.Ring && CanRescue)
                    FinishRescue();
                return;
            }
            if (phase == 9)
            {
                RefreshEvacueePickupReachCue();
                if (frame.Ring)
                    HelpEvacuee();
                return;
            }
            if (phase == 10)
            {
                UpdateEvacueeFollow();
                // Show readiness only after BOTH bodies have reached the real
                // safe line. Keep the displayed action current after rebinds.
                bool ready = CanDeliverEvacuee;
                bool laneAligned = evacuee != null &&
                    Mathf.Abs(walker.y - evacuee.anchoredPosition.y) <= EvacueeContactReachY;
                string locale = RpgUiLocalization.Language;
                string bindings = StationPromptBindingSignature();
                if (ready && (!shownEvacueeSafeLineReachable ||
                    shownEvacueeSafeLineLanguage != locale ||
                    shownEvacueeSafeLineBindings != bindings))
                    instructions.text = Copy("s00.evac.safe_line.ready");
                else if (!ready && !evacueeWaiting && !laneAligned &&
                    (shownEvacueeSafeLineLaneAligned ||
                     shownEvacueeSafeLineLanguage != locale ||
                     shownEvacueeSafeLineBindings != bindings))
                    instructions.text = Copy("s00.evac.safe_line.return_lane");
                else if (!ready && !evacueeWaiting && laneAligned &&
                    !shownEvacueeSafeLineLaneAligned)
                    instructions.text = Copy("s00.evac.follow.following");
                else if (!ready && shownEvacueeSafeLineReachable && !evacueeWaiting)
                    instructions.text = Copy("s00.evac.follow.following");
                shownEvacueeSafeLineReachable = ready;
                shownEvacueeSafeLineLaneAligned = laneAligned;
                shownEvacueeSafeLineLanguage = locale;
                shownEvacueeSafeLineBindings = bindings;
                if (frame.Ring)
                    DeliverEvacuee();
                return;
            }
            if (frame.Ring && CanRepair)
            {
                // Neither the first knock nor moving into tool reach may
                // credit a repair. Each E / Pad A is an actual gameplay action.
                clampKnocks++;
                RpgStoryArtResolver.ApplyPixelSprite(shenLiFigure,
                    clampKnocks == 1 ? art?.ShenLiBridgeWrench : art?.ShenLiTurnClamp);
                if (clampKnocks == 1)
                {
                    narration.text = Copy("s00.clamp.first_knock");
                    instructions.text = Copy("s00.clamp.second_prompt");
                    return;
                }
                phase = 2;
                RpgInputAdapter.SetUiContext();
                narration.text = Copy("s00.clamp.loosened");
                instructions.text = Copy("s00.clamp.choose_prompt");
                ShowChoiceKeys("s00.clamp.choice.plate", "s00.clamp.choice.wedge",
                    "s00.clamp.choice.demo");
            }
        }

        private IEnumerator CrossStretcher()
        {
            float elapsed = 0f;
            while (elapsed < 2f && stretcher != null)
            {
                elapsed += Time.unscaledDeltaTime;
                stretcher.anchoredPosition = new Vector2(
                    Mathf.Round(Mathf.Lerp(-320f, 308f, Mathf.Clamp01(elapsed / 2f))), 23f);
                yield return null;
            }
            if (phase == 3 && next != null)
            {
                next.gameObject.SetActive(true);
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(next.gameObject);
            }
        }

        private void SkipCompletedPrologue()
        {
            if (phase != 0 || skipCompletedReplay == null ||
                !skipCompletedReplay.gameObject.activeInHierarchy || !HasEarnedThirdBell())
                return;

            // Reuse the normal earned S00 -> M00 owner callback. Do not replay
            // the third-bell animation, finish another quest, or mint rewards.
            skipCompletedReplay.interactable = false;
            thirdBellStarted = true;
            phase = 17;
            Close();
        }

        // Keep Back safe during every committed on-foot beat, but keep the
        // uncommitted rescue plan's separate Back-to-choices behavior.
        private bool CanPauseWalk => (phase == 1 && !wrenchQuestionsOpen) ||
            phase == 9 || phase == 10 || phase == 12 || phase == 14 || phase == 15;

        private void RequestStageExit()
        {
            if (repairPause != null)
                return;
            if (!CanPauseWalk)
            {
                Close();
                return;
            }
            if (Time.frameCount == repairPauseClosedFrame)
                return;

            RpgInputAdapter.SetUiContext();
            float aspect = lastStageLayoutAspect > 0f ? lastStageLayoutAspect :
                (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            repairPause = new RpgStoryPauseView(transform, aspect, ResumeRepair, Close);
        }

        private void ResumeRepair()
        {
            if (repairPause == null)
                return;
            repairPause.Dispose();
            repairPause = null;
            repairPauseClosedFrame = Time.frameCount;
            RpgInputAdapter.SetGameplayContext();
        }

        public void Close()
        {
            repairPause?.Dispose();
            repairPause = null;
            defenseEncounter?.Stop();
            // Leaving the unfinished prologue never awards quest experience.
            // Makinom retains only dialogue/repair outcomes already earned
            // through real player interactions.
            Action callback = onExit;
            onExit = null;
            callback?.Invoke();
            Destroy(gameObject);
        }

        private Sprite HarborSprite(HarborTileKind kind)
        {
            Sprite[] tiles = art?.HarborTiles;
            int index = (int)kind;
            return tiles != null && index < tiles.Length ? tiles[index] : null;
        }

        private static Image AddArt(Transform parent, string name, Vector2 position, Sprite sprite)
        {
            Vector2 size = sprite != null ? sprite.rect.size * 2f : new Vector2(32f, 48f);
            Image image = Panel(parent, name, position, size, Color.white);
            RpgStoryArtResolver.ApplyPixelSprite(image, sprite);
            return image;
        }

        private static Image AddTiledArt(Transform parent, string name, Vector2 position,
            Vector2 size, Sprite sprite, float pixelScale = 2f)
        {
            Image image = Panel(parent, name, position, size, Color.white);
            RpgStoryArtResolver.ApplyPixelSprite(image, sprite);
            if (sprite != null)
            {
                image.type = Image.Type.Tiled;
                image.pixelsPerUnitMultiplier = 1f / (image.pixelsPerUnit * pixelScale);
            }
            return image;
        }

        private static Image Panel(Transform parent, string name, Vector2 pos,
            Vector2 size, Color color)
        {
            var objectWithImage = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            objectWithImage.transform.SetParent(parent, false);
            var image = objectWithImage.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = pos;
            return image;
        }

        private static Text Label(Transform parent, string message, int fontSize,
            Vector2 pos, Vector2 size, Color color)
        {
            Text label = EchoWellView.AddLabel(parent, message, fontSize, color, pos, size);
            label.font = RpgUiLocalization.PresentationFont(label.font);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(12, fontSize - 5);
            label.resizeTextMaxSize = fontSize;
            return label;
        }

        private static Button Button(Transform parent, string name, Vector2 pos,
            Vector2 size, UnityEngine.Events.UnityAction action)
        {
            var obj = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            // The same dark, brass-glow buttons as every other scene.
            obj.GetComponent<Image>().color = Color.white;
            var button = obj.GetComponent<Button>();
            button.colors = RpgUiTheme.ButtonTint(RpgUiTheme.CardButtonColor);
            var border = obj.AddComponent<Outline>();
            border.effectColor = RpgUiTheme.CardBorderColor;
            border.effectDistance = new Vector2(1f, -1f);
            button.onClick.AddListener(action);
            return button;
        }
    }
}
