using System;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live UGUI scene-transition stepped pixel curtain and ornamental brass area-arrival plaque.
    /// Automatically wires itself into PlayMode via RuntimeInitializeOnLoadMethod without touching
    /// Title/Entry smoke frames or blocking any UI raycasts.
    /// </summary>
    public sealed class RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul : MonoBehaviour
    {
        private const float CurtainDurationSeconds = 0.42f;
        private const int CurtainOpacitySteps = 6;
        private const float PlaqueFadeInSeconds = 0.35f;
        private const float PlaqueHoldSeconds = 2.10f;
        private const float PlaqueFadeOutSeconds = 0.55f;
        private const float PlaqueTotalDurationSeconds = PlaqueFadeInSeconds + PlaqueHoldSeconds + PlaqueFadeOutSeconds;

        private static readonly Color CurtainDeepIndigo = new Color(0.05f, 0.06f, 0.11f, 1f);
        private static readonly Color PlaqueIronFill = new Color(0.08f, 0.09f, 0.14f, 0.90f);
        private static readonly Color PlaqueBrassRim = new Color(0.82f, 0.67f, 0.34f, 1f);
        private static readonly Color PlaqueIvoryInk = new Color(0.96f, 0.93f, 0.84f, 1f);

        private static RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul activeInstance;
        private static Sprite cachedFrameSprite;
        private static Sprite cachedCrestSprite;

        private Canvas overlayCanvas;
        private Image curtainImage;
        private CanvasGroup plaqueGroup;
        private Text areaTitleText;

        private bool visualsInitialized;
        private bool curtainActive;
        private float curtainElapsed;
        private bool plaqueActive;
        private bool trialArrival;
        private float plaqueElapsed;
        private string currentAreaLabel = string.Empty;

        public float CurtainAlpha => curtainImage != null && curtainImage.enabled ? curtainImage.color.a : 0f;
        public float PlaqueAlpha => plaqueGroup != null ? plaqueGroup.alpha : 0f;
        public string CurrentAreaLabel => currentAreaLabel;
        public bool IsAnimating => curtainActive || plaqueActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedFrameSprite = null;
            cachedCrestSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (activeInstance != null)
                return;

            var host = new GameObject("RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul>();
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
            RpgUiLocalization.Changed += RefreshActiveTrialTitle;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            RpgUiLocalization.Changed -= RefreshActiveTrialTitle;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void Update()
        {
            if (!IsAnimating)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepAnimation(dt);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive)
                return;

            bool isGameplay = !IsTitleOrEntryScene(scene.name);
            TriggerSceneArrival(scene.name, isGameplay);
        }

        public void EnsureVisualHierarchy()
        {
            if (visualsInitialized)
                return;

            visualsInitialized = true;

            var canvasGo = new GameObject("LiveTransitionOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);

            overlayCanvas = canvasGo.GetComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 190;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Full-screen stepped pixel-fade curtain (disabled when alpha == 0).
            var curtainGo = new GameObject("SteppedPixelCurtain", typeof(RectTransform), typeof(Image));
            curtainGo.transform.SetParent(canvasGo.transform, false);
            var curtainRect = curtainGo.GetComponent<RectTransform>();
            curtainRect.anchorMin = Vector2.zero;
            curtainRect.anchorMax = Vector2.one;
            curtainRect.offsetMin = Vector2.zero;
            curtainRect.offsetMax = Vector2.zero;

            curtainImage = curtainGo.GetComponent<Image>();
            curtainImage.color = new Color(CurtainDeepIndigo.r, CurtainDeepIndigo.g, CurtainDeepIndigo.b, 0f);
            curtainImage.raycastTarget = false;
            curtainImage.enabled = false;

            // Top-center ornamental brass area-arrival plaque.
            var plaqueGo = new GameObject("AreaArrivalPlaque", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            plaqueGo.transform.SetParent(canvasGo.transform, false);
            var plaqueRect = plaqueGo.GetComponent<RectTransform>();
            plaqueRect.anchorMin = new Vector2(0.5f, 0.87f);
            plaqueRect.anchorMax = new Vector2(0.5f, 0.87f);
            plaqueRect.pivot = new Vector2(0.5f, 0.5f);
            plaqueRect.anchoredPosition = Vector2.zero;
            plaqueRect.sizeDelta = new Vector2(360f, 62f);

            plaqueGroup = plaqueGo.GetComponent<CanvasGroup>();
            plaqueGroup.alpha = 0f;
            plaqueGroup.interactable = false;
            plaqueGroup.blocksRaycasts = false;

            var plaqueBg = plaqueGo.GetComponent<Image>();
            plaqueBg.sprite = GetOrCreateFrameSprite();
            plaqueBg.type = Image.Type.Sliced;
            plaqueBg.color = Color.white;
            plaqueBg.raycastTarget = false;

            var titleGo = new GameObject("AreaTitleText", typeof(RectTransform), typeof(Text), typeof(Shadow));
            titleGo.transform.SetParent(plaqueGo.transform, false);
            var titleRect = titleGo.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.06f, 0.34f);
            titleRect.anchorMax = new Vector2(0.94f, 0.92f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;

            areaTitleText = titleGo.GetComponent<Text>();
            areaTitleText.alignment = TextAnchor.MiddleCenter;
            areaTitleText.fontSize = 22;
            areaTitleText.fontStyle = FontStyle.Bold;
            areaTitleText.color = PlaqueIvoryInk;
            areaTitleText.raycastTarget = false;
            areaTitleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            areaTitleText.verticalOverflow = VerticalWrapMode.Truncate;
            areaTitleText.resizeTextForBestFit = true;
            areaTitleText.resizeTextMinSize = 14;
            areaTitleText.resizeTextMaxSize = 22;
            // Built at scene load, before any title shows: never throw here;
            // the arrival trigger applies the language's presentation font.
            Font titleFont = RpgUiLocalization.ResolveUiTextFontOrBuiltin();
            if (titleFont != null)
                areaTitleText.font = titleFont;

            var titleShadow = titleGo.GetComponent<Shadow>();
            titleShadow.effectColor = new Color(0.03f, 0.03f, 0.06f, 0.92f);
            titleShadow.effectDistance = new Vector2(1.5f, -1.5f);

            var crestGo = new GameObject("BrassCrestDivider", typeof(RectTransform), typeof(Image));
            crestGo.transform.SetParent(plaqueGo.transform, false);
            var crestRect = crestGo.GetComponent<RectTransform>();
            crestRect.anchorMin = new Vector2(0.5f, 0.16f);
            crestRect.anchorMax = new Vector2(0.5f, 0.16f);
            crestRect.pivot = new Vector2(0.5f, 0.5f);
            crestRect.anchoredPosition = Vector2.zero;
            crestRect.sizeDelta = new Vector2(128f, 14f);

            var crestImage = crestGo.GetComponent<Image>();
            crestImage.sprite = GetOrCreateCrestSprite();
            crestImage.preserveAspect = true;
            crestImage.color = Color.white;
            crestImage.raycastTarget = false;
        }

        public void TriggerSceneArrival(string sceneName, bool isGameplayScene)
        {
            EnsureVisualHierarchy();

            if (!isGameplayScene || IsTitleOrEntryScene(sceneName))
            {
                ClearImmediately();
                return;
            }

            trialArrival = string.Equals(sceneName, RpgDevTrialEntry.SceneName, StringComparison.Ordinal);
            if (TrialCombatOwnsPresentation())
            {
                ClearImmediately();
                return;
            }

            curtainActive = true;
            curtainElapsed = 0f;
            ApplyCurtainAlpha(1f);

            string displayName = ResolveLocalizedAreaDisplayName(sceneName, RpgUiLocalization.Language);
            if (!string.IsNullOrEmpty(displayName))
            {
                plaqueActive = true;
                plaqueElapsed = 0f;
                ApplyAreaTitle(displayName);
                if (plaqueGroup != null)
                    plaqueGroup.alpha = 0f;
            }
            else
            {
                currentAreaLabel = string.Empty;
                plaqueActive = false;
                plaqueElapsed = 0f;
                if (plaqueGroup != null)
                    plaqueGroup.alpha = 0f;
            }
        }

        private void RefreshActiveTrialTitle()
        {
            if (trialArrival && plaqueActive)
                ApplyAreaTitle(ResolveLocalizedAreaDisplayName(RpgDevTrialEntry.SceneName, RpgUiLocalization.Language));
        }

        private void ApplyAreaTitle(string displayName)
        {
            currentAreaLabel = displayName;
            if (areaTitleText == null)
                return;

            areaTitleText.font = RpgUiLocalization.ResolveUiTextFont();
            areaTitleText.text = displayName;
        }

        public void StepAnimation(float deltaTime)
        {
            // The role encounter claims the presentation as soon as it is
            // installed; don't wait for its first turn under a dark curtain.
            if (TrialCombatOwnsPresentation())
            {
                ClearImmediately();
                return;
            }

            if (deltaTime <= 0f)
                return;

            EnsureVisualHierarchy();

            if (curtainActive)
            {
                curtainElapsed += deltaTime;
                float progress = Mathf.Clamp01(curtainElapsed / CurtainDurationSeconds);
                float alpha = QuantizeCurtainAlpha(progress);
                ApplyCurtainAlpha(alpha);
                if (progress >= 1f)
                {
                    curtainActive = false;
                    ApplyCurtainAlpha(0f);
                }
            }

            if (plaqueActive)
            {
                plaqueElapsed += deltaTime;
                float alpha = EvaluatePlaqueAlpha(plaqueElapsed);
                if (plaqueGroup != null)
                    plaqueGroup.alpha = alpha;

                if (plaqueElapsed >= PlaqueTotalDurationSeconds)
                {
                    plaqueActive = false;
                    if (plaqueGroup != null)
                        plaqueGroup.alpha = 0f;
                }
            }
        }

        private bool TrialCombatOwnsPresentation()
        {
            if (!trialArrival)
                return false;

            if (RpgBattleActivity.HasResolvedActionPresenter)
                return true;

            // A direct encounter may suppress the crest without an intent panel.
            var active = SceneManager.GetActiveScene();
            foreach (var bridge in FindObjectsByType<OrkPartyBridge>())
                if (bridge.gameObject.scene == active && bridge.TryGetComponent<IRpgBattleArrival>(out var owner) &&
                    owner.SuppressAreaCrest)
                    return true;
            return false;
        }

        public void ClearImmediately()
        {
            trialArrival = false;
            curtainActive = false;
            curtainElapsed = 0f;
            plaqueActive = false;
            plaqueElapsed = 0f;
            currentAreaLabel = string.Empty;
            ApplyCurtainAlpha(0f);
            if (plaqueGroup != null)
                plaqueGroup.alpha = 0f;
            if (areaTitleText != null)
                areaTitleText.text = string.Empty;
        }

        public static bool IsTitleOrEntryScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
                return true;

            string trimmed = sceneName.Trim();
            return trimmed.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   trimmed.IndexOf("Bootstrap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   trimmed.IndexOf("Entry", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   trimmed.IndexOf("MainMenu", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   trimmed.IndexOf("Splash", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   trimmed.IndexOf("Init", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static float QuantizeCurtainAlpha(float normalizedProgress)
        {
            float clamped = Mathf.Clamp01(normalizedProgress);
            if (clamped >= 1f)
                return 0f;
            if (clamped <= 0f)
                return 1f;

            float remaining = 1f - clamped;
            float stepped = Mathf.Ceil(remaining * CurtainOpacitySteps) / CurtainOpacitySteps;
            return Mathf.Clamp01(stepped);
        }

        public static float EvaluatePlaqueAlpha(float elapsedSeconds)
        {
            if (elapsedSeconds <= 0f || elapsedSeconds >= PlaqueTotalDurationSeconds)
                return 0f;

            if (elapsedSeconds < PlaqueFadeInSeconds)
                return Mathf.Clamp01(elapsedSeconds / PlaqueFadeInSeconds);

            float fadeOutStart = PlaqueFadeInSeconds + PlaqueHoldSeconds;
            if (elapsedSeconds <= fadeOutStart)
                return 1f;

            float fadeOutProgress = (elapsedSeconds - fadeOutStart) / PlaqueFadeOutSeconds;
            return Mathf.Clamp01(1f - fadeOutProgress);
        }

        private static string ResolveLocalizedAreaDisplayName(string sceneName, string locale)
        {
            if (string.Equals(sceneName?.Trim(), "EchoWellTrial", StringComparison.OrdinalIgnoreCase))
                return RpgUiLocalization.Get("hud.title", locale);

            return ResolveAreaDisplayName(sceneName);
        }

        public static string ResolveAreaDisplayName(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName) || IsTitleOrEntryScene(sceneName))
                return string.Empty;

            string cleaned = sceneName.Trim();
            cleaned = cleaned.Replace('_', ' ').Replace('-', ' ');

            var sb = new StringBuilder(cleaned.Length + 8);
            for (int i = 0; i < cleaned.Length; i++)
            {
                char c = cleaned[i];
                if (i > 0 && char.IsUpper(c) && char.IsLower(cleaned[i - 1]))
                    sb.Append(' ');

                if (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] == ' ')
                    continue;

                sb.Append(c);
            }

            return sb.ToString().Trim();
        }

        private void ApplyCurtainAlpha(float alpha)
        {
            if (curtainImage == null)
                return;

            float clamped = Mathf.Clamp01(alpha);
            curtainImage.color = new Color(CurtainDeepIndigo.r, CurtainDeepIndigo.g, CurtainDeepIndigo.b, clamped);
            curtainImage.enabled = clamped > 0.001f;
        }

        private static Sprite GetOrCreateFrameSprite()
        {
            if (cachedFrameSprite != null)
                return cachedFrameSprite;

            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgAreaPlaqueFrameTex"
            };

            Color darkBorder = new Color(0.03f, 0.04f, 0.07f, 0.96f);
            Color innerBevel = new Color(0.45f, 0.35f, 0.19f, 0.95f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool edge0 = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    bool edge1 = x == 1 || y == 1 || x == size - 2 || y == size - 2;
                    bool edge2 = x == 2 || y == 2 || x == size - 3 || y == size - 3;

                    Color px;
                    if (edge0)
                        px = darkBorder;
                    else if (edge1)
                        px = PlaqueBrassRim;
                    else if (edge2)
                        px = innerBevel;
                    else
                        px = PlaqueIronFill;

                    // Corner rivets
                    if ((x == 2 || x == size - 3) && (y == 2 || y == size - 3))
                        px = PlaqueBrassRim;

                    tex.SetPixel(x, y, px);
                }
            }

            tex.Apply(false, false);
            cachedFrameSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                16f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(4, 4, 4, 4));
            return cachedFrameSprite;
        }

        private static Sprite GetOrCreateCrestSprite()
        {
            if (cachedCrestSprite != null)
                return cachedCrestSprite;

            const int width = 32;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgAreaPlaqueCrestTex"
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color brassBright = new Color(0.95f, 0.83f, 0.48f, 1f);
            Color brassMid = PlaqueBrassRim;
            Color brassShadow = new Color(0.42f, 0.31f, 0.14f, 0.95f);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    tex.SetPixel(x, y, clear);
            }

            int midY = height / 2;
            int midX = width / 2;

            // Horizontal tapered brass rule
            for (int x = 2; x < width - 2; x++)
            {
                int dist = Mathf.Abs(x - midX);
                Color lineCol = dist <= 6 ? brassBright : brassMid;
                tex.SetPixel(x, midY, lineCol);
                if (dist > 3 && dist < 13)
                    tex.SetPixel(x, midY - 1, brassShadow);
            }

            // Center pixel diamond emblem
            for (int dy = -2; dy <= 2; dy++)
            {
                int span = 2 - Mathf.Abs(dy);
                for (int dx = -span; dx <= span; dx++)
                {
                    int px = midX + dx;
                    int py = midY + dy;
                    bool isCore = dx == 0 && dy == 0;
                    tex.SetPixel(px, py, isCore ? PlaqueIvoryInk : brassBright);
                }
            }

            tex.Apply(false, false);
            cachedCrestSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                16f);
            return cachedCrestSprite;
        }
    }
}
