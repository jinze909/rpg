using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for ST-01's first encounter at
    /// White Reed ("借来的掌声", docs/narrative/SCENE_SCRIPT_ST01.md section 一).
    /// The player looks through the backstage (any order), hears Liu Man and
    /// Liu Ling (any order), chooses how she leaves, then helps A Shao at the
    /// curtain. The session owns every gate; the host saves only after Liu
    /// Ling's rescue. Leaving before the choice writes nothing. Copy comes
    /// from the saved Rpg UI tables (tools/localization/strings/st01_white_reed_backstage.json).
    /// </summary>
    public sealed class ST01WhiteReedBackstageView : IDisposable, IRpgCampaignStopView
    {
        private const string Key = "st01.white_reed.";

        // What the player last did (presentation only: the session owns
        // which steps are complete and what is saved).
        private enum Beat
        {
            None,
            Drafts,
            Book,
            Ledger,
            LiuMan,
            LiuLing,
            Prop,
            Prompt,
            Calm
        }

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly Button leaveButton;
        private readonly Text leaveLabel;
        private readonly ST01WhiteReedBackstageSession session;
        private readonly RpgDialoguePager pager;
        private readonly Text nextLabel;
        private Func<bool> commit;
        private Action leaveAfterReading;
        private bool submitting;
        private bool disposed;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private string lastRenderedPassageKey;
        private bool restoringFinishedPager;
        private Beat last = Beat.None;
        private bool draftsSeen, bookRead, ledgerRead;
        private bool heardLiuMan, heardLiuLing;
        private bool propPassed, linePrompted, refundSettled;

        /// <summary>
        /// Closes the panel: the farewell's "back" button, and the leave
        /// button before the departure choice. Without it neither shows.
        /// </summary>
        public Action LeaveAfterReading
        {
            get => leaveAfterReading;
            set
            {
                leaveAfterReading = value;
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }
        }
        public ST01WhiteReedBackstageSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        public RpgDialoguePager Pager => pager;
        public Button LeaveButton => leaveButton;
        public Button WastebasketButton => choiceButtons[0];
        public Button RehearsalBookButton => choiceButtons[1];
        public Button LedgerButton => choiceButtons[2];
        public Button AskLiuManButton => choiceButtons[0];
        public Button AskLiuLingButton => choiceButtons[1];
        public Button TalkItOutButton => choiceButtons[0];
        public Button StageKidnappingButton => choiceButtons[1];
        public Button PassPropButton => choiceButtons[0];
        public Button WhisperLineButton => choiceButtons[1];
        public Button SettleRefundButton => choiceButtons[2];
        public Button BackToPlainButton => choiceButtons[0];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ST01WhiteReedBackstageView(Transform parent,
            ST01WhiteReedBackstageSession session, Func<bool> commitAfterPerformance)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            commit = commitAfterPerformance ??
                throw new ArgumentNullException(nameof(commitAfterPerformance));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST01 white reed canvas", 145).gameObject;

            var holder = new GameObject("ST01 white reed bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "ST01 white reed border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST01 white reed backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(-71f, 102f), new Vector2(700f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 38f), new Vector2(842f, 88f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "ST01 white reed choice " + i, new Vector2(-282f + 282f * i, -72f),
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // Leaving is always on hand until the departure choice, so it
            // sits in the heading row, away from the choices and the pager.
            leaveButton = RpgUiTheme.CreateButton(panel, "ST01 white reed leave",
                new Vector2(361f, 102f), new Vector2(120f, 26f), 13, out leaveLabel);
            leaveButton.onClick.AddListener(HandleLeaveClick);

            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Liu Man", "柳蔓", "Liu Ling", "柳翎", "A Shao", "阿芍");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            pager.SpeakerPages = true;
            pager.HoldChoices(choiceButtons);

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
            bool keepFinished = lastRenderedPassageKey != null && pager != null && !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = shortPortrait ? 980f : (portrait ? 780f : 256f);
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 500f : (portrait ? 400f : 138f));

            SetRect(heading.rectTransform, portrait ? -90f : -71f, shortPortrait ? 442f : (portrait ? 342f : 102f),
                portrait ? 662f : 700f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);
            SetRect((RectTransform)leaveButton.transform, portrait ? 331f : 361f,
                shortPortrait ? 442f : (portrait ? 342f : 102f), portrait ? 180f : 120f, portrait ? 56f : 26f);
            SetType(leaveLabel, portrait ? 26 : 13);

            SetRect(body.rectTransform, 0f, shortPortrait ? 216f : (portrait ? 136f : 38f), 842f, portrait ? 320f : 88f);
            SetType(body, portrait ? 29 : 15);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                // At 320 wide, 132 canvas units make a 44 px touch target.
                float x = portrait ? 0f : (-282f + 282f * i);
                float y = shortPortrait
                    ? (-116f - 146f * i)
                    : (portrait ? (-138f - 86f * i) : -72f);
                SetRect((RectTransform)choiceButtons[i].transform, x, y,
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
            pager.Sync();
            if (keepFinished)
                RestoreFinishedPager();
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

        private static string T(string key) => RpgUiLocalization.Get(Key + key);

        private bool TalkRoute => session.Departure == ST01DepartureChoice.TalkTogether;

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;
            string passageKey = CurrentPassageKey();
            bool keepFinished = lastRenderedPassageKey == passageKey && pager != null && !pager.IsReading;

            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = leaveLabel.font = font;
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }

            heading.text = T("heading");
            leaveLabel.text = T("leave");
            // No backing out once she has chosen how to leave.
            bool canLeave = LeaveAfterReading != null && !session.Departure.HasValue &&
                session.Phase <= ST01WhiteReedPhase.DecideDeparture;
            leaveButton.gameObject.SetActive(canLeave);
            leaveButton.interactable = canLeave && !submitting;

            switch (session.Phase)
            {
                case ST01WhiteReedPhase.InspectBackstage:
                    body.text = last == Beat.None ? T("hook") : BeatText(last);
                    ShowChoice(0, T("inspect.wastebasket"), !draftsSeen);
                    ShowChoice(1, T("inspect.book"), !bookRead);
                    ShowChoice(2, T("inspect.ledger"), !ledgerRead);
                    break;

                case ST01WhiteReedPhase.HearLiuLingAndLiuMan:
                    body.text = last == Beat.LiuMan || last == Beat.LiuLing
                        ? BeatText(last)
                        : (last != Beat.None ? BeatText(last) + "\n" : string.Empty) + T("summary");
                    ShowChoice(0, T("ask.liu_man"), !heardLiuMan);
                    ShowChoice(1, T("ask.liu_ling"), !heardLiuLing);
                    break;

                case ST01WhiteReedPhase.DecideDeparture:
                    body.text = (last == Beat.LiuMan || last == Beat.LiuLing ? BeatText(last) + "\n" : string.Empty) +
                        T("choice.body");
                    // A half-saved earlier choice may only be finished, never swapped.
                    ST01DepartureChoice? locked = session.LockedDeparture;
                    ShowChoice(0, T("choice.talk"),
                        !locked.HasValue || locked.Value == ST01DepartureChoice.TalkTogether);
                    ShowChoice(1, T("choice.staged"),
                        !locked.HasValue || locked.Value == ST01DepartureChoice.StagedAbduction);
                    break;

                case ST01WhiteReedPhase.RescueAShaPerformance:
                    body.text = IsCurtainBeat(last)
                        ? CurtainLine(last)
                        : (TalkRoute ? T("talk_night") + "\n" : string.Empty) + T("curtain.intro");
                    ShowChoice(0, T("curtain.prop"), !propPassed && !submitting);
                    ShowChoice(1, T("curtain.prompt"), !linePrompted && !submitting);
                    ShowChoice(2, T("curtain.calm"), !refundSettled && !submitting);
                    break;

                case ST01WhiteReedPhase.ReadyToCommit:
                    // Saving now, or the save was refused (the cast or the
                    // place is gone). Say plainly that nothing was kept;
                    // reopening resumes from the start.
                    body.text = (IsCurtainBeat(last) ? CurtainLine(last) + "\n" : string.Empty) + Rescue() +
                        (submitting ? string.Empty : "\n" + T("not_kept"));
                    if (LeaveAfterReading != null && !submitting)
                        ShowChoice(0, T("back"));
                    break;

                case ST01WhiteReedPhase.Completed:
                    body.text = (IsCurtainBeat(last) ? CurtainLine(last) + "\n" : string.Empty) +
                        Rescue() + "\n" + T(TalkRoute ? "ending.talk" : "ending.staged") + "\n" +
                        T("ending.boat");
                    if (LeaveAfterReading != null)
                        ShowChoice(0, T("back"));
                    break;
            }
            lastRenderedPassageKey = passageKey;
            if (pager != null)
            {
                pager.Sync();
                if (keepFinished)
                    RestoreFinishedPager();
            }
            FocusFirstInteractable();
        }

        // FinishAll raises PageTurned synchronously. A layout/localization
        // restore must not re-enter Refresh through our own page callback.
        private void RestoreFinishedPager()
        {
            restoringFinishedPager = true;
            try
            {
                if (pager.IsReading)
                    pager.FinishAll();
                pager.RevealPage();
            }
            finally
            {
                restoringFinishedPager = false;
            }
        }

        private string CurrentPassageKey() =>
            $"{(int)session.Phase}:{(int)last}:{(session.Departure.HasValue ? (int)session.Departure.Value : -1)}:{(submitting ? 1 : 0)}";

        private string BeatText(Beat beat)
        {
            switch (beat)
            {
                case Beat.Drafts: return T("drafts");
                case Beat.Book: return T("book");
                case Beat.Ledger: return T("ledger");
                case Beat.LiuMan: return T("liu_man");
                case Beat.LiuLing: return T("liu_ling");
                default: return string.Empty;
            }
        }

        private static bool IsCurtainBeat(Beat beat) =>
            beat == Beat.Prop || beat == Beat.Prompt || beat == Beat.Calm;

        private string CurtainLine(Beat beat)
        {
            string route = TalkRoute ? ".talk" : ".staged";
            switch (beat)
            {
                case Beat.Prop: return T("curtain.prop" + route);
                case Beat.Prompt: return T("curtain.prompt" + route);
                case Beat.Calm: return T("curtain.calm" + route);
                default: return string.Empty;
            }
        }

        private string Rescue() => T(TalkRoute ? "rescue.talk" : "rescue.staged");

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

        private void HandleLeaveClick()
        {
            if (disposed || IsDestroyedExternally() || submitting ||
                session.Departure.HasValue || session.Phase > ST01WhiteReedPhase.DecideDeparture ||
                !leaveButton.IsActive() || !leaveButton.IsInteractable())
                return;
            LeaveAfterReading?.Invoke();
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally() || index < 0 || index >= choiceButtons.Length)
                return;
            if (submitting || !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Phase)
            {
                case ST01WhiteReedPhase.InspectBackstage:
                    if (index == 0) { draftsSeen = true; last = Beat.Drafts; }
                    else if (index == 1) { bookRead = true; last = Beat.Book; }
                    else { ledgerRead = true; last = Beat.Ledger; }
                    if (draftsSeen && bookRead && ledgerRead)
                        session.TryInspectBackstage(draftsSeen, bookRead, ledgerRead);
                    Refresh();
                    break;

                case ST01WhiteReedPhase.HearLiuLingAndLiuMan:
                    if (index == 0) { heardLiuMan = true; last = Beat.LiuMan; }
                    else if (index == 1) { heardLiuLing = true; last = Beat.LiuLing; }
                    else break;
                    // A Shao's duties were read in her rehearsal book; the
                    // ticket is seen in Liu Ling's hand while she speaks.
                    if (heardLiuMan && heardLiuLing)
                        session.TryHearBothVoices(heardLiuLing, heardLiuMan, bookRead, heardLiuLing);
                    Refresh();
                    break;

                case ST01WhiteReedPhase.DecideDeparture:
                    if (index > 1) break;
                    if (session.TryChooseDeparture(index == 0
                            ? ST01DepartureChoice.TalkTogether : ST01DepartureChoice.StagedAbduction))
                    {
                        last = Beat.None;
                        Refresh();
                    }
                    break;

                case ST01WhiteReedPhase.RescueAShaPerformance:
                    if (index == 0) { propPassed = true; last = Beat.Prop; }
                    else if (index == 1) { linePrompted = true; last = Beat.Prompt; }
                    else { refundSettled = true; last = Beat.Calm; }
                    // Liu Ling steps in herself once all three are done.
                    if (propPassed && linePrompted && refundSettled &&
                        session.TryHelpAShaAtCurtain(true, true, true, true, TalkRoute
                            ? ST01PerformanceRescue.UnnamedMaidOnStage
                            : ST01PerformanceRescue.VoiceBehindCurtain))
                        SubmitAfterPerformance();
                    else
                        Refresh();
                    break;

                case ST01WhiteReedPhase.ReadyToCommit:
                case ST01WhiteReedPhase.Completed:
                    if (index == 0 && !pager.IsReading) LeaveAfterReading?.Invoke();
                    break;
            }
        }

        private void SubmitAfterPerformance()
        {
            if (submitting || session.Phase != ST01WhiteReedPhase.ReadyToCommit)
                return;
            submitting = true;
            Refresh();
            try
            {
                commit?.Invoke();
                if (session.Phase == ST01WhiteReedPhase.Completed)
                    commit = null;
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
                heading == null || body == null || leaveButton == null || leaveLabel == null ||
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
            leaveAfterReading = null;
            commit = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            if (leaveButton != null)
                leaveButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
