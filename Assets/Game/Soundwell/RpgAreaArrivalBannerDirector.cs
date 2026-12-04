using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Displays a non-blocking ink-and-brass area arrival banner and gentle entry ink fade
    /// whenever the player enters a world exploration scene, inspired by classic HD-2D RPGs.
    /// </summary>
    public sealed class RpgAreaArrivalBannerDirector : MonoBehaviour
    {
        private const int BannerSortingOrder = 65;
        private const float WorldPollInterval = 0.25f;
        private const float CurtainFadeDuration = 0.42f;
        private const float BannerFadeInDuration = 0.38f;
        private const float BannerHoldDuration = 2.20f;
        private const float BannerFadeOutDuration = 0.65f;
        private const float TotalBannerDuration = BannerFadeInDuration + BannerHoldDuration + BannerFadeOutDuration;

        private static RpgAreaArrivalBannerDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RawImage _curtainImage;
        private RectTransform _bannerRect;
        private CanvasGroup _canvasGroup;
        private RectTransform _topRuleRect;
        private RectTransform _bottomRuleRect;
        private Text _titleText;
        private Text _subtitleText;
        private Texture2D _backdropTexture;
        private Texture2D _diamondTexture;

        private bool _isPlayingSequence;
        private bool _curtainEnabled;
        private float _sequenceTime;
        private string _lastSceneShown = string.Empty;
        private string _activeStoryArea;
        private float _worldPollTimer;

        public Canvas BannerCanvas => _canvas;
        public bool IsBannerVisible => _canvasGroup != null && _canvasGroup.alpha > 0.001f;
        public float BannerAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public float CurtainAlpha => _curtainImage != null ? _curtainImage.color.a : 0f;
        public string CurrentTitle => _titleText != null ? _titleText.text : string.Empty;
        public string CurrentSubtitle => _subtitleText != null ? _subtitleText.text : string.Empty;
        public Texture2D BackdropTexture => _backdropTexture;
        public Texture2D DiamondTexture => _diamondTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgAreaArrivalBannerDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgAreaArrivalBannerDirector>();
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
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
        }

        private void Start()
        {
            if (Application.isPlaying)
            {
                TryTriggerForScene(SceneManager.GetActiveScene().name);
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            CleanupVisuals();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive)
            {
                return;
            }

            TryTriggerForScene(scene.name);
        }

        private void TryTriggerForScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) ||
                string.Equals(sceneName, _lastSceneShown, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!TryResolveAreaTitle(sceneName, out string title, out string subtitle))
            {
                return;
            }

            _lastSceneShown = sceneName;
            if (sceneName == SoundwellEntrance.SceneName && HasRoleEncounterPresentation())
                return;

            if (string.Equals(sceneName, SoundwellEntrance.SceneName, StringComparison.Ordinal) &&
                SoundwellUiLocalization.Language != SoundwellUiLocalization.Chinese)
            {
                title = "SOUNDWELL";
                subtitle = "Signal Trial";
            }
            ShowBanner(title, subtitle, includeCurtain: true);
        }

        private void Update()
        {
            if (!Application.isPlaying)
                return;

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _worldPollTimer -= dt;
            if (_worldPollTimer <= 0f)
            {
                _worldPollTimer = WorldPollInterval;
                DismissTrialBannerForRoleEncounter();
                RefreshStoryArea();
            }

            if (_isPlayingSequence)
                StepAnimation(dt);
        }

        private static bool HasRoleEncounterPresentation()
        {
            // The role encounter owns the room as soon as it is installed.
            // Waiting for a first turn leaves its opening HUD behind the banner.
            return UnityEngine.Object.FindFirstObjectByType<OrkRoleEncounter>() != null;
        }

        private void DismissTrialBannerForRoleEncounter()
        {
            if (_isPlayingSequence && _curtainEnabled &&
                _lastSceneShown == SoundwellEntrance.SceneName && HasRoleEncounterPresentation())
                StepAnimation(TotalBannerDuration);
        }

        private void RefreshStoryArea()
        {
            // Authored chapters share Bootstrap; entering a town does not
            // load a Unity scene. Follow the live world camera instead.
            string area = null;
            float frontDepth = float.NegativeInfinity;
            foreach (var world in UnityEngine.Object.FindObjectsByType<RpgStageWorld>(FindObjectsSortMode.None))
            {
                if (!world.isActiveAndEnabled || world.IsDisposed || world.WorldRoot == null ||
                    !world.WorldRoot.gameObject.activeInHierarchy || world.WorldCamera == null ||
                    !world.WorldCamera.isActiveAndEnabled || world.WorldCamera.cullingMask == 0 ||
                    world.WorldCamera.depth <= frontDepth)
                    continue;

                frontDepth = world.WorldCamera.depth;
                area = world is LinchaoSquareWorld ? "Linchao"
                    : world is OldGuardCampWorld ? "OldGuardCamp" : null;
            }

            if (string.Equals(area, _activeStoryArea, StringComparison.Ordinal))
                return;

            _activeStoryArea = area;
            if (area == null)
            {
                if (_isPlayingSequence && !_curtainEnabled)
                    StepAnimation(TotalBannerDuration);
                return;
            }

            if (!TryResolveAreaTitle(area, out string title, out string subtitle))
                return;

            if (SoundwellUiLocalization.Language != SoundwellUiLocalization.Chinese)
            {
                title = area == "Linchao" ? "LINCHAO SQUARE" : "OLD GUARD CAMP";
                subtitle = area == "Linchao" ? "Tide Harbor" : "Night Patrol";
            }

            // The chapter already owns its transition; never dim an active
            // story dialogue or interrupt its existing input.
            ShowBanner(title, subtitle, includeCurtain: false);
        }

        public static bool TryResolveAreaTitle(string sceneName, out string title, out string subtitle)
        {
            title = string.Empty;
            subtitle = string.Empty;

            if (string.IsNullOrWhiteSpace(sceneName))
            {
                return false;
            }

            string lower = sceneName.Trim().ToLowerInvariant();
            if (lower.Contains("title") || lower.Contains("entrance") || lower.Contains("boot") ||
                lower.Contains("battle") || lower.Contains("combat") || lower.Contains("encounter") ||
                lower.Contains("init") || lower.Contains("test"))
            {
                return false;
            }

            if (lower.Contains("linchao") || lower.Contains("square"))
            {
                title = "临潮广场";
                subtitle = "潮汐镇 · 中心石阶";
                return true;
            }

            if (lower.Contains("camp") || lower.Contains("guard"))
            {
                title = "旧守备营";
                subtitle = "夜巡营地 · 残垣哨所";
                return true;
            }

            if (lower.Contains("bridge") || lower.Contains("whitewater"))
            {
                title = "白水桥头";
                subtitle = "海湾渡口 · 守桥夜风";
                return true;
            }

            if (lower.Contains("well") || lower.Contains("soundwell"))
            {
                title = "鸣水关";
                subtitle = "信号试炼";
                return true;
            }

            if (lower.Contains("harbor") || lower.Contains("dock") || lower.Contains("pier"))
            {
                title = "潮声码头";
                subtitle = "渔火泊岸 · 海雾微澜";
                return true;
            }

            title = sceneName.Trim().Replace("_", " ");
            subtitle = "探索区域";
            return true;
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _backdropTexture = BuildFeatheredBackdropTexture(64, 16);
            _diamondTexture = BuildDiamondOrnamentTexture();

            _canvasRoot = new GameObject("AreaArrivalBannerCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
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

            // Layer 1: Gentle scene-entry ink curtain
            var curtainGo = new GameObject("ArrivalInkCurtain", typeof(RectTransform), typeof(RawImage));
            curtainGo.transform.SetParent(_canvasRoot.transform, false);
            var curtainRect = curtainGo.GetComponent<RectTransform>();
            curtainRect.anchorMin = Vector2.zero;
            curtainRect.anchorMax = Vector2.one;
            curtainRect.offsetMin = Vector2.zero;
            curtainRect.offsetMax = Vector2.zero;
            _curtainImage = curtainGo.GetComponent<RawImage>();
            _curtainImage.color = new Color(0.03f, 0.05f, 0.09f, 0f);
            _curtainImage.raycastTarget = false;

            // Layer 2: Brass-framed area arrival banner
            var bannerGo = new GameObject("ArrivalBannerPanel", typeof(RectTransform), typeof(CanvasGroup));
            bannerGo.transform.SetParent(_canvasRoot.transform, false);
            _bannerRect = bannerGo.GetComponent<RectTransform>();
            _bannerRect.anchorMin = new Vector2(0.5f, 0.84f);
            _bannerRect.anchorMax = new Vector2(0.5f, 0.84f);
            _bannerRect.pivot = new Vector2(0.5f, 0.5f);
            _bannerRect.sizeDelta = new Vector2(620f, 96f);
            _bannerRect.anchoredPosition = Vector2.zero;

            _canvasGroup = bannerGo.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var bgGo = new GameObject("BannerInkBackdrop", typeof(RectTransform), typeof(RawImage));
            bgGo.transform.SetParent(_bannerRect, false);
            var bgRect = bgGo.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            var bgImage = bgGo.GetComponent<RawImage>();
            bgImage.texture = _backdropTexture;
            bgImage.color = new Color(0.06f, 0.09f, 0.14f, 0.86f);
            bgImage.raycastTarget = false;

            Color brassColor = new Color(0.85f, 0.70f, 0.41f, 0.92f);
            _topRuleRect = CreateBrassRule("TopBrassRule", _bannerRect, 40f, brassColor);
            _bottomRuleRect = CreateBrassRule("BottomBrassRule", _bannerRect, -40f, brassColor);
            CreateDiamondOrnament("LeftDiamondOrnament", _bannerRect, -220f, brassColor);
            CreateDiamondOrnament("RightDiamondOrnament", _bannerRect, 220f, brassColor);

            Font fallbackFont = SoundwellUiLocalization.PresentationFont(ResolveFallbackFont());
            _titleText = CreateBannerText("AreaTitleText", _bannerRect, 12f, 34, FontStyle.Bold,
                new Color(0.96f, 0.94f, 0.88f, 1f), fallbackFont);
            _subtitleText = CreateBannerText("AreaSubtitleText", _bannerRect, -20f, 18, FontStyle.Normal,
                new Color(0.83f, 0.73f, 0.53f, 0.95f), fallbackFont);
        }

        public void ShowBanner(string title, string subtitle, bool includeCurtain = true)
        {
            EnsureVisualsBuilt();
            _titleText.text = title ?? string.Empty;
            _subtitleText.text = subtitle ?? string.Empty;
            _curtainEnabled = includeCurtain;
            _sequenceTime = 0f;
            _isPlayingSequence = true;
            _canvasRoot.SetActive(true);
            StepAnimation(0f);
        }

        public void StepAnimation(float deltaTime)
        {
            if (_canvasRoot == null || !_isPlayingSequence)
            {
                return;
            }

            _sequenceTime += Mathf.Max(0f, deltaTime);

            // Curtain fade-out
            if (_curtainImage != null)
            {
                float curtainAlpha = 0f;
                if (_curtainEnabled && _sequenceTime < CurtainFadeDuration)
                {
                    float t = Mathf.Clamp01(_sequenceTime / CurtainFadeDuration);
                    float eased = 1f - Mathf.Pow(1f - t, 3f);
                    curtainAlpha = 0.68f * (1f - eased);
                }

                Color c = _curtainImage.color;
                c.a = curtainAlpha;
                _curtainImage.color = c;
            }

            // Banner alpha, glide & brass rule expansion
            if (_sequenceTime <= BannerFadeInDuration)
            {
                float t = Mathf.Clamp01(_sequenceTime / BannerFadeInDuration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                _canvasGroup.alpha = eased;
                _bannerRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(14f, 0f, eased));
                float ruleScale = Mathf.Lerp(0.25f, 1f, eased);
                _topRuleRect.localScale = new Vector3(ruleScale, 1f, 1f);
                _bottomRuleRect.localScale = new Vector3(ruleScale, 1f, 1f);
            }
            else if (_sequenceTime <= BannerFadeInDuration + BannerHoldDuration)
            {
                _canvasGroup.alpha = 1f;
                _bannerRect.anchoredPosition = Vector2.zero;
                _topRuleRect.localScale = Vector3.one;
                _bottomRuleRect.localScale = Vector3.one;
            }
            else if (_sequenceTime < TotalBannerDuration)
            {
                float outTime = _sequenceTime - (BannerFadeInDuration + BannerHoldDuration);
                float t = Mathf.Clamp01(outTime / BannerFadeOutDuration);
                float eased = t * t;
                _canvasGroup.alpha = 1f - eased;
                _bannerRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, 8f, eased));
                _topRuleRect.localScale = Vector3.one;
                _bottomRuleRect.localScale = Vector3.one;
            }
            else
            {
                _canvasGroup.alpha = 0f;
                if (_curtainImage != null)
                {
                    Color c = _curtainImage.color;
                    c.a = 0f;
                    _curtainImage.color = c;
                }

                _isPlayingSequence = false;
                _canvasRoot.SetActive(false);
            }
        }

        public void CleanupVisuals()
        {
            _isPlayingSequence = false;
            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _curtainImage = null;
                _bannerRect = null;
                _canvasGroup = null;
                _topRuleRect = null;
                _bottomRuleRect = null;
                _titleText = null;
                _subtitleText = null;
            }

            if (_backdropTexture != null)
            {
                DestroySafe(_backdropTexture);
                _backdropTexture = null;
            }

            if (_diamondTexture != null)
            {
                DestroySafe(_diamondTexture);
                _diamondTexture = null;
            }
        }

        private RectTransform CreateBrassRule(string name, Transform parent, float yOffset, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(420f, 2f);
            rect.anchoredPosition = new Vector2(0f, yOffset);

            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rect;
        }

        private void CreateDiamondOrnament(string name, Transform parent, float xOffset, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(10f, 10f);
            rect.anchoredPosition = new Vector2(xOffset, 0f);

            var img = go.GetComponent<RawImage>();
            img.texture = _diamondTexture;
            img.color = color;
            img.raycastTarget = false;
        }

        private static Text CreateBannerText(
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
            rect.sizeDelta = new Vector2(440f, 44f);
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
            return text;
        }

        private static Font ResolveFallbackFont()
        {
            try
            {
                return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch
            {
                return null;
            }
        }

        private static Texture2D BuildFeatheredBackdropTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgAreaArrivalBanner_Backdrop"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = (y / (float)(height - 1)) * 2f - 1f;
                float vy = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(ny), 4f) * 0.35f);
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float)(width - 1)) * 2f - 1f;
                    float vx = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, Mathf.Abs(nx)));
                    pixels[y * width + x] = new Color(1f, 1f, 1f, vx * vy);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildDiamondOrnamentTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgAreaArrivalBanner_Diamond"
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dist = Mathf.Abs(x - 2) + Mathf.Abs(y - 2);
                    float alpha = dist <= 1 ? 1f : (dist == 2 ? 0.65f : 0f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
