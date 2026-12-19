using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 113 live on-screen harbor master desk brass oil-lamp warm pool and 4 floating map-dust motes.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborTideChartLanternMoteOverhaul : MonoBehaviour
    {
        public const int MoteCount = 4;
        public const float PixelsPerUnit = 16f;

        private const int PoolTextureSize = 20;
        private const int MoteTextureSize = 4;
        private const int SortingOrderBase = 836;

        private static RpgLiveHarborTideChartLanternMoteOverhaul s_instance;
        private static Sprite s_lampPoolSprite;
        private static Sprite s_mapDustSprite;

        private SpriteRenderer _lampPoolRenderer;
        private SpriteRenderer[] _moteRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborTideChartLanternMoteOverhaul Instance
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
        public bool IsDeskLampActive => _isActive;
        public int MoteRendererCount => MoteCount;
        public SpriteRenderer LampPoolRenderer => _lampPoolRenderer;
        public SpriteRenderer[] MoteRenderers => _moteRenderers;

        public int ActiveMoteCount
        {
            get
            {
                if (!_isActive || _moteRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _moteRenderers.Length; i++)
                {
                    if (_moteRenderers[i] != null && _moteRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveHarborTideChartLanternMoteOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborTideChartLanternMoteOverhaul>();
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

            StepDeskLamp(Time.deltaTime);
        }

        public void SetDeskLampActive(bool active, Vector3 deskWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(deskWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepDeskLamp(float deltaTime)
        {
            if (!_isActive)
            {
                return;
            }

            _elapsedSeconds += Mathf.Max(0f, deltaTime);
            ApplyVisualState();
        }

        public void SetDormant()
        {
            _isActive = false;
            _elapsedSeconds = 0f;

            if (_lampPoolRenderer != null)
            {
                _lampPoolRenderer.enabled = false;
            }

            if (_moteRenderers != null)
            {
                for (int i = 0; i < _moteRenderers.Length; i++)
                {
                    if (_moteRenderers[i] != null)
                    {
                        _moteRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_lampPoolSprite);
            DestroySpriteAndTexture(ref s_mapDustSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_lampPoolRenderer == null)
            {
                GameObject poolGo = new GameObject("HarborDeskLampPool");
                poolGo.transform.SetParent(transform, false);
                _lampPoolRenderer = poolGo.AddComponent<SpriteRenderer>();
                _lampPoolRenderer.sprite = s_lampPoolSprite;
                _lampPoolRenderer.sortingOrder = SortingOrderBase;
                _lampPoolRenderer.enabled = false;
            }

            if (_moteRenderers == null || _moteRenderers.Length != MoteCount)
            {
                _moteRenderers = new SpriteRenderer[MoteCount];
                for (int i = 0; i < MoteCount; i++)
                {
                    GameObject moteGo = new GameObject($"HarborDeskMapDust_{i}");
                    moteGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = moteGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_mapDustSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _moteRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 3.1f);

            _lampPoolRenderer.enabled = true;
            _lampPoolRenderer.transform.position = _originWorldPos;
            _lampPoolRenderer.transform.localScale = new Vector3(Mathf.Lerp(0.95f, 1.07f, pulse), Mathf.Lerp(0.72f, 0.80f, pulse), 1f);
            _lampPoolRenderer.color = new Color(1.00f, 0.84f, 0.46f, Mathf.Lerp(0.28f, 0.46f, pulse));

            for (int i = 0; i < MoteCount; i++)
            {
                SpriteRenderer sr = _moteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * (0.45f + i * 0.06f) + i * 0.25f, 1f);
                float spreadX = (i - 1.5f) * 0.25f + Mathf.Sin(cycle * Mathf.PI * 2f + i) * 0.0625f;
                float riseY = Mathf.Lerp(0.0625f, 0.7500f, cycle);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + spreadX,
                    _originWorldPos.y + riseY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(cycle * Mathf.PI) * 0.78f;
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, 0.94f, 0.72f, Mathf.Clamp01(0.16f + alpha));
            }
        }

        private static void EnsureSprites()
        {
            if (s_lampPoolSprite == null)
            {
                s_lampPoolSprite = BuildLampPoolSprite();
            }

            if (s_mapDustSprite == null)
            {
                s_mapDustSprite = BuildMapDustSprite();
            }
        }

        private static Sprite BuildLampPoolSprite()
        {
            Texture2D tex = new Texture2D(PoolTextureSize, PoolTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborDeskLampPoolTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 outer = new Color32(246, 188, 86, 110);
            Color32 core = new Color32(255, 236, 162, 195);

            Color32[] pixels = new Color32[PoolTextureSize * PoolTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (PoolTextureSize - 1) * 0.5f;
            for (int y = 0; y < PoolTextureSize; y++)
            {
                for (int x = 0; x < PoolTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist <= 4.5f)
                    {
                        pixels[y * PoolTextureSize + x] = core;
                    }
                    else if (dist <= 8.6f)
                    {
                        pixels[y * PoolTextureSize + x] = outer;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, PoolTextureSize, PoolTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildMapDustSprite()
        {
            Texture2D tex = new Texture2D(MoteTextureSize, MoteTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborDeskMapDustTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 dust = new Color32(255, 244, 198, 240);

            Color32[] pixels = new Color32[MoteTextureSize * MoteTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * MoteTextureSize + 1] = dust;
            pixels[1 * MoteTextureSize + 2] = dust;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, MoteTextureSize, MoteTextureSize),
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
