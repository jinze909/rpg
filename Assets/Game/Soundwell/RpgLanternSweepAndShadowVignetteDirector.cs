using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgLanternShadowPreset
    {
        SoundwellWarmPool = 0,
        MineShaftTorchCone = 1,
        LinchaoMoonlitMist = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art lantern focus light-pool and 4-corner
    /// breathing shadow vignette director for Soundwell stealth, M03 mine shafts,
    /// and nocturnal exploration. Inactive when idle so smoke captures remain untouched.
    /// </summary>
    public sealed class RpgLanternSweepAndShadowVignetteDirector : IDisposable
    {
        public const int DefaultSortingOrder = 149;

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly Image[] _cornerShadows;
        private readonly RectTransform _poolRect;
        private readonly Image _poolImage;
        private readonly Texture2D _poolTexture;
        private readonly Texture2D _shadowTexture;
        private readonly Sprite _poolSprite;
        private readonly Sprite _shadowSprite;

        private bool _disposed;
        private float _elapsed;
        private float _intensity = 1f;

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgLanternShadowPreset ActivePreset { get; private set; }
        public Vector2 FocusNormalized { get; private set; } = new Vector2(0.5f, 0.5f);

        public RpgLanternSweepAndShadowVignetteDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgLanternSweepAndShadowVignetteDirector", typeof(RectTransform));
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

            _poolTexture = CreateLanternPoolTexture();
            _shadowTexture = CreateCornerShadowTexture();
            _poolSprite = Sprite.Create(_poolTexture, new Rect(0f, 0f, _poolTexture.width, _poolTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _shadowSprite = Sprite.Create(_shadowTexture, new Rect(0f, 0f, _shadowTexture.width, _shadowTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _cornerShadows = new Image[4];
            _cornerShadows[0] = CreateCornerImage("ShadowVignetteBottomLeft", new Vector2(0f, 0f), new Vector2(0f, 0f), 0f);
            _cornerShadows[1] = CreateCornerImage("ShadowVignetteBottomRight", new Vector2(1f, 0f), new Vector2(1f, 0f), 90f);
            _cornerShadows[2] = CreateCornerImage("ShadowVignetteTopRight", new Vector2(1f, 1f), new Vector2(1f, 1f), 180f);
            _cornerShadows[3] = CreateCornerImage("ShadowVignetteTopLeft", new Vector2(0f, 1f), new Vector2(0f, 1f), 270f);

            _poolImage = CreatePoolImage("LanternFocusPool", _poolSprite);
            _poolRect = _poolImage.rectTransform;

            _rootObject.SetActive(false);
        }

        public void StartLighting(RpgLanternShadowPreset preset, Vector2 normalizedFocus, float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            FocusNormalized = ClampNormalized(normalizedFocus);
            _intensity = Mathf.Clamp(intensity, 0.15f, 1.5f);
            IsActive = true;
            _elapsed = 0f;

            if (!_rootObject.activeSelf)
            {
                _rootObject.SetActive(true);
            }

            Step(0f, null);
        }

        public void SetFocus(Vector2 normalizedFocus)
        {
            if (_disposed)
            {
                return;
            }

            FocusNormalized = ClampNormalized(normalizedFocus);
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

            GetPresetStyle(ActivePreset, out Color poolColor, out Color shadowColor, out float flickerFreq, out float swayPx);

            float flicker = 0.88f + 0.12f * Mathf.Sin(_elapsed * flickerFreq) * Mathf.Cos(_elapsed * (flickerFreq * 0.53f));
            float swayX = Mathf.Sin(_elapsed * 1.4f) * swayPx * unitScale;
            float swayY = Mathf.Cos(_elapsed * 1.9f) * (swayPx * 0.6f) * unitScale;

            float marginX = Mathf.Clamp(size.x * 0.08f, 18f, 48f);
            float marginY = Mathf.Clamp(size.y * 0.10f, 22f, 56f);
            float poolX = Mathf.Clamp(FocusNormalized.x * size.x + swayX, marginX, size.x - marginX);
            float poolY = Mathf.Clamp(FocusNormalized.y * size.y + swayY, marginY, size.y - marginY);

            float poolSize = Mathf.Round(Mathf.Min(size.x * 0.65f, 136f * unitScale * (0.94f + 0.08f * flicker)));
            _poolRect.sizeDelta = new Vector2(poolSize, poolSize);
            _poolRect.anchoredPosition = new Vector2(Mathf.Round(poolX), Mathf.Round(poolY));

            float alphaScale = Mathf.Clamp01(_intensity);
            Color resolvedPool = poolColor;
            resolvedPool.a = Mathf.Clamp01(poolColor.a * flicker * alphaScale);
            _poolImage.color = resolvedPool;

            float cornerWidth = Mathf.Round(Mathf.Clamp(size.x * 0.34f, 64f, 260f));
            float cornerHeight = Mathf.Round(Mathf.Clamp(size.y * 0.34f, 64f, 240f));
            Color resolvedShadow = shadowColor;
            resolvedShadow.a = Mathf.Clamp01(shadowColor.a * (0.92f + 0.08f * (1f - flicker)) * alphaScale);

            for (int i = 0; i < _cornerShadows.Length; i++)
            {
                _cornerShadows[i].rectTransform.sizeDelta = new Vector2(cornerWidth, cornerHeight);
                _cornerShadows[i].color = resolvedShadow;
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

            DestroyAsset(_poolSprite);
            DestroyAsset(_shadowSprite);
            DestroyAsset(_poolTexture);
            DestroyAsset(_shadowTexture);

            if (_rootObject != null)
            {
                DestroyAsset(_rootObject);
            }
        }

        private Image CreateCornerImage(string name, Vector2 anchor, Vector2 pivot, float rotZ)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rootObject.transform, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = Vector2.zero;
            rect.localEulerAngles = new Vector3(0f, 0f, rotZ);

            var image = go.GetComponent<Image>();
            image.sprite = _shadowSprite;
            image.preserveAspect = false;
            image.raycastTarget = false;
            return image;
        }

        private Image CreatePoolImage(string name, Sprite sprite)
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

        private static Vector2 ClampNormalized(Vector2 normalized)
        {
            return new Vector2(
                Mathf.Clamp(normalized.x, 0.08f, 0.92f),
                Mathf.Clamp(normalized.y, 0.10f, 0.90f));
        }

        private static void GetPresetStyle(
            RpgLanternShadowPreset preset,
            out Color pool,
            out Color shadow,
            out float flickerFreq,
            out float swayPx)
        {
            switch (preset)
            {
                case RpgLanternShadowPreset.MineShaftTorchCone:
                    pool = new Color(1.00f, 0.72f, 0.34f, 0.36f);
                    shadow = new Color(0.06f, 0.05f, 0.07f, 0.52f);
                    flickerFreq = 7.4f;
                    swayPx = 4.5f;
                    break;
                case RpgLanternShadowPreset.LinchaoMoonlitMist:
                    pool = new Color(0.76f, 0.90f, 1.00f, 0.28f);
                    shadow = new Color(0.05f, 0.09f, 0.16f, 0.42f);
                    flickerFreq = 2.6f;
                    swayPx = 2.5f;
                    break;
                default:
                    pool = new Color(1.00f, 0.82f, 0.46f, 0.34f);
                    shadow = new Color(0.07f, 0.08f, 0.13f, 0.46f);
                    flickerFreq = 4.5f;
                    swayPx = 3.2f;
                    break;
            }
        }

        private static Texture2D CreateLanternPoolTexture()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLanternFocusPoolTex",
            };

            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = dist <= 3.0f ? 0.75f : (dist <= 5.4f ? 0.42f : (dist <= 7.2f ? 0.16f : 0f));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateCornerShadowTexture()
        {
            const int size = 8;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLanternCornerShadowTex",
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Mathf.Sqrt(x * x + y * y);
                    float alpha = dist <= 2.5f ? 0.90f : (dist <= 5.0f ? 0.50f : (dist <= 7.2f ? 0.20f : 0f));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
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
