using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum WaterSurfaceMood
    {
        HarborMoonlight,
        DawnTide,
        EchoWellPool
    }

    /// <summary>
    /// Non-blocking pixel-art water surface ripple and shore foam shimmer director.
    /// Renders 6 undulating point-filtered pixel wave-glint strips and 3 expanding elliptical
    /// acoustic/tide ripple rings across the lower water band for Linchao Harbor, Dawn Tide,
    /// and Bellridge Echo Well pools; stays completely inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgWaterRippleAndShoreFoamDirector : MonoBehaviour
    {
        private const int WaterSortingOrder = 138;
        private const int PooledGlintCount = 6;
        private const int PooledRippleCount = 3;
        private const float FadeInDuration = 0.48f;
        private const float FadeOutDuration = 0.40f;

        private static readonly Color HarborGlintColor = new Color(0.84f, 0.90f, 0.98f, 0.52f);
        private static readonly Color HarborRippleColor = new Color(0.95f, 0.80f, 0.46f, 0.44f);
        private static readonly Color DawnGlintColor = new Color(1.00f, 0.88f, 0.72f, 0.56f);
        private static readonly Color DawnRippleColor = new Color(0.76f, 0.94f, 0.90f, 0.48f);
        private static readonly Color EchoWellGlintColor = new Color(0.68f, 0.92f, 0.86f, 0.50f);
        private static readonly Color EchoWellRippleColor = new Color(0.88f, 0.98f, 0.92f, 0.54f);

        private static RpgWaterRippleAndShoreFoamDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform[] _glintRects;
        private RawImage[] _glintImages;
        private RectTransform[] _rippleRects;
        private RawImage[] _rippleImages;
        private Texture2D _glintTexture;
        private Texture2D _rippleTexture;

        private WaterSurfaceMood _currentMood = WaterSurfaceMood.HarborMoonlight;
        private float _targetIntensity = 1f;
        private float _fadeRatio;
        private float _elapsed;
        private bool _isActive;
        private bool _isFadingOut;

        public static RpgWaterRippleAndShoreFoamDirector Instance
        {
            get
            {
                if (_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return _instance;
            }
        }
        public Canvas WaterCanvas => _canvas;
        public Texture2D GlintTexture => _glintTexture;
        public Texture2D RippleTexture => _rippleTexture;
        public WaterSurfaceMood CurrentMood => _currentMood;
        public bool IsWaterVisible => (_isActive || _isFadingOut) && _canvasRoot != null && _canvasRoot.activeSelf;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public int GlintCount => _glintRects != null ? _glintRects.Length : 0;
        public int RippleCount => _rippleRects != null ? _rippleRects.Length : 0;
        public Color CurrentGlintColor => (_glintImages != null && _glintImages.Length > 0 && _glintImages[0] != null)
            ? _glintImages[0].color
            : Color.clear;

        public Vector2 GetGlintAnchoredPosition(int index)
        {
            if (_glintRects == null || index < 0 || index >= _glintRects.Length || _glintRects[index] == null)
            {
                return Vector2.zero;
            }

            return _glintRects[index].anchoredPosition;
        }

        public float GetRippleScale(int index)
        {
            if (_rippleRects == null || index < 0 || index >= _rippleRects.Length || _rippleRects[index] == null)
            {
                return 0f;
            }

            return _rippleRects[index].localScale.x;
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgWaterRippleAndShoreFoamDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgWaterRippleAndShoreFoamDirector>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this && Application.isPlaying)
            {
                UnityEngine.Object.Destroy(gameObject);
                return;
            }

            if (Application.isPlaying)
            {
                _instance = this;
            }
        }

        private void OnDestroy()
        {
            CleanupVisuals();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || (!_isActive && !_isFadingOut))
            {
                return;
            }

            StepWater(Time.unscaledDeltaTime, Screen.width, Screen.height);
        }

        public void ShowWaterSurface(WaterSurfaceMood mood, float intensity = 1f)
        {
            EnsureVisualsBuilt();

            _currentMood = mood;
            _targetIntensity = Mathf.Clamp(SanitizeFinite(intensity, 1f), 0.1f, 1.25f);
            _isActive = true;
            _isFadingOut = false;

            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            ApplyMotion(Screen.width, Screen.height);
        }

        public void HideWaterSurface(bool immediate = false)
        {
            _isActive = false;
            if (immediate || _canvasRoot == null || !_canvasRoot.activeSelf)
            {
                _isFadingOut = false;
                _fadeRatio = 0f;
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 0f;
                }

                if (_canvasRoot != null && _canvasRoot.activeSelf)
                {
                    _canvasRoot.SetActive(false);
                }

                return;
            }

            _isFadingOut = true;
        }

        public void StepWater(float deltaTime, float viewportWidth, float viewportHeight)
        {
            if (!_isActive && !_isFadingOut)
            {
                return;
            }

            float dt = Mathf.Clamp(SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            _elapsed += dt;

            if (_isActive)
            {
                _fadeRatio = FadeInDuration > 0f
                    ? Mathf.Min(1f, _fadeRatio + (dt / FadeInDuration))
                    : 1f;
            }
            else if (_isFadingOut)
            {
                _fadeRatio = FadeOutDuration > 0f
                    ? Mathf.Max(0f, _fadeRatio - (dt / FadeOutDuration))
                    : 0f;

                if (_fadeRatio <= 0.0001f)
                {
                    HideWaterSurface(immediate: true);
                    return;
                }
            }

            ApplyMotion(viewportWidth, viewportHeight);
        }

        public static void ResolveMoodColors(WaterSurfaceMood mood, out Color glintColor, out Color rippleColor)
        {
            switch (mood)
            {
                case WaterSurfaceMood.DawnTide:
                    glintColor = DawnGlintColor;
                    rippleColor = DawnRippleColor;
                    break;

                case WaterSurfaceMood.EchoWellPool:
                    glintColor = EchoWellGlintColor;
                    rippleColor = EchoWellRippleColor;
                    break;

                default:
                    glintColor = HarborGlintColor;
                    rippleColor = HarborRippleColor;
                    break;
            }
        }

        public void CleanupVisuals()
        {
            _isActive = false;
            _isFadingOut = false;
            _fadeRatio = 0f;
            _elapsed = 0f;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _glintRects = null;
                _glintImages = null;
                _rippleRects = null;
                _rippleImages = null;
            }

            if (_glintTexture != null)
            {
                DestroySafe(_glintTexture);
                _glintTexture = null;
            }

            if (_rippleTexture != null)
            {
                DestroySafe(_rippleTexture);
                _rippleTexture = null;
            }
        }

        private void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _glintTexture = BuildWaveGlintTexture();
            _rippleTexture = BuildEllipticalRippleTexture();

            _canvasRoot = new GameObject("WaterRippleShoreFoamCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = WaterSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            _glintRects = new RectTransform[PooledGlintCount];
            _glintImages = new RawImage[PooledGlintCount];
            for (int i = 0; i < PooledGlintCount; i++)
            {
                var go = new GameObject("WaterGlint_" + i, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(_canvasRoot.transform, false);
                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(28f + ((i % 3) * 8f), 4f);

                var img = go.GetComponent<RawImage>();
                img.texture = _glintTexture;
                img.color = HarborGlintColor;
                img.raycastTarget = false;

                _glintRects[i] = rect;
                _glintImages[i] = img;
            }

            _rippleRects = new RectTransform[PooledRippleCount];
            _rippleImages = new RawImage[PooledRippleCount];
            for (int i = 0; i < PooledRippleCount; i++)
            {
                var go = new GameObject("WaterRipple_" + i, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(_canvasRoot.transform, false);
                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(26f, 12f);

                var img = go.GetComponent<RawImage>();
                img.texture = _rippleTexture;
                img.color = HarborRippleColor;
                img.raycastTarget = false;

                _rippleRects[i] = rect;
                _rippleImages[i] = img;
            }

            _canvasRoot.SetActive(false);
        }

        private void ApplyMotion(float viewportWidth, float viewportHeight)
        {
            float safeW = Mathf.Max(160f, SanitizeFinite(viewportWidth, 320f));
            float safeH = Mathf.Max(120f, SanitizeFinite(viewportHeight, 180f));

            ResolveMoodColors(_currentMood, out Color baseGlint, out Color baseRipple);
            _canvasGroup.alpha = Mathf.Clamp01(_fadeRatio * _targetIntensity);

            float bandTop = safeH * 0.24f;
            if (_glintRects != null && _glintImages != null)
            {
                for (int i = 0; i < _glintRects.Length; i++)
                {
                    float laneX = safeW * (0.14f + (0.72f * ((i + 0.5f) / PooledGlintCount)));
                    float swayX = Mathf.Sin((_elapsed * (1.1f + (i * 0.14f))) + (i * 1.5f)) * 14f;
                    float laneY = 10f + (bandTop * ((i % 3) / 3f + 0.18f));
                    float shimmer = 0.55f + (0.45f * Mathf.Sin((_elapsed * 2.4f) + (i * 1.9f)));

                    _glintRects[i].anchoredPosition = new Vector2(
                        Mathf.Clamp(laneX + swayX, 16f, safeW - 16f),
                        Mathf.Clamp(laneY, 8f, safeH - 8f));
                    _glintImages[i].color = new Color(baseGlint.r, baseGlint.g, baseGlint.b, baseGlint.a * shimmer);
                }
            }

            if (_rippleRects != null && _rippleImages != null)
            {
                for (int i = 0; i < _rippleRects.Length; i++)
                {
                    float phase = i / (float)PooledRippleCount;
                    float cycle = ((_elapsed * 0.36f) + phase) % 1f;
                    float scale = Mathf.Lerp(0.45f, 1.55f, cycle);
                    float anchorX = safeW * (0.24f + (i * 0.26f));
                    float anchorY = 12f + (bandTop * (0.30f + ((i % 2) * 0.35f)));

                    _rippleRects[i].anchoredPosition = new Vector2(
                        Mathf.Clamp(anchorX, 18f, safeW - 18f),
                        Mathf.Clamp(anchorY, 10f, safeH - 10f));
                    _rippleRects[i].localScale = new Vector3(scale, scale, 1f);

                    float alpha = Mathf.Sin(cycle * Mathf.PI) * baseRipple.a;
                    _rippleImages[i].color = new Color(baseRipple.r, baseRipple.g, baseRipple.b, alpha);
                }
            }
        }

        private static Texture2D BuildWaveGlintTexture()
        {
            string[] rows =
            {
                "....oooooooo....",
                "..ooOOOOOOOOoo..",
                ".oOOOOooooOOOOo.",
                "....oooooooo...."
            };

            const int width = 16;
            const int height = 4;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgWaterWaveGlint",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.55f);
            Color core = Color.white;

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                string row = rows[height - 1 - y];
                for (int x = 0; x < width; x++)
                {
                    char c = row[x];
                    pixels[(y * width) + x] = c == 'O' ? core : (c == 'o' ? soft : clear);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildEllipticalRippleTexture()
        {
            string[] rows =
            {
                "...ooooo...",
                ".ooOOOOOoo.",
                "oO.......Oo",
                ".ooOOOOOoo.",
                "...ooooo..."
            };

            const int width = 11;
            const int height = 5;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgWaterEllipticalRipple",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.50f);
            Color core = Color.white;

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                string row = rows[height - 1 - y];
                for (int x = 0; x < width; x++)
                {
                    char c = row[x];
                    pixels[(y * width) + x] = c == 'O' ? core : (c == 'o' ? soft : clear);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static float SanitizeFinite(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
