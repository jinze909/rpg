using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum RpgLiveAtmosphereMood
    {
        HarborNightDusk = 0,
        MineCampAmber = 1,
        LinchaoTwilight = 2,
    }

    /// <summary>
    /// Live runtime Title Screen emblem flourish and in-game exploration
    /// atmospheric corner vignette enhancer (pure UGUI, zero IMGUI).
    /// Frames the Title Screen logo with a crisp drop shadow and pixel-art
    /// brass crest divider, and applies a subtle stepped-pixel corner vignette
    /// only during live world exploration (hidden on the Title Screen).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul : MonoBehaviour
    {
        public const string TitleCrestName = "RpgLiveTitleCrestFlourish";
        public const string VignetteCanvasName = "RpgLiveExplorationVignetteCanvas";
        public const int VignetteSortingOrder = 5;
        private const float ScanIntervalSeconds = 0.25f;

        private static RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul instance;
        private static Texture2D crestTexture;
        private static Sprite crestSprite;
        private static Texture2D vignetteTexture;

        private GameObject vignetteRoot;
        private Canvas vignetteCanvas;
        private RawImage vignetteImage;
        private float nextScanTime;

        public Canvas VignetteCanvas => vignetteCanvas;
        public bool IsVignetteVisible => vignetteRoot != null && vignetteRoot.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            crestSprite = null;
            crestTexture = null;
            vignetteTexture = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;

            var host = new GameObject("RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul>();
        }

        private void OnEnable()
        {
            EnsureVignetteOverlay();
            SceneManager.sceneLoaded += HandleSceneLoaded;
            RefreshLiveVisuals();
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

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RefreshLiveVisuals();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;
            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            RefreshLiveVisuals();
        }

        private void RefreshLiveVisuals()
        {
            EnhanceActiveTitleHeadings();

            // Bootstrap's title entrance carries a PartyMovement2D; the title is
            // not exploration, so keep the vignette off while a title menu shows.
            bool exploringWorld = !RpgTitleEntrance.AnyTitleMenuVisible &&
                FindFirstObjectByType<PartyMovement2D>() != null;
            RpgLiveAtmosphereMood mood = ResolveMood(SceneManager.GetActiveScene().name);
            SetExplorationVignetteState(exploringWorld, mood);
        }

        public void EnsureVignetteOverlay()
        {
            if (vignetteRoot != null)
                return;

            EnsureTextures();

            vignetteRoot = new GameObject(VignetteCanvasName, typeof(RectTransform));
            vignetteRoot.transform.SetParent(transform, false);

            var rootRect = vignetteRoot.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            vignetteCanvas = vignetteRoot.AddComponent<Canvas>();
            vignetteCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            vignetteCanvas.sortingOrder = VignetteSortingOrder;
            vignetteCanvas.pixelPerfect = true;

            var imgGo = new GameObject("ExplorationVignetteLayer", typeof(RectTransform), typeof(RawImage));
            imgGo.transform.SetParent(vignetteRoot.transform, false);
            var imgRect = imgGo.GetComponent<RectTransform>();
            imgRect.anchorMin = Vector2.zero;
            imgRect.anchorMax = Vector2.one;
            imgRect.offsetMin = Vector2.zero;
            imgRect.offsetMax = Vector2.zero;

            vignetteImage = imgGo.GetComponent<RawImage>();
            vignetteImage.texture = vignetteTexture;
            vignetteImage.raycastTarget = false;
            vignetteImage.color = GetMoodTint(RpgLiveAtmosphereMood.HarborNightDusk);

            vignetteRoot.SetActive(false);
        }

        public void SetExplorationVignetteState(bool active, RpgLiveAtmosphereMood mood)
        {
            EnsureVignetteOverlay();
            if (vignetteImage != null)
                vignetteImage.color = GetMoodTint(mood);
            if (vignetteRoot != null && vignetteRoot.activeSelf != active)
                vignetteRoot.SetActive(active);
        }

        public static int EnhanceActiveTitleHeadings()
        {
            int enhanced = 0;
            Text[] labels = FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < labels.Length; i++)
            {
                if (IsTitleLogoHeading(labels[i]) && EnhanceTitleHeading(labels[i]))
                    enhanced++;
            }

            return enhanced;
        }

        public static bool IsTitleLogoHeading(Text label)
        {
            if (label == null || label.GetComponentInParent<Button>() != null)
                return false;
            string n = label.gameObject.name;
            if (string.IsNullOrEmpty(n))
                return false;
            return n.IndexOf("title", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   n.IndexOf("sub", StringComparison.OrdinalIgnoreCase) < 0 &&
                   n.IndexOf("button", StringComparison.OrdinalIgnoreCase) < 0 &&
                   label.fontSize >= 24;
        }

        public static bool EnhanceTitleHeading(Text heading)
        {
            if (heading == null || heading.transform.Find(TitleCrestName) != null)
                return false;

            EnsureTextures();

            if (heading.GetComponent<Shadow>() == null)
            {
                var shadow = heading.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.05f, 0.04f, 0.06f, 0.88f);
                shadow.effectDistance = new Vector2(2f, -2f);
            }

            if (heading.GetComponent<Outline>() == null)
            {
                var outline = heading.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.10f, 0.08f, 0.07f, 0.70f);
                outline.effectDistance = new Vector2(1f, -1f);
            }

            var crestGo = new GameObject(TitleCrestName, typeof(RectTransform), typeof(Image));
            crestGo.transform.SetParent(heading.transform, false);

            var rect = crestGo.GetComponent<RectTransform>();
            // The subtitle owns the area under the heading on every entry layout.
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(120f, 12f);
            rect.anchoredPosition = new Vector2(0f, 9f);

            var image = crestGo.GetComponent<Image>();
            image.sprite = crestSprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.color = Color.white;

            return true;
        }

        public static RpgLiveAtmosphereMood ResolveMood(string sceneName)
        {
            if (!string.IsNullOrEmpty(sceneName))
            {
                if (sceneName.IndexOf("Mine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("RedSalt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("Camp", StringComparison.OrdinalIgnoreCase) >= 0)
                    return RpgLiveAtmosphereMood.MineCampAmber;

                if (sceneName.IndexOf("Linchao", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("Square", StringComparison.OrdinalIgnoreCase) >= 0)
                    return RpgLiveAtmosphereMood.LinchaoTwilight;
            }

            return RpgLiveAtmosphereMood.HarborNightDusk;
        }

        private static Color GetMoodTint(RpgLiveAtmosphereMood mood)
        {
            switch (mood)
            {
                case RpgLiveAtmosphereMood.MineCampAmber:
                    return new Color(0.16f, 0.10f, 0.07f, 0.32f);
                case RpgLiveAtmosphereMood.LinchaoTwilight:
                    return new Color(0.08f, 0.10f, 0.18f, 0.30f);
                default:
                    return new Color(0.05f, 0.08f, 0.15f, 0.34f);
            }
        }

        private static void EnsureTextures()
        {
            if (crestSprite == null || crestTexture == null)
            {
                crestTexture = CreateTitleCrestTexture();
                crestSprite = Sprite.Create(crestTexture, new Rect(0, 0, crestTexture.width, crestTexture.height),
                    new Vector2(0.5f, 0.5f), 16f);
            }

            if (vignetteTexture == null)
                vignetteTexture = CreateSteppedVignetteTexture();
        }

        private static Texture2D CreateTitleCrestTexture()
        {
            const int width = 48;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveTitleCrestTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color iron = new Color(0.12f, 0.09f, 0.08f, 0.90f);
            Color brass = new Color(0.84f, 0.67f, 0.36f, 0.96f);
            Color gold = new Color(0.99f, 0.90f, 0.60f, 1.00f);

            int midX = width / 2;
            int midY = height / 2;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int dx = Mathf.Abs(x - midX);
                    int dy = Mathf.Abs(y - midY);
                    int diamond = dx + dy;

                    if (diamond <= 1)
                    {
                        tex.SetPixel(x, y, gold);
                    }
                    else if (diamond == 2)
                    {
                        tex.SetPixel(x, y, brass);
                    }
                    else if (diamond == 3)
                    {
                        tex.SetPixel(x, y, iron);
                    }
                    else if (y == midY && dx <= 21)
                    {
                        float fade = dx > 16 ? 0.55f : 1.0f;
                        tex.SetPixel(x, y, new Color(brass.r, brass.g, brass.b, brass.a * fade));
                    }
                    else if (dy == 1 && (dx == 8 || dx == 15))
                    {
                        tex.SetPixel(x, y, gold);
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

        private static Texture2D CreateSteppedVignetteTexture()
        {
            const int width = 64;
            const int height = 36;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveExplorationVignetteTex",
            };

            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / cx;
                    float ny = (y - cy) / cy;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    // Keep the central 72% completely clear; stepped pixel bands at corners.
                    float alpha = r < 0.74f ? 0f
                        : (r < 0.92f ? 0.28f
                        : (r < 1.12f ? 0.62f : 1.00f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply(false, false);
            return tex;
        }
    }
}
