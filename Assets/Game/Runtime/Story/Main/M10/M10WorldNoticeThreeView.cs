using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The player reads M10's third omen at Linchao Ferry. Acknowledging the
    /// notice records only that it was seen; it does not complete the Jingwan
    /// assembly or advance any roster, contract, or rescue outcome.
    /// </summary>
    public sealed class M10WorldNoticeThreeView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text notice;
        private readonly Button acknowledgeButton;
        private readonly Text acknowledgeLabel;
        private Func<bool> acknowledge;
        private bool acknowledging;
        private bool delivered;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool disposed;

        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Notice => notice;
        public Button AcknowledgeButton => acknowledgeButton;
        public bool IsDelivered => delivered;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M10WorldNoticeThreeView(Transform parent, Func<bool> acknowledge)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.acknowledge = acknowledge ??
                throw new ArgumentNullException(nameof(acknowledge));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M10 third world notice canvas", 140).gameObject;

            var holder = new GameObject("M10 third omen bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 230f);
            panel.anchoredPosition = new Vector2(0f, 126f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M10 notice border",
                new Vector2(904f, 230f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M10 notice backing",
                new Vector2(900f, 226f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 20,
                new Vector2(0f, 84f), new Vector2(838f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            notice = RpgUiTheme.CreateLabel(panel, 18,
                new Vector2(0f, 6f), new Vector2(838f, 118f), ink);
            notice.alignment = TextAnchor.UpperLeft;
            notice.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Keep the notice legible rather than shrinking a dense paragraph
            // into one tiny line in the actual 960x540 story GameView.
            notice.resizeTextForBestFit = false;
            // The player's large text size grows the notice where it fits.
            RpgCjkText.FollowTextSize(notice);
            acknowledgeButton = RpgUiTheme.CreateButton(panel,
                "M10 read third omen", new Vector2(0f, -82f),
                new Vector2(474f, 42f), 16, out acknowledgeLabel);
            acknowledgeButton.onClick.AddListener(TryAcknowledge);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally())
                return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = shortPortrait ? 664f : (portrait ? 620f : 230f);
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 342f : (portrait ? 320f : 126f));

            SetRect(heading.rectTransform, 0f, shortPortrait ? 282f : (portrait ? 260f : 84f),
                838f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 20);

            SetRect(notice.rectTransform, 0f, shortPortrait ? 54f : (portrait ? 32f : 6f),
                838f, portrait ? 376f : 118f);
            SetType(notice, portrait ? 29 : 18);

            SetRect((RectTransform)acknowledgeButton.transform, 0f, portrait ? -247f : -82f,
                portrait ? 838f : 474f, shortPortrait ? 134f : (portrait ? 90f : 42f));
            SetType(acknowledgeLabel, portrait ? 28 : 16);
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
            if (disposed || IsDestroyedExternally())
                return;

            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = notice.font = acknowledgeLabel.font = font;
            heading.text = RpgUiLocalization.Get("m10.notice.heading");
            notice.text = RpgUiLocalization.Get("m10.notice.body");
            acknowledgeLabel.text = RpgUiLocalization.Get("m10.notice.acknowledge");
            acknowledgeButton.gameObject.SetActive(!delivered);
            acknowledgeButton.interactable = !delivered && !acknowledging;
            if (!delivered && !acknowledging)
                RpgInputAdapter.KeepDialogFocus(
                    canvasObject.transform, acknowledgeButton);
        }

        private void TryAcknowledge()
        {
            if (disposed || delivered || acknowledging || IsDestroyedExternally() ||
                !acknowledgeButton.IsActive() || !acknowledgeButton.IsInteractable())
                return;

            acknowledging = true;
            Refresh();
            var callback = acknowledge;
            try
            {
                if (callback != null && callback())
                {
                    delivered = true;
                    acknowledge = null;
                    Dispose();
                }
            }
            finally
            {
                acknowledging = false;
                if (!disposed)
                    Refresh();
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
            return canvasObject == null || panel == null ||
                panelBorder == null || panelBacking == null ||
                heading == null || notice == null ||
                acknowledgeButton == null || acknowledgeLabel == null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            acknowledge = null;
            RpgUiLocalization.Changed -= Refresh;
            if (acknowledgeButton != null)
                acknowledgeButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
