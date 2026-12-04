using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum CompassPipKind
    {
        MainObjective,
        SideLandmark,
        SafeHaven
    }

    /// <summary>
    /// Displays a slim, non-blocking ink-and-brass pixel compass strip near the top-center edge
    /// with a 7x7 point-filtered diamond waypoint pip that tracks the horizontal bearing from the
    /// player's live world position to an active exploration target.
    /// Completely non-blocking (no GraphicRaycaster, raycastTarget = false), portrait-safe,
    /// reuses RpgStageWorld.FindVisibleWorld(), and hides cleanly in combat or when idle.
    /// </summary>
    public sealed class RpgCompassLandmarkPipDirector : MonoBehaviour
    {
        private const int CompassSortingOrder = 155;
        private const float StripHeightPx = 18f;
        private const float TopMarginPx = 8f;
        private const float PipSizePx = 14f;
        private const float BearingSaturationUnits = 16f;
        private const float ArrivalHideRadius = 0.65f;

        private static RpgCompassLandmarkPipDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _stripRect;
        private RawImage _backdropImage;
        private RawImage _ticksImage;
        private RectTransform _pipRect;
        private RawImage _pipImage;
        private Texture2D _ticksTexture;
        private Texture2D _pipTexture;

        private bool _hasTarget;
        private Vector3 _targetWorldPos;
        private CompassPipKind _currentKind = CompassPipKind.MainObjective;
        private Color _currentAccent = new Color(0.98f, 0.82f, 0.40f, 1f);
        private float _normalizedBearing;
        private float _elapsed;

        public static RpgCompassLandmarkPipDirector Instance => _instance;
        public Canvas CompassCanvas => _canvas;
        public Texture2D TicksTexture => _ticksTexture;
        public Texture2D PipTexture => _pipTexture;
        public bool IsCompassVisible => _canvasRoot != null && _canvasRoot.activeSelf;
        public float NormalizedBearing => _normalizedBearing;
        public CompassPipKind CurrentKind => _currentKind;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgCompassLandmarkPipDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgCompassLandmarkPipDirector>();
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

        private void LateUpdate()
        {
            if (!Application.isPlaying || !_hasTarget)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            RpgStageWorld visibleWorld = RpgStageWorld.FindVisibleWorld();
            if (visibleWorld == null || visibleWorld.IsDisposed || IsBattleActive())
            {
                SetVisible(false);
                return;
            }

            Vector3 heroPos = visibleWorld.PlayerWorldPosition;
            if (!IsFinite(heroPos) || heroPos == Vector3.zero)
            {
                SetVisible(false);
                return;
            }

            StepCompass(heroPos, dt);
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _ticksTexture = BuildCompassTicksTexture();
            _pipTexture = BuildDiamondPipTexture();

            _canvasRoot = new GameObject("CompassLandmarkPipCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = CompassSortingOrder;
            _canvas.overrideSorting = true;

            var stripGo = new GameObject("CompassStripPanel", typeof(RectTransform), typeof(RawImage));
            stripGo.transform.SetParent(_canvasRoot.transform, false);
            _stripRect = stripGo.GetComponent<RectTransform>();
            _stripRect.anchorMin = new Vector2(0.5f, 1f);
            _stripRect.anchorMax = new Vector2(0.5f, 1f);
            _stripRect.pivot = new Vector2(0.5f, 1f);
            _stripRect.sizeDelta = new Vector2(LayoutStripWidth(Screen.width), StripHeightPx);
            _stripRect.anchoredPosition = new Vector2(0f, -TopMarginPx);

            _backdropImage = stripGo.GetComponent<RawImage>();
            _backdropImage.color = new Color(0.08f, 0.07f, 0.09f, 0.78f);
            _backdropImage.raycastTarget = false;

            var ticksGo = new GameObject("CompassTicksBar", typeof(RectTransform), typeof(RawImage));
            ticksGo.transform.SetParent(_stripRect, false);
            var ticksRect = ticksGo.GetComponent<RectTransform>();
            ticksRect.anchorMin = new Vector2(0f, 0.5f);
            ticksRect.anchorMax = new Vector2(1f, 0.5f);
            ticksRect.pivot = new Vector2(0.5f, 0.5f);
            ticksRect.sizeDelta = new Vector2(-12f, 6f);
            ticksRect.anchoredPosition = Vector2.zero;

            _ticksImage = ticksGo.GetComponent<RawImage>();
            _ticksImage.texture = _ticksTexture;
            _ticksImage.color = new Color(0.86f, 0.78f, 0.58f, 0.72f);
            _ticksImage.raycastTarget = false;

            var pipGo = new GameObject("CompassWaypointPip", typeof(RectTransform), typeof(RawImage));
            pipGo.transform.SetParent(_stripRect, false);
            _pipRect = pipGo.GetComponent<RectTransform>();
            _pipRect.anchorMin = new Vector2(0.5f, 0.5f);
            _pipRect.anchorMax = new Vector2(0.5f, 0.5f);
            _pipRect.pivot = new Vector2(0.5f, 0.5f);
            _pipRect.sizeDelta = new Vector2(PipSizePx, PipSizePx);
            _pipRect.anchoredPosition = Vector2.zero;

            _pipImage = pipGo.GetComponent<RawImage>();
            _pipImage.texture = _pipTexture;
            _pipImage.color = _currentAccent;
            _pipImage.raycastTarget = false;

            _canvasRoot.SetActive(false);
        }

        public void SetTarget(Vector3 worldPosition, CompassPipKind kind = CompassPipKind.MainObjective)
        {
            if (!IsFinite(worldPosition))
            {
                return;
            }

            _hasTarget = true;
            _targetWorldPos = worldPosition;
            _currentKind = kind;
            _currentAccent = ResolvePipColor(kind);
            EnsureVisualsBuilt();
        }

        public void ClearTarget()
        {
            _hasTarget = false;
            _normalizedBearing = 0f;
            SetVisible(false);
        }

        public void StepCompass(Vector3 playerWorldPos, float deltaTime)
        {
            if (!_hasTarget || !IsFinite(playerWorldPos))
            {
                SetVisible(false);
                return;
            }

            Vector2 delta = new Vector2(_targetWorldPos.x - playerWorldPos.x, _targetWorldPos.y - playerWorldPos.y);
            if (delta.magnitude <= ArrivalHideRadius)
            {
                SetVisible(false);
                return;
            }

            EnsureVisualsBuilt();
            float dt = Mathf.Max(0f, SanitizeFinite(deltaTime, 0f));
            _elapsed += dt;

            float stripWidth = LayoutStripWidth(Screen.width);
            _stripRect.sizeDelta = new Vector2(stripWidth, StripHeightPx);

            _normalizedBearing = ComputeNormalizedBearing(playerWorldPos, _targetWorldPos, BearingSaturationUnits);
            float usableHalf = Mathf.Max(0f, stripWidth * 0.5f - PipSizePx * 0.5f - 6f);
            _pipRect.anchoredPosition = new Vector2(Mathf.Round(_normalizedBearing * usableHalf), 0f);

            float pulse = 0.85f + 0.15f * Mathf.Sin(_elapsed * 5.0f);
            _pipImage.color = new Color(
                Mathf.Clamp01(_currentAccent.r * pulse + 0.12f),
                Mathf.Clamp01(_currentAccent.g * pulse + 0.12f),
                Mathf.Clamp01(_currentAccent.b * pulse + 0.12f),
                1f);

            SetVisible(true);
        }

        public static float ComputeNormalizedBearing(Vector3 playerPos, Vector3 targetPos, float saturationDistance)
        {
            if (!IsFinite(playerPos) || !IsFinite(targetPos))
            {
                return 0f;
            }

            float denom = Mathf.Max(0.01f, SanitizeFinite(saturationDistance, BearingSaturationUnits));
            float dx = targetPos.x - playerPos.x;
            return Mathf.Clamp(dx / denom, -1f, 1f);
        }

        public static float LayoutStripWidth(float screenWidth)
        {
            float safeScreen = Mathf.Max(0f, SanitizeFinite(screenWidth, 320f));
            if (safeScreen <= 0f)
            {
                return 160f;
            }

            return Mathf.Clamp(Mathf.Round(safeScreen * 0.50f), 136f, 208f);
        }

        public static Color ResolvePipColor(CompassPipKind kind)
        {
            switch (kind)
            {
                case CompassPipKind.SideLandmark:
                    return new Color(0.56f, 0.88f, 0.96f, 1f);

                case CompassPipKind.SafeHaven:
                    return new Color(0.52f, 0.92f, 0.64f, 1f);

                default:
                    return new Color(0.98f, 0.82f, 0.40f, 1f);
            }
        }

        public void CleanupVisuals()
        {
            _hasTarget = false;
            _normalizedBearing = 0f;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _stripRect = null;
                _backdropImage = null;
                _ticksImage = null;
                _pipRect = null;
                _pipImage = null;
            }

            if (_ticksTexture != null)
            {
                DestroySafe(_ticksTexture);
                _ticksTexture = null;
            }

            if (_pipTexture != null)
            {
                DestroySafe(_pipTexture);
                _pipTexture = null;
            }
        }

        private void SetVisible(bool visible)
        {
            if (_canvasRoot != null && _canvasRoot.activeSelf != visible)
            {
                _canvasRoot.SetActive(visible);
            }
        }

        private static bool IsBattleActive()
        {
            foreach (var encounter in UnityEngine.Object.FindObjectsByType<OrkRoleEncounter>())
            {
                if (encounter.isActiveAndEnabled && encounter.IsActive)
                {
                    return true;
                }
            }

            foreach (var encounter in UnityEngine.Object.FindObjectsByType<WhitewaterDefenseEncounter>())
            {
                if (!encounter.isActiveAndEnabled || !encounter.IsActive)
                {
                    continue;
                }

                var party = encounter.GetComponent<OrkPartyBridge>();
                if (party != null && party.BattleInProgress)
                {
                    return true;
                }
            }

            return false;
        }

        private static Texture2D BuildCompassTicksTexture()
        {
            const int width = 33;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCompass_Ticks"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color line = new Color(1f, 1f, 1f, 0.35f);
            Color tick = new Color(1f, 1f, 1f, 0.85f);
            Color center = new Color(1f, 1f, 1f, 1.00f);

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isCenter = x == 16;
                    bool isMajorTick = x % 4 == 0;
                    if (y == 1)
                    {
                        pixels[y * width + x] = isCenter ? center : (isMajorTick ? tick : line);
                    }
                    else
                    {
                        pixels[y * width + x] = isCenter ? center : (isMajorTick ? tick : clear);
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildDiamondPipTexture()
        {
            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCompass_WaypointPip"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.18f, 0.12f, 0.06f, 0.96f);
            Color fill = new Color(0.98f, 0.92f, 0.78f, 1f);
            Color core = new Color(1f, 1f, 1f, 1f);

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int manhattan = Mathf.Abs(x - 3) + Mathf.Abs(y - 3);
                    if (manhattan > 3)
                    {
                        pixels[y * size + x] = clear;
                    }
                    else if (manhattan == 3)
                    {
                        pixels[y * size + x] = outline;
                    }
                    else if (manhattan == 0)
                    {
                        pixels[y * size + x] = core;
                    }
                    else
                    {
                        pixels[y * size + x] = fill;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static bool IsFinite(Vector3 value)
        {
            return !(float.IsNaN(value.x) || float.IsInfinity(value.x) ||
                     float.IsNaN(value.y) || float.IsInfinity(value.y) ||
                     float.IsNaN(value.z) || float.IsInfinity(value.z));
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
