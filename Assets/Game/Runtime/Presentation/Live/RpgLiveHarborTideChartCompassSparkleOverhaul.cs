using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 115 live on-screen harbor pier wayfinder stone compass rose glow and 4 cardinal glint sparks.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborTideChartCompassSparkleOverhaul : MonoBehaviour
    {
        public const int GlintCount = 4;
        public const float PixelsPerUnit = 16f;

        private const int CompassTextureSize = 20;
        private const int GlintTextureSize = 5;
        private const int SortingOrderBase = 852;

        private static readonly Vector2[] s_cardinalOffsets =
        {
            new Vector2( 0.0000f,  0.6250f),
            new Vector2( 0.6250f,  0.0000f),
            new Vector2( 0.0000f, -0.6250f),
            new Vector2(-0.6250f,  0.0000f)
        };

        private static RpgLiveHarborTideChartCompassSparkleOverhaul s_instance;
        private static Sprite s_compassRoseSprite;
        private static Sprite s_cardinalGlintSprite;

        private SpriteRenderer _compassRoseRenderer;
        private SpriteRenderer[] _glintRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborTideChartCompassSparkleOverhaul Instance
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
        public bool IsWayfinderCompassActive => _isActive;
        public int CardinalGlintCount => GlintCount;
        public SpriteRenderer CompassRoseRenderer => _compassRoseRenderer;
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

            GameObject host = new GameObject(nameof(RpgLiveHarborTideChartCompassSparkleOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborTideChartCompassSparkleOverhaul>();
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

            StepWayfinderCompass(Time.deltaTime);
        }

        public void SetWayfinderCompassActive(bool active, Vector3 plinthWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(plinthWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepWayfinderCompass(float deltaTime)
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

            if (_compassRoseRenderer != null)
            {
                _compassRoseRenderer.enabled = false;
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
            DestroySpriteAndTexture(ref s_compassRoseSprite);
            DestroySpriteAndTexture(ref s_cardinalGlintSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_compassRoseRenderer == null)
            {
                GameObject roseGo = new GameObject("WayfinderCompassRose");
                roseGo.transform.SetParent(transform, false);
                _compassRoseRenderer = roseGo.AddComponent<SpriteRenderer>();
                _compassRoseRenderer.sprite = s_compassRoseSprite;
                _compassRoseRenderer.sortingOrder = SortingOrderBase;
                _compassRoseRenderer.enabled = false;
            }

            if (_glintRenderers == null || _glintRenderers.Length != GlintCount)
            {
                _glintRenderers = new SpriteRenderer[GlintCount];
                for (int i = 0; i < GlintCount; i++)
                {
                    GameObject glintGo = new GameObject($"WayfinderCardinalGlint_{i}");
                    glintGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = glintGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_cardinalGlintSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _glintRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 2.6f);

            _compassRoseRenderer.enabled = true;
            _compassRoseRenderer.transform.position = _originWorldPos;
            _compassRoseRenderer.transform.localScale = new Vector3(Mathf.Lerp(0.94f, 1.06f, pulse), Mathf.Lerp(0.94f, 1.06f, pulse), 1f);
            _compassRoseRenderer.color = new Color(1.00f, 0.90f, 0.58f, Mathf.Lerp(0.36f, 0.72f, pulse));

            for (int i = 0; i < GlintCount; i++)
            {
                SpriteRenderer sr = _glintRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float twinkle = 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 3.4f + i * (Mathf.PI * 0.5f));
                Vector2 dir = s_cardinalOffsets[i];
                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + dir.x,
                    _originWorldPos.y + dir.y,
                    _originWorldPos.z);

                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, 0.95f, 0.74f, Mathf.Lerp(0.24f, 0.96f, twinkle));
            }
        }

        private static void EnsureSprites()
        {
            if (s_compassRoseSprite == null)
            {
                s_compassRoseSprite = BuildCompassRoseSprite();
            }

            if (s_cardinalGlintSprite == null)
            {
                s_cardinalGlintSprite = BuildCardinalGlintSprite();
            }
        }

        private static Sprite BuildCompassRoseSprite()
        {
            Texture2D tex = new Texture2D(CompassTextureSize, CompassTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveWayfinderCompassRoseTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 brass = new Color32(236, 192, 92, 220);
            Color32 ivory = new Color32(255, 248, 212, 255);

            Color32[] pixels = new Color32[CompassTextureSize * CompassTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (CompassTextureSize - 1) * 0.5f;
            for (int y = 0; y < CompassTextureSize; y++)
            {
                for (int x = 0; x < CompassTextureSize; x++)
                {
                    float dx = Mathf.Abs(x - center);
                    float dy = Mathf.Abs(y - center);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if ((dx <= 1.0f && dy <= 8.5f) || (dy <= 1.0f && dx <= 8.5f))
                    {
                        pixels[y * CompassTextureSize + x] = ivory;
                    }
                    else if (dist >= 5.8f && dist <= 7.2f)
                    {
                        pixels[y * CompassTextureSize + x] = brass;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, CompassTextureSize, CompassTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildCardinalGlintSprite()
        {
            Texture2D tex = new Texture2D(GlintTextureSize, GlintTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveWayfinderGlintTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(248, 214, 114, 215);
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
