using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum HearthGlowMood
    {
        CampfireRest,
        LanternShelter,
        HarborBrazier
    }

    /// <summary>
    /// Non-blocking pixel-art campfire and hearth warmth overlay director.
    /// Renders a stepped radial warm-light wash and 6 rising point-filtered pixel embers
    /// with organic flicker for camp rest, lantern shelter, and harbor brazier scenes;
    /// stays completely inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgCampfireWarmthGlowDirector : MonoBehaviour
    {
        private const int GlowSortingOrder = 144;
        private const int PooledEmberCount = 6;
        private const float FadeInDuration = 0.45f;
        private const float FadeOutDuration = 0.40f;

        private static readonly Color CampfireWashColor = new Color(0.96f, 0.54f, 0.18f, 0.24f);
        private static readonly Color CampfireEmberColor = new Color(1.00f, 0.78f, 0.34f, 0.92f);
        private static readonly Color LanternWashColor = new Color(0.94f, 0.76f, 0.38f, 0.20f);
        private static readonly Color LanternEmberColor = new Color(0.98f, 0.90f, 0.62f, 0.85f);
        private static readonly Color BrazierWashColor = new Color(0.88f, 0.38f, 0.16f, 0.22f);
        private static readonly Color BrazierEmberColor = new Color(1.00f, 0.62f, 0.26f, 0.94f);

        private static RpgCampfireWarmthGlowDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _washRect;
        private RawImage _washImage;
        private RectTransform[] _emberRects;
        private RawImage[] _emberImages;
        private Texture2D _radialWashTexture;
        private Texture2D _emberTexture;

        private HearthGlowMood _currentMood = HearthGlowMood.CampfireRest;
        private float _targetIntensity = 1f;
        private float _fadeRatio;
        private float _elapsed;
        private float _flickerFactor = 1f;
        private bool _isActive;
        private bool _isFadingOut;

        public static RpgCampfireWarmthGlowDirector Instance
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
        public Canvas GlowCanvas => _canvas;
        public Texture2D RadialWashTexture => _radialWashTexture;
        public Texture2D EmberTexture => _emberTexture;
        public HearthGlowMood CurrentMood => _currentMood;
        public bool IsGlowVisible => (_isActive || _isFadingOut) && _canvasRoot != null && _canvasRoot.activeSelf;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public float FlickerFactor => _flickerFactor;
        public int EmberCount => _emberRects != null ? _emberRects.Length : 0;
        public Color CurrentWashColor => _washImage != null ? _washImage.color : Color.clear;

        public Vector2 GetEmberAnchoredPosition(int index)
        {
            if (_emberRects == null || index < 0 || index >= _emberRects.Length || _emberRects[index] == null)
            {
                return Vector2.zero;
            }

            return _emberRects[index].anchoredPosition;
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgCampfireWarmthGlowDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgCampfireWarmthGlowDirector>();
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

            StepGlow(Time.unscaledDeltaTime, Screen.width, Screen.height);
        }

        public void ShowHearthGlow(HearthGlowMood mood, float intensity = 1f)
        {
            EnsureVisualsBuilt();

            _currentMood = mood;
            _targetIntensity = Mathf.Clamp(SanitizeFinite(intensity, 1f), 0.1f, 1.25f);
            _isActive = true;
            _isFadingOut = false;

            ApplyPalette(mood);
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            ApplyMotion(Screen.width, Screen.height);
        }

        public void HideHearthGlow(bool immediate = false)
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

        public void StepGlow(float deltaTime, float viewportWidth, float viewportHeight)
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
                    HideHearthGlow(immediate: true);
                    return;
                }
            }

            ApplyMotion(viewportWidth, viewportHeight);
        }

        public static void ResolveMoodColors(HearthGlowMood mood, out Color washColor, out Color emberColor)
        {
            switch (mood)
            {
                case HearthGlowMood.LanternShelter:
                    washColor = LanternWashColor;
                    emberColor = LanternEmberColor;
                    break;

                case HearthGlowMood.HarborBrazier:
                    washColor = BrazierWashColor;
                    emberColor = BrazierEmberColor;
                    break;

                default:
                    washColor = CampfireWashColor;
                    emberColor = CampfireEmberColor;
                    break;
            }
        }

        public void CleanupVisuals()
        {
            _isActive = false;
            _isFadingOut = false;
            _fadeRatio = 0f;
            _elapsed = 0f;
            _flickerFactor = 1f;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _washRect = null;
                _washImage = null;
                _emberRects = null;
                _emberImages = null;
            }

            if (_radialWashTexture != null)
            {
                DestroySafe(_radialWashTexture);
                _radialWashTexture = null;
            }

            if (_emberTexture != null)
            {
                DestroySafe(_emberTexture);
                _emberTexture = null;
            }
        }

        private void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _radialWashTexture = BuildSteppedRadialWashTexture();
            _emberTexture = BuildEmberSparkTexture();

            _canvasRoot = new GameObject("CampfireWarmthGlowCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = GlowSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var washGo = new GameObject("HearthRadialWash", typeof(RectTransform), typeof(RawImage));
            washGo.transform.SetParent(_canvasRoot.transform, false);
            _washRect = washGo.GetComponent<RectTransform>();
            _washRect.anchorMin = new Vector2(0.5f, 0f);
            _washRect.anchorMax = new Vector2(0.5f, 0f);
            _washRect.pivot = new Vector2(0.5f, 0f);
            _washRect.anchoredPosition = Vector2.zero;

            _washImage = washGo.GetComponent<RawImage>();
            _washImage.texture = _radialWashTexture;
            _washImage.color = CampfireWashColor;
            _washImage.raycastTarget = false;

            _emberRects = new RectTransform[PooledEmberCount];
            _emberImages = new RawImage[PooledEmberCount];
            for (int i = 0; i < PooledEmberCount; i++)
            {
                var emberGo = new GameObject("HearthEmber_" + i, typeof(RectTransform), typeof(RawImage));
                emberGo.transform.SetParent(_canvasRoot.transform, false);
                var rect = emberGo.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
                float pxSize = (i % 2 == 0) ? 5f : 4f;
                rect.sizeDelta = new Vector2(pxSize, pxSize);

                var img = emberGo.GetComponent<RawImage>();
                img.texture = _emberTexture;
                img.color = CampfireEmberColor;
                img.raycastTarget = false;

                _emberRects[i] = rect;
                _emberImages[i] = img;
            }

            _canvasRoot.SetActive(false);
        }

        private void ApplyPalette(HearthGlowMood mood)
        {
            ResolveMoodColors(mood, out Color washColor, out Color emberColor);
            if (_washImage != null)
            {
                _washImage.color = washColor;
            }

            if (_emberImages != null)
            {
                for (int i = 0; i < _emberImages.Length; i++)
                {
                    if (_emberImages[i] != null)
                    {
                        _emberImages[i].color = emberColor;
                    }
                }
            }
        }

        private void ApplyMotion(float viewportWidth, float viewportHeight)
        {
            float safeW = Mathf.Max(160f, SanitizeFinite(viewportWidth, 320f));
            float safeH = Mathf.Max(120f, SanitizeFinite(viewportHeight, 180f));

            float flickerWave = (Mathf.Sin(_elapsed * 5.2f) * 0.055f) + (Mathf.Sin(_elapsed * 11.7f) * 0.03f);
            _flickerFactor = Mathf.Clamp(1f + flickerWave, 0.88f, 1.12f);

            _canvasGroup.alpha = Mathf.Clamp01(_fadeRatio * _targetIntensity * _flickerFactor);

            if (_washRect != null)
            {
                float washWidth = safeW * (0.92f + ((_flickerFactor - 1f) * 0.35f));
                float washHeight = safeH * 0.56f;
                _washRect.sizeDelta = new Vector2(washWidth, washHeight);
            }

            if (_emberRects == null || _emberImages == null)
            {
                return;
            }

            ResolveMoodColors(_currentMood, out _, out Color baseEmber);
            float driftBandHeight = safeH * 0.42f;
            for (int i = 0; i < _emberRects.Length; i++)
            {
                float phaseOffset = i / (float)PooledEmberCount;
                float cycle = (_elapsed * (0.28f + ((i % 3) * 0.06f)) + phaseOffset) % 1f;
                float baseX = safeW * (0.16f + (0.68f * ((i + 0.5f) / PooledEmberCount)));
                float swayX = Mathf.Sin((_elapsed * 2.1f) + (i * 1.4f)) * 10f;
                float posY = 10f + (cycle * driftBandHeight);

                _emberRects[i].anchoredPosition = new Vector2(
                    Mathf.Clamp(baseX + swayX, 8f, safeW - 8f),
                    posY);

                float emberAlpha = Mathf.Sin(cycle * Mathf.PI) * baseEmber.a;
                _emberImages[i].color = new Color(baseEmber.r, baseEmber.g, baseEmber.b, emberAlpha);
            }
        }

        private static Texture2D BuildSteppedRadialWashTexture()
        {
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgHearthRadialWash",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[size * size];
            float centerX = (size - 1) * 0.5f;
            float maxDist = size * 0.65f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - centerX) / maxDist;
                    float dy = y / (float)size;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float raw = Mathf.Clamp01(1f - dist);
                    float stepped = Mathf.Floor(raw * 4f) / 4f;
                    pixels[(y * size) + x] = new Color(1f, 1f, 1f, stepped);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildEmberSparkTexture()
        {
            string[] rows =
            {
                "..o..",
                ".oOo.",
                "oOOOo",
                ".oOo.",
                "..o.."
            };

            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgHearthEmberSpark",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 0.92f, 0.78f, 0.68f);
            Color core = Color.white;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    pixels[(y * size) + x] = c == 'O' ? core : (c == 'o' ? soft : clear);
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
