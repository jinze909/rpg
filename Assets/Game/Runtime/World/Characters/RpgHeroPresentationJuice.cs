using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Exploration-stage visual craft layer for the ferry guide (M4 + M1):
    /// - 2-tone point-filtered pixel ground contact shadow under the hero's boots
    ///   that subtly contracts on mid-stride passing frames
    /// - Breathing warm brass lantern backlight aura that tracks facing/flip and
    ///   dims naturally when facing away (Up), matching hero_walk's tucked lamp
    /// - Grounded pixel footstep dust puffs spawned on stride cadence behind the
    ///   boots, drifting opposite to movement and fading cleanly with zero leaks.
    /// Pure UGUI presentation (raycastTarget = false on every graphic).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgHeroPresentationJuice : MonoBehaviour
    {
        private const float StrideDustInterval = 0.25f;
        private const float DustLifetime = 0.32f;

        private sealed class DustPuff
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Image;
            public Vector2 StartPos;
            public Vector2 Velocity;
            public float StartSize;
            public float Elapsed;
            public float Duration;
        }

        private static Sprite contactShadowSprite;
        private static Sprite dustPuffSprite;
        private static Texture2D lanternGlowTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            contactShadowSprite = null;
            dustPuffSprite = null;
            lanternGlowTexture = null;
        }

        private RectTransform ownerRect;
        private RectTransform floorContainer;
        private Image contactShadow;
        private RawImage lanternAura;
        private readonly List<DustPuff> puffs = new List<DustPuff>();

        private float lastSampleTime = -1f;
        private float strideTimer;
        private int strideIndex;

        public int ActiveDustCount => puffs.Count;
        public Image ContactShadow => contactShadow;
        public RawImage LanternAura => lanternAura;

        public static RpgHeroPresentationJuice EnsureAttached(Transform owner)
        {
            if (owner == null)
                return null;
            var rect = owner as RectTransform;
            if (rect == null || owner.GetComponent<Image>() == null)
                return null;

            var existing = owner.GetComponent<RpgHeroPresentationJuice>();
            if (existing != null)
            {
                existing.EnsureNodes(rect);
                return existing;
            }

            var juice = owner.gameObject.AddComponent<RpgHeroPresentationJuice>();
            juice.EnsureNodes(rect);
            return juice;
        }

        private void EnsureNodes(RectTransform rect)
        {
            ownerRect = rect;
            if (floorContainer != null && contactShadow != null && lanternAura != null)
                return;

            var containerGo = new GameObject("Hero presentation floor", typeof(RectTransform));
            Transform parent = ownerRect.parent != null ? ownerRect.parent : ownerRect;
            containerGo.transform.SetParent(parent, false);
            if (ownerRect.parent != null)
                containerGo.transform.SetSiblingIndex(ownerRect.GetSiblingIndex());

            floorContainer = (RectTransform)containerGo.transform;
            floorContainer.anchorMin = ownerRect.anchorMin;
            floorContainer.anchorMax = ownerRect.anchorMax;
            floorContainer.pivot = new Vector2(0.5f, 0.5f);
            floorContainer.anchoredPosition = Vector2.zero;
            floorContainer.sizeDelta = Vector2.zero;

            // Warm carried-lantern atmospheric backlight behind the hero.
            var auraGo = new GameObject("Hero lantern aura",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            auraGo.transform.SetParent(floorContainer, false);
            lanternAura = auraGo.GetComponent<RawImage>();
            lanternAura.texture = LanternGlowTexture();
            lanternAura.raycastTarget = false;
            lanternAura.color = new Color(1f, 0.74f, 0.38f, 0.22f);
            var auraRect = lanternAura.rectTransform;
            auraRect.anchorMin = auraRect.anchorMax = new Vector2(0.5f, 0.5f);
            auraRect.sizeDelta = new Vector2(76f, 76f);

            // 2-tone pixel ground contact shadow beneath the boots.
            var shadowGo = new GameObject("Hero contact shadow",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            shadowGo.transform.SetParent(floorContainer, false);
            contactShadow = shadowGo.GetComponent<Image>();
            contactShadow.sprite = ContactShadowSprite();
            contactShadow.raycastTarget = false;
            contactShadow.color = new Color(0.05f, 0.07f, 0.12f, 0.52f);
            var shadowRect = contactShadow.rectTransform;
            shadowRect.anchorMin = shadowRect.anchorMax = new Vector2(0.5f, 0.5f);
            shadowRect.sizeDelta = new Vector2(36f, 12f);
        }

        /// <summary>
        /// Updates shadow alignment, lantern glow orientation/breathing, and
        /// footstep dust puff spawning/decay deterministically at <paramref name="time"/>.
        /// </summary>
        public void Sample(RpgHeroFacing facing, bool facingLeft, bool isMoving, Vector2 moveDir, float time)
        {
            if (ownerRect == null || floorContainer == null)
                return;
            if (float.IsNaN(time) || float.IsInfinity(time))
                return;

            float dt = lastSampleTime < 0f ? 0f : Mathf.Clamp(time - lastSampleTime, 0f, 0.25f);
            lastSampleTime = time;

            bool hasExternalParent = ownerRect.parent != null && floorContainer.parent == ownerRect.parent;
            if (hasExternalParent)
            {
                int desiredIndex = Mathf.Max(0, ownerRect.GetSiblingIndex() - 1);
                if (floorContainer.GetSiblingIndex() > ownerRect.GetSiblingIndex())
                    floorContainer.SetSiblingIndex(desiredIndex);
            }

            Vector2 heroPos = hasExternalParent ? ownerRect.anchoredPosition : Vector2.zero;
            float heroHeight = Mathf.Max(24f, ownerRect.rect.height > 0f ? ownerRect.rect.height : ownerRect.sizeDelta.y);
            float footOffsetY = -heroHeight * (ownerRect.pivot.y - 0.08f);

            // Subtle shadow contraction on mid-stride passing frames (8 FPS cycle).
            if (contactShadow != null)
            {
                float shadowScale = 1f;
                if (isMoving)
                {
                    int frame = Mathf.FloorToInt(Mathf.Max(0f, time) * RpgHeroWalkCycle.FramesPerSecond) & 3;
                    shadowScale = (frame == 1 || frame == 3) ? 0.88f : 1.02f;
                }
                contactShadow.rectTransform.anchoredPosition = new Vector2(
                    Mathf.Round(heroPos.x),
                    Mathf.Round(heroPos.y + footOffsetY));
                contactShadow.rectTransform.localScale = new Vector3(shadowScale, shadowScale, 1f);
            }

            // Lantern backlight follows the hero's lamp hand & dims when facing Up.
            if (lanternAura != null)
            {
                float sideSign = facing == RpgHeroFacing.Side
                    ? (facingLeft ? -1f : 1f)
                    : (facing == RpgHeroFacing.Down ? -0.55f : 0.45f);
                float baseAlpha = facing == RpgHeroFacing.Up ? 0.12f : 0.23f;
                float breathe = 0.84f + 0.16f * Mathf.Sin(time * 2.7f);
                lanternAura.rectTransform.anchoredPosition = new Vector2(
                    Mathf.Round(heroPos.x + sideSign * 14f),
                    Mathf.Round(heroPos.y + footOffsetY + heroHeight * 0.34f));
                lanternAura.color = new Color(1f, 0.74f, 0.38f, baseAlpha * breathe);
            }

            // Footstep pixel dust puffs on stride contact cadence.
            if (isMoving)
            {
                strideTimer += dt;
                if (strideTimer >= StrideDustInterval)
                {
                    strideTimer -= StrideDustInterval;
                    SpawnFootstepDust(heroPos + new Vector2(0f, footOffsetY), moveDir);
                }
            }
            else
            {
                // Prime next walk start so the first real step kicks up dust promptly.
                strideTimer = StrideDustInterval * 0.65f;
            }

            StepDustPuffs(dt);
        }

        private void SpawnFootstepDust(Vector2 footPos, Vector2 moveDir)
        {
            if (floorContainer == null)
                return;

            Vector2 dir = moveDir.sqrMagnitude > 1e-6f ? moveDir.normalized : Vector2.right;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float side = (strideIndex++ & 1) == 0 ? 1f : -1f;

            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Hero footstep dust",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(floorContainer, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                float size = i == 0 ? 8f : 6f;
                rect.sizeDelta = new Vector2(size, size);
                Vector2 spawnOffset = -dir * (4f + i * 3f) + perp * (side * (3f + i * 2f));
                Vector2 startPos = new Vector2(
                    Mathf.Round(footPos.x + spawnOffset.x),
                    Mathf.Round(footPos.y + spawnOffset.y));
                rect.anchoredPosition = startPos;

                var img = go.GetComponent<Image>();
                img.sprite = DustPuffSprite();
                img.raycastTarget = false;
                img.color = new Color(0.84f, 0.80f, 0.72f, 0.55f);

                puffs.Add(new DustPuff
                {
                    Root = go,
                    Rect = rect,
                    Image = img,
                    StartPos = startPos,
                    Velocity = -dir * (10f + i * 5f) + new Vector2(perp.x * side * 4f, 8f + i * 4f),
                    StartSize = size,
                    Elapsed = 0f,
                    Duration = DustLifetime
                });
            }
        }

        private void StepDustPuffs(float dt)
        {
            if (dt <= 0f || puffs.Count == 0)
                return;

            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                DustPuff puff = puffs[i];
                if (puff.Root == null)
                {
                    puffs.RemoveAt(i);
                    continue;
                }
                puff.Elapsed += dt;
                float t = Mathf.Clamp01(puff.Elapsed / puff.Duration);
                float easeOut = 1f - (1f - t) * (1f - t);
                puff.Rect.anchoredPosition = new Vector2(
                    Mathf.Round(puff.StartPos.x + puff.Velocity.x * easeOut),
                    Mathf.Round(puff.StartPos.y + puff.Velocity.y * easeOut));
                float sz = Mathf.Round(puff.StartSize + 3f * easeOut);
                puff.Rect.sizeDelta = new Vector2(sz, sz);
                Color c = puff.Image.color;
                c.a = 0.55f * (1f - t) * (1f - t);
                puff.Image.color = c;

                if (puff.Elapsed >= puff.Duration)
                {
                    RpgPresentationMath.DestroySafe(puff.Root);
                    puffs.RemoveAt(i);
                }
            }
        }

        public void Cleanup()
        {
            for (int i = 0; i < puffs.Count; i++)
                RpgPresentationMath.DestroySafe(puffs[i]?.Root);
            puffs.Clear();
            if (floorContainer != null)
                RpgPresentationMath.DestroySafe(floorContainer.gameObject);
            floorContainer = null;
            contactShadow = null;
            lanternAura = null;
        }

        private void OnDestroy()
        {
            Cleanup();
        }

        // -------------------------------------------------- pixel art assets

        public static Sprite ContactShadowSprite()
        {
            if (contactShadowSprite != null && contactShadowSprite.texture != null)
                return contactShadowSprite;
            const int w = 14, h = 5;
            var tex = NewPointTexture("HeroVfx_ContactShadow", w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - 6.5f) / 6.2f;
                    float ny = (y - 2f) / 2.1f;
                    float d = nx * nx + ny * ny;
                    if (d <= 0.55f)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.95f));
                    else if (d <= 1f)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.48f));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            tex.Apply(false, false);
            contactShadowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            contactShadowSprite.name = "HeroVfx_ContactShadow";
            contactShadowSprite.hideFlags = HideFlags.DontSave;
            return contactShadowSprite;
        }

        public static Sprite DustPuffSprite()
        {
            if (dustPuffSprite != null && dustPuffSprite.texture != null)
                return dustPuffSprite;
            const int n = 4;
            var tex = NewPointTexture("HeroVfx_DustPuff", n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool corner = (x == 0 || x == n - 1) && (y == 0 || y == n - 1);
                    tex.SetPixel(x, y, corner ? Color.clear : new Color(1f, 1f, 1f, 0.92f));
                }
            tex.Apply(false, false);
            dustPuffSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 16f);
            dustPuffSprite.name = "HeroVfx_DustPuff";
            dustPuffSprite.hideFlags = HideFlags.DontSave;
            return dustPuffSprite;
        }

        private static Texture2D LanternGlowTexture()
        {
            if (lanternGlowTexture != null)
                return lanternGlowTexture;
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "HeroVfx_LanternGlow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 15.5f;
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply(false, false);
            lanternGlowTexture = tex;
            return lanternGlowTexture;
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
    }
}
