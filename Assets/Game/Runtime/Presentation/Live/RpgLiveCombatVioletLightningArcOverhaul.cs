using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 138: Live on-screen combat violet lightning-chain arc visual overhaul.
    /// Renders pixel-snapped electric impact nodes at source and target, 3 crackling jagged
    /// violet-white arc segments bridging the discharge vector, and 4 snapping static sparks.
    /// Remains completely dormant until explicitly triggered (zero scene-wide renderer scans)
    /// and automatically deactivates if a followed combatant anchor is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatVioletLightningArcOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const float DefaultDuration = 0.36f;
        public const int NodeCount = 2;
        public const int ArcSegmentCount = 3;
        public const int SparkCount = 4;

        private const int BaseSortingOrder = 51;

        private static RpgLiveCombatVioletLightningArcOverhaul s_instance;
        private static Sprite s_impactNodeSprite;
        private static Sprite s_arcSegmentSprite;
        private static Sprite s_staticSparkSprite;

        private readonly List<SpriteRenderer> _nodeRenderers = new List<SpriteRenderer>(NodeCount);
        private readonly List<SpriteRenderer> _arcSegmentRenderers = new List<SpriteRenderer>(ArcSegmentCount);
        private readonly List<SpriteRenderer> _sparkRenderers = new List<SpriteRenderer>(SparkCount);

        private Transform _sourceTransform;
        private Transform _targetTransform;
        private bool _hasAnchorTransforms;
        private Vector3 _sourceWorld;
        private Vector3 _targetWorld;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _duration = DefaultDuration;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveCombatVioletLightningArcOverhaul Instance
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
        public IReadOnlyList<SpriteRenderer> NodeRenderers => _nodeRenderers;
        public IReadOnlyList<SpriteRenderer> ArcSegmentRenderers => _arcSegmentRenderers;
        public IReadOnlyList<SpriteRenderer> SparkRenderers => _sparkRenderers;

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

            var host = new GameObject(nameof(RpgLiveCombatVioletLightningArcOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatVioletLightningArcOverhaul>();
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

        public void TriggerBetweenTransforms(Transform source, Transform target, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
        {
            if (source == null || target == null ||
                !source.gameObject.activeInHierarchy || !target.gameObject.activeInHierarchy)
            {
                Deactivate();
                return;
            }

            _sourceTransform = source;
            _targetTransform = target;
            _hasAnchorTransforms = true;
            TriggerInternal(source.position, target.position, duration, sortingOrder);
        }

        public void TriggerLightningArc(Vector3 sourceWorld, Vector3 targetWorld, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
        {
            _sourceTransform = null;
            _targetTransform = null;
            _hasAnchorTransforms = false;
            TriggerInternal(sourceWorld, targetWorld, duration, sortingOrder);
        }

        public void StepEffect(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            if (_hasAnchorTransforms)
            {
                if (_sourceTransform == null || _targetTransform == null ||
                    !_sourceTransform.gameObject.activeInHierarchy || !_targetTransform.gameObject.activeInHierarchy)
                {
                    Deactivate();
                    return;
                }

                _sourceWorld = QuantizePosition(_sourceTransform.position);
                _targetWorld = QuantizePosition(_targetTransform.position);
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            if (_elapsed >= _duration)
            {
                Deactivate();
                return;
            }

            ApplyVisualState(NormalizedProgress);
        }

        public void Deactivate()
        {
            _active = false;
            _elapsed = 0f;
            _sourceTransform = null;
            _targetTransform = null;
            _hasAnchorTransforms = false;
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
            DestroySpriteAndTexture(ref s_impactNodeSprite);
            DestroySpriteAndTexture(ref s_arcSegmentSprite);
            DestroySpriteAndTexture(ref s_staticSparkSprite);
        }

        private void TriggerInternal(Vector3 sourceWorld, Vector3 targetWorld, float duration, int sortingOrder)
        {
            EnsureRenderers();

            _sourceWorld = QuantizePosition(sourceWorld);
            _targetWorld = QuantizePosition(targetWorld);
            _duration = Mathf.Max(0.08f, duration);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _nodeRenderers.Count == NodeCount &&
                _arcSegmentRenderers.Count == ArcSegmentCount && _sparkRenderers.Count == SparkCount)
            {
                return;
            }

            _nodeRenderers.Clear();
            _arcSegmentRenderers.Clear();
            _sparkRenderers.Clear();

            EnsureCachedSprites();

            for (int i = 0; i < NodeCount; i++)
            {
                _nodeRenderers.Add(CreateChildRenderer($"VioletLightningNode_{i}", s_impactNodeSprite));
            }

            for (int i = 0; i < ArcSegmentCount; i++)
            {
                _arcSegmentRenderers.Add(CreateChildRenderer($"VioletLightningArc_{i}", s_arcSegmentSprite));
            }

            for (int i = 0; i < SparkCount; i++)
            {
                _sparkRenderers.Add(CreateChildRenderer($"VioletStaticSpark_{i}", s_staticSparkSprite));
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
            Vector3 delta = _targetWorld - _sourceWorld;
            float dist = Mathf.Max(0.25f, delta.magnitude);
            float angleDeg = delta.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg
                : 0f;
            Vector3 perp = delta.sqrMagnitude > 0.0001f
                ? new Vector3(-delta.y, delta.x, 0f).normalized
                : Vector3.up;

            float flicker = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 6f));
            float fade = Mathf.Clamp01(1f - Mathf.Pow(t, 1.5f));

            // 1. Source & target electric flash nodes
            for (int i = 0; i < _nodeRenderers.Count; i++)
            {
                var sr = _nodeRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                Vector3 nodePos = i == 0 ? _sourceWorld : _targetWorld;
                float nodeScale = Mathf.Lerp(1.15f, 0.70f, t) * (i == 1 ? 1.15f : 0.90f);
                float alpha = fade * flicker * (i == 1 ? 0.96f : 0.78f);

                sr.transform.position = nodePos;
                sr.transform.localScale = new Vector3(nodeScale, nodeScale, 1f);
                sr.sortingOrder = _sortingOrder + ArcSegmentCount + i;
                sr.color = new Color(0.88f, 0.74f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 2. Three crackling jagged violet lightning segments bridging source to target
            float segmentScaleX = Mathf.Clamp((dist / ArcSegmentCount) * 1.10f, 0.45f, 2.5f);
            for (int i = 0; i < _arcSegmentRenderers.Count; i++)
            {
                var sr = _arcSegmentRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float frac = (i + 0.5f) / ArcSegmentCount;
                float jitterSign = ((i % 2 == 0) ? 1f : -1f) * Mathf.Sin(t * Mathf.PI * 5f + i * 1.9f);
                Vector3 pos = Vector3.Lerp(_sourceWorld, _targetWorld, frac) + perp * (jitterSign * 1.5f * PixelStep);
                float alpha = fade * flicker * 0.94f;

                sr.transform.position = QuantizePosition(pos);
                sr.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg + jitterSign * 8f);
                sr.transform.localScale = new Vector3(segmentScaleX, (i % 2 == 0) ? 1f : -1f, 1f);
                sr.sortingOrder = _sortingOrder + i;
                sr.color = new Color(0.80f, 0.58f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 3. Four snapping static sparks bursting off the target node
            float sparkDist = Mathf.Lerp(2f, 12f, t) * PixelStep;
            for (int i = 0; i < _sparkRenderers.Count; i++)
            {
                var sr = _sparkRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float sparkRad = (i * 90f + 45f) * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(sparkRad), Mathf.Sin(sparkRad), 0f) * sparkDist;
                float alpha = Mathf.Clamp01(1f - t) * 0.90f;

                sr.transform.position = QuantizePosition(_targetWorld + offset);
                sr.transform.localScale = Vector3.one;
                sr.sortingOrder = _sortingOrder + ArcSegmentCount + NodeCount + i;
                sr.color = new Color(0.92f, 0.86f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            for (int i = 0; i < _nodeRenderers.Count; i++)
            {
                if (_nodeRenderers[i] != null)
                {
                    _nodeRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _arcSegmentRenderers.Count; i++)
            {
                if (_arcSegmentRenderers[i] != null)
                {
                    _arcSegmentRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _sparkRenderers.Count; i++)
            {
                if (_sparkRenderers[i] != null)
                {
                    _sparkRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_impactNodeSprite == null)
            {
                s_impactNodeSprite = BuildImpactNodeSprite();
            }

            if (s_arcSegmentSprite == null)
            {
                s_arcSegmentSprite = BuildArcSegmentSprite();
            }

            if (s_staticSparkSprite == null)
            {
                s_staticSparkSprite = BuildStaticSparkSprite();
            }
        }

        private static Sprite BuildImpactNodeSprite()
        {
            const int size = 9;
            var tex = CreatePointTexture(size, size);
            var pixels = new Color32[size * size];
            int mid = size / 2;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Abs(x - mid);
                    int dy = Mathf.Abs(y - mid);
                    if (dx <= 1 && dy <= 1)
                    {
                        pixels[y * size + x] = new Color32(252, 244, 255, 255);
                    }
                    else if ((dx == 0 && dy <= 4) || (dy == 0 && dx <= 4))
                    {
                        pixels[y * size + x] = new Color32(198, 146, 255, 225);
                    }
                    else if (dx == 2 && dy == 2)
                    {
                        pixels[y * size + x] = new Color32(150, 92, 242, 165);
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

        private static Sprite BuildArcSegmentSprite()
        {
            const int w = 16;
            const int h = 7;
            var tex = CreatePointTexture(w, h);
            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(252, 246, 255, 255);
            var glow = new Color32(174, 108, 255, 210);

            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int[] zigY = { 3, 3, 4, 4, 5, 4, 3, 2, 1, 2, 3, 4, 5, 4, 3, 3 };
            for (int x = 0; x < w; x++)
            {
                int y = zigY[x];
                pixels[y * w + x] = core;
                if (y > 0)
                {
                    pixels[(y - 1) * w + x] = glow;
                }

                if (y + 1 < h)
                {
                    pixels[(y + 1) * w + x] = glow;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildStaticSparkSprite()
        {
            const int size = 3;
            var tex = CreatePointTexture(size, size);
            var clear = new Color32(0, 0, 0, 0);
            var bright = new Color32(250, 242, 255, 250);
            var rim = new Color32(182, 128, 255, 175);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * size + 1] = bright;
            pixels[0 * size + 1] = rim;
            pixels[2 * size + 1] = rim;
            pixels[1 * size + 0] = rim;
            pixels[1 * size + 2] = rim;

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
