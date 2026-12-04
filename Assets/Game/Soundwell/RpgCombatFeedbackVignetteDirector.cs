using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum CombatEdgePulseKind
    {
        DamageHit,
        GuardParry,
        HealRestore,
        ExposeBreak
    }

    /// <summary>
    /// Renders crisp, non-blocking peripheral screen-edge feedback pulses (hit impact, guard parry,
    /// heal shimmer, guard-break gold) and a subtle low-HP heartbeat rim using perimeter-only top/bottom
    /// gradient strips so the center 84% of the viewport never has any covering Graphic.
    /// </summary>
    public sealed class RpgCombatFeedbackVignetteDirector : MonoBehaviour
    {
        private const int FeedbackSortingOrder = 55;
        private const float LowHealthThreshold = 0.30f;

        private static RpgCombatFeedbackVignetteDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RawImage _topPulseStrip;
        private RawImage _bottomPulseStrip;
        private RawImage _topLowHealthStrip;
        private RawImage _bottomLowHealthStrip;
        private Texture2D _topRimTexture;
        private Texture2D _bottomRimTexture;

        private Color _pulseColor = Color.clear;
        private float _pulseElapsed;
        private float _pulseDuration;
        private float _pulsePeakAlpha;
        private bool _pulseActive;

        private float _lowHealthRatio = 1f;
        private float _heartbeatClock;

        public static RpgCombatFeedbackVignetteDirector Instance => _instance;
        public Canvas FeedbackCanvas => _canvas;
        public Texture2D RimTexture => _topRimTexture;
        public bool IsPulseActive => _pulseActive;
        public float CurrentPulseAlpha => _topPulseStrip != null ? _topPulseStrip.color.a : 0f;
        public float CurrentLowHealthAlpha => _topLowHealthStrip != null ? _topLowHealthStrip.color.a : 0f;
        public float TrackedHealthRatio => _lowHealthRatio;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgCombatFeedbackVignetteDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgCombatFeedbackVignetteDirector>();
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

            if (!_pulseActive && _lowHealthRatio > LowHealthThreshold)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            StepFeedback(dt);
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _topRimTexture = BuildEdgeFadeTexture(8, 24, fadeDownward: true);
            _bottomRimTexture = BuildEdgeFadeTexture(8, 24, fadeDownward: false);

            _canvasRoot = new GameObject("CombatFeedbackVignetteCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = FeedbackSortingOrder;
            _canvas.overrideSorting = true;

            var scaler = _canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _topLowHealthStrip = CreateEdgeStrip("LowHealthTopRim", _canvasRoot.transform, _topRimTexture, 0.92f, 1.00f);
            _bottomLowHealthStrip = CreateEdgeStrip("LowHealthBottomRim", _canvasRoot.transform, _bottomRimTexture, 0.00f, 0.08f);
            _topPulseStrip = CreateEdgeStrip("CombatPulseTopRim", _canvasRoot.transform, _topRimTexture, 0.92f, 1.00f);
            _bottomPulseStrip = CreateEdgeStrip("CombatPulseBottomRim", _canvasRoot.transform, _bottomRimTexture, 0.00f, 0.08f);
            _canvasRoot.SetActive(false);
        }

        public void TriggerPulse(CombatEdgePulseKind kind, float intensity = 1f)
        {
            EnsureVisualsBuilt();
            float clampedIntensity = Mathf.Clamp(SanitizeFinite(intensity, 1f), 0.25f, 1.5f);

            switch (kind)
            {
                case CombatEdgePulseKind.GuardParry:
                    _pulseColor = new Color(0.42f, 0.78f, 1.00f, 1f);
                    _pulseDuration = 0.24f;
                    _pulsePeakAlpha = Mathf.Clamp01(0.28f * clampedIntensity);
                    break;

                case CombatEdgePulseKind.HealRestore:
                    _pulseColor = new Color(0.32f, 0.88f, 0.58f, 1f);
                    _pulseDuration = 0.30f;
                    _pulsePeakAlpha = Mathf.Clamp01(0.24f * clampedIntensity);
                    break;

                case CombatEdgePulseKind.ExposeBreak:
                    _pulseColor = new Color(1.00f, 0.76f, 0.28f, 1f);
                    _pulseDuration = 0.28f;
                    _pulsePeakAlpha = Mathf.Clamp01(0.30f * clampedIntensity);
                    break;

                default:
                    _pulseColor = new Color(0.88f, 0.16f, 0.18f, 1f);
                    _pulseDuration = 0.22f;
                    _pulsePeakAlpha = Mathf.Clamp01(0.32f * clampedIntensity);
                    break;
            }

            _pulseElapsed = 0f;
            _pulseActive = true;
            _canvasRoot.SetActive(true);
            StepFeedback(0f);
        }

        public void PresentHeroHealth(int previous, int current, int maximum)
        {
            if (maximum <= 0)
                return;

            // A defeated hero gets a short impact, not a sustained pulse
            // over the retry prompt. Never pulse on healing or a zero hit.
            SetLowHealthRatio(current > 0 ? (float)current / maximum : 1f);
            if (current < previous)
                TriggerPulse(CombatEdgePulseKind.DamageHit, 0.45f);
        }

        public void SetLowHealthRatio(float normalizedHealthRatio)
        {
            _lowHealthRatio = Mathf.Clamp01(SanitizeFinite(normalizedHealthRatio, 1f));
            if (_lowHealthRatio <= LowHealthThreshold)
            {
                EnsureVisualsBuilt();
                _canvasRoot.SetActive(true);
                StepFeedback(0f);
            }
            else if (_topLowHealthStrip != null)
            {
                ApplyLowHealthColor(0f);
                if (!_pulseActive && _canvasRoot != null && _canvasRoot.activeSelf)
                {
                    _canvasRoot.SetActive(false);
                }
            }
        }

        public void CancelAll()
        {
            _pulseActive = false;
            _lowHealthRatio = 1f;
            ApplyPulseColor(0f);
            ApplyLowHealthColor(0f);
            if (_canvasRoot != null)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepFeedback(float deltaTime)
        {
            if (_canvasRoot == null)
            {
                return;
            }

            float dt = Mathf.Max(0f, SanitizeFinite(deltaTime, 0f));

            if (_pulseActive)
            {
                _pulseElapsed += dt;
                float norm = _pulseDuration > 0.0001f ? _pulseElapsed / _pulseDuration : 1f;
                if (norm >= 1f)
                {
                    _pulseActive = false;
                    ApplyPulseColor(0f);
                }
                else
                {
                    ApplyPulseColor(EvaluatePulseAlpha(norm, _pulsePeakAlpha));
                }
            }

            bool lowHealthActive = _lowHealthRatio <= LowHealthThreshold;
            if (lowHealthActive)
            {
                _heartbeatClock += dt;
                float severity = 1f - (_lowHealthRatio / LowHealthThreshold);
                ApplyLowHealthColor(EvaluateHeartbeatAlpha(_heartbeatClock, severity));
            }
            else
            {
                ApplyLowHealthColor(0f);
            }

            bool shouldBeVisible = _pulseActive || lowHealthActive;
            if (_canvasRoot.activeSelf != shouldBeVisible)
            {
                _canvasRoot.SetActive(shouldBeVisible);
            }
        }

        public void CleanupVisuals()
        {
            _pulseActive = false;
            _lowHealthRatio = 1f;
            _heartbeatClock = 0f;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _topPulseStrip = null;
                _bottomPulseStrip = null;
                _topLowHealthStrip = null;
                _bottomLowHealthStrip = null;
            }

            if (_topRimTexture != null)
            {
                DestroySafe(_topRimTexture);
                _topRimTexture = null;
            }

            if (_bottomRimTexture != null)
            {
                DestroySafe(_bottomRimTexture);
                _bottomRimTexture = null;
            }
        }

        public static float EvaluatePulseAlpha(float normalizedTime, float peakAlpha)
        {
            float t = Mathf.Clamp01(SanitizeFinite(normalizedTime, 1f));
            float peak = Mathf.Clamp01(SanitizeFinite(peakAlpha, 0f));
            if (t < 0.18f)
            {
                return peak * (t / 0.18f);
            }

            float u = (t - 0.18f) / 0.82f;
            return peak * (1f - u) * (1f - u);
        }

        public static float EvaluateHeartbeatAlpha(float timeSeconds, float severity)
        {
            float t = Mathf.Max(0f, SanitizeFinite(timeSeconds, 0f));
            float sev = Mathf.Clamp01(SanitizeFinite(severity, 0f));
            float wave = 0.5f + 0.5f * Mathf.Sin(t * 4.2f);
            return Mathf.Lerp(0.06f, 0.18f, sev * wave);
        }

        private void ApplyPulseColor(float alpha)
        {
            Color c = new Color(_pulseColor.r, _pulseColor.g, _pulseColor.b, alpha);
            if (_topPulseStrip != null) _topPulseStrip.color = c;
            if (_bottomPulseStrip != null) _bottomPulseStrip.color = c;
        }

        private void ApplyLowHealthColor(float alpha)
        {
            Color c = new Color(0.78f, 0.10f, 0.14f, alpha);
            if (_topLowHealthStrip != null) _topLowHealthStrip.color = c;
            if (_bottomLowHealthStrip != null) _bottomLowHealthStrip.color = c;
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
            img.color = new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = false;
            return img;
        }

        private static Texture2D BuildEdgeFadeTexture(int width, int height, bool fadeDownward)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = fadeDownward ? "RpgCombatFeedback_TopRim" : "RpgCombatFeedback_BottomRim"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                float alpha = fadeDownward ? (t * t) : ((1f - t) * (1f - t));
                Color row = new Color(1f, 1f, 1f, alpha);
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = row;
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
