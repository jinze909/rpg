using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The title screen's night: a banded dusk sky with hue-shifted stars,
    /// pixel sparkles and a luminous moon, the far shore of Linchao with warm
    /// hearth and bell-tower beacon light spilling onto the sea, the broken
    /// posts of the last floating bridge running out into the water, fog
    /// drifting along the horizon, drifting harbor embers, and Han Qiao's boat
    /// riding the swell under its lantern with warm water reflections.
    /// Pure UGUI presentation built from the shared pixel-art manifest plus a
    /// few generated point-filtered textures; it fills whatever shape the
    /// Expand-fitted canvas has and animates on unscaled time.
    /// </summary>
    public static class RpgTitleBackdrop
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
        private static Texture2D sparkleTexture;
        private static Texture2D vignetteTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            skyTexture = null;
            seaTexture = null;
            shoreTexture = null;
            bridgeTexture = null;
            moonTexture = null;
            glowTexture = null;
            sparkleTexture = null;
            vignetteTexture = null;
        }

        /// <summary>
        /// Builds the backdrop as the first children of <paramref name="canvas"/>
        /// and returns its root ("EchoWell entry backdrop").
        /// </summary>
        public static RectTransform Build(Transform canvas, RpgPixelArtManifest art)
        {
            var rootObject = new GameObject("EchoWell entry backdrop", typeof(RectTransform));
            rootObject.transform.SetParent(canvas, false);
            rootObject.transform.SetAsFirstSibling();
            var root = (RectTransform)rootObject.transform;
            Stretch(root, Vector2.zero, Vector2.one);
            // A nested canvas keeps the per-frame drift from rebuilding the
            // menu's text batches.
            Canvas artCanvas = rootObject.AddComponent<Canvas>();
            // Put the opaque sky/sea beneath the atmospheric particles, while
            // letting the parent canvas keep the title text and buttons above both.
            artCanvas.overrideSorting = true;
            artCanvas.sortingOrder = -10;

            RawImage sky = Raw(root, "EchoWell entry sky", SkyTexture(), new Vector2(0f, Horizon), Vector2.one);
            RawImage sea = Raw(root, "EchoWell entry sea", SeaTexture(), Vector2.zero, new Vector2(1f, Horizon));

            // Stars: a fixed scatter with varied color temperatures (warm gold,
            // crisp blue, silver-white), a third of them twinkling, plus pixel
            // cross sparkles on the brightest hero stars.
            var stars = new Image[64];
            var starSparkles = new RawImage[6];
            int sparkleCount = 0;
            for (int i = 0; i < stars.Length; i++)
            {
                float u = Hash(i * 3 + 1), v = Hash(i * 7 + 2);
                float x = u;
                float y = Mathf.Lerp(Horizon + 0.20f, 0.98f, v * v * 0.35f + v * 0.65f);
                float size = Hash(i * 11 + 5) > 0.82f ? 3f : 2f;
                float alpha = 0.35f + 0.55f * Hash(i * 13 + 3);
                Color tint = StarColor(i, alpha);
                stars[i] = Dot(root, "EchoWell entry star " + i, new Vector2(x, y), size, tint);

                if (size >= 3f && sparkleCount < starSparkles.Length)
                {
                    RawImage sparkle = Raw(root, "EchoWell entry star sparkle " + sparkleCount,
                        SparkleTexture(), Vector2.zero, Vector2.zero);
                    Anchor(sparkle.rectTransform, new Vector2(x, y), new Vector2(10f, 10f));
                    sparkle.color = new Color(tint.r, tint.g, tint.b, 0.42f);
                    starSparkles[sparkleCount] = sparkle;
                    sparkleCount++;
                }
            }

            // Moon high on the right, with a cool outer atmospheric halo and a
            // warmer silver inner corona.
            RawImage halo = Raw(root, "EchoWell entry moon halo", GlowTexture(), Vector2.zero, Vector2.zero);
            Anchor(halo.rectTransform, new Vector2(0.80f, 0.80f), new Vector2(220f, 220f));
            halo.color = new Color(0.56f, 0.68f, 0.88f, 0.19f);
            RawImage corona = Raw(root, "EchoWell entry moon corona", GlowTexture(), Vector2.zero, Vector2.zero);
            Anchor(corona.rectTransform, new Vector2(0.80f, 0.80f), new Vector2(96f, 96f));
            corona.color = new Color(0.92f, 0.94f, 0.90f, 0.24f);
            RawImage moon = Raw(root, "EchoWell entry moon", MoonTexture(), Vector2.zero, Vector2.zero);
            Anchor(moon.rectTransform, new Vector2(0.80f, 0.80f),
                new Vector2(MoonTexture().width, MoonTexture().height) * PixelScale);

            // Warm atmospheric light spill behind Linchao's roofs and bell tower
            // before drawing the crisp shore silhouette in front.
            RawImage townHearthGlow = Raw(root, "EchoWell entry town hearth glow",
                GlowTexture(), Vector2.zero, Vector2.zero);
            Anchor(townHearthGlow.rectTransform, new Vector2(0.5f, Horizon), new Vector2(260f, 52f));
            townHearthGlow.rectTransform.anchoredPosition = new Vector2(210f, 18f);
            townHearthGlow.color = new Color(0.98f, 0.62f, 0.28f, 0.14f);

            // The far shore: hills, Linchao's roofs and bell tower, the bridge
            // posts. Tiled horizontally so any width is covered.
            RawImage shore = Raw(root, "EchoWell entry far shore", ShoreTexture(), Vector2.zero, Vector2.zero);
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

            // Bell-tower beacon glow aligned to the lit tower window (x=303.5, y=31).
            RawImage towerBeaconGlow = Raw(root, "EchoWell entry tower beacon glow",
                GlowTexture(), Vector2.zero, Vector2.zero);
            Anchor(towerBeaconGlow.rectTransform, new Vector2(0.5f, Horizon), new Vector2(84f, 84f));
            towerBeaconGlow.rectTransform.anchoredPosition = new Vector2(310f, 91f);
            towerBeaconGlow.color = new Color(1f, 0.72f, 0.34f, 0.26f);

            // Warm harbor window and bell-tower reflections shimmering on the sea.
            var townReflections = new Image[5];
            float[] townReflectX = { 165f, 224f, 268f, 310f, 310f };
            float[] townReflectY = { -12f, -18f, -14f, -10f, -26f };
            float[] townReflectW = { 16f, 20f, 14f, 24f, 14f };
            for (int i = 0; i < townReflections.Length; i++)
            {
                Color c = i >= 3
                    ? new Color(1f, 0.72f, 0.36f, 0.34f - (i - 3) * 0.10f)
                    : new Color(0.96f, 0.64f, 0.30f, 0.26f);
                townReflections[i] = Dot(root, "EchoWell entry town reflection " + i,
                    new Vector2(0.5f, Horizon), 2f, c);
                townReflections[i].rectTransform.anchoredPosition = new Vector2(townReflectX[i], townReflectY[i]);
                townReflections[i].rectTransform.sizeDelta = new Vector2(townReflectW[i], 2f);
            }

            // The last bridge: pontoon posts running out from the left shore
            // into the water, the walkway broken and the far end sunk.
            RawImage bridge = Raw(root, "EchoWell entry last bridge", BridgeTexture(), Vector2.zero, Vector2.zero);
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
                glints[i] = Dot(root, "EchoWell entry moon glint " + i, new Vector2(0.80f, y), 2f,
                    new Color(0.80f, 0.86f, 0.96f, 0.55f - i * 0.04f));
                glints[i].rectTransform.sizeDelta = new Vector2(22f + i * 7f, 2f);
            }

            // Swell lines drifting west.
            var swells = new RectTransform[18];
            for (int i = 0; i < swells.Length; i++)
            {
                float y = Mathf.Lerp(0.03f, Horizon - 0.03f, Hash(i * 5 + 9));
                Image swell = Dot(root, "EchoWell entry swell " + i, new Vector2(Hash(i * 17 + 4), y), 2f,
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
                fog[i] = PixelSprite(root, "EchoWell entry fog " + i, sprite,
                    new Vector2(i / (float)fog.Length + 0.08f, Horizon + 0.035f - 0.03f * (i % 2)), 5f);
                fog[i].color = new Color(0.60f, 0.68f, 0.76f, 0.13f + 0.05f * (i % 2));
            }

            // Han Qiao's boat with its lantern, inner core halo, and warm
            // reflection column dancing on the dark water beneath the hull.
            Image boat = null, lantern = null;
            RawImage lanternGlow = null, lanternCore = null;
            Image[] lanternReflections = null;
            if (art != null && art.OfficialVoyageDeck != null)
            {
                Vector2 at = new Vector2(0.15f, 0.12f);
                lanternReflections = new Image[5];
                for (int i = 0; i < lanternReflections.Length; i++)
                {
                    float t = i / (float)(lanternReflections.Length - 1);
                    Color refColor = Color.Lerp(
                        new Color(1f, 0.78f, 0.40f, 0.54f),
                        new Color(0.88f, 0.44f, 0.18f, 0.18f),
                        t);
                    Image bar = Dot(root, "EchoWell entry lantern reflection " + i, at, 2f, refColor);
                    bar.rectTransform.anchoredPosition = new Vector2(30f, -22f - i * 7f);
                    bar.rectTransform.sizeDelta = new Vector2(26f - i * 4f, 2f);
                    lanternReflections[i] = bar;
                }

                lanternGlow = Raw(root, "EchoWell entry lantern glow", GlowTexture(), Vector2.zero, Vector2.zero);
                Anchor(lanternGlow.rectTransform, at, new Vector2(150f, 150f));
                lanternGlow.rectTransform.anchoredPosition = new Vector2(30f, 18f);
                lanternGlow.color = new Color(1f, 0.70f, 0.34f, 0.22f);

                boat = PixelSprite(root, "EchoWell entry boat", art.OfficialVoyageDeck, at, 3f);
                boat.color = new Color(0.66f, 0.64f, 0.70f, 1f);
                if (art.FogSignalLanternOn != null)
                {
                    lantern = PixelSprite(root, "EchoWell entry boat lantern", art.FogSignalLanternOn, at, 2f);
                    lantern.rectTransform.anchoredPosition = new Vector2(30f, 26f);
                }

                lanternCore = Raw(root, "EchoWell entry lantern core", GlowTexture(), Vector2.zero, Vector2.zero);
                Anchor(lanternCore.rectTransform, at, new Vector2(56f, 56f));
                lanternCore.rectTransform.anchoredPosition = new Vector2(30f, 26f);
                lanternCore.color = new Color(1f, 0.86f, 0.56f, 0.36f);
            }

            // Warm harbor embers / fireflies drifting gently across the night air.
            var embers = new Image[12];
            for (int i = 0; i < embers.Length; i++)
            {
                float x = Mathf.Lerp(0.06f, 0.94f, Hash(i * 29 + 13));
                float y = Mathf.Lerp(0.08f, Horizon + 0.16f, Hash(i * 31 + 17));
                Color emberColor = i % 3 == 0
                    ? new Color(1f, 0.84f, 0.48f, 0.65f)
                    : new Color(0.98f, 0.66f, 0.32f, 0.52f);
                embers[i] = Dot(root, "EchoWell entry ember " + i, new Vector2(x, y), 2f, emberColor);
            }

            RawImage vignette = Raw(root, "EchoWell entry vignette", VignetteTexture(), Vector2.zero, Vector2.one);
            vignette.color = new Color(0f, 0f, 0f, 1f);

            var motion = rootObject.AddComponent<RpgTitleBackdropMotion>();
            motion.Bind(
                stars,
                starSparkles,
                halo,
                towerBeaconGlow,
                townHearthGlow,
                townReflections,
                glints,
                swells,
                fog,
                embers,
                boat,
                lantern,
                lanternGlow,
                lanternCore,
                lanternReflections);
            return root;
        }

        private static Color StarColor(int index, float alpha)
        {
            float huePick = Hash(index * 17 + 11);
            if (huePick < 0.22f)
                return new Color(1f, 0.91f, 0.72f, alpha);
            if (huePick < 0.52f)
                return new Color(0.76f, 0.88f, 1f, alpha);
            return new Color(0.90f, 0.93f, 0.98f, alpha);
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
            skyTexture = Vertical("EchoWell title sky", 24, y =>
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
            seaTexture = Vertical("EchoWell title sea", 12, y => Color.Lerp(deep, horizon, y / 11f));
            return seaTexture;
        }

        private static Texture2D ShoreTexture()
        {
            if (shoreTexture != null) return shoreTexture;
            const int w = 400, h = 46;
            var tex = NewTexture("EchoWell title far shore", w, h, TextureWrapMode.Repeat);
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
            var tex = NewTexture("EchoWell title last bridge", w, h, TextureWrapMode.Clamp);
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
            var tex = NewTexture("EchoWell title moon", n, n, TextureWrapMode.Clamp);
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
            var tex = NewTexture("EchoWell title glow", n, n, TextureWrapMode.Clamp);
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

        private static Texture2D SparkleTexture()
        {
            if (sparkleTexture != null) return sparkleTexture;
            const int n = 5;
            var tex = NewTexture("EchoWell title star sparkle", n, n, TextureWrapMode.Clamp);
            var clear = new Color(1f, 1f, 1f, 0f);
            var tip = new Color(1f, 1f, 1f, 0.45f);
            var arm = new Color(1f, 1f, 1f, 0.80f);
            var core = new Color(1f, 1f, 1f, 1f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    tex.SetPixel(x, y, clear);
            tex.SetPixel(2, 2, core);
            tex.SetPixel(1, 2, arm); tex.SetPixel(3, 2, arm);
            tex.SetPixel(2, 1, arm); tex.SetPixel(2, 3, arm);
            tex.SetPixel(0, 2, tip); tex.SetPixel(4, 2, tip);
            tex.SetPixel(2, 0, tip); tex.SetPixel(2, 4, tip);
            tex.Apply(false, true);
            sparkleTexture = tex;
            return sparkleTexture;
        }

        private static Texture2D VignetteTexture()
        {
            if (vignetteTexture != null) return vignetteTexture;
            const int w = 64, h = 36;
            var tex = NewTexture("EchoWell title vignette", w, h, TextureWrapMode.Clamp);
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
