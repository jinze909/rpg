using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum CoastalWeatherMode
    {
        Clear,
        CoastalSpray,
        HarborDrizzle
    }

    /// <summary>
    /// Renders a lightweight, non-blocking coastal weather layer (pixel drizzle streaks and expanding
    /// puddle splash ripples) over exterior coastal exploration scenes. Automatically hides indoors,
    /// on the title screen, and during active combat encounters.
    /// </summary>
    public sealed class RpgCoastalWeatherFxDirector : MonoBehaviour
    {
        private const int WeatherSortingOrder = 44;
        private const int StreakCount = 14;
        private const int RippleCount = 6;
        private const float ContextPollInterval = 0.45f;

        private sealed class DrizzleStreak
        {
            public RectTransform Rect;
            public RawImage Image;
            public Vector2 NormalizedPos;
            public Vector2 Velocity;
            public float BaseAlpha;
            public float LengthPx;
        }

        private sealed class SplashRipple
        {
            public RectTransform Rect;
            public RawImage Image;
            public Vector2 NormalizedPos;
            public float Timer;
            public float Duration;
            public float MaxScale;
        }

        private static RpgCoastalWeatherFxDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private Texture2D _streakTexture;
        private Texture2D _rippleTexture;

        private readonly List<DrizzleStreak> _streaks = new List<DrizzleStreak>(StreakCount);
        private readonly List<SplashRipple> _ripples = new List<SplashRipple>(RippleCount);

        private CoastalWeatherMode _currentMode = CoastalWeatherMode.Clear;
        private CoastalWeatherMode? _modeOverride;
        private float _pollTimer;

        public static RpgCoastalWeatherFxDirector Instance => _instance;
        public Canvas WeatherCanvas => _canvas;
        public CoastalWeatherMode CurrentMode => _currentMode;
        public CoastalWeatherMode? ModeOverride => _modeOverride;
        public bool IsWeatherVisible => _canvasRoot != null && _canvasRoot.activeSelf;
        public int StreakPoolCount => _streaks.Count;
        public int RipplePoolCount => _ripples.Count;
        public Texture2D StreakTexture => _streakTexture;
        public Texture2D RippleTexture => _rippleTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgCoastalWeatherFxDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgCoastalWeatherFxDirector>();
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
                _pollTimer = ContextPollInterval;
                RefreshSceneWeather();
            }

            if (IsWeatherVisible && _currentMode != CoastalWeatherMode.Clear)
            {
                StepWeather(dt);
            }
        }

        private void RefreshSceneWeather()
        {
            bool hasWorld = false;
            bool blocked = false;
            string worldHint = string.Empty;

            var behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || !mb.isActiveAndEnabled || !mb.gameObject.activeInHierarchy)
                {
                    continue;
                }

                string typeName = mb.GetType().Name;
                if (string.Equals(typeName, "SoundwellTitleBackdrop", StringComparison.Ordinal) ||
                    string.Equals(typeName, "SoundwellEntrance", StringComparison.Ordinal) ||
                    string.Equals(typeName, "OrkRoleEncounter", StringComparison.Ordinal) ||
                    string.Equals(typeName, "RoleCombatView", StringComparison.Ordinal) ||
                    string.Equals(typeName, "WhitewaterBridgeDefenseDirector", StringComparison.Ordinal))
                {
                    blocked = true;
                    break;
                }

                if (string.Equals(typeName, "RpgStageWorld", StringComparison.Ordinal) ||
                    string.Equals(typeName, "RpgLargeMapChunkRenderer", StringComparison.Ordinal) ||
                    string.Equals(typeName, "RpgHeroWalkCycle", StringComparison.Ordinal))
                {
                    hasWorld = true;
                    if (string.IsNullOrEmpty(worldHint))
                    {
                        worldHint = mb.gameObject.name;
                    }
                }
            }

            if (!hasWorld || blocked)
            {
                SetWeatherMode(CoastalWeatherMode.Clear);
                return;
            }

            CoastalWeatherMode desired = _modeOverride ?? ResolveWeatherFromScene(SceneManager.GetActiveScene().name, worldHint);
            SetWeatherMode(desired);
        }

        public static CoastalWeatherMode ResolveWeatherFromScene(string sceneName, string worldHint)
        {
            string combined = ((sceneName ?? string.Empty) + " " + (worldHint ?? string.Empty)).ToLowerInvariant();
            if (combined.Contains("indoor") || combined.Contains("interior") || combined.Contains("hall") ||
                combined.Contains("tavern") || combined.Contains("house") || combined.Contains("inn") ||
                combined.Contains("cave") || combined.Contains("cellar"))
            {
                return CoastalWeatherMode.Clear;
            }

            if (combined.Contains("rain") || combined.Contains("storm") || combined.Contains("bridge") ||
                combined.Contains("night") || combined.Contains("camp"))
            {
                return CoastalWeatherMode.HarborDrizzle;
            }

            if (combined.Contains("harbor") || combined.Contains("dock") || combined.Contains("pier") ||
                combined.Contains("linchao") || combined.Contains("square") || combined.Contains("well"))
            {
                return CoastalWeatherMode.CoastalSpray;
            }

            return CoastalWeatherMode.Clear;
        }

        public void SetModeOverride(CoastalWeatherMode? mode)
        {
            _modeOverride = mode;
            if (mode.HasValue)
            {
                SetWeatherMode(mode.Value);
            }
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _streakTexture = BuildDrizzleStreakTexture();
            _rippleTexture = BuildSplashRippleTexture(10, 6);

            _canvasRoot = new GameObject("CoastalWeatherFxCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = WeatherSortingOrder;
            _canvas.overrideSorting = true;

            var scaler = _canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            BuildStreaks(_canvasRoot.transform);
            BuildRipples(_canvasRoot.transform);
        }

        public void SetWeatherMode(CoastalWeatherMode mode)
        {
            _currentMode = mode;
            if (mode == CoastalWeatherMode.Clear)
            {
                if (_canvasRoot != null && _canvasRoot.activeSelf)
                {
                    _canvasRoot.SetActive(false);
                }

                return;
            }

            EnsureVisualsBuilt();
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            bool heavyDrizzle = mode == CoastalWeatherMode.HarborDrizzle;
            for (int i = 0; i < _streaks.Count; i++)
            {
                DrizzleStreak s = _streaks[i];
                s.Image.gameObject.SetActive(heavyDrizzle || (i % 2 == 0));
                s.Rect.localRotation = Quaternion.Euler(0f, 0f, heavyDrizzle ? 14f : 22f);
                s.Rect.sizeDelta = heavyDrizzle ? new Vector2(2.5f, s.LengthPx) : new Vector2(2f, s.LengthPx * 0.45f);
                s.Image.color = heavyDrizzle
                    ? new Color(0.76f, 0.88f, 0.98f, s.BaseAlpha)
                    : new Color(0.86f, 0.95f, 0.98f, s.BaseAlpha * 0.55f);
            }

            for (int i = 0; i < _ripples.Count; i++)
            {
                _ripples[i].Image.gameObject.SetActive(heavyDrizzle);
            }

            StepWeather(0f);
        }

        public void StepWeather(float deltaTime)
        {
            if (_canvasRoot == null || _currentMode == CoastalWeatherMode.Clear)
            {
                return;
            }

            float dt = Mathf.Max(0f, SanitizeFinite(deltaTime, 0f));
            bool heavyDrizzle = _currentMode == CoastalWeatherMode.HarborDrizzle;
            float speedScale = heavyDrizzle ? 1.0f : 0.42f;

            for (int i = 0; i < _streaks.Count; i++)
            {
                DrizzleStreak s = _streaks[i];
                if (!s.Image.gameObject.activeSelf)
                {
                    continue;
                }

                s.NormalizedPos += s.Velocity * (dt * speedScale);
                if (s.NormalizedPos.y < -0.08f)
                {
                    s.NormalizedPos.y += 1.16f;
                }

                if (s.NormalizedPos.x < -0.08f)
                {
                    s.NormalizedPos.x += 1.16f;
                }

                s.Rect.anchorMin = s.NormalizedPos;
                s.Rect.anchorMax = s.NormalizedPos;
                s.Rect.anchoredPosition = Vector2.zero;
            }

            if (!heavyDrizzle)
            {
                return;
            }

            for (int i = 0; i < _ripples.Count; i++)
            {
                SplashRipple r = _ripples[i];
                r.Timer += dt;
                if (r.Timer >= r.Duration)
                {
                    r.Timer -= r.Duration;
                    r.NormalizedPos = new Vector2(
                        (r.NormalizedPos.x + 0.31f) % 0.86f + 0.07f,
                        (r.NormalizedPos.y + 0.19f) % 0.42f + 0.08f);
                }

                float t = Mathf.Clamp01(r.Timer / r.Duration);
                float scale = Mathf.Lerp(0.35f, r.MaxScale, t);
                float alpha = (1f - t) * (1f - t) * 0.45f;

                r.Rect.anchorMin = r.NormalizedPos;
                r.Rect.anchorMax = r.NormalizedPos;
                r.Rect.anchoredPosition = Vector2.zero;
                r.Rect.localScale = new Vector3(scale, scale, 1f);
                r.Image.color = new Color(0.80f, 0.90f, 0.98f, alpha);
            }
        }

        public void CleanupVisuals()
        {
            _streaks.Clear();
            _ripples.Clear();
            _currentMode = CoastalWeatherMode.Clear;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
            }

            if (_streakTexture != null)
            {
                DestroySafe(_streakTexture);
                _streakTexture = null;
            }

            if (_rippleTexture != null)
            {
                DestroySafe(_rippleTexture);
                _rippleTexture = null;
            }
        }

        private void BuildStreaks(Transform parent)
        {
            _streaks.Clear();
            for (int i = 0; i < StreakCount; i++)
            {
                var go = new GameObject("WeatherStreak_" + i, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(parent, false);

                var rect = go.GetComponent<RectTransform>();
                var img = go.GetComponent<RawImage>();
                img.texture = _streakTexture;
                img.raycastTarget = false;

                float x = ((i * 0.173f) + 0.05f) % 1f;
                float y = ((i * 0.239f) + 0.09f) % 1f;

                _streaks.Add(new DrizzleStreak
                {
                    Rect = rect,
                    Image = img,
                    NormalizedPos = new Vector2(x, y),
                    Velocity = new Vector2(-0.18f - (i % 3) * 0.04f, -0.78f - (i % 4) * 0.11f),
                    BaseAlpha = 0.16f + (i % 3) * 0.05f,
                    LengthPx = 18f + (i % 3) * 5f
                });
            }
        }

        private void BuildRipples(Transform parent)
        {
            _ripples.Clear();
            for (int i = 0; i < RippleCount; i++)
            {
                var go = new GameObject("WeatherSplashRipple_" + i, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(parent, false);

                var rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(20f, 12f);

                var img = go.GetComponent<RawImage>();
                img.texture = _rippleTexture;
                img.raycastTarget = false;

                float dur = 0.55f + (i % 3) * 0.14f;
                _ripples.Add(new SplashRipple
                {
                    Rect = rect,
                    Image = img,
                    NormalizedPos = new Vector2(0.12f + (i * 0.14f) % 0.76f, 0.10f + (i * 0.09f) % 0.36f),
                    Timer = (i / (float)RippleCount) * dur,
                    Duration = dur,
                    MaxScale = 1.15f + (i % 2) * 0.35f
                });
            }
        }

        private static Texture2D BuildDrizzleStreakTexture()
        {
            const int width = 2;
            const int height = 14;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCoastalWeather_DrizzleStreak"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                float alpha = Mathf.Sin(t * Mathf.PI);
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildSplashRippleTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCoastalWeather_SplashRipple"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = (y / (float)(height - 1)) * 2f - 1f;
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float)(width - 1)) * 2f - 1f;
                    float radial = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = (radial >= 0.58f && radial <= 0.98f) ? 1f : 0f;
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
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
