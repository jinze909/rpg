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
        private readonly M09BerthTableSession session;
        private readonly bool showSecondWorldNotice;
        private readonly int hanQiaoGain;
        private readonly int shipwrightGain;
        private readonly int qiQueGain;
        // Scene-owned evidence of an already-paid shipyard deal. No money
        // is created, charged, or inferred by the UI.
        private readonly Func<bool> shipwrightFeePaidInWorld;
        private Action<M09BerthTableSession> onSettleRequested;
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
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M09BerthTableView(
            Transform parent,
            M09BerthTableSession session,
            Action<M09BerthTableSession> onSettleRequested,
            int hanQiaoGain = 3,
            int shipwrightGain = 2,
            int qiQueGain = 3,
            Func<bool> shipwrightFeePaidInWorld = null,
            bool showSecondWorldNotice = false)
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

            // The live quay can render the table before Selectable restores its
            // color tween. The Image itself must remain dark even with a white
            // CanvasRenderer tint, including all the unfocused offers.
            KeepInkReadable(hanQiaoButton);
            KeepInkReadable(shipwrightButton);
            KeepInkReadable(qiQueButton);
            KeepInkReadable(reconcileButton);
            KeepInkReadable(settleButton);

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
                SetType(heading, 32);

                summary.rectTransform.anchoredPosition = new Vector2(0f, 198f);
                summary.rectTransform.sizeDelta = new Vector2(842f, 412f);
                SetType(summary, 26);

                ApplyButtonGeometry(hanQiaoButton, hanQiaoLabel, new Vector2(0f, -58f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(shipwrightButton, shipwrightLabel, new Vector2(0f, -144f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(qiQueButton, qiQueLabel, new Vector2(0f, -230f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(reconcileButton, reconcileLabel, new Vector2(0f, -316f), new Vector2(842f, 72f), 27);
                ApplyButtonGeometry(settleButton, settleLabel, new Vector2(0f, -412f), new Vector2(842f, 72f), 27);
                return;
            }

            panel.sizeDelta = new Vector2(904f, 328f);
            panel.anchoredPosition = new Vector2(0f, 174f);
            panelBorder.sizeDelta = new Vector2(904f, 328f);
            panelBacking.sizeDelta = new Vector2(900f, 324f);

            heading.rectTransform.anchoredPosition = new Vector2(0f, 138f);
            heading.rectTransform.sizeDelta = new Vector2(842f, 28f);
            SetType(heading, 19);

            summary.rectTransform.anchoredPosition = new Vector2(0f, 44f);
            summary.rectTransform.sizeDelta = new Vector2(842f, 150f);
            SetType(summary, 15);

            ApplyButtonGeometry(hanQiaoButton, hanQiaoLabel, new Vector2(-216f, -60f), new Vector2(414f, 34f), 14);
            ApplyButtonGeometry(shipwrightButton, shipwrightLabel, new Vector2(216f, -60f), new Vector2(414f, 34f), 14);
            ApplyButtonGeometry(qiQueButton, qiQueLabel, new Vector2(-216f, -102f), new Vector2(414f, 34f), 14);
            ApplyButtonGeometry(reconcileButton, reconcileLabel, new Vector2(216f, -102f), new Vector2(414f, 34f), 14);
            ApplyButtonGeometry(settleButton, settleLabel, new Vector2(280f, -142f), new Vector2(286f, 34f), 15);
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
                qiQueLabel.font = reconcileLabel.font = settleLabel.font = font;

            heading.text = zh
                ? "第二班接驳 · 船舱床位表"
                : "SECOND FERRY · CABIN BERTH TABLE";

            string debtNote = session.QiDebtDisclosedHere
                ? (zh ? "  ｜  祁雀已摊开船贷" : "  |  Qi Que told you about the ship loan")
                : string.Empty;
            string shenNote = session.ShenReconciled
                ? (zh ? "  ｜  已与沈砾谈妥各自打算" : "  |  You and Shen Li compared lists")
                : (!session.ShenLiPresent
                    ? (zh ? "  ｜  沈砾未同行" : "  |  Shen Li isn't with you")
                    : string.Empty);
            string tableLine = session.CurrentShortfall > 0
                ? (zh
                    ? $"床位表四个角压着祁雀的杯子。排到最后还差 {session.CurrentShortfall} 张床；排不上的名字不划掉，留给下一班。"
                    : $"Qi Que's cups pin the corners of the berth table. You're still {session.CurrentShortfall} beds short; names that don't fit stay on the list for the next run.")
                : (zh
                    ? "床位表又改了一遍。这一回，没有一个名字被挤出去。"
                    : "The berth table gets redrawn once more. This time, no name is squeezed out.");
            string secondWorldNotice = showSecondWorldNotice
                ? (zh
                    ? "跑船人带来消息：祁雀老友的货船在回澜关附近被军方“借用”了。她只说“知道了”，没多问，也没多说；之后常把海峡地图摊开，手指沿东岸航道挪到回澜关，就停在那里。"
                    : "A runner brought word that the army had “borrowed” a friend's cargo ship near Huilan Pass. Qi Que only said, “I see,” and asked nothing more; since then, her finger keeps tracing the east-shore route on the strait map until it stops at Huilan Pass.")
                : string.Empty;
            // Both conversations may occur in either order. Never let
            // reconciliation hide the actual price of Qi Que's cargo deal,
            // or either conversation hide the remaining names.
            string debtMoment = session.QiDebtDisclosedHere
                ? (zh
                    ? "\n祁雀：“船还押在临潮港务署，债主是韩峤管的账。让一个载货航次，就是晚还一期。”"
                    : "\nQi Que: \"The ship's mortgaged to the harbor office, and Han Qiao keeps that ledger. Giving up a cargo run means paying late.\"")
                : string.Empty;
            string shenMoment = session.ShenReconciled
                ? (zh
                    ? "\n沈砾把铅笔还给你：“靠上东岸码头，我再亲口问蕊亚走不走。”"
                    : "\nShen Li hands the pencil back: \"When we dock on the east shore, I'll ask Ruiya myself whether she's coming.\"")
                : string.Empty;

            summary.text = (zh
                ? $"铺位 {session.TotalBerths}  ｜  等着上船的名字 {session.PendingNames}  ｜  尚缺铺位：{session.CurrentShortfall}{debtNote}{shenNote}\n"
                : $"Berths: {session.TotalBerths}  |  Names waiting: {session.PendingNames}  |  Short: {session.CurrentShortfall}{debtNote}{shenNote}\n") +
                secondWorldNotice + (showSecondWorldNotice ? "\n" : string.Empty) +
                tableLine + debtMoment + shenMoment;

            hanQiaoLabel.text = RpgChoiceConsequences.Label(
                zh ? "找韩峤批民用航次" : "Ask Han Qiao for a run",
                zh ? $"+{hanQiaoGain}，需盖印户籍" : $"+{hanQiaoGain}, stamped papers",
                zh);
            shipwrightLabel.text = session.ShenLiPresent
                ? RpgChoiceConsequences.Label(
                    zh ? "找修船匠加铺" : "Shipwright's bunks",
                    zh ? $"+{shipwrightGain}，沈砾教徒弟两天" : $"+{shipwrightGain}, Shen Li teaches 2 days",
                    zh)
                : RpgChoiceConsequences.Label(
                    zh ? "找修船匠加铺" : "Shipwright's bunks",
                    zh ? $"+{shipwrightGain}，已付修船费" : $"+{shipwrightGain}, fee already paid",
                    zh);
            qiQueLabel.text = RpgChoiceConsequences.Label(
                zh ? "请祁雀让出载货航次" : "Ask Qi Que for her cargo run",
                zh ? $"+{qiQueGain}，谈船工分成" : $"+{qiQueGain}, crew's cut",
                zh);
            reconcileLabel.text = zh
                ? "“把我们的名单摆到一张桌上。”"
                : "\"Let's put both our lists on one table.\"";
            settleLabel.text = zh
                ? "就按这张床位表走"
                : "Go with this berth table";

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
        // pressable. Dim its label too, still legible on the dark bar.
        private static readonly Color AvailableLabelInk = RpgUiTheme.CardInkColor;
        private static readonly Color UnavailableLabelInk = new Color(
            RpgUiTheme.CardInkColor.r, RpgUiTheme.CardInkColor.g, RpgUiTheme.CardInkColor.b, 0.55f);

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
                settleButton == null || settleLabel == null;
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
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
