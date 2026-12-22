using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for RC-01 ("砚叔的两个家").
    /// Steps through the 3 ferry clues, Chen Yan's identity confrontation,
    /// order-sensitive interviews with Lin Su and Qiuniang, and the three-way
    /// roster decision with retry-safe Makinom persistence and ZH/EN support.
    /// </summary>
    public sealed class RC01ChenYanView : IDisposable, IRpgCampaignStopView
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly RC01ChenYanSession session;
        private Action<RC01ChenYanOutcome> onOutcomeSubmitted;
        private Action onDeferred;
        private Func<RC01RegistrationPrompt> registrationPrompt;
        private Func<RC01Household, bool, bool> recordHouseholdConsent;
        private Func<RC01Registrar, bool> recordAuthorityApproval;
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;
        private bool? portraitLayout;
        private bool largerRegistrationLayout;
        private bool shorterCaseLayout;
        private float viewportAspect;
        // The ferry detail the player last came across (presentation only:
        // the session owns which clues are found).
        private RC01FerryClues lastClue = RC01FerryClues.None;

        internal Action LeaveAfterReading { get; set; }
        public Button ReturnToFerryButton => choiceButtons[0];
        public RC01ChenYanSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button WristScarButton => choiceButtons[0];
        public Button DoughTuneButton => choiceButtons[1];
        public Button ShrineTabletButton => choiceButtons[2];
        public Button ConfrontButton => choiceButtons[0];
        public Button TalkLinSuButton => choiceButtons[0];
        public Button TalkQiuniangButton => choiceButtons[1];
        public Button RestoreLivingButton => choiceButtons[0];
        public Button KeepDeadButton => choiceButtons[1];
        public Button NewReturneeNameButton => choiceButtons[2];
        public Button ConfirmChenYanButton => choiceButtons[0];
        public Button RecheckRegistrationButton => choiceButtons[0];
        public Button DeferButton => choiceButtons[1];
        public Button RegistrationAgreeButton => choiceButtons[0];
        public Button RegistrationDeclineButton => choiceButtons[1];
        public Button RegistrationDeferButton => choiceButtons[2];
        public Button RegistrarYiLeiButton => choiceButtons[0];
        public Button RegistrarHanQiaoButton => choiceButtons[1];
        public RC01RegistrationPrompt CurrentRegistrationPrompt =>
            registrationPrompt != null ? registrationPrompt() : RC01RegistrationPrompt.Unavailable;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public RC01ChenYanView(
            Transform parent,
            RC01ChenYanSession session,
            Action<RC01ChenYanOutcome> onOutcomeSubmitted,
            Action onDeferred = null,
            Func<RC01RegistrationPrompt> registrationPrompt = null,
            Func<RC01Household, bool, bool> recordHouseholdConsent = null,
            Func<RC01Registrar, bool> recordAuthorityApproval = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onOutcomeSubmitted = onOutcomeSubmitted ??
                throw new ArgumentNullException(nameof(onOutcomeSubmitted));
            this.onDeferred = onDeferred;
            this.registrationPrompt = registrationPrompt;
            this.recordHouseholdConsent = recordHouseholdConsent;
            this.recordAuthorityApproval = recordAuthorityApproval;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC01 chen yan canvas", 145).gameObject;

            var holder = new GameObject("RC01 chen yan bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "RC01 chen yan border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC01 chen yan backing",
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
                    panel, "RC01 chen yan choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The case is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Uncle Yan", "砚叔", "Chen Yan", "陈砚", "Qiuniang", "秋娘", "Lin Su", "林素");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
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
            viewportAspect = aspect;
            bool portrait = aspect <= 0.60f;
            bool large = portrait && session.Stage == RC01InvestigationStage.AwaitingRegistration;
            bool shortCase = portrait && !large && aspect >= 0.50f;
            if (portraitLayout == portrait && largerRegistrationLayout == large &&
                shorterCaseLayout == shortCase)
                return;
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading;
            portraitLayout = portrait;
            largerRegistrationLayout = large;
            shorterCaseLayout = shortCase;

            float height = large ? 1120f : shortCase ? 1000f : portrait ? 780f : 256f;
            float caseLift = shortCase ? 110f : 0f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? height * 0.5f + 10f : 138f);

            SetRect(heading.rectTransform, 0f, large ? 512f : portrait ? 342f + caseLift : 102f, 842f,
                large ? 70f : portrait ? 56f : 28f);
            SetType(heading, large ? 42 : portrait ? 32 : 19);
            heading.resizeTextForBestFit = !large;

            SetRect(body.rectTransform, 0f, large ? 270f : portrait ? 136f + caseLift : 38f, 842f,
                large ? 380f : portrait ? 320f : 88f);
            SetType(body, large ? 38 : portrait ? 29 : 15);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                float x = portrait ? 0f : (-282f + 282f * i);
                float y = large ? -128f - 150f * i : shortCase ? -72f - 144f * i
                    : portrait ? -138f - 86f * i : -72f;
                SetRect((RectTransform)choiceButtons[i].transform, x, y,
                    portrait ? 842f : 272f, large || shortCase ? 132f : portrait ? 72f : 38f);
                SetType(choiceLabels[i], large ? 38 : portrait ? 28 : 13);
                choiceLabels[i].resizeTextForBestFit = !large;
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? (large ? new Vector2(196f, 132f) : new Vector2(180f, shortCase ? 132f : 72f)) : new Vector2(64f, 26f);
            SetType(nextLabel, large ? 38 : portrait ? 30 : 14);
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
            $"{session.Stage}:{lastClue}:{session.LinSuTalked}:{session.QiuniangTalked}:{session.Atmosphere}:{session.SelectedOutcome}:{CurrentRegistrationPrompt}:{session.CompletedRecord?.Outcome}:{LeaveAfterReading != null}:{submitting}";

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
            // Registration is reached inside the ferry view. Reflow on its
            // state transition without changing any other portrait scene.
            if (portraitLayout == true)
                LayoutForViewportAspect(viewportAspect);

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
            switch (session.Stage)
            {
                case RC01InvestigationStage.FerryClues:
                    heading.text = Copy("rc01.chen_yan.title.ferry", zh);
                    body.text = lastClue != RC01FerryClues.None
                        ? ClueScene(lastClue, zh)
                        : Copy("rc01.chen_yan.ferry.body", zh);
                    ShowChoice(0, Copy("rc01.chen_yan.choice.firewood", zh),
                        (session.CluesFound & RC01FerryClues.WristScar) == 0);
                    ShowChoice(1, Copy("rc01.chen_yan.choice.close_stall", zh),
                        (session.CluesFound & RC01FerryClues.DoughHumTune) == 0);
                    ShowChoice(2, Copy("rc01.chen_yan.choice.shrine", zh),
                        (session.CluesFound & RC01FerryClues.BlankShrineTablet) == 0);
                    shouldFocus = true;
                    break;

                case RC01InvestigationStage.IdentityConfrontation:
                    heading.text = Copy("rc01.chen_yan.title.ferry_bank", zh);
                    body.text = (lastClue != RC01FerryClues.None ? ClueScene(lastClue, zh) + "\n" : string.Empty) + Copy("rc01.chen_yan.confront.body", zh);
                    ShowChoice(0, Copy("rc01.chen_yan.choice.lay_out_clues", zh));
                    shouldFocus = true;
                    break;

                case RC01InvestigationStage.TwoHomesTalk:
                    heading.text = Copy("rc01.chen_yan.title.two_homes", zh);
                    if (!session.LinSuTalked && !session.QiuniangTalked)
                    {
                        body.text = Copy("rc01.chen_yan.two_homes.body", zh);
                    }
                    else if (session.Atmosphere == RC01TalkAtmosphere.GuardedWithQiuniang)
                    {
                        body.text = LinSuScene(zh, false);
                    }
                    else
                    {
                        body.text = QiuniangScene(zh, false);
                    }
                    ShowChoice(0, Copy("rc01.chen_yan.choice.talk_lin_su", zh), !session.LinSuTalked);
                    ShowChoice(1, Copy("rc01.chen_yan.choice.talk_qiuniang", zh), !session.QiuniangTalked);
                    shouldFocus = true;
                    break;

                case RC01InvestigationStage.RosterDecision:
                    heading.text = Copy("rc01.chen_yan.title.roster", zh);
                    string secondTalk = session.Atmosphere == RC01TalkAtmosphere.GuardedWithQiuniang
                        ? QiuniangScene(zh, true) + "\n"
                        : session.Atmosphere == RC01TalkAtmosphere.CalmWithLinSu
                            ? LinSuScene(zh, true) + "\n"
                            : string.Empty;
                    body.text = secondTalk + Copy("rc01.chen_yan.decision.body", zh);
                    ShowChoice(0, RpgChoiceConsequences.Label(Copy("rc01.chen_yan.choice.restore", zh), Copy("rc01.chen_yan.choice.restore_cost", zh), zh), !submitting);
                    ShowChoice(1, RpgChoiceConsequences.Label(Copy("rc01.chen_yan.choice.keep_dead", zh), Copy("rc01.chen_yan.choice.keep_dead_cost", zh), zh), !submitting);
                    ShowChoice(2, Copy("rc01.chen_yan.choice.new_name", zh), !submitting);
                    if (!submitting) shouldFocus = true;
                    break;

                case RC01InvestigationStage.ChenYanConsent:
                    heading.text = Copy("rc01.chen_yan.title.consent", zh);
                    string selectedPath = session.SelectedOutcome == RC01ChenYanOutcome.RestoreLivingName
                        ? Copy("rc01.chen_yan.consent.path.restore", zh)
                        : session.SelectedOutcome == RC01ChenYanOutcome.KeepMarkedDead
                            ? Copy("rc01.chen_yan.consent.path.keep_dead", zh)
                            : Copy("rc01.chen_yan.consent.path.new_name", zh);
                    body.text = string.Format(Copy("rc01.chen_yan.consent.body", zh), selectedPath);
                    ShowChoice(0, Copy("rc01.chen_yan.choice.agrees", zh), !submitting);
                    ShowChoice(1, Copy("rc01.chen_yan.choice.not_yet", zh), !submitting);
                    shouldFocus = true;
                    break;

                case RC01InvestigationStage.AwaitingRegistration:
                    RefreshRegistrationPrompt(zh);
                    shouldFocus = true;
                    break;

                case RC01InvestigationStage.Completed:
                    heading.text = Copy("rc01.chen_yan.title.roster_end", zh);
                    RC01ChenYanOutcome? chosen = session.CompletedRecord.HasValue
                        ? session.CompletedRecord.Value.Outcome
                        : (RC01ChenYanOutcome?)null;
                    string entry = chosen == RC01ChenYanOutcome.RestoreLivingName
                        ? Copy("rc01.chen_yan.ending.entry.restore", zh)
                        : chosen == RC01ChenYanOutcome.IssueNewReturneeName
                            ? Copy("rc01.chen_yan.ending.entry.new_name", zh)
                            : Copy("rc01.chen_yan.ending.entry.keep_dead", zh);
                    body.text = Copy("rc01.chen_yan.ending.nod", zh) + entry;
                    if (LeaveAfterReading != null)
                    {
                        ShowChoice(0, Copy("rc01.chen_yan.choice.back_to_ferry", zh));
                        shouldFocus = true;
                    }
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (shouldFocus)
                FocusFirstInteractable();
        }

        private static string ClueScene(RC01FerryClues clue, bool zh)
        {
            switch (clue)
            {
                case RC01FerryClues.WristScar:
                    return Copy("rc01.chen_yan.clue.wrist_scar", zh);
                case RC01FerryClues.DoughHumTune:
                    return Copy("rc01.chen_yan.clue.dough_tune", zh);
                default:
                    return Copy("rc01.chen_yan.clue.shrine_tablet", zh);
            }
        }

        // Lin Su's side. Heard first, she sends the half-stitched sole back
        // with you; heard second, the flatbread has already told her he is safe.
        private static string LinSuScene(bool zh, bool afterQiuniang)
        {
            string arrival = afterQiuniang
                ? Copy("rc01.chen_yan.lin_su.arrival_after", zh)
                : Copy("rc01.chen_yan.lin_su.arrival_first", zh);
            string talk = Copy("rc01.chen_yan.lin_su.talk", zh);
            string close = afterQiuniang
                ? Copy("rc01.chen_yan.lin_su.close_after", zh)
                : Copy("rc01.chen_yan.lin_su.close_first", zh);
            return arrival + talk + close;
        }

        // Qiuniang's side. Heard first, she still sends you off with
        // flatbread; heard after Lin Su, the shoe sole puts her on guard.
        private static string QiuniangScene(bool zh, bool afterLinSu)
        {
            string arrival = afterLinSu
                ? Copy("rc01.chen_yan.qiuniang.arrival_after", zh)
                : Copy("rc01.chen_yan.qiuniang.arrival_first", zh);
            string talk = Copy("rc01.chen_yan.qiuniang.talk", zh);
            string close = afterLinSu
                ? Copy("rc01.chen_yan.qiuniang.close_after", zh)
                : Copy("rc01.chen_yan.qiuniang.close_first", zh);
            return arrival + talk + close;
        }

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void RefreshRegistrationPrompt(bool zh)
        {
            heading.text = Copy("rc01.chen_yan.title.on_hold", zh);
            if (registrationPrompt == null || recordHouseholdConsent == null ||
                recordAuthorityApproval == null)
            {
                body.text = Copy("rc01.chen_yan.on_hold.body", zh);
                ShowChoice(0, Copy("rc01.chen_yan.choice.check_again", zh), !submitting);
                ShowChoice(1, Copy("rc01.chen_yan.choice.come_back_later", zh), !submitting);
                return;
            }

            string selectedPath = session.SelectedOutcome == RC01ChenYanOutcome.RestoreLivingName
                ? Copy("rc01.chen_yan.consent.path.restore", zh)
                : Copy("rc01.chen_yan.consent.path.new_name", zh);
            switch (registrationPrompt())
            {
                case RC01RegistrationPrompt.LinSuConsent:
                    body.text = string.Format(Copy("rc01.chen_yan.registration.lin_su.body", zh), selectedPath);
                    // The answer is Lin Su's own; Chen Yan already nodded.
                    ShowChoice(0, Copy("rc01.chen_yan.choice.lin_su_agrees", zh), !submitting);
                    ShowChoice(1, Copy("rc01.chen_yan.choice.decline", zh), !submitting);
                    ShowChoice(2, Copy("rc01.chen_yan.choice.come_back_later", zh), !submitting);
                    break;
                case RC01RegistrationPrompt.QiuniangConsent:
                    body.text = string.Format(Copy("rc01.chen_yan.registration.qiuniang.body", zh), selectedPath);
                    ShowChoice(0, Copy("rc01.chen_yan.choice.qiuniang_agrees", zh), !submitting);
                    ShowChoice(1, Copy("rc01.chen_yan.choice.decline", zh), !submitting);
                    ShowChoice(2, Copy("rc01.chen_yan.choice.come_back_later", zh), !submitting);
                    break;
                case RC01RegistrationPrompt.AuthorityApproval:
                    body.text = string.Format(Copy("rc01.chen_yan.registration.authority.body", zh), selectedPath);
                    ShowChoice(0, Copy("rc01.chen_yan.choice.authority.yi_lei", zh), !submitting);
                    ShowChoice(1, Copy("rc01.chen_yan.choice.authority.han_qiao", zh), !submitting);
                    ShowChoice(2, Copy("rc01.chen_yan.choice.come_back_later", zh), !submitting);
                    break;
                case RC01RegistrationPrompt.Refused:
                    body.text = Copy("rc01.chen_yan.registration.refused.body", zh);
                    ShowChoice(2, Copy("rc01.chen_yan.choice.come_back_later", zh), !submitting);
                    break;
                case RC01RegistrationPrompt.Approved:
                    body.text = Copy("rc01.chen_yan.registration.approved.body", zh);
                    ShowChoice(0, Copy("rc01.chen_yan.choice.check_again", zh), !submitting);
                    ShowChoice(1, Copy("rc01.chen_yan.choice.come_back_later", zh), !submitting);
                    break;
                default:
                    body.text = Copy("rc01.chen_yan.on_hold.body", zh);
                    ShowChoice(1, Copy("rc01.chen_yan.choice.come_back_later", zh), !submitting);
                    break;
            }
        }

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
            if (submitting || !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Stage)
            {
                case RC01InvestigationStage.FerryClues:
                    RC01FerryClues clue = index == 0
                        ? RC01FerryClues.WristScar
                        : index == 1
                            ? RC01FerryClues.DoughHumTune
                            : RC01FerryClues.BlankShrineTablet;
                    if (session.TryObserveClue(clue))
                    {
                        lastClue = clue;
                        Refresh();
                    }
                    break;

                case RC01InvestigationStage.IdentityConfrontation:
                    if (index == 0 && session.TryConfrontAtFerry()) Refresh();
                    break;

                case RC01InvestigationStage.TwoHomesTalk:
                    if (index == 0 && session.TryTalkToLinSu()) Refresh();
                    else if (index == 1 && session.TryTalkToQiuniang()) Refresh();
                    break;

                case RC01InvestigationStage.Completed:
                    if (index == 0 && !pager.IsReading) LeaveAfterReading?.Invoke();
                    break;

                case RC01InvestigationStage.RosterDecision:
                    var outcome = (RC01ChenYanOutcome)(index + 1);
                    if (session.TrySelectOutcome(outcome))
                        Refresh();
                    break;

                case RC01InvestigationStage.ChenYanConsent:
                    if (index == 0 && session.SelectedOutcome.HasValue)
                        SubmitSelectedOutcome();
                    else if (index == 1)
                        onDeferred?.Invoke();
                    break;

                case RC01InvestigationStage.AwaitingRegistration:
                    HandleRegistrationChoice(index);
                    break;
            }
        }

        private void HandleRegistrationChoice(int index)
        {
            if (registrationPrompt == null || recordHouseholdConsent == null ||
                recordAuthorityApproval == null)
            {
                if (index == 0) SubmitSelectedOutcome();
                else if (index == 1) onDeferred?.Invoke();
                return;
            }

            switch (registrationPrompt())
            {
                case RC01RegistrationPrompt.LinSuConsent:
                    if (index == 0) recordHouseholdConsent(RC01Household.LinSu, true);
                    else if (index == 1) recordHouseholdConsent(RC01Household.LinSu, false);
                    else if (index == 2) onDeferred?.Invoke();
                    if (!disposed) Refresh();
                    break;
                case RC01RegistrationPrompt.QiuniangConsent:
                    if (index == 0) recordHouseholdConsent(RC01Household.Qiuniang, true);
                    else if (index == 1) recordHouseholdConsent(RC01Household.Qiuniang, false);
                    else if (index == 2) onDeferred?.Invoke();
                    if (!disposed) Refresh();
                    break;
                case RC01RegistrationPrompt.AuthorityApproval:
                    if (index == 0) recordAuthorityApproval(RC01Registrar.YiLei);
                    else if (index == 1) recordAuthorityApproval(RC01Registrar.HanQiao);
                    else if (index == 2) onDeferred?.Invoke();
                    if (!disposed) Refresh();
                    break;
                case RC01RegistrationPrompt.Approved:
                    if (index == 0) SubmitSelectedOutcome();
                    else if (index == 1) onDeferred?.Invoke();
                    break;
                case RC01RegistrationPrompt.Refused:
                case RC01RegistrationPrompt.Unavailable:
                    if (index == 1 || index == 2) onDeferred?.Invoke();
                    break;
            }
        }

        private void SubmitSelectedOutcome()
        {
            if (submitting || !session.SelectedOutcome.HasValue)
                return;

            submitting = true;
            Refresh();
            try
            {
                onOutcomeSubmitted?.Invoke(session.SelectedOutcome.Value);
                if (session.IsResolved)
                    onOutcomeSubmitted = null;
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
            LeaveAfterReading = null;
            onOutcomeSubmitted = null;
            onDeferred = null;
            registrationPrompt = null;
            recordHouseholdConsent = null;
            recordAuthorityApproval = null;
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
