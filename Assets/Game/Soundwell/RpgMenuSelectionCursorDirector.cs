using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Displays a classic RPG 9x9 point-filtered brass pixel pointer beside the currently focused
    /// UI Selectable button with smooth glide interpolation and gentle horizontal bounce.
    /// Completely non-blocking (no GraphicRaycaster, raycastTarget = false) and hides when idle.
    /// </summary>
    public sealed class RpgMenuSelectionCursorDirector : MonoBehaviour
    {
        private const int CursorSortingOrder = 190;
        private const float CursorPaddingPx = 14f;
        private const float CompactCursorWidth = 8f;

        private static RpgMenuSelectionCursorDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _cursorRect;
        private RawImage _cursorImage;
        private Texture2D _cursorTexture;

        private RectTransform _explicitTarget;
        private readonly Vector3[] _cornerBuffer = new Vector3[4];
        private Vector2 _smoothedAnchorPos;
        private bool _hasAnchorPos;
        private float _elapsed;

        public static RpgMenuSelectionCursorDirector Instance => _instance;
        public Canvas CursorCanvas => _canvas;
        public Texture2D CursorTexture => _cursorTexture;
        public bool IsCursorVisible => _cursorImage != null && _cursorImage.gameObject.activeSelf;
        public Vector2 CursorPosition => _cursorRect != null ? _cursorRect.anchoredPosition : Vector2.zero;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgMenuSelectionCursorDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgMenuSelectionCursorDirector>();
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

        private void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            StepCursor(dt);
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _cursorTexture = BuildPixelPointerTexture();

            _canvasRoot = new GameObject("MenuSelectionCursorCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = CursorSortingOrder;
            _canvas.overrideSorting = true;

            var cursorGo = new GameObject("PixelSelectionPointer", typeof(RectTransform), typeof(RawImage));
            cursorGo.transform.SetParent(_canvasRoot.transform, false);

            _cursorRect = cursorGo.GetComponent<RectTransform>();
            _cursorRect.anchorMin = Vector2.zero;
            _cursorRect.anchorMax = Vector2.zero;
            _cursorRect.pivot = new Vector2(1f, 0.5f);
            _cursorRect.sizeDelta = new Vector2(18f, 18f);

            _cursorImage = cursorGo.GetComponent<RawImage>();
            _cursorImage.texture = _cursorTexture;
            _cursorImage.color = new Color(1.00f, 0.88f, 0.48f, 1f);
            _cursorImage.raycastTarget = false;
            _cursorImage.gameObject.SetActive(false);
        }

        public void TrackTarget(RectTransform target)
        {
            _explicitTarget = target;
            if (target != null)
            {
                EnsureVisualsBuilt();
                StepCursor(0f);
            }
            else if (_cursorImage != null)
            {
                _cursorImage.gameObject.SetActive(false);
                _hasAnchorPos = false;
            }
        }

        public void StepCursor(float deltaTime)
        {
            RectTransform target = ResolveActiveTarget();
            if (target == null)
            {
                if (_cursorImage != null && _cursorImage.gameObject.activeSelf)
                {
                    _cursorImage.gameObject.SetActive(false);
                }

                _hasAnchorPos = false;
                return;
            }

            EnsureVisualsBuilt();
            float dt = Mathf.Max(0f, SanitizeFinite(deltaTime, 0f));
            _elapsed += dt;

            if (!TryComputeTargetLeftCenter(target, out Vector2 desiredPos))
            {
                _cursorImage.gameObject.SetActive(false);
                return;
            }

            if (!_hasAnchorPos || dt <= 0f)
            {
                _smoothedAnchorPos = desiredPos;
                _hasAnchorPos = true;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-18f * dt);
                _smoothedAnchorPos = Vector2.Lerp(_smoothedAnchorPos, desiredPos, blend);
            }

            bool compact = Screen.width <= 360;
            float size = compact ? CompactCursorWidth : 18f;
            _cursorRect.sizeDelta = new Vector2(size, size);
            // A fractional Canvas scale can leave the smoothed center just
            // short of a pixel even after the focus move is visually over.
            // Settle the compact anchor before quantizing the known target edge.
            if (compact && (_smoothedAnchorPos - desiredPos).sqrMagnitude <= 4f)
                _smoothedAnchorPos = desiredPos;

            float bounceX = Mathf.Round(Mathf.Sin(_elapsed * 6.0f) * (compact ? 1f : 3f));
            _cursorRect.anchoredPosition = new Vector2(
                compact ? LayoutCompactPointerPivotX(_smoothedAnchorPos.x, bounceX, Screen.width)
                    : LayoutPointerPivotX(_smoothedAnchorPos.x, bounceX, size, Screen.width),
                Mathf.Round(_smoothedAnchorPos.y));

            float shimmer = 0.88f + 0.12f * Mathf.Sin(_elapsed * 4.5f);
            _cursorImage.color = new Color(1.00f, 0.88f * shimmer + 0.12f, 0.48f, 1f);

            if (!_cursorImage.gameObject.activeSelf)
            {
                _cursorImage.gameObject.SetActive(true);
            }
        }

        public static float LayoutPointerPivotX(float targetLeft, float bounce, float pointerWidth, float screenWidth)
        {
            float screen = Mathf.Max(0f, SanitizeFinite(screenWidth, 0f));
            float width = Mathf.Clamp(SanitizeFinite(pointerWidth, 0f), 0f, screen);
            float desired = SanitizeFinite(targetLeft, width) - CursorPaddingPx + SanitizeFinite(bounce, 0f);
            return Mathf.Clamp(Mathf.Round(desired), width, screen);
        }

        public static float LayoutCompactPointerPivotX(float targetLeft, float bounce, float screenWidth)
        {
            float screen = Mathf.Max(0f, SanitizeFinite(screenWidth, 0f));
            float width = Mathf.Min(screen, CompactCursorWidth);
            // Pivot is on the right edge. Center the visible compact
            // pointer seven pixels inside the button, leaving room for its
            // one-pixel bob and fractional Canvas edges.
            float desired = SanitizeFinite(targetLeft, 0f) + width * 0.5f + 7f +
                Mathf.Clamp(SanitizeFinite(bounce, 0f), -1f, 1f);
            return Mathf.Clamp(Mathf.Round(desired), width, screen);
        }

        public void CleanupVisuals()
        {
            _explicitTarget = null;
            _hasAnchorPos = false;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _cursorRect = null;
                _cursorImage = null;
            }

            if (_cursorTexture != null)
            {
                DestroySafe(_cursorTexture);
                _cursorTexture = null;
            }
        }

        private RectTransform ResolveActiveTarget()
        {
            if (_explicitTarget != null && _explicitTarget.gameObject.activeInHierarchy)
            {
                return _explicitTarget;
            }

            EventSystem es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null)
            {
                return null;
            }

            GameObject selected = es.currentSelectedGameObject;
            if (!selected.activeInHierarchy)
            {
                return null;
            }

            var selectable = selected.GetComponent<Selectable>();
            if (selectable == null || !selectable.IsInteractable())
            {
                return null;
            }

            return selected.GetComponent<RectTransform>();
        }

        private bool TryComputeTargetLeftCenter(RectTransform target, out Vector2 screenPos)
        {
            target.GetWorldCorners(_cornerBuffer);
            Vector3 leftMidWorld = (_cornerBuffer[0] + _cornerBuffer[1]) * 0.5f;

            Canvas parentCanvas = target.GetComponentInParent<Canvas>();
            Camera cam = null;
            if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                cam = parentCanvas.worldCamera != null ? parentCanvas.worldCamera : Camera.main;
            }

            screenPos = RectTransformUtility.WorldToScreenPoint(cam, leftMidWorld);
            return !(float.IsNaN(screenPos.x) || float.IsNaN(screenPos.y) ||
                     float.IsInfinity(screenPos.x) || float.IsInfinity(screenPos.y));
        }

        private static Texture2D BuildPixelPointerTexture()
        {
            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgMenuSelection_PixelPointer"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.18f, 0.12f, 0.06f, 0.96f);
            Color fill = new Color(1.00f, 0.90f, 0.48f, 1f);
            Color glint = new Color(1.00f, 0.98f, 0.86f, 1f);

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int distFromCenter = Mathf.Abs(y - 4);
                int maxX = 8 - distFromCenter * 2;
                for (int x = 0; x < size; x++)
                {
                    if (x > maxX)
                    {
                        pixels[y * size + x] = clear;
                    }
                    else if (x == 0 || x == maxX || x == maxX - 1 && distFromCenter >= 3)
                    {
                        pixels[y * size + x] = outline;
                    }
                    else if (y == 4 && x >= 2 && x <= 5)
                    {
                        pixels[y * size + x] = glint;
                    }
                    else
                    {
                        pixels[y * size + x] = fill;
                    }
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
