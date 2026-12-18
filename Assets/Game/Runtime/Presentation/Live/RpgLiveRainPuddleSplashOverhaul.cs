using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art harbor rain puddle concentric ripple splashes:
    /// renders 4 pooled 11x7 translucent silver-aqua puddle ripple rings popping at
    /// staggered phases across wet cobbles on the 1/16 world-unit pixel grid.
    /// Dormant until explicitly activated via SetRainSplashesActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveRainPuddleSplashOverhaul : MonoBehaviour
    {
        public const int SplashRingCount = 4;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int SplashSortingOrder = 35;
        private const float SplashCycleSeconds = 1.25f;

        private static readonly float[] SplashPhaseOffset = { 0.00f, 0.27f, 0.54f, 0.79f };
        private static readonly float[] SplashOffsetX = { -0.5625f, -0.125f, 0.25f, 0.625f };
        private static readonly float[] SplashOffsetY = { 0.1875f, -0.25f, 0.125f, -0.1875f };

        private static RpgLiveRainPuddleSplashOverhaul s_instance;
        private static Texture2D s_rippleTexture;
        private static Sprite s_rippleSprite;

        private SpriteRenderer[] _splashRenderers;
        private bool _isRainSplashesActive;
        private Vector3 _originWorld;
        private float _elapsedTime;

        public static RpgLiveRainPuddleSplashOverhaul Instance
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

        public bool IsRainSplashesActive => _isRainSplashesActive;
        public int SplashRingRendererCount => SplashRingCount;
        public float ElapsedTime => _elapsedTime;

        public SpriteRenderer GetSplashRingRenderer(int index)
        {
            if (_splashRenderers == null || index < 0 || index >= _splashRenderers.Length)
            {
                return null;
            }

            return _splashRenderers[index];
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

            var host = new GameObject("RpgLiveRainPuddleSplashOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveRainPuddleSplashOverhaul>();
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
            if (!_isRainSplashesActive)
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

        public void SetRainSplashesActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isRainSplashesActive = active;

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
            if (!_isRainSplashesActive)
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
            DestroyUnityObject(ref s_rippleSprite);
            DestroyUnityObject(ref s_rippleTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_splashRenderers == null || _splashRenderers.Length != SplashRingCount)
            {
                _splashRenderers = new SpriteRenderer[SplashRingCount];
                for (int i = 0; i < SplashRingCount; i++)
                {
                    var obj = new GameObject("RainPuddleSplashRing_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_rippleSprite;
                    sr.sortingOrder = SplashSortingOrder;
                    sr.enabled = false;
                    _splashRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_splashRenderers != null)
            {
                for (int i = 0; i < _splashRenderers.Length; i++)
                {
                    if (_splashRenderers[i] != null)
                    {
                        _splashRenderers[i].enabled = false;
                    }
                }
            }
        }

        private void ApplyFrameState(float elapsed)
        {
            if (_splashRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _splashRenderers.Length; i++)
            {
                SpriteRenderer sr = _splashRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float t = Mathf.Repeat(elapsed / SplashCycleSeconds + SplashPhaseOffset[i], 1f);
                float scale = Mathf.Lerp(0.45f, 1.35f, t);
                float alpha = t < 0.15f
                    ? Mathf.Lerp(0.25f, 0.72f, t / 0.15f)
                    : Mathf.Lerp(0.72f, 0.0f, (t - 0.15f) / 0.85f);

                sr.transform.position = Quantize(new Vector3(
                    _originWorld.x + SplashOffsetX[i],
                    _originWorld.y + SplashOffsetY[i],
                    _originWorld.z));
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.color = new Color(0.80f, 0.92f, 1.0f, Mathf.Clamp01(alpha));
                sr.enabled = alpha > 0.03f;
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
            if (s_rippleSprite == null || s_rippleTexture == null)
            {
                s_rippleTexture = BuildRippleTexture();
                s_rippleSprite = Sprite.Create(
                    s_rippleTexture,
                    new Rect(0, 0, s_rippleTexture.width, s_rippleTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildRippleTexture()
        {
            const int width = 11;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveRainPuddleRippleTex"
            };

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;
            float rx = 4.6f;
            float ry = 2.6f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 c = new Color32(0, 0, 0, 0);

                    if (dist >= 0.72f && dist <= 1.08f)
                    {
                        byte alpha = dist >= 0.84f && dist <= 0.98f ? (byte)230 : (byte)130;
                        c = new Color32(230, 246, 255, alpha);
                    }

                    pixels[y * width + x] = c;
                }
            }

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
