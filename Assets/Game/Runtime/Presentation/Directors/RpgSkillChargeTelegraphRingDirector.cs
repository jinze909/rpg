using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum SkillTelegraphKind
    {
        AllyChannel,
        EnemyWindup,
        TruceResonance
    }

    /// <summary>
    /// Non-blocking pixel-art skill charge and telegraph aura ring director.
    /// Renders a 15x15 point-filtered stepped geometric ring with cardinal brass ticks
    /// for ally channeling, enemy wind-up telegraphs, and non-violent truce resonance;
    /// stays completely inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgSkillChargeTelegraphRingDirector : MonoBehaviour
    {
        private const int RingSortingOrder = 154;
        private const float BaseRingSizePx = 44f;
        private const float EdgeMarginPx = 24f;
        private const float DefaultDuration = 1.25f;
        private const float FadeInDuration = 0.16f;
        private const float FadeOutDuration = 0.24f;

        private static readonly Color AllyChannelColor = new Color(0.58f, 0.88f, 0.72f, 0.94f);
        private static readonly Color EnemyWindupColor = new Color(0.95f, 0.42f, 0.26f, 0.96f);
        private static readonly Color TruceResonanceColor = new Color(0.92f, 0.82f, 0.48f, 0.94f);

        private static RpgSkillChargeTelegraphRingDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _outerRingRect;
        private RectTransform _innerRingRect;
        private RawImage _outerRingImage;
        private RawImage _innerRingImage;
        private Texture2D _ringTexture;

        private SkillTelegraphKind _currentKind = SkillTelegraphKind.AllyChannel;
        private Vector2 _normalizedAnchor = new Vector2(0.5f, 0.5f);
        private Transform _followTarget;
        private Camera _worldCamera;
        private Vector3 _worldOffset;
        private bool _hasWorldTarget;
        private float _elapsed;
        private float _duration;
        private float _currentScale;
        private float _chargeProgress;
        private bool _isShowing;

        public static RpgSkillChargeTelegraphRingDirector Instance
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
        public Canvas RingCanvas => _canvas;
        public RectTransform OuterRingRect => _outerRingRect;
        public Texture2D RingTexture => _ringTexture;
        public SkillTelegraphKind CurrentKind => _currentKind;
        public bool IsRingVisible => _isShowing && _canvasRoot != null && _canvasRoot.activeSelf;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public float CurrentScale => _currentScale;
        public float ChargeProgress => _chargeProgress;
        public Color CurrentRingColor => _outerRingImage != null ? _outerRingImage.color : Color.clear;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgSkillChargeTelegraphRingDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgSkillChargeTelegraphRingDirector>();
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

            StepRing(Time.unscaledDeltaTime, Screen.width, Screen.height);
        }

        public void ShowRingAtViewport(
            SkillTelegraphKind kind,
            Vector2 normalizedViewportPos,
            float durationSeconds = DefaultDuration)
        {
            EnsureVisualsBuilt();

            _currentKind = kind;
            _hasWorldTarget = false;
            _followTarget = null;
            _worldCamera = null;
            _normalizedAnchor = new Vector2(
                Mathf.Clamp01(SanitizeFinite(normalizedViewportPos.x, 0.5f)),
                Mathf.Clamp01(SanitizeFinite(normalizedViewportPos.y, 0.5f)));
            StartRing(kind, durationSeconds);
        }

        public void ShowRingAboveTarget(
            SkillTelegraphKind kind,
            Transform target,
            Camera worldCamera,
            Vector3 worldOffset,
            float durationSeconds = DefaultDuration)
        {
            EnsureVisualsBuilt();

            _currentKind = kind;
            _followTarget = target;
            _worldCamera = worldCamera;
            _hasWorldTarget = target != null && worldCamera != null;
            _worldOffset = new Vector3(
                SanitizeFinite(worldOffset.x, 0f),
                SanitizeFinite(worldOffset.y, 0f),
                SanitizeFinite(worldOffset.z, 0f));
            _normalizedAnchor = new Vector2(0.5f, 0.5f);
            StartRing(kind, durationSeconds);
        }

        public void DismissRing()
        {
            _isShowing = false;
            _hasWorldTarget = false;
            _followTarget = null;
            _worldCamera = null;
            _elapsed = 0f;
            _chargeProgress = 0f;
            _currentScale = 0f;

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
            }

            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepRing(float deltaTime, float viewportWidth, float viewportHeight)
        {
            if (!_isShowing)
            {
                return;
            }

            if (_hasWorldTarget && (_followTarget == null || !_followTarget.gameObject.activeInHierarchy ||
                _worldCamera == null || !_worldCamera.isActiveAndEnabled))
            {
                DismissRing();
                return;
            }

            float dt = Mathf.Clamp(SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            _elapsed += dt;

            if (_elapsed >= _duration)
            {
                DismissRing();
                return;
            }

            ApplyMotion(_elapsed, viewportWidth, viewportHeight);
        }

        public static Color ResolveRingColor(SkillTelegraphKind kind)
        {
            switch (kind)
            {
                case SkillTelegraphKind.EnemyWindup:
                    return EnemyWindupColor;

                case SkillTelegraphKind.TruceResonance:
                    return TruceResonanceColor;

                default:
                    return AllyChannelColor;
            }
        }

        public static Vector2 ClampRingScreenPosition(
            Vector2 normalizedPos,
            float viewportWidth,
            float viewportHeight)
        {
            float safeW = Mathf.Max(64f, SanitizeFinite(viewportWidth, 320f));
            float safeH = Mathf.Max(64f, SanitizeFinite(viewportHeight, 180f));
            float nx = Mathf.Clamp01(SanitizeFinite(normalizedPos.x, 0.5f));
            float ny = Mathf.Clamp01(SanitizeFinite(normalizedPos.y, 0.5f));

            float marginX = Mathf.Min(EdgeMarginPx, safeW * 0.25f);
            float marginY = Mathf.Min(EdgeMarginPx, safeH * 0.25f);
            return new Vector2(
                Mathf.Clamp(nx * safeW, marginX, safeW - marginX),
                Mathf.Clamp(ny * safeH, marginY, safeH - marginY));
        }

        public void CleanupVisuals()
        {
            _isShowing = false;
            _hasWorldTarget = false;
            _followTarget = null;
            _worldCamera = null;
            _chargeProgress = 0f;
            _currentScale = 0f;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _outerRingRect = null;
                _innerRingRect = null;
                _outerRingImage = null;
                _innerRingImage = null;
            }

            if (_ringTexture != null)
            {
                DestroySafe(_ringTexture);
                _ringTexture = null;
            }
        }

        private void StartRing(SkillTelegraphKind kind, float durationSeconds)
        {
            _duration = Mathf.Clamp(SanitizeFinite(durationSeconds, DefaultDuration), 0.45f, 4.5f);
            _elapsed = 0f;
            _chargeProgress = 0f;
            _currentScale = 1f;
            _isShowing = true;

            Color accent = ResolveRingColor(kind);
            _outerRingImage.color = accent;
            _innerRingImage.color = new Color(accent.r, accent.g, accent.b, accent.a * 0.65f);

            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            ApplyMotion(0f, Screen.width, Screen.height);
        }

        private void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _ringTexture = BuildSteppedRingTexture();

            _canvasRoot = new GameObject("SkillChargeTelegraphRingCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = RingSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var outerGo = new GameObject("OuterTelegraphRing", typeof(RectTransform), typeof(RawImage));
            outerGo.transform.SetParent(_canvasRoot.transform, false);
            _outerRingRect = outerGo.GetComponent<RectTransform>();
            _outerRingRect.anchorMin = Vector2.zero;
            _outerRingRect.anchorMax = Vector2.zero;
            _outerRingRect.pivot = new Vector2(0.5f, 0.5f);
            _outerRingRect.sizeDelta = new Vector2(BaseRingSizePx, BaseRingSizePx);
            _outerRingImage = outerGo.GetComponent<RawImage>();
            _outerRingImage.texture = _ringTexture;
            _outerRingImage.color = AllyChannelColor;
            _outerRingImage.raycastTarget = false;

            var innerGo = new GameObject("InnerTelegraphRing", typeof(RectTransform), typeof(RawImage));
            innerGo.transform.SetParent(outerGo.transform, false);
            _innerRingRect = innerGo.GetComponent<RectTransform>();
            _innerRingRect.anchorMin = new Vector2(0.5f, 0.5f);
            _innerRingRect.anchorMax = new Vector2(0.5f, 0.5f);
            _innerRingRect.pivot = new Vector2(0.5f, 0.5f);
            _innerRingRect.sizeDelta = new Vector2(BaseRingSizePx * 0.68f, BaseRingSizePx * 0.68f);
            _innerRingRect.anchoredPosition = Vector2.zero;
            _innerRingImage = innerGo.GetComponent<RawImage>();
            _innerRingImage.texture = _ringTexture;
            _innerRingImage.color = AllyChannelColor;
            _innerRingImage.raycastTarget = false;

            _canvasRoot.SetActive(false);
        }

        private void ApplyMotion(float elapsed, float viewportWidth, float viewportHeight)
        {
            Vector2 normalized = _normalizedAnchor;
            if (_followTarget != null && _worldCamera != null)
            {
                Vector3 vp = _worldCamera.WorldToViewportPoint(_followTarget.position + _worldOffset);
                if (vp.z >= 0f)
                {
                    normalized = new Vector2(vp.x, vp.y);
                }
            }

            _chargeProgress = _duration > 0f ? Mathf.Clamp01(elapsed / _duration) : 1f;
            float pulse = Mathf.Sin(elapsed * 14f) * 0.06f;

            float baseScale;
            if (_currentKind == SkillTelegraphKind.TruceResonance)
            {
                baseScale = Mathf.Lerp(0.72f, 1.38f, _chargeProgress);
            }
            else if (_currentKind == SkillTelegraphKind.EnemyWindup)
            {
                baseScale = 1.04f + (Mathf.Sin(elapsed * 18f) * 0.12f);
            }
            else
            {
                baseScale = Mathf.Lerp(1.32f, 0.78f, _chargeProgress) + pulse;
            }

            _currentScale = Mathf.Max(0.25f, baseScale);
            _outerRingRect.localScale = new Vector3(_currentScale, _currentScale, 1f);
            _innerRingRect.localScale = new Vector3(1.18f - (_chargeProgress * 0.36f), 1.18f - (_chargeProgress * 0.36f), 1f);

            float enterAlpha = FadeInDuration > 0f ? Mathf.Clamp01(elapsed / FadeInDuration) : 1f;
            float remaining = Mathf.Max(0f, _duration - elapsed);
            float exitAlpha = remaining < FadeOutDuration ? Mathf.Clamp01(remaining / FadeOutDuration) : 1f;
            _canvasGroup.alpha = Mathf.Min(enterAlpha, exitAlpha);

            _outerRingRect.anchoredPosition = ClampRingScreenPosition(normalized, viewportWidth, viewportHeight);
        }

        private static Texture2D BuildSteppedRingTexture()
        {
            string[] rows =
            {
                "......#O#......",
                "....##OOO##....",
                "...#OOoooOO#...",
                "..#Oo.....oO#..",
                ".#Oo.......oO#.",
                ".#O.........O#.",
                "#OO.........OO#",
                "OOo.........oOO",
                "#OO.........OO#",
                ".#O.........O#.",
                ".#Oo.......oO#.",
                "..#Oo.....oO#..",
                "...#OOoooOO#...",
                "....##OOO##....",
                "......#O#......"
            };

            const int size = 15;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgSkillTelegraphRing",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.12f, 0.10f, 0.08f, 0.92f);
            Color soft = new Color(0.95f, 0.93f, 0.88f, 0.72f);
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

        private static float SanitizeFinite(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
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
