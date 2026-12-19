using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art harbor market morning sunbeam shaft & drifting golden dust motes:
    /// renders a slanting 16x22 warm sunlit shaft and 3 pooled 3x3 floating dust motes
    /// quantized to the 1/16 world-unit pixel grid.
    /// Dormant until explicitly activated via SetSunbeamActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveMarketBannerSunbeamOverhaul : MonoBehaviour
    {
        public const int DustMoteCount = 3;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int ShaftSortingOrder = 37;
        private const int MoteSortingOrder = 40;

        private static readonly float[] MoteBaseX = { -0.1875f, 0.0625f, 0.25f };
        private static readonly float[] MoteBaseY = { 0.375f, 0.75f, 1.0625f };
        private static readonly float[] MotePhase = { 0.4f, 2.2f, 4.1f };

        private static RpgLiveMarketBannerSunbeamOverhaul s_instance;
        private static Texture2D s_shaftTexture;
        private static Sprite s_shaftSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer _sunbeamShaftRenderer;
        private SpriteRenderer[] _dustMoteRenderers;
        private bool _isSunbeamActive;
        private Vector3 _originWorld;
        private float _elapsedTime;

        public static RpgLiveMarketBannerSunbeamOverhaul Instance
        {
            get
            {
                if (s_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return s_instance;
            }
        }

        public bool IsSunbeamActive => _isSunbeamActive;
        public SpriteRenderer SunbeamShaftRenderer => _sunbeamShaftRenderer;
        public int DustMoteRendererCount => DustMoteCount;
        public float ElapsedTime => _elapsedTime;

        public SpriteRenderer GetDustMoteRenderer(int index)
        {
            if (_dustMoteRenderers == null || index < 0 || index >= _dustMoteRenderers.Length)
            {
                return null;
            }

            return _dustMoteRenderers[index];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_instance != null)
            {
                return;
            }

            var host = new GameObject("RpgLiveMarketBannerSunbeamOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveMarketBannerSunbeamOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying)
            {
                if (s_instance != null && s_instance != this)
                {
                    RpgPresentationMath.DestroySafe(gameObject);
                    return;
                }

                s_instance = this;
            }
        }

        private void LateUpdate()
        {
            if (!_isSunbeamActive)
            {
                return;
            }

            AdvanceEffect(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        public void SetSunbeamActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isSunbeamActive = active;

            if (!active)
            {
                _elapsedTime = 0f;
                DisableAllRenderers();
                return;
            }

            EnsureRenderers();
            ApplyFrameState(_elapsedTime);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isSunbeamActive)
            {
                return;
            }

            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            _elapsedTime += deltaTime;
            ApplyFrameState(_elapsedTime);
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_shaftSprite);
            DestroyUnityObject(ref s_shaftTexture);
            DestroyUnityObject(ref s_moteSprite);
            DestroyUnityObject(ref s_moteTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_sunbeamShaftRenderer == null)
            {
                var obj = new GameObject("MarketMorningSunbeamShaft");
                obj.transform.SetParent(transform, false);
                _sunbeamShaftRenderer = obj.AddComponent<SpriteRenderer>();
                _sunbeamShaftRenderer.sprite = s_shaftSprite;
                _sunbeamShaftRenderer.sortingOrder = ShaftSortingOrder;
                _sunbeamShaftRenderer.enabled = false;
            }

            if (_dustMoteRenderers == null || _dustMoteRenderers.Length != DustMoteCount)
            {
                _dustMoteRenderers = new SpriteRenderer[DustMoteCount];
                for (int i = 0; i < DustMoteCount; i++)
                {
                    var obj = new GameObject("MarketSunbeamDustMote_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_moteSprite;
                    sr.sortingOrder = MoteSortingOrder;
                    sr.enabled = false;
                    _dustMoteRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_sunbeamShaftRenderer != null)
            {
                _sunbeamShaftRenderer.enabled = false;
            }

            if (_dustMoteRenderers != null)
            {
                for (int i = 0; i < _dustMoteRenderers.Length; i++)
                {
                    if (_dustMoteRenderers[i] != null)
                    {
                        _dustMoteRenderers[i].enabled = false;
                    }
                }
            }
        }

        private void ApplyFrameState(float elapsed)
        {
            if (_sunbeamShaftRenderer != null)
            {
                float breath = 0.5f + 0.5f * Mathf.Sin(elapsed * 1.15f);
                float alpha = 0.24f + 0.14f * breath;

                _sunbeamShaftRenderer.transform.position = Quantize(_originWorld);
                _sunbeamShaftRenderer.color = new Color(1.0f, 0.96f, 0.78f, alpha);
                _sunbeamShaftRenderer.enabled = true;
            }

            if (_dustMoteRenderers != null)
            {
                for (int i = 0; i < _dustMoteRenderers.Length; i++)
                {
                    SpriteRenderer sr = _dustMoteRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float driftX = Mathf.Sin(elapsed * 0.85f + MotePhase[i]) * 0.125f;
                    float driftY = Mathf.Cos(elapsed * 0.65f + MotePhase[i]) * 0.125f;
                    float shimmer = 0.42f + 0.44f * (0.5f + 0.5f * Mathf.Sin(elapsed * 2.1f + MotePhase[i]));

                    sr.transform.position = Quantize(new Vector3(
                        _originWorld.x + MoteBaseX[i] + driftX,
                        _originWorld.y + MoteBaseY[i] + driftY,
                        _originWorld.z));
                    sr.color = new Color(1.0f, 0.97f, 0.80f, Mathf.Clamp01(shimmer));
                    sr.enabled = true;
                }
            }
        }

        private static Vector3 Quantize(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x / PixelStep) * PixelStep,
                Mathf.Round(pos.y / PixelStep) * PixelStep,
                pos.z);
        }

        private static void EnsureSprites()
        {
            if (s_shaftSprite == null || s_shaftTexture == null)
            {
                s_shaftTexture = BuildShaftTexture();
                s_shaftSprite = Sprite.Create(
                    s_shaftTexture,
                    new Rect(0, 0, s_shaftTexture.width, s_shaftTexture.height),
                    new Vector2(0.5f, 0.0f),
                    PixelsPerUnit);
            }

            if (s_moteSprite == null || s_moteTexture == null)
            {
                s_moteTexture = BuildMoteTexture();
                s_moteSprite = Sprite.Create(
                    s_moteTexture,
                    new Rect(0, 0, s_moteTexture.width, s_moteTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildShaftTexture()
        {
            const int width = 16;
            const int height = 22;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveMarketSunbeamShaftTex"
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float hRatio = (float)y / (height - 1);
                // Diagonal slanting sunbeam from upper-right to lower-left
                float centerX = Mathf.Lerp(5.5f, 10.5f, hRatio);
                float halfWidth = Mathf.Lerp(4.8f, 3.2f, hRatio);
                float verticalEnv = Mathf.Sin(hRatio * Mathf.PI);

                for (int x = 0; x < width; x++)
                {
                    float dx = Mathf.Abs(x - centerX) / halfWidth;
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (dx <= 1.0f)
                    {
                        float radial = 1f - dx * dx;
                        byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(195f * verticalEnv * radial), 0, 255);
                        c = new Color32(255, 246, 198, alpha);
                    }

                    pixels[y * width + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildMoteTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveMarketSunbeamDustTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 warm = new Color32(255, 242, 186, 145);
            Color32 core = new Color32(255, 255, 236, 245);

            Color32[] pixels =
            {
                clear, warm,  clear,
                warm,  core,  warm,
                clear, warm,  clear
            };

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyUnityObject<T>(ref T obj) where T : UnityEngine.Object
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
