using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art coastal breeze gust & drifting blossom petals:
    /// renders a gliding 18x7 translucent seafoam-ivory wind ribbon and 3 pooled 5x3
    /// tumbling pale coastal petals quantized to the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerBreezeGust(worldOrigin, directionX).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCoastalBreezeRibbonPetalOverhaul : MonoBehaviour
    {
        public const int PetalCount = 3;
        public const float DefaultEffectDuration = 1.10f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int RibbonSortingOrder = 42;
        private const int PetalSortingOrder = 45;
        private const float RibbonTravelDistance = 1.75f;

        private static readonly float[] PetalOffsetX = { -0.375f, 0.0f, 0.3125f };
        private static readonly float[] PetalOffsetY = { 0.1875f, -0.125f, 0.0625f };
        private static readonly float[] PetalTravelScale = { 0.92f, 1.08f, 1.00f };
        private static readonly float[] PetalPhase = { 0.4f, 2.1f, 3.8f };

        private static RpgLiveCoastalBreezeRibbonPetalOverhaul s_instance;
        private static Texture2D s_ribbonTexture;
        private static Sprite s_ribbonSprite;
        private static Texture2D s_petalTexture;
        private static Sprite s_petalSprite;

        private SpriteRenderer _breezeRibbonRenderer;
        private SpriteRenderer[] _petalRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _gustDirectionX = 1f;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveCoastalBreezeRibbonPetalOverhaul Instance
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
        public SpriteRenderer BreezeRibbonRenderer => _breezeRibbonRenderer;
        public int PetalRendererCount => PetalCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;
        public float GustDirectionX => _gustDirectionX;

        public SpriteRenderer GetPetalRenderer(int index)
        {
            if (_petalRenderers == null || index < 0 || index >= _petalRenderers.Length)
            {
                return null;
            }

            return _petalRenderers[index];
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

            var host = new GameObject("RpgLiveCoastalBreezeRibbonPetalOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCoastalBreezeRibbonPetalOverhaul>();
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

        public void TriggerBreezeGust(
            Vector3 worldOrigin,
            float directionX = 1f,
            float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
            _gustDirectionX = directionX < 0f ? -1f : 1f;
            _effectDuration = Mathf.Max(0.3f, duration);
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

            if (_breezeRibbonRenderer != null)
            {
                _breezeRibbonRenderer.enabled = false;
            }

            if (_petalRenderers != null)
            {
                for (int i = 0; i < _petalRenderers.Length; i++)
                {
                    if (_petalRenderers[i] != null)
                    {
                        _petalRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_ribbonSprite);
            DestroyUnityObject(ref s_ribbonTexture);
            DestroyUnityObject(ref s_petalSprite);
            DestroyUnityObject(ref s_petalTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_breezeRibbonRenderer == null)
            {
                var obj = new GameObject("CoastalBreezeRibbon");
                obj.transform.SetParent(transform, false);
                _breezeRibbonRenderer = obj.AddComponent<SpriteRenderer>();
                _breezeRibbonRenderer.sprite = s_ribbonSprite;
                _breezeRibbonRenderer.sortingOrder = RibbonSortingOrder;
                _breezeRibbonRenderer.enabled = false;
            }

            if (_petalRenderers == null || _petalRenderers.Length != PetalCount)
            {
                _petalRenderers = new SpriteRenderer[PetalCount];
                for (int i = 0; i < PetalCount; i++)
                {
                    var obj = new GameObject("CoastalBreezePetal_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_petalSprite;
                    sr.sortingOrder = PetalSortingOrder;
                    sr.enabled = false;
                    _petalRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            float travel = RibbonTravelDistance * normalizedTime * _gustDirectionX;
            float fadeEnvelope = normalizedTime < 0.2f
                ? Mathf.Lerp(0.15f, 1.0f, normalizedTime / 0.2f)
                : (normalizedTime > 0.72f
                    ? Mathf.Lerp(1.0f, 0.0f, (normalizedTime - 0.72f) / 0.28f)
                    : 1.0f);

            if (_breezeRibbonRenderer != null)
            {
                float waveY = Mathf.Sin(normalizedTime * Mathf.PI * 2.0f) * 0.125f;
                _breezeRibbonRenderer.transform.position = Quantize(new Vector3(
                    _originWorld.x + travel,
                    _originWorld.y + waveY,
                    _originWorld.z));
                _breezeRibbonRenderer.flipX = _gustDirectionX < 0f;
                _breezeRibbonRenderer.color = new Color(0.88f, 0.97f, 1.0f, Mathf.Clamp01(0.58f * fadeEnvelope));
                _breezeRibbonRenderer.enabled = fadeEnvelope > 0.03f;
            }

            if (_petalRenderers != null)
            {
                for (int i = 0; i < _petalRenderers.Length; i++)
                {
                    SpriteRenderer sr = _petalRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float x = _originWorld.x + PetalOffsetX[i] * _gustDirectionX + travel * PetalTravelScale[i];
                    float y = _originWorld.y + PetalOffsetY[i] + Mathf.Sin(normalizedTime * Mathf.PI * 2.6f + PetalPhase[i]) * 0.1875f;
                    float tilt = Mathf.Sin(normalizedTime * Mathf.PI * 3.0f + PetalPhase[i]) * 28f;

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
                    sr.color = new Color(1.0f, 0.93f, 0.94f, Mathf.Clamp01(0.92f * fadeEnvelope));
                    sr.enabled = fadeEnvelope > 0.03f;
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
            if (s_ribbonSprite == null || s_ribbonTexture == null)
            {
                s_ribbonTexture = BuildRibbonTexture();
                s_ribbonSprite = Sprite.Create(
                    s_ribbonTexture,
                    new Rect(0, 0, s_ribbonTexture.width, s_ribbonTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_petalSprite == null || s_petalTexture == null)
            {
                s_petalTexture = BuildPetalTexture();
                s_petalSprite = Sprite.Create(
                    s_petalTexture,
                    new Rect(0, 0, s_petalTexture.width, s_petalTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildRibbonTexture()
        {
            const int width = 18;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCoastalBreezeRibbonTex"
            };

            var pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float ratio = (float)x / (width - 1);
                float centerY = 3.0f + Mathf.Sin(ratio * Mathf.PI * 2.0f) * 1.4f;
                float edgeTaper = Mathf.Sin(ratio * Mathf.PI);

                for (int y = 0; y < height; y++)
                {
                    float dy = Mathf.Abs(y - centerY);
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (dy <= 1.05f)
                    {
                        byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(225f * edgeTaper * (1f - dy * 0.55f)), 0, 255);
                        c = new Color32(236, 250, 255, alpha);
                    }

                    pixels[y * width + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildPetalTexture()
        {
            const int width = 5;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCoastalBreezePetalTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 rose = new Color32(246, 188, 200, 235);
            Color32 tip = new Color32(255, 240, 244, 255);

            Color32[] rowsTopToBottom =
            {
                clear, rose,  tip,   clear, clear,
                rose,  tip,   tip,   rose,  clear,
                clear, clear, rose,  rose,  clear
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
