using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>How the shipwright's extra berths were paid for, if taken.</summary>
    public enum M09ShipwrightRecap
    {
        None = 0,
        ShenLiTaught = 1,
        FeePaid = 2
    }

    /// <summary>
    /// Bottom-safe UGUI interaction for the authored M09 night approach.
    /// The host supplies the household size observed at roll call and an
    /// independent actual-boarding check; this view cannot mint a rescue.
    /// </summary>
    public sealed class M09EastShoreNightCrossingView : IDisposable
    {
        private const float PhonePrimaryControlHeight = 136f;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choices = new Button[3];
        private readonly Text[] labels = new Text[3];
        private readonly Button finishButton;
        private readonly Text finishLabel;
        private readonly M09EastShoreNightCrossingSession session;
        private readonly int observedHouseholdSize;
        private readonly bool shenLiPresentAtJetty;
        // SCENE_SCRIPT_M09 二: the berth table only shows Qi Que's debt line;
        // the pastry, why she kept quiet and the afternoon on the quay with
        // the crew open the night run when her cargo voyage was given up.
        private readonly bool qiQueGaveUpCargoRun;
        // SCENE_SCRIPT_M09 二·修船匠加铺: when the berth table took the
        // shipwright's extra berths, the night run first recalls how they
        // were paid for: Shen Li staying two days to teach his apprentice,
        // or, when she had gone her own way, his fee paid at the yard's rate.
        private readonly M09ShipwrightRecap shipwrightRecap;
        private readonly Func<int, bool> confirmActuallyBoarded;
        private Action<M09EastShoreNightCrossingSession> onCompleted;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool delivered;
        private bool disposed;
        private RpgDialoguePager pager;
        private Text nextLabel;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        public M09EastShoreNightCrossingSession Session => session;
        public RectTransform Panel => panel;
        public Text Body => body;
        /// <summary>Reads the night crossing a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button ListenOrProceedButton => choices[0];
        public Button RiskOrRefuseButton => choices[1];
        public Button DeferButton => choices[2];
        public Button FinishButton => finishButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        internal static string ShipwrightRecapText(M09ShipwrightRecap recap, bool zh) =>
            recap == M09ShipwrightRecap.ShenLiTaught
                ? Copy("m09.east_shore.before.shipwright_shen", zh)
                : recap == M09ShipwrightRecap.FeePaid
                    ? Copy("m09.east_shore.before.shipwright_paid", zh)
                    : string.Empty;

        public M09EastShoreNightCrossingView(
            Transform parent,
            M09EastShoreNightCrossingSession session,
            int observedHouseholdSize,
            Func<int, bool> confirmActuallyBoarded,
            Action<M09EastShoreNightCrossingSession> onCompleted,
            bool shenLiPresentAtJetty = false,
            bool qiQueGaveUpCargoRun = false,
            M09ShipwrightRecap shipwrightRecap = M09ShipwrightRecap.None)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            if (observedHouseholdSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(observedHouseholdSize));
            this.confirmActuallyBoarded = confirmActuallyBoarded ??
                throw new ArgumentNullException(nameof(confirmActuallyBoarded));
            this.onCompleted = onCompleted ?? throw new ArgumentNullException(nameof(onCompleted));
            this.observedHouseholdSize = observedHouseholdSize;
            this.shenLiPresentAtJetty = shenLiPresentAtJetty;
            this.qiQueGaveUpCargoRun = qiQueGaveUpCargoRun;
            this.shipwrightRecap = shipwrightRecap;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M09 east shore night ferry canvas", 139).gameObject;

            var holder = new GameObject("M09 night ferry bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(0f, 130f);
            panel.sizeDelta = new Vector2(904f, 248f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M09 night ferry border",
                new Vector2(904f, 248f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M09 night ferry backing",
                new Vector2(900f, 244f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 94f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 7f), new Vector2(842f, 138f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                choices[i] = RpgUiTheme.CreateButton(
                    panel, "M09 night ferry choice " + i,
                    new Vector2(-280f + i * 280f, -87f),
                    new Vector2(270f, 36f), 14, out labels[i]);
                choices[i].onClick.AddListener(() => Choose(index));
            }
            finishButton = RpgUiTheme.CreateButton(
                panel, "M09 night ferry commit outcome",
                new Vector2(0f, -102f), new Vector2(320f, 36f),
                15, out finishLabel);
            finishButton.onClick.AddListener(Finish);

            // The crossing is read a page at a time at the body's own size
            // (no best-fit shrinking); the choices wait for the last page.
            // The heading names the place and turns to Ruiya while she speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Ruiya", "蕊亚", "Shen Li", "沈砾", "You", "你", "Qi Que", "祁雀");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            // Each spoken line gets its own page under her nameplate.
            pager.SpeakerPages = true;
            // Keep the 106px reading area above a separate 32px footer.
            // The finish control is only shown when choices are hidden.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choices);
            pager.HoldChoices(finishButton);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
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
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading &&
                string.Equals(completedPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = shortPortrait ? 980f : portrait ? 760f : 248f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 500f : portrait ? 390f : 130f);

            SetRect(heading.rectTransform, 0f,
                shortPortrait ? 442f : portrait ? 332f : 94f,
                842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f,
                shortPortrait ? 214f : portrait ? 130f : 7f,
                842f, shortPortrait ? 384f : portrait ? 320f : 138f);
            SetType(body, portrait ? 29 : 15);

            for (int i = 0; i < choices.Length; i++)
            {
                float x = portrait ? 0f : -280f + 280f * i;
                float y = shortPortrait ? (-68f - 150f * i) : portrait ? (-104f - 86f * i) : -87f;
                SetRect((RectTransform)choices[i].transform, x, y,
                    portrait ? 842f : 270f,
                    shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 36f);
                SetType(labels[i], portrait ? 28 : 14);
            }

            SetRect((RectTransform)finishButton.transform, 0f,
                shortPortrait ? -368f : portrait ? -276f : -102f,
                portrait ? 842f : 320f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 36f);
            SetType(finishLabel, portrait ? 28 : 15);

            var next = pager.NextButton;
            var nextRect = (RectTransform)next.transform;
            nextRect.pivot = shortPortrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(124f, 38f) : new Vector2(64f, 26f);
            SetType(nextLabel, shortPortrait ? 30 : portrait ? 24 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait
                ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait
                ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                if (!delivered)
                {
                    Button preferred = finishButton.interactable ? finishButton : choices[0];
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(preferred));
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

        private string CurrentPassageKey() =>
            $"{session.Stage}:{session.Outcome}:{session.AvailableBerths}:{session.RuiyaConsented}:{session.ConfirmedHouseholdSize}:{session.ActuallyBoardedCount}:{delivered}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (!samePassage)
                completedPassageKey = null;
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
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = finishLabel.font = font;
            for (int i = 0; i < labels.Length; i++)
                labels[i].font = font;
            for (int i = 0; i < choices.Length; i++)
            {
                choices[i].gameObject.SetActive(false);
                choices[i].interactable = false;
            }
            finishButton.gameObject.SetActive(false);
            finishButton.interactable = false;

            heading.text = Copy("m09.east_shore.heading", zh);
            switch (session.Stage)
            {
                case M09NightCrossingStage.FogApproach:
                    body.text = ShipwrightRecapText(shipwrightRecap, zh) +
                        (qiQueGaveUpCargoRun
                            ? Copy("m09.east_shore.before.qi_que", zh) : string.Empty) +
                        Copy("m09.east_shore.fog.body", zh) +
                        // BANTER_LINES 航行与雾·夜航: only on her own boat.
                        (qiQueGaveUpCargoRun
                            ? Copy("m09.east_shore.fog.qi_que_hush", zh) : string.Empty);
                    Show(0, Copy("m09.east_shore.fog.listen", zh));
                    Show(1, Copy("m09.east_shore.fog.row_blind", zh));
                    break;
                case M09NightCrossingStage.PatrolPassing:
                    body.text = Copy("m09.east_shore.patrol.body", zh);
                    Show(0, Copy("m09.east_shore.patrol.hold", zh));
                    Show(1, Copy("m09.east_shore.patrol.row_now", zh));
                    break;
                case M09NightCrossingStage.PatrolAlerted:
                    body.text = Copy("m09.east_shore.alerted.body", zh);
                    Show(0, Copy("m09.east_shore.alerted.hide", zh));
                    break;
                case M09NightCrossingStage.ClearApproach:
                    body.text = Copy("m09.east_shore.clear.body", zh);
                    Show(0, Copy("m09.east_shore.clear.jetty", zh));
                    break;
                case M09NightCrossingStage.JettyRollCall:
                    bool enoughBerths = observedHouseholdSize <= session.AvailableBerths;
                    string question = shenLiPresentAtJetty
                        ? Copy("m09.east_shore.roll_call.question.shen_li", zh)
                        : Copy("m09.east_shore.roll_call.question.you", zh);
                    string answerPrompt = enoughBerths
                        ? Copy("m09.east_shore.roll_call.prompt.enough", zh)
                        : Copy("m09.east_shore.roll_call.prompt.short", zh);
                    body.text = Copy("m09.east_shore.roll_call.body", zh) +
                        "\n" + string.Format(Copy("m09.east_shore.roll_call.list", zh),
                            observedHouseholdSize, session.AvailableBerths) +
                        "\n" + question + "\n" + answerPrompt;
                    Show(0, enoughBerths
                        ? Copy("m09.east_shore.roll_call.board", zh)
                        : Copy("m09.east_shore.roll_call.next_ferry", zh));
                    Show(1, Copy("m09.east_shore.roll_call.stay", zh));
                    Show(2, enoughBerths
                        ? Copy("m09.east_shore.roll_call.keep_listed", zh)
                        : Copy("m09.east_shore.roll_call.leave_open", zh));
                    break;
                case M09NightCrossingStage.AwaitingActualBoarding:
                    body.text = Copy("m09.east_shore.boarding.body", zh) +
                        "\n" + string.Format(Copy("m09.east_shore.free_berths", zh), session.AvailableBerths);
                    Show(0, Copy("m09.east_shore.boarding.watch", zh));
                    Show(1, Copy("m09.east_shore.boarding.cannot", zh));
                    break;
                case M09NightCrossingStage.Completed:
                    string recruiter = "\n" + (session.Outcome == M09RuiyaOutcome.Rescued
                        ? Copy("m09.east_shore.recruiter.rescued", zh)
                        : Copy("m09.east_shore.recruiter.other", zh));
                    body.text = (session.Outcome == M09RuiyaOutcome.Rescued
                        ? string.Format(Copy("m09.east_shore.completed.rescued", zh), session.ActuallyBoardedCount)
                        : session.Outcome == M09RuiyaOutcome.Deferred
                            ? (session.RuiyaConsented && session.ConfirmedHouseholdSize > session.AvailableBerths
                                ? Copy("m09.east_shore.completed.deferred_short", zh)
                                : Copy("m09.east_shore.completed.deferred", zh))
                            : Copy("m09.east_shore.completed.declined", zh)) +
                        recruiter +
                        // SCENE_SCRIPT_M09 三·改船（第二次）: only while Shen Li is
                        // still with the crossing, the boat pulls away on her
                        // and Qi Que's four lines over the berth table.
                        (shenLiPresentAtJetty
                            ? Copy("m09.east_shore.departure.shen_li", zh)
                            : string.Empty);
                    finishLabel.text = Copy("m09.east_shore.finish", zh);
                    finishButton.gameObject.SetActive(!delivered);
                    finishButton.interactable = !delivered;
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (!delivered)
            {
                Button preferred = finishButton.interactable ? finishButton : choices[0];
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(preferred));
            }
        }

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        // Read on before choosing: while the body has another page, the
        // pager's next control keeps keyboard/pad focus.
        private Button ReadingFocus(Button choice)
        {
            if (pager == null)
                return choice;
            return pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy ? pager.NextButton : choice;
        }

        private void Show(int i, string label)
        {
            labels[i].text = label;
            choices[i].gameObject.SetActive(true);
            choices[i].interactable = true;
        }

        private void Choose(int index)
        {
            if (disposed || delivered || IsDestroyedExternally() || index < 0 || index >= 3)
                return;
            // Hidden or effectively locked controls cannot advance gameplay.
            if (!choices[index].IsActive() || !choices[index].IsInteractable())
                return;
            switch (session.Stage)
            {
                case M09NightCrossingStage.FogApproach:
                    if (index == 0) session.TryListenForOars();
                    else if (index == 1) session.TryRowToJetty();
                    break;
                case M09NightCrossingStage.PatrolPassing:
                    if (index == 0) session.TryHoldSilent();
                    else if (index == 1) session.TryRowToJetty();
                    break;
                case M09NightCrossingStage.PatrolAlerted:
                    if (index == 0) session.TryHideAndRelisten();
                    break;
                case M09NightCrossingStage.ClearApproach:
                    if (index == 0) session.TryRowToJetty();
                    break;
                case M09NightCrossingStage.JettyRollCall:
                    if (index == 0)
                        session.TryRecordRuiyaConsent(true, observedHouseholdSize);
                    else if (index == 1)
                        session.TryRecordRuiyaConsent(false, observedHouseholdSize);
                    else if (index == 2)
                        session.TryDeferForUnmetTransfer();
                    break;
                case M09NightCrossingStage.AwaitingActualBoarding:
                    if (index == 0)
                    {
                        // Only the host knows whether each person actually
                        // crossed the gangplank; a UI click alone proves nothing.
                        if (confirmActuallyBoarded(observedHouseholdSize))
                            session.TryConfirmActualBoarding(observedHouseholdSize);
                    }
                    else if (index == 1)
                        session.TryDeferForUnmetTransfer();
                    break;
            }
            Refresh();
        }

        private void Finish()
        {
            if (disposed || delivered || IsDestroyedExternally() ||
                !session.IsComplete || !finishButton.IsActive() || !finishButton.IsInteractable())
                return;
            // Guard against reentrant submits while keeping failed host writes retryable.
            delivered = true;
            Refresh();
            var callback = onCompleted;
            try
            {
                callback?.Invoke(session);
                onCompleted = null;
            }
            catch
            {
                if (!disposed)
                {
                    delivered = false;
                    Refresh();
                }
                throw;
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
                finishButton == null || finishLabel == null ||
                pager == null || pager.NextButton == null || nextLabel == null)
                return true;
            for (int i = 0; i < choices.Length; i++)
                if (choices[i] == null || labels[i] == null) return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onCompleted = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < choices.Length; i++)
                if (choices[i] != null) choices[i].onClick.RemoveAllListeners();
            if (finishButton != null) finishButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
