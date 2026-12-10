using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D harbor tidepool atmosphere overhaul:
    /// renders a gently breathing turquoise water-caustic shimmer ring over shallow rocky tidepools
    /// paired with 5 asynchronously glinting sea-glass pebble sparkles quantized to the 1/16 pixel
    /// grid (FilterMode.Point). Dormant until activated; zero scene-wide Renderer scans; zero IMGUI.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveHarborTidepoolSeaGlassShimmerOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const int SeaGlassGlintCount = 5;
        private const int DefaultSortingOrder = 26;

        private static RpgLiveHarborTidepoolSeaGlassShimmerOverhaul s_instance;
        private static Texture2D s_causticTexture;
        private static Sprite s_causticSprite;
        private static Texture2D s_glintTexture;
        private static Sprite s_glintSprite;

        private static readonly Vector2[] s_glintOffsets =
        {
            new Vector2(-0.4375f, 0.1875f),
            new Vector2(0.3750f, 0.2500f),
            new Vector2(-0.1875f, -0.2500f),
            new Vector2(0.4375f, -0.1875f),
            new Vector2(0.0625f, 0.0625f)
        };

        private static readonly Color[] s_glintBaseColors =
        {
            new Color(0.56f, 0.96f, 0.88f, 1f),
            new Color(0.98f, 0.90f, 0.58f, 1f),
            new Color(0.64f, 0.92f, 1.00f, 1f),
            new Color(0.70f, 0.98f, 0.74f, 1f),
            new Color(1.00f, 0.96f, 0.82f, 1f)
        };

        private SpriteRenderer _causticRenderer;
        private SpriteRenderer[] _glintRenderers;

        private Transform _tidepoolAnchor;
        private bool _hasTidepoolAnchor;
        private Vector3 _anchorWorld;
        private float _shimmerTimeSeconds;
        private bool _isShimmerActive;

        public static RpgLiveHarborTidepoolSeaGlassShimmerOverhaul Instance =>
            RpgLazyEffectHost.CanCreate ? EnsureLiveInstance() : s_instance;
        public bool IsShimmerActive => _isShimmerActive;
        public float ShimmerTimeSeconds => _shimmerTimeSeconds;
        public Transform TidepoolAnchor => _tidepoolAnchor;
        public SpriteRenderer CausticRenderer => _causticRenderer;
        public int SeaGlassGlintRendererCount => _glintRenderers != null ? _glintRenderers.Length : 0;

        public SpriteRenderer GetSeaGlassGlintRenderer(int index)
        {
            if (_glintRenderers == null || index < 0 || index >= _glintRenderers.Length)
            {
                return null;
            }

            return _glintRenderers[index];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        public static RpgLiveHarborTidepoolSeaGlassShimmerOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            if (!RpgLazyEffectHost.CanCreate)
            {
                return null;
            }

            var host = new GameObject("RpgLiveHarborTidepoolSeaGlassShimmerOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborTidepoolSeaGlassShimmerOverhaul>();
            return s_instance;
        }

        public static void ActivateGlobal(Vector3 anchorWorld)
        {
            var instance = EnsureLiveInstance();
            if (instance != null)
            {
                instance.ActivateTidepoolShimmer(anchorWorld);
            }
        }

        public static void ActivateGlobalOnTransform(Transform tidepoolAnchor)
        {
            var instance = EnsureLiveInstance();
            if (instance != null)
            {
                instance.ActivateOnTransform(tidepoolAnchor);
            }
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }

                return;
            }

            s_instance = this;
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
            if (!_isShimmerActive)
            {
                return;
            }

            AdvanceShimmer(Time.deltaTime);
        }

        public void ActivateTidepoolShimmer(Vector3 anchorWorld)
        {
            EnsureVisuals();

            _tidepoolAnchor = null;
            _hasTidepoolAnchor = false;
            _anchorWorld = SnapToPixelGrid(anchorWorld);
            _shimmerTimeSeconds = 0f;
            _isShimmerActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(_shimmerTimeSeconds);
        }

        public void ActivateOnTransform(Transform tidepoolAnchor)
        {
            if (tidepoolAnchor == null || !tidepoolAnchor.gameObject.activeInHierarchy)
            {
                DeactivateTidepoolShimmer();
                return;
            }

            EnsureVisuals();

            _tidepoolAnchor = tidepoolAnchor;
            _hasTidepoolAnchor = true;
            _anchorWorld = SnapToPixelGrid(tidepoolAnchor.position);
            _shimmerTimeSeconds = 0f;
            _isShimmerActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(_shimmerTimeSeconds);
        }

        public void AdvanceShimmer(float deltaTime)
        {
            if (!_isShimmerActive)
            {
                return;
            }

            if (_hasTidepoolAnchor)
            {
                if (_tidepoolAnchor == null || !_tidepoolAnchor.gameObject.activeInHierarchy)
                {
                    DeactivateTidepoolShimmer();
                    return;
                }

                _anchorWorld = SnapToPixelGrid(_tidepoolAnchor.position);
            }

            if (deltaTime > 0f)
            {
                _shimmerTimeSeconds += deltaTime;
            }

            ApplyFrameState(_shimmerTimeSeconds);
        }

        public void DeactivateTidepoolShimmer()
        {
            _isShimmerActive = false;
            _shimmerTimeSeconds = 0f;
            _tidepoolAnchor = null;
            _hasTidepoolAnchor = false;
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
            DestroyObjectSafe(ref s_causticSprite);
            DestroyObjectSafe(ref s_causticTexture);
            DestroyObjectSafe(ref s_glintSprite);
            DestroyObjectSafe(ref s_glintTexture);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_causticRenderer == null)
            {
                var causticObj = new GameObject("TidepoolCausticRing");
                causticObj.transform.SetParent(transform, false);
                _causticRenderer = causticObj.AddComponent<SpriteRenderer>();
                _causticRenderer.sortingOrder = DefaultSortingOrder;
                _causticRenderer.enabled = false;
            }

            _causticRenderer.sprite = s_causticSprite;

            if (_glintRenderers == null || _glintRenderers.Length != SeaGlassGlintCount)
            {
                _glintRenderers = new SpriteRenderer[SeaGlassGlintCount];
                for (int i = 0; i < SeaGlassGlintCount; i++)
                {
                    var glintObj = new GameObject("SeaGlassGlint_" + i);
                    glintObj.transform.SetParent(transform, false);
                    var renderer = glintObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 1;
                    renderer.enabled = false;
                    _glintRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < SeaGlassGlintCount; i++)
            {
                if (_glintRenderers[i] != null)
                {
                    _glintRenderers[i].sprite = s_glintSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_causticRenderer != null)
            {
                _causticRenderer.enabled = enabledState;
            }

            if (_glintRenderers != null)
            {
                for (int i = 0; i < _glintRenderers.Length; i++)
                {
                    if (_glintRenderers[i] != null)
                    {
                        _glintRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float timeSeconds)
        {
            if (_causticRenderer != null)
            {
                _causticRenderer.transform.position = _anchorWorld;
                float breathX = 1.00f + (0.09f * Mathf.Sin(timeSeconds * 1.9f));
                float breathY = 1.00f + (0.07f * Mathf.Cos(timeSeconds * 1.9f));
                _causticRenderer.transform.localScale = new Vector3(breathX, breathY, 1f);
                float causticAlpha = 0.34f + (0.14f * Mathf.Sin(timeSeconds * 2.3f));
                _causticRenderer.color = new Color(0.58f, 0.94f, 0.96f, causticAlpha);
            }

            if (_glintRenderers != null)
            {
                for (int i = 0; i < _glintRenderers.Length; i++)
                {
                    var renderer = _glintRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    Vector2 baseOffset = s_glintOffsets[i];
                    float bobY = Mathf.Sin((timeSeconds * 2.1f) + (i * 1.3f)) * 0.0625f;
                    renderer.transform.position = SnapToPixelGrid(new Vector3(
                        _anchorWorld.x + baseOffset.x,
                        _anchorWorld.y + baseOffset.y + bobY,
                        _anchorWorld.z));

                    float sparkleWave = 0.5f + (0.5f * Mathf.Sin((timeSeconds * (2.6f + (0.35f * i))) + (i * 1.45f)));
                    float intensity = sparkleWave * sparkleWave;
                    float scale = Mathf.Lerp(0.65f, 1.25f, intensity);
                    renderer.transform.localScale = new Vector3(scale, scale, 1f);

                    Color tint = s_glintBaseColors[i];
                    tint.a = 0.25f + (0.70f * intensity);
                    renderer.color = tint;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_causticSprite == null || s_causticTexture == null)
            {
                s_causticTexture = BuildCausticTexture();
                s_causticSprite = Sprite.Create(
                    s_causticTexture,
                    new Rect(0, 0, s_causticTexture.width, s_causticTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_glintSprite == null || s_glintTexture == null)
            {
                s_glintTexture = BuildGlintTexture();
                s_glintSprite = Sprite.Create(
                    s_glintTexture,
                    new Rect(0, 0, s_glintTexture.width, s_glintTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildCausticTexture()
        {
            const int width = 24;
            const int height = 16;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outerRing = new Color32(134, 232, 238, 190);
            var innerShimmer = new Color32(214, 250, 246, 130);

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / 10.2f;
                    float ny = (y - cy) / 6.2f;
                    float ellipseDist = Mathf.Sqrt((nx * nx) + (ny * ny));

                    if (ellipseDist >= 0.78f && ellipseDist <= 0.98f)
                    {
                        pixels[(y * width) + x] = outerRing;
                    }
                    else if (ellipseDist >= 0.42f && ellipseDist <= 0.58f)
                    {
                        pixels[(y * width) + x] = innerShimmer;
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

        private static Texture2D BuildGlintTexture()
        {
            const int size = 6;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 255, 255, 255);
            var ray = new Color32(204, 248, 240, 215);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isCore = (x == 2 || x == 3) && (y == 2 || y == 3);
                    bool isRay = ((x == 2 || x == 3) && (y == 0 || y == 1 || y == 4 || y == 5))
                        || ((y == 2 || y == 3) && (x == 0 || x == 1 || x == 4 || x == 5));
                    if (isCore)
                    {
                        pixels[(y * size) + x] = core;
                    }
                    else if (isRay)
                    {
                        pixels[(y * size) + x] = ray;
                    }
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
