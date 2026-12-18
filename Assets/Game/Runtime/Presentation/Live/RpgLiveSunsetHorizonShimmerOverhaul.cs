using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art harbor golden-hour sunset water shimmer & glints:
    /// renders 3 pooled 16x3 coral-gold horizon reflection bars and 3 pooled 3x3
    /// twinkling gold-ivory water glints quantized to the 1/16 world-unit pixel grid.
    /// Dormant until explicitly activated via SetSunsetShimmerActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveSunsetHorizonShimmerOverhaul : MonoBehaviour
    {
        public const int ShimmerBarCount = 3;
        public const int GlintCount = 3;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int BarSortingOrder = 34;
        private const int GlintSortingOrder = 37;

        private static readonly float[] BarOffsetY = { 0.25f, 0.0f, -0.25f };
        private static readonly float[] BarBaseScaleX = { 1.15f, 0.92f, 0.70f };
        private static readonly float[] BarPhase = { 0.0f, 1.9f, 3.8f };

        private static readonly float[] GlintOffsetX = { -0.375f, 0.0625f, 0.3125f };
        private static readonly float[] GlintOffsetY = { 0.1875f, -0.0625f, -0.1875f };
        private static readonly float[] GlintPhase = { 0.5f, 2.6f, 4.7f };

        private static RpgLiveSunsetHorizonShimmerOverhaul s_instance;
        private static Texture2D s_barTexture;
        private static Sprite s_barSprite;
        private static Texture2D s_glintTexture;
        private static Sprite s_glintSprite;

        private SpriteRenderer[] _barRenderers;
        private SpriteRenderer[] _glintRenderers;
        private bool _isSunsetShimmerActive;
        private Vector3 _originWorld;
        private float _elapsedTime;

        public static RpgLiveSunsetHorizonShimmerOverhaul Instance
        {
            get
            {
                if (s_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return s_instance;
            }
        }

        public bool IsSunsetShimmerActive => _isSunsetShimmerActive;
        public int ShimmerBarRendererCount => ShimmerBarCount;
        public int GlintRendererCount => GlintCount;
        public float ElapsedTime => _elapsedTime;

        public SpriteRenderer GetShimmerBarRenderer(int index)
        {
            if (_barRenderers == null || index < 0 || index >= _barRenderers.Length)
            {
                return null;
            }

            return _barRenderers[index];
        }

        public SpriteRenderer GetGlintRenderer(int index)
        {
            if (_glintRenderers == null || index < 0 || index >= _glintRenderers.Length)
            {
                return null;
            }

            return _glintRenderers[index];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_instance != null)
            {
                return;
            }

            var host = new GameObject("RpgLiveSunsetHorizonShimmerOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveSunsetHorizonShimmerOverhaul>();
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
        }

        private void LateUpdate()
        {
            if (!_isSunsetShimmerActive)
            {
                return;
            }

            AdvanceEffect(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        public void SetSunsetShimmerActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isSunsetShimmerActive = active;

            if (!active)
            {
                _elapsedTime = 0f;
                DisableAllRenderers();
                return;
            }

            EnsureRenderers();
            ApplyFrameState(_elapsedTime);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isSunsetShimmerActive)
            {
                return;
            }

            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            _elapsedTime += deltaTime;
            ApplyFrameState(_elapsedTime);
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_barSprite);
            DestroyUnityObject(ref s_barTexture);
            DestroyUnityObject(ref s_glintSprite);
            DestroyUnityObject(ref s_glintTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_barRenderers == null || _barRenderers.Length != ShimmerBarCount)
            {
                _barRenderers = new SpriteRenderer[ShimmerBarCount];
                for (int i = 0; i < ShimmerBarCount; i++)
                {
                    var obj = new GameObject("SunsetHorizonBar_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_barSprite;
                    sr.sortingOrder = BarSortingOrder;
                    sr.enabled = false;
                    _barRenderers[i] = sr;
                }
            }

            if (_glintRenderers == null || _glintRenderers.Length != GlintCount)
            {
                _glintRenderers = new SpriteRenderer[GlintCount];
                for (int i = 0; i < GlintCount; i++)
                {
                    var obj = new GameObject("SunsetHorizonGlint_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_glintSprite;
                    sr.sortingOrder = GlintSortingOrder;
                    sr.enabled = false;
                    _glintRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_barRenderers != null)
            {
                for (int i = 0; i < _barRenderers.Length; i++)
                {
                    if (_barRenderers[i] != null)
                    {
                        _barRenderers[i].enabled = false;
                    }
                }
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

        private void ApplyFrameState(float elapsed)
        {
            if (_barRenderers != null)
            {
                for (int i = 0; i < _barRenderers.Length; i++)
                {
                    SpriteRenderer sr = _barRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float swayX = Mathf.Sin(elapsed * 1.4f + BarPhase[i]) * 0.125f;
                    float stretch = BarBaseScaleX[i] * (0.88f + 0.24f * (0.5f + 0.5f * Mathf.Cos(elapsed * 2.1f + BarPhase[i])));
                    float alpha = 0.44f + 0.30f * (0.5f + 0.5f * Mathf.Sin(elapsed * 1.8f + BarPhase[i]));

                    sr.transform.position = Quantize(new Vector3(
                        _originWorld.x + swayX,
                        _originWorld.y + BarOffsetY[i],
                        _originWorld.z));
                    sr.transform.localScale = new Vector3(stretch, 1f, 1f);
                    sr.color = new Color(1.0f, 0.74f, 0.42f, Mathf.Clamp01(alpha));
                    sr.enabled = true;
                }
            }

            if (_glintRenderers != null)
            {
                for (int i = 0; i < _glintRenderers.Length; i++)
                {
                    SpriteRenderer sr = _glintRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * 3.4f + GlintPhase[i]);
                    float alpha = 0.20f + 0.76f * pulse * pulse;

                    sr.transform.position = Quantize(new Vector3(
                        _originWorld.x + GlintOffsetX[i],
                        _originWorld.y + GlintOffsetY[i],
                        _originWorld.z));
                    sr.color = new Color(1.0f, 0.94f, 0.70f, Mathf.Clamp01(alpha));
                    sr.enabled = alpha > 0.04f;
                }
            }
        }

        private static Vector3 Quantize(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x / PixelStep) * PixelStep,
                Mathf.Round(pos.y / PixelStep) * PixelStep,
                pos.z);
        }

        private static void EnsureSprites()
        {
            if (s_barSprite == null || s_barTexture == null)
            {
                s_barTexture = BuildBarTexture();
                s_barSprite = Sprite.Create(
                    s_barTexture,
                    new Rect(0, 0, s_barTexture.width, s_barTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_glintSprite == null || s_glintTexture == null)
            {
                s_glintTexture = BuildGlintTexture();
                s_glintSprite = Sprite.Create(
                    s_glintTexture,
                    new Rect(0, 0, s_glintTexture.width, s_glintTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildBarTexture()
        {
            const int width = 16;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveSunsetBarTex"
            };

            var pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float ratio = (float)x / (width - 1);
                float taper = Mathf.Sin(ratio * Mathf.PI);

                for (int y = 0; y < height; y++)
                {
                    float rowWeight = y == 1 ? 1.0f : 0.45f;
                    byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(235f * taper * rowWeight), 0, 255);
                    pixels[y * width + x] = new Color32(255, 214, 132, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildGlintTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveSunsetGlintTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(255, 214, 120, 185);
            Color32 core = new Color32(255, 252, 234, 255);

            Color32[] pixels =
            {
                clear, gold,  clear,
                gold,  core,  gold,
                clear, gold,  clear
            };

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyUnityObject<T>(ref T obj) where T : UnityEngine.Object
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }

            obj = null;
        }
    }
}
