using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Playable M01 dock meeting after West Lane. The player replies to Qi
    /// Que, accepts a cake, and freely compares three passage leads. This
    /// view does not award a vessel, register a pension or set voyage_path.
    /// </summary>
    public sealed class M01DockBriefingView : IDisposable
    {
        private readonly M01DockBriefing briefing;
        private readonly GameObject canvasObject;
        private readonly RectTransform authoredView;
        private readonly Font latinFont;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        // On location only: the dark frame behind the portrait, shown only
        // while the portrait itself has a sprite.
        private readonly Image portraitFrame;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Button[] choices = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly Button advanceButton;
        private readonly Text advanceLabel;
        private readonly Image choicePanel;
        private Action onFinished;
        private bool delivered;
        private bool disposed;

        public M01DockStage Stage => briefing.Stage;
        public M01VoyageLead? InspectedLead => briefing.InspectedLead;
        public Text Dialogue => dialogue;
        public Image StageIcon => stageIcon;
        public Button AdvanceButton => advanceButton;
        public bool IsDisposed => disposed || CanvasDestroyed();
        /// <summary>True when the scene plays over the live town instead of a paper card.</summary>
        private SoundwellDialoguePager pager;

        /// <summary>On location: reads the scene a page at a time (null on the card).</summary>
        public SoundwellDialoguePager Pager => pager;
        public bool OnLocation { get; }

        // When opening the route chart, prefer the first explorable lead.
        // Leaving is still allowed, but a repeated pad Submit must not
        // accidentally skip the offers without showing their choices.
        public Button PreferredFocusTarget
        {
            get
            {
                if (disposed || delivered || CanvasDestroyed())
                    return null;
                if (briefing.Stage == M01DockStage.AwaitingOpeningReply ||
                    briefing.Stage == M01DockStage.ReviewingRoutes)
                    return choices.Length > 0 && choices[0] != null ? choices[0] : null;
                return briefing.Stage == M01DockStage.OfferingCake && advanceButton != null
                    ? advanceButton : null;
            }
        }

        public M01DockBriefingView(Transform parent, Action onFinished, bool onLocation = false)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (onFinished == null)
                throw new ArgumentNullException(nameof(onFinished));
            this.onFinished = onFinished;
            briefing = new M01DockBriefing();
            briefing.Begin();
            latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            artManifest = RpgPixelArtManifest.LoadDefault();

            OnLocation = onLocation;
            canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                parent, "M01 dock briefing canvas", 122, out authoredView,
                new Color(0.05f, 0.07f, 0.08f, 0.98f));

            Color buttonColor = SoundwellUiTheme.CardButtonColor;
            if (onLocation)
            {
                // The warehouse door stays on screen behind the conversation:
                // a dialogue box along the bottom, replies on the right.
                SoundwellUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
                SoundwellUiTheme.CreateBorderedPanel(authoredView, "M01 dock dialogue box",
                    SoundwellUiTheme.DialogueBoxPosition, SoundwellUiTheme.DialogueBoxSize);
                portraitFrame = SoundwellUiTheme.CreateBorderedPanel(authoredView, "M01 dock portrait frame",
                    SoundwellUiTheme.DialoguePortraitPosition,
                    SoundwellUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    SoundwellUiTheme.DialoguePortraitColor);
                SoundwellUiTheme.CreateBorderedPanel(authoredView, "M01 dock nameplate",
                    SoundwellUiTheme.NameplatePosition, SoundwellUiTheme.NameplateSize);
                choicePanel = SoundwellUiTheme.CreateBorderedPanel(authoredView,
                    "M01 dock choice panel",
                    SoundwellUiTheme.ChoiceColumnPosition(choices.Length),
                    SoundwellUiTheme.ChoiceColumnSize(choices.Length));
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M01 dock briefing stage icon",
                    SoundwellUiTheme.DialoguePortraitPosition, SoundwellUiTheme.DialoguePortraitSize,
                    ResolveStageSprite());
                heading = SoundwellUiTheme.CreateLabel(authoredView, 17,
                    SoundwellUiTheme.NameplatePosition,
                    SoundwellUiTheme.NameplateSize - new Vector2(16f, 2f),
                    SoundwellUiTheme.NameplateTextColor);
                heading.alignment = TextAnchor.MiddleLeft;
                dialogue = SoundwellUiTheme.CreateLabel(authoredView, 17,
                    SoundwellUiTheme.DialogueTextPosition, SoundwellUiTheme.DialogueTextSize,
                    SoundwellUiTheme.DefaultPaperColor);
                dialogue.alignment = TextAnchor.UpperLeft;
                for (int i = 0; i < choices.Length; i++)
                {
                    int chosen = i;
                    choices[i] = SoundwellUiTheme.CreateButton(authoredView,
                        "M01 dock option " + i, SoundwellUiTheme.ChoicePosition(i, choices.Length),
                        SoundwellUiTheme.ChoiceSize, 16, out choiceLabels[i], buttonColor);
                    choices[i].onClick.AddListener(() => Choose(chosen));
                }
                advanceButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M01 dock continue", SoundwellUiTheme.DialogueAdvancePosition,
                    SoundwellUiTheme.DialogueAdvanceSize, 16, out advanceLabel, buttonColor);
            }
            else
            {
                stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M01 dock briefing stage icon",
                    new Vector2(-346f, 76f), new Vector2(112f, 112f),
                    ResolveStageSprite());
                heading = SoundwellUiTheme.CreateLabel(authoredView, 25,
                    new Vector2(0f, 216f), new Vector2(830f, 50f));
                dialogue = SoundwellUiTheme.CreateLabel(authoredView, 20,
                    new Vector2(72f, 76f), new Vector2(686f, 235f));
                dialogue.alignment = TextAnchor.MiddleLeft;
                for (int i = 0; i < choices.Length; i++)
                {
                    int chosen = i;
                    choices[i] = SoundwellUiTheme.CreateButton(authoredView,
                        "M01 dock option " + i, new Vector2(0f, -72f - 59f * i),
                        new Vector2(820f, 48f), 17, out choiceLabels[i], buttonColor);
                    choices[i].onClick.AddListener(() => Choose(chosen));
                }
                advanceButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M01 dock continue", new Vector2(0f, -227f),
                    new Vector2(440f, 45f), 17, out advanceLabel, buttonColor);
            }
            advanceButton.onClick.AddListener(Advance);
            LayoutForViewportAspect((float)Mathf.Max(Screen.width, 1) /
                Mathf.Max(Screen.height, 1));
            // On location the scene is read a page at a time at full size,
            // the nameplate following whoever speaks (SoundwellDialoguePager).
            if (OnLocation)
            {
                pager = SoundwellDialoguePager.AttachScene(dialogue, heading, stageIcon, Refresh, "Qi Que", "祁雀");
                // Each spoken line gets its own page so the nameplate and
                // portrait follow whoever is talking.
                pager.SpeakerPages = true;
                pager.HoldChoices(choices);
                pager.HoldChoices(advanceButton);
            }
            Refresh();
            SoundwellUiLocalization.Changed += Refresh;
        }

        public Button GetChoiceButton(int index)
        {
            if (index < 0 || index >= choices.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            return choices[index];
        }

        internal void RestoreLostWorldBackdrop()
        {
            if (!IsDisposed && OnLocation)
                SoundwellUiTheme.RestoreDarkBackdrop(canvasObject);
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed)
                return;
            // The dock scene can unload before its host disposes the panel.
            // Retire stale locale/focus callbacks instead of scaling dead UI.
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
            M01DockBeat beat = M01DockBriefingDialogue.Describe(briefing, chinese);
            heading.font = dialogue.font = advanceLabel.font = font;
            heading.text = chinese ? "临潮 · 祁雀的货栈" : "HARBOR · QI QUE'S WAREHOUSE";
            // On location the pager starts over whenever the text changes, so
            // after asking about a route the box reads Qi Que's terms on their
            // own instead of paging back through her spreading the chart.
            if (OnLocation && briefing.Stage == M01DockStage.ReviewingRoutes &&
                briefing.InspectedLead.HasValue)
                dialogue.text = M01DockBriefing.TermsFor(briefing.InspectedLead.Value).Describe(chinese);
            else
                dialogue.text = beat.Text;
            bool anyChoice = false;
            for (int i = 0; i < choices.Length; i++)
            {
                bool active = !delivered && i < beat.Choices.Length;
                anyChoice |= active;
                choices[i].gameObject.SetActive(active);
                choiceLabels[i].font = font;
                choiceLabels[i].text = active ? beat.Choices[i] : string.Empty;
            }
            if (choicePanel != null)
            {
                // Choices are separate siblings. Hiding their controls alone
                // used to leave a blank opaque plate over the warehouse.
                pager?.Sync();
                choicePanel.gameObject.SetActive(anyChoice && (pager == null || !pager.HasMorePages));
            }
            advanceLabel.text = briefing.Stage == M01DockStage.OfferingCake
                ? (chinese ? "接过桂花糕" : "Take the osmanthus cake")
                : (chinese ? "道声谢，走出货栈" : "Thank her and step outside");
            advanceButton.gameObject.SetActive(!delivered && beat.CanContinue);
            if (!delivered)
            {
                SoundwellInputAdapter.KeepDialogFocus(canvasObject.transform,
                    PreferredFocusTarget);
            }
        }

        private Sprite ResolveStageSprite()
        {
            if (delivered || briefing.Stage == M01DockStage.Complete)
                return null;
            switch (briefing.Stage)
            {
                case M01DockStage.AwaitingOpeningReply:
                    return RpgStoryArtResolver.ResolveM07CargoCrateSprite(false, artManifest);
                case M01DockStage.OfferingCake:
                    return RpgStoryArtResolver.ResolveM03TidalChartSprite(false, artManifest);
                case M01DockStage.ReviewingRoutes:
                    if (!briefing.InspectedLead.HasValue)
                        return RpgStoryArtResolver.ResolveM03TidalChartSprite(true, artManifest);
                    switch (briefing.InspectedLead.Value)
                    {
                        case M01VoyageLead.HanQiaoOfficialDock:
                            return RpgStoryArtResolver.ResolveM02OfficialSeal(artManifest);
                        case M01VoyageLead.LuJunOldGuard:
                            return RpgStoryArtResolver.ResolveM03StandardSprite(false, 0, artManifest);
                        case M01VoyageLead.QiQueMerchantRoute:
                            return RpgStoryArtResolver.ResolveM04LanternSprite(true, artManifest);
                        default:
                            return RpgStoryArtResolver.ResolveM03TidalChartSprite(true, artManifest);
                    }
                default:
                    return null;
            }
        }

        private void Choose(int index)
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (index < 0 || index >= choices.Length)
                return;
            if (briefing.Stage == M01DockStage.AwaitingOpeningReply)
                briefing.Reply((M01DockReply)index);
            else if (briefing.Stage == M01DockStage.ReviewingRoutes)
                briefing.Inspect((M01VoyageLead)index);
            else
                return;
            Refresh();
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
            if (briefing.Stage == M01DockStage.OfferingCake)
            {
                briefing.ContinueAfterCake();
                Refresh();
                // KeepDialogFocus preserves an active selected control.
                // Continue remains active in ReviewingRoutes, so specifically
                // move keyboard/gamepad focus to the first route when the
                // player's last Submit came from Continue.
                EventSystem system = EventSystem.current;
                if (Application.isPlaying && system != null &&
                    !system.alreadySelecting &&
                    advanceButton != null &&
                    system.currentSelectedGameObject == advanceButton.gameObject &&
                    choices.Length > 0 && choices[0] != null &&
                    choices[0].gameObject.activeInHierarchy)
                    system.SetSelectedGameObject(choices[0].gameObject);
                return;
            }
            if (briefing.Stage != M01DockStage.ReviewingRoutes)
                return;
            // Lock against reentrant UGUI submits before handing off to the
            // scene host. A failed handoff must keep the route briefing
            // retryable rather than hiding the leave button.
            delivered = true;
            Refresh();
            try
            {
                briefing.EndConversation(onFinished);
                onFinished = null;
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
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            onFinished = null;
            SoundwellUiLocalization.Changed -= Refresh;
            foreach (Button button in choices)
                if (button != null)
                    button.onClick.RemoveAllListeners();
            if (advanceButton != null)
                advanceButton.onClick.RemoveAllListeners();
            SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || authoredView == null || heading == null ||
                dialogue == null || advanceButton == null || advanceLabel == null)
                return true;
            for (int i = 0; i < choices.Length; i++)
            {
                if (choices[i] == null || choiceLabels[i] == null)
                    return true;
            }
            return false;
        }
    }
}
