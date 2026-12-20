using System;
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
        private readonly int hanQiaoGain;
        private readonly int shipwrightGain;
        private readonly int qiQueGain;
        // Scene-owned evidence of an already-paid shipyard deal. No money
        // is created, charged, or inferred by the UI.
        private readonly Func<bool> shipwrightFeePaidInWorld;
        private Action<M09BerthTableSession> onSettleRequested;
        private Action onOpeningExchangeRead;
        private bool openingExchangePending;
        private bool portraitLayout;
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

                bool openingWithNotice = openingExchangePending && showSecondWorldNotice;
                summary.rectTransform.anchoredPosition = new Vector2(0f, openingWithNotice ? 16f : 198f);
                summary.rectTransform.sizeDelta = new Vector2(842f, openingWithNotice ? 770f : 412f);
                SetType(summary, openingExchangePending ? 36 : 26);

                ApplyButtonGeometry(hanQiaoButton, hanQiaoLabel, new Vector2(0f, -58f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(shipwrightButton, shipwrightLabel, new Vector2(0f, -144f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(qiQueButton, qiQueLabel, new Vector2(0f, -230f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(reconcileButton, reconcileLabel, new Vector2(0f, -316f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(settleButton, settleLabel, new Vector2(0f, -412f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(openingContinueButton, openingContinueLabel,
                    new Vector2(0f, -412f), new Vector2(842f, 72f), 36);
                FitFirstVisitCargoCopy();
                return;
            }

            panel.sizeDelta = new Vector2(904f, 328f);
            panel.anchoredPosition = new Vector2(0f, 174f);
            panelBorder.sizeDelta = new Vector2(904f, 328f);
            panelBacking.sizeDelta = new Vector2(900f, 324f);

            heading.rectTransform.anchoredPosition = new Vector2(0f, 138f);
            heading.rectTransform.sizeDelta = new Vector2(842f, 28f);
            SetType(heading, 19);

            bool openingNoticeOnDesktop = openingExchangePending && showSecondWorldNotice;
            // The table body spans from just below the heading (top 123) to
            // just above the first exchange row (bottom -42), so the M07
            // ledger row fits beside both conversations (8 English lines at
            // ~20 px) with a few pixels to spare, without moving any control.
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
            FitFirstVisitCargoCopy();
        }

        private void FitFirstVisitCargoCopy()
        {
            summary.lineSpacing = 1f;
            if (openingExchangePending || !showSecondWorldNotice || session.ShenLiPresent ||
                !session.QiDebtDisclosedHere || RpgUiLocalization.Language != RpgUiLocalization.English ||
                summary.font == null || summary.pixelsPerUnit <= 0f)
                return;

            // The first-visit English notice has dense leading at native
            // portrait resolution. Separate its lines without shrinking the
            // ink or moving any control, then include that leading in the fit.
            if (portraitLayout) summary.lineSpacing = 1.125f;

            // Keep the original ink size and panel foot. Raise the heading
            // only by the space the settled cargo quote actually needs.
            var body = summary.rectTransform;
            Vector2 bodySize = body.sizeDelta;
            var settings = summary.GetGenerationSettings(bodySize);
            float preferred = summary.cachedTextGeneratorForLayout.GetPreferredHeight(summary.text, settings)
                / summary.pixelsPerUnit;
            if (preferred <= bodySize.y || float.IsNaN(preferred) || float.IsInfinity(preferred))
                return;

            float extra = Mathf.Min(portraitLayout ? 168f : 112f,
                Mathf.Ceil(preferred - bodySize.y) + 4f);
            Vector2 delta = new Vector2(0f, extra);
            Vector2 half = delta * 0.5f;
            panel.sizeDelta += delta;
            panel.anchoredPosition += half;
            panelBorder.sizeDelta += delta;
            panelBacking.sizeDelta += delta;
            heading.rectTransform.anchoredPosition += half;
            body.sizeDelta += delta;
            ((RectTransform)hanQiaoButton.transform).anchoredPosition -= half;
            ((RectTransform)shipwrightButton.transform).anchoredPosition -= half;
            ((RectTransform)qiQueButton.transform).anchoredPosition -= half;
            ((RectTransform)reconcileButton.transform).anchoredPosition -= half;
            ((RectTransform)settleButton.transform).anchoredPosition -= half;
            ((RectTransform)openingContinueButton.transform).anchoredPosition -= half;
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
                summary.text = Copy("m09.berth_table.opening_exchange", zh) +
                    (showSecondWorldNotice ? "\n\n" + secondWorldNotice : string.Empty);
                openingContinueLabel.text = Copy("m09.berth_table.opening_continue", zh);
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
                secondWorldNotice + (showSecondWorldNotice ? "\n" : string.Empty) +
                tableLine + debtMoment + shenMoment;

            // The same view refreshes after a deal or language change. Start
            // from the authored geometry, then measure the new complete text.
            if (!session.ShenLiPresent && showSecondWorldNotice)
                ApplyLayoutGeometry();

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
