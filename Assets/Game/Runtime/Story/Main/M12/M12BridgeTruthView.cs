using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M12 ("一面旗帜不等于每个人").
    /// Drives Lu Jun's bell-tower confrontation (gating "You said that last time"
    /// on M03 prior confession), order-independent stakeholder statements (never
    /// summoning an absent Shen Li while keeping PublishTruth open), optional
    /// RC-01 Lin Su echo, and truth disclosure confirmation with ZH/EN support.
    /// </summary>
    public sealed class M12BridgeTruthView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private bool narrowViewport;
        private bool portraitDisclosure;
        private bool shortPortraitViewport;
        private bool shortDisclosure;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly Button linSuEchoButton;
        private readonly Text linSuEchoLabel;
        private readonly GameObject linSuRecallMarker;
        private static readonly Color PortraitRecallFill = new Color(0.09f, 0.27f, 0.29f, 1f);
        private readonly M12BridgeTruthSession session;
        private readonly Func<bool> m10HanExposedPublicly;
        private readonly M10HanLedgerUse? hanLedgerUse;
        private Action<M12TruthDisclosure> onDisclosureSubmitted;
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;
        // Presentation only: whose words are on screen after a question.
        private M12StatementFlags lastStatement = M12StatementFlags.None;
        private bool lastWasLinSu;

        public M12BridgeTruthSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the bridge-truth scenes a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button SomeWantNoMoreWarButton => choiceButtons[0];
        public Button YouTookTheirRoadButton => choiceButtons[1];
        public Button YouSaidThatLastTimeButton => choiceButtons[2];
        public Button HearJiangShenButton => choiceButtons[0];
        public Button HearHanAndYiLeiButton => choiceButtons[1];
        public Button HearShenLiButton => choiceButtons[2];
        public Button LinSuEchoButton => linSuEchoButton;
        public Button PublishTruthButton => choiceButtons[0];
        public Button WillingKnowersButton => choiceButtons[1];
        public Button SealTruthButton => choiceButtons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M12BridgeTruthView(
            Transform parent,
            M12BridgeTruthSession session,
            Func<bool> m10HanExposedPublicly,
            Action<M12TruthDisclosure> onDisclosureSubmitted,
            M10HanLedgerUse? hanLedgerUse = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.m10HanExposedPublicly = m10HanExposedPublicly ??
                throw new ArgumentNullException(nameof(m10HanExposedPublicly));
            this.onDisclosureSubmitted = onDisclosureSubmitted ??
                throw new ArgumentNullException(nameof(onDisclosureSubmitted));
            this.hanLedgerUse = hanLedgerUse;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M12 bridge truth canvas", 154).gameObject;

            var holder = new GameObject("M12 bridge truth bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M12 bridge truth border",
                new Vector2(904f, 256f), new Color(0.64f, 0.52f, 0.40f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M12 bridge truth backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(-110f, 102f), new Vector2(620f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            linSuEchoButton = RpgUiTheme.CreateButton(
                panel, "M12 lin su echo button", new Vector2(312f, 102f),
                new Vector2(218f, 28f), 14, out linSuEchoLabel);
            linSuEchoButton.onClick.AddListener(HandleLinSuEchoClick);
            linSuRecallMarker = new GameObject("M12 recall marker",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            linSuRecallMarker.transform.SetParent(linSuEchoButton.transform, false);
            var markerRect = (RectTransform)linSuRecallMarker.transform;
            markerRect.anchorMin = new Vector2(0f, 0.26f);
            markerRect.anchorMax = new Vector2(0f, 0.74f);
            markerRect.offsetMin = new Vector2(14f, 0f);
            markerRect.offsetMax = new Vector2(23f, 0f);
            var markerInk = linSuRecallMarker.GetComponent<Image>();
            markerInk.color = new Color(0.49f, 0.78f, 0.73f, 1f);
            markerInk.raycastTarget = false;
            linSuRecallMarker.SetActive(false);

            // Match the larger story text size and use the space above the
            // choices rather than making the player read a tiny paragraph.
            body = RpgUiTheme.CreateLabel(panel, 18,
                new Vector2(0f, 29f), new Vector2(842f, 110f), ink);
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
                    panel, "M12 bridge truth choice " + i, positions[i],
                    new Vector2(272f, 38f), 15, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // Each confrontation is read a page at a time at the body's own
            // size (no best-fit shrinking); the choices wait for the last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Lu Jun", "陆钧", "Shen Li", "沈砾", "Aunt Jiang", "姜婶",
                "Han Qiao", "韩峤", "Yi Lei", "伊蕾", "Lin Su", "林素");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);
            pager.HoldChoices(linSuEchoButton);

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
            string passageKey = CurrentPassageKey();
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                    pager.PageIndex > 0);
            narrowViewport = aspect <= 0.60f;
            shortPortraitViewport = narrowViewport && aspect >= 0.50f;
            if (ApplyDisclosureLayout())
            {
                if (sameRenderedPassage)
                {
                    SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                    if (session.Phase != M12Phase.Completed && !submitting)
                        FocusFirstInteractable();
                }
                else
                {
                    pager.Sync();
                }
            }
        }

        private bool ApplyDisclosureLayout()
        {
            bool portrait = narrowViewport;
            // 320x568 uses a larger disclosure sheet; preserve the tall portrait and desktop layouts.
            bool shortSheet = shortPortraitViewport && session.Phase == M12Phase.TruthDisclosureChoice;
            if (portraitDisclosure == portrait && shortDisclosure == shortSheet) return false;
            portraitDisclosure = portrait;
            shortDisclosure = shortSheet;

            float addedHalf = portrait ? 6f : 0f;
            float height = shortSheet ? 1040f : portrait ? 800f + 2f * addedHalf : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height / 2f + 10f);
            Place(heading.rectTransform, shortSheet ? new Vector2(0f, 479f) : portrait ? new Vector2(0f, 355f + addedHalf) : new Vector2(-110f, 102f),
                portrait ? new Vector2(842f, 54f) : new Vector2(620f, 28f));
            Place(body.rectTransform, shortSheet ? new Vector2(0f, 320f) : portrait ? new Vector2(0f, 187f + addedHalf) : new Vector2(0f, 29f),
                portrait ? new Vector2(842f, 250f) : new Vector2(842f, 110f));
            SetType(heading, portrait ? 30 : 19);
            SetType(body, portrait ? 30 : 18);
            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = shortSheet ? new Vector2(0.94f, 0.98f) : portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortSheet ? new Vector2(144f, 132f) : portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
            var nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                Place((RectTransform)choiceButtons[i].transform,
                    shortSheet ? new Vector2(0f, -140f * i) : portrait ? new Vector2(0f, -24f - addedHalf - 90f * i) : new Vector2((i - 1) * 282f, -72f),
                    shortSheet ? new Vector2(842f, 132f) : portrait ? new Vector2(842f, 80f) : new Vector2(272f, 38f));
                SetType(choiceLabels[i], DisclosureActionSize(portrait, wide: 15, emphasized: 36));
            }
            Place((RectTransform)linSuEchoButton.transform,
                shortSheet ? new Vector2(0f, -420f) : portrait ? new Vector2(0f, -300f - addedHalf) : new Vector2(312f, 102f),
                shortSheet ? new Vector2(842f, 132f) : portrait ? new Vector2(842f, 74f) : new Vector2(218f, 28f));
            SetType(linSuEchoLabel, DisclosureActionSize(portrait, wide: 14, emphasized: 34));
            // Hearing Lin Su is an optional return to conversation, not a
            // disclosure choice. The narrow layout separates it by shape as
            // well as colour, so this cue is not dependent on hue alone.
            linSuEchoButton.colors = RpgUiTheme.ButtonTint(
                portrait ? PortraitRecallFill : RpgUiTheme.DefaultButtonColor);
            RpgUiTheme.ApplyButtonRestingTint(linSuEchoButton);
            if (linSuRecallMarker != null)
                linSuRecallMarker.SetActive(portrait);
            return true;
        }

        // Enlarge the three decisions and the distinct optional recall only on
        // the final disclosure sheet. Earlier dialogue and wide layouts keep their typography.
        private int DisclosureActionSize(bool portrait, int wide, int emphasized)
            => !portrait ? wide : session.Phase == M12Phase.TruthDisclosureChoice ? emphasized : 30;

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void SetType(Text label, int size)
        {
            label.fontSize = label.resizeTextMaxSize = size;
        }

        private string CurrentPassageKey() =>
            $"{session.Phase}:{session.ShenLiParticipating}:{session.LuReply}:{lastStatement}:{lastWasLinSu}:{m10HanExposedPublicly()}:{session.M03SecrecyPromised}:{session.YiLeiPresentWithAuthority}:{submitting}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (!samePassage)
                completedPassageKey = null;
            bool completedByReading = samePassage && !pager.IsReading && pager.PageIndex > 0;
            if (completedByReading)
                completedPassageKey = passageKey;
            bool explicitlyCompleted = string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal);
            bool restoreFinishedPager =
                samePassage &&
                (preserveFinishedPager || explicitlyCompleted);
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
            ApplyDisclosureLayout();

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = linSuEchoLabel.font = font;
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }
            linSuEchoButton.gameObject.SetActive(false);
            linSuEchoButton.interactable = false;

            switch (session.Phase)
            {
                case M12Phase.BellTowerConfrontation:
                    heading.text = Copy("m12.bridge_truth.title.tower", zh);
                    body.text = Copy("m12.bridge_truth.tower.body", zh) +
                          (session.ShenLiParticipating
                              ? Copy("m12.bridge_truth.tower.body_2", zh)
                              : string.Empty) +
                          Copy("m12.bridge_truth.tower.body_3", zh);
                    ShowChoice(0, Copy("m12.bridge_truth.choice.no_more_war", zh));
                    ShowChoice(1, Copy("m12.bridge_truth.choice.took_road", zh));
                    if (session.M03PriorConfession)
                        ShowChoice(2, Copy("m12.bridge_truth.choice.said_last_time", zh));
                    break;

                case M12Phase.StakeholderStatements:
                    heading.text = lastStatement == M12StatementFlags.None && !lastWasLinSu
                        ? Copy("m12.bridge_truth.title.after_bell", zh)
                        : Copy("m12.bridge_truth.title.borrowed_shed", zh);
                    // After a question, show only that person's answer (a
                    // changed text would page the whole evening again).
                    body.text = lastWasLinSu
                        ? LinSuEcho(zh)
                        : lastStatement != M12StatementFlags.None
                            ? Statement(lastStatement, zh)
                            : LuJunAnswer(zh) + CampEvening(zh);

                    ShowChoice(0, JiangShenChoiceLabel(zh),
                        (session.StatementsHeard & M12StatementFlags.JiangShenHeard) == 0);
                    ShowChoice(1, HanAndYiLeiChoiceLabel(zh),
                        (session.StatementsHeard & M12StatementFlags.HanAndYiLeiHeard) == 0);
                    if (session.ShenLiParticipating)
                        ShowChoice(2, Copy("m12.bridge_truth.choice.shen_li_turn", zh),
                            (session.StatementsHeard & M12StatementFlags.ShenLiHeard) == 0);

                    ShowLinSuChoice(zh);
                    break;

                case M12Phase.TruthDisclosureChoice:
                    heading.text = Copy("m12.bridge_truth.title.truth", zh);
                    // Custody copy follows whether Yi Lei is verified present with authority.
                    bool hanExposed = m10HanExposedPublicly();
                    // The last stakeholder's words come first; then the room turns to you.
                    string lastWords = lastWasLinSu
                        ? LinSuEcho(zh) + "\n"
                        : lastStatement != M12StatementFlags.None
                            ? Statement(lastStatement, zh) + "\n"
                            : string.Empty;
                    body.text = lastWords + (Copy("m12.bridge_truth.truth.body", zh) +
                          (hanExposed
                              ? Copy("m12.bridge_truth.truth.body_2", zh)
                              : string.Empty) +
                          (session.M03SecrecyPromised
                              ? Copy("m12.bridge_truth.truth.body_3", zh)
                              : string.Empty) +
                          Copy("m12.bridge_truth.truth.body_4", zh) +
                          (hanExposed
                              ? string.Empty
                              : Copy("m12.bridge_truth.truth.body_5", zh)) +
                          (session.YiLeiPresentWithAuthority
                              ? Copy("m12.bridge_truth.truth.body_6", zh)
                              : Copy("m12.bridge_truth.truth.body_7", zh)));
                    ShowChoice(0, Copy("m12.bridge_truth.choice.publish", zh), !submitting);
                    ShowChoice(1, RpgChoiceConsequences.Label(Copy("m12.bridge_truth.choice.ledger", zh), Copy("m12.bridge_truth.choice.ledger_2", zh), zh),
                        !submitting);
                    ShowChoice(2, Copy("m12.bridge_truth.choice.seal", zh), !submitting);
                    ShowLinSuChoice(zh);
                    break;

                case M12Phase.Completed:
                    heading.text = Copy("m12.bridge_truth.title.before_dawn", zh);
                    body.text = Copy("m12.bridge_truth.dawn.body", zh);
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (session.Phase != M12Phase.Completed && !submitting)
                FocusFirstInteractable();
        }

        // What Lu Jun says to your answer at the foot of the bell tower.
        private string LuJunAnswer(bool zh)
        {
            string answer;
            if (!session.M03PriorConfession)
                answer = Copy("m12.bridge_truth.lu.answer_first", zh);
            else if (session.LuReply == M12LuConfrontationReply.YouSaidThatLastTime)
                answer = Copy("m12.bridge_truth.lu.answer_last_time", zh);
            else
                answer = Copy("m12.bridge_truth.lu.answer_debt", zh);
            return answer + Copy("m12.bridge_truth.lu.answer_close", zh);
        }

        // The borrowed shed outside the pass: the three sides' troubles and your cards.
        private string CampEvening(bool zh)
        {
            return Copy("m12.bridge_truth.camp.evening", zh) +
                  (session.YiLeiPresentWithAuthority ? Copy("m12.bridge_truth.camp.evening_2", zh) : Copy("m12.bridge_truth.camp.evening_3", zh)) +
                  Copy("m12.bridge_truth.camp.evening_4", zh) +
                  SeenBridgeClues(zh) +
                  (session.LinSuEligible ? Copy("m12.bridge_truth.camp.evening_5", zh) : string.Empty) +
                  Copy("m12.bridge_truth.camp.evening_6", zh);
        }

        private string SeenBridgeClues(bool zh)
        {
            M02BridgeEvidence evidence = session.PreviouslyObservedEvidence;
            string lines = string.Empty;
            if ((evidence & M02BridgeEvidence.WarReportDraft) != 0)
                lines += Copy("m12.bridge_truth.clue.war_report", zh);
            if ((evidence & M02BridgeEvidence.CleanCableCut) != 0)
                lines += Copy("m12.bridge_truth.clue.cable", zh);
            if ((evidence & M02BridgeEvidence.FerrymanLog) != 0)
                lines += Copy("m12.bridge_truth.clue.ferryman", zh);
            if ((evidence & M02BridgeEvidence.ThirdBellSignal) != 0)
                lines += Copy("m12.bridge_truth.clue.third_bell", zh);
            return lines;
        }

        private string Statement(M12StatementFlags statement, bool zh)
        {
            switch (statement)
            {
                case M12StatementFlags.JiangShenHeard:
                    return JiangShenStatement(zh);
                case M12StatementFlags.HanAndYiLeiHeard:
                    return (m10HanExposedPublicly()
                            ? Copy("m12.bridge_truth.han.exposed", zh)
                            // The concession traded for his draft in M10 has been kept.
                            : hanLedgerUse == M10HanLedgerUse.TradeForConcessions
                                ? Copy("m12.bridge_truth.han.kept_bargain", zh)
                                : string.Empty) +
                        (Copy("m12.bridge_truth.han.statement", zh) +
                          (session.YiLeiPresentWithAuthority
                              ? Copy("m12.bridge_truth.han.statement_2", zh)
                              : Copy("m12.bridge_truth.han.statement_3", zh)));
                case M12StatementFlags.ShenLiHeard:
                    // The recovered cable clue is optional. In its absence,
                    // ground her position in the confession just recorded at the tower.
                    bool sawCable = (session.PreviouslyObservedEvidence & M02BridgeEvidence.CleanCableCut) != 0;
                    return Copy("m12.bridge_truth.shen.statement", zh) + (sawCable ? Copy("m12.bridge_truth.shen.statement_2", zh) : Copy("m12.bridge_truth.shen.statement_3", zh)) + Copy("m12.bridge_truth.shen.statement_4", zh);
                default:
                    return string.Empty;
            }
        }

        private string JiangShenChoiceLabel(bool zh)
        {
            switch (session.JiangShenPresence)
            {
                case M12JiangShenPresence.InPerson:
                    return Copy("m12.bridge_truth.choice.jiang_in_person", zh);
                case M12JiangShenPresence.LetterDelivered:
                    return Copy("m12.bridge_truth.choice.jiang_letter", zh);
                default:
                    return Copy("m12.bridge_truth.choice.jiang_account", zh);
            }
        }

        private string HanAndYiLeiChoiceLabel(bool zh)
        {
            return session.YiLeiPresentWithAuthority
                ? Copy("m12.bridge_truth.choice.han_yi_lei", zh)
                : Copy("m12.bridge_truth.choice.han_register", zh);
        }

        private string JiangShenStatement(bool zh)
        {
            string stampedNote = session.MissingReturnRegistrationApproved
                ? Copy("m12.bridge_truth.jiang.stamped_note", zh)
                : string.Empty;
            switch (session.JiangShenPresence)
            {
                case M12JiangShenPresence.InPerson:
                    return Copy("m12.bridge_truth.jiang.in_person", zh) +
                        stampedNote + OwedToJiangShen("m12.bridge_truth.jiang.owed_in_person", zh);
                case M12JiangShenPresence.LetterDelivered:
                    return Copy("m12.bridge_truth.jiang.letter", zh) +
                        stampedNote + OwedToJiangShen("m12.bridge_truth.jiang.owed_letter", zh);
                default:
                    return Copy("m12.bridge_truth.jiang.account", zh) +
                        (session.MissingReturnRegistrationApproved
                            ? Copy("m12.bridge_truth.jiang.account_stamped", zh)
                            : Copy("m12.bridge_truth.jiang.account_unstamped", zh));
            }
        }

        // M10 替他保密: "you owe him a favour, and Aunt Jiang an explanation".
        // This is the first time she can be given one.
        private string OwedToJiangShen(string key, bool zh) =>
            hanLedgerUse == M10HanLedgerUse.KeepConfidential ? Copy(key, zh) : string.Empty;

        private static string LinSuEcho(bool zh)
        {
            return Copy("m12.bridge_truth.lin_su.echo", zh);
        }

        private void ShowLinSuChoice(bool zh)
        {
            if (submitting || !session.CanHearLinSuEcho)
                return;

            SetType(linSuEchoLabel, DisclosureActionSize(narrowViewport, wide: 14, emphasized: 34));
            linSuEchoLabel.text = Copy("m12.bridge_truth.choice.lin_su", zh);
            linSuEchoButton.gameObject.SetActive(true);
            linSuEchoButton.interactable = true;
        }

        // M9: copy lives in tools/localization/strings/m12_bridge_truth.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            SetType(choiceLabels[index], DisclosureActionSize(narrowViewport, wide: 15, emphasized: 36));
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

        private void HandleLinSuEchoClick()
        {
            if (disposed || IsDestroyedExternally() || !linSuEchoButton.IsActive() ||
                !linSuEchoButton.IsInteractable())
                return;
            if (session.TryHearLinSuEcho())
            {
                lastWasLinSu = true;
                Refresh();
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
                case M12Phase.BellTowerConfrontation:
                    var reply = (M12LuConfrontationReply)(index + 1);
                    if (session.TryConfrontLuJun(reply)) Refresh();
                    break;

                case M12Phase.StakeholderStatements:
                    M12StatementFlags flag = index == 0
                        ? M12StatementFlags.JiangShenHeard
                        : index == 1
                            ? M12StatementFlags.HanAndYiLeiHeard
                            : M12StatementFlags.ShenLiHeard;
                    if (session.TryHearStatement(flag))
                    {
                        lastStatement = flag;
                        lastWasLinSu = false;
                        Refresh();
                    }
                    break;

                case M12Phase.TruthDisclosureChoice:
                    if (submitting) return;
                    var disclosure = (M12TruthDisclosure)(index + 1);
                    submitting = true;
                    Refresh();
                    try
                    {
                        onDisclosureSubmitted?.Invoke(disclosure);
                        if (session.IsCompleted)
                            onDisclosureSubmitted = null;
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
            if (!CanvasDestroyed())
                return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null || panelBorder == null || panelBacking == null ||
                heading == null || body == null ||
                linSuEchoButton == null || linSuEchoLabel == null)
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
            onDisclosureSubmitted = null;
            RpgUiLocalization.Changed -= Refresh;
            if (linSuEchoButton != null)
                linSuEchoButton.onClick.RemoveAllListeners();
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
