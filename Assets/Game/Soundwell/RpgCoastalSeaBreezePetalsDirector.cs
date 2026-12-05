using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Atmospheric preset for windborne coastal sea-breeze particles and drifting petals.
    /// </summary>
    public enum RpgSeaBreezePreset
    {
        HarborSaltSpray = 0,
        BellridgeReedFluff = 1,
        MemorialBlossomDrift = 2
    }

    /// <summary>
    /// Standalone non-blocking pixel-art windborne sea-breeze petal, reed-fluff, and salt-spray
    /// director for Linchao Harbor, Bellridge overlooks, and Memorial/Epilogue scenes.
    /// Kept inactive when idle so idle/smoke captures remain untouched.
    /// </summary>
    public sealed class RpgCoastalSeaBreezePetalsDirector : IDisposable
    {
        public const int DefaultSortingOrder = 140;
        public const int ParticleCount = 8;
        public const float FadeInDuration = 0.55f;
        public const float FadeOutDuration = 0.50f;

        private const float MaxDeltaTimeStep = 0.25f;

        private struct BreezeParticleRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 NormalizedPos;
            public Vector2 BaseVelocity;
            public float FlutterAmplitudeY;
            public float FlutterFrequency;
            public float SpinSpeedDeg;
            public float Phase;
            public float BaseAlpha;
            public bool UsesSecondaryColor;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly Texture2D _petalTexture;
        private readonly Sprite _petalSprite;
        private readonly BreezeParticleRuntime[] _particles = new BreezeParticleRuntime[ParticleCount];

        private RpgSeaBreezePreset _preset = RpgSeaBreezePreset.HarborSaltSpray;
        private float _targetIntensity;
        private float _currentIntensity;
        private float _elapsedSeconds;
        private float _windSpeedMultiplier = 1f;
        private float _horizontalSpreadScale = 1f;
        private bool _visible;
        private bool _disposed;

        public GameObject RootObject => _rootObject;
        public Canvas OverlayCanvas => _canvas;
        public RpgSeaBreezePreset ActivePreset => _preset;
        public float CurrentIntensity => _currentIntensity;
        public bool IsVisible => _visible && !_disposed;
        public bool IsDisposed => _disposed;

        public RpgCoastalSeaBreezePetalsDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgCoastalSeaBreezePetalsDirector");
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

            _petalTexture = BuildPetalPixelTexture();
            _petalSprite = Sprite.Create(
                _petalTexture,
                new Rect(0f, 0f, _petalTexture.width, _petalTexture.height),
                new Vector2(0.5f, 0.5f),
                16f);

            BuildParticles();
            ApplyPresetStyle(_preset);
            ApplyVisualState();

            _rootObject.SetActive(false);
        }

        public void Show(RpgSeaBreezePreset preset, float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            _preset = preset;
            _targetIntensity = Mathf.Clamp01(intensity);
            _visible = _targetIntensity > 0.001f;
            ApplyPresetStyle(_preset);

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
            _horizontalSpreadScale = aspect < 0.75f ? 0.80f : 1f;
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
            for (int i = 0; i < _particles.Length; i++)
            {
                BreezeParticleRuntime p = _particles[i];
                p.NormalizedPos.x += p.BaseVelocity.x * _windSpeedMultiplier * dt;
                p.NormalizedPos.y += p.BaseVelocity.y * _windSpeedMultiplier * dt;

                if (p.NormalizedPos.x > 0.96f)
                {
                    p.NormalizedPos.x = 0.04f;
                }
                else if (p.NormalizedPos.x < 0.04f)
                {
                    p.NormalizedPos.x = 0.96f;
                }

                if (p.NormalizedPos.y < 0.14f)
                {
                    p.NormalizedPos.y = 0.86f;
                }
                else if (p.NormalizedPos.y > 0.86f)
                {
                    p.NormalizedPos.y = 0.14f;
                }

                _particles[i] = p;
            }

            ApplyVisualState();
        }

        public Vector2 GetParticleAnchor(int index)
        {
            if (index < 0 || index >= _particles.Length || _particles[index].Rect == null)
            {
                return Vector2.zero;
            }

            return _particles[index].Rect.anchorMin;
        }

        public Color GetParticleColor(int index)
        {
            if (index < 0 || index >= _particles.Length || _particles[index].Image == null)
            {
                return Color.clear;
            }

            return _particles[index].Image.color;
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

            DestroyUnityObject(_petalSprite);
            DestroyUnityObject(_petalTexture);
            DestroyUnityObject(_rootObject);
        }

        private void BuildParticles()
        {
            Vector2[] startPositions =
            {
                new Vector2(0.10f, 0.78f),
                new Vector2(0.24f, 0.62f),
                new Vector2(0.38f, 0.82f),
                new Vector2(0.51f, 0.54f),
                new Vector2(0.64f, 0.74f),
                new Vector2(0.76f, 0.44f),
                new Vector2(0.84f, 0.68f),
                new Vector2(0.91f, 0.36f)
            };

            Vector2[] velocities =
            {
                new Vector2(0.065f, -0.022f),
                new Vector2(0.052f, -0.018f),
                new Vector2(0.070f, -0.026f),
                new Vector2(0.058f, -0.020f),
                new Vector2(0.062f, -0.024f),
                new Vector2(0.048f, -0.016f),
                new Vector2(0.066f, -0.021f),
                new Vector2(0.055f, -0.019f)
            };

            Vector2[] sizes =
            {
                new Vector2(6f, 4f),
                new Vector2(5f, 3f),
                new Vector2(6f, 4f),
                new Vector2(4f, 3f),
                new Vector2(6f, 4f),
                new Vector2(5f, 3f),
                new Vector2(6f, 4f),
                new Vector2(5f, 3f)
            };

            for (int i = 0; i < ParticleCount; i++)
            {
                GameObject go = new GameObject("SeaBreezeParticle_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_rootObject.transform, false);

                RectTransform rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = sizes[i];

                Image img = go.GetComponent<Image>();
                img.sprite = _petalSprite;
                img.raycastTarget = false;
                img.preserveAspect = true;

                _particles[i] = new BreezeParticleRuntime
                {
                    Rect = rect,
                    Image = img,
                    NormalizedPos = startPositions[i],
                    BaseVelocity = velocities[i],
                    FlutterAmplitudeY = 0.015f + ((i % 3) * 0.005f),
                    FlutterFrequency = 2.1f + (i * 0.28f),
                    SpinSpeedDeg = 28f + ((i % 4) * 14f),
                    Phase = i * 0.93f,
                    BaseAlpha = 0.64f + ((i % 2) * 0.16f),
                    UsesSecondaryColor = (i % 2) == 1
                };
            }
        }

        private void ApplyPresetStyle(RpgSeaBreezePreset preset)
        {
            Color primary;
            Color secondary;

            switch (preset)
            {
                case RpgSeaBreezePreset.BellridgeReedFluff:
                    primary = new Color(1.00f, 0.96f, 0.86f, 1f);
                    secondary = new Color(0.93f, 0.84f, 0.61f, 1f);
                    _windSpeedMultiplier = 0.82f;
                    break;
                case RpgSeaBreezePreset.MemorialBlossomDrift:
                    primary = new Color(1.00f, 0.84f, 0.88f, 1f);
                    secondary = new Color(1.00f, 0.94f, 0.95f, 1f);
                    _windSpeedMultiplier = 0.72f;
                    break;
                default:
                    primary = new Color(0.94f, 0.98f, 1.00f, 1f);
                    secondary = new Color(0.74f, 0.89f, 0.95f, 1f);
                    _windSpeedMultiplier = 1.15f;
                    break;
            }

            for (int i = 0; i < _particles.Length; i++)
            {
                if (_particles[i].Image != null)
                {
                    Color c = _particles[i].UsesSecondaryColor ? secondary : primary;
                    c.a = _particles[i].Image.color.a;
                    _particles[i].Image.color = c;
                }
            }
        }

        private void ApplyVisualState()
        {
            float intensity = Mathf.Clamp01(_currentIntensity);

            for (int i = 0; i < _particles.Length; i++)
            {
                BreezeParticleRuntime p = _particles[i];
                if (p.Rect == null || p.Image == null)
                {
                    continue;
                }

                float flutterY = Mathf.Sin((_elapsedSeconds * p.FlutterFrequency) + p.Phase) * p.FlutterAmplitudeY;
                float centeredX = 0.5f + ((p.NormalizedPos.x - 0.5f) * _horizontalSpreadScale);
                float x = Mathf.Clamp(centeredX, 0.04f, 0.96f);
                float y = Mathf.Clamp(p.NormalizedPos.y + flutterY, 0.12f, 0.88f);

                Vector2 anchor = new Vector2(x, y);
                p.Rect.anchorMin = anchor;
                p.Rect.anchorMax = anchor;

                float tiltAngle = Mathf.Sin((_elapsedSeconds * 1.9f) + p.Phase) * p.SpinSpeedDeg * 0.45f;
                p.Rect.localRotation = Quaternion.Euler(0f, 0f, tiltAngle);

                float edgeFade = Mathf.Sin(Mathf.Clamp01((x - 0.04f) / 0.92f) * Mathf.PI);
                float shimmer = 0.75f + (0.25f * Mathf.Clamp01(edgeFade));
                Color color = p.Image.color;
                color.a = p.BaseAlpha * shimmer * intensity;
                p.Image.color = color;
            }
        }

        private static Texture2D BuildPetalPixelTexture()
        {
            const int width = 6;
            const int height = 4;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSeaBreezePetalPixelTex"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.55f);
            Color solid = new Color(1f, 1f, 1f, 1f);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool inner = (y == 1 || y == 2) && x >= 1 && x <= 4;
                    bool tip = (y == 0 && (x == 2 || x == 3)) || (y == 3 && (x == 2 || x == 3))
                        || ((y == 1 || y == 2) && (x == 0 || x == 5));
                    tex.SetPixel(x, y, inner ? solid : (tip ? soft : clear));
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
