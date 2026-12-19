using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art coastal dock fishing bobber & splash ripple feedback:
    /// renders a 7x7 crimson-and-ivory dipping bobber, 2 expanding 15x9 seafoam water
    /// ripple rings, and 3 pooled 3x3 splash droplets quantized to the 1/16 pixel grid.
    /// Dormant until triggered via TriggerBobberSplash(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveDockBobberSplashRippleOverhaul : MonoBehaviour
    {
        public const int RippleCount = 2;
        public const int DropletCount = 3;
        public const float DefaultEffectDuration = 0.90f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int RippleSortingOrder = 40;
        private const int BobberSortingOrder = 44;
        private const int DropletSortingOrder = 46;

        private static readonly float[] RippleStartDelay = { 0.00f, 0.22f };
        private static readonly float[] DropletVelocityX = { -0.32f, 0.02f, 0.34f };
        private static readonly float[] DropletPeakY = { 0.375f, 0.50f, 0.3125f };

        private static RpgLiveDockBobberSplashRippleOverhaul s_instance;
        private static Texture2D s_bobberTexture;
        private static Sprite s_bobberSprite;
        private static Texture2D s_rippleTexture;
        private static Sprite s_rippleSprite;
        private static Texture2D s_dropletTexture;
        private static Sprite s_dropletSprite;

        private SpriteRenderer _bobberRenderer;
        private SpriteRenderer[] _rippleRenderers;
        private SpriteRenderer[] _dropletRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveDockBobberSplashRippleOverhaul Instance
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
        public SpriteRenderer BobberRenderer => _bobberRenderer;
        public int RippleRendererCount => RippleCount;
        public int DropletRendererCount => DropletCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetRippleRenderer(int index)
        {
            if (_rippleRenderers == null || index < 0 || index >= _rippleRenderers.Length)
            {
                return null;
            }

            return _rippleRenderers[index];
        }

        public SpriteRenderer GetDropletRenderer(int index)
        {
            if (_dropletRenderers == null || index < 0 || index >= _dropletRenderers.Length)
            {
                return null;
            }

            return _dropletRenderers[index];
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

            var host = new GameObject("RpgLiveDockBobberSplashRippleOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveDockBobberSplashRippleOverhaul>();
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

        public void TriggerBobberSplash(Vector3 worldOrigin, float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
            _effectDuration = Mathf.Max(0.25f, duration);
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

            if (_bobberRenderer != null)
            {
                _bobberRenderer.enabled = false;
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

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_bobberSprite);
            DestroyUnityObject(ref s_bobberTexture);
            DestroyUnityObject(ref s_rippleSprite);
            DestroyUnityObject(ref s_rippleTexture);
            DestroyUnityObject(ref s_dropletSprite);
            DestroyUnityObject(ref s_dropletTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_bobberRenderer == null)
            {
                var obj = new GameObject("DockFishingBobber");
                obj.transform.SetParent(transform, false);
                _bobberRenderer = obj.AddComponent<SpriteRenderer>();
                _bobberRenderer.sprite = s_bobberSprite;
                _bobberRenderer.sortingOrder = BobberSortingOrder;
                _bobberRenderer.enabled = false;
            }

            if (_rippleRenderers == null || _rippleRenderers.Length != RippleCount)
            {
                _rippleRenderers = new SpriteRenderer[RippleCount];
                for (int i = 0; i < RippleCount; i++)
                {
                    var obj = new GameObject("DockSplashRipple_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_rippleSprite;
                    sr.sortingOrder = RippleSortingOrder;
                    sr.enabled = false;
                    _rippleRenderers[i] = sr;
                }
            }

            if (_dropletRenderers == null || _dropletRenderers.Length != DropletCount)
            {
                _dropletRenderers = new SpriteRenderer[DropletCount];
                for (int i = 0; i < DropletCount; i++)
                {
                    var obj = new GameObject("DockSplashDroplet_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_dropletSprite;
                    sr.sortingOrder = DropletSortingOrder;
                    sr.enabled = false;
                    _dropletRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            if (_bobberRenderer != null)
            {
                // Sharp downward bite dip followed by damped rebound bob
                float dipOffset = -Mathf.Sin(normalizedTime * Mathf.PI * 2.5f)
                    * Mathf.Exp(-normalizedTime * 2.6f) * 0.1875f;
                float bobberAlpha = normalizedTime < 0.78f
                    ? 1f
                    : Mathf.Lerp(1f, 0f, (normalizedTime - 0.78f) / 0.22f);

                _bobberRenderer.transform.position = Quantize(new Vector3(
                    _originWorld.x,
                    _originWorld.y + 0.0625f + dipOffset,
                    _originWorld.z));
                _bobberRenderer.color = new Color(1f, 1f, 1f, Mathf.Clamp01(bobberAlpha));
                _bobberRenderer.enabled = bobberAlpha > 0.02f;
            }

            if (_rippleRenderers != null)
            {
                for (int i = 0; i < _rippleRenderers.Length; i++)
                {
                    SpriteRenderer sr = _rippleRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float delay = RippleStartDelay[i];
                    float localT = (normalizedTime - delay) / Mathf.Max(0.2f, 1f - delay);
                    if (localT < 0f || localT >= 1f)
                    {
                        sr.enabled = false;
                        continue;
                    }

                    float scale = Mathf.Lerp(0.55f, 1.55f, localT);
                    float alpha = localT < 0.15f
                        ? Mathf.Lerp(0.25f, 0.85f, localT / 0.15f)
                        : Mathf.Lerp(0.85f, 0.0f, (localT - 0.15f) / 0.85f);

                    sr.transform.position = Quantize(_originWorld);
                    sr.transform.localScale = new Vector3(scale, scale, 1f);
                    sr.color = new Color(0.80f, 0.96f, 1.0f, Mathf.Clamp01(alpha));
                    sr.enabled = alpha > 0.02f;
                }
            }

            if (_dropletRenderers != null)
            {
                for (int i = 0; i < _dropletRenderers.Length; i++)
                {
                    SpriteRenderer sr = _dropletRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float dropT = normalizedTime / 0.65f;
                    if (dropT >= 1f)
                    {
                        sr.enabled = false;
                        continue;
                    }

                    float arc = 4f * dropT * (1f - dropT);
                    float x = _originWorld.x + DropletVelocityX[i] * dropT;
                    float y = _originWorld.y + 0.0625f + DropletPeakY[i] * arc;
                    float alpha = dropT < 0.6f
                        ? 0.95f
                        : Mathf.Lerp(0.95f, 0f, (dropT - 0.6f) / 0.4f);

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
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
            if (s_bobberSprite == null || s_bobberTexture == null)
            {
                s_bobberTexture = BuildBobberTexture();
                s_bobberSprite = Sprite.Create(
                    s_bobberTexture,
                    new Rect(0, 0, s_bobberTexture.width, s_bobberTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_rippleSprite == null || s_rippleTexture == null)
            {
                s_rippleTexture = BuildRippleTexture();
                s_rippleSprite = Sprite.Create(
                    s_rippleTexture,
                    new Rect(0, 0, s_rippleTexture.width, s_rippleTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_dropletSprite == null || s_dropletTexture == null)
            {
                s_dropletTexture = BuildDropletTexture();
                s_dropletSprite = Sprite.Create(
                    s_dropletTexture,
                    new Rect(0, 0, s_dropletTexture.width, s_dropletTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildBobberTexture()
        {
            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveDockBobberTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 dark = new Color32(42, 24, 28, 255);
            Color32 red = new Color32(224, 64, 58, 255);
            Color32 ivory = new Color32(248, 244, 232, 255);
            Color32 shine = new Color32(255, 255, 255, 255);

            Color32[] rowsTopToBottom =
            {
                clear, clear, clear, dark,  clear, clear, clear,
                clear, clear, dark,  red,   dark,  clear, clear,
                clear, dark,  shine, red,   red,   dark,  clear,
                clear, dark,  red,   red,   red,   dark,  clear,
                clear, dark,  ivory, ivory, ivory, dark,  clear,
                clear, clear, dark,  ivory, dark,  clear, clear,
                clear, clear, clear, dark,  clear, clear, clear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int srcRow = size - 1 - y;
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = rowsTopToBottom[srcRow * size + x];
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildRippleTexture()
        {
            const int width = 15;
            const int height = 9;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveDockRippleTex"
            };

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;
            float rx = 6.5f;
            float ry = 3.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 c = new Color32(0, 0, 0, 0);

                    if (dist >= 0.78f && dist <= 1.06f)
                    {
                        byte alpha = dist >= 0.86f && dist <= 0.98f ? (byte)235 : (byte)135;
                        c = new Color32(235, 252, 255, alpha);
                    }

                    pixels[y * width + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildDropletTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveDockDropletTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 foam = new Color32(162, 234, 255, 225);
            Color32 glint = new Color32(255, 255, 255, 255);

            Color32[] pixels =
            {
                clear, foam,  clear,
                foam,  glint, foam,
                clear, foam,  clear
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
