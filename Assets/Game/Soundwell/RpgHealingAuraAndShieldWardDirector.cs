using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgSupportAuraPreset
    {
        EmeraldHerbHeal = 0,
        AmberWardBarrier = 1,
        SeafoamCleansePulse = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art healing aura, protective shield ward ring,
    /// and status-cleanse sparkle burst director. Inactive when idle so smoke captures
    /// remain unaffected.
    /// </summary>
    public sealed class RpgHealingAuraAndShieldWardDirector : IDisposable
    {
        public const int DefaultSortingOrder = 147;
        public const int SparkCount = 5;

        private struct SparkRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float AngleOffsetRad;
            public float RadiusScale;
            public float RiseSpeedPx;
            public float Phase;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly RectTransform _ringRect;
        private readonly Image _ringImage;
        private readonly SparkRuntime[] _sparks;
        private readonly Texture2D _ringTexture;
        private readonly Texture2D _sparkTexture;
        private readonly Sprite _ringSprite;
        private readonly Sprite _sparkSprite;

        private bool _disposed;
        private float _elapsed;
        private float _totalDuration;
        private Vector2 _normalizedAnchor = new Vector2(0.5f, 0.5f);

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgSupportAuraPreset ActivePreset { get; private set; }
        public float RemainingDuration => IsActive ? Mathf.Max(0f, _totalDuration - _elapsed) : 0f;

        public RpgHealingAuraAndShieldWardDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgHealingAuraAndShieldWardDirector", typeof(RectTransform));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _rootRect = _rootObject.GetComponent<RectTransform>();
            _rootRect.anchorMin = Vector2.zero;
            _rootRect.anchorMax = Vector2.one;
            _rootRect.offsetMin = Vector2.zero;
            _rootRect.offsetMax = Vector2.zero;

            _canvas = _rootObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = sortingOrder;
            _canvas.pixelPerfect = true;

            _ringTexture = CreateWardRingTexture();
            _sparkTexture = CreateHealPlusTexture();
            _ringSprite = Sprite.Create(_ringTexture, new Rect(0f, 0f, _ringTexture.width, _ringTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _sparkSprite = Sprite.Create(_sparkTexture, new Rect(0f, 0f, _sparkTexture.width, _sparkTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _ringImage = CreateLayerImage("SupportAuraRing", _ringSprite);
            _ringRect = _ringImage.rectTransform;

            _sparks = new SparkRuntime[SparkCount];
            float[] radii = { 0.85f, 1.05f, 0.95f, 1.12f, 0.78f };
            float[] rise = { 26f, 32f, 22f, 28f, 34f };

            for (int i = 0; i < SparkCount; i++)
            {
                Image sparkImg = CreateLayerImage($"SupportAuraSpark_{i}", _sparkSprite);
                _sparks[i] = new SparkRuntime
                {
                    Rect = sparkImg.rectTransform,
                    Image = sparkImg,
                    AngleOffsetRad = i * (Mathf.PI * 2f / SparkCount),
                    RadiusScale = radii[i],
                    RiseSpeedPx = rise[i],
                    Phase = i * 0.85f,
                };
            }

            _rootObject.SetActive(false);
        }

        public void TriggerAura(RpgSupportAuraPreset preset, Vector2 normalizedAnchor, float duration = 0.65f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _normalizedAnchor = new Vector2(
                Mathf.Clamp(normalizedAnchor.x, 0.10f, 0.90f),
                Mathf.Clamp(normalizedAnchor.y, 0.14f, 0.86f));
            _totalDuration = Mathf.Clamp(duration, 0.25f, 2.0f);
            _elapsed = 0f;
            IsActive = true;

            if (!_rootObject.activeSelf)
            {
                _rootObject.SetActive(true);
            }

            Step(0f, null);
        }

        public void Step(float deltaTime, Vector2? viewportSize = null)
        {
            if (_disposed || !IsActive)
            {
                return;
            }

            if (deltaTime > 0f)
            {
                _elapsed += Mathf.Min(deltaTime, 0.25f);
            }

            if (_elapsed >= _totalDuration)
            {
                Stop();
                return;
            }

            float progress = Mathf.Clamp01(_elapsed / _totalDuration);
            Vector2 size = ResolveViewportSize(viewportSize);
            bool narrowPortrait = size.x < size.y * 0.72f;
            float unitScale = narrowPortrait
                ? Mathf.Clamp(size.x / 320f, 0.75f, 1.15f)
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.80f);

            GetPresetStyle(ActivePreset, out Color ringColor, out Color sparkColor, out bool orbitMode);

            float marginX = Mathf.Clamp(size.x * 0.08f, 18f, 48f);
            float marginY = Mathf.Clamp(size.y * 0.10f, 22f, 56f);
            float anchorX = Mathf.Clamp(_normalizedAnchor.x * size.x, marginX, size.x - marginX);
            float anchorY = Mathf.Clamp(_normalizedAnchor.y * size.y, marginY, size.y - marginY);

            float ringGrow = orbitMode
                ? (0.90f + 0.15f * Mathf.Sin(progress * Mathf.PI))
                : Mathf.Lerp(0.68f, 1.38f, progress);
            float ringPx = Mathf.Round(34f * unitScale * ringGrow);
            _ringRect.sizeDelta = new Vector2(ringPx, ringPx);
            _ringRect.anchoredPosition = new Vector2(Mathf.Round(anchorX), Mathf.Round(anchorY));

            float envelope = progress < 0.20f
                ? (progress / 0.20f)
                : Mathf.Clamp01(1f - (progress - 0.20f) / 0.80f);
            Color resolvedRing = ringColor;
            resolvedRing.a = Mathf.Clamp01(ringColor.a * (0.25f + 0.75f * envelope));
            _ringImage.color = resolvedRing;

            float baseRadius = 18f * unitScale;
            float sparkPx = Mathf.Max(5f, Mathf.Round(7f * unitScale));

            for (int i = 0; i < _sparks.Length; i++)
            {
                SparkRuntime spark = _sparks[i];
                float angle = spark.AngleOffsetRad + (orbitMode ? progress * Mathf.PI * 1.5f : progress * 0.65f);
                float radius = baseRadius * spark.RadiusScale * (orbitMode ? 1.0f : Mathf.Lerp(0.7f, 1.15f, progress));
                float riseY = orbitMode ? (Mathf.Sin(_elapsed * 5f + spark.Phase) * 3f * unitScale) : (progress * spark.RiseSpeedPx * unitScale);

                float sx = Mathf.Clamp(anchorX + Mathf.Cos(angle) * radius, 8f, size.x - 8f);
                float sy = Mathf.Clamp(anchorY + Mathf.Sin(angle) * (radius * 0.55f) + riseY, 8f, size.y - 8f);

                spark.Rect.sizeDelta = new Vector2(sparkPx, sparkPx);
                spark.Rect.anchoredPosition = new Vector2(Mathf.Round(sx), Mathf.Round(sy));

                float twinkle = 0.72f + 0.28f * Mathf.Sin(_elapsed * 9f + spark.Phase);
                Color resolvedSpark = sparkColor;
                resolvedSpark.a = Mathf.Clamp01(sparkColor.a * (0.30f + 0.70f * envelope) * twinkle);
                spark.Image.color = resolvedSpark;
            }
        }

        public void Stop()
        {
            if (_disposed)
            {
                return;
            }

            IsActive = false;
            _elapsed = _totalDuration;
            if (_rootObject != null && _rootObject.activeSelf)
            {
                _rootObject.SetActive(false);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            IsActive = false;

            DestroyAsset(_ringSprite);
            DestroyAsset(_sparkSprite);
            DestroyAsset(_ringTexture);
            DestroyAsset(_sparkTexture);

            if (_rootObject != null)
            {
                DestroyAsset(_rootObject);
            }
        }

        private Image CreateLayerImage(string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rootObject.transform, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = false;
            image.raycastTarget = false;
            return image;
        }

        private Vector2 ResolveViewportSize(Vector2? viewportSize)
        {
            if (viewportSize.HasValue && viewportSize.Value.x > 1f && viewportSize.Value.y > 1f)
            {
                return viewportSize.Value;
            }

            if (_rootRect != null && _rootRect.rect.width > 1f && _rootRect.rect.height > 1f)
            {
                return _rootRect.rect.size;
            }

            return new Vector2(Mathf.Max(320f, Screen.width), Mathf.Max(180f, Screen.height));
        }

        private static void GetPresetStyle(
            RpgSupportAuraPreset preset,
            out Color ring,
            out Color spark,
            out bool orbitMode)
        {
            switch (preset)
            {
                case RpgSupportAuraPreset.AmberWardBarrier:
                    ring = new Color(0.98f, 0.78f, 0.34f, 0.88f);
                    spark = new Color(1.00f, 0.92f, 0.62f, 0.94f);
                    orbitMode = true;
                    break;
                case RpgSupportAuraPreset.SeafoamCleansePulse:
                    ring = new Color(0.62f, 0.94f, 0.96f, 0.86f);
                    spark = new Color(0.90f, 1.00f, 0.98f, 0.95f);
                    orbitMode = false;
                    break;
                default:
                    ring = new Color(0.46f, 0.92f, 0.62f, 0.86f);
                    spark = new Color(0.84f, 1.00f, 0.78f, 0.96f);
                    orbitMode = false;
                    break;
            }
        }

        private static Texture2D CreateWardRingTexture()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSupportAuraRingTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = (dist >= 5.2f && dist <= 6.8f) ? 0.95f : ((dist >= 4.2f && dist <= 7.4f) ? 0.40f : 0f);
                    texture.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateHealPlusTexture()
        {
            const int size = 5;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSupportAuraSparkTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1.00f);
            Color arm = new Color(1f, 1f, 1f, 0.75f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool center = x == 2 && y == 2;
                    bool plus = (x == 2 && y >= 0 && y <= 4) || (y == 2 && x >= 0 && x <= 4);
                    texture.SetPixel(x, y, center ? core : (plus ? arm : clear));
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static void DestroyAsset(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(asset);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
