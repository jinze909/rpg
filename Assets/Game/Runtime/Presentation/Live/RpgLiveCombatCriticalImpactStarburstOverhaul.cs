using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen combat critical-hit visual burst: 17x17 8-point pixel starburst,
    /// 18x10 expanding impact shockwave ring, and 6-shard radial pixel spark streaks
    /// rendered via pooled URP 2D SpriteRenderers with 1/16 world-unit quantization.
    /// </summary>
    public sealed class RpgLiveCombatCriticalImpactStarburstOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int ShardCount = 6;
        private const float DefaultDurationSeconds = 0.42f;
        private const int SortingOrderRing = 158;
        private const int SortingOrderStarburst = 160;
        private const int SortingOrderShards = 162;

        private static RpgLiveCombatCriticalImpactStarburstOverhaul s_instance;
        private static Texture2D s_starburstTexture;
        private static Sprite s_starburstSprite;
        private static Texture2D s_ringTexture;
        private static Sprite s_ringSprite;
        private static Texture2D s_shardTexture;
        private static Sprite s_shardSprite;

        private SpriteRenderer _starburstRenderer;
        private SpriteRenderer _ringRenderer;
        private SpriteRenderer[] _shardRenderers;
        private Vector2[] _shardDirections;
        private float[] _shardAnglesDeg;

        private bool _active;
        private bool _isMagic;
        private float _elapsed;
        private float _duration = DefaultDurationSeconds;
        private Vector3 _origin;

        public static RpgLiveCombatCriticalImpactStarburstOverhaul Instance =>
            RpgLazyEffectHost.CanCreate ? EnsureRuntimeInstance() : s_instance;
        public bool IsBurstActive => _active;
        public float BurstElapsed => _elapsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        public static RpgLiveCombatCriticalImpactStarburstOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCombatCriticalImpactStarburstOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            if (!RpgLazyEffectHost.CanCreate)
            {
                return null;
            }

            var go = new GameObject("RpgLiveCombatCriticalImpactStarburstOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatCriticalImpactStarburstOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateStarburstSprite()
        {
            if (s_starburstSprite != null)
            {
                return s_starburstSprite;
            }

            const int size = 17;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgCritStarburstTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var edge = new Color32(236, 92, 54, 240);
            var mid = new Color32(255, 206, 92, 252);
            var core = new Color32(255, 252, 236, 255);

            var pixels = new Color32[size * size];
            int c = size / 2;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Abs(x - c);
                    int dy = Mathf.Abs(y - c);
                    int dist = dx + dy;
                    bool onAxis = dx == 0 || dy == 0;
                    bool onDiag = dx == dy && dx <= 5;

                    Color32 col = clear;
                    if (dist <= 2)
                    {
                        col = core;
                    }
                    else if ((onAxis && dist <= 5) || (onDiag && dx <= 3))
                    {
                        col = mid;
                    }
                    else if ((onAxis && dist <= 8) || (onDiag && dx <= 5))
                    {
                        col = edge;
                    }

                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_starburstTexture = tex;
            s_starburstSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_starburstSprite.name = "RpgCritStarburstSprite";
            return s_starburstSprite;
        }

        public static Sprite GetOrCreateRingSprite()
        {
            if (s_ringSprite != null)
            {
                return s_ringSprite;
            }

            const int width = 18;
            const int height = 10;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgCritShockwaveRingTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outer = new Color32(255, 214, 118, 210);
            var inner = new Color32(255, 250, 232, 245);

            var pixels = new Color32[width * height];
            float rx = (width - 2) * 0.5f;
            float ry = (height - 2) * 0.5f;
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.72f && r <= 1.02f)
                    {
                        pixels[y * width + x] = r >= 0.86f ? outer : inner;
                    }
                    else
                    {
                        pixels[y * width + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_ringTexture = tex;
            s_ringSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_ringSprite.name = "RpgCritShockwaveRingSprite";
            return s_ringSprite;
        }

        public static Sprite GetOrCreateShardSprite()
        {
            if (s_shardSprite != null)
            {
                return s_shardSprite;
            }

            const int width = 6;
            const int height = 2;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgCritSparkShardTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var tail = new Color32(246, 152, 68, 190);
            var mid = new Color32(255, 224, 128, 240);
            var tip = new Color32(255, 255, 244, 255);

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = x >= 4 ? tip : (x >= 2 ? mid : tail);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_shardTexture = tex;
            s_shardSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_shardSprite.name = "RpgCritSparkShardSprite";
            return s_shardSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_starburstSprite);
            DestroySafe(ref s_starburstTexture);
            DestroySafe(ref s_ringSprite);
            DestroySafe(ref s_ringTexture);
            DestroySafe(ref s_shardSprite);
            DestroySafe(ref s_shardTexture);
        }

        private static void DestroySafe<T>(ref T obj) where T : Object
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

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }

            s_instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EnsurePoolInitialized();
            HideAllVisuals();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (s_instance == this)
            {
                s_instance = null;
                ReleaseCachedSprites();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopBurst();
        }

        private void EnsurePoolInitialized()
        {
            if (_starburstRenderer != null && _ringRenderer != null && _shardRenderers != null)
            {
                return;
            }

            var ringGo = new GameObject("CritShockwaveRing");
            ringGo.transform.SetParent(transform, false);
            _ringRenderer = ringGo.AddComponent<SpriteRenderer>();
            RpgLiveCombatEffectMaterial.Apply(_ringRenderer);
            _ringRenderer.sprite = GetOrCreateRingSprite();
            _ringRenderer.sortingOrder = SortingOrderRing;

            var starGo = new GameObject("CritImpactStarburst");
            starGo.transform.SetParent(transform, false);
            _starburstRenderer = starGo.AddComponent<SpriteRenderer>();
            RpgLiveCombatEffectMaterial.Apply(_starburstRenderer);
            _starburstRenderer.sprite = GetOrCreateStarburstSprite();
            _starburstRenderer.sortingOrder = SortingOrderStarburst;

            _shardRenderers = new SpriteRenderer[ShardCount];
            _shardDirections = new Vector2[ShardCount];
            _shardAnglesDeg = new float[ShardCount];

            var shardSprite = GetOrCreateShardSprite();
            for (int i = 0; i < ShardCount; i++)
            {
                var shGo = new GameObject($"CritSparkShard_{i}");
                shGo.transform.SetParent(transform, false);
                var sr = shGo.AddComponent<SpriteRenderer>();
                RpgLiveCombatEffectMaterial.Apply(sr);
                sr.sprite = shardSprite;
                sr.sortingOrder = SortingOrderShards;
                _shardRenderers[i] = sr;

                float angleRad = (i / (float)ShardCount) * Mathf.PI * 2f + 0.32f;
                _shardDirections[i] = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
                _shardAnglesDeg[i] = angleRad * Mathf.Rad2Deg;
            }
        }

        public void TriggerCriticalImpact(Vector3 worldPosition, bool isMagic = false, float durationSeconds = DefaultDurationSeconds)
        {
            EnsurePoolInitialized();
            _origin = worldPosition;
            _isMagic = isMagic;
            _duration = Mathf.Max(0.15f, durationSeconds);
            _elapsed = 0f;
            _active = true;
            ApplyFrame(0f);
        }

        public void StopBurst()
        {
            _active = false;
            _elapsed = 0f;
            HideAllVisuals();
        }

        private void Update()
        {
            if (_active)
            {
                AdvanceBurst(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceBurst(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            float t = _elapsed / _duration;
            if (t >= 1f)
            {
                StopBurst();
                return;
            }

            ApplyFrame(t);
        }

        private void ApplyFrame(float t)
        {
            if (_starburstRenderer == null || _ringRenderer == null || _shardRenderers == null)
            {
                return;
            }

            Color tint = _isMagic
                ? new Color(0.72f, 0.88f, 1.0f, 1f)
                : Color.white;

            // Starburst snappy punch & crisp fade
            _starburstRenderer.enabled = true;
            float starScale = t < 0.25f
                ? Mathf.Lerp(0.55f, 1.35f, t / 0.25f)
                : Mathf.Lerp(1.35f, 0.95f, (t - 0.25f) / 0.75f);
            float starAlpha = 1f - Mathf.Pow(t, 1.6f);
            _starburstRenderer.transform.position = Quantize(_origin);
            _starburstRenderer.transform.localScale = new Vector3(starScale, starScale, 1f);
            _starburstRenderer.color = new Color(tint.r, tint.g, tint.b, starAlpha);

            // Expanding shockwave ring
            _ringRenderer.enabled = true;
            float ringScale = Mathf.Lerp(0.45f, 1.85f, Mathf.Sqrt(t));
            float ringAlpha = (1f - t) * 0.85f;
            _ringRenderer.transform.position = Quantize(new Vector3(_origin.x, _origin.y - 0.12f, 0f));
            _ringRenderer.transform.localScale = new Vector3(ringScale, ringScale, 1f);
            _ringRenderer.color = new Color(tint.r, tint.g, tint.b, ringAlpha);

            // 6 radial pixel spark streaks
            for (int i = 0; i < ShardCount; i++)
            {
                var sr = _shardRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                sr.enabled = true;
                float dist = Mathf.Lerp(0.18f, 1.25f, Mathf.Sqrt(t));
                Vector2 dir = _shardDirections[i];
                sr.transform.position = Quantize(new Vector3(_origin.x + dir.x * dist, _origin.y + dir.y * dist, 0f));
                sr.transform.rotation = Quaternion.Euler(0f, 0f, _shardAnglesDeg[i]);
                float lenScale = Mathf.Lerp(1.25f, 0.45f, t);
                sr.transform.localScale = new Vector3(lenScale, 1f, 1f);
                sr.color = new Color(tint.r, tint.g, tint.b, (1f - t) * 0.95f);
            }
        }

        private void HideAllVisuals()
        {
            if (_starburstRenderer != null)
            {
                _starburstRenderer.enabled = false;
            }

            if (_ringRenderer != null)
            {
                _ringRenderer.enabled = false;
            }

            if (_shardRenderers != null)
            {
                for (int i = 0; i < _shardRenderers.Length; i++)
                {
                    if (_shardRenderers[i] != null)
                    {
                        _shardRenderers[i].enabled = false;
                    }
                }
            }
        }

        private static Vector3 Quantize(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x / QuantizeStep) * QuantizeStep,
                Mathf.Round(pos.y / QuantizeStep) * QuantizeStep,
                pos.z);
        }
    }
}
