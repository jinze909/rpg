using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Compact bottom-anchored UGUI panel displaying one inspected M06 mine-camp
    /// reconnaissance lead (押运、看守、物资账、矿道与主泵) and invoking the host
    /// save callback with clean retry on interrupted Makinom writes.
    /// </summary>
    public sealed class M06MineCampReconView : IDisposable
    {
        private const float PhonePrimaryControlHeight = 136f;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private readonly Text heading;
        private readonly Text summary;
        private readonly Text confirmLabel;
        private readonly Button confirmButton;
        private readonly Text nextLabel;
        private readonly M06MineCampLead lead;
        private Action<M06MineCampLead> onRecorded;
        private bool recorded;
        private bool disposed;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        public M06MineCampLead Lead => lead;
        /// <summary>Reads the inspected lead a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public Text Heading => heading;
        public Text Summary => summary;
        public Button ConfirmButton => confirmButton;
        public RectTransform Panel => panel;
        public bool IsDisposed
        {
            get
            {
                if (!disposed && CanvasDestroyed()) Dispose();
                return disposed;
            }
        }

        public M06MineCampReconView(
            Transform parent,
            M06MineCampLead lead,
            Action<M06MineCampLead> onRecorded)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (!Enum.IsDefined(typeof(M06MineCampLead), lead))
                throw new ArgumentOutOfRangeException(nameof(lead));
            this.onRecorded = onRecorded ?? throw new ArgumentNullException(nameof(onRecorded));
            this.lead = lead;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M06 mine camp recon canvas", 132).gameObject;

            var holder = new GameObject("M06 recon bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 206f);
            panel.anchoredPosition = new Vector2(0f, 114f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M06 recon border",
                new Vector2(904f, 206f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M06 recon backing",
                new Vector2(900f, 202f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 78f), new Vector2(842f, 30f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            heading.horizontalOverflow = HorizontalWrapMode.Wrap;
            summary = RpgUiTheme.CreateLabel(panel, 16,
                new Vector2(0f, 8f), new Vector2(842f, 112f), ink);
            summary.alignment = TextAnchor.MiddleLeft;
            summary.horizontalOverflow = HorizontalWrapMode.Wrap;
            confirmButton = RpgUiTheme.CreateButton(panel, "M06 recon confirm",
                new Vector2(302f, -79f), new Vector2(222f, 35f), 16,
                out confirmLabel);
            confirmButton.onClick.AddListener(Confirm);
            // The finding is read at its authored size (no best-fit
            // shrinking), paged if it ever outgrows the box; recording the
            // lead waits for the reading. The heading names the lead and
            // turns to whoever in the camp is speaking.
            pager = RpgDialoguePager.AttachScene(summary, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Old guard", "押运处的老兵", "Old man", "煎鱼的老头",
                "Skinny boy", "一个瘦小的少年", "Pump hand", "一个泵工");
            nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            // Each spoken line gets its own page, so the nameplate follows it.
            pager.SpeakerPages = true;
            pager.HoldChoices(confirmButton);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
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
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            string passageKey = CurrentPassageKey();
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = shortPortrait ? 740f : portrait ? 620f : 206f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? height * 0.5f + 10f : 114f);

            SetRect(heading.rectTransform, 0f,
                shortPortrait ? 314f : portrait ? 254f : 78f,
                842f, portrait ? 72f : 30f);
            SetType(heading, portrait ? 30 : 19);

            SetRect(summary.rectTransform, 0f,
                shortPortrait ? 74f : portrait ? 44f : 8f,
                842f, shortPortrait ? 392f : portrait ? 320f : 112f);
            SetType(summary, portrait ? 29 : 16);

            SetRect((RectTransform)confirmButton.transform,
                portrait ? 0f : 302f, shortPortrait ? -270f : portrait ? -240f : -79f,
                portrait ? 842f : 222f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 35f);
            SetType(confirmLabel, portrait ? 28 : 16);

            var next = pager.NextButton;
            var nextRect = (RectTransform)next.transform;
            // The pager owns this anchor; grow the portrait button inward and
            // downward into the reserved footer so the fixed 30pt caption fits.
            nextRect.pivot = shortPortrait ? new Vector2(1f, 1f) :
                portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
            pager.ReserveNextControlFooter = portrait;
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                if (!recorded)
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(confirmButton));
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

        private string CurrentPassageKey() => $"{lead}:{recorded}";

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
            if (restoreFinishedPager && pager.IsReading)
            {
                restoringFinishedPager = true;
                try
                {
                    pager.FinishAll();
                    pager.RevealPage();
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
            if (disposed || restoringFinishedPager) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = summary.font = confirmLabel.font = font;
            heading.text = string.Format(RpgUiLocalization.Get("m06.recon.heading"),
                M06MineCampReconSession.FormatLeadTitle(lead, zh));
            summary.text = M06MineCampReconSession.FormatLeadFindings(lead, zh);
            confirmLabel.text = RpgUiLocalization.Get("m06.recon.action.note");

            confirmButton.gameObject.SetActive(!recorded);
            confirmButton.interactable = !recorded;
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (!recorded)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(confirmButton));
        }

        // While more of the finding waits, Submit / Pad A turns the page.
        private Button ReadingFocus(Button target)
        {
            if (pager != null && pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy)
                return pager.NextButton;
            return target;
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || pager == null || pager.NextButton == null ||
                nextLabel == null || heading == null || summary == null ||
                confirmButton == null || confirmLabel == null;
        }

        private void Confirm()
        {
            if (disposed || recorded)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            if (!confirmButton.IsActive() || !confirmButton.IsInteractable())
                return;

            recorded = true;
            Refresh();
            try
            {
                onRecorded?.Invoke(lead);
                onRecorded = null;
            }
            catch
            {
                recorded = false;
                if (!disposed) Refresh();
                throw;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onRecorded = null;
            RpgUiLocalization.Changed -= Refresh;
            if (confirmButton != null) confirmButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
