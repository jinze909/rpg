using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>How one spearman's overhead plate reads this frame.</summary>
    public enum S00IntentMarkerStyle
    {
        /// <summary>Not shown (down, missing or no tutorial turn).</summary>
        Hidden = 0,
        /// <summary>Advance, reeling or a harmless move: brass on the dark plate.</summary>
        Quiet = 1,
        /// <summary>A strike that hurts the hero this turn: red text and border.</summary>
        Threat = 2,
        /// <summary>Winding up or the wound-up heavy thrust: bright amber plate with a "!".</summary>
        Warning = 3,
    }

    /// <summary>
    /// The overhead intent plates of the S00 bridgehead tutorial: one small
    /// dark plate with a thin border above each living spearman's head,
    /// carrying exactly the text of that spearman's card ("Thrust 2",
    /// "Heavy 4", "Reeling"). The plates are children of the battle HUD,
    /// placed each frame from the world camera, so they follow the figures
    /// and show in every capture. They read the encounter's card copy and
    /// hold no battle state of their own: ORK resolves every number.
    /// Placement keeps every plate above every figure it spans and clear of
    /// the other plates; a plate that would cover a neighbour steps up a row.
    /// </summary>
    public sealed class WhitewaterDefenseIntentMarkers
    {
        public const string PlateNamePrefix = "S00 intent marker ";
        public const string PickNamePrefix = "S00 pick spearman ";
        public const string CursorName = "S00 attack target";
        public const int FontSize = 14;
        public const int PortraitMinFontPixels = 12;
        public const float PlateHeight = 20f;
        /// <summary>Canvas units between a figure's head and the plate.</summary>
        public const float HeadClearance = 4f;
        /// <summary>Canvas units between two stacked plates.</summary>
        public const float PlateGap = 2f;
        /// <summary>Half a 16 px bridge figure, in world units.</summary>
        public const float FigureHalfWidthWorld = 8f / 16f;
        private const float PadX = 6f;
        private const float WarningGlyphWidth = 10f;
        private const float PulseHz = 2.2f;

        private static readonly Color PlateColor = new Color(0.05f, 0.07f, 0.09f, 0.92f);
        private static readonly Color QuietBorder = new Color(0.66f, 0.55f, 0.36f, 0.75f);
        private static readonly Color QuietText = new Color(0.93f, 0.82f, 0.55f);
        private static readonly Color ThreatColor = new Color(1f, 0.55f, 0.42f);
        private static readonly Color WarningLow = new Color(0.95f, 0.66f, 0.18f, 0.98f);
        private static readonly Color WarningHigh = new Color(1f, 0.86f, 0.38f, 1f);
        private static readonly Color WarningText = new Color(0.08f, 0.06f, 0.03f, 1f);
        private static readonly Color ActingBorder = new Color(1f, 0.96f, 0.84f, 1f);

        private sealed class Plate
        {
            public RectTransform Rect;
            public Image Background;
            public Outline Border;
            public Text Label;
            public Text Glyph;
        }

        private readonly Plate[] plates;
        private readonly Rect[] placed;
        private readonly Vector2[] heads;
        private readonly Vector2[] sizes;
        private readonly bool[] shown;
        private readonly Rect[] figures;
        private readonly RectTransform[] picks;
        private readonly RectTransform cursor;
        private int figureCount;

        public WhitewaterDefenseIntentMarkers(Transform hudRoot, int count, System.Action<int> select = null)
        {
            plates = new Plate[count];
            placed = new Rect[count];
            heads = new Vector2[count];
            sizes = new Vector2[count];
            shown = new bool[count];
            figures = new Rect[count + 1];
            for (int i = 0; i < count; i++)
                plates[i] = CreatePlate(hudRoot, i);
            if (select == null)
                return;

            // Keep the plates passive. Only the projected bodies take clicks,
            // with no extra Selectables in controller navigation.
            picks = new RectTransform[count];
            for (int i = 0; i < count; i++)
                picks[i] = CreatePick(hudRoot, i, select);
            var arrow = new GameObject(CursorName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            cursor = arrow.rectTransform;
            cursor.SetParent(hudRoot, false);
            arrow.sprite = RpgLiveUiArtSkinOverhaul.FocusArrow;
            arrow.raycastTarget = false;
            cursor.localRotation = Quaternion.Euler(0f, 0f, 90f);
            cursor.gameObject.SetActive(false);
        }

        private static RectTransform CreatePick(Transform parent, int index, System.Action<int> select)
        {
            var go = new GameObject(PickNamePrefix + index, typeof(RectTransform), typeof(Image), typeof(EventTrigger));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = Color.clear;
            var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            click.callback.AddListener(data =>
            {
                if (data is PointerEventData pointer && pointer.button == PointerEventData.InputButton.Left)
                    select(index);
            });
            go.GetComponent<EventTrigger>().triggers.Add(click);
            go.SetActive(false);
            return (RectTransform)go.transform;
        }

        public int Count => plates.Length;

        /// <summary>The plate's label, for tests and captures; null if destroyed.</summary>
        public Text Label(int index) =>
            index >= 0 && index < plates.Length ? plates[index]?.Label : null;

        /// <summary>The plate's box in HUD canvas units (centre-origin), if shown.</summary>
        public bool TryGetPlateRect(int index, out Rect rect)
        {
            rect = default;
            if (index < 0 || index >= plates.Length || plates[index]?.Rect == null ||
                !plates[index].Rect.gameObject.activeSelf)
                return false;
            rect = placed[index];
            return true;
        }

        /// <summary>The figure boxes used by the last placement (hero first if seen).</summary>
        public int CopyFigureRects(Rect[] into)
        {
            int n = Mathf.Min(figureCount, into != null ? into.Length : 0);
            for (int i = 0; i < n; i++)
                into[i] = figures[i];
            return n;
        }

        public void HideAll()
        {
            foreach (Plate plate in plates)
                if (plate?.Rect != null && plate.Rect.gameObject.activeSelf)
                    plate.Rect.gameObject.SetActive(false);
            if (cursor != null)
                cursor.gameObject.SetActive(false);
            if (picks != null)
                foreach (RectTransform pick in picks)
                    if (pick != null)
                        pick.gameObject.SetActive(false);
        }

        public void RefreshFont(Font font)
        {
            foreach (Plate plate in plates)
            {
                if (plate?.Label == null)
                    continue;
                plate.Label.font = font;
                plate.Glyph.font = font;
            }
        }

        /// <summary>
        /// Places and styles the plates for this frame. <paramref name="enemies"/>
        /// and <paramref name="hero"/> are the figures as drawn now; texts and
        /// styles come straight from the spearman cards. <paramref name="scale"/>
        /// is the HUD's portrait scale: a phone draws the plates as big as
        /// its cards, so the intent stays readable over the small figures.
        /// </summary>
        public void Sync(Camera camera, Vector2 canvasSize, S00TutorialFigureAnchor? hero,
            S00TutorialFigureAnchor?[] enemies, string[] texts, S00IntentMarkerStyle[] styles,
            bool[] acting, float now, float scale = 1f, bool picking = false, int target = -1,
            float portraitPixelsPerCanvasUnit = 0f)
        {
            if (float.IsNaN(scale) || scale < 1f)
                scale = 1f;
            if (camera == null || canvasSize.x <= 0f || canvasSize.y <= 0f)
            {
                HideAll();
                return;
            }
            // Grow the actual type before packing the plates, not after rendering.
            float pixelScale = portraitPixelsPerCanvasUnit * scale;
            int fontSize = pixelScale > 0f && !float.IsInfinity(pixelScale)
                ? Mathf.CeilToInt(Mathf.Clamp(PortraitMinFontPixels / pixelScale, FontSize, 28f))
                : FontSize;
            // UGUI rasterizes dynamic glyphs for the Text size and Canvas scale,
            // not the plate's transform. Rasterize the larger portrait glyph,
            // and counter-scale the Text child to keep the same on-screen size.
            float textRasterScale = pixelScale > 0f && !float.IsInfinity(pixelScale) ? scale : 1f;
            int rasterFontSize = Mathf.CeilToInt(fontSize * textRasterScale);
            float height = PlateHeight + fontSize - FontSize;
            float warningWidth = Mathf.Ceil(WarningGlyphWidth * fontSize / FontSize);
            figureCount = 0;
            if (hero.HasValue)
                figures[figureCount++] = FigureRect(camera, canvasSize, hero.Value);
            for (int i = 0; i < plates.Length; i++)
            {
                shown[i] = false;
                if (i >= enemies.Length || !enemies[i].HasValue)
                    continue;
                S00TutorialFigureAnchor anchor = enemies[i].Value;
                Rect figure = FigureRect(camera, canvasSize, anchor);
                figures[figureCount++] = figure;
                Plate plate = plates[i];
                if (plate?.Rect == null || styles[i] == S00IntentMarkerStyle.Hidden ||
                    string.IsNullOrEmpty(texts[i]))
                    continue;
                shown[i] = true;
                if (picking && picks != null)
                {
                    picks[i].anchoredPosition = figure.center;
                    picks[i].sizeDelta = figure.size;
                    if (i == target)
                    {
                        // The same seven-pixel cursor as the focused command,
                        // below the feet so it never covers a face or warning.
                        float size = 7f * Mathf.Round(3f * scale);
                        cursor.sizeDelta = new Vector2(size, size);
                        cursor.anchoredPosition = new Vector2(Mathf.Round(figure.center.x),
                            Mathf.Round(figure.yMin - size * 0.5f));
                    }
                }
                if (plate.Label.fontSize != rasterFontSize)
                {
                    plate.Label.fontSize = rasterFontSize;
                    plate.Glyph.fontSize = rasterFontSize;
                }
                if (plate.Label.text != texts[i])
                    plate.Label.text = texts[i];
                bool warning = styles[i] == S00IntentMarkerStyle.Warning;
                float textWidth = Mathf.Ceil(plate.Label.preferredWidth / textRasterScale);
                float width = textWidth + 2f * PadX + (warning ? warningWidth : 0f);
                sizes[i] = new Vector2(Mathf.Ceil(width * scale), Mathf.Ceil(height * scale));
                heads[i] = new Vector2(figure.center.x, figure.yMax);
            }

            LayOut(figures, figureCount, heads, sizes, shown, placed);

            bool showCursor = picking && target >= 0 && target < shown.Length && shown[target];
            if (cursor != null && cursor.gameObject.activeSelf != showCursor)
                cursor.gameObject.SetActive(showCursor);
            for (int i = 0; i < plates.Length; i++)
            {
                if (picks != null && picks[i].gameObject.activeSelf != (picking && shown[i]))
                    picks[i].gameObject.SetActive(picking && shown[i]);
                Plate plate = plates[i];
                if (plate?.Rect == null)
                    continue;
                if (!shown[i])
                {
                    if (plate.Rect.gameObject.activeSelf)
                        plate.Rect.gameObject.SetActive(false);
                    continue;
                }
                if (!plate.Rect.gameObject.activeSelf)
                    plate.Rect.gameObject.SetActive(true);
                Style(plate, styles[i], acting != null && i < acting.Length && acting[i], now + i * 0.21f);
                Rect box = placed[i];
                plate.Rect.anchoredPosition = box.center;
                // The plate is laid out in canvas units and drawn in design
                // units, scale times as big.
                Vector2 design = box.size / scale;
                plate.Rect.sizeDelta = design;
                plate.Rect.localScale = new Vector3(scale, scale, 1f);
                bool warning = styles[i] == S00IntentMarkerStyle.Warning;
                float glyph = warning ? warningWidth : 0f;
                Vector3 textScale = new Vector3(1f / textRasterScale, 1f / textRasterScale, 1f);
                plate.Glyph.rectTransform.localScale = textScale;
                plate.Label.rectTransform.localScale = textScale;
                plate.Glyph.rectTransform.sizeDelta = new Vector2(warningWidth, height) * textRasterScale;
                plate.Glyph.gameObject.SetActive(warning);
                plate.Glyph.rectTransform.anchoredPosition = new Vector2(-design.x * 0.5f + PadX + glyph * 0.5f - 1f, 0f);
                plate.Label.rectTransform.sizeDelta = new Vector2(design.x - 2f * PadX - glyph + 2f, height) * textRasterScale;
                plate.Label.rectTransform.anchoredPosition = new Vector2(glyph * 0.5f, 0f);
            }
        }

        /// <summary>
        /// Places each shown plate centred over its spearman's head, above
        /// every figure its width spans, then steps it up past any plate
        /// already placed that it would touch. Whole canvas units, so the
        /// text stays sharp at the 960x540 reference.
        /// </summary>
        public static void LayOut(Rect[] figureRects, int figureTotal, Vector2[] headTops, Vector2[] plateSizes,
            bool[] visible, Rect[] result)
        {
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = default;
                if (!visible[i])
                    continue;
                float width = Mathf.Ceil(plateSizes[i].x);
                float height = Mathf.Ceil(plateSizes[i].y);
                float xMin = Mathf.Round(headTops[i].x - width * 0.5f);
                float bottom = headTops[i].y + HeadClearance;
                for (int f = 0; f < figureTotal; f++)
                {
                    Rect figure = figureRects[f];
                    if (figure.xMax > xMin && figure.xMin < xMin + width)
                        bottom = Mathf.Max(bottom, figure.yMax + HeadClearance);
                }
                bottom = Mathf.Ceil(bottom);
                bool moved = true;
                for (int guard = 0; moved && guard < 8; guard++)
                {
                    moved = false;
                    for (int j = 0; j < i; j++)
                    {
                        if (!visible[j])
                            continue;
                        Rect other = result[j];
                        bool overlapX = other.xMax + PlateGap > xMin && other.xMin - PlateGap < xMin + width;
                        bool overlapY = other.yMax + PlateGap > bottom && other.yMin - PlateGap < bottom + height;
                        if (overlapX && overlapY)
                        {
                            bottom = Mathf.Ceil(other.yMax + PlateGap);
                            moved = true;
                        }
                    }
                }
                result[i] = new Rect(xMin, bottom, width, height);
            }
        }

        /// <summary>A figure's box on the HUD canvas: 16 px wide, centre to top mirrored down.</summary>
        public static Rect FigureRect(Camera camera, Vector2 canvasSize, in S00TutorialFigureAnchor anchor)
        {
            float halfHeightWorld = Mathf.Max(0f, anchor.Top.y - anchor.Center.y);
            Vector2 min = ToCanvas(camera, canvasSize,
                new Vector3(anchor.Center.x - FigureHalfWidthWorld, anchor.Center.y - halfHeightWorld, anchor.Center.z));
            Vector2 max = ToCanvas(camera, canvasSize,
                new Vector3(anchor.Center.x + FigureHalfWidthWorld, anchor.Top.y, anchor.Center.z));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>
        /// A world point on the centre-origin HUD canvas of the given logical
        /// size. The camera may draw to a smaller rect of its target (a Pixel
        /// Perfect windowbox), so the viewport point is placed in that rect.
        /// </summary>
        public static Vector2 ToCanvas(Camera camera, Vector2 canvasSize, Vector3 world)
        {
            Vector3 viewport = camera.WorldToViewportPoint(world);
            Rect frame = camera.rect;
            float x = frame.x + viewport.x * frame.width;
            float y = frame.y + viewport.y * frame.height;
            return new Vector2((x - 0.5f) * canvasSize.x, (y - 0.5f) * canvasSize.y);
        }

        private static void Style(Plate plate, S00IntentMarkerStyle style, bool acting, float now)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * PulseHz * Mathf.PI * 2f);
            switch (style)
            {
                case S00IntentMarkerStyle.Warning:
                    plate.Background.color = Color.Lerp(WarningLow, WarningHigh, pulse);
                    plate.Label.color = WarningText;
                    plate.Glyph.color = WarningText;
                    plate.Border.effectColor = WarningHigh;
                    break;
                case S00IntentMarkerStyle.Threat:
                    plate.Background.color = PlateColor;
                    plate.Label.color = ThreatColor;
                    plate.Border.effectColor = ThreatColor;
                    break;
                default:
                    plate.Background.color = PlateColor;
                    plate.Label.color = QuietText;
                    plate.Border.effectColor = QuietBorder;
                    break;
            }
            // The spearman acting right now gets a bright, thicker frame.
            if (acting)
                plate.Border.effectColor = ActingBorder;
            plate.Border.effectDistance = acting ? new Vector2(2f, -2f) : new Vector2(1f, -1f);
        }

        private static Plate CreatePlate(Transform parent, int index)
        {
            var go = new GameObject(PlateNamePrefix + index,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(40f, PlateHeight);
            var background = go.GetComponent<Image>();
            background.color = PlateColor;
            background.raycastTarget = false;
            var border = go.GetComponent<Outline>();
            border.effectColor = QuietBorder;
            border.effectDistance = new Vector2(1f, -1f);
            Font font = RpgUiLocalization.ResolveUiTextFont();
            Text label = RpgUiLabels.AddLabel(rect, string.Empty, FontSize, QuietText,
                Vector2.zero, new Vector2(40f, PlateHeight));
            label.gameObject.name = PlateNamePrefix + index + " label";
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.font = RpgUiLocalization.PresentationFont(font != null ? font : label.font);
            Text glyph = RpgUiLabels.AddLabel(rect, "!", FontSize, WarningText,
                Vector2.zero, new Vector2(WarningGlyphWidth, PlateHeight));
            glyph.gameObject.name = PlateNamePrefix + index + " warning";
            glyph.fontStyle = FontStyle.Bold;
            glyph.font = label.font;
            glyph.gameObject.SetActive(false);
            go.SetActive(false);
            return new Plate { Rect = rect, Background = background, Border = border, Label = label, Glyph = glyph };
        }
    }
}
