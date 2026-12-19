using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen combat armor-break / guard-shatter feedback:
    /// splitting 7x13 cracked shield halves with crimson fissure edge and
    /// 4 tumbling 4x4 armor splinter shards rendered via pooled URP 2D SpriteRenderers
    /// with FilterMode.Point and 1/16 world-unit pixel quantization.
    /// Supports concurrent bursts (up to <see cref="MaxConcurrentShatters"/>) so
    /// multi-enemy guard breaks in the same turn never interrupt earlier shatters.
    /// </summary>
    public sealed class RpgLiveCombatArmorBreakShatterOverhaul : MonoBehaviour
    {
        public const int MaxConcurrentShatters = 4;

        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int SplinterCount = 4;
        private const float DefaultDurationSeconds = 0.62f;
        private const int SortingOrderHalves = 159;
        private const int SortingOrderSplinters = 161;

        private static readonly Vector2[] SplinterVelocities =
        {
            new Vector2(-1.35f, 1.15f),
            new Vector2(1.35f, 1.10f),
            new Vector2(-0.95f, 0.55f),
            new Vector2(0.95f, 0.60f)
        };

        private sealed class ShatterSlot
        {
            public SpriteRenderer LeftHalfRenderer;
            public SpriteRenderer RightHalfRenderer;
            public SpriteRenderer[] SplinterRenderers;
            public bool Active;
            public ulong ActivationOrder;
            public float Elapsed;
            public float Duration;
            public Vector3 Origin;
            public Transform FollowTarget;
            public Vector3 FollowOffset;
        }

        private static RpgLiveCombatArmorBreakShatterOverhaul s_instance;
        private static Texture2D s_leftHalfTexture;
        private static Sprite s_leftHalfSprite;
        private static Texture2D s_rightHalfTexture;
        private static Sprite s_rightHalfSprite;
        private static Texture2D s_splinterTexture;
        private static Sprite s_splinterSprite;

        private readonly List<ShatterSlot> _slots = new List<ShatterSlot>(MaxConcurrentShatters);
        private ulong _activationOrder;

        public static RpgLiveCombatArmorBreakShatterOverhaul Instance =>
            RpgLazyEffectHost.CanCreate ? EnsureRuntimeInstance() : s_instance;

        public int ActiveShatterCount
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

        public bool IsShatterActive => ActiveShatterCount > 0;

        public float ShatterElapsed
        {
            get
            {
                float maxElapsed = 0f;
                for (int i = 0; i < _slots.Count; i++)
                {
                    ShatterSlot slot = _slots[i];
                    if (slot.Active && slot.Elapsed > maxElapsed)
                    {
                        maxElapsed = slot.Elapsed;
                    }
                }

                return maxElapsed;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        public static RpgLiveCombatArmorBreakShatterOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCombatArmorBreakShatterOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            if (!RpgLazyEffectHost.CanCreate)
            {
                return null;
            }

            var go = new GameObject("RpgLiveCombatArmorBreakShatterOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatArmorBreakShatterOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateLeftHalfSprite()
        {
            if (s_leftHalfSprite != null)
            {
                return s_leftHalfSprite;
            }

            const int width = 7;
            const int height = 13;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgArmorBreakLeftHalfTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "..ooooC",
                ".oBBBBc",
                "oBMMMc.",
                "oBMMMc.",
                "oBMMMC.",
                "oBMMMc.",
                "oDMMc..",
                ".oDMc..",
                ".oDDc..",
                "..oDC..",
                "...oc..",
                "....c..",
                "......."
            };

            FillShatterGrid(tex, rows, width, height);
            s_leftHalfTexture = tex;
            s_leftHalfSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.8f, 0.5f), PixelsPerUnit);
            s_leftHalfSprite.name = "RpgArmorBreakLeftHalfSprite";
            return s_leftHalfSprite;
        }

        public static Sprite GetOrCreateRightHalfSprite()
        {
            if (s_rightHalfSprite != null)
            {
                return s_rightHalfSprite;
            }

            const int width = 7;
            const int height = 13;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgArmorBreakRightHalfTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "Coooo..",
                "cBBBBo.",
                ".cMMMBo",
                ".cMMMBo",
                ".CMMMBo",
                ".cMMMBo",
                "..cMMDo",
                "..cMDo.",
                "..cDDo.",
                "..CDo..",
                "..co...",
                "..c....",
                "......."
            };

            FillShatterGrid(tex, rows, width, height);
            s_rightHalfTexture = tex;
            s_rightHalfSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.2f, 0.5f), PixelsPerUnit);
            s_rightHalfSprite.name = "RpgArmorBreakRightHalfSprite";
            return s_rightHalfSprite;
        }

        public static Sprite GetOrCreateSplinterSprite()
        {
            if (s_splinterSprite != null)
            {
                return s_splinterSprite;
            }

            const int size = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgArmorBreakSplinterTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                ".oo.",
                "oBBo",
                "oDCo",
                ".oo."
            };

            FillShatterGrid(tex, rows, size, size);
            s_splinterTexture = tex;
            s_splinterSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_splinterSprite.name = "RpgArmorBreakSplinterSprite";
            return s_splinterSprite;
        }

        private static void FillShatterGrid(Texture2D tex, string[] rows, int width, int height)
        {
            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(46, 36, 34, 255);
            var dark = new Color32(114, 118, 128, 245);
            var mid = new Color32(166, 174, 186, 250);
            var bright = new Color32(226, 232, 240, 255);
            var crackHot = new Color32(252, 112, 68, 255);
            var crackCore = new Color32(255, 224, 128, 255);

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
                        case 'c': col = crackHot; break;
                        case 'C': col = crackCore; break;
                    }
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_leftHalfSprite);
            DestroySafe(ref s_leftHalfTexture);
            DestroySafe(ref s_rightHalfSprite);
            DestroySafe(ref s_rightHalfTexture);
            DestroySafe(ref s_splinterSprite);
            DestroySafe(ref s_splinterTexture);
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
            StopShatter();
        }

        private void EnsureSlot0Initialized()
        {
            if (_slots.Count > 0)
            {
                return;
            }

            _slots.Add(CreateSlot(0));
        }

        private ShatterSlot CreateSlot(int slotIndex)
        {
            string suffix = slotIndex == 0 ? string.Empty : $"_{slotIndex}";

            var leftGo = new GameObject("ArmorBreakLeftHalf" + suffix);
            leftGo.transform.SetParent(transform, false);
            var leftHalfRenderer = leftGo.AddComponent<SpriteRenderer>();
            RpgLiveCombatEffectMaterial.Apply(leftHalfRenderer);
            leftHalfRenderer.sprite = GetOrCreateLeftHalfSprite();
            leftHalfRenderer.sortingOrder = SortingOrderHalves;
            leftHalfRenderer.enabled = false;

            var rightGo = new GameObject("ArmorBreakRightHalf" + suffix);
            rightGo.transform.SetParent(transform, false);
            var rightHalfRenderer = rightGo.AddComponent<SpriteRenderer>();
            RpgLiveCombatEffectMaterial.Apply(rightHalfRenderer);
            rightHalfRenderer.sprite = GetOrCreateRightHalfSprite();
            rightHalfRenderer.sortingOrder = SortingOrderHalves;
            rightHalfRenderer.enabled = false;

            var splinterRenderers = new SpriteRenderer[SplinterCount];
            var splinterSprite = GetOrCreateSplinterSprite();
            for (int i = 0; i < SplinterCount; i++)
            {
                string splinterName = slotIndex == 0
                    ? $"ArmorBreakSplinter_{i}"
                    : $"ArmorBreakSplinter_{slotIndex}_{i}";
                var spGo = new GameObject(splinterName);
                spGo.transform.SetParent(transform, false);
                var sr = spGo.AddComponent<SpriteRenderer>();
                RpgLiveCombatEffectMaterial.Apply(sr);
                sr.sprite = splinterSprite;
                sr.sortingOrder = SortingOrderSplinters;
                sr.enabled = false;
                splinterRenderers[i] = sr;
            }

            return new ShatterSlot
            {
                LeftHalfRenderer = leftHalfRenderer,
                RightHalfRenderer = rightHalfRenderer,
                SplinterRenderers = splinterRenderers,
                Duration = DefaultDurationSeconds
            };
        }

        private ShatterSlot AcquireSlot()
        {
            EnsureSlot0Initialized();

            for (int i = 0; i < _slots.Count; i++)
            {
                if (!_slots[i].Active)
                {
                    return _slots[i];
                }
            }

            if (_slots.Count < MaxConcurrentShatters)
            {
                ShatterSlot created = CreateSlot(_slots.Count);
                _slots.Add(created);
                return created;
            }

            ShatterSlot oldest = _slots[0];
            for (int i = 1; i < _slots.Count; i++)
            {
                if (_slots[i].ActivationOrder < oldest.ActivationOrder)
                {
                    oldest = _slots[i];
                }
            }

            return oldest;
        }

        public void TriggerArmorBreak(Vector3 worldPosition, float durationSeconds = DefaultDurationSeconds)
        {
            ShatterSlot slot = AcquireSlot();
            slot.FollowTarget = null;
            slot.FollowOffset = Vector3.zero;
            slot.Origin = worldPosition;
            ActivateSlot(slot, durationSeconds);
        }

        /// <summary>
        /// Starts a shatter anchored to a moving figure. The offset preserves
        /// the captured SpriteRenderer bounds center relative to its transform.
        /// </summary>
        public void TriggerArmorBreak(Transform followTarget, Vector3 followOffset,
            float durationSeconds = DefaultDurationSeconds)
        {
            if (followTarget == null)
                return;

            ShatterSlot slot = AcquireSlot();
            slot.FollowTarget = followTarget;
            slot.FollowOffset = followOffset;
            slot.Origin = followTarget.position + followOffset;
            ActivateSlot(slot, durationSeconds);
        }

        private void ActivateSlot(ShatterSlot slot, float durationSeconds)
        {
            slot.Duration = Mathf.Max(0.2f, durationSeconds);
            slot.Elapsed = 0f;
            slot.ActivationOrder = ++_activationOrder;
            slot.Active = true;
            ApplyFrame(slot, 0f);
        }

        public void StopShatter()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                ShatterSlot slot = _slots[i];
                slot.Active = false;
                slot.Elapsed = 0f;
                slot.FollowTarget = null;
                slot.FollowOffset = Vector3.zero;
                HideSlotVisuals(slot);
            }
        }

        private void Update()
        {
            if (IsShatterActive)
            {
                AdvanceShatter(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceShatter(float deltaTime)
        {
            float dt = Mathf.Max(0f, deltaTime);
            for (int i = 0; i < _slots.Count; i++)
            {
                ShatterSlot slot = _slots[i];
                if (!slot.Active)
                {
                    continue;
                }

                UpdateFollowAnchor(slot);
                slot.Elapsed += dt;
                float t = slot.Elapsed / slot.Duration;
                if (t >= 1f)
                {
                    slot.Active = false;
                    slot.Elapsed = 0f;
                    slot.FollowTarget = null;
                    slot.FollowOffset = Vector3.zero;
                    HideSlotVisuals(slot);
                    continue;
                }

                ApplyFrame(slot, t);
            }
        }

        private static void UpdateFollowAnchor(ShatterSlot slot)
        {
            if (slot.FollowTarget == null)
            {
                slot.FollowTarget = null;
                slot.FollowOffset = Vector3.zero;
                return;
            }

            if (!slot.FollowTarget.gameObject.activeInHierarchy)
            {
                // Keep the last world origin if the figure is hidden or removed.
                slot.FollowTarget = null;
                slot.FollowOffset = Vector3.zero;
                return;
            }

            slot.Origin = slot.FollowTarget.position + slot.FollowOffset;
        }

        private static void ApplyFrame(ShatterSlot slot, float t)
        {
            if (slot.LeftHalfRenderer == null || slot.RightHalfRenderer == null || slot.SplinterRenderers == null)
            {
                return;
            }

            float alpha = 1f - Mathf.Pow(t, 1.8f);
            float splitX = Mathf.SmoothStep(0.04f, 0.42f, t);
            float dropY = -0.35f * t * t;
            float tilt = Mathf.Lerp(0f, 26f, t);

            slot.LeftHalfRenderer.enabled = true;
            slot.LeftHalfRenderer.transform.position = Quantize(new Vector3(slot.Origin.x - splitX, slot.Origin.y + 0.35f + dropY, 0f));
            slot.LeftHalfRenderer.transform.rotation = Quaternion.Euler(0f, 0f, tilt);
            slot.LeftHalfRenderer.color = new Color(1f, 1f, 1f, alpha);

            slot.RightHalfRenderer.enabled = true;
            slot.RightHalfRenderer.transform.position = Quantize(new Vector3(slot.Origin.x + splitX, slot.Origin.y + 0.35f + dropY, 0f));
            slot.RightHalfRenderer.transform.rotation = Quaternion.Euler(0f, 0f, -tilt);
            slot.RightHalfRenderer.color = new Color(1f, 1f, 1f, alpha);

            for (int i = 0; i < SplinterCount; i++)
            {
                var sr = slot.SplinterRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                sr.enabled = true;
                Vector2 vel = SplinterVelocities[i];
                float x = slot.Origin.x + vel.x * t * 0.72f;
                float y = slot.Origin.y + 0.35f + vel.y * t * 0.65f - 1.45f * t * t;
                sr.transform.position = Quantize(new Vector3(x, y, 0f));
                sr.transform.rotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * t * 240f);
                sr.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        private void HideAllVisuals()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                HideSlotVisuals(_slots[i]);
            }
        }

        private static void HideSlotVisuals(ShatterSlot slot)
        {
            if (slot == null)
            {
                return;
            }

            if (slot.LeftHalfRenderer != null)
            {
                slot.LeftHalfRenderer.enabled = false;
            }

            if (slot.RightHalfRenderer != null)
            {
                slot.RightHalfRenderer.enabled = false;
            }

            if (slot.SplinterRenderers != null)
            {
                for (int i = 0; i < slot.SplinterRenderers.Length; i++)
                {
                    if (slot.SplinterRenderers[i] != null)
                    {
                        slot.SplinterRenderers[i].enabled = false;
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
