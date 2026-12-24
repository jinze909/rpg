using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M09 second-batch berth table
    /// negotiation. Displays live berth shortfall (separate from M07's first
    /// batch), lets the player combine any subset of the three capacity
    /// exchanges (Han Qiao, Shipwright, Qi Que), respects Shen Li's presence
    /// before enabling shipwright/reconciliation actions, and supports clean
    /// retry on interrupted Makinom writes.
    /// </summary>
    public sealed class M09BerthTableView : IDisposable
    {
        private const float PortraitAspectThreshold = 0.60f;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text summary;
        private readonly Button hanQiaoButton;
        private readonly Text hanQiaoLabel;
        private readonly Button shipwrightButton;
        private readonly Text shipwrightLabel;
        private readonly Button qiQueButton;
        private readonly Text qiQueLabel;
        private readonly Button reconcileButton;
        private readonly Text reconcileLabel;
        private readonly Button settleButton;
        private readonly Text settleLabel;
        private readonly Button openingContinueButton;
        private readonly Text openingContinueLabel;
        private readonly M09BerthTableSession session;
        private readonly bool showSecondWorldNotice;
        // The runner's news is read once: on the Olin/Shen opening page when
        // that page is shown, otherwise in the table body.
        private readonly bool secondWorldNoticeInTableBody;
        private readonly int hanQiaoGain;
        private readonly int shipwrightGain;
        private readonly int qiQueGain;
        // Scene-owned evidence of an already-paid shipyard deal. No money
        // is created, charged, or inferred by the UI.
        private readonly Func<bool> shipwrightFeePaidInWorld;
        private Action<M09BerthTableSession> onSettleRequested;
        private Action onOpeningExchangeRead;
        private bool openingExchangePending;
        // SCENE_SCRIPT_M09 一: the Olin/Shen exchange, then the two lists
        // argued over, then Qi Que taking the pencil, then (二) sorting the
        // names into the beds. Read a page at a time.
        private int openingPage;
        /// <summary>
        /// The twenty-three names, one small line each (age, wounds, who
        /// they will or won't share a cabin with), read between Qi Que's
        /// pencil and the sorting. Provisional (暂定，待 John 确认).
        /// </summary>
        public const int ListPageCount = 5;
        public const int FirstListPage = 3;
        public const int SortingPage = FirstListPage + ListPageCount;
        public const int OpeningPageCount = SortingPage + 1;
        private bool portraitLayout;
        private bool compactPortraitLayout;
        private bool settling;
        private bool checkingFeeEvidence;
        private bool disposed;

        public M09BerthTableSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Summary => summary;
        public Button HanQiaoButton => hanQiaoButton;
        public Button ShipwrightButton => shipwrightButton;
        public Button QiQueButton => qiQueButton;
        public Button ReconcileButton => reconcileButton;
        public Button SettleButton => settleButton;
        public Button OpeningContinueButton => openingContinueButton;
        public bool OpeningExchangePending => openingExchangePending;
        public int OpeningPage => openingPage;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M09BerthTableView(
            Transform parent,
            M09BerthTableSession session,
            Action<M09BerthTableSession> onSettleRequested,
            int hanQiaoGain = 3,
            int shipwrightGain = 2,
            int qiQueGain = 3,
            Func<bool> shipwrightFeePaidInWorld = null,
            bool showSecondWorldNotice = false,
            bool showOpeningExchange = false,
            Action onOpeningExchangeRead = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onSettleRequested = onSettleRequested ??
                throw new ArgumentNullException(nameof(onSettleRequested));
            if (hanQiaoGain <= 0 || shipwrightGain <= 0 || qiQueGain <= 0)
                throw new ArgumentOutOfRangeException(nameof(hanQiaoGain),
                    "Berth gains must be positive.");

            this.hanQiaoGain = hanQiaoGain;
            this.shipwrightGain = shipwrightGain;
            this.qiQueGain = qiQueGain;
            this.shipwrightFeePaidInWorld = shipwrightFeePaidInWorld ?? (() => false);
            this.showSecondWorldNotice = showSecondWorldNotice;
            this.onOpeningExchangeRead = onOpeningExchangeRead;
            openingExchangePending = showOpeningExchange && session.ShenLiPresent;
            secondWorldNoticeInTableBody = showSecondWorldNotice && !openingExchangePending;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M09 berth table canvas", 138).gameObject;

            var holder = new GameObject("M09 berth bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 328f);
            panel.anchoredPosition = new Vector2(0f, 174f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M09 berth border",
                new Vector2(904f, 328f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M09 berth backing",
                new Vector2(900f, 324f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 138f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            summary = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 44f), new Vector2(842f, 150f), ink);
            summary.alignment = TextAnchor.UpperLeft;
            summary.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Best fit squeezes unbroken Chinese notice text onto one line.
            // Let the long body wrap at the authored size, like the dock card.
            summary.resizeTextForBestFit = false;
            // The player's large text size grows the table text where it fits.
            RpgCjkText.FollowTextSize(summary);

            hanQiaoButton = RpgUiTheme.CreateButton(
                panel, "M09 han qiao exchange", new Vector2(-216f, -60f),
                new Vector2(414f, 34f), 14, out hanQiaoLabel);
            hanQiaoButton.onClick.AddListener(() =>
                HandleExchange(hanQiaoButton, M09BerthExchangeFlags.HanQiaoCivilianVoyage, this.hanQiaoGain));

            shipwrightButton = RpgUiTheme.CreateButton(
                panel, "M09 shipwright exchange", new Vector2(216f, -60f),
                new Vector2(414f, 34f), 14, out shipwrightLabel);
            shipwrightButton.onClick.AddListener(() =>
                HandleExchange(shipwrightButton, M09BerthExchangeFlags.ShipwrightExtraBerths, this.shipwrightGain));

            qiQueButton = RpgUiTheme.CreateButton(
                panel, "M09 qi que exchange", new Vector2(-216f, -102f),
                new Vector2(414f, 34f), 14, out qiQueLabel);
            qiQueButton.onClick.AddListener(() =>
                HandleExchange(qiQueButton, M09BerthExchangeFlags.QiQueCargoVoyage, this.qiQueGain));

            reconcileButton = RpgUiTheme.CreateButton(
                panel, "M09 shen reconcile", new Vector2(216f, -102f),
                new Vector2(414f, 34f), 14, out reconcileLabel);
            reconcileButton.onClick.AddListener(HandleReconcile);

            settleButton = RpgUiTheme.CreateButton(
                panel, "M09 settle berth table", new Vector2(280f, -142f),
                new Vector2(286f, 34f), 15, out settleLabel);
            settleButton.onClick.AddListener(HandleSettle);

            openingContinueButton = RpgUiTheme.CreateButton(
                panel, "M09 berth opening continue", new Vector2(280f, -142f),
                new Vector2(286f, 34f), 15, out openingContinueLabel);
            openingContinueButton.onClick.AddListener(HandleOpeningContinue);

            // The live quay can render the table before Selectable restores its
            // color tween. The Image itself must remain dark even with a white
            // CanvasRenderer tint, including all the unfocused offers.
            KeepInkReadable(hanQiaoButton);
            KeepInkReadable(shipwrightButton);
            KeepInkReadable(qiQueButton);
            KeepInkReadable(reconcileButton);
            KeepInkReadable(settleButton);
            KeepInkReadable(openingContinueButton);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            try
            {
                Refresh();
                if (!IsDisposed)
                    RpgUiLocalization.Changed += Refresh;
                else
                    Dispose();
            }
            catch
            {
                // The first refresh reads scene-owned fee evidence. A failed
                // constructor must not leave an orphan canvas or listeners.
                Dispose();
                throw;
            }
        }

        private static void KeepInkReadable(Button button)
        {
            button.image.color = new Color(0.30f, 0.29f, 0.27f, 1f);
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.47f, 0.52f, 0.58f, 1f);
            colors.highlightedColor = new Color(1f, 0.90f, 0.71f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.76f, 0.70f, 0.55f, 1f);
            colors.disabledColor = new Color(0.32f, 0.36f, 0.40f, 1f);
            button.colors = colors;
            RpgUiTheme.ApplyButtonRestingTint(button);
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
            portraitLayout = aspect <= PortraitAspectThreshold;
            compactPortraitLayout = portraitLayout && aspect >= 0.5f && aspect <= 0.65f;
            ApplyLayoutGeometry();
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
        }

        private void ApplyLayoutGeometry()
        {
            if (portraitLayout)
            {
                panel.sizeDelta = new Vector2(904f, 980f);
                panel.anchoredPosition = new Vector2(0f, 500f);
                panelBorder.sizeDelta = new Vector2(904f, 980f);
                panelBacking.sizeDelta = new Vector2(900f, 976f);

                heading.rectTransform.anchoredPosition = new Vector2(0f, 444f);
                heading.rectTransform.sizeDelta = new Vector2(842f, 56f);
                SetType(heading, openingExchangePending ? 39 : 32);

                // The runner's notice, and the later opening pages, take the
                // tall box; the first exchange alone keeps its own.
                bool openingWithNotice = openingExchangePending &&
                    (showSecondWorldNotice || openingPage > 0);
                bool expandOpening = compactPortraitLayout && openingExchangePending;
                // Keep the top of the notice fixed; reserve room below it for
                // the larger single opening action, not for the later offer rows.
                float noticeHeight = expandOpening ? 705f : 770f;
                summary.rectTransform.anchoredPosition = new Vector2(0f, openingWithNotice ? 401f - noticeHeight * 0.5f : 198f);
                summary.rectTransform.sizeDelta = new Vector2(842f, openingWithNotice ? noticeHeight : 412f);
                SetType(summary, openingExchangePending ? 36 : 26);

                // The action column sits 22 px above the panel's inner
                // bottom edge so that the longest table body (both
                // conversations and every M07 bill) has a spare line.
                ApplyButtonGeometry(hanQiaoButton, hanQiaoLabel, new Vector2(0f, -76f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(shipwrightButton, shipwrightLabel, new Vector2(0f, -162f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(qiQueButton, qiQueLabel, new Vector2(0f, -248f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(reconcileButton, reconcileLabel, new Vector2(0f, -334f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(settleButton, settleLabel, new Vector2(0f, PortraitSettleY), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(openingContinueButton, openingContinueLabel,
                    new Vector2(0f, expandOpening ? -382f : -412f),
                    new Vector2(842f, expandOpening ? 132f : 72f), 36);
                if (!openingExchangePending)
                    PackTableRows();
                return;
            }

            panel.sizeDelta = new Vector2(904f, 328f);
            panel.anchoredPosition = new Vector2(0f, 174f);
            panelBorder.sizeDelta = new Vector2(904f, 328f);
            panelBacking.sizeDelta = new Vector2(900f, 324f);

            heading.rectTransform.anchoredPosition = new Vector2(0f, 138f);
            heading.rectTransform.sizeDelta = new Vector2(842f, 28f);
            SetType(heading, 19);

            bool openingNoticeOnDesktop = openingExchangePending &&
                (showSecondWorldNotice || openingPage > 0);
            summary.rectTransform.anchoredPosition = new Vector2(0f, openingNoticeOnDesktop ? 0f : 40.5f);
            summary.rectTransform.sizeDelta = new Vector2(842f, openingNoticeOnDesktop ? 244f : 165f);
            SetType(summary, 15);

            ApplyButtonGeometry(hanQiaoButton, hanQiaoLabel, new Vector2(-216f, -60f), new Vector2(414f, 34f), 14);
            ApplyButtonGeometry(shipwrightButton, shipwrightLabel, new Vector2(216f, -60f), new Vector2(414f, 34f), 14);
            ApplyButtonGeometry(qiQueButton, qiQueLabel, new Vector2(-216f, -102f), new Vector2(414f, 34f), 14);
            ApplyButtonGeometry(reconcileButton, reconcileLabel, new Vector2(216f, -102f), new Vector2(414f, 34f), 14);
            ApplyButtonGeometry(settleButton, settleLabel, new Vector2(280f, -142f), new Vector2(286f, 34f), 15);
            ApplyButtonGeometry(openingContinueButton, openingContinueLabel,
                new Vector2(280f, -142f), new Vector2(286f, 34f), 15);
            if (!openingExchangePending)
                PackTableRows();
        }

        // Landscape rows, bottom first, and the portrait column. With all five
        // actions on offer these are exactly the authored positions above.
        private static readonly float[] LandscapeRowY = { -142f, -102f, -60f };
        private const float PortraitSettleY = -430f;
        private const float PortraitLastOfferY = -334f;
        private const float PortraitRowStep = 86f;

        /// <summary>
        /// Packs the actions actually on offer against the bottom of the panel
        /// and gives every freed row to the table body, whose top edge never
        /// moves. Without Shen Li two actions are gone, which is exactly when
        /// the runner's news shares the body with Qi Que's debt and the M07
        /// bill; the panel itself never grows over the quay.
        /// </summary>
        private void PackTableRows()
        {
            var offers = new List<Button>(4);
            foreach (Button offer in new[] { hanQiaoButton, shipwrightButton, qiQueButton, reconcileButton })
            {
                if (offer.gameObject.activeSelf)
                    offers.Add(offer);
            }
            bool settleShown = settleButton.gameObject.activeSelf;
            float topEdge;

            if (portraitLayout)
            {
                float y = PortraitLastOfferY + PortraitRowStep * (offers.Count - 1);
                topEdge = settleShown ? PortraitSettleY + 36f : PortraitSettleY - 36f;
                foreach (Button offer in offers)
                {
                    ((RectTransform)offer.transform).anchoredPosition = new Vector2(0f, y);
                    topEdge = Mathf.Max(topEdge, y + 36f);
                    y -= PortraitRowStep;
                }
                // 14 px clear of the first action, as authored.
                float bodyTop = 198f + 206f;
                float bodyBottom = topEdge + 14f;
                summary.rectTransform.anchoredPosition = new Vector2(0f, (bodyTop + bodyBottom) / 2f);
                summary.rectTransform.sizeDelta = new Vector2(842f, bodyTop - bodyBottom);
                return;
            }

            // Two columns; an odd offer leaves its right cell to Settle.
            int offerRows = (offers.Count + 1) / 2;
            bool settleShares = settleShown && offers.Count % 2 == 1;
            int rows = offerRows + (settleShown && !settleShares ? 1 : 0);
            topEdge = LandscapeRowY[0] - 17f;
            for (int i = 0; i < offers.Count; i++)
            {
                int rowFromTop = i / 2;
                float rowY = LandscapeRowY[rows - 1 - rowFromTop];
                ((RectTransform)offers[i].transform).anchoredPosition =
                    new Vector2(i % 2 == 0 ? -216f : 216f, rowY);
                topEdge = Mathf.Max(topEdge, rowY + 17f);
            }
            if (settleShown)
            {
                float settleY = settleShares ? LandscapeRowY[rows - offerRows] : LandscapeRowY[0];
                ((RectTransform)settleButton.transform).anchoredPosition = new Vector2(280f, settleY);
                topEdge = Mathf.Max(topEdge, settleY + 17f);
            }
            // The body spans from just below the heading (top 123) to 1 px
            // above the topmost action: 165 px under three rows, 207 px under two.
            const float landscapeBodyTop = 123f;
            float landscapeBodyBottom = topEdge + 1f;
            summary.rectTransform.anchoredPosition =
                new Vector2(0f, (landscapeBodyTop + landscapeBodyBottom) / 2f);
            summary.rectTransform.sizeDelta =
                new Vector2(842f, landscapeBodyTop - landscapeBodyBottom);
        }

        private static void ApplyButtonGeometry(
            Button button, Text label, Vector2 position, Vector2 size, int fontSize)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            SetType(label, fontSize);
        }

        private static void SetType(Text label, int size)
        {
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        public void Refresh()
        {
            if (disposed || checkingFeeEvidence) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = summary.font = hanQiaoLabel.font = shipwrightLabel.font =
                qiQueLabel.font = reconcileLabel.font = settleLabel.font = openingContinueLabel.font = font;

            heading.text = Copy("m09.berth_table.heading", zh);
            string secondWorldNotice = showSecondWorldNotice
                ? Copy("m09.berth_table.second_world_notice", zh)
                : string.Empty;
            if (openingExchangePending)
            {
                // The host records this notice on successful open. Show it
                // even if the player closes the panel without pressing Continue.
                summary.text = OpeningPageText(openingPage, session.BaseBerths, session.CurrentShortfall,
                        session.PendingNames, zh) +
                    (openingPage == 0 && showSecondWorldNotice ? "\n\n" + secondWorldNotice : string.Empty);
                openingContinueLabel.text = Copy(openingPage < OpeningPageCount - 1
                    ? "m09.berth_table.opening_next"
                    : "m09.berth_table.opening_continue", zh);
                openingContinueButton.gameObject.SetActive(true);
                openingContinueButton.interactable = !settling && !session.IsSettled;
                hanQiaoButton.gameObject.SetActive(false);
                shipwrightButton.gameObject.SetActive(false);
                qiQueButton.gameObject.SetActive(false);
                reconcileButton.gameObject.SetActive(false);
                settleButton.gameObject.SetActive(false);
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, openingContinueButton);
                return;
            }
            openingContinueButton.gameObject.SetActive(false);

            string debtNote = session.QiDebtDisclosedHere
                ? Copy("m09.berth_table.note.debt", zh)
                : string.Empty;
            string shenNote = session.ShenReconciled
                ? Copy("m09.berth_table.note.shen_reconciled", zh)
                : (!session.ShenLiPresent
                    ? Copy("m09.berth_table.note.shen_absent", zh)
                    : string.Empty);
            string tableLine = session.CurrentShortfall > 0
                ? string.Format(Copy("m09.berth_table.table.short", zh), session.CurrentShortfall)
                : Copy("m09.berth_table.table.full", zh);
            // Both conversations may occur in either order. Never let
            // reconciliation hide the actual price of Qi Que's cargo deal,
            // or either conversation hide the remaining names.
            string debtMoment = session.QiDebtDisclosedHere
                ? "\n" + Copy("m09.berth_table.debt_moment", zh)
                : string.Empty;
            string shenMoment = session.ShenReconciled
                ? "\n" + Copy("m09.berth_table.shen_moment", zh)
                : string.Empty;

            // What the Red Salt night still costs is on the table before the
            // player chooses. It never changes a berth count.
            string routeCosts = RouteCostRow(session.M07RouteCosts, zh);

            summary.text = string.Format(Copy("m09.berth_table.summary", zh),
                    session.TotalBerths, session.PendingNames, session.CurrentShortfall) +
                debtNote + shenNote + "\n" +
                (routeCosts.Length > 0 ? routeCosts + "\n" : string.Empty) +
                (secondWorldNoticeInTableBody ? secondWorldNotice + "\n" : string.Empty) +
                tableLine + debtMoment + shenMoment;

            hanQiaoLabel.text = RpgChoiceConsequences.Label(
                Copy("m09.berth_table.choice.han_qiao", zh),
                string.Format(Copy("m09.berth_table.choice.han_qiao_cost", zh), hanQiaoGain),
                zh);
            shipwrightLabel.text = session.ShenLiPresent
                ? RpgChoiceConsequences.Label(
                    Copy("m09.berth_table.choice.shipwright", zh),
                    string.Format(Copy("m09.berth_table.choice.shipwright_cost.shen_li", zh), shipwrightGain),
                    zh)
                : RpgChoiceConsequences.Label(
                    Copy("m09.berth_table.choice.shipwright", zh),
                    string.Format(Copy("m09.berth_table.choice.shipwright_cost.paid", zh), shipwrightGain),
                    zh);
            qiQueLabel.text = RpgChoiceConsequences.Label(
                Copy("m09.berth_table.choice.qi_que", zh),
                string.Format(Copy("m09.berth_table.choice.qi_que_cost", zh), qiQueGain),
                zh);
            reconcileLabel.text = Copy("m09.berth_table.choice.reconcile", zh);
            settleLabel.text = Copy("m09.berth_table.choice.settle", zh);

            bool active = !session.IsSettled && !settling;
            bool hanUsed = (session.NegotiatedExchanges & M09BerthExchangeFlags.HanQiaoCivilianVoyage) != 0;
            bool shipUsed = (session.NegotiatedExchanges & M09BerthExchangeFlags.ShipwrightExtraBerths) != 0;
            bool qiUsed = (session.NegotiatedExchanges & M09BerthExchangeFlags.QiQueCargoVoyage) != 0;

            hanQiaoButton.gameObject.SetActive(!session.IsSettled);
            hanQiaoButton.interactable = active && !hanUsed &&
                session.OfficialRegistrationEffective;

            bool paidDealObserved = !session.ShenLiPresent && ReadShipwrightFeeEvidence();
            if (disposed || CanvasDestroyed())
            {
                Dispose();
                return;
            }
            shipwrightButton.gameObject.SetActive(!session.IsSettled &&
                (session.ShenLiPresent || paidDealObserved));
            shipwrightButton.interactable = active && !shipUsed &&
                (session.ShenLiPresent || paidDealObserved);

            qiQueButton.gameObject.SetActive(!session.IsSettled);
            qiQueButton.interactable = active && !qiUsed;

            reconcileButton.gameObject.SetActive(!session.IsSettled && session.ShenLiPresent);
            reconcileButton.interactable = active && session.ShenLiPresent && !session.ShenReconciled;

            settleButton.gameObject.SetActive(!session.IsSettled);
            settleButton.interactable = active;

            ShowAvailability(hanQiaoButton, hanQiaoLabel);
            ShowAvailability(shipwrightButton, shipwrightLabel);
            ShowAvailability(qiQueButton, qiQueLabel);
            ShowAvailability(reconcileButton, reconcileLabel);
            ShowAvailability(settleButton, settleLabel);
            // Which actions are on offer decides how much room the body has.
            ApplyLayoutGeometry();
            if (active)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, settleButton);
        }

        // The shared disabled tint only halves the dark fill's alpha, which on
        // this dark backing is almost the resting fill: an unavailable exchange
        // (Han Qiao without stamped papers, a used exchange) would read as
        // pressable. Dim its label too, but do not hide the option from
        // players on the narrow layout when they are choosing a route.
        private static readonly Color AvailableLabelInk = RpgUiTheme.CardInkColor;
        private static readonly Color UnavailableLabelInk = new Color(
            RpgUiTheme.CardInkColor.r, RpgUiTheme.CardInkColor.g, RpgUiTheme.CardInkColor.b, 0.75f);

        private static readonly (M07RouteCostFlags Flag, string Key)[] RouteCostItems =
        {
            (M07RouteCostFlags.HarborSupplyDebt, "m09.berth_table.route_costs.harbor_supply_debt"),
            (M07RouteCostFlags.FreightCapacityLoss, "m09.berth_table.route_costs.freight_capacity_loss"),
            (M07RouteCostFlags.PumpOverhaulShiftCost, "m09.berth_table.route_costs.pump_overhaul_shift"),
            (M07RouteCostFlags.PierRepairAndInjuryCost, "m09.berth_table.route_costs.pier_repair_injury"),
            (M07RouteCostFlags.FallbackTransferCost, "m09.berth_table.route_costs.fallback_transfer"),
        };

        /// <summary>
        /// One ledger row naming each recorded M07 route cost in flag-bit
        /// order, or empty when nothing known was recorded. Never "none".
        /// </summary>
        public static string RouteCostRow(M07RouteCostFlags costs, bool chinese)
        {
            string items = string.Empty;
            foreach (var (flag, key) in RouteCostItems)
            {
                if ((costs & flag) == 0)
                    continue;
                if (items.Length > 0)
                    items += chinese ? "\uFF1B" : "; ";
                items += Copy(key, chinese);
            }
            return items.Length == 0
                ? string.Empty
                : string.Format(Copy("m09.berth_table.route_costs.heading", chinese), items);
        }

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private static void ShowAvailability(Button button, Text label)
        {
            label.color = button.interactable ? AvailableLabelInk : UnavailableLabelInk;
        }

        private static bool CanInvoke(Button button)
        {
            return button != null && button.IsActive() && button.IsInteractable();
        }

        // The scene callback observes an existing payment, not a new charge.
        // Block nested UI actions and refreshes while it is being evaluated.
        private bool ReadShipwrightFeeEvidence()
        {
            checkingFeeEvidence = true;
            try { return shipwrightFeePaidInWorld(); }
            finally { checkingFeeEvidence = false; }
        }

        /// <summary>
        /// The opening's pages. Qi Que names her eighteen beds only when the
        /// boat really has eighteen before any exchange (SCENE_SCRIPT_M09
        /// 分支: 本班实际可用正好十八床).
        /// </summary>
        internal static string OpeningPageText(int page, int baseBerths, bool zh) =>
            OpeningPageText(page, baseBerths, 0, zh);

        internal static string OpeningPageText(int page, int baseBerths, int shortfall, bool zh) =>
            OpeningPageText(page, baseBerths, shortfall, M09WaitingList.AuthoredBaseRows, zh);

        internal static string OpeningPageText(int page, int baseBerths, int shortfall, int pendingNames, bool zh)
        {
            if (page >= FirstListPage && page < SortingPage)
                return ListPageText(page - FirstListPage, pendingNames, zh);
            switch (page)
            {
                case 0:
                    return Copy("m09.berth_table.opening_exchange", zh);
                case 1:
                    return Copy("m09.berth_table.opening_argument", zh);
                case 2:
                    return Copy("m09.berth_table.opening_pencil", zh) +
                        (baseBerths == M09BerthTableFacts.DefaultBaseBerths
                            ? Copy("m09.berth_table.opening_eighteen", zh)
                            : string.Empty) +
                        "\n" + Copy("m09.berth_table.opening_eight_decks", zh);
                default:
                    return Copy("m09.berth_table.opening_sorting", zh) +
                        (shortfall > 0
                            ? string.Format(Copy("m09.berth_table.opening_still_short", zh),
                                CountWord(shortfall, zh))
                            : string.Empty);
            }
        }

        /// <summary>
        /// One page of the waiting list. Lan Ruo's line follows the last
        /// page when RC-03 queued her for this run (one more name waiting).
        /// </summary>
        internal static string ListPageText(int listPage, int pendingNames, bool zh)
        {
            string text = Copy("m09.berth_table.list.page" + (listPage + 1), zh);
            if (listPage == ListPageCount - 1 &&
                pendingNames >= M09WaitingList.AuthoredBaseRows + M09WaitingList.LanRuoRows)
                text += "\n" + Copy("m09.berth_table.list.lan_ruo", zh);
            return text;
        }

        // Small counts read as words in Chinese prose ("差五张床"); the
        // words live in the table, digits past its end.
        private static string CountWord(int count, bool zh)
        {
            string[] words = Copy("m09.berth_table.count_words", zh).Split('|');
            return count >= 0 && count < words.Length ? words[count] : count.ToString();
        }

        private void HandleOpeningContinue()
        {
            if (disposed || settling || checkingFeeEvidence || !openingExchangePending)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (!CanInvoke(openingContinueButton))
                return;

            if (openingPage < OpeningPageCount - 1)
            {
                openingPage++;
                ApplyLayoutGeometry();
                Refresh();
                return;
            }

            openingExchangePending = false;
            // Restore the original typography and geometry once choices appear.
            ApplyLayoutGeometry();
            Action read = onOpeningExchangeRead;
            onOpeningExchangeRead = null;
            read?.Invoke();
            if (disposed || CanvasDestroyed())
            {
                Dispose();
                return;
            }
            Refresh();
        }

        private void HandleExchange(Button button, M09BerthExchangeFlags exchange, int gain)
        {
            if (disposed || settling || checkingFeeEvidence || session.IsSettled)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            if (!CanInvoke(button)) return;

            bool needsPaidDeal = exchange == M09BerthExchangeFlags.ShipwrightExtraBerths &&
                !session.ShenLiPresent;
            if (needsPaidDeal)
            {
                bool paid = ReadShipwrightFeeEvidence();
                if (disposed || CanvasDestroyed())
                {
                    Dispose();
                    return;
                }
                if (!paid || !CanInvoke(button)) return;
            }
            if (session.TryNegotiateExchange(exchange, gain,
                    shipwrightFeePaid: needsPaidDeal))
                Refresh();
        }

        private void HandleReconcile()
        {
            if (disposed || settling || checkingFeeEvidence || session.IsSettled)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            if (!CanInvoke(reconcileButton)) return;

            if (session.TryPlayShenReconciliation())
                Refresh();
        }

        private void HandleSettle()
        {
            if (disposed || settling || checkingFeeEvidence || session.IsSettled)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            if (!CanInvoke(settleButton)) return;

            settling = true;
            Refresh();
            try
            {
                onSettleRequested?.Invoke(session);
                if (session.IsSettled)
                    onSettleRequested = null;
            }
            finally
            {
                settling = false;
                if (!disposed) Refresh();
            }
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || heading == null || summary == null ||
                hanQiaoButton == null || hanQiaoLabel == null ||
                shipwrightButton == null || shipwrightLabel == null ||
                qiQueButton == null || qiQueLabel == null ||
                reconcileButton == null || reconcileLabel == null ||
                settleButton == null || settleLabel == null ||
                openingContinueButton == null || openingContinueLabel == null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onSettleRequested = null;
            RpgUiLocalization.Changed -= Refresh;
            if (hanQiaoButton != null) hanQiaoButton.onClick.RemoveAllListeners();
            if (shipwrightButton != null) shipwrightButton.onClick.RemoveAllListeners();
            if (qiQueButton != null) qiQueButton.onClick.RemoveAllListeners();
            if (reconcileButton != null) reconcileButton.onClick.RemoveAllListeners();
            if (settleButton != null) settleButton.onClick.RemoveAllListeners();
            if (openingContinueButton != null) openingContinueButton.onClick.RemoveAllListeners();
            onOpeningExchangeRead = null;
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
