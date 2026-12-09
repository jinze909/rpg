using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 136: Live on-screen combat cobalt frost-needle burst visual overhaul.
    /// Renders a pixel-snapped 8-point glacial ice-star impact core, 6 radially darting
    /// cobalt frost needles, and 4 drifting snow-crystal dust motes on frost skill impacts.
    /// Remains completely dormant until explicitly triggered (zero scene-wide renderer scans)
    /// and automatically deactivates if a followed target anchor is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatCobaltFrostNeedleOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const float DefaultDuration = 0.48f;
        public const int NeedleCount = 6;
        public const int SnowMoteCount = 4;

        private const int BaseSortingOrder = 50;

        private static RpgLiveCombatCobaltFrostNeedleOverhaul s_instance;
        private static Sprite s_coreStarSprite;
        private static Sprite s_frostNeedleSprite;
        private static Sprite s_snowMoteSprite;

        private readonly List<SpriteRenderer> _needleRenderers = new List<SpriteRenderer>(NeedleCount);
        private readonly List<SpriteRenderer> _snowMoteRenderers = new List<SpriteRenderer>(SnowMoteCount);

        private SpriteRenderer _coreCrystalRenderer;
        private Transform _targetTransform;
        private bool _hasTargetTransform;
        private Vector3 _originWorld;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _duration = DefaultDuration;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveCombatCobaltFrostNeedleOverhaul Instance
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
        public float NormalizedProgress => _duration > 0f ? Mathf.Clamp01(_elapsed / _duration) : 0f;
        public SpriteRenderer CoreCrystalRenderer => _coreCrystalRenderer;
        public IReadOnlyList<SpriteRenderer> NeedleRenderers => _needleRenderers;
        public IReadOnlyList<SpriteRenderer> SnowMoteRenderers => _snowMoteRenderers;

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

            var host = new GameObject(nameof(RpgLiveCombatCobaltFrostNeedleOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatCobaltFrostNeedleOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying && s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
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

        public void TriggerAtTransform(Transform target, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                Deactivate();
                return;
            }

            _targetTransform = target;
            _hasTargetTransform = true;
            TriggerInternal(target.position, duration, sortingOrder);
        }

        public void TriggerFrostBurst(Vector3 impactWorldPosition, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
        {
            _targetTransform = null;
            _hasTargetTransform = false;
            TriggerInternal(impactWorldPosition, duration, sortingOrder);
        }

        public void StepEffect(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            if (_hasTargetTransform)
            {
                if (_targetTransform == null || !_targetTransform.gameObject.activeInHierarchy)
                {
                    Deactivate();
                    return;
                }

                _originWorld = QuantizePosition(_targetTransform.position);
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            if (_elapsed >= _duration)
            {
                Deactivate();
                return;
            }

            ApplyVisualState(NormalizedProgress);
        }

        public void Deactivate()
        {
            _active = false;
            _elapsed = 0f;
            _targetTransform = null;
            _hasTargetTransform = false;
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
            DestroySpriteAndTexture(ref s_coreStarSprite);
            DestroySpriteAndTexture(ref s_frostNeedleSprite);
            DestroySpriteAndTexture(ref s_snowMoteSprite);
        }

        private void TriggerInternal(Vector3 impactWorldPosition, float duration, int sortingOrder)
        {
            EnsureRenderers();

            _originWorld = QuantizePosition(impactWorldPosition);
            _duration = Mathf.Max(0.10f, duration);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _coreCrystalRenderer != null &&
                _needleRenderers.Count == NeedleCount && _snowMoteRenderers.Count == SnowMoteCount)
            {
                return;
            }

            _needleRenderers.Clear();
            _snowMoteRenderers.Clear();

            EnsureCachedSprites();

            _coreCrystalRenderer = CreateChildRenderer("CobaltFrostStarCore", s_coreStarSprite);

            for (int i = 0; i < NeedleCount; i++)
            {
                _needleRenderers.Add(CreateChildRenderer($"CobaltFrostNeedle_{i}", s_frostNeedleSprite));
            }

            for (int i = 0; i < SnowMoteCount; i++)
            {
                _snowMoteRenderers.Add(CreateChildRenderer($"CobaltSnowMote_{i}", s_snowMoteSprite));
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

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.2f);

            // 1. Crisp 8-point glacial star flash at impact center
            if (_coreCrystalRenderer != null)
            {
                float coreScale = Mathf.Lerp(0.75f, 1.30f, easeOut);
                float coreAlpha = Mathf.Clamp01(1f - Mathf.Pow(t, 1.4f)) * 0.94f;

                _coreCrystalRenderer.transform.position = _originWorld;
                _coreCrystalRenderer.transform.rotation = Quaternion.Euler(0f, 0f, t * 22f);
                _coreCrystalRenderer.transform.localScale = new Vector3(coreScale, coreScale, 1f);
                _coreCrystalRenderer.sortingOrder = _sortingOrder;
                _coreCrystalRenderer.color = new Color(0.84f, 0.96f, 1.00f, coreAlpha);
                _coreCrystalRenderer.enabled = coreAlpha > 0.01f;
            }

            // 2. Six cobalt frost needles darting radially along 60-degree spokes
            float needleDist = Mathf.Lerp(3f, 19f, easeOut) * PixelStep;
            for (int i = 0; i < _needleRenderers.Count; i++)
            {
                var sr = _needleRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float angleDeg = i * (360f / NeedleCount) + 15f;
                float angleRad = angleDeg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(angleRad), Mathf.Sin(angleRad), 0f);
                float alpha = Mathf.Clamp01(1f - Mathf.Pow(t, 1.6f)) * 0.92f;

                sr.transform.position = QuantizePosition(_originWorld + dir * needleDist);
                sr.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);
                sr.transform.localScale = new Vector3(Mathf.Lerp(0.85f, 1.25f, easeOut), 1f, 1f);
                sr.sortingOrder = _sortingOrder + 1 + i;
                sr.color = new Color(0.46f, 0.84f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 3. Four pale snow-crystal motes settling softly downward
            for (int i = 0; i < _snowMoteRenderers.Count; i++)
            {
                var sr = _snowMoteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float side = (i % 2 == 0) ? 1f : -1f;
                float offsetX = side * (4f + i * 2.5f + t * 4f) * PixelStep;
                float offsetY = (5f - t * (7f + i * 1.5f)) * PixelStep;
                float alpha = Mathf.Clamp01(1f - t) * 0.78f;

                sr.transform.position = QuantizePosition(_originWorld + new Vector3(offsetX, offsetY, 0f));
                sr.transform.localScale = Vector3.one;
                sr.sortingOrder = _sortingOrder + 1 + NeedleCount + i;
                sr.color = new Color(0.90f, 0.97f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_coreCrystalRenderer != null)
            {
                _coreCrystalRenderer.enabled = enabledState;
            }

            for (int i = 0; i < _needleRenderers.Count; i++)
            {
                if (_needleRenderers[i] != null)
                {
                    _needleRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _snowMoteRenderers.Count; i++)
            {
                if (_snowMoteRenderers[i] != null)
                {
                    _snowMoteRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_coreStarSprite == null)
            {
                s_coreStarSprite = BuildCoreStarSprite();
            }

            if (s_frostNeedleSprite == null)
            {
                s_frostNeedleSprite = BuildFrostNeedleSprite();
            }

            if (s_snowMoteSprite == null)
            {
                s_snowMoteSprite = BuildSnowMoteSprite();
            }
        }

        private static Sprite BuildCoreStarSprite()
        {
            const int size = 11;
            var tex = CreatePointTexture(size, size);
            var pixels = new Color32[size * size];
            int mid = size / 2;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Abs(x - mid);
                    int dy = Mathf.Abs(y - mid);
                    bool axis = dx == 0 || dy == 0;
                    bool diag = dx == dy && dx <= 3;

                    if (dx <= 1 && dy <= 1)
                    {
                        pixels[y * size + x] = new Color32(246, 253, 255, 255);
                    }
                    else if (axis && (dx + dy) <= 5)
                    {
                        pixels[y * size + x] = new Color32(138, 218, 255, 235);
                    }
                    else if (diag)
                    {
                        pixels[y * size + x] = new Color32(82, 168, 246, 195);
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

        private static Sprite BuildFrostNeedleSprite()
        {
            const int w = 10;
            const int h = 3;
            var tex = CreatePointTexture(w, h);
            var clear = new Color32(0, 0, 0, 0);
            var tip = new Color32(242, 252, 255, 255);
            var mid = new Color32(118, 206, 255, 235);
            var tail = new Color32(62, 134, 224, 155);

            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 0; x < w; x++)
            {
                Color32 c = x >= 7 ? tip : (x >= 3 ? mid : tail);
                pixels[1 * w + x] = c;
                if (x >= 3 && x <= 7)
                {
                    pixels[0 * w + x] = tail;
                    pixels[2 * w + x] = tail;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildSnowMoteSprite()
        {
            const int size = 3;
            var tex = CreatePointTexture(size, size);
            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(244, 252, 255, 240);
            var rim = new Color32(154, 222, 255, 165);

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
