using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgWindVanePreset
    {
        HarborEastBreeze = 0,
        RedSaltDryGust = 1,
        SoundwellCalmDraft = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art top-edge compass wind-vane bearing ribbon
    /// director for Linchao Harbor, Red Salt Flats, and Soundwell exploration.
    /// Inactive when idle so smoke captures remain unaffected.
    /// </summary>
    public sealed class RpgCompassWindVaneRibbonDirector : IDisposable
    {
        public const int DefaultSortingOrder = 146;

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly RectTransform _ribbonRect;
        private readonly Image _ribbonImage;
        private readonly RectTransform _ticksRect;
        private readonly Image _ticksImage;
        private readonly RectTransform _needleRect;
        private readonly Image _needleImage;
        private readonly Texture2D _ribbonTexture;
        private readonly Texture2D _ticksTexture;
        private readonly Texture2D _needleTexture;
        private readonly Sprite _ribbonSprite;
        private readonly Sprite _ticksSprite;
        private readonly Sprite _needleSprite;

        private bool _disposed;
        private float _elapsed;

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgWindVanePreset ActivePreset { get; private set; }
        public float TargetHeadingDegrees { get; private set; }
        public float DisplayedHeadingDegrees { get; private set; }

        public RpgCompassWindVaneRibbonDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgCompassWindVaneRibbonDirector", typeof(RectTransform));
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

            _ribbonTexture = CreateRibbonTexture();
            _ticksTexture = CreateTicksTexture();
            _needleTexture = CreateNeedleTexture();

            _ribbonSprite = Sprite.Create(_ribbonTexture, new Rect(0f, 0f, _ribbonTexture.width, _ribbonTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _ticksSprite = Sprite.Create(_ticksTexture, new Rect(0f, 0f, _ticksTexture.width, _ticksTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _needleSprite = Sprite.Create(_needleTexture, new Rect(0f, 0f, _needleTexture.width, _needleTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _ribbonImage = CreateTopAnchoredImage("WindVaneRibbonBackdrop", _ribbonSprite);
            _ribbonRect = _ribbonImage.rectTransform;

            _ticksImage = CreateTopAnchoredImage("WindVaneCompassTicks", _ticksSprite);
            _ticksRect = _ticksImage.rectTransform;

            _needleImage = CreateTopAnchoredImage("WindVaneBearingNeedle", _needleSprite);
            _needleRect = _needleImage.rectTransform;

            _rootObject.SetActive(false);
        }

        public void ShowRibbon(RpgWindVanePreset preset, float headingDegrees = 90f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            TargetHeadingDegrees = NormalizeHeading(headingDegrees);
            DisplayedHeadingDegrees = TargetHeadingDegrees;
            IsActive = true;
            _elapsed = 0f;

            if (!_rootObject.activeSelf)
            {
                _rootObject.SetActive(true);
            }

            Step(0f, null);
        }

        public void SetHeading(float headingDegrees)
        {
            if (_disposed)
            {
                return;
            }

            TargetHeadingDegrees = NormalizeHeading(headingDegrees);
        }

        public void Step(float deltaTime, Vector2? viewportSize = null)
        {
            if (_disposed || !IsActive)
            {
                return;
            }

            if (deltaTime > 0f)
            {
                float dt = Mathf.Min(deltaTime, 0.25f);
                _elapsed += dt;
                float deltaAngle = Mathf.DeltaAngle(DisplayedHeadingDegrees, TargetHeadingDegrees);
                float lerpStep = 1f - Mathf.Exp(-7.5f * dt);
                DisplayedHeadingDegrees = NormalizeHeading(DisplayedHeadingDegrees + deltaAngle * lerpStep);
            }

            Vector2 size = ResolveViewportSize(viewportSize);
            bool narrowPortrait = size.x < size.y * 0.72f;
            float unitScale = narrowPortrait
                ? Mathf.Clamp(size.x / 320f, 0.75f, 1.15f)
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.75f);

            GetPresetStyle(ActivePreset, out Color ribbonColor, out Color ticksColor, out Color needleColor, out float gustAmpDeg, out float gustFreq);

            float maxRibbonWidth = Mathf.Max(96f, size.x - 32f);
            float ribbonWidth = Mathf.Min(maxRibbonWidth, Mathf.Round(168f * unitScale));
            float ribbonHeight = Mathf.Round(14f * unitScale);
            float topOffset = -Mathf.Round(Mathf.Clamp(size.y * 0.025f, 10f, 22f));

            _ribbonRect.sizeDelta = new Vector2(ribbonWidth, ribbonHeight);
            _ribbonRect.anchoredPosition = new Vector2(0f, topOffset);
            _ribbonImage.color = ribbonColor;

            float ticksWidth = Mathf.Max(64f, ribbonWidth - 16f);
            float ticksHeight = Mathf.Max(4f, Mathf.Round(5f * unitScale));
            _ticksRect.sizeDelta = new Vector2(ticksWidth, ticksHeight);
            _ticksRect.anchoredPosition = new Vector2(0f, topOffset - Mathf.Round(ribbonHeight * 0.14f));
            _ticksImage.color = ticksColor;

            float gustOffset = Mathf.Sin(_elapsed * gustFreq) * gustAmpDeg;
            float effectiveHeading = NormalizeHeading(DisplayedHeadingDegrees + gustOffset);
            float normalizedOffset = (effectiveHeading / 360f) * 2f - 1f;
            float halfTravel = Mathf.Max(20f, ticksWidth * 0.44f);
            float needleX = Mathf.Round(Mathf.Clamp(normalizedOffset * halfTravel, -halfTravel, halfTravel));
            float needleSize = Mathf.Max(8f, Mathf.Round(10f * unitScale));

            _needleRect.sizeDelta = new Vector2(needleSize, needleSize);
            _needleRect.anchoredPosition = new Vector2(needleX, topOffset + Mathf.Round(ribbonHeight * 0.05f));
            _needleImage.color = needleColor;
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

            DestroyAsset(_ribbonSprite);
            DestroyAsset(_ticksSprite);
            DestroyAsset(_needleSprite);
            DestroyAsset(_ribbonTexture);
            DestroyAsset(_ticksTexture);
            DestroyAsset(_needleTexture);

            if (_rootObject != null)
            {
                DestroyAsset(_rootObject);
            }
        }

        private Image CreateTopAnchoredImage(string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rootObject.transform, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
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

        private static float NormalizeHeading(float degrees)
        {
            float wrapped = degrees % 360f;
            return wrapped < 0f ? wrapped + 360f : wrapped;
        }

        private static void GetPresetStyle(
            RpgWindVanePreset preset,
            out Color ribbon,
            out Color ticks,
            out Color needle,
            out float gustAmpDeg,
            out float gustFreq)
        {
            switch (preset)
            {
                case RpgWindVanePreset.RedSaltDryGust:
                    ribbon = new Color(0.24f, 0.14f, 0.12f, 0.78f);
                    ticks = new Color(0.92f, 0.76f, 0.62f, 0.85f);
                    needle = new Color(1.00f, 0.82f, 0.44f, 0.96f);
                    gustAmpDeg = 8.5f;
                    gustFreq = 3.2f;
                    break;
                case RpgWindVanePreset.SoundwellCalmDraft:
                    ribbon = new Color(0.16f, 0.15f, 0.14f, 0.76f);
                    ticks = new Color(0.84f, 0.74f, 0.54f, 0.80f);
                    needle = new Color(0.98f, 0.86f, 0.56f, 0.94f);
                    gustAmpDeg = 2.5f;
                    gustFreq = 1.4f;
                    break;
                default:
                    ribbon = new Color(0.10f, 0.17f, 0.24f, 0.78f);
                    ticks = new Color(0.74f, 0.90f, 0.94f, 0.84f);
                    needle = new Color(0.98f, 0.92f, 0.64f, 0.96f);
                    gustAmpDeg = 5.0f;
                    gustFreq = 2.1f;
                    break;
            }
        }

        private static Texture2D CreateRibbonTexture()
        {
            const int width = 16;
            const int height = 8;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWindVaneRibbonTex",
            };

            Color border = new Color(1f, 1f, 1f, 0.95f);
            Color fill = new Color(0.72f, 0.72f, 0.72f, 0.85f);
            Color clear = new Color(0f, 0f, 0f, 0f);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool corner = (x == 0 || x == width - 1) && (y == 0 || y == height - 1);
                    bool edge = y == 0 || y == height - 1 || x == 0 || x == width - 1;
                    texture.SetPixel(x, y, corner ? clear : (edge ? border : fill));
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateTicksTexture()
        {
            const int width = 16;
            const int height = 4;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWindVaneTicksTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color tick = new Color(1f, 1f, 1f, 0.92f);
            Color minor = new Color(1f, 1f, 1f, 0.55f);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool majorTick = x == 0 || x == 7 || x == 8 || x == 15;
                    bool minorTick = (x == 3 || x == 12) && y <= 1;
                    texture.SetPixel(x, y, majorTick ? tick : (minorTick ? minor : clear));
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateNeedleTexture()
        {
            const int size = 8;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWindVaneNeedleTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1f);
            Color rim = new Color(1f, 1f, 1f, 0.65f);

            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    texture.SetPixel(x, y, manhattan <= 2.1f ? core : (manhattan <= 3.1f ? rim : clear));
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
