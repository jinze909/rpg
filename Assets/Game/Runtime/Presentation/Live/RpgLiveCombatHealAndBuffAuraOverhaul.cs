using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    public enum RpgSupportAuraKind
    {
        Heal = 0,
        ShieldWard = 1,
        Buff = 2,
    }

    /// <summary>
    /// Live 2D pixel-art healing, shield-ward, and buff sanctuary aura rings with rising restorative sparkles.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), dormant on Title/Entry/Bootstrap scenes
    /// until triggered in combat, with pooled slots and ReleaseCachedSprites() cleanup.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatHealAndBuffAuraOverhaul : MonoBehaviour
    {
        public const int MaxPooledBursts = 8;
        public const int SparklesPerBurst = 6;
        public const float DefaultBurstDurationSeconds = 0.72f;

        private sealed class AuraBurstSlot
        {
            public GameObject Root;
            public SpriteRenderer RingRenderer;
            public SpriteRenderer[] SparkleRenderers;
            public Vector3 OriginWorldPos;
            public Color BaseTint;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        private static readonly Color HealEmeraldTint = new Color(0.42f, 0.95f, 0.62f, 1f);
        private static readonly Color ShieldAzureTint = new Color(0.46f, 0.84f, 1.00f, 1f);
        private static readonly Color BuffGoldTint = new Color(1.00f, 0.86f, 0.42f, 1f);

        private static RpgLiveCombatHealAndBuffAuraOverhaul activeInstance;
        private static Texture2D cachedRingTexture;
        private static Sprite cachedRingSprite;
        private static Texture2D cachedSparkleTexture;
        private static Sprite cachedSparkleSprite;

        private readonly List<AuraBurstSlot> pool = new List<AuraBurstSlot>(MaxPooledBursts);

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
            cachedRingTexture = null;
            cachedRingSprite = null;
            cachedSparkleTexture = null;
            cachedSparkleSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveCombatHealAndBuffAuraOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveCombatHealAndBuffAuraOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedRingSprite);
            DestroyUnityObject(ref cachedRingTexture);
            DestroyUnityObject(ref cachedSparkleSprite);
            DestroyUnityObject(ref cachedSparkleTexture);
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
            ClearActiveAuras();
        }

        private void Update()
        {
            if (pool.Count == 0)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepAuras(dt);
        }

        public static bool TriggerHealAura(Vector3 worldPos, int sortingLayerId = 0, int sortingOrder = 14)
        {
            return activeInstance != null &&
                activeInstance.SpawnAura(worldPos, RpgSupportAuraKind.Heal, sortingLayerId, sortingOrder);
        }

        public static bool TriggerShieldWardAura(Vector3 worldPos, int sortingLayerId = 0, int sortingOrder = 14)
        {
            return activeInstance != null &&
                activeInstance.SpawnAura(worldPos, RpgSupportAuraKind.ShieldWard, sortingLayerId, sortingOrder);
        }

        public static bool TriggerBuffAura(Vector3 worldPos, int sortingLayerId = 0, int sortingOrder = 14)
        {
            return activeInstance != null &&
                activeInstance.SpawnAura(worldPos, RpgSupportAuraKind.Buff, sortingLayerId, sortingOrder);
        }

        public bool SpawnAura(
            Vector3 worldPos,
            RpgSupportAuraKind kind,
            int sortingLayerId = 0,
            int sortingOrder = 14,
            float durationSeconds = DefaultBurstDurationSeconds)
        {
            AuraBurstSlot slot = AcquireSlot();
            if (slot == null)
                return false;

            slot.OriginWorldPos = worldPos;
            slot.BaseTint = GetTintForKind(kind);
            slot.Elapsed = 0f;
            slot.Duration = Mathf.Max(0.20f, durationSeconds);
            slot.Active = true;

            slot.Root.SetActive(true);
            slot.RingRenderer.sortingLayerID = sortingLayerId;
            slot.RingRenderer.sortingOrder = sortingOrder;
            for (int i = 0; i < slot.SparkleRenderers.Length; i++)
            {
                slot.SparkleRenderers[i].sortingLayerID = sortingLayerId;
                slot.SparkleRenderers[i].sortingOrder = sortingOrder + 1;
            }

            ApplySlotFrame(slot, 0f);
            return true;
        }

        public void StepAuras(float deltaTime)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                AuraBurstSlot slot = pool[i];
                if (!slot.Active)
                    continue;

                if (deltaTime > 0f)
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

        public void ClearActiveAuras()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].Active = false;
                if (pool[i].Root != null)
                    pool[i].Root.SetActive(false);
            }
        }

        public static Color GetTintForKind(RpgSupportAuraKind kind)
        {
            switch (kind)
            {
                case RpgSupportAuraKind.ShieldWard:
                    return ShieldAzureTint;
                case RpgSupportAuraKind.Buff:
                    return BuffGoldTint;
                default:
                    return HealEmeraldTint;
            }
        }

        public static float EvaluateQuantizedAuraAlpha(float normalizedTime)
        {
            float t = Mathf.Clamp01(normalizedTime);
            float envelope = t < 0.2f
                ? t / 0.2f
                : 1f - Mathf.Clamp01((t - 0.35f) / 0.65f);
            return Mathf.Round(envelope * 4f) * 0.25f;
        }

        private AuraBurstSlot AcquireSlot()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].Active)
                    return pool[i];
            }

            if (pool.Count < MaxPooledBursts)
            {
                AuraBurstSlot created = CreateSlot(pool.Count);
                pool.Add(created);
                return created;
            }

            AuraBurstSlot oldest = pool[0];
            for (int i = 1; i < pool.Count; i++)
            {
                if (pool[i].Elapsed > oldest.Elapsed)
                    oldest = pool[i];
            }

            return oldest;
        }

        private AuraBurstSlot CreateSlot(int index)
        {
            var root = new GameObject("SupportAuraBurst_" + index);
            root.transform.SetParent(transform, false);

            var ringGo = new GameObject("SanctuaryRing", typeof(SpriteRenderer));
            ringGo.transform.SetParent(root.transform, false);
            var ringSr = ringGo.GetComponent<SpriteRenderer>();
            ringSr.sprite = GetOrCreateRingSprite();

            var sparkles = new SpriteRenderer[SparklesPerBurst];
            Sprite sparkleSprite = GetOrCreateSparkleSprite();
            for (int i = 0; i < SparklesPerBurst; i++)
            {
                var spGo = new GameObject("RestorativeSparkle_" + i, typeof(SpriteRenderer));
                spGo.transform.SetParent(root.transform, false);
                var sr = spGo.GetComponent<SpriteRenderer>();
                sr.sprite = sparkleSprite;
                sparkles[i] = sr;
            }

            root.SetActive(false);
            return new AuraBurstSlot
            {
                Root = root,
                RingRenderer = ringSr,
                SparkleRenderers = sparkles,
                Active = false,
            };
        }

        private static void ApplySlotFrame(AuraBurstSlot slot, float t)
        {
            float alpha = EvaluateQuantizedAuraAlpha(t);
            float ringRiseY = Mathf.Round((t * 0.55f) * 16f) / 16f;
            float ringScale = 0.85f + t * 0.45f;

            slot.RingRenderer.transform.position = new Vector3(
                slot.OriginWorldPos.x,
                slot.OriginWorldPos.y + ringRiseY,
                slot.OriginWorldPos.z);
            slot.RingRenderer.transform.localScale = new Vector3(ringScale, ringScale, 1f);

            Color ringColor = slot.BaseTint;
            ringColor.a = alpha * 0.85f;
            slot.RingRenderer.color = ringColor;

            for (int i = 0; i < slot.SparkleRenderers.Length; i++)
            {
                SpriteRenderer sr = slot.SparkleRenderers[i];
                if (sr == null)
                    continue;

                float angle = (i / (float)slot.SparkleRenderers.Length) * Mathf.PI * 2f + t * 1.6f;
                float radiusX = 0.42f + (i % 2) * 0.14f;
                float offsetX = Mathf.Round(Mathf.Cos(angle) * radiusX * 16f) / 16f;
                float riseY = Mathf.Round((t * (0.75f + (i % 3) * 0.22f) + 0.12f) * 16f) / 16f;

                sr.transform.position = new Vector3(
                    slot.OriginWorldPos.x + offsetX,
                    slot.OriginWorldPos.y + riseY,
                    slot.OriginWorldPos.z);

                Color spColor = Color.Lerp(slot.BaseTint, Color.white, 0.35f);
                spColor.a = alpha;
                sr.color = spColor;
            }
        }

        private static Sprite GetOrCreateRingSprite()
        {
            if (cachedRingSprite != null && cachedRingTexture != null)
                return cachedRingSprite;

            const int w = 24;
            const int h = 12;
            cachedRingTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSupportSanctuaryRingTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color rimBright = new Color(1f, 1f, 1f, 0.95f);
            Color rimSoft = new Color(1f, 1f, 1f, 0.45f);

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
                    if (r >= 0.72f && r <= 0.95f)
                        pixel = rimBright;
                    else if (r >= 0.56f && r < 0.72f)
                        pixel = rimSoft;

                    cachedRingTexture.SetPixel(x, y, pixel);
                }
            }

            cachedRingTexture.Apply(false, false);
            cachedRingSprite = Sprite.Create(cachedRingTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedRingSprite;
        }

        private static Sprite GetOrCreateSparkleSprite()
        {
            if (cachedSparkleSprite != null && cachedSparkleTexture != null)
                return cachedSparkleSprite;

            const int size = 3;
            cachedSparkleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSupportRestorativeSparkleTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color bright = new Color(1f, 1f, 1f, 1f);
            Color arm = new Color(1f, 1f, 1f, 0.75f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                    cachedSparkleTexture.SetPixel(x, y, clear);
            }

            cachedSparkleTexture.SetPixel(1, 1, bright);
            cachedSparkleTexture.SetPixel(1, 2, arm);
            cachedSparkleTexture.SetPixel(1, 0, arm);
            cachedSparkleTexture.SetPixel(0, 1, arm);
            cachedSparkleTexture.SetPixel(2, 1, arm);

            cachedSparkleTexture.Apply(false, false);
            cachedSparkleSprite = Sprite.Create(cachedSparkleTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedSparkleSprite;
        }
    }
}
