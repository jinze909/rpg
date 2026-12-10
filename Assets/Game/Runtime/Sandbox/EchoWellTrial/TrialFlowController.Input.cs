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
        public AsyncOperation ReturnToBootstrap()
        {
            if (bootstrapLoad != null)
                return bootstrapLoad;

            SetActionMenuOpen(false);
            // Battle effects never outlive the scene that played them.
            RpgEchoWellBattleEffects.StopAll();
            // Both retreat and victory can leave ORK's encounter owner alive
            // after the scene unloads. Release it before opening a fresh trial.
            if (combatStartedInThisScene && orkParty != null && orkParty.IsReady)
            {
                orkParty.ResetEncounter();
                variables.Set(DirectCombatStartedKey, 0);
                variables.Set(RescueApproachKey, 0);
            }
            // Preserve the actual last exit result for the Bootstrap UI.
            // A fresh incomplete retreat overwrites an earlier victory.
            if (variables != null)
            {
                variables.Set(EntryOutcomeKey, FalseMarkerCleared ? 2 : RescueComplete ? 1 : 0);
                variables.Set(EntryOutcomeRecordedKey, 1);
                // Overwrite this every exit, including an incomplete replay.
                // Merely finding or telling about the cart does not count.
                variables.Set(EntryCartKitKey,
                    RescueComplete && FalseMarkerCleared && CartKitReclaimed ? 1 : 0);
                variables.Set(EntrySafeRouteKey,
                    RescueComplete && FalseMarkerCleared && CartKitReclaimed && SafeRouteMarked ? 1 : 0);
                variables.Set(EntryBeastContactsKey, BeastContacts);
            }
            bootstrapLoad = SceneManager.LoadSceneAsync(RpgTitleEntrance.BootstrapSceneName);
            movement = Vector2.zero;
            if (IsReady)
                playerBody.linearVelocity = Vector2.zero;
            return bootstrapLoad;
        }

        // Keyboard, gamepad and the integration harness share this action boundary.
        public void ApplyControls(RpgControlFrame controls)
        {
            // Do not double-handle the same gamepad A / directional event when
            // InputSystemUIInputModule is submitting or moving a focused UGUI Button.
            // A stale UI callback can arrive before Bootstrap/ORK has finished
            // initializing or after an exit has already started scene loading.
            // Do not act on incomplete scene owners or trigger a second unload.
            if (!IsReady || bootstrapLoad != null || actionMenuOpen || DirectCombatStarted)
                return;

            if (controls.Back)
            {
                ReturnToBootstrap();
                return;
            }
            ApplyInput(controls.Movement, controls.Ring, controls.Wrap, controls.Retry,
                controls.Carry, controls.Gate);
        }

        public void ApplyInput(Vector2 direction, bool ring, bool wrap, bool retry,
            bool carry = false, bool gate = false)
        {
            // Input events from a previous UGUI focus can reach this public
            // entry point before the scene is ready. Never dereference its
            // uninitialized player/variables or mutate a scene being unloaded.
            if (!IsReady || bootstrapLoad != null || DirectCombatStarted)
                return;

            movement = Vector2.ClampMagnitude(direction, 1f);
            if (retry && AtSafePoint)
            {
                // A Retry submitted from focused UGUI must hand control back
                // to exploration. Resetting Makinom state alone otherwise
                // leaves the UI action map enabled and movement suppressed.
                SetActionMenuOpen(false);
                if (combatStartedInThisScene)
                {
                    // Restart the live scene to create fresh ORK combatants,
                    // group registrations and battle components. Simply
                    // regenerating HP on a completed ORK battle cannot create
                    // a second encounter (Unity regression: 0 participants).
                    orkParty.ResetEncounter();
                    movement = Vector2.zero;
                    playerBody.linearVelocity = Vector2.zero;
                    bootstrapLoad = SceneManager.LoadSceneAsync(RpgDevTrialEntry.SceneName);
                }
                else
                {
                    ResetTrial();
                }
                return;
            }

            if (carry)
            {
                mechanisms.HandleCarry();
                return;
            }

            // Only the west-side panel can open the physical gate, and only
            // once the side bell has drawn the real beast away from its lane.
            if (gate)
            {
                if (CanEngageBeast)
                {
                    SetActionMenuOpen(false);
                    RpgInputAdapter.SetUiContext();
                    if (orkParty.TryStartDirectEncounter())
                    {
                        // ORK is the sole encounter authority. Never play an
                        // accepted-action pose before its actual Start succeeds.
                        // A stale battle owner can reject engagement even while
                        // the gate is spatially in reach.
                        view.AnimatePlayerAction();
                        // Explicit opt-in: only this trial's own accepted ORK
                        // encounter receives the Echo Well lock-break HUD and
                        // clash VFX. Cleared on win, reset, retreat and unload.
                        EchoWellBattlePresentationScope.Register(orkParty);
                        // These trial-only directors are created on demand
                        // here, never at scene load, so a session that never
                        // starts this encounter never hosts them.
                        CombatLockBreakRuntimeDirector.EnsureInstance();
                        BattleClashVfxDirector.EnsureInstance();
                        BattleFeelAndTelegraphDirector.EnsureInstance();
                        combatStartedInThisScene = true;
                        variables.Set(RescueApproachKey, 2);
                        variables.Set(DirectCombatStartedKey, 1);
                        movement = Vector2.zero;
                        playerBody.linearVelocity = Vector2.zero;
                        view.SetBattleMode(true);
                    }
                    else
                    {
                        RpgInputAdapter.SetGameplayContext();
                    }
                }
                else
                {
                    mechanisms.HandleWorldInteraction(
                        new TrialMechanismInteractable.WorldInteraction(
                            CanInspectRope, CanRecoverRope, CanInspectCart,
                            CanShareCartClue, CanInspectClaws, CanOpenGate,
                            CanTieEscortLine, CanEscortSurveyor, CanSecurePlank,
                            AtSurveyor && !HasSurveyorClue));
                }
                return;
            }

            mechanisms.HandleBell(ring, wrap);
        }

        private void ResetTrial()
        {
            movement = Vector2.zero;
            checkpoint.ResetFlagsAndPosition();
            if (orkParty != null && orkParty.IsReady)
            {
                orkParty.ResetEncounter();
                // Retry relocates the same Rigidbody2D to RETREAT without
                // walking back through the arena. Do not leave the two
                // rendered rescuers stranded on the abandoned route.
                orkParty.RegroupAfterCheckpoint(playerBody.position);
            }
            view.SetBattleMode(false);
            view.ResetPlayerAnimation();
            view.ResetSurveyor();
            patrol.ResetPatrol();
            mechanisms.SetSignal(Signal.Ready);
            view.ResetPulse();
        }

        protected void OnDestroy()
        {
            // The trial's opt-in never leaks into the next scene.
            EchoWellBattlePresentationScope.Clear(orkParty);
            if (mechanisms != null)
            {
                mechanisms.SignalChanged -= OnMechanismSignalChanged;
                mechanisms.BellSoundRequested -= OnBellSoundRequested;
                mechanisms.ActionPoseRequested -= OnActionPoseRequested;
                mechanisms.PulseResetRequested -= OnPulseResetRequested;
            }
            if (patrol != null)
            {
                patrol.SearchExpired -= OnPatrolSearchExpired;
                patrol.PlayerCaught -= OnPatrolPlayerCaught;
            }
            view?.Dispose();
        }
    }
}
