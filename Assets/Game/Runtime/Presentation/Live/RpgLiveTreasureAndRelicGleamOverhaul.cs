using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live 2D pixel-art antique-gold 4-point starburst gleam for chests, supply caches, shrines, and relics.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), scoped strictly to exploration scenes
    /// (PartyMovement2D != null) so Title/Entry/Bootstrap smoke frames remain completely untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveTreasureAndRelicGleamOverhaul : MonoBehaviour
    {
        public const string GleamNodeName = "RpgLiveTreasureGleam";
        private const float ScanIntervalSeconds = 0.5f;

        private static readonly string[] RelicNameTokens =
        {
            "Chest",
            "Cache",
            "Crate",
            "Lockbox",
            "Relic",
            "Shrine",
            "Supply",
            "Trove",
            "Coffer",
        };

        private static RpgLiveTreasureAndRelicGleamOverhaul activeInstance;
        private static Texture2D cachedStarTexture;
        private static Sprite cachedStarSprite;

        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedStarTexture = null;
            cachedStarSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveTreasureAndRelicGleamOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveTreasureAndRelicGleamOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedStarSprite);
            DestroyUnityObject(ref cachedStarTexture);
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
            BindActiveRelics();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindActiveRelics();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;

            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            BindActiveRelics();
        }

        public static int BindActiveRelics()
        {
            // The Bootstrap title host also carries a PartyMovement2D; the
            // title menu is not exploration, so attach no gleams there.
            if (RpgTitleEntrance.AnyTitleMenuVisible || FindFirstObjectByType<PartyMovement2D>() == null)
                return 0;

            int attached = 0;
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (!IsRelicGleamRenderer(r))
                    continue;

                if (AttachGleam(r.transform, r.bounds, r.sortingLayerID, r.sortingOrder + 2))
                    attached++;
            }

            return attached;
        }

        public static bool IsRelicGleamRenderer(Renderer renderer)
        {
            // A disabled renderer (such as a dormant effect pool sprite named
            // "...Shrine...") is not a visible relic and must not gleam.
            if (renderer == null || !renderer.enabled || !IsRelicGleamName(renderer.gameObject.name) ||
                renderer.GetComponentInParent<RpgLiveTreasureGleamAnimator>(true) != null)
                return false;

            return true;
        }

        public static bool IsRelicGleamName(string objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName))
                return false;

            for (int i = 0; i < RelicNameTokens.Length; i++)
            {
                if (objectName.IndexOf(RelicNameTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        public static bool AttachGleam(
            Transform relicRoot,
            Bounds worldBounds,
            int sortingLayerId = 0,
            int sortingOrder = 6)
        {
            if (relicRoot == null || relicRoot.Find(GleamNodeName) != null ||
                relicRoot.GetComponentInParent<RpgLiveTreasureGleamAnimator>(true) != null)
                return false;

            var node = new GameObject(GleamNodeName, typeof(SpriteRenderer));
            node.transform.SetParent(relicRoot, false);

            var sr = node.GetComponent<SpriteRenderer>();
            sr.sprite = GetOrCreateStarSprite();
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = sortingOrder;

            Vector3 anchor = new Vector3(
                Mathf.Round((worldBounds.center.x + Mathf.Clamp(worldBounds.extents.x * 0.45f, 0.12f, 0.35f)) * 16f) / 16f,
                Mathf.Round((worldBounds.center.y + Mathf.Clamp(worldBounds.extents.y * 0.45f, 0.12f, 0.35f)) * 16f) / 16f,
                worldBounds.center.z);

            var animator = node.AddComponent<RpgLiveTreasureGleamAnimator>();
            animator.Initialize(sr, anchor, ComputeAnchorPhase(anchor));
            return true;
        }

        public static float ComputeAnchorPhase(Vector2 position)
        {
            // Seed from the same 16 PPU grid as the rendered anchor, not
            // Unity's obsolete session-local instance identifiers.
            int x = Mathf.RoundToInt(position.x * 16f);
            int y = Mathf.RoundToInt(position.y * 16f);
            int index = unchecked((x * 31) ^ y) & 15;
            return index * 0.16f;
        }

        private static Sprite GetOrCreateStarSprite()
        {
            if (cachedStarSprite != null && cachedStarTexture != null)
                return cachedStarSprite;

            const int size = 7;
            cachedStarTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgTreasureGleamStarTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color ivoryCore = new Color(1.00f, 0.99f, 0.88f, 1.00f);
            Color goldMid = new Color(1.00f, 0.85f, 0.40f, 0.92f);
            Color amberTip = new Color(0.95f, 0.64f, 0.22f, 0.65f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                    cachedStarTexture.SetPixel(x, y, clear);
            }

            cachedStarTexture.SetPixel(3, 3, ivoryCore);
            cachedStarTexture.SetPixel(3, 4, goldMid);
            cachedStarTexture.SetPixel(3, 2, goldMid);
            cachedStarTexture.SetPixel(2, 3, goldMid);
            cachedStarTexture.SetPixel(4, 3, goldMid);

            cachedStarTexture.SetPixel(3, 5, goldMid);
            cachedStarTexture.SetPixel(3, 1, goldMid);
            cachedStarTexture.SetPixel(1, 3, goldMid);
            cachedStarTexture.SetPixel(5, 3, goldMid);

            cachedStarTexture.SetPixel(3, 6, amberTip);
            cachedStarTexture.SetPixel(3, 0, amberTip);
            cachedStarTexture.SetPixel(0, 3, amberTip);
            cachedStarTexture.SetPixel(6, 3, amberTip);

            cachedStarTexture.SetPixel(2, 2, amberTip);
            cachedStarTexture.SetPixel(4, 2, amberTip);
            cachedStarTexture.SetPixel(2, 4, amberTip);
            cachedStarTexture.SetPixel(4, 4, amberTip);

            cachedStarTexture.Apply(false, false);
            cachedStarSprite = Sprite.Create(cachedStarTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedStarSprite;
        }
    }

    /// <summary>
    /// Animates a periodic, 4-step quantized 4-point starburst glint on a treasure or lore relic.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveTreasureGleamAnimator : MonoBehaviour
    {
        public const float CycleDurationSeconds = 2.8f;
        public const float FlashWindowSeconds = 0.52f;

        private SpriteRenderer starRenderer;
        private Vector3 anchorWorldPos;
        private float elapsed;

        internal void Initialize(SpriteRenderer renderer, Vector3 worldPos, float initialPhaseOffset)
        {
            starRenderer = renderer;
            anchorWorldPos = worldPos;
            elapsed = initialPhaseOffset;
            StepGleam(0f);
        }

        private void Update()
        {
            if (starRenderer == null)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepGleam(dt);
        }

        public void StepGleam(float deltaTime)
        {
            if (starRenderer == null)
                return;

            if (deltaTime > 0f)
                elapsed += deltaTime;

            float cycleTime = Mathf.Repeat(elapsed, CycleDurationSeconds);
            float intensity = EvaluateFlashIntensity(cycleTime);

            starRenderer.transform.position = anchorWorldPos;
            float scale = 0.75f + intensity * 0.45f;
            starRenderer.transform.localScale = new Vector3(scale, scale, 1f);

            Color c = Color.white;
            c.a = intensity;
            starRenderer.color = c;
            starRenderer.enabled = intensity > 0.01f;
        }

        public static float EvaluateFlashIntensity(float cycleTimeSeconds)
        {
            if (cycleTimeSeconds < 0f || cycleTimeSeconds > FlashWindowSeconds)
                return 0f;

            float half = FlashWindowSeconds * 0.5f;
            float normalized = 1f - Mathf.Abs(cycleTimeSeconds - half) / half;
            return Mathf.Round(Mathf.Clamp01(normalized) * 4f) * 0.25f;
        }
    }
}
