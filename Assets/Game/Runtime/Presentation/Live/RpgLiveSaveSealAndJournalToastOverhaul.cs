using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum RpgToastCrestKind
    {
        SaveSeal = 0,
        JournalQuill = 1,
    }

    /// <summary>
    /// Live UGUI antique-brass and crimson-wax save-seal / journal-update toast badge.
    /// Pure UGUI (FilterMode.Point 16x16 crests, raycastTarget = false, zero IMGUI), completely hidden
    /// on Title/Entry/Bootstrap scenes and on scene loads until explicitly triggered.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveSaveSealAndJournalToastOverhaul : MonoBehaviour
    {
        public const float DefaultToastDurationSeconds = 2.20f;
        public const int ToastCanvasSortingOrder = 145;

        private static RpgLiveSaveSealAndJournalToastOverhaul activeInstance;
        private static Texture2D cachedSealTexture;
        private static Sprite cachedSealSprite;
        private static Texture2D cachedQuillTexture;
        private static Sprite cachedQuillSprite;
        private static Texture2D cachedPlateTexture;
        private static Sprite cachedPlateSprite;

        private Canvas toastCanvas;
        private CanvasGroup toastGroup;
        private RectTransform toastPanelRect;
        private Image crestImage;
        private Text labelText;
        private float elapsed;
        private float duration;
        private bool toastActive;
        private RpgToastCrestKind activeCrestKind;
        private bool useLocalizedDefaultLabel;
        private bool isSubscribedToLocaleChanged;

        public bool IsToastVisible => toastActive && toastCanvas != null && toastCanvas.enabled && toastGroup != null && toastGroup.alpha > 0.01f;
        public string CurrentLabel => labelText != null ? labelText.text : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedSealTexture = null;
            cachedSealSprite = null;
            cachedQuillTexture = null;
            cachedQuillSprite = null;
            cachedPlateTexture = null;
            cachedPlateSprite = null;
        }

        public static RpgLiveSaveSealAndJournalToastOverhaul Instance
        {
            get
            {
                if (activeInstance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return activeInstance;
            }
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveSaveSealAndJournalToastOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveSaveSealAndJournalToastOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedSealSprite);
            DestroyUnityObject(ref cachedSealTexture);
            DestroyUnityObject(ref cachedQuillSprite);
            DestroyUnityObject(ref cachedQuillTexture);
            DestroyUnityObject(ref cachedPlateSprite);
            DestroyUnityObject(ref cachedPlateTexture);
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
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }

            activeInstance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            UnsubscribeLocaleChanged();
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClearToast();
        }

        private void Update()
        {
            if (!toastActive)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepToast(dt);
        }

        public static string ResolveDefaultToastLabel(RpgToastCrestKind kind)
        {
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            return kind == RpgToastCrestKind.JournalQuill
                ? (chinese ? "行记已更新" : "Journal Updated")
                : (chinese ? "已封存记录" : "Record Sealed");
        }

        public static bool ShowSaveSealToast(string label = null, float durationSeconds = DefaultToastDurationSeconds)
        {
            var instance = Instance;
            if (instance == null)
                return false;
            return string.IsNullOrWhiteSpace(label)
                ? instance.TriggerLocalizedToast(RpgToastCrestKind.SaveSeal, durationSeconds)
                : instance.TriggerToast(label, RpgToastCrestKind.SaveSeal, durationSeconds);
        }

        public static bool ShowJournalUpdateToast(string label = null, float durationSeconds = DefaultToastDurationSeconds)
        {
            var instance = Instance;
            if (instance == null)
                return false;
            return string.IsNullOrWhiteSpace(label)
                ? instance.TriggerLocalizedToast(RpgToastCrestKind.JournalQuill, durationSeconds)
                : instance.TriggerToast(label, RpgToastCrestKind.JournalQuill, durationSeconds);
        }

        public bool TriggerLocalizedToast(
            RpgToastCrestKind kind = RpgToastCrestKind.SaveSeal,
            float durationSeconds = DefaultToastDurationSeconds)
        {
            return TriggerToastInternal(ResolveDefaultToastLabel(kind), kind, durationSeconds, localizedDefault: true);
        }

        public bool TriggerToast(
            string label,
            RpgToastCrestKind kind = RpgToastCrestKind.SaveSeal,
            float durationSeconds = DefaultToastDurationSeconds)
        {
            return TriggerToastInternal(label, kind, durationSeconds, localizedDefault: false);
        }

        private bool TriggerToastInternal(
            string label,
            RpgToastCrestKind kind,
            float durationSeconds,
            bool localizedDefault)
        {
            if (string.IsNullOrWhiteSpace(label))
                return false;

            EnsureUiBuilt();
            activeCrestKind = kind;
            useLocalizedDefaultLabel = localizedDefault;
            crestImage.sprite = kind == RpgToastCrestKind.JournalQuill
                ? GetOrCreateQuillSprite()
                : GetOrCreateSealSprite();
            Font font = RpgUiLocalization.ResolveUiTextFont();
            if (font != null)
                labelText.font = font;
            labelText.text = label.Trim();

            elapsed = 0f;
            duration = Mathf.Max(0.40f, durationSeconds);
            toastActive = true;
            toastCanvas.enabled = true;

            ApplyToastVisual(0f);
            return true;
        }

        public void StepToast(float deltaTime)
        {
            if (!toastActive || toastCanvas == null || toastGroup == null)
                return;

            if (deltaTime > 0f)
                elapsed += deltaTime;

            float t = elapsed / duration;
            if (t >= 1f)
            {
                ClearToast();
                return;
            }

            ApplyToastVisual(t);
        }

        public void ClearToast()
        {
            toastActive = false;
            elapsed = 0f;
            if (toastGroup != null)
                toastGroup.alpha = 0f;
            if (toastCanvas != null)
                toastCanvas.enabled = false;
        }

        public static float EvaluateQuantizedToastAlpha(float normalizedTime)
        {
            float t = Mathf.Clamp01(normalizedTime);
            float raw = t < 0.14f
                ? t / 0.14f
                : (t > 0.78f ? (1f - t) / 0.22f : 1f);
            return Mathf.Round(Mathf.Clamp01(raw) * 4f) * 0.25f;
        }

        private void ApplyToastVisual(float t)
        {
            float alpha = EvaluateQuantizedToastAlpha(t);
            toastGroup.alpha = alpha;

            float slideProgress = t < 0.14f ? 1f - (t / 0.14f) : 0f;
            float offsetX = -16f + Mathf.Round(slideProgress * 20f);
            float availableWidth = Mathf.Min(246f, Mathf.Max(1f, Screen.width - 32f));
            if (toastPanelRect.sizeDelta.x != availableWidth)
                toastPanelRect.sizeDelta = new Vector2(availableWidth, 54f);
            toastPanelRect.anchoredPosition = new Vector2(offsetX, -18f);
        }

        private void EnsureUiBuilt()
        {
            if (toastCanvas != null)
                return;

            var canvasGo = new GameObject("RpgLiveSaveSealToastCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            toastCanvas = canvasGo.GetComponent<Canvas>();
            toastCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            toastCanvas.pixelPerfect = true;
            toastCanvas.sortingOrder = ToastCanvasSortingOrder;
            toastCanvas.enabled = false;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            // This short acknowledgement keeps a readable physical size on
            // a narrow window rather than shrinking with the whole HUD.
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            var panelGo = new GameObject("ToastBadgePanel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            panelGo.transform.SetParent(canvasGo.transform, false);
            toastPanelRect = panelGo.GetComponent<RectTransform>();
            toastPanelRect.anchorMin = new Vector2(1f, 1f);
            toastPanelRect.anchorMax = new Vector2(1f, 1f);
            toastPanelRect.pivot = new Vector2(1f, 1f);
            toastPanelRect.sizeDelta = new Vector2(246f, 54f);
            toastPanelRect.anchoredPosition = new Vector2(-16f, -18f);

            toastGroup = panelGo.GetComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;

            var bg = panelGo.GetComponent<Image>();
            bg.sprite = GetOrCreatePlateSprite();
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1.5f;
            bg.raycastTarget = false;

            var crestGo = new GameObject("ToastCrest", typeof(RectTransform), typeof(Image));
            crestGo.transform.SetParent(panelGo.transform, false);
            var crestRect = crestGo.GetComponent<RectTransform>();
            crestRect.anchorMin = new Vector2(0f, 0.5f);
            crestRect.anchorMax = new Vector2(0f, 0.5f);
            crestRect.pivot = new Vector2(0f, 0.5f);
            crestRect.sizeDelta = new Vector2(24f, 24f);
            crestRect.anchoredPosition = new Vector2(10f, 0f);
            crestImage = crestGo.GetComponent<Image>();
            crestImage.raycastTarget = false;

            var textGo = new GameObject("ToastLabel", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(panelGo.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0f, 0f);
            textRect.anchorMax = new Vector2(1f, 1f);
            textRect.offsetMin = new Vector2(46f, 8f);
            textRect.offsetMax = new Vector2(-14f, -8f);

            labelText = textGo.GetComponent<Text>();
            labelText.font = RpgUiLocalization.ResolveUiTextFont();
            labelText.fontSize = 20;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.color = new Color(0.96f, 0.92f, 0.80f, 1f);
            labelText.raycastTarget = false;
            SubscribeLocaleChanged();
        }

        private void SubscribeLocaleChanged()
        {
            if (isSubscribedToLocaleChanged)
                return;

            RpgUiLocalization.Changed += HandleLocaleChanged;
            isSubscribedToLocaleChanged = true;
        }

        private void UnsubscribeLocaleChanged()
        {
            if (!isSubscribedToLocaleChanged)
                return;

            RpgUiLocalization.Changed -= HandleLocaleChanged;
            isSubscribedToLocaleChanged = false;
        }

        private void HandleLocaleChanged()
        {
            if (labelText == null)
                return;

            Font font = RpgUiLocalization.ResolveUiTextFont();
            if (font != null)
                labelText.font = font;

            if (toastActive && useLocalizedDefaultLabel)
                labelText.text = ResolveDefaultToastLabel(activeCrestKind);
        }

        private static Sprite GetOrCreatePlateSprite()
        {
            if (cachedPlateSprite != null && cachedPlateTexture != null)
                return cachedPlateSprite;

            const int size = 12;
            cachedPlateTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSaveToastPlateTex",
            };

            Color outer = new Color(0.22f, 0.16f, 0.11f, 0.96f);
            Color brass = new Color(0.76f, 0.58f, 0.28f, 0.98f);
            Color fill = new Color(0.14f, 0.15f, 0.19f, 0.92f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isOuter = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    bool isBrass = x == 1 || y == 1 || x == size - 2 || y == size - 2;
                    cachedPlateTexture.SetPixel(x, y, isOuter ? outer : (isBrass ? brass : fill));
                }
            }

            cachedPlateTexture.Apply(false, false);
            cachedPlateSprite = Sprite.Create(
                cachedPlateTexture,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                16f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(3f, 3f, 3f, 3f));
            return cachedPlateSprite;
        }

        private static Sprite GetOrCreateSealSprite()
        {
            if (cachedSealSprite != null && cachedSealTexture != null)
                return cachedSealSprite;

            const int size = 16;
            cachedSealTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSaveWaxSealTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color waxDark = new Color(0.52f, 0.11f, 0.14f, 1f);
            Color waxBright = new Color(0.82f, 0.20f, 0.22f, 1f);
            Color gold = new Color(0.98f, 0.84f, 0.44f, 1f);

            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color pixel = clear;
                    if (r <= 0.34f)
                        pixel = gold;
                    else if (r <= 0.72f)
                        pixel = waxBright;
                    else if (r <= 0.92f)
                        pixel = waxDark;

                    cachedSealTexture.SetPixel(x, y, pixel);
                }
            }

            cachedSealTexture.Apply(false, false);
            cachedSealSprite = Sprite.Create(cachedSealTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedSealSprite;
        }

        private static Sprite GetOrCreateQuillSprite()
        {
            if (cachedQuillSprite != null && cachedQuillTexture != null)
                return cachedQuillSprite;

            const int size = 16;
            cachedQuillTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgJournalQuillCrestTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color feather = new Color(0.96f, 0.92f, 0.78f, 1f);
            Color nib = new Color(0.86f, 0.66f, 0.26f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                    cachedQuillTexture.SetPixel(x, y, clear);
            }

            for (int i = 2; i <= 12; i++)
            {
                cachedQuillTexture.SetPixel(i, i, i <= 5 ? nib : feather);
                if (i >= 5 && i <= 11)
                    cachedQuillTexture.SetPixel(i - 1, i, feather);
                if (i >= 6 && i <= 12)
                    cachedQuillTexture.SetPixel(i, i - 1, feather);
            }

            cachedQuillTexture.Apply(false, false);
            cachedQuillSprite = Sprite.Create(cachedQuillTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedQuillSprite;
        }
    }
}
