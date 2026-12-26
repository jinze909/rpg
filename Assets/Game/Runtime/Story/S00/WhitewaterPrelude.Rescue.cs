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
    // S00 WhitewaterPrelude: Man overboard rescue station and Han Qiao on the last boat (phases 6-8).
    // Fields, nested state and Unity lifecycle live in WhitewaterPrelude.cs.
    public sealed partial class WhitewaterPrelude
    {
        private static float RescueStationX(int choice) =>
            choice == 0 ? 60f : choice == 1 ? ClampX : -70f;

        private void ShowLastBoat()
        {
            if (phase != 5 || next == null || !next.gameObject.activeInHierarchy)
                return;
            phase = 6;
            next.gameObject.SetActive(false);
            RpgStoryArtResolver.ApplyPixelSprite(hanQiao.GetComponent<Image>(),
                art != null ? art.HanQiaoInWater : null);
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
            SetNarrationCopy("s00.rescue.splash");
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
            if (pager != null)
                pager.FinishAll();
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
                art != null ? art.HanQiaoBeingHauled : null);
            rescuePoint.gameObject.SetActive(false);
            shenLiRescueLine.gameObject.SetActive(false);
            if (rescueMethod == 2)
                soldierRescueHelper.GetComponent<Image>().sprite =
                    art != null ? art.WhitewaterRescuerHauling : null;
            else
                soldierRescueHelper.gameObject.SetActive(false);
            RpgInputAdapter.SetUiContext();
            SetNarrationCopy(
                rescueMethod == 0
                    ? "s00.rescue.done.self"
                    : rescueMethod == 1
                        ? "s00.rescue.done.shen_li"
                        : "s00.rescue.done.soldiers");
            instructions.text = Copy("s00.rescue.medics");
            StartCoroutine(BoatTakesHanQiao());
            // Nothing to press while the scene plays out. Never leave focus on
            // "Back to entry": a controller player's A would quit the prologue.
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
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
                RpgStoryArtResolver.ApplyPixelSprite(hanQiao.GetComponent<Image>(),
                    art != null ? art.HanQiaoOnShore : null);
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
            evacuee.GetComponent<Image>().sprite =
                art != null ? art.WhitewaterRetreatCook : null;
            evacuee.GetComponent<Image>().color = Color.white;
            evacueeEscortStatus.gameObject.SetActive(false);
            evacuee.gameObject.SetActive(true);
            evacueeSafeLine.gameObject.SetActive(true);
            RpgInputAdapter.SetGameplayContext();
            SetNarrationCopy("s00.evac.cook_collapses");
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
    }
}
