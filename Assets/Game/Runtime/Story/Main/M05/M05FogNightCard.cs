using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// SCENE_SCRIPT_M05 一·海峡听雾: the first night at sea, read a page at a
    /// time in a bottom band over the fog crossing. One card opens the night
    /// before the listening begins (Ayuan's song, Qi Que teaching you to
    /// listen); another closes it once the reef is behind you. The caller
    /// composes the text from the saved string tables; Continue does
    /// whatever the caller decides and keeps the card if that fails, so it
    /// can be pressed again. Presentation only: the card writes nothing.
    /// </summary>
    public sealed class M05FogNightCard : IDisposable
    {
        public const string CanvasName = "M05 fog night canvas";
        /// <summary>Above the fog crossing (131), below the pause (182).</summary>
        public const int CanvasSortingOrder = 136;
        private const float PhonePrimaryControlHeight = 136f;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button continueButton;
        private readonly Text continueLabel;
        private readonly Text nextLabel;
        private readonly RpgDialoguePager pager;
        private readonly Func<bool, string> compose;
        private readonly string continueKey;
        private Func<bool> onContinue;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private bool disposed;

        public RectTransform Panel => panel;
        public Text Body => body;
        public RpgDialoguePager Pager => pager;
        public Button ContinueButton => continueButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        /// <param name="compose">Builds the body for the given language (true: Chinese).</param>
        /// <param name="continueKey">String-table key of the button.</param>
        /// <param name="onContinue">Moves on; false keeps the card for another press.</param>
        public M05FogNightCard(Transform parent, Func<bool, string> compose, string continueKey,
            Func<bool> onContinue)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.compose = compose ?? throw new ArgumentNullException(nameof(compose));
            if (string.IsNullOrEmpty(continueKey)) throw new ArgumentException("A card needs a button.", nameof(continueKey));
            this.continueKey = continueKey;
            this.onContinue = onContinue ?? throw new ArgumentNullException(nameof(onContinue));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, CanvasName, CanvasSortingOrder).gameObject;
            var holder = new GameObject("M05 fog night bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M05 fog night border",
                Vector2.zero, new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M05 fog night backing",
                Vector2.zero, new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19, Vector2.zero, Vector2.zero, ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 15, Vector2.zero, Vector2.zero, ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            continueButton = RpgUiTheme.CreateButton(panel, "M05 fog night continue",
                Vector2.zero, Vector2.zero, 14, out continueLabel);
            continueButton.onClick.AddListener(Continue);

            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    KeepFocus();
            }, "A Yuan", "阿鸢", "Qi Que", "祁雀", "Your teacher", "教你的人");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            pager.SpeakerPages = true;
            pager.HoldChoices(continueButton);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool wasFinished = portraitLayout.HasValue && !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = portrait ? 860f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 440f : 138f);
            SetRect(heading.rectTransform, 0f, portrait ? 382f : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);
            SetRect(body.rectTransform, 0f, portrait ? 178f : 40f, 842f, portrait ? 316f : 84f);
            SetType(body, portrait ? 29 : 15);
            // Short 16:9 phones (320x568) expand Next and Continue to 44px+.
            SetRect((RectTransform)continueButton.transform, portrait ? 0f : 300f, portrait ? -300f : -92f,
                portrait ? 842f : 240f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 36f);
            SetType(continueLabel, portrait ? 28 : 14);

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
            if (nextLabel != null)
            {
                SetType(nextLabel, portrait ? 30 : 14);
                nextLabel.resizeTextForBestFit = !portrait;
            }
            pager.ReserveNextControlFooter = portrait;
            pager.Sync();
            if (wasFinished && pager.IsReading)
                pager.FinishAll();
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
            if (disposed || IsDestroyedExternally()) return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = continueLabel.font = font;
            heading.text = RpgUiLocalization.Get("m05.fog_night.title");
            body.text = compose(zh);
            continueLabel.text = RpgUiLocalization.Get(continueKey);
            continueButton.gameObject.SetActive(true);
            continueButton.interactable = onContinue != null;
            pager.Sync();
            KeepFocus();
        }

        private void KeepFocus()
        {
            Button focus = pager.IsReading && pager.NextButton.gameObject.activeInHierarchy
                ? pager.NextButton : continueButton;
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, focus);
        }

        private void Continue()
        {
            if (disposed || IsDestroyedExternally() || !continueButton.IsActive() ||
                !continueButton.IsInteractable() || onContinue == null)
                return;
            Func<bool> next = onContinue;
            onContinue = null;
            bool moved = false;
            try
            {
                moved = next();
            }
            finally
            {
                // A handoff that did not take keeps the card for another press.
                if (!moved && !disposed)
                {
                    onContinue = next;
                    continueButton.interactable = true;
                }
            }
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed()) return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed() =>
            canvasObject == null || panel == null || panelBorder == null || panelBacking == null ||
            heading == null || body == null || continueButton == null || continueLabel == null ||
            pager == null || pager.NextButton == null;

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onContinue = null;
            RpgUiLocalization.Changed -= Refresh;
            if (continueButton != null) continueButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
