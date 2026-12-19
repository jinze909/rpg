using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live 2D pixel-art water surface glint streaks and shoreline foam ripples for exploration scenes.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), scoped strictly to exploration scenes
    /// (PartyMovement2D != null) so Title/Entry smoke frames remain completely untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveWaterShorelineShimmerAndRippleOverhaul : MonoBehaviour
    {
        public const string ShimmerContainerName = "RpgLiveWaterShimmerPool";
        public const int DefaultGlintsPerZone = 6;
        private const float ScanIntervalSeconds = 0.5f;

        private static readonly string[] WaterNameTokens =
        {
            "Water",
            "TidePool",
            "SeaSurface",
            "Pond",
            "Stream",
            "River",
            "Canal",
            "Lagoon",
        };

        private static RpgLiveWaterShorelineShimmerAndRippleOverhaul activeInstance;
        private static Texture2D cachedGlintTexture;
        private static Sprite cachedGlintSprite;
        private static Texture2D cachedFoamTexture;
        private static Sprite cachedFoamSprite;

        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedGlintTexture = null;
            cachedGlintSprite = null;
            cachedFoamTexture = null;
            cachedFoamSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveWaterShorelineShimmerAndRippleOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveWaterShorelineShimmerAndRippleOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedGlintSprite);
            DestroyUnityObject(ref cachedGlintTexture);
            DestroyUnityObject(ref cachedFoamSprite);
            DestroyUnityObject(ref cachedFoamTexture);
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
            BindActiveWaterZones();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindActiveWaterZones();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;

            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            BindActiveWaterZones();
        }

        public static int BindActiveWaterZones()
        {
            // The Bootstrap title host also carries a PartyMovement2D; the
            // title menu is not exploration, so attach no water glints there.
            if (RpgTitleEntrance.AnyTitleMenuVisible || FindFirstObjectByType<PartyMovement2D>() == null)
                return 0;

            int attached = 0;
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (!IsWaterSurfaceRenderer(r))
                    continue;

                if (AttachShimmerPool(r.transform, r.bounds, r.sortingLayerID, r.sortingOrder + 1))
                    attached++;
            }

            return attached;
        }

        public static bool IsWaterSurfaceRenderer(Renderer renderer)
        {
            if (renderer == null || !IsWaterSurfaceName(renderer.gameObject.name) ||
                renderer.GetComponentInParent<RpgLiveWaterShimmerZoneAnimator>(true) != null)
                return false;

            Vector3 size = renderer.bounds.size;
            return size.x >= 1.5f && size.y >= 1.0f;
        }

        public static bool IsWaterSurfaceName(string objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName))
                return false;

            for (int i = 0; i < WaterNameTokens.Length; i++)
            {
                if (objectName.IndexOf(WaterNameTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        public static bool AttachShimmerPool(
            Transform waterRoot,
            Bounds worldBounds,
            int sortingLayerId = 0,
            int sortingOrder = 2,
            int glintCount = DefaultGlintsPerZone)
        {
            if (waterRoot == null || waterRoot.Find(ShimmerContainerName) != null ||
                waterRoot.GetComponentInParent<RpgLiveWaterShimmerZoneAnimator>(true) != null)
                return false;

            int safeCount = Mathf.Clamp(glintCount, 1, 16);
            var container = new GameObject(ShimmerContainerName);
            container.transform.SetParent(waterRoot, false);

            var animator = container.AddComponent<RpgLiveWaterShimmerZoneAnimator>();
            animator.Initialize(
                worldBounds,
                sortingLayerId,
                sortingOrder,
                safeCount,
                GetOrCreateGlintSprite(),
                GetOrCreateFoamSprite());
            return true;
        }

        private static Sprite GetOrCreateGlintSprite()
        {
            if (cachedGlintSprite != null && cachedGlintTexture != null)
                return cachedGlintSprite;

            const int w = 16;
            const int h = 3;
            cachedGlintTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWaterGlintStreakTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(0.86f, 0.96f, 1.00f, 0.92f);
            Color edge = new Color(0.56f, 0.84f, 0.96f, 0.55f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                    cachedGlintTexture.SetPixel(x, y, clear);
            }

            for (int x = 1; x < w - 1; x++)
            {
                bool isCenter = x >= 4 && x <= w - 5;
                cachedGlintTexture.SetPixel(x, 1, isCenter ? core : edge);
            }

            cachedGlintTexture.SetPixel(6, 2, edge);
            cachedGlintTexture.SetPixel(7, 2, core);
            cachedGlintTexture.SetPixel(8, 2, edge);

            cachedGlintTexture.Apply(false, false);
            cachedGlintSprite = Sprite.Create(cachedGlintTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedGlintSprite;
        }

        private static Sprite GetOrCreateFoamSprite()
        {
            if (cachedFoamSprite != null && cachedFoamTexture != null)
                return cachedFoamSprite;

            const int w = 14;
            const int h = 4;
            cachedFoamTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWaterShoreFoamTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color foamBright = new Color(0.94f, 0.98f, 1.00f, 0.88f);
            Color foamSoft = new Color(0.68f, 0.89f, 0.97f, 0.52f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                    cachedFoamTexture.SetPixel(x, y, clear);
            }

            for (int x = 2; x < w - 2; x++)
            {
                int crestY = (x % 4 == 1 || x % 4 == 2) ? 2 : 1;
                cachedFoamTexture.SetPixel(x, crestY, foamBright);
                cachedFoamTexture.SetPixel(x, crestY - 1, foamSoft);
            }

            cachedFoamTexture.Apply(false, false);
            cachedFoamSprite = Sprite.Create(cachedFoamTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedFoamSprite;
        }
    }

    /// <summary>
    /// Animates pooled pixel-art water glints and shoreline foam ripples within a water zone's bounds.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveWaterShimmerZoneAnimator : MonoBehaviour
    {
        private sealed class ShimmerParticle
        {
            public SpriteRenderer Renderer;
            public Vector3 AnchorWorldPos;
            public float Phase;
            public float Speed;
            public float DriftAmplitudeX;
            public bool IsFoam;
        }

        private readonly List<ShimmerParticle> particles = new List<ShimmerParticle>();
        private float elapsed;

        public int ParticleCount => particles.Count;

        internal void Initialize(
            Bounds worldBounds,
            int sortingLayerId,
            int sortingOrder,
            int count,
            Sprite glintSprite,
            Sprite foamSprite)
        {
            particles.Clear();

            float minX = worldBounds.min.x + 0.5f;
            float maxX = Mathf.Max(minX, worldBounds.max.x - 0.5f);
            float minY = worldBounds.min.y + 0.35f;
            float maxY = Mathf.Max(minY, worldBounds.max.y - 0.35f);

            for (int i = 0; i < count; i++)
            {
                float fracX = count > 1 ? (float)i / (count - 1) : 0.5f;
                float fracY = ((i * 37) % 100) / 100f;
                bool isFoam = i % 3 == 0;

                Vector3 worldPos = new Vector3(
                    Mathf.Lerp(minX, maxX, fracX),
                    isFoam ? Mathf.Lerp(maxY - 0.35f, maxY, fracY) : Mathf.Lerp(minY, maxY, fracY),
                    worldBounds.center.z);

                var go = new GameObject(isFoam ? "ShoreFoam_" + i : "WaterGlint_" + i, typeof(SpriteRenderer));
                go.transform.SetParent(transform, false);
                go.transform.position = worldPos;

                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = isFoam ? foamSprite : glintSprite;
                sr.sortingLayerID = sortingLayerId;
                sr.sortingOrder = sortingOrder;

                particles.Add(new ShimmerParticle
                {
                    Renderer = sr,
                    AnchorWorldPos = worldPos,
                    Phase = i * 1.13f,
                    Speed = isFoam ? 1.85f : 2.60f,
                    DriftAmplitudeX = isFoam ? 0.14f : 0.22f,
                    IsFoam = isFoam,
                });
            }

            StepWaterEffects(0f);
        }

        private void Update()
        {
            if (particles.Count == 0)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepWaterEffects(dt);
        }

        public void StepWaterEffects(float deltaTime)
        {
            if (deltaTime > 0f)
                elapsed += deltaTime;

            for (int i = 0; i < particles.Count; i++)
            {
                ShimmerParticle p = particles[i];
                if (p.Renderer == null)
                    continue;

                float phaseTime = elapsed * p.Speed + p.Phase;
                float alpha = EvaluateQuantizedSparkleAlpha(phaseTime);
                float driftX = Mathf.Sin(phaseTime * 0.65f) * p.DriftAmplitudeX;
                float snappedX = Mathf.Round(driftX * 16f) / 16f;

                p.Renderer.transform.position = new Vector3(
                    p.AnchorWorldPos.x + snappedX,
                    p.AnchorWorldPos.y,
                    p.AnchorWorldPos.z);

                Color c = Color.white;
                c.a = p.IsFoam ? alpha * 0.78f : alpha * 0.85f;
                p.Renderer.color = c;
            }
        }

        public static float EvaluateQuantizedSparkleAlpha(float phaseRadians)
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(phaseRadians);
            float stepped = Mathf.Round(wave * 4f) * 0.25f;
            return 0.15f + stepped * 0.85f;
        }
    }
}
