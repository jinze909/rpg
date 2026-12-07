using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D combat visual effect for crimson bloodmoon crescent reaps:
    /// renders a sweeping pixel-art crimson-vermilion crescent slash, a sharp ruby impact cross-glint,
    /// and 5 scattering crimson-gold ember sparks trailing along the arc quantized to the 1/16 pixel
    /// grid (FilterMode.Point). Dormant until triggered; zero scene-wide Renderer scans; zero IMGUI;
    /// automatically deactivates if a followed target anchor Transform is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatCrimsonCrescentReapOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.54f;
        public const int TrailSparkCount = 5;
        private const int DefaultSortingOrder = 52;

        private static RpgLiveCombatCrimsonCrescentReapOverhaul s_instance;
        private static Texture2D s_crescentTexture;
        private static Sprite s_crescentSprite;
        private static Texture2D s_crossGlintTexture;
        private static Sprite s_crossGlintSprite;
        private static Texture2D s_sparkTexture;
        private static Sprite s_sparkSprite;

        private SpriteRenderer _crescentRenderer;
        private SpriteRenderer _crossGlintRenderer;
        private SpriteRenderer[] _sparkRenderers;
        private Vector2[] _sparkVectors;

        private Transform _followTarget;
        private bool _hasFollowTarget;
        private Vector3 _originWorld;
        private float _facingSign = 1f;
        private float _elapsedSeconds;
        private float _activeDurationSeconds;
        private bool _isEffectActive;

        public static RpgLiveCombatCrimsonCrescentReapOverhaul Instance => s_instance;
        public bool IsEffectActive => _isEffectActive;
        public float ElapsedSeconds => _elapsedSeconds;
        public float ActiveDurationSeconds => _activeDurationSeconds;
        public SpriteRenderer CrescentRenderer => _crescentRenderer;
        public SpriteRenderer CrossGlintRenderer => _crossGlintRenderer;
        public int TrailSparkRendererCount => _sparkRenderers != null ? _sparkRenderers.Length : 0;

        public SpriteRenderer GetTrailSparkRenderer(int index)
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            EnsureLiveInstance();
        }

        public static RpgLiveCombatCrimsonCrescentReapOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveCombatCrimsonCrescentReapOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatCrimsonCrescentReapOverhaul>();
            return s_instance;
        }

        public static void TriggerGlobal(
            Vector3 worldOrigin,
            float slashDirectionX = 1f,
            float durationSeconds = DefaultDurationSeconds)
        {
            EnsureLiveInstance().TriggerCrescentReap(worldOrigin, slashDirectionX, durationSeconds);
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
            if (!_isEffectActive)
            {
                return;
            }

            AdvanceEffect(Time.deltaTime);
        }

        public void TriggerOnTransform(
            Transform target,
            float slashDirectionX = 1f,
            float durationSeconds = DefaultDurationSeconds)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                DeactivateEffect();
                return;
            }

            _followTarget = target;
            _hasFollowTarget = true;
            TriggerInternal(target.position, slashDirectionX, durationSeconds);
        }

        public void TriggerCrescentReap(
            Vector3 worldOrigin,
            float slashDirectionX = 1f,
            float durationSeconds = DefaultDurationSeconds)
        {
            _followTarget = null;
            _hasFollowTarget = false;
            TriggerInternal(worldOrigin, slashDirectionX, durationSeconds);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isEffectActive)
            {
                return;
            }

            if (_hasFollowTarget)
            {
                if (_followTarget == null || !_followTarget.gameObject.activeInHierarchy)
                {
                    DeactivateEffect();
                    return;
                }

                _originWorld = SnapToPixelGrid(_followTarget.position);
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
            _followTarget = null;
            _hasFollowTarget = false;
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
            DestroyObjectSafe(ref s_crescentSprite);
            DestroyObjectSafe(ref s_crescentTexture);
            DestroyObjectSafe(ref s_crossGlintSprite);
            DestroyObjectSafe(ref s_crossGlintTexture);
            DestroyObjectSafe(ref s_sparkSprite);
            DestroyObjectSafe(ref s_sparkTexture);
        }

        private void TriggerInternal(Vector3 worldOrigin, float slashDirectionX, float durationSeconds)
        {
            EnsureVisuals();

            _originWorld = SnapToPixelGrid(worldOrigin);
            _facingSign = slashDirectionX < 0f ? -1f : 1f;
            _activeDurationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isEffectActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(0f);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_crescentRenderer == null)
            {
                var crescentObj = new GameObject("CrimsonCrescentSlash");
                crescentObj.transform.SetParent(transform, false);
                _crescentRenderer = crescentObj.AddComponent<SpriteRenderer>();
                _crescentRenderer.sortingOrder = DefaultSortingOrder;
                _crescentRenderer.enabled = false;
            }

            _crescentRenderer.sprite = s_crescentSprite;

            if (_crossGlintRenderer == null)
            {
                var glintObj = new GameObject("RubyImpactCrossGlint");
                glintObj.transform.SetParent(transform, false);
                _crossGlintRenderer = glintObj.AddComponent<SpriteRenderer>();
                _crossGlintRenderer.sortingOrder = DefaultSortingOrder + 1;
                _crossGlintRenderer.enabled = false;
            }

            _crossGlintRenderer.sprite = s_crossGlintSprite;

            if (_sparkRenderers == null || _sparkRenderers.Length != TrailSparkCount)
            {
                _sparkRenderers = new SpriteRenderer[TrailSparkCount];
                _sparkVectors = new Vector2[TrailSparkCount];

                for (int i = 0; i < TrailSparkCount; i++)
                {
                    var sparkObj = new GameObject("CrimsonTrailSpark_" + i);
                    sparkObj.transform.SetParent(transform, false);
                    var renderer = sparkObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _sparkRenderers[i] = renderer;

                    float angleDeg = -56f + (i * 28f);
                    float rad = angleDeg * Mathf.Deg2Rad;
                    _sparkVectors[i] = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                }
            }

            for (int i = 0; i < TrailSparkCount; i++)
            {
                if (_sparkRenderers[i] != null)
                {
                    _sparkRenderers[i].sprite = s_sparkSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_crescentRenderer != null)
            {
                _crescentRenderer.enabled = enabledState;
            }

            if (_crossGlintRenderer != null)
            {
                _crossGlintRenderer.enabled = enabledState;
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
            float fadeOut = t < 0.58f ? 1f : Mathf.Clamp01(1f - ((t - 0.58f) / 0.42f));

            if (_crescentRenderer != null)
            {
                float sweepX = Mathf.Lerp(-0.3125f, 0.375f, easeOut) * _facingSign;
                _crescentRenderer.transform.position = SnapToPixelGrid(new Vector3(
                    _originWorld.x + sweepX,
                    _originWorld.y,
                    _originWorld.z));
                float scale = Mathf.Lerp(0.70f, 1.32f, easeOut);
                _crescentRenderer.transform.localScale = new Vector3(scale * _facingSign, scale, 1f);
                _crescentRenderer.color = new Color(1.00f, 0.34f, 0.42f, 0.95f * fadeOut);
            }

            if (_crossGlintRenderer != null)
            {
                _crossGlintRenderer.transform.position = _originWorld;
                float glintScale = Mathf.Lerp(0.55f, 1.25f, Mathf.Clamp01(t * 2.4f));
                _crossGlintRenderer.transform.localScale = new Vector3(glintScale, glintScale, 1f);
                float glintAlpha = t < 0.42f ? Mathf.Clamp01(1f - (t / 0.42f)) : 0f;
                _crossGlintRenderer.color = new Color(1.00f, 0.88f, 0.78f, 0.96f * glintAlpha);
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

                    Vector2 dir = _sparkVectors[i];
                    float dist = Mathf.Lerp(0.125f, 0.9375f, easeOut);
                    Vector3 sparkWorld = new Vector3(
                        _originWorld.x + (dir.x * dist * _facingSign),
                        _originWorld.y + (dir.y * dist),
                        _originWorld.z);
                    renderer.transform.position = SnapToPixelGrid(sparkWorld);

                    float twinkle = 0.65f + (0.35f * Mathf.Sin((t * 16f) + (i * 1.15f)));
                    renderer.color = (i % 2 == 0)
                        ? new Color(1.00f, 0.42f, 0.46f, 0.95f * fadeOut * twinkle)
                        : new Color(1.00f, 0.86f, 0.56f, 0.95f * fadeOut * twinkle);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_crescentSprite == null || s_crescentTexture == null)
            {
                s_crescentTexture = BuildCrescentTexture();
                s_crescentSprite = Sprite.Create(
                    s_crescentTexture,
                    new Rect(0, 0, s_crescentTexture.width, s_crescentTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_crossGlintSprite == null || s_crossGlintTexture == null)
            {
                s_crossGlintTexture = BuildCrossGlintTexture();
                s_crossGlintSprite = Sprite.Create(
                    s_crossGlintTexture,
                    new Rect(0, 0, s_crossGlintTexture.width, s_crossGlintTexture.height),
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

        private static Texture2D BuildCrescentTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var brightEdge = new Color32(255, 224, 214, 255);
            var crimsonMid = new Color32(238, 66, 86, 240);
            var deepRuby = new Color32(168, 28, 48, 200);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float outerCx = 9.5f;
            float innerCx = 7.0f;
            float cy = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float odx = x - outerCx;
                    float idx = x - innerCx;
                    float dy = y - cy;
                    float outerDist = Mathf.Sqrt((odx * odx) + (dy * dy));
                    float innerDist = Mathf.Sqrt((idx * idx) + (dy * dy));

                    if (outerDist <= 11.0f && innerDist >= 7.6f && x >= 7)
                    {
                        if (outerDist >= 9.6f)
                        {
                            pixels[(y * size) + x] = brightEdge;
                        }
                        else if (outerDist >= 8.2f)
                        {
                            pixels[(y * size) + x] = crimsonMid;
                        }
                        else
                        {
                            pixels[(y * size) + x] = deepRuby;
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildCrossGlintTexture()
        {
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 248, 240, 255);
            var ray = new Color32(255, 118, 126, 220);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - center);
                    float dy = Mathf.Abs(y - center);
                    if ((dx + dy) <= 2.2f)
                    {
                        pixels[(y * size) + x] = core;
                    }
                    else if ((dx <= 0.9f && dy <= 6.5f) || (dy <= 0.9f && dx <= 6.5f))
                    {
                        pixels[(y * size) + x] = ray;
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
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var bright = new Color32(255, 244, 214, 255);
            var rim = new Color32(255, 112, 118, 210);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 1.0f)
                    {
                        pixels[(y * size) + x] = bright;
                    }
                    else if (manhattan <= 2.0f)
                    {
                        pixels[(y * size) + x] = rim;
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
