using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The shared label's <see cref="Text"/>: draws Chinese copy with the
    /// pager's line-break rules (no closing punctuation at a line start, no
    /// opening punctuation at a line end) at the scale it is drawn. The
    /// label's <see cref="Text.text"/> is never changed, so scenes, logs and
    /// tests read the copy as written; only the drawn lines differ.
    /// When moving a character down would need a line the box does not have,
    /// the closing mark hangs at the end of the line above instead (as the
    /// pager does), and when neither fits the copy is drawn as UGUI wraps it.
    /// English and copy without Chinese punctuation are drawn unchanged.
    /// </summary>
    public class RpgCjkText : Text
    {
        private readonly UIVertex[] quad = new UIVertex[4];
        private TextGenerator probe;
        private string resolvedFor;
        private TextGenerationSettings resolvedSettingsKey;
        private string resolvedText;
        private TextGenerationSettings resolvedSettings;
        private bool hasResolved;
        private bool resolvedLarge;
        private bool followsTextSize;

        /// <summary>
        /// Follow the player's text size (pause menu): when it is large, draw
        /// this label a quarter larger if the copy still fits its box (a
        /// best-fit label may grow up to a quarter), else at its own size.
        /// Opt in per panel, for bodies whose box has room to grow.
        /// </summary>
        public bool FollowsTextSize
        {
            get => followsTextSize;
            set
            {
                if (followsTextSize == value)
                    return;
                followsTextSize = value;
                hasResolved = false;
                SetAllDirty();
            }
        }

        /// <summary>Opt <paramref name="label"/> in to the player's text size, if it is a shared label.</summary>
        public static void FollowTextSize(Text label)
        {
            if (label is RpgCjkText cjk)
                cjk.FollowsTextSize = true;
        }

        /// <summary>The font size the label is drawn at (before best fit).</summary>
        public int DrawnFontSize
        {
            get
            {
                Resolve(GetGenerationSettings(rectTransform.rect.size), out TextGenerationSettings drawn);
                return drawn.resizeTextForBestFit ? drawn.resizeTextMaxSize : drawn.fontSize;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            RpgTextSize.Changed += OnTextSizeChanged;
        }

        protected override void OnDisable()
        {
            RpgTextSize.Changed -= OnTextSizeChanged;
            base.OnDisable();
        }

        private void OnTextSizeChanged()
        {
            if (!followsTextSize || this == null)
                return;
            hasResolved = false;
            SetAllDirty();
        }

        /// <summary>The copy as it is drawn: <see cref="Text.text"/> with any line breaks the rules added.</summary>
        public string DrawnText => Resolve(GetGenerationSettings(rectTransform.rect.size), out _);

        /// <summary>
        /// What <paramref name="label"/> draws: an <see cref="RpgCjkText"/>'s
        /// <see cref="DrawnText"/>, any other Text's own text. Measure a
        /// label's drawn lines against this, not against its text.
        /// </summary>
        public static string DrawnTextOf(Text label) =>
            label is RpgCjkText cjk ? cjk.DrawnText : label != null ? label.text : null;

        protected override void OnPopulateMesh(VertexHelper toFill)
        {
            if (font == null)
                return;

            string drawn = Resolve(GetGenerationSettings(rectTransform.rect.size), out TextGenerationSettings settings);
            cachedTextGenerator.PopulateWithErrors(drawn, settings, gameObject);

            // As UGUI's Text does: scale to canvas units and keep the first
            // glyph on a whole pixel.
            IList<UIVertex> verts = cachedTextGenerator.verts;
            float unitsPerPixel = 1f / pixelsPerUnit;
            int vertCount = verts.Count;
            toFill.Clear();
            if (vertCount <= 0)
                return;
            Vector2 roundingOffset = new Vector2(verts[0].position.x, verts[0].position.y) * unitsPerPixel;
            roundingOffset = PixelAdjustPoint(roundingOffset) - roundingOffset;
            for (int i = 0; i < vertCount; ++i)
            {
                int corner = i & 3;
                quad[corner] = verts[i];
                quad[corner].position *= unitsPerPixel;
                quad[corner].position.x += roundingOffset.x;
                quad[corner].position.y += roundingOffset.y;
                if (corner == 3)
                    toFill.AddUIVertexQuad(quad);
            }
        }

        public override float preferredHeight
        {
            get
            {
                string drawn = Resolve(GetGenerationSettings(rectTransform.rect.size), out TextGenerationSettings drawnSettings);
                if (ReferenceEquals(drawn, text) && !resolvedLarge)
                    return base.preferredHeight;
                var settings = GetGenerationSettings(new Vector2(GetPixelAdjustedRect().size.x, 0f));
                settings.horizontalOverflow = drawnSettings.horizontalOverflow;
                settings.resizeTextForBestFit = drawnSettings.resizeTextForBestFit;
                settings.resizeTextMaxSize = drawnSettings.resizeTextMaxSize;
                settings.fontSize = drawnSettings.fontSize;
                return cachedTextGeneratorForLayout.GetPreferredHeight(drawn, settings) / pixelsPerUnit;
            }
        }

        // Same copy, box, scale and type: reuse the last answer.
        private string Resolve(TextGenerationSettings settings, out TextGenerationSettings drawnSettings)
        {
            string raw = text;
            bool large = followsTextSize && RpgTextSize.Large;
            if (hasResolved && resolvedFor == raw && SameLayout(resolvedSettingsKey, settings) &&
                resolvedLarge == large)
            {
                drawnSettings = resolvedSettings;
                return resolvedText;
            }
            resolvedSettingsKey = settings;
            resolvedLarge = false;
            if (large && TryLarge(raw, settings, ref probe, out TextGenerationSettings larger))
            {
                settings = larger;
                resolvedLarge = true;
            }
            resolvedText = ResolveDrawnText(raw, settings, ref probe, out resolvedSettings);
            resolvedFor = raw;
            hasResolved = true;
            drawnSettings = resolvedSettings;
            return resolvedText;
        }

        // The large text size: best fit may grow to a quarter larger; a fixed
        // size grows only if the copy, wrapped as it is drawn, still fits.
        private static bool TryLarge(string raw, TextGenerationSettings settings, ref TextGenerator generator,
            out TextGenerationSettings larger)
        {
            larger = settings;
            if (string.IsNullOrEmpty(raw) || settings.font == null)
                return false;
            if (settings.resizeTextForBestFit)
            {
                larger.resizeTextMaxSize = RpgTextSize.Scale(settings.resizeTextMaxSize);
                return larger.resizeTextMaxSize != settings.resizeTextMaxSize;
            }
            larger.fontSize = RpgTextSize.Scale(settings.fontSize);
            if (larger.fontSize == settings.fontSize)
                return false;
            if (settings.horizontalOverflow != HorizontalWrapMode.Wrap || settings.generationExtents.y <= 1f)
                return false;
            if (generator == null)
                generator = new TextGenerator();
            // generationExtents are in canvas units; Height() also answers in
            // units (the generator's pixels over the scale factor).
            float boxHeight = settings.generationExtents.y;
            TextGenerationSettings measure = larger;
            measure.verticalOverflow = VerticalWrapMode.Overflow;
            string wrapped = RpgDialoguePager.WrapChineseKinsoku(raw, generator, measure);
            return Height(wrapped, measure, generator) <= boxHeight + 0.5f;
        }

        private static bool SameLayout(TextGenerationSettings a, TextGenerationSettings b) =>
            a.font == b.font && a.fontSize == b.fontSize && a.fontStyle == b.fontStyle &&
            Mathf.Approximately(a.lineSpacing, b.lineSpacing) && a.richText == b.richText &&
            Mathf.Approximately(a.scaleFactor, b.scaleFactor) && a.textAnchor == b.textAnchor &&
            a.resizeTextForBestFit == b.resizeTextForBestFit && a.resizeTextMinSize == b.resizeTextMinSize &&
            a.resizeTextMaxSize == b.resizeTextMaxSize && a.horizontalOverflow == b.horizontalOverflow &&
            a.verticalOverflow == b.verticalOverflow && a.generationExtents == b.generationExtents &&
            a.updateBounds == b.updateBounds && a.alignByGeometry == b.alignByGeometry;

        /// <summary>
        /// The lines a label draws for <paramref name="raw"/> under
        /// <paramref name="settings"/>: kinsoku-wrapped when that keeps the
        /// copy at its size inside the box (or inside the height it already
        /// takes), else with closing marks hung (drawn without auto-wrap),
        /// else unchanged. Returns <paramref name="raw"/> itself when nothing
        /// changes.
        /// </summary>
        public static string ResolveDrawnText(string raw, TextGenerationSettings settings, ref TextGenerator generator,
            out TextGenerationSettings drawnSettings)
        {
            drawnSettings = settings;
            if (string.IsNullOrEmpty(raw) || raw.Length <= 1 || settings.font == null ||
                settings.horizontalOverflow != HorizontalWrapMode.Wrap || settings.generationExtents.x <= 1f ||
                (settings.richText && raw.IndexOf('<') >= 0))
                return raw;
            if (generator == null)
                generator = new TextGenerator();
            float scale = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;
            // generationExtents are in canvas units, like Height()'s answer.
            float boxHeight = settings.generationExtents.y;

            if (settings.resizeTextForBestFit)
            {
                generator.Populate(raw, settings);
                int rawSize = generator.fontSizeUsedForBestFit;
                string fitted = RpgDialoguePager.WrapChineseKinsoku(raw, generator, settings);
                if (ReferenceEquals(fitted, raw) || fitted == raw)
                    return raw;
                generator.Populate(fitted, settings);
                if (generator.fontSizeUsedForBestFit >= rawSize)
                    return fitted;
                // Carrying a character down would shrink the type: hang the
                // mark at the size the copy already has.
                TextGenerationSettings fixedSize = settings;
                fixedSize.resizeTextForBestFit = false;
                fixedSize.fontSize = Mathf.Max(1, Mathf.RoundToInt(rawSize / scale));
                return HangOrRaw(raw, fixedSize, generator, Mathf.Max(boxHeight,
                    Height(raw, fixedSize, generator)), ref drawnSettings);
            }

            TextGenerationSettings measure = settings;
            measure.verticalOverflow = VerticalWrapMode.Overflow;
            string wrapped = RpgDialoguePager.WrapChineseKinsoku(raw, generator, measure);
            if (ReferenceEquals(wrapped, raw) || wrapped == raw)
                return raw;
            float allowed = Mathf.Max(boxHeight, Height(raw, measure, generator)) + 0.5f;
            if (Height(wrapped, measure, generator) <= allowed)
                return wrapped;
            return HangOrRaw(raw, settings, generator, allowed - 0.5f, ref drawnSettings);
        }

        private static string HangOrRaw(string raw, TextGenerationSettings settings, TextGenerator generator,
            float allowedHeight, ref TextGenerationSettings drawnSettings)
        {
            TextGenerationSettings measure = settings;
            measure.verticalOverflow = VerticalWrapMode.Overflow;
            string hung = RpgDialoguePager.HangChineseClosingPunctuation(raw, generator, measure);
            if (hung == null)
                return raw;
            TextGenerationSettings unwrapped = settings;
            unwrapped.horizontalOverflow = HorizontalWrapMode.Overflow;
            TextGenerationSettings unwrappedMeasure = unwrapped;
            unwrappedMeasure.verticalOverflow = VerticalWrapMode.Overflow;
            if (Height(hung, unwrappedMeasure, generator) > allowedHeight + 0.5f)
                return raw;
            drawnSettings = unwrapped;
            return hung;
        }

        private static float Height(string value, TextGenerationSettings settings, TextGenerator generator)
        {
            float scale = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;
            return generator.GetPreferredHeight(value, settings) / scale;
        }
    }
}
