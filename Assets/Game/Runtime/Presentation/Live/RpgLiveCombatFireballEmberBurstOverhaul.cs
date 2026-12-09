using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 94 live on-screen combat fireball impact core flash and 5 radial fire embers.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatFireballEmberBurstOverhaul : MonoBehaviour
    {
        public const int EmberCount = 5;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.56f;
        public const float MaxBurstRadius = 0.9375f;

        private const int CoreTextureSize = 20;
        private const int EmberTextureSize = 6;
        private const int SortingOrderBase = 686;

        private static RpgLiveCombatFireballEmberBurstOverhaul s_instance;
        private static Sprite s_coreBurstSprite;
        private static Sprite s_fireEmberSprite;

        private SpriteRenderer _coreBurstRenderer;
        private SpriteRenderer[] _emberRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatFireballEmberBurstOverhaul Instance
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
        public bool IsFireballBurstActive => _isActive;
        public int EmberRendererCount => EmberCount;
        public SpriteRenderer CoreBurstRenderer => _coreBurstRenderer;
        public SpriteRenderer[] EmberRenderers => _emberRenderers;

        public int ActiveEmberCount
        {
            get
            {
                if (!_isActive || _emberRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _emberRenderers.Length; i++)
                {
                    if (_emberRenderers[i] != null && _emberRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveCombatFireballEmberBurstOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatFireballEmberBurstOverhaul>();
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

            StepFireballBurst(Time.deltaTime);
        }

        public void TriggerFireballBurst(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepFireballBurst(float deltaTime)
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

            if (_coreBurstRenderer != null)
            {
                _coreBurstRenderer.enabled = false;
            }

            if (_emberRenderers != null)
            {
                for (int i = 0; i < _emberRenderers.Length; i++)
                {
                    if (_emberRenderers[i] != null)
                    {
                        _emberRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_coreBurstSprite);
            DestroySpriteAndTexture(ref s_fireEmberSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_coreBurstRenderer == null)
            {
                GameObject coreGo = new GameObject("CombatFireballCoreBurst");
                coreGo.transform.SetParent(transform, false);
                _coreBurstRenderer = coreGo.AddComponent<SpriteRenderer>();
                _coreBurstRenderer.sprite = s_coreBurstSprite;
                _coreBurstRenderer.sortingOrder = SortingOrderBase;
                _coreBurstRenderer.enabled = false;
            }

            if (_emberRenderers == null || _emberRenderers.Length != EmberCount)
            {
                _emberRenderers = new SpriteRenderer[EmberCount];
                for (int i = 0; i < EmberCount; i++)
                {
                    GameObject emberGo = new GameObject($"CombatFireballEmber_{i}");
                    emberGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = emberGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_fireEmberSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _emberRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.8f);
            float coreAlpha = 1f - t * t;
            float coreScale = Mathf.Lerp(0.75f, 1.48f, easeOut);

            _coreBurstRenderer.enabled = true;
            _coreBurstRenderer.transform.position = _originWorldPos;
            _coreBurstRenderer.transform.localScale = new Vector3(coreScale, coreScale, 1f);
            _coreBurstRenderer.color = new Color(1.00f, Mathf.Lerp(0.86f, 0.44f, t), 0.18f, Mathf.Clamp01(coreAlpha));

            float baseRadius = Mathf.Lerp(0.1875f, MaxBurstRadius, easeOut);
            float emberFade = 1f - Mathf.Pow(t, 1.8f);

            for (int i = 0; i < EmberCount; i++)
            {
                SpriteRenderer sr = _emberRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float angleDeg = (360f / EmberCount) * i + 24f;
                float angleRad = angleDeg * Mathf.Deg2Rad;
                float arcLiftY = Mathf.Sin(t * Mathf.PI) * 0.1875f;

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + Mathf.Cos(angleRad) * baseRadius,
                    _originWorldPos.y + Mathf.Sin(angleRad) * baseRadius * 0.80f + arcLiftY,
                    _originWorldPos.z);

                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, Mathf.Lerp(0.92f, 0.46f, t), 0.22f, Mathf.Clamp01(emberFade));
            }
        }

        private static void EnsureSprites()
        {
            if (s_coreBurstSprite == null)
            {
                s_coreBurstSprite = BuildCoreBurstSprite();
            }

            if (s_fireEmberSprite == null)
            {
                s_fireEmberSprite = BuildFireEmberSprite();
            }
        }

        private static Sprite BuildCoreBurstSprite()
        {
            Texture2D tex = new Texture2D(CoreTextureSize, CoreTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatFireballCoreTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 crimson = new Color32(232, 74, 34, 210);
            Color32 flame = new Color32(255, 166, 52, 240);
            Color32 whiteHot = new Color32(255, 246, 184, 255);

            Color32[] pixels = new Color32[CoreTextureSize * CoreTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (CoreTextureSize - 1) * 0.5f;
            for (int y = 0; y < CoreTextureSize; y++)
            {
                for (int x = 0; x < CoreTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    bool ray = Mathf.Abs(dx) <= 1.2f || Mathf.Abs(dy) <= 1.2f || Mathf.Abs(Mathf.Abs(dx) - Mathf.Abs(dy)) <= 1.1f;

                    if (dist <= 3.5f)
                    {
                        pixels[y * CoreTextureSize + x] = whiteHot;
                    }
                    else if (dist <= 6.2f)
                    {
                        pixels[y * CoreTextureSize + x] = flame;
                    }
                    else if (dist <= 8.8f && ray)
                    {
                        pixels[y * CoreTextureSize + x] = crimson;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, CoreTextureSize, CoreTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildFireEmberSprite()
        {
            Texture2D tex = new Texture2D(EmberTextureSize, EmberTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatFireballEmberTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 orange = new Color32(255, 134, 42, 225);
            Color32 core = new Color32(255, 240, 166, 255);

            Color32[] pixels = new Color32[EmberTextureSize * EmberTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[2 * EmberTextureSize + 2] = core;
            pixels[2 * EmberTextureSize + 3] = core;
            pixels[3 * EmberTextureSize + 2] = core;
            pixels[3 * EmberTextureSize + 3] = core;
            pixels[1 * EmberTextureSize + 2] = orange;
            pixels[4 * EmberTextureSize + 3] = orange;
            pixels[2 * EmberTextureSize + 1] = orange;
            pixels[3 * EmberTextureSize + 4] = orange;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, EmberTextureSize, EmberTextureSize),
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
