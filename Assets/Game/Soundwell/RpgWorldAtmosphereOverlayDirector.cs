using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum WorldAtmosphereMood
    {
        CoastalDay,
        HarborNight,
        WarmInterior
    }

    /// <summary>
    /// Adds a subtle, non-blocking M1 atmospheric depth layer over world-exploration scenes using
    /// perimeter-only top sky-wash and bottom shade strips (never placing a fullscreen Graphic over
    /// the central playfield), 4 parallax sea-mist ribbons, and 10 drifting ambient pixel motes.
    /// </summary>
    public sealed class RpgWorldAtmosphereOverlayDirector : MonoBehaviour
    {
        private const int OverlaySortingOrder = 5;
        private const int MistCount = 4;
        private const int MoteCount = 10;
        private const float ContextPollInterval = 0.35f;

        private sealed class MistRibbon
        {
            public RectTransform Rect;
            public RawImage Image;
            public float NormalizedX;
            public float BaseNormalizedY;
            public float WidthRatio;
            public float HeightRatio;
            public float Speed;
            public float BobAmp;
            public float BobFreq;
            public float Phase;
            public float BaseAlpha;
        }

        private sealed class AmbientMote
        {
            public RectTransform Rect;
            public RawImage Image;
            public Vector2 NormalizedPos;
            public Vector2 Velocity;
            public float Phase;
            public float SwayFreq;
            public float SwayAmp;
            public float BaseAlpha;
            public float PixelSize;
        }

        private static RpgWorldAtmosphereOverlayDirector _instance;

        private GameObject _overlayRoot;
        private Canvas _overlayCanvas;
        private RawImage _topSkyStrip;
        private RawImage _bottomShadeStrip;
        private Texture2D _topGradientTexture;
        private Texture2D _bottomGradientTexture;
        private Texture2D _mistTexture;
        private Texture2D _moteTexture;

        private readonly List<MistRibbon> _mistRibbons = new List<MistRibbon>(MistCount);
        private readonly List<AmbientMote> _ambientMotes = new List<AmbientMote>(MoteCount);

        private WorldAtmosphereMood _currentMood = WorldAtmosphereMood.CoastalDay;
        private WorldAtmosphereMood? _moodOverride;
        private float _elapsed;
        private float _pollTimer;

        public Canvas OverlayCanvas => _overlayCanvas;
        public WorldAtmosphereMood CurrentMood => _currentMood;
        public WorldAtmosphereMood? MoodOverride => _moodOverride;
        public bool IsActiveOverlay => _overlayRoot != null && _overlayRoot.activeSelf;
        public int MistRibbonCount => _mistRibbons.Count;
        public int AmbientMoteCount => _ambientMotes.Count;
        public Texture2D HorizonTexture => _topGradientTexture;
        public Texture2D BottomShadeTexture => _bottomGradientTexture;
        public Texture2D MistTexture => _mistTexture;
        public Texture2D MoteTexture => _moteTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgWorldAtmosphereOverlayDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgWorldAtmosphereOverlayDirector>();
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
                RefreshSceneContext();
            }

            if (IsActiveOverlay)
            {
                StepEffects(dt);
            }
        }

        private void RefreshSceneContext()
        {
            // A live stage world is a concrete subclass, not a component named
            // "RpgStageWorld". Pick the frontmost world camera during transitions.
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

            bool battleActive = false;
            foreach (var encounter in UnityEngine.Object.FindObjectsByType<OrkRoleEncounter>(FindObjectsSortMode.None))
            {
                if (encounter.isActiveAndEnabled && encounter.IsActive)
                {
                    battleActive = true;
                    break;
                }
            }

            if (!battleActive)
            {
                foreach (var encounter in UnityEngine.Object.FindObjectsByType<WhitewaterDefenseEncounter>(FindObjectsSortMode.None))
                {
                    if (!encounter.isActiveAndEnabled || !encounter.IsActive)
                        continue;
                    var party = encounter.GetComponent<OrkPartyBridge>();
                    if (party != null && party.BattleInProgress)
                    {
                        battleActive = true;
                        break;
                    }
                }
            }

            if (visibleWorld == null || battleActive)
            {
                SetOverlayActive(false);
                return;
            }

            EnsureVisualsBuilt();
            WorldAtmosphereMood desiredMood = _moodOverride ?? (visibleWorld is LinchaoSquareWorld town
                ? (town.TimeOfDay == LinchaoTimeOfDay.Day ? WorldAtmosphereMood.CoastalDay : WorldAtmosphereMood.HarborNight)
                : ResolveMoodFromContext(visibleWorld.WorldRoot.gameObject.scene.name, visibleWorld.WorldRoot.name));
            if (desiredMood != _currentMood || !IsActiveOverlay)
            {
                ApplyMood(desiredMood);
            }

            SetOverlayActive(true);
        }

        public static WorldAtmosphereMood ResolveMoodFromContext(string sceneName, string worldHint)
        {
            string combined = ((sceneName ?? string.Empty) + " " + (worldHint ?? string.Empty)).ToLowerInvariant();
            if (combined.Contains("indoor") || combined.Contains("interior") || combined.Contains("hall") ||
                combined.Contains("tavern") || combined.Contains("house") || combined.Contains("inn") ||
                combined.Contains("shrine"))
            {
                return WorldAtmosphereMood.WarmInterior;
            }

            if (combined.Contains("night") || combined.Contains("dusk") || combined.Contains("bridge") ||
                combined.Contains("camp") || combined.Contains("harbor") || combined.Contains("dock") ||
                combined.Contains("pier") || combined.Contains("well") || combined.Contains("ruin") ||
                combined.Contains("cave") || combined.Contains("cellar"))
            {
                return WorldAtmosphereMood.HarborNight;
            }

            return WorldAtmosphereMood.CoastalDay;
        }

        public void SetMoodOverride(WorldAtmosphereMood? mood)
        {
            _moodOverride = mood;
            if (mood.HasValue)
            {
                ApplyMood(mood.Value);
            }
        }

        public void EnsureVisualsBuilt()
        {
            if (_overlayRoot != null)
            {
                return;
            }

            _topGradientTexture = BuildVerticalStripTexture(8, 32, fadeDownward: true);
            _bottomGradientTexture = BuildVerticalStripTexture(8, 32, fadeDownward: false);
            _mistTexture = BuildMistTexture(64, 16);
            _moteTexture = BuildMoteTexture();

            _overlayRoot = new GameObject("WorldAtmosphereOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _overlayRoot.transform.SetParent(transform, false);

            _overlayCanvas = _overlayRoot.GetComponent<Canvas>();
            _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _overlayCanvas.sortingOrder = OverlaySortingOrder;
            _overlayCanvas.overrideSorting = true;

            var scaler = _overlayRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Perimeter-only edge bands: keep central 76% of the viewport free of any covering Graphic.
            _topSkyStrip = CreateEdgeStrip("AtmosphereTopSkyStrip", _overlayRoot.transform, _topGradientTexture, 0.86f, 1.00f);
            _bottomShadeStrip = CreateEdgeStrip("AtmosphereBottomShadeStrip", _overlayRoot.transform, _bottomGradientTexture, 0.00f, 0.10f);
            BuildMistRibbons(_overlayRoot.transform);
            BuildAmbientMotes(_overlayRoot.transform);

            ApplyMood(_moodOverride ?? _currentMood);
            StepEffects(0f);
        }

        public void SetOverlayActive(bool active)
        {
            if (_overlayRoot != null && _overlayRoot.activeSelf != active)
            {
                _overlayRoot.SetActive(active);
            }
        }

        public void ApplyMood(WorldAtmosphereMood mood)
        {
            _currentMood = mood;
            if (_overlayRoot == null)
            {
                return;
            }

            Color topTint;
            Color bottomTint;
            Color mistTint;
            Color moteTint;

            switch (mood)
            {
                case WorldAtmosphereMood.HarborNight:
                    topTint = new Color(0.14f, 0.24f, 0.44f, 0.18f);
                    bottomTint = new Color(0.05f, 0.08f, 0.16f, 0.22f);
                    mistTint = new Color(0.56f, 0.72f, 0.90f, 1f);
                    moteTint = new Color(0.76f, 0.92f, 1.00f, 1f);
                    break;

                case WorldAtmosphereMood.WarmInterior:
                    topTint = new Color(0.92f, 0.66f, 0.34f, 0.14f);
                    bottomTint = new Color(0.14f, 0.08f, 0.05f, 0.18f);
                    mistTint = new Color(0.96f, 0.80f, 0.58f, 1f);
                    moteTint = new Color(1.00f, 0.84f, 0.52f, 1f);
                    break;

                default:
                    topTint = new Color(0.76f, 0.90f, 0.98f, 0.14f);
                    bottomTint = new Color(0.08f, 0.14f, 0.18f, 0.14f);
                    mistTint = new Color(0.86f, 0.94f, 0.96f, 1f);
                    moteTint = new Color(1.00f, 0.96f, 0.82f, 1f);
                    break;
            }

            if (_topSkyStrip != null)
            {
                _topSkyStrip.color = topTint;
            }

            if (_bottomShadeStrip != null)
            {
                _bottomShadeStrip.color = bottomTint;
            }

            for (int i = 0; i < _mistRibbons.Count; i++)
            {
                MistRibbon ribbon = _mistRibbons[i];
                if (ribbon.Image != null)
                {
                    Color c = mistTint;
                    c.a = ribbon.BaseAlpha;
                    ribbon.Image.color = c;
                }
            }

            for (int i = 0; i < _ambientMotes.Count; i++)
            {
                AmbientMote mote = _ambientMotes[i];
                if (mote.Image != null)
                {
                    Color c = moteTint;
                    c.a = mote.BaseAlpha;
                    mote.Image.color = c;
                }
            }
        }

        public void StepEffects(float deltaTime)
        {
            if (_overlayRoot == null)
            {
                return;
            }

            float dt = Mathf.Max(0f, deltaTime);
            _elapsed += dt;

            for (int i = 0; i < _mistRibbons.Count; i++)
            {
                MistRibbon ribbon = _mistRibbons[i];
                ribbon.NormalizedX += ribbon.Speed * dt;
                if (ribbon.NormalizedX > 1.35f)
                {
                    ribbon.NormalizedX -= 1.70f;
                }

                float y = ribbon.BaseNormalizedY + Mathf.Sin(_elapsed * ribbon.BobFreq + ribbon.Phase) * ribbon.BobAmp;
                float halfW = ribbon.WidthRatio * 0.5f;
                float halfH = ribbon.HeightRatio * 0.5f;
                ribbon.Rect.anchorMin = new Vector2(ribbon.NormalizedX - halfW, y - halfH);
                ribbon.Rect.anchorMax = new Vector2(ribbon.NormalizedX + halfW, y + halfH);
                ribbon.Rect.offsetMin = Vector2.zero;
                ribbon.Rect.offsetMax = Vector2.zero;

                Color c = ribbon.Image.color;
                float shimmer = 0.85f + 0.15f * Mathf.Sin(_elapsed * 0.65f + ribbon.Phase);
                c.a = ribbon.BaseAlpha * shimmer;
                ribbon.Image.color = c;
            }

            for (int i = 0; i < _ambientMotes.Count; i++)
            {
                AmbientMote mote = _ambientMotes[i];
                mote.NormalizedPos += mote.Velocity * dt;
                if (mote.NormalizedPos.x > 1.06f) mote.NormalizedPos.x -= 1.12f;
                if (mote.NormalizedPos.x < -0.06f) mote.NormalizedPos.x += 1.12f;
                if (mote.NormalizedPos.y > 1.06f) mote.NormalizedPos.y -= 1.12f;
                if (mote.NormalizedPos.y < -0.06f) mote.NormalizedPos.y += 1.12f;

                float swayX = Mathf.Sin(_elapsed * mote.SwayFreq + mote.Phase) * mote.SwayAmp;
                Vector2 anchor = new Vector2(mote.NormalizedPos.x + swayX, mote.NormalizedPos.y);
                mote.Rect.anchorMin = anchor;
                mote.Rect.anchorMax = anchor;
                mote.Rect.sizeDelta = new Vector2(mote.PixelSize, mote.PixelSize);
                mote.Rect.anchoredPosition = Vector2.zero;

                float pulse = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(_elapsed * (0.9f + (i % 3) * 0.25f) + mote.Phase));
                Color c = mote.Image.color;
                c.a = mote.BaseAlpha * pulse;
                mote.Image.color = c;
            }
        }

        public void CleanupVisuals()
        {
            _mistRibbons.Clear();
            _ambientMotes.Clear();

            if (_overlayRoot != null)
            {
                DestroySafe(_overlayRoot);
                _overlayRoot = null;
                _overlayCanvas = null;
                _topSkyStrip = null;
                _bottomShadeStrip = null;
            }

            DestroyTextureSafe(ref _topGradientTexture);
            DestroyTextureSafe(ref _bottomGradientTexture);
            DestroyTextureSafe(ref _mistTexture);
            DestroyTextureSafe(ref _moteTexture);
        }

        private void BuildMistRibbons(Transform parent)
        {
            _mistRibbons.Clear();
            float[] yPositions = { 0.88f, 0.80f, 0.16f, 0.08f };
            float[] speeds = { 0.011f, 0.016f, 0.013f, 0.019f };
            float[] widths = { 0.44f, 0.36f, 0.46f, 0.38f };
            float[] heights = { 0.10f, 0.08f, 0.10f, 0.08f };
            float[] alphas = { 0.065f, 0.050f, 0.060f, 0.045f };

            for (int i = 0; i < MistCount; i++)
            {
                var go = new GameObject("AtmosphereMistRibbon_" + i, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(parent, false);
                var rect = go.GetComponent<RectTransform>();
                var img = go.GetComponent<RawImage>();
                img.texture = _mistTexture;
                img.raycastTarget = false;

                _mistRibbons.Add(new MistRibbon
                {
                    Rect = rect,
                    Image = img,
                    NormalizedX = (i * 0.37f) % 1.2f - 0.1f,
                    BaseNormalizedY = yPositions[i],
                    WidthRatio = widths[i],
                    HeightRatio = heights[i],
                    Speed = speeds[i],
                    BobAmp = 0.010f + (i % 2) * 0.005f,
                    BobFreq = 0.42f + i * 0.11f,
                    Phase = i * 1.47f,
                    BaseAlpha = alphas[i]
                });
            }
        }

        private void BuildAmbientMotes(Transform parent)
        {
            _ambientMotes.Clear();
            for (int i = 0; i < MoteCount; i++)
            {
                var go = new GameObject("AtmosphereMote_" + i, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(parent, false);
                var rect = go.GetComponent<RectTransform>();
                var img = go.GetComponent<RawImage>();
                img.texture = _moteTexture;
                img.raycastTarget = false;

                float x = ((i * 0.193f) + 0.07f) % 1f;
                float y = ((i * 0.271f) + 0.11f) % 1f;
                float vx = 0.008f + (i % 4) * 0.004f;
                float vy = 0.006f + (i % 3) * 0.004f;
                float size = 5f + (i % 3) * 2.5f;

                _ambientMotes.Add(new AmbientMote
                {
                    Rect = rect,
                    Image = img,
                    NormalizedPos = new Vector2(x, y),
                    Velocity = new Vector2(vx, vy),
                    Phase = i * 0.93f,
                    SwayFreq = 0.75f + (i % 4) * 0.2f,
                    SwayAmp = 0.014f + (i % 3) * 0.005f,
                    BaseAlpha = 0.18f + (i % 3) * 0.07f,
                    PixelSize = size
                });
            }
        }

        private static RawImage CreateEdgeStrip(string name, Transform parent, Texture2D texture, float minY, float maxY)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, minY);
            rect.anchorMax = new Vector2(1f, maxY);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var img = go.GetComponent<RawImage>();
            img.texture = texture;
            img.raycastTarget = false;
            return img;
        }

        private static Texture2D BuildVerticalStripTexture(int width, int height, bool fadeDownward)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = fadeDownward ? "RpgWorldAtmosphere_TopSkyStrip" : "RpgWorldAtmosphere_BottomShadeStrip"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                float alpha = fadeDownward ? (t * t) : ((1f - t) * (1f - t));
                Color rowColor = new Color(1f, 1f, 1f, alpha);
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = rowColor;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildMistTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWorldAtmosphere_MistRibbon"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = (y / (float)(height - 1)) * 2f - 1f;
                float vy = Mathf.Exp(-ny * ny * 3.4f);
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float)(width - 1)) * 2f - 1f;
                    float vx = Mathf.Exp(-nx * nx * 2.6f);
                    float alpha = vx * vy;
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildMoteTexture()
        {
            const int size = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWorldAtmosphere_Mote"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.55f);
            Color core = new Color(1f, 1f, 1f, 1f);

            var pixels = new[]
            {
                clear, soft, soft, clear,
                soft,  core, core, soft,
                soft,  core, core, soft,
                clear, soft, soft, clear
            };

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyTextureSafe(ref Texture2D tex)
        {
            if (tex == null)
            {
                return;
            }

            DestroySafe(tex);
            tex = null;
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
