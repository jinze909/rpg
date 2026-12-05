using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live UGUI stepped pixel-art crimson corner-edge heartbeat warning vignette when party/hero HP
    /// drops below the critical 30% threshold. Pure UGUI (FilterMode.Point, zero IMGUI), completely
    /// disabled at safe HP or on Title/Entry scenes, and raycastTarget=false so input is never blocked.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveLowHpEdgePulseWarningOverhaul : MonoBehaviour
    {
        public const float LowHpThreshold = 0.30f;
        public const float MaxWarningAlpha = 0.34f;
        private const float PulseSpeedRadians = 4.6f;

        private static readonly Color WarningCrimson = new Color(0.68f, 0.08f, 0.12f, 1f);

        private static RpgLiveLowHpEdgePulseWarningOverhaul activeInstance;
        private static Texture2D cachedVignetteTexture;
        private static Sprite cachedVignetteSprite;

        private Canvas overlayCanvas;
        private Image warningImage;
        private bool visualsInitialized;
        private float currentHpRatio = 1f;
        private float elapsed;

        public float CurrentHpRatio => currentHpRatio;
        public float WarningAlpha => warningImage != null && warningImage.enabled ? warningImage.color.a : 0f;
        public bool IsWarningActive => warningImage != null && warningImage.enabled && WarningAlpha > 0.001f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedVignetteTexture = null;
            cachedVignetteSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveLowHpEdgePulseWarningOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveLowHpEdgePulseWarningOverhaul>();
        }

        public static void ReportPartyHpRatio(float hpRatio)
        {
            if (activeInstance != null)
                activeInstance.SetHpRatio(hpRatio);
        }

        public static void ClearWarning()
        {
            if (activeInstance != null)
                activeInstance.SetHpRatio(1f);
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedVignetteSprite);
            DestroyUnityObject(ref cachedVignetteTexture);
        }

        private static void DestroyUnityObject<T>(ref T obj) where T : UnityEngine.Object
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
            obj = null;
        }

        private void Awake()
        {
            if (activeInstance != null && activeInstance != this)
            {
                Destroy(gameObject);
                return;
            }

            activeInstance = this;
            EnsureVisualHierarchy();
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SetHpRatio(1f);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SetHpRatio(1f);
        }

        private void Update()
        {
            if (currentHpRatio <= 0f || currentHpRatio >= LowHpThreshold)
                return;

            Scene active = SceneManager.GetActiveScene();
            if (RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.IsTitleOrEntryScene(active.name))
            {
                ApplyAlpha(0f);
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepPulse(dt);
        }

        public void EnsureVisualHierarchy()
        {
            if (visualsInitialized)
                return;

            visualsInitialized = true;

            var canvasGo = new GameObject(
                "LiveLowHpWarningCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);

            overlayCanvas = canvasGo.GetComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 180;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var imgGo = new GameObject("LowHpCrimsonEdgeVignette", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rect = imgGo.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            warningImage = imgGo.GetComponent<Image>();
            warningImage.sprite = GetOrCreateVignetteSprite();
            warningImage.color = new Color(WarningCrimson.r, WarningCrimson.g, WarningCrimson.b, 0f);
            warningImage.raycastTarget = false;
            warningImage.enabled = false;
        }

        public void SetHpRatio(float hpRatio)
        {
            EnsureVisualHierarchy();
            currentHpRatio = Mathf.Clamp01(hpRatio);
            if (currentHpRatio <= 0f || currentHpRatio >= LowHpThreshold)
            {
                elapsed = 0f;
                ApplyAlpha(0f);
                return;
            }

            ApplyAlpha(EvaluateWarningAlpha(currentHpRatio, elapsed));
        }

        public void StepPulse(float deltaTime)
        {
            EnsureVisualHierarchy();
            if (currentHpRatio <= 0f || currentHpRatio >= LowHpThreshold)
            {
                ApplyAlpha(0f);
                return;
            }

            if (deltaTime > 0f)
                elapsed += deltaTime;

            ApplyAlpha(EvaluateWarningAlpha(currentHpRatio, elapsed));
        }

        public static float EvaluateWarningAlpha(float hpRatio, float timeSeconds)
        {
            if (hpRatio <= 0f || hpRatio >= LowHpThreshold)
                return 0f;

            float severity = Mathf.Clamp01((LowHpThreshold - hpRatio) / LowHpThreshold);
            float wave = 0.5f + 0.5f * Mathf.Sin(timeSeconds * PulseSpeedRadians);
            float steppedWave = Mathf.Round(wave * 4f) * 0.25f;
            float baseAlpha = Mathf.Lerp(0.10f, MaxWarningAlpha * 0.65f, severity);
            float pulseBonus = steppedWave * (MaxWarningAlpha * 0.35f);
            return Mathf.Clamp(baseAlpha + pulseBonus, 0f, MaxWarningAlpha);
        }

        private void ApplyAlpha(float alpha)
        {
            if (warningImage == null)
                return;

            float clamped = Mathf.Clamp01(alpha);
            warningImage.color = new Color(WarningCrimson.r, WarningCrimson.g, WarningCrimson.b, clamped);
            warningImage.enabled = clamped > 0.001f;
        }

        private static Sprite GetOrCreateVignetteSprite()
        {
            if (cachedVignetteSprite != null && cachedVignetteTexture != null)
                return cachedVignetteSprite;

            const int w = 64;
            const int h = 36;
            cachedVignetteTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLowHpCrimsonVignetteTex",
            };

            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / cx;
                    float ny = (y - cy) / cy;
                    float radial = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = Mathf.Clamp01((radial - 0.72f) / 0.55f);
                    float stepped = Mathf.Round(edge * 4f) * 0.25f;
                    cachedVignetteTexture.SetPixel(x, y, new Color(1f, 1f, 1f, stepped));
                }
            }

            cachedVignetteTexture.Apply(false, false);
            cachedVignetteSprite = Sprite.Create(cachedVignetteTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedVignetteSprite;
        }
    }
}
