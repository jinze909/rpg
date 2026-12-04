using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Displays a classic pixel-art RPG animated brass continue caret with a grounded contact shadow
    /// at the bottom-right corner of the active dialogue panel or continue button.
    /// Completely non-blocking (no GraphicRaycaster, raycastTarget = false), portrait-safe, and
    /// hides cleanly when no dialogue prompt is active or during combat.
    /// </summary>
    public sealed class RpgDialogueAdvanceCaretDirector : MonoBehaviour
    {
        private const int CaretSortingOrder = 185;
        private const float ContextPollInterval = 0.35f;
        private const float CaretInsetRightPx = 12f;
        private const float CaretInsetBottomPx = 10f;
        private const float CaretDisplaySizePx = 22f;
        private const float ShadowDisplayWidthPx = 22f;
        private const float ShadowDisplayHeightPx = 6f;

        private static RpgDialogueAdvanceCaretDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _caretRect;
        private RawImage _caretImage;
        private RectTransform _shadowRect;
        private RawImage _shadowImage;
        private Texture2D _caretTexture;
        private Texture2D _shadowTexture;

        private RectTransform _explicitTarget;
        private RectTransform _autoTarget;
        private readonly Vector3[] _cornerBuffer = new Vector3[4];
        private Vector2 _smoothedAnchorPos;
        private bool _hasAnchorPos;
        private float _elapsed;
        private float _pollTimer;

        public static RpgDialogueAdvanceCaretDirector Instance => _instance;
        public Canvas CaretCanvas => _canvas;
        public Texture2D CaretTexture => _caretTexture;
        public Texture2D ShadowTexture => _shadowTexture;
        public bool IsCaretVisible => _caretImage != null && _caretImage.gameObject.activeSelf;
        public Vector2 CaretPosition => _caretRect != null ? _caretRect.anchoredPosition : Vector2.zero;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgDialogueAdvanceCaretDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgDialogueAdvanceCaretDirector>();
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
            _pollTimer -= dt;
            if (_pollTimer <= 0f)
            {
                _pollTimer = ContextPollInterval;
                RefreshAutoTarget();
            }

            StepCaret(dt);
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _caretTexture = BuildPixelCaretTexture();
            _shadowTexture = BuildCaretShadowTexture();

            _canvasRoot = new GameObject("DialogueAdvanceCaretCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = CaretSortingOrder;
            _canvas.overrideSorting = true;

            var shadowGo = new GameObject("DialogueAdvanceCaretShadow", typeof(RectTransform), typeof(RawImage));
            shadowGo.transform.SetParent(_canvasRoot.transform, false);
            _shadowRect = shadowGo.GetComponent<RectTransform>();
            _shadowRect.anchorMin = Vector2.zero;
            _shadowRect.anchorMax = Vector2.zero;
            _shadowRect.pivot = new Vector2(1f, 0f);
            _shadowRect.sizeDelta = new Vector2(ShadowDisplayWidthPx, ShadowDisplayHeightPx);

            _shadowImage = shadowGo.GetComponent<RawImage>();
            _shadowImage.texture = _shadowTexture;
            _shadowImage.color = Color.white;
            _shadowImage.raycastTarget = false;
            _shadowImage.gameObject.SetActive(false);

            var caretGo = new GameObject("DialogueAdvancePixelCaret", typeof(RectTransform), typeof(RawImage));
            caretGo.transform.SetParent(_canvasRoot.transform, false);
            _caretRect = caretGo.GetComponent<RectTransform>();
            _caretRect.anchorMin = Vector2.zero;
            _caretRect.anchorMax = Vector2.zero;
            _caretRect.pivot = new Vector2(1f, 0f);
            _caretRect.sizeDelta = new Vector2(CaretDisplaySizePx, CaretDisplaySizePx);

            _caretImage = caretGo.GetComponent<RawImage>();
            _caretImage.texture = _caretTexture;
            _caretImage.color = Color.white;
            _caretImage.raycastTarget = false;
            _caretImage.gameObject.SetActive(false);
        }

        public void TrackDialogueBox(RectTransform target)
        {
            _explicitTarget = target;
            if (target != null)
            {
                EnsureVisualsBuilt();
                StepCaret(0f);
            }
            else
            {
                HideCaretVisuals();
            }
        }

        public void StepCaret(float deltaTime)
        {
            RectTransform target = ResolveActiveTarget();
            if (target == null)
            {
                HideCaretVisuals();
                return;
            }

            EnsureVisualsBuilt();
            float dt = Mathf.Max(0f, SanitizeFinite(deltaTime, 0f));
            _elapsed += dt;

            if (!TryComputeTargetBottomRight(target, out Vector2 desiredPos))
            {
                HideCaretVisuals();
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

            float wave = 0.5f + 0.5f * Mathf.Sin(_elapsed * 5.2f);
            float bobY = Mathf.Round(wave * 5.0f);
            Vector2 screenSize = new Vector2(Screen.width, Screen.height);
            Vector2 caretPos = LayoutCaretPosition(_smoothedAnchorPos, bobY, _caretRect.sizeDelta, screenSize);
            Vector2 basePos = LayoutCaretPosition(_smoothedAnchorPos, 0f, _caretRect.sizeDelta, screenSize);

            _caretRect.anchoredPosition = caretPos;
            float shimmer = 0.86f + 0.14f * Mathf.Sin(_elapsed * 4.0f);
            _caretImage.color = new Color(1.00f, 0.90f * shimmer + 0.10f, 0.52f + 0.12f * shimmer, 1f);

            float shadowWidth = Mathf.Round(ShadowDisplayWidthPx * (1.0f - 0.25f * wave));
            _shadowRect.sizeDelta = new Vector2(shadowWidth, ShadowDisplayHeightPx);
            _shadowRect.anchoredPosition = new Vector2(
                basePos.x - Mathf.Round((CaretDisplaySizePx - shadowWidth) * 0.5f),
                Mathf.Max(0f, basePos.y - 2f));
            _shadowImage.color = new Color(1f, 1f, 1f, 0.85f - 0.35f * wave);

            if (!_shadowImage.gameObject.activeSelf)
            {
                _shadowImage.gameObject.SetActive(true);
            }

            if (!_caretImage.gameObject.activeSelf)
            {
                _caretImage.gameObject.SetActive(true);
            }
        }

        public static Vector2 LayoutCaretPosition(
            Vector2 targetBottomRight,
            float bobY,
            Vector2 caretSize,
            Vector2 screenSize)
        {
            float screenW = Mathf.Max(0f, SanitizeFinite(screenSize.x, 0f));
            float screenH = Mathf.Max(0f, SanitizeFinite(screenSize.y, 0f));
            float width = Mathf.Clamp(SanitizeFinite(caretSize.x, CaretDisplaySizePx), 0f, screenW);
            float height = Mathf.Clamp(SanitizeFinite(caretSize.y, CaretDisplaySizePx), 0f, screenH);

            float rawX = SanitizeFinite(targetBottomRight.x, width) - CaretInsetRightPx;
            float rawY = SanitizeFinite(targetBottomRight.y, 0f) + CaretInsetBottomPx + SanitizeFinite(bobY, 0f);

            float clampedX = Mathf.Clamp(Mathf.Round(rawX), width, screenW);
            float clampedY = Mathf.Clamp(Mathf.Round(rawY), 0f, Mathf.Max(0f, screenH - height));
            return new Vector2(clampedX, clampedY);
        }

        public static bool IsDialogueContinueButtonName(string objectName, string parentHierarchyHint)
        {
            string name = (objectName ?? string.Empty).ToLowerInvariant();
            string parent = (parentHierarchyHint ?? string.Empty).ToLowerInvariant();

            bool isAdvanceVerb = name.Contains("continue") || name.Contains("next") || name.Contains("advance");
            if (!isAdvanceVerb)
            {
                return false;
            }

            // These two authored M02 views place their continue controls
            // directly under the shared reference-area transform.
            if (name == "m02 continue" || name == "m02 qi que continue")
                return true;

            return name.Contains("dialogue") || name.Contains("dialog") ||
                   parent.Contains("dialogue") || parent.Contains("dialog") ||
                   parent.Contains("rollcall") || parent.Contains("briefing");
        }

        public void CleanupVisuals()
        {
            _explicitTarget = null;
            _autoTarget = null;
            _hasAnchorPos = false;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _caretRect = null;
                _caretImage = null;
                _shadowRect = null;
                _shadowImage = null;
            }

            if (_caretTexture != null)
            {
                DestroySafe(_caretTexture);
                _caretTexture = null;
            }

            if (_shadowTexture != null)
            {
                DestroySafe(_shadowTexture);
                _shadowTexture = null;
            }
        }

        private void HideCaretVisuals()
        {
            if (_caretImage != null && _caretImage.gameObject.activeSelf)
            {
                _caretImage.gameObject.SetActive(false);
            }

            if (_shadowImage != null && _shadowImage.gameObject.activeSelf)
            {
                _shadowImage.gameObject.SetActive(false);
            }

            _hasAnchorPos = false;
        }

        private void RefreshAutoTarget()
        {
            if (_explicitTarget != null)
            {
                _autoTarget = null;
                return;
            }

            if (IsBattleActive())
            {
                _autoTarget = null;
                return;
            }

            RectTransform candidate = null;
            int frontOrder = int.MinValue;
            foreach (var button in UnityEngine.Object.FindObjectsByType<Button>())
            {
                if (button == null || !button.isActiveAndEnabled || !button.IsInteractable())
                {
                    continue;
                }

                string parentName = button.transform.parent != null ? button.transform.parent.name : string.Empty;
                if (!IsDialogueContinueButtonName(button.gameObject.name, parentName))
                {
                    continue;
                }

                var canvas = button.GetComponentInParent<Canvas>();
                var group = button.GetComponentInParent<CanvasGroup>();
                if (canvas == null || !canvas.isActiveAndEnabled ||
                    (group != null && group.alpha <= 0.01f) || canvas.sortingOrder < frontOrder)
                    continue;

                candidate = (RectTransform)button.transform;
                frontOrder = canvas.sortingOrder;
            }

            _autoTarget = candidate;
        }

        private static bool IsBattleActive()
        {
            foreach (var encounter in UnityEngine.Object.FindObjectsByType<OrkRoleEncounter>())
            {
                if (encounter.isActiveAndEnabled && encounter.IsActive)
                {
                    return true;
                }
            }

            foreach (var encounter in UnityEngine.Object.FindObjectsByType<WhitewaterDefenseEncounter>())
            {
                if (!encounter.isActiveAndEnabled || !encounter.IsActive)
                {
                    continue;
                }

                var party = encounter.GetComponent<OrkPartyBridge>();
                if (party != null && party.BattleInProgress)
                {
                    return true;
                }
            }

            return false;
        }

        private RectTransform ResolveActiveTarget()
        {
            if (_explicitTarget != null && _explicitTarget.gameObject.activeInHierarchy)
            {
                return _explicitTarget;
            }

            if (_autoTarget != null && _autoTarget.gameObject.activeInHierarchy)
            {
                return _autoTarget;
            }

            return null;
        }

        private bool TryComputeTargetBottomRight(RectTransform target, out Vector2 screenPos)
        {
            target.GetWorldCorners(_cornerBuffer);
            Vector3 bottomRightWorld = _cornerBuffer[3];

            Canvas parentCanvas = target.GetComponentInParent<Canvas>();
            Camera cam = null;
            if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                cam = parentCanvas.worldCamera != null ? parentCanvas.worldCamera : Camera.main;
            }

            screenPos = RectTransformUtility.WorldToScreenPoint(cam, bottomRightWorld);
            return !(float.IsNaN(screenPos.x) || float.IsNaN(screenPos.y) ||
                     float.IsInfinity(screenPos.x) || float.IsInfinity(screenPos.y));
        }

        private static Texture2D BuildPixelCaretTexture()
        {
            const int size = 11;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgDialogueAdvance_PixelCaret"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.16f, 0.11f, 0.06f, 0.96f);
            Color fill = new Color(0.98f, 0.84f, 0.42f, 1f);
            Color glint = new Color(1.00f, 0.97f, 0.84f, 1f);

            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int y = 1; y <= 9; y++)
            {
                int halfSpan = (y - 1) / 2;
                int minX = 5 - halfSpan;
                int maxX = 5 + halfSpan;
                for (int x = minX; x <= maxX; x++)
                {
                    bool isBorder = y == 9 || y == 1 || x == minX || x == maxX;
                    if (isBorder)
                    {
                        pixels[y * size + x] = outline;
                    }
                    else if (y == 8 || (y == 7 && x >= 4 && x <= 6))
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

        private static Texture2D BuildCaretShadowTexture()
        {
            const int width = 11;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgDialogueAdvance_CaretShadow"
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color soft = new Color(0.08f, 0.06f, 0.04f, 0.30f);
            Color mid = new Color(0.08f, 0.06f, 0.04f, 0.56f);
            Color core = new Color(0.08f, 0.06f, 0.04f, 0.76f);

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int dx = Mathf.Abs(x - 5);
                    if (y == 1)
                    {
                        pixels[y * width + x] = dx <= 2 ? core : (dx == 3 ? mid : clear);
                    }
                    else
                    {
                        pixels[y * width + x] = dx <= 2 ? soft : clear;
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
