using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgEnemyTelegraphPreset
    {
        StrikeLockOn = 0,
        BossSweepWarning = 1,
        GuardBreakHazard = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art enemy attack telegraph danger arrow and
    /// 4-corner lock-on bracket director for battle readability and timing cues.
    /// Inactive when idle so smoke captures remain untouched.
    /// </summary>
    public sealed class RpgEnemyTelegraphDangerArrowDirector : IDisposable
    {
        public const int DefaultSortingOrder = 157;
        public const int CornerBracketCount = 4;

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly RectTransform _arrowRect;
        private readonly Image _arrowImage;
        private readonly RectTransform[] _bracketRects;
        private readonly Image[] _bracketImages;
        private readonly Texture2D _arrowTexture;
        private readonly Texture2D _bracketTexture;
        private readonly Sprite _arrowSprite;
        private readonly Sprite _bracketSprite;

        private bool _disposed;
        private float _elapsed;
        private float _intensity = 1f;
        private Vector2 _targetAnchor = new Vector2(0.5f, 0.45f);

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgEnemyTelegraphPreset ActivePreset { get; private set; }

        public RpgEnemyTelegraphDangerArrowDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgEnemyTelegraphDangerArrowDirector", typeof(RectTransform));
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

            _arrowTexture = CreateDangerArrowTexture();
            _bracketTexture = CreateCornerBracketTexture();
            _arrowSprite = Sprite.Create(_arrowTexture, new Rect(0f, 0f, _arrowTexture.width, _arrowTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _bracketSprite = Sprite.Create(_bracketTexture, new Rect(0f, 0f, _bracketTexture.width, _bracketTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _arrowImage = CreateLayerImage("TelegraphDangerArrow", _arrowSprite);
            _arrowRect = _arrowImage.rectTransform;

            _bracketRects = new RectTransform[CornerBracketCount];
            _bracketImages = new Image[CornerBracketCount];
            float[] cornerRotations = { 0f, -90f, 180f, 90f };

            for (int i = 0; i < CornerBracketCount; i++)
            {
                Image img = CreateLayerImage($"TelegraphLockBracket_{i}", _bracketSprite);
                img.rectTransform.localEulerAngles = new Vector3(0f, 0f, cornerRotations[i]);
                _bracketImages[i] = img;
                _bracketRects[i] = img.rectTransform;
            }

            _rootObject.SetActive(false);
        }

        public void ShowTelegraph(RpgEnemyTelegraphPreset preset, Vector2 normalizedTargetAnchor, float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _targetAnchor = new Vector2(
                Mathf.Clamp(normalizedTargetAnchor.x, 0.12f, 0.88f),
                Mathf.Clamp(normalizedTargetAnchor.y, 0.14f, 0.82f));
            _intensity = Mathf.Clamp(intensity, 0.2f, 1.5f);
            IsActive = true;
            _elapsed = 0f;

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

            Vector2 size = ResolveViewportSize(viewportSize);
            bool narrowPortrait = size.x < size.y * 0.72f;
            float unitScale = narrowPortrait
                ? Mathf.Clamp(size.x / 320f, 0.75f, 1.15f)
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.80f);

            GetPresetStyle(ActivePreset, out Color arrowColor, out Color bracketColor, out float pulseFreq, out float radiusScale);

            float marginX = Mathf.Clamp(size.x * 0.10f, 20f, 52f);
            float marginY = Mathf.Clamp(size.y * 0.10f, 24f, 56f);
            float targetX = Mathf.Clamp(_targetAnchor.x * size.x, marginX, size.x - marginX);
            float targetY = Mathf.Clamp(_targetAnchor.y * size.y, marginY, size.y - marginY);

            float wave = Mathf.Sin(_elapsed * pulseFreq);
            float pulse01 = 0.5f + 0.5f * wave;
            float alphaScale = Mathf.Clamp01(_intensity);

            float baseRadius = Mathf.Min(size.x * 0.18f, 22f * unitScale * radiusScale);
            float activeRadius = baseRadius * (1.06f - 0.18f * pulse01);

            float arrowW = Mathf.Round(14f * unitScale);
            float arrowH = Mathf.Round(16f * unitScale);
            float arrowBob = wave * 5f * unitScale;
            float arrowX = Mathf.Clamp(targetX, 12f, size.x - 12f);
            float arrowY = Mathf.Clamp(targetY + activeRadius + 14f * unitScale + arrowBob, 12f, size.y - 12f);

            _arrowRect.sizeDelta = new Vector2(arrowW, arrowH);
            _arrowRect.anchoredPosition = new Vector2(Mathf.Round(arrowX), Mathf.Round(arrowY));

            Color resolvedArrow = arrowColor;
            resolvedArrow.a = Mathf.Clamp01(arrowColor.a * (0.72f + 0.28f * pulse01) * alphaScale);
            _arrowImage.color = resolvedArrow;

            float bracketPx = Mathf.Max(6f, Mathf.Round(9f * unitScale));
            Vector2[] cornerDirs =
            {
                new Vector2(-1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, -1f),
                new Vector2(-1f, -1f),
            };

            Color resolvedBracket = bracketColor;
            resolvedBracket.a = Mathf.Clamp01(bracketColor.a * (0.65f + 0.35f * pulse01) * alphaScale);

            for (int i = 0; i < CornerBracketCount; i++)
            {
                float bx = Mathf.Clamp(targetX + cornerDirs[i].x * activeRadius, 8f, size.x - 8f);
                float by = Mathf.Clamp(targetY + cornerDirs[i].y * activeRadius, 8f, size.y - 8f);
                _bracketRects[i].sizeDelta = new Vector2(bracketPx, bracketPx);
                _bracketRects[i].anchoredPosition = new Vector2(Mathf.Round(bx), Mathf.Round(by));
                _bracketImages[i].color = resolvedBracket;
            }
        }

        public void Hide()
        {
            if (_disposed)
            {
                return;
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

            DestroyAsset(_arrowSprite);
            DestroyAsset(_bracketSprite);
            DestroyAsset(_arrowTexture);
            DestroyAsset(_bracketTexture);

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
            RpgEnemyTelegraphPreset preset,
            out Color arrow,
            out Color bracket,
            out float pulseFreq,
            out float radiusScale)
        {
            switch (preset)
            {
                case RpgEnemyTelegraphPreset.BossSweepWarning:
                    arrow = new Color(1.00f, 0.78f, 0.24f, 0.98f);
                    bracket = new Color(0.98f, 0.30f, 0.22f, 0.94f);
                    pulseFreq = 10.5f;
                    radiusScale = 1.30f;
                    break;
                case RpgEnemyTelegraphPreset.GuardBreakHazard:
                    arrow = new Color(1.00f, 0.34f, 0.76f, 0.98f);
                    bracket = new Color(0.96f, 0.20f, 0.48f, 0.95f);
                    pulseFreq = 12.0f;
                    radiusScale = 0.92f;
                    break;
                default:
                    arrow = new Color(1.00f, 0.36f, 0.24f, 0.96f);
                    bracket = new Color(1.00f, 0.70f, 0.32f, 0.92f);
                    pulseFreq = 8.5f;
                    radiusScale = 1.00f;
                    break;
            }
        }

        private static Texture2D CreateDangerArrowTexture()
        {
            const int width = 9;
            const int height = 10;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgEnemyTelegraphArrowTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color fill = new Color(1f, 1f, 1f, 1.0f);
            Color rim = new Color(1f, 1f, 1f, 0.60f);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int dx = Mathf.Abs(x - 4);
                    // Downward-pointing pixel chevron arrow (tip at y=0, shaft at y=5..9)
                    bool isHead = y <= 4 && dx <= y;
                    bool isShaft = y >= 5 && y <= 8 && dx <= 1;
                    bool isCap = y == 9 && dx <= 1;

                    if (isHead || isShaft)
                    {
                        bool isEdge = (y <= 4 && dx == y) || (y >= 5 && dx == 1);
                        texture.SetPixel(x, y, isEdge ? rim : fill);
                    }
                    else if (isCap)
                    {
                        texture.SetPixel(x, y, rim);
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

        private static Texture2D CreateCornerBracketTexture()
        {
            const int size = 6;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgEnemyTelegraphBracketTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1.0f);
            Color edge = new Color(1f, 1f, 1f, 0.65f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Top-left L-bracket in pixel coordinates (y=size-1 is top)
                    bool topBar = y == size - 1 || y == size - 2;
                    bool leftBar = x == 0 || x == 1;
                    if (topBar || leftBar)
                    {
                        bool isInnerEdge = (y == size - 2 && x >= 2) || (x == 1 && y < size - 2);
                        texture.SetPixel(x, y, isInnerEdge ? edge : core);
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
