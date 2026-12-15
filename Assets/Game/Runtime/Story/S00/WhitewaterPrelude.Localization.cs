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
    // S00 WhitewaterPrelude: Prompt copy and live-binding substitution for the S00 stage.
    // Fields, nested state and Unity lifecycle live in WhitewaterPrelude.cs.
    public sealed partial class WhitewaterPrelude
    {
        private void OnStationActionChanged(object source, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged)
                stationBindingsDirty = true;
        }

        private string StationPromptBindingSignature()
        {
            if (!stationBindingsDirty && cachedStationBindings != null)
                return cachedStationBindings;
            cachedStationBindings = string.Concat(
                RpgInputAdapter.GameplayKeyboardMovementLabel(), "|",
                RpgInputAdapter.GameplayKeyboardInteractionLabel(), "|",
                RpgInputAdapter.GameplayGamepadInteractionLabel(), "|",
                RpgInputAdapter.GameplayKeyboardBackLabel(), "|",
                RpgInputAdapter.GameplayGamepadBackLabel());
            stationBindingsDirty = false;
            return cachedStationBindings;
        }

        private string narrationCopyKey;
        private string narrationArgumentKey;
        private string localizedNarrationPlate;
        private string lastPagerNarrationKey;
        private string completedNarrationKey;
        private bool restoringFinishedPager;

        private string CurrentNarrationKey() =>
            $"{phase}:{narrationCopyKey}:{narrationArgumentKey}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentNarrationKey();
            bool samePassage = string.Equals(lastPagerNarrationKey, passageKey, StringComparison.Ordinal);
            if (!samePassage)
                completedNarrationKey = null;
            bool finishedCurrentPassage =
                samePassage &&
                (string.Equals(completedNarrationKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            if (finishedCurrentPassage)
                completedNarrationKey = passageKey;
            bool restoreFinishedPager =
                samePassage &&
                (preserveFinishedPager || finishedCurrentPassage);
            pager.Sync();
            if (restoreFinishedPager)
            {
                restoringFinishedPager = true;
                try
                {
                    pager.FinishAll();
                    pager.RevealPage();
                }
                finally
                {
                    restoringFinishedPager = false;
                }
            }
            lastPagerNarrationKey = passageKey;
        }

        // Keep the authored beat, not its last translation. Refreshing it
        // must never choose a reply, play a sound or write story progress.
        private void SetNarrationCopy(string key, string argumentKey = null)
        {
            narrationCopyKey = key;
            narrationArgumentKey = argumentKey;
            completedNarrationKey = null;
            lastPagerNarrationKey = null;
            ApplyNarrationLanguage();
        }

        private void ApplyNarrationLanguage()
        {
            if (narration == null || narrationCopyKey == null)
                return;
            string passageKey = CurrentNarrationKey();
            bool sameRenderedPassage = lastPagerNarrationKey != null &&
                string.Equals(lastPagerNarrationKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLanguage = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading &&
                (string.Equals(completedNarrationKey, passageKey, StringComparison.Ordinal) ||
                 pager.PageIndex > 0);
            // The pager recognizes a changed scene label and keeps the
            // explicit speaker for the current page. Do this once per locale.
            string plateCopy = Copy("s00.speaker_plate");
            if (speakerName != null && localizedNarrationPlate != plateCopy)
            {
                localizedNarrationPlate = plateCopy;
                speakerName.text = plateCopy;
            }
            narration.text = narrationArgumentKey == null
                ? Copy(narrationCopyKey)
                : CopyFormat(narrationCopyKey, Copy(narrationArgumentKey));
            SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLanguage);
        }

        private void RefreshStageLanguage()
        {
            RefreshCompletedReplayLabel();
            if (title != null)
                title.text = SceneTitle;
            if (stageSubtitle != null)
                stageSubtitle.text = Copy("s00.subtitle");
            if (instructions != null)
            {
                if (phase == 0)
                    instructions.text = Copy("s00.rollcall.prompt");
                else if (phase == 1 && wrenchQuestionsOpen)
                    instructions.text = Copy("s00.wrench.prompt");
            }
            // Changing the pager source can make its Next control claim
            // focus. Keep it untouched while the pause menu owns controls;
            // ResumeRepair refreshes the same beat once that menu closes.
            if (repairPause == null)
            {
                RefreshOpenChoiceLanguage();
                ApplyNarrationLanguage();
            }
        }

        private static bool Chinese => RpgUiLocalization.Language == RpgUiLocalization.Chinese;

        // M9: S00 copy lives in the saved EchoWell StringTables
        // (tools/localization/strings/s00_whitewater_prologue.json); only the
        // live control labels are substituted here, after the lookup.
        private static string Copy(string key) =>
            WithEffectiveBindings(RpgUiLocalization.Get(key));

        private static string CopyFormat(string key, params object[] args) =>
            WithEffectiveBindings(string.Format(RpgUiLocalization.Get(key), args));

        // Both authored labels of one key, for choices that must re-render
        // after a live language switch while the decision is still open.
        private static string EnglishCopy(string key) =>
            RpgUiLocalization.Get(key, RpgUiLocalization.English);

        private static string ChineseCopy(string key) =>
            RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        private static string WithEffectiveBindings(string message)
        {
            // The stage's two movement prompts must follow the effective
            // keyboard composite too. Saved alternate bindings (e.g. IJKL)
            // must not be advertised as WASD; the live stick is unchanged.
            if (message.Contains("WASD / left stick") ||
                message.Contains("WASD／左摇杆"))
            {
                string movement = RpgInputAdapter.GameplayKeyboardMovementLabel();
                message = Chinese
                    ? message.Replace("WASD／左摇杆",
                        string.IsNullOrEmpty(movement) ? "左摇杆" : movement + "／左摇杆")
                    : message.Replace("WASD / left stick",
                        string.IsNullOrEmpty(movement) ? "left stick" : movement + " / left stick");
            }
            // The two walkable S00 phases handle Gameplay/Back (not a
            // fixed Escape/Pad B shortcut). Saved remaps must update both
            // locale prompts without changing the original input owner.
            if (message.Contains("Esc / Pad B") ||
                message.Contains("Esc／手柄 B"))
            {
                string keyboardBack = RpgInputAdapter.GameplayKeyboardBackLabel();
                string gamepadBack = RpgInputAdapter.GameplayGamepadBackLabel();
                string padBack = string.IsNullOrEmpty(gamepadBack) ? string.Empty
                    : (Chinese ? "手柄 " : "Pad ") + gamepadBack;
                string backLabel = !string.IsNullOrEmpty(keyboardBack) && !string.IsNullOrEmpty(padBack)
                    ? keyboardBack + (Chinese ? "／" : " / ") + padBack
                    : !string.IsNullOrEmpty(keyboardBack) ? keyboardBack
                    : !string.IsNullOrEmpty(padBack) ? padBack
                    : Chinese ? "返回" : "Back";
                message = Chinese
                    ? message.Replace("Esc／手柄 B", backLabel)
                    : message.Replace("Esc / Pad B", backLabel);
            }
            // Only scripted instructions with the original action pair
            // are rewritten. Resolve both effective bindings from Gameplay/Ring
            // so neither keyboard nor gamepad hints lie after a saved remap.
            if (!message.Contains("E / Pad A") && !message.Contains("E／手柄 A"))
                return message;
            string key = RpgInputAdapter.GameplayKeyboardInteractionLabel();
            string pad = RpgInputAdapter.GameplayGamepadInteractionLabel();
            string padLabel = string.IsNullOrEmpty(pad) ? string.Empty
                : (Chinese ? "手柄 " : "Pad ") + pad;
            string separator = Chinese ? "／" : " / ";
            string prompt = !string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(padLabel)
                ? key + separator + padLabel
                : !string.IsNullOrEmpty(key) ? key
                : !string.IsNullOrEmpty(padLabel) ? padLabel
                : Chinese ? "互动" : "Interact";
            return Chinese
                ? message.Replace("E／手柄 A", prompt)
                : message.Replace("E / Pad A", prompt);
        }
    }
}
