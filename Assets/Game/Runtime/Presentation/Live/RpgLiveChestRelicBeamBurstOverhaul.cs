using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art treasure chest & relic cache discovery burst:
    /// renders a rising 12x20 warm golden relic light column and 4 pooled 5x5
    /// golden-ivory starlight glints quantized to the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerChestRelicBurst(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveChestRelicBeamBurstOverhaul : MonoBehaviour
    {
        public const int GlintCount = 4;
        public const float DefaultEffectDuration = 0.95f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int BeamSortingOrder = 45;
        private const int GlintSortingOrder = 48;

        private static readonly float[] GlintStartX = { -0.25f, -0.0625f, 0.0625f, 0.25f };
        private static readonly float[] GlintSpreadX = { -0.1875f, -0.0625f, 0.0625f, 0.1875f };
        private static readonly float[] GlintRiseY = { 0.6875f, 0.9375f, 0.875f, 0.625f };
        private static readonly float[] GlintDelay = { 0.00f, 0.08f, 0.04f, 0.12f };

        private static RpgLiveChestRelicBeamBurstOverhaul s_instance;
        private static Texture2D s_beamTexture;
        private static Sprite s_beamSprite;
        private static Texture2D s_glintTexture;
        private static Sprite s_glintSprite;

        private SpriteRenderer _relicBeamRenderer;
        private SpriteRenderer[] _glintRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveChestRelicBeamBurstOverhaul Instance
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
        public SpriteRenderer RelicBeamRenderer => _relicBeamRenderer;
        public int GlintRendererCount => GlintCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetGlintRenderer(int index)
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

            var host = new GameObject("RpgLiveChestRelicBeamBurstOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveChestRelicBeamBurstOverhaul>();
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

        public void TriggerChestRelicBurst(Vector3 worldOrigin, float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
            _effectDuration = Mathf.Max(0.25f, duration);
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

            if (_relicBeamRenderer != null)
            {
                _relicBeamRenderer.enabled = false;
            }

            if (_glintRenderers != null)
            {
                for (int i = 0; i < _glintRenderers.Length; i++)
                {
                    if (_glintRenderers[i] != null)
                    {
                        _glintRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_beamSprite);
            DestroyUnityObject(ref s_beamTexture);
            DestroyUnityObject(ref s_glintSprite);
            DestroyUnityObject(ref s_glintTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_relicBeamRenderer == null)
            {
                var obj = new GameObject("ChestRelicBeam");
                obj.transform.SetParent(transform, false);
                _relicBeamRenderer = obj.AddComponent<SpriteRenderer>();
                _relicBeamRenderer.sprite = s_beamSprite;
                _relicBeamRenderer.sortingOrder = BeamSortingOrder;
                _relicBeamRenderer.enabled = false;
            }

            if (_glintRenderers == null || _glintRenderers.Length != GlintCount)
            {
                _glintRenderers = new SpriteRenderer[GlintCount];
                for (int i = 0; i < GlintCount; i++)
                {
                    var obj = new GameObject("ChestRelicGlint_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_glintSprite;
                    sr.sortingOrder = GlintSortingOrder;
                    sr.enabled = false;
                    _glintRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            if (_relicBeamRenderer != null)
            {
                float beamScaleY = normalizedTime < 0.22f
                    ? Mathf.Lerp(0.35f, 1.15f, normalizedTime / 0.22f)
                    : Mathf.Lerp(1.15f, 0.92f, (normalizedTime - 0.22f) / 0.78f);
                float beamScaleX = Mathf.Lerp(0.85f, 1.15f, normalizedTime);
                float beamAlpha = normalizedTime < 0.18f
                    ? Mathf.Lerp(0.25f, 0.85f, normalizedTime / 0.18f)
                    : Mathf.Lerp(0.85f, 0.0f, (normalizedTime - 0.18f) / 0.82f);

                _relicBeamRenderer.transform.position = Quantize(new Vector3(
                    _originWorld.x,
                    _originWorld.y + 0.0625f,
                    _originWorld.z));
                _relicBeamRenderer.transform.localScale = new Vector3(beamScaleX, beamScaleY, 1f);
                _relicBeamRenderer.color = new Color(1.0f, 0.90f, 0.48f, Mathf.Clamp01(beamAlpha));
                _relicBeamRenderer.enabled = beamAlpha > 0.02f;
            }

            if (_glintRenderers != null)
            {
                for (int i = 0; i < _glintRenderers.Length; i++)
                {
                    SpriteRenderer sr = _glintRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float delay = GlintDelay[i];
                    float localT = (normalizedTime - delay) / Mathf.Max(0.2f, 1f - delay);
                    if (localT < 0f || localT >= 1f)
                    {
                        sr.enabled = false;
                        continue;
                    }

                    float ease = 1f - (1f - localT) * (1f - localT);
                    float x = _originWorld.x + GlintStartX[i] + GlintSpreadX[i] * ease;
                    float y = _originWorld.y + 0.125f + GlintRiseY[i] * ease;
                    float twinkle = 0.75f + 0.25f * Mathf.Sin(localT * Mathf.PI * 4.0f + i);
                    float alpha = (localT < 0.15f
                        ? Mathf.Lerp(0.3f, 1.0f, localT / 0.15f)
                        : Mathf.Lerp(1.0f, 0.0f, (localT - 0.15f) / 0.85f)) * twinkle;

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.color = new Color(1.0f, 0.96f, 0.72f, Mathf.Clamp01(alpha));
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
            if (s_beamSprite == null || s_beamTexture == null)
            {
                s_beamTexture = BuildBeamTexture();
                s_beamSprite = Sprite.Create(
                    s_beamTexture,
                    new Rect(0, 0, s_beamTexture.width, s_beamTexture.height),
                    new Vector2(0.5f, 0.0f),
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

        private static Texture2D BuildBeamTexture()
        {
            const int width = 12;
            const int height = 20;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveChestRelicBeamTex"
            };

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                float heightRatio = (float)y / (height - 1);
                float verticalFade = 1f - heightRatio * 0.88f;
                float halfWidth = Mathf.Lerp(3.2f, 5.5f, heightRatio);

                for (int x = 0; x < width; x++)
                {
                    float dx = Mathf.Abs(x - cx) / halfWidth;
                    Color32 c = new Color32(0, 0, 0, 0);

                    if (dx <= 1.0f)
                    {
                        float radialFade = 1f - dx * dx;
                        byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(220f * verticalFade * radialFade), 0, 255);
                        byte g = dx < 0.35f ? (byte)255 : (byte)238;
                        byte b = dx < 0.35f ? (byte)220 : (byte)155;
                        c = new Color32(255, g, b, alpha);
                    }

                    pixels[y * width + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildGlintTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveChestRelicGlintTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(255, 224, 118, 225);
            Color32 core = new Color32(255, 255, 245, 255);

            Color32[] pixels =
            {
                clear, clear, gold,  clear, clear,
                clear, gold,  core,  gold,  clear,
                gold,  core,  core,  core,  gold,
                clear, gold,  core,  gold,  clear,
                clear, clear, gold,  clear, clear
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
