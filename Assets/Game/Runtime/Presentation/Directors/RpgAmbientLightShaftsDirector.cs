using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum LightShaftPreset
    {
        LinchaoDawnSunbeams,
        EchoWellSkylightShafts,
        ArchiveDustBeams,
        HarborLanternBeams
    }

    /// <summary>
    /// Non-blocking pixel-art volumetric light shafts and drifting golden dust motes director.
    /// Renders 3 angled stepped-alpha pixel light beams and 8 floating dust motes tuned to
    /// Linchao dawn, EchoWell skylights, Archive dust beams, and Harbor lantern nights;
    /// stays completely inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgAmbientLightShaftsDirector : MonoBehaviour
    {
        private const int ShaftSortingOrder = 140;
        private const int BeamCount = 3;
        private const int MoteCount = 8;
        private const float FadeInDuration = 0.50f;
        private const float FadeOutDuration = 0.42f;

        private static readonly Color DawnBeamColor = new Color(1.00f, 0.86f, 0.56f, 0.16f);
        private static readonly Color DawnMoteColor = new Color(1.00f, 0.94f, 0.72f, 0.82f);
        private static readonly Color EchoWellBeamColor = new Color(0.70f, 0.92f, 0.86f, 0.15f);
        private static readonly Color EchoWellMoteColor = new Color(0.84f, 0.98f, 0.92f, 0.78f);
        private static readonly Color ArchiveBeamColor = new Color(0.92f, 0.82f, 0.62f, 0.14f);
        private static readonly Color ArchiveMoteColor = new Color(0.96f, 0.90f, 0.74f, 0.76f);
        private static readonly Color HarborBeamColor = new Color(0.98f, 0.72f, 0.36f, 0.15f);
        private static readonly Color HarborMoteColor = new Color(1.00f, 0.84f, 0.52f, 0.84f);

        private static RpgAmbientLightShaftsDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform[] _beamRects;
        private RawImage[] _beamImages;
        private RectTransform[] _moteRects;
        private RawImage[] _moteImages;
        private Texture2D _beamTexture;
        private Texture2D _moteTexture;

        private LightShaftPreset _currentPreset = LightShaftPreset.LinchaoDawnSunbeams;
        private float _targetIntensity = 1f;
        private float _fadeRatio;
        private float _elapsed;
        private bool _isActive;
        private bool _isFadingOut;

        public static RpgAmbientLightShaftsDirector Instance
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
        public Canvas ShaftsCanvas => _canvas;
        public Texture2D BeamTexture => _beamTexture;
        public Texture2D MoteTexture => _moteTexture;
        public LightShaftPreset CurrentPreset => _currentPreset;
        public bool IsShaftsVisible => (_isActive || _isFadingOut) && _canvasRoot != null && _canvasRoot.activeSelf;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public int ActiveBeamCount => _beamRects != null ? _beamRects.Length : 0;
        public int ActiveMoteCount => _moteRects != null ? _moteRects.Length : 0;
        public Color CurrentBeamColor => (_beamImages != null && _beamImages.Length > 0 && _beamImages[0] != null)
            ? _beamImages[0].color
            : Color.clear;

        public Vector2 GetMoteAnchoredPosition(int index)
        {
            if (_moteRects == null || index < 0 || index >= _moteRects.Length || _moteRects[index] == null)
            {
                return Vector2.zero;
            }

            return _moteRects[index].anchoredPosition;
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgAmbientLightShaftsDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgAmbientLightShaftsDirector>();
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
            if (!Application.isPlaying || (!_isActive && !_isFadingOut))
            {
                return;
            }

            StepShafts(Time.unscaledDeltaTime, Screen.width, Screen.height);
        }

        public void ShowLightShafts(LightShaftPreset preset, float intensity = 1f)
        {
            EnsureVisualsBuilt();

            _currentPreset = preset;
            _targetIntensity = Mathf.Clamp(SanitizeFinite(intensity, 1f), 0.1f, 1.25f);
            _isActive = true;
            _isFadingOut = false;

            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            ApplyMotion(Screen.width, Screen.height);
        }

        public void HideLightShafts(bool immediate = false)
        {
            _isActive = false;
            if (immediate || _canvasRoot == null || !_canvasRoot.activeSelf)
            {
                _isFadingOut = false;
                _fadeRatio = 0f;
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 0f;
                }

                if (_canvasRoot != null && _canvasRoot.activeSelf)
                {
                    _canvasRoot.SetActive(false);
                }

                return;
            }

            _isFadingOut = true;
        }

        public void StepShafts(float deltaTime, float viewportWidth, float viewportHeight)
        {
            if (!_isActive && !_isFadingOut)
            {
                return;
            }

            float dt = Mathf.Clamp(SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            _elapsed += dt;

            if (_isActive)
            {
                _fadeRatio = FadeInDuration > 0f
                    ? Mathf.Min(1f, _fadeRatio + (dt / FadeInDuration))
                    : 1f;
            }
            else if (_isFadingOut)
            {
                _fadeRatio = FadeOutDuration > 0f
                    ? Mathf.Max(0f, _fadeRatio - (dt / FadeOutDuration))
                    : 0f;

                if (_fadeRatio <= 0.0001f)
                {
                    HideLightShafts(immediate: true);
                    return;
                }
            }

            ApplyMotion(viewportWidth, viewportHeight);
        }

        public static void ResolvePresetColors(LightShaftPreset preset, out Color beamColor, out Color moteColor)
        {
            switch (preset)
            {
                case LightShaftPreset.EchoWellSkylightShafts:
                    beamColor = EchoWellBeamColor;
                    moteColor = EchoWellMoteColor;
                    break;

                case LightShaftPreset.ArchiveDustBeams:
                    beamColor = ArchiveBeamColor;
                    moteColor = ArchiveMoteColor;
                    break;

                case LightShaftPreset.HarborLanternBeams:
                    beamColor = HarborBeamColor;
                    moteColor = HarborMoteColor;
                    break;

                default:
                    beamColor = DawnBeamColor;
                    moteColor = DawnMoteColor;
                    break;
            }
        }

        public void CleanupVisuals()
        {
            _isActive = false;
            _isFadingOut = false;
            _fadeRatio = 0f;
            _elapsed = 0f;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _beamRects = null;
                _beamImages = null;
                _moteRects = null;
                _moteImages = null;
            }

            if (_beamTexture != null)
            {
                DestroySafe(_beamTexture);
                _beamTexture = null;
            }

            if (_moteTexture != null)
            {
                DestroySafe(_moteTexture);
                _moteTexture = null;
            }
        }

        private void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _beamTexture = BuildSteppedBeamTexture();
            _moteTexture = BuildDustMoteTexture();

            _canvasRoot = new GameObject("AmbientLightShaftsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = ShaftSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            _beamRects = new RectTransform[BeamCount];
            _beamImages = new RawImage[BeamCount];
            for (int i = 0; i < BeamCount; i++)
            {
                var beamGo = new GameObject("LightShaftBeam_" + i, typeof(RectTransform), typeof(RawImage));
                beamGo.transform.SetParent(_canvasRoot.transform, false);
                var rect = beamGo.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.localRotation = Quaternion.Euler(0f, 0f, -24f - (i * 3f));

                var img = beamGo.GetComponent<RawImage>();
                img.texture = _beamTexture;
                img.color = DawnBeamColor;
                img.raycastTarget = false;

                _beamRects[i] = rect;
                _beamImages[i] = img;
            }

            _moteRects = new RectTransform[MoteCount];
            _moteImages = new RawImage[MoteCount];
            for (int i = 0; i < MoteCount; i++)
            {
                var moteGo = new GameObject("DustMote_" + i, typeof(RectTransform), typeof(RawImage));
                moteGo.transform.SetParent(_canvasRoot.transform, false);
                var rect = moteGo.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
                float px = (i % 3 == 0) ? 4f : 3f;
                rect.sizeDelta = new Vector2(px, px);

                var img = moteGo.GetComponent<RawImage>();
                img.texture = _moteTexture;
                img.color = DawnMoteColor;
                img.raycastTarget = false;

                _moteRects[i] = rect;
                _moteImages[i] = img;
            }

            _canvasRoot.SetActive(false);
        }

        private void ApplyMotion(float viewportWidth, float viewportHeight)
        {
            float safeW = Mathf.Max(160f, SanitizeFinite(viewportWidth, 320f));
            float safeH = Mathf.Max(120f, SanitizeFinite(viewportHeight, 180f));

            ResolvePresetColors(_currentPreset, out Color baseBeam, out Color baseMote);
            _canvasGroup.alpha = Mathf.Clamp01(_fadeRatio * _targetIntensity);

            if (_beamRects != null && _beamImages != null)
            {
                float beamHeight = safeH * 1.15f;
                for (int i = 0; i < _beamRects.Length; i++)
                {
                    float widthRatio = i == 1 ? 0.22f : 0.16f;
                    float beamWidth = Mathf.Clamp(safeW * widthRatio, 36f, 220f);
                    float anchorX = safeW * (0.20f + (i * 0.28f));
                    float sway = Mathf.Sin((_elapsed * 0.7f) + (i * 1.6f)) * 8f;
                    float breath = 0.78f + (Mathf.Sin((_elapsed * 1.15f) + (i * 2.1f)) * 0.22f);

                    _beamRects[i].sizeDelta = new Vector2(beamWidth, beamHeight);
                    _beamRects[i].anchoredPosition = new Vector2(anchorX + sway, 16f);
                    _beamImages[i].color = new Color(baseBeam.r, baseBeam.g, baseBeam.b, baseBeam.a * breath);
                }
            }

            if (_moteRects != null && _moteImages != null)
            {
                for (int i = 0; i < _moteRects.Length; i++)
                {
                    float phase = i / (float)MoteCount;
                    float cycle = ((_elapsed * (0.09f + ((i % 3) * 0.025f))) + phase) % 1f;
                    float xBase = safeW * (0.12f + (0.76f * ((i + 0.5f) / MoteCount)));
                    float driftX = Mathf.Sin((_elapsed * 1.3f) + (i * 1.7f)) * 12f;
                    float yPos = safeH * (0.18f + (0.70f * (1f - cycle)));

                    _moteRects[i].anchoredPosition = new Vector2(
                        Mathf.Clamp(xBase + driftX, 8f, safeW - 8f),
                        Mathf.Clamp(yPos, 8f, safeH - 8f));

                    float twinkle = Mathf.Sin(cycle * Mathf.PI) * (0.65f + (0.35f * Mathf.Sin((_elapsed * 3.4f) + i)));
                    _moteImages[i].color = new Color(baseMote.r, baseMote.g, baseMote.b, baseMote.a * Mathf.Clamp01(twinkle));
                }
            }
        }

        private static Texture2D BuildSteppedBeamTexture()
        {
            const int width = 16;
            const int height = 16;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgAmbientLightShaftBeam",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[width * height];
            float halfW = (width - 1) * 0.5f;
            for (int y = 0; y < height; y++)
            {
                float verticalFade = y / (float)(height - 1);
                for (int x = 0; x < width; x++)
                {
                    float edgeDist = Mathf.Abs(x - halfW) / halfW;
                    float horizontalFade = Mathf.Clamp01(1f - edgeDist);
                    float raw = horizontalFade * verticalFade;
                    float stepped = Mathf.Floor(raw * 4f) / 4f;
                    pixels[(y * width) + x] = new Color(1f, 1f, 1f, stepped);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildDustMoteTexture()
        {
            string[] rows =
            {
                ".o.",
                "oOo",
                ".o."
            };

            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgAmbientDustMote",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.55f);
            Color core = Color.white;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    pixels[(y * size) + x] = c == 'O' ? core : (c == 'o' ? soft : clear);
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
