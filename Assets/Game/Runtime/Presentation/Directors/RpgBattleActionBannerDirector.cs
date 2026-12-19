using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum BattleActionBannerKind
    {
        Strike,
        Guard,
        Resonance,
        Support,
        EnemyTelegraph
    }

    /// <summary>
    /// Non-blocking ink-and-brass pixel-art battle skill / action callout banner.
    /// Slides in from top-center with a 9x9 point-filtered pixel emblem, accent shimmer,
    /// single-language RpgUiLocalization copy, portrait-safe 320x800 clamping,
    /// and automatic dismissal when combat ends.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgBattleActionBannerDirector : MonoBehaviour
    {
        private const int BannerSortingOrder = 175;
        private const float DefaultBannerWidth = 248f;
        private const float BannerHeight = 32f;
        private const float TopOffsetPx = 74f;
        private const float SlideOffsetPx = 16f;
        private const float DefaultDuration = 1.45f;
        private const float SlideInDuration = 0.16f;
        private const float FadeOutDuration = 0.24f;
        private const float ContextPollInterval = 0.35f;

        private static readonly Color FrameBorderColor = new Color(0.84f, 0.72f, 0.44f, 0.96f);
        private static readonly Color FrameFillColor = new Color(0.08f, 0.08f, 0.12f, 0.90f);
        private static readonly Color EnemyBorderColor = new Color(0.94f, 0.38f, 0.34f, 0.96f);
        private static readonly Color TextColor = new Color(0.97f, 0.94f, 0.86f, 1f);

        private static RpgBattleActionBannerDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _bannerRect;
        private RawImage _borderImage;
        private RawImage _accentBarImage;
        private RawImage _iconImage;
        private Text _actionText;
        private readonly Dictionary<BattleActionBannerKind, Texture2D> _iconTextures =
            new Dictionary<BattleActionBannerKind, Texture2D>(5);

        private BattleActionBannerKind _currentKind = BattleActionBannerKind.Strike;
        private string _customActionLabel = string.Empty;
        private string _appliedLanguage = string.Empty;
        private float _elapsed;
        private float _totalDuration;
        private float _pollTimer;
        private bool _isShowing;
        private bool _localeSubscribed;
        private float _lastViewportWidth;
        private RectTransform _roleIntent;
        private readonly Vector3[] _intentCorners = new Vector3[4];

        public static RpgBattleActionBannerDirector Instance => _instance;
        public Canvas BannerCanvas => _canvas;
        public RectTransform BannerRect => _bannerRect;
        public bool IsBannerVisible => _isShowing && _canvasRoot != null && _canvasRoot.activeSelf;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public string CurrentLabelText => _actionText != null ? _actionText.text : string.Empty;
        public int CachedTextureCount => _iconTextures.Count;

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

            var host = new GameObject("RpgBattleActionBannerDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgBattleActionBannerDirector>();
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
            _pollTimer -= dt;
            if (_pollTimer <= 0f)
            {
                _pollTimer = ContextPollInterval;
                if (!IsBattleActive())
                {
                    DismissBanner();
                    return;
                }
            }

            StepBanner(dt, Screen.width);
        }

        public void ShowAction(BattleActionBannerKind kind, string customLabel = null,
            float durationSeconds = DefaultDuration, RectTransform roleIntent = null)
        {
            EnsureVisualsBuilt();

            _currentKind = kind;
            _roleIntent = roleIntent;
            _customActionLabel = string.IsNullOrWhiteSpace(customLabel) ? string.Empty : customLabel.Trim();
            _totalDuration = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(durationSeconds, DefaultDuration), 0.45f, 4.0f);
            _elapsed = 0f;
            _pollTimer = ContextPollInterval;
            _isShowing = true;

            _lastViewportWidth = Screen.width;
            RefreshAppearance(_lastViewportWidth);
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            ApplyMotion(0f, Screen.width);
        }

        internal void DismissRoleAction(Canvas owner)
        {
            if (owner != null && _roleIntent != null && _roleIntent.IsChildOf(owner.transform))
                DismissBanner();
        }

        public void DismissBanner()
        {
            _roleIntent = null;
            _isShowing = false;
            _elapsed = 0f;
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

            float dt = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(deltaTime, 0f));
            _elapsed += dt;
            _lastViewportWidth = viewportWidth;

            if (!string.Equals(_appliedLanguage, RpgUiLocalization.Language, StringComparison.Ordinal))
            {
                RefreshAppearance(viewportWidth);
            }

            if (_elapsed >= _totalDuration)
            {
                DismissBanner();
                return;
            }

            ApplyMotion(_elapsed, viewportWidth);
        }

        public Texture2D GetIconTexture(BattleActionBannerKind kind)
        {
            EnsureIconTexturesBuilt();
            return _iconTextures.TryGetValue(kind, out Texture2D tex) ? tex : null;
        }

        public static void ResolveActionStyle(
            BattleActionBannerKind kind,
            out string defaultLabel,
            out Color accentColor,
            out Color borderColor)
        {
            borderColor = FrameBorderColor;

            switch (kind)
            {
                case BattleActionBannerKind.Guard:
                    defaultLabel = RpgUiLocalization.Get("fx.battle_action.guard");
                    accentColor = new Color(0.68f, 0.84f, 0.96f, 1f);
                    break;

                case BattleActionBannerKind.Resonance:
                    defaultLabel = RpgUiLocalization.Get("fx.battle_action.resonance");
                    accentColor = new Color(0.36f, 0.82f, 0.90f, 1f);
                    break;

                case BattleActionBannerKind.Support:
                    defaultLabel = RpgUiLocalization.Get("fx.battle_action.support");
                    accentColor = new Color(0.48f, 0.92f, 0.64f, 1f);
                    break;

                case BattleActionBannerKind.EnemyTelegraph:
                    defaultLabel = RpgUiLocalization.Get("fx.battle_action.enemy_telegraph");
                    accentColor = new Color(0.98f, 0.42f, 0.36f, 1f);
                    borderColor = EnemyBorderColor;
                    break;

                default:
                    defaultLabel = RpgUiLocalization.Get("fx.battle_action.strike");
                    accentColor = new Color(0.98f, 0.78f, 0.34f, 1f);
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

            float maxAllowed = Mathf.Max(156f, safeScreen - 24f);
            return Mathf.Min(DefaultBannerWidth, maxAllowed);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _roleIntent = null;
            _isShowing = false;
            _appliedLanguage = string.Empty;
            _lastViewportWidth = 0f;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _bannerRect = null;
                _borderImage = null;
                _accentBarImage = null;
                _iconImage = null;
                _actionText = null;
            }

            foreach (KeyValuePair<BattleActionBannerKind, Texture2D> kvp in _iconTextures)
            {
                if (kvp.Value != null)
                {
                    RpgPresentationMath.DestroySafe(kvp.Value);
                }
            }

            _iconTextures.Clear();
        }

        private void EnsureVisualsBuilt()
        {
            SubscribeLocalization();
            if (_canvasRoot != null)
            {
                return;
            }

            EnsureIconTexturesBuilt();

            _canvasRoot = new GameObject("BattleActionBannerCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = BannerSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var bannerGo = new GameObject("BattleActionBannerFrame", typeof(RectTransform), typeof(RawImage));
            bannerGo.transform.SetParent(_canvasRoot.transform, false);
            _bannerRect = bannerGo.GetComponent<RectTransform>();
            _bannerRect.anchorMin = new Vector2(0.5f, 1f);
            _bannerRect.anchorMax = new Vector2(0.5f, 1f);
            _bannerRect.pivot = new Vector2(0.5f, 1f);
            _bannerRect.sizeDelta = new Vector2(LayoutBannerWidth(Screen.width), BannerHeight);
            _bannerRect.anchoredPosition = new Vector2(0f, -TopOffsetPx);

            _borderImage = bannerGo.GetComponent<RawImage>();
            _borderImage.color = FrameBorderColor;
            _borderImage.raycastTarget = false;

            var innerGo = new GameObject("InnerFill", typeof(RectTransform), typeof(RawImage));
            innerGo.transform.SetParent(bannerGo.transform, false);
            var innerRect = innerGo.GetComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(2f, 2f);
            innerRect.offsetMax = new Vector2(-2f, -2f);
            var innerImg = innerGo.GetComponent<RawImage>();
            innerImg.color = FrameFillColor;
            innerImg.raycastTarget = false;

            var accentGo = new GameObject("AccentBar", typeof(RectTransform), typeof(RawImage));
            accentGo.transform.SetParent(innerGo.transform, false);
            var accentRect = accentGo.GetComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(0f, 1f);
            accentRect.pivot = new Vector2(0f, 0.5f);
            accentRect.sizeDelta = new Vector2(4f, 0f);
            accentRect.anchoredPosition = Vector2.zero;
            _accentBarImage = accentGo.GetComponent<RawImage>();
            _accentBarImage.raycastTarget = false;

            var iconGo = new GameObject("EmblemIcon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(innerGo.transform, false);
            var iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = new Vector2(16f, 16f);
            iconRect.anchoredPosition = new Vector2(10f, 0f);
            _iconImage = iconGo.GetComponent<RawImage>();
            _iconImage.raycastTarget = false;

            var textGo = new GameObject("ActionLabel", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(innerGo.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(32f, 2f);
            textRect.offsetMax = new Vector2(-10f, -2f);

            _actionText = textGo.GetComponent<Text>();
            _actionText.font = RpgUiLocalization.ResolveUiTextFont();
            _actionText.fontSize = 13;
            _actionText.fontStyle = FontStyle.Bold;
            _actionText.color = TextColor;
            _actionText.alignment = TextAnchor.MiddleLeft;
            _actionText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _actionText.verticalOverflow = VerticalWrapMode.Overflow;
            _actionText.raycastTarget = false;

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
            if (_canvasRoot == null || _actionText == null)
            {
                return;
            }

            if (_isShowing)
            {
                float viewportWidth = _lastViewportWidth > 0f ? _lastViewportWidth : Screen.width;
                RefreshAppearance(viewportWidth);
            }
            else
            {
                _appliedLanguage = RpgUiLocalization.Language;
                _actionText.font = RpgUiLocalization.ResolveUiTextFont();
            }
        }

        private void RefreshAppearance(float viewportWidth)
        {
            _appliedLanguage = RpgUiLocalization.Language;
            ResolveActionStyle(_currentKind, out string defaultLabel, out Color accent, out Color border);

            _bannerRect.sizeDelta = new Vector2(LayoutBannerWidth(viewportWidth), BannerHeight);
            _borderImage.color = border;
            _accentBarImage.color = accent;
            _iconImage.texture = GetIconTexture(_currentKind);
            _iconImage.color = accent;
            _actionText.font = RpgUiLocalization.ResolveUiTextFont();
            _actionText.text = string.IsNullOrEmpty(_customActionLabel) ? defaultLabel : _customActionLabel;
        }

        private void ApplyMotion(float elapsed, float viewportWidth)
        {
            _bannerRect.sizeDelta = new Vector2(LayoutBannerWidth(viewportWidth), BannerHeight);

            float enterT = SlideInDuration > 0f ? Mathf.Clamp01(elapsed / SlideInDuration) : 1f;
            float easedEnter = 1f - ((1f - enterT) * (1f - enterT));
            float remaining = Mathf.Max(0f, _totalDuration - elapsed);
            float exitAlpha = remaining < FadeOutDuration ? Mathf.Clamp01(remaining / FadeOutDuration) : 1f;

            _canvasGroup.alpha = Mathf.Min(easedEnter, exitAlpha);
            float top = TopOffsetPx;
            if (_roleIntent != null)
            {
                // Start the slide below both the live enemy panel and the
                // reserved turn-badge strip, even when the badge is hidden.
                _roleIntent.GetWorldCorners(_intentCorners);
                float intentBottom = RectTransformUtility.WorldToScreenPoint(null, _intentCorners[0]).y;
                top = Mathf.Max(top, Screen.height - intentBottom +
                    RpgBattleTurnIndicatorDirector.RoleBadgeReservedDepthPx + 6f + SlideOffsetPx);
            }
            float yOffset = -top + ((1f - easedEnter) * SlideOffsetPx);
            _bannerRect.anchoredPosition = new Vector2(0f, yOffset);
        }

        private void EnsureIconTexturesBuilt()
        {
            if (_iconTextures.Count == 5)
            {
                return;
            }

            RegisterIcon(BattleActionBannerKind.Strike, new[]
            {
                "......###",
                ".....#OO#",
                "....#OO#.",
                "...#OO#..",
                "..#OO#...",
                ".#oO#....",
                "#o##.....",
                ".#o#.....",
                "##......."
            });

            RegisterIcon(BattleActionBannerKind.Guard, new[]
            {
                "..#####..",
                ".#ooooo#.",
                ".#oOOOo#.",
                ".#oOOOo#.",
                ".#oOOOo#.",
                "..#oOo#..",
                "..#oOo#..",
                "...#o#...",
                "....#...."
            });

            RegisterIcon(BattleActionBannerKind.Resonance, new[]
            {
                "....#....",
                "...#o#...",
                "..#oOo#..",
                "..#oOo#..",
                "..#oOo#..",
                ".#oOOOo#.",
                "#########",
                "....#....",
                "...###..."
            });

            RegisterIcon(BattleActionBannerKind.Support, new[]
            {
                "...###...",
                "...#O#...",
                "...#O#...",
                "####O####",
                "#OOOOOOO#",
                "####O####",
                "...#O#...",
                "...#O#...",
                "...###..."
            });

            RegisterIcon(BattleActionBannerKind.EnemyTelegraph, new[]
            {
                "....#....",
                "...#O#...",
                "...#O#...",
                "..#OOO#..",
                "..#OOO#..",
                ".#ooOoo#.",
                ".#o###o#.",
                "#oo#O#oo#",
                "#########"
            });
        }

        private void RegisterIcon(BattleActionBannerKind kind, string[] rows)
        {
            if (_iconTextures.ContainsKey(kind))
            {
                return;
            }

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBattleActionBanner_" + kind
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.14f, 0.10f, 0.08f, 0.96f);
            Color fill = new Color(0.92f, 0.90f, 0.86f, 1f);
            Color core = Color.white;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    pixels[y * size + x] = c == 'O' ? core : (c == 'o' ? fill : (c == '#' ? outline : clear));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            _iconTextures[kind] = tex;
        }

        private static bool IsBattleActive()
        {
            return RpgBattleActivity.AnyBattleInProgress();
        }
    }
}
