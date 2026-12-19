using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 97 live on-screen coastal pier pennant wind-streamer and 4 drifting sea-breeze ribbons.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborWindvaneBreezeStreamerOverhaul : MonoBehaviour
    {
        public const int RibbonCount = 4;
        public const float PixelsPerUnit = 16f;

        private const int PennantTextureWidth = 14;
        private const int PennantTextureHeight = 6;
        private const int RibbonTextureWidth = 10;
        private const int RibbonTextureHeight = 3;
        private const int SortingOrderBase = 708;

        private static RpgLiveHarborWindvaneBreezeStreamerOverhaul s_instance;
        private static Sprite s_pennantSprite;
        private static Sprite s_breezeRibbonSprite;

        private SpriteRenderer _pennantRenderer;
        private SpriteRenderer[] _ribbonRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborWindvaneBreezeStreamerOverhaul Instance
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
        public bool IsWindStreamerActive => _isActive;
        public int RibbonRendererCount => RibbonCount;
        public SpriteRenderer PennantRenderer => _pennantRenderer;
        public SpriteRenderer[] RibbonRenderers => _ribbonRenderers;

        public int ActiveRibbonCount
        {
            get
            {
                if (!_isActive || _ribbonRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _ribbonRenderers.Length; i++)
                {
                    if (_ribbonRenderers[i] != null && _ribbonRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveHarborWindvaneBreezeStreamerOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborWindvaneBreezeStreamerOverhaul>();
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

            StepWindStreamer(Time.deltaTime);
        }

        public void SetWindStreamerActive(bool active, Vector3 pierWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(pierWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepWindStreamer(float deltaTime)
        {
            if (!_isActive)
            {
                return;
            }

            // Scene/prop cleanup can destroy individual child renderers while this host persists.
            EnsureRenderers();
            _elapsedSeconds += Mathf.Max(0f, deltaTime);
            ApplyVisualState();
        }

        public void SetDormant()
        {
            _isActive = false;
            _elapsedSeconds = 0f;

            if (_pennantRenderer != null)
            {
                _pennantRenderer.enabled = false;
            }

            if (_ribbonRenderers != null)
            {
                for (int i = 0; i < _ribbonRenderers.Length; i++)
                {
                    if (_ribbonRenderers[i] != null)
                    {
                        _ribbonRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_pennantSprite);
            DestroySpriteAndTexture(ref s_breezeRibbonSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_pennantRenderer == null)
            {
                GameObject pennantGo = new GameObject("HarborWindvanePennant");
                pennantGo.transform.SetParent(transform, false);
                _pennantRenderer = pennantGo.AddComponent<SpriteRenderer>();
                _pennantRenderer.sprite = s_pennantSprite;
                _pennantRenderer.sortingOrder = SortingOrderBase;
                _pennantRenderer.enabled = false;
            }

            if (_pennantRenderer.sprite != s_pennantSprite)
            {
                _pennantRenderer.sprite = s_pennantSprite;
            }

            if (_ribbonRenderers == null || _ribbonRenderers.Length != RibbonCount)
            {
                _ribbonRenderers = new SpriteRenderer[RibbonCount];
            }

            for (int i = 0; i < RibbonCount; i++)
            {
                SpriteRenderer sr = _ribbonRenderers[i];
                if (sr == null)
                {
                    GameObject ribbonGo = new GameObject($"HarborSeaBreezeRibbon_{i}");
                    ribbonGo.transform.SetParent(transform, false);
                    sr = ribbonGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _ribbonRenderers[i] = sr;
                }

                if (sr.sprite != s_breezeRibbonSprite)
                {
                    sr.sprite = s_breezeRibbonSprite;
                }
            }
        }

        private void ApplyVisualState()
        {
            float flutter = Mathf.Sin(_elapsedSeconds * 6.8f);
            float pennantScaleX = 0.94f + 0.12f * flutter;

            _pennantRenderer.enabled = true;
            _pennantRenderer.transform.position = _originWorldPos;
            _pennantRenderer.transform.localScale = new Vector3(pennantScaleX, 1f, 1f);
            _pennantRenderer.color = new Color(1f, 1f, 1f, 0.96f);

            for (int i = 0; i < RibbonCount; i++)
            {
                SpriteRenderer sr = _ribbonRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * (0.72f + i * 0.09f) + i * 0.25f, 1f);
                float driftX = Mathf.Lerp(-0.1875f, 1.3125f, cycle);
                float bandY = (i - 1.5f) * 0.25f + Mathf.Sin(cycle * Mathf.PI * 2f + i) * 0.0625f;

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + driftX,
                    _originWorldPos.y + bandY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(cycle * Mathf.PI) * 0.62f;
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(0.92f, 0.98f, 1.00f, Mathf.Clamp01(0.12f + alpha));
            }
        }

        private static void EnsureSprites()
        {
            if (s_pennantSprite == null)
            {
                s_pennantSprite = BuildPennantSprite();
            }

            if (s_breezeRibbonSprite == null)
            {
                s_breezeRibbonSprite = BuildBreezeRibbonSprite();
            }
        }

        private static Sprite BuildPennantSprite()
        {
            Texture2D tex = new Texture2D(PennantTextureWidth, PennantTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborPennantTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 crimson = new Color32(204, 72, 62, 245);
            Color32 cream = new Color32(250, 238, 206, 255);

            Color32[] pixels = new Color32[PennantTextureWidth * PennantTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 0; x < PennantTextureWidth; x++)
            {
                int halfSpan = Mathf.Max(1, 3 - x / 5);
                int midY = 3 + ((x >= 5 && x <= 9) ? 0 : -1);
                for (int y = midY - halfSpan + 1; y <= midY + halfSpan - 1; y++)
                {
                    if (y >= 0 && y < PennantTextureHeight)
                    {
                        pixels[y * PennantTextureWidth + x] = (x % 4 == 1) ? cream : crimson;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, PennantTextureWidth, PennantTextureHeight),
                new Vector2(0.1f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildBreezeRibbonSprite()
        {
            Texture2D tex = new Texture2D(RibbonTextureWidth, RibbonTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborBreezeRibbonTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 mist = new Color32(216, 244, 255, 195);
            Color32 edge = new Color32(246, 252, 255, 245);

            Color32[] pixels = new Color32[RibbonTextureWidth * RibbonTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 1; x < RibbonTextureWidth - 1; x++)
            {
                int y = (x >= 3 && x <= 6) ? 2 : 1;
                pixels[y * RibbonTextureWidth + x] = (x >= 4 && x <= 5) ? edge : mist;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, RibbonTextureWidth, RibbonTextureHeight),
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
