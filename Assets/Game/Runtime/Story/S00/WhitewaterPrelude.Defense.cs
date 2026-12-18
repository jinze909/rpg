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
        private Vector3 preBattlePlayerScale;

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
            // The last walk to Shen Li can face either way. All the battle
            // frames face right on the sheet, but the spearmen are on the left.
            preBattlePlayerScale = marker.localScale;
            marker.localScale = new Vector3(-1f, 1f, 1f);
            // Keep the cable and both fighters on-screen in a narrow window.
            FitDefenseStage();
            PresentDefenseIdle();
            if (crossingWorld != null)
            {
                crossingWorld.Sync();
                crossingWorld.SetBridgeDefenseView(true);
            }
            SetNarrationCopy("s00.defense.narration");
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
                marker.localScale = preBattlePlayerScale;
                playerFigure.color = Color.white;
                RpgStoryArtResolver.ApplyPixelSprite(playerFigure, art != null ? art.FerryGuideIdle : null);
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

        private static Vector2 SpearmanPost(int enemyIndex)
        {
            int figure = DefenseFigureIndex(enemyIndex);
            int rank = DefenseFigureCount - 1 - figure;
            return DefenseEnemyFront + new Vector2(-25f * rank, rank == 0 ? 0f : 5f * (figure + 1));
        }

        // The slash frame holds contact. Only the recovery frame travels
        // back, even if ORK has already advanced the cursor to the next foe.
        public static Vector2 HeroDefensePosition(int target, float reach, bool stepAround = false)
        {
            Vector2 post = SpearmanPost(target);
            // Rear ranks are reflected down the deck by WhitewaterCrossingWorld.
            // Leave 18 stage units for the blade and 6 for the victim's recoil.
            var contact = new Vector2(post.x + 18f, DefenseHeroPost.y - (post.y - DefenseEnemyFront.y));
            // A standing neighbour occupies the normal landing spot. Pass
            // on the near side of the deck so he cannot hide the hero.
            if (stepAround)
                contact = new Vector2(post.x + 12f, DefenseEnemyFront.y - 19f);
            return Vector2.Lerp(DefenseHeroPost, contact, Mathf.SmoothStep(0f, 1f, reach / DefenseContactReach));
        }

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
            IReadOnlyList<bool> enemyDefeated, int strikeTarget = 0)
        {
            if (playerFigure == null)
                return;

            FitDefenseStage();
            bool stepAround = strikeTarget > 0 && enemyDefeated != null &&
                strikeTarget <= enemyDefeated.Count && !enemyDefeated[strikeTarget - 1];
            Vector2 position = HeroDefensePosition(strikeTarget, heroReach, stepAround);
            marker.anchoredPosition = new Vector2(Mathf.Round(position.x) + (heroHit ? 6f : 0f),
                Mathf.Round(position.y));
            playerFigure.color = heroHit ? DefenseImpactTint : Color.white;
            SetDefensePose(playerFigure, HeroDefensePose(art, heroReach, guarding, heroHit), !heroDefeated);

            for (int enemyIndex = 0; enemyIndex < DefenseFigureCount; enemyIndex++)
            {
                int figureIndex = DefenseFigureIndex(enemyIndex);
                Image enemy = farBankThreats[figureIndex];
                float reach = enemyReach != null && enemyIndex < enemyReach.Count ? enemyReach[enemyIndex] : 0f;
                bool hit = enemyHit != null && enemyIndex < enemyHit.Count && enemyHit[enemyIndex];
                bool down = enemyDefeated != null && enemyIndex < enemyDefeated.Count && enemyDefeated[enemyIndex];
                Vector2 post = SpearmanPost(enemyIndex);
                float lungeTo = DefenseHeroPost.x - 24f;
                float x = Mathf.Lerp(post.x, lungeTo, reach) - (hit ? 6f : 0f);
                enemy.rectTransform.anchoredPosition = new Vector2(Mathf.Round(x), post.y);
                enemy.color = hit ? DefenseImpactTint : Color.white;
                SetDefensePose(enemy, EnemyDefensePose(art, reach, hit), !down);
            }
        }

        // M4: the bridge fight's own frames (whitewater_bridge_battle_actions,
        // battle_poses). A reach starts at 1 on contact and falls back to 0,
        // so the blow shows first and the recovery after it. Each pose falls
        // back to the walk-sheet frame the fight used before, so a missing
        // slice never blanks a figure.
        public const float DefenseContactReach = 0.6f;

        public static Sprite HeroDefensePose(RpgPixelArtManifest art, float reach, bool guarding, bool hit)
        {
            if (art == null)
                return null;
            // A braced hero takes the blow on the shield and keeps the guard.
            if (guarding)
                return Either(art.S00PlayerHold, art.FerryGuideBrace);
            if (hit)
                return Either(art.S00PlayerHit, art.FerryGuideSideIdle);
            if (reach > DefenseContactReach)
                return Either(art.S00PlayerSlash, art.FerryGuideSideWalk1);
            if (reach > 0f)
                return Either(art.S00PlayerRecover, art.FerryGuideSideWalk1);
            return Either(art.S00PlayerReady, art.FerryGuideSideIdle);
        }

        public static Sprite EnemyDefensePose(RpgPixelArtManifest art, float reach, bool hit)
        {
            if (art == null)
                return null;
            if (hit)
                return Either(art.BridgeGuardHurt, art.BridgeGuardIdle);
            if (reach > DefenseContactReach)
                return art.BridgeGuardThrust;
            if (reach > 0f)
                return Either(art.BridgeGuardAdvance, art.BridgeGuardThrust);
            return art.BridgeGuardIdle;
        }

        // Unity's own null check: a lost serialized reference is not C# null.
        private static Sprite Either(Sprite preferred, Sprite fallback) =>
            preferred != null ? preferred : fallback;

        private static void SetDefensePose(Image image, Sprite frame, bool standing)
        {
            // The fight's frames are 24 px wide, the walk sheet's 16: size
            // the figure to its frame at the stage's 2x so neither squeezes.
            if (frame != null && image.sprite != frame)
                image.rectTransform.sizeDelta = frame.rect.size * 2f;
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
