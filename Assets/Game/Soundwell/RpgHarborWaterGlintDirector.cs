using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum WaterGlintMood
    {
        Hidden,
        SunlitHarbor,
        MoonlitTide
    }

    /// <summary>
    /// Adds crisp point-filtered pixel water shimmer glints and gentle warm waterfront sparks
    /// along the lower coastal edge of harbor/pier/bridge/well exploration scenes.
    /// Never uses fullscreen Graphics, never blocks raycasts, and hides indoors, on title, and in battle.
    /// </summary>
    public sealed class RpgHarborWaterGlintDirector : MonoBehaviour
    {
        private const int GlintSortingOrder = 12;
        private const int GlintCount = 12;
        private const int FireflyCount = 6;
        private const float ContextPollInterval = 0.45f;

        private sealed class WaterGlint
        {
            public RectTransform Rect;
            public RawImage Image;
            public Vector2 NormalizedPos;
            public float Phase;
            public float Frequency;
            public float BaseWidthPx;
            public float HeightPx;
            public float BaseAlpha;
        }

        private sealed class HarborFirefly
        {
            public RectTransform Rect;
            public RawImage Image;
            public Vector2 Anchor;
            public float Phase;
            public float DriftRadiusX;
            public float DriftRadiusY;
            public float Speed;
            public float BaseAlpha;
        }

        private static RpgHarborWaterGlintDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private Texture2D _glintBarTexture;
        private Texture2D _fireflyTexture;

        private readonly List<WaterGlint> _glints = new List<WaterGlint>(GlintCount);
        private readonly List<HarborFirefly> _fireflies = new List<HarborFirefly>(FireflyCount);

        private WaterGlintMood _currentMood = WaterGlintMood.Hidden;
        private WaterGlintMood? _moodOverride;
        private RpgStageWorld _activeWorld;
        private float _elapsed;
        private float _pollTimer;

        public static RpgHarborWaterGlintDirector Instance => _instance;
        public Canvas GlintCanvas => _canvas;
        public WaterGlintMood CurrentMood => _currentMood;
        public WaterGlintMood? MoodOverride => _moodOverride;
        public bool IsGlintVisible => _canvasRoot != null && _canvasRoot.activeSelf;
        public int GlintPoolCount => _glints.Count;
        public int FireflyPoolCount => _fireflies.Count;
        public Texture2D GlintBarTexture => _glintBarTexture;
        public Texture2D FireflyTexture => _fireflyTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgHarborWaterGlintDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgHarborWaterGlintDirector>();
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
                RefreshSceneGlints();
            }

            if (IsGlintVisible && _currentMood != WaterGlintMood.Hidden)
            {
                StepGlints(dt);
            }
        }

        private void RefreshSceneGlints()
        {
            RpgStageWorld visibleWorld = null;
            foreach (var world in UnityEngine.Object.FindObjectsByType<RpgStageWorld>(FindObjectsSortMode.None))
            {
                if (!world.isActiveAndEnabled || world.IsDisposed || world.WorldRoot == null ||
                    !world.WorldRoot.gameObject.activeInHierarchy || world.WorldCamera == null ||
                    !world.WorldCamera.isActiveAndEnabled || world.WorldCamera.cullingMask == 0)
                    continue;

                if (visibleWorld == null || world.WorldCamera.depth > visibleWorld.WorldCamera.depth)
                    visibleWorld = world;
            }

            _activeWorld = visibleWorld;
            if (_activeWorld == null || IsBattleActive())
            {
                SetGlintMood(WaterGlintMood.Hidden);
                return;
            }

            WaterGlintMood desired = _moodOverride ?? (_activeWorld is LinchaoSquareWorld town
                ? (town.TimeOfDay == LinchaoTimeOfDay.Day ? WaterGlintMood.SunlitHarbor : WaterGlintMood.MoonlitTide)
                : ResolveMoodFromContext(_activeWorld.WorldRoot.gameObject.scene.name, _activeWorld.WorldRoot.name));
            SetGlintMood(desired);
        }

        private static bool IsBattleActive()
        {
            foreach (var encounter in UnityEngine.Object.FindObjectsByType<OrkRoleEncounter>(FindObjectsSortMode.None))
            {
                if (encounter.isActiveAndEnabled && encounter.IsActive)
                    return true;
            }

            foreach (var encounter in UnityEngine.Object.FindObjectsByType<WhitewaterDefenseEncounter>(FindObjectsSortMode.None))
            {
                if (!encounter.isActiveAndEnabled || !encounter.IsActive)
                    continue;
                var party = encounter.GetComponent<OrkPartyBridge>();
                if (party != null && party.BattleInProgress)
                    return true;
            }

            return false;
        }

        private bool HasWaterUnderGlint(Vector2 anchor)
        {
            if (_activeWorld == null)
                return true; // allow explicit UI previews with no world
            Camera view = _activeWorld.WorldCamera;
            Transform root = _activeWorld.WorldRoot;
            if (view == null || root == null || _activeWorld.IsDisposed)
                return false;

            Rect viewport = view.rect;
            if (!viewport.Contains(anchor) || viewport.width <= 0f || viewport.height <= 0f)
                return false;

            var normalized = new Vector2((anchor.x - viewport.x) / viewport.width,
                (anchor.y - viewport.y) / viewport.height);
            Ray ray = view.ViewportPointToRay(new Vector3(normalized.x, normalized.y, 0f));
            var worldPlane = new Plane(root.forward, root.position);
            if (!worldPlane.Raycast(ray, out float distance))
                return false;

            Vector3 local = root.InverseTransformPoint(ray.GetPoint(distance));
            int x = Mathf.FloorToInt(local.x);
            int y = Mathf.FloorToInt(local.y);
            return _activeWorld.Map.IsWater(x, y) && !_activeWorld.Map.IsBridge(x, y);
        }

        public static WaterGlintMood ResolveMoodFromContext(string sceneName, string worldHint)
        {
            string combined = ((sceneName ?? string.Empty) + " " + (worldHint ?? string.Empty)).ToLowerInvariant();
            if (combined.Contains("indoor") || combined.Contains("interior") || combined.Contains("hall") ||
                combined.Contains("tavern") || combined.Contains("house") || combined.Contains("inn") ||
                combined.Contains("cave") || combined.Contains("cellar"))
            {
                return WaterGlintMood.Hidden;
            }

            if (combined.Contains("night") || combined.Contains("bridge") || combined.Contains("camp") ||
                combined.Contains("well") || combined.Contains("dusk"))
            {
                return WaterGlintMood.MoonlitTide;
            }

            if (combined.Contains("harbor") || combined.Contains("dock") || combined.Contains("pier") ||
                combined.Contains("linchao") || combined.Contains("square") || combined.Contains("water"))
            {
                return WaterGlintMood.SunlitHarbor;
            }

            return WaterGlintMood.Hidden;
        }

        public void SetMoodOverride(WaterGlintMood? mood)
        {
            _moodOverride = mood;
            RefreshSceneGlints();
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _glintBarTexture = BuildGlintBarTexture();
            _fireflyTexture = BuildFireflyTexture();

            _canvasRoot = new GameObject("HarborWaterGlintCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = GlintSortingOrder;
            _canvas.overrideSorting = true;

            var scaler = _canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            BuildGlints(_canvasRoot.transform);
            BuildFireflies(_canvasRoot.transform);
        }

        public void SetGlintMood(WaterGlintMood mood)
        {
            _currentMood = mood;
            if (mood == WaterGlintMood.Hidden)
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

            StepGlints(0f);
        }

        public void StepGlints(float deltaTime)
        {
            if (_canvasRoot == null || _currentMood == WaterGlintMood.Hidden)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, SanitizeFinite(deltaTime, 0f));
            bool moonlit = _currentMood == WaterGlintMood.MoonlitTide;
            Color glintTint = moonlit
                ? new Color(0.72f, 0.90f, 1.00f, 1f)
                : new Color(1.00f, 0.95f, 0.78f, 1f);
            Color fireflyTint = moonlit
                ? new Color(1.00f, 0.86f, 0.48f, 1f)
                : new Color(0.92f, 0.98f, 1.00f, 1f);

            for (int i = 0; i < _glints.Count; i++)
            {
                WaterGlint g = _glints[i];
                float wave = 0.5f + 0.5f * Mathf.Sin(_elapsed * g.Frequency + g.Phase);
                float sparkle = wave * wave * wave;
                float width = Mathf.Round(g.BaseWidthPx * (0.55f + 0.65f * wave));

                g.Rect.anchorMin = g.NormalizedPos;
                g.Rect.anchorMax = g.NormalizedPos;
                g.Rect.sizeDelta = new Vector2(width, g.HeightPx);
                g.Rect.anchoredPosition = Vector2.zero;

                Color c = glintTint;
                c.a = HasWaterUnderGlint(g.NormalizedPos) ? g.BaseAlpha * sparkle : 0f;
                g.Image.color = c;
            }

            for (int i = 0; i < _fireflies.Count; i++)
            {
                HarborFirefly f = _fireflies[i];
                float dx = Mathf.Sin(_elapsed * f.Speed + f.Phase) * f.DriftRadiusX;
                float dy = Mathf.Cos(_elapsed * (f.Speed * 0.8f) + f.Phase) * f.DriftRadiusY;
                Vector2 pos = new Vector2(
                    Mathf.Clamp01(f.Anchor.x + dx),
                    Mathf.Clamp01(f.Anchor.y + dy));

                f.Rect.anchorMin = pos;
                f.Rect.anchorMax = pos;
                f.Rect.anchoredPosition = Vector2.zero;

                float glow = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Sin(_elapsed * 2.1f + f.Phase));
                Color c = fireflyTint;
                c.a = f.BaseAlpha * glow;
                f.Image.color = c;
            }
        }

        public void CleanupVisuals()
        {
            _glints.Clear();
            _fireflies.Clear();
            _currentMood = WaterGlintMood.Hidden;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
            }

            if (_glintBarTexture != null)
            {
                DestroySafe(_glintBarTexture);
                _glintBarTexture = null;
            }

            if (_fireflyTexture != null)
            {
                DestroySafe(_fireflyTexture);
                _fireflyTexture = null;
            }
        }

        private void BuildGlints(Transform parent)
        {
            _glints.Clear();
            for (int i = 0; i < GlintCount; i++)
            {
                var go = new GameObject("HarborWaterGlint_" + i, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(parent, false);
                var rect = go.GetComponent<RectTransform>();
                var img = go.GetComponent<RawImage>();
                img.texture = _glintBarTexture;
                img.raycastTarget = false;

                float x = 0.06f + ((i * 0.173f) % 0.88f);
                float y = 0.03f + ((i * 0.047f) % 0.14f);

                _glints.Add(new WaterGlint
                {
                    Rect = rect,
                    Image = img,
                    NormalizedPos = new Vector2(x, y),
                    Phase = i * 1.17f,
                    Frequency = 1.6f + (i % 4) * 0.45f,
                    BaseWidthPx = 12f + (i % 3) * 6f,
                    HeightPx = 3f,
                    BaseAlpha = 0.26f + (i % 3) * 0.08f
                });
            }
        }

        private void BuildFireflies(Transform parent)
        {
            _fireflies.Clear();
            for (int i = 0; i < FireflyCount; i++)
            {
                var go = new GameObject("HarborWaterFirefly_" + i, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(parent, false);
                var rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(6f, 6f);

                var img = go.GetComponent<RawImage>();
                img.texture = _fireflyTexture;
                img.raycastTarget = false;

                float x = 0.10f + ((i * 0.16f) % 0.80f);
                float y = 0.06f + ((i * 0.035f) % 0.12f);

                _fireflies.Add(new HarborFirefly
                {
                    Rect = rect,
                    Image = img,
                    Anchor = new Vector2(x, y),
                    Phase = i * 1.63f,
                    DriftRadiusX = 0.018f + (i % 2) * 0.008f,
                    DriftRadiusY = 0.012f + (i % 3) * 0.004f,
                    Speed = 0.75f + (i % 3) * 0.22f,
                    BaseAlpha = 0.28f + (i % 2) * 0.10f
                });
            }
        }

        private static Texture2D BuildGlintBarTexture()
        {
            const int width = 8;
            const int height = 2;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgHarborWater_GlintBar"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float edge = (x == 0 || x == width - 1) ? 0.35f : 1.0f;
                    float row = y == 1 ? 1.0f : 0.65f;
                    pixels[y * width + x] = new Color(1f, 1f, 1f, edge * row);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildFireflyTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgHarborWater_Firefly"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.55f);
            Color core = new Color(1f, 1f, 1f, 1f);

            tex.SetPixels(new[]
            {
                clear, soft, clear,
                soft,  core, soft,
                clear, soft, clear
            });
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
