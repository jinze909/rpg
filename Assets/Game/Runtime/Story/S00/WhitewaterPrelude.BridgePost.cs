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
    // S00 WhitewaterPrelude: Spare rope call, bridge post, far-bank warning and holding the cable (phases 12-16), plus the bell cues.
    // Fields, nested state and Unity lifecycle live in WhitewaterPrelude.cs.
    public sealed partial class WhitewaterPrelude
    {
        private void CallForSpareRope()
        {
            // The cue is player initiated and cannot be earned by choosing a
            // dialogue option, skipping the escort, or waiting out a timer.
            if (phase != 11 || next == null || !next.gameObject.activeInHierarchy)
                return;
            phase = 12;
            next.gameObject.SetActive(false);
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(SpareRopeCallKey, 1);
            spareRope.anchoredPosition = SpareRopeDispatch;
            spareRope.gameObject.SetActive(true);
            // The coil travels across the visible bridge to Shen Li's clamp.
            // Its presentation never advances the ORK battle or awards a quest.
            StartCoroutine(DeliverSpareRope());
            bridgePost.gameObject.SetActive(true);
            cable.color = new Color(0.78f, 0.43f, 0.28f);
            firstBellClip = CreateFirstBellCue();
            bellAudio.clip = firstBellClip;
            bellAudio.Play();
            SetNarrationCopy("s00.rope.first_bell");
            instructions.text = Copy("s00.rope.post_prompt");
            RpgInputAdapter.SetGameplayContext();
        }

        private IEnumerator DeliverSpareRope()
        {
            float elapsed = 0f;
            while (elapsed < SpareRopeTravelSeconds && spareRope != null)
            {
                elapsed += Time.unscaledDeltaTime;
                spareRope.anchoredPosition = Vector2.Lerp(SpareRopeDispatch,
                    SpareRopeDock, Mathf.Clamp01(elapsed / SpareRopeTravelSeconds));
                yield return null;
            }
            if (spareRope != null)
                spareRope.anchoredPosition = SpareRopeDock;
        }

        private void TakeBridgePost()
        {
            // Reachability uses the same movement and physical proximity as
            // earlier rescues. A dialogue click or the first bell alone cannot
            // mark the player as posted or pretend an ORK battle was won.
            if (!CanTakeBridgePost)
                return;
            phase = 13;
            bridgePost.GetComponent<Image>().color = new Color(0.42f, 0.82f, 0.66f);
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(BridgePostKey, 1);
            RpgInputAdapter.SetUiContext();
            SetNarrationCopy("s00.post.taken");
            instructions.text = Copy("s00.post.hold_prompt");
            farBankLanternLeft.gameObject.SetActive(true);
            farBankLanternRight.gameObject.SetActive(true);
            next.gameObject.name = "S00 watch opposite bank";
            Text buttonLabel = next.GetComponentInChildren<Text>(true);
            if (buttonLabel != null)
                buttonLabel.text = Copy("s00.button.watch_bank");
            next.gameObject.SetActive(true);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(next.gameObject);
        }

        private void WitnessSecondBell()
        {
            // The second bell belongs to the established S00 history, not a
            // cooldown or a reward for standing still. Only the player who
            // physically reached the post can advance this scene beat.
            if (phase != 13 || next == null || !next.gameObject.activeInHierarchy)
                return;
            phase = 14;
            next.gameObject.SetActive(false);
            farBankLookout.gameObject.SetActive(true);
            // Return control to the real gameplay InputAction, so spotting
            // the opposing troops cannot be granted by the bell or a click.
            RpgInputAdapter.SetGameplayContext();
            // The narration says the far-bank lamps disappear one by one.
            // Make the retreat legible on two visual beats; this is only
            // presentation, not a new battle timer or quest authority.
            StartCoroutine(ExtinguishFarBankLamps());
            secondBellClip = CreateSecondBellCue();
            bellAudio.clip = secondBellClip;
            bellAudio.Play();
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(SecondBellKey, 1);
            SetNarrationCopy("s00.bell2.narration");
            instructions.text = Copy("s00.bell2.prompt");
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void WarnFarBank()
        {
            if (!CanWarnFarBank)
                return;
            phase = 15;
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(FarBankWarningKey, 1);
            farBankLookout.GetComponent<Image>().color =
                new Color(0.42f, 0.82f, 0.66f);
            foreach (Image threat in farBankThreats)
                threat.gameObject.SetActive(true);
            StartCoroutine(AdvanceFarBankThreats());
            // Shen Li is still at the real cable post. Returning to her is a
            // second player action, never an automatic follow-up to spotting.
            bridgePost.GetComponent<Image>().color =
                new Color(0.87f, 0.67f, 0.29f);
            RpgInputAdapter.SetGameplayContext();
            SetNarrationCopy("s00.warn.narration");
            instructions.text = Copy("s00.warn.prompt");
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        // Distant visual cue only: no combatants, collisions, turns, rewards
        // or third-bell trigger. The figures stop short of the bridge post.
        private IEnumerator AdvanceFarBankThreats()
        {
            var destinations = new float[farBankThreats.Length];
            // Keep a continuous motor separate from pixel-snapped rendering.
            // At 60 FPS the 24px/s advance is below half a pixel each frame:
            // rounding the motor itself would freeze the approaching guards.
            var positions = new float[farBankThreats.Length];
            for (int i = 0; i < farBankThreats.Length; i++)
            {
                positions[i] = farBankThreats[i].rectTransform.anchoredPosition.x;
                destinations[i] = positions[i] + FarBankThreatApproach;
            }
            bool advancedAfterHold = false;
            // Hold at the first sighted position while the player is away.
            // A real interaction at Shen Li's post advances the same visual
            // motor exactly once, with no second enemy actor or combat state.
            while (phase == 15 || phase == 16)
            {
                if (phase == 16 && !advancedAfterHold)
                {
                    for (int i = 0; i < destinations.Length; i++)
                        destinations[i] += FarBankThreatAfterHold;
                    advancedAfterHold = true;
                }
                bool approaching = false;
                for (int i = 0; i < farBankThreats.Length; i++)
                {
                    RectTransform figure = farBankThreats[i].rectTransform;
                    float x = Mathf.MoveTowards(positions[i],
                        destinations[i], FarBankThreatSpeed * Time.unscaledDeltaTime);
                    positions[i] = x;
                    figure.anchoredPosition = new Vector2(
                        Mathf.Round(x), Mathf.Round(figure.anchoredPosition.y));
                    // Authored pixel footwork tracks the existing visual motor.
                    // No second velocity, AI turn or combatant is introduced.
                    // The displayed guard is snapped to whole pixels, but
                    // its authored motor must still complete the full step.
                    // Stop the walking sprite on the final visible pixel
                    // without cutting off the subpixel motor prematurely.
                    bool movingMotor = x < destinations[i] - 0.01f;
                    bool visibleMarch = Mathf.Round(x) < Mathf.Round(destinations[i]);
                    farBankThreats[i].sprite = visibleMarch &&
                        Mathf.FloorToInt(Time.unscaledTime / 0.16f) % 2 == 1
                            ? (art != null ? art.BridgeGuardAdvance : null) : (art != null ? art.BridgeGuardIdle : null);
                    approaching |= movingMotor;
                }
                if (!approaching && advancedAfterHold)
                {
                    BeginWhitewaterDefense();
                    yield break;
                }
                yield return null;
            }
        }

        private void HoldCableAtPost()
        {
            if (!CanHoldCable)
                return;
            phase = 16;
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(CableHoldKey, 1);
            bridgePost.GetComponent<Image>().color =
                new Color(0.42f, 0.82f, 0.66f);
            // A visible attempt, not a way to rewrite the established third
            // bell or silently award a battle victory.
            cable.color = new Color(0.96f, 0.86f, 0.62f);
            RpgStoryArtResolver.ApplyPixelSprite(cable, art != null ? art.ClampCableTaut : null);
            // Spend the coil the player visibly called for: move that SAME
            // scene object onto the clamp, not an invented second rope or
            // an automatically completed ORK defence action.
            if (spareRope != null && spareRope.gameObject.activeInHierarchy)
                StartCoroutine(FastenSpareRopeAtClamp());
            // A real held-cable interaction changes Shen Li's arm and
            // wrench silhouette at the existing 2x pixel scale. Do not
            // borrow the ORK combat animator or auto-advance the history.
            RpgStoryArtResolver.ApplyPixelSprite(shenLiFigure, art != null ? art.ShenLiBraceCable : null);
            RpgInputAdapter.SetUiContext();
            SetNarrationCopy("s00.cable.held");
            instructions.text = Copy("s00.cable.prompt");
            // Nothing to press while the scene plays out. Never leave focus on
            // "Back to entry": a controller player's A would quit the prologue.
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        // Only a visual cable-brace action. Keep the 16px coil on exact
        // canvas pixels so the saved point-filtered sprite never shimmers.
        // This cannot fire the third bell, complete a quest or resolve ORK.
        private IEnumerator FastenSpareRopeAtClamp()
        {
            if (spareRope == null)
                yield break;
            Vector2 from = spareRope.anchoredPosition;
            const float duration = 0.42f;
            float elapsed = 0f;
            while (phase == 16 && spareRope != null && elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                Vector2 position = Vector2.Lerp(from, SpareRopeBrace,
                    Mathf.Clamp01(elapsed / duration));
                spareRope.anchoredPosition = new Vector2(
                    Mathf.Round(position.x), Mathf.Round(position.y));
                yield return null;
            }
            if (phase == 16 && spareRope != null)
                spareRope.anchoredPosition = SpareRopeBrace;
        }

        private IEnumerator ExtinguishFarBankLamps()
        {
            farBankLanternLeft.gameObject.SetActive(false);
            // ORK can pause scaled time; the historical scene cue must still
            // finish without waiting for the battle clock.
            yield return new WaitForSecondsRealtime(0.35f);
            if (farBankLanternRight != null)
                farBankLanternRight.gameObject.SetActive(false);
        }

        private static AudioClip CreateFirstBellCue() =>
            CreateWarningBellCue("PLACEHOLDER S00 first warning bell", 510f);

        private static AudioClip CreateSecondBellCue() =>
            CreateWarningBellCue("PLACEHOLDER S00 second warning bell", 440f);

        private static AudioClip CreateThirdBellCue() =>
            CreateWarningBellCue("PLACEHOLDER S00 third warning bell", 392f);

        private static AudioClip CreateWarningBellCue(string clipName, float frequency)
        {
            // An original short nonverbal scene cue, not a new encounter clock
            // or RPG authority. First/second bells use the same saved M6 SFX bus.
            const int sampleRate = 22050;
            const float duration = 1.3f;
            int sampleCount = Mathf.RoundToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float seconds = (float)i / sampleRate;
                float phase = seconds * frequency * Mathf.PI * 2f;
                // Bell metal has inharmonic overtones and a sharp strike,
                // not a flat dual-sine beep. A quieter, delayed reflection
                // gives the opposite bank a readable acoustic distance.
                float strike = Mathf.Min(seconds * 850f, 1f) *
                    Mathf.Exp(-4.6f * seconds / duration);
                float release = Mathf.Min((duration - seconds) * 28f, 1f);
                float metal = Mathf.Sin(phase) +
                    0.39f * Mathf.Sin(phase * 2.37f) +
                    0.17f * Mathf.Sin(phase * 3.78f);
                float echoSeconds = seconds - 0.19f;
                float echo = echoSeconds > 0f
                    ? 0.22f * Mathf.Exp(-5.3f * echoSeconds / duration) *
                      Mathf.Sin(echoSeconds * frequency * Mathf.PI * 2f)
                    : 0f;
                samples[i] = 0.15f * release * (strike * metal + echo);
            }
            AudioClip clip = AudioClip.Create(clipName,
                sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // An out-of-range interaction must explain what the amber station
        // requires instead of silently consuming the player's real E / Pad A.
        // This is only a UGUI hint: it cannot grant a post, warning or combat action.
        private void ShowBridgeStationOutOfReach()
        {
            if (instructions == null)
                return;
            switch (phase)
            {
                case 12:
                    instructions.text = Copy("s00.station.post.far");
                    break;
                case 14:
                    instructions.text = Copy("s00.station.lookout.far");
                    break;
                case 15:
                    instructions.text = Copy("s00.station.cable.far");
                    break;
            }
        }

        // Tell the player immediately when their REAL position makes the
        // amber station usable; stepping out again restores the approach cue.
        // The existing Ring action still decides whether the station is used.
        private void RefreshBridgeStationReachCue()
        {
            if (instructions == null || (phase != 12 && phase != 14 && phase != 15))
                return;
            bool reachable = phase == 12 ? CanTakeBridgePost :
                phase == 14 ? CanWarnFarBank : CanHoldCable;
            string locale = RpgUiLocalization.Language;
            string bindings = StationPromptBindingSignature();
            if (shownBridgeCuePhase == phase &&
                shownBridgeCueReachable == reachable &&
                shownBridgeCueLanguage == locale &&
                shownBridgeCueBindings == bindings)
                return;
            shownBridgeCuePhase = phase;
            shownBridgeCueReachable = reachable;
            shownBridgeCueLanguage = locale;
            shownBridgeCueBindings = bindings;
            if (!reachable)
            {
                ShowBridgeStationOutOfReach();
                return;
            }
            switch (phase)
            {
                case 12:
                    instructions.text = Copy("s00.station.post.near");
                    break;
                case 14:
                    instructions.text = Copy("s00.station.lookout.near");
                    break;
                case 15:
                    instructions.text = Copy("s00.station.cable.near");
                    break;
            }
        }
    }
}
