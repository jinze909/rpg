using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M10 ("镜湾会盟").
    /// Steps through the third world notice ("桥在我在"), three-record spelling
    /// reconciliation (re-queueable without soft-lock), battle-report copy
    /// verification before Han Qiao's ledger choice, supply contract signing,
    /// and the Huilan Pass bell-tower seizure turn with ZH/EN localization.
    /// </summary>
    public sealed class M10AssemblyView : IDisposable, IRpgCampaignStopView
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly M10AssemblySession session;
        private readonly Func<bool> threeRecordsMatched;
        private readonly Func<bool> matchedAtBench;
        private readonly Func<bool> carriesM02BattleReport;
        private readonly Func<bool> rc02LeverageWeakened;
        private readonly Func<bool> rc05NeedsSupplyContract;
        private readonly Func<M10RosterEvidence> rosterEvidence;
        // SCENE_SCRIPT_M10 三·开口: Han Qiao speaks first only when the M00
        // roll call was answered on the third call (identity_reveal).
        private readonly Func<bool> waitedForThirdCall;
        // SCENE_SCRIPT_M10 四·鲁斯 / 四·账册 / 四·易达: who sits across the
        // supply table and what lies on it come from the saved M07 night.
        private readonly Func<M07ExtractionRecord?> extractionNight;
        private Action onCommitRequested;
        private bool submitting;
        private bool commitNotConfirmed;
        private const float PhonePrimaryControlHeight = 136f;

        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool disposed;
        private string lastRenderedPassageKey;
        private bool restoringFinishedPager;
        private RpgDialoguePager pager;
        private readonly Func<string, int> readFacts;
        private Text nextLabel;

        public M10AssemblySession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the assembly's narration a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button ObserveNoticeButton => choiceButtons[0];
        public Button ReconcileRecordsButton => choiceButtons[0];
        public Button PresentM02CopyButton => choiceButtons[0];
        public Button RetrieveArchiveCopyButton => choiceButtons[1];
        public Button PublishDraftButton => choiceButtons[0];
        public Button TradeForConcessionsButton => choiceButtons[1];
        public Button KeepConfidentialButton => choiceButtons[2];
        public Button SignFullCoverageButton => choiceButtons[0];
        public Button RecordPartialGapButton => choiceButtons[1];
        public Button HearBellTowerReportButton => choiceButtons[0];
        public Button ConfirmAssemblyButton => choiceButtons[0];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M10AssemblyView(
            Transform parent,
            M10AssemblySession session,
            Func<bool> threeRecordsMatched,
            Func<bool> carriesM02BattleReport,
            Func<bool> rc02LeverageWeakened,
            Func<bool> rc05NeedsSupplyContract,
            Action onCommitRequested,
            Func<bool> matchedAtBench = null,
            Func<M10RosterEvidence> rosterEvidence = null,
            Func<bool> waitedForThirdCall = null,
            Func<M07ExtractionRecord?> extractionNight = null,
            Func<string, int> readFacts = null)
        {
            this.readFacts = readFacts;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.threeRecordsMatched = threeRecordsMatched ??
                throw new ArgumentNullException(nameof(threeRecordsMatched));
            this.carriesM02BattleReport = carriesM02BattleReport ??
                throw new ArgumentNullException(nameof(carriesM02BattleReport));
            this.rc02LeverageWeakened = rc02LeverageWeakened ??
                throw new ArgumentNullException(nameof(rc02LeverageWeakened));
            this.rc05NeedsSupplyContract = rc05NeedsSupplyContract ??
                throw new ArgumentNullException(nameof(rc05NeedsSupplyContract));
            this.onCommitRequested = onCommitRequested ??
                throw new ArgumentNullException(nameof(onCommitRequested));
            this.matchedAtBench = matchedAtBench;
            this.rosterEvidence = rosterEvidence;
            this.waitedForThirdCall = waitedForThirdCall;
            this.extractionNight = extractionNight;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M10 assembly canvas", 150).gameObject;

            var holder = new GameObject("M10 assembly bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M10 assembly border",
                new Vector2(904f, 256f), new Color(0.66f, 0.58f, 0.43f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M10 assembly backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 22f), new Vector2(842f, 120f), ink);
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
                    panel, "M10 assembly choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The assembly is read a page at a time at the body's own size
            // (no best-fit shrinking); the choices wait for the last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Yi Lei", "伊蕾", "Han Qiao", "韩峤", "Sailor", "跑船的人");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            // Keep the original 88px reading area and reserve the extra
            // 32px below it for the next-page control, above the choices.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);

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
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool keepFinished = lastRenderedPassageKey != null && pager != null && !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            // Taller portrait rows grow upward, preserving the footer and lower border.
            // Short 16:9 phones (320x568) expand the pager footer and choice rows to 44px+.
            const float addedPortraitHalf = 90f;
            float height = shortPortrait ? 1004f : portrait ? 760f + 2f * addedPortraitHalf : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f,
                shortPortrait ? 512f : portrait ? 390f + addedPortraitHalf : 138f);

            SetRect(heading.rectTransform, 0f,
                shortPortrait ? 454f : portrait ? 332f + addedPortraitHalf : 102f,
                842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 144f + addedPortraitHalf : 22f,
                842f, shortPortrait ? 360f : portrait ? 296f : 120f);
            SetType(body, portrait ? 29 : 15);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                float x = portrait ? 0f : (-282f + 282f * i);
                float y = shortPortrait ? (-54f - 150f * i) : portrait ? (-54f - 146f * i) : -72f;
                SetRect((RectTransform)choiceButtons[i].transform, x, y,
                    portrait ? 842f : 272f,
                    shortPortrait ? PhonePrimaryControlHeight : portrait ? 132f : 38f);
                SetType(choiceLabels[i], ChoiceFontSize);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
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

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;
            string passageKey = CurrentPassageKey();
            bool keepFinished = lastRenderedPassageKey == passageKey && pager != null && !pager.IsReading;
            bool shouldFocus = false;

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

            switch (session.Phase)
            {
                case M10AssemblyPhase.NoticeAndArrival:
                    heading.text = Copy("m10.assembly.title.north", zh);
                    body.text = Copy("m10.assembly.north.body", zh);
                    ShowChoice(0, Copy("m10.assembly.choice.land", zh));
                    shouldFocus = true;
                    break;

                case M10AssemblyPhase.ThreeRecordReconciliation:
                    heading.text = Copy("m10.assembly.title.one_name", zh);
                    body.text = session.HadReconciliationDelay
                        ? Copy("m10.assembly.one_name.delay", zh)
                        : ComposeReconciliationBody(
                            Copy("m10.assembly.one_name.body", zh), CurrentRosterEvidence(), zh,
                            pager?.Speakers);
                    // On the quay the names were already matched at Yi Lei's
                    // bench, so the hall asks for that line, not a second match.
                    ShowChoice(0, Copy(!session.HadReconciliationDelay &&
                            matchedAtBench != null && matchedAtBench()
                        ? "m10.assembly.choice.hand_matched"
                        : "m10.assembly.choice.match_names", zh));
                    shouldFocus = true;
                    break;

                case M10AssemblyPhase.HanQiaoConfrontation:
                    heading.text = Copy("m10.assembly.title.corridor", zh);
                    if (!session.BattleReportSource.HasValue)
                    {
                        bool carriesCopy = carriesM02BattleReport();
                        body.text = Copy("m10.assembly.corridor.opening", zh) +
                            (waitedForThirdCall != null && waitedForThirdCall()
                                ? Copy("m10.assembly.corridor.waited_three", zh)
                                : string.Empty) +
                            (carriesCopy
                                ? Copy("m10.assembly.corridor.carries_copy", zh)
                                : Copy("m10.assembly.corridor.no_copy", zh));
                        if (carriesCopy)
                            ShowChoice(0, Copy("m10.assembly.choice.lay_copy", zh));
                        ShowChoice(1, Copy("m10.assembly.choice.press_cable", zh));
                    }
                    else
                    {
                        string leverageNote = rc02LeverageWeakened()
                            ? Copy("m10.assembly.corridor.leverage_weakened", zh)
                            : string.Empty;
                        string copyLine = session.BattleReportSource == M10BattleReportSource.RetrievedFromHanArchive
                            ? Copy("m10.assembly.corridor.retrieved_copy", zh)
                            : Copy("m10.assembly.corridor.laid_copy", zh);
                        body.text = leverageNote + copyLine + Copy("m10.assembly.corridor.ledger", zh);
                        ShowChoice(0, RpgChoiceConsequences.Label(Copy("m10.assembly.choice.publish", zh),
                                Copy("m10.assembly.choice.publish_cost", zh), zh));
                        ShowChoice(1, Copy("m10.assembly.choice.trade", zh));
                        ShowChoice(2, RpgChoiceConsequences.Label(Copy("m10.assembly.choice.keep_secret", zh),
                                Copy("m10.assembly.choice.keep_secret_cost", zh), zh));
                    }
                    shouldFocus = true;
                    break;

                case M10AssemblyPhase.SupplyContractTable:
                    heading.text = Copy("m10.assembly.title.supply_contract", zh);
                    string rc05Note = rc05NeedsSupplyContract()
                        ? Copy("m10.assembly.supply.rc05_note", zh)
                        // RC-05 let them keep smuggling: "Han Qiao's trade and
                        // taxes suffer" is felt here. The contract terms stay.
                        : (CurrentRosterEvidence() & M10RosterEvidence.RC05EmptyWitnessBench) != 0
                            ? Copy("m10.assembly.supply.rc05_untaxed", zh)
                            : string.Empty;
                    body.text = SupplyTable(Copy("m10.assembly.supply.body", zh),
                        extractionNight?.Invoke(), zh) + rc05Note;
                    ShowChoice(0, Copy("m10.assembly.choice.sign_contract", zh));
                    ShowChoice(1, Copy("m10.assembly.choice.sign_covered", zh));
                    shouldFocus = true;
                    break;

                case M10AssemblyPhase.BellTowerTurn:
                    heading.text = Copy("m10.assembly.title.bell_tower", zh);
                    if (!session.BellTowerSeizureHeard)
                    {
                        string echoes = RegionalEchoes(readFacts, zh);
                        // The news from the roads comes in at the contract
                        // table, not from Huilan: keep the table's heading
                        // over it, and over the sailor who bursts in while
                        // the ink is still wet.
                        if (echoes.Length > 0)
                            heading.text = Copy("m10.assembly.title.supply_contract", zh);
                        body.text = echoes + Copy("m10.assembly.bell_tower.sailor_arrives", zh);
                        ShowChoice(0, Copy("m10.assembly.choice.slow_down", zh));
                        shouldFocus = true;
                    }
                    else
                    {
                        body.text = commitNotConfirmed
                            ? Copy("m10.assembly.bell_tower.not_confirmed", zh)
                            : Copy("m10.assembly.bell_tower.seized", zh);
                        string confirmLabel = commitNotConfirmed
                            ? Copy("m10.assembly.action.retry_confirm", zh)
                            : Copy("m10.assembly.action.set_out", zh);
                        ShowChoice(0, confirmLabel, !submitting);
                        shouldFocus = !submitting;
                    }
                    break;

                case M10AssemblyPhase.Completed:
                    heading.text = Copy("m10.assembly.title.assembly", zh);
                    body.text = Copy("m10.assembly.assembly.completed", zh);
                    break;
            }
            lastRenderedPassageKey = passageKey;
            if (pager != null)
            {
                pager.Sync();
                if (keepFinished)
                    RestoreFinishedPager();
            }
            if (shouldFocus)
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

        /// <summary>
        /// SCENE_SCRIPT_M10 四: after the debts are laid out and before the
        /// terms are written, the table shows what M07 left. Rus fled: his
        /// agent bids lowest. Rus arrested: his clerk is summoned. The saved
        /// ledger goes to the inspectors (whole, or the burned pages). Yi Da
        /// testifies only if he left Red Salt with you or the inspectors;
        /// left behind, his seat is empty. With no M07 record, nothing is added.
        /// </summary>
        internal static string SupplyTable(string body, M07ExtractionRecord? night, bool zh)
        {
            if (!night.HasValue)
                return body;
            M07ExtractionRecord record = night.Value;
            var lines = new System.Text.StringBuilder();
            bool agent = record.RusFate == M07RusFate.Fled;
            if (agent)
                lines.Append(Copy("m10.assembly.supply.rus_agent", zh));
            else if (record.RusFate == M07RusFate.Arrested)
                lines.Append(Copy("m10.assembly.supply.rus_clerk", zh));
            lines.Append(Copy(record.LedgerState == M07LedgerState.Preserved
                ? "m10.assembly.supply.ledger_whole"
                : "m10.assembly.supply.ledger_burned", zh));
            bool testified = record.YidaChoice != M07YidaChoice.LeaveBehind;
            lines.Append(Copy(record.YidaChoice == M07YidaChoice.TakeAlong
                ? "m10.assembly.supply.yida_took"
                : record.YidaChoice == M07YidaChoice.HandToInspector
                    ? "m10.assembly.supply.yida_inspector"
                    : "m10.assembly.supply.yida_absent", zh));
            if (agent && testified)
                lines.Append(Copy("m10.assembly.supply.agent_folds", zh));
            int terms = body.LastIndexOf('\n');
            return terms < 0
                ? body + "\n" + lines.ToString().TrimEnd('\n')
                : body.Substring(0, terms + 1) + lines + body.Substring(terms + 1);
        }

        private string CurrentPassageKey() =>
            $"{(int)session.Phase}:{(session.HadReconciliationDelay ? 1 : 0)}:" +
            $"{(session.BattleReportSource.HasValue ? (int)session.BattleReportSource.Value : -1)}:" +
            $"{(carriesM02BattleReport() ? 1 : 0)}:{(rc02LeverageWeakened() ? 1 : 0)}:{(rc05NeedsSupplyContract() ? 1 : 0)}:" +
            $"{(session.BellTowerSeizureHeard ? 1 : 0)}:{(commitNotConfirmed ? 1 : 0)}:" +
            $"{(int)CurrentRosterEvidence()}";

        private M10RosterEvidence CurrentRosterEvidence() =>
            rosterEvidence != null ? rosterEvidence() : M10RosterEvidence.None;

        /// <summary>
        /// SCENE_SCRIPT_M10.md 一·补: the roster-case records the player
        /// actually settled go on Yi Lei's table right after her
        /// death-certificate line, one per line, with a lead-in only when
        /// something from RC-01/03/04 is laid down. The witness-bench line
        /// (RC-05) stands on its own. Nothing settled leaves the body as is.
        /// </summary>
        public static string ComposeReconciliationBody(
            string body, M10RosterEvidence evidence, bool chinese,
            System.Collections.Generic.ICollection<string> speakers)
        {
            body = body ?? string.Empty;
            var lines = new System.Collections.Generic.List<string>();
            if ((evidence & M10RosterEvidence.OnYiLeisTable) != M10RosterEvidence.None)
                lines.Add(Copy("m10.assembly.one_name.evidence_lead", chinese));
            if ((evidence & M10RosterEvidence.RC01RestoredName) != 0)
                lines.Add(Copy("m10.assembly.one_name.rc01_restored", chinese));
            else if ((evidence & M10RosterEvidence.RC01NewName) != 0)
                lines.Add(Copy("m10.assembly.one_name.rc01_new_name", chinese));
            if ((evidence & M10RosterEvidence.RC03RevisedCharter) != 0)
                lines.Add(Copy("m10.assembly.one_name.rc03_charter", chinese));
            if ((evidence & M10RosterEvidence.RC04DingYueStatement) != 0)
                lines.Add(Copy("m10.assembly.one_name.rc04_statement", chinese));
            if ((evidence & M10RosterEvidence.RC05EmptyWitnessBench) != 0)
                lines.Add(Copy("m10.assembly.one_name.rc05_empty_bench", chinese));
            else if ((evidence & M10RosterEvidence.RC05CountedUnderLuJun) != 0)
                lines.Add(Copy("m10.assembly.one_name.rc05_enlisted", chinese));
            if (lines.Count == 0)
                return body;

            // After the first spoken line (Yi Lei: the death certificate),
            // before the registry desk turns someone back.
            string[] paragraphs = body.Split('\n');
            int at = paragraphs.Length;
            for (int i = 0; i < paragraphs.Length; i++)
            {
                if (RpgDialoguePager.SpeakerOf(paragraphs[i], speakers) != null)
                {
                    at = i + 1;
                    break;
                }
            }
            var composed = new System.Collections.Generic.List<string>(paragraphs);
            composed.InsertRange(at, lines);
            return string.Join("\n", composed);
        }

        // M9: copy lives in tools/localization/strings/m10_assembly.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private int ChoiceFontSize => !portraitLayout ? 13 :
            session.Phase == M10AssemblyPhase.HanQiaoConfrontation &&
            session.BattleReportSource.HasValue ? 36 : 28;

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            SetType(choiceLabels[index], ChoiceFontSize);
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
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

        private void FocusFirstInteractable()
        {
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i].gameObject.activeSelf && choiceButtons[i].interactable)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[i]));
                    return;
                }
            }
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally() || index < 0 || index >= choiceButtons.Length)
                return;
            // Effective UGUI locks include ancestor visibility and CanvasGroup interaction.
            if (!choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Phase)
            {
                case M10AssemblyPhase.NoticeAndArrival:
                    if (index == 0 && session.TryObserveWorldNoticeThree()) Refresh();
                    break;

                case M10AssemblyPhase.ThreeRecordReconciliation:
                    if (index == 0)
                    {
                        session.TryReconcileThreeRecords(threeRecordsMatched());
                        Refresh();
                    }
                    break;

                case M10AssemblyPhase.HanQiaoConfrontation:
                    if (!session.BattleReportSource.HasValue)
                    {
                        if (index == 0 && carriesM02BattleReport() &&
                            session.TrySecureBattleReportCopy(M10BattleReportSource.CarriedFromM02))
                            Refresh();
                        else if (index == 1 &&
                            session.TrySecureBattleReportCopy(M10BattleReportSource.RetrievedFromHanArchive))
                            Refresh();
                    }
                    else
                    {
                        var use = (M10HanLedgerUse)(index + 1);
                        if (session.TryDecideHanLedgerUse(use)) Refresh();
                    }
                    break;

                case M10AssemblyPhase.SupplyContractTable:
                    if (index == 0 && session.TrySignSupplyContract(M10SupplyContractStatus.SignedFullCoverage))
                        Refresh();
                    else if (index == 1 && session.TrySignSupplyContract(M10SupplyContractStatus.PartialGapToM13))
                        Refresh();
                    break;

                case M10AssemblyPhase.BellTowerTurn:
                    if (!session.BellTowerSeizureHeard)
                    {
                        if (index == 0 && session.TryReceiveBellTowerSeizureReport()) Refresh();
                    }
                    else if (index == 0 && !submitting)
                    {
                        submitting = true;
                        Refresh();
                        try
                        {
                            onCommitRequested?.Invoke();
                            if (session.IsCompleted)
                                onCommitRequested = null;
                        }
                        finally
                        {
                            submitting = false;
                            commitNotConfirmed = !session.IsCompleted;
                            if (!disposed) Refresh();
                        }
                    }
                    break;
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
                panelBacking == null || heading == null || body == null ||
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

        /// <summary>
        /// SCENE_SCRIPT_M10 四·地区线回响 ("走过哪条路，就有哪条路的消息传到
        /// 镜湾"): one line of news for each regional story already settled
        /// on the road, read from its saved outcome; a story not done, or
        /// not settled yet, says nothing. ST-05 plays in Jingwan itself and
        /// needs no news. The words are provisional (暂定，待 John 确认).
        /// </summary>
        internal static string RegionalEchoes(Func<string, int> read, bool zh)
        {
            if (read == null)
                return string.Empty;
            var lines = new System.Collections.Generic.List<string>();
            if (ST01RegionalStoryFacts.TryRead(read, out ST01RegionalOutcome st01) && st01.Departure.HasValue)
                lines.Add(st01.Departure.Value == ST01DepartureChoice.StagedAbduction
                    ? "m10.assembly.echo.st01.staged" : "m10.assembly.echo.st01.talked");
            if (ST02RiverLanternsFacts.TryRead(read, out ST02RiverLanternsRecord? st02) && st02.HasValue)
                lines.Add(st02.Value.BidMode == ST02BidMode.JointBidWithWrittenTerms
                    ? "m10.assembly.echo.st02.joint" : "m10.assembly.echo.st02.independent");
            if (ST03BathhouseFacts.TryRead(read, out ST03BathhouseRecord? st03) && st03.HasValue)
                switch (st03.Value.Choice)
                {
                    case ST03BathhouseChoice.ReopenWithSubsidizedHours: lines.Add("m10.assembly.echo.st03.reopened"); break;
                    case ST03BathhouseChoice.ElderRunLaundryBackroom: lines.Add("m10.assembly.echo.st03.backroom"); break;
                    case ST03BathhouseChoice.SellAndRelocateToCareHome: lines.Add("m10.assembly.echo.st03.sold"); break;
                }
            if (ST04EchoValleyFacts.TryRead(read, out ST04EchoValleyOutcome? st04) && st04.HasValue)
                switch (st04.Value.Story.Resolution)
                {
                    case ST04RoadResolution.KillAdultsAndCloseWell: lines.Add("m10.assembly.echo.st04.road_open"); break;
                    case ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad: lines.Add("m10.assembly.echo.st04.long_road"); break;
                    case ST04RoadResolution.PreserveRainWallAndCloseRoad: lines.Add("m10.assembly.echo.st04.preserved"); break;
                }
            if (ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? st06) && st06.HasValue)
                switch (st06.Value.Livelihood)
                {
                    case ST06Livelihood.PartnerWithXiaoman: lines.Add("m10.assembly.echo.st06.partner"); break;
                    case ST06Livelihood.RepairStallAcrossTheStreet: lines.Add("m10.assembly.echo.st06.stall"); break;
                    case ST06Livelihood.TravelingMender: lines.Add("m10.assembly.echo.st06.traveling"); break;
                    default: lines.Add("m10.assembly.echo.st06.home"); break;
                }
            if (lines.Count == 0)
                return string.Empty;
            var text = new System.Text.StringBuilder(Copy("m10.assembly.echo.intro", zh));
            foreach (string key in lines)
                text.Append('\n').Append(Copy(key, zh));
            return text.Append("\n\n").ToString();
        }
    }
}
