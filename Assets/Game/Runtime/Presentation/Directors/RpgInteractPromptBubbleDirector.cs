using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum InteractPromptKind
    {
        Talk,
        Inspect,
        Enter,
        Activate,
        RingBell
    }

    /// <summary>
    /// Displays a classic pixel-art RPG overhead ink-and-brass interaction prompt pill
    /// with a 9x5 point-filtered downward tail above an active world interactable or UI target.
    /// Completely non-blocking (no GraphicRaycaster, raycastTarget = false), respects the active
    /// UI language and project font, clamps inside portrait/landscape bounds, and hides in combat.
    /// </summary>
    public sealed class RpgInteractPromptBubbleDirector : MonoBehaviour
    {
        private const int PromptSortingOrder = 170;
        private const float BubbleWidthPx = 116f;
        private const float BubbleHeightPx = 28f;
        private const float TailWidthPx = 18f;
        private const float TailHeightPx = 10f;
        private const float TargetOverheadWorldY = 0.95f;
        private const float TargetOverheadScreenY = 12f;

        private static RpgInteractPromptBubbleDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _bubbleRect;
        private RawImage _backdropImage;
        private RawImage _trimTopImage;
        private RawImage _trimBottomImage;
        private RawImage _tailImage;
        private Text _labelText;
        private Texture2D _tailTexture;
        private Texture2D _trimTexture;

        private Transform _worldTarget;
        private Camera _sceneWorldCamera;
        private RectTransform _uiTarget;
        private readonly Vector3[] _cornerBuffer = new Vector3[4];
        private InteractPromptKind _currentKind = InteractPromptKind.Inspect;
        private string _currentLabel = string.Empty;
        private bool _usingCustomLabel;
        private bool _localeSubscribed;
        private string _appliedLanguage = string.Empty;
        private Color _currentAccent = new Color(0.95f, 0.82f, 0.44f, 1f);
        private float _elapsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static RpgInteractPromptBubbleDirector Instance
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
        public Canvas PromptCanvas => _canvas;
        public Texture2D TailTexture => _tailTexture;
        public Texture2D TrimTexture => _trimTexture;
        public InteractPromptKind CurrentKind => _currentKind;
        public string CurrentLabel => _currentLabel;
        public bool IsPromptVisible => _bubbleRect != null && _bubbleRect.gameObject.activeSelf;
        public Vector2 PromptPosition => _bubbleRect != null ? _bubbleRect.anchoredPosition : Vector2.zero;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgInteractPromptBubbleDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgInteractPromptBubbleDirector>();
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
            StepPrompt(dt);
        }

        public void EnsureVisualsBuilt()
        {
            SubscribeLocalization();
            if (_canvasRoot != null)
            {
                return;
            }

            _tailTexture = BuildPixelTailTexture();
            _trimTexture = BuildPixelTrimTexture();

            _canvasRoot = new GameObject("InteractPromptBubbleCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = PromptSortingOrder;
            _canvas.overrideSorting = true;

            var bubbleGo = new GameObject("InteractPromptBubble", typeof(RectTransform), typeof(RawImage));
            bubbleGo.transform.SetParent(_canvasRoot.transform, false);
            _bubbleRect = bubbleGo.GetComponent<RectTransform>();
            _bubbleRect.anchorMin = Vector2.zero;
            _bubbleRect.anchorMax = Vector2.zero;
            _bubbleRect.pivot = new Vector2(0.5f, 0f);
            _bubbleRect.sizeDelta = new Vector2(BubbleWidthPx, BubbleHeightPx);

            _backdropImage = bubbleGo.GetComponent<RawImage>();
            _backdropImage.color = new Color(0.09f, 0.08f, 0.10f, 0.88f);
            _backdropImage.raycastTarget = false;

            _trimTopImage = CreateTrimStrip("InteractPromptTrimTop", _bubbleRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            _trimBottomImage = CreateTrimStrip("InteractPromptTrimBottom", _bubbleRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));

            var tailGo = new GameObject("InteractPromptTail", typeof(RectTransform), typeof(RawImage));
            tailGo.transform.SetParent(_bubbleRect, false);
            var tailRect = tailGo.GetComponent<RectTransform>();
            tailRect.anchorMin = new Vector2(0.5f, 0f);
            tailRect.anchorMax = new Vector2(0.5f, 0f);
            tailRect.pivot = new Vector2(0.5f, 1f);
            tailRect.sizeDelta = new Vector2(TailWidthPx, TailHeightPx);
            tailRect.anchoredPosition = new Vector2(0f, 1f);

            _tailImage = tailGo.GetComponent<RawImage>();
            _tailImage.texture = _tailTexture;
            _tailImage.color = Color.white;
            _tailImage.raycastTarget = false;

            var labelGo = new GameObject("InteractPromptLabel", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(_bubbleRect, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 2f);
            labelRect.offsetMax = new Vector2(-8f, -2f);

            _labelText = labelGo.GetComponent<Text>();
            _labelText.font = RpgUiLocalization.ResolveUiTextFont();
            _labelText.fontSize = 13;
            _labelText.fontStyle = FontStyle.Bold;
            _labelText.alignment = TextAnchor.MiddleCenter;
            _labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _labelText.verticalOverflow = VerticalWrapMode.Overflow;
            _labelText.raycastTarget = false;

            _bubbleRect.gameObject.SetActive(false);
        }

        public void ShowForWorldTarget(Transform target, InteractPromptKind kind, string customLabel = null)
        {
            SetWorldTarget(target, kind, customLabel, null);
        }

        // The scene has already gated the prompt with its authoritative
        // interaction and combat state. Use its camera and avoid global scans.
        public void ShowForSceneWorldTarget(Transform target, Camera sceneCamera, InteractPromptKind kind)
        {
            if (sceneCamera == null) return;
            SetWorldTarget(target, kind, null, sceneCamera);
        }

        private void SetWorldTarget(Transform target, InteractPromptKind kind, string customLabel, Camera sceneCamera)
        {
            _worldTarget = target;
            _sceneWorldCamera = sceneCamera;
            _uiTarget = null;
            if (target == null)
            {
                HidePrompt();
                return;
            }

            ApplyPromptCopy(kind, customLabel);
            StepPrompt(0f);
        }

        public void ShowForUiTarget(RectTransform target, InteractPromptKind kind, string customLabel = null)
        {
            _uiTarget = target;
            _worldTarget = null;
            _sceneWorldCamera = null;
            if (target == null)
            {
                HidePrompt();
                return;
            }

            ApplyPromptCopy(kind, customLabel);
            StepPrompt(0f);
        }

        public void HideWorldTarget(Transform target)
        {
            if (ReferenceEquals(_worldTarget, target))
                HidePrompt();
        }

        public void HidePrompt()
        {
            _worldTarget = null;
            _sceneWorldCamera = null;
            _uiTarget = null;
            _currentLabel = string.Empty;
            _usingCustomLabel = false;
            _appliedLanguage = string.Empty;
            if (_bubbleRect != null && _bubbleRect.gameObject.activeSelf)
            {
                _bubbleRect.gameObject.SetActive(false);
            }
        }

        public void StepPrompt(float deltaTime)
        {
            if ((_worldTarget == null && _uiTarget == null) ||
                (_sceneWorldCamera == null && IsBattleActive()))
            {
                if (_bubbleRect != null && _bubbleRect.gameObject.activeSelf)
                {
                    _bubbleRect.gameObject.SetActive(false);
                }

                return;
            }

            if (!TryComputeTargetTopScreenPosition(out Vector2 screenTop))
            {
                if (_bubbleRect != null && _bubbleRect.gameObject.activeSelf)
                {
                    _bubbleRect.gameObject.SetActive(false);
                }

                return;
            }

            EnsureVisualsBuilt();
            if (!_usingCustomLabel &&
                !string.Equals(_appliedLanguage, RpgUiLocalization.Language, StringComparison.Ordinal))
            {
                ApplyPromptCopy(_currentKind, null);
            }

            float dt = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(deltaTime, 0f));
            _elapsed += dt;

            float bobY = Mathf.Round((0.5f + 0.5f * Mathf.Sin(_elapsed * 4.8f)) * 4.0f);
            Vector2 screenSize = new Vector2(Screen.width, Screen.height);
            _bubbleRect.anchoredPosition = LayoutPromptPosition(screenTop, bobY, _bubbleRect.sizeDelta, screenSize);

            float shimmer = 0.86f + 0.14f * Mathf.Sin(_elapsed * 3.8f);
            _trimTopImage.color = new Color(_currentAccent.r, _currentAccent.g, _currentAccent.b, shimmer);
            _tailImage.color = new Color(_currentAccent.r, _currentAccent.g, _currentAccent.b, 0.92f);

            if (!_bubbleRect.gameObject.activeSelf)
            {
                _bubbleRect.gameObject.SetActive(true);
            }
        }

        public static void ResolvePromptStyle(InteractPromptKind kind, out string label, out Color accentColor)
        {
            switch (kind)
            {
                case InteractPromptKind.Talk:
                    label = RpgUiLocalization.Get("fx.interact_prompt.talk");
                    accentColor = new Color(0.98f, 0.84f, 0.44f, 1f);
                    break;

                case InteractPromptKind.Enter:
                    label = RpgUiLocalization.Get("fx.interact_prompt.enter");
                    accentColor = new Color(0.56f, 0.88f, 0.96f, 1f);
                    break;

                case InteractPromptKind.RingBell:
                    label = RpgUiLocalization.Get("fx.interact_prompt.ring_bell");
                    accentColor = new Color(0.98f, 0.84f, 0.44f, 1f);
                    break;

                case InteractPromptKind.Activate:
                    label = RpgUiLocalization.Get("fx.interact_prompt.activate");
                    accentColor = new Color(0.54f, 0.92f, 0.66f, 1f);
                    break;

                default:
                    label = RpgUiLocalization.Get("fx.interact_prompt.inspect");
                    accentColor = new Color(0.92f, 0.84f, 0.62f, 1f);
                    break;
            }
        }

        public static Vector2 LayoutPromptPosition(
            Vector2 targetScreenTop,
            float bobY,
            Vector2 bubbleSize,
            Vector2 screenSize)
        {
            float screenW = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(screenSize.x, 0f));
            float screenH = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(screenSize.y, 0f));
            float width = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(bubbleSize.x, BubbleWidthPx), 0f, screenW);
            float height = Mathf.Clamp(RpgPresentationMath.SanitizeFinite(bubbleSize.y, BubbleHeightPx), 0f, screenH);
            float halfW = width * 0.5f;

            float rawX = RpgPresentationMath.SanitizeFinite(targetScreenTop.x, halfW);
            float rawY = RpgPresentationMath.SanitizeFinite(targetScreenTop.y, TailHeightPx) + TargetOverheadScreenY + RpgPresentationMath.SanitizeFinite(bobY, 0f);

            float minY = Mathf.Min(TailHeightPx, Mathf.Max(0f, screenH - height));
            float maxY = Mathf.Max(minY, screenH - height);

            float clampedX = Mathf.Clamp(Mathf.Round(rawX), halfW, Mathf.Max(halfW, screenW - halfW));
            float clampedY = Mathf.Clamp(Mathf.Round(rawY), minY, maxY);
            return new Vector2(clampedX, clampedY);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _sceneWorldCamera = null;
            _worldTarget = null;
            _uiTarget = null;
            _currentLabel = string.Empty;
            _usingCustomLabel = false;
            _appliedLanguage = string.Empty;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _bubbleRect = null;
                _backdropImage = null;
                _trimTopImage = null;
                _trimBottomImage = null;
                _tailImage = null;
                _labelText = null;
            }

            if (_tailTexture != null)
            {
                RpgPresentationMath.DestroySafe(_tailTexture);
                _tailTexture = null;
            }

            if (_trimTexture != null)
            {
                RpgPresentationMath.DestroySafe(_trimTexture);
                _trimTexture = null;
            }
        }

        private void SubscribeLocalization()
        {
            if (_localeSubscribed)
            {
                return;
            }

            RpgUiLocalization.Changed += HandleLocaleChanged;
            _localeSubscribed = true;
        }

        private void UnsubscribeLocalization()
        {
            if (!_localeSubscribed)
            {
                return;
            }

            RpgUiLocalization.Changed -= HandleLocaleChanged;
            _localeSubscribed = false;
        }

        private void HandleLocaleChanged()
        {
            if (_canvasRoot == null || _labelText == null)
            {
                return;
            }

            _appliedLanguage = RpgUiLocalization.Language;
            _labelText.font = RpgUiLocalization.ResolveUiTextFont();
            if ((_worldTarget == null && _uiTarget == null) || _usingCustomLabel)
            {
                return;
            }

            ResolvePromptStyle(_currentKind, out string defaultLabel, out _);
            _currentLabel = defaultLabel;
            _labelText.text = _currentLabel;
        }

        private void ApplyPromptCopy(InteractPromptKind kind, string customLabel)
        {
            EnsureVisualsBuilt();
            _currentKind = kind;
            ResolvePromptStyle(kind, out string defaultLabel, out Color accentColor);
            _usingCustomLabel = !string.IsNullOrWhiteSpace(customLabel);
            _currentLabel = _usingCustomLabel ? customLabel.Trim() : defaultLabel;
            _appliedLanguage = RpgUiLocalization.Language;
            _currentAccent = accentColor;

            _labelText.font = RpgUiLocalization.ResolveUiTextFont();
            _labelText.text = _currentLabel;
            _labelText.color = Color.Lerp(Color.white, accentColor, 0.30f);
            _trimTopImage.color = accentColor;
            _trimBottomImage.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.65f);
            _tailImage.color = accentColor;
        }

        private bool TryComputeTargetTopScreenPosition(out Vector2 screenPos)
        {
            screenPos = Vector2.zero;

            if (_uiTarget != null)
            {
                if (!_uiTarget.gameObject.activeInHierarchy)
                {
                    return false;
                }

                _uiTarget.GetWorldCorners(_cornerBuffer);
                Vector3 topMidWorld = (_cornerBuffer[1] + _cornerBuffer[2]) * 0.5f;
                Canvas parentCanvas = _uiTarget.GetComponentInParent<Canvas>();
                Camera uiCam = parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                    ? (parentCanvas.worldCamera != null ? parentCanvas.worldCamera : Camera.main)
                    : null;
                screenPos = RectTransformUtility.WorldToScreenPoint(uiCam, topMidWorld);
                return IsFinite(screenPos);
            }

            if (_worldTarget == null || !_worldTarget.gameObject.activeInHierarchy)
            {
                return false;
            }

            Camera cam = _sceneWorldCamera;
            if (cam == null)
            {
                RpgStageWorld visibleWorld = RpgStageWorld.FindVisibleWorld();
                cam = visibleWorld != null && visibleWorld.WorldCamera != null
                    ? visibleWorld.WorldCamera
                    : Camera.main;
            }
            if (cam == null)
            {
                return false;
            }

            Vector3 projected = cam.WorldToScreenPoint(_worldTarget.position + new Vector3(0f, TargetOverheadWorldY, 0f));
            if (projected.z < 0f || !IsFinite(projected))
            {
                return false;
            }

            screenPos = new Vector2(projected.x, projected.y);
            return _sceneWorldCamera == null || cam.pixelRect.Contains(screenPos);
        }

        private RawImage CreateTrimStrip(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = new Vector2(0f, 2f);
            rect.anchoredPosition = Vector2.zero;

            var img = go.GetComponent<RawImage>();
            img.texture = _trimTexture;
            img.raycastTarget = false;
            return img;
        }

        private static bool IsBattleActive()
        {
            return RpgBattleActivity.AnyBattleInProgress();
        }

        private static Texture2D BuildPixelTailTexture()
        {
            const int width = 9;
            const int height = 5;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgInteractPrompt_PixelTail"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color border = new Color(1f, 1f, 1f, 0.96f);
            Color fill = new Color(0.12f, 0.10f, 0.13f, 0.92f);

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                int halfSpan = y;
                int minX = 4 - halfSpan;
                int maxX = 4 + halfSpan;
                for (int x = 0; x < width; x++)
                {
                    if (x < minX || x > maxX)
                    {
                        pixels[y * width + x] = clear;
                    }
                    else if (x == minX || x == maxX || y == 0)
                    {
                        pixels[y * width + x] = border;
                    }
                    else
                    {
                        pixels[y * width + x] = fill;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildPixelTrimTexture()
        {
            const int width = 16;
            const int height = 2;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgInteractPrompt_PixelTrim"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float edge = (x == 0 || x == width - 1) ? 0.30f : 1.0f;
                    float row = y == 1 ? 1.0f : 0.70f;
                    pixels[y * width + x] = new Color(1f, 1f, 1f, edge * row);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static bool IsFinite(Vector2 value)
        {
            return !(float.IsNaN(value.x) || float.IsInfinity(value.x) ||
                     float.IsNaN(value.y) || float.IsInfinity(value.y));
        }

        private static bool IsFinite(Vector3 value)
        {
            return !(float.IsNaN(value.x) || float.IsInfinity(value.x) ||
                     float.IsNaN(value.y) || float.IsInfinity(value.y) ||
                     float.IsNaN(value.z) || float.IsInfinity(value.z));
        }
    }
}
