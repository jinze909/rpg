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
    // S00 WhitewaterPrelude: Third-bell collapse, Twelve Years Later epilogue (phases 17-18) and the completed-replay skip.
    // Fields, nested state and Unity lifecycle live in WhitewaterPrelude.cs.
    public sealed partial class WhitewaterPrelude
    {
        private void RefreshCompletedReplayLabel()
        {
            if (skipCompletedReplayLabel != null)
                skipCompletedReplayLabel.text = Copy("s00.skip_replay");
            // The corner pair changes language together, never half and half.
            // After the third bell the same corner button goes on to the
            // memorial square; "Back to entry" there read like quitting.
            if (exitLabel != null)
                exitLabel.text = Copy(phase == 18 ? "s00.button.epilogue_continue" : "s00.button.back_to_entry");
        }

        private static bool HasEarnedThirdBell()
        {
            return Maki.Initialized && Maki.Game?.Variables != null &&
                Maki.Game.Variables.GetInt(ThirdBellKey) != 0;
        }

        // Historical S00 outcome is fixed, but never a reward for merely
        // watching the approaching soldiers or bracing the cable. It follows
        // only the live ORK encounter's accepted victory callback.
        private IEnumerator PlayThirdBellCollapse()
        {
            if (phase != 16 || !defenseWon || thirdBellStarted)
                yield break;
            thirdBellStarted = true;
            phase = 17;
            RpgInputAdapter.SetUiContext();
            if (next != null)
                next.gameObject.SetActive(false);
            if (Maki.Initialized && Maki.Game?.Variables != null)
                Maki.Game.Variables.Set(ThirdBellKey, 1);
            thirdBellClip = CreateThirdBellCue();
            bellAudio.Stop();
            bellAudio.clip = thirdBellClip;
            bellAudio.Play();
            SetNarrationCopy("s00.bell3.narration");
            instructions.text = Copy("s00.bell3.prompt");

            yield return new WaitForSecondsRealtime(0.4f);
            if (phase != 17)
                yield break;
            RpgStoryArtResolver.ApplyPixelSprite(cable, art != null ? art.ClampCableSnapped : null);
            sinkingFarSpan.gameObject.SetActive(true);
            Image fallingArt = sinkingFarSpan.GetComponent<Image>();
            // Only the far (left) section sinks. The near clamp and the
            // original rescue interactions remain in the same scene graph.
            float elapsed = 0f;
            const float fallDuration = 1.1f;
            while (phase == 17 && elapsed < fallDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fallDuration);
                if (bridgeWalkway != null)
                {
                    bridgeWalkway.sizeDelta = new Vector2(
                        Mathf.Round(Mathf.Lerp(720f, 360f, t)), 32f);
                    bridgeWalkway.anchoredPosition = new Vector2(
                        Mathf.Round(180f * t), 12f);
                }
                if (bridgeCable != null)
                {
                    bridgeCable.sizeDelta = new Vector2(
                        Mathf.Round(Mathf.Lerp(690f, 330f, t)), 4f);
                    bridgeCable.anchoredPosition = new Vector2(
                        Mathf.Round(180f * t), 34f);
                }
                sinkingFarSpan.anchoredPosition = new Vector2(-180f, Mathf.Round(12f - 52f * t));
                fallingArt.color = new Color(1f, 1f, 1f, 1f - t);
                yield return null;
            }
            if (phase != 17)
                yield break;
            sinkingFarSpan.gameObject.SetActive(false);

            SetNarrationCopy("s00.bell3.collapse");
            instructions.text = string.Empty;
            Transform canvasRoot = title.transform.parent;
            var torchPositions = new[]
            {
                new Vector2(-307f, 108f), new Vector2(304f, 105f),
                new Vector2(-293f, -25f), new Vector2(301f, -27f)
            };
            foreach (Vector2 torchPosition in torchPositions)
                AddArt(canvasRoot, "S00 encircling torch light",
                    torchPosition, HarborSprite(HarborTileKind.Brazier));
            yield return new WaitForSecondsRealtime(0.8f);
            if (phase != 17)
                yield break;

            Image blackout = CreateFullCanvasBlackout(canvasRoot);
            float fade = 0f;
            while (phase == 17 && fade < 0.5f)
            {
                fade += Time.unscaledDeltaTime;
                blackout.color = new Color(0f, 0f, 0f, Mathf.Clamp01(fade / 0.5f));
                yield return null;
            }
            if (phase != 17)
                yield break;
            blackout.color = Color.black;
            phase = 18;
            CreateResponsiveEpilogueCard(canvasRoot,
                Copy("s00.epilogue.card"));
            // The real exit control carries the player on: from the title
            // the earned third bell opens the memorial square (M00).
            exit.transform.SetAsLastSibling();
            RefreshCompletedReplayLabel();
            RefreshEpilogueExitPosition();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(exit.gameObject);
        }

        // The ending must always offer a clickable return to the entry
        // screen, kept inside the logical canvas of every screen shape.
        private static Vector2 EpilogueExitPosition(float aspect)
        {
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                aspect = 16f / 9f;
            float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y;
            // A 29px button retains 12px of visible bottom breathing room.
            return new Vector2(0f, Mathf.Max(-190f,
                -halfHeight + 14.5f + 12f));
        }

        private void RefreshEpilogueExitPosition()
        {
            if (exit == null)
                return;
            float aspect = (float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height);
            ((RectTransform)exit.transform).anchoredPosition =
                EpilogueExitPosition(aspect);
        }

        // The title appears after the full-screen third-bell blackout. Its
        // former fixed 780px width exceeded portrait canvas bounds, leaving
        // the ending unreadable even though the blackout itself stretched.
        // Keep a safe margin without altering the scene or ORK result.
        private static Text CreateResponsiveEpilogueCard(
            Transform canvasRoot, string message)
        {
            Text card = Label(canvasRoot, message, 35,
                new Vector2(0f, 25f), new Vector2(-40f, 95f), Ink);
            card.gameObject.name = "S00 twelve years later";
            RectTransform rect = card.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 25f);
            rect.sizeDelta = new Vector2(-40f, 95f);
            card.horizontalOverflow = HorizontalWrapMode.Wrap;
            card.resizeTextMinSize = 12;
            return card;
        }

        // The prelude starts with a dark night sky. A fixed 960x540 panel
        // does not cover a portrait or ultrawide CanvasScaler viewport and
        // exposes the underlying entry screen around the walkable bridge.
        // Only the backdrop stretches; authored 16px actors remain pixel-snapped.
        private static Image CreateFullCanvasNightBackdrop(Transform canvasRoot)
        {
            Image backdrop = Panel(canvasRoot, "S00 night backdrop",
                Vector2.zero, Vector2.zero, new Color(0.045f, 0.070f, 0.095f));
            RectTransform bounds = backdrop.rectTransform;
            bounds.anchorMin = Vector2.zero;
            bounds.anchorMax = Vector2.one;
            bounds.offsetMin = Vector2.zero;
            bounds.offsetMax = Vector2.zero;
            return backdrop;
        }

        // The same third-bell fade must cover the entire playable canvas
        // on portrait and ultrawide screens. A fixed 960x540 center panel
        // exposes scene edges after CanvasScaler adjusts the viewport.
        // This is purely a visual overlay: it cannot affect the ORK victory.
        private static Image CreateFullCanvasBlackout(Transform canvasRoot)
        {
            Image blackout = Panel(canvasRoot, "S00 blackout after bridge collapse",
                Vector2.zero, Vector2.zero, Color.clear);
            RectTransform cover = blackout.rectTransform;
            cover.anchorMin = Vector2.zero;
            cover.anchorMax = Vector2.one;
            cover.offsetMin = Vector2.zero;
            cover.offsetMax = Vector2.zero;
            return blackout;
        }

        private void SkipCompletedPrologue()
        {
            if (phase != 0 || skipCompletedReplay == null ||
                !skipCompletedReplay.gameObject.activeInHierarchy || !HasEarnedThirdBell())
                return;

            // Reuse the normal earned S00 -> M00 owner callback. Do not replay
            // the third-bell animation, finish another quest, or mint rewards.
            skipCompletedReplay.interactable = false;
            thirdBellStarted = true;
            phase = 17;
            Close();
        }
    }
}
