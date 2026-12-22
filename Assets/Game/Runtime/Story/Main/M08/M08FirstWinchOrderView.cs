using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// M08's bottom-safe, localized first commission panel. Interacts with
    /// real winch-order state; the host confirms completion and handles Makinom
    /// chapter/save facts. A failed host callback keeps delivery retryable.
    /// </summary>
    public sealed class M08FirstWinchOrderView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        // Expand draws the 960-wide reference canvas at one third scale on a 320px phone.
        private const float PhonePrimaryControlHeight = 136f;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choices = new Button[3];
        private readonly Text[] labels = new Text[3];
        private readonly Button finishButton;
        private readonly Text finishLabel;
        private readonly M08FirstWinchOrderSession session;
        private Action<M08FirstWinchOrderSession> onCompleted;
        private bool delivered;
        private bool disposed;
        // The part fetched last, so its errand plays once (presentation only).
        private M08WinchPart? lastPart;
        private readonly RpgDialoguePager pager;
        private readonly Text nextLabel;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        public M08FirstWinchOrderSession Session => session;
        public RectTransform Panel => panel;
        public Text Body => body;
        /// <summary>Reads the commission's narration a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button PrimaryButton => choices[0];
        public Button SecondaryButton => choices[1];
        public Button ThirdButton => choices[2];
        public Button FinishButton => finishButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M08FirstWinchOrderView(
            Transform parent,
            M08FirstWinchOrderSession session,
            Action<M08FirstWinchOrderSession> onCompleted)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onCompleted = onCompleted ?? throw new ArgumentNullException(nameof(onCompleted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M08 first winch order canvas", 137).gameObject;

            var holder = new GameObject("M08 winch order bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 248f);
            panel.anchoredPosition = new Vector2(0f, 134f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M08 winch border",
                new Vector2(904f, 248f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M08 winch backing",
                new Vector2(900f, 244f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 98f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 19f), new Vector2(842f, 114f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[] {
                new Vector2(-280f, -72f),
                new Vector2(0f, -72f),
                new Vector2(280f, -72f)
            };
            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                choices[i] = RpgUiTheme.CreateButton(
                    panel, "M08 winch choice " + i, positions[i],
                    new Vector2(270f, 36f), 14, out labels[i]);
                choices[i].onClick.AddListener(() => Choose(index));
            }
            finishButton = RpgUiTheme.CreateButton(
                panel, "M08 winch finish",
                new Vector2(0f, -110f), new Vector2(360f, 34f),
                15, out finishLabel);
            finishButton.onClick.AddListener(Finish);

            // The workshop narration is read a page at a time at the body's
            // own size (no best-fit shrinking); the steps wait for the last page.
            // Each spoken line gets its own page with the speaker on the heading.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Shen Li", "沈砾", "Oulin", "欧林", "Xiaoqi", "小七", "Qi Que", "祁雀");
            nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            pager.SpeakerPages = true;
            // Keep the original 82px reading area; reserve 32px below it for pagination.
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

            float addedHalf = portrait ? 12f : 0f;
            float height = shortPortrait ? 1040f : portrait ? 740f + 2f * addedHalf : 248f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height * 0.5f + 10f);

            SetRect(heading.rectTransform, 0f,
                shortPortrait ? 462f : portrait ? 322f + addedHalf : 98f,
                842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f,
                shortPortrait ? 220f : portrait ? 120f + addedHalf : 19f,
                842f, shortPortrait ? 380f : portrait ? 320f : 114f);
            SetType(body, portrait ? 29 : 15);

            float choiceHeight = shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 36f;
            float firstChoiceY = shortPortrait ? -62f : portrait ? (-104f - addedHalf) : -72f;
            float choiceStep = shortPortrait ? 154f : 86f;
            for (int i = 0; i < choices.Length; i++)
            {
                float x = portrait ? 0f : -280f + 280f * i;
                float y = portrait ? (firstChoiceY - choiceStep * i) : -72f;
                SetRect((RectTransform)choices[i].transform, x, y,
                    portrait ? 842f : 270f, choiceHeight);
                SetType(labels[i], portrait ? 28 : 14);
            }

            SetRect((RectTransform)finishButton.transform, 0f,
                shortPortrait ? -370f : portrait ? -276f - addedHalf : -110f,
                portrait ? 842f : 360f, shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 34f);
            SetType(finishLabel, portrait ? 28 : 15);

            var next = pager.NextButton;
            var nextRect = (RectTransform)next.transform;
            nextRect.pivot = shortPortrait
                ? new Vector2(1f, 1f)
                : portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                KeepCurrentFocus();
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
            $"{session.Stage}:{session.HasScrapGear}:{session.HasDockCable}:{lastPart}:{session.CableTension < M08FirstWinchOrderSession.MinimumSafeTension}:{delivered}";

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

        private void KeepCurrentFocus()
        {
            if (delivered)
                return;
            Button chosen = finishButton.interactable ? finishButton : null;
            if (chosen == null)
                for (int i = 0; i < choices.Length; i++)
                    if (choices[i].interactable) { chosen = choices[i]; break; }
            if (chosen != null)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(chosen));
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = finishLabel.font = font;
            for (int i = 0; i < choices.Length; i++)
            {
                labels[i].font = font;
                choices[i].interactable = false;
                choices[i].gameObject.SetActive(false);
            }
            finishButton.interactable = false;
            finishButton.gameObject.SetActive(false);
            heading.text = Copy("m08.winch_order.heading", zh);

            switch (session.Stage)
            {
                case M08WinchOrderStage.SourceParts:
                    body.text = FormatSourcingScene(zh);
                    if (!session.HasScrapGear)
                        Show(0, Copy("m08.winch_order.choice.gear", zh));
                    if (!session.HasDockCable)
                        Show(1, Copy("m08.winch_order.choice.cable", zh));
                    break;
                case M08WinchOrderStage.Assemble:
                    body.text = (lastPart == M08WinchPart.ScrapGear ? GearFound(zh) + "\n"
                            : lastPart == M08WinchPart.DockCable ? CableFound(zh) + "\n"
                            : string.Empty) + Copy("m08.winch_order.assemble.body", zh);
                    Show(0, Copy("m08.winch_order.choice.assemble", zh));
                    break;
                case M08WinchOrderStage.TestLift:
                    bool cableLoose = session.CableTension < M08FirstWinchOrderSession.MinimumSafeTension;
                    body.text = cableLoose
                        ? Copy("m08.winch_order.test.loose", zh)
                        : Copy("m08.winch_order.test.tight", zh);
                    Show(0, Copy("m08.winch_order.choice.lift", zh));
                    if (cableLoose)
                        Show(1, Copy("m08.winch_order.choice.tighten", zh));
                    break;
                case M08WinchOrderStage.RepairLooseCable:
                    body.text = Copy("m08.winch_order.repair.body", zh);
                    Show(0, Copy("m08.winch_order.choice.reseat", zh));
                    break;
                case M08WinchOrderStage.Completed:
                    body.text = Copy("m08.winch_order.completed.body", zh);
                    finishLabel.text = Copy("m08.winch_order.finish", zh);
                    finishButton.gameObject.SetActive(!delivered);
                    finishButton.interactable = !delivered;
                    break;
            }

            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            KeepCurrentFocus();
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

        // The morning's errands: only the step just taken plays once one is done.
        private string FormatSourcingScene(bool zh)
        {
            if (session.HasScrapGear && !session.HasDockCable)
                return GearFound(zh) + "\n" + Copy("m08.winch_order.sourcing.need_cable", zh);
            if (session.HasDockCable && !session.HasScrapGear)
                return CableFound(zh) + "\n" + Copy("m08.winch_order.sourcing.need_gear", zh);
            return Copy("m08.winch_order.sourcing.body", zh);
        }

        private static string GearFound(bool zh)
        {
            return Copy("m08.winch_order.gear_found", zh);
        }

        private static string CableFound(bool zh)
        {
            return Copy("m08.winch_order.cable_found", zh);
        }

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void Show(int index, string label)
        {
            labels[index].text = label;
            choices[index].gameObject.SetActive(true);
            choices[index].interactable = true;
        }

        private void Choose(int index)
        {
            if (disposed || delivered || IsDestroyedExternally() ||
                index < 0 || index >= choices.Length ||
                !choices[index].IsActive() || !choices[index].IsInteractable())
                return;
            switch (session.Stage)
            {
                case M08WinchOrderStage.SourceParts:
                    if (index == 0 && session.TryAcquirePart(M08WinchPart.ScrapGear))
                        lastPart = M08WinchPart.ScrapGear;
                    if (index == 1 && session.TryAcquirePart(M08WinchPart.DockCable))
                        lastPart = M08WinchPart.DockCable;
                    break;
                case M08WinchOrderStage.Assemble:
                    if (index == 0) session.TryAssemble();
                    break;
                case M08WinchOrderStage.TestLift:
                    if (index == 0) session.TryTestLift();
                    if (index == 1) session.TryTightenCable();
                    break;
                case M08WinchOrderStage.RepairLooseCable:
                    if (index == 0) session.TryRepairLooseCable();
                    break;
            }
            Refresh();
        }

        private void Finish()
        {
            if (disposed || delivered || IsDestroyedExternally() ||
                !session.IsCompleted || !finishButton.IsActive() || !finishButton.IsInteractable())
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
                panelBacking == null || pager == null || pager.NextButton == null ||
                nextLabel == null || heading == null || body == null ||
                finishButton == null || finishLabel == null)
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
