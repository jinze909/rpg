using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    public enum RpgTelegraphThreatKind
    {
        LungeStrike = 0,
        SonicHowl = 1,
        HeavyArea = 2,
    }

    /// <summary>
    /// Live 2D pixel-art combat enemy telegraph warning badge (!) and inward-pulsing ground threat ring.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), completely dormant on Title/Entry/Bootstrap
    /// scenes until triggered during combat, with pooled slots and ReleaseCachedSprites() cleanup.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatEnemyTelegraphIndicatorOverhaul : MonoBehaviour
    {
        public const int MaxPooledTelegraphs = 6;
        public const float DefaultTelegraphDurationSeconds = 1.15f;
        public const float OverheadOffsetY = 1.05f;

        private sealed class TelegraphSlot
        {
            public GameObject Root;
            public SpriteRenderer BadgeRenderer;
            public Material DefaultBadgeMaterial;
            public float BadgeOffsetWorldX;
            public SpriteRenderer ThreatRingRenderer;
            public Vector3 EnemyWorldPos;
            public Color BaseTint;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        private static readonly Color LungeCrimsonTint = new Color(0.98f, 0.30f, 0.24f, 1f);
        private static readonly Color HowlVioletTint = new Color(0.76f, 0.44f, 0.98f, 1f);
        private static readonly Color HeavyAmberTint = new Color(1.00f, 0.68f, 0.20f, 1f);

        private static RpgLiveCombatEnemyTelegraphIndicatorOverhaul activeInstance;
        private static Texture2D cachedBadgeTexture;
        private static Sprite cachedBadgeSprite;
        private static Texture2D cachedRingTexture;
        private static Sprite cachedRingSprite;

        private readonly List<TelegraphSlot> pool = new List<TelegraphSlot>(MaxPooledTelegraphs);

        public int ActiveTelegraphCount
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
            cachedBadgeTexture = null;
            cachedBadgeSprite = null;
            cachedRingTexture = null;
            cachedRingSprite = null;
        }

        public static RpgLiveCombatEnemyTelegraphIndicatorOverhaul Instance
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

            var host = new GameObject("RpgLiveCombatEnemyTelegraphIndicatorOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveCombatEnemyTelegraphIndicatorOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedBadgeSprite);
            DestroyUnityObject(ref cachedBadgeTexture);
            DestroyUnityObject(ref cachedRingSprite);
            DestroyUnityObject(ref cachedRingTexture);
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
            ClearActiveTelegraphs();
        }

        private void Update()
        {
            if (pool.Count == 0)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepTelegraphs(dt);
        }

        public static bool ShowEnemyTelegraph(
            Vector3 enemyWorldPos,
            RpgTelegraphThreatKind kind = RpgTelegraphThreatKind.LungeStrike,
            float durationSeconds = DefaultTelegraphDurationSeconds,
            int sortingLayerId = 0,
            int sortingOrder = 16,
            Material badgeMaterial = null,
            float badgeOffsetWorldX = 0f)
        {
            var instance = Instance;
            return instance != null &&
                instance.SpawnTelegraph(enemyWorldPos, kind, durationSeconds, sortingLayerId,
                    sortingOrder, badgeMaterial, badgeOffsetWorldX);
        }

        public bool SpawnTelegraph(
            Vector3 enemyWorldPos,
            RpgTelegraphThreatKind kind = RpgTelegraphThreatKind.LungeStrike,
            float durationSeconds = DefaultTelegraphDurationSeconds,
            int sortingLayerId = 0,
            int sortingOrder = 16,
            Material badgeMaterial = null,
            float badgeOffsetWorldX = 0f)
        {
            TelegraphSlot slot = AcquireSlot();
            if (slot == null)
                return false;

            slot.EnemyWorldPos = new Vector3(
                Mathf.Round(enemyWorldPos.x * 16f) / 16f,
                Mathf.Round(enemyWorldPos.y * 16f) / 16f,
                enemyWorldPos.z);
            // Reset on every acquisition so ordinary warnings keep their
            // centered badge, even when a Whitewater slot is reused.
            slot.BadgeOffsetWorldX = float.IsNaN(badgeOffsetWorldX) || float.IsInfinity(badgeOffsetWorldX)
                ? 0f : Mathf.Round(Mathf.Clamp(badgeOffsetWorldX, -2f, 2f) * 16f) / 16f;
            slot.BaseTint = GetTintForKind(kind);
            slot.Elapsed = 0f;
            slot.Duration = Mathf.Max(0.25f, durationSeconds);
            slot.Active = true;

            slot.Root.SetActive(true);
            slot.BadgeRenderer.sortingLayerID = sortingLayerId;
            slot.BadgeRenderer.sortingOrder = sortingOrder + 1;
            slot.BadgeRenderer.sharedMaterial = badgeMaterial != null ? badgeMaterial : slot.DefaultBadgeMaterial;
            slot.ThreatRingRenderer.sortingLayerID = sortingLayerId;
            slot.ThreatRingRenderer.sortingOrder = sortingOrder;

            ApplySlotFrame(slot, 0f);
            return true;
        }

        public void StepTelegraphs(float deltaTime)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                TelegraphSlot slot = pool[i];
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

        public void ClearActiveTelegraphs()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].Active = false;
                if (pool[i].Root != null)
                    pool[i].Root.SetActive(false);
            }
        }

        public static Color GetTintForKind(RpgTelegraphThreatKind kind)
        {
            switch (kind)
            {
                case RpgTelegraphThreatKind.SonicHowl:
                    return HowlVioletTint;
                case RpgTelegraphThreatKind.HeavyArea:
                    return HeavyAmberTint;
                default:
                    return LungeCrimsonTint;
            }
        }

        public static float EvaluateQuantizedPulseAlpha(float normalizedTime)
        {
            float t = Mathf.Clamp01(normalizedTime);
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 6f);
            float envelope = t > 0.85f ? (1f - t) / 0.15f : 1f;
            float stepped = Mathf.Round((0.45f + pulse * 0.55f) * envelope * 4f) * 0.25f;
            return Mathf.Clamp01(stepped);
        }

        private TelegraphSlot AcquireSlot()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].Active)
                    return pool[i];
            }

            if (pool.Count < MaxPooledTelegraphs)
            {
                TelegraphSlot created = CreateSlot(pool.Count);
                pool.Add(created);
                return created;
            }

            TelegraphSlot oldest = pool[0];
            for (int i = 1; i < pool.Count; i++)
            {
                if (pool[i].Elapsed > oldest.Elapsed)
                    oldest = pool[i];
            }
            return oldest;
        }

        private TelegraphSlot CreateSlot(int index)
        {
            var root = new GameObject("EnemyTelegraph_" + index);
            root.transform.SetParent(transform, false);

            var badgeGo = new GameObject("DangerExclamationBadge", typeof(SpriteRenderer));
            badgeGo.transform.SetParent(root.transform, false);
            var badgeSr = badgeGo.GetComponent<SpriteRenderer>();
            badgeSr.sprite = GetOrCreateBadgeSprite();

            var ringGo = new GameObject("ThreatGroundRing", typeof(SpriteRenderer));
            ringGo.transform.SetParent(root.transform, false);
            var ringSr = ringGo.GetComponent<SpriteRenderer>();
            ringSr.sprite = GetOrCreateRingSprite();

            root.SetActive(false);
            return new TelegraphSlot
            {
                Root = root,
                BadgeRenderer = badgeSr,
                DefaultBadgeMaterial = badgeSr.sharedMaterial,
                ThreatRingRenderer = ringSr,
                Active = false,
            };
        }

        private static void ApplySlotFrame(TelegraphSlot slot, float t)
        {
            float alpha = EvaluateQuantizedPulseAlpha(t);
            float bounceY = Mathf.Round(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4f)) * 0.14f * 16f) / 16f;

            slot.BadgeRenderer.transform.position = new Vector3(
                slot.EnemyWorldPos.x + slot.BadgeOffsetWorldX,
                slot.EnemyWorldPos.y + OverheadOffsetY + bounceY,
                slot.EnemyWorldPos.z);

            Color badgeColor = Color.Lerp(slot.BaseTint, Color.white, 0.25f);
            badgeColor.a = alpha;
            slot.BadgeRenderer.color = badgeColor;

            // Inward-contracting threat ring as attack approaches
            float ringScale = 1.35f - t * 0.45f;
            slot.ThreatRingRenderer.transform.position = new Vector3(
                slot.EnemyWorldPos.x,
                slot.EnemyWorldPos.y - 0.125f,
                slot.EnemyWorldPos.z);
            slot.ThreatRingRenderer.transform.localScale = new Vector3(ringScale, ringScale, 1f);

            Color ringColor = slot.BaseTint;
            ringColor.a = alpha * 0.80f;
            slot.ThreatRingRenderer.color = ringColor;
        }

        private static Sprite GetOrCreateBadgeSprite()
        {
            if (cachedBadgeSprite != null && cachedBadgeTexture != null)
                return cachedBadgeSprite;

            const int w = 9;
            const int h = 13;
            cachedBadgeTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgEnemyTelegraphBadgeTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color outline = new Color(0.18f, 0.06f, 0.06f, 1.00f);
            Color fill = new Color(1.00f, 0.96f, 0.88f, 1.00f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                    cachedBadgeTexture.SetPixel(x, y, clear);
            }

            // Crisp '!' exclamation silhouette with 1px dark outline
            for (int y = 5; y <= 11; y++)
            {
                cachedBadgeTexture.SetPixel(2, y, outline);
                cachedBadgeTexture.SetPixel(6, y, outline);
                for (int x = 3; x <= 5; x++)
                    cachedBadgeTexture.SetPixel(x, y, fill);
            }
            for (int x = 3; x <= 5; x++)
            {
                cachedBadgeTexture.SetPixel(x, 12, outline);
                cachedBadgeTexture.SetPixel(x, 4, outline);
            }

            // Dot at bottom
            for (int y = 1; y <= 2; y++)
            {
                cachedBadgeTexture.SetPixel(2, y, outline);
                cachedBadgeTexture.SetPixel(6, y, outline);
                for (int x = 3; x <= 5; x++)
                    cachedBadgeTexture.SetPixel(x, y, fill);
            }
            for (int x = 3; x <= 5; x++)
            {
                cachedBadgeTexture.SetPixel(x, 0, outline);
                cachedBadgeTexture.SetPixel(x, 3, outline);
            }

            cachedBadgeTexture.Apply(false, false);
            cachedBadgeSprite = Sprite.Create(cachedBadgeTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedBadgeSprite;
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
                name = "RpgEnemyTelegraphRingTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color rim = new Color(1f, 1f, 1f, 0.95f);
            Color dash = new Color(1f, 1f, 1f, 0.45f);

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
                    if (r >= 0.76f && r <= 0.96f)
                        pixel = ((x + y) % 2 == 0) ? rim : dash;

                    cachedRingTexture.SetPixel(x, y, pixel);
                }
            }

            cachedRingTexture.Apply(false, false);
            cachedRingSprite = Sprite.Create(cachedRingTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedRingSprite;
        }
    }
}
