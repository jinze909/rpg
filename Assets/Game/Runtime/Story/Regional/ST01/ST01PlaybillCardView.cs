using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The playbill by Qi Que's warehouse the day after M02's night talk
    /// (SCENE_SCRIPT_ST01.md section 一 opens "at the end of M02"): walk west
    /// to the White Reed troupe tonight, or go on to Lu Jun and miss the
    /// show. The troupe plays one night, so skipping is the visible deadline
    /// of ST-01's first encounter. A dark bottom panel with a thin border,
    /// like the town's other cards, so the town and the player stay visible
    /// above it. Presentation only: the opening decides what each button does.
    /// </summary>
    public sealed class ST01PlaybillCardView : IDisposable
    {
        public const string CanvasName = "ST01 playbill card canvas";
        /// <summary>Above the walk HUD (95), below the pause (182).</summary>
        public const int CanvasSortingOrder = 139;
        public const string HeadingKey = "st01.playbill.heading";
        public const string BodyKey = "st01.playbill.body";
        public const string GoKey = "st01.playbill.go";
        public const string SkipKey = "st01.playbill.skip";

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button goButton;
        private readonly Text goLabel;
        private readonly Button skipButton;
        private readonly Text skipLabel;
        private Action onGo;
        private Action onSkip;
        private bool? portraitLayout;
        private bool disposed;

        public Canvas Canvas => canvasObject != null ? canvasObject.GetComponent<Canvas>() : null;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        public Button GoButton => goButton;
        public Button SkipButton => skipButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ST01PlaybillCardView(Transform parent, Action onGo, Action onSkip)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.onGo = onGo ?? throw new ArgumentNullException(nameof(onGo));
            this.onSkip = onSkip ?? throw new ArgumentNullException(nameof(onSkip));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, CanvasName, CanvasSortingOrder).gameObject;
            var holder = new GameObject("ST01 playbill bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "ST01 playbill border",
                Vector2.zero, new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST01 playbill backing",
                Vector2.zero, new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19, Vector2.zero, Vector2.zero, ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 16, Vector2.zero, Vector2.zero, ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Wrap at the set size: best fit shrinks unbroken Chinese.
            body.resizeTextForBestFit = false;
            goButton = RpgUiTheme.CreateButton(panel, "ST01 playbill go",
                Vector2.zero, Vector2.zero, 15, out goLabel);
            goButton.onClick.AddListener(() => Press(ref this.onGo, goButton));
            skipButton = RpgUiTheme.CreateButton(panel, "ST01 playbill skip",
                Vector2.zero, Vector2.zero, 15, out skipLabel);
            skipButton.onClick.AddListener(() => Press(ref this.onSkip, skipButton));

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
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            float height = portrait ? 640f : 208f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 360f : 120f);

            SetRect(heading.rectTransform, 0f, portrait ? 260f : 78f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);
            float bodyTop = portrait ? 224f : 60f;
            float bodyBottom = portrait ? -150f : -52f;
            SetRect(body.rectTransform, 0f, (bodyTop + bodyBottom) * 0.5f, 842f, bodyTop - bodyBottom);
            SetType(body, portrait ? 29 : 16);
            SetRect((RectTransform)goButton.transform, portrait ? 0f : -212f, portrait ? -196f : -76f,
                portrait ? 842f : 410f, portrait ? 72f : 34f);
            SetRect((RectTransform)skipButton.transform, portrait ? 0f : 212f, portrait ? -280f : -76f,
                portrait ? 842f : 410f, portrait ? 72f : 34f);
            SetType(goLabel, portrait ? 28 : 15);
            SetType(skipLabel, portrait ? 28 : 15);

            // The playbill is a modal above live town UI. Automatic
            // navigation can look outside this card; only its own two
            // actions may receive a directional move.
            goButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnDown = portrait ? skipButton : null,
                selectOnRight = portrait ? null : skipButton
            };
            skipButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = portrait ? goButton : null,
                selectOnLeft = portrait ? null : goButton
            };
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
            heading.font = body.font = goLabel.font = skipLabel.font = font;
            heading.text = RpgUiLocalization.Get(HeadingKey);
            body.text = RpgUiLocalization.Get(BodyKey);
            goLabel.text = RpgUiLocalization.Get(GoKey);
            skipLabel.text = RpgUiLocalization.Get(SkipKey);
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, goButton);
        }

        private void Press(ref Action action, Button button)
        {
            if (disposed || IsDestroyedExternally() || !button.IsActive() || !button.IsInteractable())
                return;
            Action next = action;
            onGo = onSkip = null;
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
            heading == null || body == null || goButton == null || goLabel == null ||
            skipButton == null || skipLabel == null;

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onGo = onSkip = null;
            RpgUiLocalization.Changed -= Refresh;
            if (goButton != null) goButton.onClick.RemoveAllListeners();
            if (skipButton != null) skipButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
