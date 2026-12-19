using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live 2D pixel-art distant coastal seabirds gliding across exploration skies.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, 2-frame wingbeat, zero IMGUI), scoped strictly
    /// to live exploration scenes (PartyMovement2D != null) and automatically hidden during direct combat
    /// so Title/Entry/Combat smoke captures remain completely untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCoastalSeabirdGlidersOverhaul : MonoBehaviour
    {
        public const int FlockSize = 3;
        public const int SeabirdSortingOrder = 22;
        private const float ScanIntervalSeconds = 0.5f;

        private sealed class SeabirdAgent
        {
            public SpriteRenderer Renderer;
            public float NormalizedX;
            public float NormalizedY;
            public float SpeedUnitsPerSecond;
            public float FlapPeriodSeconds;
            public float PhaseOffset;
        }

        private static RpgLiveCoastalSeabirdGlidersOverhaul activeInstance;
        private static Texture2D cachedWingUpTexture;
        private static Sprite cachedWingUpSprite;
        private static Texture2D cachedWingGlideTexture;
        private static Sprite cachedWingGlideSprite;

        private readonly List<SeabirdAgent> flock = new List<SeabirdAgent>(FlockSize);
        private bool explorationActive;
        private float nextScanTime;
        private float elapsed;

        public int BirdCount => flock.Count;
        public bool IsFlockVisible => explorationActive && flock.Count > 0 && flock[0].Renderer != null && flock[0].Renderer.enabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedWingUpTexture = null;
            cachedWingUpSprite = null;
            cachedWingGlideTexture = null;
            cachedWingGlideSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveCoastalSeabirdGlidersOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveCoastalSeabirdGlidersOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedWingUpSprite);
            DestroyUnityObject(ref cachedWingUpTexture);
            DestroyUnityObject(ref cachedWingGlideSprite);
            DestroyUnityObject(ref cachedWingGlideTexture);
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
            RefreshExplorationEligibility();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RefreshExplorationEligibility();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextScanTime)
            {
                nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
                RefreshExplorationEligibility();
            }

            if (!explorationActive || flock.Count == 0)
                return;

            Camera cam = Camera.main;
            if (cam == null)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
            {
                float halfH = cam.orthographic ? cam.orthographicSize : 5f;
                float halfW = halfH * Mathf.Max(0.5f, cam.aspect);
                StepFlock(dt, cam.transform.position, halfW, halfH);
            }
        }

        public void EnsureFlockBuilt()
        {
            if (flock.Count > 0)
                return;

            Sprite wingUp = GetOrCreateWingUpSprite();
            for (int i = 0; i < FlockSize; i++)
            {
                var go = new GameObject("CoastalSeabird_" + i, typeof(SpriteRenderer));
                go.transform.SetParent(transform, false);

                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = wingUp;
                sr.sortingOrder = SeabirdSortingOrder;
                sr.color = new Color(0.92f, 0.95f, 0.98f, 0.68f);
                sr.enabled = explorationActive;

                flock.Add(new SeabirdAgent
                {
                    Renderer = sr,
                    NormalizedX = (i * 0.34f) % 1f,
                    NormalizedY = 0.58f + i * 0.11f,
                    SpeedUnitsPerSecond = 0.055f + (i % 2) * 0.015f,
                    FlapPeriodSeconds = 0.64f + i * 0.08f,
                    PhaseOffset = i * 0.42f,
                });
            }
        }

        public void ApplyExplorationVisibility(bool hasExplorationMover, bool directBattleActive)
        {
            SetExplorationVisible(hasExplorationMover && !directBattleActive);
        }

        public void SetExplorationVisible(bool visible)
        {
            explorationActive = visible;
            if (visible)
                EnsureFlockBuilt();

            for (int i = 0; i < flock.Count; i++)
            {
                if (flock[i].Renderer != null)
                    flock[i].Renderer.enabled = visible;
            }
        }

        public void StepFlock(float deltaTime, Vector3 cameraCenter, float halfWidth, float halfHeight)
        {
            if (!explorationActive)
                return;

            EnsureFlockBuilt();
            if (deltaTime > 0f)
                elapsed += deltaTime;

            Sprite wingUp = GetOrCreateWingUpSprite();
            Sprite wingGlide = GetOrCreateWingGlideSprite();
            float spanW = Mathf.Max(2f, halfWidth * 2.4f);

            for (int i = 0; i < flock.Count; i++)
            {
                SeabirdAgent bird = flock[i];
                if (bird.Renderer == null)
                    continue;

                if (deltaTime > 0f)
                    bird.NormalizedX = Mathf.Repeat(bird.NormalizedX + bird.SpeedUnitsPerSecond * deltaTime, 1f);

                float worldX = cameraCenter.x - spanW * 0.5f + bird.NormalizedX * spanW;
                float bobY = Mathf.Sin((elapsed + bird.PhaseOffset) * 2.2f) * 0.14f;
                float worldY = cameraCenter.y + (bird.NormalizedY - 0.5f) * (halfHeight * 1.6f) + bobY;

                bird.Renderer.transform.position = new Vector3(
                    Mathf.Round(worldX * 16f) / 16f,
                    Mathf.Round(worldY * 16f) / 16f,
                    0f);

                bool isWingUp = EvaluateWingUpFrame(elapsed + bird.PhaseOffset, bird.FlapPeriodSeconds);
                bird.Renderer.sprite = isWingUp ? wingUp : wingGlide;
                bird.Renderer.enabled = true;
            }
        }

        public static bool EvaluateWingUpFrame(float timeSeconds, float periodSeconds)
        {
            float safePeriod = Mathf.Max(0.2f, periodSeconds);
            float phase = Mathf.Repeat(timeSeconds, safePeriod) / safePeriod;
            return phase < 0.45f;
        }

        private void RefreshExplorationEligibility()
        {
            var mover = FindFirstObjectByType<PartyMovement2D>();
            var trial = mover != null ? FindFirstObjectByType<TrialFlowController>() : null;
            bool directBattleActive = trial != null &&
                trial.gameObject.scene == mover.gameObject.scene &&
                trial.DirectCombatStarted && !trial.DirectCombatComplete;
            // The Bootstrap title host also carries a PartyMovement2D; the
            // title menu is not an exploration scene, so no flock over it.
            ApplyExplorationVisibility(mover != null && !RpgTitleEntrance.AnyTitleMenuVisible, directBattleActive);
        }

        private static Sprite GetOrCreateWingUpSprite()
        {
            if (cachedWingUpSprite != null && cachedWingUpTexture != null)
                return cachedWingUpSprite;

            const int w = 11;
            const int h = 5;
            cachedWingUpTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCoastalSeabirdWingUpTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color body = new Color(0.95f, 0.97f, 1.00f, 0.95f);
            Color tip = new Color(0.68f, 0.76f, 0.84f, 0.80f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                    cachedWingUpTexture.SetPixel(x, y, clear);
            }

            // V-shaped raised wings
            cachedWingUpTexture.SetPixel(5, 1, body);
            cachedWingUpTexture.SetPixel(4, 2, body);
            cachedWingUpTexture.SetPixel(6, 2, body);
            cachedWingUpTexture.SetPixel(3, 3, body);
            cachedWingUpTexture.SetPixel(7, 3, body);
            cachedWingUpTexture.SetPixel(2, 3, tip);
            cachedWingUpTexture.SetPixel(8, 3, tip);
            cachedWingUpTexture.SetPixel(1, 4, tip);
            cachedWingUpTexture.SetPixel(9, 4, tip);

            cachedWingUpTexture.Apply(false, false);
            cachedWingUpSprite = Sprite.Create(cachedWingUpTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedWingUpSprite;
        }

        private static Sprite GetOrCreateWingGlideSprite()
        {
            if (cachedWingGlideSprite != null && cachedWingGlideTexture != null)
                return cachedWingGlideSprite;

            const int w = 11;
            const int h = 5;
            cachedWingGlideTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCoastalSeabirdWingGlideTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color body = new Color(0.95f, 0.97f, 1.00f, 0.95f);
            Color tip = new Color(0.68f, 0.76f, 0.84f, 0.80f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                    cachedWingGlideTexture.SetPixel(x, y, clear);
            }

            // Flat gull glide silhouette
            cachedWingGlideTexture.SetPixel(5, 2, body);
            cachedWingGlideTexture.SetPixel(4, 2, body);
            cachedWingGlideTexture.SetPixel(6, 2, body);
            cachedWingGlideTexture.SetPixel(3, 2, body);
            cachedWingGlideTexture.SetPixel(7, 2, body);
            cachedWingGlideTexture.SetPixel(2, 1, tip);
            cachedWingGlideTexture.SetPixel(8, 1, tip);
            cachedWingGlideTexture.SetPixel(1, 1, tip);
            cachedWingGlideTexture.SetPixel(9, 1, tip);

            cachedWingGlideTexture.Apply(false, false);
            cachedWingGlideSprite = Sprite.Create(cachedWingGlideTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedWingGlideSprite;
        }
    }
}
