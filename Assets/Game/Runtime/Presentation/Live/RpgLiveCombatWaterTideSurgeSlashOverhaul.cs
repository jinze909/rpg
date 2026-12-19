using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 112 live on-screen combat aqua/tide-surge crescent wave and 4 sea-foam splash droplets.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatWaterTideSurgeSlashOverhaul : MonoBehaviour
    {
        public const int SplashCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.54f;

        private const int WaveTextureWidth = 18;
        private const int WaveTextureHeight = 16;
        private const int SplashTextureSize = 5;
        private const int SortingOrderBase = 828;

        private static RpgLiveCombatWaterTideSurgeSlashOverhaul s_instance;
        private static Sprite s_waveCrestSprite;
        private static Sprite s_splashDropletSprite;

        private SpriteRenderer _waveCrestRenderer;
        private SpriteRenderer[] _splashRenderers;
        private Vector3 _originWorldPos;
        private float _facingSign = 1f;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatWaterTideSurgeSlashOverhaul Instance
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
        public bool IsWaterSurgeActive => _isActive;
        public int SplashRendererCount => SplashCount;
        public SpriteRenderer WaveCrestRenderer => _waveCrestRenderer;
        public SpriteRenderer[] SplashRenderers => _splashRenderers;

        public int ActiveSplashCount
        {
            get
            {
                if (!_isActive || _splashRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _splashRenderers.Length; i++)
                {
                    if (_splashRenderers[i] != null && _splashRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveCombatWaterTideSurgeSlashOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatWaterTideSurgeSlashOverhaul>();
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

            StepWaterTideSurge(Time.deltaTime);
        }

        public void TriggerWaterTideSurge(
            Vector3 worldPos,
            float facingDirectionX = 1f,
            float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _facingSign = facingDirectionX < 0f ? -1f : 1f;
            _durationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepWaterTideSurge(float deltaTime)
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

            if (_waveCrestRenderer != null)
            {
                _waveCrestRenderer.enabled = false;
            }

            if (_splashRenderers != null)
            {
                for (int i = 0; i < _splashRenderers.Length; i++)
                {
                    if (_splashRenderers[i] != null)
                    {
                        _splashRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_waveCrestSprite);
            DestroySpriteAndTexture(ref s_splashDropletSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_waveCrestRenderer == null)
            {
                GameObject waveGo = new GameObject("CombatWaterTideWaveCrest");
                waveGo.transform.SetParent(transform, false);
                _waveCrestRenderer = waveGo.AddComponent<SpriteRenderer>();
                _waveCrestRenderer.sprite = s_waveCrestSprite;
                _waveCrestRenderer.sortingOrder = SortingOrderBase;
                _waveCrestRenderer.enabled = false;
            }

            if (_splashRenderers == null || _splashRenderers.Length != SplashCount)
            {
                _splashRenderers = new SpriteRenderer[SplashCount];
                for (int i = 0; i < SplashCount; i++)
                {
                    GameObject splashGo = new GameObject($"CombatWaterTideSplash_{i}");
                    splashGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = splashGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_splashDropletSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _splashRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.6f);
            float sweepX = _facingSign * Mathf.Lerp(-0.25f, 0.9375f, easeOut);
            float waveAlpha = 1f - t * t;

            _waveCrestRenderer.enabled = true;
            _waveCrestRenderer.transform.position = QuantizeToPixelGrid(new Vector3(
                _originWorldPos.x + sweepX,
                _originWorldPos.y + 0.125f,
                _originWorldPos.z));
            _waveCrestRenderer.transform.localScale = new Vector3(_facingSign * Mathf.Lerp(0.85f, 1.28f, easeOut), 1f, 1f);
            _waveCrestRenderer.color = new Color(0.74f, 0.94f, 1.00f, Mathf.Clamp01(waveAlpha));

            for (int i = 0; i < SplashCount; i++)
            {
                SpriteRenderer sr = _splashRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float spreadX = _facingSign * Mathf.Lerp(-0.1875f, 0.8125f + (i * 0.125f), easeOut);
                float arcY = Mathf.Sin(t * Mathf.PI) * (0.4375f + (i % 2) * 0.1875f);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + spreadX,
                    _originWorldPos.y + arcY,
                    _originWorldPos.z);

                float alpha = 1f - Mathf.Pow(t, 1.7f);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(0.88f, 0.98f, 1.00f, Mathf.Clamp01(alpha));
            }
        }

        private static void EnsureSprites()
        {
            if (s_waveCrestSprite == null)
            {
                s_waveCrestSprite = BuildWaveCrestSprite();
            }

            if (s_splashDropletSprite == null)
            {
                s_splashDropletSprite = BuildSplashDropletSprite();
            }
        }

        private static Sprite BuildWaveCrestSprite()
        {
            Texture2D tex = new Texture2D(WaveTextureWidth, WaveTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatWaterWaveTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 deepAqua = new Color32(68, 168, 224, 225);
            Color32 cerulean = new Color32(138, 218, 248, 240);
            Color32 foamWhite = new Color32(244, 252, 255, 255);

            Color32[] pixels = new Color32[WaveTextureWidth * WaveTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int y = 1; y < WaveTextureHeight - 1; y++)
            {
                float ny = y / (float)(WaveTextureHeight - 1);
                int outerX = Mathf.RoundToInt(14.5f - (ny - 0.55f) * (ny - 0.55f) * 16f);
                int innerX = Mathf.Max(2, outerX - 5);
                for (int x = innerX; x <= Mathf.Min(WaveTextureWidth - 1, outerX); x++)
                {
                    if (x >= outerX - 1 || y >= WaveTextureHeight - 3)
                    {
                        pixels[y * WaveTextureWidth + x] = foamWhite;
                    }
                    else if (x >= outerX - 3)
                    {
                        pixels[y * WaveTextureWidth + x] = cerulean;
                    }
                    else
                    {
                        pixels[y * WaveTextureWidth + x] = deepAqua;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, WaveTextureWidth, WaveTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildSplashDropletSprite()
        {
            Texture2D tex = new Texture2D(SplashTextureSize, SplashTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatWaterSplashTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 aqua = new Color32(148, 222, 252, 220);
            Color32 foam = new Color32(248, 254, 255, 255);

            Color32[] pixels = new Color32[SplashTextureSize * SplashTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = SplashTextureSize / 2;
            pixels[c * SplashTextureSize + c] = foam;
            pixels[(c - 1) * SplashTextureSize + c] = aqua;
            pixels[(c + 1) * SplashTextureSize + c] = aqua;
            pixels[c * SplashTextureSize + (c - 1)] = aqua;
            pixels[c * SplashTextureSize + (c + 1)] = aqua;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, SplashTextureSize, SplashTextureSize),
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
