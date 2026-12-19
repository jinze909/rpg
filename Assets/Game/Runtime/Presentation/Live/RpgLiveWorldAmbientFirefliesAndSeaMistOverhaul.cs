using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    public enum RpgLiveWorldAtmosphereBiome
    {
        HarborFireflyMist = 0,
        MineAmberMotes = 1,
        LinchaoEveningGlow = 2,
    }

    /// <summary>
    /// Live runtime world-space 2D pixel-art drifting fireflies/motes and gentle
    /// sea-mist wisps around the exploring hero (pure URP 2D SpriteRenderer,
    /// zero IMGUI). Automatically activates only when PartyMovement2D is present
    /// in an exploration scene and stays hidden on the Title Screen.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul : MonoBehaviour
    {
        public const int FireflyCount = 8;
        public const int MistWispCount = 3;
        public const int AmbientSortingOrder = 40;
        private const float ScanIntervalSeconds = 0.25f;

        private static RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul instance;
        private static Texture2D fireflyTexture;
        private static Texture2D mistTexture;
        private static Sprite fireflySprite;
        private static Sprite mistSprite;

        private GameObject poolRoot;
        private SpriteRenderer[] fireflies;
        private Vector2[] fireflyBaseOffsets;
        private SpriteRenderer[] mistWisps;
        private Vector2[] mistBaseOffsets;
        private float elapsed;
        private float nextScanTime;
        private RpgLiveWorldAtmosphereBiome activeBiome;
        private LinchaoSquareWorld townStage;

        public bool IsActive => poolRoot != null && poolRoot.activeSelf;
        public RpgLiveWorldAtmosphereBiome ActiveBiome => activeBiome;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            fireflySprite = null;
            mistSprite = null;
            fireflyTexture = null;
            mistTexture = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;

            var host = new GameObject("RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul>();
        }

        private void OnEnable()
        {
            EnsurePool();
            SceneManager.sceneLoaded += HandleSceneLoaded;
            RefreshActivation();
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
            RefreshActivation();
        }

        private void Update()
        {
            bool changedTownLight = townStage != null &&
                IsActive != (townStage.TimeOfDay != LinchaoTimeOfDay.Day);
            if (Time.unscaledTime >= nextScanTime || changedTownLight)
            {
                nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
                RefreshActivation();
            }

            if (!IsActive)
                return;

            if (townStage != null && (townStage.IsDisposed || townStage.WorldCamera == null ||
                !townStage.WorldCamera.isActiveAndEnabled || townStage.WorldCamera.cullingMask == 0))
            {
                RefreshActivation();
                if (!IsActive)
                    return;
            }
            Camera cam = townStage != null ? townStage.WorldCamera : Camera.main;
            Vector3 anchor = cam != null ? cam.transform.position : Vector3.zero;
            StepSimulation(Mathf.Min(Time.unscaledDeltaTime, 0.15f), new Vector2(anchor.x, anchor.y));
        }

        private void RefreshActivation()
        {
            // Linchao walks use an authored stage owner rather than PartyMovement2D.
            // Use that owner's camera and biome, not the suppressed Bootstrap camera.
            townStage = RpgStageWorld.FindVisibleWorld() as LinchaoSquareWorld;
            // The Bootstrap title host also carries a PartyMovement2D; never
            // drift fireflies or sea mist over the visible title menu.
            bool exploring = !RpgTitleEntrance.AnyTitleMenuVisible && (townStage != null
                ? townStage.TimeOfDay != LinchaoTimeOfDay.Day
                : FindFirstObjectByType<PartyMovement2D>() != null);
            RpgLiveWorldAtmosphereBiome biome = townStage != null
                ? RpgLiveWorldAtmosphereBiome.LinchaoEveningGlow
                : ResolveBiome(SceneManager.GetActiveScene().name);
            SetActiveState(exploring, biome);
        }

        public void EnsurePool()
        {
            if (poolRoot != null)
                return;

            EnsureSprites();

            poolRoot = new GameObject("RpgLiveWorldAmbientPool");
            poolRoot.transform.SetParent(transform, false);

            fireflies = new SpriteRenderer[FireflyCount];
            fireflyBaseOffsets = new[]
            {
                new Vector2(-5.4f, -2.1f),
                new Vector2(-3.8f, 1.9f),
                new Vector2(-1.6f, -2.8f),
                new Vector2(0.8f, 2.6f),
                new Vector2(2.7f, -1.7f),
                new Vector2(4.4f, 1.4f),
                new Vector2(-2.5f, 0.5f),
                new Vector2(5.2f, -0.6f),
            };

            for (int i = 0; i < FireflyCount; i++)
            {
                var go = new GameObject($"AmbientFirefly_{i}", typeof(SpriteRenderer));
                go.transform.SetParent(poolRoot.transform, false);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = fireflySprite;
                sr.sortingOrder = AmbientSortingOrder + 1;
                fireflies[i] = sr;
            }

            mistWisps = new SpriteRenderer[MistWispCount];
            mistBaseOffsets = new[]
            {
                new Vector2(-4.5f, -1.8f),
                new Vector2(0.4f, 0.9f),
                new Vector2(4.2f, -0.5f),
            };

            for (int i = 0; i < MistWispCount; i++)
            {
                var go = new GameObject($"AmbientSeaMist_{i}", typeof(SpriteRenderer));
                go.transform.SetParent(poolRoot.transform, false);
                go.transform.localScale = new Vector3(2.4f + i * 0.35f, 1.15f, 1f);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = mistSprite;
                sr.sortingOrder = AmbientSortingOrder;
                mistWisps[i] = sr;
            }

            poolRoot.SetActive(false);
        }

        public void SetActiveState(bool active, RpgLiveWorldAtmosphereBiome biome)
        {
            EnsurePool();
            activeBiome = biome;
            if (poolRoot != null && poolRoot.activeSelf != active)
                poolRoot.SetActive(active);
        }

        public void StepSimulation(float deltaTime, Vector2 worldCenter)
        {
            EnsurePool();
            if (deltaTime > 0f)
                elapsed += deltaTime;

            GetBiomePalette(activeBiome, out Color fireflyColor, out Color mistColor);

            for (int i = 0; i < fireflies.Length; i++)
            {
                SpriteRenderer sr = fireflies[i];
                if (sr == null)
                    continue;

                float phase = i * 1.37f;
                float dx = Mathf.Sin(elapsed * (0.75f + 0.11f * (i % 3)) + phase) * 0.85f;
                float dy = Mathf.Cos(elapsed * (0.95f + 0.13f * (i % 4)) + phase * 0.8f) * 0.55f;
                sr.transform.position = new Vector3(
                    worldCenter.x + fireflyBaseOffsets[i].x + dx,
                    worldCenter.y + fireflyBaseOffsets[i].y + dy,
                    0f);

                float glow = 0.40f + 0.60f * (0.5f + 0.5f * Mathf.Sin(elapsed * (2.1f + 0.3f * i) + phase));
                Color c = fireflyColor;
                c.a = Mathf.Clamp01(fireflyColor.a * glow);
                sr.color = c;
            }

            for (int i = 0; i < mistWisps.Length; i++)
            {
                SpriteRenderer sr = mistWisps[i];
                if (sr == null)
                    continue;

                float drift = Mathf.Repeat(mistBaseOffsets[i].x - elapsed * (0.28f + 0.08f * i) + 7f, 14f) - 7f;
                float bob = Mathf.Sin(elapsed * 0.45f + i * 2.1f) * 0.20f;
                sr.transform.position = new Vector3(
                    worldCenter.x + drift,
                    worldCenter.y + mistBaseOffsets[i].y + bob,
                    0f);

                float edgeFade = 1f - Mathf.Clamp01(Mathf.Abs(drift) / 7f);
                Color mc = mistColor;
                mc.a = Mathf.Clamp01(mistColor.a * (0.45f + 0.55f * edgeFade));
                sr.color = mc;
            }
        }

        public static RpgLiveWorldAtmosphereBiome ResolveBiome(string sceneName)
        {
            if (!string.IsNullOrEmpty(sceneName))
            {
                if (sceneName.IndexOf("Mine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("RedSalt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("Camp", StringComparison.OrdinalIgnoreCase) >= 0)
                    return RpgLiveWorldAtmosphereBiome.MineAmberMotes;

                if (sceneName.IndexOf("Linchao", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("Square", StringComparison.OrdinalIgnoreCase) >= 0)
                    return RpgLiveWorldAtmosphereBiome.LinchaoEveningGlow;
            }

            return RpgLiveWorldAtmosphereBiome.HarborFireflyMist;
        }

        private static void GetBiomePalette(
            RpgLiveWorldAtmosphereBiome biome,
            out Color firefly,
            out Color mist)
        {
            switch (biome)
            {
                case RpgLiveWorldAtmosphereBiome.MineAmberMotes:
                    firefly = new Color(1.00f, 0.72f, 0.34f, 0.85f);
                    mist = new Color(0.84f, 0.66f, 0.48f, 0.14f);
                    break;
                case RpgLiveWorldAtmosphereBiome.LinchaoEveningGlow:
                    firefly = new Color(1.00f, 0.88f, 0.56f, 0.88f);
                    mist = new Color(0.74f, 0.80f, 0.92f, 0.14f);
                    break;
                default:
                    firefly = new Color(0.92f, 0.98f, 0.64f, 0.88f);
                    mist = new Color(0.70f, 0.84f, 0.94f, 0.16f);
                    break;
            }
        }

        private static void EnsureSprites()
        {
            if (fireflySprite == null || fireflyTexture == null)
            {
                fireflyTexture = CreateFireflyTexture();
                fireflySprite = Sprite.Create(fireflyTexture, new Rect(0, 0, 5, 5),
                    new Vector2(0.5f, 0.5f), RpgCameraRig.PixelsPerUnit);
            }

            if (mistSprite == null || mistTexture == null)
            {
                mistTexture = CreateSeaMistTexture();
                mistSprite = Sprite.Create(mistTexture, new Rect(0, 0, 24, 8),
                    new Vector2(0.5f, 0.5f), RpgCameraRig.PixelsPerUnit);
            }
        }

        private static Texture2D CreateFireflyTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveAmbientFireflyTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1.00f);
            Color halo = new Color(1f, 1f, 1f, 0.42f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dist = Mathf.Abs(x - 2) + Mathf.Abs(y - 2);
                    tex.SetPixel(x, y, dist == 0 ? core : (dist == 1 ? halo : clear));
                }
            }

            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D CreateSeaMistTexture()
        {
            const int width = 24;
            const int height = 8;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveAmbientSeaMistTex",
            };

            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / 11.2f;
                    float ny = (y - cy) / 3.4f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = d <= 0.48f ? 0.80f : (d <= 0.80f ? 0.42f : (d <= 1.00f ? 0.16f : 0f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply(false, false);
            return tex;
        }
    }
}
