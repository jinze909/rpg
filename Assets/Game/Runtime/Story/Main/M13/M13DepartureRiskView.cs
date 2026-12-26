using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M13 approach route selection
    /// and A Yuan high-risk consent gating. Enforces SCENE_SCRIPT_M13.md rules:
    /// Route B/C stay disabled until safety preparation is complete or both
    /// Qi Que's warning and explicit risk consent are recorded, and Route B
    /// also requires the 3-bell reverse-signal agreement.
    /// Before anything is decided, the summary first plays the companion
    /// scene (SCENE_SCRIPT_M13.md section 1) with only the companions the
    /// player's earlier choices kept; after that it shows only the latest
    /// answer, so the reader is never sent back through the opening.
    /// </summary>
    public sealed class M13DepartureRiskView : IDisposable
    {
        private static readonly Color LockedRouteInk = new Color(0.98f, 0.80f, 0.53f, 1f);

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private readonly Text heading;
        private readonly Text summary;
        private readonly Button completePrepButton;
        private readonly Text completePrepLabel;
        private readonly Button agreeThreeBellsButton;
        private readonly Text agreeThreeBellsLabel;
        private readonly Button askNightPostsButton;
        private readonly Text askNightPostsLabel;
        private readonly Button acceptRiskConsentButton;
        private readonly Text acceptRiskConsentLabel;
        private readonly Button routeAButton;
        private readonly Text routeALabel;
        private readonly Button routeBButton;
        private readonly Text routeBLabel;
        private readonly Button routeCButton;
        private readonly Text routeCLabel;
        private readonly M13DepartureRiskSession session;
        private readonly M13CompanionPresence companions;
        private readonly M13PreparationTable? preparations;
        private readonly int openingTableState;
        private readonly RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;
        private readonly Text nextLabel;
        private Action<M13ApproachRoute> onDepartureRequested;
        private Func<bool> onPreparationVerificationRequested;
        private Func<bool> onNightPostsAsked;
        private bool answered;
        // The six items are read once, when they are checked; agreeing the
        // bells afterward must not send the reader back through them.
        private bool preparationsRead;
        private bool submitting;
        private bool disposed;

        public M13DepartureRiskSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Summary => summary;
        public RpgDialoguePager Pager => pager;
        public M13CompanionPresence Companions => companions;
        /// <summary>True until the player answers (or the table's state moves on).</summary>
        public bool ShowsCompanionScene => !answered;
        public Button CompletePrepButton => completePrepButton;
        public Button AgreeThreeBellsButton => agreeThreeBellsButton;
        /// <summary>Asks who holds the rope and the gate; gives way to the consent button once Qi Que answers.</summary>
        public Button AskNightPostsButton => askNightPostsButton;
        public Button AcceptRiskConsentButton => acceptRiskConsentButton;
        public Button RouteAButton => routeAButton;
        public Button RouteBButton => routeBButton;
        public Button RouteCButton => routeCButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M13DepartureRiskView(
            Transform parent,
            M13DepartureRiskSession session,
            Action<M13ApproachRoute> onDepartureRequested,
            M13CompanionPresence companions = default,
            Func<bool> onPreparationVerificationRequested = null,
            M13PreparationTable? preparations = null,
            Func<bool> onNightPostsAsked = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onDepartureRequested = onDepartureRequested ??
                throw new ArgumentNullException(nameof(onDepartureRequested));
            this.onPreparationVerificationRequested = onPreparationVerificationRequested;
            this.onNightPostsAsked = onNightPostsAsked;
            this.companions = companions;
            this.preparations = preparations;
            openingTableState = TableState();

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M13 departure risk canvas", 140).gameObject;

            var holder = new GameObject("M13 departure bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M13 departure border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M13 departure backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            summary = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 28f), new Vector2(842f, 110f), ink);
            summary.alignment = TextAnchor.UpperLeft;
            summary.horizontalOverflow = HorizontalWrapMode.Wrap;

            completePrepButton = RpgUiTheme.CreateButton(
                panel, "M13 complete prep", new Vector2(-282f, -55f),
                new Vector2(272f, 34f), 14, out completePrepLabel);
            completePrepButton.onClick.AddListener(HandleCompletePrep);

            agreeThreeBellsButton = RpgUiTheme.CreateButton(
                panel, "M13 agree three bells", new Vector2(0f, -55f),
                new Vector2(272f, 34f), 14, out agreeThreeBellsLabel);
            agreeThreeBellsButton.onClick.AddListener(HandleAgreeThreeBells);

            // Shares the consent slot: the two are never shown together.
            askNightPostsButton = RpgUiTheme.CreateButton(
                panel, "M13 ask night posts", new Vector2(282f, -55f),
                new Vector2(272f, 34f), 14, out askNightPostsLabel);
            askNightPostsButton.onClick.AddListener(HandleAskNightPosts);

            acceptRiskConsentButton = RpgUiTheme.CreateButton(
                panel, "M13 accept risk consent", new Vector2(282f, -55f),
                new Vector2(272f, 34f), 14, out acceptRiskConsentLabel);
            acceptRiskConsentButton.onClick.AddListener(HandleAcceptRiskConsent);

            routeAButton = RpgUiTheme.CreateButton(
                panel, "M13 route A", new Vector2(-282f, -99f),
                new Vector2(272f, 36f), 14, out routeALabel);
            routeAButton.onClick.AddListener(() =>
                HandleConfirmRoute(M13ApproachRoute.RouteASupervisedCivilian));

            routeBButton = RpgUiTheme.CreateButton(
                panel, "M13 route B", new Vector2(0f, -99f),
                new Vector2(272f, 36f), 14, out routeBLabel);
            routeBButton.onClick.AddListener(() =>
                HandleConfirmRoute(M13ApproachRoute.RouteBBellTowerAssault));

            routeCButton = RpgUiTheme.CreateButton(
                panel, "M13 route C", new Vector2(282f, -99f),
                new Vector2(272f, 36f), 14, out routeCLabel);
            routeCButton.onClick.AddListener(() =>
                HandleConfirmRoute(M13ApproachRoute.RouteCOldCanalNightRun));

            // The companion scene is read a page at a time at the summary's
            // own size; the six choices wait for the last page. The heading
            // names the chart table and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(summary, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Qi Que", "祁雀", "Shen Li", "沈砾", "Oulin", "欧林",
                "A Yuan", "阿鸢", "Xiaoqi", "小七");
            nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            pager.SpeakerPages = true;
            // Preserve the original 78px reading area and reserve 32px
            // for the pager above the two repositioned choice rows.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(completePrepButton, agreeThreeBellsButton,
                askNightPostsButton, acceptRiskConsentButton,
                routeAButton, routeBButton, routeCButton);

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
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait) return;
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading &&
                (string.Equals(completedPassageKey, CurrentPassageKey(), StringComparison.Ordinal) ||
                 pager.PageIndex > 0);
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            // Six 44px actions and a 44px Next control fit on short portrait
            // without taking a line from the chart or overlapping any choice.
            float height = shortPortrait ? 1360f : portrait ? 940f : 256f;
            float shortLift = shortPortrait ? 210f : 0f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height / 2f + 10f);
            SetRect(heading.rectTransform, 0f, portrait ? 421f + shortLift : 102f, 842f, portrait ? 54f : 28f);
            SetType(heading, portrait ? 32 : 19);
            SetRect(summary.rectTransform, 0f, portrait ? 248f + shortLift : 28f, 842f, portrait ? 274f : 110f);
            SetType(summary, portrait ? 29 : 15);

            // Keep the consent action in the preparation group, clear of the
            // actual departure buttons. It never moves when it becomes visible.
            PlaceAction(completePrepButton, completePrepLabel, 0, false);
            PlaceAction(agreeThreeBellsButton, agreeThreeBellsLabel, 1, false);
            PlaceAction(askNightPostsButton, askNightPostsLabel, 2, false);
            PlaceAction(acceptRiskConsentButton, acceptRiskConsentLabel, 2, false);
            PlaceAction(routeAButton, routeALabel, 0, true);
            PlaceAction(routeBButton, routeBLabel, 1, true);
            PlaceAction(routeCButton, routeCLabel, 2, true);

            var nextRect = (RectTransform)pager.NextButton.transform;
            // Extend the portrait hit target downward: the printed page and
            // non-raycast caption keep their former positions. Short portrait
            // reaches 44px (132 logical units) flush with the summary right edge.
            nextRect.pivot = shortPortrait ? new Vector2(110f / 144f, 113f / 132f)
                : portrait ? new Vector2(0.5f, 53f / 72f)
                : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait ? new Vector2(144f, 132f)
                : portrait ? new Vector2(124f, 72f)
                : new Vector2(64f, 26f);
            SetType(nextLabel, shortPortrait ? 34 : portrait ? 30 : 14);
            nextLabel.rectTransform.offsetMin = shortPortrait ? new Vector2(4f, 4f)
                : portrait ? new Vector2(4f, 30f)
                : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = shortPortrait ? new Vector2(-4f, -4f)
                : portrait ? new Vector2(-4f, 0f)
                : new Vector2(-10f, -2f);
            RefreshNightRouteLabels(RpgUiLocalization.Language == RpgUiLocalization.Chinese);
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                if (!session.IsDeparted && !submitting)
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(routeAButton));
            }
            else
            {
                pager.Sync();
            }
        }

        private void PlaceAction(Button button, Text text, int column, bool departure)
        {
            float x = portraitLayout ? 0f : -282f + 282f * column;
            // Lower only the preparation group to leave a clear gap under Next.
            float y = shortPortraitLayout ? (departure ? -310f - 144f * column : 134f - 144f * column)
                : portraitLayout ? (departure ? -244f - 84f * column : 28f - 88f * column)
                : departure ? -99f : -55f;
            SetRect((RectTransform)button.transform, x, y, portraitLayout ? 842f : 272f,
                shortPortraitLayout ? 132f : portraitLayout ? 72f : departure ? 36f : 34f);
            SetType(text, portraitLayout ? 34 : 14);
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetType(Text text, int size)
        {
            text.fontSize = size;
            text.resizeTextMaxSize = size;
        }

        private string CurrentPassageKey() =>
            $"{answered}:{TableState()}:{submitting}";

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

            // Once the table has moved on (a choice made, or Qi Que's
            // warning delivered), show only that answer: a changed text
            // pages from the top, and the opening must not be read again.
            if (!answered && TableState() != openingTableState)
                answered = true;

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = summary.font = completePrepLabel.font = agreeThreeBellsLabel.font =
                askNightPostsLabel.font = acceptRiskConsentLabel.font = routeALabel.font = routeBLabel.font =
                routeCLabel.font = font;

            heading.text = Copy("m13.departure_risk.heading", zh);

            // What the chart table shows tonight, told by the people at it.
            string riskLine;
            if (session.SafetyPreparationComplete)
                riskLine = PreparationItems(zh) + Copy("m13.departure_risk.chart.lamp_oil", zh) +
                    PreparedExchange(zh) + Copy("m13.departure_risk.risk.prepared", zh);
            else if (!session.QiQueWarningGiven)
                riskLine = Copy("m13.departure_risk.risk.unbacked", zh);
            else if (!session.ExplicitHighRiskConsent)
                riskLine = Copy("m13.departure_risk.risk.two_posts", zh) + "\n" +
                    RpgChoiceConsequences.Pick(
                        Copy("m13.departure_risk.risk.warning.soft", zh),
                        Copy("m13.departure_risk.risk.warning.explicit", zh)) + "\n" +
                    Copy("m13.departure_risk.risk.volunteer", zh);
            else
                riskLine = RpgChoiceConsequences.Pick(
                    Copy("m13.departure_risk.risk.consented.soft", zh),
                    Copy("m13.departure_risk.risk.consented.explicit", zh));
            string bellLine = session.ThreeBellReverseSignalAgreed
                ? Copy("m13.departure_risk.bells.agreed", zh)
                : Copy("m13.departure_risk.bells.pending", zh);
            // SCENE_SCRIPT_M13 二: the lantern and the four weights on the chart.
            string answer = Copy("m13.departure_risk.chart.table", zh) + "\n" + riskLine + "\n" + bellLine;
            summary.text = answered ? answer : CompanionScene(zh) + "\n" + answer;

            completePrepLabel.text = Copy("m13.departure_risk.action.verify_prep", zh);
            agreeThreeBellsLabel.text = Copy("m13.departure_risk.action.three_bells", zh);
            askNightPostsLabel.text = Copy("m13.departure_risk.action.ask_posts", zh);
            acceptRiskConsentLabel.text = Copy("m13.departure_risk.action.consent", zh);
            routeALabel.text = Copy("m13.departure_risk.route.a", zh);

            bool open = !session.IsDeparted && !submitting;
            completePrepButton.gameObject.SetActive(!session.IsDeparted);
            completePrepButton.interactable = open && !session.SafetyPreparationComplete &&
                onPreparationVerificationRequested != null;

            agreeThreeBellsButton.gameObject.SetActive(!session.IsDeparted);
            agreeThreeBellsButton.interactable = open && !session.ThreeBellReverseSignalAgreed;

            // SCENE_SCRIPT_M13 二·独立确认: the warning comes first, and only
            // then the separate consent. Asking commits to nothing.
            bool showAsk = !session.IsDeparted && !session.SafetyPreparationComplete &&
                !session.QiQueWarningGiven && onNightPostsAsked != null;
            askNightPostsButton.gameObject.SetActive(showAsk);
            askNightPostsButton.interactable = open && showAsk;

            bool showConsent = !session.IsDeparted &&
                !session.SafetyPreparationComplete &&
                session.QiQueWarningGiven;
            acceptRiskConsentButton.gameObject.SetActive(showConsent);
            acceptRiskConsentButton.interactable = open && showConsent && !session.ExplicitHighRiskConsent;

            routeAButton.gameObject.SetActive(!session.IsDeparted);
            routeAButton.interactable = open &&
                session.CanConfirmDeparture(M13ApproachRoute.RouteASupervisedCivilian);

            routeBButton.gameObject.SetActive(!session.IsDeparted);
            routeBButton.interactable = open &&
                session.CanConfirmDeparture(M13ApproachRoute.RouteBBellTowerAssault);

            routeCButton.gameObject.SetActive(!session.IsDeparted);
            routeCButton.interactable = open &&
                session.CanConfirmDeparture(M13ApproachRoute.RouteCOldCanalNightRun);
            RefreshNightRouteLabels(zh);

            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (open)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(routeAButton));
        }

        // Colour alone should not stand between the player and the route state.
        private void RefreshNightRouteLabels(bool zh)
        {
            string unavailable = portraitLayout ? Copy("m13.departure_risk.route.locked", zh) : string.Empty;
            routeBLabel.text = Copy("m13.departure_risk.route.b", zh) +
                (routeBButton.interactable ? string.Empty : unavailable);
            routeCLabel.text = Copy("m13.departure_risk.route.c", zh) +
                (routeCButton.interactable ? string.Empty : unavailable);
            routeBLabel.color = portraitLayout && !routeBButton.interactable ? LockedRouteInk : RpgUiTheme.CardInkColor;
            routeCLabel.color = portraitLayout && !routeCButton.interactable ? LockedRouteInk : RpgUiTheme.CardInkColor;
        }

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        // SCENE_SCRIPT_M13.md section 1: only the companions the player's
        // choices kept speak. Without Shen Li no one takes the sluices and
        // machinery in her name; without Oulin he says nothing; he speaks
        // of taking Ruiya home only if she was brought out. Xiaoqi and
        // Tao Ji speak only when M13CompanionPresence finds them here.
        private string CompanionScene(bool zh)
        {
            var lines = new List<string>();
            lines.Add(Copy("m13.departure_risk.scene.evening", zh));
            lines.Add(Copy("m13.departure_risk.scene.tide", zh));
            lines.Add(Copy("m13.departure_risk.scene.shed", zh));
            lines.Add(Copy("m13.departure_risk.scene.terms", zh));
            if (companions.ShenLiPresent)
            {
                lines.Add(Copy("m13.departure_risk.scene.shen_li.tools", zh));
                lines.Add(Copy("m13.departure_risk.scene.shen_li.terms", zh));
                lines.Add(Copy("m13.departure_risk.scene.shen_li.done", zh));
            }
            lines.Add(Copy("m13.departure_risk.scene.qi_que.roster", zh));
            lines.Add(Copy("m13.departure_risk.scene.qi_que.terms", zh));
            if (companions.QiQueLoanCalledIn)
            {
                lines.Add(Copy("m13.departure_risk.scene.qi_que.loan_notice", zh));
                lines.Add(Copy("m13.departure_risk.scene.qi_que.loan_answer", zh));
            }
            lines.Add(Copy("m13.departure_risk.scene.qi_que.done", zh));
            if (companions.OulinPresent)
            {
                lines.Add(Copy("m13.departure_risk.scene.oulin.picks", zh));
                lines.Add(Copy("m13.departure_risk.scene.oulin.terms", zh));
                if (companions.RuiyaRescued)
                {
                    lines.Add(Copy("m13.departure_risk.scene.oulin.pause", zh));
                    lines.Add(Copy("m13.departure_risk.scene.oulin.ruiya_home", zh));
                }
                else
                {
                    lines.Add(Copy("m13.departure_risk.scene.oulin.case", zh));
                    if (companions.RuiyaOutcome == M09RuiyaOutcome.Deferred ||
                        companions.RuiyaOutcome == M09RuiyaOutcome.NotRescued)
                        lines.Add(Copy("m13.departure_risk.scene.oulin.rescue_pending", zh));
                }
            }
            if (companions.XiaoqiPresent)
            {
                lines.Add(Copy("m13.departure_risk.scene.xiaoqi.pump", zh));
                lines.Add(Copy("m13.departure_risk.scene.xiaoqi.wrench", zh));
            }
            if (companions.TaoJiPresent)
                lines.Add(Copy("m13.departure_risk.scene.tao_ji.tenon", zh) +
                    (companions.XiaoqiPresent
                        ? Copy("m13.departure_risk.scene.tao_ji.neater", zh)
                        : Copy("m13.departure_risk.scene.tao_ji.row", zh)));
            lines.Add(Copy("m13.departure_risk.scene.a_yuan", zh));
            lines.Add(Copy("m13.departure_risk.scene.all_eyes", zh));
            return string.Join("\n", lines);
        }

        // SCENE_SCRIPT_M13 二: the six items, each as the player's earlier
        // choices left it. Empty without records, or once read.
        private string PreparationItems(bool zh)
        {
            if (!preparations.HasValue || preparationsRead ||
                (openingTableState & 1) != 0)
                return string.Empty;
            var text = new System.Text.StringBuilder();
            foreach (string key in preparations.Value.LineKeys)
                text.Append(Copy(key, zh)).Append('\n');
            return text.ToString();
        }

        // SCENE_SCRIPT_M13 二: with the six checked, the finger still stops on
        // the rope and the gate, and the player answers for whoever holds
        // them. Read with the items, once; the warning, if the player already
        // asked for it, is not told a second time.
        private string PreparedExchange(bool zh)
        {
            if (!preparations.HasValue || preparationsRead || (openingTableState & 1) != 0)
                return string.Empty;
            string answer = Copy("m13.departure_risk.risk.prepared_answer", zh) + "\n";
            return "\n" + (session.QiQueWarningGiven
                ? answer
                : Copy("m13.departure_risk.risk.two_posts", zh) + "\n" +
                  Copy("m13.departure_risk.risk.exchange", zh) + "\n" + answer);
        }

        // The table's state at a glance; any change means the player has
        // moved past the companion scene.
        private int TableState()
        {
            return (session.SafetyPreparationComplete ? 1 : 0) |
                (session.QiQueWarningGiven ? 2 : 0) |
                (session.ExplicitHighRiskConsent ? 4 : 0) |
                (session.ThreeBellReverseSignalAgreed ? 8 : 0) |
                (session.IsDeparted ? 16 : 0);
        }

        // Read on before choosing: while the summary has another page, the
        // pager's next control keeps keyboard/pad focus.
        private Button ReadingFocus(Button choice)
        {
            if (pager == null)
                return choice;
            return pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy ? pager.NextButton : choice;
        }

        private void HandleCompletePrep()
        {
            if (disposed || submitting || session.IsDeparted || IsDestroyedExternally()) return;
            if (!completePrepButton.IsActive() || !completePrepButton.IsInteractable()) return;
            if (onPreparationVerificationRequested == null)
                return;
            if (onPreparationVerificationRequested())
                answered = true;
            Refresh();
        }

        private void HandleAgreeThreeBells()
        {
            if (disposed || submitting || session.IsDeparted || IsDestroyedExternally()) return;
            if (!agreeThreeBellsButton.IsActive() || !agreeThreeBellsButton.IsInteractable()) return;
            answered = true;
            preparationsRead = session.SafetyPreparationComplete;
            session.AgreeThreeBellReverseSignal();
            Refresh();
        }

        private void HandleAskNightPosts()
        {
            if (disposed || submitting || session.IsDeparted || IsDestroyedExternally()) return;
            if (!askNightPostsButton.IsActive() || !askNightPostsButton.IsInteractable()) return;
            if (onNightPostsAsked != null && onNightPostsAsked())
                answered = true;
            Refresh();
        }

        private void HandleAcceptRiskConsent()
        {
            if (disposed || submitting || session.IsDeparted || IsDestroyedExternally()) return;
            if (!acceptRiskConsentButton.IsActive() || !acceptRiskConsentButton.IsInteractable()) return;
            if (session.TryAcceptHighRiskConsent())
            {
                answered = true;
                Refresh();
            }
        }

        private void HandleConfirmRoute(M13ApproachRoute route)
        {
            if (disposed || submitting || session.IsDeparted || IsDestroyedExternally()) return;
            Button routeButton;
            switch (route)
            {
                case M13ApproachRoute.RouteASupervisedCivilian: routeButton = routeAButton; break;
                case M13ApproachRoute.RouteBBellTowerAssault: routeButton = routeBButton; break;
                case M13ApproachRoute.RouteCOldCanalNightRun: routeButton = routeCButton; break;
                default: return;
            }
            if (!routeButton.IsActive() || !routeButton.IsInteractable() ||
                !session.CanConfirmDeparture(route)) return;

            answered = true;
            submitting = true;
            Refresh();
            try
            {
                onDepartureRequested?.Invoke(route);
                if (session.IsDeparted)
                    onDepartureRequested = null;
            }
            finally
            {
                submitting = false;
                if (!disposed) Refresh();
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
            return canvasObject == null || panel == null || panelBorder == null || panelBacking == null ||
                pager == null || pager.NextButton == null || nextLabel == null || heading == null ||
                summary == null || completePrepButton == null || completePrepLabel == null ||
                agreeThreeBellsButton == null || agreeThreeBellsLabel == null ||
                askNightPostsButton == null || askNightPostsLabel == null ||
                acceptRiskConsentButton == null || acceptRiskConsentLabel == null ||
                routeAButton == null || routeALabel == null ||
                routeBButton == null || routeBLabel == null ||
                routeCButton == null || routeCLabel == null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onDepartureRequested = null;
            onPreparationVerificationRequested = null;
            onNightPostsAsked = null;
            RpgUiLocalization.Changed -= Refresh;
            if (completePrepButton != null) completePrepButton.onClick.RemoveAllListeners();
            if (agreeThreeBellsButton != null) agreeThreeBellsButton.onClick.RemoveAllListeners();
            if (askNightPostsButton != null) askNightPostsButton.onClick.RemoveAllListeners();
            if (acceptRiskConsentButton != null) acceptRiskConsentButton.onClick.RemoveAllListeners();
            if (routeAButton != null) routeAButton.onClick.RemoveAllListeners();
            if (routeBButton != null) routeBButton.onClick.RemoveAllListeners();
            if (routeCButton != null) routeCButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
