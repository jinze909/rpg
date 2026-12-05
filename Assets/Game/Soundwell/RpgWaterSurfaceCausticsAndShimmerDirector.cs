using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgWaterCausticsPreset
    {
        HarborSunlit = 0,
        MoonlitTide = 1,
        ShallowLagoon = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art water surface caustics and sunlit/moonlit
    /// shimmer director for harbor docks, coastal tide pools, and riverfront scenes.
    /// Inactive when idle so smoke captures remain untouched.
    /// </summary>
    public sealed class RpgWaterSurfaceCausticsAndShimmerDirector : IDisposable
    {
        public const int DefaultSortingOrder = 156;
        public const int CausticBandCount = 5;
        public const int SparkleCount = 6;

        private struct CausticBandRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float OffsetNormX;
            public float OffsetNormY;
            public float WidthScale;
            public float DriftSpeedPx;
            public float WaveFreq;
            public float Phase;
        }

        private struct SparkleRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float OffsetNormX;
            public float OffsetNormY;
            public float TwinkleFreq;
            public float Phase;
            public float SizeScale;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly CausticBandRuntime[] _bands;
        private readonly SparkleRuntime[] _sparkles;
        private readonly Texture2D _causticTexture;
        private readonly Texture2D _sparkleTexture;
        private readonly Sprite _causticSprite;
        private readonly Sprite _sparkleSprite;

        private bool _disposed;
        private float _elapsed;
        private float _intensity = 1f;
        private Vector2 _waterAnchor = new Vector2(0.5f, 0.22f);

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgWaterCausticsPreset ActivePreset { get; private set; }

        public RpgWaterSurfaceCausticsAndShimmerDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgWaterSurfaceCausticsAndShimmerDirector", typeof(RectTransform));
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

            _causticTexture = CreateCausticLatticeTexture();
            _sparkleTexture = CreateRefractionSparkleTexture();
            _causticSprite = Sprite.Create(_causticTexture, new Rect(0f, 0f, _causticTexture.width, _causticTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _sparkleSprite = Sprite.Create(_sparkleTexture, new Rect(0f, 0f, _sparkleTexture.width, _sparkleTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _bands = new CausticBandRuntime[CausticBandCount];
            float[] bandOffsetX = { -0.24f, -0.10f, 0.04f, 0.16f, -0.02f };
            float[] bandOffsetY = { -0.06f, -0.02f, 0.02f, 0.05f, 0.08f };
            float[] bandWidths = { 1.10f, 0.92f, 1.22f, 0.86f, 1.00f };
            float[] bandSpeeds = { 18f, -14f, 22f, -16f, 12f };
            float[] bandFreqs = { 1.8f, 2.2f, 1.5f, 2.5f, 1.9f };
            float[] bandPhases = { 0.0f, 1.3f, 2.6f, 3.9f, 5.1f };

            for (int i = 0; i < CausticBandCount; i++)
            {
                Image bandImg = CreateLayerImage($"WaterCausticBand_{i}", _causticSprite);
                _bands[i] = new CausticBandRuntime
                {
                    Rect = bandImg.rectTransform,
                    Image = bandImg,
                    OffsetNormX = bandOffsetX[i],
                    OffsetNormY = bandOffsetY[i],
                    WidthScale = bandWidths[i],
                    DriftSpeedPx = bandSpeeds[i],
                    WaveFreq = bandFreqs[i],
                    Phase = bandPhases[i],
                };
            }

            _sparkles = new SparkleRuntime[SparkleCount];
            float[] sparkleX = { -0.28f, -0.15f, -0.03f, 0.09f, 0.21f, 0.30f };
            float[] sparkleY = { -0.05f, 0.03f, -0.01f, 0.06f, -0.03f, 0.04f };
            float[] sparkleFreq = { 3.4f, 4.1f, 2.9f, 3.8f, 4.5f, 3.2f };
            float[] sparklePhase = { 0.2f, 1.4f, 2.5f, 3.7f, 4.8f, 5.9f };
            float[] sparkleScale = { 1.00f, 0.85f, 1.15f, 0.90f, 1.05f, 0.80f };

            for (int i = 0; i < SparkleCount; i++)
            {
                Image sparkleImg = CreateLayerImage($"WaterShimmerSparkle_{i}", _sparkleSprite);
                _sparkles[i] = new SparkleRuntime
                {
                    Rect = sparkleImg.rectTransform,
                    Image = sparkleImg,
                    OffsetNormX = sparkleX[i],
                    OffsetNormY = sparkleY[i],
                    TwinkleFreq = sparkleFreq[i],
                    Phase = sparklePhase[i],
                    SizeScale = sparkleScale[i],
                };
            }

            _rootObject.SetActive(false);
        }

        public void StartCaustics(RpgWaterCausticsPreset preset, Vector2 normalizedWaterAnchor, float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _waterAnchor = new Vector2(
                Mathf.Clamp(normalizedWaterAnchor.x, 0.12f, 0.88f),
                Mathf.Clamp(normalizedWaterAnchor.y, 0.08f, 0.72f));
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

            GetPresetStyle(ActivePreset, out Color causticColor, out Color sparkleColor, out float tideSpeedScale);

            float marginX = Mathf.Clamp(size.x * 0.08f, 16f, 48f);
            float marginY = Mathf.Clamp(size.y * 0.08f, 16f, 44f);
            float baseX = Mathf.Clamp(_waterAnchor.x * size.x, marginX, size.x - marginX);
            float baseY = Mathf.Clamp(_waterAnchor.y * size.y, marginY, size.y - marginY);
            float alphaScale = Mathf.Clamp01(_intensity);
            float wrapSpan = Mathf.Max(80f, size.x * 0.65f);

            for (int i = 0; i < _bands.Length; i++)
            {
                CausticBandRuntime band = _bands[i];
                float rawDrift = Mathf.Repeat(_elapsed * band.DriftSpeedPx * tideSpeedScale + wrapSpan * 0.5f, wrapSpan) - wrapSpan * 0.5f;
                float swayY = Mathf.Sin(_elapsed * band.WaveFreq + band.Phase) * 3.5f * unitScale;

                float bx = Mathf.Clamp(baseX + band.OffsetNormX * size.x + rawDrift * 0.35f, 8f, size.x - 8f);
                float by = Mathf.Clamp(baseY + band.OffsetNormY * size.y + swayY, 8f, size.y - 8f);

                float bandWidth = Mathf.Round(Mathf.Min(size.x * 0.42f, 76f * unitScale * band.WidthScale));
                float bandHeight = Mathf.Max(4f, Mathf.Round(10f * unitScale));
                band.Rect.sizeDelta = new Vector2(bandWidth, bandHeight);
                band.Rect.anchoredPosition = new Vector2(Mathf.Round(bx), Mathf.Round(by));

                float shimmer = 0.68f + 0.32f * Mathf.Sin(_elapsed * band.WaveFreq + band.Phase);
                Color resolved = causticColor;
                resolved.a = Mathf.Clamp01(causticColor.a * shimmer * alphaScale);
                band.Image.color = resolved;
            }

            for (int i = 0; i < _sparkles.Length; i++)
            {
                SparkleRuntime sp = _sparkles[i];
                float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsed * sp.TwinkleFreq + sp.Phase);
                float driftX = Mathf.Cos(_elapsed * (sp.TwinkleFreq * 0.45f) + sp.Phase) * 6f * unitScale;

                float sx = Mathf.Clamp(baseX + sp.OffsetNormX * size.x + driftX, 8f, size.x - 8f);
                float sy = Mathf.Clamp(baseY + sp.OffsetNormY * size.y, 8f, size.y - 8f);

                float spSize = Mathf.Max(3f, Mathf.Round(6f * unitScale * sp.SizeScale * (0.75f + 0.45f * pulse)));
                sp.Rect.sizeDelta = new Vector2(spSize, spSize);
                sp.Rect.anchoredPosition = new Vector2(Mathf.Round(sx), Mathf.Round(sy));

                Color resolved = sparkleColor;
                resolved.a = Mathf.Clamp01(sparkleColor.a * (0.25f + 0.75f * pulse) * alphaScale);
                sp.Image.color = resolved;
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

            DestroyAsset(_causticSprite);
            DestroyAsset(_sparkleSprite);
            DestroyAsset(_causticTexture);
            DestroyAsset(_sparkleTexture);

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
            RpgWaterCausticsPreset preset,
            out Color caustic,
            out Color sparkle,
            out float tideSpeedScale)
        {
            switch (preset)
            {
                case RpgWaterCausticsPreset.MoonlitTide:
                    caustic = new Color(0.72f, 0.88f, 1.00f, 0.42f);
                    sparkle = new Color(0.92f, 0.97f, 1.00f, 0.90f);
                    tideSpeedScale = 0.78f;
                    break;
                case RpgWaterCausticsPreset.ShallowLagoon:
                    caustic = new Color(0.52f, 0.96f, 0.86f, 0.46f);
                    sparkle = new Color(0.94f, 1.00f, 0.86f, 0.94f);
                    tideSpeedScale = 1.15f;
                    break;
                default:
                    caustic = new Color(0.76f, 0.96f, 0.98f, 0.48f);
                    sparkle = new Color(1.00f, 0.98f, 0.82f, 0.95f);
                    tideSpeedScale = 1.00f;
                    break;
            }
        }

        private static Texture2D CreateCausticLatticeTexture()
        {
            const int width = 24;
            const int height = 6;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWaterCausticLatticeTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int localX = x % 8;
                    int distX = Mathf.Abs(localX - 3);
                    int distY = Mathf.Abs(y - 2);
                    int manhattan = distX + distY;

                    if (manhattan == 2 || manhattan == 3)
                    {
                        float edgeFade = (x < 2 || x >= width - 2) ? 0.45f : 1.0f;
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, 0.85f * edgeFade));
                    }
                    else if (manhattan == 1)
                    {
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, 0.30f));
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

        private static Texture2D CreateRefractionSparkleTexture()
        {
            const int size = 5;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWaterRefractionSparkleTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1.0f);
            Color arm = new Color(1f, 1f, 1f, 0.65f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x == 2 && y == 2)
                    {
                        texture.SetPixel(x, y, core);
                    }
                    else if ((x == 2 && (y == 1 || y == 3)) || (y == 2 && (x == 1 || x == 3)))
                    {
                        texture.SetPixel(x, y, arm);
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
