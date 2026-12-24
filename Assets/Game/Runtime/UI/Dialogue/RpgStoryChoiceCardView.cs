using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// A short story card with one to three choices: a dark bottom panel with
    /// a thin border, an optional heading, the body and the choice buttons,
    /// so the place and the player stay visible above it (the ST-01 playbill,
    /// the Jingwan ferry and the stops on its quay). All copy comes from the
    /// saved string tables by key. Presentation only: each choice's action
    /// decides what happens; a choice that keeps the card open may show a
    /// new body with <see cref="ShowBody"/>.
    /// </summary>
    public sealed class RpgStoryChoiceCardView : IDisposable, IRpgCampaignStopView
    {
        public const string CanvasName = "Story choice card canvas";
        /// <summary>Above the walk HUD (95), below the pause (182).</summary>
        public const int CanvasSortingOrder = 139;
        public const int MaxChoices = 3;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] buttons;
        private readonly Text[] labels;
        private readonly string[] labelKeys;
        private readonly Action[] actions;
        private readonly string headingKey;
        private readonly bool largePortraitCopy;
        private string bodyKey;
        private bool? portraitLayout;
        private bool tall;
        private bool largePortraitChoiceTargets = true;
        private float layoutAspect;
        // The scale and box the body was last wrapped for.
        private float wrappedPixelsPerUnit = -1f;
        private Vector2 wrappedSize;
        private int shown;
        private bool pressing;
        private bool disposed;

        public Canvas Canvas => canvasObject != null ? canvasObject.GetComponent<Canvas>() : null;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        public string BodyKey => bodyKey;
        /// <summary>Choices on show (one after <see cref="ShowOutcome"/>).</summary>
        public int ChoiceCount => shown;
        public Button Choice(int index) => buttons[index];
        public bool IsDisposed => disposed || CanvasDestroyed();

        /// <param name="headingKey">String-table key of the heading; null shows none.</param>
        /// <param name="bodyKey">String-table key of the body.</param>
        /// <param name="choices">One to three (label key, action) pairs, first focused.</param>
        public RpgStoryChoiceCardView(Transform parent, string headingKey, string bodyKey,
            params (string LabelKey, Action Act)[] choices)
            : this(parent, headingKey, bodyKey, largePortraitCopy: false, choices)
        {
        }

        internal RpgStoryChoiceCardView(Transform parent, string headingKey, string bodyKey,
            bool largePortraitCopy, params (string LabelKey, Action Act)[] choices)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (string.IsNullOrEmpty(bodyKey)) throw new ArgumentException("A card needs a body.", nameof(bodyKey));
            if (choices == null || choices.Length < 1 || choices.Length > MaxChoices)
                throw new ArgumentException("A card has one to three choices.", nameof(choices));
            this.headingKey = headingKey;
            this.largePortraitCopy = largePortraitCopy;
            this.bodyKey = bodyKey;
            buttons = new Button[choices.Length];
            labels = new Text[choices.Length];
            labelKeys = new string[choices.Length];
            actions = new Action[choices.Length];
            shown = choices.Length;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, CanvasName, CanvasSortingOrder).gameObject;
            var holder = new GameObject("Story choice card bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "Story choice card border",
                Vector2.zero, new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "Story choice card backing",
                Vector2.zero, new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19, Vector2.zero, Vector2.zero, ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 16, Vector2.zero, Vector2.zero, ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Wrap at the set size: best fit shrinks unbroken Chinese.
            body.resizeTextForBestFit = false;
            for (int i = 0; i < choices.Length; i++)
            {
                if (string.IsNullOrEmpty(choices[i].LabelKey) || choices[i].Act == null)
                    throw new ArgumentException("Each choice needs a label key and an action.", nameof(choices));
                int slot = i;
                labelKeys[i] = choices[i].LabelKey;
                actions[i] = choices[i].Act;
                buttons[i] = RpgUiTheme.CreateButton(panel, "Story choice " + i,
                    Vector2.zero, Vector2.zero, 15, out labels[i]);
                buttons[i].onClick.AddListener(() => Press(slot));
            }

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            RpgTextSize.Changed += Refresh;
            RpgUiLocalization.Changed += RepackPagesForLanguage;
            Canvas.willRenderCanvases += KeepBodyWrapCurrent;
            Refresh();
        }

        /// <summary>Raised after every relayout with the aspect it used.</summary>
        public event Action<float> LaidOut;

        /// <summary>The aspect of the last layout.</summary>
        public float LayoutAspect => layoutAspect;

        /// <summary>Top edge of the bottom panel above the canvas bottom.</summary>
        public float PanelTop =>
            panel.anchoredPosition.y + panel.sizeDelta.y * 0.5f * panel.localScale.y;

        /// <summary>
        /// A taller panel (300 instead of 208 in landscape, 360 more in
        /// portrait) for a body that gathers several lines, such as who came
        /// to the M15 banquet. The bottom edge and the buttons stay put.
        /// </summary>
        public bool Tall
        {
            get => tall;
            set
            {
                if (tall == value || disposed || IsDestroyedExternally())
                    return;
                tall = value;
                portraitLayout = null;
                LayoutForViewportAspect(layoutAspect > 0f ? layoutAspect
                    : (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                Refresh();
            }
        }

        internal bool LargePortraitChoiceTargets
        {
            get => largePortraitChoiceTargets;
            set
            {
                if (largePortraitChoiceTargets == value || disposed || IsDestroyedExternally())
                    return;
                largePortraitChoiceTargets = value;
                portraitLayout = null;
                LayoutForViewportAspect(layoutAspect);
            }
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            LayoutPanel(aspect);
            LaidOut?.Invoke(aspect);
        }

        private void LayoutPanel(float aspect)
        {
            layoutAspect = aspect;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool largeTargets = portrait && largePortraitChoiceTargets && (shown > 1 || (shown == 1 && buttons.Length == 1));
            // The 9:16 three-choice stack needs a small optical lift for
            // the middle label. Keep the button and its focus target fixed;
            // the taller portrait and landscape layouts retain their center.
            if (labels.Length > 1)
            {
                RectTransform middleLabel = labels[1].rectTransform;
                Vector2 labelCenter = middleLabel.anchoredPosition;
                labelCenter.y = shown == 3 && portrait && !largeTargets && aspect >= 0.54f ? 12f : 0f;
                middleLabel.anchoredPosition = labelCenter;
            }
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            int count = shown;
            // A single full-width action can accommodate larger text and a
            // 44px target at 320px wide without compressing other story cards.
            bool large = portrait && largePortraitCopy && count == 1;
            if (largePortraitCopy)
                heading.resizeTextForBestFit = !large;
            // Add exactly the extra choice space to the panel, keeping
            // the body the same height and the lowest button aligned.
            float spacing = largeTargets ? 144f : 84f;
            float stack = portrait ? spacing * (count - 1) : 0f;
            float height = large ? 696f : portrait ?
                556f + stack + (largeTargets ? 60f : 0f) + (tall ? 360f : 0f) : tall ? 300f : 208f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            // Landscape keeps the panel's bottom edge where it always was
            // (16 above the canvas bottom) when it grows taller.
            panel.anchoredPosition = new Vector2(0f, portrait ? height * 0.5f + 40f
                : 120f + (height - 208f) * 0.5f);

            float top = height * 0.5f;
            SetRect(heading.rectTransform, 0f, top - (large ? 64f : portrait ? 60f : 26f), 842f,
                large ? 70f : portrait ? 56f : 28f);
            SetType(heading, large ? 42 : portrait ? 32 : 19);
            float bodyTop = top - (large ? 112f : portrait ? 96f : 44f);
            float firstButton = large ? -top + 106f : portrait ? -top + (largeTargets ? 106f : 76f) + stack : -top + 28f;
            float bodyBottom = firstButton + (large ? 83f : portrait ? (largeTargets ? 76f : 46f) : 24f);
            SetRect(body.rectTransform, 0f, (bodyTop + bodyBottom) * 0.5f, 842f, bodyTop - bodyBottom);
            bodyStandardSize = large ? 40 : portrait ? 29 : 16;
            SetType(body, bodyStandardSize);
            ApplyBodyText();
            float width = count == 1 ? 300f : count == 2 ? 410f : 276f;
            for (int i = 0; i < count; i++)
            {
                float x = portrait ? 0f
                    : count == 1 ? 271f
                    : count == 2 ? (i == 0 ? -212f : 212f)
                    : -286f + 286f * i;
                SetRect((RectTransform)buttons[i].transform, x, portrait ? firstButton - spacing * i : firstButton,
                    portrait ? 842f : width, large || largeTargets ? 132f : portrait ? 72f : 34f);
                SetType(labels[i], large ? 40 : portrait ? 28 : 15);
                if (largePortraitCopy)
                    labels[i].resizeTextForBestFit = !large;
            }

            // The card is a modal above live scene UI: directional moves
            // stay among its own choices (down/up in portrait, right/left
            // in landscape) and never wander to other controls.
            for (int i = 0; i < count; i++)
            {
                Button previous = i > 0 ? buttons[i - 1] : null;
                Button next = i + 1 < count ? buttons[i + 1] : null;
                buttons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = portrait ? previous : null,
                    selectOnDown = portrait ? next : null,
                    selectOnLeft = portrait ? null : previous,
                    selectOnRight = portrait ? null : next
                };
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

        /// <summary>
        /// Settles the card: shows the result body and leaves a single
        /// choice (e.g. Go On) in the first slot; the others are hidden.
        /// </summary>
        public void ShowOutcome(string bodyKey, string labelKey, Action act)
        {
            if (disposed || IsDestroyedExternally() || string.IsNullOrEmpty(bodyKey) ||
                string.IsNullOrEmpty(labelKey) || act == null)
                return;
            // Anything shown from outside replaces the pages.
            pagedKeyIndex = -1;
            this.bodyKey = bodyKey;
            labelKeys[0] = labelKey;
            actions[0] = act;
            for (int i = 1; i < buttons.Length; i++)
            {
                actions[i] = null;
                buttons[i].gameObject.SetActive(false);
            }
            shown = 1;
            portraitLayout = null;
            LayoutForViewportAspect(layoutAspect > 0f ? layoutAspect
                : (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
            Refresh();
        }

        /// <summary>Shows another body (e.g. a choice's result) and keeps the choices.</summary>
        public void ShowBody(string key)
        {
            if (disposed || string.IsNullOrEmpty(key)) return;
            pagedKeyIndex = -1;
            bodyKey = key;
            Refresh();
        }

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = font;
            bool titled = !string.IsNullOrEmpty(headingKey);
            heading.gameObject.SetActive(titled);
            heading.text = titled ? RpgUiLocalization.Get(headingKey) : string.Empty;
            ApplyBodyText();
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i].font = font;
                labels[i].text = RpgUiLocalization.Get(labelKeys[i]);
            }
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, buttons[0]);
        }

        // UGUI wraps Chinese anywhere, so a full stop or closing quote can
        // land at the start of a line; break one character earlier instead,
        // as the dialogue pager does. Re-run whenever the size or copy changes.
        private void ApplyBodyText()
        {
            string raw = BodyCopy(bodyKey);
            if (body.font == null)
            {
                body.text = raw;
                wrappedPixelsPerUnit = -1f;
                return;
            }
            Vector2 size = body.rectTransform.rect.size;
            wrappedPixelsPerUnit = body.pixelsPerUnit;
            wrappedSize = size;
            // The player's large text size (pause menu): the body a quarter
            // larger when it still fits the card, otherwise the authored size.
            if (RpgTextSize.Large && bodyStandardSize > 0)
            {
                SetType(body, RpgTextSize.Scale(bodyStandardSize));
                var generator = new TextGenerator();
                string large = RpgDialoguePager.WrapChineseKinsoku(raw, generator,
                    body.GetGenerationSettings(size));
                float height = generator.GetPreferredHeight(large,
                    body.GetGenerationSettings(new Vector2(size.x, 0f))) / Mathf.Max(0.0001f, body.pixelsPerUnit);
                if (height <= size.y + 0.5f)
                {
                    body.text = large;
                    return;
                }
            }
            if (bodyStandardSize > 0 && body.fontSize != bodyStandardSize)
                SetType(body, bodyStandardSize);
            body.text = RpgDialoguePager.WrapChineseKinsoku(raw, new TextGenerator(),
                body.GetGenerationSettings(size));
        }

        /// <summary>The body's authored size in the current layout.</summary>
        internal int BodyStandardSize => bodyStandardSize;

        private int bodyStandardSize;

        /// <summary>
        /// Separates the keys of a body built from several string-table
        /// entries, each read in the current language and shown on its own
        /// line (e.g. one line per guest who came).
        /// </summary>
        public const char BodyKeySeparator = '|';

        /// <summary>The label of the button that turns to the next page.</summary>
        public const string NextPageLabelKey = "ui.story_card.next_page";

        // Every layout the card takes: landscape and portrait (tall and
        // short portrait share the portrait body box).
        private static readonly float[] PageFitAspects = { 16f / 9f, 320f / 800f, 320f / 568f };

        /// <summary>
        /// Groups body keys, in order, into as few pages as fit whole in every
        /// layout this card takes, so a long composed body (several
        /// side stories' lines on one card) is turned through rather than cut
        /// off. A key that alone does not fit still gets a page of its own.
        /// </summary>
        public string[] PackBodyPages(params string[] keys)
        {
            if (keys == null || keys.Length == 0)
                return Array.Empty<string>();
            if (disposed || IsDestroyedExternally() || body.font == null)
                return new[] { JoinBodyKeys(keys) };
            float restore = layoutAspect > 0f ? layoutAspect
                : (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            var pages = new System.Collections.Generic.List<string>();
            var current = new System.Collections.Generic.List<string>();
            try
            {
                foreach (string key in keys)
                {
                    current.Add(key);
                    if (current.Count > 1 && !FitsEveryLayout(JoinBodyKeys(current.ToArray())))
                    {
                        current.RemoveAt(current.Count - 1);
                        pages.Add(JoinBodyKeys(current.ToArray()));
                        current.Clear();
                        current.Add(key);
                    }
                }
                pages.Add(JoinBodyKeys(current.ToArray()));
            }
            finally
            {
                portraitLayout = null;
                LayoutPanel(restore);
                ApplyBodyText();
            }
            return pages.ToArray();
        }

        private bool FitsEveryLayout(string composedKey)
        {
            string raw = BodyCopy(composedKey);
            foreach (float aspect in PageFitAspects)
            {
                portraitLayout = null;
                LayoutPanel(aspect);
                // Pages are packed at the authored size; large text then
                // draws each page bigger only where it still fits.
                SetType(body, bodyStandardSize);
                Vector2 size = body.rectTransform.rect.size;
                var generator = new TextGenerator();
                string wrapped = RpgDialoguePager.WrapChineseKinsoku(raw, generator,
                    body.GetGenerationSettings(size));
                float height = generator.GetPreferredHeight(wrapped,
                    body.GetGenerationSettings(new Vector2(size.x, 0f))) / Mathf.Max(0.0001f, body.pixelsPerUnit);
                if (height > size.y + 0.5f)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Shows the pages one after another on this card, each turned with a
        /// "Go on" button; the last page carries the given choice.
        /// </summary>
        public void ShowPages(string[] pages, string lastLabelKey, Action lastAct)
        {
            if (pages == null || pages.Length == 0 || string.IsNullOrEmpty(lastLabelKey) || lastAct == null)
                return;
            pagedKeys = string.Join(BodyKeySeparator.ToString(), pages).Split(BodyKeySeparator);
            pagedLastLabelKey = lastLabelKey;
            pagedLastAct = lastAct;
            ShowPage(pages, 0);
        }

        // The lines being turned through, and the first line of the page
        // on show (-1 when no pages are on show).
        private string[] pagedKeys;
        private string pagedLastLabelKey;
        private Action pagedLastAct;
        private int pagedKeyIndex = -1;

        private void ShowPage(string[] pages, int index)
        {
            index = Mathf.Clamp(index, 0, pages.Length - 1);
            if (index >= pages.Length - 1)
                ShowOutcome(pages[pages.Length - 1], pagedLastLabelKey, pagedLastAct);
            else
                ShowOutcome(pages[index], NextPageLabelKey, () => ShowPage(pages, index + 1));
            int first = 0;
            for (int i = 0; i < index; i++)
                first += pages[i].Split(BodyKeySeparator).Length;
            pagedKeyIndex = first;
        }

        /// <summary>The first line of the page on show, or -1 without pages.</summary>
        internal int PagedKeyIndex => pagedKeyIndex;

        // Another language runs longer or shorter: pack the lines again and
        // stay on the page that holds the line the reader had reached.
        private void RepackPagesForLanguage()
        {
            if (disposed || IsDestroyedExternally() || pagedKeys == null || pagedKeyIndex < 0)
                return;
            int reached = pagedKeyIndex;
            string[] pages = PackBodyPages(pagedKeys);
            int seen = 0;
            for (int i = 0; i < pages.Length; i++)
            {
                int count = pages[i].Split(BodyKeySeparator).Length;
                if (reached < seen + count)
                {
                    ShowPage(pages, i);
                    return;
                }
                seen += count;
            }
            ShowPage(pages, pages.Length - 1);
        }

        public static string JoinBodyKeys(params string[] keys) =>
            string.Join(BodyKeySeparator.ToString(), keys);

        private static string BodyCopy(string key)
        {
            if (key.IndexOf(BodyKeySeparator) < 0)
                return RpgUiLocalization.Get(key);
            string[] parts = key.Split(BodyKeySeparator);
            for (int i = 0; i < parts.Length; i++)
                parts[i] = RpgUiLocalization.Get(parts[i]);
            return string.Join("\n", parts);
        }

        // UGUI lays text out at the canvas's current scale, and glyph widths
        // round differently at each pixel size, so a wrap worked out before
        // the canvas scaler settled (or before the window changed size) can
        // still put "，" at a line start. Wrap again whenever the scale or
        // the body's box has changed since the last wrap.
        private void KeepBodyWrapCurrent()
        {
            if (disposed)
            {
                Canvas.willRenderCanvases -= KeepBodyWrapCurrent;
                return;
            }
            if (IsDestroyedExternally() || body.font == null || !body.isActiveAndEnabled)
                return;
            if (Mathf.Approximately(body.pixelsPerUnit, wrappedPixelsPerUnit) &&
                body.rectTransform.rect.size == wrappedSize)
                return;
            ApplyBodyText();
        }

        private void Press(int index)
        {
            if (disposed || pressing || IsDestroyedExternally() ||
                !buttons[index].IsActive() || !buttons[index].IsInteractable())
                return;
            pressing = true;
            try
            {
                actions[index]?.Invoke();
            }
            finally
            {
                pressing = false;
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
            if (canvasObject == null || panel == null || panelBorder == null || panelBacking == null ||
                heading == null || body == null)
                return true;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] == null || labels[i] == null)
                    return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RpgUiLocalization.Changed -= Refresh;
            RpgTextSize.Changed -= Refresh;
            RpgUiLocalization.Changed -= RepackPagesForLanguage;
            Canvas.willRenderCanvases -= KeepBodyWrapCurrent;
            for (int i = 0; i < buttons.Length; i++)
            {
                actions[i] = null;
                if (buttons[i] != null) buttons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
