using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgStormWeatherPreset
    {
        LinchaoSquallRain = 0,
        WhitewaterDownpour = 1,
        RedSaltDryLightning = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art storm rain-streak and capped-alpha
    /// lightning flash veil director for coastal squalls, Whitewater downpours,
    /// and Red Salt dry lightning fronts. Inactive when idle so smoke captures
    /// remain unaffected.
    /// </summary>
    public sealed class RpgStormLightningAndRainStreakDirector : IDisposable
    {
        public const int DefaultSortingOrder = 151;
        public const int StreakCount = 10;

        private struct StreakRuntime
        {
            public RectTransform Rect;
            public Image Image;
            public float BaseNormX;
            public float BaseNormY;
            public float FallSpeed;
            public float LengthScale;
            public float Phase;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly Image _flashVeilImage;
        private readonly StreakRuntime[] _streaks;
        private readonly Texture2D _streakTexture;
        private readonly Texture2D _veilTexture;
        private readonly Sprite _streakSprite;
        private readonly Sprite _veilSprite;

        private bool _disposed;
        private float _elapsed;
        private float _intensity = 1f;

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgStormWeatherPreset ActivePreset { get; private set; }
        public float LightningFlashAlpha { get; private set; }

        public RpgStormLightningAndRainStreakDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgStormLightningAndRainStreakDirector", typeof(RectTransform));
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

            _streakTexture = CreateRainStreakTexture();
            _veilTexture = CreateSolidVeilTexture();
            _streakSprite = Sprite.Create(_streakTexture, new Rect(0f, 0f, _streakTexture.width, _streakTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _veilSprite = Sprite.Create(_veilTexture, new Rect(0f, 0f, _veilTexture.width, _veilTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _flashVeilImage = CreateFullScreenVeil("StormLightningVeil", _veilSprite);

            _streaks = new StreakRuntime[StreakCount];
            float[] normX = { 0.08f, 0.18f, 0.27f, 0.37f, 0.46f, 0.56f, 0.65f, 0.74f, 0.84f, 0.93f };
            float[] normY = { 0.85f, 0.42f, 0.70f, 0.25f, 0.92f, 0.55f, 0.18f, 0.78f, 0.36f, 0.62f };
            float[] speed = { 0.95f, 1.15f, 0.88f, 1.25f, 1.05f, 0.92f, 1.18f, 0.98f, 1.10f, 0.90f };
            float[] len = { 1.00f, 1.15f, 0.85f, 1.20f, 0.95f, 1.10f, 0.90f, 1.05f, 1.12f, 0.88f };

            for (int i = 0; i < StreakCount; i++)
            {
                Image streakImage = CreateStreakImage($"StormRainStreak_{i}", _streakSprite);
                _streaks[i] = new StreakRuntime
                {
                    Rect = streakImage.rectTransform,
                    Image = streakImage,
                    BaseNormX = normX[i],
                    BaseNormY = normY[i],
                    FallSpeed = speed[i],
                    LengthScale = len[i],
                    Phase = i * 0.73f,
                };
            }

            _rootObject.SetActive(false);
        }

        public void StartStorm(RpgStormWeatherPreset preset, float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _intensity = Mathf.Clamp(intensity, 0.15f, 1.5f);
            IsActive = true;
            _elapsed = 0f;
            LightningFlashAlpha = 0f;

            if (!_rootObject.activeSelf)
            {
                _rootObject.SetActive(true);
            }

            Step(0f, null);
        }

        public void TriggerLightningFlash(float peakAlpha = 0.20f)
        {
            if (_disposed || !IsActive)
            {
                return;
            }

            LightningFlashAlpha = Mathf.Clamp(peakAlpha, 0.05f, 0.22f);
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
                LightningFlashAlpha = Mathf.MoveTowards(LightningFlashAlpha, 0f, dt * 1.15f);
            }

            Vector2 size = ResolveViewportSize(viewportSize);
            bool narrowPortrait = size.x < size.y * 0.72f;
            float unitScale = narrowPortrait
                ? Mathf.Clamp(size.x / 320f, 0.75f, 1.15f)
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.75f);

            GetPresetStyle(ActivePreset, out Color streakColor, out Color flashColor, out float windDrift, out float tiltDeg);

            float marginX = Mathf.Clamp(size.x * 0.04f, 8f, 24f);
            float marginY = Mathf.Clamp(size.y * 0.05f, 12f, 28f);
            float usableWidth = Mathf.Max(32f, size.x - marginX * 2f);
            float usableHeight = Mathf.Max(48f, size.y - marginY * 2f);

            float alphaScale = Mathf.Clamp01(_intensity);
            for (int i = 0; i < _streaks.Length; i++)
            {
                StreakRuntime streak = _streaks[i];
                float normY = Mathf.Repeat(streak.BaseNormY - _elapsed * streak.FallSpeed, 1f);
                float normX = Mathf.Repeat(streak.BaseNormX - _elapsed * streak.FallSpeed * windDrift, 1f);

                float px = Mathf.Clamp(marginX + normX * usableWidth, marginX, size.x - marginX);
                float py = Mathf.Clamp(marginY + normY * usableHeight, marginY, size.y - marginY);

                float w = Mathf.Max(2f, Mathf.Round(2.5f * unitScale));
                float h = Mathf.Max(10f, Mathf.Round(16f * unitScale * streak.LengthScale));

                streak.Rect.sizeDelta = new Vector2(w, h);
                streak.Rect.anchoredPosition = new Vector2(Mathf.Round(px), Mathf.Round(py));
                streak.Rect.localEulerAngles = new Vector3(0f, 0f, tiltDeg);

                float shimmer = 0.75f + 0.25f * Mathf.Sin(_elapsed * 6f + streak.Phase);
                Color resolvedStreak = streakColor;
                resolvedStreak.a = Mathf.Clamp01(streakColor.a * shimmer * alphaScale);
                streak.Image.color = resolvedStreak;
            }

            Color resolvedFlash = flashColor;
            resolvedFlash.a = Mathf.Clamp(LightningFlashAlpha * alphaScale, 0f, 0.22f);
            _flashVeilImage.color = resolvedFlash;
        }

        public void Stop()
        {
            if (_disposed)
            {
                return;
            }

            IsActive = false;
            LightningFlashAlpha = 0f;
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
            LightningFlashAlpha = 0f;

            DestroyAsset(_streakSprite);
            DestroyAsset(_veilSprite);
            DestroyAsset(_streakTexture);
            DestroyAsset(_veilTexture);

            if (_rootObject != null)
            {
                DestroyAsset(_rootObject);
            }
        }

        private Image CreateFullScreenVeil(string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rootObject.transform, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = false;
            return image;
        }

        private Image CreateStreakImage(string name, Sprite sprite)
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
            RpgStormWeatherPreset preset,
            out Color streak,
            out Color flash,
            out float windDrift,
            out float tiltDeg)
        {
            switch (preset)
            {
                case RpgStormWeatherPreset.WhitewaterDownpour:
                    streak = new Color(0.76f, 0.94f, 1.00f, 0.62f);
                    flash = new Color(0.84f, 0.96f, 1.00f, 1.00f);
                    windDrift = 0.28f;
                    tiltDeg = -16f;
                    break;
                case RpgStormWeatherPreset.RedSaltDryLightning:
                    streak = new Color(0.96f, 0.80f, 0.64f, 0.42f);
                    flash = new Color(1.00f, 0.92f, 0.74f, 1.00f);
                    windDrift = 0.42f;
                    tiltDeg = -24f;
                    break;
                default:
                    streak = new Color(0.82f, 0.90f, 0.98f, 0.54f);
                    flash = new Color(0.92f, 0.96f, 1.00f, 1.00f);
                    windDrift = 0.22f;
                    tiltDeg = -13f;
                    break;
            }
        }

        private static Texture2D CreateRainStreakTexture()
        {
            const int width = 2;
            const int height = 12;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgStormRainStreakTex",
            };

            for (int y = 0; y < height; y++)
            {
                float alpha = y < 2 ? 0.30f : (y < 9 ? 0.90f : 0.45f);
                for (int x = 0; x < width; x++)
                {
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, x == 0 ? alpha : alpha * 0.75f));
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateSolidVeilTexture()
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgStormFlashVeilTex",
            };

            for (int y = 0; y < 2; y++)
            {
                for (int x = 0; x < 2; x++)
                {
                    texture.SetPixel(x, y, Color.white);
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
