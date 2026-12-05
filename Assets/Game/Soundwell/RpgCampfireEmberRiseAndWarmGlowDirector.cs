using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgCampfireEmberPreset
    {
        HearthAmberEmbers = 0,
        BrazierCoalSparks = 1,
        DriftwoodWatchFire = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art campfire hearth glow pool and rising
    /// thermal ember sparks director for camp rest scenes, Soundwell braziers,
    /// and coastal watch fires. Inactive when idle so smoke captures remain untouched.
    /// </summary>
    public sealed class RpgCampfireEmberRiseAndWarmGlowDirector : IDisposable
    {
        public const int DefaultSortingOrder = 155;
        public const int EmberCount = 8;

        private struct EmberRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float OffsetNormX;
            public float CycleOffset;
            public float RiseSpeed;
            public float SwayAmpPx;
            public float SwayFreq;
            public float SizeScale;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly RectTransform _glowRect;
        private readonly Image _glowImage;
        private readonly EmberRuntime[] _embers;
        private readonly Texture2D _glowTexture;
        private readonly Texture2D _emberTexture;
        private readonly Sprite _glowSprite;
        private readonly Sprite _emberSprite;

        private bool _disposed;
        private float _elapsed;
        private float _intensity = 1f;
        private Vector2 _hearthAnchor = new Vector2(0.5f, 0.30f);

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgCampfireEmberPreset ActivePreset { get; private set; }

        public RpgCampfireEmberRiseAndWarmGlowDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgCampfireEmberRiseAndWarmGlowDirector", typeof(RectTransform));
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

            _glowTexture = CreateWarmPoolTexture();
            _emberTexture = CreateEmberPipTexture();
            _glowSprite = Sprite.Create(_glowTexture, new Rect(0f, 0f, _glowTexture.width, _glowTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _emberSprite = Sprite.Create(_emberTexture, new Rect(0f, 0f, _emberTexture.width, _emberTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _glowImage = CreateLayerImage("CampfireWarmGlowPool", _glowSprite);
            _glowRect = _glowImage.rectTransform;

            _embers = new EmberRuntime[EmberCount];
            float[] offsetX = { -0.055f, -0.036f, -0.018f, -0.004f, 0.012f, 0.026f, 0.041f, 0.058f };
            float[] cycle = { 0.05f, 0.18f, 0.31f, 0.44f, 0.57f, 0.70f, 0.82f, 0.94f };
            float[] speed = { 0.42f, 0.50f, 0.38f, 0.54f, 0.46f, 0.40f, 0.52f, 0.44f };
            float[] swayAmp = { 6f, 8f, 5f, 9f, 7f, 6f, 8f, 5f };
            float[] swayFreq = { 3.1f, 2.7f, 3.6f, 2.4f, 3.3f, 2.9f, 3.4f, 2.6f };
            float[] scales = { 1.00f, 0.85f, 1.15f, 0.80f, 1.05f, 0.90f, 0.95f, 0.82f };

            for (int i = 0; i < EmberCount; i++)
            {
                Image emberImg = CreateLayerImage($"CampfireEmber_{i}", _emberSprite);
                _embers[i] = new EmberRuntime
                {
                    Rect = emberImg.rectTransform,
                    Image = emberImg,
                    OffsetNormX = offsetX[i],
                    CycleOffset = cycle[i],
                    RiseSpeed = speed[i],
                    SwayAmpPx = swayAmp[i],
                    SwayFreq = swayFreq[i],
                    SizeScale = scales[i],
                };
            }

            _rootObject.SetActive(false);
        }

        public void StartEmbers(RpgCampfireEmberPreset preset, Vector2 normalizedHearthAnchor, float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _hearthAnchor = new Vector2(
                Mathf.Clamp(normalizedHearthAnchor.x, 0.12f, 0.88f),
                Mathf.Clamp(normalizedHearthAnchor.y, 0.10f, 0.65f));
            _intensity = Mathf.Clamp(intensity, 0.15f, 1.5f);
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

            GetPresetStyle(ActivePreset, out Color glowColor, out Color emberColor, out float driftBiasX);

            float marginX = Mathf.Clamp(size.x * 0.08f, 16f, 44f);
            float marginY = Mathf.Clamp(size.y * 0.08f, 18f, 48f);
            float hearthX = Mathf.Clamp(_hearthAnchor.x * size.x, marginX, size.x - marginX);
            float hearthY = Mathf.Clamp(_hearthAnchor.y * size.y, marginY, size.y - marginY);

            float flicker = 0.86f + 0.14f * Mathf.Sin(_elapsed * 6.8f) * Mathf.Cos(_elapsed * 3.1f);
            float glowSize = Mathf.Round(Mathf.Min(size.x * 0.45f, 88f * unitScale * (0.94f + 0.08f * flicker)));
            _glowRect.sizeDelta = new Vector2(glowSize, glowSize);
            _glowRect.anchoredPosition = new Vector2(Mathf.Round(hearthX), Mathf.Round(hearthY));

            float alphaScale = Mathf.Clamp01(_intensity);
            Color resolvedGlow = glowColor;
            resolvedGlow.a = Mathf.Clamp01(glowColor.a * flicker * alphaScale);
            _glowImage.color = resolvedGlow;

            float maxRisePx = Mathf.Clamp(size.y * 0.28f, 70f, 180f);
            for (int i = 0; i < _embers.Length; i++)
            {
                EmberRuntime ember = _embers[i];
                float life = Mathf.Repeat(ember.CycleOffset + _elapsed * ember.RiseSpeed, 1f);
                float sway = Mathf.Sin(_elapsed * ember.SwayFreq + i * 1.1f) * ember.SwayAmpPx * unitScale;
                float ex = hearthX + ember.OffsetNormX * size.x + sway + life * driftBiasX * unitScale;
                float ey = hearthY + life * maxRisePx;

                float clampedX = Mathf.Clamp(ex, 8f, size.x - 8f);
                float clampedY = Mathf.Clamp(ey, 8f, size.y - 8f);
                float emberPx = Mathf.Max(3f, Mathf.Round(5f * unitScale * ember.SizeScale * Mathf.Lerp(1.1f, 0.55f, life)));

                ember.Rect.sizeDelta = new Vector2(emberPx, emberPx);
                ember.Rect.anchoredPosition = new Vector2(Mathf.Round(clampedX), Mathf.Round(clampedY));

                float fade = life < 0.15f ? (life / 0.15f) : Mathf.Clamp01(1f - (life - 0.15f) / 0.85f);
                Color resolvedEmber = emberColor;
                resolvedEmber.a = Mathf.Clamp01(emberColor.a * fade * alphaScale);
                ember.Image.color = resolvedEmber;
            }
        }

        public void Stop()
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

            DestroyAsset(_glowSprite);
            DestroyAsset(_emberSprite);
            DestroyAsset(_glowTexture);
            DestroyAsset(_emberTexture);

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
            RpgCampfireEmberPreset preset,
            out Color glow,
            out Color ember,
            out float driftBiasX)
        {
            switch (preset)
            {
                case RpgCampfireEmberPreset.BrazierCoalSparks:
                    glow = new Color(0.98f, 0.44f, 0.22f, 0.36f);
                    ember = new Color(1.00f, 0.74f, 0.36f, 0.96f);
                    driftBiasX = 6f;
                    break;
                case RpgCampfireEmberPreset.DriftwoodWatchFire:
                    glow = new Color(0.96f, 0.72f, 0.44f, 0.32f);
                    ember = new Color(0.94f, 0.96f, 0.72f, 0.92f);
                    driftBiasX = 16f;
                    break;
                default:
                    glow = new Color(1.00f, 0.64f, 0.26f, 0.38f);
                    ember = new Color(1.00f, 0.88f, 0.48f, 0.96f);
                    driftBiasX = 4f;
                    break;
            }
        }

        private static Texture2D CreateWarmPoolTexture()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCampfireGlowPoolTex",
            };

            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = dist <= 3.0f ? 0.75f : (dist <= 5.4f ? 0.40f : (dist <= 7.2f ? 0.14f : 0f));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateEmberPipTexture()
        {
            const int size = 4;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCampfireEmberPipTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1.0f);
            Color rim = new Color(1f, 1f, 1f, 0.55f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool center = (x == 1 || x == 2) && (y == 1 || y == 2);
                    bool corner = (x == 0 || x == 3) && (y == 0 || y == 3);
                    texture.SetPixel(x, y, center ? core : (corner ? clear : rim));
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
