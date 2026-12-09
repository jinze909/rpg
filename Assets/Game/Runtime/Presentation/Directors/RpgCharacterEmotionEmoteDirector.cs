using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum CharacterEmoteKind
    {
        Alert,
        Question,
        Sweatdrop,
        Resolve,
        Heartbeat
    }

    /// <summary>
    /// Non-blocking pixel-art character emotion bubble director (!, ?, sweatdrop, resolve spark,
    /// heartbeat crest) with spring-pop entrance, subtle vertical pixel bob, and portrait-safe
    /// viewport clamping. Stays completely inactive when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgCharacterEmotionEmoteDirector : MonoBehaviour
    {
        private const int EmoteSortingOrder = 158;
        private const float BubbleSizePx = 22f;
        private const float EdgeMarginPx = 18f;
        private const float DefaultDuration = 1.45f;
        private const float PopDuration = 0.22f;
        private const float FadeOutDuration = 0.28f;
        private const float BobAmplitudePx = 2.0f;
        private const float BobFrequencyHz = 2.6f;

        private static readonly Color InkOutlineColor = new Color(0.10f, 0.11f, 0.15f, 0.98f);
        private static readonly Color ParchmentFillColor = new Color(0.96f, 0.94f, 0.87f, 0.98f);
        private static readonly Color AlertGlyphColor = new Color(0.92f, 0.56f, 0.14f, 1f);
        private static readonly Color QuestionGlyphColor = new Color(0.18f, 0.58f, 0.62f, 1f);
        private static readonly Color SweatdropGlyphColor = new Color(0.32f, 0.64f, 0.88f, 1f);
        private static readonly Color ResolveGlyphColor = new Color(0.84f, 0.66f, 0.20f, 1f);
        private static readonly Color HeartbeatGlyphColor = new Color(0.84f, 0.24f, 0.28f, 1f);

        private static RpgCharacterEmotionEmoteDirector _instance;

        private readonly Dictionary<CharacterEmoteKind, Texture2D> _emoteTextures =
            new Dictionary<CharacterEmoteKind, Texture2D>();

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _bubbleRect;
        private RawImage _bubbleImage;

        private CharacterEmoteKind _currentKind = CharacterEmoteKind.Alert;
        private Vector2 _normalizedAnchor = new Vector2(0.5f, 0.6f);
        private Transform _followTarget;
        private bool _hasWorldTarget;
        private Camera _worldCamera;
        private Vector3 _worldOffset = new Vector3(0f, 1.35f, 0f);
        private float _elapsed;
        private float _duration;
        private float _currentScale;
        private bool _isShowing;

        /// <summary>The live host, if one exists; never creates one (for clear paths).</summary>
        public static RpgCharacterEmotionEmoteDirector Existing => _instance;

        public static RpgCharacterEmotionEmoteDirector Instance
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
        public Canvas EmoteCanvas => _canvas;
        public RectTransform BubbleRect => _bubbleRect;
        public Texture2D CurrentEmoteTexture => _bubbleImage != null ? _bubbleImage.texture as Texture2D : null;
        public CharacterEmoteKind CurrentKind => _currentKind;
        public bool IsEmoteVisible => _isShowing && _canvasRoot != null && _canvasRoot.activeSelf;
        public float CurrentAlpha => _canvasGroup != null ? _canvasGroup.alpha : 0f;
        public float CurrentScale => _currentScale;
        public int CachedTextureCount => _emoteTextures.Count;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgCharacterEmotionEmoteDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgCharacterEmotionEmoteDirector>();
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
            if (!Application.isPlaying || !_isShowing)
            {
                return;
            }

            StepEmote(Time.unscaledDeltaTime, Screen.width, Screen.height);
        }

        public void ShowEmoteAtViewport(
            CharacterEmoteKind kind,
            Vector2 normalizedViewportPos,
            float durationSeconds = DefaultDuration)
        {
            EnsureVisualsBuilt();

            _currentKind = kind;
            _hasWorldTarget = false;
            _followTarget = null;
            _worldCamera = null;
            _normalizedAnchor = new Vector2(
                Mathf.Clamp01(SanitizeFinite(normalizedViewportPos.x, 0.5f)),
                Mathf.Clamp01(SanitizeFinite(normalizedViewportPos.y, 0.6f)));
            StartEmote(kind, durationSeconds);
        }

        public void ShowEmoteAboveTarget(
            CharacterEmoteKind kind,
            Transform target,
            Camera worldCamera,
            Vector3 worldOffset,
            float durationSeconds = DefaultDuration)
        {
            EnsureVisualsBuilt();

            _currentKind = kind;
            _followTarget = target;
            _worldCamera = worldCamera;
            _hasWorldTarget = target != null && worldCamera != null;
            _worldOffset = new Vector3(
                SanitizeFinite(worldOffset.x, 0f),
                SanitizeFinite(worldOffset.y, 1.35f),
                SanitizeFinite(worldOffset.z, 0f));
            _normalizedAnchor = new Vector2(0.5f, 0.6f);
            StartEmote(kind, durationSeconds);
        }

        internal void DismissAboveTarget(Transform target)
        {
            if (target != null && _followTarget == target)
                DismissEmote();
        }

        public void DismissEmote()
        {
            _isShowing = false;
            _hasWorldTarget = false;
            _followTarget = null;
            _worldCamera = null;
            _elapsed = 0f;
            _currentScale = 0f;

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
            }

            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepEmote(float deltaTime, float viewportWidth, float viewportHeight)
        {
            if (!_isShowing)
            {
                return;
            }

            if (_hasWorldTarget && (_followTarget == null || !_followTarget.gameObject.activeInHierarchy ||
                _worldCamera == null || !_worldCamera.isActiveAndEnabled))
            {
                DismissEmote();
                return;
            }

            float dt = Mathf.Clamp(SanitizeFinite(deltaTime, 0f), 0f, 0.25f);
            _elapsed += dt;

            if (_elapsed >= _duration)
            {
                DismissEmote();
                return;
            }

            ApplyMotion(_elapsed, viewportWidth, viewportHeight);
        }

        public static Vector2 ClampBubbleScreenPosition(
            Vector2 normalizedPos,
            float viewportWidth,
            float viewportHeight)
        {
            float safeW = Mathf.Max(64f, SanitizeFinite(viewportWidth, 320f));
            float safeH = Mathf.Max(64f, SanitizeFinite(viewportHeight, 180f));
            float nx = Mathf.Clamp01(SanitizeFinite(normalizedPos.x, 0.5f));
            float ny = Mathf.Clamp01(SanitizeFinite(normalizedPos.y, 0.6f));

            float marginX = Mathf.Min(EdgeMarginPx, safeW * 0.25f);
            float marginY = Mathf.Min(EdgeMarginPx, safeH * 0.25f);
            float px = Mathf.Clamp(nx * safeW, marginX, safeW - marginX);
            float py = Mathf.Clamp(ny * safeH, marginY, safeH - marginY);
            return new Vector2(px, py);
        }

        public void CleanupVisuals()
        {
            _isShowing = false;
            _followTarget = null;
            _worldCamera = null;
            _currentScale = 0f;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasGroup = null;
                _bubbleRect = null;
                _bubbleImage = null;
            }

            foreach (KeyValuePair<CharacterEmoteKind, Texture2D> pair in _emoteTextures)
            {
                DestroySafe(pair.Value);
            }

            _emoteTextures.Clear();
        }

        private void StartEmote(CharacterEmoteKind kind, float durationSeconds)
        {
            _duration = Mathf.Clamp(SanitizeFinite(durationSeconds, DefaultDuration), 0.5f, 5.0f);
            _elapsed = 0f;
            _currentScale = 0.01f;
            _isShowing = true;

            _bubbleImage.texture = GetOrCreateEmoteTexture(kind);
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            ApplyMotion(0f, Screen.width, Screen.height);
        }

        private void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _canvasRoot = new GameObject("CharacterEmotionEmoteCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = EmoteSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasGroup = _canvasRoot.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            var bubbleGo = new GameObject("EmoteBubble", typeof(RectTransform), typeof(RawImage));
            bubbleGo.transform.SetParent(_canvasRoot.transform, false);
            _bubbleRect = bubbleGo.GetComponent<RectTransform>();
            _bubbleRect.anchorMin = Vector2.zero;
            _bubbleRect.anchorMax = Vector2.zero;
            _bubbleRect.pivot = new Vector2(0.5f, 0.15f);
            _bubbleRect.sizeDelta = new Vector2(BubbleSizePx, BubbleSizePx);

            _bubbleImage = bubbleGo.GetComponent<RawImage>();
            _bubbleImage.color = Color.white;
            _bubbleImage.raycastTarget = false;

            _canvasRoot.SetActive(false);
        }

        private void ApplyMotion(float elapsed, float viewportWidth, float viewportHeight)
        {
            Vector2 normalized = _normalizedAnchor;
            if (_followTarget != null && _worldCamera != null)
            {
                Vector3 vp = _worldCamera.WorldToViewportPoint(_followTarget.position + _worldOffset);
                if (vp.z >= 0f)
                {
                    normalized = new Vector2(vp.x, vp.y);
                }
            }

            float popT = PopDuration > 0f ? Mathf.Clamp01(elapsed / PopDuration) : 1f;
            float scale;
            if (popT < 0.65f)
            {
                float u = popT / 0.65f;
                scale = Mathf.Lerp(0.25f, 1.18f, 1f - ((1f - u) * (1f - u)));
            }
            else
            {
                float u = (popT - 0.65f) / 0.35f;
                scale = Mathf.Lerp(1.18f, 1.0f, u);
            }

            _currentScale = scale;
            _bubbleRect.localScale = new Vector3(scale, scale, 1f);

            float remaining = Mathf.Max(0f, _duration - elapsed);
            float enterAlpha = Mathf.Clamp01(popT * 2.2f);
            float exitAlpha = remaining < FadeOutDuration ? Mathf.Clamp01(remaining / FadeOutDuration) : 1f;
            _canvasGroup.alpha = Mathf.Min(enterAlpha, exitAlpha);

            float bobOffset = Mathf.Sin(elapsed * BobFrequencyHz * Mathf.PI * 2f) * BobAmplitudePx;
            Vector2 screenPos = ClampBubbleScreenPosition(normalized, viewportWidth, viewportHeight);
            _bubbleRect.anchoredPosition = new Vector2(screenPos.x, screenPos.y + bobOffset);
        }

        private Texture2D GetOrCreateEmoteTexture(CharacterEmoteKind kind)
        {
            if (_emoteTextures.TryGetValue(kind, out Texture2D cached) && cached != null)
            {
                return cached;
            }

            Texture2D created = BuildEmoteTexture(kind);
            _emoteTextures[kind] = created;
            return created;
        }

        private static Texture2D BuildEmoteTexture(CharacterEmoteKind kind)
        {
            string[] rows;
            Color glyphColor;

            switch (kind)
            {
                case CharacterEmoteKind.Question:
                    glyphColor = QuestionGlyphColor;
                    rows = new[]
                    {
                        "..#######..",
                        ".#ooooooo#.",
                        "#ooGGGGGoo#",
                        "#oGoooooGo#",
                        "#ooooGGooo#",
                        "#ooooGoooo#",
                        "#ooooooooo#",
                        "#ooooGoooo#",
                        ".#ooooooo#.",
                        "..##o####..",
                        "....#......"
                    };
                    break;

                case CharacterEmoteKind.Sweatdrop:
                    glyphColor = SweatdropGlyphColor;
                    rows = new[]
                    {
                        "..#######..",
                        ".#ooooooo#.",
                        "#ooooGoooo#",
                        "#oooGGGooo#",
                        "#ooGGGGGoo#",
                        "#ooGGGGGoo#",
                        "#ooGGGGGoo#",
                        "#oooGGGooo#",
                        ".#ooooooo#.",
                        "..##o####..",
                        "....#......"
                    };
                    break;

                case CharacterEmoteKind.Resolve:
                    glyphColor = ResolveGlyphColor;
                    rows = new[]
                    {
                        "..#######..",
                        ".#ooooooo#.",
                        "#ooooGoooo#",
                        "#ooooGoooo#",
                        "#ooGGGGGoo#",
                        "#oGGGGGGGo#",
                        "#ooGGGGGoo#",
                        "#ooooGoooo#",
                        ".#ooooooo#.",
                        "..##o####..",
                        "....#......"
                    };
                    break;

                case CharacterEmoteKind.Heartbeat:
                    glyphColor = HeartbeatGlyphColor;
                    rows = new[]
                    {
                        "..#######..",
                        ".#ooooooo#.",
                        "#ooGGooGoo#",
                        "#oGGGGGGGo#",
                        "#oGGGGGGGo#",
                        "#ooGGGGGoo#",
                        "#oooGGGooo#",
                        "#ooooGoooo#",
                        ".#ooooooo#.",
                        "..##o####..",
                        "....#......"
                    };
                    break;

                default:
                    glyphColor = AlertGlyphColor;
                    rows = new[]
                    {
                        "..#######..",
                        ".#ooooooo#.",
                        "#ooooGoooo#",
                        "#ooooGoooo#",
                        "#ooooGoooo#",
                        "#ooooGoooo#",
                        "#ooooooooo#",
                        "#ooooGoooo#",
                        ".#ooooooo#.",
                        "..##o####..",
                        "....#......"
                    };
                    break;
            }

            const int size = 11;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgCharacterEmote_" + kind,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    pixels[(y * size) + x] = c == 'G'
                        ? glyphColor
                        : (c == 'o' ? ParchmentFillColor : (c == '#' ? InkOutlineColor : clear));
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
