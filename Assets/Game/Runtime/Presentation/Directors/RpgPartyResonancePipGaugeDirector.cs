using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Non-blocking ink-and-brass pixel-art party resonance pip gauge director.
    /// Renders up to 5 point-filtered 9x9 crystal pips with gain/spend pulse,
    /// full-charge harmonic glow, single-language caption, and 320x800 portrait clamp;
    /// stays completely inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgPartyResonancePipGaugeDirector : MonoBehaviour
    {
        private const int GaugeSortingOrder = 156;
        private const int MaxPipSlots = 5;
        private const float DefaultGaugeWidth = 148f;
        private const float GaugeHeight = 32f;
        private const float LeftOffsetPx = 12f;
        private const float TopOffsetPx = 12f;
        private const float PulseDuration = 0.48f;

        private static readonly Color BackdropColor = new Color(0.06f, 0.07f, 0.11f, 0.86f);
        private static readonly Color BrassTrimColor = new Color(0.86f, 0.74f, 0.44f, 0.96f);
        private static readonly Color FullChargeTrimColor = new Color(0.98f, 0.90f, 0.56f, 1f);
        private static readonly Color EmptySocketColor = new Color(0.46f, 0.50f, 0.56f, 0.76f);
        private static readonly Color LitPipColor = new Color(0.54f, 0.88f, 0.74f, 1f);
        private static readonly Color FullPipColor = new Color(0.98f, 0.88f, 0.52f, 1f);
        private static readonly Color CaptionTextColor = new Color(0.95f, 0.92f, 0.82f, 0.98f);

        private static RpgPartyResonancePipGaugeDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _gaugeRect;
        private RawImage _trimRuleImage;
        private Text _captionLabel;
        private RawImage[] _pipImages;
        private Texture2D _emptyPipTexture;
        private Texture2D _litPipTexture;

        private int _currentPips;
        private int _maxPips = MaxPipSlots;
        private float _pulseRemaining;
        private float _elapsed;
        private string _appliedLanguage = string.Empty;
        private bool _localeSubscribed;
        private float _lastViewportWidth;
        private bool _hasInitialized;
        private bool _isVisible;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static RpgPartyResonancePipGaugeDirector Instance
        {
            get
            {
                if (_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return _instance;
            }
        }
        public Canvas GaugeCanvas => _canvas;
        public RectTransform GaugeRect => _gaugeRect;
        public Texture2D EmptyPipTexture => _emptyPipTexture;
        public Texture2D LitPipTexture => _litPipTexture;
        public bool IsGaugeVisible => _isVisible && _canvasRoot != null && _canvasRoot.activeSelf;
        public int CurrentPips => _currentPips;
        public int MaxPips => _maxPips;
        public int TotalPipCount => _pipImages != null ? _pipImages.Length : 0;
        public bool IsResonanceFull => _maxPips > 0 && _currentPips >= _maxPips;
        public float ChangePulseRatio => PulseDuration > 0f ? Mathf.Clamp01(_pulseRemaining / PulseDuration) : 0f;
        public string CaptionLabelText => _captionLabel != null ? _captionLabel.text : string.Empty;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgPartyResonancePipGaugeDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgPartyResonancePipGaugeDirector>();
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
            if (!Application.isPlaying || !_isVisible)
            {
                return;
            }

            StepGauge(Time.unscaledDeltaTime, Screen.width);
        }

        public void ShowGauge(int currentPips, int maxPips = MaxPipSlots, float viewportWidth = 0f)
        {
            EnsureVisualsBuilt();

            int clampedMax = Mathf.Clamp(maxPips, 1, MaxPipSlots);
            int clampedCurrent = Mathf.Clamp(currentPips, 0, clampedMax);
            bool changed = _hasInitialized && (clampedCurrent != _currentPips || clampedMax != _maxPips);

            _maxPips = clampedMax;
            _currentPips = clampedCurrent;
            _hasInitialized = true;
            _isVisible = true;

            if (changed)
            {
                _pulseRemaining = PulseDuration;
            }

            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            float sanitizedWidth = RpgPresentationMath.SanitizeFinite(viewportWidth, 0f);
            if (sanitizedWidth > 0f)
            {
                _lastViewportWidth = sanitizedWidth;
            }
            else if (_lastViewportWidth <= 0f)
            {
                _lastViewportWidth = Screen.width;
            }

            ApplyVisualState(_lastViewportWidth);
        }

        public void HideGauge()
        {
            _isVisible = false;
            _pulseRemaining = 0f;
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
            }

            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepGauge(float deltaTime, float viewportWidth)
        {
            if (!_isVisible)
            {
                return;
            }

            float sanitizedWidth = RpgPresentationMath.SanitizeFinite(viewportWidth, 0f);
            if (sanitizedWidth > 0f)
            {
                _lastViewportWidth = sanitizedWidth;
            }

            float dt = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            _elapsed += dt;
            if (_pulseRemaining > 0f)
            {
                _pulseRemaining = Mathf.Max(0f, _pulseRemaining - dt);
            }

            ApplyVisualState(sanitizedWidth > 0f ? sanitizedWidth : _lastViewportWidth);
        }

        public static string ResolveCaption()
        {
            return RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "共鸣" : "RESONANCE";
        }

        public static float LayoutGaugeWidth(float screenWidth)
        {
            float safeScreen = RpgPresentationMath.SanitizeFinite(screenWidth, 320f);
            if (safeScreen <= 0f)
            {
                return DefaultGaugeWidth;
            }

            float maxAllowed = Mathf.Max(116f, safeScreen * 0.46f);
            return Mathf.Min(DefaultGaugeWidth, maxAllowed);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _isVisible = false;
            _hasInitialized = false;
            _currentPips = 0;
            _pulseRemaining = 0f;
            _elapsed = 0f;
            _appliedLanguage = string.Empty;
            _lastViewportWidth = 0f;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _gaugeRect = null;
                _trimRuleImage = null;
                _captionLabel = null;
                _pipImages = null;
            }

            if (_emptyPipTexture != null)
            {
                RpgPresentationMath.DestroySafe(_emptyPipTexture);
                _emptyPipTexture = null;
            }

            if (_litPipTexture != null)
            {
                RpgPresentationMath.DestroySafe(_litPipTexture);
                _litPipTexture = null;
            }
        }

        private void EnsureVisualsBuilt()
        {
            SubscribeLocalization();
            if (_canvasRoot != null)
            {
                return;
            }

            _emptyPipTexture = BuildPipTexture(lit: false);
            _litPipTexture = BuildPipTexture(lit: true);

            _canvasRoot = new GameObject("PartyResonancePipGaugeCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = GaugeSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var gaugeGo = new GameObject("PartyResonanceGaugeRoot", typeof(RectTransform), typeof(RawImage));
            gaugeGo.transform.SetParent(_canvasRoot.transform, false);
            _gaugeRect = gaugeGo.GetComponent<RectTransform>();
            _gaugeRect.anchorMin = new Vector2(0f, 1f);
            _gaugeRect.anchorMax = new Vector2(0f, 1f);
            _gaugeRect.pivot = new Vector2(0f, 1f);
            _gaugeRect.sizeDelta = new Vector2(LayoutGaugeWidth(Screen.width), GaugeHeight);
            _gaugeRect.anchoredPosition = new Vector2(LeftOffsetPx, -TopOffsetPx);

            var bg = gaugeGo.GetComponent<RawImage>();
            bg.color = BackdropColor;
            bg.raycastTarget = false;

            var trimGo = new GameObject("BottomTrimRule", typeof(RectTransform), typeof(RawImage));
            trimGo.transform.SetParent(gaugeGo.transform, false);
            var trimRect = trimGo.GetComponent<RectTransform>();
            trimRect.anchorMin = new Vector2(0f, 0f);
            trimRect.anchorMax = new Vector2(1f, 0f);
            trimRect.pivot = new Vector2(0.5f, 0f);
            trimRect.sizeDelta = new Vector2(0f, 2f);
            trimRect.anchoredPosition = Vector2.zero;
            _trimRuleImage = trimGo.GetComponent<RawImage>();
            _trimRuleImage.color = BrassTrimColor;
            _trimRuleImage.raycastTarget = false;

            Font font = RpgUiLocalization.ResolveUiTextFont();
            var captionGo = new GameObject("ResonanceCaption", typeof(RectTransform), typeof(Text));
            captionGo.transform.SetParent(gaugeGo.transform, false);
            var captionRect = captionGo.GetComponent<RectTransform>();
            captionRect.anchorMin = new Vector2(0f, 0.56f);
            captionRect.anchorMax = new Vector2(1f, 1f);
            captionRect.offsetMin = new Vector2(8f, 0f);
            captionRect.offsetMax = new Vector2(-8f, -2f);
            _captionLabel = captionGo.GetComponent<Text>();
            _captionLabel.font = font;
            _captionLabel.fontSize = 9;
            _captionLabel.fontStyle = FontStyle.Bold;
            _captionLabel.color = CaptionTextColor;
            _captionLabel.alignment = TextAnchor.LowerLeft;
            _captionLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _captionLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _captionLabel.raycastTarget = false;

            _pipImages = new RawImage[MaxPipSlots];
            for (int i = 0; i < MaxPipSlots; i++)
            {
                var pipGo = new GameObject("ResonancePip_" + i, typeof(RectTransform), typeof(RawImage));
                pipGo.transform.SetParent(gaugeGo.transform, false);
                var rect = pipGo.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(0f, 0f);
                rect.pivot = new Vector2(0f, 0f);
                rect.sizeDelta = new Vector2(12f, 12f);
                rect.anchoredPosition = new Vector2(8f + (i * 16f), 5f);

                var img = pipGo.GetComponent<RawImage>();
                img.texture = _emptyPipTexture;
                img.color = EmptySocketColor;
                img.raycastTarget = false;
                _pipImages[i] = img;
            }

            _canvasRoot.SetActive(false);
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
            if (_canvasRoot == null || _captionLabel == null)
            {
                return;
            }

            if (!_isVisible)
            {
                _appliedLanguage = RpgUiLocalization.Language;
                _captionLabel.font = RpgUiLocalization.ResolveUiTextFont();
                return;
            }

            ApplyVisualState(_lastViewportWidth > 0f ? _lastViewportWidth : Screen.width);
        }

        private void ApplyVisualState(float viewportWidth)
        {
            _gaugeRect.sizeDelta = new Vector2(LayoutGaugeWidth(viewportWidth), GaugeHeight);

            float pulse = ChangePulseRatio;
            float fullShimmer = IsResonanceFull ? (0.5f + (Mathf.Sin(_elapsed * 6.4f) * 0.5f)) : 0f;
            float scale = 1f + (pulse * 0.06f);
            _gaugeRect.localScale = new Vector3(scale, scale, 1f);
            _canvasGroup.alpha = 1f;

            _trimRuleImage.color = IsResonanceFull
                ? Color.Lerp(BrassTrimColor, FullChargeTrimColor, fullShimmer)
                : BrassTrimColor;

            if (!string.Equals(_appliedLanguage, RpgUiLocalization.Language, StringComparison.Ordinal))
            {
                _appliedLanguage = RpgUiLocalization.Language;
                _captionLabel.font = RpgUiLocalization.ResolveUiTextFont();
            }

            _captionLabel.text = ResolveCaption();

            if (_pipImages == null)
            {
                return;
            }

            Color activePipColor = IsResonanceFull
                ? Color.Lerp(LitPipColor, FullPipColor, 0.65f + (fullShimmer * 0.35f))
                : Color.Lerp(LitPipColor, Color.white, pulse * 0.35f);

            for (int i = 0; i < _pipImages.Length; i++)
            {
                bool inRange = i < _maxPips;
                _pipImages[i].gameObject.SetActive(inRange);
                if (!inRange)
                {
                    continue;
                }

                bool lit = i < _currentPips;
                _pipImages[i].texture = lit ? _litPipTexture : _emptyPipTexture;
                _pipImages[i].color = lit ? activePipColor : EmptySocketColor;
            }
        }

        private static Texture2D BuildPipTexture(bool lit)
        {
            string[] rows = lit
                ? new[]
                {
                    "....#....",
                    "...#O#...",
                    "..#oOo#..",
                    ".#oOOOo#.",
                    "#oOOOOOo#",
                    ".#oOOOo#.",
                    "..#oOo#..",
                    "...#O#...",
                    "....#...."
                }
                : new[]
                {
                    "....#....",
                    "...#o#...",
                    "..#o.o#..",
                    ".#o...o#.",
                    "#o.....o#",
                    ".#o...o#.",
                    "..#o.o#..",
                    "...#o#...",
                    "....#...."
                };

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = lit ? "RpgResonancePipLit" : "RpgResonancePipEmpty",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.12f, 0.10f, 0.08f, 0.96f);
            Color rim = new Color(0.88f, 0.86f, 0.80f, 0.90f);
            Color core = Color.white;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    pixels[(y * size) + x] = c == 'O' ? core : (c == 'o' ? rim : (c == '#' ? outline : clear));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }
    }
}
