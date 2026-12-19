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
    public sealed partial class WhitewaterPrelude : MonoBehaviour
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
        private Text exitLabel;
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

        // A live binding can change without moving the actor or toggling
        // language. Keep station cues in sync with all controls they print:
        // walking, hauling and cancelling. This is UI-only and never writes
        // an input action, Makinom state or gameplay phase.
        private void OnEnable()
        {
            InputSystem.onActionChange += OnStationActionChanged;
            RpgUiLocalization.Changed += RefreshStageLanguage;
            stationBindingsDirty = true;
        }

        private void OnDisable()
        {
            InputSystem.onActionChange -= OnStationActionChanged;
            RpgUiLocalization.Changed -= RefreshStageLanguage;
        }

        private const float ChoiceColumnX = 300f;

        // A screen shape to lay out for instead of the live screen's (the
        // capture matrix in tests); zero follows the screen.
        private float layoutAspectOverride;

        /// <summary>Number of spearman figures on the bridge; one per ORK enemy.</summary>
        public const int DefenseFigureCount = 3;

        private void OnDestroy()
        {
            for (int i = 0; i < choices.Length; i++)
                if (choices[i] != null)
                    choices[i].onClick.RemoveAllListeners();
            if (next != null)
                next.onClick.RemoveAllListeners();
            if (exit != null)
                exit.onClick.RemoveAllListeners();
            if (skipCompletedReplay != null)
                skipCompletedReplay.onClick.RemoveAllListeners();
            repairPause?.Dispose();
            repairPause = null;
            if (defenseEncounter != null)
                defenseEncounter.Stop();
            // AudioSource belongs to the scene canvas and stops with it.
            // Release the generated sample clip when the temporary scene ends.
            RpgPresentationMath.DestroySafe(firstBellClip);
            firstBellClip = null;
            RpgPresentationMath.DestroySafe(secondBellClip);
            secondBellClip = null;
            RpgPresentationMath.DestroySafe(thirdBellClip);
            thirdBellClip = null;
            RpgPresentationMath.DestroySafe(defenceImpactClip);
            defenceImpactClip = null;
            RpgPresentationMath.DestroySafe(defenceGuardClip);
            defenceGuardClip = null;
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
                    ? (art != null ? art.FerryGuideWalk1 : null) : (art != null ? art.FerryGuideWalk2 : null))
                : (art != null ? art.FerryGuideIdle : null);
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
                    clampKnocks == 1 ? (art != null ? art.ShenLiBridgeWrench : null) : (art != null ? art.ShenLiTurnClamp : null));
                if (clampKnocks == 1)
                {
                    SetNarrationCopy("s00.clamp.first_knock");
                    instructions.text = Copy("s00.clamp.second_prompt");
                    return;
                }
                phase = 2;
                RpgInputAdapter.SetUiContext();
                SetNarrationCopy("s00.clamp.loosened");
                instructions.text = Copy("s00.clamp.choose_prompt");
                ShowChoiceKeys("s00.clamp.choice.plate", "s00.clamp.choice.wedge",
                    "s00.clamp.choice.demo");
            }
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
            ApplyNarrationLanguage();
            RpgInputAdapter.SetGameplayContext();
        }

        public void Close()
        {
            repairPause?.Dispose();
            repairPause = null;
            if (defenseEncounter != null)
                defenseEncounter.Stop();
            // Leaving the unfinished prologue never awards quest experience.
            // Makinom retains only dialogue/repair outcomes already earned
            // through real player interactions.
            Action callback = onExit;
            onExit = null;
            callback?.Invoke();
            RpgPresentationMath.DestroySafe(gameObject);
        }
    }
}
