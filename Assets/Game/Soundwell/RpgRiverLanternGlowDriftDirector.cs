using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgRiverLanternPreset
    {
        M16VigilAmber = 0,
        LinchaoHarborFerry = 1,
        MemorialSquareDusk = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art floating river lantern and water-reflection
    /// drift director for M16 river lantern vigils, Linchao Harbor night ferries, and
    /// dusk waterfront scenes. Inactive when idle so smoke captures remain unaffected.
    /// </summary>
    public sealed class RpgRiverLanternGlowDriftDirector : IDisposable
    {
        public const int DefaultSortingOrder = 143;
        public const int LanternCount = 6;

        private struct LanternRuntime
        {
            public RectTransform HaloRect;
            public Image HaloImage;
            public RectTransform BodyRect;
            public Image BodyImage;
            public RectTransform ReflectionRect;
            public Image ReflectionImage;
            public float BaseNormalizedX;
            public float BaseNormalizedY;
            public float DriftSpeed;
            public float BobAmplitudePx;
            public float BobFrequency;
            public float GlowPhase;
            public float DepthScale;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly LanternRuntime[] _lanterns;
        private readonly Texture2D _bodyTexture;
        private readonly Texture2D _haloTexture;
        private readonly Texture2D _reflectionTexture;
        private readonly Sprite _bodySprite;
        private readonly Sprite _haloSprite;
        private readonly Sprite _reflectionSprite;

        private bool _disposed;
        private float _elapsed;

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgRiverLanternPreset ActivePreset { get; private set; }
        public float ActiveIntensity { get; private set; }

        public RpgRiverLanternGlowDriftDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgRiverLanternGlowDriftDirector", typeof(RectTransform));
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

            _bodyTexture = CreateLanternBodyTexture();
            _haloTexture = CreateLanternHaloTexture();
            _reflectionTexture = CreateWaterReflectionTexture();

            _bodySprite = Sprite.Create(_bodyTexture, new Rect(0f, 0f, _bodyTexture.width, _bodyTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _haloSprite = Sprite.Create(_haloTexture, new Rect(0f, 0f, _haloTexture.width, _haloTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _reflectionSprite = Sprite.Create(_reflectionTexture, new Rect(0f, 0f, _reflectionTexture.width, _reflectionTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _lanterns = new LanternRuntime[LanternCount];
            float[] normX = { 0.14f, 0.30f, 0.46f, 0.61f, 0.76f, 0.89f };
            float[] normY = { 0.16f, 0.24f, 0.14f, 0.27f, 0.18f, 0.22f };
            float[] drift = { 0.011f, 0.0085f, 0.013f, 0.0075f, 0.0105f, 0.009f };
            float[] bobAmp = { 2.5f, 2.0f, 3.0f, 1.8f, 2.4f, 2.1f };
            float[] bobFreq = { 1.35f, 1.10f, 1.50f, 0.95f, 1.25f, 1.15f };
            float[] scale = { 1.00f, 0.85f, 1.10f, 0.80f, 0.95f, 0.88f };

            for (int i = 0; i < LanternCount; i++)
            {
                Image haloImage = CreateLayerImage($"RiverLanternHalo_{i}", _haloSprite);
                Image reflectionImage = CreateLayerImage($"RiverLanternReflection_{i}", _reflectionSprite);
                Image bodyImage = CreateLayerImage($"RiverLanternBody_{i}", _bodySprite);

                _lanterns[i] = new LanternRuntime
                {
                    HaloRect = haloImage.rectTransform,
                    HaloImage = haloImage,
                    BodyRect = bodyImage.rectTransform,
                    BodyImage = bodyImage,
                    ReflectionRect = reflectionImage.rectTransform,
                    ReflectionImage = reflectionImage,
                    BaseNormalizedX = normX[i],
                    BaseNormalizedY = normY[i],
                    DriftSpeed = drift[i],
                    BobAmplitudePx = bobAmp[i],
                    BobFrequency = bobFreq[i],
                    GlowPhase = i * 1.17f,
                    DepthScale = scale[i],
                };
            }

            _rootObject.SetActive(false);
        }

        public void StartDrift(RpgRiverLanternPreset preset, float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            ActiveIntensity = Mathf.Clamp(intensity, 0.15f, 1.5f);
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
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.85f);

            GetPresetPalette(ActivePreset, out Color bodyColor, out Color haloColor, out Color reflectionColor);

            float marginX = Mathf.Clamp(size.x * 0.06f, 12f, 36f);
            float usableWidth = Mathf.Max(32f, size.x - marginX * 2f);
            float minY = Mathf.Clamp(size.y * 0.07f, 14f, 44f);
            float maxY = Mathf.Clamp(size.y * (narrowPortrait ? 0.30f : 0.36f), minY + 24f, size.y - 24f);

            for (int i = 0; i < _lanterns.Length; i++)
            {
                LanternRuntime lantern = _lanterns[i];
                float wrappedNormX = Mathf.Repeat(lantern.BaseNormalizedX + _elapsed * lantern.DriftSpeed, 1f);
                float posX = marginX + wrappedNormX * usableWidth;

                float bobOffset = Mathf.Sin(_elapsed * lantern.BobFrequency + lantern.GlowPhase) * lantern.BobAmplitudePx * unitScale;
                float rawY = lantern.BaseNormalizedY * size.y + bobOffset;
                float posY = Mathf.Clamp(rawY, minY, maxY);

                float pulse = 0.82f + 0.18f * Mathf.Sin(_elapsed * (1.8f + i * 0.17f) + lantern.GlowPhase);
                float depthScale = lantern.DepthScale * unitScale;

                float bodyWidth = Mathf.Round(10f * depthScale * 1.4f);
                float bodyHeight = Mathf.Round(12f * depthScale * 1.4f);
                float haloSize = Mathf.Round(24f * depthScale * (1.25f + 0.12f * pulse));
                float reflWidth = Mathf.Round(16f * depthScale * (1.25f + 0.15f * Mathf.Sin(_elapsed * 2.6f + lantern.GlowPhase)));
                float reflHeight = Mathf.Round(7f * depthScale * 1.3f);

                float clampedX = Mathf.Clamp(posX, marginX, size.x - marginX);
                float bodyY = Mathf.Clamp(posY, minY, maxY);
                float reflY = Mathf.Max(6f, bodyY - bodyHeight * 0.68f);

                lantern.BodyRect.sizeDelta = new Vector2(bodyWidth, bodyHeight);
                lantern.BodyRect.anchoredPosition = new Vector2(Mathf.Round(clampedX), Mathf.Round(bodyY));

                lantern.HaloRect.sizeDelta = new Vector2(haloSize, haloSize);
                lantern.HaloRect.anchoredPosition = new Vector2(Mathf.Round(clampedX), Mathf.Round(bodyY + bodyHeight * 0.08f));

                lantern.ReflectionRect.sizeDelta = new Vector2(reflWidth, reflHeight);
                lantern.ReflectionRect.anchoredPosition = new Vector2(Mathf.Round(clampedX), Mathf.Round(reflY));

                float alphaScale = Mathf.Clamp01(ActiveIntensity);
                Color resolvedBody = bodyColor;
                resolvedBody.a = Mathf.Clamp01(bodyColor.a * (0.88f + 0.12f * pulse) * alphaScale);
                lantern.BodyImage.color = resolvedBody;

                Color resolvedHalo = haloColor;
                resolvedHalo.a = Mathf.Clamp01(haloColor.a * pulse * alphaScale);
                lantern.HaloImage.color = resolvedHalo;

                float shimmer = 0.72f + 0.28f * Mathf.Sin(_elapsed * 3.1f + lantern.GlowPhase * 1.7f);
                Color resolvedReflection = reflectionColor;
                resolvedReflection.a = Mathf.Clamp01(reflectionColor.a * shimmer * alphaScale);
                lantern.ReflectionImage.color = resolvedReflection;
            }
        }

        public void Stop()
        {
            if (_disposed)
            {
                return;
            }

            IsActive = false;
            ActiveIntensity = 0f;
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
            ActiveIntensity = 0f;

            DestroyAsset(_bodySprite);
            DestroyAsset(_haloSprite);
            DestroyAsset(_reflectionSprite);
            DestroyAsset(_bodyTexture);
            DestroyAsset(_haloTexture);
            DestroyAsset(_reflectionTexture);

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

        private static void GetPresetPalette(RpgRiverLanternPreset preset, out Color body, out Color halo, out Color reflection)
        {
            switch (preset)
            {
                case RpgRiverLanternPreset.LinchaoHarborFerry:
                    body = new Color(1.00f, 0.87f, 0.68f, 0.94f);
                    halo = new Color(0.98f, 0.72f, 0.45f, 0.42f);
                    reflection = new Color(0.76f, 0.88f, 0.78f, 0.36f);
                    break;
                case RpgRiverLanternPreset.MemorialSquareDusk:
                    body = new Color(1.00f, 0.94f, 0.76f, 0.92f);
                    halo = new Color(0.96f, 0.78f, 0.42f, 0.38f);
                    reflection = new Color(0.94f, 0.76f, 0.44f, 0.32f);
                    break;
                default:
                    body = new Color(1.00f, 0.84f, 0.48f, 0.96f);
                    halo = new Color(1.00f, 0.66f, 0.26f, 0.46f);
                    reflection = new Color(1.00f, 0.72f, 0.34f, 0.40f);
                    break;
            }
        }

        private static Texture2D CreateLanternBodyTexture()
        {
            const int width = 10;
            const int height = 12;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgRiverLanternBodyTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color woodBase = new Color(0.45f, 0.27f, 0.16f, 0.95f);
            Color rim = new Color(0.96f, 0.76f, 0.44f, 0.92f);
            Color paper = new Color(1.00f, 0.90f, 0.64f, 0.98f);
            Color core = new Color(1.00f, 0.98f, 0.86f, 1.00f);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color pixel = clear;
                    if (y == 0 && x >= 1 && x <= 8)
                    {
                        pixel = woodBase;
                    }
                    else if (y == 1 && x >= 1 && x <= 8)
                    {
                        pixel = (x == 1 || x == 8) ? woodBase : rim;
                    }
                    else if (y >= 2 && y <= 9 && x >= 2 && x <= 7)
                    {
                        bool edge = x == 2 || x == 7 || y == 9;
                        bool innerCore = y >= 4 && y <= 7 && x >= 4 && x <= 5;
                        pixel = innerCore ? core : (edge ? rim : paper);
                    }
                    else if (y == 10 && x >= 3 && x <= 6)
                    {
                        pixel = rim;
                    }

                    texture.SetPixel(x, y, pixel);
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateLanternHaloTexture()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgRiverLanternHaloTex",
            };

            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = 0f;
                    if (dist <= 3.0f)
                    {
                        alpha = 0.75f;
                    }
                    else if (dist <= 5.2f)
                    {
                        alpha = 0.42f;
                    }
                    else if (dist <= 7.2f)
                    {
                        alpha = 0.16f;
                    }

                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateWaterReflectionTexture()
        {
            const int width = 12;
            const int height = 6;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgRiverLanternReflectionTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color pixel = clear;
                    if (y == 4 && x >= 1 && x <= 10)
                    {
                        pixel = new Color(1f, 1f, 1f, (x >= 3 && x <= 8) ? 0.85f : 0.45f);
                    }
                    else if (y == 2 && x >= 2 && x <= 9)
                    {
                        pixel = new Color(1f, 1f, 1f, (x >= 4 && x <= 7) ? 0.60f : 0.30f);
                    }
                    else if (y == 0 && x >= 4 && x <= 7)
                    {
                        pixel = new Color(1f, 1f, 1f, 0.35f);
                    }

                    texture.SetPixel(x, y, pixel);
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
