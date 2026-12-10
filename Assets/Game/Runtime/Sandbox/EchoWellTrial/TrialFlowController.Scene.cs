using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Rpg.Runtime.EchoWellSignalKeys;
using Signal = Rpg.Runtime.BellSignal;

namespace Rpg.Runtime
{
    public abstract partial class TrialFlowController : MonoBehaviour
    {
        protected void Start()
        {
            // The saved ORK starter initializes Makinom before this scene begins.
            variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
            {
                enabled = false;
                throw new InvalidOperationException("Makinom's game variables are unavailable in the EchoWell scene.");
            }

            orkParty = GetComponent<EchoWellOrkParty>();
            RpgInputAdapter.SetGameplayContext();
            RpgInputAdapter.EnsureEventSystem(transform);
            partyMovement = GetComponent<PartyMovement2D>();
            if (partyMovement == null)
                partyMovement = gameObject.AddComponent<PartyMovement2D>();
            playerBody = partyMovement.Configure(player, RpgPartyMovementConfig.Load());
            beastHome = beast.position;
            bellHome = bell.position;
            mechanisms = GetComponent<TrialMechanismInteractable>();
            if (mechanisms == null)
                mechanisms = gameObject.AddComponent<TrialMechanismInteractable>();
            mechanisms.Configure(variables, playerBody, bell, bellHome);
            patrol = GetComponent<BeastPatrolAndChase>();
            if (patrol == null)
                patrol = gameObject.AddComponent<BeastPatrolAndChase>();
            patrol.Configure(beast, playerBody, beastHome);
            checkpoint = GetComponent<TrialCheckpointManager>();
            if (checkpoint == null)
                checkpoint = gameObject.AddComponent<TrialCheckpointManager>();
            checkpoint.Configure(variables, playerBody, safePoint, bell, bellHome);
            mechanisms.SignalChanged += OnMechanismSignalChanged;
            patrol.SearchExpired += OnPatrolSearchExpired;
            patrol.PlayerCaught += OnPatrolPlayerCaught;
            // M3: One Cinemachine Brain on the scene's real Camera and one
            // CinemachineCamera for the trial. EchoWellView never drives its lens.
            var cameraRig = trialCamera.gameObject.AddComponent<RpgCameraRig>();
            cameraRig.Initialize(trialCamera, player, transform);
            canReachBattleGate = CanReachBattleGate;
            view = new EchoWellView(transform, trialCamera, player, bell, beast, safePoint,
                () => ApplyInput(movement, true, false, false),
                () => ApplyInput(movement, false, true, false),
                () => ApplyInput(movement, false, false, true),
                () => { ReturnToBootstrap(); },
                () => ApplyInput(movement, false, false, false, true),
                () => ApplyInput(movement, false, false, false, false, true),
                () =>
                {
                    if (!CanAcceptBattleInput)
                        return;
                    // ORK alone decides eligibility, actor and target. Animate
                    // only the displayed leader after ORK accepts that actor's
                    // action; the other two rescuers must not borrow her sprite.
                    // This is feedback for submitting an action, not fake damage.
                    int attacker = orkParty.ReadyBaseAttackerIndex;
                    if (orkParty.TryAttackBeast() && attacker == 0)
                        view.AnimatePlayerAction();
                },
                () =>
                {
                    if (!CanAcceptBattleInput)
                        return;
                    int defender = orkParty.ChoosingRescuerIndex;
                    // ORK alone accepts Guard and advances the combat turn.
                    // The leader's pixel shield is feedback for that real
                    // acceptance; companions use their own existing renderer.
                    if (orkParty.TryGuard() && defender == 0)
                        view.AnimatePlayerGuard();
                },
                () =>
                {
                    if (CanAcceptBattleInput)
                        orkParty.TryOperateGate(canReachBattleGate, () =>
                        {
                            if (bootstrapLoad == null)
                                variables.Set(GateKey, 1);
                        });
                },
                () =>
                {
                    // UGUI Cancel closes the exploration focus menu, but in the
                    // currently unconfigured ORK battle menu it must provide
                    // a reachable retreat instead of trapping the player in a turn.
                    if (view.MovePreviewOpen)
                        view.CloseBattleMovePreview();
                    else if (DirectCombatStarted)
                        ReturnToBootstrap();
                    else
                        SetActionMenuOpen(false);
                },
                (actor, direction) =>
                {
                    // The world-space pose follows an actual ORK movement
                    // acceptance; rejected previews draw no fake step.
                    Vector3? stepOrigin = BattleActorPosition(actor);
                    bool accepted = CanAcceptBattleInput && orkParty.TryStep(actor, direction);
                    if (accepted && actor == 0)
                        view.AnimatePlayerBattleStep(direction);
                    if (accepted && stepOrigin.HasValue)
                        RpgEchoWellBattleEffects.PlayBattleStepTrail(stepOrigin.Value, direction);
                    return accepted;
                });
            mechanisms.BellSoundRequested += OnBellSoundRequested;
            mechanisms.ActionPoseRequested += OnActionPoseRequested;
            mechanisms.PulseResetRequested += OnPulseResetRequested;
            ResetTrial();
            initialized = true;
        }

        // Presentation-only read of the rescuer's authoritative 2D position
        // before ORK moves it; nothing here changes the combatant.
        private Vector3? BattleActorPosition(int actor)
        {
            if (orkParty == null || orkParty.Members == null ||
                actor < 0 || actor >= orkParty.Members.Count)
                return null;
            GameObject body = orkParty.Members[actor]?.GameObject;
            if (body == null)
                return null;
            return body.TryGetComponent<Rigidbody2D>(out var physicsBody)
                ? (Vector3)physicsBody.position
                : body.transform.position;
        }

        private void OnMechanismSignalChanged(Signal signal) =>
            patrol?.OnBellSignal(signal, mechanisms.HearingPoint);

        private void OnPatrolSearchExpired() =>
            mechanisms?.SetSignal(Signal.Wrapped);

        private void OnPatrolPlayerCaught()
        {
            checkpoint.RecoverFromBeastContact();
            // Recovery is an explicit instant relocation, not normal
            // locomotion. Restore the exploration formation at safety.
            orkParty?.RegroupAfterCheckpoint(playerBody.position);
            movement = Vector2.zero;
            view?.AnimatePlayerHit();
        }

        private void OnBellSoundRequested(bool muffled) =>
            view?.PlayBell(muffled);

        private void OnActionPoseRequested() =>
            view?.AnimatePlayerAction();

        private void OnPulseResetRequested() =>
            view?.ResetPulse();

        protected void Update()
        {
            if (!IsReady || bootstrapLoad != null || !ReadInput || DirectCombatStarted)
                return;

            if (RpgInputAdapter.ToggleMenuPressed())
            {
                SetActionMenuOpen(!actionMenuOpen);
                return;
            }

            if (actionMenuOpen)
                return;

            ApplyControls(RpgInputAdapter.ReadGameplay());
        }

        public void SetActionMenuOpen(bool open)
        {
            // A delayed exploration UGUI callback must not reopen its menu
            // over ORK's live action chooser. Closing on retreat/retry remains
            // legal, but only the battle HUD owns navigation while fighting.
            if (!IsReady || bootstrapLoad != null || actionMenuOpen == open ||
                (open && DirectCombatStarted))
                return;

            actionMenuOpen = open;
            if (open)
            {
                RpgInputAdapter.SetUiContext();
                movement = Vector2.zero;
                playerBody.linearVelocity = Vector2.zero;
            }
            else
            {
                RpgInputAdapter.SetGameplayContext();
            }

            view.SetActionMenuOpen(open);
        }

        protected void FixedUpdate()
        {
            if (bootstrapLoad != null)
                return;
            if (DirectCombatStarted)
                movement = Vector2.zero;
            partyMovement?.ApplyMovement(movement, IsReady && IsCarrying,
                IsReady && !DirectCombatStarted);
        }

        private bool CanAcceptBattleInput => IsReady && bootstrapLoad == null &&
            DirectCombatStarted && orkParty != null;

    }
}
