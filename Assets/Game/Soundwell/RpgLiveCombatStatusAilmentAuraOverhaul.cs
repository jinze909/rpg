using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen combat status ailment visual indicators (Poison bubbles,
    /// Burn flame flickers, Frost crystal shards) rendered via pooled URP 2D
    /// SpriteRenderers with FilterMode.Point and 1/16 world-unit quantization.
    /// </summary>
    public sealed class RpgLiveCombatStatusAilmentAuraOverhaul : MonoBehaviour
    {
        public enum StatusKind
        {
            Poison = 0,
            Burn = 1,
            Frost = 2
        }

        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int MaxActiveTargets = 4;
        private const int MotesPerTarget = 3;
        private const int SortingOrderAilment = 156;

        private static RpgLiveCombatStatusAilmentAuraOverhaul s_instance;
        private static Texture2D s_poisonTexture;
        private static Sprite s_poisonSprite;
        private static Texture2D s_burnTexture;
        private static Sprite s_burnSprite;
        private static Texture2D s_frostTexture;
        private static Sprite s_frostSprite;

        private sealed class ActiveAilmentSlot
        {
            public Transform Target;
            public StatusKind Kind;
            public float RemainingSeconds;
            public float Elapsed;
            public SpriteRenderer[] Motes;
        }

        private readonly List<ActiveAilmentSlot> _slots = new List<ActiveAilmentSlot>(MaxActiveTargets);

        public static RpgLiveCombatStatusAilmentAuraOverhaul Instance => s_instance;
        public int ActiveAilmentCount => _slots.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            EnsureRuntimeInstance();
        }

        public static RpgLiveCombatStatusAilmentAuraOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCombatStatusAilmentAuraOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveCombatStatusAilmentAuraOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatStatusAilmentAuraOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateStatusSprite(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Burn:
                    return GetOrCreateBurnSprite();
                case StatusKind.Frost:
                    return GetOrCreateFrostSprite();
                default:
                    return GetOrCreatePoisonSprite();
            }
        }

        public static Sprite GetOrCreatePoisonSprite()
        {
            if (s_poisonSprite != null)
            {
                return s_poisonSprite;
            }

            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgAilmentPoisonBubbleTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "..ooo..",
                ".oBMMo.",
                "oBMMMMo",
                "oMMMMMo",
                "oMDMMMo",
                ".oDDDo.",
                "..ooo.."
            };

            FillSpriteGrid(
                tex,
                rows,
                size,
                size,
                outline: new Color32(48, 22, 72, 250),
                dark: new Color32(104, 52, 152, 240),
                mid: new Color32(142, 214, 96, 245),
                bright: new Color32(226, 255, 188, 255));

            s_poisonTexture = tex;
            s_poisonSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_poisonSprite.name = "RpgAilmentPoisonBubbleSprite";
            return s_poisonSprite;
        }

        public static Sprite GetOrCreateBurnSprite()
        {
            if (s_burnSprite != null)
            {
                return s_burnSprite;
            }

            const int width = 7;
            const int height = 9;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgAilmentBurnFlameTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "...D...",
                "..DMD..",
                "..DMD..",
                ".DMMMD.",
                ".DMBMD.",
                "DMMBMMD",
                "DMBBBMD",
                ".DMBMD.",
                "..DDD.."
            };

            FillSpriteGrid(
                tex,
                rows,
                width,
                height,
                outline: new Color32(148, 32, 18, 245),
                dark: new Color32(216, 68, 28, 245),
                mid: new Color32(252, 154, 42, 250),
                bright: new Color32(255, 242, 156, 255));

            s_burnTexture = tex;
            s_burnSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_burnSprite.name = "RpgAilmentBurnFlameSprite";
            return s_burnSprite;
        }

        public static Sprite GetOrCreateFrostSprite()
        {
            if (s_frostSprite != null)
            {
                return s_frostSprite;
            }

            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgAilmentFrostCrystalTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "...B...",
                ".M.M.M.",
                "..MBM..",
                "BMBBBMB",
                "..MBM..",
                ".M.M.M.",
                "...B..."
            };

            FillSpriteGrid(
                tex,
                rows,
                size,
                size,
                outline: new Color32(46, 98, 154, 240),
                dark: new Color32(84, 156, 214, 240),
                mid: new Color32(148, 218, 252, 248),
                bright: new Color32(236, 252, 255, 255));

            s_frostTexture = tex;
            s_frostSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_frostSprite.name = "RpgAilmentFrostCrystalSprite";
            return s_frostSprite;
        }

        private static void FillSpriteGrid(
            Texture2D tex,
            string[] rows,
            int width,
            int height,
            Color32 outline,
            Color32 dark,
            Color32 mid,
            Color32 bright)
        {
            var clear = new Color32(0, 0, 0, 0);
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
                        case 'D': col = dark; break;
                        case 'M': col = mid; break;
                        case 'B': col = bright; break;
                    }
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_poisonSprite);
            DestroySafe(ref s_poisonTexture);
            DestroySafe(ref s_burnSprite);
            DestroySafe(ref s_burnTexture);
            DestroySafe(ref s_frostSprite);
            DestroySafe(ref s_frostTexture);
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
                Destroy(gameObject);
                return;
            }

            s_instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ClearAllStatuses();
            if (s_instance == this)
            {
                s_instance = null;
                ReleaseCachedSprites();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClearAllStatuses();
        }

        public bool AttachStatus(Transform target, StatusKind kind, float durationSeconds = 3.0f)
        {
            if (target == null)
            {
                return false;
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Target == target)
                {
                    _slots[i].Kind = kind;
                    _slots[i].RemainingSeconds = Mathf.Max(0.25f, durationSeconds);
                    var sprite = GetOrCreateStatusSprite(kind);
                    for (int m = 0; m < _slots[i].Motes.Length; m++)
                    {
                        if (_slots[i].Motes[m] != null)
                        {
                            _slots[i].Motes[m].sprite = sprite;
                        }
                    }

                    return true;
                }
            }

            if (_slots.Count >= MaxActiveTargets)
            {
                return false;
            }

            var slot = new ActiveAilmentSlot
            {
                Target = target,
                Kind = kind,
                RemainingSeconds = Mathf.Max(0.25f, durationSeconds),
                Elapsed = 0f,
                Motes = new SpriteRenderer[MotesPerTarget]
            };

            var moteSprite = GetOrCreateStatusSprite(kind);
            for (int m = 0; m < MotesPerTarget; m++)
            {
                var moteGo = new GameObject($"StatusAilmentMote_{_slots.Count}_{m}");
                moteGo.transform.SetParent(transform, false);
                var sr = moteGo.AddComponent<SpriteRenderer>();
                sr.sprite = moteSprite;
                sr.sortingOrder = SortingOrderAilment;
                sr.enabled = true;
                slot.Motes[m] = sr;
            }

            _slots.Add(slot);
            UpdateSlotVisuals(slot);
            return true;
        }

        public void ClearStatus(Transform target)
        {
            for (int i = _slots.Count - 1; i >= 0; i--)
            {
                if (_slots[i].Target == target)
                {
                    DestroySlotMotes(_slots[i]);
                    _slots.RemoveAt(i);
                }
            }
        }

        public void ClearAllStatuses()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                DestroySlotMotes(_slots[i]);
            }

            _slots.Clear();
        }

        private void Update()
        {
            if (_slots.Count > 0)
            {
                AdvanceAilments(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceAilments(float deltaTime)
        {
            float dt = Mathf.Max(0f, deltaTime);
            for (int i = _slots.Count - 1; i >= 0; i--)
            {
                var slot = _slots[i];
                slot.Elapsed += dt;
                slot.RemainingSeconds -= dt;

                if (slot.Target == null || slot.RemainingSeconds <= 0f)
                {
                    DestroySlotMotes(slot);
                    _slots.RemoveAt(i);
                    continue;
                }

                UpdateSlotVisuals(slot);
            }
        }

        private static void UpdateSlotVisuals(ActiveAilmentSlot slot)
        {
            Vector3 anchor = slot.Target.position;
            float fadeOut = Mathf.Clamp01(slot.RemainingSeconds / 0.35f);

            for (int m = 0; m < slot.Motes.Length; m++)
            {
                var sr = slot.Motes[m];
                if (sr == null)
                {
                    continue;
                }

                float phase = (slot.Elapsed * 0.9f + m * 0.33f) % 1f;
                Vector3 pos;
                float alpha;

                if (slot.Kind == StatusKind.Frost)
                {
                    float angle = (slot.Elapsed * 2.2f) + m * (Mathf.PI * 2f / MotesPerTarget);
                    pos = new Vector3(
                        anchor.x + Mathf.Cos(angle) * 0.45f,
                        anchor.y + 0.48f + Mathf.Sin(angle) * 0.22f,
                        0f);
                    alpha = (0.72f + 0.22f * Mathf.Sin(slot.Elapsed * 5f + m)) * fadeOut;
                }
                else if (slot.Kind == StatusKind.Burn)
                {
                    float sway = Mathf.Sin(slot.Elapsed * 7f + m * 2.1f) * 0.16f;
                    pos = new Vector3(
                        anchor.x + (m - 1) * 0.24f + sway,
                        anchor.y + 0.22f + phase * 0.72f,
                        0f);
                    alpha = Mathf.Sin(phase * Mathf.PI) * 0.92f * fadeOut;
                }
                else
                {
                    float sway = Mathf.Sin(slot.Elapsed * 3.2f + m * 1.9f) * 0.14f;
                    pos = new Vector3(
                        anchor.x + (m - 1) * 0.26f + sway,
                        anchor.y + 0.35f + phase * 0.85f,
                        0f);
                    alpha = Mathf.Sin(phase * Mathf.PI) * 0.88f * fadeOut;
                }

                sr.enabled = true;
                sr.transform.position = Quantize(pos);
                sr.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        private static void DestroySlotMotes(ActiveAilmentSlot slot)
        {
            if (slot == null || slot.Motes == null)
            {
                return;
            }

            for (int i = 0; i < slot.Motes.Length; i++)
            {
                if (slot.Motes[i] != null)
                {
                    var go = slot.Motes[i].gameObject;
                    if (Application.isPlaying)
                    {
                        Destroy(go);
                    }
                    else
                    {
                        DestroyImmediate(go);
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
