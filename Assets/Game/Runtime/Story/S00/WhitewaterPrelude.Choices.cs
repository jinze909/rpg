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
    // S00 WhitewaterPrelude: Roll call, cable/workshop choices (phases 0-5), the stretcher crossing and the shared choice buttons.
    // Fields, nested state and Unity lifecycle live in WhitewaterPrelude.cs.
    public sealed partial class WhitewaterPrelude
    {
        private void ShowRollCall()
        {
            SetNarrationCopy("s00.rollcall.narration");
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
                SetNarrationCopy("s00.rollcall.ma_xiaoliu", replyKey);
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
                SetNarrationCopy("s00.wrench.knock_twice");
                instructions.text = Copy("s00.wrench.walk_prompt");
            }
            else if (phase == 2)
            {
                if (Maki.Initialized && Maki.Game?.Variables != null)
                    Maki.Game.Variables.Set(RepairKey, choice + 1);
                phase = 3;
                HideChoices();
                cable.color = new Color(0.82f, 0.97f, 0.80f);
                RpgStoryArtResolver.ApplyPixelSprite(cable, art != null ? art.ClampCableTaut : null);
                RpgStoryArtResolver.ApplyPixelSprite(shenLiFigure, art != null ? art.ShenLiTurnClamp : null);
                RpgInputAdapter.SetUiContext();
                SetNarrationCopy(
                    choice == 2 ? "s00.clamp.result.demo"
                    : choice == 1 ? "s00.clamp.result.wedge"
                    : "s00.clamp.result.plate");
                instructions.text = Copy("s00.clamp.stretcher_prompt");
                StartCoroutine(CrossStretcher());
                // Nothing to press while the scene plays out. Never leave focus on
                // "Back to entry": a controller player's A would quit the prologue.
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(null);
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
                SetNarrationCopy(
                    choice == 0 ? "s00.workshop.reply.come"
                    : choice == 1 ? "s00.workshop.reply.later"
                    : "s00.workshop.reply.nut");
                // Do not expose internal S00 prototype numbering in playable prose.
                instructions.text = Copy("s00.workshop.river_cry");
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
                    soldierRescueHelper.GetComponent<Image>().sprite = art != null ? art.WhitewaterRescuerReady : null;
                SetNarrationCopy(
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

        private void ShowWorkshopPromise()
        {
            if (phase != 3 || next == null || !next.gameObject.activeInHierarchy)
                return;
            phase = 4;
            next.gameObject.SetActive(false);
            RpgInputAdapter.SetUiContext();
            SetNarrationCopy("s00.workshop.plan");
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
                EventSystem.current.SetSelectedGameObject(
                    pager != null && pager.HasMorePages && pager.NextButton != null
                        ? pager.NextButton.gameObject
                        : choices[0].gameObject);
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
    }
}
