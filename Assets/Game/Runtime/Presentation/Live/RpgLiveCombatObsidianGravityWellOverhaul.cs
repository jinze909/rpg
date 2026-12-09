using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 142: Live on-screen combat obsidian gravity-well crush visual overhaul.
    /// Renders a pixel-snapped dark indigo-obsidian singularity core with amethyst rim,
    /// twin staggered inward-contracting gravity rings, and 5 inward-spiraling debris shards.
    /// Dormant until explicitly triggered (zero scene-wide renderer scans) and automatically
    /// deactivates if a bound target Transform is destroyed or disabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatObsidianGravityWellOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const float DefaultDuration = 0.54f;
        public const int RingCount = 2;
        public const int ShardCount = 5;

        private const int BaseSortingOrder = 51;

        private static RpgLiveCombatObsidianGravityWellOverhaul s_instance;
        private static Sprite s_coreWellSprite;
        private static Sprite s_implosionRingSprite;
        private static Sprite s_debrisShardSprite;

        private readonly List<SpriteRenderer> _implosionRingRenderers = new List<SpriteRenderer>(RingCount);
        private readonly List<SpriteRenderer> _debrisShardRenderers = new List<SpriteRenderer>(ShardCount);

        private SpriteRenderer _coreWellRenderer;
        private Transform _followTarget;
        private bool _hasFollowTarget;
        private Vector3 _centerWorld;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _duration = DefaultDuration;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveCombatObsidianGravityWellOverhaul Instance
        {
            get
            {
                if (s_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    BootstrapLiveInstance();
                }

                return s_instance;
            }
        }
        public bool IsActive => _active;
        public float NormalizedProgress => _duration > 0f ? Mathf.Clamp01(_elapsed / _duration) : 0f;
        public SpriteRenderer CoreWellRenderer => _coreWellRenderer;
        public IReadOnlyList<SpriteRenderer> ImplosionRingRenderers => _implosionRingRenderers;
        public IReadOnlyList<SpriteRenderer> DebrisShardRenderers => _debrisShardRenderers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        private static void BootstrapLiveInstance()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_instance != null)
            {
                return;
            }

            var host = new GameObject(nameof(RpgLiveCombatObsidianGravityWellOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatObsidianGravityWellOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying && s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            if (s_instance == null)
            {
                s_instance = this;
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void Update()
        {
            if (!_active)
            {
                return;
            }

            StepEffect(Time.deltaTime);
        }

        public void TriggerOnTransform(Transform target, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                Deactivate();
                return;
            }

            _followTarget = target;
            _hasFollowTarget = true;
            TriggerInternal(target.position, duration, sortingOrder);
        }

        public void TriggerGravityWell(Vector3 centerWorld, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
        {
            _followTarget = null;
            _hasFollowTarget = false;
            TriggerInternal(centerWorld, duration, sortingOrder);
        }

        public void StepEffect(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            if (_hasFollowTarget && (_followTarget == null || !_followTarget.gameObject.activeInHierarchy))
            {
                Deactivate();
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            if (_elapsed >= _duration)
            {
                Deactivate();
                return;
            }

            if (_followTarget != null)
            {
                _centerWorld = QuantizePosition(_followTarget.position);
            }

            ApplyVisualState(NormalizedProgress);
        }

        public void Deactivate()
        {
            _active = false;
            _elapsed = 0f;
            _followTarget = null;
            _hasFollowTarget = false;
            SetRenderersEnabled(false);
        }

        public static Vector3 QuantizePosition(Vector3 position)
        {
            return new Vector3(
                Mathf.Round(position.x * PixelsPerUnit) * PixelStep,
                Mathf.Round(position.y * PixelsPerUnit) * PixelStep,
                position.z);
        }

        public static void ReleaseCachedSprites()
        {
            DestroySpriteAndTexture(ref s_coreWellSprite);
            DestroySpriteAndTexture(ref s_implosionRingSprite);
            DestroySpriteAndTexture(ref s_debrisShardSprite);
        }

        private void TriggerInternal(Vector3 centerWorld, float duration, int sortingOrder)
        {
            EnsureRenderers();

            _centerWorld = QuantizePosition(centerWorld);
            _duration = Mathf.Max(0.10f, duration);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _coreWellRenderer != null &&
                _implosionRingRenderers.Count == RingCount && _debrisShardRenderers.Count == ShardCount)
            {
                return;
            }

            _implosionRingRenderers.Clear();
            _debrisShardRenderers.Clear();

            EnsureCachedSprites();

            _coreWellRenderer = CreateChildRenderer("ObsidianSingularityCore", s_coreWellSprite);

            for (int i = 0; i < RingCount; i++)
            {
                _implosionRingRenderers.Add(CreateChildRenderer($"ObsidianImplosionRing_{i}", s_implosionRingSprite));
            }

            for (int i = 0; i < ShardCount; i++)
            {
                _debrisShardRenderers.Add(CreateChildRenderer($"ObsidianDebrisShard_{i}", s_debrisShardSprite));
            }

            _initialized = true;
        }

        private SpriteRenderer CreateChildRenderer(string childName, Sprite sprite)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.enabled = false;
            return sr;
        }

        private void ApplyVisualState(float t)
        {
            float easeIn = Mathf.Pow(t, 1.45f);

            // 1. Dark indigo-obsidian singularity core tightening inward
            if (_coreWellRenderer != null)
            {
                float coreScale = Mathf.Lerp(1.22f, 0.52f, easeIn);
                float coreAlpha = Mathf.Clamp01(1f - Mathf.Pow(t, 2.2f)) * 0.94f;

                _coreWellRenderer.transform.position = _centerWorld;
                _coreWellRenderer.transform.rotation = Quaternion.Euler(0f, 0f, -t * 48f);
                _coreWellRenderer.transform.localScale = new Vector3(coreScale, coreScale, 1f);
                _coreWellRenderer.sortingOrder = _sortingOrder + RingCount;
                _coreWellRenderer.color = new Color(0.86f, 0.72f, 1.00f, coreAlpha);
                _coreWellRenderer.enabled = coreAlpha > 0.01f;
            }

            // 2. Twin staggered inward-contracting gravity rings
            for (int i = 0; i < _implosionRingRenderers.Count; i++)
            {
                var sr = _implosionRingRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float localT = Mathf.Clamp01((t - i * 0.14f) / (1f - i * 0.14f));
                float scale = Mathf.Lerp(1.95f + i * 0.25f, 0.42f, localT);
                float alpha = Mathf.Sin(localT * Mathf.PI) * (i == 0 ? 0.88f : 0.68f);

                sr.transform.position = _centerWorld;
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.sortingOrder = _sortingOrder + i;
                sr.color = new Color(0.66f, 0.46f, 0.96f, alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 3. Five dark-violet crystalline shards spiraling inward into the gravity well
            float radius = Mathf.Lerp(18f, 2f, easeIn) * PixelStep;
            for (int i = 0; i < _debrisShardRenderers.Count; i++)
            {
                var sr = _debrisShardRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float angle = (i * (Mathf.PI * 2f / ShardCount)) - t * Mathf.PI * 1.6f;
                Vector3 offset = new Vector3(
                    Mathf.Cos(angle) * radius,
                    Mathf.Sin(angle) * radius * 0.80f,
                    0f);
                float alpha = Mathf.Clamp01(1f - Mathf.Pow(t, 1.8f)) * 0.92f;

                sr.transform.position = QuantizePosition(_centerWorld + offset);
                sr.transform.localScale = Vector3.one;
                sr.sortingOrder = _sortingOrder + RingCount + 1 + i;
                sr.color = new Color(0.78f, 0.62f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_coreWellRenderer != null)
            {
                _coreWellRenderer.enabled = enabledState;
            }

            for (int i = 0; i < _implosionRingRenderers.Count; i++)
            {
                if (_implosionRingRenderers[i] != null)
                {
                    _implosionRingRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _debrisShardRenderers.Count; i++)
            {
                if (_debrisShardRenderers[i] != null)
                {
                    _debrisShardRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_coreWellSprite == null)
            {
                s_coreWellSprite = BuildCoreWellSprite();
            }

            if (s_implosionRingSprite == null)
            {
                s_implosionRingSprite = BuildImplosionRingSprite();
            }

            if (s_debrisShardSprite == null)
            {
                s_debrisShardSprite = BuildDebrisShardSprite();
            }
        }

        private static Sprite BuildCoreWellSprite()
        {
            const int size = 14;
            var tex = CreatePointTexture(size, size);
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    if (dist <= 3.6f)
                    {
                        pixels[y * size + x] = new Color32(22, 14, 42, 245);
                    }
                    else if (dist <= 5.2f)
                    {
                        pixels[y * size + x] = new Color32(198, 152, 255, 235);
                    }
                    else if (dist <= 6.4f)
                    {
                        pixels[y * size + x] = new Color32(118, 72, 214, 130);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildImplosionRingSprite()
        {
            const int size = 24;
            var tex = CreatePointTexture(size, size);
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    if (dist >= 9.6f && dist <= 11.2f)
                    {
                        pixels[y * size + x] = new Color32(204, 162, 255, 230);
                    }
                    else if (dist >= 8.2f && dist < 9.6f)
                    {
                        pixels[y * size + x] = new Color32(94, 54, 178, 125);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildDebrisShardSprite()
        {
            const int size = 4;
            var tex = CreatePointTexture(size, size);
            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(42, 24, 78, 250);
            var rim = new Color32(212, 172, 255, 225);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * size + 1] = core;
            pixels[1 * size + 2] = core;
            pixels[2 * size + 1] = core;
            pixels[2 * size + 2] = rim;
            pixels[0 * size + 1] = rim;
            pixels[3 * size + 2] = rim;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Texture2D CreatePointTexture(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        private static void DestroySpriteAndTexture(ref Sprite sprite)
        {
            if (sprite == null)
            {
                return;
            }

            Texture2D tex = sprite.texture;
            if (Application.isPlaying)
            {
                Destroy(sprite);
                if (tex != null)
                {
                    Destroy(tex);
                }
            }
            else
            {
                DestroyImmediate(sprite);
                if (tex != null)
                {
                    DestroyImmediate(tex);
                }
            }

            sprite = null;
        }
    }
}
