using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgDiscoveryGleamPreset
    {
        SupplyCacheGold = 0,
        LandmarkBeaconCyan = 1,
        StoryClueIvory = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art treasure cache gleam, landmark beacon flare,
    /// and story clue radial sparkle burst director. Inactive when idle so smoke
    /// captures remain unaffected.
    /// </summary>
    public sealed class RpgTreasureGleamAndDiscoveryBurstDirector : IDisposable
    {
        public const int DefaultSortingOrder = 148;
        public const int SparkCount = 6;

        private struct SparkRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float AngleRad;
            public float MaxDistancePx;
            public float Phase;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly RectTransform _gleamRect;
        private readonly Image _gleamImage;
        private readonly SparkRuntime[] _sparks;
        private readonly Texture2D _gleamTexture;
        private readonly Texture2D _sparkTexture;
        private readonly Sprite _gleamSprite;
        private readonly Sprite _sparkSprite;

        private bool _disposed;
        private float _elapsed;
        private float _totalDuration;
        private Vector2 _normalizedAnchor = new Vector2(0.5f, 0.5f);

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgDiscoveryGleamPreset ActivePreset { get; private set; }
        public float RemainingDuration => IsActive ? Mathf.Max(0f, _totalDuration - _elapsed) : 0f;

        public RpgTreasureGleamAndDiscoveryBurstDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgTreasureGleamAndDiscoveryBurstDirector", typeof(RectTransform));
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

            _gleamTexture = CreateGleamDiamondTexture();
            _sparkTexture = CreateBurstSparkTexture();
            _gleamSprite = Sprite.Create(_gleamTexture, new Rect(0f, 0f, _gleamTexture.width, _gleamTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _sparkSprite = Sprite.Create(_sparkTexture, new Rect(0f, 0f, _sparkTexture.width, _sparkTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _gleamImage = CreateLayerImage("DiscoveryGleamStar", _gleamSprite);
            _gleamRect = _gleamImage.rectTransform;

            _sparks = new SparkRuntime[SparkCount];
            float[] distances = { 26f, 32f, 24f, 30f, 28f, 34f };
            for (int i = 0; i < SparkCount; i++)
            {
                Image sparkImg = CreateLayerImage($"DiscoveryBurstSpark_{i}", _sparkSprite);
                _sparks[i] = new SparkRuntime
                {
                    Rect = sparkImg.rectTransform,
                    Image = sparkImg,
                    AngleRad = i * (Mathf.PI * 2f / SparkCount) + 0.25f,
                    MaxDistancePx = distances[i],
                    Phase = i * 0.78f,
                };
            }

            _rootObject.SetActive(false);
        }

        public void TriggerDiscovery(RpgDiscoveryGleamPreset preset, Vector2 normalizedAnchor, float duration = 0.55f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _normalizedAnchor = new Vector2(
                Mathf.Clamp(normalizedAnchor.x, 0.10f, 0.90f),
                Mathf.Clamp(normalizedAnchor.y, 0.14f, 0.86f));
            _totalDuration = Mathf.Clamp(duration, 0.20f, 1.80f);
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
            float easeOut = 1f - (1f - progress) * (1f - progress);
            Vector2 size = ResolveViewportSize(viewportSize);
            bool narrowPortrait = size.x < size.y * 0.72f;
            float unitScale = narrowPortrait
                ? Mathf.Clamp(size.x / 320f, 0.75f, 1.15f)
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.80f);

            GetPresetPalette(ActivePreset, out Color gleamColor, out Color sparkColor);

            float marginX = Mathf.Clamp(size.x * 0.08f, 18f, 48f);
            float marginY = Mathf.Clamp(size.y * 0.10f, 22f, 56f);
            float anchorX = Mathf.Clamp(_normalizedAnchor.x * size.x, marginX, size.x - marginX);
            float anchorY = Mathf.Clamp(_normalizedAnchor.y * size.y, marginY, size.y - marginY);

            float gleamScale = progress < 0.30f
                ? Mathf.Lerp(0.55f, 1.35f, progress / 0.30f)
                : Mathf.Lerp(1.35f, 0.75f, (progress - 0.30f) / 0.70f);
            float gleamPx = Mathf.Round(28f * unitScale * gleamScale);
            _gleamRect.sizeDelta = new Vector2(gleamPx, gleamPx);
            _gleamRect.anchoredPosition = new Vector2(Mathf.Round(anchorX), Mathf.Round(anchorY));
            _gleamRect.localEulerAngles = new Vector3(0f, 0f, progress * 35f);

            float gleamAlpha = progress < 0.25f
                ? Mathf.Lerp(0.65f, 1.0f, progress / 0.25f)
                : Mathf.Lerp(1.0f, 0f, (progress - 0.25f) / 0.75f);
            Color resolvedGleam = gleamColor;
            resolvedGleam.a = Mathf.Clamp01(gleamColor.a * gleamAlpha);
            _gleamImage.color = resolvedGleam;

            float sparkPx = Mathf.Max(4f, Mathf.Round(6f * unitScale * Mathf.Lerp(1.1f, 0.65f, progress)));
            for (int i = 0; i < _sparks.Length; i++)
            {
                SparkRuntime spark = _sparks[i];
                float dist = spark.MaxDistancePx * unitScale * easeOut;
                float sx = Mathf.Clamp(anchorX + Mathf.Cos(spark.AngleRad) * dist, 8f, size.x - 8f);
                float sy = Mathf.Clamp(anchorY + Mathf.Sin(spark.AngleRad) * dist + progress * 8f * unitScale, 8f, size.y - 8f);

                spark.Rect.sizeDelta = new Vector2(sparkPx, sparkPx);
                spark.Rect.anchoredPosition = new Vector2(Mathf.Round(sx), Mathf.Round(sy));

                float twinkle = 0.70f + 0.30f * Mathf.Sin(_elapsed * 10f + spark.Phase);
                Color resolvedSpark = sparkColor;
                resolvedSpark.a = Mathf.Clamp01(sparkColor.a * (1f - progress) * twinkle);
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

            DestroyAsset(_gleamSprite);
            DestroyAsset(_sparkSprite);
            DestroyAsset(_gleamTexture);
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

        private static void GetPresetPalette(RpgDiscoveryGleamPreset preset, out Color gleam, out Color spark)
        {
            switch (preset)
            {
                case RpgDiscoveryGleamPreset.LandmarkBeaconCyan:
                    gleam = new Color(0.62f, 0.96f, 1.00f, 0.96f);
                    spark = new Color(0.86f, 0.99f, 1.00f, 0.94f);
                    break;
                case RpgDiscoveryGleamPreset.StoryClueIvory:
                    gleam = new Color(1.00f, 0.95f, 0.80f, 0.94f);
                    spark = new Color(1.00f, 0.86f, 0.54f, 0.92f);
                    break;
                default:
                    gleam = new Color(1.00f, 0.88f, 0.42f, 0.98f);
                    spark = new Color(1.00f, 0.96f, 0.72f, 0.96f);
                    break;
            }
        }

        private static Texture2D CreateGleamDiamondTexture()
        {
            const int size = 14;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgDiscoveryGleamTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - center);
                    float dy = Mathf.Abs(y - center);
                    bool core = dx <= 1.6f && dy <= 1.6f;
                    bool longAxis = (dx <= 0.7f && dy <= 6.2f) || (dy <= 0.7f && dx <= 6.2f);
                    bool innerDiamond = (dx + dy) <= 3.6f;
                    float alpha = core ? 1.0f : (longAxis ? 0.85f : (innerDiamond ? 0.55f : 0f));
                    texture.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateBurstSparkTexture()
        {
            const int size = 4;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgDiscoverySparkTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1.0f);
            Color edge = new Color(1f, 1f, 1f, 0.55f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool center = (x == 1 || x == 2) && (y == 1 || y == 2);
                    bool corner = (x == 0 || x == 3) && (y == 0 || y == 3);
                    texture.SetPixel(x, y, center ? core : (corner ? clear : edge));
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
