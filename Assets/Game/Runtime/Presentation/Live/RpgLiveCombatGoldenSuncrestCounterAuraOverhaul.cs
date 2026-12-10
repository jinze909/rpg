using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D combat visual effect for golden suncrest resonant counter-auras:
    /// renders a radiant pixel-art 8-ray golden suncrest ring, an inner ivory resonance halo, and
    /// 6 rising spiraling golden counter-spark motes quantized to the 1/16 pixel grid (FilterMode.Point).
    /// Dormant until triggered; zero scene-wide Renderer scans; zero legacy IMGUI.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatGoldenSuncrestCounterAuraOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.64f;
        public const int CounterSparkCount = 6;
        private const int DefaultSortingOrder = 50;

        private static RpgLiveCombatGoldenSuncrestCounterAuraOverhaul s_instance;
        private static Texture2D s_suncrestTexture;
        private static Sprite s_suncrestSprite;
        private static Texture2D s_haloTexture;
        private static Sprite s_haloSprite;
        private static Texture2D s_sparkTexture;
        private static Sprite s_sparkSprite;

        private SpriteRenderer _suncrestRenderer;
        private SpriteRenderer _haloRenderer;
        private SpriteRenderer[] _sparkRenderers;

        private Transform _targetAnchor;
        private bool _hasTargetAnchor;
        private Vector3 _originWorld;
        private float _elapsedSeconds;
        private float _activeDurationSeconds;
        private bool _isEffectActive;

        public static RpgLiveCombatGoldenSuncrestCounterAuraOverhaul Instance =>
            RpgLazyEffectHost.CanCreate ? EnsureLiveInstance() : s_instance;
        public bool IsEffectActive => _isEffectActive;
        public float ElapsedSeconds => _elapsedSeconds;
        public float ActiveDurationSeconds => _activeDurationSeconds;
        public Transform TargetAnchor => _targetAnchor;
        public SpriteRenderer SuncrestRenderer => _suncrestRenderer;
        public SpriteRenderer HaloRenderer => _haloRenderer;
        public int CounterSparkRendererCount => _sparkRenderers != null ? _sparkRenderers.Length : 0;

        public SpriteRenderer GetCounterSparkRenderer(int index)
        {
            if (_sparkRenderers == null || index < 0 || index >= _sparkRenderers.Length)
            {
                return null;
            }

            return _sparkRenderers[index];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        public static RpgLiveCombatGoldenSuncrestCounterAuraOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            if (!RpgLazyEffectHost.CanCreate)
            {
                return null;
            }

            var host = new GameObject("RpgLiveCombatGoldenSuncrestCounterAuraOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();
            return s_instance;
        }

        public static void TriggerGlobal(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
        {
            var instance = EnsureLiveInstance();
            if (instance != null)
            {
                instance.TriggerCounterAura(worldOrigin, durationSeconds);
            }
        }

        public static void TriggerGlobalOnTransform(Transform target, float durationSeconds = DefaultDurationSeconds)
        {
            var instance = EnsureLiveInstance();
            if (instance != null)
            {
                instance.TriggerOnTransform(target, durationSeconds);
            }
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }

                return;
            }

            s_instance = this;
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
            if (!_isEffectActive)
            {
                return;
            }

            AdvanceEffect(Time.deltaTime);
        }

        public void TriggerCounterAura(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureVisuals();

            _targetAnchor = null;
            _hasTargetAnchor = false;
            _originWorld = SnapToPixelGrid(worldOrigin);
            _activeDurationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isEffectActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(0f);
        }

        public void TriggerOnTransform(Transform target, float durationSeconds = DefaultDurationSeconds)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                DeactivateEffect();
                return;
            }

            EnsureVisuals();

            _targetAnchor = target;
            _hasTargetAnchor = true;
            _originWorld = SnapToPixelGrid(target.position);
            _activeDurationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isEffectActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(0f);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isEffectActive)
            {
                return;
            }

            if (_hasTargetAnchor)
            {
                if (_targetAnchor == null || !_targetAnchor.gameObject.activeInHierarchy)
                {
                    DeactivateEffect();
                    return;
                }

                _originWorld = SnapToPixelGrid(_targetAnchor.position);
            }

            if (deltaTime > 0f)
            {
                _elapsedSeconds += deltaTime;
            }

            float normalized = _activeDurationSeconds > 0f
                ? Mathf.Clamp01(_elapsedSeconds / _activeDurationSeconds)
                : 1f;

            if (_elapsedSeconds >= _activeDurationSeconds)
            {
                DeactivateEffect();
                return;
            }

            ApplyFrameState(normalized);
        }

        public void DeactivateEffect()
        {
            _isEffectActive = false;
            _elapsedSeconds = 0f;
            _activeDurationSeconds = 0f;
            _targetAnchor = null;
            _hasTargetAnchor = false;
            SetRenderersEnabled(false);
        }

        public static float SnapScalar(float value)
        {
            return Mathf.Round(value * PixelsPerUnit) / PixelsPerUnit;
        }

        public static Vector3 SnapToPixelGrid(Vector3 position)
        {
            return new Vector3(
                SnapScalar(position.x),
                SnapScalar(position.y),
                position.z);
        }

        public static void ReleaseCachedSprites()
        {
            DestroyObjectSafe(ref s_suncrestSprite);
            DestroyObjectSafe(ref s_suncrestTexture);
            DestroyObjectSafe(ref s_haloSprite);
            DestroyObjectSafe(ref s_haloTexture);
            DestroyObjectSafe(ref s_sparkSprite);
            DestroyObjectSafe(ref s_sparkTexture);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_haloRenderer == null)
            {
                var haloObj = new GameObject("SuncrestResonanceHalo");
                haloObj.transform.SetParent(transform, false);
                _haloRenderer = haloObj.AddComponent<SpriteRenderer>();
                _haloRenderer.sortingOrder = DefaultSortingOrder;
                _haloRenderer.enabled = false;
            }

            _haloRenderer.sprite = s_haloSprite;

            if (_suncrestRenderer == null)
            {
                var crestObj = new GameObject("SuncrestCounterRing");
                crestObj.transform.SetParent(transform, false);
                _suncrestRenderer = crestObj.AddComponent<SpriteRenderer>();
                _suncrestRenderer.sortingOrder = DefaultSortingOrder + 1;
                _suncrestRenderer.enabled = false;
            }

            _suncrestRenderer.sprite = s_suncrestSprite;

            if (_sparkRenderers == null || _sparkRenderers.Length != CounterSparkCount)
            {
                _sparkRenderers = new SpriteRenderer[CounterSparkCount];
                for (int i = 0; i < CounterSparkCount; i++)
                {
                    var sparkObj = new GameObject("SuncrestCounterSpark_" + i);
                    sparkObj.transform.SetParent(transform, false);
                    var renderer = sparkObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _sparkRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < CounterSparkCount; i++)
            {
                if (_sparkRenderers[i] != null)
                {
                    _sparkRenderers[i].sprite = s_sparkSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_haloRenderer != null)
            {
                _haloRenderer.enabled = enabledState;
            }

            if (_suncrestRenderer != null)
            {
                _suncrestRenderer.enabled = enabledState;
            }

            if (_sparkRenderers != null)
            {
                for (int i = 0; i < _sparkRenderers.Length; i++)
                {
                    if (_sparkRenderers[i] != null)
                    {
                        _sparkRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float t)
        {
            float easeOut = 1f - ((1f - t) * (1f - t));
            float fadeOut = t < 0.62f ? 1f : Mathf.Clamp01(1f - ((t - 0.62f) / 0.38f));

            if (_suncrestRenderer != null)
            {
                _suncrestRenderer.transform.position = _originWorld;
                float scale = Mathf.Lerp(0.60f, 1.38f, easeOut);
                _suncrestRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                _suncrestRenderer.color = new Color(1.00f, 0.90f, 0.50f, 0.94f * fadeOut);
            }

            if (_haloRenderer != null)
            {
                _haloRenderer.transform.position = _originWorld;
                float haloScale = Mathf.Lerp(0.80f, 1.55f, easeOut);
                _haloRenderer.transform.localScale = new Vector3(haloScale, haloScale, 1f);
                _haloRenderer.color = new Color(1.00f, 0.96f, 0.80f, 0.56f * fadeOut);
            }

            if (_sparkRenderers != null)
            {
                for (int i = 0; i < _sparkRenderers.Length; i++)
                {
                    var renderer = _sparkRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    float baseAngle = ((i * 60f) * Mathf.Deg2Rad) + (t * 2.1f);
                    float radius = Mathf.Lerp(0.3125f, 0.75f, easeOut);
                    float riseY = easeOut * (0.4375f + (0.0625f * (i % 2)));

                    Vector3 sparkWorld = new Vector3(
                        _originWorld.x + (Mathf.Cos(baseAngle) * radius),
                        _originWorld.y + (Mathf.Sin(baseAngle) * radius * 0.55f) + riseY,
                        _originWorld.z);
                    renderer.transform.position = SnapToPixelGrid(sparkWorld);

                    float twinkle = 0.60f + (0.40f * Mathf.Sin((t * 14f) + (i * 1.15f)));
                    renderer.color = (i % 2 == 0)
                        ? new Color(1.00f, 0.94f, 0.62f, 0.96f * fadeOut * twinkle)
                        : new Color(1.00f, 0.99f, 0.88f, 0.96f * fadeOut * twinkle);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_suncrestSprite == null || s_suncrestTexture == null)
            {
                s_suncrestTexture = BuildSuncrestTexture();
                s_suncrestSprite = Sprite.Create(
                    s_suncrestTexture,
                    new Rect(0, 0, s_suncrestTexture.width, s_suncrestTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_haloSprite == null || s_haloTexture == null)
            {
                s_haloTexture = BuildHaloTexture();
                s_haloSprite = Sprite.Create(
                    s_haloTexture,
                    new Rect(0, 0, s_haloTexture.width, s_haloTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_sparkSprite == null || s_sparkTexture == null)
            {
                s_sparkTexture = BuildSparkTexture();
                s_sparkSprite = Sprite.Create(
                    s_sparkTexture,
                    new Rect(0, 0, s_sparkTexture.width, s_sparkTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildSuncrestTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var ivoryCore = new Color32(255, 252, 232, 255);
            var goldRing = new Color32(250, 214, 108, 240);
            var amberRay = new Color32(236, 174, 68, 220);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - center);
                    float dy = Mathf.Abs(y - center);
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));

                    bool onRing = dist >= 5.8f && dist <= 7.4f;
                    bool onCardinalRay = ((dx <= 1.0f && dy >= 7.0f && dy <= 11.0f)
                        || (dy <= 1.0f && dx >= 7.0f && dx <= 11.0f));
                    bool onDiagRay = Mathf.Abs(dx - dy) <= 1.0f && dist >= 7.2f && dist <= 10.2f;

                    if (onRing)
                    {
                        pixels[(y * size) + x] = dist >= 6.4f && dist <= 7.0f ? ivoryCore : goldRing;
                    }
                    else if (onCardinalRay || onDiagRay)
                    {
                        pixels[(y * size) + x] = amberRay;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildHaloTexture()
        {
            const int size = 20;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float maxRadius = size * 0.48f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));

                    if (dist <= maxRadius)
                    {
                        float falloff = Mathf.Clamp01(1f - (dist / maxRadius));
                        byte alpha = (byte)Mathf.RoundToInt(falloff * falloff * 185f);
                        pixels[(y * size) + x] = new Color32(255, 240, 184, alpha);
                    }
                    else
                    {
                        pixels[(y * size) + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildSparkTexture()
        {
            const int size = 6;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 255, 242, 255);
            var edge = new Color32(252, 218, 120, 215);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 1.2f)
                    {
                        pixels[(y * size) + x] = core;
                    }
                    else if (manhattan <= 2.3f)
                    {
                        pixels[(y * size) + x] = edge;
                    }
                    else
                    {
                        pixels[(y * size) + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyObjectSafe<T>(ref T obj) where T : Object
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }

            obj = null;
        }
    }
}
