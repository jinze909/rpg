using System;
using System.Collections;
using System.Collections.Generic;
using GamingIsLove.ORKFramework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Runs the solo S00 defence using ORK actions and the existing bridge sprites.
    /// </summary>
    public sealed class WhitewaterDefenseEncounter : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.87f, 0.90f, 0.88f);
        private static readonly Color Brass = new Color(0.91f, 0.72f, 0.40f);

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
        private const string PlayerCopyVictoryEnglish = "The bridgehead is held. Shen Li is still by the strained cable.";
        private const string PlayerCopyVictoryChinese = "桥头守住了。沈砾还守在绷紧的缆索旁。";

        private OrkPartyBridge party;
        private Canvas hud;
        private Text heading;
        private Text readout;
        private string readoutEnglish;
        private string readoutChinese;
        private Button attackButton;
        private Button guardButton;
        private Button retryButton;
        private Button continueButton;
        private Button retreatButton;
        private Coroutine encounterRoutine;
        private Action<bool> onCompleted;
        private Action restoreEnemyPrefabRule;
        private bool active;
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
        private float layoutAspect = -1f;
        private Vector2Int layoutScreen;
        private sealed class StatusCard
        {
            public GameObject Root;
            public Text Label;
            public RectTransform Track;
            public RectTransform Fill;
        }

        private StatusCard heroCard;
        private StatusCard enemyCard;
        private RectTransform objectivePanel;
        private RectTransform commandPanel;
        private List<Combatant> originalBattleMembers;
        private (int Current, int Maximum) originalHeroHealth;
        private (int Current, int Maximum) originalEnemyHealth;
        private const int BridgeHeroHealth = 5;
        private const int BridgeEnemyHealth = 3;
        private WhitewaterPrelude stage;
        private float commandReadyAt;
        private float guardStartedAt = float.NegativeInfinity;
        private float heroAttackAt = float.NegativeInfinity;
        private float enemyAttackAt = float.NegativeInfinity;
        private int previousHeroHp;
        private int previousEnemyHp;
        private float heroHitAt = float.NegativeInfinity;
        private float enemyHitAt = float.NegativeInfinity;
        private const float ExchangeSeconds = 0.34f;
        public bool IsActive => active;
        public string LastStopReason { get; private set; }
        public bool IsReady => party != null && party.IsReady;
        public bool BattleInProgress => party != null && party.BattleInProgress;
        public bool CanAttack => party != null && Time.unscaledTime >= commandReadyAt &&
            party.ReadyBaseAttackerIndex == 0;
        public bool CanGuard => party != null && Time.unscaledTime >= commandReadyAt &&
            party.CanGuard(0);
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
            SoundwellUiLocalization.Changed += RefreshLocalizedPresentation;
        }

        private void OnDisable()
        {
            SoundwellUiLocalization.Changed -= RefreshLocalizedPresentation;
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

            onCompleted = completed;
            stage = bridgeStage;
            active = true;
            LastStopReason = null;
            retryArmed = false;
            SoundwellInputAdapter.SetUiContext();
            BuildHud();
            if (!party.enabled)
                party.enabled = true;
            encounterRoutine = StartCoroutine(StartEncounter());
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

        private IEnumerator StartEncounter()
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

            WatchSoloBattle();
            KeepEnemySceneObjectForDuel();
            if (!party.TryStartDirectEncounter())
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
                    ShowRetry(PlayerCopyDefeatEnglish,
                        PlayerCopyDefeatChinese, true);
                    yield break;
                }

                RefreshReadout();
                yield return null;
            }
        }

        private void KeepEnemySceneObjectForDuel()
        {
            // ORK may destroy the prefab root of a registered scene combatant.
            // In Bootstrap that root also owns the bridge and its confirmation HUD.
            // Retain the object, not the fighter: HP, removal and victory remain ORK's.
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

        private void WatchSoloBattle()
        {
            Combatant hero = party.Members[0];
            Combatant enemy = party.Beast;
            if (originalBattleMembers == null)
            {
                originalBattleMembers = new List<Combatant>(party.PlayerGroup.GetBattle());
                party.PlayerGroup.SetBattleGroup(new List<Combatant> { hero }, false);
                originalHeroHealth = ReadHealth(hero);
                originalEnemyHealth = ReadHealth(enemy);
                hero.Events.CurrentActionChangedSimple += OnHeroActionChanged;
                enemy.Events.CurrentActionChangedSimple += OnEnemyActionChanged;
            }

            // The shared prototype starts at one HP. A short solo exchange
            // needs room for a defence and a few attacks before it can end.
            SetHealth(hero, BridgeHeroHealth, BridgeHeroHealth);
            SetHealth(enemy, BridgeEnemyHealth, BridgeEnemyHealth);
            previousHeroHp = BridgeHeroHealth;
            previousEnemyHp = BridgeEnemyHealth;
            commandReadyAt = 0f;
            commandFocusAfterExchange = attackButton;
            heroAttackAt = enemyAttackAt = guardStartedAt = float.NegativeInfinity;
            heroHitAt = enemyHitAt = float.NegativeInfinity;
            stage?.PresentDefenseExchange(0f, 0f, false, false, false, false, false);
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

        private void OnHeroActionChanged()
        {
            BaseAction action = party.Members[0].Actions.Current;
            if (action == null)
                return;
            if (action.IsType(ActionType.Attack) || action.IsType(ActionType.Ability))
                heroAttackAt = Time.unscaledTime;
            if (action.IsType(ActionType.Defend))
                guardStartedAt = Time.unscaledTime;
        }

        private void OnEnemyActionChanged()
        {
            BaseAction action = party.Beast.Actions.Current;
            if (action != null && (action.IsType(ActionType.Attack) || action.IsType(ActionType.Ability)))
                enemyAttackAt = Time.unscaledTime;
        }

        private void PresentExchange()
        {
            int heroHp = party.Members[0].Status[OrkPartyBridge.HealthStatusIndex].GetValue();
            int enemyHp = party.Beast.Status[OrkPartyBridge.HealthStatusIndex].GetValue();
            float now = Time.unscaledTime;
            if (heroHp < previousHeroHp)
                heroHitAt = now;
            if (enemyHp < previousEnemyHp)
                enemyHitAt = now;
            if (heroHp < previousHeroHp || enemyHp < previousEnemyHp)
                stage?.PlayDefenseContact(now - guardStartedAt < ExchangeSeconds && heroHp < previousHeroHp);
            previousHeroHp = heroHp;
            previousEnemyHp = enemyHp;
            stage?.PresentDefenseExchange(ActionReach(now - heroAttackAt), ActionReach(now - enemyAttackAt),
                party.Members[0].Battle.Defending || now - guardStartedAt < ExchangeSeconds,
                now - heroHitAt < 0.12f, now - enemyHitAt < 0.12f,
                party.Beast.Status.IsDead && now - enemyHitAt >= 0.12f,
                party.Members[0].Status.IsDead && now - heroHitAt >= 0.12f);
            UpdateStatusCard(heroCard, party.Members[0], Copy("YOU", "你"), now - heroHitAt < 0.12f);
            UpdateStatusCard(enemyCard, party.Beast, Copy("SPEARMEN", "持矛小队"), now - enemyHitAt < 0.12f);
        }

        private static float ActionReach(float elapsed)
        {
            if (elapsed < 0f || elapsed >= ExchangeSeconds)
                return 0f;
            // The ORK action has already started; show contact first and recover.
            return 1f - elapsed / ExchangeSeconds;
        }

        public bool TryAttack()
        {
            if (!active || !CanAttack || !party.TryAttackBeast())
                return false;
            RememberCommandFocus(attackButton);
            return true;
        }

        public bool TryGuard()
        {
            if (!active || !CanGuard || !party.TryGuard())
                return false;
            RememberCommandFocus(guardButton);
            return true;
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
            retreatButton.interactable = false;
            if (EventSystem.current?.currentSelectedGameObject == command.gameObject)
                commandFocusAfterExchange = command;
        }

        private void RefreshReadout()
        {
            bool heroReady = party.ChoosingRescuerIndex == 0;
            bool enemyStriking = Time.unscaledTime - enemyAttackAt < ExchangeSeconds;
            SetReadout(
                enemyStriking ? "The spear line thrusts." :
                    heroReady ? "Hold the crossing. Strike or brace for the next thrust." :
                    "Shen Li is working the cable.",
                enemyStriking ? "矛尖刺了过来。" :
                    heroReady ? "守住渡口。出手攻击，或防住下一次突刺。" :
                    "沈砾正在处理缆索。");

            attackButton.interactable = CanAttack;
            guardButton.interactable = CanGuard;
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
                return;

            if (commandFocusAfterExchange != null)
            {
                GameObject selected = eventSystem.currentSelectedGameObject;
                if (selected != retreatButton.gameObject &&
                    selected != commandFocusAfterExchange.gameObject && selected != null)
                    commandFocusAfterExchange = null;
                else if (commandFocusAfterExchange.IsInteractable())
                {
                    eventSystem.SetSelectedGameObject(commandFocusAfterExchange.gameObject);
                    commandFocusAfterExchange = null;
                    return;
                }
                else
                {
                    // Between turns, do not automatically hand the accepted
                    // command's focus to Leave. Cancel and pointer input are
                    // available once the original Submit has been released.
                    return;
                }
            }

            // Do not move a held combat Submit onto the escape button.
            if (commandSubmitFence)
                return;

            Button candidate = ChooseAvailableActionFocus(
                eventSystem.currentSelectedGameObject, attackButton, guardButton, retreatButton);
            if (candidate != null)
                eventSystem.SetSelectedGameObject(candidate.gameObject);
        }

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
        // RefreshReadout enables each command only when ORK permits it.
        private static void DisableActionsUntilOrkReady(Button attack, Button guard)
        {
            if (attack != null)
                attack.interactable = false;
            if (guard != null)
                guard.interactable = false;
        }

        private void ShowRetry(string english, string chinese, bool canRetry)
        {
            retryArmed = canRetry;
            victoryArmed = false;
            victoryPresented = false;
            retreatButton.interactable = true;
            SetReadout(english, chinese);
            attackButton.gameObject.SetActive(false);
            guardButton.gameObject.SetActive(false);
            retryButton.gameObject.SetActive(canRetry);
            continueButton.gameObject.SetActive(false);
            retreatButton.gameObject.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(
                canRetry ? retryButton.gameObject : retreatButton.gameObject);
        }

        private void ShowVictory()
        {
            if (!active || victoryPresented || party == null || !party.EncounterWon)
                return;
            victoryPresented = true;
            retryArmed = false;
            victoryArmed = false;
            victoryShownFrame = Time.frameCount;
            SetReadout(PlayerCopyVictoryEnglish,
                PlayerCopyVictoryChinese);
            attackButton.gameObject.SetActive(false);
            guardButton.gameObject.SetActive(false);
            retryButton.gameObject.SetActive(false);
            continueButton.interactable = false;
            continueButton.gameObject.SetActive(true);
            retreatButton.interactable = false;
            retreatButton.gameObject.SetActive(true);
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
            attackButton.gameObject.SetActive(true);
            guardButton.gameObject.SetActive(true);
            DisableActionsUntilOrkReady(attackButton, guardButton);
            retryButton.gameObject.SetActive(false);
            continueButton.gameObject.SetActive(false);
            // Retry is hidden now: keep a selectable escape while ORK restarts.
            EventSystem.current?.SetSelectedGameObject(retreatButton.gameObject);
            encounterRoutine = StartCoroutine(StartEncounter());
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
                    (party.EncounterWon || (party.BattleStarted && party.Beast != null &&
                        party.Beast.Status.IsDead))))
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
                LastStopReason = reason;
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
            if (originalBattleMembers != null)
            {
                party.Members[0].Events.CurrentActionChangedSimple -= OnHeroActionChanged;
                party.Beast.Events.CurrentActionChangedSimple -= OnEnemyActionChanged;
            }
            if (party != null && party.BattleStarted)
                party.ResetEncounter();
            RestoreEnemyPrefabRule();
            if (originalBattleMembers != null)
            {
                if (ORK.Initialized)
                {
                    party.PlayerGroup.SetBattleGroup(originalBattleMembers, false);
                    SetHealth(party.Members[0], originalHeroHealth.Current, originalHeroHealth.Maximum);
                    SetHealth(party.Beast, originalEnemyHealth.Current, originalEnemyHealth.Maximum);
                }
                originalBattleMembers = null;
            }
            stage = null;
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
                SoundwellUiTheme.SafeDestroyCanvas(retiringHud.gameObject);
            }
            onCompleted = null;
        }

        private void BuildHud()
        {
            hud = new GameObject("S00 ORK bridgehead defence HUD",
                typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            hud.transform.SetParent(transform, false);
            hud.renderMode = RenderMode.ScreenSpaceOverlay;
            hud.sortingOrder = 100;
            var scaler = hud.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            scaler.matchWidthOrHeight = 0.5f;
            hud.gameObject.AddComponent<GraphicRaycaster>();

            Color panel = new Color(0.06f, 0.08f, 0.11f, 0.96f);
            Color border = new Color(0.46f, 0.41f, 0.32f, 0.98f);
            objectivePanel = (RectTransform)CreatePanel("S00 bridgehead objective", Vector2.zero,
                Vector2.zero, panel, border).transform;
            heading = SoundwellView.AddLabel(hud.transform,
                Copy(PlayerCopyTitleEnglish, PlayerCopyTitleChinese), 19,
                Brass, Vector2.zero, new Vector2(820f, 28f));
            readout = SoundwellView.AddLabel(hud.transform,
                Copy(PlayerCopyPreparingEnglish, PlayerCopyPreparingChinese),
                16, Ink, Vector2.zero, new Vector2(820f, 28f));
            readout.gameObject.name = "S00 bridge defence readout";
            readout.resizeTextForBestFit = true;
            readout.resizeTextMinSize = 12;
            readout.resizeTextMaxSize = 16;
            heroCard = CreateStatusCard("S00 hero health", new Color(0.38f, 0.75f, 0.54f));
            enemyCard = CreateStatusCard("S00 enemy health", new Color(0.84f, 0.42f, 0.33f));
            commandPanel = (RectTransform)CreatePanel("S00 battle command bar", Vector2.zero,
                Vector2.zero, panel, border).transform;

            attackButton = CreateButton("S00 ORK attack", Copy("Attack", "攻击"),
                new Vector2(-320f, -190f), () => TryAttack());
            guardButton = CreateButton("S00 ORK guard", Copy("Guard", "防御"),
                new Vector2(-160f, -190f), () => TryGuard());
            retryButton = CreateButton("S00 ORK retry", Copy("Retry", "重试"),
                new Vector2(0f, -190f), Retry);
            continueButton = CreateButton("S00 ORK continue", Copy("Continue", "继续"),
                new Vector2(0f, -190f), Continue);
            retreatButton = CreateButton("S00 ORK retreat", Copy("Leave", "离开"),
                new Vector2(320f, -190f), Retreat);
            retryButton.gameObject.SetActive(false);
            continueButton.gameObject.SetActive(false);
            DisableActionsUntilOrkReady(attackButton, guardButton);

            // Before the first ORK chooser, Attack and Guard cannot execute.
            // Do not focus a disabled action and trap gamepad users.
            EventSystem eventSystem = SoundwellInputAdapter.EnsureEventSystem(transform);
            eventSystem?.SetSelectedGameObject(retreatButton.gameObject);
            RefreshLocalizedPresentation();
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
        }

        private void LateUpdate()
        {
            if (hud == null)
                return;
            // Observe the same native result even if the encounter coroutine is
            // between presentation frames. ShowVictory is idempotent.
            if (active && !victoryPresented && party != null && party.EncounterWon)
                ShowVictory();
            RefreshSubmitFence();
            // Keep the real overlay playable after a window resize or
            // orientation change; do not touch ORK turns or input focus.
            float aspect = (float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height);
            if (Mathf.Abs(layoutAspect - aspect) > 0.01f ||
                layoutScreen.x != Screen.width || layoutScreen.y != Screen.height)
                LayoutForViewportAspect(aspect);
        }

        private void LayoutForViewportAspect(float aspect)
        {
            if (hud == null)
                return;
            aspect = float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f
                ? 16f / 9f : aspect;
            layoutAspect = aspect;
            layoutScreen = new Vector2Int(Screen.width, Screen.height);
            bool compact = aspect <= 1.35f;
            Vector2 slots = VerticalHudSlots(aspect);
            if (stage?.CrossingWorld != null)
            {
                // At tall aspect ratios the flat stage keeps its original
                // control anchor. The map puts commands at the screen edge.
                float halfHeight = 0.5f * Mathf.Sqrt(960f * 540f / aspect);
                slots.y = -halfHeight + 38f;
                int screenWidth = Mathf.Max(1, Screen.width);
                int screenHeight = Mathf.Max(1, Screen.height);
                float scale = Mathf.Sqrt(screenWidth * screenHeight / (960f * 540f));
                stage.CrossingWorld.ReserveDefenseBands(screenWidth, screenHeight,
                    (compact ? 132f : 123f) * scale);
            }
            float width = Mathf.Min(820f, Mathf.Max(200f,
                Mathf.Sqrt(960f * 540f * aspect) - 40f));
            float actionY = compact ? slots.y + 60f : slots.y;
            float actionX = compact ? Mathf.Min(84f, width * 0.25f) : -Mathf.Min(320f, width * 0.4f);
            float leaveY = compact ? actionY - 60f : actionY;
            float leaveX = compact ? 0f : -actionX;
            Vector2 attackPosition = new Vector2(compact ? -actionX : actionX, actionY);
            Vector2 guardPosition = new Vector2(compact ? actionX : actionX * 0.5f, actionY);
            float buttonWidth = compact ? Mathf.Min(148f, width * 0.46f) : 148f;
            PositionButton(attackButton, attackPosition, buttonWidth);
            PositionButton(guardButton, guardPosition, buttonWidth);
            PositionButton(retryButton, new Vector2(0f, actionY), buttonWidth);
            PositionButton(continueButton, new Vector2(0f, actionY), buttonWidth);
            PositionButton(retreatButton, new Vector2(leaveX, leaveY), buttonWidth);
            if (commandPanel != null)
            {
                commandPanel.anchoredPosition = new Vector2(0f, (actionY + leaveY) * 0.5f);
                commandPanel.sizeDelta = new Vector2(width + 16f, actionY - leaveY + 64f);
            }

            float titleY = slots.x;
            if (heading != null)
            {
                heading.rectTransform.anchoredPosition = new Vector2(0f, titleY);
                heading.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            }
            if (readout != null)
            {
                readout.rectTransform.anchoredPosition = new Vector2(0f, titleY - 28f);
                readout.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                readout.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 30f);
            }
            if (objectivePanel != null)
            {
                objectivePanel.anchoredPosition = new Vector2(0f, titleY - 40f);
                objectivePanel.sizeDelta = new Vector2(width + 16f, 110f);
            }
            float cardWidth = Mathf.Min(236f, width * 0.5f - 10f);
            LayoutStatusCard(heroCard, new Vector2(-width * 0.25f, titleY - 64f), cardWidth);
            LayoutStatusCard(enemyCard, new Vector2(width * 0.25f, titleY - 64f), cardWidth);
        }

        // The 28px heading and 52px buttons leave 12px above and below.
        private static Vector2 VerticalHudSlots(float aspect)
        {
            float halfHeight = 0.5f * Mathf.Sqrt(960f * 540f / aspect);
            return new Vector2(halfHeight - 26f, Mathf.Max(-214f, -halfHeight + 38f));
        }

        private static void PositionButton(Button button, Vector2 position, float width)
        {
            if (button == null)
                return;
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = position;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width - 8f);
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
            image.color = new Color(0.15f, 0.24f, 0.30f);
            var button = buttonObject.GetComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(0.96f, 0.88f, 0.66f);
            colors.selectedColor = new Color(0.96f, 0.82f, 0.49f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            button.onClick.AddListener(() => action());
            Text label = SoundwellView.AddLabel(rect, caption, 18,
                Color.white, Vector2.zero, new Vector2(140f, 46f));
            label.alignment = TextAnchor.MiddleCenter;
            label.font = SoundwellUiLocalization.PresentationFont(label.font);
            buttonObject.AddComponent<SoundwellActionMenuCancelHandler>()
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
            Font font = SoundwellUiLocalization.PresentationFont(
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            if (heading != null)
            {
                heading.text = Copy(PlayerCopyTitleEnglish, PlayerCopyTitleChinese);
                heading.font = font;
            }
            if (heroCard != null)
                heroCard.Label.font = font;
            if (enemyCard != null)
                enemyCard.Label.font = font;
            RefreshButtonCaption(attackButton, "Attack", "攻击", font);
            RefreshButtonCaption(guardButton, "Guard", "防御", font);
            RefreshButtonCaption(retryButton, "Retry", "重试", font);
            RefreshButtonCaption(continueButton, "Continue", "继续", font);
            RefreshButtonCaption(retreatButton, "Leave", "离开", font);
            if (readout != null)
            {
                readout.font = font;
                if (readoutEnglish != null && readoutChinese != null)
                    readout.text = Copy(readoutEnglish, readoutChinese);
                if (BattleInProgress)
                    RefreshReadout();
            }
        }

        private static void RefreshButtonCaption(
            Button button, string english, string chinese, Font font)
        {
            if (button == null)
                return;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label == null)
                return;
            label.font = font;
            label.text = Copy(english, chinese);
        }

        private void SetReadout(string english, string chinese)
        {
            readoutEnglish = english;
            readoutChinese = chinese;
            if (readout != null)
                readout.text = Copy(english, chinese);
        }

        private static string Copy(string english, string chinese) =>
            SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese
                ? chinese : english;

        private void OnDestroy()
        {
            StopWithReason("owner destroyed");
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

        private StatusCard CreateStatusCard(string name, Color fillColor)
        {
            var root = CreatePanel(name, Vector2.zero, Vector2.zero,
                new Color(0.09f, 0.12f, 0.14f), new Color(0.40f, 0.44f, 0.44f));
            Text label = SoundwellView.AddLabel(root.transform, string.Empty, 14,
                Ink, new Vector2(0f, 7f), new Vector2(236f, 18f));
            var track = new GameObject(name + " track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(root.transform, false);
            RectTransform trackRect = (RectTransform)track.transform;
            trackRect.anchoredPosition = new Vector2(0f, -9f);
            track.GetComponent<Image>().color = new Color(0.20f, 0.23f, 0.26f);
            track.GetComponent<Image>().raycastTarget = false;

            var fill = new GameObject(name + " fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform fillRect = (RectTransform)fill.transform;
            fillRect.anchorMin = fillRect.anchorMax = new Vector2(0f, 0.5f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.anchoredPosition = Vector2.zero;
            fillRect.sizeDelta = new Vector2(0f, 6f);
            fill.GetComponent<Image>().color = fillColor;
            fill.GetComponent<Image>().raycastTarget = false;
            root.SetActive(false);
            return new StatusCard { Root = root, Label = label, Track = trackRect, Fill = fillRect };
        }

        private static void LayoutStatusCard(StatusCard card, Vector2 position, float width)
        {
            if (card == null)
                return;
            RectTransform rect = (RectTransform)card.Root.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, 34f);
            card.Label.rectTransform.sizeDelta = new Vector2(width - 8f, 18f);
            card.Track.sizeDelta = new Vector2(width - 12f, 6f);
        }

        private static void UpdateStatusCard(StatusCard card, Combatant combatant,
            string name, bool hit)
        {
            var health = combatant.Status[OrkPartyBridge.HealthStatusIndex];
            int hp = health.GetValue();
            int max = Mathf.Max(1, health.GetMaxValue());
            card.Root.SetActive(true);
            card.Label.text = $"{name}  {hp}/{max}";
            card.Label.color = hit ? new Color(1f, 0.58f, 0.45f) : Ink;
            card.Fill.sizeDelta = new Vector2(card.Track.sizeDelta.x * Mathf.Clamp01((float)hp / max), 6f);
        }
    }
}
