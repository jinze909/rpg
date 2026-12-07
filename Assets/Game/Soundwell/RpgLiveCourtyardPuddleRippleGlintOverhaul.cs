using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D clocktower courtyard & damp cobblestone rain-puddle overhaul:
    /// renders a warm amber-silver lantern reflection shimmer inside a puddle overlaid with 3
    /// staggered expanding raindrop ripple rings quantized to the 1/16 pixel grid (FilterMode.Point).
    /// Dormant until activated; zero scene-wide Renderer scans; zero legacy IMGUI; automatically
    /// deactivates if a followed puddle anchor Transform is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCourtyardPuddleRippleGlintOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const int RippleRingCount = 3;
        private const int DefaultSortingOrder = 25;

        private static RpgLiveCourtyardPuddleRippleGlintOverhaul s_instance;
        private static Texture2D s_reflectionTexture;
        private static Sprite s_reflectionSprite;
        private static Texture2D s_rippleTexture;
        private static Sprite s_rippleSprite;

        private static readonly Vector2[] s_rippleOffsets =
        {
            new Vector2(-0.3125f, 0.1250f),
            new Vector2(0.2500f, -0.0625f),
            new Vector2(-0.0625f, -0.1875f)
        };

        private SpriteRenderer _reflectionRenderer;
        private SpriteRenderer[] _rippleRenderers;

        private Transform _puddleAnchor;
        private bool _hasPuddleAnchor;
        private Vector3 _puddleCenterWorld;
        private float _rippleTimeSeconds;
        private bool _isPuddleActive;

        public static RpgLiveCourtyardPuddleRippleGlintOverhaul Instance => s_instance;
        public bool IsPuddleActive => _isPuddleActive;
        public float RippleTimeSeconds => _rippleTimeSeconds;
        public SpriteRenderer ReflectionRenderer => _reflectionRenderer;
        public int RippleRingRendererCount => _rippleRenderers != null ? _rippleRenderers.Length : 0;

        public SpriteRenderer GetRippleRingRenderer(int index)
        {
            if (_rippleRenderers == null || index < 0 || index >= _rippleRenderers.Length)
            {
                return null;
            }

            return _rippleRenderers[index];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            EnsureLiveInstance();
        }

        public static RpgLiveCourtyardPuddleRippleGlintOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveCourtyardPuddleRippleGlintOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCourtyardPuddleRippleGlintOverhaul>();
            return s_instance;
        }

        public static void ActivateGlobal(Vector3 puddleCenterWorld)
        {
            EnsureLiveInstance().ActivatePuddleRipples(puddleCenterWorld);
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
            if (!_isPuddleActive)
            {
                return;
            }

            AdvanceRipples(Time.deltaTime);
        }

        public void ActivateOnTransform(Transform puddleAnchor)
        {
            if (puddleAnchor == null || !puddleAnchor.gameObject.activeInHierarchy)
            {
                DeactivatePuddleRipples();
                return;
            }

            _puddleAnchor = puddleAnchor;
            _hasPuddleAnchor = true;
            ActivateInternal(puddleAnchor.position);
        }

        public void ActivatePuddleRipples(Vector3 puddleCenterWorld)
        {
            _puddleAnchor = null;
            _hasPuddleAnchor = false;
            ActivateInternal(puddleCenterWorld);
        }

        public void AdvanceRipples(float deltaTime)
        {
            if (!_isPuddleActive)
            {
                return;
            }

            if (_hasPuddleAnchor)
            {
                if (_puddleAnchor == null || !_puddleAnchor.gameObject.activeInHierarchy)
                {
                    DeactivatePuddleRipples();
                    return;
                }

                _puddleCenterWorld = SnapToPixelGrid(_puddleAnchor.position);
            }

            if (deltaTime > 0f)
            {
                _rippleTimeSeconds += deltaTime;
            }

            ApplyFrameState(_rippleTimeSeconds);
        }

        public void DeactivatePuddleRipples()
        {
            _isPuddleActive = false;
            _rippleTimeSeconds = 0f;
            _puddleAnchor = null;
            _hasPuddleAnchor = false;
            SetRenderersEnabled(false);
        }

        public static float SnapScalar(float value)
        {
            return Mathf.Round(value * PixelsPerUnit) / PixelsPerUnit;
        }

        public static Vector3 SnapToPixelGrid(Vector3 position)
        {
            return new Vector3(
                SnapScalar(position.x),
                SnapScalar(position.y),
                position.z);
        }

        public static void ReleaseCachedSprites()
        {
            DestroyObjectSafe(ref s_reflectionSprite);
            DestroyObjectSafe(ref s_reflectionTexture);
            DestroyObjectSafe(ref s_rippleSprite);
            DestroyObjectSafe(ref s_rippleTexture);
        }

        private void ActivateInternal(Vector3 puddleCenterWorld)
        {
            EnsureVisuals();

            _puddleCenterWorld = SnapToPixelGrid(puddleCenterWorld);
            _rippleTimeSeconds = 0f;
            _isPuddleActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(_rippleTimeSeconds);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_reflectionRenderer == null)
            {
                var refObj = new GameObject("PuddleLanternReflection");
                refObj.transform.SetParent(transform, false);
                _reflectionRenderer = refObj.AddComponent<SpriteRenderer>();
                _reflectionRenderer.sortingOrder = DefaultSortingOrder;
                _reflectionRenderer.enabled = false;
            }

            _reflectionRenderer.sprite = s_reflectionSprite;

            if (_rippleRenderers == null || _rippleRenderers.Length != RippleRingCount)
            {
                _rippleRenderers = new SpriteRenderer[RippleRingCount];
                for (int i = 0; i < RippleRingCount; i++)
                {
                    var rippleObj = new GameObject("PuddleRainRipple_" + i);
                    rippleObj.transform.SetParent(transform, false);
                    var renderer = rippleObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 1;
                    renderer.enabled = false;
                    _rippleRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < RippleRingCount; i++)
            {
                if (_rippleRenderers[i] != null)
                {
                    _rippleRenderers[i].sprite = s_rippleSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_reflectionRenderer != null)
            {
                _reflectionRenderer.enabled = enabledState;
            }

            if (_rippleRenderers != null)
            {
                for (int i = 0; i < _rippleRenderers.Length; i++)
                {
                    if (_rippleRenderers[i] != null)
                    {
                        _rippleRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float timeSeconds)
        {
            if (_reflectionRenderer != null)
            {
                _reflectionRenderer.transform.position = _puddleCenterWorld;
                float shimmerX = 1.00f + (0.07f * Mathf.Sin(timeSeconds * 2.6f));
                float shimmerY = 1.00f + (0.05f * Mathf.Cos(timeSeconds * 2.1f));
                _reflectionRenderer.transform.localScale = new Vector3(shimmerX, shimmerY, 1f);
                float alpha = 0.42f + (0.16f * Mathf.Sin(timeSeconds * 3.1f));
                _reflectionRenderer.color = new Color(1.00f, 0.88f, 0.62f, alpha);
            }

            if (_rippleRenderers != null)
            {
                for (int i = 0; i < _rippleRenderers.Length; i++)
                {
                    var renderer = _rippleRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    Vector2 offset = s_rippleOffsets[i];
                    renderer.transform.position = SnapToPixelGrid(new Vector3(
                        _puddleCenterWorld.x + offset.x,
                        _puddleCenterWorld.y + offset.y,
                        _puddleCenterWorld.z));

                    float cycle = Mathf.Repeat((timeSeconds * 0.78f) + (i * 0.33f), 1f);
                    float scale = Mathf.Lerp(0.35f, 1.25f, cycle);
                    renderer.transform.localScale = new Vector3(scale, scale * 0.65f, 1f);
                    float alpha = (1f - cycle) * 0.78f;
                    renderer.color = new Color(0.82f, 0.92f, 1.00f, alpha);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_reflectionSprite == null || s_reflectionTexture == null)
            {
                s_reflectionTexture = BuildReflectionTexture();
                s_reflectionSprite = Sprite.Create(
                    s_reflectionTexture,
                    new Rect(0, 0, s_reflectionTexture.width, s_reflectionTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_rippleSprite == null || s_rippleTexture == null)
            {
                s_rippleTexture = BuildRippleTexture();
                s_rippleSprite = Sprite.Create(
                    s_rippleTexture,
                    new Rect(0, 0, s_rippleTexture.width, s_rippleTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildReflectionTexture()
        {
            const int width = 20;
            const int height = 10;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var warmCore = new Color32(255, 232, 168, 210);
            var waterRim = new Color32(142, 184, 216, 130);

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / 8.8f;
                    float ny = (y - cy) / 4.0f;
                    float dist = Mathf.Sqrt((nx * nx) + (ny * ny));

                    if (dist <= 0.55f)
                    {
                        pixels[(y * width) + x] = warmCore;
                    }
                    else if (dist <= 0.96f)
                    {
                        pixels[(y * width) + x] = waterRim;
                    }
                    else
                    {
                        pixels[(y * width) + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildRippleTexture()
        {
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var ring = new Color32(218, 238, 255, 220);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    pixels[(y * size) + x] = (dist >= 5.6f && dist <= 7.1f) ? ring : clear;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyObjectSafe<T>(ref T obj) where T : Object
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
    }
}
