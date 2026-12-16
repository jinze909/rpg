using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum BattleStingerKind
    {
        BattleStart,
        GuardBreak,
        Victory
    }

    /// <summary>
    /// Adds brief, non-blocking HD-2D cinematic battle framing (slim retracting top/bottom ink letterbox bars
    /// with 1.5px antique-brass trim + upper-third feathered stinger ribbon) on battle entry, guard break, or victory.
    /// Automatically triggers once when an encounter becomes active and clears cleanly without occluding combatants.
    /// </summary>
    public sealed class RpgBattleCinematicsOverlayDirector : MonoBehaviour
    {
        private const int OverlaySortingOrder = 68;
        private const float MaxBarHeightPx = 28f;
        private const float PollInterval = 0.25f;
        private const float StingerInDuration = 0.18f;
        private const float StingerHoldDuration = 0.48f;
        private const float StingerOutDuration = 0.26f;
        private const float TotalDuration = StingerInDuration + StingerHoldDuration + StingerOutDuration;

        private static RpgBattleCinematicsOverlayDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _topBarRect;
        private RectTransform _bottomBarRect;
        private RectTransform _ribbonRect;
        private RectTransform _topRuleRect;
        private RectTransform _bottomRuleRect;
        private CanvasGroup _ribbonGroup;
        private RawImage _ribbonBackdrop;
        private Text _titleText;
        private Text _subtitleText;
        private Texture2D _ribbonTexture;

        private bool _isPlaying;
        private bool _wasInBattle;
        private bool _hasCustomTitle;
        private bool _hasCustomSubtitle;
        private bool _localeSubscribed;
        private float _elapsed;
        private float _pollTimer;
        private BattleStingerKind _activeKind = BattleStingerKind.BattleStart;

        public static RpgBattleCinematicsOverlayDirector Instance => _instance;
        public Canvas CinematicsCanvas => _canvas;
        public bool IsPlayingStinger => _isPlaying;
        public BattleStingerKind ActiveKind => _activeKind;
        public float CurrentBarHeight => _topBarRect != null ? _topBarRect.sizeDelta.y : 0f;
        public float CurrentRibbonAlpha => _ribbonGroup != null ? _ribbonGroup.alpha : 0f;
        public string CurrentTitle => _titleText != null ? _titleText.text : string.Empty;
        public string CurrentSubtitle => _subtitleText != null ? _subtitleText.text : string.Empty;
        public Texture2D RibbonTexture => _ribbonTexture;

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

            var host = new GameObject("RpgBattleCinematicsOverlayDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgBattleCinematicsOverlayDirector>();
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
            if (!Application.isPlaying)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _pollTimer -= dt;
            if (_pollTimer <= 0f)
            {
                _pollTimer = PollInterval;
                PollBattleState();
            }

            if (_isPlaying)
            {
                StepAnimation(dt);
            }
        }

        private void PollBattleState()
        {
            bool inBattle = RpgBattleActivity.AnyBattleInProgress();

            if (inBattle && !_wasInBattle)
            {
                TriggerStinger(BattleStingerKind.BattleStart);
            }
            else if (!inBattle && _wasInBattle && _isPlaying)
            {
                CancelStinger();
            }

            _wasInBattle = inBattle;
        }

        public void EnsureVisualsBuilt()
        {
            SubscribeLocalization();
            if (_canvasRoot != null)
            {
                return;
            }

            _ribbonTexture = BuildFeatheredRibbonTexture(64, 16);

            _canvasRoot = new GameObject("BattleCinematicsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = OverlaySortingOrder;
            _canvas.overrideSorting = true;

            var scaler = _canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Color barColor = new Color(0.03f, 0.04f, 0.08f, 0.92f);
            Color brassTrim = new Color(0.80f, 0.64f, 0.36f, 0.88f);

            _topBarRect = CreateLetterboxBar("TopLetterboxBar", _canvasRoot.transform, isTop: true, barColor, brassTrim);
            _bottomBarRect = CreateLetterboxBar("BottomLetterboxBar", _canvasRoot.transform, isTop: false, barColor, brassTrim);

            var ribbonGo = new GameObject("BattleStingerRibbon", typeof(RectTransform), typeof(CanvasGroup));
            ribbonGo.transform.SetParent(_canvasRoot.transform, false);
            _ribbonRect = ribbonGo.GetComponent<RectTransform>();
            _ribbonRect.anchorMin = new Vector2(0.5f, 0.78f);
            _ribbonRect.anchorMax = new Vector2(0.5f, 0.78f);
            _ribbonRect.pivot = new Vector2(0.5f, 0.5f);
            _ribbonRect.sizeDelta = new Vector2(720f, 84f);
            _ribbonRect.anchoredPosition = Vector2.zero;

            _ribbonGroup = ribbonGo.GetComponent<CanvasGroup>();
            _ribbonGroup.alpha = 0f;
            _ribbonGroup.interactable = false;
            _ribbonGroup.blocksRaycasts = false;

            var bgGo = new GameObject("StingerBackdrop", typeof(RectTransform), typeof(RawImage));
            bgGo.transform.SetParent(_ribbonRect, false);
            var bgRect = bgGo.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            _ribbonBackdrop = bgGo.GetComponent<RawImage>();
            _ribbonBackdrop.texture = _ribbonTexture;
            _ribbonBackdrop.color = new Color(0.05f, 0.08f, 0.14f, 0.86f);
            _ribbonBackdrop.raycastTarget = false;

            _topRuleRect = CreateHorizontalRule("StingerTopRule", _ribbonRect, 34f, brassTrim);
            _bottomRuleRect = CreateHorizontalRule("StingerBottomRule", _ribbonRect, -34f, brassTrim);

            Font font = RpgUiLocalization.ResolveUiTextFont();
            _titleText = CreateLabel("StingerTitle", _ribbonRect, 10f, 34, FontStyle.Bold,
                new Color(0.98f, 0.94f, 0.84f, 1f), font);
            _subtitleText = CreateLabel("StingerSubtitle", _ribbonRect, -18f, 16, FontStyle.Normal,
                new Color(0.86f, 0.75f, 0.52f, 0.95f), font);
        }

        public void TriggerStinger(BattleStingerKind kind, string customTitle = null, string customSubtitle = null)
        {
            EnsureVisualsBuilt();
            _activeKind = kind;

            ResolveDefaultCopy(kind, out string defaultTitle, out string defaultSubtitle, out Color accentColor);
            _hasCustomTitle = !string.IsNullOrWhiteSpace(customTitle);
            _hasCustomSubtitle = !string.IsNullOrWhiteSpace(customSubtitle);
            Font font = RpgUiLocalization.ResolveUiTextFont();
            if (font != null)
            {
                _titleText.font = font;
                _subtitleText.font = font;
            }

            _titleText.text = _hasCustomTitle ? customTitle.Trim() : defaultTitle;
            _subtitleText.text = _hasCustomSubtitle ? customSubtitle.Trim() : defaultSubtitle;
            _titleText.color = accentColor;

            _elapsed = 0f;
            _isPlaying = true;
            _canvasRoot.SetActive(true);
            StepAnimation(0f);
        }

        public void CancelStinger()
        {
            _isPlaying = false;
            _elapsed = 0f;
            _hasCustomTitle = false;
            _hasCustomSubtitle = false;
            if (_canvasRoot != null)
            {
                ApplyPose(0f, 0f, 0f, 1f);
                _canvasRoot.SetActive(false);
            }
        }

        public void StepAnimation(float deltaTime)
        {
            if (_canvasRoot == null || !_isPlaying)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(deltaTime, 0f));

            if (_elapsed >= TotalDuration)
            {
                CancelStinger();
                return;
            }

            float alpha;
            float barHeight;
            float slideX;
            float ruleScale;

            if (_elapsed <= StingerInDuration)
            {
                float t = Mathf.Clamp01(_elapsed / StingerInDuration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                alpha = eased;
                barHeight = MaxBarHeightPx * eased;
                slideX = Mathf.Lerp(-32f, 0f, eased);
                ruleScale = Mathf.Lerp(0.18f, 1f, eased);
            }
            else if (_elapsed <= StingerInDuration + StingerHoldDuration)
            {
                alpha = 1f;
                barHeight = MaxBarHeightPx;
                slideX = 0f;
                ruleScale = 1f;
            }
            else
            {
                float outT = Mathf.Clamp01((_elapsed - StingerInDuration - StingerHoldDuration) / StingerOutDuration);
                float eased = outT * outT;
                alpha = 1f - eased;
                barHeight = MaxBarHeightPx * (1f - eased);
                slideX = Mathf.Lerp(0f, 24f, eased);
                ruleScale = 1f;
            }

            ApplyPose(alpha, barHeight, slideX, ruleScale);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _isPlaying = false;
            _hasCustomTitle = false;
            _hasCustomSubtitle = false;
            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _topBarRect = null;
                _bottomBarRect = null;
                _ribbonRect = null;
                _topRuleRect = null;
                _bottomRuleRect = null;
                _ribbonGroup = null;
                _ribbonBackdrop = null;
                _titleText = null;
                _subtitleText = null;
            }

            if (_ribbonTexture != null)
            {
                RpgPresentationMath.DestroySafe(_ribbonTexture);
                _ribbonTexture = null;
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
            Font font = RpgUiLocalization.ResolveUiTextFont();
            if (font != null)
            {
                if (_titleText != null)
                {
                    _titleText.font = font;
                }

                if (_subtitleText != null)
                {
                    _subtitleText.font = font;
                }
            }

            if (!_isPlaying)
            {
                return;
            }

            ResolveDefaultCopy(_activeKind, out string defaultTitle, out string defaultSubtitle, out _);
            if (!_hasCustomTitle && _titleText != null)
            {
                _titleText.text = defaultTitle;
            }

            if (!_hasCustomSubtitle && _subtitleText != null)
            {
                _subtitleText.text = defaultSubtitle;
            }
        }

        public static void ResolveDefaultCopy(
            BattleStingerKind kind,
            out string title,
            out string subtitle,
            out Color titleColor)
        {
            switch (kind)
            {
                case BattleStingerKind.GuardBreak:
                    title = RpgUiLocalization.Get("fx.battle_stinger.guard_break.title");
                    subtitle = RpgUiLocalization.Get("fx.battle_stinger.guard_break.subtitle");
                    titleColor = new Color(1.00f, 0.80f, 0.36f, 1f);
                    break;

                case BattleStingerKind.Victory:
                    title = RpgUiLocalization.Get("fx.battle_stinger.victory.title");
                    subtitle = RpgUiLocalization.Get("fx.battle_stinger.victory.subtitle");
                    titleColor = new Color(0.98f, 0.94f, 0.72f, 1f);
                    break;

                default:
                    title = RpgUiLocalization.Get("fx.battle_stinger.engaged.title");
                    subtitle = RpgUiLocalization.Get("fx.battle_stinger.engaged.subtitle");
                    titleColor = new Color(0.98f, 0.94f, 0.86f, 1f);
                    break;
            }
        }

        private void ApplyPose(float alpha, float barHeight, float slideX, float ruleScale)
        {
            if (_topBarRect != null)
            {
                _topBarRect.sizeDelta = new Vector2(0f, barHeight);
            }

            if (_bottomBarRect != null)
            {
                _bottomBarRect.sizeDelta = new Vector2(0f, barHeight);
            }

            if (_ribbonGroup != null)
            {
                _ribbonGroup.alpha = alpha;
            }

            if (_ribbonRect != null)
            {
                _ribbonRect.anchoredPosition = new Vector2(slideX, 0f);
            }

            if (_topRuleRect != null)
            {
                _topRuleRect.localScale = new Vector3(ruleScale, 1f, 1f);
            }

            if (_bottomRuleRect != null)
            {
                _bottomRuleRect.localScale = new Vector3(ruleScale, 1f, 1f);
            }
        }

        private static RectTransform CreateLetterboxBar(
            string name,
            Transform parent,
            bool isTop,
            Color barColor,
            Color trimColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = isTop ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
            rect.anchorMax = isTop ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
            rect.pivot = isTop ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;

            var img = go.GetComponent<Image>();
            img.color = barColor;
            img.raycastTarget = false;

            var trimGo = new GameObject(name + "_Trim", typeof(RectTransform), typeof(Image));
            trimGo.transform.SetParent(rect, false);
            var trimRect = trimGo.GetComponent<RectTransform>();
            trimRect.anchorMin = isTop ? new Vector2(0f, 0f) : new Vector2(0f, 1f);
            trimRect.anchorMax = isTop ? new Vector2(1f, 0f) : new Vector2(1f, 1f);
            trimRect.pivot = new Vector2(0.5f, 0.5f);
            trimRect.sizeDelta = new Vector2(0f, 1.5f);
            trimRect.anchoredPosition = Vector2.zero;

            var trimImg = trimGo.GetComponent<Image>();
            trimImg.color = trimColor;
            trimImg.raycastTarget = false;

            return rect;
        }

        private static RectTransform CreateHorizontalRule(string name, Transform parent, float yOffset, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(500f, 2f);
            rect.anchoredPosition = new Vector2(0f, yOffset);

            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rect;
        }

        private static Text CreateLabel(
            string name,
            Transform parent,
            float yOffset,
            int fontSize,
            FontStyle style,
            Color color,
            Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(540f, 44f);
            rect.anchoredPosition = new Vector2(0f, yOffset);

            var text = go.GetComponent<Text>();
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.04f, 0.05f, 0.09f, 0.94f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            return text;
        }

        private static Texture2D BuildFeatheredRibbonTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBattleCinematics_Ribbon"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = (y / (float)(height - 1)) * 2f - 1f;
                float vy = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(ny), 4f) * 0.25f);
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float)(width - 1)) * 2f - 1f;
                    float vx = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 1f, Mathf.Abs(nx)));
                    pixels[y * width + x] = new Color(1f, 1f, 1f, vx * vy);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }
    }
}
