using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Atmospheric preset for pixel-art nocturnal fireflies and coastal mist wisps.
    /// </summary>
    public enum RpgFireflyMistPreset
    {
        SoundwellDusk = 0,
        HarborFog = 1,
        ShrineMoonlight = 2
    }

    /// <summary>
    /// Standalone non-blocking pixel-art ambient firefly and coastal mist-wisp director
    /// for Soundwell dusk, Linchao Harbor fog, and Bellridge shrine scenes.
    /// Kept inactive when idle so idle/smoke captures remain untouched.
    /// </summary>
    public sealed class RpgFireflyAndMistWispDirector : IDisposable
    {
        public const int DefaultSortingOrder = 139;
        public const int WispCount = 6;
        public const int MistBandCount = 3;
        public const float FadeInDuration = 0.65f;
        public const float FadeOutDuration = 0.55f;

        private const float MaxDeltaTimeStep = 0.25f;

        private struct WispRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 BaseAnchor;
            public Vector2 DriftSpeed;
            public float SwayAmplitudeY;
            public float SwayFrequency;
            public float PulseFrequency;
            public float Phase;
            public float BaseAlpha;
            public bool UsesSecondaryColor;
        }

        private struct MistBandRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float BaseAnchorX;
            public float BaseAnchorY;
            public float DriftSpeedX;
            public float BobAmplitudeY;
            public float Phase;
            public float BaseAlpha;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly Texture2D _wispTexture;
        private readonly Sprite _wispSprite;
        private readonly Texture2D _mistTexture;
        private readonly Sprite _mistSprite;
        private readonly WispRuntime[] _wisps = new WispRuntime[WispCount];
        private readonly MistBandRuntime[] _mistBands = new MistBandRuntime[MistBandCount];

        private RpgFireflyMistPreset _preset = RpgFireflyMistPreset.SoundwellDusk;
        private float _targetIntensity;
        private float _currentIntensity;
        private float _elapsedSeconds;
        private float _horizontalSpreadScale = 1f;
        private bool _visible;
        private bool _disposed;

        public GameObject RootObject => _rootObject;
        public Canvas OverlayCanvas => _canvas;
        public RpgFireflyMistPreset ActivePreset => _preset;
        public float CurrentIntensity => _currentIntensity;
        public bool IsVisible => _visible && !_disposed;
        public bool IsDisposed => _disposed;

        public RpgFireflyAndMistWispDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgFireflyAndMistWispDirector");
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

            _wispTexture = BuildWispTexture();
            _wispSprite = Sprite.Create(
                _wispTexture,
                new Rect(0f, 0f, _wispTexture.width, _wispTexture.height),
                new Vector2(0.5f, 0.5f),
                16f);

            _mistTexture = BuildMistBandTexture();
            _mistSprite = Sprite.Create(
                _mistTexture,
                new Rect(0f, 0f, _mistTexture.width, _mistTexture.height),
                new Vector2(0.5f, 0.5f),
                16f);

            BuildMistBands();
            BuildWisps();
            ApplyPresetPalette(_preset);
            ApplyVisualState();

            _rootObject.SetActive(false);
        }

        public void Show(RpgFireflyMistPreset preset, float intensity = 1f)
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

        public void SetIntensity(float intensity)
        {
            if (_disposed)
            {
                return;
            }

            _targetIntensity = Mathf.Clamp01(intensity);
            if (_targetIntensity > 0.001f && !_visible)
            {
                _visible = true;
                if (!_rootObject.activeSelf)
                {
                    _rootObject.SetActive(true);
                }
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

        public Vector2 GetWispAnchor(int index)
        {
            if (index < 0 || index >= _wisps.Length || _wisps[index].Rect == null)
            {
                return Vector2.zero;
            }

            return _wisps[index].Rect.anchorMin;
        }

        public Color GetWispColor(int index)
        {
            if (index < 0 || index >= _wisps.Length || _wisps[index].Image == null)
            {
                return Color.clear;
            }

            return _wisps[index].Image.color;
        }

        public Vector2 GetMistBandAnchor(int index)
        {
            if (index < 0 || index >= _mistBands.Length || _mistBands[index].Rect == null)
            {
                return Vector2.zero;
            }

            return _mistBands[index].Rect.anchorMin;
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

            DestroyUnityObject(_wispSprite);
            DestroyUnityObject(_wispTexture);
            DestroyUnityObject(_mistSprite);
            DestroyUnityObject(_mistTexture);
            DestroyUnityObject(_rootObject);
        }

        private void BuildMistBands()
        {
            float[] anchorsX = { 0.18f, 0.52f, 0.80f };
            float[] anchorsY = { 0.22f, 0.30f, 0.25f };
            float[] speedsX = { 0.014f, -0.011f, 0.009f };
            float[] sizesW = { 84f, 96f, 76f };
            float[] sizesH = { 16f, 18f, 14f };
            float[] alphas = { 0.22f, 0.18f, 0.20f };

            for (int i = 0; i < MistBandCount; i++)
            {
                GameObject go = new GameObject("MistWispBand_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_rootObject.transform, false);

                RectTransform rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(sizesW[i], sizesH[i]);

                Image img = go.GetComponent<Image>();
                img.sprite = _mistSprite;
                img.raycastTarget = false;
                img.preserveAspect = false;

                _mistBands[i] = new MistBandRuntime
                {
                    Rect = rect,
                    Image = img,
                    BaseAnchorX = anchorsX[i],
                    BaseAnchorY = anchorsY[i],
                    DriftSpeedX = speedsX[i],
                    BobAmplitudeY = 0.012f + (i * 0.003f),
                    Phase = i * 2.05f,
                    BaseAlpha = alphas[i]
                };
            }
        }

        private void BuildWisps()
        {
            Vector2[] anchors =
            {
                new Vector2(0.14f, 0.36f),
                new Vector2(0.28f, 0.54f),
                new Vector2(0.44f, 0.32f),
                new Vector2(0.61f, 0.48f),
                new Vector2(0.75f, 0.38f),
                new Vector2(0.86f, 0.58f)
            };

            Vector2[] speeds =
            {
                new Vector2(0.012f, 0.008f),
                new Vector2(-0.009f, 0.006f),
                new Vector2(0.010f, 0.009f),
                new Vector2(-0.011f, 0.007f),
                new Vector2(0.008f, 0.005f),
                new Vector2(-0.010f, 0.008f)
            };

            float[] sizes = { 6f, 5f, 7f, 5f, 6f, 5f };

            for (int i = 0; i < WispCount; i++)
            {
                GameObject go = new GameObject("FireflyWisp_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_rootObject.transform, false);

                RectTransform rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(sizes[i], sizes[i]);

                Image img = go.GetComponent<Image>();
                img.sprite = _wispSprite;
                img.raycastTarget = false;
                img.preserveAspect = true;

                _wisps[i] = new WispRuntime
                {
                    Rect = rect,
                    Image = img,
                    BaseAnchor = anchors[i],
                    DriftSpeed = speeds[i],
                    SwayAmplitudeY = 0.018f + ((i % 3) * 0.006f),
                    SwayFrequency = 1.15f + (i * 0.22f),
                    PulseFrequency = 1.65f + (i * 0.31f),
                    Phase = i * 1.17f,
                    BaseAlpha = 0.72f + ((i % 2) * 0.16f),
                    UsesSecondaryColor = (i % 2) == 1
                };
            }
        }

        private void ApplyPresetPalette(RpgFireflyMistPreset preset)
        {
            Color primaryWisp;
            Color secondaryWisp;
            Color mistColor;

            switch (preset)
            {
                case RpgFireflyMistPreset.HarborFog:
                    primaryWisp = new Color(0.75f, 0.93f, 0.96f, 1f);
                    secondaryWisp = new Color(0.55f, 0.80f, 0.88f, 1f);
                    mistColor = new Color(0.81f, 0.91f, 0.96f, 1f);
                    break;
                case RpgFireflyMistPreset.ShrineMoonlight:
                    primaryWisp = new Color(0.72f, 0.95f, 0.90f, 1f);
                    secondaryWisp = new Color(0.88f, 0.98f, 0.96f, 1f);
                    mistColor = new Color(0.76f, 0.90f, 0.92f, 1f);
                    break;
                default:
                    primaryWisp = new Color(1.00f, 0.88f, 0.51f, 1f);
                    secondaryWisp = new Color(1.00f, 0.72f, 0.30f, 1f);
                    mistColor = new Color(0.78f, 0.86f, 0.94f, 1f);
                    break;
            }

            for (int i = 0; i < _wisps.Length; i++)
            {
                if (_wisps[i].Image != null)
                {
                    Color c = _wisps[i].UsesSecondaryColor ? secondaryWisp : primaryWisp;
                    c.a = _wisps[i].Image.color.a;
                    _wisps[i].Image.color = c;
                }
            }

            for (int i = 0; i < _mistBands.Length; i++)
            {
                if (_mistBands[i].Image != null)
                {
                    Color c = mistColor;
                    c.a = _mistBands[i].Image.color.a;
                    _mistBands[i].Image.color = c;
                }
            }
        }

        private void ApplyVisualState()
        {
            float intensity = Mathf.Clamp01(_currentIntensity);

            for (int i = 0; i < _mistBands.Length; i++)
            {
                MistBandRuntime band = _mistBands[i];
                if (band.Rect == null || band.Image == null)
                {
                    continue;
                }

                float driftOffsetX = Mathf.Sin((_elapsedSeconds * 0.55f) + band.Phase) * 0.06f
                    + ((_elapsedSeconds * band.DriftSpeedX) % 0.14f);
                float centeredX = 0.5f + ((band.BaseAnchorX - 0.5f + driftOffsetX) * _horizontalSpreadScale);
                float x = Mathf.Clamp(centeredX, 0.08f, 0.92f);
                float y = Mathf.Clamp(
                    band.BaseAnchorY + (Mathf.Sin((_elapsedSeconds * 0.7f) + band.Phase) * band.BobAmplitudeY),
                    0.12f,
                    0.44f);

                Vector2 anchor = new Vector2(x, y);
                band.Rect.anchorMin = anchor;
                band.Rect.anchorMax = anchor;

                Color color = band.Image.color;
                float shimmer = 0.78f + (0.22f * Mathf.Sin((_elapsedSeconds * 0.9f) + band.Phase));
                color.a = band.BaseAlpha * shimmer * intensity;
                band.Image.color = color;
            }

            for (int i = 0; i < _wisps.Length; i++)
            {
                WispRuntime wisp = _wisps[i];
                if (wisp.Rect == null || wisp.Image == null)
                {
                    continue;
                }

                float swayX = Mathf.Cos((_elapsedSeconds * 0.85f) + wisp.Phase) * 0.025f
                    + Mathf.Sin((_elapsedSeconds * 0.45f) + wisp.Phase) * (wisp.DriftSpeed.x * 2.5f);
                float swayY = Mathf.Sin((_elapsedSeconds * wisp.SwayFrequency) + wisp.Phase) * wisp.SwayAmplitudeY
                    + Mathf.Sin((_elapsedSeconds * 0.35f) + wisp.Phase) * (wisp.DriftSpeed.y * 2.0f);

                float centeredX = 0.5f + ((wisp.BaseAnchor.x - 0.5f + swayX) * _horizontalSpreadScale);
                float x = Mathf.Clamp(centeredX, 0.06f, 0.94f);
                float y = Mathf.Clamp(wisp.BaseAnchor.y + swayY, 0.18f, 0.84f);

                Vector2 anchor = new Vector2(x, y);
                wisp.Rect.anchorMin = anchor;
                wisp.Rect.anchorMax = anchor;

                float pulse = 0.45f + (0.55f * (0.5f + (0.5f * Mathf.Sin((_elapsedSeconds * wisp.PulseFrequency) + wisp.Phase))));
                Color color = wisp.Image.color;
                color.a = wisp.BaseAlpha * pulse * intensity;
                wisp.Image.color = color;
            }
        }

        private static Texture2D BuildWispTexture()
        {
            const int size = 5;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgFireflyWispPixelTex"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.35f);
            Color mid = new Color(1f, 1f, 1f, 0.72f);
            Color core = new Color(1f, 1f, 1f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dist = Mathf.Abs(x - 2) + Mathf.Abs(y - 2);
                    Color pixel = dist == 0 ? core : (dist == 1 ? mid : (dist == 2 ? soft : clear));
                    tex.SetPixel(x, y, pixel);
                }
            }

            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildMistBandTexture()
        {
            const int width = 18;
            const int height = 4;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgMistWispBandPixelTex"
            };

            for (int y = 0; y < height; y++)
            {
                float verticalFalloff = (y == 1 || y == 2) ? 1f : 0.42f;
                for (int x = 0; x < width; x++)
                {
                    float nx = (x + 0.5f) / width;
                    float edge = Mathf.Sin(nx * Mathf.PI);
                    float alpha = Mathf.Clamp01(edge * edge * verticalFalloff);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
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
