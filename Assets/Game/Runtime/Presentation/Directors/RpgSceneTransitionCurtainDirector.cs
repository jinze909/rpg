using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum TransitionCurtainMood
    {
        InkScroll,
        TideMist,
        EmberClash
    }

    public enum TransitionCurtainPhase
    {
        Idle,
        Closing,
        Holding,
        Opening
    }

    /// <summary>
    /// Renders a snappy, non-blocking dual-shutter ink-and-brass pixel scene transition curtain
    /// with point-filtered 16x4 dithered pixel fringes and an 11x11 brass compass-diamond crest
    /// whenever the active RpgStageWorld switches or an explicit transition is triggered.
    /// Reuses RpgStageWorld.FindVisibleWorld(), stays non-blocking (no GraphicRaycaster,
    /// raycastTarget = false), and deactivates completely when idle or canceled.
    /// </summary>
    public sealed class RpgSceneTransitionCurtainDirector : MonoBehaviour
    {
        private const int CurtainSortingOrder = 210;
        private const float ContextPollInterval = 0.25f;
        private const float DefaultCloseDuration = 0.18f;
        private const float DefaultHoldDuration = 0.10f;
        private const float DefaultOpenDuration = 0.28f;
        private const float FringeHeightPx = 12f;
        private const float TrimHeightPx = 2f;

        private static RpgSceneTransitionCurtainDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _topBandRect;
        private RectTransform _bottomBandRect;
        private Image _topBandImage;
        private Image _bottomBandImage;
        private Image _topTrimImage;
        private Image _bottomTrimImage;
        private RawImage _topFringeImage;
        private RawImage _bottomFringeImage;
        private RawImage _crestImage;
        private RectTransform _crestRect;

        private Texture2D _ditherFringeTexture;
        private Texture2D _crestTexture;

        private RpgStageWorld _lastObservedWorld;
        private float _pollTimer;

        private TransitionCurtainMood _activeMood = TransitionCurtainMood.InkScroll;
        private TransitionCurtainPhase _phase = TransitionCurtainPhase.Idle;
        private float _phaseElapsed;
        private float _closeDuration = DefaultCloseDuration;
        private float _holdDuration = DefaultHoldDuration;
        private float _openDuration = DefaultOpenDuration;
        private float _closedProgress;

        public static RpgSceneTransitionCurtainDirector Instance => _instance;
        public Canvas CurtainCanvas => _canvas;
        public Texture2D DitherFringeTexture => _ditherFringeTexture;
        public Texture2D CrestTexture => _crestTexture;
        public TransitionCurtainMood ActiveMood => _activeMood;
        public TransitionCurtainPhase Phase => _phase;
        public float ClosedProgress => _closedProgress;
        public bool IsTransitioning => _phase != TransitionCurtainPhase.Idle;
        public bool IsCanvasActive => _canvasRoot != null && _canvasRoot.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgSceneTransitionCurtainDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgSceneTransitionCurtainDirector>();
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

        private void OnEnable() => Canvas.preWillRenderCanvases += ResolveTrimRenderThickness;

        private void OnDisable() => Canvas.preWillRenderCanvases -= ResolveTrimRenderThickness;

        // Let the authored trim keep its design units at ordinary scales, but do not let
        // a narrow native canvas shrink it below one rendered pixel.
        private void ResolveTrimRenderThickness()
        {
            if (_canvas == null || !_canvas.isActiveAndEnabled ||
                _topTrimImage == null || _bottomTrimImage == null)
                return;

            float canvasScale = _canvas.scaleFactor;
            if (canvasScale <= 0f || float.IsNaN(canvasScale) || float.IsInfinity(canvasScale))
                return;

            float height = Mathf.Max(TrimHeightPx, 1f / canvasScale);
            ApplyTrimHeight(_topTrimImage.rectTransform, height);
            ApplyTrimHeight(_bottomTrimImage.rectTransform, height);
        }

        private static void ApplyTrimHeight(RectTransform trim, float height)
        {
            if (!Mathf.Approximately(trim.sizeDelta.y, height))
                trim.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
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
            if (!Application.isPlaying)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _pollTimer -= dt;
            if (_pollTimer <= 0f)
            {
                _pollTimer = ContextPollInterval;
                RefreshWorldTransition();
            }

            if (_phase != TransitionCurtainPhase.Idle)
            {
                StepTransition(dt);
            }
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _ditherFringeTexture = BuildPixelDitherFringeTexture();
            _crestTexture = BuildPixelDiamondCrestTexture();

            _canvasRoot = new GameObject(
                "SceneTransitionCurtainCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = CurtainSortingOrder;
            _canvas.overrideSorting = true;

            var scaler = _canvasRoot.GetComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1920f, 1080f));

            _topBandRect = CreateShutterBand(
                "TopInkShutter",
                _canvasRoot.transform,
                isTop: true,
                out _topBandImage,
                out _topTrimImage,
                out _topFringeImage);

            _bottomBandRect = CreateShutterBand(
                "BottomInkShutter",
                _canvasRoot.transform,
                isTop: false,
                out _bottomBandImage,
                out _bottomTrimImage,
                out _bottomFringeImage);

            var crestGo = new GameObject("TransitionBrassCrest", typeof(RectTransform), typeof(RawImage));
            crestGo.transform.SetParent(_canvasRoot.transform, false);
            _crestRect = crestGo.GetComponent<RectTransform>();
            _crestRect.anchorMin = new Vector2(0.5f, 0.5f);
            _crestRect.anchorMax = new Vector2(0.5f, 0.5f);
            _crestRect.pivot = new Vector2(0.5f, 0.5f);
            _crestRect.sizeDelta = new Vector2(22f, 22f);
            _crestRect.anchoredPosition = Vector2.zero;

            _crestImage = crestGo.GetComponent<RawImage>();
            _crestImage.texture = _crestTexture;
            _crestImage.color = Color.clear;
            _crestImage.raycastTarget = false;

            _canvasRoot.SetActive(false);
        }

        public void RefreshWorldTransition()
        {
            RpgStageWorld visibleWorld = RpgStageWorld.FindVisibleWorld();
            if (visibleWorld == null)
            {
                _lastObservedWorld = null;
                return;
            }

            if (_lastObservedWorld == null)
            {
                _lastObservedWorld = visibleWorld;
                return;
            }

            if (visibleWorld != _lastObservedWorld)
            {
                _lastObservedWorld = visibleWorld;
                TriggerTransition(ResolveWorldMood(visibleWorld));
            }
        }

        public static TransitionCurtainMood ResolveWorldMood(RpgStageWorld world)
        {
            if (world is LinchaoSquareWorld)
            {
                return TransitionCurtainMood.TideMist;
            }

            if (world is WhitewaterCrossingWorld)
            {
                return TransitionCurtainMood.EmberClash;
            }

            return TransitionCurtainMood.InkScroll;
        }

        public void TriggerTransition(
            TransitionCurtainMood mood,
            float closeDuration = DefaultCloseDuration,
            float holdDuration = DefaultHoldDuration,
            float openDuration = DefaultOpenDuration)
        {
            EnsureVisualsBuilt();

            _activeMood = mood;
            _closeDuration = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(closeDuration, DefaultCloseDuration), 0.04f, 1.5f);
            _holdDuration = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(holdDuration, DefaultHoldDuration), 0f, 1.0f);
            _openDuration = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(openDuration, DefaultOpenDuration), 0.04f, 1.5f);

            _phase = TransitionCurtainPhase.Closing;
            _phaseElapsed = 0f;
            _closedProgress = 0f;

            ApplyPalette(mood);
            _canvasRoot.SetActive(true);
            ApplyShutterGeometry(0f);
        }

        public void CancelTransition()
        {
            _phase = TransitionCurtainPhase.Idle;
            _phaseElapsed = 0f;
            _closedProgress = 0f;

            if (_canvasRoot != null)
            {
                ApplyShutterGeometry(0f);
                if (_canvasRoot.activeSelf)
                {
                    _canvasRoot.SetActive(false);
                }
            }
        }

        public void StepTransition(float deltaTime)
        {
            if (_canvasRoot == null || _phase == TransitionCurtainPhase.Idle)
            {
                return;
            }

            float dt = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(deltaTime, 0f));
            _phaseElapsed += dt;

            if (_phase == TransitionCurtainPhase.Closing)
            {
                float t = Mathf.Clamp01(_phaseElapsed / _closeDuration);
                _closedProgress = EaseOutCubic(t);
                ApplyShutterGeometry(_closedProgress);

                if (_phaseElapsed >= _closeDuration)
                {
                    _phaseElapsed -= _closeDuration;
                    _phase = _holdDuration > 0f ? TransitionCurtainPhase.Holding : TransitionCurtainPhase.Opening;
                    _closedProgress = 1f;
                    ApplyShutterGeometry(1f);
                }
            }

            if (_phase == TransitionCurtainPhase.Holding)
            {
                _closedProgress = 1f;
                ApplyShutterGeometry(1f);

                if (_phaseElapsed >= _holdDuration)
                {
                    _phaseElapsed -= _holdDuration;
                    _phase = TransitionCurtainPhase.Opening;
                }
            }

            if (_phase == TransitionCurtainPhase.Opening)
            {
                float t = Mathf.Clamp01(_phaseElapsed / _openDuration);
                _closedProgress = 1f - EaseInOutQuad(t);
                ApplyShutterGeometry(_closedProgress);

                if (_phaseElapsed >= _openDuration)
                {
                    CancelTransition();
                }
            }
        }

        public void CleanupVisuals()
        {
            _lastObservedWorld = null;
            _phase = TransitionCurtainPhase.Idle;
            _phaseElapsed = 0f;
            _closedProgress = 0f;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _topBandRect = null;
                _bottomBandRect = null;
                _topBandImage = null;
                _bottomBandImage = null;
                _topTrimImage = null;
                _bottomTrimImage = null;
                _topFringeImage = null;
                _bottomFringeImage = null;
                _crestImage = null;
                _crestRect = null;
            }

            if (_ditherFringeTexture != null)
            {
                RpgPresentationMath.DestroySafe(_ditherFringeTexture);
                _ditherFringeTexture = null;
            }

            if (_crestTexture != null)
            {
                RpgPresentationMath.DestroySafe(_crestTexture);
                _crestTexture = null;
            }
        }

        public static void ResolvePalette(TransitionCurtainMood mood, out Color inkColor, out Color trimColor)
        {
            switch (mood)
            {
                case TransitionCurtainMood.TideMist:
                    inkColor = new Color(0.035f, 0.082f, 0.133f, 0.96f);
                    trimColor = new Color(0.557f, 0.792f, 0.902f, 0.95f);
                    break;

                case TransitionCurtainMood.EmberClash:
                    inkColor = new Color(0.078f, 0.043f, 0.047f, 0.96f);
                    trimColor = new Color(0.941f, 0.659f, 0.259f, 0.96f);
                    break;

                default:
                    inkColor = new Color(0.039f, 0.055f, 0.086f, 0.96f);
                    trimColor = new Color(0.831f, 0.686f, 0.353f, 0.95f);
                    break;
            }
        }

        private RectTransform CreateShutterBand(
            string name,
            Transform parent,
            bool isTop,
            out Image bandImage,
            out Image trimImage,
            out RawImage fringeImage)
        {
            var bandGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            bandGo.transform.SetParent(parent, false);
            var bandRect = bandGo.GetComponent<RectTransform>();
            bandRect.anchorMin = isTop ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
            bandRect.anchorMax = isTop ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
            bandRect.offsetMin = Vector2.zero;
            bandRect.offsetMax = Vector2.zero;

            bandImage = bandGo.GetComponent<Image>();
            bandImage.raycastTarget = false;

            var trimGo = new GameObject(name + "_BrassTrim", typeof(RectTransform), typeof(Image));
            trimGo.transform.SetParent(bandRect, false);
            var trimRect = trimGo.GetComponent<RectTransform>();
            trimRect.anchorMin = isTop ? new Vector2(0f, 0f) : new Vector2(0f, 1f);
            trimRect.anchorMax = isTop ? new Vector2(1f, 0f) : new Vector2(1f, 1f);
            trimRect.pivot = new Vector2(0.5f, isTop ? 0f : 1f);
            trimRect.sizeDelta = new Vector2(0f, TrimHeightPx);
            trimRect.anchoredPosition = Vector2.zero;

            trimImage = trimGo.GetComponent<Image>();
            trimImage.raycastTarget = false;

            var fringeGo = new GameObject(name + "_PixelFringe", typeof(RectTransform), typeof(RawImage));
            fringeGo.transform.SetParent(bandRect, false);
            var fringeRect = fringeGo.GetComponent<RectTransform>();
            fringeRect.anchorMin = isTop ? new Vector2(0f, 0f) : new Vector2(0f, 1f);
            fringeRect.anchorMax = isTop ? new Vector2(1f, 0f) : new Vector2(1f, 1f);
            fringeRect.pivot = new Vector2(0.5f, isTop ? 1f : 0f);
            fringeRect.sizeDelta = new Vector2(0f, FringeHeightPx);
            fringeRect.anchoredPosition = Vector2.zero;

            fringeImage = fringeGo.GetComponent<RawImage>();
            fringeImage.texture = _ditherFringeTexture;
            fringeImage.uvRect = isTop
                ? new Rect(0f, 0f, 60f, 1f)
                : new Rect(0f, 1f, 60f, -1f);
            fringeImage.raycastTarget = false;

            return bandRect;
        }

        private void ApplyPalette(TransitionCurtainMood mood)
        {
            ResolvePalette(mood, out Color ink, out Color trim);
            _topBandImage.color = ink;
            _bottomBandImage.color = ink;
            _topFringeImage.color = ink;
            _bottomFringeImage.color = ink;
            _topTrimImage.color = trim;
            _bottomTrimImage.color = trim;
            _crestImage.color = new Color(trim.r, trim.g, trim.b, 0f);
        }

        private void ApplyShutterGeometry(float closedFraction)
        {
            float clamped = Mathf.Clamp01(closedFraction);
            float halfSpan = 0.50f * clamped;

            _topBandRect.anchorMin = new Vector2(0f, 1f - halfSpan);
            _topBandRect.anchorMax = new Vector2(1f, 1f);
            _topBandRect.offsetMin = Vector2.zero;
            _topBandRect.offsetMax = Vector2.zero;

            _bottomBandRect.anchorMin = new Vector2(0f, 0f);
            _bottomBandRect.anchorMax = new Vector2(1f, halfSpan);
            _bottomBandRect.offsetMin = Vector2.zero;
            _bottomBandRect.offsetMax = Vector2.zero;

            float crestAlpha = Mathf.Clamp01((clamped - 0.55f) / 0.45f);
            Color crestColor = _topTrimImage.color;
            crestColor.a = crestAlpha;
            _crestImage.color = crestColor;
            float crestScale = 0.80f + 0.25f * crestAlpha;
            _crestRect.localScale = new Vector3(crestScale, crestScale, 1f);
        }

        private static Texture2D BuildPixelDitherFringeTexture()
        {
            const int width = 16;
            const int height = 4;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                name = "RpgTransitionCurtain_PixelDitherFringe"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool solid;
                    if (y == 3)
                    {
                        solid = true;
                    }
                    else if (y == 2)
                    {
                        solid = ((x + y) % 2 == 0) || (x % 4 == 0);
                    }
                    else if (y == 1)
                    {
                        solid = (x % 2 == 0);
                    }
                    else
                    {
                        solid = (x % 4 == 1);
                    }

                    pixels[y * width + x] = new Color(1f, 1f, 1f, solid ? 1f : 0f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildPixelDiamondCrestTexture()
        {
            const int size = 11;
            const int center = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgTransitionCurtain_BrassDiamondCrest"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color rim = new Color(1f, 1f, 1f, 0.90f);
            Color core = new Color(1f, 1f, 1f, 1f);

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 1)
                    {
                        pixels[y * size + x] = core;
                    }
                    else if (manhattan == 4 || manhattan == 5)
                    {
                        pixels[y * size + x] = rim;
                    }
                    else
                    {
                        pixels[y * size + x] = clear;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }

        private static float EaseInOutQuad(float t)
        {
            float c = Mathf.Clamp01(t);
            return c < 0.5f ? 2f * c * c : 1f - Mathf.Pow(-2f * c + 2f, 2f) * 0.5f;
        }
    }
}
