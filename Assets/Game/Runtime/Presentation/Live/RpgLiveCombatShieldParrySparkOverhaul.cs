using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen combat shield-block and perfect-parry visual feedback:
    /// 13x15 pixel-art heater-shield ward crest, 16x16 hexagonal deflection ring,
    /// and 5 metallic ricochet spark glints rendered via pooled URP 2D SpriteRenderers
    /// with 1/16 world-unit pixel quantization.
    /// Supports concurrent bursts (up to <see cref="MaxConcurrentGuards"/>) so
    /// back-to-back multi-enemy shield blocks in the same turn never interrupt earlier sparks.
    /// </summary>
    public sealed class RpgLiveCombatShieldParrySparkOverhaul : MonoBehaviour
    {
        public const int MaxConcurrentGuards = 4;

        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int RicochetCount = 5;
        private const float DefaultDurationSeconds = 0.48f;
        private const int SortingOrderHexRing = 157;
        private const int SortingOrderShield = 159;
        private const int SortingOrderRicochet = 161;

        private static readonly Vector2[] RicochetDirections = CreateRicochetDirections();
        private static readonly float[] RicochetAnglesDeg = CreateRicochetAngles();

        private sealed class GuardSlot
        {
            public SpriteRenderer ShieldRenderer;
            public SpriteRenderer HexRingRenderer;
            public SpriteRenderer[] RicochetRenderers;
            public bool Active;
            public ulong ActivationOrder;
            public bool IsPerfectParry;
            public float Elapsed;
            public float Duration;
            public Vector3 Origin;
        }

        private static RpgLiveCombatShieldParrySparkOverhaul s_instance;
        private static Texture2D s_shieldTexture;
        private static Sprite s_shieldSprite;
        private static Texture2D s_hexRingTexture;
        private static Sprite s_hexRingSprite;
        private static Texture2D s_ricochetTexture;
        private static Sprite s_ricochetSprite;

        private readonly List<GuardSlot> _slots = new List<GuardSlot>(MaxConcurrentGuards);
        private ulong _activationOrder;

        public static RpgLiveCombatShieldParrySparkOverhaul Instance =>
            RpgLazyEffectHost.CanCreate ? EnsureRuntimeInstance() : s_instance;

        public int ActiveGuardCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (_slots[i].Active)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool IsGuardActive => ActiveGuardCount > 0;

        public float GuardElapsed
        {
            get
            {
                float maxElapsed = 0f;
                for (int i = 0; i < _slots.Count; i++)
                {
                    GuardSlot slot = _slots[i];
                    if (slot.Active && slot.Elapsed > maxElapsed)
                    {
                        maxElapsed = slot.Elapsed;
                    }
                }

                return maxElapsed;
            }
        }

        private static Vector2[] CreateRicochetDirections()
        {
            var dirs = new Vector2[RicochetCount];
            for (int i = 0; i < RicochetCount; i++)
            {
                float angleRad = (-55f + i * 28f) * Mathf.Deg2Rad;
                dirs[i] = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
            }

            return dirs;
        }

        private static float[] CreateRicochetAngles()
        {
            var angles = new float[RicochetCount];
            for (int i = 0; i < RicochetCount; i++)
            {
                angles[i] = -55f + i * 28f;
            }

            return angles;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        public static RpgLiveCombatShieldParrySparkOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCombatShieldParrySparkOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            if (!RpgLazyEffectHost.CanCreate)
            {
                return null;
            }

            var go = new GameObject("RpgLiveCombatShieldParrySparkOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatShieldParrySparkOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateShieldSprite()
        {
            if (s_shieldSprite != null)
            {
                return s_shieldSprite;
            }

            const int width = 13;
            const int height = 15;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgGuardShieldCrestTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(34, 46, 64, 255);
            var steelDark = new Color32(84, 126, 168, 245);
            var steelMid = new Color32(142, 194, 232, 250);
            var steelBright = new Color32(220, 244, 255, 255);
            var goldBoss = new Color32(246, 206, 102, 255);

            string[] rows =
            {
                "..ooooooooo..",
                ".oBBBBBBBBBo.",
                "oBMMMMMMMMMBo",
                "oBMMBBBBBMMBo",
                "oBMMBGGGBMMBo",
                "oBMMBGGGBMMBo",
                "oBMMBBBBBMMBo",
                "oBMMMMMMMMMBo",
                ".oDMMMMMMMDoo",
                ".oDDMMMMMDDo.",
                "..oDDMMMDDoo.",
                "...oDDMDDoo..",
                "....oDDDo....",
                ".....oDo.....",
                "......o......"
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                string line = rows[row];
                for (int x = 0; x < width; x++)
                {
                    char c = x < line.Length ? line[x] : '.';
                    Color32 col = clear;
                    switch (c)
                    {
                        case 'o': col = outline; break;
                        case 'D': col = steelDark; break;
                        case 'M': col = steelMid; break;
                        case 'B': col = steelBright; break;
                        case 'G': col = goldBoss; break;
                    }
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_shieldTexture = tex;
            s_shieldSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_shieldSprite.name = "RpgGuardShieldCrestSprite";
            return s_shieldSprite;
        }

        public static Sprite GetOrCreateHexRingSprite()
        {
            if (s_hexRingSprite != null)
            {
                return s_hexRingSprite;
            }

            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgGuardHexRingTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outer = new Color32(146, 214, 248, 210);
            var inner = new Color32(236, 250, 255, 245);

            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float maxR = size * 0.44f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - c);
                    float dy = Mathf.Abs(y - c);
                    float hexDist = Mathf.Max(dx, dx * 0.5f + dy * 0.866f);
                    if (hexDist >= maxR - 1.4f && hexDist <= maxR + 0.35f)
                    {
                        pixels[y * size + x] = hexDist >= maxR - 0.5f ? outer : inner;
                    }
                    else
                    {
                        pixels[y * size + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_hexRingTexture = tex;
            s_hexRingSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_hexRingSprite.name = "RpgGuardHexRingSprite";
            return s_hexRingSprite;
        }

        public static Sprite GetOrCreateRicochetSprite()
        {
            if (s_ricochetSprite != null)
            {
                return s_ricochetSprite;
            }

            const int width = 5;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgGuardRicochetSparkTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var warm = new Color32(252, 220, 126, 225);
            var core = new Color32(255, 255, 248, 255);

            string[] rows =
            {
                "..w..",
                "wwccc",
                "..w.."
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char c = rows[row][x];
                    pixels[y * width + x] = c == 'c' ? core : (c == 'w' ? warm : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_ricochetTexture = tex;
            s_ricochetSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_ricochetSprite.name = "RpgGuardRicochetSparkSprite";
            return s_ricochetSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_shieldSprite);
            DestroySafe(ref s_shieldTexture);
            DestroySafe(ref s_hexRingSprite);
            DestroySafe(ref s_hexRingTexture);
            DestroySafe(ref s_ricochetSprite);
            DestroySafe(ref s_ricochetTexture);
        }

        private static void DestroySafe<T>(ref T obj) where T : Object
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }

            obj = null;
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }

            s_instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EnsureSlot0Initialized();
            HideAllVisuals();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (s_instance == this)
            {
                s_instance = null;
                ReleaseCachedSprites();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopGuard();
        }

        private void EnsureSlot0Initialized()
        {
            if (_slots.Count > 0)
            {
                return;
            }

            _slots.Add(CreateSlot(0));
        }

        private GuardSlot CreateSlot(int slotIndex)
        {
            string suffix = slotIndex == 0 ? string.Empty : $"_{slotIndex}";

            var ringGo = new GameObject("GuardHexDeflectionRing" + suffix);
            ringGo.transform.SetParent(transform, false);
            var hexRingRenderer = ringGo.AddComponent<SpriteRenderer>();
            RpgLiveCombatEffectMaterial.Apply(hexRingRenderer);
            hexRingRenderer.sprite = GetOrCreateHexRingSprite();
            hexRingRenderer.sortingOrder = SortingOrderHexRing;
            hexRingRenderer.enabled = false;

            var shieldGo = new GameObject("GuardShieldWardCrest" + suffix);
            shieldGo.transform.SetParent(transform, false);
            var shieldRenderer = shieldGo.AddComponent<SpriteRenderer>();
            RpgLiveCombatEffectMaterial.Apply(shieldRenderer);
            shieldRenderer.sprite = GetOrCreateShieldSprite();
            shieldRenderer.sortingOrder = SortingOrderShield;
            shieldRenderer.enabled = false;

            var ricochetRenderers = new SpriteRenderer[RicochetCount];
            var sparkSprite = GetOrCreateRicochetSprite();
            for (int i = 0; i < RicochetCount; i++)
            {
                string sparkName = slotIndex == 0
                    ? $"GuardRicochetSpark_{i}"
                    : $"GuardRicochetSpark_{slotIndex}_{i}";
                var spGo = new GameObject(sparkName);
                spGo.transform.SetParent(transform, false);
                var sr = spGo.AddComponent<SpriteRenderer>();
                RpgLiveCombatEffectMaterial.Apply(sr);
                sr.sprite = sparkSprite;
                sr.sortingOrder = SortingOrderRicochet;
                sr.enabled = false;
                ricochetRenderers[i] = sr;
            }

            return new GuardSlot
            {
                ShieldRenderer = shieldRenderer,
                HexRingRenderer = hexRingRenderer,
                RicochetRenderers = ricochetRenderers,
                Duration = DefaultDurationSeconds
            };
        }

        private GuardSlot AcquireSlot()
        {
            EnsureSlot0Initialized();

            for (int i = 0; i < _slots.Count; i++)
            {
                if (!_slots[i].Active)
                {
                    return _slots[i];
                }
            }

            if (_slots.Count < MaxConcurrentGuards)
            {
                GuardSlot created = CreateSlot(_slots.Count);
                _slots.Add(created);
                return created;
            }

            GuardSlot oldest = _slots[0];
            for (int i = 1; i < _slots.Count; i++)
            {
                if (_slots[i].ActivationOrder < oldest.ActivationOrder)
                {
                    oldest = _slots[i];
                }
            }

            return oldest;
        }

        public void TriggerShieldBlock(Vector3 worldPosition, bool isPerfectParry = false, float durationSeconds = DefaultDurationSeconds)
        {
            GuardSlot slot = AcquireSlot();
            slot.Origin = worldPosition;
            slot.IsPerfectParry = isPerfectParry;
            slot.Duration = Mathf.Max(0.18f, durationSeconds);
            slot.Elapsed = 0f;
            slot.ActivationOrder = ++_activationOrder;
            slot.Active = true;
            ApplyFrame(slot, 0f);
        }

        public void StopGuard()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                GuardSlot slot = _slots[i];
                slot.Active = false;
                slot.Elapsed = 0f;
                HideSlotVisuals(slot);
            }
        }

        private void Update()
        {
            if (IsGuardActive)
            {
                AdvanceGuard(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceGuard(float deltaTime)
        {
            float dt = Mathf.Max(0f, deltaTime);
            for (int i = 0; i < _slots.Count; i++)
            {
                GuardSlot slot = _slots[i];
                if (!slot.Active)
                {
                    continue;
                }

                slot.Elapsed += dt;
                float t = slot.Elapsed / slot.Duration;
                if (t >= 1f)
                {
                    slot.Active = false;
                    slot.Elapsed = 0f;
                    HideSlotVisuals(slot);
                    continue;
                }

                ApplyFrame(slot, t);
            }
        }

        private static void ApplyFrame(GuardSlot slot, float t)
        {
            if (slot.ShieldRenderer == null || slot.HexRingRenderer == null || slot.RicochetRenderers == null)
            {
                return;
            }

            Color shieldTint = slot.IsPerfectParry
                ? new Color(1.0f, 0.96f, 0.72f, 1f)
                : Color.white;

            // Heater-shield ward crest pop & settle
            slot.ShieldRenderer.enabled = true;
            float shieldScale = t < 0.22f
                ? Mathf.Lerp(0.65f, 1.18f, t / 0.22f)
                : Mathf.Lerp(1.18f, 0.96f, (t - 0.22f) / 0.78f);
            float shieldAlpha = 1f - Mathf.Pow(t, 2.0f);
            slot.ShieldRenderer.transform.position = Quantize(new Vector3(slot.Origin.x, slot.Origin.y + 0.15f, 0f));
            slot.ShieldRenderer.transform.localScale = new Vector3(shieldScale, shieldScale, 1f);
            slot.ShieldRenderer.color = new Color(shieldTint.r, shieldTint.g, shieldTint.b, shieldAlpha);

            // Expanding hexagonal deflection ring
            slot.HexRingRenderer.enabled = true;
            float ringScale = Mathf.Lerp(0.6f, slot.IsPerfectParry ? 1.95f : 1.55f, Mathf.Sqrt(t));
            float ringAlpha = (1f - t) * (slot.IsPerfectParry ? 0.92f : 0.76f);
            slot.HexRingRenderer.transform.position = Quantize(new Vector3(slot.Origin.x, slot.Origin.y + 0.15f, 0f));
            slot.HexRingRenderer.transform.localScale = new Vector3(ringScale, ringScale, 1f);
            slot.HexRingRenderer.color = new Color(shieldTint.r, shieldTint.g, shieldTint.b, ringAlpha);

            // 5 ricochet metallic spark glints
            for (int i = 0; i < RicochetCount; i++)
            {
                var sr = slot.RicochetRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                sr.enabled = true;
                float dist = Mathf.Lerp(0.16f, slot.IsPerfectParry ? 1.32f : 0.95f, Mathf.Sqrt(t));
                Vector2 dir = RicochetDirections[i];
                sr.transform.position = Quantize(new Vector3(slot.Origin.x + dir.x * dist, slot.Origin.y + 0.15f + dir.y * dist, 0f));
                sr.transform.rotation = Quaternion.Euler(0f, 0f, RicochetAnglesDeg[i]);
                float scale = Mathf.Lerp(1.1f, 0.5f, t);
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.color = new Color(1f, slot.IsPerfectParry ? 0.96f : 0.92f, 0.82f, (1f - t) * 0.95f);
            }
        }

        private void HideAllVisuals()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                HideSlotVisuals(_slots[i]);
            }
        }

        private static void HideSlotVisuals(GuardSlot slot)
        {
            if (slot == null)
            {
                return;
            }

            if (slot.ShieldRenderer != null)
            {
                slot.ShieldRenderer.enabled = false;
            }

            if (slot.HexRingRenderer != null)
            {
                slot.HexRingRenderer.enabled = false;
            }

            if (slot.RicochetRenderers != null)
            {
                for (int i = 0; i < slot.RicochetRenderers.Length; i++)
                {
                    if (slot.RicochetRenderers[i] != null)
                    {
                        slot.RicochetRenderers[i].enabled = false;
                    }
                }
            }
        }

        private static Vector3 Quantize(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x / QuantizeStep) * QuantizeStep,
                Mathf.Round(pos.y / QuantizeStep) * QuantizeStep,
                pos.z);
        }
    }
}
