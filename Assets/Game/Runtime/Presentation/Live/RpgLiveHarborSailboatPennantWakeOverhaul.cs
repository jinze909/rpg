using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 139: Live on-screen harbor sailboat masthead pennant flutter and hull wake glint overhaul.
    /// Renders a pixel-snapped fluttering cerulean-gold maritime pennant, 3 undulating sunlit
    /// waterline wake glints, and 3 pale-aqua sea-spray sparkles off the bow.
    /// Dormant until explicitly activated (zero scene-wide renderer scans) and automatically
    /// deactivates if a bound anchor Transform is destroyed or disabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveHarborSailboatPennantWakeOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const int WakeGlintCount = 3;
        public const int SpraySparkleCount = 3;
        public const float DefaultFlutterPeriod = 2.8f;

        private const int BaseSortingOrder = 44;

        private static RpgLiveHarborSailboatPennantWakeOverhaul s_instance;
        private static Sprite s_pennantSprite;
        private static Sprite s_wakeGlintSprite;
        private static Sprite s_spraySparkleSprite;

        private readonly List<SpriteRenderer> _wakeGlintRenderers = new List<SpriteRenderer>(WakeGlintCount);
        private readonly List<SpriteRenderer> _spraySparkleRenderers = new List<SpriteRenderer>(SpraySparkleCount);

        private SpriteRenderer _pennantRenderer;
        private Transform _anchorTransform;
        private bool _hasAnchorTransform;
        private Vector3 _anchorWorldPosition;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _flutterPeriod = DefaultFlutterPeriod;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveHarborSailboatPennantWakeOverhaul Instance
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
        public float FlutterPhase => _flutterPeriod > 0f ? (_elapsed / _flutterPeriod) % 1f : 0f;
        public SpriteRenderer PennantRenderer => _pennantRenderer;
        public IReadOnlyList<SpriteRenderer> WakeGlintRenderers => _wakeGlintRenderers;
        public IReadOnlyList<SpriteRenderer> SpraySparkleRenderers => _spraySparkleRenderers;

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

            var host = new GameObject(nameof(RpgLiveHarborSailboatPennantWakeOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborSailboatPennantWakeOverhaul>();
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

        public void ActivateOnTransform(Transform mastAnchor, float flutterPeriod = DefaultFlutterPeriod, int sortingOrder = BaseSortingOrder)
        {
            if (mastAnchor == null || !mastAnchor.gameObject.activeInHierarchy)
            {
                Deactivate();
                return;
            }

            _anchorTransform = mastAnchor;
            _hasAnchorTransform = true;
            ActivateInternal(mastAnchor.position, flutterPeriod, sortingOrder);
        }

        public void ActivateAt(Vector3 mastWorldPosition, float flutterPeriod = DefaultFlutterPeriod, int sortingOrder = BaseSortingOrder)
        {
            _anchorTransform = null;
            _hasAnchorTransform = false;
            ActivateInternal(mastWorldPosition, flutterPeriod, sortingOrder);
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
            DestroySpriteAndTexture(ref s_pennantSprite);
            DestroySpriteAndTexture(ref s_wakeGlintSprite);
            DestroySpriteAndTexture(ref s_spraySparkleSprite);
        }

        private void ActivateInternal(Vector3 worldPos, float flutterPeriod, int sortingOrder)
        {
            EnsureRenderers();

            _anchorWorldPosition = QuantizePosition(worldPos);
            _flutterPeriod = Mathf.Max(0.4f, flutterPeriod);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _pennantRenderer != null &&
                _wakeGlintRenderers.Count == WakeGlintCount && _spraySparkleRenderers.Count == SpraySparkleCount)
            {
                return;
            }

            _wakeGlintRenderers.Clear();
            _spraySparkleRenderers.Clear();

            EnsureCachedSprites();

            _pennantRenderer = CreateChildRenderer("SailboatMastheadPennant", s_pennantSprite);

            for (int i = 0; i < WakeGlintCount; i++)
            {
                _wakeGlintRenderers.Add(CreateChildRenderer($"SailboatWakeGlint_{i}", s_wakeGlintSprite));
            }

            for (int i = 0; i < SpraySparkleCount; i++)
            {
                _spraySparkleRenderers.Add(CreateChildRenderer($"SailboatSpraySparkle_{i}", s_spraySparkleSprite));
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
            float breezeRad = (elapsed / _flutterPeriod) * Mathf.PI * 2f;

            // 1. Fluttering cerulean-gold pennant at masthead apex
            if (_pennantRenderer != null)
            {
                float flutterAngle = Mathf.Sin(breezeRad * 2f) * 6.5f;
                float stretchX = 0.94f + 0.10f * Mathf.Cos(breezeRad * 2f);
                _pennantRenderer.transform.position = _anchorWorldPosition;
                _pennantRenderer.transform.rotation = Quaternion.Euler(0f, 0f, flutterAngle);
                _pennantRenderer.transform.localScale = new Vector3(stretchX, 1f, 1f);
                _pennantRenderer.sortingOrder = _sortingOrder + WakeGlintCount + 1;
                _pennantRenderer.color = new Color(1.00f, 0.98f, 0.94f, 0.96f);
                _pennantRenderer.enabled = true;
            }

            // 2. Three undulating sunlit waterline wake glints below the mast
            for (int i = 0; i < _wakeGlintRenderers.Count; i++)
            {
                var sr = _wakeGlintRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float waveT = breezeRad + i * 2.1f;
                float offsetX = ((i - 1) * 7f + Mathf.Sin(waveT) * 2f) * PixelStep;
                float offsetY = (-16f - i * 1.5f + Mathf.Cos(waveT) * 0.8f) * PixelStep;
                float alpha = 0.42f + 0.30f * (0.5f + 0.5f * Mathf.Sin(waveT));

                sr.transform.position = QuantizePosition(_anchorWorldPosition + new Vector3(offsetX, offsetY, 0f));
                sr.transform.localScale = new Vector3(0.85f + 0.25f * Mathf.Sin(waveT), 1f, 1f);
                sr.sortingOrder = _sortingOrder + i;
                sr.color = new Color(0.84f, 0.96f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 3. Three pale-aqua sea-spray sparkles catching sunlight off the bow
            for (int i = 0; i < _spraySparkleRenderers.Count; i++)
            {
                var sr = _spraySparkleRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float sparkT = ((elapsed * (0.48f + i * 0.07f)) + i * 0.33f) % 1f;
                float offsetX = (6f + i * 3.5f + sparkT * 4f) * PixelStep;
                float offsetY = (-14f + Mathf.Sin(sparkT * Mathf.PI) * 5f) * PixelStep;
                float alpha = Mathf.Sin(sparkT * Mathf.PI) * 0.82f;

                sr.transform.position = QuantizePosition(_anchorWorldPosition + new Vector3(offsetX, offsetY, 0f));
                sr.transform.localScale = Vector3.one;
                sr.sortingOrder = _sortingOrder + WakeGlintCount + 2 + i;
                sr.color = new Color(0.92f, 0.99f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_pennantRenderer != null)
            {
                _pennantRenderer.enabled = enabledState;
            }

            for (int i = 0; i < _wakeGlintRenderers.Count; i++)
            {
                if (_wakeGlintRenderers[i] != null)
                {
                    _wakeGlintRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _spraySparkleRenderers.Count; i++)
            {
                if (_spraySparkleRenderers[i] != null)
                {
                    _spraySparkleRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_pennantSprite == null)
            {
                s_pennantSprite = BuildPennantSprite();
            }

            if (s_wakeGlintSprite == null)
            {
                s_wakeGlintSprite = BuildWakeGlintSprite();
            }

            if (s_spraySparkleSprite == null)
            {
                s_spraySparkleSprite = BuildSpraySparkleSprite();
            }
        }

        private static Sprite BuildPennantSprite()
        {
            const int w = 12;
            const int h = 5;
            var tex = CreatePointTexture(w, h);
            var clear = new Color32(0, 0, 0, 0);
            var cerulean = new Color32(52, 134, 208, 255);
            var goldTrim = new Color32(248, 208, 96, 255);

            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 0; x < w; x++)
            {
                int halfSpan = x < 4 ? 2 : (x < 8 ? 1 : 0);
                for (int y = 2 - halfSpan; y <= 2 + halfSpan; y++)
                {
                    pixels[y * w + x] = (x == 0 || y == 2) ? goldTrim : cerulean;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.0f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildWakeGlintSprite()
        {
            const int w = 8;
            const int h = 2;
            var tex = CreatePointTexture(w, h);
            var pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Sin(nx * Mathf.PI) * (y == 1 ? 235f : 130f));
                    pixels[y * w + x] = new Color32(226, 248, 255, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildSpraySparkleSprite()
        {
            const int size = 3;
            var tex = CreatePointTexture(size, size);
            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(246, 254, 255, 245);
            var rim = new Color32(158, 228, 250, 160);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * size + 1] = core;
            pixels[0 * size + 1] = rim;
            pixels[2 * size + 1] = rim;
            pixels[1 * size + 0] = rim;
            pixels[1 * size + 2] = rim;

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
