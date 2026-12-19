using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 132: Live on-screen combat visual overhaul for high-speed evasion and phantom-step
    /// dashes. Renders pixel-snapped moonlight-silver afterimage silhouettes, horizontal mist
    /// dash streaks, and peeling starlight motes along the actor's live step vector.
    /// Remains completely dormant until explicitly triggered (zero scene-wide renderer scans)
    /// and automatically deactivates if a bound actor anchor is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatSilverPhantomStepOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const float DefaultDuration = 0.42f;
        public const int AfterimageCount = 3;
        public const int StreakCount = 2;
        public const int MoteCount = 4;

        private const int BaseSortingOrder = 48;

        private static RpgLiveCombatSilverPhantomStepOverhaul s_instance;
        private static Sprite s_afterimageSprite;
        private static Sprite s_streakSprite;
        private static Sprite s_moteSprite;

        private readonly List<SpriteRenderer> _afterimageRenderers = new List<SpriteRenderer>(AfterimageCount);
        private readonly List<SpriteRenderer> _streakRenderers = new List<SpriteRenderer>(StreakCount);
        private readonly List<SpriteRenderer> _moteRenderers = new List<SpriteRenderer>(MoteCount);

        private Transform _actorTransform;
        private bool _hasActorTransform;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _duration = DefaultDuration;
        private Vector3 _originWorld;
        private Vector3 _destinationWorld;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveCombatSilverPhantomStepOverhaul Instance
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
        public IReadOnlyList<SpriteRenderer> AfterimageRenderers => _afterimageRenderers;
        public IReadOnlyList<SpriteRenderer> StreakRenderers => _streakRenderers;
        public IReadOnlyList<SpriteRenderer> MoteRenderers => _moteRenderers;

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

            var host = new GameObject(nameof(RpgLiveCombatSilverPhantomStepOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatSilverPhantomStepOverhaul>();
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

        public void TriggerFromAnchor(Transform actor, Vector3 stepOffset, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
        {
            if (actor == null || !actor.gameObject.activeInHierarchy)
            {
                Deactivate();
                return;
            }

            _actorTransform = actor;
            _hasActorTransform = true;
            Vector3 origin = actor.position;
            TriggerInternal(origin, origin + stepOffset, duration, sortingOrder);
        }

        public void TriggerPhantomStep(Vector3 originWorld, Vector3 destinationWorld, float duration = DefaultDuration, int sortingOrder = BaseSortingOrder)
        {
            _actorTransform = null;
            _hasActorTransform = false;
            TriggerInternal(originWorld, destinationWorld, duration, sortingOrder);
        }

        public void StepEffect(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            if (_hasActorTransform && (_actorTransform == null || !_actorTransform.gameObject.activeInHierarchy))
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

            ApplyVisualState(NormalizedProgress);
        }

        public void Deactivate()
        {
            _active = false;
            _elapsed = 0f;
            _actorTransform = null;
            _hasActorTransform = false;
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
            DestroySpriteAndTexture(ref s_afterimageSprite);
            DestroySpriteAndTexture(ref s_streakSprite);
            DestroySpriteAndTexture(ref s_moteSprite);
        }

        private void TriggerInternal(Vector3 originWorld, Vector3 destinationWorld, float duration, int sortingOrder)
        {
            EnsureRenderers();

            _originWorld = QuantizePosition(originWorld);
            _destinationWorld = QuantizePosition(destinationWorld);
            _duration = Mathf.Max(0.08f, duration);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _afterimageRenderers.Count == AfterimageCount &&
                _streakRenderers.Count == StreakCount && _moteRenderers.Count == MoteCount)
            {
                return;
            }

            _afterimageRenderers.Clear();
            _streakRenderers.Clear();
            _moteRenderers.Clear();

            EnsureCachedSprites();

            for (int i = 0; i < AfterimageCount; i++)
            {
                _afterimageRenderers.Add(CreateChildRenderer($"PhantomAfterimage_{i}", s_afterimageSprite));
            }

            for (int i = 0; i < StreakCount; i++)
            {
                _streakRenderers.Add(CreateChildRenderer($"PhantomDashStreak_{i}", s_streakSprite));
            }

            for (int i = 0; i < MoteCount; i++)
            {
                _moteRenderers.Add(CreateChildRenderer($"PhantomStarMote_{i}", s_moteSprite));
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
            Vector3 delta = _destinationWorld - _originWorld;
            bool facingLeft = delta.x < -0.001f;
            float angleDeg = delta.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg
                : 0f;

            // 1. Staggered silver-blue moonlight afterimage silhouettes along the step path
            for (int i = 0; i < _afterimageRenderers.Count; i++)
            {
                var sr = _afterimageRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float frac = (i + 1f) / (AfterimageCount + 1f);
                float localFade = Mathf.Clamp01(1f - Mathf.Clamp01((t - i * 0.08f) / (1f - i * 0.08f)));
                float alpha = localFade * (0.48f + 0.14f * i);

                Vector3 pos = Vector3.Lerp(_originWorld, _destinationWorld, frac);
                pos.y += Mathf.Sin((t * Mathf.PI) + i * 0.7f) * PixelStep * 0.5f;

                sr.transform.position = QuantizePosition(pos);
                sr.transform.localScale = new Vector3(facingLeft ? -1f : 1f, 1f, 1f);
                sr.sortingOrder = _sortingOrder + i;
                sr.color = new Color(
                    Mathf.Lerp(0.76f, 0.94f, frac),
                    Mathf.Lerp(0.88f, 0.97f, frac),
                    1.00f,
                    alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 2. Horizontal silver-mist speed streaks spanning the dash corridor
            float stepLength = Mathf.Max(0.5f, delta.magnitude);
            for (int i = 0; i < _streakRenderers.Count; i++)
            {
                var sr = _streakRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float streakT = Mathf.Clamp01((t * 1.15f) - i * 0.06f);
                float alpha = Mathf.Sin((1f - streakT) * Mathf.PI * 0.5f) * (i == 0 ? 0.78f : 0.52f);
                float yOffset = (i == 0 ? 2f : -2f) * PixelStep;
                Vector3 center = Vector3.Lerp(_originWorld, _destinationWorld, 0.45f + 0.18f * t);
                center.y += yOffset;

                sr.transform.position = QuantizePosition(center);
                sr.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);
                sr.transform.localScale = new Vector3(Mathf.Lerp(0.65f, 1.15f, 1f - streakT) * Mathf.Clamp(stepLength * 0.65f, 0.6f, 2.2f), 1f, 1f);
                sr.sortingOrder = _sortingOrder + AfterimageCount + i;
                sr.color = new Color(0.88f, 0.95f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }

            // 3. Peeling silver-white starlight motes drifting upward off the phantom wake
            for (int i = 0; i < _moteRenderers.Count; i++)
            {
                var sr = _moteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float frac = (i + 0.5f) / MoteCount;
                float alpha = Mathf.Clamp01(1f - t) * (0.62f + 0.18f * Mathf.Sin(t * Mathf.PI * 2f + i));
                float driftY = (t * 5f + (i % 2 == 0 ? 1.5f : -1.5f)) * PixelStep;
                float driftX = (facingLeft ? 1f : -1f) * t * (1.5f + i * 0.5f) * PixelStep;

                Vector3 pos = Vector3.Lerp(_originWorld, _destinationWorld, frac);
                pos.x += driftX;
                pos.y += driftY;

                sr.transform.position = QuantizePosition(pos);
                sr.transform.localScale = Vector3.one;
                sr.sortingOrder = _sortingOrder + AfterimageCount + StreakCount + i;
                sr.color = new Color(0.95f, 0.98f, 1.00f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            for (int i = 0; i < _afterimageRenderers.Count; i++)
            {
                if (_afterimageRenderers[i] != null)
                {
                    _afterimageRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _streakRenderers.Count; i++)
            {
                if (_streakRenderers[i] != null)
                {
                    _streakRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _moteRenderers.Count; i++)
            {
                if (_moteRenderers[i] != null)
                {
                    _moteRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_afterimageSprite == null)
            {
                s_afterimageSprite = BuildAfterimageSprite();
            }

            if (s_streakSprite == null)
            {
                s_streakSprite = BuildStreakSprite();
            }

            if (s_moteSprite == null)
            {
                s_moteSprite = BuildMoteSprite();
            }
        }

        private static Sprite BuildAfterimageSprite()
        {
            const int w = 14;
            const int h = 20;
            var tex = CreatePointTexture(w, h);
            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(235, 246, 255, 235);
            var rim = new Color32(158, 212, 248, 190);
            var trail = new Color32(120, 178, 228, 115);

            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            // Head silhouette (rows 13..18)
            FillRect(pixels, w, h, 5, 14, 9, 18, core);
            FillRect(pixels, w, h, 4, 15, 5, 17, rim);
            FillRect(pixels, w, h, 9, 15, 10, 17, rim);

            // Cloak & torso leaning into the step (rows 6..13)
            FillRect(pixels, w, h, 4, 7, 10, 14, core);
            FillRect(pixels, w, h, 2, 8, 4, 12, rim);
            FillRect(pixels, w, h, 0, 9, 2, 11, trail);

            // Stride legs / phantom hem (rows 1..6)
            FillRect(pixels, w, h, 4, 2, 7, 7, rim);
            FillRect(pixels, w, h, 8, 1, 11, 7, core);
            FillRect(pixels, w, h, 1, 3, 4, 5, trail);

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.15f), PixelsPerUnit);
        }

        private static Sprite BuildStreakSprite()
        {
            const int w = 24;
            const int h = 4;
            var tex = CreatePointTexture(w, h);
            var pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    bool centerBand = y == 1 || y == 2;
                    float falloff = Mathf.Sin(nx * Mathf.PI);
                    byte alpha = (byte)Mathf.RoundToInt((centerBand ? 230f : 110f) * falloff);
                    pixels[y * w + x] = new Color32(226, 244, 255, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildMoteSprite()
        {
            const int size = 4;
            var tex = CreatePointTexture(size, size);
            var clear = new Color32(0, 0, 0, 0);
            var bright = new Color32(246, 252, 255, 245);
            var soft = new Color32(174, 224, 255, 165);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * size + 1] = bright;
            pixels[1 * size + 2] = bright;
            pixels[2 * size + 1] = bright;
            pixels[2 * size + 2] = bright;
            pixels[0 * size + 1] = soft;
            pixels[3 * size + 2] = soft;
            pixels[1 * size + 0] = soft;
            pixels[2 * size + 3] = soft;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Texture2D CreatePointTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            return tex;
        }

        private static void FillRect(Color32[] pixels, int texWidth, int texHeight, int xMin, int yMin, int xMax, int yMax, Color32 color)
        {
            int clampedXMin = Mathf.Max(0, xMin);
            int clampedXMax = Mathf.Min(texWidth, xMax);
            int clampedYMin = Mathf.Max(0, yMin);
            int clampedYMax = Mathf.Min(texHeight, yMax);

            for (int y = clampedYMin; y < clampedYMax; y++)
            {
                for (int x = clampedXMin; x < clampedXMax; x++)
                {
                    pixels[y * texWidth + x] = color;
                }
            }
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
