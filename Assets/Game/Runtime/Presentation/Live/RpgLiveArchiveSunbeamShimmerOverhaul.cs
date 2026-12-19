using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 141: Live on-screen archive high-window sunbeam shimmer and floating book-dust overhaul.
    /// Renders twin pixel-snapped diagonal golden-amber sunbeam shafts streaming from a clerestory
    /// window and 5 illuminated parchment dust motes lazily drifting inside the light cone.
    /// Dormant until explicitly activated (zero scene-wide renderer scans) and automatically
    /// deactivates if a bound window anchor Transform is destroyed or disabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveArchiveSunbeamShimmerOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const int ShaftCount = 2;
        public const int MoteCount = 5;
        public const float DefaultShimmerPeriod = 5.2f;

        private const int BaseSortingOrder = 40;

        private static RpgLiveArchiveSunbeamShimmerOverhaul s_instance;
        private static Sprite s_sunbeamShaftSprite;
        private static Sprite s_dustMoteSprite;

        private readonly List<SpriteRenderer> _sunbeamRenderers = new List<SpriteRenderer>(ShaftCount);
        private readonly List<SpriteRenderer> _dustMoteRenderers = new List<SpriteRenderer>(MoteCount);

        private Transform _anchorTransform;
        private bool _hasAnchorTransform;
        private Vector3 _anchorWorldPosition;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _shimmerPeriod = DefaultShimmerPeriod;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveArchiveSunbeamShimmerOverhaul Instance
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
        public float ShimmerPhase => _shimmerPeriod > 0f ? (_elapsed / _shimmerPeriod) % 1f : 0f;
        public IReadOnlyList<SpriteRenderer> SunbeamRenderers => _sunbeamRenderers;
        public IReadOnlyList<SpriteRenderer> DustMoteRenderers => _dustMoteRenderers;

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

            var host = new GameObject(nameof(RpgLiveArchiveSunbeamShimmerOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveArchiveSunbeamShimmerOverhaul>();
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

        public void ActivateOnTransform(Transform windowAnchor, float shimmerPeriod = DefaultShimmerPeriod, int sortingOrder = BaseSortingOrder)
        {
            if (windowAnchor == null || !windowAnchor.gameObject.activeInHierarchy)
            {
                Deactivate();
                return;
            }

            _anchorTransform = windowAnchor;
            _hasAnchorTransform = true;
            ActivateInternal(windowAnchor.position, shimmerPeriod, sortingOrder);
        }

        public void ActivateAt(Vector3 windowWorldPosition, float shimmerPeriod = DefaultShimmerPeriod, int sortingOrder = BaseSortingOrder)
        {
            _anchorTransform = null;
            _hasAnchorTransform = false;
            ActivateInternal(windowWorldPosition, shimmerPeriod, sortingOrder);
        }

        public void StepEffect(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            if (_hasAnchorTransform && (_anchorTransform == null || !_anchorTransform.gameObject.activeInHierarchy))
            {
                Deactivate();
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            if (_anchorTransform != null)
            {
                _anchorWorldPosition = QuantizePosition(_anchorTransform.position);
            }

            ApplyVisualState(_elapsed);
        }

        public void Deactivate()
        {
            _active = false;
            _elapsed = 0f;
            _anchorTransform = null;
            _hasAnchorTransform = false;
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
            DestroySpriteAndTexture(ref s_sunbeamShaftSprite);
            DestroySpriteAndTexture(ref s_dustMoteSprite);
        }

        private void ActivateInternal(Vector3 worldPos, float shimmerPeriod, int sortingOrder)
        {
            EnsureRenderers();

            _anchorWorldPosition = QuantizePosition(worldPos);
            _shimmerPeriod = Mathf.Max(0.5f, shimmerPeriod);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _sunbeamRenderers.Count == ShaftCount && _dustMoteRenderers.Count == MoteCount)
            {
                return;
            }

            _sunbeamRenderers.Clear();
            _dustMoteRenderers.Clear();

            EnsureCachedSprites();

            for (int i = 0; i < ShaftCount; i++)
            {
                _sunbeamRenderers.Add(CreateChildRenderer($"ArchiveSunbeamShaft_{i}", s_sunbeamShaftSprite));
            }

            for (int i = 0; i < MoteCount; i++)
            {
                _dustMoteRenderers.Add(CreateChildRenderer($"ArchiveSunbeamDustMote_{i}", s_dustMoteSprite));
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
            float cycleRad = (elapsed / _shimmerPeriod) * Mathf.PI * 2f;

            // 1. Twin slanted warm golden-amber sunbeam shafts
            for (int i = 0; i < _sunbeamRenderers.Count; i++)
            {
                var sr = _sunbeamRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float pulse = 0.78f + 0.22f * Mathf.Sin(cycleRad + i * 1.4f);
                float alpha = (i == 0 ? 0.30f : 0.22f) * pulse;
                Vector3 pos = _anchorWorldPosition + new Vector3(i * 7f * PixelStep, -i * 2f * PixelStep, 0f);

                sr.transform.position = QuantizePosition(pos);
                sr.transform.rotation = Quaternion.Euler(0f, 0f, -24f);
                sr.transform.localScale = new Vector3(i == 0 ? 1.10f : 0.85f, 1.15f, 1f);
                sr.sortingOrder = _sortingOrder + i;
                sr.color = new Color(1.00f, 0.92f, 0.66f, alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 2. Five drifting illuminated parchment dust motes suspended in the sunbeam
            for (int i = 0; i < _dustMoteRenderers.Count; i++)
            {
                var sr = _dustMoteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float moteT = ((elapsed * (0.20f + i * 0.03f)) + i * 0.21f) % 1f;
                float slantX = (4f + i * 3.5f + moteT * 10f + Mathf.Sin(moteT * Mathf.PI * 2f + i) * 1.8f) * PixelStep;
                float slantY = (-4f - moteT * 20f + Mathf.Cos(moteT * Mathf.PI * 2f + i) * 1.5f) * PixelStep;
                float alpha = Mathf.Sin(moteT * Mathf.PI) * 0.74f;

                sr.transform.position = QuantizePosition(_anchorWorldPosition + new Vector3(slantX, slantY, 0f));
                sr.transform.localScale = Vector3.one;
                sr.sortingOrder = _sortingOrder + ShaftCount + i;
                sr.color = new Color(1.00f, 0.96f, 0.80f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            for (int i = 0; i < _sunbeamRenderers.Count; i++)
            {
                if (_sunbeamRenderers[i] != null)
                {
                    _sunbeamRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _dustMoteRenderers.Count; i++)
            {
                if (_dustMoteRenderers[i] != null)
                {
                    _dustMoteRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_sunbeamShaftSprite == null)
            {
                s_sunbeamShaftSprite = BuildSunbeamShaftSprite();
            }

            if (s_dustMoteSprite == null)
            {
                s_dustMoteSprite = BuildDustMoteSprite();
            }
        }

        private static Sprite BuildSunbeamShaftSprite()
        {
            const int w = 14;
            const int h = 34;
            var tex = CreatePointTexture(w, h);
            var pixels = new Color32[w * h];
            float halfW = (w - 1) * 0.5f;

            for (int y = 0; y < h; y++)
            {
                // y = h-1 is top (near window), y = 0 is bottom (fading onto floor)
                float ny = 1f - (y / (float)(h - 1));
                float verticalFade = Mathf.Pow(1f - ny, 1.15f);
                float coneHalfW = Mathf.Lerp(halfW * 0.45f, halfW, ny);

                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - halfW);
                    if (dx <= coneHalfW)
                    {
                        float edgeFade = 1f - (dx / Mathf.Max(0.01f, coneHalfW));
                        byte alpha = (byte)Mathf.RoundToInt(215f * edgeFade * verticalFade);
                        pixels[y * w + x] = new Color32(255, 236, 172, alpha);
                    }
                    else
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1.0f), PixelsPerUnit);
        }

        private static Sprite BuildDustMoteSprite()
        {
            const int size = 3;
            var tex = CreatePointTexture(size, size);
            var clear = new Color32(0, 0, 0, 0);
            var bright = new Color32(255, 248, 212, 235);
            var soft = new Color32(246, 224, 152, 135);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * size + 1] = bright;
            pixels[0 * size + 1] = soft;
            pixels[2 * size + 1] = soft;
            pixels[1 * size + 0] = soft;
            pixels[1 * size + 2] = soft;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Texture2D CreatePointTexture(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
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
