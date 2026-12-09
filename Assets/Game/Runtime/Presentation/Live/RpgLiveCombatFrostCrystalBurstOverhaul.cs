using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 87 live on-screen combat frost/ice crystal burst and shimmering frost-star ring.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with crisp 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatFrostCrystalBurstOverhaul : MonoBehaviour
    {
        public const int ShardCount = 5;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.65f;
        public const float MaxBurstRadius = 0.875f;

        private const int RingTextureSize = 20;
        private const int ShardTextureWidth = 8;
        private const int ShardTextureHeight = 10;
        private const int SortingOrderBase = 640;

        private static RpgLiveCombatFrostCrystalBurstOverhaul s_instance;
        private static Sprite s_frostRingSprite;
        private static Sprite s_frostShardSprite;

        private SpriteRenderer _frostRingRenderer;
        private SpriteRenderer[] _shardRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatFrostCrystalBurstOverhaul Instance
        {
            get
            {
                if (s_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureLiveBootstrap();
                }

                return s_instance;
            }
        }
        public bool IsFrostBurstActive => _isActive;
        public int ShardRendererCount => ShardCount;
        public SpriteRenderer FrostRingRenderer => _frostRingRenderer;
        public SpriteRenderer[] ShardRenderers => _shardRenderers;

        public int ActiveShardCount
        {
            get
            {
                if (!_isActive || _shardRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _shardRenderers.Length; i++)
                {
                    if (_shardRenderers[i] != null && _shardRenderers[i].enabled)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        private static void EnsureLiveBootstrap()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_instance != null)
            {
                return;
            }

            GameObject host = new GameObject(nameof(RpgLiveCombatFrostCrystalBurstOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatFrostCrystalBurstOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying)
            {
                if (s_instance != null && s_instance != this)
                {
                    Destroy(gameObject);
                    return;
                }

                s_instance = this;
            }

            EnsureRenderers();
            SetDormant();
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
            if (!_isActive)
            {
                return;
            }

            StepFrostBurst(Time.deltaTime);
        }

        public void TriggerFrostBurst(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepFrostBurst(float deltaTime)
        {
            if (!_isActive)
            {
                return;
            }

            _elapsedSeconds += Mathf.Max(0f, deltaTime);
            if (_elapsedSeconds >= _durationSeconds)
            {
                SetDormant();
                return;
            }

            float normalizedTime = Mathf.Clamp01(_elapsedSeconds / _durationSeconds);
            ApplyVisualState(normalizedTime);
        }

        public void SetDormant()
        {
            _isActive = false;
            _elapsedSeconds = 0f;

            if (_frostRingRenderer != null)
            {
                _frostRingRenderer.enabled = false;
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

        public static Vector3 QuantizeToPixelGrid(Vector3 position)
        {
            return new Vector3(
                Mathf.Round(position.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(position.y * PixelsPerUnit) / PixelsPerUnit,
                position.z);
        }

        public static void ReleaseCachedSprites()
        {
            DestroySpriteAndTexture(ref s_frostRingSprite);
            DestroySpriteAndTexture(ref s_frostShardSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_frostRingRenderer == null)
            {
                GameObject ringGo = new GameObject("FrostCrystalRing");
                ringGo.transform.SetParent(transform, false);
                _frostRingRenderer = ringGo.AddComponent<SpriteRenderer>();
                _frostRingRenderer.sprite = s_frostRingSprite;
                _frostRingRenderer.sortingOrder = SortingOrderBase;
                _frostRingRenderer.enabled = false;
            }

            if (_shardRenderers == null || _shardRenderers.Length != ShardCount)
            {
                _shardRenderers = new SpriteRenderer[ShardCount];
                for (int i = 0; i < ShardCount; i++)
                {
                    GameObject shardGo = new GameObject($"FrostCrystalShard_{i}");
                    shardGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = shardGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_frostShardSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _shardRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);
            float ringAlpha = Mathf.Sin(t * Mathf.PI);
            float ringScale = Mathf.Lerp(0.65f, 1.35f, easeOut);

            _frostRingRenderer.enabled = true;
            _frostRingRenderer.transform.position = _originWorldPos;
            _frostRingRenderer.transform.localScale = new Vector3(ringScale, ringScale, 1f);
            _frostRingRenderer.color = new Color(0.76f, 0.95f, 1f, Mathf.Clamp01(0.28f + ringAlpha * 0.72f));

            float baseRadius = Mathf.Lerp(0.1875f, MaxBurstRadius, easeOut);
            float shardFade = 1f - Mathf.Pow(t, 2f);

            for (int i = 0; i < ShardCount; i++)
            {
                SpriteRenderer sr = _shardRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float angleDeg = (360f / ShardCount) * i + 18f;
                float angleRad = angleDeg * Mathf.Deg2Rad;
                float radialJitter = 1f + (i % 2 == 0 ? 0.08f : -0.06f);
                float liftY = Mathf.Sin(t * Mathf.PI) * 0.125f;

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + Mathf.Cos(angleRad) * baseRadius * radialJitter,
                    _originWorldPos.y + Mathf.Sin(angleRad) * baseRadius * 0.78f * radialJitter + liftY,
                    _originWorldPos.z);

                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg - 90f);

                float shimmer = 0.85f + 0.15f * Mathf.Sin((t * 14f) + i * 1.3f);
                float shardScale = Mathf.Lerp(0.85f, 1.1f, 1f - t);
                sr.transform.localScale = new Vector3(shardScale, shardScale, 1f);
                sr.color = new Color(
                    Mathf.Lerp(0.62f, 0.96f, shimmer),
                    Mathf.Lerp(0.90f, 1.00f, shimmer),
                    1f,
                    Mathf.Clamp01(shardFade));
            }
        }

        private static void EnsureSprites()
        {
            if (s_frostRingSprite == null)
            {
                s_frostRingSprite = BuildFrostRingSprite();
            }

            if (s_frostShardSprite == null)
            {
                s_frostShardSprite = BuildFrostShardSprite();
            }
        }

        private static Sprite BuildFrostRingSprite()
        {
            Texture2D tex = new Texture2D(RingTextureSize, RingTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatFrostRingTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 iceCyan = new Color32(138, 226, 255, 225);
            Color32 glacialWhite = new Color32(236, 251, 255, 255);
            Color32 deepFrost = new Color32(78, 178, 232, 180);

            Color32[] pixels = new Color32[RingTextureSize * RingTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (RingTextureSize - 1) * 0.5f;
            for (int y = 0; y < RingTextureSize; y++)
            {
                for (int x = 0; x < RingTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist >= 6.8f && dist <= 8.6f)
                    {
                        bool cardinal = Mathf.Abs(dx) <= 1.1f || Mathf.Abs(dy) <= 1.1f;
                        pixels[y * RingTextureSize + x] = cardinal ? glacialWhite : iceCyan;
                    }
                    else if (dist >= 4.2f && dist <= 5.4f && (Mathf.Abs(dx) <= 0.9f || Mathf.Abs(dy) <= 0.9f))
                    {
                        pixels[y * RingTextureSize + x] = deepFrost;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, RingTextureSize, RingTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildFrostShardSprite()
        {
            Texture2D tex = new Texture2D(ShardTextureWidth, ShardTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatFrostShardTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 rim = new Color32(94, 194, 245, 235);
            Color32 core = new Color32(198, 244, 255, 255);
            Color32 highlight = new Color32(250, 254, 255, 255);

            Color32[] pixels = new Color32[ShardTextureWidth * ShardTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float cx = (ShardTextureWidth - 1) * 0.5f;
            float cy = (ShardTextureHeight - 1) * 0.5f;

            for (int y = 0; y < ShardTextureHeight; y++)
            {
                for (int x = 0; x < ShardTextureWidth; x++)
                {
                    float nx = Mathf.Abs(x - cx) / 2.8f;
                    float ny = Mathf.Abs(y - cy) / 4.2f;
                    float diamond = nx + ny;

                    if (diamond <= 1.0f)
                    {
                        if (diamond <= 0.42f)
                        {
                            pixels[y * ShardTextureWidth + x] = highlight;
                        }
                        else if (diamond <= 0.74f)
                        {
                            pixels[y * ShardTextureWidth + x] = core;
                        }
                        else
                        {
                            pixels[y * ShardTextureWidth + x] = rim;
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, ShardTextureWidth, ShardTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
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
