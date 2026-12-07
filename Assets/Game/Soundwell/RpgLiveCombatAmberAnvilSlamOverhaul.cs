using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D combat visual effect for amber resonance shock-anvil slams:
    /// renders a heavy pixel-art molten-amber ground shockwave ring, a bright forged-gold strike
    /// flash core, and 6 arcing iron-amber forge sparks quantized to the 1/16 pixel grid (FilterMode.Point).
    /// Dormant until triggered; zero scene-wide Renderer scans; zero legacy IMGUI; automatically
    /// deactivates if a followed target anchor Transform is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatAmberAnvilSlamOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.58f;
        public const int ForgeSparkCount = 6;
        private const int DefaultSortingOrder = 54;

        private static RpgLiveCombatAmberAnvilSlamOverhaul s_instance;
        private static Texture2D s_shockwaveTexture;
        private static Sprite s_shockwaveSprite;
        private static Texture2D s_strikeFlashTexture;
        private static Sprite s_strikeFlashSprite;
        private static Texture2D s_sparkTexture;
        private static Sprite s_sparkSprite;

        private SpriteRenderer _shockwaveRenderer;
        private SpriteRenderer _strikeFlashRenderer;
        private SpriteRenderer[] _sparkRenderers;
        private Vector2[] _sparkDirections;

        private Transform _followTarget;
        private bool _hasFollowTarget;
        private Vector3 _originWorld;
        private float _elapsedSeconds;
        private float _activeDurationSeconds;
        private bool _isEffectActive;

        public static RpgLiveCombatAmberAnvilSlamOverhaul Instance => s_instance;
        public bool IsEffectActive => _isEffectActive;
        public float ElapsedSeconds => _elapsedSeconds;
        public float ActiveDurationSeconds => _activeDurationSeconds;
        public SpriteRenderer ShockwaveRenderer => _shockwaveRenderer;
        public SpriteRenderer StrikeFlashRenderer => _strikeFlashRenderer;
        public int ForgeSparkRendererCount => _sparkRenderers != null ? _sparkRenderers.Length : 0;

        public SpriteRenderer GetForgeSparkRenderer(int index)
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

        public static RpgLiveCombatAmberAnvilSlamOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveCombatAmberAnvilSlamOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatAmberAnvilSlamOverhaul>();
            return s_instance;
        }

        public static void TriggerGlobal(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureLiveInstance().TriggerAnvilSlam(worldOrigin, durationSeconds);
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

        public void TriggerOnTransform(Transform target, float durationSeconds = DefaultDurationSeconds)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                DeactivateEffect();
                return;
            }

            _followTarget = target;
            _hasFollowTarget = true;
            TriggerInternal(target.position, durationSeconds);
        }

        public void TriggerAnvilSlam(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
        {
            _followTarget = null;
            _hasFollowTarget = false;
            TriggerInternal(worldOrigin, durationSeconds);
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
            DestroyObjectSafe(ref s_shockwaveSprite);
            DestroyObjectSafe(ref s_shockwaveTexture);
            DestroyObjectSafe(ref s_strikeFlashSprite);
            DestroyObjectSafe(ref s_strikeFlashTexture);
            DestroyObjectSafe(ref s_sparkSprite);
            DestroyObjectSafe(ref s_sparkTexture);
        }

        private void TriggerInternal(Vector3 worldOrigin, float durationSeconds)
        {
            EnsureVisuals();

            _originWorld = SnapToPixelGrid(worldOrigin);
            _activeDurationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isEffectActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(0f);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_shockwaveRenderer == null)
            {
                var waveObj = new GameObject("AnvilAmberShockwave");
                waveObj.transform.SetParent(transform, false);
                _shockwaveRenderer = waveObj.AddComponent<SpriteRenderer>();
                _shockwaveRenderer.sortingOrder = DefaultSortingOrder;
                _shockwaveRenderer.enabled = false;
            }

            _shockwaveRenderer.sprite = s_shockwaveSprite;

            if (_strikeFlashRenderer == null)
            {
                var flashObj = new GameObject("AnvilForgeFlash");
                flashObj.transform.SetParent(transform, false);
                _strikeFlashRenderer = flashObj.AddComponent<SpriteRenderer>();
                _strikeFlashRenderer.sortingOrder = DefaultSortingOrder + 1;
                _strikeFlashRenderer.enabled = false;
            }

            _strikeFlashRenderer.sprite = s_strikeFlashSprite;

            if (_sparkRenderers == null || _sparkRenderers.Length != ForgeSparkCount)
            {
                _sparkRenderers = new SpriteRenderer[ForgeSparkCount];
                _sparkDirections = new Vector2[ForgeSparkCount];

                for (int i = 0; i < ForgeSparkCount; i++)
                {
                    var sparkObj = new GameObject("AnvilForgeSpark_" + i);
                    sparkObj.transform.SetParent(transform, false);
                    var renderer = sparkObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _sparkRenderers[i] = renderer;

                    float angleRad = ((i * 60f) + 25f) * Mathf.Deg2Rad;
                    _sparkDirections[i] = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
                }
            }

            for (int i = 0; i < ForgeSparkCount; i++)
            {
                if (_sparkRenderers[i] != null)
                {
                    _sparkRenderers[i].sprite = s_sparkSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_shockwaveRenderer != null)
            {
                _shockwaveRenderer.enabled = enabledState;
            }

            if (_strikeFlashRenderer != null)
            {
                _strikeFlashRenderer.enabled = enabledState;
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

            if (_shockwaveRenderer != null)
            {
                _shockwaveRenderer.transform.position = _originWorld;
                float scale = Mathf.Lerp(0.55f, 1.50f, easeOut);
                _shockwaveRenderer.transform.localScale = new Vector3(scale, scale * 0.62f, 1f);
                _shockwaveRenderer.color = new Color(1.00f, 0.72f, 0.28f, 0.92f * fadeOut);
            }

            if (_strikeFlashRenderer != null)
            {
                _strikeFlashRenderer.transform.position = _originWorld;
                float flashScale = Mathf.Lerp(0.50f, 1.20f, Mathf.Clamp01(t * 2.3f));
                _strikeFlashRenderer.transform.localScale = new Vector3(flashScale, flashScale, 1f);
                float flashAlpha = t < 0.44f ? Mathf.Clamp01(1f - (t / 0.44f)) : 0f;
                _strikeFlashRenderer.color = new Color(1.00f, 0.95f, 0.74f, 0.96f * flashAlpha);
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

                    Vector2 dir = _sparkDirections[i];
                    float dist = Mathf.Lerp(0.125f, 0.875f + (0.0625f * (i % 2)), easeOut);
                    float arcY = Mathf.Sin(t * Mathf.PI) * (0.375f + (0.0625f * (i % 2)));
                    Vector3 sparkWorld = new Vector3(
                        _originWorld.x + (dir.x * dist),
                        _originWorld.y + (dir.y * dist * 0.45f) + arcY,
                        _originWorld.z);
                    renderer.transform.position = SnapToPixelGrid(sparkWorld);

                    float twinkle = 0.65f + (0.35f * Mathf.Sin((t * 15f) + (i * 1.1f)));
                    renderer.color = (i % 2 == 0)
                        ? new Color(1.00f, 0.86f, 0.40f, 0.95f * fadeOut * twinkle)
                        : new Color(1.00f, 0.56f, 0.22f, 0.95f * fadeOut * twinkle);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_shockwaveSprite == null || s_shockwaveTexture == null)
            {
                s_shockwaveTexture = BuildShockwaveTexture();
                s_shockwaveSprite = Sprite.Create(
                    s_shockwaveTexture,
                    new Rect(0, 0, s_shockwaveTexture.width, s_shockwaveTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_strikeFlashSprite == null || s_strikeFlashTexture == null)
            {
                s_strikeFlashTexture = BuildStrikeFlashTexture();
                s_strikeFlashSprite = Sprite.Create(
                    s_strikeFlashTexture,
                    new Rect(0, 0, s_strikeFlashTexture.width, s_strikeFlashTexture.height),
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

        private static Texture2D BuildShockwaveTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var moltenEdge = new Color32(255, 220, 128, 250);
            var amberBand = new Color32(238, 138, 44, 215);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));

                    if (dist >= 8.6f && dist <= 10.6f)
                    {
                        pixels[(y * size) + x] = moltenEdge;
                    }
                    else if (dist >= 6.8f && dist < 8.6f)
                    {
                        pixels[(y * size) + x] = amberBand;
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

        private static Texture2D BuildStrikeFlashTexture()
        {
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 252, 224, 255);
            var rim = new Color32(252, 184, 72, 220);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 2.6f)
                    {
                        pixels[(y * size) + x] = core;
                    }
                    else if (manhattan <= 5.4f)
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

        private static Texture2D BuildSparkTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 248, 210, 255);
            var rim = new Color32(252, 152, 54, 215);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 1.0f)
                    {
                        pixels[(y * size) + x] = core;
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
