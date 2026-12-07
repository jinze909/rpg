using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D mine camp & outdoor watch brazier atmosphere overhaul:
    /// renders a flickering coal-bed ember glow, a warm breathing amber heat-shimmer halo, and
    /// 5 rising orange-gold coal embers drifting upward with gentle draft curl quantized to the
    /// 1/16 pixel grid (FilterMode.Point). Dormant until activated; zero scene-wide Renderer scans; zero IMGUI;
    /// automatically deactivates if a followed brazier anchor Transform is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveMineCampBrazierEmberGlowOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const int EmberSparkCount = 5;
        private const int DefaultSortingOrder = 35;

        private static RpgLiveMineCampBrazierEmberGlowOverhaul s_instance;
        private static Texture2D s_coalBedTexture;
        private static Sprite s_coalBedSprite;
        private static Texture2D s_shimmerHaloTexture;
        private static Sprite s_shimmerHaloSprite;
        private static Texture2D s_emberTexture;
        private static Sprite s_emberSprite;

        private SpriteRenderer _coalBedRenderer;
        private SpriteRenderer _shimmerHaloRenderer;
        private SpriteRenderer[] _emberRenderers;

        private Transform _brazierAnchor;
        private bool _hasBrazierAnchor;
        private Vector3 _brazierWorld;
        private float _burnTimeSeconds;
        private bool _isBrazierActive;

        public static RpgLiveMineCampBrazierEmberGlowOverhaul Instance => s_instance;
        public bool IsBrazierActive => _isBrazierActive;
        public float BurnTimeSeconds => _burnTimeSeconds;
        public SpriteRenderer CoalBedRenderer => _coalBedRenderer;
        public SpriteRenderer ShimmerHaloRenderer => _shimmerHaloRenderer;
        public int EmberSparkRendererCount => _emberRenderers != null ? _emberRenderers.Length : 0;

        public SpriteRenderer GetEmberSparkRenderer(int index)
        {
            if (_emberRenderers == null || index < 0 || index >= _emberRenderers.Length)
            {
                return null;
            }

            return _emberRenderers[index];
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

        public static RpgLiveMineCampBrazierEmberGlowOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveMineCampBrazierEmberGlowOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveMineCampBrazierEmberGlowOverhaul>();
            return s_instance;
        }

        public static void ActivateGlobal(Vector3 brazierWorld)
        {
            EnsureLiveInstance().ActivateBrazierGlow(brazierWorld);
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
            if (!_isBrazierActive)
            {
                return;
            }

            AdvanceEmbers(Time.deltaTime);
        }

        public void ActivateOnTransform(Transform brazierAnchor)
        {
            if (brazierAnchor == null || !brazierAnchor.gameObject.activeInHierarchy)
            {
                DeactivateBrazierGlow();
                return;
            }

            _brazierAnchor = brazierAnchor;
            _hasBrazierAnchor = true;
            ActivateInternal(brazierAnchor.position);
        }

        public void ActivateBrazierGlow(Vector3 brazierWorld)
        {
            _brazierAnchor = null;
            _hasBrazierAnchor = false;
            ActivateInternal(brazierWorld);
        }

        public void AdvanceEmbers(float deltaTime)
        {
            if (!_isBrazierActive)
            {
                return;
            }

            if (_hasBrazierAnchor)
            {
                if (_brazierAnchor == null || !_brazierAnchor.gameObject.activeInHierarchy)
                {
                    DeactivateBrazierGlow();
                    return;
                }

                _brazierWorld = SnapToPixelGrid(_brazierAnchor.position);
            }

            if (deltaTime > 0f)
            {
                _burnTimeSeconds += deltaTime;
            }

            ApplyFrameState(_burnTimeSeconds);
        }

        public void DeactivateBrazierGlow()
        {
            _isBrazierActive = false;
            _burnTimeSeconds = 0f;
            _brazierAnchor = null;
            _hasBrazierAnchor = false;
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
            DestroyObjectSafe(ref s_coalBedSprite);
            DestroyObjectSafe(ref s_coalBedTexture);
            DestroyObjectSafe(ref s_shimmerHaloSprite);
            DestroyObjectSafe(ref s_shimmerHaloTexture);
            DestroyObjectSafe(ref s_emberSprite);
            DestroyObjectSafe(ref s_emberTexture);
        }

        private void ActivateInternal(Vector3 brazierWorld)
        {
            EnsureVisuals();

            _brazierWorld = SnapToPixelGrid(brazierWorld);
            _burnTimeSeconds = 0f;
            _isBrazierActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(_burnTimeSeconds);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_shimmerHaloRenderer == null)
            {
                var haloObj = new GameObject("BrazierHeatShimmerHalo");
                haloObj.transform.SetParent(transform, false);
                _shimmerHaloRenderer = haloObj.AddComponent<SpriteRenderer>();
                _shimmerHaloRenderer.sortingOrder = DefaultSortingOrder;
                _shimmerHaloRenderer.enabled = false;
            }

            _shimmerHaloRenderer.sprite = s_shimmerHaloSprite;

            if (_coalBedRenderer == null)
            {
                var coalObj = new GameObject("BrazierCoalBedGlow");
                coalObj.transform.SetParent(transform, false);
                _coalBedRenderer = coalObj.AddComponent<SpriteRenderer>();
                _coalBedRenderer.sortingOrder = DefaultSortingOrder + 1;
                _coalBedRenderer.enabled = false;
            }

            _coalBedRenderer.sprite = s_coalBedSprite;

            if (_emberRenderers == null || _emberRenderers.Length != EmberSparkCount)
            {
                _emberRenderers = new SpriteRenderer[EmberSparkCount];
                for (int i = 0; i < EmberSparkCount; i++)
                {
                    var emberObj = new GameObject("BrazierEmberSpark_" + i);
                    emberObj.transform.SetParent(transform, false);
                    var renderer = emberObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _emberRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < EmberSparkCount; i++)
            {
                if (_emberRenderers[i] != null)
                {
                    _emberRenderers[i].sprite = s_emberSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_shimmerHaloRenderer != null)
            {
                _shimmerHaloRenderer.enabled = enabledState;
            }

            if (_coalBedRenderer != null)
            {
                _coalBedRenderer.enabled = enabledState;
            }

            if (_emberRenderers != null)
            {
                for (int i = 0; i < _emberRenderers.Length; i++)
                {
                    if (_emberRenderers[i] != null)
                    {
                        _emberRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float timeSeconds)
        {
            float flicker = 0.84f + (0.16f * Mathf.Sin(timeSeconds * 6.4f));

            if (_coalBedRenderer != null)
            {
                _coalBedRenderer.transform.position = _brazierWorld;
                float coalScale = 0.96f + (0.06f * Mathf.Sin(timeSeconds * 5.2f));
                _coalBedRenderer.transform.localScale = new Vector3(coalScale, coalScale, 1f);
                _coalBedRenderer.color = new Color(1.00f, 0.72f, 0.34f, 0.92f * flicker);
            }

            if (_shimmerHaloRenderer != null)
            {
                _shimmerHaloRenderer.transform.position = SnapToPixelGrid(new Vector3(
                    _brazierWorld.x,
                    _brazierWorld.y + 0.125f,
                    _brazierWorld.z));
                float haloScale = 1.00f + (0.11f * Mathf.Sin(timeSeconds * 3.1f));
                _shimmerHaloRenderer.transform.localScale = new Vector3(haloScale, haloScale, 1f);
                _shimmerHaloRenderer.color = new Color(1.00f, 0.62f, 0.24f, 0.44f * flicker);
            }

            if (_emberRenderers != null)
            {
                for (int i = 0; i < _emberRenderers.Length; i++)
                {
                    var renderer = _emberRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    float cycle = Mathf.Repeat((timeSeconds * (0.72f + (0.14f * i))) + (i * 0.21f), 1f);
                    float curlX = (Mathf.Sin((cycle * Mathf.PI * 2.5f) + (i * 1.4f)) * 0.1875f) + ((i - 2) * 0.0625f);
                    float riseY = 0.0625f + (cycle * 0.9375f);
                    renderer.transform.position = SnapToPixelGrid(new Vector3(
                        _brazierWorld.x + curlX,
                        _brazierWorld.y + riseY,
                        _brazierWorld.z));

                    float alpha = Mathf.Sin(cycle * Mathf.PI) * 0.94f;
                    renderer.color = (i % 2 == 0)
                        ? new Color(1.00f, 0.88f, 0.42f, alpha)
                        : new Color(1.00f, 0.54f, 0.22f, alpha);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_coalBedSprite == null || s_coalBedTexture == null)
            {
                s_coalBedTexture = BuildCoalBedTexture();
                s_coalBedSprite = Sprite.Create(
                    s_coalBedTexture,
                    new Rect(0, 0, s_coalBedTexture.width, s_coalBedTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_shimmerHaloSprite == null || s_shimmerHaloTexture == null)
            {
                s_shimmerHaloTexture = BuildShimmerHaloTexture();
                s_shimmerHaloSprite = Sprite.Create(
                    s_shimmerHaloTexture,
                    new Rect(0, 0, s_shimmerHaloTexture.width, s_shimmerHaloTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_emberSprite == null || s_emberTexture == null)
            {
                s_emberTexture = BuildEmberTexture();
                s_emberSprite = Sprite.Create(
                    s_emberTexture,
                    new Rect(0, 0, s_emberTexture.width, s_emberTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildCoalBedTexture()
        {
            const int width = 12;
            const int height = 6;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var hotCore = new Color32(255, 240, 174, 255);
            var brightCoal = new Color32(252, 148, 52, 240);
            var deepEmber = new Color32(198, 66, 28, 220);

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / 5.2f;
                    float ny = (y - cy) / 2.4f;
                    float dist = Mathf.Sqrt((nx * nx) + (ny * ny));

                    if (dist <= 0.48f)
                    {
                        pixels[(y * width) + x] = hotCore;
                    }
                    else if (dist <= 0.80f)
                    {
                        pixels[(y * width) + x] = brightCoal;
                    }
                    else if (dist <= 1.02f)
                    {
                        pixels[(y * width) + x] = deepEmber;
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

        private static Texture2D BuildShimmerHaloTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float maxRadius = size * 0.48f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));

                    if (dist <= maxRadius)
                    {
                        float falloff = Mathf.Clamp01(1f - (dist / maxRadius));
                        byte alpha = (byte)Mathf.RoundToInt(falloff * falloff * 195f);
                        pixels[(y * size) + x] = new Color32(255, 178, 86, alpha);
                    }
                    else
                    {
                        pixels[(y * size) + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildEmberTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 248, 200, 255);
            var rim = new Color32(255, 152, 58, 205);

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x == 1 && y == 1)
                    {
                        pixels[(y * size) + x] = core;
                    }
                    else if (x == 1 || y == 1)
                    {
                        pixels[(y * size) + x] = rim;
                    }
                    else
                    {
                        pixels[(y * size) + x] = clear;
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
