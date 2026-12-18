using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 106 live on-screen town square stone fountain water jet shimmer and 4 basin ripples.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborFountainWaterJetShimmerOverhaul : MonoBehaviour
    {
        public const int RippleCount = 4;
        public const float PixelsPerUnit = 16f;

        private const int JetTextureWidth = 10;
        private const int JetTextureHeight = 14;
        private const int RippleTextureWidth = 10;
        private const int RippleTextureHeight = 4;
        private const int SortingOrderBase = 780;

        private static RpgLiveHarborFountainWaterJetShimmerOverhaul s_instance;
        private static Sprite s_waterJetSprite;
        private static Sprite s_basinRippleSprite;

        private SpriteRenderer _waterJetRenderer;
        private SpriteRenderer[] _rippleRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborFountainWaterJetShimmerOverhaul Instance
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
        public bool IsFountainActive => _isActive;
        public int RippleRendererCount => RippleCount;
        public SpriteRenderer WaterJetRenderer => _waterJetRenderer;
        public SpriteRenderer[] RippleRenderers => _rippleRenderers;

        public int ActiveRippleCount
        {
            get
            {
                if (!_isActive || _rippleRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _rippleRenderers.Length; i++)
                {
                    if (_rippleRenderers[i] != null && _rippleRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveHarborFountainWaterJetShimmerOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborFountainWaterJetShimmerOverhaul>();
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

            StepFountain(Time.deltaTime);
        }

        public void SetFountainActive(bool active, Vector3 fountainWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(fountainWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepFountain(float deltaTime)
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

            if (_waterJetRenderer != null)
            {
                _waterJetRenderer.enabled = false;
            }

            if (_rippleRenderers != null)
            {
                for (int i = 0; i < _rippleRenderers.Length; i++)
                {
                    if (_rippleRenderers[i] != null)
                    {
                        _rippleRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_waterJetSprite);
            DestroySpriteAndTexture(ref s_basinRippleSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_waterJetRenderer == null)
            {
                GameObject jetGo = new GameObject("TownFountainWaterJet");
                jetGo.transform.SetParent(transform, false);
                _waterJetRenderer = jetGo.AddComponent<SpriteRenderer>();
                _waterJetRenderer.sprite = s_waterJetSprite;
                _waterJetRenderer.sortingOrder = SortingOrderBase;
                _waterJetRenderer.enabled = false;
            }

            if (_rippleRenderers == null || _rippleRenderers.Length != RippleCount)
            {
                _rippleRenderers = new SpriteRenderer[RippleCount];
                for (int i = 0; i < RippleCount; i++)
                {
                    GameObject rippleGo = new GameObject($"TownFountainBasinRipple_{i}");
                    rippleGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = rippleGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_basinRippleSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _rippleRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 5.2f);

            _waterJetRenderer.enabled = true;
            _waterJetRenderer.transform.position = QuantizeToPixelGrid(new Vector3(
                _originWorldPos.x,
                _originWorldPos.y + 0.375f,
                _originWorldPos.z));
            _waterJetRenderer.transform.localScale = new Vector3(Mathf.Lerp(0.92f, 1.08f, pulse), Mathf.Lerp(0.94f, 1.10f, pulse), 1f);
            _waterJetRenderer.color = new Color(0.84f, 0.96f, 1.00f, Mathf.Lerp(0.74f, 0.98f, pulse));

            for (int i = 0; i < RippleCount; i++)
            {
                SpriteRenderer sr = _rippleRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * (0.85f + i * 0.10f) + i * 0.25f, 1f);
                float offsetX = (i - 1.5f) * 0.3125f;
                float offsetY = -0.1875f + (i % 2 == 0 ? 0.0625f : -0.0625f);
                float scaleX = Mathf.Lerp(0.75f, 1.35f, cycle);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + offsetX,
                    _originWorldPos.y + offsetY,
                    _originWorldPos.z);

                float alpha = (1f - cycle) * 0.85f;
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = new Vector3(scaleX, 1f, 1f);
                sr.color = new Color(0.88f, 0.98f, 1.00f, Mathf.Clamp01(0.14f + alpha));
            }
        }

        private static void EnsureSprites()
        {
            if (s_waterJetSprite == null)
            {
                s_waterJetSprite = BuildWaterJetSprite();
            }

            if (s_basinRippleSprite == null)
            {
                s_basinRippleSprite = BuildBasinRippleSprite();
            }
        }

        private static Sprite BuildWaterJetSprite()
        {
            Texture2D tex = new Texture2D(JetTextureWidth, JetTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveTownFountainJetTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 azure = new Color32(132, 214, 248, 220);
            Color32 foam = new Color32(242, 252, 255, 255);

            Color32[] pixels = new Color32[JetTextureWidth * JetTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int y = 0; y < JetTextureHeight; y++)
            {
                int halfSpan = (y >= JetTextureHeight - 4) ? 3 : 1;
                for (int x = 4 - halfSpan; x <= 5 + halfSpan; x++)
                {
                    if (x >= 0 && x < JetTextureWidth)
                    {
                        pixels[y * JetTextureWidth + x] = (x >= 4 && x <= 5 || y >= JetTextureHeight - 2) ? foam : azure;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, JetTextureWidth, JetTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildBasinRippleSprite()
        {
            Texture2D tex = new Texture2D(RippleTextureWidth, RippleTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveTownFountainRippleTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 shimmer = new Color32(182, 236, 255, 210);
            Color32 highlight = new Color32(248, 254, 255, 255);

            Color32[] pixels = new Color32[RippleTextureWidth * RippleTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 1; x < RippleTextureWidth - 1; x++)
            {
                pixels[1 * RippleTextureWidth + x] = (x >= 3 && x <= 6) ? highlight : shimmer;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, RippleTextureWidth, RippleTextureHeight),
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
