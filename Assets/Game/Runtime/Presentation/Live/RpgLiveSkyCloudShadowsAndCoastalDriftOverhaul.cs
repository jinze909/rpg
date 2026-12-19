using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live 2D pixel-dithered drifting sky cloud shadows over exploration scenes.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), automatically wrapped around
    /// the active exploration camera and completely hidden outside exploration scenes
    /// so Title/Entry and active EchoWell combat are not covered by the exploration layer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul : MonoBehaviour
    {
        public const int CloudShadowCount = 4;
        public const float WrapHalfExtentX = 18f;
        public const float WrapHalfExtentY = 12f;
        private const float ExplorationCheckInterval = 0.4f;

        private static readonly Color CloudShadowTint = new Color(0.08f, 0.12f, 0.22f, 0.12f);

        private static RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul activeInstance;
        private static Texture2D cachedCloudTexture;
        private static Sprite cachedCloudSprite;

        private sealed class CloudEntry
        {
            public SpriteRenderer Renderer;
            public Vector2 RelativeOffset;
            public Vector2 DriftVelocity;
            public Vector2 BaseScale;
            public float AlphaMultiplier;
        }

        private readonly List<CloudEntry> clouds = new List<CloudEntry>(CloudShadowCount);
        private bool visualsInitialized;
        private bool explorationActive;
        private float nextCheckTime;

        public int CloudCount => clouds.Count;
        public bool IsExplorationActive => explorationActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedCloudTexture = null;
            cachedCloudSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedCloudSprite);
            DestroyUnityObject(ref cachedCloudTexture);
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
            EnsureVisualHierarchy();
            SceneManager.sceneLoaded += HandleSceneLoaded;
            RefreshExplorationActive();
        }

        private void OnDisable()
        {
            SetCloudsVisible(false);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RefreshExplorationActive();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheckTime)
            {
                nextCheckTime = Time.unscaledTime + ExplorationCheckInterval;
                RefreshExplorationActive();
            }

            if (!explorationActive)
                return;

            Camera mainCam = Camera.main;
            Vector3 anchor = mainCam != null ? mainCam.transform.position : Vector3.zero;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepCloudDrift(anchor, dt);
        }

        public void EnsureVisualHierarchy()
        {
            if (visualsInitialized)
                return;

            visualsInitialized = true;
            Sprite sprite = GetOrCreateCloudSprite();

            Vector2[] initialOffsets =
            {
                new Vector2(-11f, 5.5f),
                new Vector2(3.5f, 2.0f),
                new Vector2(-4.0f, -5.0f),
                new Vector2(12.0f, -3.5f),
            };
            Vector2[] scales =
            {
                new Vector2(4.2f, 2.6f),
                new Vector2(5.0f, 3.0f),
                new Vector2(3.6f, 2.2f),
                new Vector2(4.6f, 2.8f),
            };
            float[] speedScales = { 0.85f, 1.00f, 1.15f, 0.92f };
            float[] alphas = { 0.90f, 1.00f, 0.82f, 0.94f };

            for (int i = 0; i < CloudShadowCount; i++)
            {
                var go = new GameObject("SkyCloudShadow_" + i, typeof(SpriteRenderer));
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(scales[i].x, scales[i].y, 1f);

                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = 14;
                Color c = CloudShadowTint;
                c.a = CloudShadowTint.a * alphas[i];
                sr.color = c;
                sr.enabled = false;

                clouds.Add(new CloudEntry
                {
                    Renderer = sr,
                    RelativeOffset = initialOffsets[i],
                    DriftVelocity = new Vector2(0.55f * speedScales[i], -0.14f * speedScales[i]),
                    BaseScale = scales[i],
                    AlphaMultiplier = alphas[i],
                });
            }
        }

        public void SetExplorationActive(bool active)
        {
            EnsureVisualHierarchy();
            explorationActive = active;
            SetCloudsVisible(active);
        }

        public void StepCloudDrift(Vector3 anchorWorldPosition, float deltaTime)
        {
            EnsureVisualHierarchy();
            if (!explorationActive)
                return;

            for (int i = 0; i < clouds.Count; i++)
            {
                CloudEntry c = clouds[i];
                if (c.Renderer == null)
                    continue;

                if (deltaTime > 0f)
                {
                    c.RelativeOffset += c.DriftVelocity * deltaTime;
                    c.RelativeOffset.x = WrapCoordinate(c.RelativeOffset.x, WrapHalfExtentX);
                    c.RelativeOffset.y = WrapCoordinate(c.RelativeOffset.y, WrapHalfExtentY);
                }

                float snappedX = Mathf.Round((anchorWorldPosition.x + c.RelativeOffset.x) * 16f) / 16f;
                float snappedY = Mathf.Round((anchorWorldPosition.y + c.RelativeOffset.y) * 16f) / 16f;
                c.Renderer.transform.position = new Vector3(snappedX, snappedY, 0f);
            }
        }

        public Vector2 GetCloudOffsetAt(int index)
        {
            if (index < 0 || index >= clouds.Count)
                return Vector2.zero;
            return clouds[index].RelativeOffset;
        }

        public static float WrapCoordinate(float value, float halfExtent)
        {
            float span = halfExtent * 2f;
            if (span <= 0.001f)
                return 0f;

            while (value > halfExtent)
                value -= span;
            while (value < -halfExtent)
                value += span;
            return value;
        }

        private void RefreshExplorationActive()
        {
            var mover = FindFirstObjectByType<PartyMovement2D>();
            var trial = mover != null ? FindFirstObjectByType<TrialFlowController>() : null;
            bool directBattleActive = trial != null &&
                trial.gameObject.scene == mover.gameObject.scene &&
                trial.DirectCombatStarted && !trial.DirectCombatComplete;
            // The Bootstrap title host also carries a PartyMovement2D; keep
            // the exploration cloud layer off while the title menu is shown.
            ApplyExplorationVisibility(mover != null && !RpgTitleEntrance.AnyTitleMenuVisible, directBattleActive);
        }

        public void ApplyExplorationVisibility(bool hasExplorationMover, bool directBattleActive)
        {
            SetExplorationActive(hasExplorationMover && !directBattleActive);
        }

        private void SetCloudsVisible(bool visible)
        {
            for (int i = 0; i < clouds.Count; i++)
            {
                if (clouds[i].Renderer != null)
                    clouds[i].Renderer.enabled = visible;
            }
        }

        private static Sprite GetOrCreateCloudSprite()
        {
            if (cachedCloudSprite != null && cachedCloudTexture != null)
                return cachedCloudSprite;

            const int w = 32;
            const int h = 16;
            cachedCloudTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSkyCloudShadowTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color solid = new Color(1f, 1f, 1f, 1f);
            Color soft = new Color(1f, 1f, 1f, 0.55f);

            float rx = (w - 2) * 0.5f;
            float ry = (h - 2) * 0.5f;
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    if (d <= 0.68f)
                        cachedCloudTexture.SetPixel(x, y, solid);
                    else if (d <= 0.94f && ((x + y) % 2 == 0))
                        cachedCloudTexture.SetPixel(x, y, soft);
                    else
                        cachedCloudTexture.SetPixel(x, y, clear);
                }
            }

            cachedCloudTexture.Apply(false, false);
            cachedCloudSprite = Sprite.Create(cachedCloudTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedCloudSprite;
        }
    }
}
