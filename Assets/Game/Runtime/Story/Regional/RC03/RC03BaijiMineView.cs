using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for RC-03 ("白矶岛的多数").
    /// Steps through the 3 island visits, live pump-diagram / successor-training
    /// / Lan Ruo consent checks, and the three-way charter decision with
    /// retry-safe Makinom persistence and ZH/EN localization.
    /// </summary>
    public sealed class RC03BaijiMineView : IDisposable, IRpgCampaignStopView
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] topButtons = new Button[3];
        private readonly Text[] topLabels = new Text[3];
        private readonly Button[] bottomButtons = new Button[3];
        private readonly Text[] bottomLabels = new Text[3];
        private readonly RC03BaijiMineSession session;
        private readonly Func<bool> diagramMatchedAtPumpTwo;
        private readonly Func<bool> successorTrainingConfirmed;
        private readonly Func<bool> lanRuoWillingToStayOneYear;
        private Action<RC03Resolution> onResolutionSubmitted;
        private bool submitting;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;
        // The place the player last visited and the step they last tried
        // (presentation only: the session owns the case state).
        private RC03IslandVisits lastVisit = RC03IslandVisits.None;
        private int? lastStep;
        private bool lastStepWorked;

        public RC03BaijiMineSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button CanteenVisitButton => topButtons[0];
        public Button PumpRoomVisitButton => topButtons[1];
        public Button CharterTalksButton => topButtons[2];
        public Button VerifyDiagramButton => topButtons[0];
        public Button SecureTrainingButton => topButtons[1];
        public Button AskLanRuoStayButton => topButtons[2];
        public Button AmendCharterButton => bottomButtons[0];
        public Button SecretEvacuateButton => bottomButtons[1];
        public Button StayOneYearButton => bottomButtons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        // SCENE_SCRIPT_RC03 四·改会章: Shen Li pats the pump's casing
        // ("the drawings are all here") only while she still travels with
        // you (M08 division: continuing together).
        private readonly bool shenLiAlongside;

        public RC03BaijiMineView(
            Transform parent,
            RC03BaijiMineSession session,
            Func<bool> diagramMatchedAtPumpTwo,
            Func<bool> successorTrainingConfirmed,
            Func<bool> lanRuoWillingToStayOneYear,
            Action<RC03Resolution> onResolutionSubmitted,
            bool shenLiAlongside = false)
        {
            this.shenLiAlongside = shenLiAlongside;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.diagramMatchedAtPumpTwo = diagramMatchedAtPumpTwo ??
                throw new ArgumentNullException(nameof(diagramMatchedAtPumpTwo));
            this.successorTrainingConfirmed = successorTrainingConfirmed ??
                throw new ArgumentNullException(nameof(successorTrainingConfirmed));
            this.lanRuoWillingToStayOneYear = lanRuoWillingToStayOneYear ??
                throw new ArgumentNullException(nameof(lanRuoWillingToStayOneYear));
            this.onResolutionSubmitted = onResolutionSubmitted ??
                throw new ArgumentNullException(nameof(onResolutionSubmitted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC03 baiji mine canvas", 147).gameObject;

            var holder = new GameObject("RC03 baiji mine bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "RC03 baiji border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC03 baiji backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 44f), new Vector2(842f, 78f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            float[] xs = { -282f, 0f, 282f };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                topButtons[i] = RpgUiTheme.CreateButton(
                    panel, "RC03 top " + i, new Vector2(xs[i], -24f),
                    new Vector2(272f, 34f), 13, out topLabels[i]);
                topButtons[i].onClick.AddListener(() => HandleTopClick(index));

                bottomButtons[i] = RpgUiTheme.CreateButton(
                    panel, "RC03 bottom " + i, new Vector2(xs[i], -74f),
                    new Vector2(272f, 36f), 13, out bottomLabels[i]);
                bottomButtons[i].onClick.AddListener(() => HandleBottomClick(index));
            }

            // The case is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Chairman Luo", "罗会长", "Lan Ruo", "蓝箬", "Old miner", "老矿工");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            pager.HoldChoices(topButtons);
            pager.HoldChoices(bottomButtons);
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
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            // Six 44px touch targets fit on short portrait (320x568) without
            // shrinking the reading area or colliding with the pager footer.
            float height = shortPortrait ? 1380f : portrait ? 1020f : 256f;
            float shortLift = shortPortrait ? 180f : 0f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? height / 2f + 10f : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 462f + shortLift : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 264f + shortLift : 44f, 842f, portrait ? 300f : 78f);
            SetType(body, portrait ? 29 : 15);

            float[] xs = { -282f, 0f, 282f };
            float topHeight = shortPortrait ? 132f : portrait ? 72f : 34f;
            float bottomHeight = shortPortrait ? 132f : portrait ? 72f : 36f;
            for (int i = 0; i < 3; i++)
            {
                Vector2 topPos = shortPortrait
                    ? new Vector2(0f, 148f - 144f * i)
                    : portrait ? new Vector2(0f, -20f - 82f * i) : new Vector2(xs[i], -24f);
                SetRect((RectTransform)topButtons[i].transform, topPos.x, topPos.y,
                    portrait ? 842f : 272f, topHeight);
                SetType(topLabels[i], portrait ? 28 : 13);

                Vector2 bottomPos = shortPortrait
                    ? new Vector2(0f, -292f - 144f * i)
                    : portrait ? new Vector2(0f, -274f - 82f * i) : new Vector2(xs[i], -74f);
                SetRect((RectTransform)bottomButtons[i].transform, bottomPos.x, bottomPos.y,
                    portrait ? 842f : 272f, bottomHeight);
                SetType(bottomLabels[i], portrait ? 28 : 13);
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
            if (sameRenderedPassage)
            {
                bool preserveFinishedPager = wasFinishedBeforeLayout && !pager.HasMorePages;
                SyncPagerPreservingFinishedState(preserveFinishedPager);
                if (preserveFinishedPager)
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

        private string CurrentPassageKey() =>
            $"{session.Stage}:{lastVisit}:{lastStep}:{lastStepWorked}:{session.CarriedM07PumpDiagramCopy}:{session.CompletedRecord?.Resolution}:{submitting}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool restoreFinishedPager =
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal) &&
                (preserveFinishedPager || !pager.IsReading);
            pager.Sync();
            if (restoreFinishedPager)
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

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = font;
            for (int i = 0; i < 3; i++)
            {
                topLabels[i].font = font;
                bottomLabels[i].font = font;
                topButtons[i].gameObject.SetActive(false);
                topButtons[i].interactable = false;
                bottomButtons[i].gameObject.SetActive(false);
                bottomButtons[i].interactable = false;
            }

            bool shouldFocus = false;
            switch (session.Stage)
            {
                case RC03Stage.IslandInvestigation:
                    heading.text = Copy("rc03.baiji_mine.title.island", zh);
                    body.text = lastVisit != RC03IslandVisits.None
                        ? VisitScene(lastVisit, zh)
                        : Copy("rc03.baiji_mine.island.body", zh);
                    Show(topButtons[0], topLabels[0], Copy("rc03.baiji_mine.choice.canteen", zh),
                        (session.VisitsCompleted & RC03IslandVisits.CanteenAndNightSchool) == 0);
                    Show(topButtons[1], topLabels[1], Copy("rc03.baiji_mine.choice.pump_room", zh),
                        (session.VisitsCompleted & RC03IslandVisits.PumpRoomTwoAndLanRuo) == 0);
                    Show(topButtons[2], topLabels[2], Copy("rc03.baiji_mine.choice.charter", zh),
                        (session.VisitsCompleted & RC03IslandVisits.MutualAidCharterAndTalks) == 0);
                    shouldFocus = true;
                    break;

                case RC03Stage.ResolutionDecision:
                    heading.text = Copy("rc03.baiji_mine.title.way_out", zh);
                    if (lastStep.HasValue)
                    {
                        body.text = StepScene(lastStep.Value, lastStepWorked, zh);
                    }
                    else
                    {
                        string copyNote = session.CarriedM07PumpDiagramCopy
                            ? Copy("rc03.baiji_mine.way_out.diagram_copy", zh)
                            : Copy("rc03.baiji_mine.way_out.no_diagram", zh);
                        body.text = (lastVisit != RC03IslandVisits.None ? VisitScene(lastVisit, zh) + "\n" : string.Empty) + Copy("rc03.baiji_mine.way_out.body", zh) + copyNote;
                    }
                    bool open = !submitting;
                    Show(topButtons[0], topLabels[0], Copy("rc03.baiji_mine.choice.check_diagram", zh),
                        open && !session.PumpDiagramVerified);
                    Show(topButtons[1], topLabels[1], Copy("rc03.baiji_mine.choice.train", zh),
                        open && session.PumpDiagramVerified && !session.SuccessorTrainingSecured);
                    Show(topButtons[2], topLabels[2], Copy("rc03.baiji_mine.choice.ask_stay", zh),
                        open && !session.LanRuoConsentedToStay);

                    Show(bottomButtons[0], bottomLabels[0], RpgChoiceConsequences.Label(Copy("rc03.baiji_mine.choice.amend", zh), Copy("rc03.baiji_mine.choice.amend_cost", zh), zh),
                        open && session.CanSettle(RC03Resolution.AmendCharterWithSuccessors));
                    Show(bottomButtons[1], bottomLabels[1], RpgChoiceConsequences.Label(Copy("rc03.baiji_mine.choice.slip_out", zh), Copy("rc03.baiji_mine.choice.slip_out_cost", zh), zh),
                        open && session.CanSettle(RC03Resolution.SecretlyEvacuateLanRuo));
                    Show(bottomButtons[2], bottomLabels[2], Copy("rc03.baiji_mine.choice.stay_year", zh),
                        open && session.CanSettle(RC03Resolution.StayOneYearByConsent));
                    if (open) shouldFocus = true;
                    break;

                case RC03Stage.Completed:
                    heading.text = Copy("rc03.baiji_mine.title.island_end", zh);
                    RC03Resolution? settled = session.CompletedRecord.HasValue
                        ? session.CompletedRecord.Value.Resolution
                        : (RC03Resolution?)null;
                    string ending = settled == RC03Resolution.SecretlyEvacuateLanRuo
                        ? Copy("rc03.baiji_mine.ending.slip_out", zh)
                        : settled == RC03Resolution.StayOneYearByConsent
                            ? Copy("rc03.baiji_mine.ending.stay_year", zh)
                            : Copy("rc03.baiji_mine.ending.amend", zh);
                    body.text = ending + Copy("rc03.baiji_mine.ending.roster", zh);
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (shouldFocus)
                FocusFirstInteractable();
        }

        // M9: copy lives in tools/localization/strings/rc03_baiji_mine.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private static string VisitScene(RC03IslandVisits visit, bool zh)
        {
            switch (visit)
            {
                case RC03IslandVisits.CanteenAndNightSchool:
                    return Copy("rc03.baiji_mine.visit.canteen", zh);
                case RC03IslandVisits.PumpRoomTwoAndLanRuo:
                    return Copy("rc03.baiji_mine.visit.pump_room", zh);
                default:
                    return Copy("rc03.baiji_mine.visit.charter", zh);
            }
        }

        private string StepScene(int step, bool worked, bool zh)
        {
            switch (step)
            {
                case 0:
                    if (!worked)
                        return Copy("rc03.baiji_mine.step.diagram_failed", zh);
                    return session.CarriedM07PumpDiagramCopy
                        ? Copy("rc03.baiji_mine.step.diagram_copy", zh)
                        : Copy("rc03.baiji_mine.step.diagram_old", zh);
                case 1:
                    return TrainingStepText(worked, shenLiAlongside, zh);
                default:
                    return worked
                        ? Copy("rc03.baiji_mine.step.stay_agreed", zh)
                        : Copy("rc03.baiji_mine.step.stay_declined", zh);
            }
        }

        internal static string TrainingStepText(bool worked, bool shenLiAlongside, bool zh) =>
            worked
                ? (shenLiAlongside ? Copy("rc03.baiji_mine.step.shen_li_drawings", zh) : string.Empty) +
                    Copy("rc03.baiji_mine.step.train_worked", zh)
                : Copy("rc03.baiji_mine.step.train_failed", zh);

        private static void Show(Button button, Text label, string text, bool interactable)
        {
            label.text = text;
            button.gameObject.SetActive(true);
            button.interactable = interactable;
        }

        private void FocusFirstInteractable()
        {
            // Read on before choosing: the next page comes first.
            if (pager != null && pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
            {
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, pager.NextButton);
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                if (topButtons[i].gameObject.activeSelf && topButtons[i].interactable)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, topButtons[i]);
                    return;
                }
            }
            for (int i = 0; i < 3; i++)
            {
                if (bottomButtons[i].gameObject.activeSelf && bottomButtons[i].interactable)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, bottomButtons[i]);
                    return;
                }
            }
        }

        private void HandleTopClick(int index)
        {
            if (disposed || IsDestroyedExternally() || submitting || index < 0 || index >= 3)
                return;
            if (!topButtons[index].IsActive() || !topButtons[index].IsInteractable())
                return;

            if (session.Stage == RC03Stage.IslandInvestigation)
            {
                RC03IslandVisits visit = index == 0
                    ? RC03IslandVisits.CanteenAndNightSchool
                    : index == 1
                        ? RC03IslandVisits.PumpRoomTwoAndLanRuo
                        : RC03IslandVisits.MutualAidCharterAndTalks;
                if (session.TryCompleteVisit(visit))
                {
                    lastVisit = visit;
                    Refresh();
                }
                return;
            }

            if (session.Stage == RC03Stage.ResolutionDecision)
            {
                bool worked = false;
                if (index == 0) worked = session.TryVerifyPumpDiagram(diagramMatchedAtPumpTwo());
                else if (index == 1) worked = session.TrySecureSuccessorTraining(successorTrainingConfirmed());
                else if (index == 2) worked = session.TryRecordLanRuoStayDecision(lanRuoWillingToStayOneYear());
                lastStep = index;
                lastStepWorked = worked;
                Refresh();
            }
        }

        private void HandleBottomClick(int index)
        {
            if (disposed || IsDestroyedExternally() || submitting || index < 0 || index >= 3)
                return;
            if (session.Stage != RC03Stage.ResolutionDecision ||
                !bottomButtons[index].IsActive() ||
                !bottomButtons[index].IsInteractable())
                return;

            var resolution = (RC03Resolution)(index + 1);
            if (!session.CanSettle(resolution)) return;

            submitting = true;
            Refresh();
            try
            {
                onResolutionSubmitted?.Invoke(resolution);
                if (session.IsResolved)
                    onResolutionSubmitted = null;
            }
            finally
            {
                submitting = false;
                if (!disposed) Refresh();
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
            for (int i = 0; i < 3; i++)
            {
                if (topButtons[i] == null || topLabels[i] == null ||
                    bottomButtons[i] == null || bottomLabels[i] == null)
                    return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onResolutionSubmitted = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < 3; i++)
            {
                if (topButtons[i] != null) topButtons[i].onClick.RemoveAllListeners();
                if (bottomButtons[i] != null) bottomButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
