using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum ItemPickupToastKind
    {
        Clue,
        Document,
        Supply,
        Relic
    }

    /// <summary>
    /// Non-blocking ink-and-brass pixel-art pickup toast for key clues, harbor documents,
    /// field supplies, and EchoWell relics. Slides in smoothly at bottom-right with a 9x9
    /// point-filtered pixel icon, single-language RpgUiLocalization copy, portrait-safe
    /// 320x800 clamping, and stays inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgItemPickupToastDirector : MonoBehaviour
    {
        private const int ToastSortingOrder = 165;
        private const float DefaultToastWidth = 236f;
        private const float ToastHeight = 42f;
        private const float RightMarginPx = 16f;
        private const float BottomMarginPx = 18f;
        private const float SlideDistancePx = 20f;
        private const float DefaultDuration = 2.1f;
        private const float SlideInDuration = 0.18f;
        private const float FadeOutDuration = 0.28f;

        private static readonly Color BorderColor = new Color(0.84f, 0.72f, 0.44f, 0.95f);
        private static readonly Color InnerFillColor = new Color(0.08f, 0.09f, 0.13f, 0.90f);
        private static readonly Color TitleColor = new Color(0.96f, 0.92f, 0.80f, 1f);
        private static readonly Color SubtitleColor = new Color(0.82f, 0.86f, 0.90f, 0.96f);

        private static RpgItemPickupToastDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _toastRect;
        private RawImage _accentStrip;
        private RawImage _iconImage;
        private Text _categoryText;
        private Text _itemNameText;
        private readonly Dictionary<ItemPickupToastKind, Texture2D> _iconTextures =
            new Dictionary<ItemPickupToastKind, Texture2D>(4);

        private ItemPickupToastKind _currentKind = ItemPickupToastKind.Clue;
        private string _customItemName = string.Empty;
        private string _appliedLanguage = string.Empty;
        private bool _localeSubscribed;
        private float _lastViewportWidth;
        private float _elapsed;
        private float _duration;
        private bool _isShowing;
        private bool _upperLeft;
        private object _scope;

        public static RpgItemPickupToastDirector Instance => _instance;
        public Canvas ToastCanvas => _canvas;
        public RectTransform ToastRect => _toastRect;
        public bool IsToastVisible => _isShowing && _canvasRoot != null && _canvasRoot.activeSelf;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public string CategoryLabelText => _categoryText != null ? _categoryText.text : string.Empty;
        public string ItemNameLabelText => _itemNameText != null ? _itemNameText.text : string.Empty;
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

            var host = new GameObject("RpgItemPickupToastDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgItemPickupToastDirector>();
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

            StepToast(Time.unscaledDeltaTime, Screen.width);
        }

        public void ShowPickup(ItemPickupToastKind kind, string itemDisplayName = null,
            float durationSeconds = DefaultDuration, bool upperLeft = false, object scope = null)
        {
            EnsureVisualsBuilt();

            _upperLeft = upperLeft;
            _scope = scope;
            Vector2 corner = upperLeft ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
            _toastRect.anchorMin = _toastRect.anchorMax = _toastRect.pivot = corner;
            _currentKind = kind;
            _customItemName = string.IsNullOrWhiteSpace(itemDisplayName) ? string.Empty : itemDisplayName.Trim();
            _duration = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(durationSeconds, DefaultDuration), 0.5f, 5.0f);
            _elapsed = 0f;
            _isShowing = true;
            _lastViewportWidth = Screen.width;

            RefreshAppearance(_lastViewportWidth);
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            ApplyMotion(0f, _lastViewportWidth);
        }

        internal void DismissForScope(object scope)
        {
            if (scope != null && ReferenceEquals(_scope, scope))
                DismissToast();
        }

        public void DismissToast()
        {
            _scope = null;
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

        public void StepToast(float deltaTime, float viewportWidth)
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
                RefreshAppearance(viewportWidth);
            }

            if (_elapsed >= _duration)
            {
                DismissToast();
                return;
            }

            ApplyMotion(_elapsed, viewportWidth);
        }

        public Texture2D GetIconTexture(ItemPickupToastKind kind)
        {
            EnsureIconTexturesBuilt();
            return _iconTextures.TryGetValue(kind, out Texture2D tex) ? tex : null;
        }

        public static void ResolvePickupStyle(
            ItemPickupToastKind kind,
            out string categoryLabel,
            out string fallbackItemLabel,
            out Color accentColor)
        {
            switch (kind)
            {
                case ItemPickupToastKind.Document:
                    categoryLabel = RpgUiLocalization.Get("fx.item_pickup.category.document");
                    fallbackItemLabel = RpgUiLocalization.Get("fx.item_pickup.item.document");
                    accentColor = new Color(0.88f, 0.78f, 0.50f, 1f);
                    break;

                case ItemPickupToastKind.Supply:
                    categoryLabel = RpgUiLocalization.Get("fx.item_pickup.category.supply");
                    fallbackItemLabel = RpgUiLocalization.Get("fx.item_pickup.item.supply");
                    accentColor = new Color(0.46f, 0.90f, 0.64f, 1f);
                    break;

                case ItemPickupToastKind.Relic:
                    categoryLabel = RpgUiLocalization.Get("fx.item_pickup.category.relic");
                    fallbackItemLabel = RpgUiLocalization.Get("fx.item_pickup.item.relic");
                    accentColor = new Color(0.38f, 0.84f, 0.92f, 1f);
                    break;

                default:
                    categoryLabel = RpgUiLocalization.Get("fx.item_pickup.category.clue");
                    fallbackItemLabel = RpgUiLocalization.Get("fx.item_pickup.item.clue");
                    accentColor = new Color(0.96f, 0.74f, 0.36f, 1f);
                    break;
            }
        }

        public static float LayoutToastWidth(float screenWidth)
        {
            float safeScreen = RpgPresentationMath.SanitizeFinite(screenWidth, 320f);
            if (safeScreen <= 0f)
            {
                return DefaultToastWidth;
            }

            float maxAllowed = Mathf.Max(156f, safeScreen - (RightMarginPx * 2f));
            return Mathf.Min(DefaultToastWidth, maxAllowed);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _isShowing = false;
            _appliedLanguage = string.Empty;
            _lastViewportWidth = 0f;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _toastRect = null;
                _accentStrip = null;
                _iconImage = null;
                _categoryText = null;
                _itemNameText = null;
            }

            foreach (KeyValuePair<ItemPickupToastKind, Texture2D> kvp in _iconTextures)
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

            _canvasRoot = new GameObject("ItemPickupToastCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = ToastSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var frameGo = new GameObject("PickupToastFrame", typeof(RectTransform), typeof(RawImage));
            frameGo.transform.SetParent(_canvasRoot.transform, false);
            _toastRect = frameGo.GetComponent<RectTransform>();
            _toastRect.anchorMin = new Vector2(1f, 0f);
            _toastRect.anchorMax = new Vector2(1f, 0f);
            _toastRect.pivot = new Vector2(1f, 0f);
            _toastRect.sizeDelta = new Vector2(LayoutToastWidth(Screen.width), ToastHeight);
            _toastRect.anchoredPosition = new Vector2(-RightMarginPx, BottomMarginPx);

            var borderImg = frameGo.GetComponent<RawImage>();
            borderImg.color = BorderColor;
            borderImg.raycastTarget = false;

            var innerGo = new GameObject("InnerFill", typeof(RectTransform), typeof(RawImage));
            innerGo.transform.SetParent(frameGo.transform, false);
            var innerRect = innerGo.GetComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(2f, 2f);
            innerRect.offsetMax = new Vector2(-2f, -2f);
            var innerImg = innerGo.GetComponent<RawImage>();
            innerImg.color = InnerFillColor;
            innerImg.raycastTarget = false;

            var accentGo = new GameObject("AccentStrip", typeof(RectTransform), typeof(RawImage));
            accentGo.transform.SetParent(innerGo.transform, false);
            var accentRect = accentGo.GetComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(0f, 1f);
            accentRect.pivot = new Vector2(0f, 0.5f);
            accentRect.sizeDelta = new Vector2(4f, 0f);
            accentRect.anchoredPosition = Vector2.zero;
            _accentStrip = accentGo.GetComponent<RawImage>();
            _accentStrip.raycastTarget = false;

            var iconGo = new GameObject("PickupIcon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(innerGo.transform, false);
            var iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = new Vector2(18f, 18f);
            iconRect.anchoredPosition = new Vector2(10f, 0f);
            _iconImage = iconGo.GetComponent<RawImage>();
            _iconImage.raycastTarget = false;

            Font font = RpgUiLocalization.ResolveUiTextFont();

            var catGo = new GameObject("CategoryLabel", typeof(RectTransform), typeof(Text));
            catGo.transform.SetParent(innerGo.transform, false);
            var catRect = catGo.GetComponent<RectTransform>();
            catRect.anchorMin = new Vector2(0f, 0.5f);
            catRect.anchorMax = new Vector2(1f, 1f);
            catRect.offsetMin = new Vector2(34f, 0f);
            catRect.offsetMax = new Vector2(-8f, -2f);
            _categoryText = catGo.GetComponent<Text>();
            _categoryText.font = font;
            _categoryText.fontSize = 11;
            _categoryText.fontStyle = FontStyle.Bold;
            _categoryText.color = TitleColor;
            _categoryText.alignment = TextAnchor.LowerLeft;
            _categoryText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _categoryText.verticalOverflow = VerticalWrapMode.Overflow;
            _categoryText.raycastTarget = false;

            var itemGo = new GameObject("ItemNameLabel", typeof(RectTransform), typeof(Text));
            itemGo.transform.SetParent(innerGo.transform, false);
            var itemRect = itemGo.GetComponent<RectTransform>();
            itemRect.anchorMin = new Vector2(0f, 0f);
            itemRect.anchorMax = new Vector2(1f, 0.5f);
            itemRect.offsetMin = new Vector2(34f, 2f);
            itemRect.offsetMax = new Vector2(-8f, 0f);
            _itemNameText = itemGo.GetComponent<Text>();
            _itemNameText.font = font;
            _itemNameText.fontSize = 11;
            _itemNameText.fontStyle = FontStyle.Normal;
            _itemNameText.color = SubtitleColor;
            _itemNameText.alignment = TextAnchor.UpperLeft;
            _itemNameText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _itemNameText.verticalOverflow = VerticalWrapMode.Overflow;
            _itemNameText.raycastTarget = false;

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
            if (_canvasRoot == null || _categoryText == null || _itemNameText == null)
            {
                return;
            }

            if (!_isShowing)
            {
                _appliedLanguage = RpgUiLocalization.Language;
                Font font = RpgUiLocalization.ResolveUiTextFont();
                _categoryText.font = font;
                _itemNameText.font = font;
                return;
            }

            RefreshAppearance(_lastViewportWidth > 0f ? _lastViewportWidth : Screen.width);
        }

        private void RefreshAppearance(float viewportWidth)
        {
            _appliedLanguage = RpgUiLocalization.Language;
            ResolvePickupStyle(_currentKind, out string categoryLabel, out string fallbackItem, out Color accent);

            Font font = RpgUiLocalization.ResolveUiTextFont();
            _toastRect.sizeDelta = new Vector2(LayoutToastWidth(viewportWidth), ToastHeight);
            _accentStrip.color = accent;
            _iconImage.texture = GetIconTexture(_currentKind);
            _iconImage.color = accent;
            _categoryText.font = font;
            _categoryText.text = categoryLabel;
            _itemNameText.font = font;
            _itemNameText.text = string.IsNullOrEmpty(_customItemName) ? fallbackItem : _customItemName;
        }

        private void ApplyMotion(float elapsed, float viewportWidth)
        {
            _toastRect.sizeDelta = new Vector2(LayoutToastWidth(viewportWidth), ToastHeight);

            float enterT = SlideInDuration > 0f ? Mathf.Clamp01(elapsed / SlideInDuration) : 1f;
            float easedEnter = 1f - ((1f - enterT) * (1f - enterT));
            float remaining = Mathf.Max(0f, _duration - elapsed);
            float exitAlpha = remaining < FadeOutDuration ? Mathf.Clamp01(remaining / FadeOutDuration) : 1f;

            _canvasGroup.alpha = Mathf.Min(easedEnter, exitAlpha);
            float slideX = (1f - easedEnter) * SlideDistancePx;
            _toastRect.anchoredPosition = _upperLeft
                ? new Vector2(RightMarginPx - Mathf.Min(RightMarginPx, slideX), -BottomMarginPx)
                : new Vector2(-RightMarginPx + slideX, BottomMarginPx);
        }

        private void EnsureIconTexturesBuilt()
        {
            if (_iconTextures.Count == 4)
            {
                return;
            }

            RegisterIcon(ItemPickupToastKind.Clue, new[]
            {
                "..#####..",
                ".#ooOOo#.",
                ".#o...o#.",
                ".#o.O.o#.",
                ".#o...o#.",
                "..#####..",
                ".....#o#.",
                "......#o#",
                ".......##"
            });

            RegisterIcon(ItemPickupToastKind.Document, new[]
            {
                ".######..",
                ".#oooo##.",
                ".#oOOoo#.",
                ".#oooo.#.",
                ".#oOOoo#.",
                ".#ooooo#.",
                ".#ooO#o#.",
                ".#ooooo#.",
                ".#######."
            });

            RegisterIcon(ItemPickupToastKind.Supply, new[]
            {
                "...###...",
                "...#o#...",
                "..#####..",
                ".#oOOOo#.",
                ".#oO#Oo#.",
                ".#oOOOo#.",
                ".#ooooo#.",
                "..#####..",
                "........."
            });

            RegisterIcon(ItemPickupToastKind.Relic, new[]
            {
                "....#....",
                "...#o#...",
                "..#oOo#..",
                "..#oOo#..",
                ".#oOOOo#.",
                ".#oOOOo#.",
                "#########",
                "....#....",
                "...###..."
            });
        }

        private void RegisterIcon(ItemPickupToastKind kind, string[] rows)
        {
            if (_iconTextures.ContainsKey(kind))
            {
                return;
            }

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgItemPickup_" + kind,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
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
                    pixels[(y * size) + x] = c == 'O' ? core : (c == 'o' ? fill : (c == '#' ? outline : clear));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            _iconTextures[kind] = tex;
        }
    }
}
