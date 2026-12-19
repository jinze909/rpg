using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum BattleResolutionKind
    {
        Victory,
        ObjectiveResolved,
        Retreat
    }

    /// <summary>
    /// Non-blocking pixel-art battle resolution banner director for victory,
    /// non-violent objective resolution, and tactical retreat outcomes.
    /// Renders an ink-framed ribbon with a 9x9 point-filtered crest, twin trim rules,
    /// and a subtle shimmer sweep; stays completely inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgBattleResolutionBannerDirector : MonoBehaviour
    {
        private const int BannerSortingOrder = 166;
        private const float DefaultBannerWidth = 284f;
        private const float BannerHeight = 62f;
        private const float TopOffsetPx = 68f;
        private const float DefaultDuration = 2.2f;
        private const float UnfurlDuration = 0.24f;
        private const float ShimmerDuration = 0.65f;
        private const float FadeOutDuration = 0.34f;

        private static readonly Color BackdropColor = new Color(0.06f, 0.07f, 0.11f, 0.88f);
        private static readonly Color VictoryAccentColor = new Color(0.93f, 0.78f, 0.42f, 0.98f);
        private static readonly Color ObjectiveAccentColor = new Color(0.52f, 0.84f, 0.74f, 0.98f);
        private static readonly Color RetreatAccentColor = new Color(0.68f, 0.76f, 0.86f, 0.96f);
        private static readonly Color TitleTextColor = new Color(0.98f, 0.95f, 0.86f, 1f);
        private static readonly Color SubtitleTextColor = new Color(0.84f, 0.86f, 0.88f, 0.94f);

        private static RpgBattleResolutionBannerDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _bannerRect;
        private RectTransform _topRuleRect;
        private RectTransform _bottomRuleRect;
        private RectTransform _shimmerRect;
        private RawImage _topRuleImage;
        private RawImage _bottomRuleImage;
        private RawImage _shimmerImage;
        private RawImage _crestImage;
        private Text _titleLabel;
        private Text _subtitleLabel;
        private Texture2D _crestTexture;

        private BattleResolutionKind _currentKind = BattleResolutionKind.Victory;
        private string _customTitleText = string.Empty;
        private string _customSubtitleText = string.Empty;
        private string _appliedLanguage = string.Empty;
        private bool _localeSubscribed;
        private float _lastViewportWidth;
        private float _elapsed;
        private float _duration;
        private float _unfurlRatio;
        private float _shimmerProgress;
        private bool _isShowing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static RpgBattleResolutionBannerDirector Instance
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
        public Canvas BannerCanvas => _canvas;
        public RectTransform BannerRect => _bannerRect;
        public Texture2D CrestTexture => _crestTexture;
        public bool IsBannerVisible => _isShowing && _canvasRoot != null && _canvasRoot.activeSelf;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public float UnfurlRatio => _unfurlRatio;
        public float ShimmerProgress => _shimmerProgress;
        public Color CurrentAccentColor => _crestImage != null ? _crestImage.color : Color.clear;
        public string TitleLabelText => _titleLabel != null ? _titleLabel.text : string.Empty;
        public string SubtitleLabelText => _subtitleLabel != null ? _subtitleLabel.text : string.Empty;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgBattleResolutionBannerDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgBattleResolutionBannerDirector>();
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

            StepBanner(Time.unscaledDeltaTime, Screen.width);
        }

        public void ShowResolution(
            BattleResolutionKind kind,
            string customTitle = null,
            string customSubtitle = null,
            float durationSeconds = DefaultDuration)
        {
            EnsureVisualsBuilt();

            _currentKind = kind;
            _customTitleText = string.IsNullOrWhiteSpace(customTitle) ? string.Empty : customTitle.Trim();
            _customSubtitleText = string.IsNullOrWhiteSpace(customSubtitle) ? string.Empty : customSubtitle.Trim();
            _duration = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(durationSeconds, DefaultDuration), 0.75f, 6.0f);
            _elapsed = 0f;
            _unfurlRatio = 0f;
            _shimmerProgress = 0f;
            _isShowing = true;
            _lastViewportWidth = Screen.width;

            ApplyPalette(kind);
            RefreshText(_lastViewportWidth);
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            ApplyMotion(0f, _lastViewportWidth);
        }

        public void DismissBanner()
        {
            _isShowing = false;
            _elapsed = 0f;
            _unfurlRatio = 0f;
            _shimmerProgress = 0f;
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
            }

            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepBanner(float deltaTime, float viewportWidth)
        {
            if (!_isShowing)
            {
                return;
            }

            _lastViewportWidth = viewportWidth;
            float dt = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            _elapsed += dt;

            if (!string.Equals(_appliedLanguage, RpgUiLocalization.Language, StringComparison.Ordinal))
            {
                RefreshText(viewportWidth);
            }

            if (_elapsed >= _duration)
            {
                DismissBanner();
                return;
            }

            ApplyMotion(_elapsed, viewportWidth);
        }

        public static Color ResolveAccentColor(BattleResolutionKind kind)
        {
            switch (kind)
            {
                case BattleResolutionKind.ObjectiveResolved:
                    return ObjectiveAccentColor;

                case BattleResolutionKind.Retreat:
                    return RetreatAccentColor;

                default:
                    return VictoryAccentColor;
            }
        }

        public static void ResolveResolutionCopy(
            BattleResolutionKind kind,
            out string titleText,
            out string subtitleText)
        {
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            switch (kind)
            {
                case BattleResolutionKind.ObjectiveResolved:
                    titleText = chinese ? "局势平息" : "TRUCE SECURED";
                    subtitleText = chinese ? "以理止戈" : "Resolved Without Bloodshed";
                    break;

                case BattleResolutionKind.Retreat:
                    titleText = chinese ? "安全撤离" : "RETREATED";
                    subtitleText = chinese ? "暂避锋芒" : "Disengaged Safely";
                    break;

                default:
                    titleText = chinese ? "战局已定" : "VICTORY";
                    subtitleText = chinese ? "压制成功" : "Encounter Cleared";
                    break;
            }
        }

        public static float LayoutBannerWidth(float screenWidth)
        {
            float safeScreen = RpgPresentationMath.SanitizeFinite(screenWidth, 320f);
            if (safeScreen <= 0f)
            {
                return DefaultBannerWidth;
            }

            float maxAllowed = Mathf.Max(184f, safeScreen - 24f);
            return Mathf.Min(DefaultBannerWidth, maxAllowed);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _isShowing = false;
            _unfurlRatio = 0f;
            _shimmerProgress = 0f;
            _appliedLanguage = string.Empty;
            _lastViewportWidth = 0f;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _bannerRect = null;
                _topRuleRect = null;
                _bottomRuleRect = null;
                _shimmerRect = null;
                _topRuleImage = null;
                _bottomRuleImage = null;
                _shimmerImage = null;
                _crestImage = null;
                _titleLabel = null;
                _subtitleLabel = null;
            }

            if (_crestTexture != null)
            {
                RpgPresentationMath.DestroySafe(_crestTexture);
                _crestTexture = null;
            }
        }

        private void EnsureVisualsBuilt()
        {
            SubscribeLocalization();
            if (_canvasRoot != null)
            {
                return;
            }

            _crestTexture = BuildResolutionCrestTexture();

            _canvasRoot = new GameObject("BattleResolutionBannerCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = BannerSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var bannerGo = new GameObject("BattleResolutionBannerRoot", typeof(RectTransform), typeof(RawImage));
            bannerGo.transform.SetParent(_canvasRoot.transform, false);
            _bannerRect = bannerGo.GetComponent<RectTransform>();
            _bannerRect.anchorMin = new Vector2(0.5f, 1f);
            _bannerRect.anchorMax = new Vector2(0.5f, 1f);
            _bannerRect.pivot = new Vector2(0.5f, 1f);
            _bannerRect.sizeDelta = new Vector2(LayoutBannerWidth(Screen.width), BannerHeight);
            _bannerRect.anchoredPosition = new Vector2(0f, -TopOffsetPx);

            var bg = bannerGo.GetComponent<RawImage>();
            bg.color = BackdropColor;
            bg.raycastTarget = false;

            _topRuleRect = CreateTrimRule(bannerGo.transform, "TopTrimRule", anchorTop: true, out _topRuleImage);
            _bottomRuleRect = CreateTrimRule(bannerGo.transform, "BottomTrimRule", anchorTop: false, out _bottomRuleImage);

            var shimmerGo = new GameObject("ShimmerSweep", typeof(RectTransform), typeof(RawImage));
            shimmerGo.transform.SetParent(bannerGo.transform, false);
            _shimmerRect = shimmerGo.GetComponent<RectTransform>();
            _shimmerRect.anchorMin = new Vector2(0f, 0.5f);
            _shimmerRect.anchorMax = new Vector2(0f, 0.5f);
            _shimmerRect.pivot = new Vector2(0.5f, 0.5f);
            _shimmerRect.sizeDelta = new Vector2(22f, BannerHeight - 6f);
            _shimmerRect.anchoredPosition = Vector2.zero;
            _shimmerImage = shimmerGo.GetComponent<RawImage>();
            _shimmerImage.color = new Color(1f, 1f, 1f, 0f);
            _shimmerImage.raycastTarget = false;

            var crestGo = new GameObject("ResolutionCrest", typeof(RectTransform), typeof(RawImage));
            crestGo.transform.SetParent(bannerGo.transform, false);
            var crestRect = crestGo.GetComponent<RectTransform>();
            crestRect.anchorMin = new Vector2(0f, 0.5f);
            crestRect.anchorMax = new Vector2(0f, 0.5f);
            crestRect.pivot = new Vector2(0f, 0.5f);
            crestRect.sizeDelta = new Vector2(18f, 18f);
            crestRect.anchoredPosition = new Vector2(14f, 0f);
            _crestImage = crestGo.GetComponent<RawImage>();
            _crestImage.texture = _crestTexture;
            _crestImage.color = VictoryAccentColor;
            _crestImage.raycastTarget = false;

            Font font = RpgUiLocalization.ResolveUiTextFont();

            var titleGo = new GameObject("ResolutionTitleLabel", typeof(RectTransform), typeof(Text));
            titleGo.transform.SetParent(bannerGo.transform, false);
            var titleRect = titleGo.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 0.45f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.offsetMin = new Vector2(40f, 0f);
            titleRect.offsetMax = new Vector2(-14f, -6f);
            _titleLabel = titleGo.GetComponent<Text>();
            _titleLabel.font = font;
            _titleLabel.fontSize = 15;
            _titleLabel.fontStyle = FontStyle.Bold;
            _titleLabel.color = TitleTextColor;
            _titleLabel.alignment = TextAnchor.LowerLeft;
            _titleLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _titleLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _titleLabel.raycastTarget = false;

            var subtitleGo = new GameObject("ResolutionSubtitleLabel", typeof(RectTransform), typeof(Text));
            subtitleGo.transform.SetParent(bannerGo.transform, false);
            var subtitleRect = subtitleGo.GetComponent<RectTransform>();
            subtitleRect.anchorMin = new Vector2(0f, 0f);
            subtitleRect.anchorMax = new Vector2(1f, 0.45f);
            subtitleRect.offsetMin = new Vector2(40f, 6f);
            subtitleRect.offsetMax = new Vector2(-14f, 0f);
            _subtitleLabel = subtitleGo.GetComponent<Text>();
            _subtitleLabel.font = font;
            _subtitleLabel.fontSize = 10;
            _subtitleLabel.fontStyle = FontStyle.Normal;
            _subtitleLabel.color = SubtitleTextColor;
            _subtitleLabel.alignment = TextAnchor.UpperLeft;
            _subtitleLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _subtitleLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _subtitleLabel.raycastTarget = false;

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
            if (_canvasRoot == null || _titleLabel == null || _subtitleLabel == null)
            {
                return;
            }

            if (!_isShowing)
            {
                _appliedLanguage = RpgUiLocalization.Language;
                Font font = RpgUiLocalization.ResolveUiTextFont();
                _titleLabel.font = font;
                _subtitleLabel.font = font;
                return;
            }

            RefreshText(_lastViewportWidth > 0f ? _lastViewportWidth : Screen.width);
        }

        private void ApplyPalette(BattleResolutionKind kind)
        {
            Color accent = ResolveAccentColor(kind);
            if (_crestImage != null)
            {
                _crestImage.color = accent;
            }

            if (_topRuleImage != null)
            {
                _topRuleImage.color = accent;
            }

            if (_bottomRuleImage != null)
            {
                _bottomRuleImage.color = accent;
            }
        }

        private void RefreshText(float viewportWidth)
        {
            _appliedLanguage = RpgUiLocalization.Language;
            ResolveResolutionCopy(_currentKind, out string defaultTitle, out string defaultSubtitle);

            Font font = RpgUiLocalization.ResolveUiTextFont();
            _bannerRect.sizeDelta = new Vector2(LayoutBannerWidth(viewportWidth), BannerHeight);
            _titleLabel.font = font;
            _titleLabel.text = string.IsNullOrEmpty(_customTitleText) ? defaultTitle : _customTitleText;
            _subtitleLabel.font = font;
            _subtitleLabel.text = string.IsNullOrEmpty(_customSubtitleText) ? defaultSubtitle : _customSubtitleText;
        }

        private void ApplyMotion(float elapsed, float viewportWidth)
        {
            float width = LayoutBannerWidth(viewportWidth);
            _bannerRect.sizeDelta = new Vector2(width, BannerHeight);

            float enterT = UnfurlDuration > 0f ? Mathf.Clamp01(elapsed / UnfurlDuration) : 1f;
            float easedEnter = 1f - ((1f - enterT) * (1f - enterT));
            float remaining = Mathf.Max(0f, _duration - elapsed);
            float exitAlpha = remaining < FadeOutDuration ? Mathf.Clamp01(remaining / FadeOutDuration) : 1f;

            _unfurlRatio = easedEnter;
            _canvasGroup.alpha = Mathf.Min(easedEnter, exitAlpha);

            float ruleWidth = width * _unfurlRatio;
            if (_topRuleRect != null)
            {
                _topRuleRect.sizeDelta = new Vector2(ruleWidth, 2f);
            }

            if (_bottomRuleRect != null)
            {
                _bottomRuleRect.sizeDelta = new Vector2(ruleWidth, 2f);
            }

            float shimmerT = ShimmerDuration > 0f ? Mathf.Clamp01(elapsed / ShimmerDuration) : 1f;
            _shimmerProgress = shimmerT;
            if (_shimmerRect != null && _shimmerImage != null)
            {
                float x = Mathf.Lerp(12f, Mathf.Max(12f, width - 12f), shimmerT);
                _shimmerRect.anchoredPosition = new Vector2(x, 0f);
                float shimmerAlpha = Mathf.Sin(shimmerT * Mathf.PI) * 0.18f;
                Color accent = ResolveAccentColor(_currentKind);
                _shimmerImage.color = new Color(accent.r, accent.g, accent.b, shimmerAlpha);
            }
        }

        private static RectTransform CreateTrimRule(
            Transform parent,
            string name,
            bool anchorTop,
            out RawImage image)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            float yAnchor = anchorTop ? 1f : 0f;
            rect.anchorMin = new Vector2(0.5f, yAnchor);
            rect.anchorMax = new Vector2(0.5f, yAnchor);
            rect.pivot = new Vector2(0.5f, yAnchor);
            rect.sizeDelta = new Vector2(0f, 2f);
            rect.anchoredPosition = Vector2.zero;

            image = go.GetComponent<RawImage>();
            image.color = VictoryAccentColor;
            image.raycastTarget = false;
            return rect;
        }

        private static Texture2D BuildResolutionCrestTexture()
        {
            string[] rows =
            {
                "...###...",
                "..#oOo#..",
                ".#oOOOo#.",
                "#oO###Oo#",
                "#OO#O#OO#",
                "#oO###Oo#",
                ".#oOOOo#.",
                "..#oOo#..",
                "...###..."
            };

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgBattleResolutionCrest",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.14f, 0.11f, 0.08f, 0.96f);
            Color fill = new Color(0.92f, 0.90f, 0.84f, 1f);
            Color core = Color.white;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    pixels[(y * size) + x] = c == 'O' ? core : (c == 'o' ? fill : (c == '#' ? outline : clear));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }
    }
}
