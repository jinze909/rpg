using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    public enum RpgBellResonanceTone
    {
        BrassChime = 0,
        FogEcho = 1,
        WarningToll = 2,
    }

    /// <summary>
    /// Live 2D pixel-art expanding concentric acoustic echo rings for EchoWell bells, chimes, and resonance cues.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), dormant on Title/Entry/Bootstrap scenes
    /// until triggered, with pooled wave bursts and ReleaseCachedSprites() cleanup.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveBellResonanceRippleOverhaul : MonoBehaviour
    {
        public const int MaxPooledBursts = 6;
        public const int RingsPerBurst = 3;
        public const float DefaultBurstDurationSeconds = 0.96f;

        private sealed class ResonanceBurstSlot
        {
            public GameObject Root;
            public SpriteRenderer[] RingRenderers;
            public Vector3 OriginWorldPos;
            public Color BaseTint;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        private static readonly Color BrassChimeTint = new Color(0.98f, 0.84f, 0.44f, 1f);
        private static readonly Color FogEchoTint = new Color(0.62f, 0.90f, 0.96f, 1f);
        private static readonly Color WarningTollTint = new Color(0.96f, 0.46f, 0.34f, 1f);

        private static RpgLiveBellResonanceRippleOverhaul activeInstance;
        private static Texture2D cachedEchoRingTexture;
        private static Sprite cachedEchoRingSprite;

        private readonly List<ResonanceBurstSlot> pool = new List<ResonanceBurstSlot>(MaxPooledBursts);

        public int ActiveBurstCount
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
            cachedEchoRingTexture = null;
            cachedEchoRingSprite = null;
        }

        public static RpgLiveBellResonanceRippleOverhaul Instance
        {
            get
            {
                if (activeInstance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return activeInstance;
            }
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveBellResonanceRippleOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveBellResonanceRippleOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedEchoRingSprite);
            DestroyUnityObject(ref cachedEchoRingTexture);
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
        }

        private void Update()
        {
            if (pool.Count == 0)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepRipples(dt);
        }

        public static bool TriggerBellRipple(
            Vector3 bellWorldPos,
            RpgBellResonanceTone tone = RpgBellResonanceTone.BrassChime,
            int sortingLayerId = 0,
            int sortingOrder = 15)
        {
            var instance = Instance;
            return instance != null &&
                instance.SpawnBellResonance(bellWorldPos, tone, DefaultBurstDurationSeconds, sortingLayerId, sortingOrder);
        }

        public bool SpawnBellResonance(
            Vector3 bellWorldPos,
            RpgBellResonanceTone tone = RpgBellResonanceTone.BrassChime,
            float durationSeconds = DefaultBurstDurationSeconds,
            int sortingLayerId = 0,
            int sortingOrder = 15)
        {
            if (!IsFinite(bellWorldPos.x * 16f) || !IsFinite(bellWorldPos.y * 16f) ||
                !IsFinite(bellWorldPos.z) || !IsFinite(durationSeconds))
                return false;

            ResonanceBurstSlot slot = AcquireSlot();
            if (slot == null)
                return false;

            slot.OriginWorldPos = new Vector3(
                Mathf.Round(bellWorldPos.x * 16f) / 16f,
                Mathf.Round(bellWorldPos.y * 16f) / 16f,
                bellWorldPos.z);
            slot.BaseTint = GetTintForTone(tone);
            slot.Elapsed = 0f;
            slot.Duration = Mathf.Max(0.30f, durationSeconds);
            slot.Active = true;

            slot.Root.SetActive(true);
            for (int i = 0; i < slot.RingRenderers.Length; i++)
            {
                slot.RingRenderers[i].sortingLayerID = sortingLayerId;
                slot.RingRenderers[i].sortingOrder = sortingOrder;
            }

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
                ResonanceBurstSlot slot = pool[i];
                if (!slot.Active)
                    continue;

                slot.Elapsed += deltaTime;

                float normalized = slot.Elapsed / slot.Duration;
                if (normalized >= 1f)
                {
                    slot.Active = false;
                    if (slot.Root != null)
                        slot.Root.SetActive(false);
                    continue;
                }

                ApplySlotFrame(slot, normalized);
            }
        }

        public void ClearActiveRipples()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].Active = false;
                if (pool[i].Root != null)
                    pool[i].Root.SetActive(false);
            }
        }

        public static Color GetTintForTone(RpgBellResonanceTone tone)
        {
            switch (tone)
            {
                case RpgBellResonanceTone.FogEcho:
                    return FogEchoTint;
                case RpgBellResonanceTone.WarningToll:
                    return WarningTollTint;
                default:
                    return BrassChimeTint;
            }
        }

        public static float EvaluateRingProgress(float burstNormalizedTime, int ringIndex, int totalRings)
        {
            float stagger = totalRings > 1 ? (ringIndex / (float)totalRings) * 0.36f : 0f;
            float span = 1f - stagger;
            if (burstNormalizedTime < stagger || span <= 0.001f)
                return -1f;

            return Mathf.Clamp01((burstNormalizedTime - stagger) / span);
        }

        public static float EvaluateQuantizedEchoAlpha(float ringProgress)
        {
            if (ringProgress < 0f || ringProgress >= 1f)
                return 0f;

            float raw = (1f - ringProgress) * 0.88f;
            return Mathf.Round(raw * 4f) * 0.25f;
        }

        private ResonanceBurstSlot AcquireSlot()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].Active)
                    return pool[i];
            }

            if (pool.Count < MaxPooledBursts)
            {
                ResonanceBurstSlot created = CreateSlot(pool.Count);
                pool.Add(created);
                return created;
            }

            ResonanceBurstSlot oldest = pool[0];
            for (int i = 1; i < pool.Count; i++)
            {
                if (pool[i].Elapsed > oldest.Elapsed)
                    oldest = pool[i];
            }
            return oldest;
        }

        private ResonanceBurstSlot CreateSlot(int index)
        {
            var root = new GameObject("BellResonanceBurst_" + index);
            root.transform.SetParent(transform, false);

            var rings = new SpriteRenderer[RingsPerBurst];
            Sprite ringSprite = GetOrCreateEchoRingSprite();
            for (int i = 0; i < RingsPerBurst; i++)
            {
                var ringGo = new GameObject("EchoRing_" + i, typeof(SpriteRenderer));
                ringGo.transform.SetParent(root.transform, false);
                var sr = ringGo.GetComponent<SpriteRenderer>();
                sr.sprite = ringSprite;
                rings[i] = sr;
            }

            root.SetActive(false);
            return new ResonanceBurstSlot
            {
                Root = root,
                RingRenderers = rings,
                Active = false,
            };
        }

        private static void ApplySlotFrame(ResonanceBurstSlot slot, float burstT)
        {
            for (int i = 0; i < slot.RingRenderers.Length; i++)
            {
                SpriteRenderer sr = slot.RingRenderers[i];
                if (sr == null)
                    continue;

                float ringT = EvaluateRingProgress(burstT, i, slot.RingRenderers.Length);
                if (ringT < 0f)
                {
                    sr.enabled = false;
                    continue;
                }

                float scale = 0.45f + ringT * 2.15f;
                sr.transform.position = slot.OriginWorldPos;
                sr.transform.localScale = new Vector3(scale, scale, 1f);

                float alpha = EvaluateQuantizedEchoAlpha(ringT);
                Color c = slot.BaseTint;
                c.a = alpha;
                sr.color = c;
                sr.enabled = alpha > 0.01f;
            }
        }

        private static Sprite GetOrCreateEchoRingSprite()
        {
            if (cachedEchoRingSprite != null && cachedEchoRingTexture != null)
                return cachedEchoRingSprite;

            const int w = 32;
            const int h = 16;
            cachedEchoRingTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBellResonanceEchoRingTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color outer = new Color(1f, 1f, 1f, 0.95f);
            Color inner = new Color(1f, 1f, 1f, 0.50f);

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
                    if (r >= 0.82f && r <= 0.96f)
                        pixel = outer;
                    else if (r >= 0.68f && r < 0.82f)
                        pixel = inner;

                    cachedEchoRingTexture.SetPixel(x, y, pixel);
                }
            }

            cachedEchoRingTexture.Apply(false, false);
            cachedEchoRingSprite = Sprite.Create(cachedEchoRingTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedEchoRingSprite;
        }
    }
}
