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
    // S00 WhitewaterPrelude: ORK bridge defense hand-off and its on-bridge presentation.
    // Fields, nested state and Unity lifecycle live in WhitewaterPrelude.cs.
    public sealed partial class WhitewaterPrelude
    {
        private void BeginWhitewaterDefense()
        {
            if (phase != 16 || defenseStarted || defenseWon)
                return;

            if (defenseEncounter == null)
                defenseEncounter = GetComponentInParent<WhitewaterDefenseEncounter>();
            if (defenseEncounter == null)
            {
                instructions.text = Copy("s00.defense.unavailable");
                return;
            }

            defenseStarted = defenseEncounter.Begin(OnWhitewaterDefenseCompleted, this);
            if (!defenseStarted)
            {
                instructions.text = Copy("s00.defense.not_started");
                return;
            }

            SetDefenseOverlayHidden(true);
            // Keep the cable and both fighters on-screen in a narrow window.
            FitDefenseStage();
            PresentDefenseIdle();
            narration.text = Copy("s00.defense.narration");
            instructions.text = Copy("s00.defense.prompt");
        }

        private void OnWhitewaterDefenseCompleted(bool victory)
        {
            // Only the active encounter may deliver this callback; a stage
            // presentation, stale input or repeated completion cannot ring it.
            if (phase != 16 || !defenseStarted)
                return;
            defenseStarted = false;
            if (!victory)
            {
                Close();
                return;
            }

            SetDefenseOverlayHidden(false);
            if (stageScaler != null)
                RpgUiTheme.FitReferenceArea(stageScaler);
            if (playerFigure != null)
            {
                playerFigure.color = Color.white;
                RpgStoryArtResolver.ApplyPixelSprite(playerFigure, art?.FerryGuideIdle);
            }
            defenseWon = true;
            StartCoroutine(PlayThirdBellCollapse());
        }

        private void FitDefenseStage()
        {
            if (stageScaler != null)
                RpgUiTheme.FitReferenceArea(stageScaler);
        }

        /// <summary>
        /// The bridge figure that stands for ORK enemy <paramref name="enemyIndex"/>.
        /// Enemy 0 is the front figure (the last one created), so the first
        /// target stands closest to the hero.
        /// </summary>
        public static int DefenseFigureIndex(int enemyIndex) =>
            DefenseFigureCount - 1 - Mathf.Clamp(enemyIndex, 0, DefenseFigureCount - 1);

        public static string DefenseFigureName(int enemyIndex) =>
            "S00 far-bank approaching figure " + DefenseFigureIndex(enemyIndex);

        private void PresentDefenseIdle()
        {
            var none = new float[DefenseFigureCount];
            var no = new bool[DefenseFigureCount];
            PresentDefenseExchange(0f, false, false, false, none, no, no);
        }

        // ORK resolves the exchange. These positions and poses only affect
        // the sprites already on the bridge, including when the HUD is open.
        // Arrays are indexed by ORK enemy; each figure lunges, flinches and
        // falls on its own.
        internal void PresentDefenseExchange(float heroReach, bool guarding, bool heroHit,
            bool heroDefeated, IReadOnlyList<float> enemyReach, IReadOnlyList<bool> enemyHit,
            IReadOnlyList<bool> enemyDefeated)
        {
            if (playerFigure == null)
                return;

            FitDefenseStage();
            float gap = DefenseHeroPost.x - DefenseEnemyFront.x;
            float heroX = DefenseHeroPost.x - (gap - 24f) * heroReach + (heroHit ? 6f : 0f);
            marker.anchoredPosition = new Vector2(Mathf.Round(heroX), DefenseHeroPost.y);
            playerFigure.color = heroHit ? DefenseImpactTint : Color.white;
            SetDefensePose(playerFigure, guarding
                ? art?.FerryGuideBrace : heroReach > 0f ? art?.FerryGuideSideWalk1 : art?.FerryGuideSideIdle,
                !heroDefeated);

            for (int enemyIndex = 0; enemyIndex < DefenseFigureCount; enemyIndex++)
            {
                int figureIndex = DefenseFigureIndex(enemyIndex);
                Image enemy = farBankThreats[figureIndex];
                float reach = enemyReach != null && enemyIndex < enemyReach.Count ? enemyReach[enemyIndex] : 0f;
                bool hit = enemyHit != null && enemyIndex < enemyHit.Count && enemyHit[enemyIndex];
                bool down = enemyDefeated != null && enemyIndex < enemyDefeated.Count && enemyDefeated[enemyIndex];
                bool front = figureIndex == DefenseFigureCount - 1;
                float restX = DefenseEnemyFront.x - 25f * (DefenseFigureCount - 1 - figureIndex);
                float lungeTo = DefenseHeroPost.x - 24f;
                float x = restX + (lungeTo - restX) * reach - (hit ? 6f : 0f);
                enemy.rectTransform.anchoredPosition = new Vector2(Mathf.Round(x),
                    DefenseEnemyFront.y + (front ? 0f : 5f * (figureIndex + 1)));
                enemy.color = hit ? DefenseImpactTint : Color.white;
                SetDefensePose(enemy, reach > 0f ? art?.BridgeGuardThrust : art?.BridgeGuardIdle, !down);
            }
        }

        private static void SetDefensePose(Image image, Sprite frame, bool standing)
        {
            image.sprite = frame;
            bool visible = standing && frame != null;
            if (image.gameObject.activeSelf != visible)
                image.gameObject.SetActive(visible);
        }

        internal void PlayDefenseContact(bool braced)
        {
            if (bellAudio == null)
                return;
            if (braced && defenceGuardClip == null)
                defenceGuardClip = CreateContactClip("S00 wooden block", 340f);
            if (!braced && defenceImpactClip == null)
                defenceImpactClip = CreateContactClip("S00 bridge hit", 130f);
            bellAudio.PlayOneShot(braced ? defenceGuardClip : defenceImpactClip);
        }

        private static AudioClip CreateContactClip(string name, float pitch)
        {
            const int sampleRate = 22050;
            var samples = new float[sampleRate / 9];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / sampleRate;
                float ring = Mathf.Sin(t * pitch * 2f * Mathf.PI) +
                    0.28f * Mathf.Sin(t * pitch * 6.4f * Mathf.PI);
                samples[i] = 0.23f * ring * Mathf.Exp(-48f * t);
            }
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void SetDefenseOverlayHidden(bool hidden)
        {
            bool visible = !hidden;
            if (title != null)
                title.gameObject.SetActive(visible);
            if (stageSubtitle != null)
                stageSubtitle.gameObject.SetActive(visible);
            if (chapterCard != null)
                chapterCard.gameObject.SetActive(visible);
            if (dialogueBox != null)
                dialogueBox.SetActive(visible);
            if (speakerPlate != null)
                speakerPlate.SetActive(visible);
            if (narration != null)
                narration.gameObject.SetActive(visible);
            if (instructions != null)
                instructions.gameObject.SetActive(visible);
            if (exit != null)
                exit.gameObject.SetActive(visible);
        }
    }
}
