using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// M08's optional night-dock truth conversation. No conversation starts
    /// if Shen Li has chosen another route, or before the first winch
    /// commission is confirmed. Keeps the three authored responses separate
    /// and lets the owning story host retry an uncommitted Makinom write.
    /// </summary>
    public sealed class M08DockTruthView : IDisposable
    {
        private readonly M08DockTruthSession session;
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button hearButton;
        private readonly Text hearLabel;
        private readonly Button[] responseButtons = new Button[3];
        private readonly Text[] responseLabels = new Text[3];
        private readonly Button finishButton;
        private readonly Text finishLabel;
        private Func<M08DockTruthResponse, bool> recordResponse;
        private bool acknowledging;
        // Expand draws the 960-wide reference canvas at one third scale on a 320px phone.
        private const float PhonePrimaryControlHeight = 136f;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private Text nextLabel;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        public M08DockTruthSession Session => session;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the night-dock conversation a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public RectTransform Panel => panel;
        public Button HearButton => hearButton;
        public Button FirstResponseButton => responseButtons[0];
        public Button SecondResponseButton => responseButtons[1];
        public Button ThirdResponseButton => responseButtons[2];
        public Button FinishButton => finishButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M08DockTruthView(
            Transform parent,
            M08DockTruthSession session,
            Func<M08DockTruthResponse, bool> recordResponse)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.recordResponse = recordResponse ?? throw new ArgumentNullException(nameof(recordResponse));
            if (!session.CanConverse)
                throw new InvalidOperationException(
                    "M08 dock truth requires Shen Li present and the winch commission confirmed.");

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M08 dock truth canvas", 138).gameObject;

            var holder = new GameObject("M08 dock truth bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 248f);
            panel.anchoredPosition = new Vector2(0f, 134f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M08 truth border",
                new Vector2(904f, 248f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M08 truth backing",
                new Vector2(900f, 244f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 98f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 20f), new Vector2(842f, 120f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            hearButton = RpgUiTheme.CreateButton(
                panel, "M08 truth hear", new Vector2(0f, -83f),
                new Vector2(418f, 38f), 15, out hearLabel);
            hearButton.onClick.AddListener(HearTruth);
            var positions = new[] {
                new Vector2(-286f, -83f),
                new Vector2(0f, -83f),
                new Vector2(286f, -83f)
            };
            for (int i = 0; i < responseButtons.Length; i++)
            {
                int choice = i;
                responseButtons[i] = RpgUiTheme.CreateButton(
                    panel, "M08 truth reply " + i, positions[i],
                    new Vector2(280f, 38f), 14, out responseLabels[i]);
                responseButtons[i].onClick.AddListener(() => Respond(choice));
            }
            finishButton = RpgUiTheme.CreateButton(
                panel, "M08 truth finish", new Vector2(0f, -105f),
                new Vector2(388f, 34f), 15, out finishLabel);
            finishButton.onClick.AddListener(Finish);

            // Shen Li's account is read a page at a time at the body's own
            // size (no best-fit shrinking); the replies wait for the last page.
            // Her lines get their own page with her name on the heading.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Shen Li", "沈砾");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            pager.SpeakerPages = true;
            // Preserve the 88px reading area and give the next control its own footer.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(hearButton, finishButton);
            pager.HoldChoices(responseButtons);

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

            float height = shortPortrait ? 1040f : portrait ? 760f : 248f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 530f : portrait ? 390f : 134f);

            SetRect(heading.rectTransform, 0f, shortPortrait ? 462f : portrait ? 332f : 98f,
                842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, shortPortrait ? 220f : portrait ? 144f : 20f,
                842f, shortPortrait ? 380f : portrait ? 296f : 120f);
            SetType(body, portrait ? 29 : 15);

            float buttonHeight = shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 38f;
            float firstButtonY = shortPortrait ? -62f : portrait ? -114f : -83f;
            float responseStep = shortPortrait ? 154f : 86f;

            SetRect((RectTransform)hearButton.transform, 0f, firstButtonY,
                portrait ? 842f : 418f, buttonHeight);
            SetType(hearLabel, portrait ? 28 : 15);

            for (int i = 0; i < responseButtons.Length; i++)
            {
                float x = portrait ? 0f : (-286f + 286f * i);
                float y = portrait ? (firstButtonY - responseStep * i) : -83f;
                SetRect((RectTransform)responseButtons[i].transform, x, y,
                    portrait ? 842f : 280f, buttonHeight);
                SetType(responseLabels[i], portrait ? 28 : 14);
            }

            SetRect((RectTransform)finishButton.transform, 0f,
                portrait ? firstButtonY : -105f,
                portrait ? 842f : 388f, shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 34f);
            SetType(finishLabel, portrait ? 28 : 15);

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                Button focus = CurrentFocusTarget();
                if (focus != null)
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(focus));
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
            $"{session.Stage}:{session.SelectedResponse}:{acknowledging}";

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

        private Button CurrentFocusTarget()
        {
            switch (session.Stage)
            {
                case M08DockTruthStage.AwaitingTruth:
                    return hearButton;
                case M08DockTruthStage.AwaitingResponse:
                    return responseButtons[0];
                case M08DockTruthStage.AwaitingHost:
                    return acknowledging ? null : finishButton;
                default:
                    return null;
            }
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = hearLabel.font = finishLabel.font = font;
            foreach (var label in responseLabels) label.font = font;
            hearButton.gameObject.SetActive(false);
            hearButton.interactable = false;
            foreach (var button in responseButtons)
            {
                button.gameObject.SetActive(false);
                button.interactable = false;
            }
            finishButton.gameObject.SetActive(false);
            finishButton.interactable = false;
            heading.text = Copy("m08.dock_truth.heading", zh);

            Button focus = null;
            switch (session.Stage)
            {
                case M08DockTruthStage.AwaitingTruth:
                    body.text = Copy("m08.dock_truth.truth.body", zh);
                    hearLabel.text = Copy("m08.dock_truth.choice.hear", zh);
                    hearButton.gameObject.SetActive(true);
                    hearButton.interactable = true;
                    focus = hearButton;
                    break;

                case M08DockTruthStage.AwaitingResponse:
                    body.text = Copy("m08.dock_truth.response.body", zh);
                    SetResponse(0, Copy("m08.dock_truth.response.anger", zh));
                    SetResponse(1, Copy("m08.dock_truth.response.silent", zh));
                    SetResponse(2, Copy("m08.dock_truth.response.shared_fear", zh));
                    focus = responseButtons[0];
                    break;

                case M08DockTruthStage.AwaitingHost:
                    switch (session.SelectedResponse.Value)
                    {
                        case M08DockTruthResponse.AngerAtBeingShielded:
                            body.text = Copy("m08.dock_truth.answer.anger", zh);
                            break;
                        case M08DockTruthResponse.StaySilent:
                            body.text = Copy("m08.dock_truth.answer.silent", zh);
                            break;
                        case M08DockTruthResponse.AdmitSharedFear:
                            body.text = Copy("m08.dock_truth.answer.shared_fear", zh);
                            break;
                    }
                    finishLabel.text = Copy("m08.dock_truth.finish", zh);
                    finishButton.gameObject.SetActive(true);
                    finishButton.interactable = !acknowledging;
                    if (!acknowledging)
                        focus = finishButton;
                    break;

                case M08DockTruthStage.Completed:
                    body.text = Copy("m08.dock_truth.completed", zh);
                    break;
            }

            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (focus != null)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(focus));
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

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void SetResponse(int index, string label)
        {
            responseLabels[index].text = label;
            responseButtons[index].gameObject.SetActive(true);
            responseButtons[index].interactable = true;
        }

        private static bool CanInvoke(Button button)
        {
            return button != null && button.IsActive() && button.IsInteractable();
        }

        private void HearTruth()
        {
            if (disposed || IsDestroyedExternally() || !CanInvoke(hearButton)) return;
            session.TryHearTruth();
            Refresh();
        }

        private void Respond(int index)
        {
            if (disposed || IsDestroyedExternally() ||
                session.Stage != M08DockTruthStage.AwaitingResponse ||
                index < 0 || index >= responseButtons.Length ||
                !CanInvoke(responseButtons[index]))
                return;
            session.TryRespond((M08DockTruthResponse)(index + 1));
            Refresh();
        }

        private void Finish()
        {
            if (disposed || IsDestroyedExternally() || acknowledging || !CanInvoke(finishButton))
                return;
            // Host owns the authoritative shen_relation write.
            // Guard against reentrant submits while keeping failed writes retryable.
            acknowledging = true;
            Refresh();
            try
            {
                if (session.TryAcknowledge(recordResponse))
                    recordResponse = null;
            }
            finally
            {
                acknowledging = false;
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
            if (canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || heading == null ||
                body == null || hearButton == null || hearLabel == null ||
                finishButton == null || finishLabel == null ||
                pager == null || pager.NextButton == null || nextLabel == null) return true;
            for (int i = 0; i < responseButtons.Length; i++)
                if (responseButtons[i] == null || responseLabels[i] == null) return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            recordResponse = null;
            RpgUiLocalization.Changed -= Refresh;
            if (hearButton != null) hearButton.onClick.RemoveAllListeners();
            foreach (var button in responseButtons)
                if (button != null) button.onClick.RemoveAllListeners();
            if (finishButton != null) finishButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
