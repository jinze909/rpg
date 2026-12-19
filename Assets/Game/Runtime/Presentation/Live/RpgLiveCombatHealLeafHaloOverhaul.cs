using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 91 live on-screen combat healing emerald halo ring and rising vitality sparkles.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatHealLeafHaloOverhaul : MonoBehaviour
    {
        public const int SparkleCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.78f;

        private const int HaloTextureSize = 20;
        private const int SparkleTextureSize = 7;
        private const int SortingOrderBase = 668;

        private static RpgLiveCombatHealLeafHaloOverhaul s_instance;
        private static Sprite s_healHaloSprite;
        private static Sprite s_vitalitySparkleSprite;

        private SpriteRenderer _haloRingRenderer;
        private SpriteRenderer[] _sparkleRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatHealLeafHaloOverhaul Instance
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
        public bool IsHealHaloActive => _isActive;
        public int SparkleRendererCount => SparkleCount;
        public SpriteRenderer HaloRingRenderer => _haloRingRenderer;
        public SpriteRenderer[] SparkleRenderers => _sparkleRenderers;

        public int ActiveSparkleCount
        {
            get
            {
                if (!_isActive || _sparkleRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _sparkleRenderers.Length; i++)
                {
                    if (_sparkleRenderers[i] != null && _sparkleRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveCombatHealLeafHaloOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatHealLeafHaloOverhaul>();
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

            StepHealHalo(Time.deltaTime);
        }

        public void TriggerHealHalo(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.15f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepHealHalo(float deltaTime)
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

            if (_haloRingRenderer != null)
            {
                _haloRingRenderer.enabled = false;
            }

            if (_sparkleRenderers != null)
            {
                for (int i = 0; i < _sparkleRenderers.Length; i++)
                {
                    if (_sparkleRenderers[i] != null)
                    {
                        _sparkleRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_healHaloSprite);
            DestroySpriteAndTexture(ref s_vitalitySparkleSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_haloRingRenderer == null)
            {
                GameObject haloGo = new GameObject("CombatHealHaloRing");
                haloGo.transform.SetParent(transform, false);
                _haloRingRenderer = haloGo.AddComponent<SpriteRenderer>();
                _haloRingRenderer.sprite = s_healHaloSprite;
                _haloRingRenderer.sortingOrder = SortingOrderBase;
                _haloRingRenderer.enabled = false;
            }

            if (_sparkleRenderers == null || _sparkleRenderers.Length != SparkleCount)
            {
                _sparkleRenderers = new SpriteRenderer[SparkleCount];
                for (int i = 0; i < SparkleCount; i++)
                {
                    GameObject sparkleGo = new GameObject($"CombatHealSparkle_{i}");
                    sparkleGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = sparkleGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_vitalitySparkleSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _sparkleRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.2f);
            float haloAlpha = Mathf.Sin(t * Mathf.PI);
            float haloScale = Mathf.Lerp(0.75f, 1.32f, easeOut);

            _haloRingRenderer.enabled = true;
            _haloRingRenderer.transform.position = _originWorldPos;
            _haloRingRenderer.transform.localScale = new Vector3(haloScale, haloScale * 0.62f, 1f);
            _haloRingRenderer.color = new Color(0.58f, 0.98f, 0.76f, Mathf.Clamp01(0.24f + haloAlpha * 0.72f));

            for (int i = 0; i < SparkleCount; i++)
            {
                SpriteRenderer sr = _sparkleRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float spreadX = (i - 1.5f) * 0.25f;
                float swayX = Mathf.Sin(t * 8.5f + i * 1.55f) * 0.0625f;
                float riseY = Mathf.Lerp(0.0625f, 0.875f + (i % 2) * 0.1875f, easeOut);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + spreadX + swayX,
                    _originWorldPos.y + riseY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI);
                bool goldenAccent = (i % 2 == 1);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = goldenAccent
                    ? new Color(1.00f, 0.95f, 0.64f, Mathf.Clamp01(0.20f + alpha * 0.80f))
                    : new Color(0.68f, 1.00f, 0.78f, Mathf.Clamp01(0.20f + alpha * 0.80f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_healHaloSprite == null)
            {
                s_healHaloSprite = BuildHealHaloSprite();
            }

            if (s_vitalitySparkleSprite == null)
            {
                s_vitalitySparkleSprite = BuildVitalitySparkleSprite();
            }
        }

        private static Sprite BuildHealHaloSprite()
        {
            Texture2D tex = new Texture2D(HaloTextureSize, HaloTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatHealHaloTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 emerald = new Color32(102, 232, 162, 220);
            Color32 mintCore = new Color32(218, 255, 230, 255);

            Color32[] pixels = new Color32[HaloTextureSize * HaloTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (HaloTextureSize - 1) * 0.5f;
            for (int y = 0; y < HaloTextureSize; y++)
            {
                for (int x = 0; x < HaloTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist >= 6.8f && dist <= 8.6f)
                    {
                        bool inner = dist >= 7.3f && dist <= 8.1f;
                        pixels[y * HaloTextureSize + x] = inner ? mintCore : emerald;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, HaloTextureSize, HaloTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildVitalitySparkleSprite()
        {
            Texture2D tex = new Texture2D(SparkleTextureSize, SparkleTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatHealSparkleTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 glow = new Color32(142, 244, 182, 215);
            Color32 core = new Color32(248, 255, 236, 255);

            Color32[] pixels = new Color32[SparkleTextureSize * SparkleTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = SparkleTextureSize / 2;
            pixels[c * SparkleTextureSize + c] = core;
            pixels[(c - 1) * SparkleTextureSize + c] = core;
            pixels[(c + 1) * SparkleTextureSize + c] = core;
            pixels[c * SparkleTextureSize + (c - 1)] = core;
            pixels[c * SparkleTextureSize + (c + 1)] = core;
            pixels[(c - 2) * SparkleTextureSize + c] = glow;
            pixels[(c + 2) * SparkleTextureSize + c] = glow;
            pixels[c * SparkleTextureSize + (c - 2)] = glow;
            pixels[c * SparkleTextureSize + (c + 2)] = glow;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, SparkleTextureSize, SparkleTextureSize),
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
