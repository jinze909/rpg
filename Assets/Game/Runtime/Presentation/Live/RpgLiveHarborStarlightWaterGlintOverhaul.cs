using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 90 live on-screen harbor night-water starlight glint and gentle moon-ripple reflections.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborStarlightWaterGlintOverhaul : MonoBehaviour
    {
        public const int GlintCount = 5;
        public const float PixelsPerUnit = 16f;

        private const int GlintTextureWidth = 9;
        private const int GlintTextureHeight = 5;
        private const int SortingOrderBase = 660;

        private static readonly Vector2[] s_glintOffsets =
        {
            new Vector2(-0.875f,  0.1875f),
            new Vector2(-0.375f, -0.1250f),
            new Vector2( 0.0625f, 0.2500f),
            new Vector2( 0.5000f,-0.1875f),
            new Vector2( 0.9375f, 0.0625f)
        };

        private static RpgLiveHarborStarlightWaterGlintOverhaul s_instance;
        private static Sprite s_starlightGlintSprite;

        private SpriteRenderer[] _glintRenderers;
        private Vector3 _waterOriginWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborStarlightWaterGlintOverhaul Instance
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
        public bool IsStarlightGlintActive => _isActive;
        public int GlintRendererCount => GlintCount;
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

            GameObject host = new GameObject(nameof(RpgLiveHarborStarlightWaterGlintOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborStarlightWaterGlintOverhaul>();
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

            StepStarlightGlint(Time.deltaTime);
        }

        public void SetStarlightGlintActive(bool active, Vector3 waterOriginWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _waterOriginWorldPos = QuantizeToPixelGrid(waterOriginWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepStarlightGlint(float deltaTime)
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
            if (s_starlightGlintSprite == null)
            {
                return;
            }

            Texture2D tex = s_starlightGlintSprite.texture;
            if (Application.isPlaying)
            {
                Destroy(s_starlightGlintSprite);
                if (tex != null)
                {
                    Destroy(tex);
                }
            }
            else
            {
                DestroyImmediate(s_starlightGlintSprite);
                if (tex != null)
                {
                    DestroyImmediate(tex);
                }
            }

            s_starlightGlintSprite = null;
        }

        private void EnsureRenderers()
        {
            if (s_starlightGlintSprite == null)
            {
                s_starlightGlintSprite = BuildStarlightGlintSprite();
            }

            if (_glintRenderers == null || _glintRenderers.Length != GlintCount)
            {
                _glintRenderers = new SpriteRenderer[GlintCount];
                for (int i = 0; i < GlintCount; i++)
                {
                    GameObject glintGo = new GameObject($"HarborStarlightGlint_{i}");
                    glintGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = glintGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_starlightGlintSprite;
                    sr.sortingOrder = SortingOrderBase + i;
                    sr.enabled = false;
                    _glintRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            for (int i = 0; i < GlintCount; i++)
            {
                SpriteRenderer sr = _glintRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float phase = _elapsedSeconds * (2.4f + i * 0.35f) + i * 1.15f;
                float twinkle = 0.5f + 0.5f * Mathf.Sin(phase);
                float driftX = Mathf.Sin(phase * 0.65f) * 0.09375f;
                float bobY = Mathf.Cos(phase * 0.80f) * 0.0625f;

                Vector2 baseOffset = s_glintOffsets[i];
                Vector3 rawPos = new Vector3(
                    _waterOriginWorldPos.x + baseOffset.x + driftX,
                    _waterOriginWorldPos.y + baseOffset.y + bobY,
                    _waterOriginWorldPos.z);

                bool warmStar = (i % 2 == 0);
                Color tint = warmStar
                    ? new Color(1.00f, 0.95f, 0.78f, Mathf.Lerp(0.26f, 0.94f, twinkle))
                    : new Color(0.78f, 0.92f, 1.00f, Mathf.Lerp(0.24f, 0.92f, twinkle));

                float scaleX = Mathf.Lerp(0.85f, 1.20f, twinkle);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = new Vector3(scaleX, 1f, 1f);
                sr.color = tint;
            }
        }

        private static Sprite BuildStarlightGlintSprite()
        {
            Texture2D tex = new Texture2D(GlintTextureWidth, GlintTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborStarlightGlintTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 shimmer = new Color32(192, 228, 255, 190);
            Color32 core = new Color32(252, 254, 255, 255);

            Color32[] pixels = new Color32[GlintTextureWidth * GlintTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int cy = GlintTextureHeight / 2;
            int cx = GlintTextureWidth / 2;

            for (int x = 1; x < GlintTextureWidth - 1; x++)
            {
                pixels[cy * GlintTextureWidth + x] = Mathf.Abs(x - cx) <= 1 ? core : shimmer;
            }

            pixels[(cy - 1) * GlintTextureWidth + cx] = shimmer;
            pixels[(cy + 1) * GlintTextureWidth + cx] = shimmer;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, GlintTextureWidth, GlintTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }
    }
}
