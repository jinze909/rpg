using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgCelebrationSparkPreset
    {
        PartyLevelUpGold = 0,
        SkillUnlockAzure = 1,
        ChapterMilestoneAmber = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art level-up crown crest and ascending
    /// celebration sparkle director for party growth, skill unlocks, and chapter
    /// milestones. Inactive when idle so smoke captures remain unaffected.
    /// </summary>
    public sealed class RpgLevelUpCrownAndBannerSparkDirector : IDisposable
    {
        public const int DefaultSortingOrder = 152;
        public const int SparkCount = 6;

        private struct SparkRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float SpreadX;
            public float RisePx;
            public float Phase;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly RectTransform _crownRect;
        private readonly Image _crownImage;
        private readonly SparkRuntime[] _sparks;
        private readonly Texture2D _crownTexture;
        private readonly Texture2D _sparkTexture;
        private readonly Sprite _crownSprite;
        private readonly Sprite _sparkSprite;

        private bool _disposed;
        private float _elapsed;
        private float _totalDuration;
        private Vector2 _normalizedAnchor = new Vector2(0.5f, 0.55f);

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgCelebrationSparkPreset ActivePreset { get; private set; }
        public float RemainingDuration => IsActive ? Mathf.Max(0f, _totalDuration - _elapsed) : 0f;

        public RpgLevelUpCrownAndBannerSparkDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgLevelUpCrownAndBannerSparkDirector", typeof(RectTransform));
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

            _crownTexture = CreateCrownCrestTexture();
            _sparkTexture = CreateSparkDiamondTexture();
            _crownSprite = Sprite.Create(_crownTexture, new Rect(0f, 0f, _crownTexture.width, _crownTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _sparkSprite = Sprite.Create(_sparkTexture, new Rect(0f, 0f, _sparkTexture.width, _sparkTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _crownImage = CreateLayerImage("LevelUpCrownCrest", _crownSprite);
            _crownRect = _crownImage.rectTransform;

            _sparks = new SparkRuntime[SparkCount];
            float[] spreads = { -28f, -17f, -7f, 7f, 17f, 28f };
            float[] rises = { 34f, 44f, 38f, 42f, 36f, 46f };

            for (int i = 0; i < SparkCount; i++)
            {
                Image sparkImg = CreateLayerImage($"LevelUpSpark_{i}", _sparkSprite);
                _sparks[i] = new SparkRuntime
                {
                    Rect = sparkImg.rectTransform,
                    Image = sparkImg,
                    SpreadX = spreads[i],
                    RisePx = rises[i],
                    Phase = i * 0.91f,
                };
            }

            _rootObject.SetActive(false);
        }

        public void TriggerCelebration(RpgCelebrationSparkPreset preset, Vector2 normalizedAnchor, float duration = 0.85f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _normalizedAnchor = new Vector2(
                Mathf.Clamp(normalizedAnchor.x, 0.12f, 0.88f),
                Mathf.Clamp(normalizedAnchor.y, 0.16f, 0.82f));
            _totalDuration = Mathf.Clamp(duration, 0.30f, 2.20f);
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

            GetPresetPalette(ActivePreset, out Color crownColor, out Color sparkColor);

            float marginX = Mathf.Clamp(size.x * 0.10f, 20f, 52f);
            float marginY = Mathf.Clamp(size.y * 0.12f, 24f, 60f);
            float anchorX = Mathf.Clamp(_normalizedAnchor.x * size.x, marginX, size.x - marginX);
            float anchorY = Mathf.Clamp(_normalizedAnchor.y * size.y, marginY, size.y - marginY);

            float popScale = progress < 0.22f
                ? Mathf.Lerp(0.60f, 1.22f, progress / 0.22f)
                : (progress < 0.38f ? Mathf.Lerp(1.22f, 1.00f, (progress - 0.22f) / 0.16f) : 1.00f);
            float crownW = Mathf.Round(28f * unitScale * popScale);
            float crownH = Mathf.Round(20f * unitScale * popScale);
            float crownFloatY = anchorY + Mathf.Round(progress * 14f * unitScale);

            _crownRect.sizeDelta = new Vector2(crownW, crownH);
            _crownRect.anchoredPosition = new Vector2(Mathf.Round(anchorX), Mathf.Clamp(crownFloatY, marginY, size.y - marginY));

            float fadeEnvelope = progress < 0.72f ? 1.0f : Mathf.Clamp01(1f - (progress - 0.72f) / 0.28f);
            Color resolvedCrown = crownColor;
            resolvedCrown.a = Mathf.Clamp01(crownColor.a * fadeEnvelope);
            _crownImage.color = resolvedCrown;

            float sparkPx = Mathf.Max(5f, Mathf.Round(6.5f * unitScale));
            for (int i = 0; i < _sparks.Length; i++)
            {
                SparkRuntime spark = _sparks[i];
                float sway = Mathf.Sin(_elapsed * 6f + spark.Phase) * 3.5f * unitScale;
                float sx = Mathf.Clamp(anchorX + spark.SpreadX * unitScale + sway, 8f, size.x - 8f);
                float sy = Mathf.Clamp(anchorY + progress * spark.RisePx * unitScale, 8f, size.y - 8f);

                spark.Rect.sizeDelta = new Vector2(sparkPx, sparkPx);
                spark.Rect.anchoredPosition = new Vector2(Mathf.Round(sx), Mathf.Round(sy));

                float twinkle = 0.65f + 0.35f * Mathf.Sin(_elapsed * 11f + spark.Phase);
                Color resolvedSpark = sparkColor;
                resolvedSpark.a = Mathf.Clamp01(sparkColor.a * fadeEnvelope * twinkle);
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

            DestroyAsset(_crownSprite);
            DestroyAsset(_sparkSprite);
            DestroyAsset(_crownTexture);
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

        private static void GetPresetPalette(RpgCelebrationSparkPreset preset, out Color crown, out Color spark)
        {
            switch (preset)
            {
                case RpgCelebrationSparkPreset.SkillUnlockAzure:
                    crown = new Color(0.58f, 0.90f, 1.00f, 0.96f);
                    spark = new Color(0.84f, 0.97f, 1.00f, 0.94f);
                    break;
                case RpgCelebrationSparkPreset.ChapterMilestoneAmber:
                    crown = new Color(0.98f, 0.76f, 0.40f, 0.95f);
                    spark = new Color(1.00f, 0.90f, 0.62f, 0.92f);
                    break;
                default:
                    crown = new Color(1.00f, 0.88f, 0.36f, 0.98f);
                    spark = new Color(1.00f, 0.96f, 0.74f, 0.96f);
                    break;
            }
        }

        private static Texture2D CreateCrownCrestTexture()
        {
            const int width = 14;
            const int height = 10;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLevelUpCrownTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color band = new Color(0.95f, 0.82f, 0.48f, 1.0f);
            Color body = new Color(1.00f, 0.94f, 0.72f, 1.0f);
            Color jewel = new Color(1.00f, 1.00f, 1.00f, 1.0f);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color pixel = clear;
                    if (y >= 1 && y <= 2 && x >= 1 && x <= 12)
                    {
                        pixel = band;
                    }
                    else if (y >= 3 && y <= 4 && x >= 1 && x <= 12)
                    {
                        pixel = (x == 4 || x == 6 || x == 7 || x == 9) && y == 3 ? jewel : body;
                    }
                    else if (y >= 5 && y <= 7)
                    {
                        bool leftPeak = x >= 1 && x <= 3 && (y - 5) <= (3 - x);
                        bool centerPeak = x >= 5 && x <= 8 && (y - 5) <= 2;
                        bool rightPeak = x >= 10 && x <= 12 && (y - 5) <= (x - 10);
                        if (leftPeak || centerPeak || rightPeak)
                        {
                            pixel = body;
                        }
                    }
                    else if (y == 8 && (x == 1 || x == 6 || x == 7 || x == 12))
                    {
                        pixel = jewel;
                    }

                    texture.SetPixel(x, y, pixel);
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateSparkDiamondTexture()
        {
            const int size = 5;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLevelUpSparkTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1.0f);
            Color arm = new Color(1f, 1f, 1f, 0.65f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dist = Mathf.Abs(x - 2) + Mathf.Abs(y - 2);
                    texture.SetPixel(x, y, dist == 0 ? core : (dist <= 2 ? arm : clear));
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
