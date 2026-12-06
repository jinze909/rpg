using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D combat visual effect for starlight meteor shard impacts:
    /// renders a crisp pixel-art diagonal comet streak, an expanding 4-point celestial starburst
    /// crest, and 6 radially scattering prismatic starlight shard motes quantized to the 1/16 pixel grid.
    /// Dormant until triggered; zero scene-wide Renderer scans; zero legacy IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatStarlightMeteorShardOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.62f;
        public const int ShardCount = 6;
        private const int DefaultSortingOrder = 48;

        private static RpgLiveCombatStarlightMeteorShardOverhaul s_instance;
        private static Texture2D s_crestTexture;
        private static Sprite s_crestSprite;
        private static Texture2D s_streakTexture;
        private static Sprite s_streakSprite;
        private static Texture2D s_shardTexture;
        private static Sprite s_shardSprite;

        private SpriteRenderer _crestRenderer;
        private SpriteRenderer _streakRenderer;
        private SpriteRenderer[] _shardRenderers;
        private Vector2[] _shardDirections;

        private Vector3 _originWorld;
        private float _elapsedSeconds;
        private float _activeDurationSeconds;
        private bool _isEffectActive;

        public static RpgLiveCombatStarlightMeteorShardOverhaul Instance => s_instance;
        public bool IsEffectActive => _isEffectActive;
        public float ElapsedSeconds => _elapsedSeconds;
        public float ActiveDurationSeconds => _activeDurationSeconds;
        public SpriteRenderer CrestRenderer => _crestRenderer;
        public SpriteRenderer StreakRenderer => _streakRenderer;
        public int ShardRendererCount => _shardRenderers != null ? _shardRenderers.Length : 0;

        public SpriteRenderer GetShardRenderer(int index)
        {
            if (_shardRenderers == null || index < 0 || index >= _shardRenderers.Length)
            {
                return null;
            }

            return _shardRenderers[index];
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

        public static RpgLiveCombatStarlightMeteorShardOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveCombatStarlightMeteorShardOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatStarlightMeteorShardOverhaul>();
            return s_instance;
        }

        public static void TriggerGlobal(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureLiveInstance().TriggerMeteorImpact(worldOrigin, durationSeconds);
        }

        private void Awake()
        {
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

        public void TriggerMeteorImpact(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureVisuals();

            _originWorld = SnapToPixelGrid(worldOrigin);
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
            DestroyObjectSafe(ref s_crestSprite);
            DestroyObjectSafe(ref s_crestTexture);
            DestroyObjectSafe(ref s_streakSprite);
            DestroyObjectSafe(ref s_streakTexture);
            DestroyObjectSafe(ref s_shardSprite);
            DestroyObjectSafe(ref s_shardTexture);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_crestRenderer == null)
            {
                var crestObj = new GameObject("StarlightCrest");
                crestObj.transform.SetParent(transform, false);
                _crestRenderer = crestObj.AddComponent<SpriteRenderer>();
                _crestRenderer.sortingOrder = DefaultSortingOrder;
                _crestRenderer.enabled = false;
            }

            _crestRenderer.sprite = s_crestSprite;

            if (_streakRenderer == null)
            {
                var streakObj = new GameObject("MeteorStreak");
                streakObj.transform.SetParent(transform, false);
                _streakRenderer = streakObj.AddComponent<SpriteRenderer>();
                _streakRenderer.sortingOrder = DefaultSortingOrder + 1;
                _streakRenderer.enabled = false;
            }

            _streakRenderer.sprite = s_streakSprite;

            if (_shardRenderers == null || _shardRenderers.Length != ShardCount)
            {
                _shardRenderers = new SpriteRenderer[ShardCount];
                _shardDirections = new Vector2[ShardCount];

                for (int i = 0; i < ShardCount; i++)
                {
                    var shardObj = new GameObject("MeteorShard_" + i);
                    shardObj.transform.SetParent(transform, false);
                    var renderer = shardObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _shardRenderers[i] = renderer;

                    float angleRad = ((i * 60f) + 18f) * Mathf.Deg2Rad;
                    _shardDirections[i] = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
                }
            }

            for (int i = 0; i < ShardCount; i++)
            {
                if (_shardRenderers[i] != null)
                {
                    _shardRenderers[i].sprite = s_shardSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_crestRenderer != null)
            {
                _crestRenderer.enabled = enabledState;
            }

            if (_streakRenderer != null)
            {
                _streakRenderer.enabled = enabledState;
            }

            if (_shardRenderers != null)
            {
                for (int i = 0; i < _shardRenderers.Length; i++)
                {
                    if (_shardRenderers[i] != null)
                    {
                        _shardRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float t)
        {
            float easeOut = 1f - ((1f - t) * (1f - t));
            float fadeOut = t < 0.65f ? 1f : Mathf.Clamp01(1f - ((t - 0.65f) / 0.35f));

            if (_crestRenderer != null)
            {
                _crestRenderer.transform.position = _originWorld;
                float scale = Mathf.Lerp(0.55f, 1.35f, easeOut);
                _crestRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                _crestRenderer.color = new Color(1.00f, 0.94f, 0.72f, 0.92f * fadeOut);
            }

            if (_streakRenderer != null)
            {
                float descentT = Mathf.Clamp01(t / 0.35f);
                Vector3 startOffset = new Vector3(-0.75f, 0.9375f, 0f);
                Vector3 currentPos = Vector3.Lerp(_originWorld + startOffset, _originWorld, descentT);
                _streakRenderer.transform.position = SnapToPixelGrid(currentPos);
                float streakAlpha = t < 0.40f ? Mathf.Clamp01(1f - (t / 0.40f)) : 0f;
                _streakRenderer.color = new Color(0.78f, 0.88f, 1.00f, 0.95f * streakAlpha);
            }

            if (_shardRenderers != null)
            {
                for (int i = 0; i < _shardRenderers.Length; i++)
                {
                    var renderer = _shardRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    Vector2 dir = _shardDirections[i];
                    float radialDist = Mathf.Lerp(0.125f, 0.875f + (0.0625f * (i % 2)), easeOut);
                    float liftY = Mathf.Sin(t * Mathf.PI) * 0.1875f;
                    Vector3 shardWorld = new Vector3(
                        _originWorld.x + (dir.x * radialDist),
                        _originWorld.y + (dir.y * radialDist) + liftY,
                        _originWorld.z);

                    renderer.transform.position = SnapToPixelGrid(shardWorld);
                    float twinkle = 0.65f + (0.35f * Mathf.Sin((t * 14f) + (i * 1.1f)));
                    Color shardTint = (i % 2 == 0)
                        ? new Color(1.00f, 0.92f, 0.58f, 0.95f * fadeOut * twinkle)
                        : new Color(0.68f, 0.84f, 1.00f, 0.95f * fadeOut * twinkle);
                    renderer.color = shardTint;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_crestSprite == null || s_crestTexture == null)
            {
                s_crestTexture = BuildCrestTexture();
                s_crestSprite = Sprite.Create(
                    s_crestTexture,
                    new Rect(0, 0, s_crestTexture.width, s_crestTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_streakSprite == null || s_streakTexture == null)
            {
                s_streakTexture = BuildStreakTexture();
                s_streakSprite = Sprite.Create(
                    s_streakTexture,
                    new Rect(0, 0, s_streakTexture.width, s_streakTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_shardSprite == null || s_shardTexture == null)
            {
                s_shardTexture = BuildShardTexture();
                s_shardSprite = Sprite.Create(
                    s_shardTexture,
                    new Rect(0, 0, s_shardTexture.width, s_shardTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildCrestTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var goldCore = new Color32(255, 248, 214, 255);
            var warmGold = new Color32(246, 206, 118, 235);
            var indigoHalo = new Color32(124, 152, 242, 175);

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

                    bool onAxisRay = (dx <= 1.1f && dy <= 10.5f) || (dy <= 1.1f && dx <= 10.5f);
                    bool onDiamondCore = (dx + dy) <= 4.5f;
                    bool onOuterRing = dist >= 6.8f && dist <= 8.2f;

                    if (onDiamondCore)
                    {
                        pixels[(y * size) + x] = goldCore;
                    }
                    else if (onAxisRay)
                    {
                        pixels[(y * size) + x] = warmGold;
                    }
                    else if (onOuterRing)
                    {
                        pixels[(y * size) + x] = indigoHalo;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildStreakTexture()
        {
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var head = new Color32(255, 252, 232, 255);
            var trail = new Color32(158, 198, 255, 210);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int i = 0; i < 12; i++)
            {
                int x = 2 + i;
                int y = 13 - i;
                if (x >= 0 && x < size && y >= 0 && y < size)
                {
                    pixels[(y * size) + x] = i >= 8 ? head : trail;
                    if (i >= 7 && x + 1 < size)
                    {
                        pixels[(y * size) + x + 1] = head;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildShardTexture()
        {
            const int size = 6;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var bright = new Color32(255, 255, 255, 255);
            var edge = new Color32(215, 230, 255, 200);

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
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 1.2f)
                    {
                        pixels[(y * size) + x] = bright;
                    }
                    else if (manhattan <= 2.3f)
                    {
                        pixels[(y * size) + x] = edge;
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
