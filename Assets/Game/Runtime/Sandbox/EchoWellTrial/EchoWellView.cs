using Action = System.Action;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    // Scene-local presentation for the playable EchoWell trial.
    public sealed class EchoWellView
    {
        public const string ActionHudName = "EchoWell actions HUD";
        private static readonly Color Ink = new Color(0.79f, 0.87f, 0.90f);
        private static readonly Color Gold = new Color(1f, 0.72f, 0.33f);
        private static readonly Color Cloth = new Color(0.45f, 0.73f, 0.83f);
        private readonly Camera camera;
        private readonly Transform trialRoot;
        private readonly Sprite square;
        private readonly RpgPixelArtManifest art;
        private readonly Sprite leaderPixelSprite;
        private readonly Sprite leaderWalkPixelSprite;
        private readonly Sprite leaderWalkSecondPixelSprite;
        private readonly Sprite leaderActionPixelSprite;
        private readonly Sprite leaderHitPixelSprite;
        private readonly Sprite leaderGuardPixelSprite;
        private readonly SpriteRenderer leaderVisualRenderer;
        private readonly Sprite beastPixelSprite;
        private readonly Sprite beastRecoilPixelSprite;
        private readonly RpgMapActorVisualBinder beastVisualBinder;
        private readonly Sprite surveyorPixelSprite;
        private readonly Sprite surveyorFreedPixelSprite;
        private readonly Sprite surveyorWalkPixelSprite;
        private readonly Sprite surveyorWalkSecondPixelSprite;
        private readonly Sprite attackTargetPixelSprite;
        private readonly Sprite activeRescuerPixelSprite;
        private readonly Sprite lowerPlankIntactPixelSprite;
        private readonly Sprite lowerPlankBrokenPixelSprite;
        private readonly SpriteRenderer surveyorPixelRenderer;
        private readonly SpriteRenderer beastVisualRenderer;
        private readonly Color beastBaseTint;
        private float? lastBattleBeastHp;
        private float? lastBattleLeaderHp;
        private float beastHitFlashUntil = float.NegativeInfinity;
        private bool beastAnimationMoving;
        private bool beastAnimationAlert;
        private readonly RpgPlayerVisualAnimation playerAnimation;
        private readonly Material ringMaterial;
        private readonly SpriteRenderer bellMarker;
        private readonly SpriteRenderer beastIntentMarker;
        private readonly SpriteRenderer attackTargetMarker;
        private readonly SpriteRenderer activeRescuerMarker;
        private readonly SpriteRenderer battleGateTargetMarker;
        private readonly SpriteRenderer movePreviewMarker;
        private readonly Transform beastActor;
        private readonly SpriteRenderer searchTimerTrack;
        private readonly SpriteRenderer searchTimerFill;
        private readonly SpriteRenderer gateMarker;
        private readonly SpriteRenderer upperBoardMarker;
        private readonly SpriteRenderer lowerBoardMarker;
        private readonly Transform surveyorFigure;
        private readonly SpriteRenderer falseTrailMarker;
        private readonly SpriteRenderer safeTrailMarker;
        private readonly SpriteRenderer escapeDangerMarker;
        private readonly SpriteRenderer ropeEvidenceMarker;
        private readonly SpriteRenderer cartEvidenceMarker;
        private readonly SpriteRenderer cartMapKitMarker;
        private readonly SpriteRenderer clawEvidenceMarker;
        private readonly SpriteRenderer[] revealedClawTrail;
        private readonly Transform escortLeader;
        private readonly Rigidbody2D escortLeaderBody;
        private readonly Transform retreatMarker;
        private readonly BoxCollider2D gateBlocker;
        private readonly LineRenderer pulse;
        private RpgBellResonanceRippleDirector bellChime;
        private readonly LineRenderer beastContactRing;
        private readonly LineRenderer escortLine;
        private readonly AudioSource audio;
        private readonly AudioClip clearBell;
        private readonly AudioClip mutedBell;
        private readonly Text hint;
        private readonly Text beastStatus;
        private readonly Text gateStatus;
        private readonly Text escapeStatus;
        private readonly Text surveyorStatus;
        private readonly Button ringButton;
        private readonly Text ringButtonLabel;
        private bool ringShortcutDirty = true;
        private string ringKey;
        private string ringPad;
        private readonly Button wrapButton;
        private readonly Button retryButton;
        private readonly Button backButton;
        private readonly Button attackButton;
        private readonly Button guardButton;
        private readonly Button openGateButton;
        private readonly Button moveButton;
        private readonly Button confirmMoveButton;
        private readonly Button cancelMoveButton;
        private readonly Button[] moveDirectionButtons = new Button[4];
        private static readonly Vector2[] MoveDirections = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };
        private readonly bool[] moveLegal = new bool[4];
        private readonly System.Func<int, Vector2, bool> submitBattleMove;
        private bool movePreviewOpen;
        private int movePreviewIndex = -1;
        private int movePreviewActor = -1;
        private Transform movePreviewTransform;
        public bool MovePreviewOpen => movePreviewOpen;
        private readonly Text openGateLabel;
        private readonly Text attackButtonLabel;
        private readonly Button carryButton;
        private readonly Button gateButton;
        private readonly Text gateButtonLabel;
        private readonly Text carryButtonLabel;
        private readonly Text wrapButtonLabel;
        private readonly Text menuStatus;
        private readonly Text explorationControls;
        private readonly Dictionary<Text, string> localizedLabels = new Dictionary<Text, string>();
        private readonly Button languageButton;
        private readonly EventSystem actionEventSystem;
        private readonly bool previousNavigationEvents;
        private readonly Canvas trialCanvas;
        private readonly Canvas actionCanvas;
        private readonly Canvas battleCanvas;
        private readonly Text battleReadout;
        // Compact ORK status cards (rescuers top-left, beast top-right)
        // replace the multi-line readout on screen. The readout keeps its
        // text for tooling but is not drawn (AGENTS: no debug text walls).
        private sealed class BattleStatusCard
        {
            public RectTransform Root;
            public Outline Border;
            public Text Name;
            public Text Hp;
            public Text Tag;
            public RectTransform Track;
            public RectTransform Fill;
        }

        private readonly List<BattleStatusCard> battleCards = new List<BattleStatusCard>();
        public const float BattleCardWidth = 220f;
        public const float BattleCardHeight = 46f;
        private bool actionMenuOpen;
        private bool battleMode;
        private bool waitingForEscortLeader;
        private bool layoutReady;
        private bool compactHud;
        private float layoutExplorationRowHeight;
        private float layoutBattleRowGrowth;
        private bool layoutNarrowExplorationHint;
        private float layoutCanvasWidth;
        private float layoutHudLift;
        private float pulseStarted = float.NegativeInfinity;
        private bool mutedPulse;
        // Purely visual: ORK owns whether Guard is legal and whether the turn was spent.
        private const float LeaderGuardPoseSeconds = 0.8f;
        private float leaderGuardUntil = float.NegativeInfinity;
        // ORK alone accepts the movement. This short visual hold lets its
        // eight-pixel leader step be seen even when battle time is paused.
        private const float LeaderStepPoseSeconds = 0.44f;
        private float leaderStepUntil = float.NegativeInfinity;

        public EchoWellView(Transform root, Camera camera, Transform player, Transform bell,
            Transform beast, Transform safe, Action ring, Action wrap, Action retry, Action back,
            Action carry, Action gate, Action attackBeast, Action guard, Action openGate, Action cancelActionMenu,
            System.Func<int, Vector2, bool> submitBattleMove)
        {
            this.camera = camera;
            trialRoot = root;
            this.submitBattleMove = submitBattleMove;
            beastActor = beast;
            escortLeader = player;
            escortLeaderBody = player.GetComponent<Rigidbody2D>();
            retreatMarker = safe;
            art = RpgPixelArtManifest.LoadDefault();
            if (art == null)
                throw new System.InvalidOperationException("The playable EchoWell requires its authored pixel art manifest.");

            square = Sprite.Create(Texture2D.whiteTexture,
                new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                new Vector2(0.5f, 0.5f), Texture2D.whiteTexture.width);
            leaderPixelSprite = art.FerryGuideIdle;
            leaderWalkPixelSprite = art.FerryGuideWalk1;
            leaderWalkSecondPixelSprite = art.FerryGuideWalk2;
            leaderGuardPixelSprite = art.S00PlayerHold;
            leaderActionPixelSprite = art.FerryGuideBrace;
            leaderHitPixelSprite = art.S00PlayerHit;
            beastPixelSprite = art.SoundBorrowingBeastIdle;
            beastRecoilPixelSprite = art.EchoWellBeastRecoil;
            surveyorPixelSprite = art.EchoWellSurveyorTrapped;
            surveyorFreedPixelSprite = art.EchoWellSurveyorFreed;
            surveyorWalkPixelSprite = art.EchoWellSurveyorSupported1;
            surveyorWalkSecondPixelSprite = art.EchoWellSurveyorSupported2;
            attackTargetPixelSprite = art.EchoWellAttackTarget;
            activeRescuerPixelSprite = art.EchoWellActiveRescuer;
            lowerPlankIntactPixelSprite = art.EchoWellWeakPlank;
            lowerPlankBrokenPixelSprite = art.EchoWellBrokenPlank;
            ringMaterial = new Material(Shader.Find("Sprites/Default"));
            camera.backgroundColor = new Color(0.055f, 0.086f, 0.115f);

            BuildStoneFloor(root);
            ArtSprite(safe, "Retreat mark", Vector2.zero, Tile(RpgTileKind.ExtractionHatch), -1);

            // Both authored bell stands mark existing interaction positions.
            Sprite bellStand = Tile(RpgTileKind.BellPedestal);
            ArtSprite(root, "EchoWell entrance bell stand", root.InverseTransformPoint(bell.position),
                bellStand, -1);
            ArtSprite(root, "EchoWell side bell stand", EchoWellTrial.SideBellStand, bellStand, -1)
                .color = new Color(1f, 0.90f, 0.70f);
            ropeEvidenceMarker = ArtSprite(root, "EchoWell severed bell rope",
                EchoWellTrial.RopeEvidencePosition, art.EchoWellRope, 2);
            cartEvidenceMarker = ArtSprite(root, "EchoWell abandoned mule cart",
                EchoWellTrial.CartEvidencePosition, art.EchoWellCart, 2);
            cartMapKitMarker = ArtSprite(root, "EchoWell cart map kit",
                EchoWellTrial.CartEvidencePosition + new Vector2(0f, 0.22f), art.EchoWellMapKit, 4);
            clawEvidenceMarker = ArtSprite(root, "EchoWell claw marks",
                EchoWellTrial.ClawEvidencePosition, art.EchoWellClawMarks, 2);
            // The observed claw direction is readable on the floor, not only
            // in a dialogue. Three physical scratch marks trace the old route
            // from the evidence site to the side stand; no hidden puzzle state
            // or alternate beast destination is created by these markers.
            revealedClawTrail = new SpriteRenderer[3];
            for (int i = 0; i < revealedClawTrail.Length; i++)
            {
                float distance = (i + 1f) / (revealedClawTrail.Length + 1f);
                Vector2 site = Vector2.Lerp(EchoWellTrial.ClawEvidencePosition,
                    EchoWellTrial.SideBellStand, distance);
                revealedClawTrail[i] = ArtSprite(root, "EchoWell revealed claw trail " + (i + 1),
                    site, art.EchoWellClawMarks, 1);
                revealedClawTrail[i].color = new Color(0.96f, 0.58f, 0.34f, 0.82f);
                revealedClawTrail[i].enabled = false;
            }
            // Static walls retain the scene's TilemapCollider2D. Changing the
            // gate sprite leaves the local bounds of its dynamic collider intact.
            gateMarker = ArtSprite(root, "EchoWell echoWell gate",
                new Vector2(0.25f, 0f), Tile(RpgTileKind.GateClosed), 0);
            gateBlocker = gateMarker.gameObject.AddComponent<BoxCollider2D>();
            gateBlocker.size = new Vector2(0.32f, 1.6f);
            escapeDangerMarker = Plate(root, "EchoWell escape-lane risk",
                EchoWellTrial.EscapeLanePosition, new Vector2(0.78f, 0.78f),
                new Color(0.90f, 0.30f, 0.25f, 0.35f), 0);
            escapeDangerMarker.enabled = false;
            SpriteRenderer gateControl = ArtSprite(root, "EchoWell gate control",
                new Vector2(-0.55f, 0f), art.EchoWellGateLever, 1);
            battleGateTargetMarker = ArtSprite(gateControl.transform, "EchoWell ORK legal gate target",
                new Vector2(0f, 0.875f), attackTargetPixelSprite, 7);
            battleGateTargetMarker.color = Gold;
            battleGateTargetMarker.enabled = false;

            // The corrected sign replaces the false lead at the same site.
            Vector2 routeSign = (Vector2)root.InverseTransformPoint(safe.position) + new Vector2(1.10f, -0.40f);
            falseTrailMarker = ArtSprite(root, "EchoWell false trail marker",
                routeSign, art.EchoWellFalseTrail, 2);
            safeTrailMarker = ArtSprite(root, "EchoWell verified return route marker",
                routeSign, art.EchoWellSafeTrail, 2);
            safeTrailMarker.enabled = false;
            surveyorFigure = new GameObject("Surveyor figure").transform;
            surveyorFigure.SetParent(root, false);
            surveyorFigure.localPosition = EchoWellTrial.SurveyorPosition;
            surveyorPixelRenderer = ArtSprite(surveyorFigure, "EchoWell trapped surveyor",
                Vector2.zero, surveyorPixelSprite, 3);
            upperBoardMarker = ArtSprite(root, "EchoWell upper load-bearing plank",
                EchoWellTrial.UpperBoardPosition, art.EchoWellUpperPlank, 1);
            upperBoardMarker.color = new Color(0.78f, 0.82f, 0.85f);
            lowerBoardMarker = ArtSprite(root, "EchoWell unsafe lower plank",
                EchoWellTrial.LowerBoardPosition, lowerPlankIntactPixelSprite, 1);

            // The Animator owns the one presentation child; the ORK actor
            // and the authoritative physics transform are untouched.
            var animatedPlayer = new GameObject("EchoWell animated player").transform;
            animatedPlayer.SetParent(player, false);
            leaderVisualRenderer = ArtSprite(animatedPlayer, "EchoWell player silhouette",
                Vector2.zero, leaderPixelSprite, 3);
            playerAnimation = animatedPlayer.gameObject.AddComponent<RpgPlayerVisualAnimation>();
            playerAnimation.Initialize();
            bellMarker = ArtSprite(bell, "EchoWell copper bell", Vector2.zero, art.EchoWellCopperBell, 2);
            // A small diamond marks the beast's current physical destination.
            // Gold tracks the audible signal; blue tracks the last-heard search.
            // No simulated sound waves, pathfinding state or second AI target.
            beastIntentMarker = ArtSprite(root, "EchoWell beast intent marker",
                Vector2.zero, art.EchoWellBeastIntent, 1);
            beastIntentMarker.color = Gold;
            beastIntentMarker.enabled = false;
            // These indicators follow the live ORK chooser and its legal
            // targets. They never initiate a battle action independently.
            attackTargetMarker = ArtSprite(root, "EchoWell ORK selected beast target",
                (Vector2)beast.position + new Vector2(0f, 1.12f), attackTargetPixelSprite, 7);
            attackTargetMarker.color = Gold;
            attackTargetMarker.enabled = false;
            activeRescuerMarker = ArtSprite(root, "EchoWell ORK current rescuer",
                Vector2.zero, activeRescuerPixelSprite, 7);
            activeRescuerMarker.color = new Color(0.40f, 0.90f, 0.90f);
            activeRescuerMarker.enabled = false;
            movePreviewMarker = ArtSprite(root, "EchoWell ORK step destination",
                Vector2.zero, activeRescuerPixelSprite, 8);
            movePreviewMarker.color = new Color(0.43f, 0.91f, 0.72f);
            movePreviewMarker.enabled = false;
            beastVisualBinder = new RpgMapActorVisualBinder(beast, "EchoWell beast",
                beastPixelSprite, art.SoundBorrowingBeastCreep1,
                art.SoundBorrowingBeastCreep2, art.SoundBorrowingBeastAlert,
                baseSortingOrder: 3, hitSprite: beastRecoilPixelSprite, sortByY: false);
            beastVisualRenderer = beastVisualBinder.SpriteRenderer;
            beastBaseTint = beastVisualRenderer.color;

            // Telegraph the actual encounter radius rather than asking the
            // player to guess a hidden distance. The ring shares the same
            // authoritative radius as EchoWellTrial's knockback check and
            // is parented to the moving beast, never a copied AI position.
            var contactObject = new GameObject("EchoWell beast contact radius");
            contactObject.transform.SetParent(beast, false);
            beastContactRing = contactObject.AddComponent<LineRenderer>();
            beastContactRing.sharedMaterial = ringMaterial;
            beastContactRing.useWorldSpace = false;
            beastContactRing.loop = true;
            beastContactRing.positionCount = 40;
            beastContactRing.sortingOrder = 2;
            beastContactRing.widthMultiplier = 0.04f;
            beastContactRing.startColor = beastContactRing.endColor =
                new Color(1f, 0.30f, 0.26f, 0.85f);
            for (int i = 0; i < beastContactRing.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / beastContactRing.positionCount;
                beastContactRing.SetPosition(i, new Vector3(
                    Mathf.Cos(angle) * EchoWellTrial.BeastContactRadius,
                    Mathf.Sin(angle) * EchoWellTrial.BeastContactRadius, 0f));
            }
            beastContactRing.enabled = false;

            // Visualizes the existing, short muffled-bell search window.
            // The timer uses the beast's actual remaining search fraction.
            searchTimerTrack = Plate(root, "EchoWell beast search timer track",
                (Vector2)beast.position + new Vector2(0f, 0.92f),
                new Vector2(1.20f, 0.15f),
                new Color(0.13f, 0.19f, 0.25f, 0.90f), 5);
            searchTimerFill = Plate(root, "EchoWell beast search timer fill",
                (Vector2)beast.position + new Vector2(0f, 0.92f),
                new Vector2(1.12f, 0.11f), Cloth, 6);
            searchTimerTrack.enabled = false;
            searchTimerFill.enabled = false;

            var pulseObject = new GameObject("Bell pressure ripple");
            pulseObject.transform.SetParent(bell, false);
            pulse = pulseObject.AddComponent<LineRenderer>();
            pulse.sharedMaterial = ringMaterial;
            pulse.useWorldSpace = false;
            pulse.loop = true;
            pulse.positionCount = 40;
            pulse.sortingOrder = 1;
            pulse.widthMultiplier = 0.06f;

            var guideObject = new GameObject("EchoWell surveyor guide rope");
            guideObject.transform.SetParent(root, false);
            escortLine = guideObject.AddComponent<LineRenderer>();
            escortLine.sharedMaterial = ringMaterial;
            escortLine.useWorldSpace = true;
            escortLine.positionCount = 2;
            escortLine.sortingOrder = 4;
            escortLine.widthMultiplier = 0.055f;
            escortLine.startColor = escortLine.endColor = Cloth;
            escortLine.enabled = false;

            audio = bell.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            // M6: the saved mixer is the single output route for this bell.
            RpgAudioBus.Route(audio);
            clearBell = BellClip("Copper bell", 640f, 0.75f, 0.22f);
            mutedBell = BellClip("Wrapped bell", 230f, 0.20f, 0.10f);

            trialCanvas = new GameObject("EchoWell trial UI", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            trialCanvas.transform.SetParent(root, false);
            trialCanvas.renderMode = RenderMode.WorldSpace;
            trialCanvas.worldCamera = camera;
            trialCanvas.sortingOrder = 12;
            var rect = (RectTransform)trialCanvas.transform;
            rect.sizeDelta = new Vector2(840, 480);
            rect.localScale = Vector3.one * 0.02f;
            Localize(AddLabel(rect, "", 25, Ink, new Vector2(0, 224), new Vector2(700, 40)), "hud.title");
            Localize(AddLabel(rect, "", 14, Cloth,
                new Vector2(0, 194), new Vector2(650, 22)), "hud.entrance");
            Localize(AddLabel(rect, "", 13, Cloth, new Vector2(-278, -68), new Vector2(120, 24)), "hud.retreat");
            Localize(AddLabel(rect, "", 13, Gold, new Vector2(-88, -43), new Vector2(120, 22)), "hud.copper_bell");
            Localize(AddLabel(rect, "", 13, Cloth, new Vector2(-92, -122), new Vector2(180, 24)), "hud.side_stand");
            beastStatus = AddLabel(rect, "", 17, Ink, new Vector2(170, -100), new Vector2(290, 30));
            beastStatus.gameObject.name = "EchoWell beast status";
            gateStatus = AddLabel(rect, "GATE  /  LOCKED", 16, Ink,
                new Vector2(0, -102), new Vector2(220, 30));
            gateStatus.gameObject.name = "EchoWell gate status";
            escapeStatus = AddLabel(rect, "ESCAPE LANE  /  CLEAR", 13, Cloth,
                new Vector2(-260, -104), new Vector2(240, 28));
            escapeStatus.gameObject.name = "EchoWell escape status";

            // Pointer input remains available outside focus mode. The single
            // InputSystem UI module owns keyboard/gamepad navigation and Submit.
            actionCanvas = new GameObject(ActionHudName, typeof(RectTransform),
                typeof(Canvas)).GetComponent<Canvas>();
            actionCanvas.transform.SetParent(root, false);
            actionCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            actionCanvas.sortingOrder = 20;
            var scaler = actionCanvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            // Balance width and height scaling so a portrait viewport does not
            // shrink every action target to a tiny fraction of the reference UI.
            RpgUiTheme.FitReferenceArea(scaler);
            actionCanvas.gameObject.AddComponent<GraphicRaycaster>();
            // Context guidance is not a fixed point on the mine wall: the
            // camera follows the party and can otherwise crop the live hint.
            var hintPanel = RpgUiTheme.CreatePanel(actionCanvas.transform,
                "EchoWell trial hint panel", new Vector2(720f, 52f), RpgUiTheme.DialogueBoxColor);
            hint = AddLabel(hintPanel.transform, "", 18, RpgUiTheme.DefaultPaperColor,
                Vector2.zero, new Vector2(700f, 46f));
            hint.gameObject.name = "EchoWell trial hint";
            hint.raycastTarget = false;
            hint.resizeTextForBestFit = true;
            hint.resizeTextMinSize = 12;
            hint.resizeTextMaxSize = 18;

            // The surveyor's reaction and clue readouts are captions, not
            // part of the room geometry. Camera movement must not put them
            // behind the actual context-button prompt.
            var responsePanel = RpgUiTheme.CreatePanel(actionCanvas.transform,
                "EchoWell surveyor caption backing", new Vector2(720f, 40f),
                RpgUiTheme.DialogueBoxColor);
            responsePanel.raycastTarget = false;
            surveyorStatus = AddLabel(responsePanel.transform, "", 15, Cloth,
                Vector2.zero, new Vector2(700f, 32f));
            surveyorStatus.gameObject.name = "EchoWell surveyor response";
            surveyorStatus.resizeTextForBestFit = true;
            surveyorStatus.resizeTextMinSize = 11;
            surveyorStatus.resizeTextMaxSize = 15;
            responsePanel.gameObject.SetActive(false);

            // Read-only player-facing status, sourced exclusively from ORK combatants.
            // Do not add a raycaster or a second EventSystem: ORK owns combat actions.
            battleCanvas = new GameObject("EchoWell ORK battle HUD",
                typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            battleCanvas.transform.SetParent(root, false);
            battleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            battleCanvas.sortingOrder = 21;
            var battleScaler = battleCanvas.gameObject.AddComponent<CanvasScaler>();
            battleScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            battleScaler.referenceResolution = new Vector2(960f, 540f);
            RpgUiTheme.FitReferenceArea(battleScaler);
            battleReadout = AddLabel(battleCanvas.transform, "", 17, Ink,
                Vector2.zero, new Vector2(460f, 195f));
            battleReadout.gameObject.name = "EchoWell ORK battle readout";
            var battleRect = battleReadout.rectTransform;
            battleRect.anchorMin = battleRect.anchorMax = new Vector2(0f, 1f);
            battleRect.pivot = new Vector2(0f, 1f);
            battleRect.anchoredPosition = new Vector2(20f, -20f);
            battleReadout.alignment = TextAnchor.UpperLeft;
            battleReadout.font = RpgUiLocalization.PresentationFont(battleReadout.font);
            battleReadout.enabled = false;
            battleCanvas.gameObject.SetActive(false);
            ringButton = CreateActionButton(actionCanvas.transform, "Ring", "", 0, ring);
            ringButtonLabel = ringButton.GetComponentInChildren<Text>();
            wrapButton = CreateActionButton(actionCanvas.transform, "Wrap", "", 1, wrap);
            wrapButtonLabel = wrapButton.GetComponentInChildren<Text>();
            retryButton = CreateActionButton(actionCanvas.transform, "Retry", "", 2, retry);
            Localize(retryButton.GetComponentInChildren<Text>(), "action.retry");
            backButton = CreateActionButton(actionCanvas.transform, "Back", "", 3, back);
            Localize(backButton.GetComponentInChildren<Text>(), "action.back");
            // A view-only adapter into ORK's selected base attack. This button
            // never calculates damage or selects an unauthorized combatant.
            attackButton = CreateActionButton(actionCanvas.transform, "Attack", "", 6, attackBeast);
            attackButtonLabel = attackButton.GetComponentInChildren<Text>();
            attackButton.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            attackButton.interactable = false;
            attackButton.gameObject.SetActive(false);
            guardButton = CreateActionButton(actionCanvas.transform, "Guard", "", 7, guard);
            openGateButton = CreateActionButton(actionCanvas.transform, "Battle Gate", "", 8, openGate);
            Localize(guardButton.GetComponentInChildren<Text>(), "battle.guard");
            openGateLabel = openGateButton.GetComponentInChildren<Text>();
            Localize(openGateLabel, "battle.open_gate");
            foreach (var button in new[] { guardButton, openGateButton })
            {
                button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                button.interactable = false;
                button.gameObject.SetActive(false);
            }
            moveButton = CreateActionButton(actionCanvas.transform, "Move", "", 9,
                OpenBattleMovePreview);
            Localize(moveButton.GetComponentInChildren<Text>(), "battle.move");
            moveButton.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            moveButton.interactable = false;
            moveButton.gameObject.SetActive(false);
            var moveNames = new[] { "North", "East", "South", "West" };
            var moveKeys = new[] { "battle.move_north", "battle.move_east",
                "battle.move_south", "battle.move_west" };
            for (int i = 0; i < moveDirectionButtons.Length; i++)
            {
                int chosen = i;
                moveDirectionButtons[i] = CreateActionButton(actionCanvas.transform,
                    "Move " + moveNames[i], "", 10 + i, () => ChooseBattleMove(chosen));
                Localize(moveDirectionButtons[i].GetComponentInChildren<Text>(), moveKeys[i]);
                moveDirectionButtons[i].navigation =
                    new Navigation { mode = Navigation.Mode.Automatic };
                moveDirectionButtons[i].gameObject.SetActive(false);
            }
            confirmMoveButton = CreateActionButton(actionCanvas.transform,
                "Confirm Move", "", 14, CommitBattleMovePreview);
            cancelMoveButton = CreateActionButton(actionCanvas.transform,
                "Cancel Move", "", 15, CloseBattleMovePreview);
            Localize(confirmMoveButton.GetComponentInChildren<Text>(), "battle.move_confirm");
            Localize(cancelMoveButton.GetComponentInChildren<Text>(), "battle.move_cancel");
            foreach (var button in new[] { confirmMoveButton, cancelMoveButton })
            {
                button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                button.gameObject.SetActive(false);
            }
            carryButton = CreateActionButton(actionCanvas.transform, "Carry", "", 4, carry);
            carryButtonLabel = carryButton.GetComponentInChildren<Text>();
            gateButton = CreateActionButton(actionCanvas.transform, "Gate",
                RpgUiLocalization.Get("action.open_gate_focus"), 5, gate);
            gateButtonLabel = gateButton.GetComponentInChildren<Text>();
            menuStatus = AddLabel(actionCanvas.transform, "",
                14, Cloth, Vector2.zero, new Vector2(244f, 32f));
            menuStatus.gameObject.name = "EchoWell action focus hint";
            var focusHintRect = menuStatus.rectTransform;
            focusHintRect.anchorMin = focusHintRect.anchorMax = new Vector2(0f, 1f);
            focusHintRect.pivot = new Vector2(0f, 1f);
            focusHintRect.anchoredPosition = new Vector2(18f, -14f);
            menuStatus.alignment = TextAnchor.MiddleLeft;
            menuStatus.resizeTextForBestFit = true;
            menuStatus.resizeTextMinSize = 11;
            menuStatus.resizeTextMaxSize = 14;

            // Screen-space instructions do not move down into the action
            // row as the trial camera follows the party.
            explorationControls = AddLabel(actionCanvas.transform, "", 12, Cloth,
                Vector2.zero, new Vector2(244f, 34f));
            explorationControls.gameObject.name = "EchoWell exploration control hint";
            explorationControls.raycastTarget = false;
            explorationControls.resizeTextForBestFit = true;
            explorationControls.resizeTextMinSize = 10;
            explorationControls.resizeTextMaxSize = 12;
            var controlsRect = explorationControls.rectTransform;
            controlsRect.anchorMin = controlsRect.anchorMax = new Vector2(0f, 1f);
            controlsRect.pivot = new Vector2(0f, 1f);
            controlsRect.anchoredPosition = new Vector2(18f, -46f);
            explorationControls.alignment = TextAnchor.UpperLeft;

            // The locale toggle remains a UGUI setting, not a gameplay action.
            // Let focused keyboard/gamepad navigation reach it as well as the pointer.
            languageButton = CreateActionButton(actionCanvas.transform, "Language", "", 7,
                RpgUiLocalization.Toggle);
            var langRect = (RectTransform)languageButton.transform;
            // Reserve the center strip for the world-space trial heading.
            langRect.anchorMin = langRect.anchorMax = new Vector2(1f, 1f);
            langRect.pivot = new Vector2(1f, 1f);
            langRect.anchoredPosition = new Vector2(-18f, -14f);
            langRect.sizeDelta = new Vector2(138f, 34f);
            Localize(languageButton.GetComponentInChildren<Text>(), "action.language");
            RpgUiLocalization.Changed += RefreshLocalizedLabels;
            InputSystem.onActionChange += OnRingBindingChanged;
            RefreshLocalizedLabels();

            // The Input System sends Cancel directly to the selected object.
            // Let the trial owner restore the input context or withdraw from ORK.
            foreach (var button in new[] { ringButton, wrapButton, retryButton,
                backButton, carryButton, gateButton, languageButton, attackButton, guardButton, openGateButton,
                moveButton, confirmMoveButton, cancelMoveButton })
                button.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                    .Initialize(cancelActionMenu);

            foreach (Button button in moveDirectionButtons)
                button.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                    .Initialize(cancelActionMenu);

            actionEventSystem = RpgInputAdapter.EnsureEventSystem(root);
            if (actionEventSystem == null)
                throw new System.InvalidOperationException("EchoWell action HUD has no EventSystem.");
            previousNavigationEvents = actionEventSystem.sendNavigationEvents;
            actionEventSystem.sendNavigationEvents = false;

            // This HUD is built from Start, after the scene-load scan. Skin
            // it synchronously before it can render or report trial readiness.
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(actionCanvas.transform);
        }

        // Explicit focus mode: the same stick/keys either control the player OR UGUI,
        // never both. Outside this mode only pointer clicks reach the action buttons.
        public void SetActionMenuOpen(bool open)
        {
            actionMenuOpen = open;
            foreach (var button in new[] { ringButton, wrapButton, retryButton, backButton,
                carryButton, gateButton, languageButton })
                button.navigation = new Navigation
                {
                    mode = open ? Navigation.Mode.Automatic : Navigation.Mode.None
                };

            actionEventSystem.sendNavigationEvents = open;
            explorationControls.gameObject.SetActive(!open && !battleMode);
            menuStatus.text = RpgUiLocalization.Get(open ? "hud.focus_active" : "hud.focus");
            if (open)
                EnsureActionSelection();
            else if (IsActionSelection(actionEventSystem.currentSelectedGameObject))
                actionEventSystem.SetSelectedGameObject(null);
        }

        public void SetBattleMode(bool active)
        {
            if (battleMode == active)
                return;

            if (!active)
                CloseBattleMovePreview();
            battleMode = active;
            // One visual hit window belongs to a single live encounter.
            // Never carry an old damage flash into exploration or a replay.
            lastBattleBeastHp = null;
            lastBattleLeaderHp = null;
            beastHitFlashUntil = float.NegativeInfinity;
            if (!active)
                ResetPlayerAnimation();
            ApplyBeastAnimation(advanceWalkAnimation: false);
            layoutReady = false;
            attackTargetMarker.enabled = false;
            activeRescuerMarker.enabled = false;
            battleGateTargetMarker.enabled = false;
            // The only battle-specific UGUI action abandons the live ORK
            // encounter. Name it explicitly; exploration still says Back.
            RefreshBackCaption();
            trialCanvas.gameObject.SetActive(!active);
            battleCanvas.gameObject.SetActive(active);
            foreach (var button in new[] { attackButton, guardButton, openGateButton, moveButton })
            {
                button.gameObject.SetActive(active);
                if (!active)
                    button.interactable = false;
            }
            foreach (var button in new[] { ringButton, wrapButton, retryButton,
                carryButton, gateButton, languageButton })
                button.gameObject.SetActive(!active);
            menuStatus.gameObject.SetActive(!active);
            surveyorStatus.transform.parent.gameObject.SetActive(!active && surveyorStatus.text.Length > 0);
            explorationControls.gameObject.SetActive(!active && !actionMenuOpen);
            actionCanvas.gameObject.SetActive(true);
            backButton.gameObject.SetActive(true);
            backButton.navigation = new Navigation
            {
                mode = active || actionMenuOpen ? Navigation.Mode.Automatic : Navigation.Mode.None
            };
            actionEventSystem.sendNavigationEvents = active || actionMenuOpen;
            if (active)
                actionEventSystem.SetSelectedGameObject(attackButton.gameObject);
            else
            {
                // Combat buttons just became inactive. The EventSystem can
                // retain a selected hidden attack/guard/gate object after ORK
                // victory, stranding the next navigation/Submit handoff.
                // Keep any unrelated, still-active UI selection intact.
                GameObject selected = actionEventSystem.currentSelectedGameObject;
                if (selected == backButton.gameObject ||
                    selected == attackButton.gameObject ||
                    selected == guardButton.gameObject ||
                    selected == openGateButton.gameObject ||
                    selected == moveButton.gameObject ||
                    selected == confirmMoveButton.gameObject ||
                    selected == cancelMoveButton.gameObject ||
                    (selected != null && !selected.activeInHierarchy))
                    actionEventSystem.SetSelectedGameObject(null);
            }
        }

        // The input comes from ORK's live action chooser, not a local timer or
        // invented per-character turn state. The active target is the one beast.
        public void SetBattleChoices(int activeRescuerIndex, Transform activeActor,
            bool canAttack, bool canGuard, bool canOpenGate, bool gateOpen)
        {
            if (!battleMode)
                return;
            // ORK may revoke its chooser while a previously queued action
            // is still being presented. Never expose stale battle commands for a
            // destroyed actor or an out-of-range rescuer index.
            // ORK can retire or disable a scene actor before an older UI
            // callback arrives. A non-null Transform alone is not a live
            // battle chooser; never advertise actions for an inactive actor.
            bool liveChooser = activeActor != null &&
                activeActor.gameObject.activeInHierarchy &&
                activeRescuerIndex >= 0 && activeRescuerIndex < 3;
            attackButton.interactable = liveChooser && canAttack;
            guardButton.interactable = liveChooser && canGuard;
            openGateButton.interactable = liveChooser && canOpenGate;
            battleGateTargetMarker.enabled = openGateButton.interactable && !gateOpen;
            string gateCaption = RpgUiLocalization.Get(gateOpen ? "status.gate_open" : "battle.open_gate");
            if (openGateLabel.text != gateCaption)
                openGateLabel.text = gateCaption;
            // Match the visible world marker to the SAME ORK target and
            // legal action as the existing UGUI button. Follow the moving
            // beast in world space, but never inherit its rotation.
            attackTargetMarker.enabled = attackButton.interactable && beastActor != null;
            if (attackTargetMarker.enabled)
                attackTargetMarker.transform.position =
                    BattleMarkerActorPosition(beastActor) + new Vector3(0f, 1.12f, 0f);
            // Use the same validated chooser as the legal ORK commands.
            // A cached Transform with an invalid turn index is not an active
            // rescuer and must never receive the cyan actor marker.
            activeRescuerMarker.enabled = liveChooser;
            if (activeRescuerMarker.enabled)
                activeRescuerMarker.transform.position =
                    BattleMarkerActorPosition(activeActor) + new Vector3(0f, 1.12f, 0f);
            // A disabled Attack is not a pending ORK chooser: Guard, Gate
            // or Move may still be available to this real rescuer. Reserve
            // the waiting caption for a genuinely unresolved ORK turn.
            attackButtonLabel.text = liveChooser
                ? RpgUiLocalization.Get("battle.rescuer") + " " +
                  (activeRescuerIndex + 1) +
                  (attackButton.interactable
                      ? " > " + RpgUiLocalization.Get("battle.beast")
                      : string.Empty)
                : RpgUiLocalization.Get("battle.menu_pending");
            GameObject focused = actionEventSystem.currentSelectedGameObject;
            bool keepFocus = focused == backButton.gameObject ||
                (focused == attackButton.gameObject && attackButton.interactable) ||
                (focused == guardButton.gameObject && guardButton.interactable) ||
                (focused == openGateButton.gameObject && openGateButton.interactable) ||
                (focused == moveButton.gameObject && moveButton.interactable);
            if (!keepFocus && !movePreviewOpen)
            {
                // While ORK resolves, the disabled Attack button ignores Submit
                // but still receives Cancel and directional navigation to Retreat.
                Button target = attackButton.interactable ? attackButton :
                    guardButton.interactable ? guardButton :
                    openGateButton.interactable ? openGateButton : attackButton;
                actionEventSystem.SetSelectedGameObject(target.gameObject);
            }
            attackButtonLabel.font = RpgUiLocalization.ResolveUiTextFont();
        }

        // ORK may apply a physical step before the next rendered Transform
        // catches up. Display turn/target markers at the same authoritative
        // Rigidbody2D.position used by battle movement and the step preview.
        // Markers remain collider-free; this never moves a combatant.
        private static Vector3 BattleMarkerActorPosition(Transform actor)
        {
            Rigidbody2D body = actor.GetComponent<Rigidbody2D>();
            if (body == null)
                return actor.position;
            Vector2 position = body.position;
            return new Vector3(position.x, position.y, actor.position.z);
        }

        // Preview the destination before spending the current ORK chooser's
        // independent movement allowance.
        public void SetBattleMoveChoices(int actorIndex, Transform actor,
            bool north, bool east, bool south, bool west)
        {
            // A stale ORK chooser can publish legal directions even after
            // its actor disappears or the battle HUD exits. Revoke the child
            // direction buttons as well as the main Move target, or an old
            // UGUI navigation/Submit target can remain interactable.
            bool hasLiveChooser = battleMode && actor != null &&
                actor.gameObject.activeInHierarchy &&
                actorIndex >= 0 && actorIndex < 3;
            moveLegal[0] = hasLiveChooser && north;
            moveLegal[1] = hasLiveChooser && east;
            moveLegal[2] = hasLiveChooser && south;
            moveLegal[3] = hasLiveChooser && west;
            // Publish eligibility before closing an invalid preview: focus
            bool any = moveLegal[0] || moveLegal[1] ||
                moveLegal[2] || moveLegal[3];
            moveButton.interactable = any;
            for (int i = 0; i < moveDirectionButtons.Length; i++)
                moveDirectionButtons[i].interactable = moveLegal[i];
            // Primary action choices refresh before step legality. When the
            // current ORK actor can only move, do not leave Submit on the
            // disabled Attack fallback. Keep deliberate Retreat focus intact.
            if (!movePreviewOpen && any && actionEventSystem != null &&
                !attackButton.interactable && !guardButton.interactable &&
                !openGateButton.interactable &&
                actionEventSystem.currentSelectedGameObject != backButton.gameObject &&
                actionEventSystem.currentSelectedGameObject != moveButton.gameObject)
                actionEventSystem.SetSelectedGameObject(moveButton.gameObject);
            if (movePreviewOpen && actionEventSystem != null)
            {
                // Gamepad/keyboard navigation changes the focused direction
                // before Submit. Show that legal destination immediately,
                // without spending an ORK step or forcing a Confirm click.
                GameObject focused = actionEventSystem.currentSelectedGameObject;
                for (int i = 0; i < moveDirectionButtons.Length; i++)
                    if (moveLegal[i] && focused == moveDirectionButtons[i].gameObject)
                    {
                        movePreviewIndex = i;
                        break;
                    }
            }
            if (movePreviewOpen && (actorIndex != movePreviewActor ||
                actor == null || !moveLegal[movePreviewIndex]))
                CloseBattleMovePreview();
            movePreviewActor = actorIndex;
            movePreviewTransform = actor;
            if (movePreviewOpen)
            {
                movePreviewMarker.enabled = true;
                UpdateBattleMovePreviewMarker();
                confirmMoveButton.interactable = moveLegal[movePreviewIndex];
            }
        }

        private void OpenBattleMovePreview()
        {
            if (!battleMode || movePreviewOpen || !moveButton.interactable ||
                movePreviewTransform == null)
                return;
            movePreviewOpen = true;
            for (int i = 0; i < moveDirectionButtons.Length; i++)
                moveDirectionButtons[i].gameObject.SetActive(true);
            confirmMoveButton.gameObject.SetActive(true);
            cancelMoveButton.gameObject.SetActive(true);
            int first = 0;
            while (first < moveLegal.Length && !moveLegal[first])
                first++;
            if (first >= moveLegal.Length)
            {
                CloseBattleMovePreview();
                return;
            }
            // Treat destination selection as a modal battle action. Until the
            // actor confirms or cancels, the background Attack/Guard/Gate
            // and Retreat targets must not accept accidental pointer clicks.
            // ORK's action eligibility remains intact; only UGUI is hidden.
            SetPrimaryBattleCommandsVisible(false);
            ChooseBattleMove(first);
            // Focus the direction first so confirming the step is deliberate.
            actionEventSystem.SetSelectedGameObject(moveDirectionButtons[first].gameObject);
        }

        private void ChooseBattleMove(int index)
        {
            if (!movePreviewOpen || index < 0 || index >= moveLegal.Length ||
                !moveLegal[index] || movePreviewTransform == null)
                return;
            movePreviewIndex = index;
            movePreviewMarker.enabled = true;
            UpdateBattleMovePreviewMarker();
            confirmMoveButton.interactable = true;
            actionEventSystem.SetSelectedGameObject(confirmMoveButton.gameObject);
        }

        private void UpdateBattleMovePreviewMarker()
        {
            // A destination arrow alone conceals which of the three distinct
            // ORK rescuers will move. Preview the actual current 16px sprite
            // at the candidate position without moving its physics/ORK actor.
            if (movePreviewTransform == null || movePreviewIndex < 0 ||
                movePreviewIndex >= MoveDirections.Length)
                return;
            SpriteRenderer source = movePreviewActor == 0
                ? leaderVisualRenderer : movePreviewTransform.GetComponent<SpriteRenderer>();
            movePreviewMarker.sprite = source != null && source.sprite != null
                ? source.sprite : activeRescuerPixelSprite;
            Vector2 direction = MoveDirections[movePreviewIndex];
            movePreviewMarker.flipX = Mathf.Abs(direction.x) > 0.01f
                ? direction.x < 0f : source != null && source.flipX;
            // The authoritative ORK step starts at Rigidbody2D.position,
            // which can lead Transform.position immediately after a portal,
            // checkpoint or previous physics step. Draw its preview from the
            // same position or the marker may promise a different landing.
            Rigidbody2D body = movePreviewTransform.GetComponent<Rigidbody2D>();
            Vector3 origin = movePreviewTransform.position;
            if (body != null)
            {
                Vector2 physics = body.position;
                origin = new Vector3(physics.x, physics.y, origin.z);
            }
            movePreviewMarker.transform.position = origin +
                (Vector3)(direction * EchoWellOrkParty.BattleStepDistance);
        }

        private void CommitBattleMovePreview()
        {
            if (!movePreviewOpen)
                return;
            if (!moveLegal[movePreviewIndex] || submitBattleMove == null ||
                !submitBattleMove(movePreviewActor, MoveDirections[movePreviewIndex]))
            {
                // A collider can appear after the destination was previewed,
                // or ORK can revoke this chooser before the next UI refresh.
                // Never leave an unsafe destination marker and live Confirm
                // button after the authoritative step callback rejects it.
                CloseBattleMovePreview();
                return;
            }
            // ORK has just spent this actor's single movement allowance.
            // Disable the obsolete Move target *before* focus restoration so
            // the next Submit cannot land on a disabled preview command.
            moveButton.interactable = false;
            CloseBattleMovePreview();
        }

        private void SetPrimaryBattleCommandsVisible(bool visible)
        {
            foreach (Button button in new[]
                { attackButton, guardButton, openGateButton, moveButton, backButton })
                button.gameObject.SetActive(visible);
        }

        public void CloseBattleMovePreview()
        {
            bool wasOpen = movePreviewOpen;
            movePreviewOpen = false;
            movePreviewMarker.enabled = false;
            foreach (Button button in moveDirectionButtons)
                button.gameObject.SetActive(false);
            confirmMoveButton.gameObject.SetActive(false);
            cancelMoveButton.gameObject.SetActive(false);
            if (battleMode)
                SetPrimaryBattleCommandsVisible(true);
            if (wasOpen && battleMode && actionEventSystem != null)
            {
                // Cancel restores Move; a confirmed step restores the same
                // ORK actor's legal primary action or, while the chooser is
                // resolving, the still-cancellable retreat focus.
                Button target = moveButton.interactable ? moveButton :
                    attackButton.interactable ? attackButton :
                    guardButton.interactable ? guardButton :
                    openGateButton.interactable ? openGateButton : backButton;
                actionEventSystem.SetSelectedGameObject(target.gameObject);
            }
        }

        // Consume only the live ORK HP snapshot; the scene neither changes
        // damage nor invents a second hit event. Missing/retired beasts reset
        // presentation without pretending another attack has landed.
        public void RefreshBattleLeaderHp(float hp)
        {
            // Read the actual ORK leader HP, never an inferred battle event.
            // The first observation and a repeated/same HP are not injuries;
            // a lower subsequent value drives only the existing M4 Hit clip.
            if (!battleMode || float.IsNaN(hp) || float.IsInfinity(hp))
            {
                lastBattleLeaderHp = null;
                return;
            }
            if (lastBattleLeaderHp.HasValue && hp < lastBattleLeaderHp.Value - 0.001f)
                AnimatePlayerHit();
            lastBattleLeaderHp = hp;
        }

        // The last value comes from ORK's live combatant, not an inferred
        // animation trigger. First observations, heals and repeated values
        // cannot manufacture a hit pose or modify the authoritative HP.
        private static bool HasRealOrkBeastDamage(float? previousHp, float currentHp) =>
            previousHp.HasValue && !float.IsNaN(currentHp) &&
            !float.IsInfinity(currentHp) && currentHp < previousHp.Value - 0.001f;

        private void ApplyBeastAnimation(bool advanceWalkAnimation)
        {
            if (beastVisualBinder == null || beastVisualRenderer == null)
                return;

            bool recoiling = battleMode && Time.unscaledTime < beastHitFlashUntil;
            RpgActorVisualState state = recoiling ? RpgActorVisualState.Hit
                : beastAnimationAlert ? RpgActorVisualState.AlertOrBrace
                : beastAnimationMoving ? RpgActorVisualState.Moving
                : RpgActorVisualState.Idle;
            float deltaTime = advanceWalkAnimation ? Time.unscaledDeltaTime : 0f;
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                deltaTime = 0f;
            Vector2Int facing = beastActor != null && beastActor.right.x < 0f
                ? Vector2Int.left : Vector2Int.right;
            beastVisualRenderer.transform.rotation = Quaternion.identity;
            beastVisualBinder.Sync(Vector2.zero, facing, state, deltaTime);
            beastVisualRenderer.color = recoiling
                ? new Color(1f, 0.93f, 0.69f) : beastBaseTint;
        }

        public void RefreshBattleBeastHp(float hp)
        {
            if (beastVisualRenderer == null)
                return;
            if (!battleMode || float.IsNaN(hp) || float.IsInfinity(hp))
            {
                lastBattleBeastHp = null;
                beastHitFlashUntil = float.NegativeInfinity;
                ApplyBeastAnimation(advanceWalkAnimation: false);
                return;
            }
            if (HasRealOrkBeastDamage(lastBattleBeastHp, hp))
                beastHitFlashUntil = Time.unscaledTime + 0.30f;
            lastBattleBeastHp = hp;
            // Runtime calls this HP observer separately from Refresh(). Do not
            // advance the walk clock twice in one frame.
            ApplyBeastAnimation(advanceWalkAnimation: false);
        }

        public void SetBattleReadout(string summary)
        {
            if (battleMode && battleReadout.text != summary)
                battleReadout.text = summary;
        }

        /// <summary>
        /// Show ORK's live roster as compact cards: one per rescuer down the
        /// top-left corner, the beast top-right. Name, HP bar and HP numbers,
        /// a brass border and TURN tag on the current chooser, a GUARD tag on
        /// a defending unit. Read-only; ORK owns every value.
        /// </summary>
        public void SetBattleSnapshots(OrkPartyBridge.BattleUnitSnapshot[] snapshots)
        {
            if (!battleMode || snapshots == null)
                return;
            while (battleCards.Count < snapshots.Length)
                battleCards.Add(CreateBattleCard(battleCards.Count));
            Font font = RpgUiLocalization.ResolveUiTextFont();
            int allies = 0;
            foreach (var snapshot in snapshots)
                if (!snapshot.IsEnemy)
                    allies++;
            int rows = Mathf.Max(allies, snapshots.Length - allies);
            Rect safeArea = Screen.safeArea;
            bool native = camera != null && camera.targetTexture == null &&
                camera.targetDisplay == 0 && battleCanvas.targetDisplay == 0 &&
                safeArea.xMin <= 0.5f && safeArea.xMax >= Screen.width - 0.5f;
            Vector2 cardLayout = native ? PortraitBattleCardLayout(Screen.width, Screen.height,
                Screen.height - camera.pixelRect.yMax, battleCanvas.scaleFactor, rows,
                Mathf.Max(64f, Screen.height - safeArea.yMax + 6f))
                : new Vector2(1f, 14f);
            int ally = 0;
            int foe = 0;
            for (int i = 0; i < battleCards.Count; i++)
            {
                BattleStatusCard card = battleCards[i];
                if (i >= snapshots.Length)
                {
                    card.Root.gameObject.SetActive(false);
                    continue;
                }
                OrkPartyBridge.BattleUnitSnapshot unit = snapshots[i];
                card.Root.gameObject.SetActive(true);
                bool enemy = unit.IsEnemy;
                card.Root.anchorMin = card.Root.anchorMax = card.Root.pivot =
                    new Vector2(enemy ? 1f : 0f, 1f);
                // Leave the wide composition unchanged. Only the roomy
                // native portrait stack gives each opponent a separate row.
                int row = enemy ? (cardLayout.x > 1f ? foe++ : 0) : ally++;
                card.Root.localScale = Vector3.one * cardLayout.x;
                card.Root.anchoredPosition = new Vector2(enemy ? -14f : 14f,
                    -cardLayout.y - row * (BattleCardHeight + 6f) * cardLayout.x);
                card.Name.font = card.Hp.font = card.Tag.font = font;
                ApplyBattleCardTextDensity(card.Name, cardLayout.x, 14, 17, new Vector2(BattleCardWidth - 80f, 18f), 24f);
                ApplyBattleCardTextDensity(card.Hp, cardLayout.x, 14, 17, new Vector2(56f, 18f), 24f);
                ApplyBattleCardTextDensity(card.Tag, cardLayout.x, 11, 13, new Vector2(56f, 14f), 18f);
                SetIfChanged(card.Name, unit.Name);
                SetIfChanged(card.Hp, unit.Hp + "/" + unit.MaxHp);
                string tag = unit.IsChoosing
                    ? RpgUiLocalization.Get("battle.turn").Trim('<', '>', ' ')
                    : unit.Defending ? RpgUiLocalization.Get("battle.defending").Trim('<', '>', '[', ']', ' ')
                    : string.Empty;
                SetIfChanged(card.Tag, tag);
                card.Border.effectColor = unit.IsChoosing
                    ? new Color(0.95f, 0.74f, 0.36f, 1f) : new Color(0.66f, 0.55f, 0.36f, 0.7f);
                card.Border.effectDistance = unit.IsChoosing ? new Vector2(2f, -2f) : new Vector2(1f, -1f);
                float fraction = unit.MaxHp > 0 ? Mathf.Clamp01((float)unit.Hp / unit.MaxHp) : 0f;
                card.Fill.sizeDelta = new Vector2(card.Track.sizeDelta.x * fraction, card.Track.sizeDelta.y);
            }
        }

        public static Vector2 PortraitBattleCardLayout(float widthPixels, float heightPixels,
            float upperBandPixels, float pixelsPerUiUnit, int rows, float minimumTopPixels = 64f)
        {
            var fallback = new Vector2(1f, 14f);
            if (!(widthPixels > 0f && heightPixels > 0f && pixelsPerUiUnit > 0f) ||
                widthPixels / heightPixels > 0.75f || rows <= 0 ||
                !(upperBandPixels > 0f && upperBandPixels < heightPixels))
                return fallback;

            // The world stays 16:9 at an integer scale; use the otherwise
            // empty band rather than changing the camera or obscuring actors.
            float maxWidth = (widthPixels / pixelsPerUiUnit - 42f) * 0.5f;
            float magnification = Mathf.Min(2.1f, maxWidth / BattleCardWidth);
            float stackHeight = (rows * BattleCardHeight + (rows - 1) * 6f) * magnification;
            // The active card can have a two-unit outline. Budget for it
            // both beside the upper overlay and above the world itself.
            float outline = 2f * magnification;
            float topInset = (upperBandPixels - 6f) / pixelsPerUiUnit - stackHeight - outline;
            return magnification > 1f && topInset >= 14f &&
                (topInset - outline) * pixelsPerUiUnit >= minimumTopPixels
                ? new Vector2(magnification, topInset)
                : fallback;
        }

        /// <summary>The live status cards (tests).</summary>
        public int ActiveBattleCardCount
        {
            get
            {
                int count = 0;
                foreach (BattleStatusCard card in battleCards)
                    if (card.Root.gameObject.activeSelf)
                        count++;
                return count;
            }
        }

        public static void ApplyBattleCardTextDensity(Text label, float magnification, int normalSize,
            int portraitSize, Vector2 normalRect, float portraitHeight)
        {
            bool nativeMagnification = magnification > 1f;
            // Legacy uGUI uses Canvas pixel density, not parent RectTransform scale,
            // for dynamic font generation. Use larger glyphs at canvas density rather
            // than stretching the smaller glyph mesh with the portrait card.
            float sampleScale = nativeMagnification ? magnification : 1f;
            Vector2 size = nativeMagnification
                ? new Vector2(normalRect.x, portraitHeight) * sampleScale : normalRect;
            int fontSize = nativeMagnification ? Mathf.RoundToInt(portraitSize * sampleScale) : normalSize;
            RectTransform rect = label.rectTransform;
            Vector3 scale = Vector3.one / sampleScale;
            if (rect.sizeDelta != size)
                rect.sizeDelta = size;
            if (rect.localScale != scale)
                rect.localScale = scale;
            if (label.fontSize != fontSize)
                label.fontSize = fontSize;
        }

        private static void SetIfChanged(Text label, string value)
        {
            if (label.text != value)
                label.text = value;
        }

        private BattleStatusCard CreateBattleCard(int index)
        {
            var rootObject = new GameObject("EchoWell ORK status card " + index,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            rootObject.transform.SetParent(battleCanvas.transform, false);
            var root = (RectTransform)rootObject.transform;
            root.sizeDelta = new Vector2(BattleCardWidth, BattleCardHeight);
            var panel = rootObject.GetComponent<Image>();
            panel.color = new Color(0.05f, 0.07f, 0.09f, 0.9f);
            panel.raycastTarget = false;
            var border = rootObject.GetComponent<Outline>();

            Text name = AddLabel(root, string.Empty, 14, Ink, new Vector2(-30f, 10f),
                new Vector2(BattleCardWidth - 80f, 18f));
            name.alignment = TextAnchor.MiddleLeft;
            Text hp = AddLabel(root, string.Empty, 14, Ink, new Vector2(BattleCardWidth * 0.5f - 34f, 10f),
                new Vector2(56f, 18f));
            hp.alignment = TextAnchor.MiddleRight;
            Text tag = AddLabel(root, string.Empty, 11, Gold, new Vector2(BattleCardWidth * 0.5f - 34f, -11f),
                new Vector2(56f, 14f));
            tag.alignment = TextAnchor.MiddleRight;

            var trackObject = new GameObject("track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            trackObject.transform.SetParent(root, false);
            var track = (RectTransform)trackObject.transform;
            track.sizeDelta = new Vector2(BattleCardWidth - 84f, 8f);
            track.anchoredPosition = new Vector2(-30f, -11f);
            var trackImage = trackObject.GetComponent<Image>();
            trackImage.color = new Color(0.16f, 0.18f, 0.21f);
            trackImage.raycastTarget = false;
            var fillObject = new GameObject("fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillObject.transform.SetParent(track, false);
            var fill = (RectTransform)fillObject.transform;
            fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = Vector2.zero;
            fill.sizeDelta = new Vector2(track.sizeDelta.x, 8f);
            var fillImage = fillObject.GetComponent<Image>();
            fillImage.raycastTarget = false;
            fillImage.color = new Color(0.38f, 0.75f, 0.54f);
            // Cards are created by the first snapshot, after the action HUD
            // was skinned. Do not leave the first render to a background scan.
            RpgLiveUiArtSkinOverhaul.SkinPanelImage(panel);
            rootObject.SetActive(false);
            return new BattleStatusCard
            {
                Root = root, Border = border, Name = name, Hp = hp, Tag = tag, Track = track, Fill = fill,
            };
        }

        private void ArrangeActionHud(float viewportAspect)
        {
            Rect viewport = ((RectTransform)actionCanvas.transform).rect;
            if (viewport.width <= 0f || viewport.height <= 0f)
                return;

            // Below landscape width, use two bottom rows instead of a tall
            // right-hand stack. This leaves the trial and its world-space hints
            // clear while keeping the action targets inside the visible viewport.
            // The Pixel Perfect Camera crops the world independently of this overlay.
            bool compact = Mathf.Min(viewportAspect, viewport.width / viewport.height) <= 1.25f ||
                viewport.height < 330f;
            float scale = actionCanvas.scaleFactor;
            bool narrowExplorationHint = compact && !battleMode &&
                viewport.width / viewport.height <= 0.60f && viewport.width >= 920f &&
                scale >= 0.30f && scale <= 0.50f;
            float lowerBar = compact ? PortraitLowerBar(viewport.size, scale) : 0f;
            float explorationRowHeight = 46f;
            if (compact && !battleMode && scale > 0f)
            {
                // A 46-unit action was about 15 pixels at 320x800. Use the
                // otherwise empty lower letterbox to grow the touch targets,
                // but only if the full stack still fits below the picture.
                float touchHeight = Mathf.Max(46f, 26f / scale);
                float extraStack = 3f * (touchHeight - 46f);
                if (lowerBar >= 394f + extraStack + 12f)
                    explorationRowHeight = touchHeight;
            }
            float tallerRow = explorationRowHeight - 46f;
            float extraExplorationStack = 3f * tallerRow;
            float battleRowGrowth = CompactBattleRowGrowth(compact && battleMode, scale, lowerBar);
            float stackTop = battleMode ? 266f + 4f * battleRowGrowth : 394f + extraExplorationStack;
            float lift = compact ? Mathf.Max(0f, lowerBar - stackTop - 12f) : 0f;
            if (layoutReady && compactHud == compact &&
                layoutNarrowExplorationHint == narrowExplorationHint &&
                Mathf.Approximately(layoutCanvasWidth, viewport.width) &&
                Mathf.Approximately(layoutHudLift, lift) &&
                Mathf.Approximately(layoutExplorationRowHeight, explorationRowHeight) &&
                Mathf.Approximately(layoutBattleRowGrowth, battleRowGrowth))
                return;
            layoutReady = true;
            compactHud = compact;
            RefreshBackCaption();
            layoutCanvasWidth = viewport.width;
            layoutHudLift = lift;
            layoutExplorationRowHeight = explorationRowHeight;
            layoutBattleRowGrowth = battleRowGrowth;
            layoutNarrowExplorationHint = narrowExplorationHint;
            float contentWidth = Mathf.Max(1f, viewport.width - 24f);
            var hintRect = (RectTransform)hint.transform.parent;
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(0.5f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f,
                lift + (battleMode ? (compact ? 200f + 4f * battleRowGrowth : 154f) :
                    (compact ? 244f + extraExplorationStack : 62f)));
            hintRect.sizeDelta = new Vector2(Mathf.Min(narrowExplorationHint ? 936f : 720f, contentWidth),
                narrowExplorationHint ? 72f : compact ? 66f : 52f);
            if (narrowExplorationHint)
            {
                // Keep three of the existing six units above and below the
                // non-raycast panel. The buttons and general controls do not move.
                hintRect.anchoredPosition += Vector2.down * 3f;
            }
            // Keep normal Text best-fit for long localized and rebound strings.
            hint.resizeTextMaxSize = narrowExplorationHint ? 25 : 18;
            hint.rectTransform.sizeDelta = new Vector2(
                Mathf.Max(1f, hintRect.sizeDelta.x - 20f), hintRect.sizeDelta.y - 8f);
            var responseRect = (RectTransform)surveyorStatus.transform.parent;
            responseRect.anchorMin = responseRect.anchorMax = new Vector2(0.5f, 0f);
            responseRect.pivot = new Vector2(0.5f, 0f);
            // The wide caption fits on one slim line just above the
            // context hint. A taller band covers the gate and beast readouts.
            responseRect.anchoredPosition = new Vector2(0f,
                lift + (compact ? 354f + extraExplorationStack : 116f));
            responseRect.sizeDelta = new Vector2(Mathf.Min(720f, contentWidth), compact ? 40f : 24f);
            surveyorStatus.rectTransform.sizeDelta = new Vector2(
                Mathf.Max(1f, responseRect.sizeDelta.x - 20f), compact ? 32f : 22f);
            // Reserve the bottom row for combat so the retreat button does
            // not cover the beast or its target cue in the right-hand room.
            if (battleMode)
            {
                int columns = compact ? 3 : 5;
                bool largerBattleTargets = battleRowGrowth > 0f;
                float width = Mathf.Clamp((contentWidth - (columns - 1) * 8f) / columns,
                    1f, BattleButtonWidthCap(compact ? 116f : 146f, 84f, scale, largerBattleTargets));
                var commands = new[] { attackButton, guardButton, openGateButton,
                    moveButton, backButton };
                for (int i = 0; i < commands.Length; i++)
                {
                    var rect = (RectTransform)commands[i].transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                    rect.pivot = new Vector2(0.5f, 0f);
                    rect.sizeDelta = new Vector2(width, 44f + battleRowGrowth);
                    rect.anchoredPosition = compact
                        ? new Vector2((i < 3 ? i - 1f : i - 3.5f) * (width + 8f),
                            lift + (i < 3 ? 12f : 60f + battleRowGrowth))
                        : new Vector2((i - 2f) * (width + 8f), 12f);
                    FitActionCaption(commands[i], width, 38f + battleRowGrowth,
                        battleRowGrowth > 0f ? Mathf.CeilToInt(10f / scale) : 15);
                }
                float selectWidth = Mathf.Clamp((contentWidth - 18f) / 4f, 1f,
                    BattleButtonWidthCap(compact ? 88f : 115f, 56f, scale, largerBattleTargets));
                float selectY = lift + (compact ? 112f + 2f * battleRowGrowth : 64f);
                for (int i = 0; i < moveDirectionButtons.Length; i++)
                {
                    var rect = (RectTransform)moveDirectionButtons[i].transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                    rect.pivot = new Vector2(0.5f, 0f);
                    rect.sizeDelta = new Vector2(selectWidth, 39f + battleRowGrowth);
                    rect.anchoredPosition = new Vector2(
                        (i - 1.5f) * (selectWidth + 6f), selectY);
                    FitActionCaption(moveDirectionButtons[i], selectWidth, 35f + battleRowGrowth,
                        battleRowGrowth > 0f ? Mathf.CeilToInt(10f / scale) : 15);
                }
                float confirmGap = compact ? 31f : 10f;
                float confirmWidth = Mathf.Clamp((contentWidth - confirmGap) / 2f,
                    1f, BattleButtonWidthCap(compact ? 151f : 172f, 100f, scale, largerBattleTargets));
                foreach (var button in new[] { confirmMoveButton, cancelMoveButton })
                {
                    var rect = (RectTransform)button.transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                    rect.pivot = new Vector2(0.5f, 0f);
                    rect.sizeDelta = new Vector2(confirmWidth, 38f + battleRowGrowth);
                    rect.anchoredPosition = new Vector2(
                        (button == confirmMoveButton ? -0.5f : 0.5f) * (confirmWidth + confirmGap),
                        selectY + 43f + battleRowGrowth);
                    FitActionCaption(button, confirmWidth, 34f + battleRowGrowth,
                        battleRowGrowth > 0f ? Mathf.CeilToInt(10f / scale) : 14);
                }
                var readout = battleReadout.rectTransform;
                readout.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    Mathf.Clamp(viewport.width - 40f, 1f, 460f));
                battleReadout.resizeTextForBestFit = viewport.width < 500f;
                battleReadout.resizeTextMinSize = 11;
                battleReadout.resizeTextMaxSize = 17;
                return;
            }

            var buttons = new[] { ringButton, wrapButton, retryButton, backButton,
                carryButton, gateButton };
            bool largerTouchTargets = tallerRow > 0f;
            float compactWidth = Mathf.Clamp((contentWidth - 20f) / 2f, 1f,
                largerTouchTargets ? Mathf.Max(190f, 106f / scale) : 190f);
            // Landscape: one command bar along the bottom edge, the same row
            // the battle commands use, so the whole map stays in view (the
            // old right-hand stack covered the east room and its wall).
            float barWidth = Mathf.Clamp((contentWidth - 5f * 8f) / 6f, 1f, 146f);
            var barOrder = new[] { ringButton, wrapButton, carryButton, gateButton, retryButton, backButton };
            for (int i = 0; i < buttons.Length; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                if (compact)
                {
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                    rect.pivot = new Vector2(0.5f, 0f);
                    int rowFromBottom = 2 - i / 2;
                    rect.anchoredPosition = new Vector2((i % 2 == 0 ? -0.5f : 0.5f) * (compactWidth + 20f),
                        lift + 22f + rowFromBottom * (explorationRowHeight + 12f));
                    rect.sizeDelta = new Vector2(compactWidth, explorationRowHeight);
                }
                else
                {
                    int slot = System.Array.IndexOf(barOrder, buttons[i]);
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                    rect.pivot = new Vector2(0.5f, 0f);
                    rect.anchoredPosition = new Vector2((slot - 2.5f) * (barWidth + 8f), 12f);
                    rect.sizeDelta = new Vector2(barWidth, 40f);
                }
                if (largerTouchTargets)
                    FitActionCaption(buttons[i], rect.sizeDelta.x, explorationRowHeight - 8f,
                        Mathf.CeilToInt(11f / scale), Mathf.CeilToInt(8f / scale));
                else
                    FitActionCaption(buttons[i], rect.sizeDelta.x, 38f, 15);
            }

            var statusRect = menuStatus.rectTransform;
            var controlsRect = explorationControls.rectTransform;
            if (compact)
            {
                statusRect.anchorMin = statusRect.anchorMax = new Vector2(0.5f, 0f);
                statusRect.pivot = new Vector2(0.5f, 0f);
                statusRect.anchoredPosition = new Vector2(0f, 202f + lift + extraExplorationStack);
                statusRect.sizeDelta = new Vector2(Mathf.Min(435f, contentWidth), 36f);
                menuStatus.alignment = TextAnchor.MiddleCenter;
                // Leave the bottom commands, focus status and context prompt
                // untouched; put general guidance just above the prompt.
                controlsRect.anchorMin = controlsRect.anchorMax = new Vector2(0.5f, 0f);
                controlsRect.pivot = new Vector2(0.5f, 0f);
                controlsRect.anchoredPosition = new Vector2(0f, 316f + lift + extraExplorationStack);
                controlsRect.sizeDelta = new Vector2(Mathf.Min(400f, contentWidth), 34f);
                explorationControls.alignment = TextAnchor.MiddleCenter;
            }
            else
            {
                statusRect.anchorMin = statusRect.anchorMax = new Vector2(0f, 1f);
                statusRect.pivot = new Vector2(0f, 1f);
                statusRect.anchoredPosition = new Vector2(18f, -14f);
                statusRect.sizeDelta = new Vector2(Mathf.Min(244f, contentWidth), 32f);
                menuStatus.alignment = TextAnchor.MiddleLeft;
                controlsRect.anchorMin = controlsRect.anchorMax = new Vector2(0f, 1f);
                controlsRect.pivot = new Vector2(0f, 1f);
                controlsRect.anchoredPosition = new Vector2(18f, -46f);
                controlsRect.sizeDelta = new Vector2(Mathf.Min(244f, contentWidth), 34f);
                explorationControls.alignment = TextAnchor.UpperLeft;
            }
        }

        private static float BattleButtonWidthCap(float baseWidth, float targetPixels, float scale,
            bool expand) => expand && scale > 0f ? Mathf.Max(baseWidth, targetPixels / scale) : baseWidth;

        internal static float CompactBattleRowGrowth(bool compactBattle, float scale, float lowerBar)
        {
            if (!compactBattle || scale <= 0f)
                return 0f;
            // The shortest battle targets used to be about 13 px at 320x800.
            // Enlarge the four stacked rows only when the lower letterbox has room.
            float needed = Mathf.Max(0f, 26f / scale - 38f);
            return lowerBar >= 266f + 4f * needed + 12f ? needed : 0f;
        }

        private static float PortraitLowerBar(Vector2 viewport, float pixelsPerUiUnit)
        {
            if (pixelsPerUiUnit <= 0f)
                return 0f;
            // The trial camera uses an integer-scaled, centered Windowbox.
            int pixelWidth = Mathf.RoundToInt(viewport.x * pixelsPerUiUnit);
            int pixelHeight = Mathf.RoundToInt(viewport.y * pixelsPerUiUnit);
            int zoom = Mathf.Max(1, Mathf.Min(pixelWidth / RpgCameraRig.ReferenceWidth,
                pixelHeight / RpgCameraRig.ReferenceHeight));
            return (pixelHeight - RpgCameraRig.ReferenceHeight * zoom)
                / (2f * pixelsPerUiUnit);
        }

        private void RefreshBackCaption()
        {
            if (backButton == null)
                return;

            string caption = RpgUiLocalization.Get(battleMode ? "action.retreat" : "action.back");
            backButton.GetComponentInChildren<Text>(true).text =
                FormatBattleRetreatCaption(caption, battleMode && compactHud);
        }

        internal static string FormatBattleRetreatCaption(string caption, bool compact)
        {
            // The narrow battle row has room for two readable lines. Keep
            // the shortcut together instead of leaving "/ B]" stranded.
            if (!compact || string.IsNullOrEmpty(caption) || caption[caption.Length - 1] != ']')
                return caption;

            int shortcut = caption.LastIndexOf('[');
            if (shortcut <= 0)
                return caption;

            string action = caption.Substring(0, shortcut).TrimEnd();
            return action.Length != 0 ? action + "\n" + caption.Substring(shortcut) : caption;
        }

        private static void FitActionCaption(
            UnityEngine.UI.Button button, float width, float height, int maxSize, int minSize = 10)
        {
            var label = button.GetComponentInChildren<UnityEngine.UI.Text>();
            label.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, width - 8f), height);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minSize;
            label.resizeTextMaxSize = maxSize;
        }

        private bool IsActionSelection(GameObject selected) =>
            selected == ringButton.gameObject || selected == wrapButton.gameObject ||
            selected == retryButton.gameObject || selected == backButton.gameObject ||
            selected == carryButton.gameObject || selected == gateButton.gameObject ||
            selected == languageButton.gameObject;

        private void EnsureActionSelection()
        {
            var selected = actionEventSystem.currentSelectedGameObject;
            var button = selected != null ? selected.GetComponent<Button>() : null;
            if (IsActionSelection(selected) && button != null && button.IsActive() && button.interactable)
                return;

            var target = ringButton.interactable ? ringButton :
                wrapButton.interactable ? wrapButton :
                carryButton.interactable ? carryButton :
                gateButton.interactable ? gateButton :
                retryButton.interactable ? retryButton : backButton;
            actionEventSystem.SetSelectedGameObject(target.gameObject);
        }

        private void Localize(Text label, string key)
        {
            localizedLabels.Add(label, key);
            label.text = RpgUiLocalization.Get(key);
        }

        private void RefreshLocalizedLabels()
        {
            var displayFont = RpgUiLocalization.ResolveUiTextFont();
            foreach (var kv in localizedLabels)
            {
                if (kv.Key == null)
                    continue;
                kv.Key.font = displayFont;
                kv.Key.text = RpgUiLocalization.Get(kv.Value);
            }
            RefreshBackCaption();
            if (battleReadout != null)
                battleReadout.font = displayFont;
            // Dynamic exploration state text is also localized. A Chinese
            // StringTable entry without the pinned CJK font is not readable.
            foreach (Text statusLabel in new[] { beastStatus, gateStatus, escapeStatus,
                surveyorStatus, hint })
                if (statusLabel != null)
                    statusLabel.font = displayFont;
            if (menuStatus != null)
            {
                menuStatus.font = displayFont;
                menuStatus.text = RpgUiLocalization.Get(actionMenuOpen ? "hud.focus_active" : "hud.focus");
            }
            explorationControls.font = displayFont;
            // Keep each localized control chord together when the guidance
            // column is narrow. The text table separates the two with padding.
            explorationControls.text = RpgUiLocalization.Get("hud.controls").Replace("    ", "\n");
            ringButtonLabel.font = displayFont;
            ringShortcutDirty = true;
            RefreshRingShortcut();
            if (wrapButtonLabel != null)
                wrapButtonLabel.font = displayFont;
            if (carryButtonLabel != null)
                carryButtonLabel.font = displayFont;
        }

        private void OnRingBindingChanged(object source, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged)
                ringShortcutDirty = true;
        }

        private void RefreshRingShortcut()
        {
            if (!ringShortcutDirty)
                return;

            string translated = RpgUiLocalization.Get("action.ring");
            int start = translated.LastIndexOf('[');
            ringKey = RpgInputAdapter.GameplayKeyboardInteractionLabel();
            ringPad = RpgInputAdapter.GameplayGamepadInteractionLabel();
            string binding = JoinRingBindings(ringKey, ringPad);
            string actionName = start >= 0 ? translated.Substring(0, start) : translated + " ";
            ringButtonLabel.text = string.IsNullOrEmpty(binding)
                ? actionName.TrimEnd() : actionName + "[" + binding + "]";
            ringShortcutDirty = false;
        }

        private static string JoinRingBindings(string keyboard, string pad) =>
            string.IsNullOrEmpty(keyboard) ? pad :
                string.IsNullOrEmpty(pad) ? keyboard : keyboard + " / " + pad;

        private string RingInteractionHint(bool wrapped)
        {
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            string raw = RpgUiLocalization.Get(wrapped ? "hint.bell_wrapped" : "hint.bell_ready");
            string pad = string.IsNullOrEmpty(ringPad) ? string.Empty :
                (chinese ? "手柄 " : "Pad ") + ringPad;
            string binding = JoinRingBindings(ringKey, pad);
            string hintText = raw.Replace(chinese ? "[E / 手柄 A] " : "[E / Pad A] ",
                string.IsNullOrEmpty(binding) ? string.Empty : "[" + binding + "] ");
            if (!layoutNarrowExplorationHint)
                return hintText;
            // Use the translators' existing action separator. Keep every
            // binding and action (the second line can still group Wrap/Lift).
            int split = hintText.IndexOf("   ", System.StringComparison.Ordinal);
            return split < 0 ? hintText : hintText.Substring(0, split) + "\n" + hintText.Substring(split + 3);
        }

        private static Button CreateActionButton(Transform parent, string name, string caption, int index, Action action)
        {
            var obj = new GameObject("EchoWell " + name + " button",
                typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-16f, -26f - index * 52f);
            rect.sizeDelta = new Vector2(198f, 44f);
            var image = obj.GetComponent<Image>();
            image.color = new Color(0.14f, 0.23f, 0.28f, 0.94f);
            var button = obj.GetComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.90f, 0.69f);
            colors.pressedColor = Gold;
            colors.disabledColor = new Color(0.50f, 0.55f, 0.57f, 0.50f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => action());
            AddLabel(rect, caption, 15, Ink, Vector2.zero, new Vector2(190f, 38f));
            return button;
        }

        public Vector2 SurveyorWorldPosition => surveyorFigure.position;
        public Vector2 CartEvidenceWorldPosition => cartEvidenceMarker.transform.position;
        public bool WaitingForEscortLeader => waitingForEscortLeader;
        public Vector2 FalseMarkerWorldPosition => falseTrailMarker.transform.position;

        public void ResetSurveyor()
        {
            surveyorFigure.localPosition = EchoWellTrial.SurveyorPosition;
            surveyorPixelRenderer.sprite = surveyorPixelSprite;
            surveyorPixelRenderer.flipX = false;
            // Retry can be invoked while the escort is visibly paused. Remove
            // the amber waiting cue immediately, not one LateUpdate later.
            surveyorPixelRenderer.color = Color.white;
            waitingForEscortLeader = false;
            escortLine.enabled = false;
            falseTrailMarker.enabled = true;
            safeTrailMarker.enabled = false;
            foreach (var trail in revealedClawTrail)
                trail.enabled = false;
        }

        // Escort recovery takes precedence over an available Retry prompt.
        // The actual NPC's arrival still controls reward settlement; this
        // selects existing localized guidance and never changes quest flags.
        // These are exploration-only search cues. A live ORK encounter is
        // turn-authoritative: it cannot also display the old Makinom search
        // target or the earlier bell countdown. This changes presentation
        // only; the patrol's state, timers and ORK turns are untouched.
        private void RefreshBeastSearchPresentation(bool ringing, bool searching,
            float searchRemainingFraction, Vector2 beastDestination)
        {
            bool showIntent = !battleMode && (ringing || searching);
            beastIntentMarker.enabled = showIntent;
            if (showIntent)
            {
                beastIntentMarker.transform.position =
                    new Vector3(beastDestination.x, beastDestination.y, 0f);
                Color intentColor = ringing ? Gold : Cloth;
                intentColor.a = ringing ? 0.84f : 0.62f;
                beastIntentMarker.color = intentColor;
            }
            bool showSearch = !battleMode && searching;
            searchTimerTrack.enabled = showSearch;
            searchTimerFill.enabled = showSearch;
            if (showSearch && beastContactRing != null)
            {
                float remaining = Mathf.Clamp01(searchRemainingFraction);
                Vector2 center = (Vector2)beastContactRing.transform.position +
                    new Vector2(0f, 0.92f);
                searchTimerTrack.transform.position = new Vector3(center.x, center.y, 0f);
                searchTimerFill.transform.position = new Vector3(
                    center.x - 0.56f * (1f - remaining), center.y, 0f);
                searchTimerFill.transform.localScale =
                    new Vector3(1.12f * remaining, 0.11f, 1f);
            }
        }

        public static string ReturnRouteHint(bool atSafePoint, bool surveyorEscorting)
        {
            return RpgUiLocalization.Get(surveyorEscorting
                ? "hint.escort_to_retreat"
                : atSafePoint ? "hint.reset_here" : "hint.return_to_reset");
        }

        // Presentation and movement must agree on which side of the gate
        // the survivor occupies, including translated or rotated trial roots.
        public enum EscortGateRegion { SafeSide, GatePassage, FarSide }

        public static EscortGateRegion EscortRegionAt(Transform root, Vector2 worldPosition)
        {
            float x = root.InverseTransformPoint(worldPosition).x;
            return x > 0.85f ? EscortGateRegion.FarSide
                : x > -0.65f ? EscortGateRegion.GatePassage : EscortGateRegion.SafeSide;
        }

        private static string UnescortedRescueHint(bool hasSurveyorClue, bool plankSecured)
        {
            return RpgUiLocalization.Get(plankSecured ? "hint.plank_braced"
                : hasSurveyorClue ? "hint.surveyor_marked" : "hint.gate_open");
        }

        public void Refresh(bool ringing, bool searching, bool returning, bool wrapped,
            bool atBell, bool atSafePoint, bool carrying, bool canPlaceBell,
            bool gateOpen, bool atGatePanel, bool canOpenGate, bool canEngageBeast,
            bool beastDefeated, bool atSurveyor,
            bool hasSurveyorClue, bool atUpperPlank, bool canSecurePlank,
            bool plankSecured, bool canEscortSurveyor, bool surveyorEscorting,
            bool rescueComplete, bool falseMarkerCleared, bool safeRouteMarked,
            bool atRopeEvidence, bool atCartEvidence, bool atClawEvidence, bool canInspectRope,
            bool canRecoverRope, bool canInspectCart, bool canInspectClaws, bool canTieEscortLine,
            bool canShareCartClue, bool ropeObserved, bool ropeRecovered, bool cartObserved,
            bool cartClueShared, bool cartKitReclaimed,
            bool clawsObserved, bool surveyorLineTied, bool beastBlocksEscape,
            bool beastContacted, bool lowerPlankBroken, bool encounterNeedsRetry,
            float searchRemainingFraction, Vector2 beastDestination)
        {
            // The existing beast actor rotates continuously toward its real
            // sound target. Keep its 16px sprite upright on the screen and
            // flip on actual horizontal facing instead of rotating pixels
            // at arbitrary angles. This changes no ORK status, AI or collider.
            // ORK owns combatant death and can destroy the beast actor when
            // its HP reaches minimum. The scene persists for the survivor's
            // physical escort; never read a destroyed presentation component.
            beastAnimationMoving = (ringing || searching) && !beastDefeated;
            beastAnimationAlert = !beastDefeated && (beastBlocksEscape || beastContacted);
            ApplyBeastAnimation(advanceWalkAnimation: true);

            RefreshBeastSearchPresentation(ringing, searching,
                searchRemainingFraction, beastDestination);
            ArrangeActionHud(camera.aspect);
            RefreshRingShortcut();
            // The west side is protected by the locked gate. Telegraph the
            // danger only after opening the inner room, and remove the ring
            // after the survivor reaches safety.
            if (beastContactRing != null)
                beastContactRing.enabled = gateOpen && !rescueComplete && !beastDefeated;
            escapeDangerMarker.enabled = beastBlocksEscape;
            // The locked gate has not exposed an escape route. Reporting
            // "ESCAPE LANE / CLEAR" at this point misrepresents the player's
            // options; reveal this threat/clearance readout only while the
            // physical gate is open and rescue is still underway.
            // Gate-open status, pursuit and the actual escape-lane hazard
            // remain derived from the existing Makinom/ORK state.
            escapeStatus.enabled = gateOpen && !rescueComplete;
            string escapeCaption = RpgUiLocalization.Get(
                beastBlocksEscape ? "status.escape_blocked" : "status.escape_clear");
            if (escapeStatus.text != escapeCaption)
                escapeStatus.text = escapeCaption;
            escapeStatus.color = beastBlocksEscape ? new Color(1f, 0.56f, 0.47f) : Cloth;
            falseTrailMarker.enabled = !falseMarkerCleared;
            safeTrailMarker.enabled = safeRouteMarked;
            ropeEvidenceMarker.enabled = !ropeRecovered;
            ropeEvidenceMarker.color = ropeObserved ? new Color(0.82f, 0.94f, 1f) : Color.white;
            cartEvidenceMarker.color = cartObserved ? new Color(0.89f, 1f, 0.82f) : Color.white;
            cartMapKitMarker.enabled = !cartKitReclaimed;
            clawEvidenceMarker.color = clawsObserved ? Gold : Color.white;
            foreach (var trail in revealedClawTrail)
                trail.enabled = clawsObserved;
            ringButton.interactable = atBell && !carrying;
            wrapButton.interactable = atBell && !carrying;
            retryButton.interactable = atSafePoint;
            backButton.interactable = true;
            carryButton.interactable = carrying ? canPlaceBell : atBell;
            gateButton.interactable = canEngageBeast || canInspectRope || canRecoverRope ||
                canInspectCart || canInspectClaws || canShareCartClue || canTieEscortLine ||
                canOpenGate || canSecurePlank || canEscortSurveyor || (atSurveyor && !hasSurveyorClue);
            // Timers and world interactions can invalidate a previously focused
            // action while the menu is open. Never leave keyboard/gamepad Submit
            // targeting a disabled button; return focus to an available action.
            if (actionMenuOpen)
                EnsureActionSelection();
            // The player's contextual G/RB choice follows the same authored
            // EN/zh StringTables as other EchoWell UGUI controls. Selecting
            // a translation cannot change the interaction's legal action.
            string interactKey = canEngageBeast ? "action.engage_beast"
                : canInspectRope ? "action.inspect_rope"
                : canRecoverRope ? "action.recover_cord"
                : canInspectCart ? "action.inspect_cart"
                : canShareCartClue ? "action.tell_cart"
                : canInspectClaws ? "action.inspect_claws"
                : canTieEscortLine ? "action.tie_guide_line"
                : canEscortSurveyor ? "action.lead_surveyor"
                : canSecurePlank ? "action.brace_plank"
                : atSurveyor && !hasSurveyorClue ? "action.ask_surveyor"
                : gateOpen && !gateButton.interactable ? "action.gate_already_open"
                : "action.open_gate_focus";
            string interactCaption = RpgUiLocalization.Get(interactKey);
            if (gateButtonLabel.text != interactCaption)
                gateButtonLabel.text = interactCaption;
            upperBoardMarker.color = plankSecured ? new Color(0.72f, 1f, 0.86f)
                : hasSurveyorClue ? new Color(0.81f, 0.90f, 1f) : new Color(0.78f, 0.82f, 0.85f);
            lowerBoardMarker.sprite = lowerPlankBroken
                ? lowerPlankBrokenPixelSprite : lowerPlankIntactPixelSprite;
            lowerBoardMarker.color = lowerPlankBroken
                ? new Color(1f, 0.67f, 0.58f) : Color.white;
            Vector2 npc = surveyorFigure.position;
            // All escort following, gate prompts and drawn guide lines must
            // sample the same authoritative physics position this frame.
            // The Transform may still describe the previous physics step.
            Vector2 guidePosition = escortLeaderBody != null
                ? escortLeaderBody.position : (Vector2)escortLeader.position;
            // The route is authored in trial-local space. Compare lane/gate
            // thresholds there and convert physical waypoints back to world
            // space so a translated/rotated scene cannot strand the survivor.
            EscortGateRegion npcRegion = EscortRegionAt(trialRoot, npc);
            float guideGateX = trialRoot.InverseTransformPoint(guidePosition).x;
            Vector2 routeTarget;
            if (!surveyorEscorting || rescueComplete)
                waitingForEscortLeader = false;
            if (rescueComplete)
                routeTarget = !falseMarkerCleared ? FalseMarkerWorldPosition
                    : cartObserved && cartClueShared && !cartKitReclaimed
                        ? CartEvidenceWorldPosition
                        : cartKitReclaimed && !safeRouteMarked
                            ? FalseMarkerWorldPosition
                            : (Vector2)retreatMarker.position;
            else if (surveyorEscorting)
            {
                // Cross the only real doorway instead of taking a straight
                // diagonal through the closed upper section of the grating.
                if (npcRegion == EscortGateRegion.FarSide)
                {
                    // Bracing and asking to follow are not enough on their own:
                    // the survivor waits on the proven plank until the player
                    // physically leads through the gate. No hidden countdown.
                    routeTarget = beastBlocksEscape ? npc
                        : guideGateX <= 0.85f
                            ? (Vector2)trialRoot.TransformPoint(new Vector2(0.85f, 0f))
                            : (Vector2)upperBoardMarker.transform.position;
                }
                else if (npcRegion == EscortGateRegion.GatePassage)
                    routeTarget = beastBlocksEscape ? npc
                        : (Vector2)trialRoot.TransformPoint(new Vector2(-0.65f, 0f));
                else
                {
                    // The surveyor will not catch up from arbitrarily far away.
                    // A small hysteresis prevents toggling on every frame at
                    // the boundary; players must return and genuinely escort.
                    float separation = Vector2.Distance(npc, guidePosition);
                    if (waitingForEscortLeader)
                        waitingForEscortLeader = separation >
                            (surveyorLineTied ? 3.0f : 2.0f);
                    else
                        waitingForEscortLeader = separation >
                            (surveyorLineTied ? 4.7f : 3.15f);
                    routeTarget = waitingForEscortLeader ? npc
                        : guidePosition + (Vector2)trialRoot.TransformVector(new Vector2(0.45f, 0f));
                }
            }
            else
                routeTarget = plankSecured ? (Vector2)upperBoardMarker.transform.position
                    : (Vector2)trialRoot.TransformPoint(EchoWellTrial.SurveyorPosition);
            Vector3 previousSurveyorPosition = surveyorFigure.position;
            surveyorFigure.position = Vector3.MoveTowards(previousSurveyorPosition,
                new Vector3(routeTarget.x, routeTarget.y, surveyorFigure.position.z),
                2.25f * Time.deltaTime);
            // Render only: use the *actual* escort displacement for both facing
            // and the pixel-step frame; no second NPC motor or route state.
            Vector3 surveyorStep = surveyorFigure.position - previousSurveyorPosition;
            float localStepX = trialRoot.InverseTransformVector(surveyorStep).x;
            if (Mathf.Abs(localStepX) > 0.001f)
                surveyorPixelRenderer.flipX = localStepX < 0f;
            bool surveyorMoving = surveyorStep.sqrMagnitude > 0.000001f;
            if (surveyorMoving)
                surveyorPixelRenderer.sprite = Mathf.FloorToInt(Time.time / 0.18f) % 2 == 0
                    ? surveyorWalkPixelSprite : surveyorWalkSecondPixelSprite;
            else
                surveyorPixelRenderer.sprite = plankSecured || rescueComplete
                    ? surveyorFreedPixelSprite : surveyorPixelSprite;
            // When the guide runs too far ahead, mark the actual waiting NPC
            // amber instead of relying on a distant text-only warning. This
            // is presentation of the existing escort hysteresis, not a second
            // escort timer, movement authority or quest-state transition.
            surveyorPixelRenderer.color = surveyorEscorting && waitingForEscortLeader
                ? new Color(1f, 0.73f, 0.42f) : Color.white;
            escortLine.enabled = surveyorLineTied && surveyorEscorting && !rescueComplete;
            if (escortLine.enabled)
            {
                escortLine.SetPosition(0, new Vector3(guidePosition.x,
                    guidePosition.y, escortLeader.position.z));
                escortLine.SetPosition(1, surveyorFigure.position);
            }
            string speech = falseMarkerCleared
                ? safeRouteMarked
                    ? RpgUiLocalization.Get("surveyor.route_posted")
                    : cartKitReclaimed
                        ? RpgUiLocalization.Get("surveyor.kit_reclaimed")
                        : cartObserved && cartClueShared
                            ? RpgUiLocalization.Get("surveyor.cart_mentioned")
                            : RpgUiLocalization.Get("surveyor.sign_removed")
                : rescueComplete
                    ? RpgUiLocalization.Get("surveyor.rescued")
                    : surveyorEscorting
                        ? beastBlocksEscape && npcRegion != EscortGateRegion.SafeSide
                            ? RpgUiLocalization.Get("surveyor.beast_gate")
                            : waitingForEscortLeader
                                ? RpgUiLocalization.Get("surveyor.wait_for_leader")
                                : guideGateX > 0.85f && npcRegion == EscortGateRegion.FarSide
                                    ? RpgUiLocalization.Get("surveyor.wait_at_plank")
                                    : RpgUiLocalization.Get("surveyor.following")
                : plankSecured
                    ? RpgUiLocalization.Get("surveyor.plank_braced")
                    : hasSurveyorClue
                        ? RpgUiLocalization.Get("surveyor.plank_clue")
                        : atSurveyor ? RpgUiLocalization.Get("surveyor.plank_unsafe") : "";
            if (lowerPlankBroken && !hasSurveyorClue && !surveyorEscorting && !rescueComplete)
                speech = RpgUiLocalization.Get("surveyor.plank_snapped");
            if (speech.Length == 0 && atCartEvidence && cartObserved)
                speech = RpgUiLocalization.Get("observed.cart");
            else if (speech.Length == 0 && atRopeEvidence && ropeObserved)
                speech = RpgUiLocalization.Get("observed.rope");
            else if (speech.Length == 0 && atClawEvidence && clawsObserved)
                speech = RpgUiLocalization.Get("observed.claws");
            if (surveyorStatus.text != speech)
                surveyorStatus.text = speech;
            GameObject responsePanel = surveyorStatus.transform.parent.gameObject;
            bool showResponse = !battleMode && speech.Length > 0;
            if (responsePanel.activeSelf != showResponse)
                responsePanel.SetActive(showResponse);
            gateBlocker.enabled = !gateOpen;
            gateMarker.sprite = Tile(gateOpen ? RpgTileKind.GateOpen : RpgTileKind.GateClosed);
            string gateCaption = RpgUiLocalization.Get(
                gateOpen ? "status.gate_open" : "status.gate_locked");
            if (gateStatus.text != gateCaption)
                gateStatus.text = gateCaption;
            gateStatus.color = gateOpen ? Cloth : Ink;
            string carryCaption = RpgUiLocalization.Get(carrying ? "action.drop" : "action.lift");
            if (carryButtonLabel.text != carryCaption)
                carryButtonLabel.text = carryCaption;
            if (actionMenuOpen)
                EnsureActionSelection();
            string wrapCaption = RpgUiLocalization.Get(wrapped ? "action.unwrap" : "action.wrap");
            if (wrapButtonLabel.text != wrapCaption)
                wrapButtonLabel.text = wrapCaption;
            bellMarker.sprite = wrapped ? art.EchoWellWrappedBell : art.EchoWellCopperBell;
            string status = RpgUiLocalization.Get(
                beastDefeated ? "status.beast_defeated"
                : ringing ? "status.beast_tracking" : searching ? "status.beast_searching"
                : returning ? "status.beast_returning" : "status.beast_listening");
            if (beastStatus.text != status)
            {
                beastStatus.text = status;
                beastStatus.color = ringing ? Gold : searching || returning ? Cloth : Ink;
            }

            string prompt;
            if (beastContacted && atSafePoint && !surveyorEscorting && !rescueComplete)
                prompt = RpgUiLocalization.Get("hint.beast_contact");
            else if (encounterNeedsRetry && (atSafePoint || atGatePanel))
                // The one-encounter ORK owner cannot restart on the same scene.
                // Explain the already-implemented safe-point Retry instead of
                // suggesting another disabled gate action or an unknown lure.
                prompt = RpgUiLocalization.Get(atSafePoint
                    ? "hint.reset_here" : "hint.return_to_reset");
            else if (falseMarkerCleared)
                prompt = safeRouteMarked
                    ? RpgUiLocalization.Get("hint.route_posted")
                    : cartKitReclaimed
                        ? RpgUiLocalization.Get("hint.kit_reclaimed")
                        : cartObserved && !cartClueShared
                            ? canShareCartClue
                                ? RpgUiLocalization.Get("hint.cart_tell_nearby")
                                : RpgUiLocalization.Get("hint.cart_tell_later")
                            : cartObserved
                                ? RpgUiLocalization.Get("hint.cart_fetching")
                                : RpgUiLocalization.Get("hint.sign_removed");
            else if (beastDefeated && !gateOpen)
                prompt = RpgUiLocalization.Get("hint.beast_defeated");
            else if (canEngageBeast)
                // UX-001: an unsolicited gate prompt must not solve the lure.
                // Inspecting the actual claw trail earns the precise side-stand
                // clue; combat remains a valid option without inspecting it.
                prompt = clawsObserved
                    ? RpgUiLocalization.Get("hint.direct_with_claw")
                    : RpgUiLocalization.Get("hint.direct_unknown");
            else if (rescueComplete)
                prompt = RpgUiLocalization.Get("hint.rescue_complete");
            else if (surveyorEscorting && beastBlocksEscape && npcRegion != EscortGateRegion.SafeSide)
                prompt = RpgUiLocalization.Get("hint.escape_blocked");
            else if (surveyorEscorting && waitingForEscortLeader)
                prompt = RpgUiLocalization.Get("hint.escort_paused");
            else if (surveyorEscorting && atSafePoint)
                // A guide already back at RETREAT must not be told to reset
                // while the survivor is still physically following.
                prompt = ReturnRouteHint(atSafePoint, surveyorEscorting);
            else if (surveyorEscorting && gateOpen && npcRegion == EscortGateRegion.FarSide &&
                     guideGateX > 0.85f)
                // The survivor waits on the braced plank until the guide
                // ACTUALLY crosses x <= 0.85. The guide can move outside
                // NearUpperPlank before crossing; keep the gate instruction
                // visible there instead of prematurely suggesting RETREAT.
                prompt = RpgUiLocalization.Get("hint.escort_gate_first");
            else if (surveyorEscorting && gateOpen && guideGateX <= 0.85f)
                // Keep the return objective through the entire west-side walk:
                // crossing with the surveyor must not fall back to the bell or an optional clue.
                prompt = ReturnRouteHint(atSafePoint, true);
            else if (carrying)
                prompt = RpgUiLocalization.Get(canPlaceBell
                    ? "hint.carry_at_stand" : "hint.carry_find_stand");
            else if (atRopeEvidence)
                prompt = RpgUiLocalization.Get(canRecoverRope
                    ? "hint.rope_recover"
                    : ropeRecovered ? "hint.rope_recovered" : "hint.rope_inspect");
            else if (atCartEvidence)
                prompt = RpgUiLocalization.Get(cartObserved
                    ? "hint.cart_observed" : "hint.cart_inspect");
            else if (atClawEvidence)
                prompt = RpgUiLocalization.Get(clawsObserved
                    ? "hint.claw_observed" : "hint.claw_inspect");
            else if (atUpperPlank)
                prompt = canTieEscortLine ? RpgUiLocalization.Get("hint.plank_tie")
                    : canEscortSurveyor ? RpgUiLocalization.Get("hint.plank_lead")
                    : surveyorEscorting ? RpgUiLocalization.Get("hint.escort_gate_first")
                    : plankSecured ? RpgUiLocalization.Get("hint.plank_braced")
                    : canSecurePlank ? RpgUiLocalization.Get("hint.plank_brace")
                    : RpgUiLocalization.Get("hint.plank_ask_first");
            else if (atSurveyor)
                prompt = hasSurveyorClue
                    ? RpgUiLocalization.Get("hint.surveyor_marked")
                    : RpgUiLocalization.Get("hint.surveyor_ask");
            else if (atGatePanel)
                prompt = surveyorEscorting ? RpgUiLocalization.Get("hint.gate_escort")
                    : gateOpen ? UnescortedRescueHint(hasSurveyorClue, plankSecured)
                    : canOpenGate ? RpgUiLocalization.Get("hint.gate_lure_open")
                    : clawsObserved
                        ? RpgUiLocalization.Get("hint.gate_claw_route")
                        : RpgUiLocalization.Get("hint.gate_search");
            else if (gateOpen && !surveyorEscorting)
                // Keep the current rescue objective while walking between interactions.
                prompt = UnescortedRescueHint(hasSurveyorClue, plankSecured);
            else if (atBell)
                prompt = RingInteractionHint(wrapped);
            else if (ringing || wrapped)
                prompt = ReturnRouteHint(atSafePoint, surveyorEscorting);
            else
                prompt = RpgUiLocalization.Get("hint.approach_bell");

            // Fit two real lines into the same narrow panel, without moving
            // the neighboring controls. All other prompts keep authored spacing.
            float spacing = layoutNarrowExplorationHint && atBell && prompt.IndexOf('\n') >= 0 ? 0.82f : 1f;
            if (!Mathf.Approximately(hint.lineSpacing, spacing))
                hint.lineSpacing = spacing;
            if (hint.text != prompt)
                hint.text = prompt;
            bellChime?.Step(Time.unscaledDeltaTime);
            float age = Time.unscaledTime - pulseStarted;
            pulse.enabled = ringing || age < (mutedPulse ? 0.33f : clearBell.length);
            if (!pulse.enabled)
                return;
            float progress = ringing ? Mathf.Repeat(age / clearBell.length, 1f) : Mathf.Clamp01(age / 0.33f);
            float radius = Mathf.Lerp(0.32f, mutedPulse ? 0.78f : 2.15f, progress);
            Color color = mutedPulse ? Cloth : Gold;
            color.a = 0.95f - progress * 0.68f;
            pulse.startColor = pulse.endColor = color;
            for (int i = 0; i < pulse.positionCount; i++)
            {
                float angle = i * (2f * Mathf.PI / pulse.positionCount);
                pulse.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius));
            }
        }

        public void PlayBell(bool muffled)
        {
            mutedPulse = muffled;
            pulseStarted = Time.unscaledTime;
            audio.Stop();
            audio.clip = muffled ? mutedBell : clearBell;
            audio.loop = !muffled;
            audio.Play();

            // The persistent pressure ring is the lure indicator. A separate,
            // brief pixel chime marks only the actual loud interaction.
            if (muffled)
            {
                bellChime?.Stop();
                return;
            }
            if (bellChime == null)
            {
                bellChime = new RpgBellResonanceRippleDirector(bellMarker.transform.parent, 7);
                Canvas chimeCanvas = bellChime.OverlayCanvas;
                chimeCanvas.renderMode = RenderMode.WorldSpace;
                chimeCanvas.worldCamera = camera;
                chimeCanvas.pixelPerfect = false;
                var chimeRect = (RectTransform)chimeCanvas.transform;
                chimeRect.sizeDelta = new Vector2(160f, 160f);
                chimeRect.localScale = Vector3.one * 0.025f;
                // An Overlay Canvas initializes at the screen centre. Once
                // world-space, discard that offset and anchor to the actual bell.
                chimeRect.localRotation = Quaternion.identity;
                chimeRect.localPosition = Vector3.zero;
            }
            bellChime.TriggerPulse(RpgBellResonancePreset.EchoWellBronzeChime,
                new Vector2(0.5f, 0.5f));
        }

        // Reuse M4's sole presentation Animator; only the sprite image changes.
        // The rendered leader is still a child of the authoritative ORK/2D actor.
        public void AnimatePlayerMotion(bool moving, float horizontalMotion)
        {
            bool showingBattleStep = Time.unscaledTime < leaderStepUntil;
            playerAnimation.UpdateMotion(moving || showingBattleStep);
            // This is renderer-only pixel facing. Preserve the last direction
            // while idle or moving vertically so the character does not flicker
            // between left and right; never flip the physics/ORK actor itself.
            if (moving && Mathf.Abs(horizontalMotion) > 0.01f)
                leaderVisualRenderer.flipX = horizontalMotion < 0f;
            RefreshLeaderSprite(showingBattleStep);
        }

        private void RefreshLeaderSprite(bool showingBattleStep = false)
        {
            string state = playerAnimation.CurrentState;
            if (state == "Hit")
                leaderVisualRenderer.sprite = leaderHitPixelSprite;
            else if (Time.unscaledTime < leaderGuardUntil)
                leaderVisualRenderer.sprite = leaderGuardPixelSprite;
            else if (showingBattleStep)
                leaderVisualRenderer.sprite = leaderWalkPixelSprite;
            else if (state == "Move")
                leaderVisualRenderer.sprite = Mathf.FloorToInt(Time.time / 0.18f) % 2 == 0
                    ? leaderWalkPixelSprite : leaderWalkSecondPixelSprite;
            else
                leaderVisualRenderer.sprite = state == "Action" ? leaderActionPixelSprite : leaderPixelSprite;
        }

        public void AnimatePlayerBattleStep(Vector2 direction)
        {
            // Called only after a successful ORK TryStep for the leader.
            // The physics body, turn budget and target are never touched here.
            leaderStepUntil = Time.unscaledTime + LeaderStepPoseSeconds;
            if (Mathf.Abs(direction.x) > 0.01f)
                leaderVisualRenderer.flipX = direction.x < 0f;
            playerAnimation.UpdateMotion(true);
            RefreshLeaderSprite(true);
        }

        public void AnimatePlayerAction()
        {
            leaderStepUntil = float.NegativeInfinity;
            leaderGuardUntil = float.NegativeInfinity;
            playerAnimation.PlayAction();
            RefreshLeaderSprite();
        }

        public void AnimatePlayerGuard()
        {
            leaderStepUntil = float.NegativeInfinity;
            // Called only after the live ORK Guard shortcut accepted the turn.
            // No second defense flag, combat timer or HP mutation is created.
            playerAnimation.PlayAction();
            leaderGuardUntil = Time.unscaledTime + LeaderGuardPoseSeconds;
            RefreshLeaderSprite();
        }

        public void AnimatePlayerHit()
        {
            leaderStepUntil = float.NegativeInfinity;
            leaderGuardUntil = float.NegativeInfinity;
            playerAnimation.PlayHit();
            RefreshLeaderSprite();
        }

        public void ResetPlayerAnimation()
        {
            leaderStepUntil = float.NegativeInfinity;
            leaderGuardUntil = float.NegativeInfinity;
            playerAnimation.ResetAnimation();
            leaderVisualRenderer.flipX = false;
            leaderVisualRenderer.sprite = leaderPixelSprite;
        }

        public void ResetPulse()
        {
            pulseStarted = float.NegativeInfinity;
            pulse.enabled = false;
            bellChime?.Stop();
            // Bell pickup, unwrapping and retry clear the authoritative
            // Makinom signal immediately. Its world-space beast target and
            // search countdown must vanish on the same player action, not
            // one LateUpdate after the SFX and pursuit have already stopped.
            beastIntentMarker.enabled = false;
            searchTimerTrack.enabled = false;
            searchTimerFill.enabled = false;
            audio.Stop();
            audio.loop = false;
            audio.clip = null;
        }

        public void Dispose()
        {
            RpgUiLocalization.Changed -= RefreshLocalizedLabels;
            InputSystem.onActionChange -= OnRingBindingChanged;
            // Return the EventSystem to its pre-trial state if ORK keeps it alive
            // across the scene transition.
            if (actionEventSystem != null)
            {
                actionEventSystem.sendNavigationEvents = previousNavigationEvents;
                if (IsActionSelection(actionEventSystem.currentSelectedGameObject))
                    actionEventSystem.SetSelectedGameObject(null);
            }
            beastVisualBinder?.Dispose();
            bellChime?.Dispose();
            DestroyAsset(square);
            DestroyAsset(ringMaterial);
            DestroyAsset(clearBell);
            DestroyAsset(mutedBell);
        }

        private static void DestroyAsset(Object asset)
        {
            if (asset == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(asset);
            else
                Object.DestroyImmediate(asset);
        }

        private static Text AddLabel(Transform parent, string content, int fontSize, Color color,
            Vector2 position, Vector2 size) => RpgUiLabels.AddLabel(parent, content, fontSize, color, position, size);

        private Sprite Tile(RpgTileKind tile) => art.EchoWellTiles[(int)tile];

        private void BuildStoneFloor(Transform root)
        {
            // Render the same gameplay bounds in whole, point-filtered tiles.
            // The authored walls and mechanism colliders still own movement.
            for (int y = 0; y < 7; y++)
            {
                for (int x = 0; x < 14; x++)
                {
                    int pattern = (x * 13 + y * 7) % 17;
                    RpgTileKind tile = pattern == 3 ? RpgTileKind.FloorCracked
                        : pattern == 8 ? RpgTileKind.FloorPuddle
                        : pattern == 13 ? RpgTileKind.FloorMoss : RpgTileKind.FloorPlain;
                    // Keep the rendered, authored puddle discoverable without
                    // widening the effect to dry floor or gameplay colliders.
                    string floorName = tile == RpgTileKind.FloorPuddle
                        ? "EchoWell floor puddle " : "EchoWell stone floor ";
                    ArtSprite(root, floorName + x + "," + y,
                        new Vector2(x - 6.5f, y - 3f), Tile(tile), -4);
                }
            }
        }

        private static SpriteRenderer ArtSprite(Transform parent, string name,
            Vector2 position, Sprite sprite, int order)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private SpriteRenderer Plate(Transform parent, string name, Vector2 position, Vector2 size, Color color, int order)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = square;
            renderer.sortingOrder = order;
            renderer.color = color;
            return renderer;
        }

        private static AudioClip BellClip(string name, float frequency, float duration, float volume)
        {
            const int rate = 22050;
            var samples = new float[Mathf.RoundToInt(rate * duration)];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / rate;
                float phase = time * frequency * Mathf.PI * 2f;
                samples[i] = (Mathf.Sin(phase) + 0.38f * Mathf.Sin(phase * 2.73f))
                    * Mathf.Min(time * 1600f, 1f) * Mathf.Exp(-5f * time / duration) * volume;
            }
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
