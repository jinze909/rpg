using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgBattleSlashPreset
    {
        CriticalGoldSlash = 0,
        ResonanceBreakBurst = 1,
        CrimsonHazardStrike = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art combat critical slash arc, starburst flash,
    /// and brief edge impact-frame director. Inactive when idle so smoke captures
    /// remain unaffected.
    /// </summary>
    public sealed class RpgBattleCritSlashAndImpactFrameDirector : IDisposable
    {
        public const int DefaultSortingOrder = 145;

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly RectTransform _slashRect;
        private readonly Image _slashImage;
        private readonly RectTransform _starburstRect;
        private readonly Image _starburstImage;
        private readonly Image[] _rimBars;
        private readonly Texture2D _slashTexture;
        private readonly Texture2D _starburstTexture;
        private readonly Texture2D _rimTexture;
        private readonly Sprite _slashSprite;
        private readonly Sprite _starburstSprite;
        private readonly Sprite _rimSprite;

        private bool _disposed;
        private float _elapsed;
        private float _totalDuration;
        private Vector2 _normalizedAnchor = new Vector2(0.5f, 0.5f);

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgBattleSlashPreset ActivePreset { get; private set; }
        public float RemainingDuration => IsActive ? Mathf.Max(0f, _totalDuration - _elapsed) : 0f;

        public RpgBattleCritSlashAndImpactFrameDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgBattleCritSlashAndImpactFrameDirector", typeof(RectTransform));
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

            _slashTexture = CreateSlashTexture();
            _starburstTexture = CreateStarburstTexture();
            _rimTexture = CreateRimTexture();

            _slashSprite = Sprite.Create(_slashTexture, new Rect(0f, 0f, _slashTexture.width, _slashTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _starburstSprite = Sprite.Create(_starburstTexture, new Rect(0f, 0f, _starburstTexture.width, _starburstTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _rimSprite = Sprite.Create(_rimTexture, new Rect(0f, 0f, _rimTexture.width, _rimTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _rimBars = new Image[4];
            _rimBars[0] = CreateEdgeBar("ImpactRimTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            _rimBars[1] = CreateEdgeBar("ImpactRimBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            _rimBars[2] = CreateEdgeBar("ImpactRimLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f));
            _rimBars[3] = CreateEdgeBar("ImpactRimRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f));

            _starburstImage = CreateCenteredImage("CritImpactStarburst", _starburstSprite);
            _starburstRect = _starburstImage.rectTransform;

            _slashImage = CreateCenteredImage("CritSlashArc", _slashSprite);
            _slashRect = _slashImage.rectTransform;

            _rootObject.SetActive(false);
        }

        public void TriggerSlash(RpgBattleSlashPreset preset, Vector2 normalizedAnchor, float duration = 0.28f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _normalizedAnchor = new Vector2(
                Mathf.Clamp(normalizedAnchor.x, 0.12f, 0.88f),
                Mathf.Clamp(normalizedAnchor.y, 0.16f, 0.84f));
            _totalDuration = Mathf.Clamp(duration, 0.12f, 0.80f);
            _elapsed = 0f;
            IsActive = true;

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

            if (_elapsed >= _totalDuration)
            {
                Stop();
                return;
            }

            float progress = Mathf.Clamp01(_elapsed / _totalDuration);
            Vector2 size = ResolveViewportSize(viewportSize);
            bool narrowPortrait = size.x < size.y * 0.72f;
            float unitScale = narrowPortrait
                ? Mathf.Clamp(size.x / 320f, 0.75f, 1.15f)
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.85f);

            GetPresetPalette(ActivePreset, out Color slashColor, out Color burstColor, out Color rimColor, out float baseAngle);

            float marginX = Mathf.Clamp(size.x * 0.10f, 20f, 56f);
            float marginY = Mathf.Clamp(size.y * 0.12f, 24f, 64f);
            float anchorX = Mathf.Clamp(_normalizedAnchor.x * size.x, marginX, size.x - marginX);
            float anchorY = Mathf.Clamp(_normalizedAnchor.y * size.y, marginY, size.y - marginY);
            Vector2 snappedAnchor = new Vector2(Mathf.Round(anchorX), Mathf.Round(anchorY));

            float slashGrow = Mathf.Lerp(0.75f, 1.35f, Mathf.SmoothStep(0f, 1f, progress));
            float slashWidth = Mathf.Round(44f * unitScale * slashGrow);
            float slashHeight = Mathf.Round(24f * unitScale * Mathf.Lerp(1.15f, 0.65f, progress));
            _slashRect.sizeDelta = new Vector2(slashWidth, slashHeight);
            _slashRect.anchoredPosition = snappedAnchor;
            _slashRect.localEulerAngles = new Vector3(0f, 0f, baseAngle + progress * 10f);

            float slashAlpha = progress < 0.25f
                ? Mathf.Lerp(0.75f, 1.0f, progress / 0.25f)
                : Mathf.Lerp(1.0f, 0f, (progress - 0.25f) / 0.75f);
            Color resolvedSlash = slashColor;
            resolvedSlash.a = Mathf.Clamp01(slashColor.a * slashAlpha);
            _slashImage.color = resolvedSlash;

            float burstGrow = Mathf.Lerp(0.65f, 1.50f, progress);
            float burstPx = Mathf.Round(28f * unitScale * burstGrow);
            _starburstRect.sizeDelta = new Vector2(burstPx, burstPx);
            _starburstRect.anchoredPosition = snappedAnchor;
            _starburstRect.localEulerAngles = new Vector3(0f, 0f, progress * 30f);

            float burstAlpha = 1f - progress;
            Color resolvedBurst = burstColor;
            resolvedBurst.a = Mathf.Clamp01(burstColor.a * burstAlpha);
            _starburstImage.color = resolvedBurst;

            float rimThickness = Mathf.Max(3f, Mathf.Round(4f * unitScale));
            _rimBars[0].rectTransform.sizeDelta = new Vector2(0f, rimThickness);
            _rimBars[1].rectTransform.sizeDelta = new Vector2(0f, rimThickness);
            _rimBars[2].rectTransform.sizeDelta = new Vector2(rimThickness, 0f);
            _rimBars[3].rectTransform.sizeDelta = new Vector2(rimThickness, 0f);

            float rimFade = progress < 0.35f ? (1f - progress / 0.35f) : 0f;
            Color resolvedRim = rimColor;
            resolvedRim.a = Mathf.Clamp01(rimColor.a * rimFade);
            for (int i = 0; i < _rimBars.Length; i++)
            {
                _rimBars[i].color = resolvedRim;
            }
        }

        public void Stop()
        {
            if (_disposed)
            {
                return;
            }

            IsActive = false;
            _elapsed = _totalDuration;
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

            DestroyAsset(_slashSprite);
            DestroyAsset(_starburstSprite);
            DestroyAsset(_rimSprite);
            DestroyAsset(_slashTexture);
            DestroyAsset(_starburstTexture);
            DestroyAsset(_rimTexture);

            if (_rootObject != null)
            {
                DestroyAsset(_rootObject);
            }
        }

        private Image CreateCenteredImage(string name, Sprite sprite)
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

        private Image CreateEdgeBar(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rootObject.transform, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = Vector2.zero;

            var image = go.GetComponent<Image>();
            image.sprite = _rimSprite;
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

        private static void GetPresetPalette(
            RpgBattleSlashPreset preset,
            out Color slash,
            out Color burst,
            out Color rim,
            out float angleDeg)
        {
            switch (preset)
            {
                case RpgBattleSlashPreset.ResonanceBreakBurst:
                    slash = new Color(0.76f, 0.96f, 1.00f, 0.96f);
                    burst = new Color(0.92f, 0.99f, 1.00f, 0.92f);
                    rim = new Color(0.55f, 0.88f, 0.98f, 0.48f);
                    angleDeg = -28f;
                    break;
                case RpgBattleSlashPreset.CrimsonHazardStrike:
                    slash = new Color(1.00f, 0.44f, 0.36f, 0.96f);
                    burst = new Color(1.00f, 0.82f, 0.62f, 0.90f);
                    rim = new Color(0.92f, 0.24f, 0.22f, 0.52f);
                    angleDeg = 32f;
                    break;
                default:
                    slash = new Color(1.00f, 0.90f, 0.52f, 0.98f);
                    burst = new Color(1.00f, 0.98f, 0.86f, 0.94f);
                    rim = new Color(1.00f, 0.84f, 0.42f, 0.45f);
                    angleDeg = -34f;
                    break;
            }
        }

        private static Texture2D CreateSlashTexture()
        {
            const int width = 16;
            const int height = 16;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBattleCritSlashTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - 7.5f) / 7.5f;
                    float curveY = 7.5f + nx * 3.5f - (nx * nx) * 2.2f;
                    float dist = Mathf.Abs(y - curveY);
                    float taper = Mathf.Clamp01(1f - Mathf.Abs(nx) * 0.85f);
                    float alpha = dist <= 1.0f * taper ? 1.0f : (dist <= 2.1f * taper ? 0.50f : 0f);
                    texture.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateStarburstTexture()
        {
            const int size = 12;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBattleCritStarburstTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - center);
                    float dy = Mathf.Abs(y - center);
                    bool core = dx <= 1.2f && dy <= 1.2f;
                    bool axis = (dx <= 0.6f && dy <= 5.2f) || (dy <= 0.6f && dx <= 5.2f);
                    bool diag = Mathf.Abs(dx - dy) <= 0.6f && dx <= 3.2f;
                    float alpha = core ? 1.0f : (axis ? 0.80f : (diag ? 0.45f : 0f));
                    texture.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateRimTexture()
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBattleCritRimTex",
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
