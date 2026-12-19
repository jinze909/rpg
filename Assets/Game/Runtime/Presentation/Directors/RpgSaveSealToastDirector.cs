using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum SaveSealKind
    {
        Saving,
        Saved,
        Checkpoint
    }

    /// <summary>
    /// Displays a compact, non-blocking ink-and-brass pixel wax-seal save/checkpoint toast
    /// in the top-right corner with a 9x9 point-filtered seal emblem and smooth slide/fade cadence.
    /// Respects RpgUiLocalization language and project font, clamps cleanly for 320x800
    /// portrait viewports, and deactivates completely when idle.
    /// </summary>
    public sealed class RpgSaveSealToastDirector : MonoBehaviour
    {
        private const int ToastSortingOrder = 195;
        private const float ToastHeightPx = 28f;
        private const float RightMarginPx = 12f;
        private const float TopMarginPx = 12f;
        private const float SlideOffsetPx = 24f;
        private const float EnterDuration = 0.22f;
        private const float ExitDuration = 0.26f;

        private static RpgSaveSealToastDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _panelRect;
        private RawImage _backdropImage;
        private RawImage _trimTopImage;
        private RawImage _trimBottomImage;
        private RawImage _sealImage;
        private Text _labelText;
        private Texture2D _sealTexture;
        private Texture2D _trimTexture;

        private SaveSealKind _currentKind = SaveSealKind.Saved;
        private string _currentLabel = string.Empty;
        private Color _currentAccent = new Color(0.96f, 0.80f, 0.42f, 1f);
        private float _elapsed;
        private float _holdDuration;
        private bool _isShowing;
        private bool _hasCustomLabel;
        private bool _localeSubscribed;

        public static RpgSaveSealToastDirector Instance => _instance;
        public Canvas ToastCanvas => _canvas;
        public Texture2D SealTexture => _sealTexture;
        public Texture2D TrimTexture => _trimTexture;
        public SaveSealKind CurrentKind => _currentKind;
        public string CurrentLabel => _currentLabel;
        public bool IsToastVisible => _isShowing && _canvasRoot != null && _canvasRoot.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgSaveSealToastDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgSaveSealToastDirector>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this && Application.isPlaying)
            {
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }

            if (Application.isPlaying)
            {
                _instance = this;
            }
        }

        private void OnDestroy()
        {
            CleanupVisuals();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || !_isShowing)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            StepToast(dt);
        }

        public void EnsureVisualsBuilt()
        {
            SubscribeLocalization();
            if (_canvasRoot != null)
            {
                return;
            }

            _sealTexture = BuildPixelSealTexture();
            _trimTexture = BuildPixelTrimTexture();

            _canvasRoot = new GameObject("SaveSealToastCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = ToastSortingOrder;
            _canvas.overrideSorting = true;

            var panelGo = new GameObject("SaveSealToastPanel", typeof(RectTransform), typeof(RawImage));
            panelGo.transform.SetParent(_canvasRoot.transform, false);
            _panelRect = panelGo.GetComponent<RectTransform>();
            _panelRect.anchorMin = new Vector2(1f, 1f);
            _panelRect.anchorMax = new Vector2(1f, 1f);
            _panelRect.pivot = new Vector2(1f, 1f);
            _panelRect.sizeDelta = new Vector2(LayoutToastWidth(Screen.width), ToastHeightPx);
            _panelRect.anchoredPosition = new Vector2(-RightMarginPx, -TopMarginPx);

            _backdropImage = panelGo.GetComponent<RawImage>();
            _backdropImage.color = new Color(0.08f, 0.07f, 0.09f, 0.86f);
            _backdropImage.raycastTarget = false;

            _trimTopImage = CreateTrimStrip("SaveSealTrimTop", _panelRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            _trimBottomImage = CreateTrimStrip("SaveSealTrimBottom", _panelRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));

            var sealGo = new GameObject("SaveSealPixelEmblem", typeof(RectTransform), typeof(RawImage));
            sealGo.transform.SetParent(_panelRect, false);
            var sealRect = sealGo.GetComponent<RectTransform>();
            sealRect.anchorMin = new Vector2(0f, 0.5f);
            sealRect.anchorMax = new Vector2(0f, 0.5f);
            sealRect.pivot = new Vector2(0f, 0.5f);
            sealRect.sizeDelta = new Vector2(18f, 18f);
            sealRect.anchoredPosition = new Vector2(8f, 0f);

            _sealImage = sealGo.GetComponent<RawImage>();
            _sealImage.texture = _sealTexture;
            _sealImage.color = Color.white;
            _sealImage.raycastTarget = false;

            var labelGo = new GameObject("SaveSealLabel", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(_panelRect, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(32f, 2f);
            labelRect.offsetMax = new Vector2(-8f, -2f);

            _labelText = labelGo.GetComponent<Text>();
            _labelText.font = RpgUiLocalization.ResolveUiTextFont();
            _labelText.fontSize = 13;
            _labelText.fontStyle = FontStyle.Bold;
            _labelText.alignment = TextAnchor.MiddleLeft;
            _labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _labelText.verticalOverflow = VerticalWrapMode.Overflow;
            _labelText.raycastTarget = false;

            _canvasRoot.SetActive(false);
        }

        public void ShowToast(SaveSealKind kind, string customLabel = null, float holdSeconds = 1.6f)
        {
            EnsureVisualsBuilt();
            _currentKind = kind;
            ResolveSealStyle(kind, out string defaultLabel, out Color accentColor);
            _hasCustomLabel = !string.IsNullOrWhiteSpace(customLabel);
            _currentLabel = _hasCustomLabel ? customLabel.Trim() : defaultLabel;
            _currentAccent = accentColor;
            _holdDuration = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(holdSeconds, 1.6f), 0.2f, 6.0f);
            _elapsed = 0f;
            _isShowing = true;

            _panelRect.sizeDelta = new Vector2(LayoutToastWidth(Screen.width), ToastHeightPx);
            _labelText.font = RpgUiLocalization.ResolveUiTextFont();
            _labelText.text = _currentLabel;

            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            StepToast(0f);
        }

        public void HideToast()
        {
            _isShowing = false;
            _elapsed = 0f;
            _currentLabel = string.Empty;
            _hasCustomLabel = false;
            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepToast(float deltaTime)
        {
            if (!_isShowing || _canvasRoot == null)
            {
                return;
            }

            float dt = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(deltaTime, 0f));
            _elapsed += dt;

            float totalDuration = EnterDuration + _holdDuration + ExitDuration;
            if (_elapsed >= totalDuration)
            {
                HideToast();
                return;
            }

            float alpha;
            float slideX;
            if (_elapsed < EnterDuration)
            {
                float t = Mathf.Clamp01(_elapsed / EnterDuration);
                float easeOut = 1f - (1f - t) * (1f - t);
                alpha = easeOut;
                slideX = (1f - easeOut) * SlideOffsetPx;
            }
            else if (_elapsed < EnterDuration + _holdDuration)
            {
                alpha = 1f;
                slideX = 0f;
            }
            else
            {
                float t = Mathf.Clamp01((_elapsed - EnterDuration - _holdDuration) / ExitDuration);
                alpha = 1f - t;
                slideX = t * SlideOffsetPx;
            }

            _panelRect.anchoredPosition = new Vector2(Mathf.Round(-RightMarginPx + slideX), -TopMarginPx);

            _backdropImage.color = new Color(0.08f, 0.07f, 0.09f, 0.86f * alpha);
            _trimTopImage.color = new Color(_currentAccent.r, _currentAccent.g, _currentAccent.b, alpha);
            _trimBottomImage.color = new Color(_currentAccent.r, _currentAccent.g, _currentAccent.b, 0.65f * alpha);

            float pulse = 0.84f + 0.16f * Mathf.Sin(_elapsed * 6.0f);
            _sealImage.color = new Color(
                Mathf.Clamp01(_currentAccent.r * pulse + 0.15f),
                Mathf.Clamp01(_currentAccent.g * pulse + 0.15f),
                Mathf.Clamp01(_currentAccent.b * pulse + 0.15f),
                alpha);

            Color textCol = Color.Lerp(Color.white, _currentAccent, 0.28f);
            textCol.a = alpha;
            _labelText.color = textCol;
        }

        public static void ResolveSealStyle(SaveSealKind kind, out string label, out Color accentColor)
        {
            switch (kind)
            {
                case SaveSealKind.Saving:
                    label = RpgUiLocalization.Get("fx.save_seal.saving");
                    accentColor = new Color(0.96f, 0.80f, 0.42f, 1f);
                    break;

                case SaveSealKind.Checkpoint:
                    label = RpgUiLocalization.Get("fx.save_seal.checkpoint");
                    accentColor = new Color(0.56f, 0.88f, 0.96f, 1f);
                    break;

                default:
                    label = RpgUiLocalization.Get("fx.save_seal.saved");
                    accentColor = new Color(0.50f, 0.90f, 0.62f, 1f);
                    break;
            }
        }

        public static float LayoutToastWidth(float screenWidth)
        {
            float safeScreen = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(screenWidth, 320f));
            if (safeScreen <= 0f)
            {
                return 144f;
            }

            return Mathf.Clamp(Mathf.Round(safeScreen - 160f), 124f, 168f);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _isShowing = false;
            _elapsed = 0f;
            _currentLabel = string.Empty;
            _hasCustomLabel = false;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _panelRect = null;
                _backdropImage = null;
                _trimTopImage = null;
                _trimBottomImage = null;
                _sealImage = null;
                _labelText = null;
            }

            if (_sealTexture != null)
            {
                RpgPresentationMath.DestroySafe(_sealTexture);
                _sealTexture = null;
            }

            if (_trimTexture != null)
            {
                RpgPresentationMath.DestroySafe(_trimTexture);
                _trimTexture = null;
            }
        }

        private void SubscribeLocalization()
        {
            if (_localeSubscribed)
            {
                return;
            }

            RpgUiLocalization.Changed += HandleLocaleChanged;
            _localeSubscribed = true;
        }

        private void UnsubscribeLocalization()
        {
            if (!_localeSubscribed)
            {
                return;
            }

            RpgUiLocalization.Changed -= HandleLocaleChanged;
            _localeSubscribed = false;
        }

        private void HandleLocaleChanged()
        {
            if (_labelText == null)
            {
                return;
            }

            _labelText.font = RpgUiLocalization.ResolveUiTextFont();
            if (!_isShowing)
            {
                return;
            }

            if (!_hasCustomLabel)
            {
                ResolveSealStyle(_currentKind, out string defaultLabel, out _);
                _currentLabel = defaultLabel;
                _labelText.text = _currentLabel;
            }
        }

        private RawImage CreateTrimStrip(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = new Vector2(0f, 2f);
            rect.anchoredPosition = Vector2.zero;

            var img = go.GetComponent<RawImage>();
            img.texture = _trimTexture;
            img.raycastTarget = false;
            return img;
        }

        private static Texture2D BuildPixelSealTexture()
        {
            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSaveSeal_PixelEmblem"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color rim = new Color(0.22f, 0.14f, 0.08f, 0.96f);
            Color body = new Color(0.96f, 0.88f, 0.72f, 1f);
            Color core = new Color(1.00f, 0.98f, 0.90f, 1f);

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Abs(x - 4);
                    int dy = Mathf.Abs(y - 4);
                    int distSq = dx * dx + dy * dy;
                    if (distSq > 16)
                    {
                        pixels[y * size + x] = clear;
                    }
                    else if (distSq >= 12)
                    {
                        pixels[y * size + x] = rim;
                    }
                    else if (dx == 0 || dy == 0)
                    {
                        pixels[y * size + x] = core;
                    }
                    else
                    {
                        pixels[y * size + x] = body;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildPixelTrimTexture()
        {
            const int width = 16;
            const int height = 2;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSaveSeal_PixelTrim"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float edge = (x == 0 || x == width - 1) ? 0.30f : 1.0f;
                    float row = y == 1 ? 1.0f : 0.68f;
                    pixels[y * width + x] = new Color(1f, 1f, 1f, edge * row);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }
    }
}
