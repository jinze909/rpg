using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 137: Live on-screen courtyard stone-fountain ripple and water-mist visual overhaul.
    /// Renders a pixel-snapped arching water plume, twin staggered elliptical basin ripples,
    /// and 4 sparkling spray droplets arcing from the fountain crest.
    /// Dormant until explicitly activated (zero scene-wide renderer scans) and automatically
    /// deactivates if a bound anchor Transform is destroyed or disabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCourtyardFountainRippleMistOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const int RippleCount = 2;
        public const int DropletCount = 4;
        public const float DefaultCyclePeriod = 2.4f;

        private const int BaseSortingOrder = 41;

        private static RpgLiveCourtyardFountainRippleMistOverhaul s_instance;
        private static Sprite s_plumeSprite;
        private static Sprite s_basinRippleSprite;
        private static Sprite s_sprayDropletSprite;

        private readonly List<SpriteRenderer> _basinRippleRenderers = new List<SpriteRenderer>(RippleCount);
        private readonly List<SpriteRenderer> _sprayDropletRenderers = new List<SpriteRenderer>(DropletCount);

        private SpriteRenderer _plumeRenderer;
        private Transform _anchorTransform;
        private bool _hasAnchorTransform;
        private Vector3 _anchorWorldPosition;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _cyclePeriod = DefaultCyclePeriod;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveCourtyardFountainRippleMistOverhaul Instance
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
        public float CyclePhase => _cyclePeriod > 0f ? (_elapsed / _cyclePeriod) % 1f : 0f;
        public SpriteRenderer PlumeRenderer => _plumeRenderer;
        public IReadOnlyList<SpriteRenderer> BasinRippleRenderers => _basinRippleRenderers;
        public IReadOnlyList<SpriteRenderer> SprayDropletRenderers => _sprayDropletRenderers;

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

            var host = new GameObject(nameof(RpgLiveCourtyardFountainRippleMistOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCourtyardFountainRippleMistOverhaul>();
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

        public void ActivateOnTransform(Transform fountainAnchor, float cyclePeriod = DefaultCyclePeriod, int sortingOrder = BaseSortingOrder)
        {
            if (fountainAnchor == null || !fountainAnchor.gameObject.activeInHierarchy)
            {
                Deactivate();
                return;
            }

            _anchorTransform = fountainAnchor;
            _hasAnchorTransform = true;
            ActivateInternal(fountainAnchor.position, cyclePeriod, sortingOrder);
        }

        public void ActivateAt(Vector3 fountainWorldPosition, float cyclePeriod = DefaultCyclePeriod, int sortingOrder = BaseSortingOrder)
        {
            _anchorTransform = null;
            _hasAnchorTransform = false;
            ActivateInternal(fountainWorldPosition, cyclePeriod, sortingOrder);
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
            DestroySpriteAndTexture(ref s_plumeSprite);
            DestroySpriteAndTexture(ref s_basinRippleSprite);
            DestroySpriteAndTexture(ref s_sprayDropletSprite);
        }

        private void ActivateInternal(Vector3 worldPos, float cyclePeriod, int sortingOrder)
        {
            EnsureRenderers();

            _anchorWorldPosition = QuantizePosition(worldPos);
            _cyclePeriod = Mathf.Max(0.4f, cyclePeriod);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _plumeRenderer != null &&
                _basinRippleRenderers.Count == RippleCount && _sprayDropletRenderers.Count == DropletCount)
            {
                return;
            }

            _basinRippleRenderers.Clear();
            _sprayDropletRenderers.Clear();

            EnsureCachedSprites();

            _plumeRenderer = CreateChildRenderer("CourtyardFountainPlume", s_plumeSprite);

            for (int i = 0; i < RippleCount; i++)
            {
                _basinRippleRenderers.Add(CreateChildRenderer($"CourtyardFountainRipple_{i}", s_basinRippleSprite));
            }

            for (int i = 0; i < DropletCount; i++)
            {
                _sprayDropletRenderers.Add(CreateChildRenderer($"CourtyardFountainDroplet_{i}", s_sprayDropletSprite));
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
            float cycleRad = (elapsed / _cyclePeriod) * Mathf.PI * 2f;

            // 1. Bobbing azure-white water crest plume at spout apex
            if (_plumeRenderer != null)
            {
                float bobY = Mathf.Sin(cycleRad * 2f) * PixelStep * 0.75f;
                float scaleY = 0.92f + 0.12f * Mathf.Sin(cycleRad * 2f);
                _plumeRenderer.transform.position = QuantizePosition(_anchorWorldPosition + new Vector3(0f, 3f * PixelStep + bobY, 0f));
                _plumeRenderer.transform.localScale = new Vector3(1f, scaleY, 1f);
                _plumeRenderer.sortingOrder = _sortingOrder + RippleCount + 1;
                _plumeRenderer.color = new Color(0.84f, 0.96f, 1.00f, 0.88f);
                _plumeRenderer.enabled = true;
            }

            // 2. Twin staggered expanding elliptical water ripples across the stone basin
            for (int i = 0; i < _basinRippleRenderers.Count; i++)
            {
                var sr = _basinRippleRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float rippleT = ((elapsed / _cyclePeriod) + i * 0.5f) % 1f;
                float scaleX = Mathf.Lerp(0.55f, 1.45f, rippleT);
                float scaleY = Mathf.Lerp(0.45f, 1.15f, rippleT);
                float alpha = Mathf.Sin(rippleT * Mathf.PI) * 0.68f;

                sr.transform.position = QuantizePosition(_anchorWorldPosition + new Vector3(0f, -4f * PixelStep, 0f));
                sr.transform.localScale = new Vector3(scaleX, scaleY, 1f);
                sr.sortingOrder = _sortingOrder + i;
                sr.color = new Color(0.76f, 0.95f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 3. Four sparkling spray droplets arcing out from the plume crest into the basin
            for (int i = 0; i < _sprayDropletRenderers.Count; i++)
            {
                var sr = _sprayDropletRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float dropT = ((elapsed * (0.72f + i * 0.06f)) + i * 0.25f) % 1f;
                float side = (i % 2 == 0) ? 1f : -1f;
                float reach = (i < 2 ? 7f : 11f) * PixelStep;
                float arcX = side * dropT * reach;
                float arcY = (4f + (Mathf.Sin(dropT * Mathf.PI) * 6f) - (dropT * 8f)) * PixelStep;
                float alpha = Mathf.Sin(dropT * Mathf.PI) * 0.85f;

                sr.transform.position = QuantizePosition(_anchorWorldPosition + new Vector3(arcX, arcY, 0f));
                sr.transform.localScale = Vector3.one;
                sr.sortingOrder = _sortingOrder + RippleCount + 2 + i;
                sr.color = new Color(0.92f, 0.99f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_plumeRenderer != null)
            {
                _plumeRenderer.enabled = enabledState;
            }

            for (int i = 0; i < _basinRippleRenderers.Count; i++)
            {
                if (_basinRippleRenderers[i] != null)
                {
                    _basinRippleRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _sprayDropletRenderers.Count; i++)
            {
                if (_sprayDropletRenderers[i] != null)
                {
                    _sprayDropletRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_plumeSprite == null)
            {
                s_plumeSprite = BuildPlumeSprite();
            }

            if (s_basinRippleSprite == null)
            {
                s_basinRippleSprite = BuildBasinRippleSprite();
            }

            if (s_sprayDropletSprite == null)
            {
                s_sprayDropletSprite = BuildSprayDropletSprite();
            }
        }

        private static Sprite BuildPlumeSprite()
        {
            const int w = 10;
            const int h = 10;
            var tex = CreatePointTexture(w, h);
            var clear = new Color32(0, 0, 0, 0);
            var foam = new Color32(244, 252, 255, 240);
            var aqua = new Color32(142, 220, 248, 210);
            var mist = new Color32(106, 192, 232, 135);

            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            // Central rising spout column
            for (int y = 0; y < 8; y++)
            {
                pixels[y * w + 4] = aqua;
                pixels[y * w + 5] = foam;
            }

            // Arching crown spray at top
            pixels[8 * w + 3] = foam;
            pixels[8 * w + 4] = foam;
            pixels[8 * w + 5] = foam;
            pixels[8 * w + 6] = foam;
            pixels[9 * w + 4] = foam;
            pixels[9 * w + 5] = foam;
            pixels[7 * w + 2] = aqua;
            pixels[7 * w + 7] = aqua;
            pixels[6 * w + 1] = mist;
            pixels[6 * w + 8] = mist;
            pixels[5 * w + 1] = mist;
            pixels[5 * w + 8] = mist;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.1f), PixelsPerUnit);
        }

        private static Sprite BuildBasinRippleSprite()
        {
            const int w = 22;
            const int h = 10;
            var tex = CreatePointTexture(w, h);
            var pixels = new Color32[w * h];
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float rx = w * 0.44f;
            float ry = h * 0.40f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.80f && r <= 1.04f)
                    {
                        pixels[y * w + x] = new Color32(214, 246, 255, 220);
                    }
                    else if (r >= 0.68f && r < 0.80f)
                    {
                        pixels[y * w + x] = new Color32(138, 214, 244, 110);
                    }
                    else
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildSprayDropletSprite()
        {
            const int size = 3;
            var tex = CreatePointTexture(size, size);
            var clear = new Color32(0, 0, 0, 0);
            var bright = new Color32(246, 253, 255, 245);
            var edge = new Color32(156, 226, 252, 165);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * size + 1] = bright;
            pixels[2 * size + 1] = edge;
            pixels[0 * size + 1] = edge;
            pixels[1 * size + 0] = edge;
            pixels[1 * size + 2] = edge;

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
