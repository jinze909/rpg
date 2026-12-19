using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 135: Live on-screen harbor inn eaves paper-lantern sway and kettle steam visual overhaul.
    /// Renders a pixel-snapped swaying vermilion-amber paper lantern, a breathing golden warm halo,
    /// and 4 curling ivory kettle steam wisps drifting upward in the coastal breeze.
    /// Dormant until explicitly activated (zero scene-wide renderer scans).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveHarborInnLanternSteamOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const int SteamWispCount = 4;
        public const float DefaultSwayPeriod = 3.6f;

        private const int BaseSortingOrder = 43;

        private static RpgLiveHarborInnLanternSteamOverhaul s_instance;
        private static Sprite s_lanternBodySprite;
        private static Sprite s_lanternGlowSprite;
        private static Sprite s_steamWispSprite;

        private readonly List<SpriteRenderer> _steamWispRenderers = new List<SpriteRenderer>(SteamWispCount);

        private SpriteRenderer _lanternBodyRenderer;
        private SpriteRenderer _lanternGlowRenderer;
        private Transform _anchorTransform;
        private bool _followsAnchor;
        private Vector3 _anchorWorldPosition;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _swayPeriod = DefaultSwayPeriod;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveHarborInnLanternSteamOverhaul Instance
        {
            get
            {
                if (s_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    BootstrapLiveInstance();
                }

                return s_instance;
            }
        }
        public bool IsActive => _active;
        public float SwayPhase => _swayPeriod > 0f ? (_elapsed / _swayPeriod) % 1f : 0f;
        public SpriteRenderer LanternBodyRenderer => _lanternBodyRenderer;
        public SpriteRenderer LanternGlowRenderer => _lanternGlowRenderer;
        public IReadOnlyList<SpriteRenderer> SteamWispRenderers => _steamWispRenderers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        private static void BootstrapLiveInstance()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_instance != null)
            {
                return;
            }

            var host = new GameObject(nameof(RpgLiveHarborInnLanternSteamOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborInnLanternSteamOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying && s_instance != null && s_instance != this)
            {
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }

            if (s_instance == null)
            {
                s_instance = this;
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void Update()
        {
            if (!_active)
            {
                return;
            }

            StepEffect(Time.deltaTime);
        }

        public void ActivateOnTransform(Transform eavesAnchor, float swayPeriod = DefaultSwayPeriod, int sortingOrder = BaseSortingOrder)
        {
            if (eavesAnchor == null || !eavesAnchor.gameObject.activeInHierarchy)
            {
                Deactivate();
                return;
            }
            ActivateAt(eavesAnchor.position, swayPeriod, sortingOrder);
            _anchorTransform = eavesAnchor;
            _followsAnchor = true;
        }

        public void ActivateAt(Vector3 eavesWorldPosition, float swayPeriod = DefaultSwayPeriod, int sortingOrder = BaseSortingOrder)
        {
            EnsureRenderers();

            // A fixed-position activation must not retain a previous moving anchor.
            _anchorTransform = null;
            _followsAnchor = false;
            _anchorWorldPosition = QuantizePosition(eavesWorldPosition);
            _swayPeriod = Mathf.Max(0.4f, swayPeriod);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        public void StepEffect(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            // A persistent host must stop following an unloaded or disabled
            // scene object; otherwise the old scene's effect remains visible.
            if (_followsAnchor)
            {
                if (_anchorTransform == null || !_anchorTransform.gameObject.activeInHierarchy)
                {
                    Deactivate();
                    return;
                }
                _anchorWorldPosition = QuantizePosition(_anchorTransform.position);
            }
            _elapsed += Mathf.Max(0f, deltaTime);

            ApplyVisualState(_elapsed);
        }

        public void Deactivate()
        {
            _active = false;
            _elapsed = 0f;
            _anchorTransform = null;
            _followsAnchor = false;
            SetRenderersEnabled(false);
        }

        public static Vector3 QuantizePosition(Vector3 position)
        {
            return new Vector3(
                Mathf.Round(position.x * PixelsPerUnit) * PixelStep,
                Mathf.Round(position.y * PixelsPerUnit) * PixelStep,
                position.z);
        }

        public static void ReleaseCachedSprites()
        {
            DestroySpriteAndTexture(ref s_lanternBodySprite);
            DestroySpriteAndTexture(ref s_lanternGlowSprite);
            DestroySpriteAndTexture(ref s_steamWispSprite);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _lanternBodyRenderer != null && _lanternGlowRenderer != null &&
                _steamWispRenderers.Count == SteamWispCount)
            {
                return;
            }

            _steamWispRenderers.Clear();
            EnsureCachedSprites();

            _lanternGlowRenderer = CreateChildRenderer("InnLanternWarmHalo", s_lanternGlowSprite);
            _lanternBodyRenderer = CreateChildRenderer("InnPaperLanternBody", s_lanternBodySprite);

            for (int i = 0; i < SteamWispCount; i++)
            {
                _steamWispRenderers.Add(CreateChildRenderer($"InnKettleSteamWisp_{i}", s_steamWispSprite));
            }

            _initialized = true;
        }

        private SpriteRenderer CreateChildRenderer(string childName, Sprite sprite)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.enabled = false;
            return sr;
        }

        private void ApplyVisualState(float elapsed)
        {
            float swayRad = (elapsed / _swayPeriod) * Mathf.PI * 2f;
            float swingAngleDeg = Mathf.Sin(swayRad) * 7.5f;
            float glowPulse = 0.84f + 0.16f * Mathf.Sin(swayRad * 1.5f + 0.6f);

            // 1. Breathing warm golden-amber lantern halo
            if (_lanternGlowRenderer != null)
            {
                float haloScale = 0.96f + 0.10f * Mathf.Sin(swayRad * 1.5f);
                Vector3 haloPos = _anchorWorldPosition + new Vector3(Mathf.Sin(swayRad) * PixelStep, -4f * PixelStep, 0f);
                _lanternGlowRenderer.transform.position = QuantizePosition(haloPos);
                _lanternGlowRenderer.transform.localScale = new Vector3(haloScale, haloScale, 1f);
                _lanternGlowRenderer.sortingOrder = _sortingOrder;
                _lanternGlowRenderer.color = new Color(1.00f, 0.78f, 0.36f, 0.44f * glowPulse);
                _lanternGlowRenderer.enabled = true;
            }

            // 2. Swaying vermilion-amber paper lantern anchored from eaves cord
            if (_lanternBodyRenderer != null)
            {
                _lanternBodyRenderer.transform.position = _anchorWorldPosition;
                _lanternBodyRenderer.transform.rotation = Quaternion.Euler(0f, 0f, swingAngleDeg);
                _lanternBodyRenderer.transform.localScale = Vector3.one;
                _lanternBodyRenderer.sortingOrder = _sortingOrder + 1;
                _lanternBodyRenderer.color = new Color(1.00f, 0.95f, 0.88f, 0.96f);
                _lanternBodyRenderer.enabled = true;
            }

            // 3. Curling ivory kettle steam wisps drifting upward from the inn window below
            for (int i = 0; i < _steamWispRenderers.Count; i++)
            {
                var sr = _steamWispRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float wispT = ((elapsed * (0.34f + i * 0.04f)) + i * 0.25f) % 1f;
                float riseY = (-10f + wispT * 18f) * PixelStep;
                float breezeX = (6f + wispT * 5f + Mathf.Sin(wispT * Mathf.PI * 2f + i * 1.4f) * 2.2f) * PixelStep;
                float alpha = Mathf.Sin(wispT * Mathf.PI) * 0.62f;

                sr.transform.position = QuantizePosition(_anchorWorldPosition + new Vector3(breezeX, riseY, 0f));
                sr.transform.localScale = new Vector3(0.85f + 0.30f * wispT, 0.85f + 0.25f * wispT, 1f);
                sr.sortingOrder = _sortingOrder + 2 + i;
                sr.color = new Color(0.98f, 0.96f, 0.90f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_lanternBodyRenderer != null)
            {
                _lanternBodyRenderer.enabled = enabledState;
            }

            if (_lanternGlowRenderer != null)
            {
                _lanternGlowRenderer.enabled = enabledState;
            }

            for (int i = 0; i < _steamWispRenderers.Count; i++)
            {
                if (_steamWispRenderers[i] != null)
                {
                    _steamWispRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_lanternBodySprite == null)
            {
                s_lanternBodySprite = BuildLanternBodySprite();
            }

            if (s_lanternGlowSprite == null)
            {
                s_lanternGlowSprite = BuildLanternGlowSprite();
            }

            if (s_steamWispSprite == null)
            {
                s_steamWispSprite = BuildSteamWispSprite();
            }
        }

        private static Sprite BuildLanternBodySprite()
        {
            const int w = 8;
            const int h = 11;
            var tex = CreatePointTexture(w, h);
            var clear = new Color32(0, 0, 0, 0);
            var wood = new Color32(78, 46, 28, 255);
            var crimson = new Color32(218, 72, 46, 255);
            var warmPaper = new Color32(252, 168, 78, 255);
            var brightCore = new Color32(255, 232, 152, 255);

            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            // Hanging cord & top wooden cap (rows 9..10)
            pixels[10 * w + 3] = wood;
            pixels[10 * w + 4] = wood;
            FillRect(pixels, w, h, 2, 9, 6, 10, wood);

            // Lantern paper body (rows 3..8)
            FillRect(pixels, w, h, 1, 4, 7, 9, crimson);
            FillRect(pixels, w, h, 2, 4, 6, 9, warmPaper);
            FillRect(pixels, w, h, 3, 5, 5, 8, brightCore);
            FillRect(pixels, w, h, 2, 3, 6, 4, crimson);

            // Bottom cap & tassel (rows 0..2)
            FillRect(pixels, w, h, 2, 2, 6, 3, wood);
            pixels[1 * w + 3] = crimson;
            pixels[1 * w + 4] = crimson;
            pixels[0 * w + 4] = warmPaper;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1.0f), PixelsPerUnit);
        }

        private static Sprite BuildLanternGlowSprite()
        {
            const int size = 20;
            var tex = CreatePointTexture(size, size);
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float maxR = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    if (dist < maxR)
                    {
                        float falloff = Mathf.Pow(1f - (dist / maxR), 1.6f);
                        byte alpha = (byte)Mathf.RoundToInt(195f * falloff);
                        pixels[y * size + x] = new Color32(255, 208, 112, alpha);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildSteamWispSprite()
        {
            const int w = 6;
            const int h = 6;
            var tex = CreatePointTexture(w, h);
            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(250, 246, 234, 210);
            var soft = new Color32(236, 232, 218, 120);

            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[0 * w + 2] = soft;
            pixels[1 * w + 2] = core;
            pixels[1 * w + 3] = soft;
            pixels[2 * w + 3] = core;
            pixels[3 * w + 2] = core;
            pixels[3 * w + 3] = core;
            pixels[4 * w + 2] = soft;
            pixels[5 * w + 3] = soft;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Texture2D CreatePointTexture(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        private static void FillRect(Color32[] pixels, int texWidth, int texHeight, int xMin, int yMin, int xMax, int yMax, Color32 color)
        {
            int clampedXMin = Mathf.Max(0, xMin);
            int clampedXMax = Mathf.Min(texWidth, xMax);
            int clampedYMin = Mathf.Max(0, yMin);
            int clampedYMax = Mathf.Min(texHeight, yMax);

            for (int y = clampedYMin; y < clampedYMax; y++)
            {
                for (int x = clampedXMin; x < clampedXMax; x++)
                {
                    pixels[y * texWidth + x] = color;
                }
            }
        }

        private static void DestroySpriteAndTexture(ref Sprite sprite)
        {
            if (sprite == null)
            {
                return;
            }

            Texture2D tex = sprite.texture;
            if (Application.isPlaying)
            {
                Destroy(sprite);
                if (tex != null)
                {
                    Destroy(tex);
                }
            }
            else
            {
                DestroyImmediate(sprite);
                if (tex != null)
                {
                    DestroyImmediate(tex);
                }
            }

            sprite = null;
        }
    }
}
