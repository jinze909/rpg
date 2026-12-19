using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 140 (Milestone): Live on-screen combat celestial EchoWell resonance finale burst.
    /// Renders a pixel-snapped 8-point gold-ivory celestial mandala crest, twin staggered
    /// champagne-gold and cerulean harmonic shockwave rings, and 6 spiraling starlight motes.
    /// Dormant until explicitly triggered (zero scene-wide renderer scans) and automatically
    /// deactivates if a bound target anchor Transform is destroyed or disabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatCelestialResonanceFinaleOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const float DefaultDuration = 0.64f;
        public const int RingCount = 2;
        public const int MoteCount = 6;

        private const int BaseSortingOrder = 52;

        private static RpgLiveCombatCelestialResonanceFinaleOverhaul s_instance;
        private static Sprite s_celestialCrestSprite;
        private static Sprite s_harmonicRingSprite;
        private static Sprite s_starlightMoteSprite;

        private readonly List<SpriteRenderer> _harmonicRingRenderers = new List<SpriteRenderer>(RingCount);
        private readonly List<SpriteRenderer> _starlightMoteRenderers = new List<SpriteRenderer>(MoteCount);

        private SpriteRenderer _crestRenderer;
        private Transform _followTarget;
        private bool _hasFollowTarget;
        private Vector3 _centerWorld;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _duration = DefaultDuration;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveCombatCelestialResonanceFinaleOverhaul Instance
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
        public SpriteRenderer CrestRenderer => _crestRenderer;
        public IReadOnlyList<SpriteRenderer> HarmonicRingRenderers => _harmonicRingRenderers;
        public IReadOnlyList<SpriteRenderer> StarlightMoteRenderers => _starlightMoteRenderers;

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

            var host = new GameObject(nameof(RpgLiveCombatCelestialResonanceFinaleOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatCelestialResonanceFinaleOverhaul>();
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

        public void TriggerFinaleBurst(Vector3 centerWorld, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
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
            DestroySpriteAndTexture(ref s_celestialCrestSprite);
            DestroySpriteAndTexture(ref s_harmonicRingSprite);
            DestroySpriteAndTexture(ref s_starlightMoteSprite);
        }

        private void TriggerInternal(Vector3 centerWorld, float duration, int sortingOrder)
        {
            EnsureRenderers();

            _centerWorld = QuantizePosition(centerWorld);
            _duration = Mathf.Max(0.12f, duration);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _crestRenderer != null &&
                _harmonicRingRenderers.Count == RingCount && _starlightMoteRenderers.Count == MoteCount)
            {
                return;
            }

            _harmonicRingRenderers.Clear();
            _starlightMoteRenderers.Clear();

            EnsureCachedSprites();

            _crestRenderer = CreateChildRenderer("CelestialResonanceCrest", s_celestialCrestSprite);

            for (int i = 0; i < RingCount; i++)
            {
                _harmonicRingRenderers.Add(CreateChildRenderer($"CelestialHarmonicRing_{i}", s_harmonicRingSprite));
            }

            for (int i = 0; i < MoteCount; i++)
            {
                _starlightMoteRenderers.Add(CreateChildRenderer($"CelestialStarlightMote_{i}", s_starlightMoteSprite));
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
            float easeOut = 1f - Mathf.Pow(1f - t, 2.1f);

            // 1. Radiant 8-point gold-ivory celestial mandala crest
            if (_crestRenderer != null)
            {
                float crestScale = Mathf.Lerp(0.65f, 1.38f, easeOut);
                float crestAlpha = Mathf.Clamp01(1f - Mathf.Pow(t, 1.65f)) * 0.96f;

                _crestRenderer.transform.position = _centerWorld;
                _crestRenderer.transform.rotation = Quaternion.Euler(0f, 0f, t * 36f);
                _crestRenderer.transform.localScale = new Vector3(crestScale, crestScale, 1f);
                _crestRenderer.sortingOrder = _sortingOrder + RingCount;
                _crestRenderer.color = new Color(1.00f, 0.94f, 0.72f, crestAlpha);
                _crestRenderer.enabled = crestAlpha > 0.01f;
            }

            // 2. Twin staggered champagne-gold & cerulean-silver harmonic rings
            for (int i = 0; i < _harmonicRingRenderers.Count; i++)
            {
                var sr = _harmonicRingRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float localT = Mathf.Clamp01((t - i * 0.14f) / (1f - i * 0.14f));
                float ringScale = Mathf.Lerp(0.60f + i * 0.10f, 2.05f + i * 0.28f, localT);
                float alpha = Mathf.Clamp01(1f - localT) * (i == 0 ? 0.88f : 0.70f);

                sr.transform.position = _centerWorld;
                sr.transform.localScale = new Vector3(ringScale, ringScale, 1f);
                sr.sortingOrder = _sortingOrder + i;
                sr.color = i == 0
                    ? new Color(1.00f, 0.88f, 0.56f, alpha)
                    : new Color(0.64f, 0.88f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 3. Six spiraling gold-and-azure starlight motes ascending from the crest
            float spiralRadius = Mathf.Lerp(4f, 17f, easeOut) * PixelStep;
            for (int i = 0; i < _starlightMoteRenderers.Count; i++)
            {
                var sr = _starlightMoteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float angle = (i * (Mathf.PI * 2f / MoteCount)) + t * Mathf.PI * 1.25f;
                float riseY = t * (10f + (i % 3) * 2f) * PixelStep;
                Vector3 offset = new Vector3(
                    Mathf.Cos(angle) * spiralRadius,
                    Mathf.Sin(angle) * spiralRadius * 0.75f + riseY,
                    0f);
                float alpha = Mathf.Clamp01(1f - Mathf.Pow(t, 1.4f)) * 0.92f;

                sr.transform.position = QuantizePosition(_centerWorld + offset);
                sr.transform.localScale = Vector3.one;
                sr.sortingOrder = _sortingOrder + RingCount + 1 + i;
                sr.color = (i % 2 == 0)
                    ? new Color(1.00f, 0.95f, 0.72f, alpha)
                    : new Color(0.76f, 0.94f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_crestRenderer != null)
            {
                _crestRenderer.enabled = enabledState;
            }

            for (int i = 0; i < _harmonicRingRenderers.Count; i++)
            {
                if (_harmonicRingRenderers[i] != null)
                {
                    _harmonicRingRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _starlightMoteRenderers.Count; i++)
            {
                if (_starlightMoteRenderers[i] != null)
                {
                    _starlightMoteRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_celestialCrestSprite == null)
            {
                s_celestialCrestSprite = BuildCelestialCrestSprite();
            }

            if (s_harmonicRingSprite == null)
            {
                s_harmonicRingSprite = BuildHarmonicRingSprite();
            }

            if (s_starlightMoteSprite == null)
            {
                s_starlightMoteSprite = BuildStarlightMoteSprite();
            }
        }

        private static Sprite BuildCelestialCrestSprite()
        {
            const int size = 15;
            var tex = CreatePointTexture(size, size);
            var pixels = new Color32[size * size];
            int mid = size / 2;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Abs(x - mid);
                    int dy = Mathf.Abs(y - mid);
                    bool cardinal = dx == 0 || dy == 0;
                    bool diagonal = dx == dy && dx <= 5;

                    if (dx <= 1 && dy <= 1)
                    {
                        pixels[y * size + x] = new Color32(255, 252, 234, 255);
                    }
                    else if (cardinal && (dx + dy) <= 7)
                    {
                        pixels[y * size + x] = new Color32(255, 224, 124, 240);
                    }
                    else if (diagonal)
                    {
                        pixels[y * size + x] = new Color32(158, 220, 255, 210);
                    }
                    else if (dx + dy == 3)
                    {
                        pixels[y * size + x] = new Color32(255, 236, 168, 170);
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

        private static Sprite BuildHarmonicRingSprite()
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
                        pixels[y * size + x] = new Color32(255, 246, 216, 235);
                    }
                    else if (dist >= 8.4f && dist < 9.6f)
                    {
                        pixels[y * size + x] = new Color32(246, 214, 138, 125);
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

        private static Sprite BuildStarlightMoteSprite()
        {
            const int size = 5;
            var tex = CreatePointTexture(size, size);
            var pixels = new Color32[size * size];
            int mid = 2;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int manhattan = Mathf.Abs(x - mid) + Mathf.Abs(y - mid);
                    if (manhattan <= 1)
                    {
                        pixels[y * size + x] = new Color32(255, 252, 238, 255);
                    }
                    else if (manhattan == 2)
                    {
                        pixels[y * size + x] = new Color32(246, 218, 148, 175);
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
