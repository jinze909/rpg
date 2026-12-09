using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum MemoryEchoTone
    {
        SepiaArchive,
        HarborMist,
        LanternEmber
    }

    /// <summary>
    /// Non-blocking pixel-art memory echo and flashback letterbox frame director.
    /// Eases in cinematic ink letterbox bars, a subtle atmospheric tint wash, and four
    /// 7x7 point-filtered brass/mist corner brackets for flashback narrative beats;
    /// stays completely inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgMemoryEchoFlashbackFrameDirector : MonoBehaviour
    {
        private const int FrameSortingOrder = 142;
        private const float EnterDuration = 0.42f;
        private const float ExitDuration = 0.36f;
        private const float BracketSizePx = 14f;
        private const float BracketInsetPx = 10f;

        private static readonly Color LetterboxInkColor = new Color(0.05f, 0.05f, 0.08f, 0.94f);
        private static readonly Color SepiaWashColor = new Color(0.62f, 0.48f, 0.30f, 0.16f);
        private static readonly Color SepiaBracketColor = new Color(0.88f, 0.76f, 0.46f, 0.92f);
        private static readonly Color HarborWashColor = new Color(0.32f, 0.44f, 0.56f, 0.16f);
        private static readonly Color HarborBracketColor = new Color(0.74f, 0.82f, 0.90f, 0.90f);
        private static readonly Color LanternWashColor = new Color(0.56f, 0.34f, 0.18f, 0.17f);
        private static readonly Color LanternBracketColor = new Color(0.95f, 0.74f, 0.38f, 0.94f);

        private static RpgMemoryEchoFlashbackFrameDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RawImage _washImage;
        private RectTransform _topBarRect;
        private RectTransform _bottomBarRect;
        private RectTransform[] _bracketRects;
        private RawImage[] _bracketImages;
        private Texture2D _bracketTexture;

        private MemoryEchoTone _currentTone = MemoryEchoTone.SepiaArchive;
        private float _openRatio;
        private float _elapsed;
        private bool _isActive;
        private bool _isExiting;

        public static RpgMemoryEchoFlashbackFrameDirector Instance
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
        public Canvas FrameCanvas => _canvas;
        public Texture2D BracketTexture => _bracketTexture;
        public MemoryEchoTone CurrentTone => _currentTone;
        public bool IsFrameVisible => (_isActive || _isExiting) && _canvasRoot != null && _canvasRoot.activeSelf;
        public float OpenRatio => _openRatio;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public float CurrentBarHeight => _topBarRect != null ? _topBarRect.sizeDelta.y : 0f;
        public int CornerBracketCount => _bracketImages != null ? _bracketImages.Length : 0;
        public Color CurrentWashColor => _washImage != null ? _washImage.color : Color.clear;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgMemoryEchoFlashbackFrameDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgMemoryEchoFlashbackFrameDirector>();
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
            if (!Application.isPlaying || (!_isActive && !_isExiting))
            {
                return;
            }

            StepFrame(Time.unscaledDeltaTime, Screen.width, Screen.height);
        }

        public void EnterMemoryEcho(MemoryEchoTone tone)
        {
            EnsureVisualsBuilt();

            _currentTone = tone;
            _isActive = true;
            _isExiting = false;

            ApplyPalette(tone);
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            ApplyLayout(Screen.width, Screen.height);
        }

        public void ExitMemoryEcho(bool immediate = false)
        {
            _isActive = false;
            if (immediate || _canvasRoot == null || !_canvasRoot.activeSelf)
            {
                _isExiting = false;
                _openRatio = 0f;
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

            _isExiting = true;
        }

        public void StepFrame(float deltaTime, float viewportWidth, float viewportHeight)
        {
            if (!_isActive && !_isExiting)
            {
                return;
            }

            float dt = Mathf.Clamp(SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            _elapsed += dt;

            if (_isActive)
            {
                _openRatio = EnterDuration > 0f
                    ? Mathf.Min(1f, _openRatio + (dt / EnterDuration))
                    : 1f;
            }
            else if (_isExiting)
            {
                _openRatio = ExitDuration > 0f
                    ? Mathf.Max(0f, _openRatio - (dt / ExitDuration))
                    : 0f;

                if (_openRatio <= 0.0001f)
                {
                    ExitMemoryEcho(immediate: true);
                    return;
                }
            }

            ApplyLayout(viewportWidth, viewportHeight);
        }

        public static float ComputeTargetBarHeight(float viewportHeight)
        {
            float safeH = Mathf.Max(160f, SanitizeFinite(viewportHeight, 180f));
            return Mathf.Clamp(safeH * 0.085f, 14f, 44f);
        }

        public static void ResolveToneColors(MemoryEchoTone tone, out Color washColor, out Color bracketColor)
        {
            switch (tone)
            {
                case MemoryEchoTone.HarborMist:
                    washColor = HarborWashColor;
                    bracketColor = HarborBracketColor;
                    break;

                case MemoryEchoTone.LanternEmber:
                    washColor = LanternWashColor;
                    bracketColor = LanternBracketColor;
                    break;

                default:
                    washColor = SepiaWashColor;
                    bracketColor = SepiaBracketColor;
                    break;
            }
        }

        public void CleanupVisuals()
        {
            _isActive = false;
            _isExiting = false;
            _openRatio = 0f;
            _elapsed = 0f;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _washImage = null;
                _topBarRect = null;
                _bottomBarRect = null;
                _bracketRects = null;
                _bracketImages = null;
            }

            if (_bracketTexture != null)
            {
                DestroySafe(_bracketTexture);
                _bracketTexture = null;
            }
        }

        private void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _bracketTexture = BuildCornerBracketTexture();

            _canvasRoot = new GameObject("MemoryEchoFlashbackFrameCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = FrameSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var washGo = new GameObject("MemoryEchoTintWash", typeof(RectTransform), typeof(RawImage));
            washGo.transform.SetParent(_canvasRoot.transform, false);
            var washRect = washGo.GetComponent<RectTransform>();
            washRect.anchorMin = Vector2.zero;
            washRect.anchorMax = Vector2.one;
            washRect.offsetMin = Vector2.zero;
            washRect.offsetMax = Vector2.zero;
            _washImage = washGo.GetComponent<RawImage>();
            _washImage.color = SepiaWashColor;
            _washImage.raycastTarget = false;

            _topBarRect = CreateLetterboxBar(_canvasRoot.transform, "TopLetterboxBar", anchorTop: true);
            _bottomBarRect = CreateLetterboxBar(_canvasRoot.transform, "BottomLetterboxBar", anchorTop: false);

            _bracketRects = new RectTransform[4];
            _bracketImages = new RawImage[4];
            Vector2[] anchors =
            {
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0f, 0f),
                new Vector2(1f, 0f)
            };
            Vector3[] scales =
            {
                new Vector3(1f, 1f, 1f),
                new Vector3(-1f, 1f, 1f),
                new Vector3(1f, -1f, 1f),
                new Vector3(-1f, -1f, 1f)
            };

            for (int i = 0; i < 4; i++)
            {
                var bracketGo = new GameObject("CornerBracket_" + i, typeof(RectTransform), typeof(RawImage));
                bracketGo.transform.SetParent(_canvasRoot.transform, false);
                var rect = bracketGo.GetComponent<RectTransform>();
                rect.anchorMin = anchors[i];
                rect.anchorMax = anchors[i];
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(BracketSizePx, BracketSizePx);
                rect.localScale = scales[i];

                var img = bracketGo.GetComponent<RawImage>();
                img.texture = _bracketTexture;
                img.color = SepiaBracketColor;
                img.raycastTarget = false;

                _bracketRects[i] = rect;
                _bracketImages[i] = img;
            }

            _canvasRoot.SetActive(false);
        }

        private void ApplyPalette(MemoryEchoTone tone)
        {
            ResolveToneColors(tone, out Color washColor, out Color bracketColor);
            if (_washImage != null)
            {
                _washImage.color = washColor;
            }

            if (_bracketImages != null)
            {
                for (int i = 0; i < _bracketImages.Length; i++)
                {
                    if (_bracketImages[i] != null)
                    {
                        _bracketImages[i].color = bracketColor;
                    }
                }
            }
        }

        private void ApplyLayout(float viewportWidth, float viewportHeight)
        {
            float eased = 1f - ((1f - _openRatio) * (1f - _openRatio));
            float barHeight = ComputeTargetBarHeight(viewportHeight) * eased;
            float breathe = 0.94f + (Mathf.Sin(_elapsed * 1.8f) * 0.06f);

            _canvasGroup.alpha = Mathf.Clamp01(eased * breathe);

            if (_topBarRect != null)
            {
                _topBarRect.sizeDelta = new Vector2(0f, barHeight);
            }

            if (_bottomBarRect != null)
            {
                _bottomBarRect.sizeDelta = new Vector2(0f, barHeight);
            }

            if (_bracketRects != null)
            {
                float insetX = Mathf.Min(BracketInsetPx, Mathf.Max(4f, SanitizeFinite(viewportWidth, 320f) * 0.04f));
                float insetY = barHeight + 6f;
                _bracketRects[0].anchoredPosition = new Vector2(insetX, -insetY);
                _bracketRects[1].anchoredPosition = new Vector2(-insetX, -insetY);
                _bracketRects[2].anchoredPosition = new Vector2(insetX, insetY);
                _bracketRects[3].anchoredPosition = new Vector2(-insetX, insetY);
            }
        }

        private static RectTransform CreateLetterboxBar(Transform parent, string name, bool anchorTop)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            float y = anchorTop ? 1f : 0f;
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, y);
            rect.pivot = new Vector2(0.5f, y);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;

            var img = go.GetComponent<RawImage>();
            img.color = LetterboxInkColor;
            img.raycastTarget = false;
            return rect;
        }

        private static Texture2D BuildCornerBracketTexture()
        {
            string[] rows =
            {
                "#######",
                "#OOOOO#",
                "#O#####",
                "#O#....",
                "#O#....",
                "#O#....",
                "###...."
            };

            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgMemoryEchoCornerBracket",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.12f, 0.10f, 0.08f, 0.94f);
            Color core = Color.white;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    pixels[(y * size) + x] = c == 'O' ? core : (c == '#' ? outline : clear);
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
