using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgSkyHorizonPreset
    {
        LinchaoMorningGulls = 0,
        RedSaltGoldenHaze = 1,
        WhitewaterMistCanopy = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art upper-sky cloud drift and 2-frame
    /// flapping distant seabird silhouette director for title screens and outdoor
    /// overlooks. Inactive when idle so smoke captures remain unaffected.
    /// </summary>
    public sealed class RpgDistantSeabirdAndCloudDriftDirector : IDisposable
    {
        public const int DefaultSortingOrder = 154;
        public const int CloudCount = 3;
        public const int BirdCount = 4;

        private struct CloudRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float BaseNormX;
            public float BaseNormY;
            public float DriftSpeed;
            public float WidthScale;
        }

        private struct BirdRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float BaseNormX;
            public float BaseNormY;
            public float GlideSpeed;
            public float FlapInterval;
            public float Phase;
            public float SizeScale;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly CloudRuntime[] _clouds;
        private readonly BirdRuntime[] _birds;
        private readonly Texture2D _cloudTexture;
        private readonly Texture2D _birdUpTexture;
        private readonly Texture2D _birdDownTexture;
        private readonly Sprite _cloudSprite;
        private readonly Sprite _birdUpSprite;
        private readonly Sprite _birdDownSprite;

        private bool _disposed;
        private float _elapsed;
        private float _intensity = 1f;

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgSkyHorizonPreset ActivePreset { get; private set; }

        public RpgDistantSeabirdAndCloudDriftDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgDistantSeabirdAndCloudDriftDirector", typeof(RectTransform));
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

            _cloudTexture = CreateCloudBandTexture();
            _birdUpTexture = CreateBirdSilhouetteTexture(wingsUp: true);
            _birdDownTexture = CreateBirdSilhouetteTexture(wingsUp: false);

            _cloudSprite = Sprite.Create(_cloudTexture, new Rect(0f, 0f, _cloudTexture.width, _cloudTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _birdUpSprite = Sprite.Create(_birdUpTexture, new Rect(0f, 0f, _birdUpTexture.width, _birdUpTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _birdDownSprite = Sprite.Create(_birdDownTexture, new Rect(0f, 0f, _birdDownTexture.width, _birdDownTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _clouds = new CloudRuntime[CloudCount];
            float[] cloudX = { 0.18f, 0.52f, 0.84f };
            float[] cloudY = { 0.86f, 0.78f, 0.88f };
            float[] cloudSpeed = { 0.008f, 0.0055f, 0.007f };
            float[] cloudScale = { 1.15f, 0.92f, 1.05f };

            for (int i = 0; i < CloudCount; i++)
            {
                Image cloudImg = CreateLayerImage($"HorizonCloud_{i}", _cloudSprite);
                _clouds[i] = new CloudRuntime
                {
                    Rect = cloudImg.rectTransform,
                    Image = cloudImg,
                    BaseNormX = cloudX[i],
                    BaseNormY = cloudY[i],
                    DriftSpeed = cloudSpeed[i],
                    WidthScale = cloudScale[i],
                };
            }

            _birds = new BirdRuntime[BirdCount];
            float[] birdX = { 0.15f, 0.34f, 0.62f, 0.79f };
            float[] birdY = { 0.82f, 0.87f, 0.75f, 0.84f };
            float[] birdSpeed = { 0.024f, 0.020f, 0.027f, 0.022f };
            float[] flapInt = { 0.34f, 0.38f, 0.31f, 0.36f };
            float[] birdScale = { 1.00f, 0.85f, 1.10f, 0.90f };

            for (int i = 0; i < BirdCount; i++)
            {
                Image birdImg = CreateLayerImage($"HorizonSeabird_{i}", _birdUpSprite);
                _birds[i] = new BirdRuntime
                {
                    Rect = birdImg.rectTransform,
                    Image = birdImg,
                    BaseNormX = birdX[i],
                    BaseNormY = birdY[i],
                    GlideSpeed = birdSpeed[i],
                    FlapInterval = flapInt[i],
                    Phase = i * 0.45f,
                    SizeScale = birdScale[i],
                };
            }

            _rootObject.SetActive(false);
        }

        public void StartHorizon(RpgSkyHorizonPreset preset, float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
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
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.75f);

            GetPresetPalette(ActivePreset, out Color cloudColor, out Color birdColor);

            float marginX = Mathf.Clamp(size.x * 0.05f, 12f, 36f);
            float usableWidth = Mathf.Max(32f, size.x - marginX * 2f);
            float minSkyY = Mathf.Round(size.y * 0.68f);
            float maxSkyY = Mathf.Round(size.y * 0.94f);
            float alphaScale = Mathf.Clamp01(_intensity);

            for (int i = 0; i < _clouds.Length; i++)
            {
                CloudRuntime cloud = _clouds[i];
                float nx = Mathf.Repeat(cloud.BaseNormX + _elapsed * cloud.DriftSpeed, 1f);
                float px = Mathf.Clamp(marginX + nx * usableWidth, marginX, size.x - marginX);
                float py = Mathf.Clamp(cloud.BaseNormY * size.y, minSkyY, maxSkyY);

                float w = Mathf.Round(56f * unitScale * cloud.WidthScale);
                float h = Mathf.Round(20f * unitScale * cloud.WidthScale);
                cloud.Rect.sizeDelta = new Vector2(w, h);
                cloud.Rect.anchoredPosition = new Vector2(Mathf.Round(px), Mathf.Round(py));

                Color resolvedCloud = cloudColor;
                resolvedCloud.a = Mathf.Clamp01(cloudColor.a * alphaScale);
                cloud.Image.color = resolvedCloud;
            }

            for (int i = 0; i < _birds.Length; i++)
            {
                BirdRuntime bird = _birds[i];
                float nx = Mathf.Repeat(bird.BaseNormX + _elapsed * bird.GlideSpeed, 1f);
                float bob = Mathf.Sin(_elapsed * 2.4f + bird.Phase) * 3.5f * unitScale;
                float px = Mathf.Clamp(marginX + nx * usableWidth, marginX, size.x - marginX);
                float py = Mathf.Clamp(bird.BaseNormY * size.y + bob, minSkyY, maxSkyY);

                float w = Mathf.Max(8f, Mathf.Round(12f * unitScale * bird.SizeScale));
                float h = Mathf.Max(4f, Mathf.Round(6f * unitScale * bird.SizeScale));
                bird.Rect.sizeDelta = new Vector2(w, h);
                bird.Rect.anchoredPosition = new Vector2(Mathf.Round(px), Mathf.Round(py));

                int flapFrame = Mathf.FloorToInt((_elapsed + bird.Phase) / bird.FlapInterval) % 2;
                bird.Image.sprite = flapFrame == 0 ? _birdUpSprite : _birdDownSprite;

                Color resolvedBird = birdColor;
                resolvedBird.a = Mathf.Clamp01(birdColor.a * alphaScale);
                bird.Image.color = resolvedBird;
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

            DestroyAsset(_cloudSprite);
            DestroyAsset(_birdUpSprite);
            DestroyAsset(_birdDownSprite);
            DestroyAsset(_cloudTexture);
            DestroyAsset(_birdUpTexture);
            DestroyAsset(_birdDownTexture);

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

        private static void GetPresetPalette(RpgSkyHorizonPreset preset, out Color cloud, out Color bird)
        {
            switch (preset)
            {
                case RpgSkyHorizonPreset.RedSaltGoldenHaze:
                    cloud = new Color(1.00f, 0.86f, 0.72f, 0.32f);
                    bird = new Color(0.32f, 0.20f, 0.18f, 0.78f);
                    break;
                case RpgSkyHorizonPreset.WhitewaterMistCanopy:
                    cloud = new Color(0.84f, 0.94f, 0.96f, 0.34f);
                    bird = new Color(0.20f, 0.30f, 0.36f, 0.76f);
                    break;
                default:
                    cloud = new Color(0.95f, 0.97f, 1.00f, 0.36f);
                    bird = new Color(0.18f, 0.24f, 0.32f, 0.82f);
                    break;
            }
        }

        private static Texture2D CreateCloudBandTexture()
        {
            const int width = 16;
            const int height = 8;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgHorizonCloudTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool body =
                        (y >= 1 && y <= 3 && x >= 1 && x <= 14) ||
                        (y == 4 && x >= 3 && x <= 12) ||
                        (y == 5 && x >= 5 && x <= 10) ||
                        (y == 6 && x >= 6 && x <= 8);
                    float alpha = body ? (y <= 2 ? 0.65f : 0.95f) : 0f;
                    texture.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateBirdSilhouetteTexture(bool wingsUp)
        {
            const int width = 8;
            const int height = 4;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = wingsUp ? "RpgHorizonBirdUpTex" : "RpgHorizonBirdDownTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color solid = Color.white;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool pixel = wingsUp
                        ? ((y == 3 && (x == 0 || x == 7)) || (y == 2 && (x == 1 || x == 2 || x == 5 || x == 6)) || (y == 1 && (x == 3 || x == 4)))
                        : ((y == 0 && (x == 0 || x == 7)) || (y == 1 && (x == 1 || x == 2 || x == 5 || x == 6)) || (y == 2 && (x == 3 || x == 4)));
                    texture.SetPixel(x, y, pixel ? solid : clear);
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
