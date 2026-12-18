using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Shared M4 pixel-art combat VFX textures and game-feel curves:
    /// point-filtered crescent slash arcs, impact shockwave rings, bevelled
    /// guard ward frames, diamond sparks, volume-conserving squash-and-stretch,
    /// and crisp arcade hit-flash timing. Pure presentation, zero gameplay authority.
    /// </summary>
    public static class CombatImpactVfxKit
    {
        private static Sprite slashArcSprite;
        private static Sprite impactRingSprite;
        private static Sprite guardWardSprite;
        private static Sprite sparkSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            slashArcSprite = null;
            impactRingSprite = null;
            guardWardSprite = null;
            sparkSprite = null;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool IsFinite(Vector2 v) => IsFinite(v.x) && IsFinite(v.y);

        /// <summary>
        /// Evaluates volume-conserving squash-and-stretch (scale.x * scale.y ~ 1)
        /// along an impact axis, settling to exact (1, 1) at normalizedTime >= 1.
        /// </summary>
        public static Vector2 EvaluateSquashStretch(
            float normalizedTime, Vector2 impactDirection, float intensity = 0.16f)
        {
            if (!IsFinite(normalizedTime) || !IsFinite(impactDirection) || !IsFinite(intensity))
                return Vector2.one;

            float t = Mathf.Clamp01(normalizedTime);
            float strength = Mathf.Clamp(intensity, 0f, 0.35f);
            if (t >= 1f || strength < 0.0001f || impactDirection.sqrMagnitude < 0.0001f)
                return Vector2.one;

            float squash;
            if (t < 0.22f)
            {
                // Sharp compression on contact peaking around t = 0.12.
                float p = Mathf.Sin((t / 0.22f) * Mathf.PI * 0.5f);
                squash = -strength * p;
            }
            else
            {
                // Elastic underdamped rebound back to rest.
                float u = (t - 0.22f) / 0.78f;
                float envelope = (1f - u) * (1f - u);
                squash = -strength * envelope * Mathf.Cos(u * Mathf.PI * 2.5f);
            }

            float horizontalDominance = Mathf.Abs(impactDirection.x) >= Mathf.Abs(impactDirection.y) ? 1f : -1f;
            float along = Mathf.Clamp(1f + squash * horizontalDominance, 0.65f, 1.45f);
            float perp = 1f / along;
            return new Vector2(along, perp);
        }

        /// <summary>
        /// Returns 1.0 during the crisp initial white-flash impact frames,
        /// decaying smoothly to 0 by mid-recovery.
        /// </summary>
        public static float EvaluateHitFlashWeight(float normalizedTime)
        {
            if (!IsFinite(normalizedTime))
                return 0f;
            float t = Mathf.Clamp01(normalizedTime);
            if (t <= 0.18f)
                return 1f;
            if (t >= 0.55f)
                return 0f;
            float u = (t - 0.18f) / 0.37f;
            return (1f - u) * (1f - u);
        }

        /// <summary>
        /// Deterministic pixel-snapped burst trajectory for directional impact sparks.
        /// </summary>
        public static Vector2 EvaluateSparkOffset(
            int sparkIndex, int sparkCount, float baseAngleDeg, float normalizedTime, float radius)
        {
            if (sparkCount <= 0 || !IsFinite(baseAngleDeg) || !IsFinite(normalizedTime) || !IsFinite(radius))
                return Vector2.zero;

            float t = Mathf.Clamp01(normalizedTime);
            float easeOut = 1f - (1f - t) * (1f - t) * (1f - t);
            float spread = sparkCount > 1
                ? ((sparkIndex / (float)(sparkCount - 1)) - 0.5f) * 140f
                : 0f;
            float jitter = ((sparkIndex * 37) % 11 - 5) * 2.4f;
            float angleRad = (baseAngleDeg + spread + jitter) * Mathf.Deg2Rad;
            float speedScale = 0.68f + 0.44f * ((sparkIndex * 19 + 7) % 10 / 9f);
            float dist = radius * speedScale * easeOut;
            float gravityDrop = 14f * t * t;
            return new Vector2(
                Mathf.Round(Mathf.Cos(angleRad) * dist),
                Mathf.Round(Mathf.Sin(angleRad) * dist - gravityDrop));
        }

        /// <summary>
        /// 48x24 point-filtered crescent slash arc with tapered tips and hot core.
        /// </summary>
        public static Sprite SlashArcSprite()
        {
            if (slashArcSprite != null && slashArcSprite.texture != null)
                return slashArcSprite;

            const int w = 48, h = 24;
            var tex = NewPointTexture("CombatVfx_SlashArc", w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f; // -1..1
                    float ny = (y / (float)(h - 1)) * 2f - 1f; // -1..1
                    // Parabolic arc curving upward with tapered sharp tips.
                    float arcCenter = 0.42f * (1f - nx * nx) - 0.14f;
                    float halfThickness = 0.34f * Mathf.Pow(Mathf.Clamp01(1f - nx * nx), 0.65f);
                    float dist = Mathf.Abs(ny - arcCenter);
                    if (halfThickness > 0.02f && dist <= halfThickness)
                    {
                        float edge = 1f - dist / halfThickness;
                        float alpha = edge > 0.35f ? 1f : 0.65f;
                        float brightness = edge > 0.6f ? 1f : 0.88f;
                        tex.SetPixel(x, y, new Color(brightness, brightness, brightness, alpha));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply(false, false);
            slashArcSprite = CreateSprite(tex, "CombatVfx_SlashArc");
            return slashArcSprite;
        }

        /// <summary>
        /// 32x32 point-filtered pixel shockwave ring for hit confirmation.
        /// </summary>
        public static Sprite ImpactRingSprite()
        {
            if (impactRingSprite != null && impactRingSprite.texture != null)
                return impactRingSprite;

            const int n = 32;
            var tex = NewPointTexture("CombatVfx_ImpactRing", n, n);
            float center = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 11.2f && r <= 14.5f)
                    {
                        float band = 1f - Mathf.Abs(r - 12.85f) / 1.65f;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, band > 0.4f ? 0.95f : 0.55f));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply(false, false);
            impactRingSprite = CreateSprite(tex, "CombatVfx_ImpactRing");
            return impactRingSprite;
        }

        /// <summary>
        /// 48x32 point-filtered bevelled shield ward frame with bright corner brackets.
        /// </summary>
        public static Sprite GuardWardSprite()
        {
            if (guardWardSprite != null && guardWardSprite.texture != null)
                return guardWardSprite;

            const int w = 48, h = 32;
            var tex = NewPointTexture("CombatVfx_GuardWard", w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    // Chamfered corners (cut 3px diagonal).
                    if (dx + dy < 3)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    bool outerBorder = dx == 0 || dy == 0 || dx + dy == 3;
                    bool innerBorder = dx == 1 || dy == 1 || dx + dy == 4;
                    bool cornerAccent = (dx <= 5 && dy <= 5) && (dx <= 2 || dy <= 2);
                    if (outerBorder || cornerAccent)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.95f));
                    else if (innerBorder)
                        tex.SetPixel(x, y, new Color(0.85f, 0.95f, 1f, 0.55f));
                    else
                        tex.SetPixel(x, y, new Color(0.70f, 0.88f, 1f, 0.14f));
                }
            }
            tex.Apply(false, false);
            guardWardSprite = CreateSprite(tex, "CombatVfx_GuardWard");
            return guardWardSprite;
        }

        /// <summary>
        /// 5x5 point-filtered pixel diamond spark for strike and guard bursts.
        /// </summary>
        public static Sprite SparkSprite()
        {
            if (sparkSprite != null && sparkSprite.texture != null)
                return sparkSprite;

            const int n = 5;
            var tex = NewPointTexture("CombatVfx_Spark", n, n);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int manhattan = Mathf.Abs(x - 2) + Mathf.Abs(y - 2);
                    if (manhattan == 0)
                        tex.SetPixel(x, y, Color.white);
                    else if (manhattan == 1)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.85f));
                    else if (manhattan == 2 && (x == 2 || y == 2))
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.45f));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply(false, false);
            sparkSprite = CreateSprite(tex, "CombatVfx_Spark");
            return sparkSprite;
        }

        private static Texture2D NewPointTexture(string name, int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
        }

        private static Sprite CreateSprite(Texture2D tex, string name)
        {
            var sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                16f);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
