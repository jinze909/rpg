using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum TitleAtmosphereMood
    {
        HarborDusk,
        SoundwellDawn,
        WhitewaterStorm
    }

    /// <summary>
    /// Non-blocking 2D pixel-art title-screen &amp; harbor vista atmosphere director.
    /// Renders pooled point-filtered drifting lantern embers / sea-mist motes and a soft
    /// breathing horizon glow band at a low overlay sorting order so interactive title
    /// controls remain crisp and unobstructed across landscape and 320x800 portrait viewports.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgTitleScreenAtmosphereDirector : MonoBehaviour
    {
        public const int MotePoolSize = 20;
        private const int AtmosphereSortingOrder = -5; // Behind the title controls (order 0).
        private const float MaxGlowAlpha = 0.16f;
        private const float MinGlowAlpha = 0.06f;

        private sealed class DriftMote
        {
            public GameObject Root;
            public RectTransform Rect;
            public RawImage Image;
            public Vector2 NormalizedPos;
            public Vector2 DriftSpeed;
            public float Phase;
            public float SizePx;
            public float BaseAlpha;
        }

        private static RpgTitleScreenAtmosphereDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RawImage _horizonGlowImage;
        private RectTransform _horizonGlowRect;
        private Texture2D _moteTexture;
        private Texture2D _glowTexture;
        private readonly List<DriftMote> _motes = new List<DriftMote>(MotePoolSize);

        private TitleAtmosphereMood _currentMood = TitleAtmosphereMood.HarborDusk;
        private Color _motePrimaryColor = Color.white;
        private Color _moteSecondaryColor = Color.white;
        private Color _horizonBaseColor = Color.white;
        private float _clock;
        private bool _isActive;

        public static RpgTitleScreenAtmosphereDirector Instance => _instance;
        public Canvas AtmosphereCanvas => _canvas;
        public Texture2D MoteTexture => _moteTexture;
        public Texture2D GlowTexture => _glowTexture;
        public TitleAtmosphereMood CurrentMood => _currentMood;
        public bool IsAtmosphereActive => _isActive && _canvasRoot != null && _canvasRoot.activeSelf;
        public float CurrentHorizonAlpha => _horizonGlowImage != null ? _horizonGlowImage.color.a : 0f;
        public int ActiveMoteCount => IsAtmosphereActive ? _motes.Count : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgTitleScreenAtmosphereDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgTitleScreenAtmosphereDirector>();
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
            if (!Application.isPlaying || !_isActive)
            {
                return;
            }

            if (RpgStageWorld.FindVisibleWorld() != null)
            {
                HideAtmosphere();
                return;
            }

            StepAtmosphere(Time.unscaledDeltaTime, Screen.width, Screen.height);
        }

        public void SetAtmosphereMood(TitleAtmosphereMood mood, float viewportWidth = 1280f, float viewportHeight = 720f)
        {
            EnsureVisualsBuilt();

            _currentMood = mood;
            ResolveMoodPalette(mood, out _motePrimaryColor, out _moteSecondaryColor, out _horizonBaseColor);
            _isActive = true;

            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            StepAtmosphere(0f, viewportWidth, viewportHeight);
        }

        public void HideAtmosphere()
        {
            _isActive = false;
            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepAtmosphere(float deltaTime, float viewportWidth, float viewportHeight)
        {
            if (!_isActive || _canvasRoot == null)
            {
                return;
            }

            float dt = Mathf.Clamp(SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            float safeW = Mathf.Clamp(SanitizeFinite(viewportWidth, 1280f), 160f, 8192f);
            float safeH = Mathf.Clamp(SanitizeFinite(viewportHeight, 720f), 160f, 8192f);

            _clock += dt;
            if (_clock > 1000f)
            {
                _clock -= 1000f;
            }

            if (_horizonGlowImage != null && _horizonGlowRect != null)
            {
                float breath = 0.5f + (0.5f * Mathf.Sin(_clock * 0.9f));
                Color glow = _horizonBaseColor;
                glow.a = Mathf.Lerp(MinGlowAlpha, MaxGlowAlpha, breath);
                _horizonGlowImage.color = glow;
                _horizonGlowRect.sizeDelta = new Vector2(safeW, Mathf.Clamp(safeH * 0.24f, 64f, 220f));
            }

            for (int i = 0; i < _motes.Count; i++)
            {
                DriftMote mote = _motes[i];
                mote.NormalizedPos.x = Wrap01(mote.NormalizedPos.x + (mote.DriftSpeed.x * dt));
                mote.NormalizedPos.y = Wrap01(mote.NormalizedPos.y + (mote.DriftSpeed.y * dt));

                float sway = Mathf.Sin((_clock * 1.4f) + mote.Phase) * 8f;
                float x = ((mote.NormalizedPos.x - 0.5f) * safeW) + sway;
                float y = (mote.NormalizedPos.y - 0.5f) * safeH;
                mote.Rect.anchoredPosition = new Vector2(
                    Mathf.Clamp(x, -safeW * 0.49f, safeW * 0.49f),
                    Mathf.Clamp(y, -safeH * 0.49f, safeH * 0.49f));

                float twinkle = 0.55f + (0.45f * Mathf.Sin((_clock * 2.3f) + mote.Phase));
                Color c = i % 2 == 0 ? _motePrimaryColor : _moteSecondaryColor;
                c.a = Mathf.Clamp01(mote.BaseAlpha * twinkle);
                mote.Image.color = c;
            }
        }

        public void CleanupVisuals()
        {
            _isActive = false;
            _motes.Clear();

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _horizonGlowImage = null;
                _horizonGlowRect = null;
            }

            if (_moteTexture != null)
            {
                DestroySafe(_moteTexture);
                _moteTexture = null;
            }

            if (_glowTexture != null)
            {
                DestroySafe(_glowTexture);
                _glowTexture = null;
            }
        }

        public static void ResolveMoodPalette(
            TitleAtmosphereMood mood,
            out Color primaryMote,
            out Color secondaryMote,
            out Color horizonGlow)
        {
            switch (mood)
            {
                case TitleAtmosphereMood.SoundwellDawn:
                    primaryMote = new Color(0.76f, 0.92f, 0.96f, 1f);
                    secondaryMote = new Color(0.96f, 0.90f, 0.72f, 1f);
                    horizonGlow = new Color(0.42f, 0.68f, 0.78f, 1f);
                    break;

                case TitleAtmosphereMood.WhitewaterStorm:
                    primaryMote = new Color(0.84f, 0.86f, 0.90f, 1f);
                    secondaryMote = new Color(0.96f, 0.62f, 0.40f, 1f);
                    horizonGlow = new Color(0.46f, 0.34f, 0.38f, 1f);
                    break;

                default:
                    primaryMote = new Color(0.98f, 0.80f, 0.42f, 1f);
                    secondaryMote = new Color(0.92f, 0.64f, 0.36f, 1f);
                    horizonGlow = new Color(0.76f, 0.54f, 0.28f, 1f);
                    break;
            }
        }

        private void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _moteTexture = BuildPixelMoteTexture();
            _glowTexture = BuildHorizonGlowTexture();

            _canvasRoot = new GameObject("TitleScreenAtmosphereCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = AtmosphereSortingOrder;
            _canvas.pixelPerfect = true;

            var glowGo = new GameObject("HorizonGlowBand", typeof(RectTransform), typeof(RawImage));
            glowGo.transform.SetParent(_canvasRoot.transform, false);
            _horizonGlowRect = glowGo.GetComponent<RectTransform>();
            _horizonGlowRect.anchorMin = new Vector2(0.5f, 1f);
            _horizonGlowRect.anchorMax = new Vector2(0.5f, 1f);
            _horizonGlowRect.pivot = new Vector2(0.5f, 1f);
            _horizonGlowRect.anchoredPosition = Vector2.zero;
            _horizonGlowImage = glowGo.GetComponent<RawImage>();
            _horizonGlowImage.texture = _glowTexture;
            _horizonGlowImage.raycastTarget = false;

            _motes.Clear();
            for (int i = 0; i < MotePoolSize; i++)
            {
                var moteGo = new GameObject("AtmosphereMote_" + i, typeof(RectTransform), typeof(RawImage));
                moteGo.transform.SetParent(_canvasRoot.transform, false);
                var rect = moteGo.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                float size = (i % 3 == 0) ? 4f : 3f;
                rect.sizeDelta = new Vector2(size, size);

                var img = moteGo.GetComponent<RawImage>();
                img.texture = _moteTexture;
                img.raycastTarget = false;

                float nx = ((i * 0.37f) + 0.11f) % 1f;
                float ny = ((i * 0.61f) + 0.07f) % 1f;
                float vx = (i % 2 == 0 ? 1f : -1f) * (0.008f + ((i % 4) * 0.004f));
                float vy = 0.012f + ((i % 5) * 0.005f);

                _motes.Add(new DriftMote
                {
                    Root = moteGo,
                    Rect = rect,
                    Image = img,
                    NormalizedPos = new Vector2(nx, ny),
                    DriftSpeed = new Vector2(vx, vy),
                    Phase = i * 0.85f,
                    SizePx = size,
                    BaseAlpha = 0.34f + ((i % 4) * 0.10f)
                });
            }

            _canvasRoot.SetActive(false);
        }

        private static Texture2D BuildPixelMoteTexture()
        {
            var tex = new Texture2D(3, 3, TextureFormat.RGBA32, false)
            {
                name = "RpgTitleAtmosphereMote",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.55f);
            Color core = Color.white;
            Color[] pixels =
            {
                clear, soft, clear,
                soft,  core, soft,
                clear, soft, clear
            };

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildHorizonGlowTexture()
        {
            const int height = 16;
            var tex = new Texture2D(1, height, TextureFormat.RGBA32, false)
            {
                name = "RpgTitleHorizonGlow",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[height];
            for (int y = 0; y < height; y++)
            {
                float t = (float)y / (height - 1);
                pixels[y] = new Color(1f, 1f, 1f, t * t);
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static float Wrap01(float value)
        {
            float wrapped = value % 1f;
            return wrapped < 0f ? wrapped + 1f : wrapped;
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
