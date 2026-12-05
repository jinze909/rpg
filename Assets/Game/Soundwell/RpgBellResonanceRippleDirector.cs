using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Acoustic-visual preset for bronze bell chimes, harbor fog horns, and Soundwell echoes.
    /// </summary>
    public enum RpgBellResonancePreset
    {
        SoundwellBronzeChime = 0,
        HarborFogHornPulse = 1,
        ShrineResonanceEcho = 2
    }

    /// <summary>
    /// Standalone non-blocking pixel-art acoustic shockwave ring and rising chime-spark director
    /// for Soundwell bronze bells, Linchao Harbor fog horns, and Bellridge shrine resonance beats.
    /// Kept inactive when idle so idle/smoke captures remain untouched.
    /// </summary>
    public sealed class RpgBellResonanceRippleDirector : IDisposable
    {
        public const int DefaultSortingOrder = 141;
        public const int RingCount = 3;
        public const int SparkCount = 4;
        public const float PulseDuration = 1.20f;

        private const float MaxDeltaTimeStep = 0.25f;

        private struct RingRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float DelaySeconds;
            public float StartSize;
            public float EndSize;
            public float BaseAlpha;
        }

        private struct SparkRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Direction;
            public float TravelDistance;
            public float Phase;
            public float BaseAlpha;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly Texture2D _ringTexture;
        private readonly Sprite _ringSprite;
        private readonly Texture2D _sparkTexture;
        private readonly Sprite _sparkSprite;
        private readonly RingRuntime[] _rings = new RingRuntime[RingCount];
        private readonly SparkRuntime[] _sparks = new SparkRuntime[SparkCount];

        private RpgBellResonancePreset _preset = RpgBellResonancePreset.SoundwellBronzeChime;
        private Vector2 _originAnchor = new Vector2(0.5f, 0.56f);
        private float _intensity;
        private float _pulseElapsed;
        private float _sizeScale = 1f;
        private bool _active;
        private bool _disposed;

        public GameObject RootObject => _rootObject;
        public Canvas OverlayCanvas => _canvas;
        public RpgBellResonancePreset ActivePreset => _preset;
        public Vector2 OriginAnchor => _originAnchor;
        public float PulseProgress => _active ? Mathf.Clamp01(_pulseElapsed / PulseDuration) : 0f;
        public bool IsActive => _active && !_disposed;
        public bool IsDisposed => _disposed;

        public RpgBellResonanceRippleDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgBellResonanceRippleDirector", typeof(RectTransform));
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

            _ringTexture = BuildRingPixelTexture();
            _ringSprite = Sprite.Create(
                _ringTexture,
                new Rect(0f, 0f, _ringTexture.width, _ringTexture.height),
                new Vector2(0.5f, 0.5f),
                16f);

            _sparkTexture = BuildSparkPixelTexture();
            _sparkSprite = Sprite.Create(
                _sparkTexture,
                new Rect(0f, 0f, _sparkTexture.width, _sparkTexture.height),
                new Vector2(0.5f, 0.5f),
                16f);

            BuildRings();
            BuildSparks();
            ApplyPresetPalette(_preset);
            ApplyVisualState();

            _rootObject.SetActive(false);
        }

        public void TriggerPulse(
            RpgBellResonancePreset preset,
            Vector2? normalizedOrigin = null,
            float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            _preset = preset;
            Vector2 rawOrigin = normalizedOrigin ?? new Vector2(0.5f, 0.56f);
            _originAnchor = new Vector2(
                Mathf.Clamp(rawOrigin.x, 0.14f, 0.86f),
                Mathf.Clamp(rawOrigin.y, 0.20f, 0.82f));
            _intensity = Mathf.Clamp01(intensity);
            _pulseElapsed = 0f;
            _active = _intensity > 0.001f;

            ApplyPresetPalette(_preset);
            if (_active && !_rootObject.activeSelf)
            {
                _rootObject.SetActive(true);
            }

            ApplyVisualState();
        }

        public void Stop(bool immediate = true)
        {
            if (_disposed)
            {
                return;
            }

            if (immediate)
            {
                _active = false;
                _pulseElapsed = 0f;
                _intensity = 0f;
                ApplyVisualState();
                if (_rootObject.activeSelf)
                {
                    _rootObject.SetActive(false);
                }
            }
            else
            {
                _pulseElapsed = Mathf.Max(_pulseElapsed, PulseDuration * 0.85f);
            }
        }

        public void ApplyViewportAspect(float width, float height)
        {
            if (_disposed || width <= 0f || height <= 0f)
            {
                return;
            }

            float aspect = width / height;
            _sizeScale = aspect < 0.75f ? 0.76f : 1f;
            ApplyVisualState();
        }

        public void Step(float deltaTime)
        {
            if (_disposed || !_active)
            {
                return;
            }

            float dt = Mathf.Clamp(deltaTime, 0f, MaxDeltaTimeStep);
            if (dt <= 0f)
            {
                return;
            }

            _pulseElapsed += dt;
            if (_pulseElapsed >= PulseDuration)
            {
                Stop(immediate: true);
                return;
            }

            ApplyVisualState();
        }

        public float GetRingSize(int index)
        {
            if (index < 0 || index >= _rings.Length || _rings[index].Rect == null)
            {
                return 0f;
            }

            return _rings[index].Rect.sizeDelta.x;
        }

        public Color GetRingColor(int index)
        {
            if (index < 0 || index >= _rings.Length || _rings[index].Image == null)
            {
                return Color.clear;
            }

            return _rings[index].Image.color;
        }

        public Vector2 GetSparkAnchor(int index)
        {
            if (index < 0 || index >= _sparks.Length || _sparks[index].Rect == null)
            {
                return Vector2.zero;
            }

            return _sparks[index].Rect.anchorMin;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _active = false;
            _intensity = 0f;

            DestroyUnityObject(_ringSprite);
            DestroyUnityObject(_ringTexture);
            DestroyUnityObject(_sparkSprite);
            DestroyUnityObject(_sparkTexture);
            DestroyUnityObject(_rootObject);
        }

        private void BuildRings()
        {
            float[] delays = { 0f, 0.16f, 0.34f };
            float[] startSizes = { 16f, 14f, 12f };
            float[] endSizes = { 96f, 84f, 70f };
            float[] alphas = { 0.85f, 0.68f, 0.52f };

            for (int i = 0; i < RingCount; i++)
            {
                GameObject go = new GameObject("BellResonanceRing_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_rootObject.transform, false);

                RectTransform rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(startSizes[i], startSizes[i]);

                Image img = go.GetComponent<Image>();
                img.sprite = _ringSprite;
                img.raycastTarget = false;
                img.preserveAspect = true;

                _rings[i] = new RingRuntime
                {
                    Rect = rect,
                    Image = img,
                    DelaySeconds = delays[i],
                    StartSize = startSizes[i],
                    EndSize = endSizes[i],
                    BaseAlpha = alphas[i]
                };
            }
        }

        private void BuildSparks()
        {
            Vector2[] directions =
            {
                new Vector2(-0.65f, 0.76f),
                new Vector2(0.68f, 0.73f),
                new Vector2(-0.35f, 0.94f),
                new Vector2(0.32f, 0.95f)
            };

            float[] distances = { 0.12f, 0.13f, 0.15f, 0.14f };

            for (int i = 0; i < SparkCount; i++)
            {
                GameObject go = new GameObject("BellChimeSpark_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_rootObject.transform, false);

                RectTransform rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(4f, 4f);

                Image img = go.GetComponent<Image>();
                img.sprite = _sparkSprite;
                img.raycastTarget = false;
                img.preserveAspect = true;

                _sparks[i] = new SparkRuntime
                {
                    Rect = rect,
                    Image = img,
                    Direction = directions[i],
                    TravelDistance = distances[i],
                    Phase = i * 1.4f,
                    BaseAlpha = 0.88f
                };
            }
        }

        private void ApplyPresetPalette(RpgBellResonancePreset preset)
        {
            Color ringPrimary;
            Color ringSecondary;
            Color sparkColor;

            switch (preset)
            {
                case RpgBellResonancePreset.HarborFogHornPulse:
                    ringPrimary = new Color(0.62f, 0.85f, 0.91f, 1f);
                    ringSecondary = new Color(0.35f, 0.56f, 0.66f, 1f);
                    sparkColor = new Color(0.82f, 0.95f, 0.98f, 1f);
                    break;
                case RpgBellResonancePreset.ShrineResonanceEcho:
                    ringPrimary = new Color(0.76f, 0.96f, 0.91f, 1f);
                    ringSecondary = new Color(0.55f, 0.85f, 0.78f, 1f);
                    sparkColor = new Color(0.92f, 1.00f, 0.96f, 1f);
                    break;
                default:
                    ringPrimary = new Color(0.96f, 0.82f, 0.48f, 1f);
                    ringSecondary = new Color(0.85f, 0.61f, 0.22f, 1f);
                    sparkColor = new Color(1.00f, 0.93f, 0.68f, 1f);
                    break;
            }

            for (int i = 0; i < _rings.Length; i++)
            {
                if (_rings[i].Image != null)
                {
                    Color c = (i % 2 == 0) ? ringPrimary : ringSecondary;
                    c.a = _rings[i].Image.color.a;
                    _rings[i].Image.color = c;
                }
            }

            for (int i = 0; i < _sparks.Length; i++)
            {
                if (_sparks[i].Image != null)
                {
                    Color c = sparkColor;
                    c.a = _sparks[i].Image.color.a;
                    _sparks[i].Image.color = c;
                }
            }
        }

        private void ApplyVisualState()
        {
            float baseIntensity = _active ? Mathf.Clamp01(_intensity) : 0f;

            for (int i = 0; i < _rings.Length; i++)
            {
                RingRuntime ring = _rings[i];
                if (ring.Rect == null || ring.Image == null)
                {
                    continue;
                }

                ring.Rect.anchorMin = _originAnchor;
                ring.Rect.anchorMax = _originAnchor;

                float localElapsed = _pulseElapsed - ring.DelaySeconds;
                float ringDuration = Mathf.Max(0.1f, PulseDuration - ring.DelaySeconds);
                if (!_active || localElapsed < 0f)
                {
                    float idleSize = ring.StartSize * _sizeScale;
                    ring.Rect.sizeDelta = new Vector2(idleSize, idleSize);
                    Color hidden = ring.Image.color;
                    hidden.a = 0f;
                    ring.Image.color = hidden;
                    continue;
                }

                float t = Mathf.Clamp01(localElapsed / ringDuration);
                float eased = 1f - ((1f - t) * (1f - t));
                float size = Mathf.Lerp(ring.StartSize, ring.EndSize, eased) * _sizeScale;
                ring.Rect.sizeDelta = new Vector2(size, size);

                float alphaEnvelope = Mathf.Sin(t * Mathf.PI);
                Color color = ring.Image.color;
                color.a = ring.BaseAlpha * alphaEnvelope * baseIntensity;
                ring.Image.color = color;
            }

            float globalT = _active ? Mathf.Clamp01(_pulseElapsed / PulseDuration) : 0f;
            float sparkFade = _active ? Mathf.Sin(globalT * Mathf.PI) : 0f;

            for (int i = 0; i < _sparks.Length; i++)
            {
                SparkRuntime spark = _sparks[i];
                if (spark.Rect == null || spark.Image == null)
                {
                    continue;
                }

                float dist = spark.TravelDistance * globalT * _sizeScale;
                float sway = Mathf.Sin((_pulseElapsed * 5.2f) + spark.Phase) * 0.012f;
                float x = Mathf.Clamp(_originAnchor.x + (spark.Direction.x * dist) + sway, 0.06f, 0.94f);
                float y = Mathf.Clamp(_originAnchor.y + (spark.Direction.y * dist), 0.12f, 0.92f);

                Vector2 anchor = new Vector2(x, y);
                spark.Rect.anchorMin = anchor;
                spark.Rect.anchorMax = anchor;

                Color color = spark.Image.color;
                color.a = spark.BaseAlpha * sparkFade * baseIntensity;
                spark.Image.color = color;
            }
        }

        private static Texture2D BuildRingPixelTexture()
        {
            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBellResonanceRingPixelTex"
            };

            float center = (size - 1) * 0.5f;
            const float outerRadius = 7.2f;
            const float innerRadius = 5.4f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float alpha = 0f;
                    if (dist >= innerRadius && dist <= outerRadius)
                    {
                        float mid = (innerRadius + outerRadius) * 0.5f;
                        float halfBand = (outerRadius - innerRadius) * 0.5f;
                        alpha = 1f - (Mathf.Abs(dist - mid) / halfBand * 0.45f);
                    }

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                }
            }

            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildSparkPixelTexture()
        {
            const int size = 3;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBellChimeSparkPixelTex"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.60f);
            Color core = new Color(1f, 1f, 1f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dist = Mathf.Abs(x - 1) + Mathf.Abs(y - 1);
                    tex.SetPixel(x, y, dist == 0 ? core : (dist == 1 ? soft : clear));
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
