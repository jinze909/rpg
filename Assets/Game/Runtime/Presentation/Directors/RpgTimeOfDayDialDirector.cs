using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum TimeOfDayPhase
    {
        Dawn,
        Day,
        Dusk,
        Night
    }

    /// <summary>
    /// Non-blocking ink-and-brass pixel-art time-of-day dial badge director.
    /// Displays a 9x9 point-filtered celestial icon (dawn, day, dusk, night),
    /// localized phase label, and HH:MM clock with a smooth phase-shift pulse;
    /// stays completely inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgTimeOfDayDialDirector : MonoBehaviour
    {
        private const int DialSortingOrder = 152;
        private const float DefaultDialWidth = 112f;
        private const float DialHeight = 30f;
        private const float RightOffsetPx = 12f;
        private const float TopOffsetPx = 12f;
        private const float PhasePulseDuration = 0.55f;
        private const float MinutesPerDay = 1440f;

        private static readonly Color BackdropColor = new Color(0.06f, 0.07f, 0.11f, 0.86f);
        private static readonly Color DawnAccentColor = new Color(0.95f, 0.66f, 0.52f, 0.98f);
        private static readonly Color DayAccentColor = new Color(0.96f, 0.84f, 0.44f, 0.98f);
        private static readonly Color DuskAccentColor = new Color(0.90f, 0.50f, 0.32f, 0.98f);
        private static readonly Color NightAccentColor = new Color(0.68f, 0.78f, 0.96f, 0.98f);
        private static readonly Color ClockTextColor = new Color(0.97f, 0.94f, 0.86f, 1f);

        private static RpgTimeOfDayDialDirector _instance;

        private readonly Dictionary<TimeOfDayPhase, Texture2D> _phaseIcons =
            new Dictionary<TimeOfDayPhase, Texture2D>();

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _dialRect;
        private RawImage _trimRuleImage;
        private RawImage _iconImage;
        private Text _phaseLabel;
        private Text _clockLabel;

        private TimeOfDayPhase _currentPhase = TimeOfDayPhase.Day;
        private float _timeOfDayMinutes = 480f;
        private float _pulseRemaining;
        private string _appliedLanguage = string.Empty;
        private bool _hasInitializedPhase;
        private bool _isVisible;
        private float _lastViewportWidth;
        private bool _isSubscribedToLocaleChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static RpgTimeOfDayDialDirector Instance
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
        public Canvas DialCanvas => _canvas;
        public RectTransform DialRect => _dialRect;
        public Texture2D CurrentPhaseIcon => _iconImage != null ? _iconImage.texture as Texture2D : null;
        public TimeOfDayPhase CurrentPhase => _currentPhase;
        public bool IsDialVisible => _isVisible && _canvasRoot != null && _canvasRoot.activeSelf;
        public float TransitionPulseRatio => PhasePulseDuration > 0f ? Mathf.Clamp01(_pulseRemaining / PhasePulseDuration) : 0f;
        public string PhaseLabelText => _phaseLabel != null ? _phaseLabel.text : string.Empty;
        public string ClockLabelText => _clockLabel != null ? _clockLabel.text : string.Empty;
        public int CachedIconCount => _phaseIcons.Count;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgTimeOfDayDialDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgTimeOfDayDialDirector>();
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

            StepDial(Time.unscaledDeltaTime, Screen.width);
        }

        public void ShowTime(float timeOfDayMinutes, float viewportWidth = 0f)
        {
            EnsureVisualsBuilt();

            float normalized = NormalizeMinutes(timeOfDayMinutes);
            TimeOfDayPhase nextPhase = ResolvePhase(normalized);
            bool phaseChanged = _hasInitializedPhase && nextPhase != _currentPhase;

            _timeOfDayMinutes = normalized;
            _currentPhase = nextPhase;
            _hasInitializedPhase = true;
            _isVisible = true;

            if (phaseChanged)
            {
                _pulseRemaining = PhasePulseDuration;
            }

            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            float safeWidth = viewportWidth > 0f ? viewportWidth : Screen.width;
            ApplyVisualState(safeWidth);
        }

        public void HideDial()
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

        public void StepDial(float deltaTime, float viewportWidth)
        {
            if (!_isVisible)
            {
                return;
            }

            float dt = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            if (_pulseRemaining > 0f)
            {
                _pulseRemaining = Mathf.Max(0f, _pulseRemaining - dt);
            }

            ApplyVisualState(viewportWidth);
        }

        public static float NormalizeMinutes(float timeOfDayMinutes)
        {
            float safe = RpgPresentationMath.SanitizeFinite(timeOfDayMinutes, 480f);
            float wrapped = safe % MinutesPerDay;
            return wrapped < 0f ? wrapped + MinutesPerDay : wrapped;
        }

        public static TimeOfDayPhase ResolvePhase(float timeOfDayMinutes)
        {
            float minutes = NormalizeMinutes(timeOfDayMinutes);
            if (minutes >= 300f && minutes < 480f)
            {
                return TimeOfDayPhase.Dawn;
            }

            if (minutes >= 480f && minutes < 1020f)
            {
                return TimeOfDayPhase.Day;
            }

            if (minutes >= 1020f && minutes < 1200f)
            {
                return TimeOfDayPhase.Dusk;
            }

            return TimeOfDayPhase.Night;
        }

        public static string FormatClock(float timeOfDayMinutes)
        {
            int totalMinutes = Mathf.FloorToInt(NormalizeMinutes(timeOfDayMinutes));
            int hours = (totalMinutes / 60) % 24;
            int mins = totalMinutes % 60;
            return string.Format("{0:00}:{1:00}", hours, mins);
        }

        public static string ResolvePhaseLabel(TimeOfDayPhase phase)
        {
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            switch (phase)
            {
                case TimeOfDayPhase.Dawn:
                    return chinese ? "拂晓" : "DAWN";

                case TimeOfDayPhase.Dusk:
                    return chinese ? "薄暮" : "DUSK";

                case TimeOfDayPhase.Night:
                    return chinese ? "三更" : "NIGHT";

                default:
                    return chinese ? "白昼" : "DAY";
            }
        }

        public static Color ResolveAccentColor(TimeOfDayPhase phase)
        {
            switch (phase)
            {
                case TimeOfDayPhase.Dawn:
                    return DawnAccentColor;

                case TimeOfDayPhase.Dusk:
                    return DuskAccentColor;

                case TimeOfDayPhase.Night:
                    return NightAccentColor;

                default:
                    return DayAccentColor;
            }
        }

        public static float LayoutDialWidth(float screenWidth)
        {
            float safeScreen = RpgPresentationMath.SanitizeFinite(screenWidth, 320f);
            if (safeScreen <= 0f)
            {
                return DefaultDialWidth;
            }

            float maxAllowed = Mathf.Max(88f, safeScreen * 0.38f);
            return Mathf.Min(DefaultDialWidth, maxAllowed);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocaleChanged();
            _isVisible = false;
            _hasInitializedPhase = false;
            _pulseRemaining = 0f;
            _appliedLanguage = string.Empty;
            _lastViewportWidth = 0f;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _dialRect = null;
                _trimRuleImage = null;
                _iconImage = null;
                _phaseLabel = null;
                _clockLabel = null;
            }

            foreach (KeyValuePair<TimeOfDayPhase, Texture2D> pair in _phaseIcons)
            {
                RpgPresentationMath.DestroySafe(pair.Value);
            }

            _phaseIcons.Clear();
        }

        private void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _canvasRoot = new GameObject("TimeOfDayDialCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = DialSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var dialGo = new GameObject("TimeOfDayDialRoot", typeof(RectTransform), typeof(RawImage));
            dialGo.transform.SetParent(_canvasRoot.transform, false);
            _dialRect = dialGo.GetComponent<RectTransform>();
            _dialRect.anchorMin = new Vector2(1f, 1f);
            _dialRect.anchorMax = new Vector2(1f, 1f);
            _dialRect.pivot = new Vector2(1f, 1f);
            _dialRect.sizeDelta = new Vector2(LayoutDialWidth(Screen.width), DialHeight);
            _dialRect.anchoredPosition = new Vector2(-RightOffsetPx, -TopOffsetPx);

            var bg = dialGo.GetComponent<RawImage>();
            bg.color = BackdropColor;
            bg.raycastTarget = false;

            var trimGo = new GameObject("BottomTrimRule", typeof(RectTransform), typeof(RawImage));
            trimGo.transform.SetParent(dialGo.transform, false);
            var trimRect = trimGo.GetComponent<RectTransform>();
            trimRect.anchorMin = new Vector2(0f, 0f);
            trimRect.anchorMax = new Vector2(1f, 0f);
            trimRect.pivot = new Vector2(0.5f, 0f);
            trimRect.sizeDelta = new Vector2(0f, 2f);
            trimRect.anchoredPosition = Vector2.zero;
            _trimRuleImage = trimGo.GetComponent<RawImage>();
            _trimRuleImage.color = DayAccentColor;
            _trimRuleImage.raycastTarget = false;

            var iconGo = new GameObject("PhaseIcon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(dialGo.transform, false);
            var iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = new Vector2(16f, 16f);
            iconRect.anchoredPosition = new Vector2(8f, 1f);
            _iconImage = iconGo.GetComponent<RawImage>();
            _iconImage.color = DayAccentColor;
            _iconImage.raycastTarget = false;

            Font font = RpgUiLocalization.ResolveUiTextFont();

            var phaseGo = new GameObject("PhaseLabel", typeof(RectTransform), typeof(Text));
            phaseGo.transform.SetParent(dialGo.transform, false);
            var phaseRect = phaseGo.GetComponent<RectTransform>();
            phaseRect.anchorMin = new Vector2(0f, 0.48f);
            phaseRect.anchorMax = new Vector2(1f, 1f);
            phaseRect.offsetMin = new Vector2(30f, 0f);
            phaseRect.offsetMax = new Vector2(-8f, -2f);
            _phaseLabel = phaseGo.GetComponent<Text>();
            _phaseLabel.font = font;
            _phaseLabel.fontSize = 9;
            _phaseLabel.fontStyle = FontStyle.Bold;
            _phaseLabel.color = DayAccentColor;
            _phaseLabel.alignment = TextAnchor.LowerLeft;
            _phaseLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _phaseLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _phaseLabel.raycastTarget = false;

            var clockGo = new GameObject("ClockLabel", typeof(RectTransform), typeof(Text));
            clockGo.transform.SetParent(dialGo.transform, false);
            var clockRect = clockGo.GetComponent<RectTransform>();
            clockRect.anchorMin = new Vector2(0f, 0f);
            clockRect.anchorMax = new Vector2(1f, 0.52f);
            clockRect.offsetMin = new Vector2(30f, 3f);
            clockRect.offsetMax = new Vector2(-8f, 0f);
            _clockLabel = clockGo.GetComponent<Text>();
            _clockLabel.font = font;
            _clockLabel.fontSize = 11;
            _clockLabel.fontStyle = FontStyle.Bold;
            _clockLabel.color = ClockTextColor;
            _clockLabel.alignment = TextAnchor.UpperLeft;
            _clockLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _clockLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _clockLabel.raycastTarget = false;

            _canvasRoot.SetActive(false);
            SubscribeLocaleChanged();
        }

        private void SubscribeLocaleChanged()
        {
            if (_isSubscribedToLocaleChanged)
            {
                return;
            }

            RpgUiLocalization.Changed += HandleLocaleChanged;
            _isSubscribedToLocaleChanged = true;
        }

        private void UnsubscribeLocaleChanged()
        {
            if (!_isSubscribedToLocaleChanged)
            {
                return;
            }

            RpgUiLocalization.Changed -= HandleLocaleChanged;
            _isSubscribedToLocaleChanged = false;
        }

        private void HandleLocaleChanged()
        {
            if (_canvasRoot == null || !_isVisible)
            {
                return;
            }

            ApplyVisualState(_lastViewportWidth);
        }

        private void ApplyVisualState(float viewportWidth)
        {
            float safeWidth = RpgPresentationMath.SanitizeFinite(viewportWidth, 0f);
            float effectiveWidth = safeWidth > 0f ? safeWidth : _lastViewportWidth;
            if (effectiveWidth > 0f)
            {
                _lastViewportWidth = effectiveWidth;
            }

            _dialRect.sizeDelta = new Vector2(LayoutDialWidth(effectiveWidth), DialHeight);

            Color accent = ResolveAccentColor(_currentPhase);
            float pulse = TransitionPulseRatio;
            float scale = 1f + (pulse * 0.08f);
            _dialRect.localScale = new Vector3(scale, scale, 1f);
            _canvasGroup.alpha = 1f;

            _iconImage.texture = GetOrCreatePhaseIcon(_currentPhase);
            _iconImage.color = Color.Lerp(accent, Color.white, pulse * 0.35f);
            _trimRuleImage.color = accent;
            _phaseLabel.color = accent;

            if (!string.Equals(_appliedLanguage, RpgUiLocalization.Language, StringComparison.Ordinal))
            {
                _appliedLanguage = RpgUiLocalization.Language;
                Font font = RpgUiLocalization.ResolveUiTextFont();
                _phaseLabel.font = font;
                _clockLabel.font = font;
            }

            _phaseLabel.text = ResolvePhaseLabel(_currentPhase);
            _clockLabel.text = FormatClock(_timeOfDayMinutes);
        }

        private Texture2D GetOrCreatePhaseIcon(TimeOfDayPhase phase)
        {
            if (_phaseIcons.TryGetValue(phase, out Texture2D cached) && cached != null)
            {
                return cached;
            }

            Texture2D created = BuildPhaseIconTexture(phase);
            _phaseIcons[phase] = created;
            return created;
        }

        private static Texture2D BuildPhaseIconTexture(TimeOfDayPhase phase)
        {
            string[] rows;
            switch (phase)
            {
                case TimeOfDayPhase.Dawn:
                    rows = new[]
                    {
                        "....O....",
                        ".o..o..o.",
                        "...OOO...",
                        "..OOOOO..",
                        ".OOOOOOO.",
                        "#########",
                        ".#o#o#o#.",
                        ".........",
                        "........."
                    };
                    break;

                case TimeOfDayPhase.Dusk:
                    rows = new[]
                    {
                        ".........",
                        "...OOO...",
                        "..OOOOO..",
                        ".OOOOOOO.",
                        "#########",
                        ".o.OOO.o.",
                        "..o.o.o..",
                        ".........",
                        "........."
                    };
                    break;

                case TimeOfDayPhase.Night:
                    rows = new[]
                    {
                        "....##...",
                        "..##OO#..",
                        ".#OOO#...",
                        ".#OO#....",
                        ".#OO#..o.",
                        ".#OOO#...",
                        "..##OO#..",
                        "....##...",
                        "........."
                    };
                    break;

                default:
                    rows = new[]
                    {
                        "....O....",
                        ".o..o..o.",
                        "..#OOO#..",
                        ".#OOOOO#.",
                        "OoOOOOOoO",
                        ".#OOOOO#.",
                        "..#OOO#..",
                        ".o..o..o.",
                        "....O...."
                    };
                    break;
            }

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgTimeOfDayIcon_" + phase,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.14f, 0.12f, 0.10f, 0.96f);
            Color soft = new Color(0.92f, 0.90f, 0.84f, 0.85f);
            Color core = Color.white;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    pixels[(y * size) + x] = c == 'O' ? core : (c == 'o' ? soft : (c == '#' ? outline : clear));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }
    }
}
