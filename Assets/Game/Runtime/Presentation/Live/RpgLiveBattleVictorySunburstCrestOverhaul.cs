using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 100 live on-screen battle victory golden sunburst crest and 6 celebratory starlight sparks.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveBattleVictorySunburstCrestOverhaul : MonoBehaviour
    {
        public const int SparkCount = 6;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 1.05f;

        private const int SunburstTextureSize = 24;
        private const int SparkTextureSize = 5;
        private const int SortingOrderBase = 732;

        private static RpgLiveBattleVictorySunburstCrestOverhaul s_instance;
        private static Sprite s_sunburstCrestSprite;
        private static Sprite s_victorySparkSprite;

        private SpriteRenderer _sunburstRenderer;
        private SpriteRenderer[] _sparkRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveBattleVictorySunburstCrestOverhaul Instance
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
        public bool IsVictorySunburstActive => _isActive;
        public int SparkRendererCount => SparkCount;
        public SpriteRenderer SunburstRenderer => _sunburstRenderer;
        public SpriteRenderer[] SparkRenderers => _sparkRenderers;

        public int ActiveSparkCount
        {
            get
            {
                if (!_isActive || _sparkRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _sparkRenderers.Length; i++)
                {
                    if (_sparkRenderers[i] != null && _sparkRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveBattleVictorySunburstCrestOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveBattleVictorySunburstCrestOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying)
            {
                if (s_instance != null && s_instance != this)
                {
                    RpgPresentationMath.DestroySafe(gameObject);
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

            StepVictorySunburst(Time.deltaTime);
        }

        public void TriggerVictorySunburst(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.20f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepVictorySunburst(float deltaTime)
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

            if (_sunburstRenderer != null)
            {
                _sunburstRenderer.enabled = false;
            }

            if (_sparkRenderers != null)
            {
                for (int i = 0; i < _sparkRenderers.Length; i++)
                {
                    if (_sparkRenderers[i] != null)
                    {
                        _sparkRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_sunburstCrestSprite);
            DestroySpriteAndTexture(ref s_victorySparkSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_sunburstRenderer == null)
            {
                GameObject burstGo = new GameObject("BattleVictorySunburstCrest");
                burstGo.transform.SetParent(transform, false);
                _sunburstRenderer = burstGo.AddComponent<SpriteRenderer>();
                _sunburstRenderer.sprite = s_sunburstCrestSprite;
                _sunburstRenderer.sortingOrder = SortingOrderBase;
                _sunburstRenderer.enabled = false;
            }

            if (_sparkRenderers == null || _sparkRenderers.Length != SparkCount)
            {
                _sparkRenderers = new SpriteRenderer[SparkCount];
                for (int i = 0; i < SparkCount; i++)
                {
                    GameObject sparkGo = new GameObject($"BattleVictorySpark_{i}");
                    sparkGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = sparkGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_victorySparkSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _sparkRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.4f);
            float burstAlpha = Mathf.Sin(t * Mathf.PI);
            float burstScale = Mathf.Lerp(0.70f, 1.45f, easeOut);

            _sunburstRenderer.enabled = true;
            _sunburstRenderer.transform.position = _originWorldPos;
            _sunburstRenderer.transform.localScale = new Vector3(burstScale, burstScale, 1f);
            _sunburstRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, t * 22f);
            _sunburstRenderer.color = new Color(1.00f, 0.92f, 0.56f, Mathf.Clamp01(0.24f + burstAlpha * 0.74f));

            for (int i = 0; i < SparkCount; i++)
            {
                SpriteRenderer sr = _sparkRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float fanRatio = (i / (float)(SparkCount - 1)) - 0.5f;
                float spreadX = fanRatio * Mathf.Lerp(0.375f, 1.25f, easeOut);
                float riseY = Mathf.Lerp(0.125f, 1.0625f + (i % 2) * 0.125f, easeOut);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + spreadX,
                    _originWorldPos.y + riseY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI);
                bool ivorySpark = (i % 2 == 0);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = ivorySpark
                    ? new Color(1.00f, 0.98f, 0.84f, Mathf.Clamp01(0.20f + alpha * 0.80f))
                    : new Color(1.00f, 0.86f, 0.42f, Mathf.Clamp01(0.20f + alpha * 0.80f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_sunburstCrestSprite == null)
            {
                s_sunburstCrestSprite = BuildSunburstCrestSprite();
            }

            if (s_victorySparkSprite == null)
            {
                s_victorySparkSprite = BuildVictorySparkSprite();
            }
        }

        private static Sprite BuildSunburstCrestSprite()
        {
            Texture2D tex = new Texture2D(SunburstTextureSize, SunburstTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveBattleVictorySunburstTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 warmGold = new Color32(246, 198, 76, 220);
            Color32 brightIvory = new Color32(255, 250, 212, 255);

            Color32[] pixels = new Color32[SunburstTextureSize * SunburstTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (SunburstTextureSize - 1) * 0.5f;
            for (int y = 0; y < SunburstTextureSize; y++)
            {
                for (int x = 0; x < SunburstTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    bool cardinalRay = Mathf.Abs(dx) <= 1.2f || Mathf.Abs(dy) <= 1.2f;
                    bool diagonalRay = Mathf.Abs(Mathf.Abs(dx) - Mathf.Abs(dy)) <= 1.1f;

                    if (dist >= 5.2f && dist <= 7.0f)
                    {
                        pixels[y * SunburstTextureSize + x] = warmGold;
                    }
                    else if (dist <= 10.6f && (cardinalRay || diagonalRay) && dist >= 3.0f)
                    {
                        pixels[y * SunburstTextureSize + x] = cardinalRay ? brightIvory : warmGold;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, SunburstTextureSize, SunburstTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildVictorySparkSprite()
        {
            Texture2D tex = new Texture2D(SparkTextureSize, SparkTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveBattleVictorySparkTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(252, 218, 102, 215);
            Color32 core = new Color32(255, 254, 236, 255);

            Color32[] pixels = new Color32[SparkTextureSize * SparkTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = SparkTextureSize / 2;
            pixels[c * SparkTextureSize + c] = core;
            pixels[(c - 1) * SparkTextureSize + c] = gold;
            pixels[(c + 1) * SparkTextureSize + c] = gold;
            pixels[c * SparkTextureSize + (c - 1)] = gold;
            pixels[c * SparkTextureSize + (c + 1)] = gold;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, SparkTextureSize, SparkTextureSize),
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
