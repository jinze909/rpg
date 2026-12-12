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
    // S00 WhitewaterPrelude: Stage construction (Begin), responsive layout and UGUI art/widget factories.
    // Fields, nested state and Unity lifecycle live in WhitewaterPrelude.cs.
    public sealed partial class WhitewaterPrelude
    {
        public void Begin(Action exitAction)
        {
            onExit = exitAction;
            defenseEncounter = GetComponentInParent<WhitewaterDefenseEncounter>();
            defenseStarted = false;
            defenseWon = false;
            thirdBellStarted = false;
            phase = 0;
            clampKnocks = 0;
            wrenchQuestionsOpen = false;
            // The existing InputSystemUIInputModule owns dialogue navigation.
            RpgInputAdapter.SetUiContext();
            RpgInputAdapter.EnsureEventSystem(transform);
            // UGUI Cancel goes to the focused control instead of bubbling to S00.
            // Forward it to the existing exit path without a second input owner.

            var canvas = new GameObject("S00 Whitewater playable canvas",
                typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            // S00 shares the existing saved M6 SFX mixer/mute preference with
            // the playable EchoWell trial; no parallel audio bus is created.
            bellAudio = canvas.gameObject.AddComponent<AudioSource>();
            bellAudio.playOnAwake = false;
            bellAudio.spatialBlend = 0f;
            RpgAudioBus.Route(bellAudio);
            stageScaler = canvas.gameObject.AddComponent<CanvasScaler>();
            stageScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            stageScaler.referenceResolution = new Vector2(960f, 540f);
            RpgUiTheme.FitReferenceArea(stageScaler);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            CreateFullCanvasNightBackdrop(canvas.transform);

            chapterCard = RpgUiTheme.CreateBorderedPanel(canvas.transform, "S00 chapter card",
                new Vector2(0f, 189f), new Vector2(600f, 92f));
            chapterShownAt = Time.unscaledTime;
            title = Label(canvas.transform, SceneTitle, 28,
                new Vector2(0f, 209f), new Vector2(740f, 48f), Brass);
            stageSubtitle = Label(canvas.transform, Copy("s00.subtitle"), 17,
                new Vector2(0f, 168f), new Vector2(750f, 34f), Ink);
            art = RpgPixelArtManifest.LoadDefault();
            AddTiledArt(canvas.transform, "S00 ferry water",
                new Vector2(0f, 34f), new Vector2(790f, 180f),
                HarborSprite(HarborTileKind.WaterCalm));
            AddTiledArt(canvas.transform, "S00 shallow water",
                new Vector2(-267f, 83f), new Vector2(224f, 32f),
                HarborSprite(HarborTileKind.WaterShallow));
            AddTiledArt(canvas.transform, "S00 bridge wash",
                new Vector2(0f, -19f), new Vector2(720f, 32f),
                HarborSprite(HarborTileKind.WaterFoam));
            bridgeWalkway = AddTiledArt(canvas.transform, "S00 bridge walkway",
                new Vector2(0f, 12f), new Vector2(720f, 32f),
                HarborSprite(HarborTileKind.BridgePlank)).rectTransform;
            sinkingFarSpan = AddTiledArt(canvas.transform, "S00 sinking far span",
                new Vector2(-180f, 12f), new Vector2(360f, 32f),
                art?.SinkingFarBridge).rectTransform;
            sinkingFarSpan.gameObject.SetActive(false);
            bridgeCable = AddTiledArt(canvas.transform, "S00 main cable",
                new Vector2(0f, 34f), new Vector2(690f, 4f),
                art?.WhitewaterBraidedLine, 1f).rectTransform;
            cable = AddArt(canvas.transform, "Loose cable clamp",
                new Vector2(ClampX, 12f), art?.ClampCableLoose);
            shenLiFigure = AddArt(canvas.transform, "S00 Shen Li",
                new Vector2(ClampX + 58f, 18f), art?.ShenLiBridgeIdle);
            stretcher = AddArt(canvas.transform, "S00 rescue stretcher",
                new Vector2(-320f, 23f), art?.RescueStretcher).rectTransform;

            // The last boat and Han Qiao stay hidden until the rescue opens.
            lastBoat = AddArt(canvas.transform, "S00 last boat",
                new Vector2(295f, 91f), art?.WhitewaterFerryDeck).rectTransform;
            hanQiao = AddArt(canvas.transform, "S00 Han Qiao in water",
                new Vector2(-70f, 92f), art?.HanQiaoInWater).rectTransform;
            rescuePoint = AddArt(canvas.transform, "S00 rescue station",
                new Vector2(ClampX, 12f), HarborSprite(HarborTileKind.MooringPost))
                .rectTransform;
            rescuePoint.GetComponent<Image>().color = Brass;
            soldierRescueHelper = AddArt(canvas.transform, "S00 soldier rescue helper",
                new Vector2(RescueStationX(2) - 38f, 12f), art?.WhitewaterRescuerReady)
                .rectTransform;
            soldierRescueHelper.gameObject.SetActive(false);
            shenLiRescueLine = AddTiledArt(canvas.transform, "S00 Shen Li thrown rescue line",
                new Vector2(83f, 55f), new Vector2(315f, 4f),
                art?.WhitewaterBraidedLine, 1f).rectTransform;
            shenLiRescueLine.localRotation = Quaternion.Euler(0f, 0f, -13.6f);
            shenLiRescueLine.gameObject.SetActive(false);
            lastBoat.gameObject.SetActive(false);
            hanQiao.gameObject.SetActive(false);
            rescuePoint.gameObject.SetActive(false);

            // Keep the safety line and follower status legible independently
            // of the character art and colour-dependent guidance.
            evacueeSafeLine = Panel(canvas.transform, "S00 evacuation safe line",
                new Vector2(EvacueeSafeX, 12f), new Vector2(14f, 62f),
                new Color(0.66f, 0.84f, 0.59f)).rectTransform;
            evacuee = AddArt(canvas.transform, "S00 last evacuee",
                new Vector2(EvacueeStartX, 12f), art?.WhitewaterRetreatCook).rectTransform;
            evacueeEscortStatus = Label(evacuee, "", 12,
                new Vector2(0f, 32f), new Vector2(82f, 20f), Ink);
            evacueeEscortStatus.gameObject.name = "S00 evacuee escort status";
            evacueeEscortStatus.raycastTarget = false;
            evacueeEscortStatus.gameObject.SetActive(false);
            evacueeSafeLine.gameObject.SetActive(false);
            evacuee.gameObject.SetActive(false);

            spareRope = AddArt(canvas.transform, "S00 spare rope at clamp",
                SpareRopeDock, art?.SpareRescueRope).rectTransform;
            spareRope.gameObject.SetActive(false);
            bridgePost = AddArt(canvas.transform, "S00 bridge defence post",
                new Vector2(BridgePostX, 12f), HarborSprite(HarborTileKind.MooringPost))
                .rectTransform;
            bridgePost.GetComponent<Image>().color = Brass;
            bridgePost.gameObject.SetActive(false);
            farBankLanternLeft = AddArt(canvas.transform, "S00 far bank lantern left",
                new Vector2(-293f, 90f), HarborSprite(HarborTileKind.LanternPost))
                .rectTransform;
            farBankLanternRight = AddArt(canvas.transform, "S00 far bank lantern right",
                new Vector2(-256f, 90f), HarborSprite(HarborTileKind.LanternPost))
                .rectTransform;
            farBankLanternLeft.gameObject.SetActive(false);
            farBankLanternRight.gameObject.SetActive(false);
            farBankLookout = AddArt(canvas.transform, "S00 forward lookout",
                new Vector2(FarBankLookoutX, 12f), HarborSprite(HarborTileKind.LanternPost))
                .rectTransform;
            farBankLookout.GetComponent<Image>().color = Brass;
            farBankLookout.gameObject.SetActive(false);
            playerFigure = AddArt(canvas.transform, "S00 player",
                new Vector2(walker.x, 12f), art?.FerryGuideIdle);
            marker = playerFigure.rectTransform;
            for (int i = 0; i < farBankThreats.Length; i++)
            {
                farBankThreats[i] = AddArt(canvas.transform, "S00 far-bank approaching figure " + i,
                    new Vector2(-283f + i * 34f, 22f), art?.BridgeGuardIdle);
                farBankThreats[i].gameObject.SetActive(false);
            }

            Image dialogueBoxImage = Panel(canvas.transform, "S00 dialogue box",
                new Vector2(0f, -112f), new Vector2(860f, 118f), new Color(0.06f, 0.08f, 0.11f, 0.90f));
            Outline dialogueBoxOutline = dialogueBoxImage.gameObject.AddComponent<Outline>();
            dialogueBoxOutline.effectColor = new Color(0.72f, 0.63f, 0.44f, 0.85f);
            dialogueBoxOutline.effectDistance = new Vector2(2f, -2f);
            dialogueBox = dialogueBoxImage.gameObject;
            Image speakerPlateImage = Panel(canvas.transform, "S00 speaker plate",
                new Vector2(-338f, -44f), new Vector2(184f, 28f), new Color(0.10f, 0.13f, 0.18f, 0.96f));
            Outline speakerPlateOutline = speakerPlateImage.gameObject.AddComponent<Outline>();
            speakerPlateOutline.effectColor = new Color(0.72f, 0.63f, 0.44f, 0.85f);
            speakerPlateOutline.effectDistance = new Vector2(2f, -2f);
            Text speakerPlateLabel = Label(speakerPlateImage.transform, Copy("s00.speaker_plate"), 15,
                Vector2.zero, new Vector2(176f, 24f), Brass);
            speakerPlateLabel.alignment = TextAnchor.MiddleCenter;
            speakerPlate = speakerPlateImage.gameObject;
            speakerName = speakerPlateLabel;
            narration = Label(canvas.transform, "", 18,
                new Vector2(0f, -98f), new Vector2(824f, 68f), Ink);
            narration.alignment = TextAnchor.UpperLeft;
            narration.lineSpacing = 1.25f;
            narration.horizontalOverflow = HorizontalWrapMode.Wrap;
            instructions = Label(canvas.transform, "", 14,
                new Vector2(0f, -149f), new Vector2(824f, 26f), Brass);
            instructions.alignment = TextAnchor.MiddleLeft;
            // One speaker per page: the sergeant, Shen Li, Han Qiao and the
            // two bit parts (Ma Xiaoliu at roll call, the stranded cook) each
            // get their own line with the nameplate turning to them.
            pager = RpgDialoguePager.AttachScene(narration, speakerPlateLabel, null, null,
                EnglishCopy("s00.speaker.sergeant"), ChineseCopy("s00.speaker.sergeant"),
                EnglishCopy("s00.speaker.shen_li"), ChineseCopy("s00.speaker.shen_li"),
                EnglishCopy("s00.speaker.han_qiao"), ChineseCopy("s00.speaker.han_qiao"),
                "Ma Xiaoliu", "马小六", "Cook", "炊事兵");
            pager.SpeakerPages = true;
            // Paging now supplies a focused control even during committed
            // walk beats. Route Cancel through their existing pause guard.
            pager.NextButton.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(RequestStageExit);
            for (int i = 0; i < choices.Length; i++)
            {
                int choice = i;
                choices[i] = Button(canvas.transform, "S00 choice " + i,
                    new Vector2((i - 1) * 250f, -192f), new Vector2(232f, 50f),
                    () => Choose(choice));
                choices[i].gameObject.AddComponent<RpgActionMenuCancelHandler>()
                    .Initialize(Close);
                choiceLabels[i] = Label(choices[i].transform, "", 17,
                    Vector2.zero, new Vector2(224f, 48f), Ink);
                pager.HoldChoices(choices[i]);
            }
            next = Button(canvas.transform, "S00 continue to workshop",
                new Vector2(145f, -245f), new Vector2(228f, 29f), ContinueScene);
            next.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(Close);
            Label(next.transform, Copy("s00.button.workshop"), 14,
                Vector2.zero, new Vector2(222f, 27f), Ink);
            next.gameObject.SetActive(false);
            pager.HoldChoices(next);
            exit = Button(canvas.transform, "S00 return to Bootstrap",
                new Vector2(388f, 232f), ExitButtonSize, RequestStageExit);
            exit.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(Close);
            exitLabel = Label(exit.transform, Copy("s00.button.back_to_entry"), 14,
                Vector2.zero, ExitButtonSize - new Vector2(8f, 4f), Ink);

            // A completed S00 can be skipped on replay, but never resumed from
            // an unearned checkpoint. The existing Makinom third-bell fact is
            // the sole gate; this button grants no battle or quest reward.
            skipCompletedReplay = Button(canvas.transform,
                "S00 skip completed prologue", Vector2.zero,
                SkipReplaySize, SkipCompletedPrologue);
            skipCompletedReplay.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(Close);
            RectTransform skipRect = (RectTransform)skipCompletedReplay.transform;
            skipRect.anchorMin = skipRect.anchorMax = new Vector2(1f, 1f);
            skipRect.anchoredPosition = SkipReplayCornerOffset;
            skipRect.sizeDelta = SkipReplaySize;
            skipCompletedReplayLabel = Label(skipCompletedReplay.transform, "", 13,
                Vector2.zero, new Vector2(176f, 26f), Ink);
            skipCompletedReplay.gameObject.SetActive(HasEarnedThirdBell());
            RefreshCompletedReplayLabel();
            ShowRollCall();
            RefreshStageLayout(true);
            AttachCrossingWorld(canvas);
        }

        // The tile-map world is presentation only. If it cannot be built the
        // flat stage remains fully playable, so a failure never blocks S00.
        private void AttachCrossingWorld(Canvas canvas)
        {
            try
            {
                crossingWorld = WhitewaterCrossingWorld.Attach(this, canvas);
            }
            catch (Exception error)
            {
                crossingWorld = null;
                Debug.LogWarning("S00 keeps its flat stage; the crossing world failed to build: " + error);
            }
        }

        // Keep real UGUI options reachable at extreme aspect ratios. The
        // original 960x540 positions put left/right dialogue choices outside
        // a portrait viewport and the lower action row below a 32:9 screen.
        // Layout is presentation only: the same callbacks, ORK authority and
        // Makinom choice outcomes remain wired to these exact buttons.
        private static Vector2[] StageLayoutSlots(float aspect)
        {
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                aspect = 16f / 9f;

            // Portrait keeps the story column in the middle of the screen,
            // but the way back is a corner control there too: in the top
            // right above the replay skip, not floating over the river.
            if (aspect <= 0.95f)
                return new[]
                {
                    new Vector2(0f, 209f), new Vector2(0f, 168f),
                    new Vector2(0f, -45f), new Vector2(0f, -105f),
                    new Vector2(0f, -150f), new Vector2(0f, -204f),
                    new Vector2(0f, -258f), new Vector2(0f, -300f),
                    CornerExitSlot(aspect, 14f)
                };

            // The way back is a corner control: it follows the real screen
            // corner, not the 960x540 reference area, so on 21:9 and 32:9 it
            // does not sit inside the picture and on 4:3 it does not hang
            // over the bridge below the top edge.
            Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
            if (aspect >= 2.55f)
            {
                float halfHeight = half.y;
                return new[]
                {
                    new Vector2(0f, halfHeight - 30f),
                    new Vector2(0f, halfHeight - 75f),
                    new Vector2(0f, halfHeight - 136f),
                    new Vector2(0f, halfHeight - 198f),
                    new Vector2(-250f, halfHeight - 245f),
                    new Vector2(0f, halfHeight - 245f),
                    new Vector2(250f, halfHeight - 245f),
                    new Vector2(145f, halfHeight - 296f),
                    CornerExitSlot(aspect, 6f)
                };
            }

            // Landscape uses the on-location layout every other scene uses:
            // the dialogue box along the bottom, the prompt in its lower
            // left, the answers in a column on the right above it, and the
            // continue control in the box's lower right. The chapter card
            // keeps to the top edge of the screen (unchanged at 16:9).
            return new[]
            {
                new Vector2(0f, half.y - 32f), new Vector2(0f, half.y - 58f),
                // Keep the body below the 30px speaker plate and its 2px outline.
                new Vector2(0f, -140f), new Vector2(-130f, -232f),
                ChoiceSlot(0, 3), ChoiceSlot(1, 3), ChoiceSlot(2, 3),
                RpgUiTheme.DialogueAdvancePosition,
                // The way back sits in the top-right corner, off the bridge
                // and clear of the chapter card.
                CornerExitSlot(aspect, 14f)
            };
        }

        // Size of the way back to the entry, and its distance from the
        // right edge of the screen. At 16:9 this is the authored (396, 240).
        public static readonly Vector2 ExitButtonSize = new Vector2(144f, 32f);
        public const float CornerRightMargin = 12f;

        public static Vector2 CornerExitSlot(float aspect, float topMargin)
        {
            Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
            return new Vector2(
                half.x - CornerRightMargin - 0.5f * ExitButtonSize.x,
                half.y - topMargin - 0.5f * ExitButtonSize.y);
        }

        // The replay skip stands right under the way back, right edges
        // aligned, so the two corner controls never cover each other.
        public static readonly Vector2 SkipReplaySize = new Vector2(180f, 28f);
        public static readonly Vector2 SkipReplayCornerOffset = new Vector2(
            -CornerRightMargin - 0.5f * 180f, -52f - 0.5f * 28f);

        private static Vector2[] TwoChoiceLayoutSlots(float aspect)
        {
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                aspect = 16f / 9f;

            // Keep the two authored wrench questions balanced instead of
            // leaving the third, unused choice slot as an empty center gap.
            if (aspect <= 0.95f)
                return new[]
                {
                    new Vector2(0f, -150f), new Vector2(0f, -258f)
                };

            if (aspect >= 2.55f)
            {
                float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y;
                return new[]
                {
                    new Vector2(-125f, halfHeight - 245f),
                    new Vector2(125f, halfHeight - 245f)
                };
            }

            return new[] { ChoiceSlot(0, 2), ChoiceSlot(1, 2) };
        }

        private static Vector2 ChoiceSlot(int index, int count) =>
            new Vector2(ChoiceColumnX, RpgUiTheme.ChoicePosition(index, count).y);

        private static bool LandscapeLayout(float aspect) => aspect > 0.95f && aspect < 2.55f;

        private void FadeChapterCard()
        {
            if (chapterCard == null || ChapterCardAlpha <= 0f)
                return;
            float age = Time.unscaledTime - chapterShownAt;
            ChapterCardAlpha = Mathf.Clamp01(1f - (age - ChapterCardSeconds) / ChapterCardFadeSeconds);
            foreach (Graphic part in chapterCard.GetComponentsInChildren<Graphic>(true))
                part.canvasRenderer.SetAlpha(ChapterCardAlpha);
            if (title != null)
                title.canvasRenderer.SetAlpha(ChapterCardAlpha);
            if (stageSubtitle != null)
                stageSubtitle.canvasRenderer.SetAlpha(ChapterCardAlpha);
        }

        /// <summary>
        /// Lay the stage out for a screen of this shape (tests capture each
        /// supported shape); zero or less goes back to the live screen.
        /// </summary>
        public void LayoutForAspect(float aspect)
        {
            layoutAspectOverride = aspect > 0f && !float.IsInfinity(aspect) ? aspect : 0f;
            RefreshStageLayout(true);
        }

        private void RefreshStageLayout(bool force = false)
        {
            if (title == null || stageSubtitle == null || exit == null)
                return;
            float aspect = layoutAspectOverride > 0f ? layoutAspectOverride :
                (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            if (!force && Mathf.Abs(lastStageLayoutAspect - aspect) < 0.01f)
                return;
            lastStageLayoutAspect = aspect;
            repairPause?.LayoutForViewportAspect(aspect);
            Vector2[] slots = StageLayoutSlots(aspect);
            title.rectTransform.anchoredPosition = slots[0];
            stageSubtitle.rectTransform.anchoredPosition = slots[1];
            if (chapterCard != null)
                chapterCard.rectTransform.anchoredPosition = 0.5f * (slots[0] + slots[1]);
            narration.rectTransform.anchoredPosition = slots[2];
            instructions.rectTransform.anchoredPosition = slots[3];
            Vector2[] twoChoiceSlots = openChoicesEnglish != null &&
                openChoicesEnglish.Length == 2 ? TwoChoiceLayoutSlots(aspect) : null;
            for (int i = 0; i < choices.Length; i++)
            {
                Vector2 position = twoChoiceSlots != null && i < twoChoiceSlots.Length
                    ? twoChoiceSlots[i] : slots[i + 4];
                ((RectTransform)choices[i].transform).anchoredPosition = position;
            }
            ((RectTransform)next.transform).anchoredPosition = slots[7];
            ((RectTransform)exit.transform).anchoredPosition = slots[8];

            bool landscape = LandscapeLayout(aspect);
            var box = (RectTransform)dialogueBox.transform;
            var plate = (RectTransform)speakerPlate.transform;
            if (landscape)
            {
                box.anchoredPosition = RpgUiTheme.DialogueBoxPosition;
                box.sizeDelta = RpgUiTheme.DialogueBoxSize;
                plate.anchoredPosition = RpgUiTheme.NameplatePosition;
                plate.sizeDelta = RpgUiTheme.NameplateSize;
            }
            else
            {
                box.anchoredPosition = slots[2] + new Vector2(0f, -14f);
                box.sizeDelta = new Vector2(860f, 118f);
                plate.anchoredPosition = slots[2] + new Vector2(-338f, 54f);
                plate.sizeDelta = new Vector2(184f, 28f);
            }
            speakerName.rectTransform.sizeDelta = plate.sizeDelta - new Vector2(12f, 4f);
            Vector2 choiceSize = landscape ? RpgUiTheme.ChoiceSize : new Vector2(232f, 50f);
            for (int i = 0; i < choices.Length; i++)
            {
                ((RectTransform)choices[i].transform).sizeDelta = choiceSize;
                choiceLabels[i].rectTransform.sizeDelta = choiceSize - new Vector2(16f, 4f);
            }
            if (chapterCard != null)
                chapterCard.rectTransform.sizeDelta = landscape ? new Vector2(440f, 58f) : new Vector2(600f, 92f);

            // In portrait, constrain narrative copy to the actual Canvas
            // width instead of letting labels bleed behind the entry screen.
            float logicalWidth = RpgUiTheme.LogicalCanvasSize(aspect).x;
            bool portrait = aspect <= 0.95f;
            float textWidth = Mathf.Max(240f, logicalWidth - 30f);
            title.rectTransform.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal, portrait ? Mathf.Min(580f, textWidth) : 580f);
            stageSubtitle.rectTransform.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal, portrait ? Mathf.Min(580f, textWidth) : 580f);
            narration.rectTransform.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal, portrait ? Mathf.Min(840f, textWidth) : 840f);
            narration.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, landscape ? 96f : 68f);
            instructions.rectTransform.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal, portrait ? Mathf.Min(790f, textWidth) : landscape ? 560f : 790f);
        }

        private Sprite HarborSprite(HarborTileKind kind)
        {
            Sprite[] tiles = art?.HarborTiles;
            int index = (int)kind;
            return tiles != null && index < tiles.Length ? tiles[index] : null;
        }

        private static Image AddArt(Transform parent, string name, Vector2 position, Sprite sprite)
        {
            Vector2 size = sprite != null ? sprite.rect.size * 2f : new Vector2(32f, 48f);
            Image image = Panel(parent, name, position, size, Color.white);
            RpgStoryArtResolver.ApplyPixelSprite(image, sprite);
            return image;
        }

        private static Image AddTiledArt(Transform parent, string name, Vector2 position,
            Vector2 size, Sprite sprite, float pixelScale = 2f)
        {
            Image image = Panel(parent, name, position, size, Color.white);
            RpgStoryArtResolver.ApplyPixelSprite(image, sprite);
            if (sprite != null)
            {
                image.type = Image.Type.Tiled;
                image.pixelsPerUnitMultiplier = 1f / (image.pixelsPerUnit * pixelScale);
            }
            return image;
        }

        private static Image Panel(Transform parent, string name, Vector2 pos,
            Vector2 size, Color color)
        {
            var objectWithImage = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            objectWithImage.transform.SetParent(parent, false);
            var image = objectWithImage.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = pos;
            return image;
        }

        private static Text Label(Transform parent, string message, int fontSize,
            Vector2 pos, Vector2 size, Color color)
        {
            Text label = RpgUiLabels.AddLabel(parent, message, fontSize, color, pos, size);
            label.font = RpgUiLocalization.PresentationFont(label.font);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(12, fontSize - 5);
            label.resizeTextMaxSize = fontSize;
            return label;
        }

        private static Button Button(Transform parent, string name, Vector2 pos,
            Vector2 size, UnityEngine.Events.UnityAction action)
        {
            var obj = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            // The same dark, brass-glow buttons as every other scene.
            obj.GetComponent<Image>().color = Color.white;
            var button = obj.GetComponent<Button>();
            button.colors = RpgUiTheme.ButtonTint(RpgUiTheme.CardButtonColor);
            var border = obj.AddComponent<Outline>();
            border.effectColor = RpgUiTheme.CardBorderColor;
            border.effectDistance = new Vector2(1f, -1f);
            button.onClick.AddListener(action);
            return button;
        }
    }
}
