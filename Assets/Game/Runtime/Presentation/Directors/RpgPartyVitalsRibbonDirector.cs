using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Non-blocking pixel-art party vitals &amp; resonance HUD ribbon with trailing-damage
    /// ghost bar decay, low-HP heartbeat pulse, heal flash, and portrait-safe layout clamping.
    /// Stays inactive until real vitals are synced via SetVitals so it never displays placeholder
    /// stats or overlaps unrelated HUD elements during title or exploration smoke frames.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgPartyVitalsRibbonDirector : MonoBehaviour
    {
        private const int OverlaySortingOrder = 155;
        private const float DefaultPanelWidth = 228f;
        private const float CompactPanelWidth = 176f;
        private const float PanelHeight = 64f;
        private const float SafeMarginX = 14f;
        private const float SafeMarginY = 14f;
        private const float LowHpThreshold = 0.25f;
        private const float TrailHoldDuration = 0.24f;
        private const float TrailDecaySpeed = 0.55f;
        private const float HealFlashDuration = 0.42f;
        private const float FadeSpeed = 7.5f;
        private const float ContextPollInterval = 0.35f;

        private static readonly Color FrameBorderColor = new Color(0.84f, 0.72f, 0.46f, 0.94f);
        private static readonly Color FrameInnerColor = new Color(0.08f, 0.10f, 0.15f, 0.88f);
        private static readonly Color BarTrackColor = new Color(0.14f, 0.16f, 0.22f, 0.95f);
        private static readonly Color HpHealthyColor = new Color(0.84f, 0.28f, 0.30f, 1f);
        private static readonly Color HpLowPulseColor = new Color(1.00f, 0.46f, 0.38f, 1f);
        private static readonly Color HpHealFlashColor = new Color(0.46f, 0.94f, 0.68f, 1f);
        private static readonly Color HpTrailColor = new Color(0.96f, 0.78f, 0.34f, 0.95f);
        private static readonly Color ResonanceFillColor = new Color(0.28f, 0.74f, 0.86f, 1f);
        private static readonly Color HeaderTextColor = new Color(0.96f, 0.92f, 0.82f, 1f);
        private static readonly Color ValueTextColor = new Color(0.86f, 0.88f, 0.92f, 0.96f);

        private static readonly string[] HeartGlyph =
        {
            ".........",
            ".##...##.",
            "####.####",
            "#########",
            "#########",
            ".#######.",
            "..#####..",
            "...###...",
            "....#...."
        };

        private static readonly string[] BellGlyph =
        {
            "....#....",
            "...###...",
            "..#####..",
            "..#####..",
            "..#####..",
            ".#######.",
            "#########",
            "....#....",
            "...###..."
        };

        private static RpgPartyVitalsRibbonDirector instance;

        private Canvas overlayCanvas;
        private CanvasGroup rootGroup;
        private RectTransform panelRect;
        private Image borderImage;
        private Image heartIconImage;
        private Image bellIconImage;
        private Image hpTrailFillImage;
        private Image hpFillImage;
        private Image resonanceFillImage;
        private Text actorNameText;
        private Text hpValueText;
        private Text resonanceValueText;
        private Texture2D heartTexture;
        private Texture2D bellTexture;
        private Sprite heartSprite;
        private Sprite bellSprite;

        private bool hasExplicitVitals;
        private string customActorName = string.Empty;
        private int currentHp = 100;
        private int maxHp = 100;
        private int currentResonance = 40;
        private int maxResonance = 40;

        private float displayedHpRatio = 1f;
        private float trailingHpRatio = 1f;
        private float displayedResonanceRatio = 1f;
        private float trailHoldTimer;
        private float healFlashTimer;
        private float pulseClock;
        private float pollTimer;
        private float currentAlpha;
        private float lastViewportWidth = -1f;
        private float lastViewportHeight = -1f;
        private string lastLanguage = string.Empty;
        private bool isSubscribedToLocaleChanged;

        public Canvas OverlayCanvas => overlayCanvas;
        public RectTransform PanelRect => panelRect;
        public Texture2D HeartTexture => heartTexture;
        public Texture2D BellTexture => bellTexture;
        public float DisplayedHpRatio => displayedHpRatio;
        public float TrailingHpRatio => trailingHpRatio;
        public float DisplayedResonanceRatio => displayedResonanceRatio;
        public float CurrentAlpha => currentAlpha;
        public bool IsLowHpActive => maxHp > 0 && displayedHpRatio <= LowHpThreshold;
        public float HealFlashRemaining => healFlashTimer;
        public string ActorLabelText => actorNameText != null ? actorNameText.text : string.Empty;
        public string HpLabelText => hpValueText != null ? hpValueText.text : string.Empty;
        public string ResonanceLabelText => resonanceValueText != null ? resonanceValueText.text : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
        }

        public static RpgPartyVitalsRibbonDirector Instance
        {
            get
            {
                if (instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return instance;
            }
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || instance != null)
            {
                return;
            }

            RpgPartyVitalsRibbonDirector existing = FindFirstObjectByType<RpgPartyVitalsRibbonDirector>();
            if (existing != null)
            {
                instance = existing;
                return;
            }

            GameObject host = new GameObject("RpgPartyVitalsRibbonDirector");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<RpgPartyVitalsRibbonDirector>();
        }

        private void Awake()
        {
            if (instance != null && instance != this && Application.isPlaying)
            {
                Destroy(gameObject);
                return;
            }

            if (Application.isPlaying)
            {
                instance = this;
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }

            CleanupVisuals();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || (!hasExplicitVitals && currentAlpha <= 0.001f))
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            pollTimer -= dt;
            if (pollTimer <= 0f)
            {
                pollTimer = ContextPollInterval;
                if (hasExplicitVitals && !IsGameplayOrBattleActive())
                {
                    ClearOverride();
                }
            }

            AdvanceSimulation(dt, Screen.width, Screen.height);
        }

        /// <summary>
        /// Sets explicit party/hero vital values for live combat/exploration sync or deterministic tests.
        /// </summary>
        public void SetVitals(int hp, int hpMax, int resonance, int resonanceMax, string actorDisplayName = null)
        {
            EnsureVisuals();

            int safeMaxHp = Mathf.Max(1, hpMax);
            int safeHp = Mathf.Clamp(hp, 0, safeMaxHp);
            int safeMaxRes = Mathf.Max(1, resonanceMax);
            int safeRes = Mathf.Clamp(resonance, 0, safeMaxRes);

            float previousRatio = maxHp > 0 ? Mathf.Clamp01((float)currentHp / maxHp) : 1f;
            float nextRatio = Mathf.Clamp01((float)safeHp / safeMaxHp);

            if (hasExplicitVitals)
            {
                if (nextRatio < previousRatio - 0.001f)
                {
                    trailingHpRatio = Mathf.Max(trailingHpRatio, previousRatio);
                    trailHoldTimer = TrailHoldDuration;
                }
                else if (nextRatio > previousRatio + 0.001f)
                {
                    healFlashTimer = HealFlashDuration;
                    trailingHpRatio = Mathf.Max(trailingHpRatio, nextRatio);
                }
            }
            else
            {
                trailingHpRatio = nextRatio;
            }

            currentHp = safeHp;
            maxHp = safeMaxHp;
            currentResonance = safeRes;
            maxResonance = safeMaxRes;
            displayedHpRatio = nextRatio;
            displayedResonanceRatio = Mathf.Clamp01((float)safeRes / safeMaxRes);
            customActorName = string.IsNullOrWhiteSpace(actorDisplayName) ? string.Empty : actorDisplayName.Trim();
            hasExplicitVitals = true;
            pollTimer = ContextPollInterval;

            RefreshLocalizedLabels(force: true);
            ApplyBarVisuals();
        }

        /// <summary>
        /// Clears explicit vitals override and hides the ribbon cleanly.
        /// </summary>
        public void ClearOverride()
        {
            hasExplicitVitals = false;
            customActorName = string.Empty;
            trailHoldTimer = 0f;
            healFlashTimer = 0f;
            RefreshLocalizedLabels(force: true);
        }

        /// <summary>
        /// Advances animation state deterministically for runtime LateUpdate and EditMode tests.
        /// </summary>
        public void AdvanceSimulation(float deltaTime, float viewportWidth, float viewportHeight)
        {
            if (!hasExplicitVitals && overlayCanvas == null)
            {
                return;
            }

            EnsureVisuals();

            float dt = SanitizeFinite(deltaTime, 0f, 0f, 0.25f);
            float safeWidth = SanitizeFinite(viewportWidth, 1280f, 160f, 8192f);
            float safeHeight = SanitizeFinite(viewportHeight, 720f, 160f, 8192f);

            RefreshLocalizedLabels(force: false);
            ApplyLayout(safeWidth, safeHeight);

            bool shouldShow = hasExplicitVitals;
            float targetAlpha = shouldShow ? 1f : 0f;
            if (dt > 0f)
            {
                currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, dt * FadeSpeed);
            }
            else if (shouldShow && currentAlpha <= 0f)
            {
                currentAlpha = 1f;
            }

            if (overlayCanvas != null)
            {
                bool active = currentAlpha > 0.001f || shouldShow;
                if (overlayCanvas.gameObject.activeSelf != active)
                {
                    overlayCanvas.gameObject.SetActive(active);
                }
            }

            if (rootGroup != null)
            {
                rootGroup.alpha = currentAlpha;
            }

            if (trailHoldTimer > 0f)
            {
                trailHoldTimer = Mathf.Max(0f, trailHoldTimer - dt);
            }
            else if (trailingHpRatio > displayedHpRatio)
            {
                trailingHpRatio = Mathf.MoveTowards(trailingHpRatio, displayedHpRatio, dt * TrailDecaySpeed);
            }
            else
            {
                trailingHpRatio = displayedHpRatio;
            }

            if (healFlashTimer > 0f)
            {
                healFlashTimer = Mathf.Max(0f, healFlashTimer - dt);
            }

            pulseClock += dt;
            if (pulseClock > 1000f)
            {
                pulseClock -= 1000f;
            }

            ApplyBarVisuals();
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocaleChanged();
            hasExplicitVitals = false;
            currentAlpha = 0f;
            lastViewportWidth = -1f;
            lastViewportHeight = -1f;
            lastLanguage = string.Empty;

            if (overlayCanvas != null)
            {
                DestroyImmediateOrRuntime(overlayCanvas.gameObject);
                overlayCanvas = null;
            }

            rootGroup = null;
            panelRect = null;
            borderImage = null;
            heartIconImage = null;
            bellIconImage = null;
            hpTrailFillImage = null;
            hpFillImage = null;
            resonanceFillImage = null;
            actorNameText = null;
            hpValueText = null;
            resonanceValueText = null;

            DestroyAsset(ref heartSprite);
            DestroyAsset(ref bellSprite);
            DestroyAsset(ref heartTexture);
            DestroyAsset(ref bellTexture);
        }

        private static bool IsGameplayOrBattleActive()
        {
            if (RpgStageWorld.FindVisibleWorld() != null)
            {
                return true;
            }

            return RpgBattleActivity.AnyBattleInProgress();
        }

        private void EnsureVisuals()
        {
            if (overlayCanvas != null)
            {
                return;
            }

            GameObject canvasGo = new GameObject("RpgPartyVitalsRibbonCanvas");
            canvasGo.transform.SetParent(transform, false);

            overlayCanvas = canvasGo.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.overrideSorting = true;
            overlayCanvas.sortingOrder = OverlaySortingOrder;
            overlayCanvas.pixelPerfect = true;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            rootGroup = canvasGo.AddComponent<CanvasGroup>();
            rootGroup.alpha = currentAlpha;
            rootGroup.interactable = false;
            rootGroup.blocksRaycasts = false;

            GameObject panelGo = new GameObject("VitalsRibbonPanel");
            panelGo.transform.SetParent(canvasGo.transform, false);
            panelRect = panelGo.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);

            borderImage = panelGo.AddComponent<Image>();
            borderImage.color = FrameBorderColor;
            borderImage.raycastTarget = false;

            GameObject innerGo = new GameObject("VitalsRibbonInner");
            innerGo.transform.SetParent(panelGo.transform, false);
            RectTransform innerRect = innerGo.AddComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(2f, 2f);
            innerRect.offsetMax = new Vector2(-2f, -2f);
            Image innerImage = innerGo.AddComponent<Image>();
            innerImage.color = FrameInnerColor;
            innerImage.raycastTarget = false;

            Font font = RpgUiLocalization.ResolveUiTextFont();

            actorNameText = CreateLabel(innerGo.transform, "ActorNameLabel", font, 12, FontStyle.Bold, HeaderTextColor, TextAnchor.MiddleLeft);
            SetRect(actorNameText.rectTransform, 10f, -6f, -10f, 16f, anchorTop: true);

            heartTexture = BuildGlyphTexture("HeartGlyphTex", HeartGlyph);
            heartSprite = Sprite.Create(heartTexture, new Rect(0f, 0f, heartTexture.width, heartTexture.height), new Vector2(0.5f, 0.5f), 9f);
            bellTexture = BuildGlyphTexture("BellGlyphTex", BellGlyph);
            bellSprite = Sprite.Create(bellTexture, new Rect(0f, 0f, bellTexture.width, bellTexture.height), new Vector2(0.5f, 0.5f), 9f);

            heartIconImage = CreateIcon(innerGo.transform, "HeartIcon", heartSprite, HpHealthyColor, new Vector2(10f, -28f));
            CreateBarRow(
                innerGo.transform,
                "HpBar",
                -28f,
                out hpTrailFillImage,
                out hpFillImage,
                includeTrail: true);
            hpValueText = CreateLabel(innerGo.transform, "HpValueLabel", font, 10, FontStyle.Normal, ValueTextColor, TextAnchor.MiddleRight);
            SetRect(hpValueText.rectTransform, 26f, -23f, -10f, 12f, anchorTop: true);

            bellIconImage = CreateIcon(innerGo.transform, "BellIcon", bellSprite, ResonanceFillColor, new Vector2(10f, -46f));
            CreateBarRow(
                innerGo.transform,
                "ResonanceBar",
                -46f,
                out _,
                out resonanceFillImage,
                includeTrail: false);
            resonanceValueText = CreateLabel(innerGo.transform, "ResonanceValueLabel", font, 10, FontStyle.Normal, ValueTextColor, TextAnchor.MiddleRight);
            SetRect(resonanceValueText.rectTransform, 26f, -41f, -10f, 12f, anchorTop: true);

            canvasGo.SetActive(false);
            SubscribeLocaleChanged();
        }

        private void ApplyLayout(float viewportWidth, float viewportHeight)
        {
            if (panelRect == null)
            {
                return;
            }

            if (Mathf.Approximately(viewportWidth, lastViewportWidth) &&
                Mathf.Approximately(viewportHeight, lastViewportHeight))
            {
                return;
            }

            lastViewportWidth = viewportWidth;
            lastViewportHeight = viewportHeight;

            bool isPortraitOrNarrow = viewportWidth < 480f;
            float maxAllowedWidth = Mathf.Max(136f, viewportWidth - (SafeMarginX * 2f));
            float desiredWidth = isPortraitOrNarrow ? CompactPanelWidth : DefaultPanelWidth;
            float clampedWidth = Mathf.Min(desiredWidth, maxAllowedWidth);

            panelRect.sizeDelta = new Vector2(clampedWidth, PanelHeight);
            panelRect.anchoredPosition = new Vector2(SafeMarginX, -SafeMarginY);
        }

        private void RefreshLocalizedLabels(bool force)
        {
            string currentLang = RpgUiLocalization.Language;
            if (!force && string.Equals(currentLang, lastLanguage, StringComparison.Ordinal))
            {
                return;
            }

            lastLanguage = currentLang;
            bool isChinese = string.Equals(currentLang, RpgUiLocalization.Chinese, StringComparison.OrdinalIgnoreCase);

            if (actorNameText != null)
            {
                actorNameText.text = string.IsNullOrEmpty(customActorName)
                    ? (isChinese ? "林潮" : "Lin Chao")
                    : customActorName;
            }

            if (hpValueText != null)
            {
                string hpPrefix = isChinese ? "生命" : "HP";
                hpValueText.text = $"{hpPrefix} {currentHp}/{maxHp}";
            }

            if (resonanceValueText != null)
            {
                string resPrefix = isChinese ? "共鸣" : "RES";
                resonanceValueText.text = $"{resPrefix} {currentResonance}/{maxResonance}";
            }
        }

        private void SubscribeLocaleChanged()
        {
            if (isSubscribedToLocaleChanged)
            {
                return;
            }

            RpgUiLocalization.Changed += HandleLocaleChanged;
            isSubscribedToLocaleChanged = true;
        }

        private void UnsubscribeLocaleChanged()
        {
            if (!isSubscribedToLocaleChanged)
            {
                return;
            }

            RpgUiLocalization.Changed -= HandleLocaleChanged;
            isSubscribedToLocaleChanged = false;
        }

        private void HandleLocaleChanged()
        {
            if (overlayCanvas == null)
            {
                return;
            }

            RefreshLocalizedLabels(force: true);
        }

        private void ApplyBarVisuals()
        {
            float hpRatio = SanitizeFinite(displayedHpRatio, 1f, 0f, 1f);
            float trailRatio = SanitizeFinite(trailingHpRatio, hpRatio, hpRatio, 1f);
            float resRatio = SanitizeFinite(displayedResonanceRatio, 1f, 0f, 1f);

            if (hpFillImage != null)
            {
                hpFillImage.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
            }

            if (hpTrailFillImage != null)
            {
                hpTrailFillImage.rectTransform.anchorMax = new Vector2(trailRatio, 1f);
                hpTrailFillImage.color = HpTrailColor;
            }

            if (resonanceFillImage != null)
            {
                resonanceFillImage.rectTransform.anchorMax = new Vector2(resRatio, 1f);
                resonanceFillImage.color = ResonanceFillColor;
            }

            Color activeHpColor = HpHealthyColor;
            float heartScale = 1f;

            if (healFlashTimer > 0f)
            {
                float flashWeight = Mathf.Clamp01(healFlashTimer / HealFlashDuration);
                activeHpColor = Color.Lerp(HpHealthyColor, HpHealFlashColor, flashWeight);
            }
            else if (IsLowHpActive)
            {
                float pulse = 0.5f + (0.5f * Mathf.Sin(pulseClock * 7.5f));
                activeHpColor = Color.Lerp(HpHealthyColor, HpLowPulseColor, pulse);
                heartScale = 1f + (0.14f * pulse);
            }

            if (hpFillImage != null)
            {
                hpFillImage.color = activeHpColor;
            }

            if (heartIconImage != null)
            {
                heartIconImage.color = activeHpColor;
                heartIconImage.rectTransform.localScale = new Vector3(heartScale, heartScale, 1f);
            }
        }

        private static void CreateBarRow(
            Transform parent,
            string namePrefix,
            float topOffset,
            out Image trailFill,
            out Image primaryFill,
            bool includeTrail)
        {
            GameObject trackGo = new GameObject(namePrefix + "Track");
            trackGo.transform.SetParent(parent, false);
            RectTransform trackRect = trackGo.AddComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0f, 1f);
            trackRect.anchorMax = new Vector2(1f, 1f);
            trackRect.pivot = new Vector2(0f, 1f);
            trackRect.offsetMin = new Vector2(26f, topOffset - 9f);
            trackRect.offsetMax = new Vector2(-10f, topOffset - 1f);

            Image trackImg = trackGo.AddComponent<Image>();
            trackImg.color = BarTrackColor;
            trackImg.raycastTarget = false;

            trailFill = null;
            if (includeTrail)
            {
                GameObject trailGo = new GameObject(namePrefix + "Trail");
                trailGo.transform.SetParent(trackGo.transform, false);
                RectTransform trailRect = trailGo.AddComponent<RectTransform>();
                trailRect.anchorMin = Vector2.zero;
                trailRect.anchorMax = Vector2.one;
                trailRect.offsetMin = Vector2.zero;
                trailRect.offsetMax = Vector2.zero;

                trailFill = trailGo.AddComponent<Image>();
                trailFill.color = HpTrailColor;
                trailFill.raycastTarget = false;
            }

            GameObject fillGo = new GameObject(namePrefix + "Fill");
            fillGo.transform.SetParent(trackGo.transform, false);
            RectTransform fillRect = fillGo.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;

            primaryFill = fillGo.AddComponent<Image>();
            primaryFill.raycastTarget = false;
        }

        private static Image CreateIcon(Transform parent, string name, Sprite sprite, Color tint, Vector2 topLeftPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(11f, 11f);
            rect.anchoredPosition = new Vector2(topLeftPos.x + 5.5f, topLeftPos.y - 4.5f);

            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static Text CreateLabel(
            Transform parent,
            string name,
            Font font,
            int fontSize,
            FontStyle style,
            Color color,
            TextAnchor alignment)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();

            Text text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static void SetRect(RectTransform rect, float left, float topOffset, float rightInset, float height, bool anchorTop)
        {
            rect.anchorMin = anchorTop ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
            rect.anchorMax = anchorTop ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = new Vector2(left, topOffset - height);
            rect.offsetMax = new Vector2(rightInset, topOffset);
        }

        private static Texture2D BuildGlyphTexture(string name, string[] rows)
        {
            int height = rows.Length;
            int width = rows[0].Length;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                string row = rows[height - 1 - y];
                for (int x = 0; x < width; x++)
                {
                    pixels[(y * width) + x] = row[x] == '#' ? Color.white : Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static float SanitizeFinite(float value, float fallback, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }

            return Mathf.Clamp(value, min, max);
        }

        private static void DestroyImmediateOrRuntime(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        private static void DestroyAsset<T>(ref T asset) where T : UnityEngine.Object
        {
            if (asset == null)
            {
                return;
            }

            DestroyImmediateOrRuntime(asset);
            asset = null;
        }
    }
}
