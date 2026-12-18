using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art blacksmith forge & anvil strike visual feedback:
    /// renders a crisp 11x7 warm orange-gold anvil impact flash and 5 pooled 3x3
    /// incandescent-to-ember forge sparks arcing outward on the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerAnvilStrike(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveForgeAnvilSparkShowerOverhaul : MonoBehaviour
    {
        public const int SparkCount = 5;
        public const float DefaultEffectDuration = 0.70f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int FlashSortingOrder = 46;
        private const int SparkSortingOrder = 48;

        private static readonly float[] SparkVelX = { -0.6875f, -0.375f, 0.0625f, 0.4375f, 0.75f };
        private static readonly float[] SparkPeakY = { 0.4375f, 0.625f, 0.6875f, 0.5625f, 0.375f };

        private static RpgLiveForgeAnvilSparkShowerOverhaul s_instance;
        private static Texture2D s_flashTexture;
        private static Sprite s_flashSprite;
        private static Texture2D s_sparkTexture;
        private static Sprite s_sparkSprite;

        private SpriteRenderer _impactFlashRenderer;
        private SpriteRenderer[] _sparkRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveForgeAnvilSparkShowerOverhaul Instance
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

        public bool IsEffectActive => _isEffectActive;
        public SpriteRenderer ImpactFlashRenderer => _impactFlashRenderer;
        public int SparkRendererCount => SparkCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetSparkRenderer(int index)
        {
            if (_sparkRenderers == null || index < 0 || index >= _sparkRenderers.Length)
            {
                return null;
            }

            return _sparkRenderers[index];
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

            var host = new GameObject("RpgLiveForgeAnvilSparkShowerOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveForgeAnvilSparkShowerOverhaul>();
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
            if (!_isEffectActive)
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

        public void TriggerAnvilStrike(Vector3 worldOrigin, float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
            _effectDuration = Mathf.Max(0.2f, duration);
            _elapsedTime = 0f;
            _isEffectActive = true;
            ApplyFrameState(0f);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isEffectActive)
            {
                return;
            }

            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            _elapsedTime += deltaTime;
            if (_elapsedTime >= _effectDuration)
            {
                StopEffect();
                return;
            }

            float normalized = Mathf.Clamp01(_elapsedTime / _effectDuration);
            ApplyFrameState(normalized);
        }

        public void StopEffect()
        {
            _isEffectActive = false;
            _elapsedTime = 0f;

            if (_impactFlashRenderer != null)
            {
                _impactFlashRenderer.enabled = false;
            }

            if (_sparkRenderers != null)
            {
                for (int i = 0; i < _sparkRenderers.Length; i++)
                {
                    if (_sparkRenderers[i] != null)
                    {
                        _sparkRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_flashSprite);
            DestroyUnityObject(ref s_flashTexture);
            DestroyUnityObject(ref s_sparkSprite);
            DestroyUnityObject(ref s_sparkTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_impactFlashRenderer == null)
            {
                var obj = new GameObject("ForgeAnvilImpactFlash");
                obj.transform.SetParent(transform, false);
                _impactFlashRenderer = obj.AddComponent<SpriteRenderer>();
                _impactFlashRenderer.sprite = s_flashSprite;
                _impactFlashRenderer.sortingOrder = FlashSortingOrder;
                _impactFlashRenderer.enabled = false;
            }

            if (_sparkRenderers == null || _sparkRenderers.Length != SparkCount)
            {
                _sparkRenderers = new SpriteRenderer[SparkCount];
                for (int i = 0; i < SparkCount; i++)
                {
                    var obj = new GameObject("ForgeAnvilSpark_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_sparkSprite;
                    sr.sortingOrder = SparkSortingOrder;
                    sr.enabled = false;
                    _sparkRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            if (_impactFlashRenderer != null)
            {
                if (normalizedTime >= 0.45f)
                {
                    _impactFlashRenderer.enabled = false;
                }
                else
                {
                    float flashT = normalizedTime / 0.45f;
                    float scale = Mathf.Lerp(0.8f, 1.3f, flashT);
                    float alpha = Mathf.Lerp(0.95f, 0.0f, flashT);

                    _impactFlashRenderer.transform.position = Quantize(_originWorld);
                    _impactFlashRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                    _impactFlashRenderer.color = new Color(1.0f, 0.82f, 0.36f, Mathf.Clamp01(alpha));
                    _impactFlashRenderer.enabled = alpha > 0.02f;
                }
            }

            if (_sparkRenderers != null)
            {
                Color hot = new Color(1.0f, 0.96f, 0.62f, 1f);
                Color cool = new Color(0.96f, 0.38f, 0.12f, 1f);

                for (int i = 0; i < _sparkRenderers.Length; i++)
                {
                    SpriteRenderer sr = _sparkRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float arc = 4f * normalizedTime * (1f - normalizedTime);
                    float x = _originWorld.x + SparkVelX[i] * normalizedTime;
                    float y = _originWorld.y + SparkPeakY[i] * arc - 0.125f * normalizedTime * normalizedTime;
                    Color tint = Color.Lerp(hot, cool, normalizedTime);
                    float alpha = normalizedTime < 0.6f
                        ? 1.0f
                        : Mathf.Lerp(1.0f, 0.0f, (normalizedTime - 0.6f) / 0.4f);

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(alpha));
                    sr.enabled = alpha > 0.02f;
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
            if (s_flashSprite == null || s_flashTexture == null)
            {
                s_flashTexture = BuildFlashTexture();
                s_flashSprite = Sprite.Create(
                    s_flashTexture,
                    new Rect(0, 0, s_flashTexture.width, s_flashTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_sparkSprite == null || s_sparkTexture == null)
            {
                s_sparkTexture = BuildSparkTexture();
                s_sparkSprite = Sprite.Create(
                    s_sparkTexture,
                    new Rect(0, 0, s_sparkTexture.width, s_sparkTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildFlashTexture()
        {
            const int width = 11;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveForgeAnvilFlashTex"
            };

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - cx) / 5.0f;
                    float dy = (y - cy) / 3.0f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 c = new Color32(0, 0, 0, 0);

                    if (dist <= 1.0f)
                    {
                        float falloff = 1f - dist * dist;
                        byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(235f * falloff), 0, 255);
                        c = dist < 0.4f
                            ? new Color32(255, 255, 230, alpha)
                            : new Color32(255, 198, 92, alpha);
                    }

                    pixels[y * width + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildSparkTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveForgeAnvilSparkTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 glow = new Color32(255, 214, 118, 190);
            Color32 core = new Color32(255, 255, 240, 255);

            Color32[] pixels =
            {
                clear, glow,  clear,
                glow,  core,  glow,
                clear, glow,  clear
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
