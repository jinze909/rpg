using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 96 live on-screen combat Aegis guard hex-shield barrier and 4 orbiting ward motes.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatBarrierAegisHexOverhaul : MonoBehaviour
    {
        public const int WardCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.85f;

        private const int HexTextureSize = 20;
        private const int WardTextureSize = 5;
        private const int SortingOrderBase = 700;

        private static RpgLiveCombatBarrierAegisHexOverhaul s_instance;
        private static Sprite s_shieldHexSprite;
        private static Sprite s_wardMoteSprite;

        private SpriteRenderer _shieldHexRenderer;
        private SpriteRenderer[] _wardRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatBarrierAegisHexOverhaul Instance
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
        public bool IsAegisBarrierActive => _isActive;
        public int WardRendererCount => WardCount;
        public SpriteRenderer ShieldHexRenderer => _shieldHexRenderer;
        public SpriteRenderer[] WardRenderers => _wardRenderers;

        public int ActiveWardCount
        {
            get
            {
                if (!_isActive || _wardRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _wardRenderers.Length; i++)
                {
                    if (_wardRenderers[i] != null && _wardRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveCombatBarrierAegisHexOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatBarrierAegisHexOverhaul>();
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

            StepAegisBarrier(Time.deltaTime);
        }

        public void TriggerAegisBarrier(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.15f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepAegisBarrier(float deltaTime)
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

            if (_shieldHexRenderer != null)
            {
                _shieldHexRenderer.enabled = false;
            }

            if (_wardRenderers != null)
            {
                for (int i = 0; i < _wardRenderers.Length; i++)
                {
                    if (_wardRenderers[i] != null)
                    {
                        _wardRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_shieldHexSprite);
            DestroySpriteAndTexture(ref s_wardMoteSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_shieldHexRenderer == null)
            {
                GameObject hexGo = new GameObject("CombatAegisShieldHex");
                hexGo.transform.SetParent(transform, false);
                _shieldHexRenderer = hexGo.AddComponent<SpriteRenderer>();
                _shieldHexRenderer.sprite = s_shieldHexSprite;
                _shieldHexRenderer.sortingOrder = SortingOrderBase;
                _shieldHexRenderer.enabled = false;
            }

            if (_wardRenderers == null || _wardRenderers.Length != WardCount)
            {
                _wardRenderers = new SpriteRenderer[WardCount];
                for (int i = 0; i < WardCount; i++)
                {
                    GameObject wardGo = new GameObject($"CombatAegisWardMote_{i}");
                    wardGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = wardGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_wardMoteSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _wardRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);
            float hexAlpha = Mathf.Sin(t * Mathf.PI);
            float hexScale = Mathf.Lerp(0.82f, 1.24f, easeOut);

            _shieldHexRenderer.enabled = true;
            _shieldHexRenderer.transform.position = _originWorldPos;
            _shieldHexRenderer.transform.localScale = new Vector3(hexScale, hexScale, 1f);
            _shieldHexRenderer.color = new Color(0.68f, 0.90f, 1.00f, Mathf.Clamp01(0.24f + hexAlpha * 0.72f));

            float orbitRadius = Mathf.Lerp(0.4375f, 0.625f, easeOut);
            for (int i = 0; i < WardCount; i++)
            {
                SpriteRenderer sr = _wardRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float angle = t * Mathf.PI * 1.75f + i * (Mathf.PI * 0.5f);
                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + Mathf.Cos(angle) * orbitRadius,
                    _originWorldPos.y + Mathf.Sin(angle) * orbitRadius * 0.72f,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI);
                bool goldWard = (i % 2 == 1);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = goldWard
                    ? new Color(1.00f, 0.91f, 0.58f, Mathf.Clamp01(0.22f + alpha * 0.78f))
                    : new Color(0.72f, 0.94f, 1.00f, Mathf.Clamp01(0.22f + alpha * 0.78f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_shieldHexSprite == null)
            {
                s_shieldHexSprite = BuildShieldHexSprite();
            }

            if (s_wardMoteSprite == null)
            {
                s_wardMoteSprite = BuildWardMoteSprite();
            }
        }

        private static Sprite BuildShieldHexSprite()
        {
            Texture2D tex = new Texture2D(HexTextureSize, HexTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatAegisHexTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 azure = new Color32(118, 206, 252, 220);
            Color32 goldTrim = new Color32(252, 232, 152, 255);
            Color32 fill = new Color32(148, 224, 255, 80);

            Color32[] pixels = new Color32[HexTextureSize * HexTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (HexTextureSize - 1) * 0.5f;
            for (int y = 0; y < HexTextureSize; y++)
            {
                for (int x = 0; x < HexTextureSize; x++)
                {
                    float dx = Mathf.Abs(x - center);
                    float dy = Mathf.Abs(y - center);
                    float hexMetric = Mathf.Max(dy, dx * 0.866f + dy * 0.5f);

                    if (hexMetric >= 6.8f && hexMetric <= 8.4f)
                    {
                        bool corner = dx <= 1.2f || dy <= 1.2f;
                        pixels[y * HexTextureSize + x] = corner ? goldTrim : azure;
                    }
                    else if (hexMetric < 6.8f && ((x + y) % 3 == 0))
                    {
                        pixels[y * HexTextureSize + x] = fill;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, HexTextureSize, HexTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildWardMoteSprite()
        {
            Texture2D tex = new Texture2D(WardTextureSize, WardTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatAegisWardTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 rim = new Color32(156, 224, 255, 215);
            Color32 core = new Color32(255, 250, 224, 255);

            Color32[] pixels = new Color32[WardTextureSize * WardTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = WardTextureSize / 2;
            pixels[c * WardTextureSize + c] = core;
            pixels[(c - 1) * WardTextureSize + c] = rim;
            pixels[(c + 1) * WardTextureSize + c] = rim;
            pixels[c * WardTextureSize + (c - 1)] = rim;
            pixels[c * WardTextureSize + (c + 1)] = rim;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, WardTextureSize, WardTextureSize),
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
