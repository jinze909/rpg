using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live 2D pixel-art expanding water ripple rings under character footsteps across wet ground,
    /// tidepools, puddles, and shorelines in exploration scenes.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), completely dormant on Title/Entry
    /// scenes and automatically cleared during direct combat.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveFootstepWaterRippleOverhaul : MonoBehaviour
    {
        public const int MaxPooledRipples = 10;
        public const float DefaultRippleDurationSeconds = 0.58f;
        public const float StepDistanceThreshold = 0.55f;
        public const int RippleSortingOrder = 4;
        private const float ScanIntervalSeconds = 0.5f;

        private static readonly string[] WetSurfaceTokens =
        {
            "Puddle",
            "Shallow",
            "Tide",
            "Shore",
            "Water",
            "Stream",
            "Marsh",
            "Wet",
            "Pier",
            "Dock",
        };

        private sealed class RippleSlot
        {
            public SpriteRenderer Renderer;
            public Vector3 OriginWorldPos;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        private static RpgLiveFootstepWaterRippleOverhaul activeInstance;
        private static Texture2D cachedRippleTexture;
        private static Sprite cachedRippleSprite;

        private readonly List<RippleSlot> pool = new List<RippleSlot>(MaxPooledRipples);
        private readonly List<Bounds> cachedWetBounds = new List<Bounds>();
        private PartyMovement2D trackedMover;
        private Vector3 lastStepPos;
        private bool hasLastStepPos;
        private float nextScanTime;

        public int ActiveRippleCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (pool[i].Active)
                        count++;
                }
                return count;
            }
        }

        public int PooledSlotCount => pool.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedRippleTexture = null;
            cachedRippleSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveFootstepWaterRippleOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveFootstepWaterRippleOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedRippleSprite);
            DestroyUnityObject(ref cachedRippleTexture);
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
            RefreshSceneTracking();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClearActiveRipples();
            hasLastStepPos = false;
            RefreshSceneTracking();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextScanTime)
            {
                nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
                RefreshSceneTracking();
            }

            bool directBattleActive = IsDirectCombatActive(trackedMover);
            if (directBattleActive)
            {
                if (ActiveRippleCount > 0)
                    ClearActiveRipples();
                hasLastStepPos = false;
                return;
            }

            TrackFootstep(trackedMover);

            if (pool.Count == 0)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepRipples(dt);
        }

        private void TrackFootstep(PartyMovement2D movement)
        {
            // PartyMovement2D lives on the fixed trial host in EchoWell.
            // Its configured Rigidbody2D actor, not the host, takes footsteps.
            var leader = movement != null ? movement.LeaderVisualActor : null;
            if (leader == null)
            {
                hasLastStepPos = false;
                return;
            }

            Vector3 current = leader.transform.position;
            if (!hasLastStepPos)
            {
                lastStepPos = current;
                hasLastStepPos = true;
                return;
            }

            if (Vector2.Distance(current, lastStepPos) < StepDistanceThreshold)
                return;

            lastStepPos = current;
            Vector3 foot = new Vector3(current.x, current.y - 0.18f, current.z);
            if (IsPointOnWetSurface(foot))
                SpawnRipple(foot);
        }

        public static bool IsWetSurfaceName(string objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName))
                return false;

            for (int i = 0; i < WetSurfaceTokens.Length; i++)
            {
                if (objectName.IndexOf(WetSurfaceTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        public bool SpawnRipple(
            Vector3 worldPos,
            int sortingLayerId = 0,
            int sortingOrder = RippleSortingOrder,
            float durationSeconds = DefaultRippleDurationSeconds)
        {
            // Reject invalid input before reserving a slot or updating a Unity transform.
            if (!IsFinite(worldPos.x * 16f) || !IsFinite(worldPos.y * 16f) ||
                !IsFinite(worldPos.z) || !IsFinite(durationSeconds))
                return false;

            RippleSlot slot = AcquireSlot();
            if (slot == null)
                return false;

            slot.OriginWorldPos = new Vector3(
                Mathf.Round(worldPos.x * 16f) / 16f,
                Mathf.Round(worldPos.y * 16f) / 16f,
                worldPos.z);
            slot.Elapsed = 0f;
            slot.Duration = Mathf.Max(0.20f, durationSeconds);
            slot.Active = true;

            slot.Renderer.sortingLayerID = sortingLayerId;
            slot.Renderer.sortingOrder = sortingOrder;
            slot.Renderer.enabled = true;
            ApplySlotFrame(slot, 0f);
            return true;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public void StepRipples(float deltaTime)
        {
            if (!IsFinite(deltaTime) || deltaTime <= 0f)
                return;

            for (int i = 0; i < pool.Count; i++)
            {
                RippleSlot slot = pool[i];
                if (!slot.Active)
                    continue;

                slot.Elapsed += deltaTime;

                float t = slot.Elapsed / slot.Duration;
                if (t >= 1f)
                {
                    slot.Active = false;
                    if (slot.Renderer != null)
                        slot.Renderer.enabled = false;
                    continue;
                }

                ApplySlotFrame(slot, t);
            }
        }

        public void ClearActiveRipples()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].Active = false;
                if (pool[i].Renderer != null)
                    pool[i].Renderer.enabled = false;
            }
        }

        public static float EvaluateQuantizedRippleAlpha(float normalizedTime)
        {
            float t = Mathf.Clamp01(normalizedTime);
            float raw = 1f - t;
            return Mathf.Round(raw * 4f) * 0.25f * 0.85f;
        }

        private bool IsPointOnWetSurface(Vector3 worldPos)
        {
            for (int i = 0; i < cachedWetBounds.Count; i++)
            {
                Bounds b = cachedWetBounds[i];
                if (worldPos.x >= b.min.x && worldPos.x <= b.max.x &&
                    worldPos.y >= b.min.y && worldPos.y <= b.max.y)
                    return true;
            }
            return false;
        }

        private void RefreshSceneTracking()
        {
            var nextMover = FindFirstObjectByType<PartyMovement2D>();
            if (trackedMover != nextMover)
                hasLastStepPos = false;
            trackedMover = nextMover;
            cachedWetBounds.Clear();
            var leader = trackedMover != null ? trackedMover.LeaderVisualActor : null;
            if (leader == null)
                return;

            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r != null && r.gameObject.scene == leader.scene && IsWetSurfaceName(r.gameObject.name) &&
                    !r.transform.IsChildOf(transform))
                {
                    cachedWetBounds.Add(r.bounds);
                }
            }
        }

        private static bool IsDirectCombatActive(PartyMovement2D mover)
        {
            if (mover == null)
                return false;

            var trial = FindFirstObjectByType<TrialFlowController>();
            return trial != null &&
                trial.gameObject.scene == mover.gameObject.scene &&
                trial.DirectCombatStarted && !trial.DirectCombatComplete;
        }

        private RippleSlot AcquireSlot()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].Active)
                    return pool[i];
            }

            if (pool.Count < MaxPooledRipples)
            {
                var go = new GameObject("FootstepWaterRipple_" + pool.Count, typeof(SpriteRenderer));
                go.transform.SetParent(transform, false);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = GetOrCreateRippleSprite();
                sr.enabled = false;

                var created = new RippleSlot
                {
                    Renderer = sr,
                    Active = false,
                };
                pool.Add(created);
                return created;
            }

            RippleSlot oldest = pool[0];
            for (int i = 1; i < pool.Count; i++)
            {
                if (pool[i].Elapsed > oldest.Elapsed)
                    oldest = pool[i];
            }
            return oldest;
        }

        private static void ApplySlotFrame(RippleSlot slot, float t)
        {
            float scale = 0.55f + t * 0.80f;
            slot.Renderer.transform.position = slot.OriginWorldPos;
            slot.Renderer.transform.localScale = new Vector3(scale, scale, 1f);

            Color c = new Color(0.84f, 0.95f, 1.00f, EvaluateQuantizedRippleAlpha(t));
            slot.Renderer.color = c;
        }

        private static Sprite GetOrCreateRippleSprite()
        {
            if (cachedRippleSprite != null && cachedRippleTexture != null)
                return cachedRippleSprite;

            const int w = 20;
            const int h = 10;
            cachedRippleTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgFootstepWaterRippleTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color outerRing = new Color(0.92f, 0.98f, 1.00f, 0.92f);
            Color innerRing = new Color(0.64f, 0.88f, 0.98f, 0.58f);

            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / cx;
                    float ny = (y - cy) / cy;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    Color pixel = clear;
                    if (r >= 0.74f && r <= 0.96f)
                        pixel = outerRing;
                    else if (r >= 0.42f && r <= 0.56f)
                        pixel = innerRing;

                    cachedRippleTexture.SetPixel(x, y, pixel);
                }
            }

            cachedRippleTexture.Apply(false, false);
            cachedRippleSprite = Sprite.Create(cachedRippleTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedRippleSprite;
        }
    }
}
