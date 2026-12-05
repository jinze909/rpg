using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgCinematicFramePreset
    {
        StoryCutsceneGold = 0,
        BossEncounterCrimson = 1,
        MemoryVigilIvory = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art cinematic letterbox and boss-intro framing
    /// director with smoothly easing top/bottom bars and crisp inner accent trims.
    /// Inactive when idle so smoke captures remain unaffected.
    /// </summary>
    public sealed class RpgCinematicLetterboxAndBossIntroDirector : IDisposable
    {
        public const int DefaultSortingOrder = 150;

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly RectTransform _topBarRect;
        private readonly Image _topBarImage;
        private readonly RectTransform _bottomBarRect;
        private readonly Image _bottomBarImage;
        private readonly RectTransform _topTrimRect;
        private readonly Image _topTrimImage;
        private readonly RectTransform _bottomTrimRect;
        private readonly Image _bottomTrimImage;
        private readonly Texture2D _solidTexture;
        private readonly Sprite _solidSprite;

        private bool _disposed;
        private bool _dismissing;
        private float _elapsed;
        private float _targetBarFraction = 0.11f;

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgCinematicFramePreset ActivePreset { get; private set; }
        public float OpenProgress { get; private set; }

        public RpgCinematicLetterboxAndBossIntroDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgCinematicLetterboxAndBossIntroDirector", typeof(RectTransform));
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

            _solidTexture = CreateSolidPixelTexture();
            _solidSprite = Sprite.Create(_solidTexture, new Rect(0f, 0f, _solidTexture.width, _solidTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _topBarImage = CreateHorizontalBar("CinematicTopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            _topBarRect = _topBarImage.rectTransform;

            _bottomBarImage = CreateHorizontalBar("CinematicBottomBar", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            _bottomBarRect = _bottomBarImage.rectTransform;

            _topTrimImage = CreateHorizontalBar("CinematicTopTrim", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            _topTrimRect = _topTrimImage.rectTransform;

            _bottomTrimImage = CreateHorizontalBar("CinematicBottomTrim", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            _bottomTrimRect = _bottomTrimImage.rectTransform;

            _rootObject.SetActive(false);
        }

        public void ShowLetterbox(RpgCinematicFramePreset preset, float targetBarFraction = 0.11f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _targetBarFraction = Mathf.Clamp(targetBarFraction, 0.06f, 0.16f);
            _dismissing = false;
            IsActive = true;

            if (!_rootObject.activeSelf)
            {
                _rootObject.SetActive(true);
            }

            Step(0f, null);
        }

        public void DismissLetterbox()
        {
            if (_disposed || !IsActive)
            {
                return;
            }

            _dismissing = true;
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
                float speed = _dismissing ? 4.5f : 3.8f;
                float target = _dismissing ? 0f : 1f;
                OpenProgress = Mathf.MoveTowards(OpenProgress, target, dt * speed);
            }

            if (_dismissing && OpenProgress <= 0.001f)
            {
                StopImmediate();
                return;
            }

            Vector2 size = ResolveViewportSize(viewportSize);
            bool narrowPortrait = size.x < size.y * 0.72f;
            float clampedFraction = narrowPortrait ? Mathf.Min(_targetBarFraction, 0.09f) : _targetBarFraction;
            float eased = OpenProgress * OpenProgress * (3f - 2f * OpenProgress);
            float barHeight = Mathf.Round(Mathf.Clamp(size.y * clampedFraction, 18f, 96f) * eased);
            float trimThickness = narrowPortrait ? 2f : 3f;

            GetPresetStyle(ActivePreset, out Color barColor, out Color trimColor, out float pulseFreq);

            _topBarRect.sizeDelta = new Vector2(0f, barHeight);
            _topBarRect.anchoredPosition = Vector2.zero;
            _topBarImage.color = barColor;

            _bottomBarRect.sizeDelta = new Vector2(0f, barHeight);
            _bottomBarRect.anchoredPosition = Vector2.zero;
            _bottomBarImage.color = barColor;

            float pulse = 0.80f + 0.20f * Mathf.Sin(_elapsed * pulseFreq);
            Color resolvedTrim = trimColor;
            resolvedTrim.a = Mathf.Clamp01(trimColor.a * pulse * eased);

            _topTrimRect.sizeDelta = new Vector2(0f, trimThickness);
            _topTrimRect.anchoredPosition = new Vector2(0f, -barHeight);
            _topTrimImage.color = resolvedTrim;

            _bottomTrimRect.sizeDelta = new Vector2(0f, trimThickness);
            _bottomTrimRect.anchoredPosition = new Vector2(0f, barHeight);
            _bottomTrimImage.color = resolvedTrim;
        }

        public void StopImmediate()
        {
            if (_disposed)
            {
                return;
            }

            IsActive = false;
            _dismissing = false;
            OpenProgress = 0f;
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
            OpenProgress = 0f;

            DestroyAsset(_solidSprite);
            DestroyAsset(_solidTexture);

            if (_rootObject != null)
            {
                DestroyAsset(_rootObject);
            }
        }

        private Image CreateHorizontalBar(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rootObject.transform, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = Vector2.zero;

            var image = go.GetComponent<Image>();
            image.sprite = _solidSprite;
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
            RpgCinematicFramePreset preset,
            out Color bar,
            out Color trim,
            out float pulseFreq)
        {
            switch (preset)
            {
                case RpgCinematicFramePreset.BossEncounterCrimson:
                    bar = new Color(0.05f, 0.04f, 0.06f, 0.94f);
                    trim = new Color(0.92f, 0.28f, 0.24f, 0.92f);
                    pulseFreq = 4.6f;
                    break;
                case RpgCinematicFramePreset.MemoryVigilIvory:
                    bar = new Color(0.09f, 0.08f, 0.07f, 0.90f);
                    trim = new Color(0.94f, 0.88f, 0.72f, 0.84f);
                    pulseFreq = 1.8f;
                    break;
                default:
                    bar = new Color(0.04f, 0.05f, 0.08f, 0.92f);
                    trim = new Color(0.94f, 0.78f, 0.42f, 0.88f);
                    pulseFreq = 2.4f;
                    break;
            }
        }

        private static Texture2D CreateSolidPixelTexture()
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCinematicLetterboxTex",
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
