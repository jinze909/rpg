using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live 2D pixel-art floating harbor/river paper lanterns with shimmering quantized water reflections.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), scoped strictly to exploration scenes
    /// (PartyMovement2D != null) and automatically hidden during direct combat so Title/Entry/Combat
    /// smoke captures remain completely untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveHarborLanternFloatAndGlowOverhaul : MonoBehaviour
    {
        public const string LanternContainerName = "RpgLiveHarborLanternPool";
        public const int DefaultLanternsPerWaterZone = 3;
        private const float ScanIntervalSeconds = 0.5f;

        private static readonly string[] WaterLanternZoneTokens =
        {
            "River",
            "Canal",
            "HarborWater",
            "Lagoon",
            "Pond",
            "TidePool",
            "SeaSurface",
            "Stream",
        };

        private static RpgLiveHarborLanternFloatAndGlowOverhaul activeInstance;
        private static Texture2D cachedLanternTexture;
        private static Sprite cachedLanternSprite;
        private static Texture2D cachedReflectionTexture;
        private static Sprite cachedReflectionSprite;

        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedLanternTexture = null;
            cachedLanternSprite = null;
            cachedReflectionTexture = null;
            cachedReflectionSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveHarborLanternFloatAndGlowOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveHarborLanternFloatAndGlowOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedLanternSprite);
            DestroyUnityObject(ref cachedLanternTexture);
            DestroyUnityObject(ref cachedReflectionSprite);
            DestroyUnityObject(ref cachedReflectionTexture);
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
            BindActiveLanternZones();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindActiveLanternZones();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;

            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            BindActiveLanternZones();
        }

        public static int BindActiveLanternZones()
        {
            var mover = FindFirstObjectByType<PartyMovement2D>();
            Scene explorationScene = mover != null ? mover.gameObject.scene : default;
            var trial = mover != null ? FindFirstObjectByType<TrialFlowController>() : null;
            bool directBattleActive = trial != null && trial.gameObject.scene == explorationScene &&
                trial.DirectCombatStarted && !trial.DirectCombatComplete;
            // The Bootstrap title host also carries a PartyMovement2D; the
            // title menu is not exploration, so hide and attach no lanterns.
            bool titleMenuVisible = RpgTitleEntrance.AnyTitleMenuVisible;
            RefreshLanternVisibility(explorationScene, mover != null && !directBattleActive && !titleMenuVisible);

            if (mover == null || directBattleActive || titleMenuVisible)
                return 0;

            int attached = 0;
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r.gameObject.scene != explorationScene || !IsLanternWaterRenderer(r))
                    continue;

                if (AttachLanternPool(r.transform, r.bounds, r.sortingLayerID, r.sortingOrder + 2))
                    attached++;
            }

            return attached;
        }

        internal static void RefreshLanternVisibility(Scene explorationScene, bool exploring)
        {
            var existing = FindObjectsByType<RpgLiveHarborLanternZoneAnimator>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var zone in existing)
            {
                if (zone == null || zone.StageOwned)
                    continue;

                bool shouldShow = exploring && zone.gameObject.scene == explorationScene;
                if (zone.AreLanternsVisible != shouldShow)
                    zone.SetLanternsVisible(shouldShow);
            }
        }

        public static bool IsLanternWaterRenderer(Renderer renderer)
        {
            if (renderer == null || !IsLanternWaterZoneName(renderer.gameObject.name) ||
                renderer.GetComponentInParent<RpgLiveHarborLanternZoneAnimator>(true) != null)
                return false;

            Vector3 size = renderer.bounds.size;
            return size.x >= 2.0f && size.y >= 1.25f;
        }

        public static bool IsLanternWaterZoneName(string objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName))
                return false;

            for (int i = 0; i < WaterLanternZoneTokens.Length; i++)
            {
                if (objectName.IndexOf(WaterLanternZoneTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        public static bool AttachLanternPool(
            Transform waterRoot,
            Bounds worldBounds,
            int sortingLayerId = 0,
            int sortingOrder = 3,
            int lanternCount = DefaultLanternsPerWaterZone)
        {
            if (waterRoot == null || waterRoot.Find(LanternContainerName) != null ||
                waterRoot.GetComponentInParent<RpgLiveHarborLanternZoneAnimator>(true) != null)
                return false;

            int safeCount = Mathf.Clamp(lanternCount, 1, 6);
            var container = new GameObject(LanternContainerName);
            container.transform.SetParent(waterRoot, false);

            var animator = container.AddComponent<RpgLiveHarborLanternZoneAnimator>();
            animator.Initialize(
                worldBounds,
                sortingLayerId,
                sortingOrder,
                safeCount,
                GetOrCreateLanternSprite(),
                GetOrCreateReflectionSprite());
            return true;
        }

        private static Sprite GetOrCreateLanternSprite()
        {
            if (cachedLanternSprite != null && cachedLanternTexture != null)
                return cachedLanternSprite;

            const int w = 7;
            const int h = 9;
            cachedLanternTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgHarborRiverLanternTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color brass = new Color(0.32f, 0.22f, 0.14f, 1.00f);
            Color amberRim = new Color(0.96f, 0.62f, 0.22f, 0.96f);
            Color warmCore = new Color(1.00f, 0.92f, 0.64f, 1.00f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                    cachedLanternTexture.SetPixel(x, y, clear);
            }

            // Wooden float base & brass cap
            for (int x = 1; x <= 5; x++)
                cachedLanternTexture.SetPixel(x, 1, brass);
            for (int x = 2; x <= 4; x++)
                cachedLanternTexture.SetPixel(x, 7, brass);
            cachedLanternTexture.SetPixel(3, 8, brass);

            // Paper lantern body
            for (int y = 2; y <= 6; y++)
            {
                cachedLanternTexture.SetPixel(1, y, amberRim);
                cachedLanternTexture.SetPixel(5, y, amberRim);
                for (int x = 2; x <= 4; x++)
                    cachedLanternTexture.SetPixel(x, y, (y >= 3 && y <= 5) ? warmCore : amberRim);
            }

            cachedLanternTexture.Apply(false, false);
            cachedLanternSprite = Sprite.Create(cachedLanternTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedLanternSprite;
        }

        private static Sprite GetOrCreateReflectionSprite()
        {
            if (cachedReflectionSprite != null && cachedReflectionTexture != null)
                return cachedReflectionSprite;

            const int w = 9;
            const int h = 4;
            cachedReflectionTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgHarborLanternReflectionTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color brightRefl = new Color(1.00f, 0.84f, 0.44f, 0.68f);
            Color softRefl = new Color(0.96f, 0.58f, 0.20f, 0.36f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                    cachedReflectionTexture.SetPixel(x, y, clear);
            }

            for (int x = 1; x <= 7; x++)
                cachedReflectionTexture.SetPixel(x, 3, (x >= 3 && x <= 5) ? brightRefl : softRefl);
            for (int x = 2; x <= 6; x++)
                cachedReflectionTexture.SetPixel(x, 2, (x >= 3 && x <= 5) ? brightRefl : softRefl);
            for (int x = 3; x <= 5; x++)
                cachedReflectionTexture.SetPixel(x, 1, softRefl);

            cachedReflectionTexture.Apply(false, false);
            cachedReflectionSprite = Sprite.Create(cachedReflectionTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedReflectionSprite;
        }
    }

    /// <summary>
    /// Animates pooled floating pixel-art river lanterns and their quantized water reflections.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveHarborLanternZoneAnimator : MonoBehaviour
    {
        private sealed class LanternUnit
        {
            public SpriteRenderer LanternRenderer;
            public SpriteRenderer ReflectionRenderer;
            public Vector3 AnchorWorldPos;
            public float Phase;
            public float BobSpeed;
            public float DriftAmplitudeX;
        }

        private readonly List<LanternUnit> lanterns = new List<LanternUnit>();
        private bool visible = true;
        private float elapsed;

        // A real authored world owns this pool's visibility; its stage can
        // move or remain in Bootstrap without a PartyMovement2D component.
        internal bool StageOwned { get; set; }
        public int LanternCount => lanterns.Count;
        public bool AreLanternsVisible => visible && lanterns.Count > 0 &&
            lanterns[0].LanternRenderer != null && lanterns[0].LanternRenderer.enabled;

        internal void Initialize(
            Bounds worldBounds,
            int sortingLayerId,
            int sortingOrder,
            int count,
            Sprite lanternSprite,
            Sprite reflectionSprite)
        {
            lanterns.Clear();

            float minX = worldBounds.min.x + 0.65f;
            float maxX = Mathf.Max(minX, worldBounds.max.x - 0.65f);
            float minY = worldBounds.min.y + 0.45f;
            float maxY = Mathf.Max(minY, worldBounds.max.y - 0.45f);

            for (int i = 0; i < count; i++)
            {
                float fracX = count > 1 ? (float)i / (count - 1) : 0.5f;
                float fracY = 0.30f + ((i * 29) % 45) / 100f;
                Vector3 anchor = new Vector3(
                    Mathf.Lerp(minX, maxX, fracX),
                    Mathf.Lerp(minY, maxY, fracY),
                    worldBounds.center.z);

                var lanternGo = new GameObject("RiverLantern_" + i, typeof(SpriteRenderer));
                lanternGo.transform.SetParent(transform, false);
                var lanternSr = lanternGo.GetComponent<SpriteRenderer>();
                lanternSr.sprite = lanternSprite;
                lanternSr.sortingLayerID = sortingLayerId;
                lanternSr.sortingOrder = sortingOrder;

                var reflGo = new GameObject("RiverLanternReflection_" + i, typeof(SpriteRenderer));
                reflGo.transform.SetParent(transform, false);
                var reflSr = reflGo.GetComponent<SpriteRenderer>();
                reflSr.sprite = reflectionSprite;
                reflSr.sortingLayerID = sortingLayerId;
                reflSr.sortingOrder = sortingOrder - 1;

                lanterns.Add(new LanternUnit
                {
                    LanternRenderer = lanternSr,
                    ReflectionRenderer = reflSr,
                    AnchorWorldPos = anchor,
                    Phase = i * 1.47f,
                    BobSpeed = 1.65f + (i % 2) * 0.25f,
                    DriftAmplitudeX = 0.16f + (i % 3) * 0.04f,
                });
            }

            StepLanterns(0f);
        }

        public void SetLanternsVisible(bool isVisible)
        {
            visible = isVisible;
            for (int i = 0; i < lanterns.Count; i++)
            {
                if (lanterns[i].LanternRenderer != null)
                    lanterns[i].LanternRenderer.enabled = isVisible;
                if (lanterns[i].ReflectionRenderer != null)
                    lanterns[i].ReflectionRenderer.enabled = isVisible;
            }
        }

        private void Update()
        {
            if (!visible || lanterns.Count == 0)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepLanterns(dt);
        }

        public void StepLanterns(float deltaTime)
        {
            if (deltaTime > 0f)
                elapsed += deltaTime;

            for (int i = 0; i < lanterns.Count; i++)
            {
                LanternUnit u = lanterns[i];
                if (u.LanternRenderer == null || u.ReflectionRenderer == null)
                    continue;

                float phaseTime = elapsed * u.BobSpeed + u.Phase;
                float bobY = Mathf.Round(Mathf.Sin(phaseTime) * 0.09f * 16f) / 16f;
                float driftX = Mathf.Round(Mathf.Sin(phaseTime * 0.55f) * u.DriftAmplitudeX * 16f) / 16f;

                Vector3 pos = new Vector3(
                    u.AnchorWorldPos.x + driftX,
                    u.AnchorWorldPos.y + bobY,
                    u.AnchorWorldPos.z);

                u.LanternRenderer.transform.position = pos;
                u.ReflectionRenderer.transform.position = new Vector3(pos.x, pos.y - 0.375f, pos.z);

                float glow = EvaluateQuantizedFlickerAlpha(phaseTime * 1.4f);
                Color reflColor = Color.white;
                reflColor.a = glow;
                u.ReflectionRenderer.color = reflColor;
            }
        }

        public static float EvaluateQuantizedFlickerAlpha(float phaseRadians)
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(phaseRadians);
            float stepped = Mathf.Round(wave * 4f) * 0.25f;
            return 0.40f + stepped * 0.45f;
        }
    }
}
