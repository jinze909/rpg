using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live runtime pixel-art UI skinner that upgrades flat solid-color UGUI
    /// buttons and panel cards (title screen, dialogue choices, pause/settings,
    /// and HUD windows) into crafted 9-slice wrought-iron and antique-brass
    /// pixel-art RPG frames with animated hover/focus highlights.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveUiArtSkinOverhaul : MonoBehaviour
    {
        public const string ButtonRimName = "RpgUiBrassRimOverlay";
        public const string PanelFrameName = "RpgUiPanelFrameOverlay";
        public const string FocusGlowName = "RpgUiFocusGlowRim";
        public const string FocusCursorName = "RpgUiFocusCursor";
        private const float ScanIntervalSeconds = 0.15f;

        private static RpgLiveUiArtSkinOverhaul instance;
        private static Texture2D buttonFillTex;
        private static Texture2D buttonRimTex;
        private static Texture2D panelFillTex;
        private static Texture2D panelRimTex;
        private static Texture2D focusRimTex;
        private static Texture2D cursorTex;

        private static Sprite buttonFillSprite;
        private static Sprite buttonRimSprite;
        private static Sprite panelFillSprite;
        private static Sprite panelRimSprite;
        private static Sprite focusRimSprite;
        private static Sprite cursorSprite;

        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            buttonFillSprite = null;
            buttonRimSprite = null;
            panelFillSprite = null;
            panelRimSprite = null;
            focusRimSprite = null;
            cursorSprite = null;
            buttonFillTex = null;
            buttonRimTex = null;
            panelFillTex = null;
            panelRimTex = null;
            focusRimTex = null;
            cursorTex = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;

            var host = new GameObject("RpgLiveUiArtSkinOverhaul");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<RpgLiveUiArtSkinOverhaul>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SkinActiveSceneUi();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;
            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            SkinActiveSceneUi();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SkinActiveSceneUi();
        }

        /// <summary>
        /// Scans all active/inactive UGUI buttons and panel cards in loaded scenes
        /// and applies crafted 9-slice pixel-art frames without altering button
        /// geometry, raycast behavior, or ColorTint state.
        /// </summary>
        public static int SkinActiveSceneUi()
        {
            EnsureSprites();
            return SkinUi(
                FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None),
                FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        }

        internal static void SkinHierarchy(Transform root)
        {
            SkinUi(root.GetComponentsInChildren<Button>(true), root.GetComponentsInChildren<Image>(true));
        }

        private static int SkinUi(Button[] buttons, Image[] images)
        {
            int skinned = 0;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (SkinButton(buttons[i]))
                    skinned++;
            }

            for (int i = 0; i < images.Length; i++)
            {
                if (SkinPanelImage(images[i]))
                    skinned++;
            }

            return skinned;
        }

        public static bool SkinButton(Button button)
        {
            if (button == null || IsExcludedHierarchy(button.transform))
                return false;

            if (!(button.targetGraphic is Image image))
                return false;

            EnsureSprites();
            bool modified = false;

            if (image.sprite == null)
            {
                image.sprite = buttonFillSprite;
                image.type = Image.Type.Sliced;
                image.fillCenter = true;
                modified = true;
            }

            if (button.transform.Find(ButtonRimName) == null)
            {
                Image rim = CreateStretchedOverlay(button.transform, ButtonRimName, buttonRimSprite);
                rim.color = Color.white;
                modified = true;
            }

            var ornament = button.GetComponent<RpgLiveButtonFocusOrnament>();
            if (ornament == null)
            {
                ornament = button.gameObject.AddComponent<RpgLiveButtonFocusOrnament>();
                ornament.Configure(button, focusRimSprite, cursorSprite);
                modified = true;
            }

            return modified;
        }

        // Tiny controls with a directional icon can keep the focus border
        // without placing a second arrow on top of the label.
        internal static void UseRimOnlyFocus(Button button)
        {
            if (button == null)
                return;

            SkinButton(button);
            var ornament = button.GetComponent<RpgLiveButtonFocusOrnament>();
            if (ornament != null)
                ornament.UseRimOnly();
        }

        public static bool SkinPanelImage(Image image)
        {
            if (!IsSkinnablePanel(image))
                return false;

            EnsureSprites();
            image.sprite = panelFillSprite;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;

            if (image.transform.Find(PanelFrameName) == null)
            {
                Image frame = CreateStretchedOverlay(image.transform, PanelFrameName, panelRimSprite);
                frame.color = new Color(1f, 1f, 1f, Mathf.Clamp01(image.color.a + 0.15f));
            }

            return true;
        }

        private static bool IsSkinnablePanel(Image image)
        {
            if (image == null || image.sprite != null || image.color.a <= 0.08f)
                return false;
            if (image.GetComponent<Button>() != null || image.GetComponent<Mask>() != null)
                return false;
            if (IsExcludedHierarchy(image.transform))
                return false;

            RectTransform rect = image.rectTransform;
            bool fullStretch =
                rect.anchorMin == Vector2.zero &&
                rect.anchorMax == Vector2.one &&
                rect.offsetMin.sqrMagnitude < 4f &&
                rect.offsetMax.sqrMagnitude < 4f;
            if (fullStretch)
                return false;

            float w = Mathf.Max(rect.rect.width, rect.sizeDelta.x);
            float h = Mathf.Max(rect.rect.height, rect.sizeDelta.y);
            if (w < 64f || h < 40f)
                return false;

            string n = image.gameObject.name;
            return ContainsIgnoreCase(n, "panel") ||
                   ContainsIgnoreCase(n, "card") ||
                   ContainsIgnoreCase(n, "paper") ||
                   ContainsIgnoreCase(n, "menu") ||
                   ContainsIgnoreCase(n, "frame") ||
                   ContainsIgnoreCase(n, "box") ||
                   ContainsIgnoreCase(n, "window") ||
                   ContainsIgnoreCase(n, "sheet") ||
                   ContainsIgnoreCase(n, "summary") ||
                   ContainsIgnoreCase(n, "board") ||
                   ContainsIgnoreCase(n, "modal");
        }

        private static bool IsExcludedHierarchy(Transform current)
        {
            while (current != null)
            {
                string n = current.name;
                if (ContainsIgnoreCase(n, "backdrop") ||
                    ContainsIgnoreCase(n, "Director") ||
                    ContainsIgnoreCase(n, "RpgUi"))
                    return true;
                current = current.parent;
            }

            return false;
        }

        private static bool ContainsIgnoreCase(string source, string token)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static Image CreateStretchedOverlay(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.raycastTarget = false;
            return image;
        }

        internal static Sprite FocusArrow
        {
            get
            {
                EnsureSprites();
                return cursorSprite;
            }
        }

        internal static void EnsureSprites()
        {
            if (buttonFillSprite != null && buttonRimSprite != null &&
                panelFillSprite != null && panelRimSprite != null &&
                focusRimSprite != null && cursorSprite != null)
                return;

            // 50 PPU on a 100-reference-PPU canvas renders each sprite pixel as a
            // crisp 2x2 pixel-art block with a compact 8px visual 9-slice border.
            const float ppu = 50f;
            var border4 = new Vector4(4f, 4f, 4f, 4f);

            buttonFillTex = CreateBeveledFillTexture("RpgUiButtonFillTex", 20, true);
            buttonRimTex = CreateBrassRimTexture("RpgUiButtonRimTex", 20, false);
            panelFillTex = CreateBeveledFillTexture("RpgUiPanelFillTex", 20, false);
            panelRimTex = CreateBrassRimTexture("RpgUiPanelRimTex", 20, true);
            focusRimTex = CreateFocusGlowRimTexture("RpgUiFocusRimTex", 20);
            cursorTex = CreateDiamondCursorTexture("RpgUiFocusCursorTex");

            buttonFillSprite = Sprite.Create(buttonFillTex, new Rect(0, 0, 20, 20), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border4);
            buttonRimSprite = Sprite.Create(buttonRimTex, new Rect(0, 0, 20, 20), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border4);
            panelFillSprite = Sprite.Create(panelFillTex, new Rect(0, 0, 20, 20), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border4);
            panelRimSprite = Sprite.Create(panelRimTex, new Rect(0, 0, 20, 20), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border4);
            focusRimSprite = Sprite.Create(focusRimTex, new Rect(0, 0, 20, 20), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border4);
            cursorSprite = Sprite.Create(cursorTex, new Rect(0, 0, 7, 7), new Vector2(0.5f, 0.5f), ppu);
        }

        private static Texture2D CreateBeveledFillTexture(string texName, int size, bool strongerBevel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = texName,
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < size; y++)
            {
                float verticalT = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    bool cornerCut = (x == 0 || x == size - 1) && (y == 0 || y == size - 1);
                    if (cornerCut)
                    {
                        tex.SetPixel(x, y, clear);
                        continue;
                    }

                    // Subtle vertical tonal ramp + fine woven dither so panels and
                    // buttons never look like flat solid rectangles.
                    float shade = strongerBevel
                        ? Mathf.Lerp(0.80f, 1.00f, verticalT)
                        : Mathf.Lerp(0.86f, 0.99f, verticalT);
                    bool dither = ((x + y) & 1) == 0;
                    shade += dither ? 0.015f : -0.015f;

                    bool topBevel = y == size - 3 && x >= 2 && x <= size - 3;
                    bool bottomShadow = y == 2 && x >= 2 && x <= size - 3;
                    if (topBevel)
                        shade = Mathf.Min(1f, shade + (strongerBevel ? 0.14f : 0.08f));
                    else if (bottomShadow)
                        shade = Mathf.Max(0.62f, shade - (strongerBevel ? 0.16f : 0.10f));

                    tex.SetPixel(x, y, new Color(shade, shade, shade, 1f));
                }
            }

            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D CreateBrassRimTexture(string texName, int size, bool ornatePanel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = texName,
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color ironOuter = new Color(0.09f, 0.08f, 0.09f, 0.96f);
            Color brassLight = new Color(0.84f, 0.67f, 0.36f, 0.95f);
            Color brassMid = new Color(0.66f, 0.49f, 0.25f, 0.92f);
            Color brassDark = new Color(0.42f, 0.30f, 0.16f, 0.92f);
            Color rivetGold = new Color(0.98f, 0.87f, 0.56f, 1.00f);
            Color innerShadow = new Color(0.05f, 0.05f, 0.07f, 0.38f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool cornerCut = (x == 0 || x == size - 1) && (y == 0 || y == size - 1);
                    if (cornerCut)
                    {
                        tex.SetPixel(x, y, clear);
                        continue;
                    }

                    bool isOuterEdge = x == 0 || x == size - 1 || y == 0 || y == size - 1;
                    bool isCornerChamfer = (x == 1 || x == size - 2) && (y == 1 || y == size - 2);
                    bool isBrassRing = x == 1 || x == size - 2 || y == 1 || y == size - 2;
                    bool isRivet = (x == 2 || x == size - 3) && (y == 2 || y == size - 3);
                    bool isInnerShadow = x == 2 || x == size - 3 || y == 2 || y == size - 3;

                    if (isOuterEdge || isCornerChamfer)
                    {
                        tex.SetPixel(x, y, ironOuter);
                    }
                    else if (isBrassRing)
                    {
                        bool litSide = y == size - 2 || x == 1;
                        tex.SetPixel(x, y, litSide ? brassLight : (ornatePanel ? brassMid : brassDark));
                    }
                    else if (isRivet)
                    {
                        tex.SetPixel(x, y, rivetGold);
                    }
                    else if (isInnerShadow)
                    {
                        tex.SetPixel(x, y, innerShadow);
                    }
                    else
                    {
                        tex.SetPixel(x, y, clear);
                    }
                }
            }

            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D CreateFocusGlowRimTexture(string texName, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = texName,
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color goldBright = new Color(1.00f, 0.88f, 0.48f, 0.95f);
            Color goldSoft = new Color(1.00f, 0.76f, 0.30f, 0.42f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool innerBorder = (x == 1 || x == size - 2 || y == 1 || y == size - 2) &&
                                       !((x == 1 || x == size - 2) && (y == 1 || y == size - 2));
                    bool haloBorder = (x == 2 || x == size - 3 || y == 2 || y == size - 3) &&
                                      x >= 2 && x <= size - 3 && y >= 2 && y <= size - 3;

                    if (innerBorder)
                        tex.SetPixel(x, y, goldBright);
                    else if (haloBorder)
                        tex.SetPixel(x, y, goldSoft);
                    else
                        tex.SetPixel(x, y, clear);
                }
            }

            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D CreateDiamondCursorTexture(string texName)
        {
            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = texName,
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color outline = new Color(0.14f, 0.09f, 0.05f, 0.95f);
            Color gold = new Color(1.00f, 0.86f, 0.44f, 1.00f);
            Color core = new Color(1.00f, 0.98f, 0.84f, 1.00f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dy = Mathf.Abs(y - 3);
                    // Right-pointing pixel chevron/arrow pointer
                    if (x >= 1 && x <= 5 - dy)
                    {
                        bool isEdge = x == 1 || x == 5 - dy;
                        bool isCenter = x == 2 && dy <= 1;
                        tex.SetPixel(x, y, isEdge ? outline : (isCenter ? core : gold));
                    }
                    else
                    {
                        tex.SetPixel(x, y, clear);
                    }
                }
            }

            tex.Apply(false, false);
            return tex;
        }
    }

    /// <summary>
    /// Attached to live skinned buttons to render a non-blocking golden focus
    /// border and gently bobbing pixel chevron pointer when hovered or selected.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveButtonFocusOrnament : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private Button targetButton;
        private Image focusRim;
        private Image focusCursor;
        private bool hovered;
        private bool selected;
        private bool showCursor = true;

        public bool IsHighlighted => (hovered || selected) && targetButton != null && targetButton.IsInteractable();

        /// <summary>
        /// Computes cursor size, resting x-offset, and horizontal bob amplitude
        /// for a button's current rect. Standard desktop buttons (~36-48pt tall)
        /// keep the original 12pt cursor, while tall portrait phone buttons
        /// (72-134pt tall on 960x2400) scale proportionally without crowding narrow labels.
        /// </summary>
        public static void ComputeCursorMetrics(
            Rect buttonRect,
            out float size,
            out float baseX,
            out float bobAmplitude)
        {
            float height = buttonRect.height;
            float width = buttonRect.width;
            float targetSize = height > 0f
                ? Mathf.Clamp(Mathf.Round(height * 0.27f), 12f, 34f)
                : 12f;
            if (width > 0f)
            {
                float maxForWidth = Mathf.Max(12f, Mathf.Floor(width * 0.14f));
                if (targetSize > maxForWidth)
                    targetSize = maxForWidth;
            }

            size = targetSize;
            float scale = size / 12f;
            baseX = Mathf.Round(11f * scale);
            bobAmplitude = Mathf.Round(2f * scale);
        }

        internal void Configure(Button button, Sprite focusRimSprite, Sprite cursorSprite)
        {
            targetButton = button;

            Transform existingRim = transform.Find(RpgLiveUiArtSkinOverhaul.FocusGlowName);
            focusRim = existingRim != null
                ? existingRim.GetComponent<Image>()
                : RpgLiveUiArtSkinOverhaul.CreateStretchedOverlay(transform, RpgLiveUiArtSkinOverhaul.FocusGlowName, focusRimSprite);

            Transform existingCursor = transform.Find(RpgLiveUiArtSkinOverhaul.FocusCursorName);
            if (existingCursor != null)
            {
                focusCursor = existingCursor.GetComponent<Image>();
            }
            else
            {
                var cursorGo = new GameObject(RpgLiveUiArtSkinOverhaul.FocusCursorName, typeof(RectTransform), typeof(Image));
                cursorGo.transform.SetParent(transform, false);
                var rect = cursorGo.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);

                var buttonRect = targetButton != null ? targetButton.transform as RectTransform : null;
                ComputeCursorMetrics(buttonRect != null ? buttonRect.rect : default,
                    out float cursorSize, out float baseX, out _);
                rect.sizeDelta = new Vector2(cursorSize, cursorSize);
                rect.anchoredPosition = new Vector2(baseX, 0f);

                focusCursor = cursorGo.GetComponent<Image>();
                focusCursor.sprite = cursorSprite;
                focusCursor.preserveAspect = true;
                focusCursor.raycastTarget = false;
            }

            ApplyVisual(0f);
        }

        internal void UseRimOnly()
        {
            showCursor = false;
            ApplyVisual(Time.unscaledTime);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            ApplyVisual(Time.unscaledTime);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            ApplyVisual(Time.unscaledTime);
        }

        public void OnSelect(BaseEventData eventData)
        {
            selected = true;
            ApplyVisual(Time.unscaledTime);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            selected = false;
            ApplyVisual(Time.unscaledTime);
        }

        private void Update()
        {
            if (targetButton == null)
                return;

            EventSystem es = EventSystem.current;
            if (es != null)
                selected = es.currentSelectedGameObject == gameObject;

            ApplyVisual(Time.unscaledTime);
        }

        internal void ApplyVisual(float unscaledTime)
        {
            bool active = IsHighlighted;
            if (focusRim != null)
            {
                if (focusRim.enabled != active)
                    focusRim.enabled = active;
                if (active)
                {
                    float pulse = 0.78f + 0.22f * Mathf.Sin(unscaledTime * 5.2f);
                    focusRim.color = new Color(1f, 1f, 1f, pulse);
                }
            }

            if (focusCursor != null)
            {
                bool cursorActive = active && showCursor;
                if (focusCursor.enabled != cursorActive)
                    focusCursor.enabled = cursorActive;
                if (cursorActive)
                {
                    var buttonRect = targetButton != null ? targetButton.transform as RectTransform : null;
                    ComputeCursorMetrics(buttonRect != null ? buttonRect.rect : default,
                        out float cursorSize, out float baseX, out float bobAmplitude);
                    RectTransform cursorRect = focusCursor.rectTransform;
                    Vector2 desiredSize = new Vector2(cursorSize, cursorSize);
                    if (cursorRect.sizeDelta != desiredSize)
                        cursorRect.sizeDelta = desiredSize;
                    float bob = Mathf.Round(bobAmplitude * Mathf.Sin(unscaledTime * 6.5f));
                    cursorRect.anchoredPosition = new Vector2(baseX + bob, 0f);
                }
            }
        }
    }
}
