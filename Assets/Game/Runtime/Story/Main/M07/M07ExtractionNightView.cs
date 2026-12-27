using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel driving M07ExtractionNightSession
    /// through route execution (or blocked fallback), Oulin's reverse lock and
    /// Yida's gate, Rus's ledger confrontation, real return-letter collection,
    /// pre-dawn dock roll call with retry-safe Makinom persistence, and the
    /// four advance-only pages of the voyage home (SCENE_SCRIPT_M07 section
    /// 四), shown over a fog-sea card in the free area above the panel.
    ///
    /// With a pier-battle starter and the 强行突围 plan, taking the planned
    /// route first fights M07PierBattle (this panel hidden under it). Only a
    /// won fight commits the unchanged route, then shows the canon branch
    /// sentence; after a loss the player regroups or picks the existing
    /// handover. Without a starter the click commits at once, as before.
    /// </summary>
    public sealed class M07ExtractionNightView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private readonly Text heading;
        private readonly Text body;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image primaryIcon;
        private readonly Image secondaryIcon;
        private readonly Button[] choiceButtons = new Button[4];
        private readonly Text[] choiceLabels = new Text[4];
        private readonly Button advanceButton;
        private readonly Text advanceLabel;
        private readonly Button taoJiVesselButton;
        private readonly Text taoJiVesselLabel;
        private readonly M07ExtractionNightSession session;
        private readonly int defaultBoardedCount;
        private readonly int fallbackBoardedCount;
        private M07YidaChoice selectedYidaChoice;
        private readonly Func<bool> taoJiRescuedInScene;
        private Action<M07LiangChoice, M07YidaChoice> onRollCallConfirmed;
        private Action onReturnVoyageFinished;
        private bool submittingRollCall;
        private bool showingLiangForceConfrontation;
        private bool showingLiangForceResult;
        private bool submittingVoyage;
        private bool disposed;
        private readonly RpgDialoguePager pager;
        private readonly Text nextLabel;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;
        private float layoutAspect = 16f / 9f;
        private Image voyageBackdrop;
        private FogSeaStage voyageSea;
        // Starts the pier battle (null: the plan's route commits on the click).
        private readonly Func<Action<M07PierBattleOutcome>, IDisposable> startPierBattle;
        private IDisposable activePierBattle;
        private object pierBattleToken;
        private bool pierTaken;
        // ORK could not run the fight here: the route commits on the click, as without a starter.
        private bool pierBattleUnavailable;
        // Starts the 货运掩护 crate inspection (null: the plan's route commits on the click).
        // Shares the fight slot and token above: a night has one plan, so at most one fight.
        private readonly Func<Action<M07PierBattleOutcome>, IDisposable> startCargoInspection;
        private bool cargoCleared;
        private bool cargoInspectionUnavailable;

        /// <summary>Gap kept between the sea card, the panel and the canvas edge.</summary>
        public const float VoyageSeaMargin = 12f;
        /// <summary>Screens this narrow or narrower use the tall portrait panel.</summary>
        public const float PortraitAspectLimit = 0.60f;
        /// <summary>Short portrait screens (between 9:18 and 3:5) need a taller bottom panel for 44 px buttons.</summary>
        private const float ShortPortraitAspectFloor = 0.50f;
        private const float PhonePrimaryControlHeight = 136f;
        private static readonly Color VoyageBackdropColor = new Color(0.03f, 0.06f, 0.08f, 1f);

        public M07ExtractionNightSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the night's narration a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button AdvanceButton => advanceButton;
        public Button TaoJiVesselButton => taoJiVesselButton;
        public M07TaoJiVesselAssignment SelectedTaoJiVesselAssignment { get; private set; }
        public Button ExecutePlanButton => choiceButtons[0];
        public Button PivotFallbackButton => choiceButtons[1];
        public Button ArrestRusButton => choiceButtons[0];
        public Button RusFledButton => choiceButtons[1];
        public Button RusLostContractButton => choiceButtons[2];
        public Button RusShelteredButton => choiceButtons[3];
        public Button LiangStayButton => choiceButtons[0];
        public Button LiangPersuadeButton => choiceButtons[1];
        public Button LiangForceButton => choiceButtons[2];
        /// <summary>Back down after Shen Li objects to taking Uncle Liang by force.</summary>
        public Button LiangForceBackDownButton => choiceButtons[0];
        /// <summary>Persist after Shen Li's objection and take Uncle Liang aboard.</summary>
        public Button LiangForcePersistButton => choiceButtons[2];
        public bool IsLiangForceConfrontationVisible => showingLiangForceConfrontation;
        public bool IsLiangForceResultVisible => showingLiangForceResult;
        public Button YidaChoiceButton => choiceButtons[3];
        public bool CanHandYidaToInspector =>
            session.ExecutedRoute == M07ExecutedRoute.OfficialHandover ||
            session.ExecutedRoute == M07ExecutedRoute.FallbackOfficialHandover;
        public M07YidaChoice SelectedYidaChoice => ResolveEffectiveYidaChoice();
        /// <summary>The 强行突围 route is still to be fought for: choice 0 opens the pier battle.</summary>
        public bool OffersPierBattle =>
            startPierBattle != null && !pierTaken && !pierBattleUnavailable &&
            session.Stage == M07ExtractionStage.RouteExecution &&
            session.M06Record.Plan == M06RescuePlan.ForceBreakout;
        /// <summary>The 货运掩护 route is still to be got past the crate inspection: choice 0 opens it.</summary>
        public bool OffersCargoInspection =>
            startCargoInspection != null && !cargoCleared && !cargoInspectionUnavailable &&
            session.Stage == M07ExtractionStage.RouteExecution &&
            session.M06Record.Plan == M06RescuePlan.CargoCover;
        /// <summary>The crate inspection was got past this night.</summary>
        public bool CargoCleared => cargoCleared;
        /// <summary>The pier battle is on screen and this panel is hidden under it.</summary>
        public bool PierBattleActive => activePierBattle != null;
        /// <summary>The pier battle was won this night (the canon branch sentence is shown).</summary>
        public bool PierTaken => pierTaken;
        /// <summary>
        /// The fog-sea card the voyage home is shown on (null before the
        /// voyage). Presentation only; no FogListeningSession drives it.
        /// </summary>
        public FogSeaStage VoyageSea => voyageSea;
        /// <summary>Full-screen backing behind the sea card during the voyage home.</summary>
        public Image VoyageBackdrop => voyageBackdrop;
        public bool IsDisposed
        {
            get
            {
                if (!disposed && CanvasDestroyed())
                    Dispose();
                return disposed;
            }
        }

        public M07ExtractionNightView(
            Transform parent,
            M07ExtractionNightSession session,
            Action<M07LiangChoice, M07YidaChoice> onRollCallConfirmed,
            int defaultBoardedCount = 300,
            int fallbackBoardedCount = 180,
            M07YidaChoice defaultYidaChoice = M07YidaChoice.HandToInspector,
            Func<bool> taoJiRescuedInScene = null,
            Action onReturnVoyageFinished = null,
            Func<Action<M07PierBattleOutcome>, IDisposable> startPierBattle = null,
            Func<Action<M07PierBattleOutcome>, IDisposable> startCargoInspection = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onRollCallConfirmed = onRollCallConfirmed ??
                throw new ArgumentNullException(nameof(onRollCallConfirmed));
            if (defaultBoardedCount <= 0 || defaultBoardedCount > M07ExtractionFacts.MaxFirstBatchBoarded)
                throw new ArgumentOutOfRangeException(nameof(defaultBoardedCount));
            if (fallbackBoardedCount <= 0 || fallbackBoardedCount > M07ExtractionFacts.MaxFirstBatchBoarded)
                throw new ArgumentOutOfRangeException(nameof(fallbackBoardedCount));

            this.defaultBoardedCount = defaultBoardedCount;
            this.fallbackBoardedCount = fallbackBoardedCount;
            if (!Enum.IsDefined(typeof(M07YidaChoice), defaultYidaChoice))
                throw new ArgumentOutOfRangeException(nameof(defaultYidaChoice));
            this.selectedYidaChoice = defaultYidaChoice;
            SelectedTaoJiVesselAssignment = session.DockCapacity.DefaultTaoJiVesselAssignment;
            this.taoJiRescuedInScene = taoJiRescuedInScene;
            this.onReturnVoyageFinished = onReturnVoyageFinished;
            this.startPierBattle = startPierBattle;
            this.startCargoInspection = startCargoInspection;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M07 extraction night canvas", 136).gameObject;

            var holder = new GameObject("M07 extraction bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 264f);
            panel.anchoredPosition = new Vector2(0f, 142f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M07 extraction border",
                new Vector2(904f, 264f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M07 extraction backing",
                new Vector2(900f, 260f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(-40f, 106f), new Vector2(762f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(-40f, 28f), new Vector2(762f, 120f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Keep both sprite slots inside the existing bottom panel in the
            // column reserved beside the heading and body.
            artManifest = RpgPixelArtManifest.LoadDefault();
            var iconSize = new Vector2(64f, 64f);
            primaryIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                panel, "M07 route art", new Vector2(388f, 90f), iconSize, null);
            secondaryIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                panel, "M07 route detail art", new Vector2(388f, 24f), iconSize, null);

            var positions = new[]
            {
                new Vector2(-216f, -54f),
                new Vector2(216f, -54f),
                new Vector2(-216f, -100f),
                new Vector2(216f, -100f)
            };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "M07 extraction choice " + i, positions[i],
                    new Vector2(414f, 36f), 14, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            taoJiVesselButton = RpgUiTheme.CreateButton(
                panel, "M07 Tao Ji vessel assignment", new Vector2(388f, -50f),
                new Vector2(240f, 24f), 12, out taoJiVesselLabel);
            taoJiVesselButton.onClick.AddListener(CycleTaoJiVesselAssignment);

            advanceButton = RpgUiTheme.CreateButton(
                panel, "M07 extraction advance", new Vector2(302f, -100f),
                new Vector2(222f, 36f), 15, out advanceLabel);
            advanceButton.onClick.AddListener(HandleAdvanceClick);

            // The night is read a page at a time at the body's own size
            // (no best-fit shrinking); choices wait for the last page. While
            // one of the cast speaks, the heading shows their name and the
            // line gets its own page; narration shows the place again.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Shen Li", "沈砾", "Rus", "鲁斯", "Yida", "易达", "Uncle Liang", "梁伯",
                "Tao Ji", "陶霁", "Oulin", "欧林", "Xiaoqi", "小七");
            nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            pager.SpeakerPages = true;
            // Keep the original reading height; put pagination in a separate footer.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);
            pager.HoldChoices(taoJiVesselButton);
            pager.HoldChoices(advanceButton);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            layoutAspect = aspect;
            (activePierBattle as M07PierBattle)?.LayoutForViewportAspect(aspect);
            (activePierBattle as M07CargoInspection)?.LayoutForViewportAspect(aspect);
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= PortraitAspectLimit;
            bool shortPortrait = portrait && aspect > ShortPortraitAspectFloor;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
            {
                LayoutVoyageSea();
                return;
            }
            string passageKey = CurrentPassageKey();
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = shortPortrait ? 1168f : portrait ? 844f : 264f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height * 0.5f + 10f);

            SetRect(heading.rectTransform, portrait ? -80f : -40f,
                shortPortrait ? 532f : portrait ? 372f : 106f,
                portrait ? 682f : 762f, portrait ? 56f : 28f);
            SetType(heading, shortPortrait ? 30 : portrait ? 32 : 19);

            SetRect(body.rectTransform, portrait ? 0f : -40f,
                shortPortrait ? 342f : portrait ? 160f : 28f,
                portrait ? 842f : 762f,
                shortPortrait ? 300f : portrait ? 336f : 120f);
            LayoutReadingType();

            if (primaryIcon != null)
                primaryIcon.rectTransform.anchoredPosition = shortPortrait
                    ? new Vector2(314f, 532f)
                    : portrait ? new Vector2(314f, 372f) : new Vector2(388f, 90f);
            if (secondaryIcon != null)
                secondaryIcon.rectTransform.anchoredPosition = shortPortrait
                    ? new Vector2(388f, 532f)
                    : portrait ? new Vector2(388f, 372f) : new Vector2(388f, 24f);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                float x = portrait ? 0f : (i % 2 == 0 ? -216f : 216f);
                float y = shortPortrait
                    ? (-48f - 148f * i)
                    : portrait ? (-106f - 86f * i) : (i < 2 ? -54f : -100f);
                SetRect((RectTransform)choiceButtons[i].transform, x, y,
                    portrait ? 842f : 414f,
                    shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 36f);
                SetType(choiceLabels[i], portrait ? 28 : 14);
                choiceLabels[i].resizeTextMinSize = shortPortrait ? 24 : 10;
            }

            SetRect((RectTransform)taoJiVesselButton.transform,
                portrait ? 0f : 388f,
                shortPortrait ? 100f : portrait ? -39f : -50f,
                portrait ? 842f : 240f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 56f : 24f);
            SetType(taoJiVesselLabel, shortPortrait ? 26 : portrait ? 24 : 12);
            taoJiVesselLabel.resizeTextMinSize = shortPortrait ? 24 : 10;

            SetRect((RectTransform)advanceButton.transform,
                portrait ? 0f : 302f,
                shortPortrait ? -492f : portrait ? -340f : -100f,
                portrait ? 842f : 222f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 36f);
            LayoutAdvanceType();

            LayoutNextCaption();
            LayoutVoyageSea();
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                Button focusTarget = CurrentFocusTarget();
                if (focusTarget != null)
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(focusTarget));
            }
            else
            {
                pager.Sync();
            }
        }

        /// <summary>
        /// Where the sea card goes for this screen shape: centred in the band
        /// between the panel's top edge and the top of the area every screen
        /// of the same layout shows (the 960x540 reference in landscape, the
        /// shortest portrait canvas in portrait), shrunk in quarter steps
        /// until it fits. It never covers the panel and never depends on how
        /// much extra room a particular monitor adds above.
        /// </summary>
        public static void ComputeVoyageSeaFrame(float aspect, float panelTop,
            out Vector2 bottomAnchoredCenter, out float scale)
        {
            bool portrait = aspect > 0f && aspect <= PortraitAspectLimit;
            float visibleHeight = portrait
                ? RpgUiTheme.ReferenceWidth / PortraitAspectLimit
                : RpgUiTheme.ReferenceHeight;
            float bottom = panelTop + VoyageSeaMargin;
            float available = Mathf.Max(0f, visibleHeight - VoyageSeaMargin - bottom);
            float fit = Mathf.Min(1f, Mathf.Min(
                available / FogSeaStage.Size.y,
                (RpgUiTheme.ReferenceWidth - 2f * VoyageSeaMargin) / FogSeaStage.Size.x));
            scale = Mathf.Max(0.25f, Mathf.Floor(fit * 4f) / 4f);
            bottomAnchoredCenter = new Vector2(0f, Mathf.Round(bottom + available * 0.5f));
        }

        /// <summary>Top edge of the bottom panel above the canvas bottom.</summary>
        public float PanelTop =>
            panel.anchoredPosition.y + panel.sizeDelta.y * 0.5f * panel.localScale.y;

        private void LayoutVoyageSea()
        {
            if (voyageSea == null || voyageSea.Root == null || panel == null)
                return;
            ComputeVoyageSeaFrame(layoutAspect, PanelTop, out Vector2 center, out float scale);
            RectTransform root = voyageSea.Root;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.localScale = new Vector3(scale, scale, 1f);
            root.anchoredPosition = center;
        }

        // The voyage home is shown, not only read: a dark full-screen backing
        // (the camp is behind the boat now) and the boat running east on the
        // fog-sea card. Built once, the first time the voyage is shown.
        private void EnsureVoyageBackdrop()
        {
            if (voyageBackdrop != null && voyageSea != null)
                return;
            if (voyageBackdrop == null)
            {
                voyageBackdrop = RpgUiTheme.CreatePanel(canvasObject.transform,
                    "M07 return voyage backdrop", Vector2.zero, VoyageBackdropColor);
                RectTransform rect = voyageBackdrop.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.sizeDelta = Vector2.zero;
                rect.anchoredPosition = Vector2.zero;
                rect.SetAsFirstSibling();
            }
            if (voyageSea == null)
                voyageSea = new FogSeaStage(voyageBackdrop.rectTransform, artManifest);
            LayoutVoyageSea();
        }

        /// <summary>
        /// How thick the fog is drawn on each page of the voyage home: clear
        /// while casting off and at the rudder, a light afternoon fog, clear
        /// again over the roster.
        /// </summary>
        public static float VoyageFogDensity(M07ReturnVoyagePage page) =>
            page == M07ReturnVoyagePage.Fog ? 0.5f : 0f;

        private void ShowVoyageSea(M07ReturnVoyagePage page)
        {
            EnsureVoyageBackdrop();
            if (voyageBackdrop != null && !voyageBackdrop.gameObject.activeSelf)
                voyageBackdrop.gameObject.SetActive(true);
            voyageSea?.ShowAmbient(VoyageFogDensity(page));
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetType(Text label, int size)
        {
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        private void LayoutAdvanceType()
        {
            bool liangResult = portraitLayout && showingLiangForceResult &&
                session.Stage == M07ExtractionStage.DockRollCall;
            // The one continuation on the consequence screen should be
            // easy to spot at 320px, without moving its existing hit target.
            SetType(advanceLabel, !portraitLayout ? 15 : liangResult ? 36 : 28);
            advanceLabel.resizeTextMinSize = shortPortraitLayout ? 24 : 10;
            var control = (RectTransform)advanceButton.transform;
            // On a 320px-wide phone the legacy 72-unit button is only 24px
            // tall. Expand this advance in the empty bottom of the voyage card.
            bool portraitVoyage = portraitLayout &&
                session.Stage == M07ExtractionStage.ReturnVoyage;
            control.sizeDelta = new Vector2(control.sizeDelta.x,
                shortPortraitLayout ? PhonePrimaryControlHeight
                    : portraitVoyage ? 132f : portraitLayout ? 72f : 36f);
        }

        private void LayoutReadingType()
        {
            bool portraitVoyage = portraitLayout &&
                session.Stage == M07ExtractionStage.ReturnVoyage;
            SetType(body, !portraitLayout ? 15 : portraitVoyage ? 36 : 29);
            if (!portraitVoyage)
                return;

            // Keep the title and sea view where they are. Use more of the
            // empty lower card for 12-pixel phone text and keep the pager's
            // 32-unit footer separate from the hidden story advance button.
            RectTransform rect = body.rectTransform;
            float top = rect.anchoredPosition.y +
                rect.sizeDelta.y * (1f - rect.pivot.y);
            rect.sizeDelta = new Vector2(864f, 480f);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x,
                top - rect.sizeDelta.y * (1f - rect.pivot.y));
        }

        private void LayoutNextCaption()
        {
            bool portrait = portraitLayout;
            bool voyageCaption = portrait && session.Stage == M07ExtractionStage.ReturnVoyage;
            var target = (RectTransform)pager.NextButton.transform;
            if (shortPortraitLayout)
            {
                target.pivot = new Vector2(1f, 1f);
                target.sizeDelta = new Vector2(200f, PhonePrimaryControlHeight);
                SetType(nextLabel, 28);
                nextLabel.resizeTextForBestFit = false;
                nextLabel.rectTransform.offsetMin = new Vector2(10f, 0f);
                nextLabel.rectTransform.offsetMax = new Vector2(-10f, 0f);
                return;
            }
            // Keep the extraction pager footer readable without changing the
            // return-voyage caption or the legacy landscape control.
            target.pivot = portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
            target.sizeDelta = portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
            SetType(nextLabel, voyageCaption ? 27 : portrait ? 30 : 14);
            if (!voyageCaption)
                nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = voyageCaption ? new Vector2(10f, 0f)
                : portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = voyageCaption ? new Vector2(-10f, 0f)
                : portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
        }

        private string CurrentPassageKey() =>
            $"{session.Stage}:{session.ExecutedRoute}:{session.OldZhangFarewellSpoken}:{session.HasReturnLetters}:{showingLiangForceConfrontation}:{showingLiangForceResult}:{submittingRollCall}:{session.VoyagePage}:{submittingVoyage}:{pierTaken}:{cargoCleared}";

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

        private Button CurrentFocusTarget()
        {
            switch (session.Stage)
            {
                case M07ExtractionStage.RouteExecution:
                case M07ExtractionStage.RusLedgerConfrontation:
                    return choiceButtons[0];
                case M07ExtractionStage.OulinLockAndYidaGate:
                case M07ExtractionStage.ReturnLettersCheck:
                    return advanceButton;
                case M07ExtractionStage.DockRollCall:
                    if (showingLiangForceResult)
                        return submittingRollCall ? null : advanceButton;
                    return submittingRollCall ? null : choiceButtons[0];
                case M07ExtractionStage.ReturnVoyage:
                    return submittingVoyage ? null : advanceButton;
                default:
                    return null;
            }
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;

            LayoutReadingType();
            LayoutAdvanceType();
            LayoutNextCaption();
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = advanceLabel.font = taoJiVesselLabel.font = font;
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }
            taoJiVesselButton.gameObject.SetActive(false);
            taoJiVesselButton.interactable = false;
            advanceButton.gameObject.SetActive(false);
            advanceButton.interactable = false;

            UpdateStageArt();

            switch (session.Stage)
            {
                case M07ExtractionStage.RouteExecution:
                    heading.text = zh ? "赤盐营救之夜" : "RED SALT EXTRACTION NIGHT";
                    body.text = FormatNightOpening(zh) + "\n" + (zh
                        ? $"沈砾：“首批按 {defaultBoardedCount} 人筹备。路要是走不通，就转伊蕾的分批移交——花掉的不往回算，首批缩为 {fallbackBoardedCount} 人。人照样接。”"
                        : $"Shen Li: \"We prepare for {defaultBoardedCount} in the first group. If the way is shut, we switch to Yi Lei's handover; what's spent stays spent, and we continue with {fallbackBoardedCount} in the first group.\"");
                    if (OffersPierBattle)
                    {
                        // The battle comes after the cover check, so Shen Li
                        // already stays with the miners in cover.
                        body.text += "\n" + RpgUiLocalization.Get("m07.pier_battle.shen_li");
                        ShowChoice(0, RpgUiLocalization.Get("m07.pier_battle.choice.take_pier"));
                    }
                    else if (OffersCargoInspection)
                    {
                        body.text += "\n" + RpgUiLocalization.Get("m07.cargo_inspection.setup");
                        ShowChoice(0, RpgUiLocalization.Get("m07.cargo_inspection.choice.load"));
                    }
                    else
                    {
                        ShowChoice(0, zh ? "照计划走，动手。" : "We go as planned. Now.");
                    }
                    ShowChoice(1, zh ? "路堵死了，转伊蕾的移交" : "Blocked. Go with Yi Lei's handover");
                    break;

                case M07ExtractionStage.OulinLockAndYidaGate:
                    heading.text = zh ? "泵房与矿道" : "PUMP ROOM AND TUNNEL";
                    string fallbackLine = session.ExecutedRoute == M07ExecutedRoute.FallbackOfficialHandover
                        ? (zh
                            ? "选好的路在现场走不通。你认下已经付出的损耗，伊蕾连夜重新核验，转成分批的监察移交。营救慢下来，但还在继续。\n"
                            : "The way you chose will not open on the night. You accept what it has already cost; Yi Lei re-verifies through the night and turns it into a batch handover. The rescue slows, but it goes on.\n")
                        : string.Empty;
                    // A won pier battle: the canon branch sentence, which
                    // already says the relief crew keep the main pump running.
                    string pierLine = pierTaken
                        ? RpgUiLocalization.Get("m07.pier_battle.after_victory") + "\n"
                        : string.Empty;
                    if (cargoCleared)
                        pierLine = RpgUiLocalization.Get("m07.cargo_inspection.after_clear") + "\n";
                    string pumpLine = pierTaken || cargoCleared ? string.Empty : session.OldZhangFarewellSpoken
                        ? (zh
                            ? "下层的铁板一块块掀开，五百人踩着铁梯往上走，没有人跑，也没有人说话。小七在梯子口一个一个地数，数错了，又从头数。\n接手的人把修泵的步骤又背了一遍。手摇备用泵接通了，两人一组摇着，排水口传来哗哗的水声。\n沈砾走到主泵跟前，在机壳上拍了拍，像拍一头老牲口的脖子。\n沈砾：“对不住了，老张。”\n她没有解释。她拉下总闸，轰鸣一点一点低下去，泵房里静得能听见水滴。她盯着排水口，一直等到备用排水转起来，才转过身。\n沈砾：“三个小时。走。”\n接手的人把一本账推到你面前：往后的检修和轮班都要钱。你在那一页上按了手印。\n"
                            : "The plates over the lower level come up one by one, and five hundred people climb the iron ladders. Nobody runs; nobody speaks. Xiaoqi counts them at the ladder head, loses count, and starts again.\nThe man taking over recites the pump steps once more. The hand pumps are coupled; two to a handle, they crank, and water rushes from the outlet.\nShen Li goes up to the main pump and pats its casing like the neck of an old mule.\nShen Li: \"Sorry, Old Zhang.\"\nShe does not explain. She pulls the main breaker. The roar sinks bit by bit until you can hear water dripping. She watches the outlet until the backup drainage is running, and only then turns around.\nShen Li: \"Three hours. Go.\"\nThe man taking over pushes a ledger at you: repairs and extra shifts cost money from now on. You press your thumbprint on the page.\n")
                        : (zh
                            ? "主泵由留守工匠维持运转，轰鸣一刻没停，总闸没有人碰。\n"
                            : "The main pump stays running under the relief crew. Its roar never stops; nobody touches the breaker.\n");
                    string unscoutedLine = session.PlanUnscouted
                        ? RpgUiLocalization.Get(UnscoutedLineKey(session.M06Record.Plan)) + "\n"
                        : string.Empty;
                    body.text = fallbackLine + unscoutedLine + pierLine + pumpLine + (zh
                        ? "欧林带人一路开锁。每到一道门前，他先把耳朵贴上去听一会儿，然后才伸手。\n轮到最外层那把暗锁，他站住了。他没有说话，手指在锁眼边上摸了一下，用的是反着的手法。锁开了，声音很轻。\n他在通道边的水桶里把手洗了很久。洗完了，又洗了一遍。\n通道尽头，一道本该上锁的闸被人从里面拨开了。管事易达站在暗处，手里没有提灯。他没有看你。"
                        : "Oulin leads the way, opening lock after lock. At every door he lays his ear to it for a moment before he reaches out.\nAt the outermost hidden lock he stops. He says nothing, runs a finger along the keyhole, and works it backwards. It opens with a very small sound.\nAt the bucket by the passage he washes his hands for a long time. When he is done, he washes them again.\nAt the end of the tunnel a gate that should be locked has been unlatched from the inside. Steward Yida stands in the dark without a lamp. He does not look at you.");
                    ShowAdvance(zh ? "去账房找鲁斯" : "Find Rus in the ledger office");
                    break;

                case M07ExtractionStage.RusLedgerConfrontation:
                    heading.text = zh ? "矿务账房" : "THE LEDGER OFFICE";
                    body.text = zh
                        ? "你把鲁斯逼进了账房。他没有去拔武器，坐在桌子后面，先给你倒了一杯热茶。\n鲁斯：“路上晕不晕船？”\n你没有接那杯茶。他把账本翻开，转过来推到你面前。口粮单价一行一行，后面一栏写着“损耗”，每个死去的矿工占一行。你在里面看见了老张。\n鲁斯：“你们要把人带走，明年谁给留下的人付粮？”\n你答不上来。他也没有等你答，把账本推向炭盆，火苗一下子窜了起来。\n这一本烧了也不算什么。矿工有自己记的账，船上有船单，伊蕾手里有监察副本。可撤离的窗口在一点一点缩短，你只来得及做一件事。"
                        : "You have Rus cornered in the ledger office. He does not reach for a weapon. He sits behind his desk and pours you a cup of hot tea first.\nRus: \"Did the crossing turn your stomach?\"\nYou leave the tea where it is. He opens the ledger, turns it around and slides it across. Ration prices, line after line; then a column headed \"losses\", one line for every miner who died. Old Zhang is in it.\nRus: \"You take these people away. Who pays grain for the ones left behind next year?\"\nYou have no answer. He does not wait for one. He pushes the ledger toward the brazier and the flames leap up.\nOne burned book changes little. The miners kept their own accounts, the boats have manifests, Yi Lei holds the inspection copy. But the window is closing, and you have time for one thing.";
                    ShowChoice(0, zh ? "扣下鲁斯，从火里抢出账本" : "Seize Rus, pull the ledger out");
                    ShowChoice(1, RpgChoiceConsequences.Label(
                        zh ? "放走鲁斯，先护船" : "Let Rus go; guard the boats",
                        zh ? "账本烧掉一半" : "ledger burns", zh));
                    ShowChoice(2, zh ? "抢出账本，让他丢掉矿务合同" : "Save the ledger; he loses the contract");
                    ShowChoice(3, zh ? "抢出账本，任他躲进庇护所" : "Save the ledger; he runs for shelter");
                    break;

                case M07ExtractionStage.ReturnLettersCheck:
                    heading.text = zh ? "出营的通道" : "THE WAY OUT";
                    body.text = session.HasReturnLetters
                        ? (zh
                            ? "你往外走的时候，送信时那几个矿工找到了你，把回信塞进你手里。\n有一封写了一整页。有一个人什么也没写，只托你带一句话。\n那个说要想想怎么回的人没有来。他的那封信，还在你口袋里。"
                            : "On your way out, the miners you brought letters to find you and press their replies into your hands.\nOne wrote a full page. One wrote nothing and only asks you to carry a few words.\nThe man who wanted to think about his answer does not come. His letter is still in your pocket.")
                        : (zh
                            ? "你往外走。通道里只有脚步声，和远处的水声。这一趟你没有替谁带信进来，也就没有人等着把回信塞给你。"
                            : "You walk out. Only footsteps in the tunnel, and water somewhere far off. You carried no letters in this time, so no one is waiting to press a reply into your hands.");
                    ShowAdvance(zh ? "去码头，天快亮了" : "To the pier before dawn");
                    break;

                case M07ExtractionStage.DockRollCall:
                {
                    if (showingLiangForceConfrontation)
                    {
                        heading.text = zh ? "赤盐码头 · 梁伯" : "RED SALT PIER · UNCLE LIANG";
                        body.text = zh
                            ? "你刚让人去拉梁伯，沈砾一步跨过来，站到梁伯那边拦住你。\n沈砾：“他答了‘在’，走不走由他自己定。”"
                            : "You signal the crew to take Uncle Liang. Shen Li steps across and blocks your way beside him.\nShen Li: \"He answered 'Here.' Whether he goes is his decision.\"";
                        ShowChoice(0, zh ? "退一步，让梁伯留下" : "Back down. Let Uncle Liang stay.", !submittingRollCall);
                        ShowChoice(2, zh ? "坚持强带" : "Persist. Take him aboard.", !submittingRollCall);
                        break;
                    }

                    if (showingLiangForceResult)
                    {
                        heading.text = zh ? "赤盐码头 · 梁伯" : "RED SALT PIER · UNCLE LIANG";
                        body.text = zh
                            ? "你没有退让。船工把梁伯架上了船。沈砾在他的名字旁写下“本人不愿，被强带”。她不会原谅这一次，梁伯上船以后也不再同你说话。"
                            : "You do not back down. The crew haul Uncle Liang aboard. Shen Li writes \"Unwilling, taken aboard by force\" beside his name. She will not forgive this; Uncle Liang says nothing to you for the rest of the voyage.";
                        ShowAdvance(zh ? "继续点名" : "Continue roll call");
                        advanceButton.interactable = !submittingRollCall;
                        break;
                    }

                    bool taoJiPresent = taoJiRescuedInScene != null && taoJiRescuedInScene();
                    if (disposed || IsDestroyedExternally()) return;
                    heading.text = zh ? "黎明前 · 赤盐码头" : "BEFORE DAWN · RED SALT PIER";
                    string taoJiRollCall = taoJiPresent
                        ? (zh
                            ? "\n沈砾：“陶霁。”\n陶霁：“在。”"
                            : "\nShen Li: \"Tao Ji.\"\nTao Ji: \"Here.\"")
                        : string.Empty;
                    body.text = (zh
                            ? "黎明前，天边刚有一点灰。沈砾站在跳板前，手里拿着"
                            : "Before dawn, the sky barely gray. Shen Li stands at the gangway with ") +
                        session.FormatRollCallRosterSource(zh) +
                        (zh
                            ? "，一个一个念名字。\n沈砾：“欧林。”\n欧林：“在。别搜身。”\n他把开锁包往肩上一搭，从沈砾身边走过去，踏上跳板，没有回头。\n沈砾：“七十二。”\n小七愣了一下，然后挺直身子，用比谁都大的声音答了一声“在！”码头上有人笑了，他红着脸跑上了跳板。"
                            : ", reading out the names one by one.\nShen Li: \"Oulin.\"\nOulin: \"Here. Don't search me.\"\nHe slings his lockpick bag over his shoulder, walks past Shen Li, and steps onto the gangway without looking back.\nShen Li: \"Seventy-two.\"\nXiaoqi freezes, then straightens and answers louder than anyone: \"Here!\" Someone on the pier laughs, and he runs up the gangway red to the ears.") +
                        taoJiRollCall +
                        (zh
                            ? "\n易达站在码头边上，没有人念他的名字。他自己走了过来。\n易达：“我也在名册里。刚才那道闸是我开的。”\n沈砾：“梁伯。”\n梁伯：“在。——我不走。我在营里娶了瑟兰寡妇，有两个孙辈，这儿有人给我留饭。”\n他身后站着一个瑟兰女人，手里牵着两个孩子。"
                            : "\nYida stands at the edge of the pier. No one has called his name. He walks over anyway.\nYida: \"I'm on that roster too. That gate back there, I opened it.\"\nShen Li: \"Uncle Liang.\"\nUncle Liang: \"Here. —I'm not going. I married a Seran widow in the camp, I have two grandchildren, and somebody here keeps a meal for me.\"\nBehind him stands a Seran woman holding two children by the hand.");
                    M07YidaChoice effectiveYidaChoice = ResolveEffectiveYidaChoice();
                    bool canBoardLiang = session.CanBoardLiang(effectiveYidaChoice);
                    ShowChoice(0, zh ? "好，留在岛上保重。" : "All right. Stay well here.", !submittingRollCall);
                    ShowChoice(1, zh ? "船上还有空位，跟我们走一趟？" : "There's a berth. Come with us a while?",
                        !submittingRollCall && canBoardLiang);
                    ShowChoice(2, RpgChoiceConsequences.Label(
                        zh ? "强行带他上船" : "Force him aboard",
                        zh ? "沈砾会拦" : "Shen Li objects", zh),
                        !submittingRollCall && canBoardLiang);
                    ShowChoice(3, FormatYidaChoiceLabel(zh, effectiveYidaChoice),
                        !submittingRollCall && GetAvailableYidaChoices().Count > 1);
                    if (taoJiPresent)
                    {
                        taoJiVesselButton.gameObject.SetActive(true);
                        taoJiVesselButton.interactable = !submittingRollCall &&
                            session.DockCapacity.HasMultipleTaoJiVesselAssignments;
                        taoJiVesselLabel.text = FormatTaoJiVesselAssignmentLabel(
                            zh, SelectedTaoJiVesselAssignment);
                    }
                    break;
                }
                case M07ExtractionStage.ReturnVoyage:
                case M07ExtractionStage.Completed:
                {
                    // A finished voyage left on screen keeps the closed roster.
                    M07ReturnVoyagePage page = session.Stage == M07ExtractionStage.Completed
                        ? M07ReturnVoyagePage.Roster : session.VoyagePage;
                    ShowVoyageSea(page);
                    heading.text = FormatReturnVoyageHeading(page, zh);
                    body.text = FormatReturnVoyagePage(page, zh);
                    if (session.Stage == M07ExtractionStage.ReturnVoyage)
                    {
                        ShowAdvance(FormatReturnVoyageAdvance(page, zh));
                        advanceButton.interactable = !submittingVoyage;
                    }
                    break;
                }
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            // The pier battle owns focus while this panel is hidden under it.
            Button focusTarget = activePierBattle == null ? CurrentFocusTarget() : null;
            if (focusTarget != null)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(focusTarget));
        }

        // Read on before choosing: while the body has another page, the
        // pager's next control keeps keyboard/pad focus.
        private Button ReadingFocus(Button choice)
        {
            if (pager == null)
                return choice;
            return pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy ? pager.NextButton : choice;
        }

        // How the chosen plan looks as the night begins.
        private string FormatNightOpening(bool zh)
        {
            switch (session.M06Record.Plan)
            {
                case M06RescuePlan.MinerShutdown:
                    return zh
                        ? "夜。接手的人攥着沈砾画的修泵图站在主泵旁边，修理班提着灯，守在每一道梯子口。"
                        : "Night. The man taking over stands by the main pump with Shen Li's drawing; the repair crew wait with lamps at every ladder.";
                case M06RescuePlan.OfficialHandover:
                    return zh
                        ? "夜。伊蕾的核验副本压在通行名单上，第一批人在检查口外排起了队。"
                        : "Night. Yi Lei's copy lies on the pass list; the first group lines up at the checkpoint.";
                case M06RescuePlan.CargoCover:
                    return zh
                        ? "夜。盐箱一只只撬开，承运人的浅艇在礁里等着夜间货单。"
                        : "Night. Salt crates are pried open; the carrier's boats wait inside the reef.";
                case M06RescuePlan.ForceBreakout:
                    return zh
                        ? "夜。自愿的护卫在栈桥下系紧护臂，不打仗的矿工已经躲进了掩体。"
                        : "Night. Volunteers strap on arm guards under the pier; the miners who won't fight take cover.";
                default:
                    return zh ? "夜。" : "Night.";
            }
        }

        private void UpdateStageArt()
        {
            Sprite primary = null;
            Sprite secondary = null;
            if (artManifest != null)
            {
                switch (session.Stage)
                {
                    case M07ExtractionStage.RouteExecution:
                        primary = session.M06Record.Plan switch
                        {
                            M06RescuePlan.MinerShutdown => artManifest.M07BackupHandPumpIdle,
                            M06RescuePlan.OfficialHandover => artManifest.M07InspectionPendingPass,
                            M06RescuePlan.CargoCover => artManifest.M07CargoCoverCrateClosed,
                            M06RescuePlan.ForceBreakout => artManifest.M07InspectionBarrierClosed,
                            _ => null
                        };
                        secondary = artManifest.M07OulinHiddenLockClosed;
                        break;
                    case M07ExtractionStage.OulinLockAndYidaGate:
                        primary = artManifest.M07SluiceReleasedOpen;
                        secondary = session.OldZhangFarewellSpoken
                            ? artManifest.M07BackupHandPumpWorking : artManifest.M07OulinHiddenLockOpen;
                        break;
                    case M07ExtractionStage.DockRollCall:
                        primary = artManifest.M07BoardingGangwayLowered;
                        secondary = artManifest.M07BerthTagAvailable;
                        break;
                    case M07ExtractionStage.ReturnVoyage:
                    case M07ExtractionStage.Completed:
                    {
                        M07ReturnVoyagePage voyagePage = session.Stage == M07ExtractionStage.Completed
                            ? M07ReturnVoyagePage.Roster : session.VoyagePage;
                        // The gangway comes up as the boat casts off; the
                        // roster closes on the boarded berth tags.
                        if (voyagePage == M07ReturnVoyagePage.CastOff)
                        {
                            primary = artManifest.M07BoardingGangwayRaised;
                            secondary = artManifest.M07BerthTagBoarded;
                        }
                        else if (voyagePage == M07ReturnVoyagePage.Roster)
                        {
                            secondary = artManifest.M07BerthTagBoarded;
                        }
                        break;
                    }
                }
            }
            if (primaryIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(primaryIcon, primary);
            if (secondaryIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(secondaryIcon, secondary);
        }

        private List<M07YidaChoice> GetAvailableYidaChoices()
        {
            var options = new List<M07YidaChoice>();
            if (session.CanTakeYidaAlong)
                options.Add(M07YidaChoice.TakeAlong);
            if (CanHandYidaToInspector)
                options.Add(M07YidaChoice.HandToInspector);
            options.Add(M07YidaChoice.LeaveBehind);
            return options;
        }

        private M07YidaChoice ResolveEffectiveYidaChoice()
        {
            List<M07YidaChoice> options = GetAvailableYidaChoices();
            return options.Contains(selectedYidaChoice) ? selectedYidaChoice : options[0];
        }

        private void CycleYidaChoice()
        {
            List<M07YidaChoice> options = GetAvailableYidaChoices();
            if (options.Count <= 1)
                return;
            int current = options.IndexOf(ResolveEffectiveYidaChoice());
            selectedYidaChoice = options[(current + 1) % options.Count];
        }

        private List<M07TaoJiVesselAssignment> GetAvailableTaoJiVesselAssignments()
        {
            var options = new List<M07TaoJiVesselAssignment>();
            M07AggregateDockCapacity capacity = session.DockCapacity;
            if (!capacity.IsKnown)
            {
                options.Add(M07TaoJiVesselAssignment.PlayerVessel);
                return options;
            }
            if (capacity.CanAssignTaoJiToPlayerVessel)
                options.Add(M07TaoJiVesselAssignment.PlayerVessel);
            if (capacity.CanAssignTaoJiToReceiverVessel)
                options.Add(M07TaoJiVesselAssignment.ReceiverVessel);
            if (capacity.HasWaitingTaoJiOption)
                options.Add(M07TaoJiVesselAssignment.WaitingNextRun);
            if (options.Count == 0)
                options.Add(M07TaoJiVesselAssignment.NotBoarded);
            return options;
        }

        private void CycleTaoJiVesselAssignment()
        {
            if (disposed || IsDestroyedExternally() ||
                session.Stage != M07ExtractionStage.DockRollCall || submittingRollCall)
                return;
            List<M07TaoJiVesselAssignment> options = GetAvailableTaoJiVesselAssignments();
            if (options.Count <= 1)
                return;
            int current = options.IndexOf(SelectedTaoJiVesselAssignment);
            SelectedTaoJiVesselAssignment = options[(current + 1 + options.Count) % options.Count];
            taoJiVesselLabel.text = FormatTaoJiVesselAssignmentLabel(
                RpgUiLocalization.Language == RpgUiLocalization.Chinese,
                SelectedTaoJiVesselAssignment);
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(taoJiVesselButton));
        }

        private static string FormatTaoJiVesselAssignmentLabel(
            bool zh, M07TaoJiVesselAssignment assignment)
        {
            switch (assignment)
            {
                case M07TaoJiVesselAssignment.PlayerVessel:
                    return zh ? "陶霁：本船（点击切换）" : "Tao Ji: Player vessel (switch)";
                case M07TaoJiVesselAssignment.ReceiverVessel:
                    return zh ? "陶霁：外港接应船（点击切换）" : "Tao Ji: Receiver vessel (switch)";
                case M07TaoJiVesselAssignment.WaitingNextRun:
                    return zh ? "陶霁：愿走，候下一班" : "Tao Ji: Willing; waiting for next run";
                default:
                    return zh ? "陶霁：未登船" : "Tao Ji: Not boarded";
            }
        }

        private static string FormatYidaChoiceLabel(bool zh, M07YidaChoice choice)
        {
            switch (choice)
            {
                case M07YidaChoice.TakeAlong:
                    return zh ? "易达：带他上船（点击切换）" : "Yida: Take aboard (switch)";
                case M07YidaChoice.HandToInspector:
                    return zh ? "易达：交镜湾监察方（点击切换）" : "Yida: Hand to inspectors (switch)";
                default:
                    return zh ? "易达：不带他走（点击切换）" : "Yida: Leave behind (switch)";
            }
        }

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
        }

        private static string UnscoutedLineKey(M06RescuePlan plan)
        {
            switch (plan)
            {
                case M06RescuePlan.OfficialHandover: return "m07.extraction.unscouted.official_handover";
                case M06RescuePlan.CargoCover: return "m07.extraction.unscouted.cargo_cover";
                case M06RescuePlan.MinerShutdown: return "m07.extraction.unscouted.miner_shutdown";
                default: return "m07.extraction.unscouted.force_breakout";
            }
        }

        private void ShowAdvance(string text)
        {
            advanceLabel.text = text;
            advanceButton.gameObject.SetActive(true);
            advanceButton.interactable = true;
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally()) return;

            if (index < 0 || index >= choiceButtons.Length ||
                !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            if (activePierBattle != null)
                return;

            if (session.Stage == M07ExtractionStage.RouteExecution && index == 0 && OffersCargoInspection)
            {
                BeginPierBattle(startCargoInspection);
                return;
            }

            if (session.Stage == M07ExtractionStage.RouteExecution && index == 0 && OffersPierBattle)
            {
                BeginPierBattle(startPierBattle);
                return;
            }

            if (session.Stage == M07ExtractionStage.RouteExecution && (index == 0 || index == 1))
            {
                bool blocked = index == 1;
                session.ExecuteRoute(blocked, blocked ? fallbackBoardedCount : defaultBoardedCount);
                Refresh();
                return;
            }

            if (session.Stage == M07ExtractionStage.RusLedgerConfrontation && index >= 0 && index <= 3)
            {
                M07RusFate fate = (M07RusFate)(index + 1);
                M07LedgerState ledger = index == 1
                    ? M07LedgerState.PartiallyBurned
                    : M07LedgerState.Preserved;
                session.ResolveRusConfrontation(fate, ledger);
                Refresh();
                return;
            }

            if (session.Stage == M07ExtractionStage.DockRollCall && !submittingRollCall)
            {
                if (showingLiangForceConfrontation)
                {
                    if (index == 0)
                    {
                        showingLiangForceConfrontation = false;
                        Refresh();
                    }
                    else if (index == 2)
                    {
                        showingLiangForceConfrontation = false;
                        showingLiangForceResult = true;
                        Refresh();
                    }
                    return;
                }

                if (showingLiangForceResult)
                    return;

                if (index == 3)
                {
                    CycleYidaChoice();
                    choiceLabels[3].text = FormatYidaChoiceLabel(
                        RpgUiLocalization.Language == RpgUiLocalization.Chinese, ResolveEffectiveYidaChoice());
                    bool canBoardLiang = session.CanBoardLiang(ResolveEffectiveYidaChoice());
                    choiceButtons[1].interactable = !submittingRollCall && canBoardLiang;
                    choiceButtons[2].interactable = !submittingRollCall && canBoardLiang;
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, choiceButtons[3]);
                    return;
                }

                if (index == 2)
                {
                    showingLiangForceConfrontation = true;
                    Refresh();
                    return;
                }

                if (index == 0 || index == 1)
                    SubmitRollCall((M07LiangChoice)(index + 1));
            }
        }

        private void BeginPierBattle(Func<Action<M07PierBattleOutcome>, IDisposable> start)
        {
            if (start == null || activePierBattle != null)
                return;
            // The fight has its own full-screen panel; this one steps aside.
            canvasObject.SetActive(false);
            var token = new object();
            pierBattleToken = token;
            IDisposable started = null;
            try
            {
                started = start(outcome => HandlePierBattleFinished(token, outcome));
            }
            finally
            {
                if (ReferenceEquals(pierBattleToken, token) && started != null)
                {
                    activePierBattle = started;
                }
                else
                {
                    if (ReferenceEquals(pierBattleToken, token))
                        pierBattleToken = null;
                    if (!disposed && canvasObject != null && started == null)
                        canvasObject.SetActive(true);
                }
            }
        }

        // Won: the unchanged plan route, then the canon branch sentence.
        // Handover (chosen after a loss): the existing blocked fallback.
        // Cancelled (ORK could not run the fight here): the night as it was,
        // with the plan's route committing on the click as without a starter.
        private void HandlePierBattleFinished(object token, M07PierBattleOutcome outcome)
        {
            if (!ReferenceEquals(pierBattleToken, token))
                return;
            pierBattleToken = null;
            activePierBattle = null;
            if (disposed || IsDestroyedExternally())
                return;
            canvasObject.SetActive(true);
            if (session.Stage == M07ExtractionStage.RouteExecution &&
                session.M06Record.Plan == M06RescuePlan.CargoCover)
            {
                // Got past the inspection: the plan's unchanged route. After
                // a loss the player chose the existing handover instead.
                if (outcome == M07PierBattleOutcome.Won)
                {
                    cargoCleared = true;
                    session.ExecuteRoute(false, defaultBoardedCount);
                }
                else if (outcome == M07PierBattleOutcome.Handover)
                {
                    session.ExecuteRoute(true, fallbackBoardedCount);
                }
                else
                {
                    cargoInspectionUnavailable = true;
                }
            }
            else if (session.Stage == M07ExtractionStage.RouteExecution &&
                session.M06Record.Plan == M06RescuePlan.ForceBreakout)
            {
                if (outcome == M07PierBattleOutcome.Won)
                {
                    pierTaken = true;
                    session.ExecuteRoute(false, defaultBoardedCount);
                }
                else if (outcome == M07PierBattleOutcome.Handover)
                {
                    session.ExecuteRoute(true, fallbackBoardedCount);
                }
                else
                {
                    pierBattleUnavailable = true;
                }
            }
            Refresh();
        }

        private void SubmitRollCall(
            M07LiangChoice liangChoice,
            bool restoreForceResultOnFailure = false)
        {
            if (submittingRollCall)
                return;

            if (restoreForceResultOnFailure)
                showingLiangForceResult = false;
            submittingRollCall = true;
            Refresh();
            try
            {
                onRollCallConfirmed?.Invoke(liangChoice, ResolveEffectiveYidaChoice());
                if (session.Stage != M07ExtractionStage.DockRollCall)
                    onRollCallConfirmed = null;
                else if (restoreForceResultOnFailure)
                    showingLiangForceResult = true;
            }
            catch
            {
                if (restoreForceResultOnFailure)
                    showingLiangForceResult = true;
                throw;
            }
            finally
            {
                submittingRollCall = false;
                if (!disposed) Refresh();
            }
        }
        private void HandleAdvanceClick()
        {
            if (disposed || IsDestroyedExternally()) return;

            if (!advanceButton.IsActive() || !advanceButton.IsInteractable())
                return;

            if (session.Stage == M07ExtractionStage.DockRollCall &&
                showingLiangForceResult && !submittingRollCall)
            {
                SubmitRollCall(M07LiangChoice.ForcedToBoard, restoreForceResultOnFailure: true);
            }
            else if (session.Stage == M07ExtractionStage.OulinLockAndYidaGate)
            {
                session.AdvanceTunnelOpening();
                Refresh();
            }
            else if (session.Stage == M07ExtractionStage.ReturnLettersCheck)
            {
                session.AdvanceReturnLettersCheck();
                Refresh();
            }
            else if (session.Stage == M07ExtractionStage.ReturnVoyage && !submittingVoyage)
            {
                if (session.VoyagePage != M07ReturnVoyagePage.Roster)
                {
                    session.AdvanceReturnVoyagePage();
                    Refresh();
                    return;
                }

                // Closing the roster marks the voyage home; the owner saves
                // it and releases the view. A failed or interrupted save
                // keeps the roster open so the same close can be retried.
                submittingVoyage = true;
                Refresh();
                try
                {
                    onReturnVoyageFinished?.Invoke();
                    if (session.Stage == M07ExtractionStage.Completed)
                        onReturnVoyageFinished = null;
                }
                finally
                {
                    submittingVoyage = false;
                    if (!disposed) Refresh();
                }
            }
        }

        private static string FormatReturnVoyageHeading(M07ReturnVoyagePage page, bool zh)
        {
            switch (page)
            {
                case M07ReturnVoyagePage.CastOff:
                    return zh ? "赤盐码头 · 起航" : "RED SALT PIER · CASTING OFF";
                case M07ReturnVoyagePage.RudderTenon:
                    return zh ? "回航 · 舵榫" : "THE VOYAGE HOME · THE RUDDER";
                case M07ReturnVoyagePage.Fog:
                    return zh ? "回航 · 午后的雾" : "THE VOYAGE HOME · AFTERNOON FOG";
                default:
                    return zh ? "回航 · 名册" : "THE VOYAGE HOME · THE ROSTER";
            }
        }

        private static string FormatReturnVoyageAdvance(M07ReturnVoyagePage page, bool zh)
        {
            switch (page)
            {
                case M07ReturnVoyagePage.CastOff:
                    return zh ? "往外海去" : "Out to sea";
                case M07ReturnVoyagePage.RudderTenon:
                    return zh ? "继续航行" : "Sail on";
                case M07ReturnVoyagePage.Fog:
                    return zh ? "翻开名册" : "Open the roster";
                default:
                    return zh ? "合上名册" : "Close the roster";
            }
        }

        // SCENE_SCRIPT_M07 三·幕末 and 四. Script lines are kept verbatim
        // (speech in quotes for the nameplate); branches follow saved facts.
        private string FormatReturnVoyagePage(M07ReturnVoyagePage page, bool zh)
        {
            switch (page)
            {
                case M07ReturnVoyagePage.CastOff:
                {
                    string boarding = session.HasVerifiedNextBoatWaiters
                        ? (zh
                            ? "沈砾最后一个踏上船板。岸上还有人在等：愿意走、这一班却没有铺位的人，站在码头边上，看着船。\n她扶着船舷，朝他们大喊：\n沈砾：“下一班我来接。”\n然后她把那几个名字一个一个写进册子里，写完了，才把册子合上。"
                            : "Shen Li is the last to step aboard. People are still waiting on shore: those who want to go but have no berth on this run, standing at the edge of the pier, watching the boat.\nShe grips the rail and shouts to them:\nShen Li: \"I'll come back for you on the next run.\"\nThen she writes those names into the book, one by one, and only when she has finished does she close it.")
                        : (zh
                            ? "沈砾最后一个踏上船板。她把名册收好。"
                            : "Shen Li is the last to step aboard. She puts the roster away.");
                    string sea = zh
                        ? "\n海上。回航。\n天亮了。船驶过外港的盐滩，盐滩在太阳底下白得刺眼。沈砾靠着船舷，看了很久。\n沈砾：“这里的盐比临潮的苦。”"
                        : "\nAt sea. Homeward.\nDay breaks. The boat passes the salt flats of the outer harbor, blinding white in the sun. Shen Li leans on the rail and looks at them for a long time.\nShen Li: \"The salt here is more bitter than Linchao's.\"";
                    return boarding + sea;
                }
                case M07ReturnVoyagePage.RudderTenon:
                    if (session.TaoJiAboard)
                    {
                        return zh
                            ? "船行到一半，舵手忽然骂了一声，舵变得发飘。还没等船工过去，陶霁已经第一个蹲到了舵边。她看了一眼，伸手一摸，就知道是舵榫松了。她从工具包里摸出东西，一声不吭地修好，拍了拍手上的木屑。\n然后她小声对自己说了一句：\n陶霁：“家里缺个会修东西的人。”\n她又说了一遍。过了一会儿，又说了一遍。三遍，一遍比一遍轻。你站在旁边，全听见了。\n过了一阵，她又去把舵榫检查了一遍，回来的时候正碰上沈砾。\n陶霁：“这舵榫我又紧了一遍。”\n沈砾：“我没看。”\n陶霁：“你看了。”\n沈砾：“……手艺行。”"
                            : "Halfway across, the helmsman suddenly swears; the rudder has gone slack. Before any of the crew can get there, Tao Ji is already crouched beside it. One look, one touch, and she knows the rudder tenon has worked loose. She takes something from her tool bag, fixes it without a word, and brushes the wood shavings off her hands.\nThen she says something quietly, to herself:\nTao Ji: \"Home's short of someone who can fix things.\"\nShe says it again. A while later, once more. Three times, each quieter than the last. You are standing right beside her and hear every one.\nSome time later she goes back to check the tenon again, and on her way back she runs into Shen Li.\nTao Ji: \"I tightened that tenon again.\"\nShen Li: \"I didn't look.\"\nTao Ji: \"You looked.\"\nShen Li: \"...Decent work.\"";
                    }
                    return zh
                        ? "船行到一半，舵手忽然骂了一声，舵变得发飘。一个船工蹲到舵边看了看，是舵榫松了。他拿木槌把榫头敲回去，又塞进一片木楔，舵这才重新吃住了水。"
                        : "Halfway across, the helmsman suddenly swears; the rudder has gone slack. A deckhand crouches beside it and looks: the rudder tenon has worked loose. He knocks it home with a mallet and drives in a wooden wedge, and the rudder bites the water again.";

                case M07ReturnVoyagePage.Fog:
                {
                    string aYuan = session.AYuanAboard
                        ? (zh
                            ? "船尾传来弦声，阿鸢在唱那首歌，又是一个新的版本，这一回的词你一句也没听过。"
                            : " From the stern comes the sound of strings: A Yuan is singing that song again, in yet another new version, and this time not one word of it is familiar.")
                        : string.Empty;
                    return (zh
                        ? "午后起了雾。雾不大，可船上的人还是把声音放低了。\n沈砾：“雾真大，老欧。”\n欧林：“别叫我的名字。”\n沈砾：“我叫的是‘老欧’。”\n欧林：“那也是名字。”\n小七趴在船头，这是他第一次出海。他看了很久，看到雾散了又看。\n小七：“海没有边，天也没有边，那它们是怎么分开的？”\n没有人答得上来。"
                        : "In the afternoon a fog comes up. It is not thick, but everyone aboard lowers their voice anyway.\nShen Li: \"Thick fog, Old Ou.\"\nOulin: \"Don't say my name.\"\nShen Li: \"I said 'Old Ou.'\"\nOulin: \"That's still a name.\"\nXiaoqi lies on his stomach at the bow; it is his first time at sea. He watches for a long time, watches the fog lift, and keeps watching.\nXiaoqi: \"The sea has no edge and the sky has no edge. So how do they come apart?\"\nNo one can answer him.") + aYuan;
                }

                default:
                    return FormatReturnVoyageRoster(zh);
            }
        }

        private string FormatReturnVoyageRoster(bool zh)
        {
            M07LiangChoice liang = session.CompletedRecord.HasValue
                ? session.CompletedRecord.Value.LiangChoice : M07LiangChoice.StayOnIsland;
            bool liangStayed = liang == M07LiangChoice.StayOnIsland;
            bool hasWaiters = session.HasVerifiedNextBoatWaiters;
            var text = new System.Text.StringBuilder();
            if (zh)
            {
                text.Append("你翻开名册。\n已经离岛的人，一个一个注上航次；在海上的，记作在途，等靠了岸再补上去了哪里。还在岛上的人分开记：")
                    .Append(liangStayed ? "梁伯那样自己愿意留下的；" : "自己愿意留下的；");
                if (hasWaiters)
                    text.Append("愿意走、等下一班的；");
                text.Append("身在别的营区、这一回没能碰上的。还有几行，你只写得出最后一次有人见到他们的地方。")
                    .Append("\n这一班 ").Append(session.BoardedFirstBatchCount).Append(" 人离岛，记作在途。");
                if (session.LowerLevelEvacuatedCount > 0)
                    text.Append("撤到上层的五百人另记一页。");
                foreach (M07NamedRescueManifestEntry entry in session.NamedRescueManifest)
                    text.Append('\n').Append(FormatNamedManifestEntry(entry, zh));
                text.Append("\n你把册子合上，抬头看海。下一班船要接谁，这本册子都记着。");
            }
            else
            {
                text.Append("You open the roster.\nThose who have left the island get their voyage noted beside them, one by one; those still at sea are marked in transit, with where they went to be filled in once they land. Those still on the island are kept apart: the ones who chose to stay")
                    .Append(liangStayed ? ", like Uncle Liang" : string.Empty);
                if (hasWaiters)
                    text.Append("; the ones who want to go and are waiting for the next boat");
                text.Append("; the ones in other camps you could not reach this time. And there are a few lines where all you can write is the last place anyone saw them.")
                    .Append("\nThis run takes ").Append(session.BoardedFirstBatchCount)
                    .Append(" people off the island, all marked in transit.");
                if (session.LowerLevelEvacuatedCount > 0)
                    text.Append(" The five hundred moved up to the upper level get a page of their own.");
                foreach (M07NamedRescueManifestEntry entry in session.NamedRescueManifest)
                    text.Append('\n').Append(FormatNamedManifestEntry(entry, zh));
                text.Append("\nYou close the book and look up at the sea. Whoever the next boat must bring, this book remembers.");
            }
            return text.ToString();
        }

        private static string FormatNamedManifestEntry(
            M07NamedRescueManifestEntry entry, bool zh)
        {
            switch (entry.Person)
            {
                case M07ManifestPerson.Liang:
                    if (entry.WasTakenAgainstWill)
                        return zh
                            ? "梁伯名下，沈砾写的那行“本人不愿，被强带”还在；他坐在船尾，一路没同你说话。"
                            : "Beside Uncle Liang's name, the line Shen Li wrote, \"Unwilling, taken aboard by force,\" is still there. He sits at the stern and has not said a word to you all voyage.";
                    return entry.Status == M07ManifestStatus.Aboard
                        ? (zh ? "梁伯那一行写着：本人点头，上了船。"
                              : "Uncle Liang's line reads: Willing, went aboard.")
                        : (zh ? "梁伯那一行写着：本人愿留，岛上有人给他留饭。"
                              : "Uncle Liang's line reads: Staying by choice; someone on the island keeps a meal for him.");
                case M07ManifestPerson.Oulin:
                    return zh ? "欧林：随本船回航，已登船。"
                        : "Oulin: aboard the player's vessel for the return voyage.";
                case M07ManifestPerson.TaoJi:
                    switch (entry.Destination)
                    {
                        case M07ManifestDestination.PlayerVessel:
                            return zh ? "陶霁：随本船回航，已登船。"
                                : "Tao Ji: aboard the player's vessel for the return voyage.";
                        case M07ManifestDestination.ReceiverVessel:
                            return zh ? "陶霁：随外港接应船回航，已登船。"
                                : "Tao Ji: aboard the outer-harbor receiver vessel.";
                        case M07ManifestDestination.NextRun:
                            return zh ? "陶霁：本人愿走，候下一班。"
                                : "Tao Ji: willing to go; waiting for the next run.";
                        default:
                            return zh ? "陶霁：未在跳板前找到，保留最后一次核实的线索。"
                                : "Tao Ji: not found at the gangway; her last verified lead remains on the roster.";
                    }
                case M07ManifestPerson.XiaoqiSeventyTwo:
                    return zh ? "小七（七十二）：随本船回航，已登船。"
                        : "Xiaoqi (No. 72): aboard the player's vessel for the return voyage.";
                case M07ManifestPerson.ShenLi:
                    return zh ? "沈砾：随本船回航。"
                        : "Shen Li: aboard the player's vessel for the return voyage.";
                case M07ManifestPerson.AYuan:
                    return zh ? "阿鸢：随本船回航。"
                        : "A Yuan: aboard the player's vessel.";
                default:
                    throw new ArgumentOutOfRangeException(nameof(entry));
            }
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed())
                return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || pager == null || pager.NextButton == null ||
                nextLabel == null || heading == null || body == null ||
                advanceButton == null || advanceLabel == null ||
                taoJiVesselButton == null || taoJiVesselLabel == null)
                return true;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] == null || choiceLabels[i] == null)
                    return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onRollCallConfirmed = null;
            onReturnVoyageFinished = null;
            showingLiangForceConfrontation = false;
            showingLiangForceResult = false;
            RpgUiLocalization.Changed -= Refresh;
            pierBattleToken = null;
            IDisposable pierBattle = activePierBattle;
            activePierBattle = null;
            pierBattle?.Dispose();
            if (advanceButton != null) advanceButton.onClick.RemoveAllListeners();
            if (taoJiVesselButton != null) taoJiVesselButton.onClick.RemoveAllListeners();
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
