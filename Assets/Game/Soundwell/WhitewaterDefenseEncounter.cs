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
        private sealed class StatusCard
        {
            public GameObject Root;
            public Text Label;
            public RectTransform Track;
            public RectTransform Fill;
            public RectTransform Lag;
            public Image Portrait;
            public Vector2 Home;
            public float ShakeUntil = float.NegativeInfinity;
            public float LagFraction = 1f;
        }

        // A hit number rises from the struck side's card and fades.
        private sealed class DamagePopup
        {
            public Text Label;
            public Vector2 Origin;
            public float BornAt;
        }

        private const float PopupSeconds = 0.9f;
        private const float ShakeSeconds = 0.28f;
        private readonly List<DamagePopup> popups = new List<DamagePopup>();
        private Text commandHint;
        private RpgPixelArtManifest art;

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
            RpgCombatFeedbackVignetteDirector.Instance?.CancelAll();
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
            bool braced = now - guardStartedAt < ExchangeSeconds || party.Members[0].Battle.Defending;
            if (heroHp < previousHeroHp || enemyHp < previousEnemyHp)
                stage?.PlayDefenseContact(now - guardStartedAt < ExchangeSeconds && heroHp < previousHeroHp);
            RpgCombatFeedbackVignetteDirector.Instance?.PresentHeroHealth(previousHeroHp, heroHp, BridgeHeroHealth);
            if (heroHp < previousHeroHp)
                ShowHit(heroCard, previousHeroHp - heroHp, braced, true);
            if (enemyHp < previousEnemyHp)
                ShowHit(enemyCard, previousEnemyHp - enemyHp, false, false);
            previousHeroHp = heroHp;
            previousEnemyHp = enemyHp;
            stage?.PresentDefenseExchange(ActionReach(now - heroAttackAt), ActionReach(now - enemyAttackAt),
                party.Members[0].Battle.Defending || now - guardStartedAt < ExchangeSeconds,
                now - heroHitAt < 0.12f, now - enemyHitAt < 0.12f,
                party.Beast.Status.IsDead && now - enemyHitAt >= 0.12f,
                party.Members[0].Status.IsDead && now - heroHitAt >= 0.12f);
            UpdateStatusCard(heroCard, party.Members[0], SoundwellUiLocalization.Get("s00.bridgehead.card.hero"), now - heroHitAt < 0.12f);
            UpdateStatusCard(enemyCard, party.Beast, SoundwellUiLocalization.Get("s00.bridgehead.card.enemy"), now - enemyHitAt < 0.12f);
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
            string key = enemyStriking ? "s00.bridgehead.readout.thrust" :
                heroReady ? "s00.bridgehead.readout.ready" :
                "s00.bridgehead.readout.cable";
            SetReadout(SoundwellUiLocalization.Get(key, SoundwellUiLocalization.English),
                SoundwellUiLocalization.Get(key, SoundwellUiLocalization.Chinese));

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
            {
                LastStopReason = reason;
                RpgCombatFeedbackVignetteDirector.Instance?.CancelAll();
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
            SoundwellUiTheme.FitReferenceArea(scaler);
            hud.gameObject.AddComponent<GraphicRaycaster>();

            art = RpgPixelArtManifest.LoadDefault();
            Color panel = new Color(0.05f, 0.07f, 0.09f, 0.9f);
            Color border = new Color(0.66f, 0.55f, 0.36f, 0.98f);
            // The bridge stays in view: a compact title plate at the top
            // left, the enemy card top right, the hero card bottom left and
            // a command list bottom right. Nothing spans the middle.
            objectivePanel = (RectTransform)CreatePanel("S00 bridgehead objective", Vector2.zero,
                Vector2.zero, panel, border).transform;
            heading = SoundwellView.AddLabel(hud.transform,
                Copy(PlayerCopyTitleEnglish, PlayerCopyTitleChinese), 16,
                Brass, Vector2.zero, new Vector2(420f, 22f));
            heading.alignment = TextAnchor.MiddleLeft;
            readout = SoundwellView.AddLabel(hud.transform,
                Copy(PlayerCopyPreparingEnglish, PlayerCopyPreparingChinese),
                15, Ink, Vector2.zero, new Vector2(420f, 24f));
            readout.gameObject.name = "S00 bridge defence readout";
            readout.alignment = TextAnchor.MiddleLeft;
            readout.resizeTextForBestFit = true;
            readout.resizeTextMinSize = 12;
            readout.resizeTextMaxSize = 15;
            heroCard = CreateStatusCard("S00 hero health", new Color(0.38f, 0.75f, 0.54f),
                art != null ? art.FerryGuideIdle : null, false);
            enemyCard = CreateStatusCard("S00 enemy health", new Color(0.84f, 0.42f, 0.33f),
                art != null ? art.BridgeGuardIdle : null, true);
            commandPanel = (RectTransform)CreatePanel("S00 battle command bar", Vector2.zero,
                Vector2.zero, panel, border).transform;
            commandHint = SoundwellView.AddLabel(hud.transform, string.Empty, 13,
                new Color(0.78f, 0.80f, 0.76f), Vector2.zero, new Vector2(300f, 36f));
            commandHint.gameObject.name = "S00 battle command hint";
            commandHint.alignment = TextAnchor.LowerRight;
            commandHint.horizontalOverflow = HorizontalWrapMode.Wrap;

            attackButton = CreateButton("S00 ORK attack", SoundwellUiLocalization.Get("s00.bridgehead.command.attack"),
                Vector2.zero, () => TryAttack());
            guardButton = CreateButton("S00 ORK guard", SoundwellUiLocalization.Get("s00.bridgehead.command.guard"),
                Vector2.zero, () => TryGuard());
            retryButton = CreateButton("S00 ORK retry", SoundwellUiLocalization.Get("s00.bridgehead.command.retry"),
                Vector2.zero, Retry);
            continueButton = CreateButton("S00 ORK continue", SoundwellUiLocalization.Get("s00.bridgehead.command.continue"),
                Vector2.zero, Continue);
            retreatButton = CreateButton("S00 ORK retreat", SoundwellUiLocalization.Get("s00.bridgehead.command.leave"),
                Vector2.zero, Retreat);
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
        }

        private void LayoutForViewportAspect(float aspect)
        {
            if (hud == null)
                return;
            aspect = float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f
                ? 16f / 9f : aspect;
            layoutAspect = aspect;
            // The canvas keeps the whole 960x540 area on screen and extends
            // on one side (SoundwellUiTheme.LogicalCanvasSize).
            float halfWidth = 0.5f * SoundwellUiTheme.LogicalCanvasSize(aspect).x;
            float halfHeight = 0.5f * SoundwellUiTheme.LogicalCanvasSize(aspect).y;
            const float margin = 14f;
            bool compact = aspect <= 1.35f;

            float plateWidth = Mathf.Min(440f, 2f * halfWidth - 2f * margin);
            Vector2 plate = new Vector2(-halfWidth + margin + plateWidth * 0.5f, halfHeight - margin - 31f);
            if (objectivePanel != null)
            {
                objectivePanel.anchoredPosition = plate;
                objectivePanel.sizeDelta = new Vector2(plateWidth, 62f);
            }
            if (heading != null)
            {
                heading.rectTransform.anchoredPosition = plate + new Vector2(0f, 14f);
                heading.rectTransform.sizeDelta = new Vector2(plateWidth - 20f, 22f);
            }
            if (readout != null)
            {
                readout.rectTransform.anchoredPosition = plate + new Vector2(0f, -11f);
                readout.rectTransform.sizeDelta = new Vector2(plateWidth - 20f, 24f);
            }

            float cardWidth = Mathf.Min(250f, halfWidth - margin * 1.5f);
            float enemyY = compact ? plate.y - 31f - 8f - 29f : halfHeight - margin - 29f;
            LayoutStatusCard(enemyCard, new Vector2(halfWidth - margin - cardWidth * 0.5f, enemyY), cardWidth);

            const float rowHeight = 40f;
            const float rowGap = 6f;
            float listWidth = Mathf.Min(196f, halfWidth - margin * 1.5f);
            float listHeight = 3f * rowHeight + 2f * rowGap + 16f;
            Vector2 list = new Vector2(halfWidth - margin - listWidth * 0.5f,
                -halfHeight + margin + listHeight * 0.5f);
            if (commandPanel != null)
            {
                commandPanel.anchoredPosition = list;
                commandPanel.sizeDelta = new Vector2(listWidth, listHeight);
            }
            float top = list.y + listHeight * 0.5f - 8f - rowHeight * 0.5f;
            float buttonWidth = listWidth - 16f;
            PositionButton(attackButton, new Vector2(list.x, top), buttonWidth);
            PositionButton(retryButton, new Vector2(list.x, top), buttonWidth);
            PositionButton(continueButton, new Vector2(list.x, top), buttonWidth);
            PositionButton(guardButton, new Vector2(list.x, top - rowHeight - rowGap), buttonWidth);
            PositionButton(retreatButton, new Vector2(list.x, top - 2f * (rowHeight + rowGap)), buttonWidth);
            if (commandHint != null)
            {
                float hintWidth = Mathf.Min(300f, 2f * halfWidth - 2f * margin);
                commandHint.rectTransform.sizeDelta = new Vector2(hintWidth, 36f);
                commandHint.rectTransform.anchoredPosition = new Vector2(
                    halfWidth - margin - hintWidth * 0.5f, list.y + listHeight * 0.5f + 4f + 18f);
            }

            float heroX = -halfWidth + margin + cardWidth * 0.5f;
            float heroY = -halfHeight + margin + 29f;
            if (compact && heroX + cardWidth * 0.5f > list.x - listWidth * 0.5f - 8f)
                heroY = list.y + listHeight * 0.5f + 44f + 29f;
            LayoutStatusCard(heroCard, new Vector2(heroX, heroY), cardWidth);
        }

        private static void PositionButton(Button button, Vector2 position, float width)
        {
            if (button == null)
                return;
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = position;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 40f);
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width - 8f);
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 36f);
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
            colors.highlightedColor = new Color(0.55f, 0.45f, 0.26f);
            colors.selectedColor = new Color(0.62f, 0.49f, 0.25f);
            colors.pressedColor = new Color(0.78f, 0.62f, 0.32f);
            colors.disabledColor = new Color(0.10f, 0.12f, 0.14f, 0.85f);
            button.colors = colors;
            var buttonOutline = buttonObject.AddComponent<Outline>();
            buttonOutline.effectColor = new Color(0.66f, 0.55f, 0.36f, 0.55f);
            buttonOutline.effectDistance = new Vector2(1f, -1f);
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            button.onClick.AddListener(() => action());
            Text label = SoundwellView.AddLabel(rect, caption, 17,
                Color.white, Vector2.zero, new Vector2(140f, 36f));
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
            if (commandHint != null)
                commandHint.font = font;
            if (heroCard != null)
                heroCard.Label.font = font;
            if (enemyCard != null)
                enemyCard.Label.font = font;
            RefreshButtonCaption(attackButton, "s00.bridgehead.command.attack", font);
            RefreshButtonCaption(guardButton, "s00.bridgehead.command.guard", font);
            RefreshButtonCaption(retryButton, "s00.bridgehead.command.retry", font);
            RefreshButtonCaption(continueButton, "s00.bridgehead.command.continue", font);
            RefreshButtonCaption(retreatButton, "s00.bridgehead.command.leave", font);
            if (readout != null)
            {
                readout.font = font;
                if (readoutEnglish != null && readoutChinese != null)
                    readout.text = Copy(readoutEnglish, readoutChinese);
                if (BattleInProgress)
                    RefreshReadout();
            }
        }

        private static void RefreshButtonCaption(Button button, string key, Font font)
        {
            if (button == null)
                return;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label == null)
                return;
            label.font = font;
            label.text = SoundwellUiLocalization.Get(key);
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
                new Color(0.05f, 0.07f, 0.09f, 0.9f), new Color(0.66f, 0.55f, 0.36f, 0.98f));
            // The first Text under the card is its name and HP line.
            Text label = SoundwellView.AddLabel(root.transform, string.Empty, 15,
                Ink, Vector2.zero, new Vector2(236f, 20f));
            label.alignment = TextAnchor.MiddleLeft;

            var portraitObject = new GameObject(name + " portrait", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            portraitObject.transform.SetParent(root.transform, false);
            Image portrait = portraitObject.GetComponent<Image>();
            portrait.sprite = portraitSprite;
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            portrait.enabled = portraitSprite != null;
            RectTransform portraitRect = portrait.rectTransform;
            portraitRect.sizeDelta = new Vector2(28f, 42f);
            portraitRect.localScale = new Vector3(facingLeft ? -1f : 1f, 1f, 1f);

            var track = new GameObject(name + " track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(root.transform, false);
            RectTransform trackRect = (RectTransform)track.transform;
            track.GetComponent<Image>().color = new Color(0.16f, 0.18f, 0.21f);
            track.GetComponent<Image>().raycastTarget = false;

            // A pale bar trails the fill so a hit reads as a chunk lost.
            var lag = new GameObject(name + " lag", typeof(RectTransform), typeof(Image));
            lag.transform.SetParent(track.transform, false);
            RectTransform lagRect = (RectTransform)lag.transform;
            lagRect.anchorMin = lagRect.anchorMax = new Vector2(0f, 0.5f);
            lagRect.pivot = new Vector2(0f, 0.5f);
            lagRect.anchoredPosition = Vector2.zero;
            lagRect.sizeDelta = new Vector2(0f, 8f);
            lag.GetComponent<Image>().color = new Color(0.95f, 0.88f, 0.70f, 0.85f);
            lag.GetComponent<Image>().raycastTarget = false;

            var fill = new GameObject(name + " fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform fillRect = (RectTransform)fill.transform;
            fillRect.anchorMin = fillRect.anchorMax = new Vector2(0f, 0.5f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.anchoredPosition = Vector2.zero;
            fillRect.sizeDelta = new Vector2(0f, 8f);
            fill.GetComponent<Image>().color = fillColor;
            fill.GetComponent<Image>().raycastTarget = false;
            root.SetActive(false);
            return new StatusCard
            {
                Root = root, Label = label, Track = trackRect, Fill = fillRect, Lag = lagRect, Portrait = portrait,
            };
        }

        private static void LayoutStatusCard(StatusCard card, Vector2 position, float width)
        {
            if (card == null)
                return;
            RectTransform rect = (RectTransform)card.Root.transform;
            card.Home = position;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, 58f);
            float textLeft = card.Portrait.enabled ? 44f : 10f;
            float textWidth = width - textLeft - 10f;
            card.Portrait.rectTransform.anchoredPosition = new Vector2(-width * 0.5f + 24f, 0f);
            card.Label.rectTransform.sizeDelta = new Vector2(textWidth, 20f);
            card.Label.rectTransform.anchoredPosition = new Vector2(-width * 0.5f + textLeft + textWidth * 0.5f, 11f);
            card.Track.sizeDelta = new Vector2(textWidth, 10f);
            card.Track.anchoredPosition = new Vector2(-width * 0.5f + textLeft + textWidth * 0.5f, -12f);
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
            float fraction = Mathf.Clamp01((float)hp / max);
            card.Fill.sizeDelta = new Vector2(card.Track.sizeDelta.x * fraction, 8f);
            if (fraction > card.LagFraction)
                card.LagFraction = fraction;
            card.Lag.sizeDelta = new Vector2(card.Track.sizeDelta.x * card.LagFraction, 8f);
            card.Portrait.color = hit ? new Color(1f, 0.55f, 0.5f) : Color.white;
        }

        private void ShowHit(StatusCard card, int damage, bool braced, bool hero)
        {
            if (hud == null || card == null || damage <= 0)
                return;
            float now = Time.unscaledTime;
            card.ShakeUntil = now + ShakeSeconds;
            string text = "-" + damage;
            if (braced)
                text = SoundwellUiLocalization.Get("battle.s00.braced") + " " + text;
            Text label = SoundwellView.AddLabel(hud.transform, text, braced ? 18 : 22,
                hero ? new Color(1f, 0.62f, 0.5f) : new Color(1f, 0.92f, 0.62f),
                Vector2.zero, new Vector2(200f, 30f));
            label.gameObject.name = "S00 damage popup";
            label.font = SoundwellUiLocalization.PresentationFont(label.font);
            var shadow = label.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            // Rise from the inner edge of the card, toward the bridge.
            Vector2 origin = card.Home + new Vector2(0f, hero ? 44f : -44f);
            label.rectTransform.anchoredPosition = origin;
            popups.Add(new DamagePopup { Label = label, Origin = origin, BornAt = now });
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
                float rise = 30f * (1f - (1f - t) * (1f - t));
                popup.Label.rectTransform.anchoredPosition = popup.Origin + new Vector2(0f, rise);
                Color color = popup.Label.color;
                color.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                popup.Label.color = color;
            }
            foreach (StatusCard card in new[] { heroCard, enemyCard })
            {
                if (card == null || card.Root == null)
                    continue;
                var rect = (RectTransform)card.Root.transform;
                float left = card.ShakeUntil - now;
                rect.anchoredPosition = left > 0f
                    ? card.Home + new Vector2(Mathf.Round(Mathf.Sin(now * 70f) * 4f * left / ShakeSeconds), 0f)
                    : card.Home;
                // The pale lag bar catches up with the HP fill.
                float target = card.Track.sizeDelta.x > 0f
                    ? card.Fill.sizeDelta.x / card.Track.sizeDelta.x : card.LagFraction;
                if (card.LagFraction > target)
                {
                    card.LagFraction = Mathf.Max(target, card.LagFraction - Time.unscaledDeltaTime * 0.8f);
                    card.Lag.sizeDelta = new Vector2(card.Track.sizeDelta.x * card.LagFraction, 8f);
                }
            }
            RefreshCommandHint();
        }

        // One line under the cursor says what the focused command does.
        private void RefreshCommandHint()
        {
            if (commandHint == null)
                return;
            GameObject selected = EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject : null;
            string hint = string.Empty;
            if (selected == attackButton?.gameObject)
                hint = SoundwellUiLocalization.Get("battle.s00.hint.attack");
            else if (selected == guardButton?.gameObject)
                hint = SoundwellUiLocalization.Get("battle.s00.hint.guard");
            else if (selected == retreatButton?.gameObject)
                hint = SoundwellUiLocalization.Get("battle.s00.hint.leave");
            else if (selected == retryButton?.gameObject)
                hint = SoundwellUiLocalization.Get("battle.s00.hint.retry");
            else if (selected == continueButton?.gameObject)
                hint = SoundwellUiLocalization.Get("battle.s00.hint.continue");
            if (commandHint.text != hint)
                commandHint.text = hint;
        }
    }
}
