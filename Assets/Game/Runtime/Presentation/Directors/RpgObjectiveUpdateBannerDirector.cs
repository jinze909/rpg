using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum ObjectiveBannerKind
    {
        ObjectiveUpdated,
        ClueDiscovered,
        ObjectiveCompleted
    }

    /// <summary>
    /// Displays a compact, non-blocking upper-right ink-and-brass pixel notification ribbon
    /// whenever a story objective updates, a clue is discovered, or a milestone completes.
    /// Supports FIFO queuing and never places a fullscreen Graphic over the viewport.
    /// </summary>
    public sealed class RpgObjectiveUpdateBannerDirector : MonoBehaviour
    {
        private const int BannerSortingOrder = 66;
        private const float SlideInDuration = 0.28f;
        private const float HoldDuration = 2.40f;
        private const float SlideOutDuration = 0.36f;
        private const float TotalDuration = SlideInDuration + HoldDuration + SlideOutDuration;
        private const float RestOffsetX = -24f;
        private const float OffscreenOffsetX = 360f;
        private const int MaxQueueDepth = 6;

        private struct BannerRequest
        {
            public ObjectiveBannerKind Kind;
            public string Message;
        }

        private static RpgObjectiveUpdateBannerDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _panelRect;
        private CanvasGroup _panelGroup;
        private Image _accentBar;
        private RawImage _iconImage;
        private Text _tagText;
        private Text _bodyText;
        private Texture2D _starIconTexture;

        private readonly Queue<BannerRequest> _queue = new Queue<BannerRequest>();
        private ObjectiveBannerKind _currentKind;
        private bool _subscribedToLocale;
        private bool _isShowing;
        private float _elapsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static RpgObjectiveUpdateBannerDirector Instance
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
        public Texture2D StarIconTexture => _starIconTexture;
        public bool IsShowingBanner => _isShowing;
        public int QueuedCount => _queue.Count;
        public string CurrentTag => _tagText != null ? _tagText.text : string.Empty;
        public string CurrentMessage => _bodyText != null ? _bodyText.text : string.Empty;
        public float CurrentAlpha => _panelGroup != null ? _panelGroup.alpha : 0f;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgObjectiveUpdateBannerDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgObjectiveUpdateBannerDirector>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this && Application.isPlaying)
            {
                UnityEngine.Object.Destroy(gameObject);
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
            StepBanner(dt);
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _starIconTexture = BuildPixelCompassStarTexture();

            _canvasRoot = new GameObject("ObjectiveUpdateBannerCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = BannerSortingOrder;
            _canvas.overrideSorting = true;

            var scaler = _canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var panelGo = new GameObject("ObjectiveBannerPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            panelGo.transform.SetParent(_canvasRoot.transform, false);
            _panelRect = panelGo.GetComponent<RectTransform>();
            _panelRect.anchorMin = new Vector2(1f, 0.88f);
            _panelRect.anchorMax = new Vector2(1f, 0.88f);
            _panelRect.pivot = new Vector2(1f, 0.5f);
            _panelRect.sizeDelta = new Vector2(360f, 64f);
            _panelRect.anchoredPosition = new Vector2(OffscreenOffsetX, 0f);

            _panelGroup = panelGo.GetComponent<CanvasGroup>();
            _panelGroup.alpha = 0f;
            _panelGroup.interactable = false;
            _panelGroup.blocksRaycasts = false;

            var bgImage = panelGo.GetComponent<Image>();
            bgImage.color = new Color(0.06f, 0.09f, 0.14f, 0.90f);
            bgImage.raycastTarget = false;

            var border = panelGo.AddComponent<Outline>();
            border.effectColor = new Color(0.82f, 0.67f, 0.38f, 0.92f);
            border.effectDistance = new Vector2(1.5f, -1.5f);

            var accentGo = new GameObject("ObjectiveAccentStrip", typeof(RectTransform), typeof(Image));
            accentGo.transform.SetParent(_panelRect, false);
            var accentRect = accentGo.GetComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(0f, 1f);
            accentRect.pivot = new Vector2(0f, 0.5f);
            accentRect.sizeDelta = new Vector2(5f, 0f);
            accentRect.anchoredPosition = Vector2.zero;
            _accentBar = accentGo.GetComponent<Image>();
            _accentBar.raycastTarget = false;

            var iconGo = new GameObject("ObjectivePixelIcon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(_panelRect, false);
            var iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(18f, 18f);
            iconRect.anchoredPosition = new Vector2(24f, 0f);
            _iconImage = iconGo.GetComponent<RawImage>();
            _iconImage.texture = _starIconTexture;
            _iconImage.raycastTarget = false;

            Font font = RpgUiLocalization.ResolveUiTextFont();
            _tagText = CreateText("ObjectiveTagText", _panelRect, new Vector2(44f, 14f), new Vector2(300f, 22f),
                14, FontStyle.Bold, new Color(0.88f, 0.76f, 0.46f, 1f), font);
            _bodyText = CreateText("ObjectiveBodyText", _panelRect, new Vector2(44f, -11f), new Vector2(300f, 28f),
                19, FontStyle.Bold, new Color(0.96f, 0.94f, 0.88f, 1f), font);

            if (!_subscribedToLocale)
            {
                RpgUiLocalization.Changed += RefreshActiveBannerTag;
                _subscribedToLocale = true;
            }

            _canvasRoot.SetActive(false);
        }

        public void EnqueueBanner(ObjectiveBannerKind kind, string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            EnsureVisualsBuilt();
            var request = new BannerRequest { Kind = kind, Message = message.Trim() };

            if (!_isShowing)
            {
                BeginRequest(request);
                return;
            }

            if (_queue.Count < MaxQueueDepth)
            {
                _queue.Enqueue(request);
            }
        }

        public void StepBanner(float deltaTime)
        {
            if (_canvasRoot == null || !_isShowing)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(deltaTime, 0f));

            if (_elapsed >= TotalDuration)
            {
                if (_queue.Count > 0)
                {
                    BeginRequest(_queue.Dequeue());
                    return;
                }

                _isShowing = false;
                _panelGroup.alpha = 0f;
                _panelRect.anchoredPosition = new Vector2(OffscreenOffsetX, 0f);
                _canvasRoot.SetActive(false);
                return;
            }

            if (_elapsed <= SlideInDuration)
            {
                float t = Mathf.Clamp01(_elapsed / SlideInDuration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                _panelGroup.alpha = eased;
                _panelRect.anchoredPosition = new Vector2(Mathf.Lerp(OffscreenOffsetX, RestOffsetX, eased), 0f);
            }
            else if (_elapsed <= SlideInDuration + HoldDuration)
            {
                _panelGroup.alpha = 1f;
                _panelRect.anchoredPosition = new Vector2(RestOffsetX, 0f);
            }
            else
            {
                float outT = Mathf.Clamp01((_elapsed - SlideInDuration - HoldDuration) / SlideOutDuration);
                float eased = outT * outT;
                _panelGroup.alpha = 1f - eased;
                _panelRect.anchoredPosition = new Vector2(Mathf.Lerp(RestOffsetX, OffscreenOffsetX, eased), 0f);
            }
        }

        public void CleanupVisuals()
        {
            if (_subscribedToLocale)
            {
                RpgUiLocalization.Changed -= RefreshActiveBannerTag;
                _subscribedToLocale = false;
            }

            _queue.Clear();
            _isShowing = false;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _panelRect = null;
                _panelGroup = null;
                _accentBar = null;
                _iconImage = null;
                _tagText = null;
                _bodyText = null;
            }

            if (_starIconTexture != null)
            {
                RpgPresentationMath.DestroySafe(_starIconTexture);
                _starIconTexture = null;
            }
        }

        public static void ResolveBannerStyle(ObjectiveBannerKind kind, out string tag, out Color accentColor)
        {
            switch (kind)
            {
                case ObjectiveBannerKind.ClueDiscovered:
                    tag = RpgUiLocalization.Get("fx.objective_banner.clue");
                    accentColor = new Color(0.56f, 0.86f, 1.00f, 1f);
                    break;

                case ObjectiveBannerKind.ObjectiveCompleted:
                    tag = RpgUiLocalization.Get("fx.objective_banner.complete");
                    accentColor = new Color(0.46f, 0.92f, 0.64f, 1f);
                    break;

                default:
                    tag = RpgUiLocalization.Get("fx.objective_banner.objective");
                    accentColor = new Color(0.94f, 0.78f, 0.42f, 1f);
                    break;
            }
        }

        private void RefreshActiveBannerTag()
        {
            if (!_isShowing || _tagText == null)
            {
                return;
            }

            ResolveBannerStyle(_currentKind, out string tag, out _);
            _tagText.text = tag;
        }

        private void BeginRequest(BannerRequest request)
        {
            _currentKind = request.Kind;
            ResolveBannerStyle(request.Kind, out string tag, out Color accent);
            _tagText.text = tag;
            _tagText.color = accent;
            _bodyText.text = request.Message;
            _accentBar.color = accent;
            _iconImage.color = accent;

            _elapsed = 0f;
            _isShowing = true;
            _canvasRoot.SetActive(true);
            StepBanner(0f);
        }

        private static Text CreateText(
            string name,
            Transform parent,
            Vector2 pos,
            Vector2 size,
            int fontSize,
            FontStyle style,
            Color color,
            Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = pos;

            var text = go.GetComponent<Text>();
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static Texture2D BuildPixelCompassStarTexture()
        {
            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgObjectiveBanner_CompassStar"
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Abs(x - 3);
                    int dy = Mathf.Abs(y - 3);
                    bool isAxis = (dx == 0 && dy <= 3) || (dy == 0 && dx <= 3);
                    bool isCore = dx <= 1 && dy <= 1;
                    float alpha = isCore ? 1f : (isAxis ? 0.85f : 0f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }
    }
}
