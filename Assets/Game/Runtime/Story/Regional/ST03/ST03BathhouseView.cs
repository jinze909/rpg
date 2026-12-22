using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for ST-03 ("第三声钟").
    /// Drives inspecting the three closed-bathhouse clues, interviewing Wu Su
    /// and care-home residents, clearing the safe route &amp; return timetable,
    /// completing trial reopening &amp; transport budget reconciliation, and
    /// committing one permanent operating plan with ZH/EN localization.
    /// </summary>
    public sealed class ST03BathhouseView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly ST03BathhouseSession session;
        private readonly Func<bool> careHomeInterviewReady;
        private readonly Func<bool> safeRouteReady;
        private readonly Func<bool> trialNightReady;
        private readonly Func<bool> transportBudgetReady;
        private Action onCommitRequested;
        private int clickedClueMask;
        // Presentation only: the clue just looked at, shown as the next page.
        private ST03BathhouseClue? lastClue;
        private ST03BathhouseChoice? pendingChoice;
        private bool submitting;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;

        public ST03BathhouseSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button BoilerClueButton => choiceButtons[0];
        public Button LockersClueButton => choiceButtons[1];
        public Button LettersClueButton => choiceButtons[2];
        public Button InterviewWuSuButton => choiceButtons[0];
        public Button MakeSafeRouteButton => choiceButtons[0];
        public Button CompleteTrialNightButton => choiceButtons[0];
        public Button ReconcileBudgetButton => choiceButtons[0];
        public Button ReopenSubsidizedButton => choiceButtons[0];
        public Button ElderBackroomButton => choiceButtons[1];
        public Button SellAndRelocateButton => choiceButtons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ST03BathhouseView(
            Transform parent,
            ST03BathhouseSession session,
            Func<bool> careHomeInterviewReady,
            Func<bool> safeRouteReady,
            Func<bool> trialNightReady,
            Func<bool> transportBudgetReady,
            Action onCommitRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.careHomeInterviewReady = careHomeInterviewReady ??
                throw new ArgumentNullException(nameof(careHomeInterviewReady));
            this.safeRouteReady = safeRouteReady ??
                throw new ArgumentNullException(nameof(safeRouteReady));
            this.trialNightReady = trialNightReady ??
                throw new ArgumentNullException(nameof(trialNightReady));
            this.transportBudgetReady = transportBudgetReady ??
                throw new ArgumentNullException(nameof(transportBudgetReady));
            this.onCommitRequested = onCommitRequested ??
                throw new ArgumentNullException(nameof(onCommitRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST03 bathhouse canvas", 160).gameObject;

            var holder = new GameObject("ST03 bathhouse bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "ST03 bathhouse border",
                new Vector2(904f, 256f), new Color(0.54f, 0.60f, 0.58f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST03 bathhouse backing",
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
                    panel, "ST03 bathhouse choice " + i, positions[i],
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
            }, "He Di", "贺荻", "Wu Su", "伍肃", "Stoker", "炉工");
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
                pager != null &&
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

            SetRect(body.rectTransform, 0f, shortPortrait ? 216f : (portrait ? 136f : 38f), 842f, portrait ? 320f : 88f);
            SetType(body, portrait ? 29 : 15);

            var legacyPositions = new[]
            {
                new Vector2(-282f, -72f),
                new Vector2(0f, -72f),
                new Vector2(282f, -72f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                // At 320 wide, 132 canvas units render as a 44 px target.
                Vector2 pos = shortPortrait
                    ? new Vector2(0f, -116f - 146f * i)
                    : (portrait ? new Vector2(0f, -158f - 86f * i) : legacyPositions[i]);
                SetRect((RectTransform)choiceButtons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 272f, shortPortrait ? 132f : (portrait ? 72f : 38f));
                SetType(choiceLabels[i], portrait ? 28 : 13);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(180f, 132f)
                : (portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f));
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            pager.ReserveNextControlFooter = portrait;
            if (lastPagerPassageKey != null)
            {
                bool preserveFinishedPager = wasFinishedBeforeLayout && !pager.HasMorePages;
                SyncPagerPreservingFinishedState(preserveFinishedPager);
                if (preserveFinishedPager &&
                    session.Phase != ST03BathhousePhase.Completed &&
                    !(session.Phase == ST03BathhousePhase.CompareOperatingPlans && submitting))
                {
                    FocusFirstInteractable();
                }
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
            ST03BathhouseChoice? settled = session.CompletedRecord.HasValue
                ? session.CompletedRecord.Value.Choice : pendingChoice;
            return $"{session.Phase}:{lastClue}:{session.TrialCompleted}:{settled}:{submitting}";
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

            bool focusControl = false;
            switch (session.Phase)
            {
                case ST03BathhousePhase.InspectClosedBathhouse:
                    heading.text = Copy("st03.bathhouse.title.closed", zh);
                    body.text = lastClue.HasValue
                        ? ClueFinding(lastClue.Value, zh)
                        : Copy("st03.bathhouse.closed.body", zh);
                    ShowChoice(0, Copy("st03.bathhouse.choice.boiler", zh),
                        (clickedClueMask & 1) == 0);
                    ShowChoice(1, Copy("st03.bathhouse.choice.lockers", zh),
                        (clickedClueMask & 2) == 0);
                    ShowChoice(2, Copy("st03.bathhouse.choice.notes", zh),
                        (clickedClueMask & 4) == 0);
                    focusControl = true;
                    break;

                case ST03BathhousePhase.MeetResidentsAtCareHome:
                    heading.text = Copy("st03.bathhouse.title.ledger", zh);
                    body.text = (lastClue.HasValue ? ClueFinding(lastClue.Value, zh) + "\n" : string.Empty) + Copy("st03.bathhouse.ledger.body", zh);
                    ShowChoice(0, Copy("st03.bathhouse.choice.walk_uphill", zh));
                    focusControl = true;
                    break;

                case ST03BathhousePhase.RepairRouteAndTransport:
                    heading.text = Copy("st03.bathhouse.title.care_home", zh);
                    body.text = Copy("st03.bathhouse.care_home.body", zh);
                    ShowChoice(0, Copy("st03.bathhouse.choice.walk_down", zh));
                    focusControl = true;
                    break;

                case ST03BathhousePhase.TrialReopening:
                    if (!session.TrialCompleted)
                    {
                        heading.text = Copy("st03.bathhouse.title.path_down", zh);
                        body.text = Copy("st03.bathhouse.path_down.body", zh);
                        ShowChoice(0, Copy("st03.bathhouse.choice.trial_night", zh));
                    }
                    else
                    {
                        heading.text = Copy("st03.bathhouse.title.trial_night", zh);
                        body.text = Copy("st03.bathhouse.trial_night.body", zh);
                        ShowChoice(0, Copy("st03.bathhouse.choice.accounts", zh));
                    }
                    focusControl = true;
                    break;

                case ST03BathhousePhase.CompareOperatingPlans:
                    heading.text = Copy("st03.bathhouse.title.accounts", zh);
                    body.text = Copy("st03.bathhouse.accounts.body", zh);
                    ShowChoice(0, Copy("st03.bathhouse.choice.subsidized", zh),
                        !submitting && (!pendingChoice.HasValue ||
                            pendingChoice.Value == ST03BathhouseChoice.ReopenWithSubsidizedHours));
                    ShowChoice(1, Copy("st03.bathhouse.choice.elder_backroom", zh),
                        !submitting && (!pendingChoice.HasValue ||
                            pendingChoice.Value == ST03BathhouseChoice.ElderRunLaundryBackroom));
                    ShowChoice(2, Copy("st03.bathhouse.choice.sell", zh),
                        !submitting && (!pendingChoice.HasValue ||
                            pendingChoice.Value == ST03BathhouseChoice.SellAndRelocateToCareHome));
                    focusControl = !submitting;
                    break;

                case ST03BathhousePhase.Completed:
                    heading.text = Copy("st03.bathhouse.title.third_bell", zh);
                    ST03BathhouseChoice? settled = session.CompletedRecord.HasValue
                        ? session.CompletedRecord.Value.Choice : pendingChoice;
                    switch (settled)
                    {
                        case ST03BathhouseChoice.ElderRunLaundryBackroom:
                            body.text = Copy("st03.bathhouse.ending.elder_backroom", zh);
                            break;
                        case ST03BathhouseChoice.SellAndRelocateToCareHome:
                            body.text = Copy("st03.bathhouse.ending.sell", zh);
                            break;
                        case ST03BathhouseChoice.ReopenWithSubsidizedHours:
                            body.text = Copy("st03.bathhouse.ending.subsidized", zh);
                            break;
                        default:
                            body.text = Copy("st03.bathhouse.ending.default", zh);
                            break;
                    }
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (focusControl)
                FocusFirstInteractable();
        }

        // What the player finds at the clue they have just looked at.
        private static string ClueFinding(ST03BathhouseClue clue, bool zh)
        {
            switch (clue)
            {
                case ST03BathhouseClue.LeakingBoilerAndUnpaidWorkers:
                    return Copy("st03.bathhouse.clue.boiler", zh);
                case ST03BathhouseClue.OldLockersAndRepairs:
                    return Copy("st03.bathhouse.clue.lockers", zh);
                default:
                    return Copy("st03.bathhouse.clue.notes", zh);
            }
        }

        // M9: copy lives in tools/localization/strings/st03_bathhouse.json and the saved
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
            if (pager != null && pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
            {
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, pager.NextButton);
                return;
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
                case ST03BathhousePhase.InspectClosedBathhouse:
                    var clue = (ST03BathhouseClue)(index + 1);
                    if (session.TryInspectClue(clue))
                    {
                        clickedClueMask |= (1 << index);
                        lastClue = clue;
                        Refresh();
                    }
                    break;

                case ST03BathhousePhase.MeetResidentsAtCareHome:
                    bool interviewOk = careHomeInterviewReady();
                    if (index == 0 && session.TryInterviewWuSu(interviewOk, interviewOk, interviewOk))
                        Refresh();
                    break;

                case ST03BathhousePhase.RepairRouteAndTransport:
                    bool routeOk = safeRouteReady();
                    if (index == 0 && session.TryMakeSafeRoute(routeOk, routeOk, routeOk))
                        Refresh();
                    break;

                case ST03BathhousePhase.TrialReopening:
                    if (!session.TrialCompleted)
                    {
                        bool trialOk = trialNightReady();
                        if (index == 0 && session.TryCompleteTrialNight(trialOk, trialOk, trialOk))
                            Refresh();
                    }
                    else if (index == 0 && session.TryReconcileTransportBudget(transportBudgetReady()))
                    {
                        Refresh();
                    }
                    break;

                case ST03BathhousePhase.CompareOperatingPlans:
                    if (submitting) return;
                    var choice = (ST03BathhouseChoice)(index + 1);
                    if (pendingChoice.HasValue && pendingChoice.Value != choice)
                        return;
                    if (!pendingChoice.HasValue)
                    {
                        if (!session.TryChoose(choice)) return;
                        pendingChoice = choice;
                    }

                    submitting = true;
                    Refresh();
                    try
                    {
                        onCommitRequested?.Invoke();
                        if (session.Phase == ST03BathhousePhase.Completed)
                            onCommitRequested = null;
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
            onCommitRequested = null;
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
