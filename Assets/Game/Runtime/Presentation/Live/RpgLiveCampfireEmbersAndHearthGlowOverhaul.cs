using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live 2D pixel-art rising campfire/brazier embers and pulsing warm hearth glow for exploration scenes.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), scoped strictly to exploration scenes
    /// (PartyMovement2D != null) so Title/Entry/Bootstrap smoke frames remain completely untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCampfireEmbersAndHearthGlowOverhaul : MonoBehaviour
    {
        public const string EmberContainerName = "RpgLiveCampfireEmberPool";
        public const int DefaultEmbersPerHearth = 7;
        private const float ScanIntervalSeconds = 0.5f;

        private static readonly string[] HearthNameTokens =
        {
            "Campfire",
            "Brazier",
            "Hearth",
            "Bonfire",
            "Torch",
            "Firepit",
            "Furnace",
            "Stove",
            "Kiln",
        };

        private static RpgLiveCampfireEmbersAndHearthGlowOverhaul activeInstance;
        private static Texture2D cachedEmberTexture;
        private static Sprite cachedEmberSprite;
        private static Texture2D cachedGlowTexture;
        private static Sprite cachedGlowSprite;

        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedEmberTexture = null;
            cachedEmberSprite = null;
            cachedGlowTexture = null;
            cachedGlowSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveCampfireEmbersAndHearthGlowOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveCampfireEmbersAndHearthGlowOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedEmberSprite);
            DestroyUnityObject(ref cachedEmberTexture);
            DestroyUnityObject(ref cachedGlowSprite);
            DestroyUnityObject(ref cachedGlowTexture);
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
            BindActiveHearths();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindActiveHearths();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;

            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            BindActiveHearths();
        }

        public static int BindActiveHearths()
        {
            // Bootstrap also holds a PartyMovement2D, so "a mover exists" is
            // not enough: never kindle embers while the title menu is shown.
            if (RpgTitleEntrance.AnyTitleMenuVisible || FindFirstObjectByType<PartyMovement2D>() == null)
                return 0;

            int attached = 0;
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (!IsHearthLightSourceRenderer(r))
                    continue;

                if (AttachEmberPool(r.transform, r.bounds, r.sortingLayerID, r.sortingOrder + 1))
                    attached++;
            }

            return attached;
        }

        public static bool IsHearthLightSourceRenderer(Renderer renderer)
        {
            // A disabled renderer is not a lit fire: dormant pooled VFX (for
            // example the DontDestroyOnLoad tavern hearth glow at the world
            // origin) must not grow a permanent ember pool and glow.
            if (renderer == null || !renderer.enabled || !IsHearthLightSourceName(renderer.gameObject.name) ||
                renderer.GetComponentInParent<RpgLiveCampfireEmberZoneAnimator>(true) != null)
                return false;

            return true;
        }

        public static bool IsHearthLightSourceName(string objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName))
                return false;

            for (int i = 0; i < HearthNameTokens.Length; i++)
            {
                if (objectName.IndexOf(HearthNameTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        public static bool AttachEmberPool(
            Transform hearthRoot,
            Bounds worldBounds,
            int sortingLayerId = 0,
            int sortingOrder = 4,
            int emberCount = DefaultEmbersPerHearth)
        {
            if (hearthRoot == null || hearthRoot.Find(EmberContainerName) != null ||
                hearthRoot.GetComponentInParent<RpgLiveCampfireEmberZoneAnimator>(true) != null)
                return false;

            int safeCount = Mathf.Clamp(emberCount, 2, 14);
            var container = new GameObject(EmberContainerName);
            container.transform.SetParent(hearthRoot, false);

            var animator = container.AddComponent<RpgLiveCampfireEmberZoneAnimator>();
            animator.Initialize(
                worldBounds,
                sortingLayerId,
                sortingOrder,
                safeCount,
                GetOrCreateEmberSprite(),
                GetOrCreateGlowSprite());
            return true;
        }

        private static Sprite GetOrCreateEmberSprite()
        {
            if (cachedEmberSprite != null && cachedEmberTexture != null)
                return cachedEmberSprite;

            const int size = 3;
            cachedEmberTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCampfireEmberPixelTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color hotCore = new Color(1.00f, 0.96f, 0.78f, 1.00f);
            Color warmEdge = new Color(1.00f, 0.76f, 0.36f, 0.75f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                    cachedEmberTexture.SetPixel(x, y, clear);
            }

            cachedEmberTexture.SetPixel(1, 1, hotCore);
            cachedEmberTexture.SetPixel(1, 2, warmEdge);
            cachedEmberTexture.SetPixel(0, 1, warmEdge);
            cachedEmberTexture.SetPixel(2, 1, warmEdge);
            cachedEmberTexture.SetPixel(1, 0, warmEdge);

            cachedEmberTexture.Apply(false, false);
            cachedEmberSprite = Sprite.Create(cachedEmberTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedEmberSprite;
        }

        private static Sprite GetOrCreateGlowSprite()
        {
            if (cachedGlowSprite != null && cachedGlowTexture != null)
                return cachedGlowSprite;

            const int size = 16;
            cachedGlowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCampfireHearthGlowTex",
            };

            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color pixel;
                    if (dist <= 0.35f)
                        pixel = new Color(1.00f, 0.86f, 0.45f, 0.52f);
                    else if (dist <= 0.65f)
                        pixel = new Color(0.98f, 0.56f, 0.22f, 0.30f);
                    else if (dist <= 0.95f)
                        pixel = new Color(0.84f, 0.34f, 0.14f, 0.14f);
                    else
                        pixel = new Color(0f, 0f, 0f, 0f);

                    cachedGlowTexture.SetPixel(x, y, pixel);
                }
            }

            cachedGlowTexture.Apply(false, false);
            cachedGlowSprite = Sprite.Create(cachedGlowTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedGlowSprite;
        }
    }

    /// <summary>
    /// Animates pooled rising pixel-art embers and a quantized warm hearth glow halo around a fire source.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCampfireEmberZoneAnimator : MonoBehaviour
    {
        private sealed class EmberParticle
        {
            public SpriteRenderer Renderer;
            public Vector3 BaseLocalPos;
            public float PhaseOffset;
            public float CycleDuration;
            public float RiseHeight;
            public float SwayAmplitude;
            public float SwayFrequency;
        }

        private readonly List<EmberParticle> embers = new List<EmberParticle>();
        private SpriteRenderer hearthGlowRenderer;
        private Vector3 glowAnchorLocalPos;
        private float elapsed;

        public int EmberCount => embers.Count;
        public bool HasHearthGlow => hearthGlowRenderer != null;

        internal void Initialize(
            Bounds worldBounds,
            int sortingLayerId,
            int sortingOrder,
            int count,
            Sprite emberSprite,
            Sprite glowSprite)
        {
            embers.Clear();

            Vector3 baseCenter = new Vector3(
                worldBounds.center.x,
                worldBounds.center.y + Mathf.Max(0.06f, worldBounds.extents.y * 0.25f),
                worldBounds.center.z);
            glowAnchorLocalPos = transform.InverseTransformPoint(worldBounds.center);

            var glowGo = new GameObject("HearthWarmGlow", typeof(SpriteRenderer));
            glowGo.transform.SetParent(transform, false);
            glowGo.transform.position = transform.TransformPoint(glowAnchorLocalPos);
            glowGo.transform.localScale = new Vector3(1.75f, 1.35f, 1f);
            hearthGlowRenderer = glowGo.GetComponent<SpriteRenderer>();
            hearthGlowRenderer.sprite = glowSprite;
            hearthGlowRenderer.sortingLayerID = sortingLayerId;
            hearthGlowRenderer.sortingOrder = sortingOrder - 1;

            float spreadX = Mathf.Clamp(worldBounds.extents.x * 0.55f, 0.14f, 0.42f);
            for (int i = 0; i < count; i++)
            {
                float frac = count > 1 ? (float)i / (count - 1) : 0.5f;
                float offsetX = Mathf.Lerp(-spreadX, spreadX, frac);
                Vector3 spawnPos = new Vector3(baseCenter.x + offsetX, baseCenter.y, baseCenter.z);

                var go = new GameObject("CampfireEmber_" + i, typeof(SpriteRenderer));
                go.transform.SetParent(transform, false);
                go.transform.position = spawnPos;

                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = emberSprite;
                sr.sortingLayerID = sortingLayerId;
                sr.sortingOrder = sortingOrder;

                embers.Add(new EmberParticle
                {
                    Renderer = sr,
                    BaseLocalPos = transform.InverseTransformPoint(spawnPos),
                    PhaseOffset = frac,
                    CycleDuration = 1.45f + (i % 3) * 0.35f,
                    RiseHeight = 0.85f + (i % 4) * 0.22f,
                    SwayAmplitude = 0.12f + (i % 2) * 0.06f,
                    SwayFrequency = 2.8f + (i % 3) * 0.6f,
                });
            }

            StepEmbers(0f);
        }

        private void Update()
        {
            if (embers.Count == 0 && hearthGlowRenderer == null)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepEmbers(dt);
        }

        public void StepEmbers(float deltaTime)
        {
            if (deltaTime > 0f)
                elapsed += deltaTime;

            if (hearthGlowRenderer != null)
            {
                float pulseWave = 0.5f + 0.5f * Mathf.Sin(elapsed * 3.4f);
                float steppedPulse = Mathf.Round(pulseWave * 4f) * 0.25f;
                Color glowColor = Color.white;
                glowColor.a = 0.36f + steppedPulse * 0.32f;
                hearthGlowRenderer.color = glowColor;
                hearthGlowRenderer.transform.position = transform.TransformPoint(glowAnchorLocalPos);
            }

            for (int i = 0; i < embers.Count; i++)
            {
                EmberParticle e = embers[i];
                if (e.Renderer == null)
                    continue;

                float t = Mathf.Repeat(elapsed / e.CycleDuration + e.PhaseOffset, 1f);
                float riseY = t * e.RiseHeight;
                float swayX = Mathf.Sin((t * e.SwayFrequency + e.PhaseOffset * 6.28f)) * e.SwayAmplitude;

                float snappedX = Mathf.Round(swayX * 16f) / 16f;
                float snappedY = Mathf.Round(riseY * 16f) / 16f;

                // Keep the authored anchor attached to its hearth. Rise and sway
                // remain in world units so scaling a prop does not scale the animation.
                Vector3 baseWorldPos = transform.TransformPoint(e.BaseLocalPos);
                e.Renderer.transform.position = new Vector3(
                    baseWorldPos.x + snappedX,
                    baseWorldPos.y + snappedY,
                    baseWorldPos.z);

                e.Renderer.color = EvaluateEmberColor(t);
            }
        }

        public static Color EvaluateEmberColor(float normalizedLife)
        {
            float t = Mathf.Clamp01(normalizedLife);
            Color gold = new Color(1.00f, 0.92f, 0.52f, 1f);
            Color orange = new Color(0.98f, 0.54f, 0.18f, 1f);
            Color crimson = new Color(0.76f, 0.22f, 0.14f, 1f);

            Color rgb = t < 0.5f
                ? Color.Lerp(gold, orange, t * 2f)
                : Color.Lerp(orange, crimson, (t - 0.5f) * 2f);

            float rawAlpha = t < 0.15f
                ? t / 0.15f
                : 1f - Mathf.Clamp01((t - 0.55f) / 0.45f);
            float quantizedAlpha = Mathf.Round(rawAlpha * 4f) * 0.25f;
            rgb.a = Mathf.Clamp01(quantizedAlpha);
            return rgb;
        }
    }
}
