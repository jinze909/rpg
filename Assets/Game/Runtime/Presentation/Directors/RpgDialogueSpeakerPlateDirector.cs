using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum SpeakerCrestKind
    {
        HarborWatch,
        Ferryfolk,
        Archivist,
        MineCamp,
        Traveler
    }

    /// <summary>
    /// Non-blocking ink-and-brass pixel-art dialogue speaker nameplate with 9x9 point-filtered
    /// faction/role crest. Anchors cleanly above the dialogue strip, supports single-language
    /// RpgUiLocalization copy, clamps safely for 320x800 portrait viewports, and stays
    /// inactive when no speaker is active.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgDialogueSpeakerPlateDirector : MonoBehaviour
    {
        private const int PlateSortingOrder = 158;
        private const float DefaultPlateWidth = 204f;
        private const float PlateHeight = 32f;
        private const float LeftMarginPx = 18f;
        private const float BottomOffsetPx = 148f;
        private const float SlideDistancePx = 12f;
        private const float FadeSpeed = 8.5f;

        private static readonly Color BorderColor = new Color(0.84f, 0.72f, 0.44f, 0.96f);
        private static readonly Color InnerFillColor = new Color(0.08f, 0.09f, 0.13f, 0.92f);
        private static readonly Color SpeakerTextColor = new Color(0.97f, 0.93f, 0.82f, 1f);
        private static readonly Color RoleTextColor = new Color(0.78f, 0.82f, 0.86f, 0.95f);

        private static RpgDialogueSpeakerPlateDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _plateRect;
        private RawImage _accentTrim;
        private RawImage _crestImage;
        private Text _speakerText;
        private Text _roleText;
        private readonly Dictionary<SpeakerCrestKind, Texture2D> _crestTextures =
            new Dictionary<SpeakerCrestKind, Texture2D>(5);

        private SpeakerCrestKind _currentCrest = SpeakerCrestKind.Traveler;
        private string _customSpeakerName = string.Empty;
        private string _customRoleLabel = string.Empty;
        private string _appliedLanguage = string.Empty;
        private bool _localeSubscribed;
        private float _lastViewportWidth;
        private float _visibilityProgress;
        private bool _isShowing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static RpgDialogueSpeakerPlateDirector Instance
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
        public Canvas PlateCanvas => _canvas;
        public RectTransform PlateRect => _plateRect;
        public bool IsPlateVisible => _canvasRoot != null && _canvasRoot.activeSelf && _visibilityProgress > 0.001f;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public string SpeakerLabelText => _speakerText != null ? _speakerText.text : string.Empty;
        public string RoleLabelText => _roleText != null ? _roleText.text : string.Empty;
        public int CachedTextureCount => _crestTextures.Count;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgDialogueSpeakerPlateDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgDialogueSpeakerPlateDirector>();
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
            if (!Application.isPlaying || (!_isShowing && _visibilityProgress <= 0.001f))
            {
                return;
            }

            StepPlate(Time.unscaledDeltaTime, Screen.width);
        }

        public void ShowSpeaker(SpeakerCrestKind crest, string speakerName = null, string roleLabel = null)
        {
            EnsureVisualsBuilt();

            _currentCrest = crest;
            _customSpeakerName = string.IsNullOrWhiteSpace(speakerName) ? string.Empty : speakerName.Trim();
            _customRoleLabel = string.IsNullOrWhiteSpace(roleLabel) ? string.Empty : roleLabel.Trim();
            _isShowing = true;
            if (_lastViewportWidth <= 0f)
            {
                _lastViewportWidth = Screen.width;
            }

            RefreshAppearance(_lastViewportWidth);
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }
        }

        public void HideSpeaker()
        {
            _isShowing = false;
        }

        public void StepPlate(float deltaTime, float viewportWidth)
        {
            if (_canvasRoot == null)
            {
                return;
            }

            float sanitizedWidth = RpgPresentationMath.SanitizeFinite(viewportWidth, 0f);
            if (sanitizedWidth > 0f)
            {
                _lastViewportWidth = sanitizedWidth;
            }

            float dt = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            if (!string.Equals(_appliedLanguage, RpgUiLocalization.Language, StringComparison.Ordinal))
            {
                RefreshAppearance(sanitizedWidth > 0f ? sanitizedWidth : _lastViewportWidth);
            }

            float target = _isShowing ? 1f : 0f;
            _visibilityProgress = Mathf.MoveTowards(_visibilityProgress, target, dt * FadeSpeed);

            bool shouldBeActive = _isShowing || _visibilityProgress > 0.001f;
            if (_canvasRoot.activeSelf != shouldBeActive)
            {
                _canvasRoot.SetActive(shouldBeActive);
            }

            if (!shouldBeActive)
            {
                _canvasGroup.alpha = 0f;
                return;
            }

            float eased = 1f - ((1f - _visibilityProgress) * (1f - _visibilityProgress));
            _canvasGroup.alpha = eased;
            _plateRect.sizeDelta = new Vector2(LayoutPlateWidth(viewportWidth), PlateHeight);
            _plateRect.anchoredPosition = new Vector2(LeftMarginPx - ((1f - eased) * SlideDistancePx), BottomOffsetPx);
        }

        public Texture2D GetCrestTexture(SpeakerCrestKind kind)
        {
            EnsureCrestTexturesBuilt();
            return _crestTextures.TryGetValue(kind, out Texture2D tex) ? tex : null;
        }

        public static void ResolveCrestStyle(
            SpeakerCrestKind kind,
            out string defaultSpeaker,
            out string defaultRole,
            out Color accentColor)
        {
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            switch (kind)
            {
                case SpeakerCrestKind.HarborWatch:
                    defaultSpeaker = chinese ? "韩峤" : "Han Qiao";
                    defaultRole = chinese ? "渡口守望" : "Harbor Watch";
                    accentColor = new Color(0.92f, 0.74f, 0.36f, 1f);
                    break;

                case SpeakerCrestKind.Ferryfolk:
                    defaultSpeaker = chinese ? "老船工" : "Ferryman";
                    defaultRole = chinese ? "白水渡口" : "Whitewater Ferry";
                    accentColor = new Color(0.42f, 0.80f, 0.88f, 1f);
                    break;

                case SpeakerCrestKind.Archivist:
                    defaultSpeaker = chinese ? "档案书记" : "Harbor Archivist";
                    defaultRole = chinese ? "旧档库" : "Harbor Archive";
                    accentColor = new Color(0.84f, 0.76f, 0.56f, 1f);
                    break;

                case SpeakerCrestKind.MineCamp:
                    defaultSpeaker = chinese ? "矿营执事" : "Camp Steward";
                    defaultRole = chinese ? "山南矿营" : "Mine Camp";
                    accentColor = new Color(0.92f, 0.54f, 0.36f, 1f);
                    break;

                default:
                    defaultSpeaker = chinese ? "行客" : "Traveler";
                    defaultRole = chinese ? "钟岭同行" : "Echo Well Party";
                    accentColor = new Color(0.56f, 0.88f, 0.68f, 1f);
                    break;
            }
        }

        public static float LayoutPlateWidth(float screenWidth)
        {
            float safeScreen = RpgPresentationMath.SanitizeFinite(screenWidth, 320f);
            if (safeScreen <= 0f)
            {
                return DefaultPlateWidth;
            }

            float maxAllowed = Mathf.Max(148f, safeScreen - (LeftMarginPx * 2f));
            return Mathf.Min(DefaultPlateWidth, maxAllowed);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _isShowing = false;
            _visibilityProgress = 0f;
            _appliedLanguage = string.Empty;
            _lastViewportWidth = 0f;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _plateRect = null;
                _accentTrim = null;
                _crestImage = null;
                _speakerText = null;
                _roleText = null;
            }

            foreach (KeyValuePair<SpeakerCrestKind, Texture2D> kvp in _crestTextures)
            {
                if (kvp.Value != null)
                {
                    RpgPresentationMath.DestroySafe(kvp.Value);
                }
            }

            _crestTextures.Clear();
        }

        private void EnsureVisualsBuilt()
        {
            SubscribeLocalization();
            if (_canvasRoot != null)
            {
                return;
            }

            EnsureCrestTexturesBuilt();

            _canvasRoot = new GameObject("DialogueSpeakerPlateCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = PlateSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var frameGo = new GameObject("SpeakerPlateFrame", typeof(RectTransform), typeof(RawImage));
            frameGo.transform.SetParent(_canvasRoot.transform, false);
            _plateRect = frameGo.GetComponent<RectTransform>();
            _plateRect.anchorMin = Vector2.zero;
            _plateRect.anchorMax = Vector2.zero;
            _plateRect.pivot = Vector2.zero;
            _plateRect.sizeDelta = new Vector2(LayoutPlateWidth(Screen.width), PlateHeight);
            _plateRect.anchoredPosition = new Vector2(LeftMarginPx, BottomOffsetPx);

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

            var accentGo = new GameObject("AccentTrim", typeof(RectTransform), typeof(RawImage));
            accentGo.transform.SetParent(innerGo.transform, false);
            var accentRect = accentGo.GetComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(0f, 1f);
            accentRect.pivot = new Vector2(0f, 0.5f);
            accentRect.sizeDelta = new Vector2(3f, 0f);
            accentRect.anchoredPosition = Vector2.zero;
            _accentTrim = accentGo.GetComponent<RawImage>();
            _accentTrim.raycastTarget = false;

            var crestGo = new GameObject("FactionCrest", typeof(RectTransform), typeof(RawImage));
            crestGo.transform.SetParent(innerGo.transform, false);
            var crestRect = crestGo.GetComponent<RectTransform>();
            crestRect.anchorMin = new Vector2(0f, 0.5f);
            crestRect.anchorMax = new Vector2(0f, 0.5f);
            crestRect.pivot = new Vector2(0f, 0.5f);
            crestRect.sizeDelta = new Vector2(16f, 16f);
            crestRect.anchoredPosition = new Vector2(8f, 0f);
            _crestImage = crestGo.GetComponent<RawImage>();
            _crestImage.raycastTarget = false;

            Font font = RpgUiLocalization.ResolveUiTextFont();

            var nameGo = new GameObject("SpeakerNameLabel", typeof(RectTransform), typeof(Text));
            nameGo.transform.SetParent(innerGo.transform, false);
            var nameRect = nameGo.GetComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 0.45f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.offsetMin = new Vector2(28f, 0f);
            nameRect.offsetMax = new Vector2(-8f, -1f);
            _speakerText = nameGo.GetComponent<Text>();
            _speakerText.font = font;
            _speakerText.fontSize = 11;
            _speakerText.fontStyle = FontStyle.Bold;
            _speakerText.color = SpeakerTextColor;
            _speakerText.alignment = TextAnchor.LowerLeft;
            _speakerText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _speakerText.verticalOverflow = VerticalWrapMode.Overflow;
            _speakerText.raycastTarget = false;

            var roleGo = new GameObject("SpeakerRoleLabel", typeof(RectTransform), typeof(Text));
            roleGo.transform.SetParent(innerGo.transform, false);
            var roleRect = roleGo.GetComponent<RectTransform>();
            roleRect.anchorMin = new Vector2(0f, 0f);
            roleRect.anchorMax = new Vector2(1f, 0.45f);
            roleRect.offsetMin = new Vector2(28f, 1f);
            roleRect.offsetMax = new Vector2(-8f, 0f);
            _roleText = roleGo.GetComponent<Text>();
            _roleText.font = font;
            _roleText.fontSize = 9;
            _roleText.fontStyle = FontStyle.Normal;
            _roleText.color = RoleTextColor;
            _roleText.alignment = TextAnchor.UpperLeft;
            _roleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _roleText.verticalOverflow = VerticalWrapMode.Overflow;
            _roleText.raycastTarget = false;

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
            if (_canvasRoot == null || _speakerText == null || _roleText == null)
            {
                return;
            }

            if (!_isShowing && _visibilityProgress <= 0.001f)
            {
                _appliedLanguage = RpgUiLocalization.Language;
                Font font = RpgUiLocalization.ResolveUiTextFont();
                _speakerText.font = font;
                _roleText.font = font;
                return;
            }

            RefreshAppearance(_lastViewportWidth > 0f ? _lastViewportWidth : Screen.width);
        }

        private void RefreshAppearance(float viewportWidth)
        {
            _appliedLanguage = RpgUiLocalization.Language;
            ResolveCrestStyle(_currentCrest, out string defaultSpeaker, out string defaultRole, out Color accent);

            Font font = RpgUiLocalization.ResolveUiTextFont();
            _plateRect.sizeDelta = new Vector2(LayoutPlateWidth(viewportWidth), PlateHeight);
            _accentTrim.color = accent;
            _crestImage.texture = GetCrestTexture(_currentCrest);
            _crestImage.color = accent;
            _speakerText.font = font;
            _speakerText.text = string.IsNullOrEmpty(_customSpeakerName) ? defaultSpeaker : _customSpeakerName;
            _roleText.font = font;
            _roleText.text = string.IsNullOrEmpty(_customRoleLabel) ? defaultRole : _customRoleLabel;
        }

        private void EnsureCrestTexturesBuilt()
        {
            if (_crestTextures.Count == 5)
            {
                return;
            }

            RegisterCrest(SpeakerCrestKind.HarborWatch, new[]
            {
                "....#....",
                "...#O#...",
                "..#####..",
                "..#oOo#..",
                "..#OOO#..",
                "..#oOo#..",
                "..#####..",
                "...#o#...",
                "..#####.."
            });

            RegisterCrest(SpeakerCrestKind.Ferryfolk, new[]
            {
                "....#....",
                "...#o#...",
                "..#oOo#..",
                ".#oOOOo#.",
                "#########",
                ".#ooooo#.",
                "..#####..",
                "#.#.#.#.#",
                ".#.#.#.#."
            });

            RegisterCrest(SpeakerCrestKind.Archivist, new[]
            {
                ".#######.",
                ".#ooooo#.",
                ".#oOOOo#.",
                ".#ooooo#.",
                ".#oOOOo#.",
                ".#ooooo#.",
                ".#ooO#o#.",
                ".#ooooo#.",
                ".#######."
            });

            RegisterCrest(SpeakerCrestKind.MineCamp, new[]
            {
                "..#####..",
                ".#oOOOo#.",
                "#o#...#o#",
                "...#o#...",
                "...#o#...",
                "...#o#...",
                "...#o#...",
                "...#o#...",
                "...###..."
            });

            RegisterCrest(SpeakerCrestKind.Traveler, new[]
            {
                "....#....",
                "...#O#...",
                "..#oOo#..",
                ".#oOOOo#.",
                "#OOOOOOO#",
                ".#oOOOo#.",
                "..#oOo#..",
                "...#O#...",
                "....#...."
            });
        }

        private void RegisterCrest(SpeakerCrestKind kind, string[] rows)
        {
            if (_crestTextures.ContainsKey(kind))
            {
                return;
            }

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgSpeakerCrest_" + kind,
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
            _crestTextures[kind] = tex;
        }
    }
}
