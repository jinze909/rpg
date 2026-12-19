using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art story chapter banner ribbon unfurl & golden starlight flourish:
    /// renders a 24x7 midnight-navy & antique-gold ceremonial ribbon unfurling smoothly
    /// horizontally alongside 4 pooled 5x5 golden-ivory starlight glints on the 1/16 pixel grid.
    /// Dormant until triggered via TriggerChapterFlourish(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveChapterRibbonFlourishOverhaul : MonoBehaviour
    {
        public const int StarlightCount = 4;
        public const float DefaultEffectDuration = 1.20f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int RibbonSortingOrder = 54;
        private const int StarlightSortingOrder = 56;

        private static readonly float[] StarTargetX = { -0.875f, -0.4375f, 0.4375f, 0.875f };
        private static readonly float[] StarOffsetY = { 0.125f, -0.1875f, 0.1875f, -0.125f };
        private static readonly float[] StarPhase = { 0.2f, 1.8f, 3.4f, 5.0f };

        private static RpgLiveChapterRibbonFlourishOverhaul s_instance;
        private static Texture2D s_ribbonTexture;
        private static Sprite s_ribbonSprite;
        private static Texture2D s_starTexture;
        private static Sprite s_starSprite;

        private SpriteRenderer _ribbonRenderer;
        private SpriteRenderer[] _starRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveChapterRibbonFlourishOverhaul Instance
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

        public bool IsEffectActive => _isEffectActive;
        public SpriteRenderer RibbonRenderer => _ribbonRenderer;
        public int StarlightRendererCount => StarlightCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetStarlightRenderer(int index)
        {
            if (_starRenderers == null || index < 0 || index >= _starRenderers.Length)
            {
                return null;
            }

            return _starRenderers[index];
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

            var host = new GameObject("RpgLiveChapterRibbonFlourishOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveChapterRibbonFlourishOverhaul>();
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
            if (!_isEffectActive)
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

        public void TriggerChapterFlourish(Vector3 worldOrigin, float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
            _effectDuration = Mathf.Max(0.35f, duration);
            _elapsedTime = 0f;
            _isEffectActive = true;
            ApplyFrameState(0f);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isEffectActive)
            {
                return;
            }

            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            _elapsedTime += deltaTime;
            if (_elapsedTime >= _effectDuration)
            {
                StopEffect();
                return;
            }

            float normalized = Mathf.Clamp01(_elapsedTime / _effectDuration);
            ApplyFrameState(normalized);
        }

        public void StopEffect()
        {
            _isEffectActive = false;
            _elapsedTime = 0f;

            if (_ribbonRenderer != null)
            {
                _ribbonRenderer.enabled = false;
            }

            if (_starRenderers != null)
            {
                for (int i = 0; i < _starRenderers.Length; i++)
                {
                    if (_starRenderers[i] != null)
                    {
                        _starRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_ribbonSprite);
            DestroyUnityObject(ref s_ribbonTexture);
            DestroyUnityObject(ref s_starSprite);
            DestroyUnityObject(ref s_starTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_ribbonRenderer == null)
            {
                var obj = new GameObject("ChapterBannerRibbon");
                obj.transform.SetParent(transform, false);
                _ribbonRenderer = obj.AddComponent<SpriteRenderer>();
                _ribbonRenderer.sprite = s_ribbonSprite;
                _ribbonRenderer.sortingOrder = RibbonSortingOrder;
                _ribbonRenderer.enabled = false;
            }

            if (_starRenderers == null || _starRenderers.Length != StarlightCount)
            {
                _starRenderers = new SpriteRenderer[StarlightCount];
                for (int i = 0; i < StarlightCount; i++)
                {
                    var obj = new GameObject("ChapterFlourishStar_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_starSprite;
                    sr.sortingOrder = StarlightSortingOrder;
                    sr.enabled = false;
                    _starRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            float unfurlT = Mathf.Clamp01(normalizedTime / 0.30f);
            float unfurlEase = 1f - (1f - unfurlT) * (1f - unfurlT);
            float fadeEnvelope = normalizedTime < 0.15f
                ? Mathf.Lerp(0.25f, 1.0f, normalizedTime / 0.15f)
                : (normalizedTime > 0.72f
                    ? Mathf.Lerp(1.0f, 0.0f, (normalizedTime - 0.72f) / 0.28f)
                    : 1.0f);

            if (_ribbonRenderer != null)
            {
                float scaleX = Mathf.Lerp(0.15f, 1.0f, unfurlEase);
                _ribbonRenderer.transform.position = Quantize(_originWorld);
                _ribbonRenderer.transform.localScale = new Vector3(scaleX, 1f, 1f);
                _ribbonRenderer.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.92f * fadeEnvelope));
                _ribbonRenderer.enabled = fadeEnvelope > 0.02f;
            }

            if (_starRenderers != null)
            {
                for (int i = 0; i < _starRenderers.Length; i++)
                {
                    SpriteRenderer sr = _starRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float x = _originWorld.x + StarTargetX[i] * unfurlEase;
                    float y = _originWorld.y + StarOffsetY[i] + Mathf.Sin(normalizedTime * Mathf.PI * 2.5f + StarPhase[i]) * 0.0625f;
                    float twinkle = 0.70f + 0.30f * Mathf.Sin(normalizedTime * Mathf.PI * 4.0f + StarPhase[i]);
                    float alpha = fadeEnvelope * twinkle;

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.color = new Color(1.0f, 0.95f, 0.72f, Mathf.Clamp01(alpha));
                    sr.enabled = alpha > 0.02f;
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
            if (s_ribbonSprite == null || s_ribbonTexture == null)
            {
                s_ribbonTexture = BuildRibbonTexture();
                s_ribbonSprite = Sprite.Create(
                    s_ribbonTexture,
                    new Rect(0, 0, s_ribbonTexture.width, s_ribbonTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_starSprite == null || s_starTexture == null)
            {
                s_starTexture = BuildStarTexture();
                s_starSprite = Sprite.Create(
                    s_starTexture,
                    new Rect(0, 0, s_starTexture.width, s_starTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildRibbonTexture()
        {
            const int width = 24;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveChapterBannerRibbonTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(236, 198, 96, 245);
            Color32 navy = new Color32(26, 42, 74, 230);
            Color32 ivory = new Color32(255, 248, 224, 255);

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // Swallowtail notch at both ends
                    bool notch = (x == 0 || x == width - 1) && (y == 3);
                    if (notch)
                    {
                        pixels[y * width + x] = clear;
                        continue;
                    }

                    bool border = (y == 0 || y == height - 1 || x == 0 || x == width - 1);
                    bool centerAccent = (y == 3 && (x == 11 || x == 12));
                    if (centerAccent)
                    {
                        pixels[y * width + x] = ivory;
                    }
                    else if (border)
                    {
                        pixels[y * width + x] = gold;
                    }
                    else
                    {
                        pixels[y * width + x] = navy;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildStarTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveChapterFlourishStarTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(255, 220, 114, 225);
            Color32 core = new Color32(255, 255, 244, 255);

            Color32[] pixels =
            {
                clear, clear, gold,  clear, clear,
                clear, gold,  core,  gold,  clear,
                gold,  core,  core,  core,  gold,
                clear, gold,  core,  gold,  clear,
                clear, clear, gold,  clear, clear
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
