using System;
using System.Collections;
using System.Collections.Generic;
using GamingIsLove.ORKFramework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Runs the solo S00 bridgehead tutorial: three real ORK spearmen whose
    /// scripted intents come from <see cref="S00BridgeheadTutorial"/>, the
    /// hero's Attack / Shield / Steady commands, and the bridge sprites.
    /// </summary>
    public sealed class WhitewaterDefenseEncounter : MonoBehaviour, IRpgBattleTurnSource, IOrkPartyRosterProvider
    {
        private static readonly Color Ink = new Color(0.96f, 0.97f, 0.94f);
        private static readonly Color Brass = new Color(1f, 0.83f, 0.53f);
        private static readonly Color Muted = new Color(0.66f, 0.69f, 0.68f);
        private static readonly Color Threat = new Color(1f, 0.63f, 0.48f);
        private static readonly Color CardBorder = new Color(0.66f, 0.55f, 0.36f, 0.98f);
        private static readonly Color TargetBorder = new Color(1f, 0.86f, 0.45f, 1f);
        // The spearman acting right now: a bright frame on his card and plate.
        private static readonly Color ActingBorder = new Color(1f, 0.96f, 0.84f, 1f);
        private const float ActingSeconds = 0.6f;

        // All authored player-visible bridgehead copy lives here. Internal
        // ORK diagnostics stay in logs, never in HUD dialogue or titles.
        private const string PlayerCopyTitleEnglish = "WHITEWATER BRIDGEHEAD";
        private const string PlayerCopyTitleChinese = "白水渡桥头";
        private const string PlayerCopyPreparingEnglish = "Shen Li takes the cable. Hold the crossing.";
        private const string PlayerCopyPreparingChinese = "沈砾握住缆索。守住渡口。";
        private const string PlayerCopyUnavailableEnglish = "The defence could not begin. Return to the harbor entrance.";
        private const string PlayerCopyUnavailableChinese = "守桥行动未能开始。请返回港口入口。";
        private const string PlayerCopyStartFailureEnglish = "The defence could not start. Regroup and try again.";
        private const string PlayerCopyStartFailureChinese = "守桥行动未能开始。重新整队，再试一次。";
        private const string PlayerCopyFirstTurnEnglish = "Hold the crossing. The spearmen lower their pikes.";
        private const string PlayerCopyFirstTurnChinese = "守住渡口。持矛的人压低矛尖。";
        private const string PlayerCopyInactiveEnglish = "The defence did not begin. Regroup and try again.";
        private const string PlayerCopyInactiveChinese = "桥头防守尚未开始。重新整队，再试一次。";
        private const string PlayerCopyDefeatEnglish = "The spearmen still hold the span. Regroup and try again.";
        private const string PlayerCopyDefeatChinese = "持矛的人仍占着桥面。重新整队，再试一次。";
        /// <summary>Shown under the victory line: the move learned on the bridge (FUN-001).</summary>
        public const string LearnedCoverKey = "s00.tutorial.learned.cover";
        private const string PlayerCopyVictoryEnglish = "The bridgehead is held. Shen Li is still by the strained cable.";
        private const string PlayerCopyVictoryChinese = "桥头守住了。沈砾还守在绷紧的缆索旁。";

        private const int EnemyCount = S00TutorialState.EnemyCount;

        private OrkPartyBridge party;
        private Canvas hud;
        private Text heading;
        private Text readout;
        private Text shout;
        private S00TutorialEnemyResolution? latestEnemyAction;
        private string readoutEnglish;
        private string readoutChinese;
        private Button attackButton;
        // The Shield command (the historic guard slot of this HUD).
        private Button guardButton;
        private Button steadyButton;
        private Button retryButton;
        private Button continueButton;
        private Button retreatButton;
        private Coroutine encounterRoutine;
        private Action<bool> onCompleted;
        private Action restoreEnemyPrefabRule;
        private bool active;
        // The EnsureEnemyRoster iterators this encounter is driving (outer
        // first); null when no spawn runs. See DriveRosterSpawn.
        private Stack<IEnumerator> rosterSpawn;
        // Only a displayed retry may start another ORK encounter. Consumed
        // synchronously to reject duplicate gamepad Submit/cached callbacks.
        private bool retryArmed;
        // An accepted combat Submit cannot become a second HUD action when focus changes.
        private bool commandSubmitFence;
        private int commandSubmitFrame;
        private ButtonControl commandSubmitControl;
        private bool victoryArmed;
        private bool victoryPresented;
        private int victoryShownFrame;
        private Button commandFocusAfterExchange;
        // False while a retry or victory offer replaces the command list.
        private bool commandsShown = true;
        private float layoutAspect = -1f;
        private Vector2 commandTop;
        private bool openingCommandsExpanded;

        private sealed class StatusCard
        {
            public GameObject Root;
            public Image Panel;
            public Outline Border;
            public Text Label;
            public Text Intent;
            public RectTransform Track;
            public RectTransform Fill;
            public RectTransform Lag;
            public Image Portrait;
            public Vector2 Home;
            public float Width;
            public float ShakeUntil = float.NegativeInfinity;
            public float LagFraction = 1f;
            // The HP fraction the fill shows; widths follow the track on reflow.
            public float FillFraction = 1f;
        }

        // A hit number rises from the struck side's card and fades.
        private sealed class DamagePopup
        {
            public Text Label;
            public StatusCard SourceCard;
            public bool IsHero;
            public bool IsBraced;
            public int Damage;
            public float BornAt;
        }

        private const int CardTextSize = 14;
        private const float EnemyCardTextLeft = 30f;
        // A struck spearman's number rises in a gutter at the card's lower
        // right, beside the HP bar: the intent line and the bar end before
        // it, so the cue never covers the name, the intent, the bar or the
        // portrait. The name line keeps the full width above it.
        private const float EnemyPopupWidth = 26f;
        private const float EnemyPopupHeight = 20f;
        private const float EnemyCardRightPad = 4f;
        private const float EnemyPopupGap = 4f;
        private const float EnemyPopupGutter = EnemyCardRightPad + EnemyPopupWidth + EnemyPopupGap;
        // The number's centre rises from just above the card's lower edge
        // to just under the name line (card-local, 50 px card).
        private const float EnemyPopupLowY = -11f;
        private const float EnemyPopupRise = 5f;
        private const int EnemyPopupTextSize = 20;
        private const float PopupSeconds = 0.9f;
        private const float ShakeSeconds = 0.28f;
        private readonly List<DamagePopup> popups = new List<DamagePopup>();
        private Text commandHint;
        private S00CommandForecast forecast;
        private RpgPixelArtManifest art;

        private StatusCard heroCard;
        private readonly StatusCard[] enemyCards = new StatusCard[EnemyCount];
        private RectTransform objectivePanel;
        private RectTransform commandPanel;
        // Opaque bands at the top and bottom edges: the title and spearman
        // cards sit on the top band, the hero card and commands on the bottom
        // one, and the world camera keeps the whole bridge deck between them.
        private RectTransform topBand;
        private RectTransform bottomBand;
        private List<Combatant> originalBattleMembers;
        private (int Current, int Maximum) originalHeroHealth;
        private (int Current, int Maximum) originalEnemyHealth;
        private S00BridgeheadTutorialTuning tuning;
        private S00BridgeheadTutorial tutorial;
        // Presentation only: existing combat effects on resolved tutorial moments.
        private S00TutorialBattleEffects battleEffects;
        private int attackTarget;
        private WhitewaterPrelude stage;
        private float commandReadyAt;
        private float guardStartedAt = float.NegativeInfinity;
        private float heroAttackAt = float.NegativeInfinity;
        private int heroStrikeTarget;
        private readonly float[] enemyAttackAt = new float[EnemyCount];
        // When each spearman last acted (any intent), for the "who is acting" frame.
        private readonly float[] enemyActedAt = new float[EnemyCount];
        // Overhead intent plates and NEW tags live on the HUD, read the cards'
        // copy and own no battle state.
        private WhitewaterDefenseIntentMarkers intentMarkers;
        private S00CommandNewBadge shieldNewBadge;
        private S00CommandNewBadge steadyNewBadge;
        // True while the HUD uses the portrait layout (hero card under the spearman row).
        private bool portraitLayout;
        private readonly S00TutorialFigureAnchor?[] markerAnchors = new S00TutorialFigureAnchor?[EnemyCount];
        private readonly string[] markerTexts = new string[EnemyCount];
        private readonly S00IntentMarkerStyle[] markerStyles = new S00IntentMarkerStyle[EnemyCount];
        private readonly bool[] markerActing = new bool[EnemyCount];
        // HUD scale for tall portrait screens (1 on landscape): every panel
        // is laid out in design units and drawn this many canvas units big.
        private float uiScale = 1f;
        private int previousHeroHp;
        private readonly int[] previousEnemyHp = new int[EnemyCount];
        private float heroHitAt = float.NegativeInfinity;
        private readonly float[] enemyHitAt = new float[EnemyCount];
        // Reused per frame for the bridge sprites.
        private readonly float[] enemyReach = new float[EnemyCount];
        private readonly bool[] enemyHitNow = new bool[EnemyCount];
        private readonly bool[] enemyDown = new bool[EnemyCount];
        private const float ExchangeSeconds = 0.34f;

        OrkPartyRoster IOrkPartyRosterProvider.CreateRoster(RpgPartyMovementConfig movement) =>
            S00TutorialRoster.Create(movement);

        bool IRpgBattleTurnSource.PresentsResolvedActions => false;
        IRpgBattleTurnSignals IRpgBattleTurnSource.Signals => tutorial;
        RpgBattleTurn IRpgBattleTurnSource.ReadTurn(int lastEnemySlot) =>
            RpgBattleTurn.FromParty(party, lastEnemySlot);

        public bool IsActive => active;
        public string LastStopReason { get; private set; }
        public bool IsReady => party != null && party.IsReady;
        public bool BattleInProgress => party != null && party.BattleInProgress;
        /// <summary>
        /// Same predicate presentation directors used to scan for: enabled,
        /// latched active and the sibling ORK party bridge's battle running.
        /// Reads the sibling bridge lazily so it matches GetComponent even
        /// before Awake has cached <see cref="party"/>.
        /// </summary>
        bool IRpgBattleActivitySource.IsBattleInProgress
        {
            get
            {
                if (this == null || !isActiveAndEnabled || !IsActive)
                    return false;
                OrkPartyBridge bridge = party != null ? party : GetComponent<OrkPartyBridge>();
                return bridge != null && bridge.BattleInProgress;
            }
        }
        /// <summary>The live tutorial director while an attempt runs; null otherwise.</summary>
        public S00BridgeheadTutorial Tutorial => tutorial;
        /// <summary>The enemy index the Attack command targets.</summary>
        public int AttackTarget => attackTarget;
        public bool CanAttack => CanAct(S00TutorialAction.Attack(attackTarget));
        public bool CanShield => CanAct(S00TutorialAction.Shield);
        public bool CanSteady => CanAct(S00TutorialAction.Steady);
        public bool CanAttackTarget(int enemyIndex) =>
            enemyIndex >= 0 && enemyIndex < EnemyCount && CanAct(S00TutorialAction.Attack(enemyIndex));
        public int ChoosingRescuerIndex => party != null ? party.ChoosingRescuerIndex : -1;
        public string InitializationError => party != null ? party.InitializationError : "ORK party is missing.";

        internal static bool OwnsBattlePresentation(OrkPartyBridge bridge) =>
            bridge.TryGetComponent(out WhitewaterDefenseEncounter encounter) && encounter.IsActive;

        private void Awake()
        {
            party = GetComponent<OrkPartyBridge>();
        }

        private void OnEnable()
        {
            RpgUiLocalization.Changed += RefreshLocalizedPresentation;
            RpgBattleActivity.Register(this);
        }

        private void OnDisable()
        {
            RpgUiLocalization.Changed -= RefreshLocalizedPresentation;
            RpgBattleActivity.Unregister(this);
            // A scene handoff can deactivate the Bootstrap root while the
            // ORK first-turn wait or chooser coroutine is still running.
            // Unity stops coroutines on deactivation but leaves our active
            // latch set, otherwise preventing a fresh bridgehead attempt.
            // Teardown must never report an unearned S00 victory callback.
            if (active)
                StopWithReason("owner disabled");
        }

        public bool Begin(Action<bool> completed, WhitewaterPrelude bridgeStage = null)
        {
            if (active)
                return false;

            if (party == null)
                party = GetComponent<OrkPartyBridge>();
            if (party == null)
            {
                Debug.LogError("S00 bridge defence requires an OrkPartyBridge on the Bootstrap entrance.");
                return false;
            }

            try
            {
                tuning = S00BridgeheadTutorialTuning.Load();
                tutorial = new S00BridgeheadTutorial(new S00BridgeheadTutorialRules(tuning));
            }
            catch (Exception error)
            {
                Debug.LogError("S00 bridgehead tutorial tuning is unavailable: " + error.Message);
                tutorial = null;
                return false;
            }

            onCompleted = completed;
            stage = bridgeStage;
            active = true;
            LastStopReason = null;
            retryArmed = false;
            commandsShown = true;
            attackTarget = 0;
            RpgInputAdapter.SetUiContext();
            BuildHud();
            if (!party.enabled)
                party.enabled = true;
            encounterRoutine = StartCoroutine(StartEncounter(false));
            return true;
        }

        // ORK may fail initialization before the normal deadline (e.g. a
        // missing saved asset). Once it reports an error, waiting 35 seconds
        // only traps the player on an unusable combat screen. No local ORK
        // readiness or victory is manufactured by this UI decision.
        private static bool ShouldWaitForPartyInitialization(
            bool encounterActive, bool partyReady, string error,
            float now, float deadline) =>
            encounterActive && !partyReady && string.IsNullOrEmpty(error) &&
            now < deadline;

        // resumeTurnStart: a retry restarts ORK from the tutorial's
        // turn-start snapshot instead of the first turn.
        private IEnumerator StartEncounter(bool resumeTurnStart)
        {
            SetReadout(PlayerCopyPreparingEnglish, PlayerCopyPreparingChinese);
            float readyDeadline = Time.realtimeSinceStartup + 35f;
            while (ShouldWaitForPartyInitialization(active, party.IsReady,
                       party.InitializationError, Time.realtimeSinceStartup,
                       readyDeadline))
                yield return null;

            if (!active)
                yield break;

            if (!party.IsReady)
            {
                // The full framework diagnostic belongs in the developer log,
                // not on the player's story screen (including its localization).
                if (!string.IsNullOrEmpty(party.InitializationError))
                    Debug.LogError("S00 bridge defence initialization failed: " +
                        party.InitializationError);
                ShowRetry(PlayerCopyUnavailableEnglish,
                    PlayerCopyUnavailableChinese, false);
                yield break;
            }

            if (party.BattleStarted)
                party.ResetEncounter();

            // ORK may still be closing a finished battle (its end schematic);
            // a new one can only start once ORK has left battle control.
            float settleDeadline = Time.realtimeSinceStartup + 6f;
            while (active && ORK.Control.InBattle && Time.realtimeSinceStartup < settleDeadline)
                yield return null;
            if (!active)
                yield break;

            if (party.Enemies.Count < EnemyCount)
            {
                float leaseDeadline = Time.realtimeSinceStartup + 10f;
                while (active && party.RosterChanging && Time.realtimeSinceStartup < leaseDeadline)
                    yield return null;
                if (!active)
                    yield break;
                yield return DriveRosterSpawn(party.EnsureEnemyRoster(EnemyCount));
                if (!active)
                    yield break;
            }
            if (party.Enemies.Count < EnemyCount)
            {
                Debug.LogError("S00 bridgehead tutorial needs three ORK spearmen; the roster has " +
                    party.Enemies.Count + ".");
                ShowRetry(PlayerCopyStartFailureEnglish, PlayerCopyStartFailureChinese, true);
                yield break;
            }

            S00TutorialState start = resumeTurnStart && tutorial.IsPrepared
                ? tutorial.State : tutorial.Rules.Initial;
            PrepareSoloBattle(start);
            KeepEnemySceneObjectForDuel();
            if (!party.TryStartDirectEncounter(tutorial.LiveEnemies()))
            {
                RestoreEnemyPrefabRule();
                ShowRetry(PlayerCopyStartFailureEnglish,
                    PlayerCopyStartFailureChinese, true);
                yield break;
            }

            SetReadout(PlayerCopyFirstTurnEnglish,
                PlayerCopyFirstTurnChinese);
            float battleDeadline = Time.realtimeSinceStartup + 12f;
            while (active && !party.BattleInProgress &&
                   !party.EncounterStartFailed && !party.EncounterWon &&
                   !party.EncounterFailed &&
                   Time.realtimeSinceStartup < battleDeadline)
                yield return null;

            if (!active)
                yield break;

            if (party.EncounterWon)
            {
                ShowVictory();
                yield break;
            }

            if (!party.BattleInProgress)
            {
                ShowRetry(PlayerCopyInactiveEnglish,
                    PlayerCopyInactiveChinese, true);
                yield break;
            }

            while (active)
            {
                PresentExchange();
                if (party.EncounterWon)
                {
                    // The native ORK result owns the offer, not the timing of the final pose.
                    ShowVictory();
                    float finishAt = Time.realtimeSinceStartup + ExchangeSeconds;
                    while (active && Time.realtimeSinceStartup < finishAt)
                    {
                        PresentExchange();
                        yield return null;
                    }
                    if (active)
                        PresentExchange();
                    yield break;
                }

                if (party.EncounterFailed || party.EncounterStartFailed)
                {
                    tutorial.Conclude();
                    HideCommands();
                    SetReadout(PlayerCopyDefeatEnglish, PlayerCopyDefeatChinese);
                    // Let the hero's fall play and ORK finish its battle end
                    // before a retry can start a new ORK battle.
                    float fallUntil = Time.realtimeSinceStartup + Mathf.Max(ExchangeSeconds, 0.5f);
                    float closeDeadline = Time.realtimeSinceStartup + 6f;
                    while (active && (Time.realtimeSinceStartup < fallUntil ||
                           (ORK.Control.InBattle && Time.realtimeSinceStartup < closeDeadline)))
                    {
                        PresentExchange();
                        yield return null;
                    }
                    if (!active)
                        yield break;
                    ShowRetry(PlayerCopyDefeatEnglish,
                        PlayerCopyDefeatChinese, true);
                    yield break;
                }

                RefreshReadout();
                yield return null;
            }
        }

        // Runs the roster iterators by hand inside this encounter's own
        // coroutine instead of handing them to Unity as nested coroutines:
        // stopping this coroutine then really stops the spawn, and Stop can
        // dispose the suspended iterators so their finally blocks run.
        private IEnumerator DriveRosterSpawn(IEnumerator spawn)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(spawn);
            rosterSpawn = stack;
            try
            {
                while (active && stack.Count > 0)
                {
                    IEnumerator top = stack.Peek();
                    if (!top.MoveNext())
                    {
                        stack.Pop();
                        continue;
                    }
                    if (top.Current is IEnumerator nested)
                    {
                        stack.Push(nested);
                        continue;
                    }
                    yield return top.Current;
                }
            }
            finally
            {
                if (rosterSpawn == stack && stack.Count == 0)
                    rosterSpawn = null;
            }
        }

        // A Stop, Leave or disable during the spawn: end it now, not when the
        // roster lease (about 32 s) runs out, so the half-spawned spearmen
        // can be released and a new attempt can start at once.
        private void AbandonRosterSpawn()
        {
            Stack<IEnumerator> stack = rosterSpawn;
            rosterSpawn = null;
            if (stack == null)
                return;
            // Innermost first; disposing a suspended iterator runs its finally
            // blocks (EnsureEnemyRoster's clears the roster guard).
            while (stack.Count > 0)
            {
                IEnumerator iterator = stack.Pop();
                try
                {
                    (iterator as IDisposable)?.Dispose();
                }
                catch (Exception error)
                {
                    Debug.LogWarning("S00 bridgehead could not close the ORK roster spawn: " + error.Message);
                }
            }
            // This encounter was the only driver of that spawn.
            party?.AbandonRosterChange();
        }

        private void KeepEnemySceneObjectForDuel()
        {
            // ORK may destroy the prefab root of a registered scene combatant.
            // In Bootstrap that root also owns the bridge and its confirmation HUD.
            // Retain the object, not the fighter: HP, removal and victory remain ORK's.
            // The death settings are shared by every spearman of this roster.
            if (restoreEnemyPrefabRule != null)
                return;
            var death = party.Beast.Setting.Death;
            if (death.deathKeepPrefab)
                return;
            death.deathKeepPrefab = true;
            restoreEnemyPrefabRule = () => death.deathKeepPrefab = false;
        }

        private void RestoreEnemyPrefabRule()
        {
            Action restore = restoreEnemyPrefabRule;
            restoreEnemyPrefabRule = null;
            restore?.Invoke();
        }

        private void PrepareSoloBattle(in S00TutorialState start)
        {
            Combatant hero = party.Members[0];
            if (originalBattleMembers == null)
            {
                originalBattleMembers = new List<Combatant>(party.PlayerGroup.GetBattle());
                party.ApplyBattleFormation();
                originalHeroHealth = ReadHealth(hero);
                originalEnemyHealth = ReadHealth(party.Beast);
            }
            if (!tutorial.IsAttached)
            {
                tutorial.Attach(hero, party.Enemies);
                tutorial.HeroActed += OnTutorialHeroActed;
                tutorial.EnemyActed += OnTutorialEnemyActed;
                tutorial.TurnStarted += OnTutorialTurnStarted;
                battleEffects?.Detach();
                battleEffects = S00TutorialBattleEffects.ForStage(stage);
                battleEffects.Attach(tutorial);
            }

            // HP, alive state and the spearmen's ORK variables of this turn start.
            tutorial.Prepare(start);
            RpgCombatFeedbackVignetteDirector.Instance?.CancelAll();
            previousHeroHp = Hp(hero);
            for (int i = 0; i < EnemyCount; i++)
            {
                previousEnemyHp[i] = Hp(tutorial.Enemy(i));
                enemyAttackAt[i] = enemyHitAt[i] = enemyActedAt[i] = float.NegativeInfinity;
                enemyReach[i] = 0f;
                enemyHitNow[i] = false;
                enemyDown[i] = !start.IsEnemyAlive(i);
            }
            latestEnemyAction = null;
            commandReadyAt = 0f;
            commandFocusAfterExchange = attackButton;
            heroAttackAt = guardStartedAt = float.NegativeInfinity;
            heroHitAt = float.NegativeInfinity;
            EnsureAttackTarget();
            stage?.PresentDefenseExchange(0f, false, false, false, enemyReach, enemyHitNow, enemyDown);
        }

        private static (int Current, int Maximum) ReadHealth(Combatant actor)
        {
            StatusValue health = actor.Status[OrkPartyBridge.HealthStatusIndex];
            return (health.GetValue(), health.GetMaxValue());
        }

        private static void SetHealth(Combatant actor, int current, int maximum)
        {
            StatusValue health = actor.Status[OrkPartyBridge.HealthStatusIndex];
            health.MaxStatusValue?.InitValue(maximum);
            health.InitValue(current);
        }

        private static int Hp(Combatant actor) =>
            actor == null ? 0 : Mathf.Max(0, actor.Status[OrkPartyBridge.HealthStatusIndex].GetValue());

        private static int MaxHp(Combatant actor) =>
            actor == null ? 1 : Mathf.Max(1, actor.Status[OrkPartyBridge.HealthStatusIndex].GetMaxValue());

        private void OnTutorialHeroActed(S00TutorialAction action)
        {
            if (action.Kind == S00TutorialActionKind.Attack)
            {
                heroStrikeTarget = action.Target;
                heroAttackAt = Time.unscaledTime;
            }
            else
                guardStartedAt = Time.unscaledTime;
        }

        private void OnTutorialEnemyActed(int enemyIndex, S00TutorialEnemyResolution resolution)
        {
            if (enemyIndex < 0 || enemyIndex >= EnemyCount)
                return;
            // Every resolved action, even an advance or a wind-up, marks
            // whose turn it is on the card and the overhead plate.
            enemyActedAt[enemyIndex] = Time.unscaledTime;
            latestEnemyAction = resolution;
            // Only a strike lunges; advancing and winding up stay in place.
            if (resolution.Intent == S00TutorialIntent.Thrust ||
                resolution.Intent == S00TutorialIntent.Heavy ||
                resolution.Intent == S00TutorialIntent.Sway)
                enemyAttackAt[enemyIndex] = Time.unscaledTime;
        }

        private void OnTutorialTurnStarted()
        {
            // Keep the border visible through the remaining exchange, but
            // never reuse its old caption once the tutorial starts a new turn.
            latestEnemyAction = null;
            EnsureAttackTarget();
        }

        private void PresentExchange()
        {
            if (tutorial == null || !tutorial.IsAttached)
                return;
            Combatant hero = party.Members[0];
            int heroHp = Hp(hero);
            float now = Time.unscaledTime;
            bool anyHit = false;
            bool heroWasHit = heroHp < previousHeroHp;
            S00TutorialAction? committed = tutorial.CommittedAction;
            bool shielding = committed.HasValue && committed.Value.Kind != S00TutorialActionKind.Attack;
            bool braced = shielding || now - guardStartedAt < ExchangeSeconds;
            if (heroWasHit)
            {
                heroHitAt = now;
                anyHit = true;
                ShowHit(heroCard, previousHeroHp - heroHp, braced, true);
            }
            for (int i = 0; i < EnemyCount; i++)
            {
                Combatant enemy = tutorial.Enemy(i);
                int enemyHp = Hp(enemy);
                if (enemyHp < previousEnemyHp[i])
                {
                    enemyHitAt[i] = now;
                    anyHit = true;
                    ShowHit(enemyCards[i], previousEnemyHp[i] - enemyHp, false, false);
                }
                previousEnemyHp[i] = enemyHp;
                enemyReach[i] = ActionReach(now - enemyAttackAt[i]);
                enemyHitNow[i] = now - enemyHitAt[i] < 0.12f;
                enemyDown[i] = enemy != null && enemy.Status.IsDead && now - enemyHitAt[i] >= 0.12f;
            }
            if (anyHit)
                stage?.PlayDefenseContact(braced && heroWasHit);
            RpgCombatFeedbackVignetteDirector.Instance?.PresentHeroHealth(previousHeroHp, heroHp, MaxHp(hero));
            previousHeroHp = heroHp;
            stage?.PresentDefenseExchange(ActionReach(now - heroAttackAt), braced,
                now - heroHitAt < 0.12f, hero.Status.IsDead && now - heroHitAt >= 0.12f,
                enemyReach, enemyHitNow, enemyDown, heroStrikeTarget);
            UpdateHeroCard(now - heroHitAt < 0.12f);
            UpdateEnemyCards(now);
        }

        private static float ActionReach(float elapsed)
        {
            if (elapsed < 0f || elapsed >= ExchangeSeconds)
                return 0f;
            // The ORK action has already started; show contact first and recover.
            return 1f - elapsed / ExchangeSeconds;
        }

        private bool CanAct(S00TutorialAction action) =>
            active && party != null && tutorial != null && commandsShown &&
            Time.unscaledTime >= commandReadyAt && party.BattleInProgress &&
            tutorial.CanCommit(action);

        private bool TryCommand(S00TutorialAction action, Button source)
        {
            if (!CanAct(action))
                return false;
            // An immediate next submit must not bring back the old actor's
            // glow. Clear before TryCommit so a synchronous new action is kept.
            for (int i = 0; i < EnemyCount; i++)
                enemyActedAt[i] = float.NegativeInfinity;
            if (!tutorial.TryCommit(action))
                return false;
            forecast?.Hide();
            RememberCommandFocus(source);
            return true;
        }

        public bool TryAttack() => TryCommand(S00TutorialAction.Attack(attackTarget), attackButton);

        public bool TryAttackTarget(int enemyIndex)
        {
            if (!CanAttackTarget(enemyIndex))
                return false;
            attackTarget = enemyIndex;
            return TryAttack();
        }

        public bool TryShield() => TryCommand(S00TutorialAction.Shield, guardButton);

        public bool TrySteady() => TryCommand(S00TutorialAction.Steady, steadyButton);

        /// <summary>Moves the attack target to the next (+1) or previous (-1) standing spearman.</summary>
        public void CycleAttackTarget(int direction)
        {
            if (tutorial == null || !tutorial.IsPrepared || direction == 0)
                return;
            int step = direction > 0 ? 1 : -1;
            for (int offset = 1; offset <= EnemyCount; offset++)
            {
                int candidate = ((attackTarget + step * offset) % EnemyCount + EnemyCount) % EnemyCount;
                if (IsTargetable(candidate))
                {
                    attackTarget = candidate;
                    return;
                }
            }
        }

        private void SelectTarget(int enemyIndex)
        {
            if (!CanAttackTarget(enemyIndex) || !IsTargetable(enemyIndex))
                return;
            attackTarget = enemyIndex;
            // A pointer pick keeps the gamepad cursor on Attack.
            if (attackButton != null && attackButton.IsActive() && attackButton.IsInteractable())
                EventSystem.current?.SetSelectedGameObject(attackButton.gameObject);
        }

        private bool IsTargetable(int enemyIndex)
        {
            if (tutorial == null || !tutorial.IsAttached || enemyIndex < 0 || enemyIndex >= EnemyCount)
                return false;
            Combatant enemy = tutorial.Enemy(enemyIndex);
            return enemy != null && !enemy.Status.IsDead && Hp(enemy) > 0;
        }

        private void EnsureAttackTarget()
        {
            if (IsTargetable(attackTarget))
                return;
            for (int i = 0; i < EnemyCount; i++)
            {
                if (IsTargetable(i))
                {
                    attackTarget = i;
                    return;
                }
            }
        }

        private void RememberCommandFocus(Button command)
        {
            commandReadyAt = Time.unscaledTime + ExchangeSeconds;
            commandSubmitFence = true;
            commandSubmitFrame = Time.frameCount;
            // Keep the actual initiating control across action/module resets at battle end.
            var module = EventSystem.current?.currentInputModule as InputSystemUIInputModule;
            var submit = module?.submit?.action;
            commandSubmitControl = submit?.activeControl as ButtonControl;
            if (commandSubmitControl == null || !commandSubmitControl.isPressed)
            {
                commandSubmitControl = null;
                if (submit != null)
                    foreach (var control in submit.controls)
                        if (control is ButtonControl button && button.isPressed)
                        {
                            commandSubmitControl = button;
                            break;
                        }
            }
            if (retreatButton != null)
                retreatButton.interactable = false;
            if (command != null && EventSystem.current?.currentSelectedGameObject == command.gameObject)
                commandFocusAfterExchange = command;
        }

        private bool IsUnlocked(S00TutorialActionKind kind) =>
            tutorial != null && tutorial.IsPrepared &&
            tutorial.State.Turn >= tutorial.Rules.UnlockTurn(kind);

        private void RefreshReadout()
        {
            if (tutorial != null && tutorial.IsPrepared)
            {
                // A resolved ORK action briefly replaces player coaching, but must
                // never carry over into the next choice or the next attempt.
                S00TutorialEnemyResolution? acting = tutorial.HasCommitted && latestEnemyAction.HasValue &&
                    IsEnemyActing(latestEnemyAction.Value.EnemyIndex, Time.unscaledTime)
                    ? latestEnemyAction : null;
                SetReadout(TurnReadout(tutorial.HintKey, acting, RpgUiLocalization.English),
                    TurnReadout(tutorial.HintKey, acting, RpgUiLocalization.Chinese));
                if (shout != null)
                    shout.text = !acting.HasValue && tutorial.ShowsShenLiShout
                        ? RpgUiLocalization.Get(tutorial.Rules.ShenLiTurn4ShoutKey) : string.Empty;
            }

            EnsureAttackTarget();
            RefreshCommands();
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null || retreatButton == null)
                return;

            bool anyCommand = IsLive(attackButton) || IsLive(guardButton) || IsLive(steadyButton);
            if (commandFocusAfterExchange != null)
            {
                GameObject selected = eventSystem.currentSelectedGameObject;
                if (selected != retreatButton.gameObject &&
                    selected != commandFocusAfterExchange.gameObject && selected != null)
                    commandFocusAfterExchange = null;
                else if (IsLive(commandFocusAfterExchange))
                {
                    eventSystem.SetSelectedGameObject(commandFocusAfterExchange.gameObject);
                    commandFocusAfterExchange = null;
                    return;
                }
                else if (!anyCommand)
                {
                    // Between turns, do not automatically hand the accepted
                    // command's focus to Leave. Cancel and pointer input are
                    // available once the original Submit has been released.
                    return;
                }
                else
                {
                    // The remembered command is not legal this turn (for
                    // example Steady without a swaying spearman).
                    commandFocusAfterExchange = null;
                }
            }

            // Do not move a held combat Submit onto the escape button.
            if (commandSubmitFence)
                return;

            GameObject current = eventSystem.currentSelectedGameObject;
            if (current != null && steadyButton != null && current == steadyButton.gameObject &&
                IsLive(steadyButton))
                return;
            Button candidate = ChooseAvailableActionFocus(
                current, attackButton, guardButton, retreatButton);
            if (candidate != null)
                eventSystem.SetSelectedGameObject(candidate.gameObject);
        }

        private static bool IsLive(Button button) =>
            button != null && button.IsActive() && button.IsInteractable();

        // Shows each command once its unlock turn has come, enables it only
        // when the rules make it legal right now, and keeps captions current.
        private void RefreshCommands()
        {
            bool prepared = tutorial != null && tutorial.IsPrepared;
            if (attackButton != null)
            {
                SetVisible(attackButton, commandsShown);
                attackButton.interactable = CanAttack;
                SetCaption(attackButton, AttackCaption());
            }
            if (guardButton != null)
            {
                SetVisible(guardButton, commandsShown && prepared && IsUnlocked(S00TutorialActionKind.Shield));
                guardButton.interactable = CanShield;
            }
            if (steadyButton != null)
            {
                SetVisible(steadyButton, commandsShown && prepared && IsUnlocked(S00TutorialActionKind.Steady));
                steadyButton.interactable = CanSteady;
            }
            if (openingCommandsExpanded != ShouldExpandOpeningCommands())
                RefreshPortraitCommandLayout();
        }

        private static void SetVisible(Button button, bool visible)
        {
            if (button.gameObject.activeSelf != visible)
                button.gameObject.SetActive(visible);
        }

        private string AttackCaption()
        {
            if (tutorial == null || !tutorial.IsAttached)
                return RpgUiLocalization.Get("s00.bridgehead.command.attack");
            return string.Format(RpgUiLocalization.Get("s00.tutorial.command.attack_target"),
                EnemyName(attackTarget));
        }

        private static string EnemyName(int enemyIndex) =>
            string.Format(RpgUiLocalization.Get("s00.tutorial.card.enemy"), enemyIndex + 1);

        // Only repairs stale/disabled selection; an intentional valid choice
        // (including Leave) always wins over automatic focus restoration.
        // When ORK has no legal command between turns, leave the player a
        // real UGUI escape route rather than focus a disabled command.
        private static Button ChooseAvailableActionFocus(
            GameObject selected, Button attack, Button guard, Button retreat)
        {
            if (selected != null)
            {
                Selectable selectedControl = selected.GetComponent<Selectable>();
                if (selectedControl != null && selectedControl.IsActive() &&
                    selectedControl.IsInteractable())
                    return null;
            }

            if (attack != null && attack.IsActive() && attack.IsInteractable())
                return attack;
            if (guard != null && guard.IsActive() && guard.IsInteractable())
                return guard;
            if (retreat != null && retreat.IsActive() && retreat.IsInteractable())
                return retreat;
            return null;
        }

        // Prevent phantom ORK commands while the battle system is preparing,
        // between retries, or before its first legal chooser is available.
        // RefreshCommands enables each command only when the rules permit it.
        private static void DisableActionsUntilOrkReady(Button attack, Button guard)
        {
            if (attack != null)
                attack.interactable = false;
            if (guard != null)
                guard.interactable = false;
        }

        private void HideCommands()
        {
            commandsShown = false;
            forecast?.Hide();
            foreach (Button command in new[] { attackButton, guardButton, steadyButton })
            {
                if (command == null)
                    continue;
                command.interactable = false;
                command.gameObject.SetActive(false);
            }
            if (shout != null)
                shout.text = string.Empty;
        }

        private void ShowRetry(string english, string chinese, bool canRetry)
        {
            retryArmed = canRetry;
            victoryArmed = false;
            victoryPresented = false;
            retreatButton.interactable = true;
            SetReadout(english, chinese);
            HideCommands();
            retryButton.gameObject.SetActive(canRetry);
            continueButton.gameObject.SetActive(false);
            retreatButton.gameObject.SetActive(true);
            RefreshPortraitCommandLayout();
            EventSystem.current?.SetSelectedGameObject(
                canRetry ? retryButton.gameObject : retreatButton.gameObject);
        }

        private void ShowVictory()
        {
            if (!active || victoryPresented || party == null || !party.EncounterWon)
                return;
            tutorial?.Conclude();
            victoryPresented = true;
            retryArmed = false;
            victoryArmed = false;
            victoryShownFrame = Time.frameCount;
            SetReadout(PlayerCopyVictoryEnglish,
                PlayerCopyVictoryChinese);
            HideCommands();
            // The bridgehead's reward: the move M02's warehouse fight uses.
            if (shout != null)
                shout.text = RpgUiLocalization.Get(LearnedCoverKey);
            retryButton.gameObject.SetActive(false);
            continueButton.interactable = false;
            continueButton.gameObject.SetActive(true);
            retreatButton.interactable = false;
            retreatButton.gameObject.SetActive(true);
            RefreshPortraitCommandLayout();
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && ShouldClearRetiredHudFocus(
                    eventSystem.currentSelectedGameObject, hud.transform))
                eventSystem.SetSelectedGameObject(null);
            // LateUpdate offers Continue only after the combat input is released.
        }

        // The real retry UGUI button can receive more than one Submit in a
        // frame. Consume the offered retry before resetting ORK or launching
        // any coroutine; later stale callbacks cannot restart the battle.
        private bool TryClaimRetry(bool partyReady)
        {
            if (!active || !partyReady || !retryArmed)
                return false;
            retryArmed = false;
            return true;
        }

        private void Retry()
        {
            if (party == null || !TryClaimRetry(party.IsReady))
                return;

            if (party.BattleStarted)
                party.ResetEncounter();
            S00TutorialBattleEffects.StopAll();
            commandsShown = true;
            attackButton.gameObject.SetActive(true);
            DisableActionsUntilOrkReady(attackButton, guardButton);
            if (steadyButton != null)
                steadyButton.interactable = false;
            retryButton.gameObject.SetActive(false);
            continueButton.gameObject.SetActive(false);
            RefreshPortraitCommandLayout();
            // Retry is hidden now: keep a selectable escape while ORK restarts.
            EventSystem.current?.SetSelectedGameObject(retreatButton.gameObject);
            // Back to the start of the turn that was lost, not to T1.
            encounterRoutine = StartCoroutine(StartEncounter(true));
        }

        private void Continue()
        {
            if (!victoryArmed || continueButton == null || !continueButton.IsActive() ||
                !continueButton.IsInteractable())
                return;
            Complete(true);
        }

        private void Retreat()
        {
            // A queued callback from the final attack must not discard an earned
            // victory before its separate input handoff. Ordinary retreat remains available.
            if (commandSubmitFence || (!victoryArmed && party != null &&
                    (party.EncounterWon || (party.BattleStarted && party.AllEnemiesDefeated))))
                return;
            Complete(false);
        }

        private static bool UiSubmitInFlight()
        {
            var module = EventSystem.current?.currentInputModule as InputSystemUIInputModule;
            var submit = module?.submit?.action;
            if (submit == null)
                return false;
            if (submit.IsPressed() || submit.WasPressedThisFrame())
                return true;
            // The action phase can reset when ORK releases its battle UI,
            // even though the input device still holds the same button.
            foreach (var control in submit.controls)
                if (control is ButtonControl button && button.isPressed)
                    return true;
            return false;
        }

        private void RefreshSubmitFence()
        {
            bool submitInFlight = UiSubmitInFlight() ||
                (commandSubmitControl != null && commandSubmitControl.isPressed);
            if (commandSubmitFence && Time.frameCount > commandSubmitFrame && !submitInFlight)
            {
                commandSubmitFence = false;
                commandSubmitControl = null;
                if (!victoryPresented && retreatButton != null)
                    retreatButton.interactable = true;
            }
            if (!active || victoryArmed || commandSubmitFence || submitInFlight ||
                Time.frameCount <= victoryShownFrame || continueButton == null ||
                !continueButton.gameObject.activeInHierarchy || party == null || !party.EncounterWon)
                return;
            victoryArmed = true;
            continueButton.interactable = true;
            retreatButton.interactable = true;
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && (eventSystem.currentSelectedGameObject == null ||
                !eventSystem.currentSelectedGameObject.activeInHierarchy))
                eventSystem.SetSelectedGameObject(continueButton.gameObject);
        }

        private void Complete(bool victory)
        {
            if (!active)
                return;
            // Continue is presentation, not a victory authority. A hidden,
            // stale or reflected UI callback cannot award the fixed third
            // bell unless ORK has actually ended this encounter in victory.
            if (victory && (party == null || !party.EncounterWon))
                return;

            Action<bool> callback = onCompleted;
            onCompleted = null;
            StopWithReason(victory ? "confirmed victory" : "voluntary retreat callback");
            callback?.Invoke(victory);
        }

        // A retiring ORK HUD must not leave a gamepad focus target or an
        // interactable button behind during Unity's deferred Destroy().
        // Never clear a selection owned by the entry screen or another menu.
        private static bool ShouldClearRetiredHudFocus(
            GameObject selected, Transform retiringHud) =>
            selected != null && retiringHud != null &&
            selected.transform.IsChildOf(retiringHud);

        public void Stop() => StopWithReason("external stage stop");

        private void StopWithReason(string reason)
        {
            if (active)
            {
                LastStopReason = reason;
                RpgCombatFeedbackVignetteDirector.Instance?.CancelAll();
                S00TutorialBattleEffects.StopAll();
            }
            active = false;
            retryArmed = false;
            commandSubmitFence = false;
            commandSubmitControl = null;
            victoryArmed = false;
            victoryPresented = false;
            if (encounterRoutine != null)
            {
                StopCoroutine(encounterRoutine);
                encounterRoutine = null;
            }
            AbandonRosterSpawn();
            if (tutorial != null)
            {
                tutorial.HeroActed -= OnTutorialHeroActed;
                tutorial.EnemyActed -= OnTutorialEnemyActed;
                tutorial.TurnStarted -= OnTutorialTurnStarted;
                tutorial.Detach();
            }
            battleEffects?.Detach();
            battleEffects = null;
            if (party != null && party.BattleStarted)
                party.ResetEncounter();
            RestoreEnemyPrefabRule();
            if (originalBattleMembers != null)
            {
                if (ORK.Initialized)
                {
                    Combatant hero = party.Members[0];
                    party.PlayerGroup.SetBattleGroup(originalBattleMembers, false);
                    // A retry can leave a spearman marked down outside a battle.
                    if (hero.Status.IsDead)
                        hero.Status.DeathState = CombatantDeathState.Alive;
                    if (party.Beast.Status.IsDead)
                        party.Beast.Status.DeathState = CombatantDeathState.Alive;
                    SetHealth(hero, originalHeroHealth.Current, originalHeroHealth.Maximum);
                    SetHealth(party.Beast, originalEnemyHealth.Current, originalEnemyHealth.Maximum);
                }
                originalBattleMembers = null;
            }
            ReleaseTutorialEnemies();
            tutorial = null;
            if (stage != null && stage.CrossingWorld != null)
                stage.CrossingWorld.SetBridgeDefenseView(false);
            FrameWorldForBattle(false);
            stage = null;
            intentMarkers = null;
            forecast = null;
            shieldNewBadge = steadyNewBadge = null;
            if (hud != null)
            {
                Canvas retiringHud = hud;
                hud = null;
                EventSystem eventSystem = EventSystem.current;
                if (eventSystem != null &&
                    ShouldClearRetiredHudFocus(eventSystem.currentSelectedGameObject,
                        retiringHud.transform))
                    eventSystem.SetSelectedGameObject(null);
                // Destroy happens after the current frame. Deactivate now so
                // stale Attack/Guard/Continue can never receive another click.
                retiringHud.gameObject.SetActive(false);
                RpgUiTheme.SafeDestroyCanvas(retiringHud.gameObject);
            }
            onCompleted = null;
        }

        // Leaves no S00 state in ORK: no rpg.combat.s00.* variable on the
        // hero or any spearman, and only the saved enemy left in the roster.
        private void ReleaseTutorialEnemies()
        {
            if (party == null || !party.IsReady || !ORK.Initialized)
                return;
            if (party.Members.Count > 0)
                S00BridgeheadTutorial.ClearTutorialKeys(party.Members[0]);
            foreach (Combatant enemy in party.Enemies)
                S00BridgeheadTutorial.ClearTutorialKeys(enemy);
            // Release even with one registered enemy: an abandoned spawn may
            // have left an actor that is not in the roster yet.
            if (party.BattleStarted)
                return;
            if (party.RosterChanging)
            {
                Debug.LogWarning("S00 bridgehead stopped while ORK spearmen were still spawning; " +
                    "they are released on the next stop.");
                return;
            }
            party.ReleaseExtraEnemies();
        }

        private void BuildHud()
        {
            hud = new GameObject("S00 ORK bridgehead defence HUD",
                typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            hud.transform.SetParent(transform, false);
            hud.renderMode = RenderMode.ScreenSpaceOverlay;
            hud.sortingOrder = 100;
            hud.pixelPerfect = true;
            var scaler = hud.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            RpgUiTheme.FitReferenceArea(scaler);
            hud.gameObject.AddComponent<GraphicRaycaster>();
            // The reserved bands draw first, under everything else.
            topBand = CreateReservedBand("S00 battle top band", true);
            bottomBand = CreateReservedBand("S00 battle bottom band", false);
            // Then the overhead plates, under every panel.
            intentMarkers = new WhitewaterDefenseIntentMarkers(hud.transform, EnemyCount, SelectTarget);

            art = RpgPixelArtManifest.LoadDefault();
            Color panel = new Color(0.05f, 0.07f, 0.09f, 0.9f);
            // The bridge stays in view: a compact title plate with the turn
            // hint at the top left, the three spearman cards in one row in
            // the top band beside it (above the deck), the hero card bottom
            // left and, bottom right below the deck, one command panel with
            // the help column beside the command list. Nothing spans the middle.
            objectivePanel = (RectTransform)CreatePanel("S00 bridgehead objective", Vector2.zero,
                Vector2.zero, panel, CardBorder).transform;
            heading = RpgUiLabels.AddLabel(hud.transform,
                Copy(PlayerCopyTitleEnglish, PlayerCopyTitleChinese), 15,
                Brass, Vector2.zero, new Vector2(420f, 20f));
            heading.alignment = TextAnchor.MiddleLeft;
            readout = RpgUiLabels.AddLabel(hud.transform,
                Copy(PlayerCopyPreparingEnglish, PlayerCopyPreparingChinese),
                16, Ink, Vector2.zero, new Vector2(420f, 22f));
            readout.gameObject.name = "S00 bridge defence readout";
            readout.alignment = TextAnchor.MiddleLeft;
            readout.resizeTextForBestFit = true;
            readout.resizeTextMinSize = 12;
            readout.resizeTextMaxSize = 16;
            shout = RpgUiLabels.AddLabel(hud.transform, string.Empty, 14,
                Brass, Vector2.zero, new Vector2(420f, 18f));
            shout.gameObject.name = "S00 tutorial shout";
            shout.alignment = TextAnchor.MiddleLeft;
            shout.resizeTextForBestFit = true;
            shout.resizeTextMinSize = 11;
            shout.resizeTextMaxSize = 14;
            heroCard = CreateStatusCard("S00 hero health", new Color(0.38f, 0.75f, 0.54f),
                art != null ? art.FerryGuideIdle : null, false);
            for (int i = 0; i < EnemyCount; i++)
                enemyCards[i] = CreateEnemyCard(i, art != null ? art.BridgeGuardIdle : null);
            commandPanel = (RectTransform)CreatePanel("S00 battle command bar", Vector2.zero,
                Vector2.zero, panel, CardBorder).transform;
            forecast = new S00CommandForecast(commandPanel, CommandHelpWidth, CommandPanelPad);
            // The forecast and the instruction share the left column.
            commandHint = RpgUiLabels.AddLabel(hud.transform, string.Empty, 14,
                Ink, Vector2.zero, new Vector2(CommandHelpWidth, 80f));
            commandHint.gameObject.name = "S00 battle command hint";
            commandHint.alignment = TextAnchor.UpperLeft;
            commandHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            commandHint.verticalOverflow = VerticalWrapMode.Truncate;

            attackButton = CreateButton("S00 ORK attack", RpgUiLocalization.Get("s00.bridgehead.command.attack"),
                Vector2.zero, () => TryAttack());
            // Left / right on Attack picks the target; up / down moves between commands.
            attackButton.gameObject.AddComponent<RpgHorizontalCycleHandler>().Initialize(CycleAttackTarget);
            guardButton = CreateButton("S00 ORK shield", RpgUiLocalization.Get("s00.tutorial.command.shield"),
                Vector2.zero, () => TryShield());
            steadyButton = CreateButton("S00 ORK steady", RpgUiLocalization.Get("s00.tutorial.command.steady"),
                Vector2.zero, () => TrySteady());
            retryButton = CreateButton("S00 ORK retry", RpgUiLocalization.Get("s00.bridgehead.command.retry"),
                Vector2.zero, Retry);
            continueButton = CreateButton("S00 ORK continue", RpgUiLocalization.Get("s00.bridgehead.command.continue"),
                Vector2.zero, Continue);
            retreatButton = CreateButton("S00 ORK retreat", RpgUiLocalization.Get("s00.bridgehead.command.leave"),
                Vector2.zero, Retreat);
            shieldNewBadge = new S00CommandNewBadge(hud.transform, "S00 shield new badge");
            steadyNewBadge = new S00CommandNewBadge(hud.transform, "S00 steady new badge");
            retryButton.gameObject.SetActive(false);
            continueButton.gameObject.SetActive(false);
            // Shield and Steady appear on their unlock turns.
            guardButton.gameObject.SetActive(false);
            steadyButton.gameObject.SetActive(false);
            DisableActionsUntilOrkReady(attackButton, guardButton);
            steadyButton.interactable = false;

            // Before the first ORK chooser, no command can execute.
            // Do not focus a disabled action and trap gamepad users.
            EventSystem eventSystem = RpgInputAdapter.EnsureEventSystem(transform);
            eventSystem?.SetSelectedGameObject(retreatButton.gameObject);
            RefreshLocalizedPresentation();
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
        }

        private void LateUpdate()
        {
            if (hud == null)
                return;
            AnimateFeedback(Time.unscaledTime);
            if (active && !victoryPresented && party != null && party.EncounterWon)
                ShowVictory();
            RefreshSubmitFence();
            // Keep the real overlay playable after a window resize or
            // orientation change; do not touch ORK turns or input focus.
            float aspect = (float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height);
            if (Mathf.Abs(layoutAspect - aspect) > 0.01f)
                LayoutForViewportAspect(aspect);
            RefreshIntentMarkers();
        }

        /// <summary>
        /// Places the overhead intent plates over the spearmen as the world
        /// camera draws them now (also called by captures after they frame
        /// the camera). Each plate shows its spearman's card intent.
        /// </summary>
        public void RefreshIntentMarkers()
        {
            if (intentMarkers == null)
                return;
            RpgStageWorld world = stage != null ? stage.CrossingWorld : null;
            Camera camera = world != null && !world.IsDisposed ? world.WorldCamera : null;
            bool live = camera != null && tutorial != null && tutorial.IsAttached && tutorial.IsPrepared;
            if (!live)
            {
                intentMarkers.HideAll();
                return;
            }
            RenderTexture target = camera.targetTexture;
            Vector2 screen = target != null
                ? new Vector2(target.width, target.height)
                : new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            Vector2 canvas = RpgUiTheme.LogicalCanvasSize(screen.x / screen.y);
            S00TutorialActionKind kind = PreviewKind();
            float now = Time.unscaledTime;
            S00TutorialFigureAnchor? hero = S00TutorialBattleEffects.TryGetFigureAnchor(world,
                S00TutorialBattleEffects.HeroActor, out S00TutorialFigureAnchor heroAnchor)
                ? heroAnchor : (S00TutorialFigureAnchor?)null;
            for (int i = 0; i < EnemyCount; i++)
            {
                markerAnchors[i] = S00TutorialBattleEffects.TryGetFigureAnchor(world, i,
                    out S00TutorialFigureAnchor anchor) ? anchor : (S00TutorialFigureAnchor?)null;
                StatusCard card = enemyCards[i];
                Combatant enemy = tutorial.Enemy(i);
                bool down = enemy == null || enemy.Status.IsDead || Hp(enemy) <= 0;
                bool shown = !down && card != null && card.Root != null && card.Root.activeSelf;
                markerTexts[i] = shown ? IntentLabel(i, kind) : null;
                markerStyles[i] = shown ? MarkerStyle(i, kind) : S00IntentMarkerStyle.Hidden;
                markerActing[i] = shown && IsEnemyActing(i, now);
            }
            bool picking = commandsShown && IsLive(attackButton) && !tutorial.HasCommitted;
            bool aiming = picking && EventSystem.current?.currentSelectedGameObject == attackButton.gameObject;
            intentMarkers.Sync(camera, canvas, hero, markerAnchors, markerTexts,
                markerStyles, markerActing, now, uiScale, picking, aiming ? attackTarget : -1,
                screen.x / screen.y < PortraitAspect ? screen.x / canvas.x : 0f);
        }

        /// <summary>The overhead plates, for tests and captures (null without a HUD).</summary>
        public WhitewaterDefenseIntentMarkers IntentMarkers => intentMarkers;

        /// <summary>True while the tag on a newly unlocked command is shown.</summary>
        public bool IsNewBadgeShown(S00TutorialActionKind kind) =>
            kind == S00TutorialActionKind.Shield ? shieldNewBadge != null && shieldNewBadge.IsShown
            : kind == S00TutorialActionKind.Steady && steadyNewBadge != null && steadyNewBadge.IsShown;

        private bool IsEnemyActing(int enemyIndex, float now)
        {
            // The border and the intent plate are the same action cue. Let
            // the previous action breathe between turns, but not once the
            // next player commands are ready and the new intents are shown.
            bool nextCommandsReady = active && commandsShown && party != null &&
                party.BattleInProgress && tutorial != null && tutorial.IsPrepared &&
                !tutorial.HasCommitted && now >= commandReadyAt;
            return !nextCommandsReady && now - enemyActedAt[enemyIndex] < ActingSeconds;
        }

        // Winding up and the heavy thrust that follows warn in amber; any
        // other strike that hurts this turn reads red, the rest brass.
        private S00IntentMarkerStyle MarkerStyle(int enemyIndex, S00TutorialActionKind kind)
        {
            if (!tutorial.State.IsOffBalance(enemyIndex))
            {
                S00TutorialIntent intent = tutorial.Intents[enemyIndex];
                if (intent == S00TutorialIntent.Brace || intent == S00TutorialIntent.Heavy)
                    return S00IntentMarkerStyle.Warning;
            }
            return IntentThreatens(enemyIndex, kind) ? S00IntentMarkerStyle.Threat : S00IntentMarkerStyle.Quiet;
        }

        private void SyncNewBadges(float now)
        {
            bool prepared = tutorial != null && tutorial.IsAttached && tutorial.IsPrepared;
            int turn = prepared ? tutorial.State.Turn : -1;
            shieldNewBadge?.Sync(guardButton != null ? (RectTransform)guardButton.transform : null,
                prepared && WhitewaterBridgeDefenseJuiceDirector.ShouldShowNewCommandBadge(
                    turn, tutorial.Rules.UnlockTurn(S00TutorialActionKind.Shield)), now);
            steadyNewBadge?.Sync(steadyButton != null ? (RectTransform)steadyButton.transform : null,
                prepared && WhitewaterBridgeDefenseJuiceDirector.ShouldShowNewCommandBadge(
                    turn, tutorial.Rules.UnlockTurn(S00TutorialActionKind.Steady)), now);
        }

        // Below this width:height the HUD stacks for a phone held upright.
        private const float PortraitAspect = 0.9f;
        private const float MaxPortraitUiScale = 2.25f;
        private const float HudMargin = 14f;
        // The title plate's top margin: its 64 px end 70 px down the 960x540
        // frame, above the deck's far railing (72-80 px down).
        private const float PlateTopMargin = 6f;
        private const float PlateHeight = 64f;
        private const float EnemyCardHeight = 50f;
        private const float EnemyCardGap = 8f;
        private const float MinEnemyCardWidth = 130f;
        private const float CommandRowHeight = 34f;
        private const float CommandRowGap = 4f;
        private const int CommandRows = 4;
        private const float CommandPanelPad = 8f;
        private const float CommandHelpWidth = 168f;
        private const float CommandButtonWidth = 184f;
        private const float HeroCardHeight = 58f;
        // A card at least this tall draws the hero larger (TallHeroCard).
        private const float TallHeroCardHeight = 100f;
        private float heroCardHeight = HeroCardHeight;

        /// <summary>
        /// How many canvas units one HUD design unit takes on a screen of this
        /// shape: 1 on landscape; on a tall portrait screen the panels grow so
        /// their 12 px text stays legible, as far as the bands above and below
        /// the deck and the screen width allow. The deck bound is the same
        /// conservative one the layout tests use: on a canvas taller than 540
        /// the deck grows at most by canvas height / 540 about the centre.
        /// </summary>
        public static float HudUiScale(float aspect)
        {
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f || aspect >= PortraitAspect)
                return 1f;
            Vector2 canvas = RpgUiTheme.LogicalCanvasSize(aspect);
            float halfHeight = 0.5f * canvas.y;
            float worldScale = Mathf.Max(1f, canvas.y / 540f);
            float panelHeight = CommandRows * CommandRowHeight + (CommandRows - 1) * CommandRowGap +
                2f * CommandPanelPad;
            float bottomStack = HudMargin + panelHeight + EnemyCardGap + HeroCardHeight +
                EnemyCardGap + EnemyCardHeight + EnemyCardGap;
            float topStack = PlateTopMargin + PlateHeight + EnemyCardGap;
            float rowWidth = 3f * MinEnemyCardWidth + 2f * EnemyCardGap + 2f * HudMargin;
            float scale = Mathf.Min(MaxPortraitUiScale,
                canvas.x / rowWidth,
                (halfHeight - 89f * worldScale) / bottomStack,
                (halfHeight - 198f * worldScale) / topStack);
            return Mathf.Max(1f, Mathf.Floor(scale * 20f) / 20f);
        }

        /// <summary>
        /// On a portrait screen the battle fills the screen with world at
        /// the largest whole zoom that still shows the whole fight (spearmen,
        /// their intent plates, the player and Shen Li): the camera sits a
        /// little left of the player, toward the spearmen, and below them, so
        /// the bridge sits in the open middle between the title plate and
        /// the cards. Landscape keeps the normal 320x180 view.
        /// </summary>
        public const int PortraitBattleContentWidth = 240;

        /// <summary>World units the portrait battle camera moves from the player.</summary>
        public static readonly Vector2 PortraitBattleFocusShift = new Vector2(-1.25f, -5f);

        private void FrameWorldForBattle(bool portrait)
        {
            RpgStageWorld world = stage != null ? stage.CrossingWorld : null;
            if (world == null || world.IsDisposed)
                return;
            world.FramePortraitBattle(portrait ? PortraitBattleContentWidth : 0,
                portrait ? PortraitBattleFocusShift : Vector2.zero);
        }

        private void LayoutForViewportAspect(float aspect)
        {
            if (hud == null)
                return;
            aspect = float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f
                ? 16f / 9f : aspect;
            layoutAspect = aspect;
            bool portrait = aspect < PortraitAspect;
            portraitLayout = portrait;
            uiScale = HudUiScale(aspect);
            FrameWorldForBattle(portrait);
            // The canvas keeps the whole 960x540 area on screen and extends
            // on one side (RpgUiTheme.LogicalCanvasSize). Everything below is
            // laid out in design units, then drawn uiScale times as big.
            float halfWidth = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).x / uiScale;
            float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y / uiScale;
            const float margin = HudMargin;
            bool compact = aspect <= 1.35f;

            // Title plate: heading, this turn's hint, and Shen Li's shout,
            // three rows that never reach the far railing.
            float plateWidth = portrait ? 2f * halfWidth - 2f * margin
                : Mathf.Min(440f, 2f * halfWidth - 2f * margin);
            Vector2 plate = new Vector2(-halfWidth + margin + plateWidth * 0.5f,
                halfHeight - PlateTopMargin - PlateHeight * 0.5f);
            if (objectivePanel != null)
            {
                objectivePanel.anchoredPosition = plate;
                objectivePanel.sizeDelta = new Vector2(plateWidth, PlateHeight);
            }
            if (heading != null)
            {
                heading.rectTransform.anchoredPosition = plate + new Vector2(0f, 20f);
                heading.rectTransform.sizeDelta = new Vector2(plateWidth - 20f, 20f);
            }
            if (readout != null)
            {
                readout.rectTransform.anchoredPosition = plate;
                readout.rectTransform.sizeDelta = new Vector2(plateWidth - 20f, 22f);
            }
            if (shout != null)
            {
                shout.rectTransform.anchoredPosition = plate + new Vector2(0f, -20f);
                shout.rectTransform.sizeDelta = new Vector2(plateWidth - 20f, 20f);
            }

            // One command panel below the deck: bottom right on landscape
            // (its lower edge is 359 px down the 960x540 frame; the panel
            // starts at 362), centred on a portrait screen. The help column
            // is on the left, the command list - Attack (or Retry / Continue),
            // Shield, Steady, Leave - on the right.
            float panelWidth = Mathf.Min(CommandButtonWidth + CommandHelpWidth + 3f * CommandPanelPad,
                2f * halfWidth - 2f * margin);
            float panelHeight = CommandRows * CommandRowHeight + (CommandRows - 1) * CommandRowGap +
                2f * CommandPanelPad;
            float panelRight = portrait ? panelWidth * 0.5f : halfWidth - margin;
            Vector2 list = new Vector2(panelRight - panelWidth * 0.5f,
                -halfHeight + margin + panelHeight * 0.5f);
            if (commandPanel != null)
            {
                commandPanel.anchoredPosition = list;
                commandPanel.sizeDelta = new Vector2(panelWidth, panelHeight);
            }
            float buttonX = panelRight - CommandPanelPad - CommandButtonWidth * 0.5f;
            float top = list.y + panelHeight * 0.5f - CommandPanelPad - CommandRowHeight * 0.5f;
            float step = CommandRowHeight + CommandRowGap;
            PositionButton(attackButton, new Vector2(buttonX, top), CommandButtonWidth, CommandRowHeight);
            PositionButton(retryButton, new Vector2(buttonX, top), CommandButtonWidth, CommandRowHeight);
            PositionButton(continueButton, new Vector2(buttonX, top), CommandButtonWidth, CommandRowHeight);
            PositionButton(guardButton, new Vector2(buttonX, top - step), CommandButtonWidth, CommandRowHeight);
            PositionButton(steadyButton, new Vector2(buttonX, top - 2f * step), CommandButtonWidth, CommandRowHeight);
            PositionButton(retreatButton, new Vector2(buttonX, top - 3f * step), CommandButtonWidth, CommandRowHeight);
            if (commandHint != null)
            {
                float hintWidth = Mathf.Max(0f, panelWidth - CommandButtonWidth - 3f * CommandPanelPad);
                float reserved = S00CommandForecast.Height + CommandRowGap;
                commandHint.rectTransform.sizeDelta = new Vector2(hintWidth,
                    panelHeight - 2f * CommandPanelPad - reserved);
                commandHint.rectTransform.anchoredPosition = new Vector2(
                    panelRight - panelWidth + CommandPanelPad + hintWidth * 0.5f, list.y + reserved * 0.5f);
            }

            float cardWidth = Mathf.Min(250f, portrait ? 2f * halfWidth - 2f * margin : halfWidth - margin * 1.5f);
            float heroX = portrait ? 0f : -halfWidth + margin + cardWidth * 0.5f;
            float heroY = -halfHeight + margin + HeroCardHeight * 0.5f;
            float heroHeight = HeroCardHeight;
            if (portrait)
                heroY = list.y + panelHeight * 0.5f + EnemyCardGap + HeroCardHeight * 0.5f;
            else if (compact && heroX + cardWidth * 0.5f > panelRight - panelWidth - 8f)
                heroY = list.y + panelHeight * 0.5f + 44f + 29f;
            else
            {
                // Side by side with the command panel on landscape: the card
                // fills the band to the panel's height instead of leaving an
                // empty patch above a short card.
                heroHeight = panelHeight;
                heroY = list.y;
            }
            heroCardHeight = heroHeight;
            LayoutStatusCard(heroCard, new Vector2(heroX, heroY), cardWidth, heroHeight);

            // The three spearman cards: one row. On landscape it sits in the
            // top band right of the title plate (the 50 px cards end 56 px
            // down the 960x540 frame, above the railing at 72); the canvas is
            // never narrower than 960, so the row always has 484 px and wider
            // screens keep it at the right. On a portrait screen the row
            // stands just above the hero card, below the deck.
            float rowLeft = portrait ? -halfWidth + margin : plate.x + plateWidth * 0.5f + EnemyCardGap;
            float rowRight = halfWidth - margin;
            float enemyCardWidth = Mathf.Min(156f, Mathf.Floor(
                (rowRight - rowLeft - (EnemyCount - 1) * EnemyCardGap) / EnemyCount));
            float rowWidth = EnemyCount * enemyCardWidth + (EnemyCount - 1) * EnemyCardGap;
            if (portrait)
                rowRight = rowWidth * 0.5f;
            float enemyY = portrait
                ? heroY + HeroCardHeight * 0.5f + EnemyCardGap + EnemyCardHeight * 0.5f
                : halfHeight - PlateTopMargin - EnemyCardHeight * 0.5f;
            for (int i = 0; i < EnemyCount; i++)
            {
                float enemyX = rowRight - enemyCardWidth * 0.5f -
                    (EnemyCount - 1 - i) * (enemyCardWidth + EnemyCardGap);
                LayoutEnemyCard(enemyCards[i], new Vector2(enemyX, enemyY), enemyCardWidth, EnemyCardHeight);
            }

            ApplyUiScale();
            commandTop = new Vector2(buttonX, top) * uiScale;
            RefreshPortraitCommandLayout();
            // The bands run edge to edge. The top one ends at the title
            // plate's lower edge (above the far railing); the bottom one starts
            // at the highest part below the deck: the command panel or hero
            // card on landscape, the spearman row on a portrait screen.
            float topBandEdge = plate.y - PlateHeight * 0.5f;
            float bottomBandEdge = portrait
                ? heroY + HeroCardHeight * 0.5f + EnemyCardGap + EnemyCardHeight
                : Mathf.Max(list.y + panelHeight * 0.5f, heroY + heroHeight * 0.5f);
            LayoutReservedBand(topBand, topBandEdge * uiScale, halfHeight * uiScale, halfWidth * uiScale);
            LayoutReservedBand(bottomBand, -halfHeight * uiScale, bottomBandEdge * uiScale, halfWidth * uiScale);
            float now = Time.unscaledTime;
            foreach (DamagePopup popup in popups)
                PositionDamagePopup(popup, now);
            SyncNewBadges(now);
        }

        private bool ShouldExpandOpeningCommands() =>
            layoutAspect >= 0.5f && layoutAspect <= 0.65f &&
            tutorial != null && tutorial.IsAttached && tutorial.IsPrepared && tutorial.State.Turn == tutorial.Rules.Initial.Turn &&
            attackButton != null && attackButton.gameObject.activeSelf &&
            retreatButton != null && retreatButton.gameObject.activeSelf &&
            guardButton != null && !guardButton.gameObject.activeSelf &&
            steadyButton != null && !steadyButton.gameObject.activeSelf;

        // Use empty command slots on a compact portrait opener and on defeat.
        // Keep the same panel boundaries, clock, selection and camera.
        private void RefreshPortraitCommandLayout()
        {
            if (attackButton == null || retryButton == null || retreatButton == null)
                return;
            float step = (CommandRowHeight + CommandRowGap) * uiScale;
            bool defeat = portraitLayout && retryButton.gameObject.activeSelf;
            openingCommandsExpanded = !defeat && ShouldExpandOpeningCommands();
            PositionButton(attackButton, commandTop, CommandButtonWidth, CommandRowHeight);
            PositionButton(retryButton, commandTop, CommandButtonWidth, CommandRowHeight);
            if (defeat || openingCommandsExpanded)
            {
                float height = 2f * CommandRowHeight + 1.5f * CommandRowGap;
                float space = 0.25f * CommandRowGap * uiScale;
                PositionButton(defeat ? retryButton : attackButton,
                    commandTop + Vector2.down * (0.5f * step - space), CommandButtonWidth, height);
                PositionButton(retreatButton, commandTop + Vector2.down * (2.5f * step + space),
                    CommandButtonWidth, height);
                return;
            }
            PositionButton(retreatButton, commandTop + Vector2.down * (3f * step),
                CommandButtonWidth, CommandRowHeight);
        }

        // Turns this layout's design positions into canvas positions.
        private void ApplyUiScale()
        {
            float k = uiScale;
            var scale = new Vector3(k, k, 1f);
            void Scale(RectTransform rect)
            {
                if (rect == null)
                    return;
                rect.anchoredPosition *= k;
                rect.localScale = scale;
            }
            Scale(objectivePanel);
            Scale(heading != null ? heading.rectTransform : null);
            Scale(readout != null ? readout.rectTransform : null);
            Scale(shout != null ? shout.rectTransform : null);
            Scale(commandPanel);
            Scale(commandHint != null ? commandHint.rectTransform : null);
            foreach (Button button in new[] { attackButton, retryButton, continueButton, guardButton,
                         steadyButton, retreatButton })
                Scale(button != null ? (RectTransform)button.transform : null);
            foreach (StatusCard card in enemyCards)
                ScaleCard(card);
            ScaleCard(heroCard);
            void ScaleCard(StatusCard card)
            {
                if (card == null || card.Root == null)
                    return;
                card.Home *= k;
                Scale((RectTransform)card.Root.transform);
            }
        }

        private const float BandEdgeThickness = 2f;
        private static readonly Color BandFill = new Color(0.035f, 0.045f, 0.06f, 1f);
        private static readonly Color BandEdge = new Color(0.55f, 0.45f, 0.29f, 1f);

        // An opaque strip with a thin brass line on the edge that faces the
        // world. Not a "panel" by name, so the live skin leaves it plain.
        private RectTransform CreateReservedBand(string objectName, bool top)
        {
            var band = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            band.transform.SetParent(hud.transform, false);
            var rect = (RectTransform)band.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var image = band.GetComponent<Image>();
            image.color = BandFill;
            image.raycastTarget = false;
            var edge = new GameObject(objectName + " edge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            edge.transform.SetParent(band.transform, false);
            var edgeRect = (RectTransform)edge.transform;
            edgeRect.anchorMin = new Vector2(0f, top ? 0f : 1f);
            edgeRect.anchorMax = new Vector2(1f, top ? 0f : 1f);
            edgeRect.pivot = new Vector2(0.5f, top ? 0f : 1f);
            edgeRect.anchoredPosition = Vector2.zero;
            edgeRect.sizeDelta = new Vector2(0f, BandEdgeThickness);
            var edgeImage = edge.GetComponent<Image>();
            edgeImage.color = BandEdge;
            edgeImage.raycastTarget = false;
            return rect;
        }

        // Places a band between two canvas heights, across the whole canvas.
        private static void LayoutReservedBand(RectTransform band, float bottom, float top, float halfWidth)
        {
            if (band == null)
                return;
            float height = Mathf.Max(0f, top - bottom);
            band.anchoredPosition = new Vector2(0f, bottom + height * 0.5f);
            band.sizeDelta = new Vector2(2f * halfWidth, height);
            band.localScale = Vector3.one;
        }

        private static void PositionButton(Button button, Vector2 position, float width, float height)
        {
            if (button == null)
                return;
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = position;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width - 8f);
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height - 4f);
            }
        }

        private Button CreateButton(string objectName, string caption,
            Vector2 position, Action action)
        {
            var buttonObject = new GameObject(objectName,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(hud.transform, false);
            var rect = (RectTransform)buttonObject.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(148f, 52f);
            var image = buttonObject.GetComponent<Image>();
            image.color = Color.white;
            var button = buttonObject.GetComponent<Button>();
            var colors = button.colors;
            // Dark rows; the focused command lights up in brass so the
            // gamepad cursor is obvious against the night bridge.
            colors.normalColor = new Color(0.14f, 0.19f, 0.22f);
            colors.highlightedColor = new Color(0.28f, 0.35f, 0.37f);
            colors.selectedColor = new Color(0.47f, 0.33f, 0.14f);
            colors.pressedColor = new Color(0.78f, 0.62f, 0.32f);
            colors.disabledColor = new Color(0.10f, 0.12f, 0.14f, 0.85f);
            button.colors = colors;
            var buttonOutline = buttonObject.AddComponent<Outline>();
            buttonOutline.effectColor = new Color(0.66f, 0.55f, 0.36f, 0.55f);
            buttonOutline.effectDistance = new Vector2(1f, -1f);
            // One column: up and down move between commands; left and right
            // stay free for the attack target.
            button.navigation = new Navigation { mode = Navigation.Mode.Vertical };
            button.onClick.AddListener(() => action());
            Text label = RpgUiLabels.AddLabel(rect, caption, 18,
                Color.white, Vector2.zero, new Vector2(140f, 36f));
            label.alignment = TextAnchor.MiddleCenter;
            label.font = RpgUiLocalization.PresentationFont(label.font);
            buttonObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(Retreat);
            return button;
        }

        // S00 uses the same live language as the entry screen and trial UI.
        // A locale switch must not leave stale battle captions or unreadable
        // Chinese glyphs while ORK still owns turns, HP and victory.
        private void RefreshLocalizedPresentation()
        {
            if (hud == null)
                return;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            if (heading != null)
            {
                heading.text = Copy(PlayerCopyTitleEnglish, PlayerCopyTitleChinese);
                heading.font = font;
            }
            if (shout != null)
                shout.font = font;
            if (commandHint != null)
                commandHint.font = font;
            forecast?.SetFont(font);
            if (heroCard != null)
                heroCard.Label.font = font;
            foreach (StatusCard card in enemyCards)
            {
                if (card == null)
                    continue;
                card.Label.font = font;
                card.Intent.font = font;
            }
            if (attackButton != null)
                RefreshButtonCaption(attackButton, AttackCaption(), font);
            RefreshButtonCaption(guardButton, RpgUiLocalization.Get("s00.tutorial.command.shield"), font);
            RefreshButtonCaption(steadyButton, RpgUiLocalization.Get("s00.tutorial.command.steady"), font);
            RefreshButtonCaption(retryButton, RpgUiLocalization.Get("s00.bridgehead.command.retry"), font);
            RefreshButtonCaption(continueButton, RpgUiLocalization.Get("s00.bridgehead.command.continue"), font);
            RefreshButtonCaption(retreatButton, RpgUiLocalization.Get("s00.bridgehead.command.leave"), font);
            if (readout != null)
            {
                readout.font = font;
                if (readoutEnglish != null && readoutChinese != null)
                    readout.text = Copy(readoutEnglish, readoutChinese);
                if (BattleInProgress && active)
                    RefreshReadout();
            }
            if (shout != null && victoryPresented)
                shout.text = RpgUiLocalization.Get(LearnedCoverKey);
            foreach (DamagePopup popup in popups)
            {
                if (popup.Label == null)
                    continue;
                // Chinese glyphs need the CJK face even on a plain "-3".
                popup.Label.font = font;
                if (popup.IsBraced)
                    popup.Label.text = FormatDamagePopup(popup.Damage, braced: true);
            }
            intentMarkers?.RefreshFont(font);
            shieldNewBadge?.RefreshLocalized(font);
            steadyNewBadge?.RefreshLocalized(font);

            // The cards and the help line carry localized words as well. The
            // battle loop rewrites them every exchange, but after a defeat
            // (Retry offered) or a victory it has stopped, so a language
            // switch must re-render them here, in the same call.
            RefreshCardCopy();
            RefreshCommandHint();
            RefreshIntentMarkers();
        }

        // Re-renders the cards that are on screen in the current language;
        // a card that is not shown yet stays hidden.
        private void RefreshCardCopy()
        {
            float now = Time.unscaledTime;
            if (heroCard != null && heroCard.Root != null && heroCard.Root.activeSelf &&
                party != null && party.Members.Count > 0)
                UpdateHeroCard(now - heroHitAt < 0.12f);
            bool enemyCardsShown = false;
            foreach (StatusCard card in enemyCards)
                enemyCardsShown |= card != null && card.Root != null && card.Root.activeSelf;
            if (enemyCardsShown)
                UpdateEnemyCards(now);
        }

        private static void RefreshButtonCaption(Button button, string caption, Font font)
        {
            if (button == null)
                return;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label == null)
                return;
            label.font = font;
            label.text = caption;
        }

        private static void SetCaption(Button button, string caption)
        {
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null && label.text != caption)
                label.text = caption;
        }

        private void SetReadout(string english, string chinese)
        {
            readoutEnglish = english;
            readoutChinese = chinese;
            if (readout != null)
                readout.text = Copy(english, chinese);
        }

        private static string Copy(string english, string chinese) =>
            RpgUiLocalization.Language == RpgUiLocalization.Chinese
                ? chinese : english;

        private void OnDestroy()
        {
            Stop();
        }

        private GameObject CreatePanel(string objectName, Vector2 position, Vector2 size,
            Color backgroundColor, Color borderColor)
        {
            var panel = new GameObject(objectName,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            panel.transform.SetParent(hud.transform, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = panel.GetComponent<Image>();
            image.color = backgroundColor;
            image.raycastTarget = false;
            var outline = panel.GetComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return panel;
        }

        private StatusCard CreateStatusCard(string name, Color fillColor, Sprite portraitSprite, bool facingLeft)
        {
            var root = CreatePanel(name, Vector2.zero, Vector2.zero,
                new Color(0.05f, 0.07f, 0.09f, 0.9f), CardBorder);
            // The first Text under the card is its name and HP line.
            Text label = RpgUiLabels.AddLabel(root.transform, string.Empty, 15,
                Ink, Vector2.zero, new Vector2(236f, 20f));
            label.alignment = TextAnchor.MiddleLeft;

            Image portrait = CreatePortrait(root.transform, name, portraitSprite, facingLeft, new Vector2(28f, 42f));
            CreateBar(root.transform, name, fillColor, out RectTransform trackRect,
                out RectTransform lagRect, out RectTransform fillRect);
            root.SetActive(false);
            return new StatusCard
            {
                Root = root, Panel = root.GetComponent<Image>(), Border = root.GetComponent<Outline>(),
                Label = label, Track = trackRect, Fill = fillRect, Lag = lagRect, Portrait = portrait,
            };
        }

        // A compact spearman card: name and HP on the first line, this
        // turn's intent with its number (or Reeling / Down) on the second,
        // and an HP bar. Clicking it picks the attack target.
        private StatusCard CreateEnemyCard(int enemyIndex, Sprite portraitSprite)
        {
            string name = "S00 enemy card " + enemyIndex;
            var root = CreatePanel(name, Vector2.zero, Vector2.zero,
                new Color(0.05f, 0.07f, 0.09f, 0.9f), CardBorder);
            Text label = RpgUiLabels.AddLabel(root.transform, string.Empty, CardTextSize,
                Ink, Vector2.zero, new Vector2(118f, 18f));
            label.gameObject.name = name + " name";
            label.alignment = TextAnchor.MiddleLeft;
            Text intent = RpgUiLabels.AddLabel(root.transform, string.Empty, CardTextSize,
                Threat, Vector2.zero, new Vector2(118f, 18f));
            intent.gameObject.name = name + " intent";
            intent.alignment = TextAnchor.MiddleLeft;
            Image portrait = CreatePortrait(root.transform, name, portraitSprite, true, new Vector2(20f, 30f));
            CreateBar(root.transform, name, new Color(0.84f, 0.42f, 0.33f), out RectTransform trackRect,
                out RectTransform lagRect, out RectTransform fillRect);

            Image panelImage = root.GetComponent<Image>();
            panelImage.raycastTarget = true;
            var pick = root.AddComponent<Button>();
            pick.transition = Selectable.Transition.None;
            // Not a focus stop: gamepads pick targets with left / right on Attack.
            pick.navigation = new Navigation { mode = Navigation.Mode.None };
            int index = enemyIndex;
            pick.onClick.AddListener(() => SelectTarget(index));
            root.SetActive(false);
            return new StatusCard
            {
                Root = root, Panel = panelImage, Border = root.GetComponent<Outline>(),
                Label = label, Intent = intent, Track = trackRect, Fill = fillRect, Lag = lagRect,
                Portrait = portrait,
            };
        }

        private static Image CreatePortrait(Transform parent, string name, Sprite sprite, bool facingLeft, Vector2 size)
        {
            var portraitObject = new GameObject(name + " portrait", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            portraitObject.transform.SetParent(parent, false);
            Image portrait = portraitObject.GetComponent<Image>();
            portrait.sprite = sprite;
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            portrait.enabled = sprite != null;
            portrait.rectTransform.sizeDelta = size;
            portrait.rectTransform.localScale = new Vector3(facingLeft ? -1f : 1f, 1f, 1f);
            return portrait;
        }

        private static void CreateBar(Transform parent, string name, Color fillColor,
            out RectTransform trackRect, out RectTransform lagRect, out RectTransform fillRect)
        {
            var track = new GameObject(name + " track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(parent, false);
            trackRect = (RectTransform)track.transform;
            track.GetComponent<Image>().color = new Color(0.16f, 0.18f, 0.21f);
            track.GetComponent<Image>().raycastTarget = false;

            // A pale bar trails the fill so a hit reads as a chunk lost.
            var lag = new GameObject(name + " lag", typeof(RectTransform), typeof(Image));
            lag.transform.SetParent(track.transform, false);
            lagRect = (RectTransform)lag.transform;
            lagRect.anchorMin = lagRect.anchorMax = new Vector2(0f, 0.5f);
            lagRect.pivot = new Vector2(0f, 0.5f);
            lagRect.anchoredPosition = Vector2.zero;
            lagRect.sizeDelta = new Vector2(0f, 8f);
            lag.GetComponent<Image>().color = new Color(0.95f, 0.88f, 0.70f, 0.85f);
            lag.GetComponent<Image>().raycastTarget = false;

            var fill = new GameObject(name + " fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            fillRect = (RectTransform)fill.transform;
            fillRect.anchorMin = fillRect.anchorMax = new Vector2(0f, 0.5f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.anchoredPosition = Vector2.zero;
            fillRect.sizeDelta = new Vector2(0f, 8f);
            fill.GetComponent<Image>().color = fillColor;
            fill.GetComponent<Image>().raycastTarget = false;
        }

        private static void LayoutStatusCard(StatusCard card, Vector2 position, float width,
            float height = HeroCardHeight)
        {
            if (card == null)
                return;
            RectTransform rect = (RectTransform)card.Root.transform;
            card.Home = position;
            card.Width = width;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, height);
            // A tall card (landscape, beside the command panel) shows the
            // hero at twice the size, with larger HP text and a thicker bar,
            // all centred on the card's middle.
            bool tall = height >= TallHeroCardHeight;
            float portraitScale = tall ? 2f : 1f;
            float textLeft = card.Portrait.enabled ? (tall ? 84f : 44f) : 10f;
            float textWidth = width - textLeft - 10f;
            float barHeight = tall ? 12f : 8f;
            card.Portrait.rectTransform.sizeDelta = new Vector2(28f, 42f) * portraitScale;
            card.Portrait.rectTransform.anchoredPosition = new Vector2(-width * 0.5f + (tall ? 42f : 24f), 0f);
            card.Label.fontSize = tall ? 18 : 15;
            card.Label.rectTransform.sizeDelta = new Vector2(textWidth, tall ? 26f : 22f);
            card.Label.rectTransform.anchoredPosition = new Vector2(-width * 0.5f + textLeft + textWidth * 0.5f,
                tall ? 14f : 11f);
            card.Track.sizeDelta = new Vector2(textWidth, barHeight + 2f);
            card.Track.anchoredPosition = new Vector2(-width * 0.5f + textLeft + textWidth * 0.5f,
                tall ? -14f : -12f);
            card.Fill.sizeDelta = new Vector2(card.Fill.sizeDelta.x, barHeight);
            card.Lag.sizeDelta = new Vector2(card.Lag.sizeDelta.x, barHeight);
            ReflowBar(card);
        }

        private static void LayoutEnemyCard(StatusCard card, Vector2 position, float width, float height)
        {
            if (card == null)
                return;
            RectTransform rect = (RectTransform)card.Root.transform;
            card.Home = position;
            card.Width = width;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, height);
            // Reserve the portrait gutter even if the sprite is unavailable.
            float textLeft = EnemyCardTextLeft;
            float textWidth = width - textLeft - 8f;
            float textCenter = -width * 0.5f + textLeft + textWidth * 0.5f;
            // The intent line and the bar stop short of the damage gutter.
            float lowerWidth = width - textLeft - EnemyPopupGutter;
            float lowerCenter = -width * 0.5f + textLeft + lowerWidth * 0.5f;
            card.Portrait.rectTransform.anchoredPosition = new Vector2(-width * 0.5f + 15f, 0f);
            // On the narrowest (already enlarged) portrait cards, leave
            // room for "Spear 2  10/10" and "Winding up" beside the popup.
            card.Label.fontSize = textWidth < 100f ? 13 : CardTextSize;
            card.Intent.fontSize = lowerWidth < 82f ? 12 : CardTextSize;
            card.Label.rectTransform.sizeDelta = new Vector2(textWidth, 20f);
            card.Label.rectTransform.anchoredPosition = new Vector2(textCenter, height * 0.5f - 10f);
            card.Intent.rectTransform.sizeDelta = new Vector2(lowerWidth, 20f);
            card.Intent.rectTransform.anchoredPosition = new Vector2(lowerCenter, height * 0.5f - 28f);
            card.Track.sizeDelta = new Vector2(lowerWidth, 8f);
            card.Track.anchoredPosition = new Vector2(lowerCenter, -height * 0.5f + 8f);
            ReflowBar(card);
        }

        private void UpdateHeroCard(bool hit)
        {
            if (heroCard == null || party == null)
                return;
            Combatant hero = party.Members[0];
            int hp = Hp(hero);
            int max = MaxHp(hero);
            heroCard.Root.SetActive(true);
            heroCard.Label.text = $"{RpgUiLocalization.Get("s00.bridgehead.card.hero")}  {hp}/{max}";
            heroCard.Label.color = hit ? new Color(1f, 0.58f, 0.45f) : Ink;
            SetBar(heroCard, hp, max, down: hp <= 0);
            heroCard.Portrait.color = hit ? new Color(1f, 0.55f, 0.5f) : Color.white;
        }

        private void UpdateEnemyCards(float now)
        {
            if (tutorial == null || !tutorial.IsAttached)
                return;
            S00TutorialActionKind kind = PreviewKind();
            for (int i = 0; i < EnemyCount; i++)
            {
                StatusCard card = enemyCards[i];
                if (card == null)
                    continue;
                Combatant enemy = tutorial.Enemy(i);
                int hp = Hp(enemy);
                int max = MaxHp(enemy);
                bool down = enemy == null || enemy.Status.IsDead || hp <= 0;
                bool hit = now - enemyHitAt[i] < 0.12f;
                bool targeted = !down && i == attackTarget && commandsShown;
                card.Root.SetActive(true);
                card.Label.text = $"{EnemyName(i)}  {hp}/{max}";
                card.Label.color = down ? Muted : hit ? new Color(1f, 0.58f, 0.45f) : Ink;
                card.Intent.text = down ? RpgUiLocalization.Get("s00.tutorial.intent.down") : IntentLabel(i, kind);
                card.Intent.color = down ? Muted : IntentThreatens(i, kind) ? Threat : Brass;
                bool acting = !down && IsEnemyActing(i, now);
                card.Border.effectColor = acting ? ActingBorder : targeted ? TargetBorder : CardBorder;
                card.Border.effectDistance = acting || targeted ? new Vector2(2f, -2f) : new Vector2(1.5f, -1.5f);
                card.Portrait.color = down ? new Color(0.4f, 0.4f, 0.4f, 0.6f)
                    : hit ? new Color(1f, 0.55f, 0.5f) : Color.white;
                SetBar(card, hp, max, down);
            }
        }

        // The intent numbers follow the focused command (or the command
        // already given this turn): Shield shows reduced thrusts, Steady a
        // harmless sway.
        private S00TutorialActionKind PreviewKind()
        {
            S00TutorialAction? committed = tutorial?.CommittedAction;
            if (committed.HasValue)
                return committed.Value.Kind;
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (guardButton != null && selected == guardButton.gameObject)
                return S00TutorialActionKind.Shield;
            if (steadyButton != null && selected == steadyButton.gameObject)
                return S00TutorialActionKind.Steady;
            return S00TutorialActionKind.Attack;
        }

        private string IntentLabel(int enemyIndex, S00TutorialActionKind kind)
        {
            if (tutorial.State.IsOffBalance(enemyIndex))
                return RpgUiLocalization.Get("s00.tutorial.intent.off_balance");
            S00TutorialIntent intent = tutorial.Intents[enemyIndex];
            int damage = tutorial.Rules.IncomingDamage(intent, kind, out _);
            return LocalizedIntentLabel(intent, damage, RpgUiLocalization.Language);
        }

        private static string TurnReadout(string hintKey, S00TutorialEnemyResolution? acting, string language)
        {
            if (!acting.HasValue)
                return RpgUiLocalization.Get(hintKey, language);

            S00TutorialEnemyResolution action = acting.Value;
            string enemy = string.Format(RpgUiLocalization.Get("s00.tutorial.card.enemy", language),
                action.EnemyIndex + 1);
            return string.Format(RpgUiLocalization.Get("battle.s00.extra.turn_readout", language),
                enemy, LocalizedIntentLabel(action.Intent, action.DamageDealt, language));
        }

        private static string LocalizedIntentLabel(S00TutorialIntent intent, int damage, string language)
        {
            switch (intent)
            {
                case S00TutorialIntent.Advance:
                    return RpgUiLocalization.Get("s00.tutorial.intent.advance", language);
                case S00TutorialIntent.Brace:
                    return RpgUiLocalization.Get("s00.tutorial.intent.brace", language);
                case S00TutorialIntent.Thrust:
                    return string.Format(RpgUiLocalization.Get("s00.tutorial.intent.thrust", language), damage);
                case S00TutorialIntent.Heavy:
                    return string.Format(RpgUiLocalization.Get("s00.tutorial.intent.heavy", language), damage);
                case S00TutorialIntent.Sway:
                    return string.Format(RpgUiLocalization.Get("s00.tutorial.intent.sway", language), damage);
                default:
                    return RpgUiLocalization.Get("s00.tutorial.intent.down", language);
            }
        }

        private bool IntentThreatens(int enemyIndex, S00TutorialActionKind kind) =>
            !tutorial.State.IsOffBalance(enemyIndex) &&
            tutorial.Rules.IncomingDamage(tutorial.Intents[enemyIndex], kind, out _) > 0;

        private static void SetBar(StatusCard card, int hp, int max, bool down = false)
        {
            float fraction = down ? 0f : Mathf.Clamp01((float)hp / Mathf.Max(1, max));
            card.FillFraction = fraction;
            // A down card must not still look alive while the pale damage trail decays.
            if (down || fraction > card.LagFraction)
                card.LagFraction = fraction;
            ReflowBar(card);
        }

        // Sizes the fill and the pale trail from their fractions of the
        // track, so a card resized by a new layout never draws its bar past
        // the track (the widths were absolute before).
        private static void ReflowBar(StatusCard card)
        {
            if (card?.Track == null || card.Fill == null || card.Lag == null)
                return;
            float width = card.Track.sizeDelta.x;
            float height = card.Fill.sizeDelta.y > 0f ? card.Fill.sizeDelta.y : 8f;
            card.Fill.sizeDelta = new Vector2(width * Mathf.Clamp01(card.FillFraction), height);
            card.Lag.sizeDelta = new Vector2(width * Mathf.Clamp01(card.LagFraction),
                card.Lag.sizeDelta.y > 0f ? card.Lag.sizeDelta.y : height);
        }

        private void ShowHit(StatusCard card, int damage, bool braced, bool hero)
        {
            if (hud == null || card == null || damage <= 0)
                return;
            float now = Time.unscaledTime;
            card.ShakeUntil = now + ShakeSeconds;
            Text label = RpgUiLabels.AddLabel(hero ? hud.transform : card.Root.transform,
                FormatDamagePopup(damage, braced), hero ? (braced ? 18 : 22) : EnemyPopupTextSize,
                hero ? new Color(1f, 0.62f, 0.5f) : new Color(1f, 0.92f, 0.62f),
                Vector2.zero, hero ? new Vector2(200f, 30f) : new Vector2(EnemyPopupWidth, EnemyPopupHeight));
            if (!hero)
            {
                // The line is taller than the 20 px gutter; let it overflow
                // the rect vertically instead of being dropped.
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            if (!hero && damage >= 10)
            {
                // Best fit shrinks a two-digit number into the gutter rect.
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = EnemyPopupTextSize;
            }
            label.gameObject.name = "S00 damage popup";
            label.rectTransform.localScale = new Vector3(uiScale, uiScale, 1f);
            label.font = RpgUiLocalization.PresentationFont(label.font);
            var shadow = label.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            var popup = new DamagePopup
            {
                Label = label, SourceCard = card, IsHero = hero,
                IsBraced = braced, Damage = damage, BornAt = now
            };
            popups.Add(popup);
            PositionDamagePopup(popup, now);
        }

        private static string FormatDamagePopup(int damage, bool braced) =>
            braced ? RpgUiLocalization.Get("battle.s00.braced") + " -" + damage : "-" + damage;

        private void PositionDamagePopup(DamagePopup popup, float now)
        {
            if (popup.Label == null || popup.SourceCard == null)
                return;
            StatusCard card = popup.SourceCard;
            float t = Mathf.Clamp01((now - popup.BornAt) / PopupSeconds);
            float rise = 1f - (1f - t) * (1f - t);
            if (!popup.IsHero)
            {
                // Inherit the struck card's reflow, shake and scale. The cue
                // rises in the lower-right gutter, beside the HP bar and under
                // the name line, inside the card in every layout.
                popup.Label.rectTransform.localScale = Vector3.one;
                popup.Label.rectTransform.anchoredPosition = new Vector2(
                    card.Width * 0.5f - EnemyCardRightPad - EnemyPopupWidth * 0.5f,
                    EnemyPopupLowY + EnemyPopupRise * rise);
                return;
            }
            float k = card.Root != null ? card.Root.transform.localScale.x : 1f;
            // The hero's number rises above a short hero card. On a portrait
            // screen the spearman row stands right on top of that card, so
            // the number starts above the row instead, over the water.
            Vector2 heroOffset = portraitLayout
                ? new Vector2(0f, HeroCardHeight * 0.5f + EnemyCardGap + EnemyCardHeight + EnemyCardGap + 12f)
                : heroCardHeight >= TallHeroCardHeight
                    // Inside the tall card, above its name line: above the
                    // card would be over the bridge deck.
                    ? new Vector2(0f, heroCardHeight * 0.5f - 40f)
                    : new Vector2(0f, 44f);
            popup.Label.rectTransform.localScale = new Vector3(k, k, 1f);
            popup.Label.rectTransform.anchoredPosition = card.Home + k * heroOffset + new Vector2(0f, k * 30f * rise);
        }

        private void AnimateFeedback(float now)
        {
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                DamagePopup popup = popups[i];
                float t = (now - popup.BornAt) / PopupSeconds;
                if (popup.Label == null || t >= 1f)
                {
                    if (popup.Label != null)
                        Destroy(popup.Label.gameObject);
                    popups.RemoveAt(i);
                    continue;
                }
                PositionDamagePopup(popup, now);
                Color color = popup.Label.color;
                color.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                popup.Label.color = color;
            }
            AnimateCard(heroCard, now);
            foreach (StatusCard card in enemyCards)
                AnimateCard(card, now);
            SyncNewBadges(now);
            RefreshCommandHint();
        }

        private static void AnimateCard(StatusCard card, float now)
        {
            if (card == null || card.Root == null)
                return;
            var rect = (RectTransform)card.Root.transform;
            float left = card.ShakeUntil - now;
            rect.anchoredPosition = left > 0f
                ? card.Home + new Vector2(Mathf.Round(Mathf.Sin(now * 70f) * 4f * left / ShakeSeconds), 0f)
                : card.Home;
            // The pale lag bar catches up with the HP fill.
            float target = card.Track.sizeDelta.x > 0f
                ? card.FillFraction : card.LagFraction;
            if (card.LagFraction > target)
            {
                card.LagFraction = Mathf.Max(target, card.LagFraction - Time.unscaledDeltaTime * 0.8f);
                card.Lag.sizeDelta = new Vector2(card.Track.sizeDelta.x * card.LagFraction, card.Lag.sizeDelta.y);
            }
        }

        // One line under the cursor says what the focused command does and,
        // for a legal command, how much damage the hero takes this turn.
        private void RefreshCommandHint()
        {
            if (commandHint == null)
                return;
            GameObject selected = EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject : null;
            string hint = string.Empty;
            if (selected == null)
                forecast?.Hide();
            else if (selected == attackButton?.gameObject)
                hint = CommandHint(S00TutorialAction.Attack(attackTarget));
            else if (selected == guardButton?.gameObject)
                hint = CommandHint(S00TutorialAction.Shield);
            else if (selected == steadyButton?.gameObject)
                hint = CommandHint(S00TutorialAction.Steady);
            else
            {
                forecast?.Hide();
                if (selected == retreatButton?.gameObject)
                    hint = RpgUiLocalization.Get("battle.s00.hint.leave");
                else if (selected == retryButton?.gameObject)
                    hint = RpgUiLocalization.Get("s00.tutorial.help.retry");
                else if (selected == continueButton?.gameObject)
                    hint = RpgUiLocalization.Get("battle.s00.hint.continue");
            }
            hint = BreakAfterCjkClauses(hint);
            if (commandHint.text != hint)
                commandHint.text = hint;
        }

        /// <summary>
        /// The help column is narrow, and legacy Text wraps between any two
        /// CJK glyphs, so a closing mark could start a line. Ending each
        /// Chinese clause with a line break keeps every line short and never
        /// leaves "，" or "。" at a line start. English text has no full-width
        /// marks and is returned unchanged.
        /// </summary>
        public static string BreakAfterCjkClauses(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            var builder = new System.Text.StringBuilder(text.Length + 8);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                builder.Append(c);
                if ((c == '，' || c == '。' || c == '！' || c == '？') && i + 1 < text.Length)
                {
                    while (i + 1 < text.Length && text[i + 1] == ' ')
                        i++;
                    if (i + 1 < text.Length && text[i + 1] != '\n')
                        builder.Append('\n');
                }
            }
            return builder.ToString();
        }

        private string CommandHint(S00TutorialAction action)
        {
            if (tutorial == null || !tutorial.IsPrepared || tuning == null)
            {
                forecast?.Hide();
                return string.Empty;
            }
            S00BridgeheadTutorialRules rules = tutorial.Rules;
            S00TutorialState state = tutorial.State;
            string help;
            Sprite pose;
            switch (action.Kind)
            {
                case S00TutorialActionKind.Shield:
                    pose = art?.S00PlayerHold;
                    help = string.Format(RpgUiLocalization.Get("s00.tutorial.help.shield"), tuning.ShieldReduction);
                    break;
                case S00TutorialActionKind.Steady:
                    pose = art?.SpareRescueRope;
                    help = RpgUiLocalization.Get("s00.tutorial.help.steady");
                    break;
                default:
                    pose = art?.S00PlayerSlash;
                    int dealt = tuning.HeroAttack +
                        (action.Target >= 0 && state.IsOffBalance(action.Target) ? tuning.OffBalanceBonus : 0);
                    help = string.Format(RpgUiLocalization.Get("s00.tutorial.help.attack"), dealt);
                    break;
            }
            if (CanAct(action))
                forecast?.Show(pose, state.HeroHp, rules.HeroMaxHp, rules.PreviewDamage(state, action));
            else
                forecast?.Hide();
            return help;
        }
    }
}
