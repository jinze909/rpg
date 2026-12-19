using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 105 live on-screen combat earth-slam ground crack fissure and 5 rising dust-pebble plumes.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatEarthquakeCrackDustOverhaul : MonoBehaviour
    {
        public const int PlumeCount = 5;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.62f;

        private const int FissureTextureWidth = 24;
        private const int FissureTextureHeight = 10;
        private const int PlumeTextureSize = 6;
        private const int SortingOrderBase = 772;

        private static RpgLiveCombatEarthquakeCrackDustOverhaul s_instance;
        private static Sprite s_fissureSprite;
        private static Sprite s_dustPlumeSprite;

        private SpriteRenderer _fissureRenderer;
        private SpriteRenderer[] _plumeRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatEarthquakeCrackDustOverhaul Instance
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
        public bool IsEarthSlamActive => _isActive;
        public int PlumeRendererCount => PlumeCount;
        public SpriteRenderer FissureRenderer => _fissureRenderer;
        public SpriteRenderer[] PlumeRenderers => _plumeRenderers;

        public int ActivePlumeCount
        {
            get
            {
                if (!_isActive || _plumeRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _plumeRenderers.Length; i++)
                {
                    if (_plumeRenderers[i] != null && _plumeRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveCombatEarthquakeCrackDustOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatEarthquakeCrackDustOverhaul>();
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

            StepEarthSlam(Time.deltaTime);
        }

        public void TriggerEarthSlam(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.15f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepEarthSlam(float deltaTime)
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

            if (_fissureRenderer != null)
            {
                _fissureRenderer.enabled = false;
            }

            if (_plumeRenderers != null)
            {
                for (int i = 0; i < _plumeRenderers.Length; i++)
                {
                    if (_plumeRenderers[i] != null)
                    {
                        _plumeRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_fissureSprite);
            DestroySpriteAndTexture(ref s_dustPlumeSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_fissureRenderer == null)
            {
                GameObject fissureGo = new GameObject("CombatEarthSlamFissure");
                fissureGo.transform.SetParent(transform, false);
                _fissureRenderer = fissureGo.AddComponent<SpriteRenderer>();
                _fissureRenderer.sprite = s_fissureSprite;
                _fissureRenderer.sortingOrder = SortingOrderBase;
                _fissureRenderer.enabled = false;
            }

            if (_plumeRenderers == null || _plumeRenderers.Length != PlumeCount)
            {
                _plumeRenderers = new SpriteRenderer[PlumeCount];
                for (int i = 0; i < PlumeCount; i++)
                {
                    GameObject plumeGo = new GameObject($"CombatEarthSlamDustPlume_{i}");
                    plumeGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = plumeGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_dustPlumeSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _plumeRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);
            float fissureAlpha = 1f - Mathf.Pow(t, 2.0f);

            _fissureRenderer.enabled = true;
            _fissureRenderer.transform.position = _originWorldPos;
            _fissureRenderer.transform.localScale = new Vector3(Mathf.Lerp(0.75f, 1.25f, easeOut), 1f, 1f);
            _fissureRenderer.color = new Color(0.92f, 0.80f, 0.62f, Mathf.Clamp01(fissureAlpha));

            for (int i = 0; i < PlumeCount; i++)
            {
                SpriteRenderer sr = _plumeRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float fan = (i - 2f) * 0.25f;
                float spreadX = fan * Mathf.Lerp(0.5f, 1.65f, easeOut);
                float arcY = Mathf.Sin(t * Mathf.PI) * (0.375f + (i % 2) * 0.125f);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + spreadX,
                    _originWorldPos.y + 0.0625f + arcY,
                    _originWorldPos.z);

                float alpha = 1f - Mathf.Pow(t, 1.6f);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.20f, easeOut);
                sr.color = new Color(0.88f, 0.76f, 0.56f, Mathf.Clamp01(alpha));
            }
        }

        private static void EnsureSprites()
        {
            if (s_fissureSprite == null)
            {
                s_fissureSprite = BuildFissureSprite();
            }

            if (s_dustPlumeSprite == null)
            {
                s_dustPlumeSprite = BuildDustPlumeSprite();
            }
        }

        private static Sprite BuildFissureSprite()
        {
            Texture2D tex = new Texture2D(FissureTextureWidth, FissureTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatEarthFissureTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 crackDark = new Color32(58, 44, 34, 245);
            Color32 ochreRim = new Color32(198, 162, 114, 220);

            Color32[] pixels = new Color32[FissureTextureWidth * FissureTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 1; x < FissureTextureWidth - 1; x++)
            {
                int y = 4 + ((x % 4 == 1) ? 1 : (x % 4 == 3 ? -1 : 0));
                pixels[y * FissureTextureWidth + x] = crackDark;
                pixels[(y + 1) * FissureTextureWidth + x] = ochreRim;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, FissureTextureWidth, FissureTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildDustPlumeSprite()
        {
            Texture2D tex = new Texture2D(PlumeTextureSize, PlumeTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatEarthDustPlumeTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 dust = new Color32(212, 184, 138, 215);
            Color32 highlight = new Color32(244, 226, 188, 245);

            Color32[] pixels = new Color32[PlumeTextureSize * PlumeTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int y = 1; y <= 4; y++)
            {
                for (int x = 1; x <= 4; x++)
                {
                    bool corner = (x == 1 || x == 4) && (y == 1 || y == 4);
                    if (!corner)
                    {
                        pixels[y * PlumeTextureSize + x] = (y >= 3 && x <= 3) ? highlight : dust;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, PlumeTextureSize, PlumeTextureSize),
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
