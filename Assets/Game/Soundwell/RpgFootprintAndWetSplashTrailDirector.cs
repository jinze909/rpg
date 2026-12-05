using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgFootprintTrailPreset
    {
        HarborRainPuddle = 0,
        CoastalSandbar = 1,
        MeadowDewPath = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art footprint impression and expanding splash
    /// ring trail director for wet docks, coastal sandbars, and meadow dew paths.
    /// Inactive when idle so smoke captures remain untouched.
    /// </summary>
    public sealed class RpgFootprintAndWetSplashTrailDirector : IDisposable
    {
        public const int DefaultSortingOrder = 158;
        public const int TrailMarkCount = 6;
        public const float DefaultMarkDurationSeconds = 0.65f;

        private struct TrailMarkRuntime
        {
            public bool Active;
            public float Age;
            public float Duration;
            public float Intensity;
            public Vector2 AnchorNorm;
            public float AngleDeg;
            public RpgFootprintTrailPreset Preset;
            public RectTransform PrintRect;
            public Image PrintImage;
            public RectTransform SplashRect;
            public Image SplashImage;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly TrailMarkRuntime[] _marks;
        private readonly Texture2D _printTexture;
        private readonly Texture2D _splashTexture;
        private readonly Sprite _printSprite;
        private readonly Sprite _splashSprite;

        private bool _disposed;
        private int _nextPoolIndex;

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgFootprintTrailPreset LastPreset { get; private set; }

        public RpgFootprintAndWetSplashTrailDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgFootprintAndWetSplashTrailDirector", typeof(RectTransform));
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

            _printTexture = CreateFootprintTexture();
            _splashTexture = CreateSplashRingTexture();
            _printSprite = Sprite.Create(_printTexture, new Rect(0f, 0f, _printTexture.width, _printTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _splashSprite = Sprite.Create(_splashTexture, new Rect(0f, 0f, _splashTexture.width, _splashTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _marks = new TrailMarkRuntime[TrailMarkCount];
            for (int i = 0; i < TrailMarkCount; i++)
            {
                Image printImg = CreateLayerImage($"FootprintMark_{i}", _printSprite);
                Image splashImg = CreateLayerImage($"FootprintSplash_{i}", _splashSprite);
                printImg.color = new Color(1f, 1f, 1f, 0f);
                splashImg.color = new Color(1f, 1f, 1f, 0f);

                _marks[i] = new TrailMarkRuntime
                {
                    Active = false,
                    PrintRect = printImg.rectTransform,
                    PrintImage = printImg,
                    SplashRect = splashImg.rectTransform,
                    SplashImage = splashImg,
                };
            }

            _rootObject.SetActive(false);
        }

        public void RecordStep(
            RpgFootprintTrailPreset preset,
            Vector2 normalizedFootAnchor,
            Vector2 moveDirection,
            float intensity = 1f,
            float durationSeconds = DefaultMarkDurationSeconds)
        {
            if (_disposed)
            {
                return;
            }

            LastPreset = preset;
            int idx = _nextPoolIndex;
            _nextPoolIndex = (_nextPoolIndex + 1) % TrailMarkCount;

            float angle = moveDirection.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg
                : 0f;

            _marks[idx].Active = true;
            _marks[idx].Age = 0f;
            _marks[idx].Duration = Mathf.Clamp(durationSeconds, 0.20f, 2.00f);
            _marks[idx].Intensity = Mathf.Clamp(intensity, 0.2f, 1.5f);
            _marks[idx].AnchorNorm = new Vector2(
                Mathf.Clamp(normalizedFootAnchor.x, 0.05f, 0.95f),
                Mathf.Clamp(normalizedFootAnchor.y, 0.05f, 0.95f));
            _marks[idx].AngleDeg = angle;
            _marks[idx].Preset = preset;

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

            float dt = deltaTime > 0f ? Mathf.Min(deltaTime, 0.25f) : 0f;
            Vector2 size = ResolveViewportSize(viewportSize);
            bool narrowPortrait = size.x < size.y * 0.72f;
            float unitScale = narrowPortrait
                ? Mathf.Clamp(size.x / 320f, 0.75f, 1.15f)
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.80f);

            float marginX = Mathf.Clamp(size.x * 0.06f, 12f, 36f);
            float marginY = Mathf.Clamp(size.y * 0.06f, 12f, 36f);

            bool anyAlive = false;
            for (int i = 0; i < _marks.Length; i++)
            {
                if (!_marks[i].Active)
                {
                    continue;
                }

                _marks[i].Age += dt;
                if (_marks[i].Age >= _marks[i].Duration)
                {
                    _marks[i].Active = false;
                    _marks[i].PrintImage.color = new Color(1f, 1f, 1f, 0f);
                    _marks[i].SplashImage.color = new Color(1f, 1f, 1f, 0f);
                    continue;
                }

                anyAlive = true;
                float t = Mathf.Clamp01(_marks[i].Age / _marks[i].Duration);
                float alphaScale = Mathf.Clamp01(_marks[i].Intensity);

                GetPresetStyle(_marks[i].Preset, out Color printColor, out Color splashColor, out float splashExpand);

                float px = Mathf.Clamp(_marks[i].AnchorNorm.x * size.x, marginX, size.x - marginX);
                float py = Mathf.Clamp(_marks[i].AnchorNorm.y * size.y, marginY, size.y - marginY);
                var pos = new Vector2(Mathf.Round(px), Mathf.Round(py));

                float printW = Mathf.Max(4f, Mathf.Round(7f * unitScale));
                float printH = Mathf.Max(3f, Mathf.Round(5f * unitScale));
                _marks[i].PrintRect.sizeDelta = new Vector2(printW, printH);
                _marks[i].PrintRect.anchoredPosition = pos;
                _marks[i].PrintRect.localEulerAngles = new Vector3(0f, 0f, _marks[i].AngleDeg);

                Color resolvedPrint = printColor;
                resolvedPrint.a = Mathf.Clamp01(printColor.a * (1f - t) * alphaScale);
                _marks[i].PrintImage.color = resolvedPrint;

                float ringScale = Mathf.Lerp(1.0f, splashExpand, t);
                float splashW = Mathf.Max(6f, Mathf.Round(10f * unitScale * ringScale));
                float splashH = Mathf.Max(4f, Mathf.Round(6f * unitScale * ringScale));
                _marks[i].SplashRect.sizeDelta = new Vector2(splashW, splashH);
                _marks[i].SplashRect.anchoredPosition = pos;

                Color resolvedSplash = splashColor;
                resolvedSplash.a = Mathf.Clamp01(splashColor.a * Mathf.Pow(1f - t, 1.35f) * alphaScale);
                _marks[i].SplashImage.color = resolvedSplash;
            }

            if (!anyAlive)
            {
                IsActive = false;
                if (_rootObject != null && _rootObject.activeSelf)
                {
                    _rootObject.SetActive(false);
                }
            }
        }

        public void ClearTrail()
        {
            if (_disposed)
            {
                return;
            }

            for (int i = 0; i < _marks.Length; i++)
            {
                _marks[i].Active = false;
                _marks[i].Age = 0f;
                _marks[i].PrintImage.color = new Color(1f, 1f, 1f, 0f);
                _marks[i].SplashImage.color = new Color(1f, 1f, 1f, 0f);
            }

            IsActive = false;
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

            DestroyAsset(_printSprite);
            DestroyAsset(_splashSprite);
            DestroyAsset(_printTexture);
            DestroyAsset(_splashTexture);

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
            RpgFootprintTrailPreset preset,
            out Color printColor,
            out Color splashColor,
            out float splashExpand)
        {
            switch (preset)
            {
                case RpgFootprintTrailPreset.CoastalSandbar:
                    printColor = new Color(0.76f, 0.64f, 0.44f, 0.62f);
                    splashColor = new Color(0.96f, 0.88f, 0.70f, 0.68f);
                    splashExpand = 1.75f;
                    break;
                case RpgFootprintTrailPreset.MeadowDewPath:
                    printColor = new Color(0.32f, 0.54f, 0.36f, 0.58f);
                    splashColor = new Color(0.76f, 0.96f, 0.84f, 0.74f);
                    splashExpand = 1.90f;
                    break;
                default:
                    printColor = new Color(0.24f, 0.36f, 0.48f, 0.56f);
                    splashColor = new Color(0.80f, 0.94f, 1.00f, 0.86f);
                    splashExpand = 2.25f;
                    break;
            }
        }

        private static Texture2D CreateFootprintTexture()
        {
            const int width = 6;
            const int height = 4;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgFootprintMarkTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 0.90f);
            Color rim = new Color(1f, 1f, 1f, 0.45f);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool heel = x <= 1 && (y == 1 || y == 2);
                    bool sole = x >= 3 && x <= 4 && (y == 1 || y == 2);
                    bool edge = (x == 2 || x == 5) && (y == 1 || y == 2);
                    texture.SetPixel(x, y, (heel || sole) ? core : (edge ? rim : clear));
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateSplashRingTexture()
        {
            const int width = 10;
            const int height = 6;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgFootprintSplashRingTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / 4.2f;
                    float ny = (y - cy) / 2.3f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    if (d >= 0.68f && d <= 1.05f)
                    {
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, 0.92f));
                    }
                    else
                    {
                        texture.SetPixel(x, y, clear);
                    }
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
