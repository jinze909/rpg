using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for ST-05 ("两扇门的乔迁宴").
    /// Drives staircase bed clearance, flea-market gift testing, courtyard wind
    /// mediation, partner-to-guest talks, mutual living arrangement commit, and
    /// Cheng Wu's own local vs outside-survey decision with ZH/EN localization.
    /// </summary>
    public sealed class ST05TwoDoorsView : IDisposable, IRpgCampaignStopView
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly ST05TwoDoorsSession session;
        private readonly Func<bool> returnHaulageFeePaid;
        private readonly Func<bool> marketGiftsTested;
        private readonly Func<bool> courtyardResolved;
        private readonly Func<bool> partnersHeard;
        private readonly Func<bool> mutualTrialConsent;
        private readonly Func<bool> chengJobTermsReady;
        private Action onHomeCommitRequested;
        private Action onAssignmentCommitRequested;
        private ST05HomeArrangement? pendingArrangement;
        private ST05ChengAssignment? pendingAssignment;
        private bool submitting;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private bool disposed;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        // Presentation only: how the bed came off the stairs, shown next.
        private ST05BedResolution? lastBed;

        public ST05TwoDoorsSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button RemoveDoorFrameButton => choiceButtons[0];
        public Button ConvertToBenchesButton => choiceButtons[1];
        public Button ReturnBedButton => choiceButtons[2];
        public Button TestMarketGiftsButton => choiceButtons[0];
        public Button ResolveCourtyardButton => choiceButtons[0];
        public Button HearBothPartnersButton => choiceButtons[0];
        public Button KeepTwoDoorsButton => choiceButtons[0];
        public Button TrialSharedHomeButton => choiceButtons[1];
        public Button ChengStayLocalButton => choiceButtons[0];
        public Button ChengOutsideSurveyButton => choiceButtons[1];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ST05TwoDoorsView(
            Transform parent,
            ST05TwoDoorsSession session,
            Func<bool> returnHaulageFeePaid,
            Func<bool> marketGiftsTested,
            Func<bool> courtyardResolved,
            Func<bool> partnersHeard,
            Func<bool> mutualTrialConsent,
            Func<bool> chengJobTermsReady,
            Action onHomeCommitRequested,
            Action onAssignmentCommitRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.returnHaulageFeePaid = returnHaulageFeePaid ??
                throw new ArgumentNullException(nameof(returnHaulageFeePaid));
            this.marketGiftsTested = marketGiftsTested ??
                throw new ArgumentNullException(nameof(marketGiftsTested));
            this.courtyardResolved = courtyardResolved ??
                throw new ArgumentNullException(nameof(courtyardResolved));
            this.partnersHeard = partnersHeard ??
                throw new ArgumentNullException(nameof(partnersHeard));
            this.mutualTrialConsent = mutualTrialConsent ??
                throw new ArgumentNullException(nameof(mutualTrialConsent));
            this.chengJobTermsReady = chengJobTermsReady ??
                throw new ArgumentNullException(nameof(chengJobTermsReady));
            this.onHomeCommitRequested = onHomeCommitRequested ??
                throw new ArgumentNullException(nameof(onHomeCommitRequested));
            this.onAssignmentCommitRequested = onAssignmentCommitRequested ??
                throw new ArgumentNullException(nameof(onAssignmentCommitRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST05 two doors canvas", 164).gameObject;

            var holder = new GameObject("ST05 two doors bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "ST05 two doors border",
                new Vector2(904f, 256f), new Color(0.68f, 0.55f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST05 two doors backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 38f), new Vector2(842f, 88f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-282f, -72f),
                new Vector2(0f, -72f),
                new Vector2(282f, -72f)
            };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "ST05 two doors choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The scene is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page. The
            // heading names the place and doubles as the nameplate: while
            // someone speaks it shows who, and each spoken line is its own page.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Yu He", "郁禾", "Cheng Wu", "程午");
            pager.SpeakerPages = true;
            pager.HoldChoices(choiceButtons);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true)
                : null;

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool wasFinishedBeforeLayout = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal) &&
                !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = shortPortrait ? 980f : (portrait ? 780f : 256f);
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 500f : (portrait ? 400f : 138f));

            SetRect(heading.rectTransform, 0f, shortPortrait ? 442f : (portrait ? 342f : 102f), 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            // Keep the 44px page button above the first short-portrait choice.
            SetRect(body.rectTransform, 0f, shortPortrait ? 238f : (portrait ? 136f : 38f),
                842f, shortPortrait ? 304f : portrait ? 320f : 88f);
            SetType(body, portrait ? 29 : 15);

            var legacyPositions = new[]
            {
                new Vector2(-282f, -72f),
                new Vector2(0f, -72f),
                new Vector2(282f, -72f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                // At 320 wide, 132 canvas units make a 44 px touch target.
                Vector2 pos = shortPortrait
                    ? new Vector2(0f, -116f - 146f * i)
                    : (portrait ? new Vector2(0f, -138f - 86f * i) : legacyPositions[i]);
                SetRect((RectTransform)choiceButtons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 272f, shortPortrait ? 132f : (portrait ? 72f : 38f));
                SetType(choiceLabels[i], portrait ? 28 : 13);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? new Vector2(180f, shortPortrait ? 132f : 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            pager.ReserveNextControlFooter = portrait;
            if (lastPagerPassageKey != null)
            {
                SyncPagerPreservingFinishedState(wasFinishedBeforeLayout && !pager.HasMorePages);
                if (!submitting && session.Phase != ST05TwoDoorsPhase.Completed)
                    FocusFirstInteractable();
            }
            else
            {
                pager.Sync();
            }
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

        private string CurrentPassageKey()
        {
            ST05HomeArrangement? home = session.CompletedHome.HasValue
                ? session.CompletedHome.Value.Arrangement : pendingArrangement;
            ST05ChengAssignment? job = session.CompletedAssignment ?? pendingAssignment;
            return $"{session.Phase}:{lastBed}:{home}:{job}:{submitting}";
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = font;
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }

            bool shouldFocus = false;
            switch (session.Phase)
            {
                case ST05TwoDoorsPhase.UnblockStaircase:
                    heading.text = Copy("st05.two_doors.title.stuck_bed", zh);
                    body.text = Copy("st05.two_doors.bed.body", zh);
                    ShowChoice(0, Copy("st05.two_doors.choice.remove_frame", zh));
                    ShowChoice(1, Copy("st05.two_doors.choice.benches", zh));
                    ShowChoice(2, Copy("st05.two_doors.choice.return_bed", zh));
                    shouldFocus = true;
                    break;

                case ST05TwoDoorsPhase.TestMarketGifts:
                    heading.text = Copy("st05.two_doors.title.market", zh);
                    body.text = BedOutcome(zh) + Copy("st05.two_doors.market.body", zh);
                    ShowChoice(0, Copy("st05.two_doors.choice.test_lamps", zh));
                    shouldFocus = true;
                    break;

                case ST05TwoDoorsPhase.ClearCourtyardConflict:
                    heading.text = Copy("st05.two_doors.title.supper", zh);
                    body.text = Copy("st05.two_doors.lamps.body", zh);
                    ShowChoice(0, Copy("st05.two_doors.choice.recover_page", zh));
                    shouldFocus = true;
                    break;

                case ST05TwoDoorsPhase.HearBothPartners:
                    heading.text = Copy("st05.two_doors.title.supper_page", zh);
                    body.text = Copy("st05.two_doors.page.body", zh);
                    ShowChoice(0, Copy("st05.two_doors.choice.hard_lines", zh));
                    shouldFocus = true;
                    break;

                case ST05TwoDoorsPhase.AgreeHomeAndKeys:
                    heading.text = Copy("st05.two_doors.title.long_table", zh);
                    body.text = Copy("st05.two_doors.table.body", zh);
                    ShowChoice(0, Copy("st05.two_doors.choice.two_doors", zh),
                        !submitting && (!pendingArrangement.HasValue ||
                            pendingArrangement.Value == ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable));
                    ShowChoice(1, Copy("st05.two_doors.choice.share_trial", zh),
                        !submitting && mutualTrialConsent() && (!pendingArrangement.HasValue ||
                            pendingArrangement.Value == ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio));
                    shouldFocus = !submitting;
                    break;

                case ST05TwoDoorsPhase.AwaitChengOwnJobDecision:
                    heading.text = Copy("st05.two_doors.title.letter", zh);
                    ST05HomeArrangement? home = session.CompletedHome.HasValue
                        ? session.CompletedHome.Value.Arrangement : pendingArrangement;
                    body.text = (home == ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio
                        ? Copy("st05.two_doors.letter.share_trial", zh)
                        : Copy("st05.two_doors.letter.two_doors", zh)) + Copy("st05.two_doors.letter.body", zh);
                    ShowChoice(0, Copy("st05.two_doors.choice.stays", zh),
                        !submitting && (!pendingAssignment.HasValue ||
                            pendingAssignment.Value == ST05ChengAssignment.StayLocal));
                    ShowChoice(1, Copy("st05.two_doors.choice.leaves", zh),
                        !submitting && (!pendingAssignment.HasValue ||
                            pendingAssignment.Value == ST05ChengAssignment.AcceptOutsideSurvey));
                    shouldFocus = !submitting;
                    break;

                case ST05TwoDoorsPhase.Completed:
                    heading.text = Copy("st05.two_doors.title.two_doors", zh);
                    ST05ChengAssignment? job = session.CompletedAssignment ?? pendingAssignment;
                    body.text = job == ST05ChengAssignment.AcceptOutsideSurvey
                        ? Copy("st05.two_doors.ending.leaves", zh)
                        : Copy("st05.two_doors.ending.stays", zh);
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (shouldFocus)
                FocusFirstInteractable();
        }

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool restoreFinishedPager =
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal) &&
                (preserveFinishedPager || !pager.IsReading);
            pager.Sync();
            if (restoreFinishedPager && pager.IsReading)
            {
                restoringFinishedPager = true;
                try
                {
                    pager.FinishAll();
                }
                finally
                {
                    restoringFinishedPager = false;
                }
            }
            lastPagerPassageKey = passageKey;
        }

        // How the bed came off the stairs, if the player settled it here.
        private string BedOutcome(bool zh)
        {
            if (!lastBed.HasValue)
                return string.Empty;
            switch (lastBed.Value)
            {
                case ST05BedResolution.ConvertBedToCourtyardBenches:
                    return Copy("st05.two_doors.bed.benches", zh);
                case ST05BedResolution.RemoveDoorFrame:
                    return Copy("st05.two_doors.bed.frame_removed", zh);
                default:
                    return Copy("st05.two_doors.bed.returned", zh);
            }
        }

        // M9: copy lives in tools/localization/strings/st05_two_doors.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
        }

        private void FocusFirstInteractable()
        {
            // Read on before choosing: the next page comes first.
            if (pager != null)
            {
                if (pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, pager.NextButton);
                    return;
                }
            }
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i].gameObject.activeSelf && choiceButtons[i].interactable)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, choiceButtons[i]);
                    return;
                }
            }
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally() || index < 0 || index >= choiceButtons.Length)
                return;
            if (!choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Phase)
            {
                case ST05TwoDoorsPhase.UnblockStaircase:
                    var bed = (ST05BedResolution)(index + 1);
                    if (session.TryClearStaircase(bed, returnHaulageFeePaid()))
                    {
                        lastBed = bed;
                        Refresh();
                    }
                    break;

                case ST05TwoDoorsPhase.TestMarketGifts:
                    bool giftsOk = marketGiftsTested();
                    if (index == 0 && session.TryChoosePracticalGifts(giftsOk, giftsOk, giftsOk))
                        Refresh();
                    break;

                case ST05TwoDoorsPhase.ClearCourtyardConflict:
                    bool yardOk = courtyardResolved();
                    if (index == 0 && session.TryResolveSharedCourtyard(yardOk, yardOk, yardOk))
                        Refresh();
                    break;

                case ST05TwoDoorsPhase.HearBothPartners:
                    bool heardOk = partnersHeard();
                    if (index == 0 && session.TryHearOwnWords(heardOk, heardOk, heardOk, heardOk, heardOk))
                        Refresh();
                    break;

                case ST05TwoDoorsPhase.AgreeHomeAndKeys:
                    if (submitting) return;
                    var arr = index == 0
                        ? ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable
                        : ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio;
                    if (pendingArrangement.HasValue && pendingArrangement.Value != arr)
                        return;
                    if (!pendingArrangement.HasValue)
                    {
                        bool consent = arr == ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio &&
                            mutualTrialConsent();
                        if (!session.TryAgreeLivingArrangement(arr, consent)) return;
                        pendingArrangement = arr;
                    }

                    submitting = true;
                    Refresh();
                    try
                    {
                        onHomeCommitRequested?.Invoke();
                    }
                    finally
                    {
                        submitting = false;
                        if (!disposed) Refresh();
                    }
                    break;

                case ST05TwoDoorsPhase.AwaitChengOwnJobDecision:
                    if (submitting) return;
                    var job = index == 0
                        ? ST05ChengAssignment.StayLocal
                        : ST05ChengAssignment.AcceptOutsideSurvey;
                    if (pendingAssignment.HasValue && pendingAssignment.Value != job)
                        return;
                    if (!pendingAssignment.HasValue)
                    {
                        bool termsOk = chengJobTermsReady();
                        if (!session.TryHearChengAssignment(job, termsOk, termsOk, termsOk, termsOk))
                            return;
                        pendingAssignment = job;
                    }

                    submitting = true;
                    Refresh();
                    try
                    {
                        onAssignmentCommitRequested?.Invoke();
                        if (session.Phase == ST05TwoDoorsPhase.Completed)
                        {
                            onHomeCommitRequested = null;
                            onAssignmentCommitRequested = null;
                        }
                    }
                    finally
                    {
                        submitting = false;
                        if (!disposed) Refresh();
                    }
                    break;
            }
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed()) return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null ||
                panelBorder == null || panelBacking == null ||
                heading == null || body == null ||
                pager == null || pager.NextButton == null || nextLabel == null)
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
            onHomeCommitRequested = null;
            onAssignmentCommitRequested = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
