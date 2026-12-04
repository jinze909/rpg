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
    /// Adds a subtle, non-blocking M1 atmospheric depth layer over world-exploration scenes:
    /// soft edge vignette, adaptive horizon sky-wash, parallax sea-mist ribbons, and drifting ambient motes.
    /// Renders behind all HUD/dialogue canvases (sortingOrder = 5) and hides on title and battle screens.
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
        private RawImage _vignetteImage;
        private RawImage _horizonImage;
        private Texture2D _vignetteTexture;
        private Texture2D _horizonTexture;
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
        public Texture2D VignetteTexture => _vignetteTexture;
        public Texture2D HorizonTexture => _horizonTexture;
        public Texture2D MistTexture => _mistTexture;
        public Texture2D MoteTexture => _moteTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_instance != null)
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
            bool hasWorld = false;
            bool blockedByTitleOrBattle = false;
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
                    blockedByTitleOrBattle = true;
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

            bool shouldShow = hasWorld && !blockedByTitleOrBattle;
            if (!shouldShow)
            {
                SetOverlayActive(false);
                return;
            }

            EnsureVisualsBuilt();
            string sceneName = SceneManager.GetActiveScene().name;
            WorldAtmosphereMood desiredMood = _moodOverride ?? ResolveMoodFromContext(sceneName, worldHint);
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

            _vignetteTexture = BuildVignetteTexture(128, 72);
            _horizonTexture = BuildHorizonTexture(16, 64);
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

            _horizonImage = CreateFullscreenRawImage("AtmosphereHorizonWash", _overlayRoot.transform, _horizonTexture);
            BuildMistRibbons(_overlayRoot.transform);
            BuildAmbientMotes(_overlayRoot.transform);
            _vignetteImage = CreateFullscreenRawImage("AtmosphereVignette", _overlayRoot.transform, _vignetteTexture);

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

            Color vignetteTint;
            Color horizonTint;
            Color mistTint;
            Color moteTint;

            switch (mood)
            {
                case WorldAtmosphereMood.HarborNight:
                    vignetteTint = new Color(0.05f, 0.08f, 0.17f, 0.26f);
                    horizonTint = new Color(0.16f, 0.28f, 0.50f, 0.12f);
                    mistTint = new Color(0.56f, 0.72f, 0.90f, 1f);
                    moteTint = new Color(0.76f, 0.92f, 1.00f, 1f);
                    break;

                case WorldAtmosphereMood.WarmInterior:
                    vignetteTint = new Color(0.14f, 0.08f, 0.05f, 0.22f);
                    horizonTint = new Color(0.95f, 0.68f, 0.36f, 0.10f);
                    mistTint = new Color(0.96f, 0.80f, 0.58f, 1f);
                    moteTint = new Color(1.00f, 0.84f, 0.52f, 1f);
                    break;

                default:
                    vignetteTint = new Color(0.08f, 0.14f, 0.18f, 0.18f);
                    horizonTint = new Color(0.78f, 0.92f, 0.98f, 0.11f);
                    mistTint = new Color(0.86f, 0.94f, 0.96f, 1f);
                    moteTint = new Color(1.00f, 0.96f, 0.82f, 1f);
                    break;
            }

            if (_vignetteImage != null)
            {
                _vignetteImage.color = vignetteTint;
            }

            if (_horizonImage != null)
            {
                _horizonImage.color = horizonTint;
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
                _vignetteImage = null;
                _horizonImage = null;
            }

            DestroyTextureSafe(ref _vignetteTexture);
            DestroyTextureSafe(ref _horizonTexture);
            DestroyTextureSafe(ref _mistTexture);
            DestroyTextureSafe(ref _moteTexture);
        }

        private void BuildMistRibbons(Transform parent)
        {
            _mistRibbons.Clear();
            float[] yPositions = { 0.84f, 0.72f, 0.24f, 0.13f };
            float[] speeds = { 0.011f, 0.016f, 0.013f, 0.019f };
            float[] widths = { 0.58f, 0.46f, 0.62f, 0.48f };
            float[] heights = { 0.14f, 0.11f, 0.13f, 0.10f };
            float[] alphas = { 0.075f, 0.055f, 0.065f, 0.050f };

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
                    BobAmp = 0.012f + (i % 2) * 0.006f,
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

        private static RawImage CreateFullscreenRawImage(string name, Transform parent, Texture2D texture)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var img = go.GetComponent<RawImage>();
            img.texture = texture;
            img.raycastTarget = false;
            return img;
        }

        private static Texture2D BuildVignetteTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWorldAtmosphere_Vignette"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = (y / (float)(height - 1)) * 2f - 1f;
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float)(width - 1)) * 2f - 1f;
                    float radial = Mathf.Sqrt(nx * nx * 0.85f + ny * ny * 1.05f);
                    float edge = Mathf.SmoothStep(0.62f, 1.32f, radial);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, edge * edge);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildHorizonTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWorldAtmosphere_Horizon"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                float alpha = Mathf.SmoothStep(0.45f, 1.0f, t);
                Color rowColor = new Color(1f, 1f, 1f, alpha * alpha);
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
