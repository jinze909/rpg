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
    // S00 WhitewaterPrelude: Stranded evacuee pickup, escort and safe-line handoff (phases 9-11).
    // Fields, nested state and Unity lifecycle live in WhitewaterPrelude.cs.
    public sealed partial class WhitewaterPrelude
    {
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
            SetNarrationCopy(evacueesRescued == 0
                ? "s00.evac.lift.cook"
                : evacueesRescued == 1
                    ? "s00.evac.lift.wounded"
                    : "s00.evac.lift.shield");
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
            SetNarrationCopy("s00.evac.all_across");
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
                ? (art != null ? art.WhitewaterRescuerReady : null) : (art != null ? art.WhitewaterYoungShieldBearer : null);
            evacuee.anchoredPosition = evacueesRescued == 1
                ? new Vector2(-72f, 12f) : new Vector2(-15f, 12f);
            evacueeEscortStatus.gameObject.SetActive(false);
            RpgInputAdapter.SetGameplayContext();
            SetNarrationCopy(evacueesRescued == 1
                ? "s00.evac.next.wounded"
                : "s00.evac.next.shield");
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
    }
}
