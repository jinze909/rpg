using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art harbor pier hanging rope lantern & water reflection:
    /// renders a swinging 9x13 iron-and-amber lantern (top-pivoted pendulum) paired with
    /// an 11x5 shimmering warm water reflection bar quantized to the 1/16 pixel grid.
    /// Dormant until explicitly activated via SetPierLanternActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLivePierRopeLanternSwayOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int ReflectionSortingOrder = 36;
        private const int LanternSortingOrder = 44;
        private const float SwingPeriodSeconds = 3.2f;
        private const float MaxSwingAngleDegrees = 10f;

        private static RpgLivePierRopeLanternSwayOverhaul s_instance;
        private static Texture2D s_lanternTexture;
        private static Sprite s_lanternSprite;
        private static Texture2D s_reflectionTexture;
        private static Sprite s_reflectionSprite;

        private SpriteRenderer _lanternRenderer;
        private SpriteRenderer _reflectionRenderer;
        private bool _isPierLanternActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _currentSwingAngleDegrees;

        public static RpgLivePierRopeLanternSwayOverhaul Instance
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

        public bool IsPierLanternActive => _isPierLanternActive;
        public SpriteRenderer LanternRenderer => _lanternRenderer;
        public SpriteRenderer ReflectionRenderer => _reflectionRenderer;
        public float ElapsedTime => _elapsedTime;
        public float CurrentSwingAngleDegrees => _currentSwingAngleDegrees;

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

            var host = new GameObject("RpgLivePierRopeLanternSwayOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLivePierRopeLanternSwayOverhaul>();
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
            if (!_isPierLanternActive)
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

        public void SetPierLanternActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isPierLanternActive = active;

            if (!active)
            {
                _elapsedTime = 0f;
                _currentSwingAngleDegrees = 0f;
                DisableAllRenderers();
                return;
            }

            EnsureRenderers();
            ApplyFrameState(_elapsedTime);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isPierLanternActive)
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
            DestroyUnityObject(ref s_lanternSprite);
            DestroyUnityObject(ref s_lanternTexture);
            DestroyUnityObject(ref s_reflectionSprite);
            DestroyUnityObject(ref s_reflectionTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_reflectionRenderer == null)
            {
                var obj = new GameObject("PierLanternWaterReflection");
                obj.transform.SetParent(transform, false);
                _reflectionRenderer = obj.AddComponent<SpriteRenderer>();
                _reflectionRenderer.sprite = s_reflectionSprite;
                _reflectionRenderer.sortingOrder = ReflectionSortingOrder;
                _reflectionRenderer.enabled = false;
            }

            if (_lanternRenderer == null)
            {
                var obj = new GameObject("PierHangingLantern");
                obj.transform.SetParent(transform, false);
                _lanternRenderer = obj.AddComponent<SpriteRenderer>();
                _lanternRenderer.sprite = s_lanternSprite;
                _lanternRenderer.sortingOrder = LanternSortingOrder;
                _lanternRenderer.enabled = false;
            }
        }

        private void DisableAllRenderers()
        {
            if (_lanternRenderer != null)
            {
                _lanternRenderer.enabled = false;
            }

            if (_reflectionRenderer != null)
            {
                _reflectionRenderer.enabled = false;
            }
        }

        private void ApplyFrameState(float elapsed)
        {
            float swingPhase = (elapsed / SwingPeriodSeconds) * Mathf.PI * 2f;
            _currentSwingAngleDegrees = Mathf.Sin(swingPhase) * MaxSwingAngleDegrees;
            float flicker = 0.88f + 0.12f * Mathf.Sin(elapsed * 7.5f + 0.6f);

            if (_lanternRenderer != null)
            {
                _lanternRenderer.transform.position = Quantize(_originWorld);
                _lanternRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, _currentSwingAngleDegrees);
                _lanternRenderer.color = new Color(1.0f, 0.96f * flicker + 0.04f, 0.88f, 1.0f);
                _lanternRenderer.enabled = true;
            }

            if (_reflectionRenderer != null)
            {
                float reflShiftX = Mathf.Sin(swingPhase) * 0.125f;
                float reflScaleX = 0.92f + 0.16f * (0.5f + 0.5f * Mathf.Cos(elapsed * 2.8f));
                float reflAlpha = (0.34f + 0.16f * Mathf.Sin(elapsed * 4.2f)) * flicker;

                _reflectionRenderer.transform.position = Quantize(new Vector3(
                    _originWorld.x + reflShiftX,
                    _originWorld.y - 1.125f,
                    _originWorld.z));
                _reflectionRenderer.transform.localScale = new Vector3(reflScaleX, 1f, 1f);
                _reflectionRenderer.color = new Color(1.0f, 0.82f, 0.42f, Mathf.Clamp01(reflAlpha));
                _reflectionRenderer.enabled = true;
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
            if (s_lanternSprite == null || s_lanternTexture == null)
            {
                s_lanternTexture = BuildLanternTexture();
                s_lanternSprite = Sprite.Create(
                    s_lanternTexture,
                    new Rect(0, 0, s_lanternTexture.width, s_lanternTexture.height),
                    new Vector2(0.5f, 1.0f),
                    PixelsPerUnit);
            }

            if (s_reflectionSprite == null || s_reflectionTexture == null)
            {
                s_reflectionTexture = BuildReflectionTexture();
                s_reflectionSprite = Sprite.Create(
                    s_reflectionTexture,
                    new Rect(0, 0, s_reflectionTexture.width, s_reflectionTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildLanternTexture()
        {
            const int width = 9;
            const int height = 13;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLivePierLanternTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 rope = new Color32(146, 118, 78, 255);
            Color32 iron = new Color32(46, 48, 58, 255);
            Color32 amber = new Color32(255, 198, 84, 245);
            Color32 core = new Color32(255, 250, 214, 255);

            Color32[] rowsTopToBottom =
            {
                clear, clear, clear, clear, rope,  clear, clear, clear, clear,
                clear, clear, clear, clear, rope,  clear, clear, clear, clear,
                clear, clear, clear, iron,  iron,  iron,  clear, clear, clear,
                clear, clear, iron,  iron,  iron,  iron,  iron,  clear, clear,
                clear, iron,  amber, amber, core,  amber, amber, iron,  clear,
                clear, iron,  amber, core,  core,  core,  amber, iron,  clear,
                clear, iron,  amber, core,  core,  core,  amber, iron,  clear,
                clear, iron,  amber, amber, core,  amber, amber, iron,  clear,
                clear, iron,  amber, amber, amber, amber, amber, iron,  clear,
                clear, clear, iron,  iron,  iron,  iron,  iron,  clear, clear,
                clear, clear, clear, iron,  iron,  iron,  clear, clear, clear,
                clear, clear, clear, clear, iron,  clear, clear, clear, clear,
                clear, clear, clear, clear, clear, clear, clear, clear, clear
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                int srcRow = height - 1 - y;
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = rowsTopToBottom[srcRow * width + x];
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildReflectionTexture()
        {
            const int width = 11;
            const int height = 5;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLivePierLanternReflectionTex"
            };

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                bool activeRow = (y == 1 || y == 3);
                float rowWidth = y == 3 ? 4.8f : 3.5f;

                for (int x = 0; x < width; x++)
                {
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (activeRow)
                    {
                        float dx = Mathf.Abs(x - cx) / rowWidth;
                        if (dx <= 1.0f)
                        {
                            byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(225f * (1f - dx * dx)), 0, 255);
                            c = new Color32(255, 224, 128, alpha);
                        }
                    }

                    pixels[y * width + x] = c;
                }
            }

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
