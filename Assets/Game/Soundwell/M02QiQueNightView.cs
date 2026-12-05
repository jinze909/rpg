using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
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
        private readonly Font latinFont;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Button progressButton;
        private readonly Text progressLabel;
        // On location only: the dark frame behind the portrait, shown only
        // while the portrait has a sprite.
        private readonly Image portraitFrame;
        private Action onFinished;
        private bool delivered;
        private bool disposed;

        /// <summary>Smallest body text size on location (best fit never goes below it).</summary>
        public const int OnLocationMinTextSize = 14;

        /// <summary>True when the conversation plays at the warehouse door instead of a paper card.</summary>
        private SoundwellDialoguePager pager;

        /// <summary>On location: reads the scene a page at a time (null on the card).</summary>
        public SoundwellDialoguePager Pager => pager;
        public bool OnLocation { get; }

        public M02QiQueNight Night => night;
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
            latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            artManifest = RpgPixelArtManifest.LoadDefault();

            OnLocation = onLocation;
            canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                parent, "M02 Qi Que warehouse canvas", 125, out authoredView,
                new Color(0.04f, 0.06f, 0.08f, 0.98f));
            if (onLocation)
            {
                // The lit warehouse door stays on screen in the night town:
                // only a dialogue box along the bottom, clear of the player.
                SoundwellUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
                SoundwellUiTheme.CreateBorderedPanel(authoredView, "M02 Qi Que dialogue box",
                    SoundwellUiTheme.DialogueBoxPosition, SoundwellUiTheme.DialogueBoxSize);
                portraitFrame = SoundwellUiTheme.CreateBorderedPanel(authoredView,
                    "M02 Qi Que portrait frame", SoundwellUiTheme.DialoguePortraitPosition,
                    SoundwellUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    SoundwellUiTheme.DialoguePortraitColor);
                SoundwellUiTheme.CreateBorderedPanel(authoredView, "M02 Qi Que nameplate",
                    SoundwellUiTheme.NameplatePosition, SoundwellUiTheme.NameplateSize);
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 Qi Que stage icon",
                    SoundwellUiTheme.DialoguePortraitPosition, SoundwellUiTheme.DialoguePortraitSize,
                    ResolveStageSprite());
                heading = SoundwellUiTheme.CreateLabel(authoredView, 17,
                    SoundwellUiTheme.NameplatePosition,
                    SoundwellUiTheme.NameplateSize - new Vector2(16f, 2f),
                    SoundwellUiTheme.NameplateTextColor);
                heading.alignment = TextAnchor.MiddleLeft;
                dialogue = SoundwellUiTheme.CreateLabel(authoredView, 18,
                    SoundwellUiTheme.DialogueTextPosition, SoundwellUiTheme.DialogueTextSize,
                    SoundwellUiTheme.DefaultPaperColor);
                dialogue.alignment = TextAnchor.UpperLeft;
                dialogue.resizeTextMinSize = OnLocationMinTextSize;
                progressButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M02 Qi Que continue", SoundwellUiTheme.DialogueAdvancePosition,
                    SoundwellUiTheme.DialogueAdvanceSize, 16, out progressLabel,
                    SoundwellUiTheme.CardButtonColor);
                progressButton.onClick.AddListener(Advance);
            }
            else
            {
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 Qi Que stage icon",
                    new Vector2(-346f, 39f), new Vector2(112f, 112f),
                    ResolveStageSprite());
                heading = SoundwellUiTheme.CreateLabel(authoredView, 25,
                    new Vector2(0f, 211f), new Vector2(835f, 50f));
                dialogue = SoundwellUiTheme.CreateLabel(authoredView, 21,
                    new Vector2(72f, 39f), new Vector2(678f, 265f));
                dialogue.alignment = TextAnchor.MiddleLeft;
                progressButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M02 Qi Que continue", new Vector2(0f, -213f),
                    new Vector2(540f, 55f), 18, out progressLabel,
                    SoundwellUiTheme.CardButtonColor);
                progressButton.onClick.AddListener(Advance);
            }

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            // On location the scene is read a page at a time at full size,
            // the nameplate following whoever speaks (SoundwellDialoguePager).
            if (OnLocation)
            {
                pager = SoundwellDialoguePager.AttachScene(dialogue, heading, stageIcon, Refresh, "Qi Que", "祁雀");
                // Each spoken line gets its own page, so the nameplate and
                // portrait turn to Qi Que while she speaks.
                pager.SpeakerPages = true;
                pager.HoldChoices(progressButton);
            }
            Refresh();
            SoundwellUiLocalization.Changed += Refresh;
        }

        internal void RestoreLostWorldBackdrop()
        {
            if (!disposed && OnLocation)
                SoundwellUiTheme.RestoreDarkBackdrop(canvasObject);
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
            SoundwellUiTheme.ApplyViewportAspectScale(authoredView, aspect);
        }

        public void Refresh()
        {
            if (disposed)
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

            bool chinese = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            Font font = SoundwellUiLocalization.PresentationFont(latinFont);
            heading.font = dialogue.font = progressLabel.font = font;
            heading.text = chinese ? "码头货栈 · 祁雀的实话" :
                "DOCK WAREHOUSE · QI QUE'S PROMISE";
            dialogue.text = M02QiQueNightDialogue.Describe(night, chinese);
            switch (night.Stage)
            {
                case M02QiQueNightStage.AtWarehouse:
                    progressLabel.text = night.DebtAlreadyKnown
                        ? (chinese ? "不接，提起船贷" : "Don't take it; ask about the loan")
                        : (chinese ? "走到她身边" : "Go over to her");
                    break;
                case M02QiQueNightStage.ConfrontingDebt:
                    progressLabel.text = chinese ? "听她说完" : "Hear her out";
                    break;
                case M02QiQueNightStage.OfferingCake:
                    progressLabel.text = night.DebtConfronted
                        ? (chinese ? "看她摊开海图" : "Look at her chart")
                        : (chinese ? "接下桂花糕，看海图" : "Take the cake and see the chart");
                    break;
                case M02QiQueNightStage.ReviewingChart:
                    progressLabel.text = chinese ? "道声晚安，去海边见陆钧" : "Say goodnight; go see Lu Jun";
                    break;
                default:
                    progressLabel.text = string.Empty;
                    break;
            }
            progressButton.gameObject.SetActive(!delivered &&
                night.Stage != M02QiQueNightStage.Finished);
            if (!delivered)
                SoundwellInputAdapter.KeepDialogFocus(canvasObject.transform,
                    progressButton);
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
            SoundwellUiLocalization.Changed -= Refresh;
            if (progressButton != null)
                progressButton.onClick.RemoveAllListeners();
            SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || authoredView == null || heading == null ||
                dialogue == null || progressButton == null || progressLabel == null;
        }
    }
}
