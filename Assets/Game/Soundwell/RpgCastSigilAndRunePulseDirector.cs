using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgCastSigilPreset
    {
        SoundwellResonanceGold = 0,
        TideBeaconAzure = 1,
        SaltCurseCrimson = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art rotating cast sigil and 4-node pulsing
    /// rune ring director for Soundwell resonance channels, beacon warps, and
    /// boss cast telegraphs. Inactive when idle so smoke captures remain untouched.
    /// </summary>
    public sealed class RpgCastSigilAndRunePulseDirector : IDisposable
    {
        public const int DefaultSortingOrder = 153;
        public const int RunePipCount = 4;

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly RectTransform _sigilRect;
        private readonly Image _sigilImage;
        private readonly RectTransform[] _runeRects;
        private readonly Image[] _runeImages;
        private readonly Texture2D _sigilTexture;
        private readonly Texture2D _runeTexture;
        private readonly Sprite _sigilSprite;
        private readonly Sprite _runeSprite;

        private bool _disposed;
        private float _elapsed;
        private Vector2 _normalizedAnchor = new Vector2(0.5f, 0.5f);

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgCastSigilPreset ActivePreset { get; private set; }
        public float ChannelProgress { get; private set; }

        public RpgCastSigilAndRunePulseDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgCastSigilAndRunePulseDirector", typeof(RectTransform));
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

            _sigilTexture = CreateSigilTexture();
            _runeTexture = CreateRunePipTexture();
            _sigilSprite = Sprite.Create(_sigilTexture, new Rect(0f, 0f, _sigilTexture.width, _sigilTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _runeSprite = Sprite.Create(_runeTexture, new Rect(0f, 0f, _runeTexture.width, _runeTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _sigilImage = CreateLayerImage("CastSigilRing", _sigilSprite);
            _sigilRect = _sigilImage.rectTransform;

            _runeRects = new RectTransform[RunePipCount];
            _runeImages = new Image[RunePipCount];
            for (int i = 0; i < RunePipCount; i++)
            {
                Image runeImage = CreateLayerImage($"CastSigilRune_{i}", _runeSprite);
                _runeImages[i] = runeImage;
                _runeRects[i] = runeImage.rectTransform;
            }

            _rootObject.SetActive(false);
        }

        public void StartChannel(RpgCastSigilPreset preset, Vector2 normalizedAnchor, float channelProgress = 0f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _normalizedAnchor = new Vector2(
                Mathf.Clamp(normalizedAnchor.x, 0.10f, 0.90f),
                Mathf.Clamp(normalizedAnchor.y, 0.14f, 0.86f));
            ChannelProgress = Mathf.Clamp01(channelProgress);
            IsActive = true;
            _elapsed = 0f;

            if (!_rootObject.activeSelf)
            {
                _rootObject.SetActive(true);
            }

            Step(0f, null);
        }

        public void SetChannelProgress(float progress)
        {
            if (_disposed)
            {
                return;
            }

            ChannelProgress = Mathf.Clamp01(progress);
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

            GetPresetStyle(ActivePreset, out Color sigilColor, out Color runeColor, out float spinDegPerSec);

            float marginX = Mathf.Clamp(size.x * 0.10f, 20f, 52f);
            float marginY = Mathf.Clamp(size.y * 0.12f, 24f, 60f);
            float anchorX = Mathf.Clamp(_normalizedAnchor.x * size.x, marginX, size.x - marginX);
            float anchorY = Mathf.Clamp(_normalizedAnchor.y * size.y, marginY, size.y - marginY);

            float pulse = 0.85f + 0.15f * Mathf.Sin(_elapsed * (4.0f + ChannelProgress * 4.0f));
            float sigilSize = Mathf.Round(36f * unitScale * Mathf.Lerp(0.88f, 1.18f, ChannelProgress) * (0.95f + 0.05f * pulse));
            _sigilRect.sizeDelta = new Vector2(sigilSize, sigilSize);
            _sigilRect.anchoredPosition = new Vector2(Mathf.Round(anchorX), Mathf.Round(anchorY));
            _sigilRect.localEulerAngles = new Vector3(0f, 0f, _elapsed * spinDegPerSec);

            Color resolvedSigil = sigilColor;
            resolvedSigil.a = Mathf.Clamp01(sigilColor.a * Mathf.Lerp(0.55f, 1.00f, ChannelProgress) * pulse);
            _sigilImage.color = resolvedSigil;

            float orbitRadius = sigilSize * 0.62f;
            float runePx = Mathf.Max(5f, Mathf.Round(7f * unitScale));
            float baseOrbitRad = -_elapsed * (spinDegPerSec * 0.65f) * Mathf.Deg2Rad;

            for (int i = 0; i < RunePipCount; i++)
            {
                float angle = baseOrbitRad + i * (Mathf.PI * 0.5f);
                float rx = Mathf.Clamp(anchorX + Mathf.Cos(angle) * orbitRadius, 8f, size.x - 8f);
                float ry = Mathf.Clamp(anchorY + Mathf.Sin(angle) * orbitRadius, 8f, size.y - 8f);

                _runeRects[i].sizeDelta = new Vector2(runePx, runePx);
                _runeRects[i].anchoredPosition = new Vector2(Mathf.Round(rx), Mathf.Round(ry));

                float pipPulse = 0.70f + 0.30f * Mathf.Sin(_elapsed * 6.5f + i * 1.4f);
                Color resolvedRune = runeColor;
                resolvedRune.a = Mathf.Clamp01(runeColor.a * Mathf.Lerp(0.60f, 1.00f, ChannelProgress) * pipPulse);
                _runeImages[i].color = resolvedRune;
            }
        }

        public void Stop()
        {
            if (_disposed)
            {
                return;
            }

            IsActive = false;
            ChannelProgress = 0f;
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

            DestroyAsset(_sigilSprite);
            DestroyAsset(_runeSprite);
            DestroyAsset(_sigilTexture);
            DestroyAsset(_runeTexture);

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
            RpgCastSigilPreset preset,
            out Color sigil,
            out Color rune,
            out float spinDegPerSec)
        {
            switch (preset)
            {
                case RpgCastSigilPreset.TideBeaconAzure:
                    sigil = new Color(0.56f, 0.92f, 1.00f, 0.90f);
                    rune = new Color(0.86f, 0.99f, 1.00f, 0.96f);
                    spinDegPerSec = 52f;
                    break;
                case RpgCastSigilPreset.SaltCurseCrimson:
                    sigil = new Color(0.98f, 0.36f, 0.34f, 0.92f);
                    rune = new Color(1.00f, 0.72f, 0.56f, 0.96f);
                    spinDegPerSec = -68f;
                    break;
                default:
                    sigil = new Color(0.98f, 0.82f, 0.42f, 0.92f);
                    rune = new Color(1.00f, 0.95f, 0.72f, 0.96f);
                    spinDegPerSec = 42f;
                    break;
            }
        }

        private static Texture2D CreateSigilTexture()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCastSigilRingTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float manhattan = Mathf.Abs(dx) + Mathf.Abs(dy);
                    bool outerRing = dist >= 5.6f && dist <= 7.0f;
                    bool innerDiamond = Mathf.Abs(manhattan - 4.8f) <= 0.75f;
                    float alpha = outerRing ? 0.92f : (innerDiamond ? 0.75f : 0f);
                    texture.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateRunePipTexture()
        {
            const int size = 5;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCastSigilRuneTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1.0f);
            Color rim = new Color(1f, 1f, 1f, 0.65f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dist = Mathf.Abs(x - 2) + Mathf.Abs(y - 2);
                    texture.SetPixel(x, y, dist <= 1 ? core : (dist == 2 ? rim : clear));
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
