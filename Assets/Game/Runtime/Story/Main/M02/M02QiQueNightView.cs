using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-owned bilingual UGUI for M02's optional Qi Que night conversation.
    /// The host supplies the debt discovery already stored by Makinom.
    ///
    /// With onLocation the conversation plays at the dock warehouse door in
    /// the night town: no paper card, only a dialogue box along the bottom.
    /// </summary>
    public sealed class M02QiQueNightView : IDisposable
    {
        private readonly M02QiQueNight night;
        private readonly GameObject canvasObject;
        private readonly RectTransform authoredView;
        private readonly RectTransform backdrop;
        private readonly RectTransform paper;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Button progressButton;
        private readonly Text progressLabel;
        // On location only: the dark frame behind the portrait, shown only
        // while the portrait has a sprite.
        private readonly Image dialogueBox;
        private readonly RectTransform dialogueBoxFill;
        private readonly Image portraitFrame;
        private Action onFinished;
        private bool delivered;
        private bool disposed;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool warehouseNextPortrait;
        private bool warehouseNextShortPortrait;
        private bool warehouseChromeShortPortrait;

        private const float PhonePrimaryControlHeight = 136f;

        /// <summary>Smallest body text size on location (best fit never goes below it).</summary>
        public const int OnLocationMinTextSize = 14;
        private const int OnLocationBodyTextSize = 18;
        private const int OnLocationPortraitBodyTextSize = 30;

        /// <summary>True when the conversation plays at the warehouse door instead of a paper card.</summary>
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        /// <summary>On location: reads the scene a page at a time (null on the card).</summary>
        public RpgDialoguePager Pager => pager;
        public bool OnLocation { get; }

        public M02QiQueNight Night => night;
        public RectTransform AuthoredPanel => authoredView;
        public Text HeadingText => heading;
        public Text Dialogue => dialogue;
        public Image StageIcon => stageIcon;
        public Button ProgressButton => progressButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M02QiQueNightView(Transform parent, bool debtAlreadyKnown, Action onFinished,
            bool onLocation = false)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (onFinished == null)
                throw new ArgumentNullException(nameof(onFinished));

            night = new M02QiQueNight(debtAlreadyKnown);
            night.Begin();
            this.onFinished = onFinished;
            artManifest = RpgPixelArtManifest.LoadDefault();

            OnLocation = onLocation;
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M02 Qi Que warehouse canvas", 125, out authoredView,
                new Color(0.04f, 0.06f, 0.08f, 0.98f));
            backdrop = canvasObject.transform.Find(
                "M02 Qi Que warehouse canvas backdrop") as RectTransform;
            paper = authoredView.Find(
                "M02 Qi Que warehouse canvas paper") as RectTransform;
            if (onLocation)
            {
                // The lit warehouse door stays on screen in the night town:
                // only a dialogue box along the bottom, clear of the player.
                RpgUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
                dialogueBox = RpgUiTheme.CreateBorderedPanel(authoredView, "M02 Qi Que dialogue box",
                    RpgUiTheme.DialogueBoxPosition, RpgUiTheme.DialogueBoxSize);
                dialogueBoxFill = dialogueBox.transform.Find(
                    "M02 Qi Que dialogue box fill") as RectTransform;
                portraitFrame = RpgUiTheme.CreateBorderedPanel(authoredView,
                    "M02 Qi Que portrait frame", RpgUiTheme.DialoguePortraitPosition,
                    RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    RpgUiTheme.DialoguePortraitColor);
                RpgUiTheme.CreateBorderedPanel(authoredView, "M02 Qi Que nameplate",
                    RpgUiTheme.NameplatePosition, RpgUiTheme.NameplateSize);
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 Qi Que stage icon",
                    RpgUiTheme.DialoguePortraitPosition, RpgUiTheme.DialoguePortraitSize,
                    ResolveStageSprite());
                heading = RpgUiTheme.CreateLabel(authoredView, 17,
                    RpgUiTheme.NameplatePosition,
                    RpgUiTheme.NameplateSize - new Vector2(16f, 2f),
                    RpgUiTheme.NameplateTextColor);
                heading.alignment = TextAnchor.MiddleLeft;
                dialogue = RpgUiTheme.CreateLabel(authoredView, OnLocationBodyTextSize,
                    RpgUiTheme.DialogueTextPosition, RpgUiTheme.DialogueTextSize,
                    RpgUiTheme.DefaultPaperColor);
                dialogue.alignment = TextAnchor.UpperLeft;
                dialogue.resizeTextMinSize = OnLocationMinTextSize;
                progressButton = RpgUiTheme.CreateButton(authoredView,
                    "M02 Qi Que continue", RpgUiTheme.DialogueAdvancePosition,
                    RpgUiTheme.DialogueAdvanceSize, 16, out progressLabel,
                    RpgUiTheme.CardButtonColor);
                progressButton.onClick.AddListener(Advance);
            }
            else
            {
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 Qi Que stage icon",
                    new Vector2(-346f, 39f), new Vector2(112f, 112f),
                    ResolveStageSprite());
                heading = RpgUiTheme.CreateLabel(authoredView, 25,
                    new Vector2(0f, 211f), new Vector2(835f, 50f));
                dialogue = RpgUiTheme.CreateLabel(authoredView, 21,
                    new Vector2(72f, 39f), new Vector2(678f, 265f));
                dialogue.alignment = TextAnchor.MiddleLeft;
                progressButton = RpgUiTheme.CreateButton(authoredView,
                    "M02 Qi Que continue", new Vector2(0f, -213f),
                    new Vector2(540f, 55f), 18, out progressLabel,
                    RpgUiTheme.CardButtonColor);
                progressButton.onClick.AddListener(Advance);
            }

            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            LayoutForViewportAspect(aspect);
            // On location the scene is read a page at a time at full size,
            // the nameplate following whoever speaks (RpgDialoguePager).
            if (OnLocation)
            {
                pager = RpgDialoguePager.AttachScene(dialogue, heading, stageIcon, () =>
                {
                    if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    {
                        if (pager != null && !pager.IsReading)
                            completedPassageKey = CurrentPassageKey();
                        Refresh();
                    }
                }, "Qi Que", "祁雀");
                // Each spoken line gets its own page, so the nameplate and
                // portrait turn to Qi Que while she speaks.
                pager.SpeakerPages = true;
                pager.ReserveNextControlFooter = true;
                bool initialPortrait = aspect <= 0.60f;
                ApplyWarehouseNext(initialPortrait, initialPortrait && aspect >= 0.50f);
                pager.HoldChoices(progressButton);
            }
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        internal void RestoreLostWorldBackdrop()
        {
            if (!disposed && OnLocation)
                RpgUiTheme.RestoreDarkBackdrop(canvasObject);
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed)
                return;
            // A scene unload can destroy the warehouse canvas before its
            // owner disposes the view. Detach locale callbacks on that path.
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(authoredView, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (!OnLocation)
            {
                ApplyCardLayout(portrait, shortPortrait);
                return;
            }

            // Re-page larger narrow-screen type into the existing footer-safe box.
            ApplyWarehouseChrome(shortPortrait);
            ApplyWarehouseNext(portrait, shortPortrait);
            int bodySize = portrait ? OnLocationPortraitBodyTextSize : OnLocationBodyTextSize;
            if (dialogue.fontSize == bodySize && dialogue.resizeTextMaxSize == bodySize)
                return;
            string passageKey = CurrentPassageKey();
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            dialogue.fontSize = bodySize;
            dialogue.resizeTextMaxSize = bodySize;
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                if (!delivered)
                    KeepFocus();
            }
            else
            {
                pager?.Sync();
            }
        }

        private void ApplyWarehouseChrome(bool shortPortrait)
        {
            if (warehouseChromeShortPortrait == shortPortrait)
                return;
            warehouseChromeShortPortrait = shortPortrait;
            if (dialogueBox != null)
            {
                Vector2 fillSize = shortPortrait ? new Vector2(900f, 326f) : RpgUiTheme.DialogueBoxSize;
                Vector2 boxPos = shortPortrait ? new Vector2(0f, -233f) : RpgUiTheme.DialogueBoxPosition;
                Vector2 borderPad = new Vector2(2f * RpgUiTheme.DialogueBorderWidth,
                    2f * RpgUiTheme.DialogueBorderWidth);
                SetRect(dialogueBox.rectTransform, boxPos.x, boxPos.y,
                    fillSize.x + borderPad.x, fillSize.y + borderPad.y);
                if (dialogueBoxFill != null)
                    dialogueBoxFill.sizeDelta = fillSize;
            }
            if (shortPortrait)
            {
                SetRect((RectTransform)progressButton.transform,
                    0f, -296f, 840f, PhonePrimaryControlHeight);
                SetType(progressLabel, 30, false);
            }
            else
            {
                SetRect((RectTransform)progressButton.transform,
                    RpgUiTheme.DialogueAdvancePosition.x, RpgUiTheme.DialogueAdvancePosition.y,
                    RpgUiTheme.DialogueAdvanceSize.x, RpgUiTheme.DialogueAdvanceSize.y);
                SetType(progressLabel, 16, true);
            }
        }

        private void ApplyWarehouseNext(bool portrait, bool shortPortrait)
        {
            if (pager == null ||
                (warehouseNextPortrait == portrait && warehouseNextShortPortrait == shortPortrait))
                return;
            warehouseNextPortrait = portrait;
            warehouseNextShortPortrait = shortPortrait;
            var next = (RectTransform)pager.NextButton.transform;
            // Grow left and down from the pager's existing footer anchor.
            // The portrait control stays below the text and inside the box;
            // the final story action is still held by the pager until reveal.
            next.pivot = shortPortrait
                ? new Vector2(0.82f, 0.90f)
                : portrait
                    ? new Vector2(0.75f, 0.78f)
                    : new Vector2(0.5f, 0.5f);
            next.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait
                    ? new Vector2(144f, 76f)
                    : new Vector2(64f, 26f);
            Text label = pager.NextButton.GetComponentInChildren<Text>(true);
            SetType(label, portrait ? 30 : 14, !portrait);
            label.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            label.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
        }

        private void ApplyCardLayout(bool portrait, bool shortPortrait)
        {
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, shortPortrait ? 1660f : portrait ? 1840f : 530f);
            authoredView.sizeDelta = new Vector2(960f, shortPortrait ? 1640f : portrait ? 1800f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, shortPortrait ? 1600f : portrait ? 1760f : 515f);

            if (stageIcon != null)
                SetRect(stageIcon.rectTransform,
                    portrait ? -344f : -346f, shortPortrait ? 690f : portrait ? 770f : 39f,
                    portrait ? 120f : 112f, portrait ? 120f : 112f);

            SetRect(heading.rectTransform,
                portrait ? 72f : 0f, shortPortrait ? 690f : portrait ? 770f : 211f,
                portrait ? 680f : 835f, portrait ? 100f : 50f);
            SetType(heading, portrait ? 32 : 25, !portrait);

            SetRect(dialogue.rectTransform,
                portrait ? 0f : 72f, shortPortrait ? 50f : portrait ? 110f : 39f,
                portrait ? 840f : 678f, shortPortrait ? 1100f : portrait ? 1140f : 265f);
            dialogue.alignment = portrait ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            SetType(dialogue, portrait ? 26 : 21, !portrait);

            SetRect((RectTransform)progressButton.transform,
                0f, shortPortrait ? -650f : portrait ? -642f : -213f,
                portrait ? 840f : 540f, shortPortrait ? PhonePrimaryControlHeight : portrait ? 104f : 55f);
            SetType(progressLabel, portrait ? 30 : 18, !portrait);
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetType(Text label, int size, bool bestFit)
        {
            label.resizeTextForBestFit = bestFit;
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        private string CurrentPassageKey() =>
            $"{delivered}:{night.Stage}:{night.DebtAlreadyKnown}:{night.DebtConfronted}:{night.ChartStudied}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (!samePassage)
                completedPassageKey = null;
            bool finishedCurrentPassage =
                samePassage &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            if (finishedCurrentPassage)
                completedPassageKey = passageKey;
            bool restoreFinishedPager =
                samePassage &&
                (preserveFinishedPager || finishedCurrentPassage);
            pager.Sync();
            if (restoreFinishedPager && pager.IsReading)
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
            lastPagerPassageKey = passageKey;
        }

        private void KeepFocus()
        {
            if (pager != null && pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
            {
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, pager.NextButton);
                return;
            }
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, progressButton);
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (stageIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(stageIcon, ResolveStageSprite());
            if (portraitFrame != null)
                portraitFrame.gameObject.SetActive(stageIcon != null && stageIcon.gameObject.activeSelf);

            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = dialogue.font = progressLabel.font = font;
            heading.text = RpgUiLocalization.Get("m02.qi_que_night.title");
            dialogue.text = M02QiQueNightDialogue.Describe(night, chinese);
            switch (night.Stage)
            {
                case M02QiQueNightStage.AtWarehouse:
                    progressLabel.text = night.DebtAlreadyKnown
                        ? RpgUiLocalization.Get("m02.qi_que_night.action.ask_about_loan")
                        : RpgUiLocalization.Get("m02.qi_que_night.action.go_over");
                    break;
                case M02QiQueNightStage.ConfrontingDebt:
                    progressLabel.text = RpgUiLocalization.Get("m02.qi_que_night.action.hear_her_out");
                    break;
                case M02QiQueNightStage.OfferingCake:
                    progressLabel.text = night.DebtConfronted
                        ? RpgUiLocalization.Get("m02.qi_que_night.action.look_at_chart")
                        : RpgUiLocalization.Get("m02.qi_que_night.action.take_cake");
                    break;
                case M02QiQueNightStage.ReviewingChart:
                    progressLabel.text = RpgUiLocalization.Get("m02.qi_que_night.action.say_goodnight");
                    break;
                default:
                    progressLabel.text = string.Empty;
                    break;
            }
            progressButton.gameObject.SetActive(!delivered &&
                night.Stage != M02QiQueNightStage.Finished);
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (!delivered)
                KeepFocus();
        }

        private Sprite ResolveStageSprite()
        {
            switch (night.Stage)
            {
                case M02QiQueNightStage.AtWarehouse:
                    return RpgStoryArtResolver.ResolveM07CargoCrateSprite(false, artManifest);
                case M02QiQueNightStage.ConfrontingDebt:
                    return RpgStoryArtResolver.ResolveM02LedgerSprite(artManifest);
                case M02QiQueNightStage.OfferingCake:
                    return RpgStoryArtResolver.ResolveM03TidalChartSprite(false, artManifest);
                case M02QiQueNightStage.ReviewingChart:
                    return RpgStoryArtResolver.ResolveM03TidalChartSprite(true, artManifest);
                default:
                    return null;
            }
        }

        private void Advance()
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            switch (night.Stage)
            {
                case M02QiQueNightStage.AtWarehouse:
                    night.Greet();
                    break;
                case M02QiQueNightStage.ConfrontingDebt:
                    night.DiscussDebt();
                    break;
                case M02QiQueNightStage.OfferingCake:
                    night.AcceptCake();
                    break;
                case M02QiQueNightStage.ReviewingChart:
                    // Lock against reentrant UGUI submits before handing off to
                    // the scene host. A failed handoff must keep the warehouse
                    // scene retryable rather than hiding the continue button.
                    delivered = true;
                    Refresh();
                    try
                    {
                        night.Leave(onFinished);
                        onFinished = null;
                        // The host may keep this view alive after the successful
                        // handoff. Refresh the Finished presentation so the
                        // previous chart icon cannot linger on the overlay.
                        Refresh();
                    }
                    catch
                    {
                        if (!disposed)
                        {
                            delivered = false;
                            Refresh();
                        }
                        throw;
                    }
                    return;
                default:
                    return;
            }
            Refresh();
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            onFinished = null;
            RpgUiLocalization.Changed -= Refresh;
            if (progressButton != null)
                progressButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || authoredView == null || heading == null ||
                dialogue == null || progressButton == null || progressLabel == null;
        }
    }
}
