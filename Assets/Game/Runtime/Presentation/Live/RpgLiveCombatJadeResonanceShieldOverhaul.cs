using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 134: Live on-screen combat jade resonance shield ripple visual overhaul.
    /// Renders a pixel-snapped celadon-jade hex ward core, twin expanding concentric
    /// acoustic resonance ripples, and 4 orbiting jade diamond sigils when a defender
    /// guards or triggers a EchoWell resonance ward.
    /// Remains completely dormant until explicitly triggered (zero scene-wide renderer scans).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatJadeResonanceShieldOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const float DefaultDuration = 0.56f;
        public const int RippleCount = 2;
        public const int ShardCount = 4;

        private const int BaseSortingOrder = 49;

        private static RpgLiveCombatJadeResonanceShieldOverhaul s_instance;
        private static Sprite s_coreWardSprite;
        private static Sprite s_rippleRingSprite;
        private static Sprite s_shardSigilSprite;

        private readonly List<SpriteRenderer> _rippleRenderers = new List<SpriteRenderer>(RippleCount);
        private readonly List<SpriteRenderer> _shardRenderers = new List<SpriteRenderer>(ShardCount);

        private SpriteRenderer _coreShieldRenderer;
        private Transform _followTarget;
        private bool _followsTarget;
        private Vector3 _centerWorld;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _duration = DefaultDuration;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveCombatJadeResonanceShieldOverhaul Instance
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
        public SpriteRenderer CoreShieldRenderer => _coreShieldRenderer;
        public IReadOnlyList<SpriteRenderer> RippleRenderers => _rippleRenderers;
        public IReadOnlyList<SpriteRenderer> ShardRenderers => _shardRenderers;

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

            var host = new GameObject(nameof(RpgLiveCombatJadeResonanceShieldOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatJadeResonanceShieldOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying && s_instance != null && s_instance != this)
            {
                RpgPresentationMath.DestroySafe(gameObject);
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

        public void TriggerOnTransform(Transform defender, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
        {
            if (defender == null || !defender.gameObject.activeInHierarchy)
            {
                Deactivate();
                return;
            }

            _followTarget = defender;
            _followsTarget = true;
            StartPulse(defender.position, duration, sortingOrder);
        }

        public void TriggerShieldPulse(Vector3 centerWorld, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
        {
            _followTarget = null;
            _followsTarget = false;
            StartPulse(centerWorld, duration, sortingOrder);
        }

        private void StartPulse(Vector3 centerWorld, float duration, int sortingOrder)
        {
            EnsureRenderers();

            _centerWorld = QuantizePosition(centerWorld);
            _duration = Mathf.Max(0.10f, duration);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        public void StepEffect(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            if (_elapsed >= _duration)
            {
                Deactivate();
                return;
            }

            if (_followsTarget)
            {
                if (_followTarget == null || !_followTarget.gameObject.activeInHierarchy)
                {
                    Deactivate();
                    return;
                }

                _centerWorld = QuantizePosition(_followTarget.position);
            }

            ApplyVisualState(NormalizedProgress);
        }

        public void Deactivate()
        {
            _active = false;
            _elapsed = 0f;
            _followTarget = null;
            _followsTarget = false;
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
            DestroySpriteAndTexture(ref s_coreWardSprite);
            DestroySpriteAndTexture(ref s_rippleRingSprite);
            DestroySpriteAndTexture(ref s_shardSigilSprite);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _coreShieldRenderer != null &&
                _rippleRenderers.Count == RippleCount && _shardRenderers.Count == ShardCount)
            {
                return;
            }

            _rippleRenderers.Clear();
            _shardRenderers.Clear();

            EnsureCachedSprites();

            _coreShieldRenderer = CreateChildRenderer("JadeWardCore", s_coreWardSprite);

            for (int i = 0; i < RippleCount; i++)
            {
                _rippleRenderers.Add(CreateChildRenderer($"JadeResonanceRipple_{i}", s_rippleRingSprite));
            }

            for (int i = 0; i < ShardCount; i++)
            {
                _shardRenderers.Add(CreateChildRenderer($"JadeShardSigil_{i}", s_shardSigilSprite));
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
            // 1. Inner celadon-jade hex ward core
            if (_coreShieldRenderer != null)
            {
                float coreScale = Mathf.Lerp(0.86f, 1.12f, Mathf.Sin(t * Mathf.PI * 0.65f));
                float coreAlpha = Mathf.Clamp01(1f - Mathf.Pow(t, 1.8f)) * 0.78f;

                _coreShieldRenderer.transform.position = _centerWorld;
                _coreShieldRenderer.transform.localScale = new Vector3(coreScale, coreScale, 1f);
                _coreShieldRenderer.sortingOrder = _sortingOrder;
                _coreShieldRenderer.color = new Color(0.54f, 0.96f, 0.80f, coreAlpha);
                _coreShieldRenderer.enabled = coreAlpha > 0.01f;
            }

            // 2. Twin staggered expanding concentric jade acoustic resonance ripples
            for (int i = 0; i < _rippleRenderers.Count; i++)
            {
                var sr = _rippleRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float localT = Mathf.Clamp01((t - i * 0.14f) / (1f - i * 0.14f));
                float scale = Mathf.Lerp(0.70f + i * 0.12f, 1.85f + i * 0.25f, localT);
                float alpha = Mathf.Clamp01(1f - localT) * (i == 0 ? 0.85f : 0.62f);

                sr.transform.position = _centerWorld;
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.sortingOrder = _sortingOrder + 1 + i;
                sr.color = new Color(0.42f, 0.95f, 0.78f, alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 3. Four orbiting bright jade diamond sigils along the shield perimeter
            float orbitRadius = Mathf.Lerp(9f, 15f, t) * PixelStep;
            float baseOrbitRad = t * Mathf.PI * 1.15f;
            for (int i = 0; i < _shardRenderers.Count; i++)
            {
                var sr = _shardRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float angle = baseOrbitRad + i * (Mathf.PI * 0.5f);
                Vector3 offset = new Vector3(
                    Mathf.Cos(angle) * orbitRadius,
                    Mathf.Sin(angle) * orbitRadius * 0.82f,
                    0f);
                float alpha = Mathf.Clamp01(1f - Mathf.Pow(t, 1.5f)) * 0.92f;

                sr.transform.position = QuantizePosition(_centerWorld + offset);
                sr.transform.localScale = Vector3.one;
                sr.sortingOrder = _sortingOrder + 1 + RippleCount + i;
                sr.color = new Color(0.76f, 1.00f, 0.90f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_coreShieldRenderer != null)
            {
                _coreShieldRenderer.enabled = enabledState;
            }

            for (int i = 0; i < _rippleRenderers.Count; i++)
            {
                if (_rippleRenderers[i] != null)
                {
                    _rippleRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _shardRenderers.Count; i++)
            {
                if (_shardRenderers[i] != null)
                {
                    _shardRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_coreWardSprite == null)
            {
                s_coreWardSprite = BuildCoreWardSprite();
            }

            if (s_rippleRingSprite == null)
            {
                s_rippleRingSprite = BuildRippleRingSprite();
            }

            if (s_shardSigilSprite == null)
            {
                s_shardSigilSprite = BuildShardSigilSprite();
            }
        }

        private static Sprite BuildCoreWardSprite()
        {
            const int size = 18;
            var tex = CreatePointTexture(size, size);
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - center);
                    float dy = Mathf.Abs(y - center);
                    float hexMetric = Mathf.Max(dy, dx * 0.866f + dy * 0.5f);

                    if (hexMetric >= 6.4f && hexMetric <= 7.8f)
                    {
                        pixels[y * size + x] = new Color32(198, 255, 232, 240);
                    }
                    else if (hexMetric < 6.4f)
                    {
                        byte fillAlpha = (byte)Mathf.RoundToInt(Mathf.Lerp(95f, 38f, hexMetric / 6.4f));
                        pixels[y * size + x] = new Color32(96, 224, 178, fillAlpha);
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

        private static Sprite BuildRippleRingSprite()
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
                    if (dist >= 9.4f && dist <= 11.1f)
                    {
                        pixels[y * size + x] = new Color32(162, 252, 218, 230);
                    }
                    else if (dist >= 8.2f && dist < 9.4f)
                    {
                        pixels[y * size + x] = new Color32(94, 218, 176, 115);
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

        private static Sprite BuildShardSigilSprite()
        {
            const int size = 5;
            var tex = CreatePointTexture(size, size);
            var pixels = new Color32[size * size];
            float center = 2f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 1.01f)
                    {
                        pixels[y * size + x] = new Color32(236, 255, 246, 255);
                    }
                    else if (manhattan <= 2.01f)
                    {
                        pixels[y * size + x] = new Color32(128, 242, 198, 185);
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
