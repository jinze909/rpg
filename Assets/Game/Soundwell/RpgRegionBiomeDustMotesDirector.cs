using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgBiomeDustMotePreset
    {
        RedSaltCrystalHaze = 0,
        WhitewaterMistSpray = 1,
        SoundwellMineralDust = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art regional biome dust and mist-spray mote
    /// director for Red Salt Flats, Whitewater Retreat, and Soundwell cavern interiors.
    /// Inactive when idle so smoke captures remain unaffected.
    /// </summary>
    public sealed class RpgRegionBiomeDustMotesDirector : IDisposable
    {
        public const int DefaultSortingOrder = 144;
        public const int MoteCount = 8;

        private struct MoteRuntime
        {
            public RectTransform GlowRect;
            public Image GlowImage;
            public RectTransform CoreRect;
            public Image CoreImage;
            public float BaseNormX;
            public float BaseNormY;
            public float DriftSpeedX;
            public float DriftSpeedY;
            public float SwayAmpPx;
            public float SwayFreq;
            public float Phase;
            public float SizeScale;
        }

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly MoteRuntime[] _motes;
        private readonly Texture2D _coreTexture;
        private readonly Texture2D _glowTexture;
        private readonly Sprite _coreSprite;
        private readonly Sprite _glowSprite;

        private bool _disposed;
        private float _elapsed;

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgBiomeDustMotePreset ActivePreset { get; private set; }
        public float ActiveIntensity { get; private set; }

        public RpgRegionBiomeDustMotesDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgRegionBiomeDustMotesDirector", typeof(RectTransform));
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

            _coreTexture = CreateMoteCoreTexture();
            _glowTexture = CreateMoteGlowTexture();
            _coreSprite = Sprite.Create(_coreTexture, new Rect(0f, 0f, _coreTexture.width, _coreTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _glowSprite = Sprite.Create(_glowTexture, new Rect(0f, 0f, _glowTexture.width, _glowTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _motes = new MoteRuntime[MoteCount];
            float[] normX = { 0.11f, 0.23f, 0.35f, 0.48f, 0.60f, 0.72f, 0.83f, 0.92f };
            float[] normY = { 0.22f, 0.58f, 0.34f, 0.74f, 0.42f, 0.66f, 0.28f, 0.52f };
            float[] speedX = { 0.015f, 0.011f, 0.018f, 0.010f, 0.016f, 0.012f, 0.014f, 0.013f };
            float[] speedY = { 0.008f, 0.006f, 0.010f, 0.005f, 0.009f, 0.007f, 0.008f, 0.006f };
            float[] swayAmp = { 3.5f, 2.8f, 4.0f, 2.5f, 3.6f, 3.0f, 3.2f, 2.6f };
            float[] swayFreq = { 1.4f, 1.1f, 1.6f, 1.0f, 1.5f, 1.2f, 1.3f, 1.15f };
            float[] scales = { 1.00f, 0.85f, 1.15f, 0.80f, 1.05f, 0.90f, 0.95f, 0.82f };

            for (int i = 0; i < MoteCount; i++)
            {
                Image glowImage = CreateLayerImage($"BiomeMoteGlow_{i}", _glowSprite);
                Image coreImage = CreateLayerImage($"BiomeMoteCore_{i}", _coreSprite);

                _motes[i] = new MoteRuntime
                {
                    GlowRect = glowImage.rectTransform,
                    GlowImage = glowImage,
                    CoreRect = coreImage.rectTransform,
                    CoreImage = coreImage,
                    BaseNormX = normX[i],
                    BaseNormY = normY[i],
                    DriftSpeedX = speedX[i],
                    DriftSpeedY = speedY[i],
                    SwayAmpPx = swayAmp[i],
                    SwayFreq = swayFreq[i],
                    Phase = i * 0.93f,
                    SizeScale = scales[i],
                };
            }

            _rootObject.SetActive(false);
        }

        public void StartMotes(RpgBiomeDustMotePreset preset, float intensity = 1f)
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
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.80f);

            GetPresetStyle(ActivePreset, out Color coreColor, out Color glowColor, out float dirX, out float dirY);

            float marginX = Mathf.Clamp(size.x * 0.05f, 10f, 32f);
            float marginY = Mathf.Clamp(size.y * 0.08f, 16f, 48f);
            float usableWidth = Mathf.Max(32f, size.x - marginX * 2f);
            float usableHeight = Mathf.Max(48f, size.y - marginY * 2f);

            for (int i = 0; i < _motes.Length; i++)
            {
                MoteRuntime mote = _motes[i];
                float normX = Mathf.Repeat(mote.BaseNormX + _elapsed * mote.DriftSpeedX * dirX, 1f);
                float normY = Mathf.Repeat(mote.BaseNormY + _elapsed * mote.DriftSpeedY * dirY, 1f);

                float swayX = Mathf.Cos(_elapsed * mote.SwayFreq + mote.Phase) * mote.SwayAmpPx * unitScale;
                float swayY = Mathf.Sin(_elapsed * mote.SwayFreq * 1.2f + mote.Phase) * mote.SwayAmpPx * unitScale;

                float posX = Mathf.Clamp(marginX + normX * usableWidth + swayX, marginX, size.x - marginX);
                float posY = Mathf.Clamp(marginY + normY * usableHeight + swayY, marginY, size.y - marginY);

                float twinkle = 0.65f + 0.35f * Mathf.Sin(_elapsed * (2.1f + i * 0.19f) + mote.Phase);
                float scale = mote.SizeScale * unitScale;
                float corePx = Mathf.Max(4f, Mathf.Round(6f * scale));
                float glowPx = Mathf.Max(8f, Mathf.Round(12f * scale * (0.92f + 0.18f * twinkle)));

                Vector2 snappedPos = new Vector2(Mathf.Round(posX), Mathf.Round(posY));
                mote.CoreRect.sizeDelta = new Vector2(corePx, corePx);
                mote.CoreRect.anchoredPosition = snappedPos;

                mote.GlowRect.sizeDelta = new Vector2(glowPx, glowPx);
                mote.GlowRect.anchoredPosition = snappedPos;

                float alphaScale = Mathf.Clamp01(ActiveIntensity);
                Color resolvedCore = coreColor;
                resolvedCore.a = Mathf.Clamp01(coreColor.a * twinkle * alphaScale);
                mote.CoreImage.color = resolvedCore;

                Color resolvedGlow = glowColor;
                resolvedGlow.a = Mathf.Clamp01(glowColor.a * twinkle * alphaScale);
                mote.GlowImage.color = resolvedGlow;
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

            DestroyAsset(_coreSprite);
            DestroyAsset(_glowSprite);
            DestroyAsset(_coreTexture);
            DestroyAsset(_glowTexture);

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
            RpgBiomeDustMotePreset preset,
            out Color core,
            out Color glow,
            out float dirX,
            out float dirY)
        {
            switch (preset)
            {
                case RpgBiomeDustMotePreset.WhitewaterMistSpray:
                    core = new Color(0.88f, 0.97f, 1.00f, 0.78f);
                    glow = new Color(0.62f, 0.88f, 0.96f, 0.34f);
                    dirX = 1.25f;
                    dirY = 0.85f;
                    break;
                case RpgBiomeDustMotePreset.SoundwellMineralDust:
                    core = new Color(0.98f, 0.87f, 0.62f, 0.74f);
                    glow = new Color(0.86f, 0.66f, 0.36f, 0.32f);
                    dirX = 0.65f;
                    dirY = 0.45f;
                    break;
                default:
                    core = new Color(1.00f, 0.90f, 0.84f, 0.82f);
                    glow = new Color(0.96f, 0.66f, 0.54f, 0.36f);
                    dirX = 1.00f;
                    dirY = 1.10f;
                    break;
            }
        }

        private static Texture2D CreateMoteCoreTexture()
        {
            const int size = 6;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBiomeMoteCoreTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color shoulder = new Color(1f, 1f, 1f, 0.55f);
            Color core = new Color(1f, 1f, 1f, 1.00f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool center = (x == 2 || x == 3) && (y == 2 || y == 3);
                    bool cross = ((x == 2 || x == 3) && (y == 1 || y == 4)) ||
                                 ((y == 2 || y == 3) && (x == 1 || x == 4));
                    texture.SetPixel(x, y, center ? core : (cross ? shoulder : clear));
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateMoteGlowTexture()
        {
            const int size = 10;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBiomeMoteGlowTex",
            };

            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = dist <= 2.2f ? 0.65f : (dist <= 3.8f ? 0.30f : (dist <= 4.7f ? 0.12f : 0f));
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
