using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// The title screen's night: a banded dusk sky with stars and a moon, the
    /// far shore of Linchao with a few lit windows, the broken posts of the
    /// last floating bridge running out into the water, fog drifting along
    /// the horizon, and Han Qiao's boat riding the swell under its lantern.
    /// Pure UGUI presentation built from the shared pixel-art manifest plus a
    /// few generated point-filtered textures; it fills whatever shape the
    /// Expand-fitted canvas has and animates on unscaled time.
    /// </summary>
    public static class SoundwellTitleBackdrop
    {
        /// <summary>Fraction of the screen height where sky meets sea.</summary>
        public const float Horizon = 0.31f;
        /// <summary>Canvas units per texture pixel for generated art.</summary>
        public const float PixelScale = 3f;

        internal static readonly Color SilhouetteColor = new Color(0.035f, 0.045f, 0.07f, 1f);
        private static readonly Color WindowColor = new Color(0.98f, 0.74f, 0.38f, 1f);

        private static Texture2D skyTexture;
        private static Texture2D seaTexture;
        private static Texture2D shoreTexture;
        private static Texture2D bridgeTexture;
        private static Texture2D moonTexture;
        private static Texture2D glowTexture;
        private static Texture2D vignetteTexture;

        /// <summary>
        /// Builds the backdrop as the first children of <paramref name="canvas"/>
        /// and returns its root ("Soundwell entry backdrop").
        /// </summary>
        public static RectTransform Build(Transform canvas, RpgPixelArtManifest art)
        {
            var rootObject = new GameObject("Soundwell entry backdrop", typeof(RectTransform));
            rootObject.transform.SetParent(canvas, false);
            rootObject.transform.SetAsFirstSibling();
            var root = (RectTransform)rootObject.transform;
            Stretch(root, Vector2.zero, Vector2.one);
            // A nested canvas keeps the per-frame drift from rebuilding the
            // menu's text batches.
            rootObject.AddComponent<Canvas>();

            RawImage sky = Raw(root, "Soundwell entry sky", SkyTexture(), new Vector2(0f, Horizon), Vector2.one);
            RawImage sea = Raw(root, "Soundwell entry sea", SeaTexture(), Vector2.zero, new Vector2(1f, Horizon));

            // Stars: a fixed scatter (the same every run), a third of them twinkling.
            var stars = new Image[64];
            for (int i = 0; i < stars.Length; i++)
            {
                float u = Hash(i * 3 + 1), v = Hash(i * 7 + 2);
                float x = u;
                float y = Mathf.Lerp(Horizon + 0.20f, 0.98f, v * v * 0.35f + v * 0.65f);
                float size = Hash(i * 11 + 5) > 0.82f ? 3f : 2f;
                stars[i] = Dot(root, "Soundwell entry star " + i, new Vector2(x, y), size,
                    new Color(0.86f, 0.90f, 1f, 0.35f + 0.55f * Hash(i * 13 + 3)));
            }

            // Moon high on the right, with a faint halo.
            RawImage halo = Raw(root, "Soundwell entry moon halo", GlowTexture(), Vector2.zero, Vector2.zero);
            Anchor(halo.rectTransform, new Vector2(0.80f, 0.80f), new Vector2(200f, 200f));
            halo.color = new Color(0.62f, 0.70f, 0.86f, 0.16f);
            RawImage moon = Raw(root, "Soundwell entry moon", MoonTexture(), Vector2.zero, Vector2.zero);
            Anchor(moon.rectTransform, new Vector2(0.80f, 0.80f),
                new Vector2(MoonTexture().width, MoonTexture().height) * PixelScale);

            // The far shore: hills, Linchao's roofs and bell tower, the bridge
            // posts. Tiled horizontally so any width is covered.
            RawImage shore = Raw(root, "Soundwell entry far shore", ShoreTexture(), Vector2.zero, Vector2.zero);
            RectTransform shoreRect = shore.rectTransform;
            // Three tiles (3600 units) centred on the screen cover even 5:1,
            // at whole texture pixels whatever the canvas width.
            shoreRect.anchorMin = shoreRect.anchorMax = new Vector2(0.5f, Horizon);
            shoreRect.pivot = new Vector2(0.5f, 0f);
            shoreRect.sizeDelta = new Vector2(ShoreTexture().width * 3f, ShoreTexture().height) * PixelScale;
            shoreRect.anchoredPosition = new Vector2(0f, -2f);
            // Offset so the screen centre shows texture x=200: the hills on
            // the left, Linchao and its bell tower on the right.
            shore.uvRect = new Rect(-1f, 0f, 3f, 1f);

            // The last bridge: pontoon posts running out from the left shore
            // into the water, the walkway broken and the far end sunk.
            RawImage bridge = Raw(root, "Soundwell entry last bridge", BridgeTexture(), Vector2.zero, Vector2.zero);
            RectTransform bridgeRect = bridge.rectTransform;
            bridgeRect.anchorMin = bridgeRect.anchorMax = new Vector2(0f, Horizon);
            bridgeRect.pivot = new Vector2(0f, 1f);
            // Nearer than the shore, so drawn a size larger and lower.
            bridgeRect.sizeDelta = new Vector2(BridgeTexture().width, BridgeTexture().height) * (PixelScale + 1f);
            bridgeRect.anchoredPosition = new Vector2(0f, -6f);

            // Moonlight laid on the water under the moon.
            var glints = new Image[9];
            for (int i = 0; i < glints.Length; i++)
            {
                float y = Horizon - 0.025f - i * 0.028f;
                glints[i] = Dot(root, "Soundwell entry moon glint " + i, new Vector2(0.80f, y), 2f,
                    new Color(0.80f, 0.86f, 0.96f, 0.55f - i * 0.04f));
                glints[i].rectTransform.sizeDelta = new Vector2(22f + i * 7f, 2f);
            }

            // Swell lines drifting west.
            var swells = new RectTransform[18];
            for (int i = 0; i < swells.Length; i++)
            {
                float y = Mathf.Lerp(0.03f, Horizon - 0.03f, Hash(i * 5 + 9));
                Image swell = Dot(root, "Soundwell entry swell " + i, new Vector2(Hash(i * 17 + 4), y), 2f,
                    new Color(0.36f, 0.52f, 0.62f, 0.10f + 0.16f * (y / Horizon)));
                swell.rectTransform.sizeDelta = new Vector2(30f + 60f * Hash(i * 19 + 6), 2f);
                swells[i] = swell.rectTransform;
            }

            // Fog banks along the horizon.
            var fog = new Image[6];
            for (int i = 0; i < fog.Length; i++)
            {
                Sprite sprite = art == null ? null : (i % 2 == 0 ? art.FogBankLowA : art.FogBankLowB);
                if (sprite == null)
                    continue;
                fog[i] = PixelSprite(root, "Soundwell entry fog " + i, sprite,
                    new Vector2(i / (float)fog.Length + 0.08f, Horizon + 0.035f - 0.03f * (i % 2)), 5f);
                fog[i].color = new Color(0.60f, 0.68f, 0.76f, 0.13f + 0.05f * (i % 2));
            }

            // Han Qiao's boat with its lantern, low on the left.
            Image boat = null, lantern = null;
            RawImage lanternGlow = null;
            if (art != null && art.OfficialVoyageDeck != null)
            {
                Vector2 at = new Vector2(0.15f, 0.12f);
                lanternGlow = Raw(root, "Soundwell entry lantern glow", GlowTexture(), Vector2.zero, Vector2.zero);
                Anchor(lanternGlow.rectTransform, at, new Vector2(150f, 150f));
                lanternGlow.rectTransform.anchoredPosition = new Vector2(30f, 18f);
                lanternGlow.color = new Color(1f, 0.70f, 0.34f, 0.20f);
                boat = PixelSprite(root, "Soundwell entry boat", art.OfficialVoyageDeck, at, 3f);
                boat.color = new Color(0.62f, 0.62f, 0.70f, 1f);
                if (art.FogSignalLanternOn != null)
                {
                    lantern = PixelSprite(root, "Soundwell entry boat lantern", art.FogSignalLanternOn, at, 2f);
                    lantern.rectTransform.anchoredPosition = new Vector2(30f, 26f);
                }
            }

            RawImage vignette = Raw(root, "Soundwell entry vignette", VignetteTexture(), Vector2.zero, Vector2.one);
            vignette.color = new Color(0f, 0f, 0f, 1f);

            var motion = rootObject.AddComponent<SoundwellTitleBackdropMotion>();
            motion.Bind(stars, glints, swells, fog, boat, lantern, lanternGlow);
            return root;
        }

        // ---------------------------------------------------------- textures

        private static Texture2D SkyTexture()
        {
            if (skyTexture != null) return skyTexture;
            // Hard bands (point filtered): night at the top, dusk at the horizon.
            var top = new Color(0.020f, 0.028f, 0.060f, 1f);
            var mid = new Color(0.045f, 0.062f, 0.115f, 1f);
            var low = new Color(0.150f, 0.120f, 0.150f, 1f);
            var rim = new Color(0.300f, 0.200f, 0.170f, 1f);
            skyTexture = Vertical("Soundwell title sky", 24, y =>
            {
                float t = y / 23f; // 0 bottom (horizon) .. 1 top
                if (t < 0.08f) return Color.Lerp(rim, low, t / 0.08f);
                if (t < 0.45f) return Color.Lerp(low, mid, (t - 0.08f) / 0.37f);
                return Color.Lerp(mid, top, (t - 0.45f) / 0.55f);
            });
            return skyTexture;
        }

        private static Texture2D SeaTexture()
        {
            if (seaTexture != null) return seaTexture;
            var horizon = new Color(0.075f, 0.090f, 0.125f, 1f);
            var deep = new Color(0.012f, 0.026f, 0.045f, 1f);
            seaTexture = Vertical("Soundwell title sea", 12, y => Color.Lerp(deep, horizon, y / 11f));
            return seaTexture;
        }

        private static Texture2D ShoreTexture()
        {
            if (shoreTexture != null) return shoreTexture;
            const int w = 400, h = 46;
            var tex = NewTexture("Soundwell title far shore", w, h, TextureWrapMode.Repeat);
            var pixels = new Color32[w * h];
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 ink = SilhouetteColor;
            Color32 lit = WindowColor;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;
            var height = new int[w];
            for (int x = 0; x < w; x++)
            {
                // Low rolling hills, stepped like pixel art.
                float hills = 7f + 4f * Mathf.Sin(x * 0.021f) + 3f * Mathf.Sin(x * 0.057f + 1.3f) +
                              1.5f * Mathf.Sin(x * 0.13f + 0.4f);
                height[x] = Mathf.RoundToInt(hills);
            }
            // Linchao's roofline on the right half: houses with upturned eaves.
            for (int house = 0; house < 11; house++)
            {
                int left = 200 + house * 15 + (house % 3) * 2;
                int width = 10 + (house % 2) * 3;
                int top = 13 + (house * 7 % 5);
                for (int x = left; x < left + width && x < w; x++)
                    height[x] = Mathf.Max(height[x], top);
                // Eaves: one pixel wider, one pixel higher at each end.
                if (left - 1 >= 0) height[left - 1] = Mathf.Max(height[left - 1], top - 1);
                if (left + width < w) height[left + width] = Mathf.Max(height[left + width], top - 1);
            }
            // The bell tower: a tall narrow pagoda.
            for (int x = 300; x < 308; x++) height[x] = Mathf.Max(height[x], 30);
            for (int x = 298; x < 310; x++) height[x] = Mathf.Max(height[x], 24);
            for (int x = 302; x < 306; x++) height[x] = Mathf.Max(height[x], 35);
            for (int x = 0; x < w; x++)
                for (int y = 0; y < Mathf.Min(h, height[x]); y++)
                    pixels[y * w + x] = ink;
            // Eave tips on the tower.
            Set(pixels, w, h, 297, 24, ink); Set(pixels, w, h, 310, 24, ink);
            Set(pixels, w, h, 299, 30, ink); Set(pixels, w, h, 308, 30, ink);
            // Lit windows in the town and one in the bell tower.
            for (int i = 0; i < 9; i++)
            {
                int x = 203 + i * 17 + (i % 2) * 4;
                int y = 6 + (i % 3) * 2;
                if (x < w && height[x] > y + 1)
                    Set(pixels, w, h, x, y, lit);
            }
            Set(pixels, w, h, 303, 31, lit); Set(pixels, w, h, 304, 31, lit);
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            shoreTexture = tex;
            return shoreTexture;
        }

        private static Texture2D BridgeTexture()
        {
            if (bridgeTexture != null) return bridgeTexture;
            const int w = 150, h = 16;
            var tex = NewTexture("Soundwell title last bridge", w, h, TextureWrapMode.Clamp);
            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);
            Color32 wood = new Color(0.016f, 0.020f, 0.034f, 1f);
            Color32 rim = new Color(0.36f, 0.40f, 0.48f, 1f);
            Color32 ripple = new Color(0.30f, 0.38f, 0.46f, 0.55f);
            // y = 0 is the bottom row; the walkway sits near the top.
            for (int post = 0; post < 14; post++)
            {
                int x = 2 + post * 10;
                bool standing = post < 8;
                int top = standing ? 12 : 12 - (post - 7) * 2;
                if (top < 3) top = 3;
                for (int y = 2; y <= top; y++)
                {
                    Set(pixels, w, h, x, y, wood);
                    Set(pixels, w, h, x + 1, y, wood);
                }
                Set(pixels, w, h, x, top, rim);
                // A short ripple where each post meets the water.
                Set(pixels, w, h, x - 1, 1, ripple);
                Set(pixels, w, h, x + 2, 1, ripple);
                Set(pixels, w, h, x - 2, 1, ripple);
                if (standing && post < 7)
                    for (int dx = 0; dx < 10; dx++)
                    {
                        Set(pixels, w, h, x + dx, top - 1, wood);
                        Set(pixels, w, h, x + dx, top - 2, wood);
                        if (dx % 3 != 2)
                            Set(pixels, w, h, x + dx, top, rim);
                    }
            }
            // The broken end of the walkway hangs into the water.
            for (int i = 0; i < 6; i++)
            {
                Set(pixels, w, h, 72 + i, 10 - i, wood);
                Set(pixels, w, h, 72 + i, 9 - i, wood);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            bridgeTexture = tex;
            return bridgeTexture;
        }

        private static Texture2D MoonTexture()
        {
            if (moonTexture != null) return moonTexture;
            const int n = 22;
            var tex = NewTexture("Soundwell title moon", n, n, TextureWrapMode.Clamp);
            var face = new Color(0.90f, 0.91f, 0.84f, 1f);
            var shade = new Color(0.74f, 0.76f, 0.72f, 1f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - 10.5f) * (x - 10.5f) + (y - 10.5f) * (y - 10.5f));
                    Color c = Color.clear;
                    if (d <= 10.2f)
                    {
                        c = face;
                        // Two soft maria and a shaded lower-left limb.
                        if ((x - 7) * (x - 7) + (y - 13) * (y - 13) < 9 ||
                            (x - 13) * (x - 13) + (y - 7) * (y - 7) < 5 ||
                            d > 8.6f && x + y < 18)
                            c = shade;
                    }
                    tex.SetPixel(x, y, c);
                }
            tex.Apply(false, true);
            moonTexture = tex;
            return moonTexture;
        }

        private static Texture2D GlowTexture()
        {
            if (glowTexture != null) return glowTexture;
            const int n = 32;
            var tex = NewTexture("Soundwell title glow", n, n, TextureWrapMode.Clamp);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 15.5f;
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply(false, true);
            glowTexture = tex;
            return glowTexture;
        }

        private static Texture2D VignetteTexture()
        {
            if (vignetteTexture != null) return vignetteTexture;
            const int w = 64, h = 36;
            var tex = NewTexture("Soundwell title vignette", w, h, TextureWrapMode.Clamp);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - (w - 1) * 0.5f) / (w * 0.5f);
                    float dy = (y - (h - 1) * 0.5f) / (h * 0.5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((d - 0.62f) / 0.6f);
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0.62f * a));
                }
            tex.Apply(false, true);
            vignetteTexture = tex;
            return vignetteTexture;
        }

        private static Texture2D Vertical(string name, int h, System.Func<int, Color> color)
        {
            var tex = NewTexture(name, 1, h, TextureWrapMode.Clamp);
            for (int y = 0; y < h; y++)
                tex.SetPixel(0, y, color(y));
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D NewTexture(string name, int w, int h, TextureWrapMode wrap)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = wrap,
                hideFlags = HideFlags.DontSave,
            };
        }

        private static void Set(Color32[] pixels, int w, int h, int x, int y, Color32 c)
        {
            if (x >= 0 && x < w && y >= 0 && y < h)
                pixels[y * w + x] = c;
        }

        // ------------------------------------------------------------ nodes

        private static RawImage Raw(RectTransform parent, string name, Texture texture, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            Stretch(image.rectTransform, min, max);
            return image;
        }

        private static Image Dot(RectTransform parent, string name, Vector2 anchor, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            Anchor(image.rectTransform, anchor, new Vector2(size, size));
            return image;
        }

        private static Image PixelSprite(RectTransform parent, string name, Sprite sprite, Vector2 anchor, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.preserveAspect = true;
            Anchor(image.rectTransform, anchor, sprite.rect.size * scale);
            return image;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }

        // Deterministic 0..1 scatter so the sky is the same every run.
        internal static float Hash(int i)
        {
            uint x = (uint)(i * 747796405 + 2891336453);
            x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
