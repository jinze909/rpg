using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored UGUI dialogue and decision panel for M06 ("她没有在原地等你").
    /// Steps cleanly through Shen Li's vessel/draft briefing (N77), pump-room
    /// witnesses, optional family-letter delivery (N76), Oulin's retaliation
    /// truth, and the four mutually exclusive rescue plans with save retry.
    /// </summary>
    public sealed class M06PumpRoomReunionView : IDisposable
    {
        private const float PhonePrimaryControlHeight = 136f;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[4];
        private readonly Text[] choiceLabels = new Text[4];
        private readonly Button advanceButton;
        private readonly Text advanceLabel;
        private readonly M06PumpRoomReunionSession session;
        private Action<M06RescuePlan> onPlanConfirmed;
        private bool submittingPlan;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool disposed;
        // The letter whose handoff was just played (presentation only).
        private M06FamilyLetterRecipient? lastLetter;
        private RpgDialoguePager pager;
        private Text nextLabel;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        public M06PumpRoomReunionSession Session => session;
        /// <summary>Reads each reunion beat a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public RectTransform Panel => panel;
        public bool IsDisposed
        {
            get
            {
                if (!disposed && CanvasDestroyed()) Dispose();
                return disposed;
            }
        }
        public Text Heading => heading;
        public Text Body => body;
        public Button AdvanceButton => advanceButton;
        public Button GreetingBringBackButton => choiceButtons[0];
        public Button GreetingWrenchButton => choiceButtons[1];
        public Button GreetingWithdrawalOrChannelButton => choiceButtons[2];
        public Button OfficialHandoverButton => choiceButtons[0];
        public Button CargoCoverButton => choiceButtons[1];
        public Button MinerShutdownButton => choiceButtons[2];
        public Button ForceBreakoutButton => choiceButtons[3];
        public Button ShenAskButton => choiceButtons[0];
        public Button ShenHelpButton => choiceButtons[1];
        public Button ShenWaitButton => choiceButtons[2];
        public Button TaoJiLetterButton => choiceButtons[0];
        public Button LedgerLetterButton => choiceButtons[1];
        public Button ReturnedLetterButton => choiceButtons[2];

        public M06PumpRoomReunionView(
            Transform parent,
            M06PumpRoomReunionSession session,
            Action<M06RescuePlan> onPlanConfirmed)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onPlanConfirmed = onPlanConfirmed ?? throw new ArgumentNullException(nameof(onPlanConfirmed));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M06 pump room reunion canvas", 134).gameObject;

            var holder = new GameObject("M06 reunion bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 244f);
            panel.anchoredPosition = new Vector2(0f, 132f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M06 reunion border",
                new Vector2(904f, 244f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M06 reunion backing",
                new Vector2(900f, 240f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 96f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 27f), new Vector2(842f, 102f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-216f, -46f),
                new Vector2(216f, -46f),
                new Vector2(-216f, -92f),
                new Vector2(216f, -92f)
            };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "M06 reunion choice " + i, positions[i],
                    new Vector2(414f, 36f), 14, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            advanceButton = RpgUiTheme.CreateButton(
                panel, "M06 reunion advance", new Vector2(302f, -92f),
                new Vector2(222f, 36f), 15, out advanceLabel);
            advanceButton.onClick.AddListener(HandleAdvanceClick);

            // Each beat is read a page at a time at the authored size rather
            // than best-fit shrunk into the box; the replies, plans and the
            // advance control wait for the reading. The heading is the beat's
            // place title on narration and turns into a nameplate while
            // someone speaks ("沈砾：“……”" / "Shen Li: \"...\"" shows
            // 沈砾 / Shen Li over the line alone); Refresh rewrites the title
            // before every page sync, so narration pages always restore it.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Shen Li", "沈砾", "Xiaoqi", "小七", "Oulin", "欧林", "Uncle Liang", "梁伯",
                "Yida", "易达", "Miner", "矿工");
            // Each spoken line gets its own page, so the nameplate follows it.
            pager.SpeakerPages = true;
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);
            pager.HoldChoices(advanceButton);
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
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            string passageKey = CurrentPassageKey();
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float addedHalf = portrait ? 22f : 0f;
            float height = shortPortrait ? 1140f : portrait ? 836f + 2f * addedHalf : 244f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 580f : portrait ? 428f + addedHalf : 132f);

            SetRect(heading.rectTransform, 0f,
                shortPortrait ? 522f : portrait ? 370f + addedHalf : 96f,
                842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f,
                shortPortrait ? 276f : portrait ? 142f + addedHalf : 27f,
                842f, shortPortrait ? 420f : portrait ? 376f : 102f);
            SetType(body, portrait ? 29 : 15);

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = shortPortrait ? new Vector2(1f, 1f) :
                portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);

            var legacyChoicePositions = new[]
            {
                new Vector2(-216f, -46f),
                new Vector2(216f, -46f),
                new Vector2(-216f, -92f),
                new Vector2(216f, -92f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                Vector2 pos = shortPortrait
                    ? new Vector2(0f, -24f - 150f * i)
                    : portrait ? new Vector2(0f, -98f - addedHalf - 86f * i) : legacyChoicePositions[i];
                SetRect((RectTransform)choiceButtons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 414f, shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 36f);
                SetType(choiceLabels[i], portrait ? 28 : 14);
            }

            float legacyAdvanceX = session.Stage == M06ReunionStage.LetterHandoff ? 216f : 302f;
            SetRect((RectTransform)advanceButton.transform,
                portrait ? 0f : legacyAdvanceX,
                shortPortrait ? -474f : portrait ? -356f - addedHalf : -92f,
                portrait ? 842f : 222f, shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 36f);
            SetType(advanceLabel, portrait ? 28 : 15);

            if (session.Stage == M06ReunionStage.LetterHandoff)
                PositionLetterHandoffControls();
            LayoutRescuePlanChoices();
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                Button target = CurrentFocusTarget();
                if (target != null)
                    KeepReadingFocus(target);
            }
            else
            {
                pager.Sync();
            }
        }

        private void LayoutRescuePlanChoices()
        {
            bool planning = session.Stage == M06ReunionStage.RescuePlanDecision;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                var rect = (RectTransform)choiceButtons[i].transform;
                float buttonHeight = shortPortraitLayout
                    ? PhonePrimaryControlHeight
                    : portraitLayout ? (planning ? 82f : 72f) : 36f;
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, buttonHeight);
                SetType(choiceLabels[i], portraitLayout ? (planning ? 32 : 28) : 14);
                // Fit the two lines without dropping the font size on the narrow canvas.
                choiceLabels[i].lineSpacing = portraitLayout && planning ? 0.88f : 1f;
            }

            if (!planning)
                return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            for (int i = 0; i < choiceLabels.Length; i++)
            {
                string label = M06PumpRoomReunionSession.FormatPlanLabel((M06RescuePlan)(i + 1), zh);
                int cost = portraitLayout ? label.IndexOf(zh ? '（' : '(') : -1;
                choiceLabels[i].text = cost > 0
                    ? label.Substring(0, cost).TrimEnd() + "\n" + label.Substring(cost) : label;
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
            $"{session.Stage}:{lastLetter}:{session.HasCarriedLetters}:{session.LettersHandled}:{session.SelectedShenResponse}:{submittingPlan}:{session.ConfirmedPlan}";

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
                case M06ReunionStage.VesselBriefing:
                case M06ReunionStage.ShenResponse:
                    return choiceButtons[0];
                case M06ReunionStage.PumpRoomWitnesses:
                case M06ReunionStage.OulinRetaliationTruth:
                    return advanceButton;
                case M06ReunionStage.LetterHandoff:
                    if (session.LettersHandled)
                        return advanceButton;
                    if (!session.IsLetterHandled(M06FamilyLetterRecipient.TaoJi))
                        return choiceButtons[0];
                    if (!session.IsLetterHandled(M06FamilyLetterRecipient.LedgerMiner))
                        return choiceButtons[1];
                    return choiceButtons[2];
                case M06ReunionStage.RescuePlanDecision:
                    return submittingPlan ? null : choiceButtons[0];
                default:
                    return null;
            }
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = advanceLabel.font = font;
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }
            advanceButton.gameObject.SetActive(false);
            advanceButton.interactable = false;

            switch (session.Stage)
            {
                case M06ReunionStage.VesselBriefing:
                    heading.text = Copy("m06.pump_reunion.title.reunion", zh);
                    body.text = Copy("m06.pump_reunion.reunion.opening", zh) +
                        session.FormatVesselBriefing(zh) +
                        Copy("m06.pump_reunion.reunion.after_briefing", zh);
                    ShowChoice(0, Copy("m06.pump_reunion.choice.came_for_you", zh));
                    ShowChoice(1, Copy("m06.pump_reunion.choice.wrench_names", zh));
                    ShowChoice(2, session.FormatWithdrawalOrChannelChoice(zh));
                    break;

                case M06ReunionStage.PumpRoomWitnesses:
                    heading.text = Copy("m06.pump_reunion.title.pump_crew", zh);
                    body.text = Copy("m06.pump_reunion.pump_crew.body", zh);
                    ShowAdvance(session.HasCarriedLetters && !session.LettersHandled
                        ? Copy("m06.pump_reunion.action.take_letters", zh)
                        : Copy("m06.pump_reunion.action.wait_bell", zh));
                    break;

                case M06ReunionStage.LetterHandoff:
                    heading.text = Copy("m06.pump_reunion.title.letters", zh);
                    body.text = FormatLetterScene(zh);
                    PositionLetterHandoffControls();
                    ShowChoice(0, FormatLetterChoice(M06FamilyLetterRecipient.TaoJi, zh),
                        !session.IsLetterHandled(M06FamilyLetterRecipient.TaoJi));
                    ShowChoice(1, FormatLetterChoice(M06FamilyLetterRecipient.LedgerMiner, zh),
                        !session.IsLetterHandled(M06FamilyLetterRecipient.LedgerMiner));
                    ShowChoice(2, FormatLetterChoice(M06FamilyLetterRecipient.PendingMiner, zh),
                        !session.IsLetterHandled(M06FamilyLetterRecipient.PendingMiner));
                    if (session.LettersHandled)
                        ShowAdvance(Copy("m06.pump_reunion.action.walk_out", zh));
                    break;

                case M06ReunionStage.OulinRetaliationTruth:
                    heading.text = Copy("m06.pump_reunion.title.oulin", zh);
                    body.text = Copy("m06.pump_reunion.oulin.body", zh);
                    ShowAdvance(Copy("m06.pump_reunion.action.back_to_pump", zh));
                    break;

                case M06ReunionStage.ShenResponse:
                    heading.text = Copy("m06.pump_reunion.title.at_valve", zh);
                    body.text = Copy("m06.pump_reunion.at_valve.body", zh);
                    ShowChoice(0, Copy("m06.pump_reunion.choice.ask_old_zhang", zh));
                    ShowChoice(1, Copy("m06.pump_reunion.choice.help_valve", zh));
                    ShowChoice(2, Copy("m06.pump_reunion.choice.let_her_speak", zh));
                    break;

                case M06ReunionStage.RescuePlanDecision:
                    heading.text = Copy("m06.pump_reunion.title.five_hundred", zh);
                    body.text = FormatShenReply(zh) + "\n" + Copy("m06.pump_reunion.five_hundred.body", zh);
                    string unscouted = session.FormatUnscoutedWarning(zh);
                    if (unscouted.Length > 0)
                        body.text += "\n" + unscouted;
                    ShowChoice(0, M06PumpRoomReunionSession.FormatPlanLabel(M06RescuePlan.OfficialHandover, zh), !submittingPlan);
                    ShowChoice(1, M06PumpRoomReunionSession.FormatPlanLabel(M06RescuePlan.CargoCover, zh), !submittingPlan);
                    ShowChoice(2, M06PumpRoomReunionSession.FormatPlanLabel(M06RescuePlan.MinerShutdown, zh), !submittingPlan);
                    ShowChoice(3, M06PumpRoomReunionSession.FormatPlanLabel(M06RescuePlan.ForceBreakout, zh), !submittingPlan);
                    break;

                case M06ReunionStage.Completed:
                    heading.text = Copy("m06.pump_reunion.title.decided", zh);
                    body.text = session.ConfirmedPlan.HasValue
                        ? Copy("m06.pump_reunion.decided.body", zh)
                        : string.Empty;
                    break;
            }
            LayoutRescuePlanChoices();
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            Button focusTarget = CurrentFocusTarget();
            if (focusTarget != null)
                KeepReadingFocus(focusTarget);
        }

        // The body was just written: page it, then keep focus on the next
        // control while more of the beat waits (Submit / Pad A turns the
        // page), otherwise on the scene's own control.
        // M9: copy lives in tools/localization/strings/m06_pump_reunion.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void KeepReadingFocus(Button target)
        {
            if (pager != null && pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy)
                target = pager.NextButton;
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, target);
        }

        private string FormatLetterChoice(M06FamilyLetterRecipient recipient, bool zh)
        {
            M06FamilyLetterStatus status = session.LetterDelivery.StatusFor(recipient);
            switch (recipient)
            {
                case M06FamilyLetterRecipient.TaoJi:
                    if (status == M06FamilyLetterStatus.DeliveredAndReadTwice)
                        return Copy("m06.pump_reunion.letter.tao_ji.done", zh);
                    return Copy("m06.pump_reunion.letter.tao_ji.offer", zh);
                case M06FamilyLetterRecipient.LedgerMiner:
                    if (status == M06FamilyLetterStatus.DeliveredUnread)
                        return Copy("m06.pump_reunion.letter.ledger.done", zh);
                    return Copy("m06.pump_reunion.letter.ledger.offer", zh);
                case M06FamilyLetterRecipient.PendingMiner:
                    if (status == M06FamilyLetterStatus.ReturnedPending)
                        return Copy("m06.pump_reunion.letter.pending.done", zh);
                    return Copy("m06.pump_reunion.letter.pending.offer", zh);
                default:
                    throw new ArgumentOutOfRangeException(nameof(recipient));
            }
        }

        // After a handoff only that handoff plays, so the reader does not
        // page through the opening again after every letter.
        private string FormatLetterScene(bool zh)
        {
            switch (lastLetter)
            {
                case M06FamilyLetterRecipient.TaoJi:
                    return Copy("m06.pump_reunion.letter.scene.tao_ji", zh);
                case M06FamilyLetterRecipient.LedgerMiner:
                    return Copy("m06.pump_reunion.letter.scene.ledger", zh);
                case M06FamilyLetterRecipient.PendingMiner:
                    return Copy("m06.pump_reunion.letter.scene.pending", zh);
                default:
                    return Copy("m06.pump_reunion.letter.scene.opening", zh);
            }
        }

        private void PositionLetterHandoffControls()
        {
            if (shortPortraitLayout)
            {
                ((RectTransform)choiceButtons[2].transform).anchoredPosition =
                    new Vector2(0f, -324f);
                ((RectTransform)advanceButton.transform).anchoredPosition =
                    new Vector2(0f, -474f);
                return;
            }
            if (portraitLayout)
            {
                ((RectTransform)choiceButtons[2].transform).anchoredPosition =
                    new Vector2(0f, -292f);
                ((RectTransform)advanceButton.transform).anchoredPosition =
                    new Vector2(0f, -378f);
                return;
            }
            ((RectTransform)choiceButtons[2].transform).anchoredPosition =
                new Vector2(-216f, -92f);
            ((RectTransform)advanceButton.transform).anchoredPosition =
                new Vector2(216f, -92f);
        }

        private string FormatShenReply(bool zh)
        {
            switch (session.SelectedShenResponse)
            {
                case M06ShenResponse.AskAboutMiners:
                    return Copy("m06.pump_reunion.shen_reply.ask_miners", zh);
                case M06ShenResponse.HelpRepairValve:
                    return Copy("m06.pump_reunion.shen_reply.help_valve", zh);
                case M06ShenResponse.LetHerSpeak:
                    return Copy("m06.pump_reunion.shen_reply.let_her_speak", zh);
                default:
                    return string.Empty;
            }
        }

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
        }

        private void ShowAdvance(string text)
        {
            advanceLabel.text = text;
            advanceButton.gameObject.SetActive(true);
            advanceButton.interactable = true;
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            if (index < 0 || index >= choiceButtons.Length ||
                !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            if (session.Stage == M06ReunionStage.LetterHandoff && index >= 0 && index <= 2)
            {
                if (!session.TryDeliverCarriedLetter((M06FamilyLetterRecipient)index))
                    throw new InvalidOperationException(
                        "Unable to record the current M06 family-letter handoff.");
                lastLetter = (M06FamilyLetterRecipient)index;
                Refresh();
                return;
            }

            if (session.Stage == M06ReunionStage.VesselBriefing && index >= 0 && index <= 2)
            {
                session.AnswerVesselBriefing((M06ReunionGreeting)index);
                Refresh();
                return;
            }

            if (session.Stage == M06ReunionStage.ShenResponse && index >= 0 && index <= 2)
            {
                session.RespondToShen((M06ShenResponse)(index + 1));
                Refresh();
                return;
            }

            if (session.Stage == M06ReunionStage.RescuePlanDecision && !submittingPlan && index >= 0 && index <= 3)
            {
                M06RescuePlan plan = (M06RescuePlan)(index + 1);
                submittingPlan = true;
                Refresh();
                try
                {
                    onPlanConfirmed?.Invoke(plan);
                    if (session.Stage == M06ReunionStage.Completed)
                        onPlanConfirmed = null;
                }
                finally
                {
                    submittingPlan = false;
                    if (!disposed) Refresh();
                }
            }
        }

        private void HandleAdvanceClick()
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            if (!advanceButton.IsActive() || !advanceButton.IsInteractable())
                return;

            switch (session.Stage)
            {
                case M06ReunionStage.PumpRoomWitnesses:
                    session.WitnessPumpRoomAndInspection();
                    Refresh();
                    break;
                case M06ReunionStage.LetterHandoff:
                    if (session.ContinueAfterLetterHandoff())
                        Refresh();
                    break;
                case M06ReunionStage.OulinRetaliationTruth:
                    session.HearOulinRetaliationTruth();
                    Refresh();
                    break;
            }
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || heading == null || body == null ||
                advanceButton == null || advanceLabel == null ||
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
            onPlanConfirmed = null;
            RpgUiLocalization.Changed -= Refresh;
            if (advanceButton != null) advanceButton.onClick.RemoveAllListeners();
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
