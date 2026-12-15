using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Shared UGUI factory, palette, viewport-aspect scaler, and safe canvas
    /// teardown helper for M00-M04 narrative/preparation views.
    /// Keeps UGUI as the single UI system without introducing any state or save authority.
    /// </summary>
    public static class RpgUiTheme
    {
        public const float ReferenceWidth = 960f;
        public const float ReferenceHeight = 540f;

        public static readonly Color DefaultBackdropColor = new Color(0.04f, 0.07f, 0.08f, 0.98f);
        /// <summary>Light paper tone: body text on dark panels.</summary>
        public static readonly Color DefaultPaperColor = new Color(0.92f, 0.89f, 0.81f, 1f);

        // Story card palette. Every story card is a dark JRPG panel with a
        // thin brass border, light text and dark buttons that glow brass
        // when focused, the same look as the on-location dialogue box and
        // the title screen (the cream paper cards are gone).
        public static readonly Color CardPaperColor = new Color(0.06f, 0.08f, 0.10f, 0.97f);
        public static readonly Color CardInkColor = new Color(0.90f, 0.87f, 0.80f, 1f);
        public static readonly Color CardAccentColor = new Color(0.94f, 0.78f, 0.48f, 1f);
        public static readonly Color CardButtonColor = new Color(0.11f, 0.14f, 0.17f, 1f);
        public static readonly Color CardBorderColor = new Color(0.66f, 0.55f, 0.36f, 0.95f);

        public static readonly Color DefaultInkColor = CardInkColor;
        public static readonly Color DefaultButtonColor = CardButtonColor;

        /// <summary>
        /// Create an empty screen-space overlay canvas under <paramref name="parent"/>:
        /// a RectTransform + Canvas object at the given sorting order, a
        /// CanvasScaler on the shared 960x540 Expand fit, and a GraphicRaycaster.
        /// Story views build their own panels on the returned canvas.
        /// </summary>
        public static Canvas CreateScreenCanvas(Transform parent, string name, int sortingOrder)
        {
            var canvasObject = new GameObject(name,
                typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            FitReferenceArea(scaler);
            canvasObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static GameObject CreateOverlayCanvas(
            Transform parent,
            string canvasName,
            int sortingOrder,
            out RectTransform authoredPanel,
            Color? backdropColor = null,
            Color? paperColor = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (string.IsNullOrWhiteSpace(canvasName))
                throw new ArgumentException("Canvas name is required.", nameof(canvasName));

            var canvas = CreateScreenCanvas(parent, canvasName, sortingOrder);
            var canvasObject = canvas.gameObject;

            CreatePanel(canvas.transform, canvasName + " backdrop",
                new Vector2(ReferenceWidth - 10f, ReferenceHeight - 10f),
                backdropColor ?? DefaultBackdropColor);

            var page = new GameObject(canvasName + " panel", typeof(RectTransform));
            page.transform.SetParent(canvas.transform, false);
            authoredPanel = (RectTransform)page.transform;
            authoredPanel.anchorMin = authoredPanel.anchorMax = new Vector2(0.5f, 0.5f);
            authoredPanel.sizeDelta = new Vector2(ReferenceWidth, ReferenceHeight);

            Image paper = CreatePanel(authoredPanel, canvasName + " paper",
                new Vector2(ReferenceWidth - 40f, ReferenceHeight - 25f),
                paperColor ?? CardPaperColor);
            var border = paper.gameObject.AddComponent<Outline>();
            border.effectColor = CardBorderColor;
            border.effectDistance = new Vector2(2f, -2f);

            return canvasObject;
        }

        // Paper and controls are centred siblings on the authored story card.
        // Round inward when the paper has an odd height (515 at 960x540).
        internal static float CardFooterY(RectTransform paper, float buttonHeight) =>
            Mathf.Ceil(paper.anchoredPosition.y + paper.rect.yMin + 16f + buttonHeight * 0.5f);

        public static Image CreatePanel(Transform parent, string name, Vector2 size, Color color)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            var item = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            item.transform.SetParent(parent, false);
            var graphic = item.GetComponent<Image>();
            graphic.color = color;
            graphic.raycastTarget = false;
            var rect = graphic.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            return graphic;
        }

        public static Text CreateLabel(
            Transform parent,
            int fontSize,
            Vector2 position,
            Vector2 dimensions,
            Color? color = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            var result = RpgUiLabels.AddLabel(parent, "", fontSize,
                color ?? DefaultInkColor, position, dimensions);
            result.resizeTextForBestFit = true;
            result.resizeTextMinSize = 10;
            result.resizeTextMaxSize = fontSize;
            result.raycastTarget = false;
            return result;
        }

        public static Button CreateButton(
            Transform parent,
            string name,
            Vector2 position,
            Vector2 size,
            int fontSize,
            out Text label,
            Color? buttonColor = null,
            Color? textColor = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            var obj = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            var image = obj.GetComponent<Image>();
            // The tint multiplies a white image, so the resting colour and
            // the brass focus glow both show on dark and light buttons.
            Color fill = buttonColor ?? DefaultButtonColor;
            image.color = Color.white;
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var button = obj.GetComponent<Button>();
            button.targetGraphic = image;
            button.colors = ButtonTint(fill);
            ApplyButtonRestingTint(button);
            Color ink = textColor ?? (fill.grayscale > 0.5f ? new Color(0.12f, 0.17f, 0.20f, 1f) : CardInkColor);
            label = CreateLabel(obj.transform, fontSize, Vector2.zero, size, ink);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(10f, 2f);
            label.rectTransform.offsetMax = new Vector2(-10f, -2f);
            return button;
        }

        /// <summary>Resting fill, brass when hovered or focused, deeper brass when pressed.</summary>
        public static ColorBlock ButtonTint(Color fill)
        {
            ColorBlock tint = ColorBlock.defaultColorBlock;
            tint.normalColor = fill;
            tint.highlightedColor = Color.Lerp(fill, CardAccentColor, 0.35f);
            tint.selectedColor = Color.Lerp(fill, CardAccentColor, 0.5f);
            tint.pressedColor = Color.Lerp(fill, CardAccentColor, 0.7f);
            tint.disabledColor = new Color(fill.r, fill.g, fill.b, fill.a * 0.5f);
            tint.colorMultiplier = 1f;
            tint.fadeDuration = 0.08f;
            return tint;
        }

        /// <summary>
        /// Applies the current ColorTint resting state immediately and cancels
        /// the initial fade from Unity's default white renderer. Call after
        /// assigning a custom ColorBlock to a runtime-created Button.
        /// </summary>
        public static void ApplyButtonRestingTint(Button button)
        {
            if (button == null) throw new ArgumentNullException(nameof(button));
            Graphic target = button.targetGraphic;
            if (target == null)
            {
                target = button.GetComponent<Graphic>();
                if (target == null)
                    throw new InvalidOperationException("A tinted button needs a target Graphic.");
                button.targetGraphic = target;
            }

            Color resting = button.colors.normalColor * button.colors.colorMultiplier;
            target.canvasRenderer.SetColor(resting);
            target.CrossFadeColor(resting, 0f, true, true);
        }

        // ------------------------------------------------ on-location dialogue
        // A scene that plays where the player stands (the town stays on
        // screen behind it) uses a dark JRPG dialogue box along the bottom of
        // the authored 960x540 view and a choice column on the right above
        // it. The centre and upper band stay free: the world camera frames
        // the player there (see LinchaoTownWalk.SceneFocusDrop).

        public static readonly Color DialogueBoxColor = new Color(0.05f, 0.07f, 0.08f, 0.92f);
        public static readonly Color DialogueBorderColor = new Color(0.66f, 0.55f, 0.36f, 1f);
        public static readonly Color DialoguePortraitColor = new Color(0.11f, 0.14f, 0.15f, 1f);
        public static readonly Color NameplateTextColor = new Color(0.94f, 0.81f, 0.54f, 1f);
        public const float DialogueBorderWidth = 2f;

        public static readonly Vector2 DialogueBoxPosition = new Vector2(0f, -165f);
        public static readonly Vector2 DialogueBoxSize = new Vector2(900f, 190f);
        public static readonly Vector2 DialoguePortraitPosition = new Vector2(-386f, -150f);
        public static readonly Vector2 DialoguePortraitSize = new Vector2(96f, 96f);
        public static readonly Vector2 DialogueTextPosition = new Vector2(56f, -149f);
        public static readonly Vector2 DialogueTextSize = new Vector2(740f, 118f);
        public static readonly Vector2 NameplatePosition = new Vector2(-270f, -68f);
        public static readonly Vector2 NameplateSize = new Vector2(320f, 30f);
        public static readonly Vector2 DialogueAdvancePosition = new Vector2(304f, -230f);
        public static readonly Vector2 DialogueAdvanceSize = new Vector2(260f, 36f);

        public const float ChoiceColumnX = 280f;
        public const float ChoiceColumnWidth = 360f;
        public const float ChoiceHeight = 44f;
        public const float ChoiceSpacing = 6f;
        public const float ChoiceColumnPadding = 8f;
        /// <summary>Bottom edge of the choice column, just above the dialogue box.</summary>
        public const float ChoiceColumnBottom = -58f;

        public static Vector2 ChoiceColumnSize(int count)
        {
            int rows = Mathf.Max(1, count);
            return new Vector2(ChoiceColumnWidth + 2f * ChoiceColumnPadding,
                rows * ChoiceHeight + (rows - 1) * ChoiceSpacing + 2f * ChoiceColumnPadding);
        }

        public static Vector2 ChoiceColumnPosition(int count) =>
            new Vector2(ChoiceColumnX, ChoiceColumnBottom + ChoiceColumnSize(count).y * 0.5f);

        public static Vector2 ChoicePosition(int index, int count)
        {
            float top = ChoiceColumnBottom + ChoiceColumnSize(count).y;
            return new Vector2(ChoiceColumnX,
                top - ChoiceColumnPadding - ChoiceHeight * 0.5f - index * (ChoiceHeight + ChoiceSpacing));
        }

        public static Vector2 ChoiceSize => new Vector2(ChoiceColumnWidth, ChoiceHeight);

        /// <summary>
        /// Make an overlay canvas's full-screen backdrop and paper fully
        /// transparent and non-raycast so the live world shows through.
        /// </summary>
        public static void ClearOverlayBackdrop(GameObject canvasObject, RectTransform authoredPanel)
        {
            if (canvasObject == null) throw new ArgumentNullException(nameof(canvasObject));
            string canvasName = canvasObject.name;
            ClearPanel(canvasObject.transform.Find(canvasName + " backdrop"));
            if (authoredPanel != null)
                ClearPanel(authoredPanel.Find(canvasName + " paper"));
        }

        // When a held world vanishes, keep the active dialogue and its page;
        // restore only a dark background, not the old paper or input targets.
        internal static void RestoreDarkBackdrop(GameObject canvasObject)
        {
            if (canvasObject == null)
                return;
            Transform backdrop = canvasObject.transform.Find(canvasObject.name + " backdrop");
            if (backdrop == null || !backdrop.TryGetComponent<Image>(out var image))
                return;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.color = DefaultBackdropColor;
        }

        private static void ClearPanel(Transform panel)
        {
            Image image = panel != null ? panel.GetComponent<Image>() : null;
            if (image == null)
                return;
            image.color = Color.clear;
            image.raycastTarget = false;
        }

        /// <summary>
        /// A dark panel with a thin light border: the border is the returned
        /// outer image, the fill is its child "name fill". Hiding the outer
        /// object hides both.
        /// </summary>
        public static Image CreateBorderedPanel(Transform parent, string name, Vector2 position,
            Vector2 size, Color? fillColor = null, Color? borderColor = null)
        {
            Image border = CreatePanel(parent, name,
                size + new Vector2(2f * DialogueBorderWidth, 2f * DialogueBorderWidth),
                borderColor ?? DialogueBorderColor);
            border.rectTransform.anchoredPosition = position;
            CreatePanel(border.transform, name + " fill", size, fillColor ?? DialogueBoxColor);
            return border;
        }

        // ------------------------------------------------------ screen fit
        //
        // Every canvas scales the 960x540 reference area to the screen with
        // CanvasScaler's Expand mode: the whole reference area is always on
        // screen at the largest size that fits, and a screen of another
        // shape gets extra room on one side only (16:10 and 4:3 are taller,
        // 21:9 and 32:9 are wider). The old geometric-mean match (0.5)
        // instead cut the height to 467 on 21:9 and the width to 832 on
        // 4:3, so a 900-wide dialogue box or a bottom-row button ran off
        // the screen and every view had to shrink itself to compensate.
        // Edge-anchored HUD then sits at the real screen edges and the story
        // panels stay centred at full size on every monitor. The world-map
        // HUD canvases keep their own 1280x720 or 960x540 reference and use
        // the same Expand fit through the overloads that take a reference.

        /// <summary>Use the shared screen fit (Expand) on a canvas scaler.</summary>
        public static void FitReferenceArea(CanvasScaler scaler)
        {
            FitReferenceArea(scaler, new Vector2(ReferenceWidth, ReferenceHeight));
        }

        /// <summary>
        /// Use the shared screen fit (Expand) on a canvas scaler that keeps
        /// its own reference resolution (the world-map HUD canvases are
        /// authored at 1280x720 or 960x540).
        /// </summary>
        public static void FitReferenceArea(CanvasScaler scaler, Vector2 referenceResolution)
        {
            if (scaler == null)
                return;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.matchWidthOrHeight = 0.5f;
        }

        /// <summary>
        /// Counter-scale authored UI that lives inside a smaller Expand-fit
        /// screen or a world-space canvas. Invalid sizes preserve the base scale.
        /// </summary>
        public static float ReferenceAreaCounterScale(int screenWidth, int screenHeight)
        {
            if (screenWidth <= 0 || screenHeight <= 0)
                return 1f;

            float fitScale = Mathf.Min(screenWidth / ReferenceWidth, screenHeight / ReferenceHeight);
            return fitScale > 0f && fitScale < 1f ? 1f / fitScale : 1f;
        }

        /// <summary>
        /// The canvas size, in reference units, that a screen of this shape
        /// gets: never smaller than 960x540 on either side.
        /// </summary>
        public static Vector2 LogicalCanvasSize(float aspect)
        {
            return LogicalCanvasSize(aspect, new Vector2(ReferenceWidth, ReferenceHeight));
        }

        /// <summary>
        /// The canvas size, in reference units, that a screen of this shape
        /// gets under the Expand fit of the given reference resolution: never
        /// smaller than the reference on either side. Invalid aspects use the
        /// reference's own shape.
        /// </summary>
        public static Vector2 LogicalCanvasSize(float aspect, Vector2 referenceResolution)
        {
            if (!(aspect > 0f) || float.IsNaN(aspect) || float.IsInfinity(aspect))
                aspect = referenceResolution.x / referenceResolution.y;
            return new Vector2(Mathf.Max(referenceResolution.x, referenceResolution.y * aspect),
                Mathf.Max(referenceResolution.y, referenceResolution.x / aspect));
        }

        /// <summary>
        /// Fit a 960x540 authored panel into the canvas of a screen of this
        /// shape. With the Expand fit the whole reference area is always on
        /// screen, so the panel keeps its full size; invalid aspects leave it
        /// untouched.
        /// </summary>
        public static void ApplyViewportAspectScale(RectTransform authoredPanel, float aspect)
        {
            if (authoredPanel == null || !(aspect > 0f) || float.IsNaN(aspect) ||
                float.IsInfinity(aspect))
                return;
            Vector2 canvas = LogicalCanvasSize(aspect);
            float scale = Mathf.Min(1f, Mathf.Min(canvas.x / ReferenceWidth, canvas.y / ReferenceHeight));
            authoredPanel.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>
        /// A HUD plate anchored to a screen edge or corner: a dark panel with
        /// a thin brass border and one centred line of text. The label is
        /// returned; the plate (to show or hide) comes back as <paramref name="plate"/>.
        /// </summary>
        public static Text CreateHudPlate(RectTransform parent, string name, Vector2 anchor,
            Vector2 position, Vector2 size, int fontSize, Color ink, out GameObject plate)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            plate = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            plate.transform.SetParent(parent, false);
            var rect = (RectTransform)plate.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var fill = plate.GetComponent<Image>();
            fill.color = CardPaperColor;
            fill.raycastTarget = false;
            var border = plate.AddComponent<Outline>();
            border.effectColor = CardBorderColor;
            border.effectDistance = new Vector2(1f, -1f);
            Text label = CreateLabel(rect, fontSize, Vector2.zero, size - new Vector2(16f, 6f), ink);
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(10, fontSize - 4);
            label.resizeTextMaxSize = fontSize;
            return label;
        }

        public static void SafeDestroyCanvas(GameObject canvasObject)
        {
            if (canvasObject == null)
                return;
            canvasObject.SetActive(false);
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(canvasObject);
            else
                UnityEngine.Object.DestroyImmediate(canvasObject);
        }
    }
}
