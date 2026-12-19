using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum ChapterTitleCardKind
    {
        PrologueReturnTide,
        LinchaoHarbor,
        BellridgeEchoWell,
        BrokenBridgeArchive,
        SouthernMineCamp
    }

    /// <summary>
    /// Non-blocking ink-and-brass pixel-art chapter / act title card director.
    /// Unfurls twin brass hairlines with a 9x9 point-filtered seal emblem and localized act/title
    /// typography at upper-center, clamps cleanly for 320x800 portrait viewports, and stays
    /// completely inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgChapterTitleCardDirector : MonoBehaviour
    {
        private const int CardSortingOrder = 172;
        private const float DefaultCardWidth = 280f;
        private const float CardHeight = 64f;
        private const float TopOffsetPx = 54f;
        private const float DefaultDuration = 2.4f;
        private const float UnfurlDuration = 0.28f;
        private const float FadeOutDuration = 0.36f;

        private static readonly Color BackdropColor = new Color(0.06f, 0.07f, 0.11f, 0.86f);
        private static readonly Color BrassRuleColor = new Color(0.86f, 0.74f, 0.44f, 0.96f);
        private static readonly Color ActTextColor = new Color(0.88f, 0.78f, 0.52f, 0.96f);
        private static readonly Color TitleTextColor = new Color(0.97f, 0.94f, 0.84f, 1f);

        private static RpgChapterTitleCardDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _cardRect;
        private RectTransform _topRuleRect;
        private RectTransform _bottomRuleRect;
        private RawImage _sealImage;
        private Text _actLabel;
        private Text _titleLabel;
        private Texture2D _sealTexture;

        private ChapterTitleCardKind _currentKind = ChapterTitleCardKind.PrologueReturnTide;
        private string _customActText = string.Empty;
        private string _customTitleText = string.Empty;
        private string _appliedLanguage = string.Empty;
        private bool _localeSubscribed;
        private float _lastViewportWidth;
        private float _elapsed;
        private float _duration;
        private float _ruleUnfurlRatio;
        private bool _isShowing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static RpgChapterTitleCardDirector Instance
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
        public Canvas CardCanvas => _canvas;
        public RectTransform CardRect => _cardRect;
        public Texture2D SealTexture => _sealTexture;
        public bool IsCardVisible => _isShowing && _canvasRoot != null && _canvasRoot.activeSelf;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public float RuleUnfurlRatio => _ruleUnfurlRatio;
        public string ActLabelText => _actLabel != null ? _actLabel.text : string.Empty;
        public string TitleLabelText => _titleLabel != null ? _titleLabel.text : string.Empty;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgChapterTitleCardDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgChapterTitleCardDirector>();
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

            StepCard(Time.unscaledDeltaTime, Screen.width);
        }

        public void ShowChapterCard(
            ChapterTitleCardKind kind,
            string customActLabel = null,
            string customTitleLabel = null,
            float durationSeconds = DefaultDuration)
        {
            EnsureVisualsBuilt();

            _currentKind = kind;
            _customActText = string.IsNullOrWhiteSpace(customActLabel) ? string.Empty : customActLabel.Trim();
            _customTitleText = string.IsNullOrWhiteSpace(customTitleLabel) ? string.Empty : customTitleLabel.Trim();
            _duration = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(durationSeconds, DefaultDuration), 0.75f, 6.0f);
            _elapsed = 0f;
            _isShowing = true;
            _lastViewportWidth = Screen.width;

            RefreshText(_lastViewportWidth);
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            ApplyMotion(0f, _lastViewportWidth);
        }

        public void DismissCard()
        {
            _isShowing = false;
            _elapsed = 0f;
            _ruleUnfurlRatio = 0f;
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
            }

            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepCard(float deltaTime, float viewportWidth)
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
                DismissCard();
                return;
            }

            ApplyMotion(_elapsed, viewportWidth);
        }

        public static void ResolveChapterCopy(ChapterTitleCardKind kind, out string actText, out string titleText)
        {
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            switch (kind)
            {
                case ChapterTitleCardKind.LinchaoHarbor:
                    actText = chinese ? "序幕" : "ACT I";
                    titleText = chinese ? "临潮渡口" : "Linchao Harbor";
                    break;

                case ChapterTitleCardKind.BellridgeEchoWell:
                    actText = chinese ? "第一章" : "CHAPTER I";
                    titleText = chinese ? "钟岭声井" : "Bellridge Echo Well";
                    break;

                case ChapterTitleCardKind.BrokenBridgeArchive:
                    actText = chinese ? "第二章" : "CHAPTER II";
                    titleText = chinese ? "断桥旧档" : "Broken Bridge Archive";
                    break;

                case ChapterTitleCardKind.SouthernMineCamp:
                    actText = chinese ? "第六章" : "CHAPTER VI";
                    titleText = chinese ? "山南矿营" : "Southern Mine Camp";
                    break;

                default:
                    actText = chinese ? "序章" : "PROLOGUE";
                    titleText = chinese ? "归潮" : "The Return Tide";
                    break;
            }
        }

        public static float LayoutCardWidth(float screenWidth)
        {
            float safeScreen = RpgPresentationMath.SanitizeFinite(screenWidth, 320f);
            if (safeScreen <= 0f)
            {
                return DefaultCardWidth;
            }

            float maxAllowed = Mathf.Max(180f, safeScreen - 24f);
            return Mathf.Min(DefaultCardWidth, maxAllowed);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _isShowing = false;
            _ruleUnfurlRatio = 0f;
            _appliedLanguage = string.Empty;
            _lastViewportWidth = 0f;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _cardRect = null;
                _topRuleRect = null;
                _bottomRuleRect = null;
                _sealImage = null;
                _actLabel = null;
                _titleLabel = null;
            }

            if (_sealTexture != null)
            {
                RpgPresentationMath.DestroySafe(_sealTexture);
                _sealTexture = null;
            }
        }

        private void EnsureVisualsBuilt()
        {
            SubscribeLocalization();
            if (_canvasRoot != null)
            {
                return;
            }

            _sealTexture = BuildBrassSealTexture();

            _canvasRoot = new GameObject("ChapterTitleCardCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = CardSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var cardGo = new GameObject("ChapterCardRoot", typeof(RectTransform), typeof(RawImage));
            cardGo.transform.SetParent(_canvasRoot.transform, false);
            _cardRect = cardGo.GetComponent<RectTransform>();
            _cardRect.anchorMin = new Vector2(0.5f, 1f);
            _cardRect.anchorMax = new Vector2(0.5f, 1f);
            _cardRect.pivot = new Vector2(0.5f, 1f);
            _cardRect.sizeDelta = new Vector2(LayoutCardWidth(Screen.width), CardHeight);
            _cardRect.anchoredPosition = new Vector2(0f, -TopOffsetPx);

            var bg = cardGo.GetComponent<RawImage>();
            bg.color = BackdropColor;
            bg.raycastTarget = false;

            _topRuleRect = CreateBrassRule(cardGo.transform, "TopBrassRule", anchorTop: true);
            _bottomRuleRect = CreateBrassRule(cardGo.transform, "BottomBrassRule", anchorTop: false);

            var sealGo = new GameObject("ChapterSeal", typeof(RectTransform), typeof(RawImage));
            sealGo.transform.SetParent(cardGo.transform, false);
            var sealRect = sealGo.GetComponent<RectTransform>();
            sealRect.anchorMin = new Vector2(0f, 0.5f);
            sealRect.anchorMax = new Vector2(0f, 0.5f);
            sealRect.pivot = new Vector2(0f, 0.5f);
            sealRect.sizeDelta = new Vector2(18f, 18f);
            sealRect.anchoredPosition = new Vector2(14f, 0f);
            _sealImage = sealGo.GetComponent<RawImage>();
            _sealImage.texture = _sealTexture;
            _sealImage.color = BrassRuleColor;
            _sealImage.raycastTarget = false;

            Font font = RpgUiLocalization.ResolveUiTextFont();

            var actGo = new GameObject("ActLabel", typeof(RectTransform), typeof(Text));
            actGo.transform.SetParent(cardGo.transform, false);
            var actRect = actGo.GetComponent<RectTransform>();
            actRect.anchorMin = new Vector2(0f, 0.55f);
            actRect.anchorMax = new Vector2(1f, 1f);
            actRect.offsetMin = new Vector2(40f, 0f);
            actRect.offsetMax = new Vector2(-14f, -6f);
            _actLabel = actGo.GetComponent<Text>();
            _actLabel.font = font;
            _actLabel.fontSize = 10;
            _actLabel.fontStyle = FontStyle.Bold;
            _actLabel.color = ActTextColor;
            _actLabel.alignment = TextAnchor.LowerLeft;
            _actLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _actLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _actLabel.raycastTarget = false;

            var titleGo = new GameObject("TitleLabel", typeof(RectTransform), typeof(Text));
            titleGo.transform.SetParent(cardGo.transform, false);
            var titleRect = titleGo.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 0f);
            titleRect.anchorMax = new Vector2(1f, 0.55f);
            titleRect.offsetMin = new Vector2(40f, 6f);
            titleRect.offsetMax = new Vector2(-14f, 0f);
            _titleLabel = titleGo.GetComponent<Text>();
            _titleLabel.font = font;
            _titleLabel.fontSize = 16;
            _titleLabel.fontStyle = FontStyle.Bold;
            _titleLabel.color = TitleTextColor;
            _titleLabel.alignment = TextAnchor.UpperLeft;
            _titleLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _titleLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _titleLabel.raycastTarget = false;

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
            if (_canvasRoot == null || _actLabel == null || _titleLabel == null)
            {
                return;
            }

            if (!_isShowing)
            {
                _appliedLanguage = RpgUiLocalization.Language;
                Font font = RpgUiLocalization.ResolveUiTextFont();
                _actLabel.font = font;
                _titleLabel.font = font;
                return;
            }

            RefreshText(_lastViewportWidth > 0f ? _lastViewportWidth : Screen.width);
        }

        private void RefreshText(float viewportWidth)
        {
            _appliedLanguage = RpgUiLocalization.Language;
            ResolveChapterCopy(_currentKind, out string defaultAct, out string defaultTitle);

            Font font = RpgUiLocalization.ResolveUiTextFont();
            _cardRect.sizeDelta = new Vector2(LayoutCardWidth(viewportWidth), CardHeight);
            _actLabel.font = font;
            _actLabel.text = string.IsNullOrEmpty(_customActText) ? defaultAct : _customActText;
            _titleLabel.font = font;
            _titleLabel.text = string.IsNullOrEmpty(_customTitleText) ? defaultTitle : _customTitleText;
        }

        private void ApplyMotion(float elapsed, float viewportWidth)
        {
            float width = LayoutCardWidth(viewportWidth);
            _cardRect.sizeDelta = new Vector2(width, CardHeight);

            float enterT = UnfurlDuration > 0f ? Mathf.Clamp01(elapsed / UnfurlDuration) : 1f;
            float easedEnter = 1f - ((1f - enterT) * (1f - enterT));
            float remaining = Mathf.Max(0f, _duration - elapsed);
            float exitAlpha = remaining < FadeOutDuration ? Mathf.Clamp01(remaining / FadeOutDuration) : 1f;

            _ruleUnfurlRatio = easedEnter;
            _canvasGroup.alpha = Mathf.Min(easedEnter, exitAlpha);

            float ruleW = width * _ruleUnfurlRatio;
            if (_topRuleRect != null)
            {
                _topRuleRect.sizeDelta = new Vector2(ruleW, 2f);
            }

            if (_bottomRuleRect != null)
            {
                _bottomRuleRect.sizeDelta = new Vector2(ruleW, 2f);
            }
        }

        private static RectTransform CreateBrassRule(Transform parent, string name, bool anchorTop)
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

            var img = go.GetComponent<RawImage>();
            img.color = BrassRuleColor;
            img.raycastTarget = false;
            return rect;
        }

        private static Texture2D BuildBrassSealTexture()
        {
            string[] rows =
            {
                "..#####..",
                ".#oOOOo#.",
                "#o#...#o#",
                "#O..O..O#",
                "#O.OOO.O#",
                "#O..O..O#",
                "#o#...#o#",
                ".#oOOOo#.",
                "..#####.."
            };

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgChapterBrassSeal",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.16f, 0.12f, 0.08f, 0.96f);
            Color fill = new Color(0.92f, 0.88f, 0.78f, 1f);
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
