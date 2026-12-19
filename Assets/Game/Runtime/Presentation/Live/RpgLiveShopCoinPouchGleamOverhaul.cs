using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 99 live on-screen harbor market/shop golden coin gleam and 4 sunlit glint sparkles.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveShopCoinPouchGleamOverhaul : MonoBehaviour
    {
        public const int GlintCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.72f;

        private const int CoinTextureSize = 10;
        private const int GlintTextureSize = 5;
        private const int SortingOrderBase = 724;

        private static RpgLiveShopCoinPouchGleamOverhaul s_instance;
        private static Sprite s_goldCoinSprite;
        private static Sprite s_coinGlintSprite;

        private SpriteRenderer _coinRenderer;
        private SpriteRenderer[] _glintRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveShopCoinPouchGleamOverhaul Instance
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
        public bool IsCoinGleamActive => _isActive;
        public int GlintRendererCount => GlintCount;
        public SpriteRenderer CoinRenderer => _coinRenderer;
        public SpriteRenderer[] GlintRenderers => _glintRenderers;

        public int ActiveGlintCount
        {
            get
            {
                if (!_isActive || _glintRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _glintRenderers.Length; i++)
                {
                    if (_glintRenderers[i] != null && _glintRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveShopCoinPouchGleamOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveShopCoinPouchGleamOverhaul>();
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

            StepCoinGleam(Time.deltaTime);
        }

        public void TriggerCoinGleam(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.15f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepCoinGleam(float deltaTime)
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

            if (_coinRenderer != null)
            {
                _coinRenderer.enabled = false;
            }

            if (_glintRenderers != null)
            {
                for (int i = 0; i < _glintRenderers.Length; i++)
                {
                    if (_glintRenderers[i] != null)
                    {
                        _glintRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_goldCoinSprite);
            DestroySpriteAndTexture(ref s_coinGlintSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_coinRenderer == null)
            {
                GameObject coinGo = new GameObject("ShopGoldCoinGleam");
                coinGo.transform.SetParent(transform, false);
                _coinRenderer = coinGo.AddComponent<SpriteRenderer>();
                _coinRenderer.sprite = s_goldCoinSprite;
                _coinRenderer.sortingOrder = SortingOrderBase;
                _coinRenderer.enabled = false;
            }

            if (_glintRenderers == null || _glintRenderers.Length != GlintCount)
            {
                _glintRenderers = new SpriteRenderer[GlintCount];
                for (int i = 0; i < GlintCount; i++)
                {
                    GameObject glintGo = new GameObject($"ShopCoinGlint_{i}");
                    glintGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = glintGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_coinGlintSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _glintRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);
            float coinLiftY = Mathf.Lerp(0.0625f, 0.6875f, easeOut);
            float flipWidth = Mathf.Max(0.28f, Mathf.Abs(Mathf.Cos(t * Mathf.PI * 2.5f)));
            float coinAlpha = 1f - Mathf.Pow(t, 2.2f);

            _coinRenderer.enabled = true;
            _coinRenderer.transform.position = QuantizeToPixelGrid(new Vector3(
                _originWorldPos.x,
                _originWorldPos.y + coinLiftY,
                _originWorldPos.z));
            _coinRenderer.transform.localScale = new Vector3(flipWidth, 1f, 1f);
            _coinRenderer.color = new Color(1.00f, 0.96f, 0.78f, Mathf.Clamp01(coinAlpha));

            float radius = Mathf.Lerp(0.1875f, 0.625f, easeOut);
            for (int i = 0; i < GlintCount; i++)
            {
                SpriteRenderer sr = _glintRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float angle = (i * 90f + 45f) * Mathf.Deg2Rad;
                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + Mathf.Cos(angle) * radius,
                    _originWorldPos.y + coinLiftY + Mathf.Sin(angle) * radius * 0.75f,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, 0.94f, 0.64f, Mathf.Clamp01(0.18f + alpha * 0.82f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_goldCoinSprite == null)
            {
                s_goldCoinSprite = BuildGoldCoinSprite();
            }

            if (s_coinGlintSprite == null)
            {
                s_coinGlintSprite = BuildCoinGlintSprite();
            }
        }

        private static Sprite BuildGoldCoinSprite()
        {
            Texture2D tex = new Texture2D(CoinTextureSize, CoinTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveShopGoldCoinTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 bronze = new Color32(198, 134, 34, 245);
            Color32 gold = new Color32(250, 206, 68, 255);
            Color32 shine = new Color32(255, 250, 206, 255);

            Color32[] pixels = new Color32[CoinTextureSize * CoinTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (CoinTextureSize - 1) * 0.5f;
            for (int y = 0; y < CoinTextureSize; y++)
            {
                for (int x = 0; x < CoinTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist <= 4.1f)
                    {
                        if (dist >= 3.1f)
                        {
                            pixels[y * CoinTextureSize + x] = bronze;
                        }
                        else if (dx < 0.2f && dy > 0.2f)
                        {
                            pixels[y * CoinTextureSize + x] = shine;
                        }
                        else
                        {
                            pixels[y * CoinTextureSize + x] = gold;
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, CoinTextureSize, CoinTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildCoinGlintSprite()
        {
            Texture2D tex = new Texture2D(GlintTextureSize, GlintTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveShopCoinGlintTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(252, 220, 108, 215);
            Color32 core = new Color32(255, 254, 232, 255);

            Color32[] pixels = new Color32[GlintTextureSize * GlintTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = GlintTextureSize / 2;
            pixels[c * GlintTextureSize + c] = core;
            pixels[(c - 1) * GlintTextureSize + c] = gold;
            pixels[(c + 1) * GlintTextureSize + c] = gold;
            pixels[c * GlintTextureSize + (c - 1)] = gold;
            pixels[c * GlintTextureSize + (c + 1)] = gold;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, GlintTextureSize, GlintTextureSize),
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
