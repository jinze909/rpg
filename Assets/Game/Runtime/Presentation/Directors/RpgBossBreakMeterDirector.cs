using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Non-blocking ink-and-brass pixel-art enemy/boss resonance stagger &amp; break meter.
    /// Renders 1..6 point-filtered pixel shield pips (intact vs shattered), a break-flash
    /// pulse when poise reaches zero, single-language RpgUiLocalization copy, portrait-safe
    /// 320x800 clamping, and stays inactive until synced or when combat ends.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgBossBreakMeterDirector : MonoBehaviour
    {
        public const int MaxShieldPips = 6;
        private const int MeterSortingOrder = 162;
        private const float DefaultMeterWidth = 208f;
        private const float MeterHeight = 30f;
        private const float TopOffsetPx = 112f;
        private const float PipSizePx = 14f;
        private const float PipGapPx = 4f;
        private const float BreakPulseDuration = 0.45f;
        private const float ContextPollInterval = 0.35f;

        private static readonly Color BorderNormalColor = new Color(0.84f, 0.72f, 0.44f, 0.95f);
        private static readonly Color BorderBrokenColor = new Color(0.98f, 0.44f, 0.34f, 0.98f);
        private static readonly Color InnerFillColor = new Color(0.08f, 0.09f, 0.13f, 0.90f);
        private static readonly Color IntactPipColor = new Color(0.94f, 0.78f, 0.38f, 1f);
        private static readonly Color CrackedPipColor = new Color(0.36f, 0.34f, 0.40f, 0.72f);
        private static readonly Color BrokenTextColor = new Color(1.00f, 0.56f, 0.42f, 1f);
        private static readonly Color NormalTextColor = new Color(0.95f, 0.91f, 0.80f, 1f);

        private static RpgBossBreakMeterDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _meterRect;
        private RawImage _borderImage;
        private Text _statusLabel;
        private Texture2D _intactShieldTexture;
        private Texture2D _crackedShieldTexture;
        private readonly List<RawImage> _pipImages = new List<RawImage>(MaxShieldPips);

        private int _currentShields;
        private int _maxShields;
        private string _appliedLanguage = string.Empty;
        private bool _localeSubscribed;
        private float _lastViewportWidth;
        private float _breakFlashTimer;
        private float _pulseClock;
        private float _pollTimer;
        private bool _isActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static RpgBossBreakMeterDirector Instance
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
        public Canvas MeterCanvas => _canvas;
        public RectTransform MeterRect => _meterRect;
        public Texture2D IntactShieldTexture => _intactShieldTexture;
        public Texture2D CrackedShieldTexture => _crackedShieldTexture;
        public int CurrentShields => _currentShields;
        public int MaxShields => _maxShields;
        public bool IsBroken => _isActive && _maxShields > 0 && _currentShields == 0;
        public bool IsMeterVisible => _isActive && _canvasRoot != null && _canvasRoot.activeSelf;
        public float BreakFlashRemaining => _breakFlashTimer;
        public string StatusLabelText => _statusLabel != null ? _statusLabel.text : string.Empty;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgBossBreakMeterDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgBossBreakMeterDirector>();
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
            if (!Application.isPlaying || !_isActive)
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
                    HideMeter();
                    return;
                }
            }

            StepMeter(dt, Screen.width);
        }

        public void SetShields(int current, int max)
        {
            EnsureVisualsBuilt();

            int safeMax = Mathf.Clamp(max, 1, MaxShieldPips);
            int safeCurrent = Mathf.Clamp(current, 0, safeMax);

            if (_isActive && safeCurrent < _currentShields)
            {
                _breakFlashTimer = BreakPulseDuration;
            }

            _maxShields = safeMax;
            _currentShields = safeCurrent;
            _isActive = true;
            _pollTimer = ContextPollInterval;
            _lastViewportWidth = Screen.width;

            RefreshAppearance(_lastViewportWidth);
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }
        }

        public void HideMeter()
        {
            _isActive = false;
            _breakFlashTimer = 0f;
            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepMeter(float deltaTime, float viewportWidth)
        {
            if (!_isActive || _canvasRoot == null)
            {
                return;
            }

            _lastViewportWidth = viewportWidth;
            float dt = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            _pulseClock += dt;
            if (_pulseClock > 1000f)
            {
                _pulseClock -= 1000f;
            }

            if (_breakFlashTimer > 0f)
            {
                _breakFlashTimer = Mathf.Max(0f, _breakFlashTimer - dt);
            }

            if (!string.Equals(_appliedLanguage, RpgUiLocalization.Language, StringComparison.Ordinal))
            {
                RefreshAppearance(viewportWidth);
            }
            else
            {
                _meterRect.sizeDelta = new Vector2(LayoutMeterWidth(viewportWidth), MeterHeight);
                ApplyPulseVisuals();
            }
        }

        public static float LayoutMeterWidth(float screenWidth)
        {
            float safeScreen = RpgPresentationMath.SanitizeFinite(screenWidth, 320f);
            if (safeScreen <= 0f)
            {
                return DefaultMeterWidth;
            }

            float maxAllowed = Mathf.Max(152f, safeScreen - 24f);
            return Mathf.Min(DefaultMeterWidth, maxAllowed);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _isActive = false;
            _breakFlashTimer = 0f;
            _appliedLanguage = string.Empty;
            _lastViewportWidth = 0f;
            _pipImages.Clear();

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _meterRect = null;
                _borderImage = null;
                _statusLabel = null;
            }

            if (_intactShieldTexture != null)
            {
                RpgPresentationMath.DestroySafe(_intactShieldTexture);
                _intactShieldTexture = null;
            }

            if (_crackedShieldTexture != null)
            {
                RpgPresentationMath.DestroySafe(_crackedShieldTexture);
                _crackedShieldTexture = null;
            }
        }

        private void EnsureVisualsBuilt()
        {
            SubscribeLocalization();
            if (_canvasRoot != null)
            {
                return;
            }

            _intactShieldTexture = BuildShieldTexture("RpgBossShieldIntact", new[]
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

            _crackedShieldTexture = BuildShieldTexture("RpgBossShieldCracked", new[]
            {
                "..#####..",
                ".#oo#oo#.",
                ".#o.#.o#.",
                ".#o#..o#.",
                ".#..#oo#.",
                "..#.#o#..",
                "..#o#.#..",
                "...#.#...",
                "....#...."
            });

            _canvasRoot = new GameObject("BossBreakMeterCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = MeterSortingOrder;
            _canvas.pixelPerfect = true;

            var frameGo = new GameObject("BreakMeterFrame", typeof(RectTransform), typeof(RawImage));
            frameGo.transform.SetParent(_canvasRoot.transform, false);
            _meterRect = frameGo.GetComponent<RectTransform>();
            _meterRect.anchorMin = new Vector2(0.5f, 1f);
            _meterRect.anchorMax = new Vector2(0.5f, 1f);
            _meterRect.pivot = new Vector2(0.5f, 1f);
            _meterRect.sizeDelta = new Vector2(LayoutMeterWidth(Screen.width), MeterHeight);
            _meterRect.anchoredPosition = new Vector2(0f, -TopOffsetPx);

            _borderImage = frameGo.GetComponent<RawImage>();
            _borderImage.color = BorderNormalColor;
            _borderImage.raycastTarget = false;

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

            Font font = RpgUiLocalization.ResolveUiTextFont();
            var labelGo = new GameObject("StatusLabel", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(innerGo.transform, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0f, 1f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.sizeDelta = new Vector2(58f, 0f);
            labelRect.anchoredPosition = new Vector2(8f, 0f);

            _statusLabel = labelGo.GetComponent<Text>();
            _statusLabel.font = font;
            _statusLabel.fontSize = 11;
            _statusLabel.fontStyle = FontStyle.Bold;
            _statusLabel.color = NormalTextColor;
            _statusLabel.alignment = TextAnchor.MiddleLeft;
            _statusLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _statusLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _statusLabel.raycastTarget = false;

            _pipImages.Clear();
            for (int i = 0; i < MaxShieldPips; i++)
            {
                var pipGo = new GameObject("ShieldPip_" + i, typeof(RectTransform), typeof(RawImage));
                pipGo.transform.SetParent(innerGo.transform, false);
                var pipRect = pipGo.GetComponent<RectTransform>();
                pipRect.anchorMin = new Vector2(0f, 0.5f);
                pipRect.anchorMax = new Vector2(0f, 0.5f);
                pipRect.pivot = new Vector2(0f, 0.5f);
                pipRect.sizeDelta = new Vector2(PipSizePx, PipSizePx);
                pipRect.anchoredPosition = new Vector2(70f + (i * (PipSizePx + PipGapPx)), 0f);

                var pipImg = pipGo.GetComponent<RawImage>();
                pipImg.texture = _intactShieldTexture;
                pipImg.raycastTarget = false;
                pipGo.SetActive(false);
                _pipImages.Add(pipImg);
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
            if (_canvasRoot == null || _statusLabel == null)
            {
                return;
            }

            if (!_isActive)
            {
                _appliedLanguage = RpgUiLocalization.Language;
                _statusLabel.font = RpgUiLocalization.ResolveUiTextFont();
                return;
            }

            RefreshAppearance(_lastViewportWidth > 0f ? _lastViewportWidth : Screen.width);
        }

        private void RefreshAppearance(float viewportWidth)
        {
            _appliedLanguage = RpgUiLocalization.Language;
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;

            _meterRect.sizeDelta = new Vector2(LayoutMeterWidth(viewportWidth), MeterHeight);
            _statusLabel.font = RpgUiLocalization.ResolveUiTextFont();
            _statusLabel.text = IsBroken
                ? (chinese ? "破防" : "BROKEN")
                : (chinese ? "架势" : "GUARD");
            _statusLabel.color = IsBroken ? BrokenTextColor : NormalTextColor;

            for (int i = 0; i < _pipImages.Count; i++)
            {
                bool inRange = i < _maxShields;
                _pipImages[i].gameObject.SetActive(inRange);
                if (!inRange)
                {
                    continue;
                }

                bool intact = i < _currentShields;
                _pipImages[i].texture = intact ? _intactShieldTexture : _crackedShieldTexture;
                _pipImages[i].color = intact ? IntactPipColor : CrackedPipColor;
            }

            ApplyPulseVisuals();
        }

        private void ApplyPulseVisuals()
        {
            if (_borderImage == null)
            {
                return;
            }

            if (IsBroken)
            {
                float pulse = 0.5f + (0.5f * Mathf.Sin(_pulseClock * 8.5f));
                _borderImage.color = Color.Lerp(BorderNormalColor, BorderBrokenColor, 0.45f + (0.55f * pulse));
            }
            else if (_breakFlashTimer > 0f)
            {
                float weight = Mathf.Clamp01(_breakFlashTimer / BreakPulseDuration);
                _borderImage.color = Color.Lerp(BorderNormalColor, BorderBrokenColor, weight);
            }
            else
            {
                _borderImage.color = BorderNormalColor;
            }
        }

        private static Texture2D BuildShieldTexture(string name, string[] rows)
        {
            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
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
            return tex;
        }

        private static bool IsBattleActive()
        {
            return RpgBattleActivity.AnyBattleInProgress();
        }
    }
}
