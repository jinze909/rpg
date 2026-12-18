using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art combat critical strike slash arc & impact sparks:
    /// renders a sweeping 17x15 crescent golden-ivory blade slash arc and 3 pooled 3x3
    /// incandescent impact sparks bursting outward on the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerCriticalSlash(worldOrigin, facingX).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatCriticalSlashArcOverhaul : MonoBehaviour
    {
        public const int ImpactSparkCount = 3;
        public const float DefaultEffectDuration = 0.55f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int ArcSortingOrder = 52;
        private const int SparkSortingOrder = 54;

        private static readonly float[] SparkVelX = { 0.5625f, 0.75f, 0.4375f };
        private static readonly float[] SparkVelY = { 0.4375f, 0.0625f, -0.375f };

        private static RpgLiveCombatCriticalSlashArcOverhaul s_instance;
        private static Texture2D s_arcTexture;
        private static Sprite s_arcSprite;
        private static Texture2D s_sparkTexture;
        private static Sprite s_sparkSprite;

        private SpriteRenderer _slashArcRenderer;
        private SpriteRenderer[] _sparkRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _facingX = 1f;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveCombatCriticalSlashArcOverhaul Instance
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
        public SpriteRenderer SlashArcRenderer => _slashArcRenderer;
        public int ImpactSparkRendererCount => ImpactSparkCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;
        public float FacingX => _facingX;

        public SpriteRenderer GetImpactSparkRenderer(int index)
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

            var host = new GameObject("RpgLiveCombatCriticalSlashArcOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatCriticalSlashArcOverhaul>();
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

        public void TriggerCriticalSlash(
            Vector3 worldOrigin,
            float facingX = 1f,
            float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
            _facingX = facingX < 0f ? -1f : 1f;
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

            if (_slashArcRenderer != null)
            {
                _slashArcRenderer.enabled = false;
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
            DestroyUnityObject(ref s_arcSprite);
            DestroyUnityObject(ref s_arcTexture);
            DestroyUnityObject(ref s_sparkSprite);
            DestroyUnityObject(ref s_sparkTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_slashArcRenderer == null)
            {
                var obj = new GameObject("CombatCriticalSlashArc");
                obj.transform.SetParent(transform, false);
                _slashArcRenderer = obj.AddComponent<SpriteRenderer>();
                _slashArcRenderer.sprite = s_arcSprite;
                _slashArcRenderer.sortingOrder = ArcSortingOrder;
                _slashArcRenderer.enabled = false;
            }

            if (_sparkRenderers == null || _sparkRenderers.Length != ImpactSparkCount)
            {
                _sparkRenderers = new SpriteRenderer[ImpactSparkCount];
                for (int i = 0; i < ImpactSparkCount; i++)
                {
                    var obj = new GameObject("CombatCriticalSpark_" + i);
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
            float ease = 1f - (1f - normalizedTime) * (1f - normalizedTime);

            if (_slashArcRenderer != null)
            {
                float sweepAngle = Mathf.Lerp(28f, -24f, ease) * _facingX;
                float scale = Mathf.Lerp(0.85f, 1.25f, ease);
                float alpha = normalizedTime < 0.16f
                    ? Mathf.Lerp(0.45f, 1.0f, normalizedTime / 0.16f)
                    : Mathf.Lerp(1.0f, 0.0f, (normalizedTime - 0.16f) / 0.84f);

                _slashArcRenderer.transform.position = Quantize(_originWorld);
                _slashArcRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                _slashArcRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, sweepAngle);
                _slashArcRenderer.flipX = _facingX < 0f;
                _slashArcRenderer.color = new Color(1.0f, 0.94f, 0.62f, Mathf.Clamp01(alpha));
                _slashArcRenderer.enabled = alpha > 0.02f;
            }

            if (_sparkRenderers != null)
            {
                for (int i = 0; i < _sparkRenderers.Length; i++)
                {
                    SpriteRenderer sr = _sparkRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float x = _originWorld.x + SparkVelX[i] * ease * _facingX;
                    float y = _originWorld.y + SparkVelY[i] * ease;
                    float alpha = normalizedTime < 0.55f
                        ? 1.0f
                        : Mathf.Lerp(1.0f, 0.0f, (normalizedTime - 0.55f) / 0.45f);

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
            if (s_arcSprite == null || s_arcTexture == null)
            {
                s_arcTexture = BuildSlashArcTexture();
                s_arcSprite = Sprite.Create(
                    s_arcTexture,
                    new Rect(0, 0, s_arcTexture.width, s_arcTexture.height),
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

        private static Texture2D BuildSlashArcTexture()
        {
            const int width = 17;
            const int height = 15;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatCriticalSlashArcTex"
            };

            var pixels = new Color32[width * height];
            float cx = 5.5f;
            float cy = 7.0f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float outerR = Mathf.Sqrt(dx * dx + dy * dy);
                    float innerR = Mathf.Sqrt((dx - 2.2f) * (dx - 2.2f) + dy * dy);
                    Color32 c = new Color32(0, 0, 0, 0);

                    if (dx >= 0.5f && outerR <= 7.4f && innerR >= 5.2f)
                    {
                        bool hotEdge = outerR >= 6.1f;
                        c = hotEdge
                            ? new Color32(255, 255, 236, 255)
                            : new Color32(255, 214, 96, 215);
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
                name = "RpgLiveCombatCriticalSparkTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(255, 224, 110, 200);
            Color32 core = new Color32(255, 255, 245, 255);

            Color32[] pixels =
            {
                clear, gold,  clear,
                gold,  core,  gold,
                clear, gold,  clear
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
