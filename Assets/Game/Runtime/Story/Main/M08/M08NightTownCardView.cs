using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// A short narration card over the M08 night town (M08LinchaoNightTown):
    /// the gate where the player stops while Shen Li still sits on the quay,
    /// or turning in at Aunt Jiang's until daybreak. A dark bottom panel with
    /// a thin border, an optional heading, the body and one Continue button,
    /// in the same reserved band as the other M08 panels so the town and the
    /// player stay visible above it. All copy comes from the saved string
    /// tables. Presentation only: the town decides what Continue does.
    /// </summary>
    public sealed class M08NightTownCardView : IDisposable
    {
        public const string CanvasName = "M08 night town card canvas";
        /// <summary>Above the walk HUD (95), below the pause (182).</summary>
        public const int CanvasSortingOrder = 139;
        private const float PhonePrimaryControlHeight = 136f;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button continueButton;
        private readonly Text continueLabel;
        private readonly string headingKey;
        private readonly string bodyKey;
        private readonly bool largePortraitContinueTarget;
        private Action onContinue;
        private bool? portraitLayout;
        private bool shortPortraitLayout;
        private bool disposed;

        public Canvas Canvas => canvasObject != null ? canvasObject.GetComponent<Canvas>() : null;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        public Button ContinueButton => continueButton;
        public string HeadingKey => headingKey;
        public string BodyKey => bodyKey;
        public bool IsDisposed => disposed || CanvasDestroyed();

        /// <param name="headingKey">String-table key of the heading; null shows no heading.</param>
        /// <param name="bodyKey">String-table key of the body.</param>
        public M08NightTownCardView(Transform parent, string headingKey, string bodyKey, Action onContinue,
            bool largePortraitContinueTarget = false)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (string.IsNullOrEmpty(bodyKey)) throw new ArgumentException("A card needs a body.", nameof(bodyKey));
            this.onContinue = onContinue ?? throw new ArgumentNullException(nameof(onContinue));
            this.headingKey = headingKey;
            this.bodyKey = bodyKey;
            this.largePortraitContinueTarget = largePortraitContinueTarget;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, CanvasName, CanvasSortingOrder).gameObject;
            var holder = new GameObject("M08 night town card bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M08 night town card border",
                Vector2.zero, new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M08 night town card backing",
                Vector2.zero, new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19, Vector2.zero, Vector2.zero, ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 16, Vector2.zero, Vector2.zero, ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            // The player's large text size grows the card where it fits.
            RpgCjkText.FollowTextSize(body);
            // Best fit treats an unbroken run of Chinese as one word and
            // shrinks it onto a single line; the body wraps at its set size.
            body.resizeTextForBestFit = false;
            continueButton = RpgUiTheme.CreateButton(panel, "M08 night town card continue",
                Vector2.zero, Vector2.zero, 15, out continueLabel);
            continueButton.onClick.AddListener(Continue);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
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
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            bool titled = !string.IsNullOrEmpty(headingKey);
            // Landscape: the same bottom band as the M08 dock truth (its top
            // edge under the middle of the screen). Portrait: a taller panel
            // with phone-readable type, like the other M08 panels.
            float height = portrait ? 560f : 176f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 320f : 104f);

            heading.gameObject.SetActive(titled);
            SetRect(heading.rectTransform, 0f, portrait ? 220f : 62f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);
            float bodyTop = titled ? (portrait ? 184f : 44f) : (portrait ? 236f : 72f);
            float bodyBottom = shortPortrait ? -128f : portrait ? -136f : -40f;
            SetRect(body.rectTransform, 0f, (bodyTop + bodyBottom) * 0.5f, 842f, bodyTop - bodyBottom);
            SetType(body, portrait ? 29 : 16);
            // Short 16:9 phones (320x568) always keep Continue at the 44 px floor.
            float buttonHeight = shortPortrait
                ? PhonePrimaryControlHeight
                : portrait ? (largePortraitContinueTarget ? 132f : 72f) : 34f;
            SetRect((RectTransform)continueButton.transform, portrait ? 0f : 300f, portrait ? -204f : -64f,
                portrait ? 842f : 240f, buttonHeight);
            SetType(continueLabel, portrait ? 28 : 15);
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
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = continueLabel.font = font;
            heading.text = string.IsNullOrEmpty(headingKey) ? string.Empty : RpgUiLocalization.Get(headingKey);
            body.text = RpgUiLocalization.Get(bodyKey);
            continueLabel.text = RpgUiLocalization.Get("walk.m08.card.continue");
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, continueButton);
        }

        private void Continue()
        {
            if (disposed || IsDestroyedExternally() || !continueButton.IsActive() || !continueButton.IsInteractable())
                return;
            Action next = onContinue;
            onContinue = null;
            next?.Invoke();
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed())
                return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed() =>
            canvasObject == null || panel == null || panelBorder == null || panelBacking == null ||
            heading == null || body == null || continueButton == null || continueLabel == null;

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
