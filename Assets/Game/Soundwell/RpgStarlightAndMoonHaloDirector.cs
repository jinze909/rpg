using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Atmospheric preset for nocturnal starlight twinkle and layered pixel moon halos.
    /// </summary>
    public enum RpgNightSkyPreset
    {
        LinchaoClearNight = 0,
        SoundwellAmberMoon = 1,
        StormBreakMoonlight = 2
    }

    /// <summary>
    /// Standalone non-blocking pixel-art night-sky starlight twinkle and layered moon halo
    /// director for Linchao Harbor nights, Soundwell dusk-to-night overlooks, and M04 departure scenes.
    /// Kept inactive when idle so idle/smoke captures remain untouched.
    /// </summary>
    public sealed class RpgStarlightAndMoonHaloDirector : IDisposable
    {
        public const int DefaultSortingOrder = 142;
        public const int StarCount = 7;
        public const int MoonLayerCount = 2;
        public const float FadeInDuration = 0.65f;
        public const float FadeOutDuration = 0.55f;

        private const float MaxDeltaTimeStep = 0.25f;

        private struct StarRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 BaseAnchor;
            public float TwinkleFrequency;
            public float Phase;
            public float BaseAlpha;
            public bool UsesSecondaryColor;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly Texture2D _starTexture;
        private readonly Sprite _starSprite;
        private readonly Texture2D _haloTexture;
        private readonly Sprite _haloSprite;
        private readonly StarRuntime[] _stars = new StarRuntime[StarCount];
        private readonly RectTransform[] _moonRects = new RectTransform[MoonLayerCount];
        private readonly Image[] _moonImages = new Image[MoonLayerCount];

        private RpgNightSkyPreset _preset = RpgNightSkyPreset.LinchaoClearNight;
        private float _targetIntensity;
        private float _currentIntensity;
        private float _elapsedSeconds;
        private float _horizontalSpreadScale = 1f;
        private float _moonSizeScale = 1f;
        private bool _visible;
        private bool _disposed;

        public GameObject RootObject => _rootObject;
        public Canvas OverlayCanvas => _canvas;
        public RpgNightSkyPreset ActivePreset => _preset;
        public float CurrentIntensity => _currentIntensity;
        public bool IsVisible => _visible && !_disposed;
        public bool IsDisposed => _disposed;

        public RpgStarlightAndMoonHaloDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgStarlightAndMoonHaloDirector");
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = sortingOrder;
            _canvas.pixelPerfect = true;

            CanvasScaler scaler = _rootObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(320f, 180f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _haloTexture = BuildMoonHaloTexture();
            _haloSprite = Sprite.Create(
                _haloTexture,
                new Rect(0f, 0f, _haloTexture.width, _haloTexture.height),
                new Vector2(0.5f, 0.5f),
                16f);

            _starTexture = BuildTwinkleStarTexture();
            _starSprite = Sprite.Create(
                _starTexture,
                new Rect(0f, 0f, _starTexture.width, _starTexture.height),
                new Vector2(0.5f, 0.5f),
                16f);

            BuildMoonHaloLayers();
            BuildStars();
            ApplyPresetPalette(_preset);
            ApplyVisualState();

            _rootObject.SetActive(false);
        }

        public void Show(RpgNightSkyPreset preset, float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            _preset = preset;
            _targetIntensity = Mathf.Clamp01(intensity);
            _visible = _targetIntensity > 0.001f;
            ApplyPresetPalette(_preset);

            if (_visible && !_rootObject.activeSelf)
            {
                _rootObject.SetActive(true);
            }

            ApplyVisualState();
        }

        public void Hide(bool immediate = false)
        {
            if (_disposed)
            {
                return;
            }

            _targetIntensity = 0f;
            if (immediate)
            {
                _currentIntensity = 0f;
                _visible = false;
                ApplyVisualState();
                if (_rootObject.activeSelf)
                {
                    _rootObject.SetActive(false);
                }
            }
        }

        public void ApplyViewportAspect(float width, float height)
        {
            if (_disposed || width <= 0f || height <= 0f)
            {
                return;
            }

            float aspect = width / height;
            _horizontalSpreadScale = aspect < 0.75f ? 0.78f : 1f;
            _moonSizeScale = aspect < 0.75f ? 0.80f : 1f;
            ApplyVisualState();
        }

        public void Step(float deltaTime)
        {
            if (_disposed)
            {
                return;
            }

            float dt = Mathf.Clamp(deltaTime, 0f, MaxDeltaTimeStep);
            if (dt <= 0f)
            {
                return;
            }

            if (_currentIntensity < _targetIntensity)
            {
                _currentIntensity = Mathf.MoveTowards(_currentIntensity, _targetIntensity, dt / FadeInDuration);
            }
            else if (_currentIntensity > _targetIntensity)
            {
                _currentIntensity = Mathf.MoveTowards(_currentIntensity, _targetIntensity, dt / FadeOutDuration);
            }

            if (_currentIntensity <= 0.001f && _targetIntensity <= 0.001f)
            {
                _currentIntensity = 0f;
                _visible = false;
                ApplyVisualState();
                if (_rootObject.activeSelf)
                {
                    _rootObject.SetActive(false);
                }

                return;
            }

            _visible = true;
            if (!_rootObject.activeSelf)
            {
                _rootObject.SetActive(true);
            }

            _elapsedSeconds += dt;
            ApplyVisualState();
        }

        public Vector2 GetStarAnchor(int index)
        {
            if (index < 0 || index >= _stars.Length || _stars[index].Rect == null)
            {
                return Vector2.zero;
            }

            return _stars[index].Rect.anchorMin;
        }

        public Color GetStarColor(int index)
        {
            if (index < 0 || index >= _stars.Length || _stars[index].Image == null)
            {
                return Color.clear;
            }

            return _stars[index].Image.color;
        }

        public Vector2 GetMoonAnchor()
        {
            return _moonRects[0] != null ? _moonRects[0].anchorMin : Vector2.zero;
        }

        public Color GetMoonHaloColor(int layerIndex = 0)
        {
            if (layerIndex < 0 || layerIndex >= _moonImages.Length || _moonImages[layerIndex] == null)
            {
                return Color.clear;
            }

            return _moonImages[layerIndex].color;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _visible = false;
            _currentIntensity = 0f;
            _targetIntensity = 0f;

            DestroyUnityObject(_starSprite);
            DestroyUnityObject(_starTexture);
            DestroyUnityObject(_haloSprite);
            DestroyUnityObject(_haloTexture);
            DestroyUnityObject(_rootObject);
        }

        private void BuildMoonHaloLayers()
        {
            string[] names = { "MoonHaloOuter", "MoonHaloCore" };
            float[] baseSizes = { 54f, 28f };

            for (int i = 0; i < MoonLayerCount; i++)
            {
                GameObject go = new GameObject(names[i], typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_rootObject.transform, false);

                RectTransform rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(baseSizes[i], baseSizes[i]);

                Image img = go.GetComponent<Image>();
                img.sprite = _haloSprite;
                img.raycastTarget = false;
                img.preserveAspect = true;

                _moonRects[i] = rect;
                _moonImages[i] = img;
            }
        }

        private void BuildStars()
        {
            Vector2[] anchors =
            {
                new Vector2(0.11f, 0.86f),
                new Vector2(0.22f, 0.78f),
                new Vector2(0.35f, 0.90f),
                new Vector2(0.49f, 0.82f),
                new Vector2(0.62f, 0.89f),
                new Vector2(0.73f, 0.76f),
                new Vector2(0.89f, 0.80f)
            };

            float[] sizes = { 5f, 4f, 6f, 4f, 5f, 4f, 5f };

            for (int i = 0; i < StarCount; i++)
            {
                GameObject go = new GameObject("NightSkyStar_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_rootObject.transform, false);

                RectTransform rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(sizes[i], sizes[i]);

                Image img = go.GetComponent<Image>();
                img.sprite = _starSprite;
                img.raycastTarget = false;
                img.preserveAspect = true;

                _stars[i] = new StarRuntime
                {
                    Rect = rect,
                    Image = img,
                    BaseAnchor = anchors[i],
                    TwinkleFrequency = 1.45f + (i * 0.37f),
                    Phase = i * 1.13f,
                    BaseAlpha = 0.74f + ((i % 2) * 0.16f),
                    UsesSecondaryColor = (i % 2) == 1
                };
            }
        }

        private void ApplyPresetPalette(RpgNightSkyPreset preset)
        {
            Color starPrimary;
            Color starSecondary;
            Color haloOuter;
            Color haloCore;

            switch (preset)
            {
                case RpgNightSkyPreset.SoundwellAmberMoon:
                    starPrimary = new Color(1.00f, 0.95f, 0.80f, 1f);
                    starSecondary = new Color(0.95f, 0.82f, 0.56f, 1f);
                    haloOuter = new Color(0.90f, 0.66f, 0.32f, 1f);
                    haloCore = new Color(1.00f, 0.88f, 0.60f, 1f);
                    break;
                case RpgNightSkyPreset.StormBreakMoonlight:
                    starPrimary = new Color(0.90f, 0.94f, 0.98f, 1f);
                    starSecondary = new Color(0.72f, 0.78f, 0.86f, 1f);
                    haloOuter = new Color(0.58f, 0.68f, 0.80f, 1f);
                    haloCore = new Color(0.86f, 0.92f, 0.98f, 1f);
                    break;
                default:
                    starPrimary = new Color(0.96f, 0.98f, 1.00f, 1f);
                    starSecondary = new Color(0.77f, 0.88f, 0.98f, 1f);
                    haloOuter = new Color(0.56f, 0.79f, 0.90f, 1f);
                    haloCore = new Color(0.92f, 0.97f, 1.00f, 1f);
                    break;
            }

            if (_moonImages[0] != null)
            {
                Color c = haloOuter;
                c.a = _moonImages[0].color.a;
                _moonImages[0].color = c;
            }

            if (_moonImages[1] != null)
            {
                Color c = haloCore;
                c.a = _moonImages[1].color.a;
                _moonImages[1].color = c;
            }

            for (int i = 0; i < _stars.Length; i++)
            {
                if (_stars[i].Image != null)
                {
                    Color c = _stars[i].UsesSecondaryColor ? starSecondary : starPrimary;
                    c.a = _stars[i].Image.color.a;
                    _stars[i].Image.color = c;
                }
            }
        }

        private void ApplyVisualState()
        {
            float intensity = Mathf.Clamp01(_currentIntensity);
            float moonPulse = 0.88f + (0.12f * Mathf.Sin(_elapsedSeconds * 1.15f));

            float moonX = Mathf.Clamp(0.5f + ((0.81f - 0.5f) * _horizontalSpreadScale), 0.14f, 0.86f);
            Vector2 moonAnchor = new Vector2(moonX, 0.84f);

            float[] layerBaseSizes = { 54f, 28f };
            float[] layerBaseAlphas = { 0.24f, 0.44f };

            for (int i = 0; i < MoonLayerCount; i++)
            {
                if (_moonRects[i] == null || _moonImages[i] == null)
                {
                    continue;
                }

                _moonRects[i].anchorMin = moonAnchor;
                _moonRects[i].anchorMax = moonAnchor;

                float breathe = i == 0 ? (1f + (0.04f * Mathf.Sin(_elapsedSeconds * 1.15f))) : 1f;
                float size = layerBaseSizes[i] * _moonSizeScale * breathe;
                _moonRects[i].sizeDelta = new Vector2(size, size);

                Color c = _moonImages[i].color;
                c.a = layerBaseAlphas[i] * moonPulse * intensity;
                _moonImages[i].color = c;
            }

            for (int i = 0; i < _stars.Length; i++)
            {
                StarRuntime star = _stars[i];
                if (star.Rect == null || star.Image == null)
                {
                    continue;
                }

                float centeredX = 0.5f + ((star.BaseAnchor.x - 0.5f) * _horizontalSpreadScale);
                float x = Mathf.Clamp(centeredX, 0.06f, 0.94f);
                float y = Mathf.Clamp(star.BaseAnchor.y, 0.70f, 0.94f);
                Vector2 anchor = new Vector2(x, y);
                star.Rect.anchorMin = anchor;
                star.Rect.anchorMax = anchor;

                float twinkle = 0.38f + (0.62f * (0.5f + (0.5f * Mathf.Sin((_elapsedSeconds * star.TwinkleFrequency) + star.Phase))));
                Color color = star.Image.color;
                color.a = star.BaseAlpha * twinkle * intensity;
                star.Image.color = color;
            }
        }

        private static Texture2D BuildMoonHaloTexture()
        {
            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgNightMoonHaloPixelTex"
            };

            float center = (size - 1) * 0.5f;
            const float maxRadius = 7.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float norm = Mathf.Clamp01(1f - (dist / maxRadius));
                    float alpha = norm * norm;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildTwinkleStarTexture()
        {
            const int size = 5;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgNightTwinkleStarPixelTex"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color tip = new Color(1f, 1f, 1f, 0.45f);
            Color arm = new Color(1f, 1f, 1f, 0.80f);
            Color core = new Color(1f, 1f, 1f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isCenter = x == 2 && y == 2;
                    bool isInnerCross = (x == 2 && Mathf.Abs(y - 2) == 1) || (y == 2 && Mathf.Abs(x - 2) == 1);
                    bool isOuterTip = (x == 2 && Mathf.Abs(y - 2) == 2) || (y == 2 && Mathf.Abs(x - 2) == 2);
                    Color pixel = isCenter ? core : (isInnerCross ? arm : (isOuterTip ? tip : clear));
                    tex.SetPixel(x, y, pixel);
                }
            }

            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyUnityObject(UnityEngine.Object obj)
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
