using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 95 live on-screen harbor breakwater rolling sea-foam crest and 4 sea-spray droplets.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborTideFoamCrestOverhaul : MonoBehaviour
    {
        public const int DropletCount = 4;
        public const float PixelsPerUnit = 16f;

        private const int FoamTextureWidth = 22;
        private const int FoamTextureHeight = 8;
        private const int DropletTextureSize = 4;
        private const int SortingOrderBase = 694;

        private static RpgLiveHarborTideFoamCrestOverhaul s_instance;
        private static Sprite s_foamCrestSprite;
        private static Sprite s_sprayDropletSprite;

        private SpriteRenderer _foamCrestRenderer;
        private SpriteRenderer[] _dropletRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborTideFoamCrestOverhaul Instance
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
        public bool IsTideFoamActive => _isActive;
        public int DropletRendererCount => DropletCount;
        public SpriteRenderer FoamCrestRenderer => _foamCrestRenderer;
        public SpriteRenderer[] DropletRenderers => _dropletRenderers;

        public int ActiveDropletCount
        {
            get
            {
                if (!_isActive || _dropletRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _dropletRenderers.Length; i++)
                {
                    if (_dropletRenderers[i] != null && _dropletRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveHarborTideFoamCrestOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborTideFoamCrestOverhaul>();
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

            StepTideFoam(Time.deltaTime);
        }

        public void SetTideFoamActive(bool active, Vector3 breakwaterWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(breakwaterWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepTideFoam(float deltaTime)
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

            if (_foamCrestRenderer != null)
            {
                _foamCrestRenderer.enabled = false;
            }

            if (_dropletRenderers != null)
            {
                for (int i = 0; i < _dropletRenderers.Length; i++)
                {
                    if (_dropletRenderers[i] != null)
                    {
                        _dropletRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_foamCrestSprite);
            DestroySpriteAndTexture(ref s_sprayDropletSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_foamCrestRenderer == null)
            {
                GameObject foamGo = new GameObject("HarborTideFoamCrest");
                foamGo.transform.SetParent(transform, false);
                _foamCrestRenderer = foamGo.AddComponent<SpriteRenderer>();
                _foamCrestRenderer.sprite = s_foamCrestSprite;
                _foamCrestRenderer.sortingOrder = SortingOrderBase;
                _foamCrestRenderer.enabled = false;
            }

            if (_dropletRenderers == null || _dropletRenderers.Length != DropletCount)
            {
                _dropletRenderers = new SpriteRenderer[DropletCount];
                for (int i = 0; i < DropletCount; i++)
                {
                    GameObject dropletGo = new GameObject($"HarborTideSprayDroplet_{i}");
                    dropletGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = dropletGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_sprayDropletSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _dropletRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            float surge = 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 2.6f);
            float crestOffsetY = Mathf.Lerp(-0.0625f, 0.125f, surge);
            float crestScaleX = Mathf.Lerp(0.92f, 1.14f, surge);

            _foamCrestRenderer.enabled = true;
            _foamCrestRenderer.transform.position = QuantizeToPixelGrid(new Vector3(
                _originWorldPos.x,
                _originWorldPos.y + crestOffsetY,
                _originWorldPos.z));
            _foamCrestRenderer.transform.localScale = new Vector3(crestScaleX, 1f, 1f);
            _foamCrestRenderer.color = new Color(0.88f, 0.97f, 1.00f, Mathf.Lerp(0.55f, 0.96f, surge));

            for (int i = 0; i < DropletCount; i++)
            {
                SpriteRenderer sr = _dropletRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * (0.95f + i * 0.12f) + i * 0.25f, 1f);
                float spreadX = (i - 1.5f) * 0.3125f + Mathf.Lerp(0f, (i < 2 ? -0.1875f : 0.1875f), cycle);
                float arcY = Mathf.Sin(cycle * Mathf.PI) * (0.3125f + (i % 2) * 0.125f);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + spreadX,
                    _originWorldPos.y + 0.125f + arcY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(cycle * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(0.92f, 0.98f, 1.00f, Mathf.Clamp01(0.18f + alpha * 0.82f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_foamCrestSprite == null)
            {
                s_foamCrestSprite = BuildFoamCrestSprite();
            }

            if (s_sprayDropletSprite == null)
            {
                s_sprayDropletSprite = BuildSprayDropletSprite();
            }
        }

        private static Sprite BuildFoamCrestSprite()
        {
            Texture2D tex = new Texture2D(FoamTextureWidth, FoamTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborTideFoamTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 seaMist = new Color32(158, 224, 248, 210);
            Color32 foamWhite = new Color32(242, 252, 255, 255);

            Color32[] pixels = new Color32[FoamTextureWidth * FoamTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 1; x < FoamTextureWidth - 1; x++)
            {
                int crestY = 3 + ((x % 5 == 2) ? 2 : (x % 3 == 0 ? 1 : 0));
                pixels[crestY * FoamTextureWidth + x] = foamWhite;
                if (crestY > 0)
                {
                    pixels[(crestY - 1) * FoamTextureWidth + x] = seaMist;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, FoamTextureWidth, FoamTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildSprayDropletSprite()
        {
            Texture2D tex = new Texture2D(DropletTextureSize, DropletTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborTideSprayTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 mist = new Color32(174, 232, 252, 215);
            Color32 core = new Color32(248, 254, 255, 255);

            Color32[] pixels = new Color32[DropletTextureSize * DropletTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * DropletTextureSize + 1] = core;
            pixels[1 * DropletTextureSize + 2] = core;
            pixels[2 * DropletTextureSize + 1] = mist;
            pixels[2 * DropletTextureSize + 2] = mist;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, DropletTextureSize, DropletTextureSize),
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
