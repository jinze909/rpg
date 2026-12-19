using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    public enum RpgEmoteKind
    {
        Alert = 0,
        Question = 1,
        Silence = 2,
        Warmth = 3,
        Chime = 4,
    }

    /// <summary>
    /// Live 2D pixel-art JRPG character overhead emotion bubbles (!, ?, ..., heart, chime note).
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), completely dormant on Title/Entry/Bootstrap
    /// scenes until triggered, with pooled slots and ReleaseCachedSprites() cleanup.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCharacterEmotionBubbleOverhaul : MonoBehaviour
    {
        public const int MaxPooledEmotes = 6;
        public const float DefaultEmoteDurationSeconds = 1.10f;
        public const float DefaultOverheadY = 1.125f;

        private sealed class EmoteSlot
        {
            public SpriteRenderer Renderer;
            public Transform FollowTarget;
            public bool FollowsCharacter;
            public Vector3 StaticWorldPos;
            public float OverheadY;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        private static RpgLiveCharacterEmotionBubbleOverhaul activeInstance;
        private static readonly Dictionary<RpgEmoteKind, Texture2D> CachedTextures = new Dictionary<RpgEmoteKind, Texture2D>();
        private static readonly Dictionary<RpgEmoteKind, Sprite> CachedSprites = new Dictionary<RpgEmoteKind, Sprite>();

        private readonly List<EmoteSlot> pool = new List<EmoteSlot>(MaxPooledEmotes);

        public int ActiveEmoteCount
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
            CachedTextures.Clear();
            CachedSprites.Clear();
        }

        public static RpgLiveCharacterEmotionBubbleOverhaul Instance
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

            var host = new GameObject("RpgLiveCharacterEmotionBubbleOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveCharacterEmotionBubbleOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            foreach (var kv in CachedSprites)
                DestroyUnityObject(kv.Value);
            CachedSprites.Clear();

            foreach (var kv in CachedTextures)
                DestroyUnityObject(kv.Value);
            CachedTextures.Clear();
        }

        private static void DestroyUnityObject(UnityEngine.Object obj)
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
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
            ClearActiveEmotes();
        }

        private void Update()
        {
            if (pool.Count == 0)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepEmotes(dt);
        }

        public static bool ShowEmote(
            Transform character,
            RpgEmoteKind kind,
            float durationSeconds = DefaultEmoteDurationSeconds,
            int sortingLayerId = 0,
            int sortingOrder = 20)
        {
            if (character == null)
                return false;

            var instance = Instance;
            return instance != null &&
                instance.SpawnEmote(character, character.position, kind, durationSeconds, DefaultOverheadY, sortingLayerId, sortingOrder);
        }

        public static bool ShowEmoteAt(
            Vector3 worldPos,
            RpgEmoteKind kind,
            float durationSeconds = DefaultEmoteDurationSeconds,
            int sortingLayerId = 0,
            int sortingOrder = 20)
        {
            var instance = Instance;
            return instance != null &&
                instance.SpawnEmote(null, worldPos, kind, durationSeconds, DefaultOverheadY, sortingLayerId, sortingOrder);
        }

        public bool SpawnEmote(
            Transform followTarget,
            Vector3 fallbackWorldPos,
            RpgEmoteKind kind,
            float durationSeconds = DefaultEmoteDurationSeconds,
            float overheadY = DefaultOverheadY,
            int sortingLayerId = 0,
            int sortingOrder = 20)
        {
            EmoteSlot slot = AcquireSlot();
            if (slot == null)
                return false;

            slot.FollowTarget = followTarget;
            slot.FollowsCharacter = followTarget != null;
            slot.StaticWorldPos = fallbackWorldPos;
            slot.OverheadY = overheadY;
            slot.Elapsed = 0f;
            slot.Duration = Mathf.Max(0.25f, durationSeconds);
            slot.Active = true;

            slot.Renderer.sprite = GetOrCreateEmoteSprite(kind);
            slot.Renderer.sortingLayerID = sortingLayerId;
            slot.Renderer.sortingOrder = sortingOrder;
            slot.Renderer.enabled = true;

            ApplySlotFrame(slot, 0f);
            return true;
        }

        public void StepEmotes(float deltaTime)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                EmoteSlot slot = pool[i];
                if (!slot.Active)
                    continue;

                if (deltaTime > 0f)
                    slot.Elapsed += deltaTime;

                float t = slot.Elapsed / slot.Duration;
                // A recycled/despawned NPC is not a static bubble source.
                if (t >= 1f || (slot.FollowsCharacter &&
                    (slot.FollowTarget == null || !slot.FollowTarget.gameObject.activeInHierarchy)))
                {
                    slot.Active = false;
                    slot.FollowTarget = null;
                    slot.FollowsCharacter = false;
                    if (slot.Renderer != null)
                        slot.Renderer.enabled = false;
                    continue;
                }

                ApplySlotFrame(slot, t);
            }
        }

        public void ClearActiveEmotes()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].Active = false;
                pool[i].FollowTarget = null;
                pool[i].FollowsCharacter = false;
                if (pool[i].Renderer != null)
                    pool[i].Renderer.enabled = false;
            }
        }

        public static float EvaluatePopBounceOffsetY(float normalizedTime)
        {
            float t = Mathf.Clamp01(normalizedTime);
            if (t < 0.22f)
            {
                float pop = Mathf.Sin((t / 0.22f) * Mathf.PI);
                return Mathf.Round(pop * 0.1875f * 16f) / 16f;
            }

            float gentle = Mathf.Sin(t * Mathf.PI * 2f) * 0.0625f;
            return Mathf.Round(gentle * 16f) / 16f;
        }

        public static float EvaluateQuantizedEmoteAlpha(float normalizedTime)
        {
            float t = Mathf.Clamp01(normalizedTime);
            float raw = t < 0.12f
                ? t / 0.12f
                : (t > 0.78f ? (1f - t) / 0.22f : 1f);
            return Mathf.Round(Mathf.Clamp01(raw) * 4f) * 0.25f;
        }

        private EmoteSlot AcquireSlot()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].Active)
                    return pool[i];
            }

            if (pool.Count < MaxPooledEmotes)
            {
                var go = new GameObject("CharacterEmoteBubble_" + pool.Count, typeof(SpriteRenderer));
                go.transform.SetParent(transform, false);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.enabled = false;

                var created = new EmoteSlot
                {
                    Renderer = sr,
                    Active = false,
                };
                pool.Add(created);
                return created;
            }

            EmoteSlot oldest = pool[0];
            for (int i = 1; i < pool.Count; i++)
            {
                if (pool[i].Elapsed > oldest.Elapsed)
                    oldest = pool[i];
            }
            return oldest;
        }

        private static void ApplySlotFrame(EmoteSlot slot, float t)
        {
            Vector3 anchor = slot.FollowTarget != null ? slot.FollowTarget.position : slot.StaticWorldPos;
            float bounceY = EvaluatePopBounceOffsetY(t);
            slot.Renderer.transform.position = new Vector3(
                Mathf.Round(anchor.x * 16f) / 16f,
                Mathf.Round((anchor.y + slot.OverheadY + bounceY) * 16f) / 16f,
                anchor.z);

            Color c = Color.white;
            c.a = EvaluateQuantizedEmoteAlpha(t);
            slot.Renderer.color = c;
        }

        private static Sprite GetOrCreateEmoteSprite(RpgEmoteKind kind)
        {
            if (CachedSprites.TryGetValue(kind, out Sprite existing) && existing != null)
                return existing;

            const int w = 15;
            const int h = 13;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCharacterEmote_" + kind,
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color ink = new Color(0.18f, 0.14f, 0.12f, 1.00f);
            Color parchment = new Color(0.98f, 0.95f, 0.87f, 1.00f);
            Color shade = new Color(0.88f, 0.82f, 0.70f, 1.00f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, clear);
            }

            // Rounded pixel speech bubble body (y: 3..11, x: 1..13)
            for (int y = 3; y <= 11; y++)
            {
                for (int x = 1; x <= 13; x++)
                {
                    bool corner = (x == 1 || x == 13) && (y == 3 || y == 11);
                    if (corner)
                        continue;

                    bool border = x == 1 || x == 13 || y == 3 || y == 11 ||
                        ((x == 2 || x == 12) && (y == 4 || y == 10));
                    tex.SetPixel(x, y, border ? ink : (y == 4 ? shade : parchment));
                }
            }

            // Pointer tail at bottom center
            tex.SetPixel(6, 2, ink);
            tex.SetPixel(7, 2, parchment);
            tex.SetPixel(8, 2, ink);
            tex.SetPixel(7, 1, ink);
            tex.SetPixel(7, 3, parchment);

            DrawEmoteGlyph(tex, kind);

            tex.Apply(false, false);
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.0f), 16f);
            CachedTextures[kind] = tex;
            CachedSprites[kind] = sprite;
            return sprite;
        }

        private static void DrawEmoteGlyph(Texture2D tex, RpgEmoteKind kind)
        {
            switch (kind)
            {
                case RpgEmoteKind.Alert:
                    Color red = new Color(0.86f, 0.22f, 0.18f, 1f);
                    for (int y = 7; y <= 9; y++)
                        tex.SetPixel(7, y, red);
                    tex.SetPixel(7, 5, red);
                    break;

                case RpgEmoteKind.Question:
                    Color blue = new Color(0.20f, 0.48f, 0.80f, 1f);
                    tex.SetPixel(6, 9, blue);
                    tex.SetPixel(7, 9, blue);
                    tex.SetPixel(8, 9, blue);
                    tex.SetPixel(8, 8, blue);
                    tex.SetPixel(7, 7, blue);
                    tex.SetPixel(7, 5, blue);
                    break;

                case RpgEmoteKind.Silence:
                    Color slate = new Color(0.32f, 0.34f, 0.40f, 1f);
                    tex.SetPixel(5, 7, slate);
                    tex.SetPixel(7, 7, slate);
                    tex.SetPixel(9, 7, slate);
                    break;

                case RpgEmoteKind.Warmth:
                    Color rose = new Color(0.88f, 0.28f, 0.42f, 1f);
                    tex.SetPixel(6, 8, rose);
                    tex.SetPixel(8, 8, rose);
                    tex.SetPixel(5, 7, rose);
                    tex.SetPixel(6, 7, rose);
                    tex.SetPixel(7, 7, rose);
                    tex.SetPixel(8, 7, rose);
                    tex.SetPixel(9, 7, rose);
                    tex.SetPixel(6, 6, rose);
                    tex.SetPixel(7, 6, rose);
                    tex.SetPixel(8, 6, rose);
                    tex.SetPixel(7, 5, rose);
                    break;

                case RpgEmoteKind.Chime:
                    Color gold = new Color(0.82f, 0.56f, 0.14f, 1f);
                    tex.SetPixel(6, 6, gold);
                    tex.SetPixel(7, 6, gold);
                    tex.SetPixel(7, 7, gold);
                    tex.SetPixel(7, 8, gold);
                    tex.SetPixel(7, 9, gold);
                    tex.SetPixel(8, 9, gold);
                    tex.SetPixel(9, 8, gold);
                    break;
            }
        }
    }
}
