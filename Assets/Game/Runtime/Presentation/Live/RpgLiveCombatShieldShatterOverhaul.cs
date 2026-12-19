using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art combat guard-break & shield-shatter visual feedback:
    /// renders an expanding 15x15 fractured cerulean barrier diamond ring and 4 pooled 5x5
    /// angular crystal shards dispersing outward on the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerShieldShatter(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatShieldShatterOverhaul : MonoBehaviour
    {
        public const int ShardCount = 4;
        public const float DefaultEffectDuration = 0.65f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int RingSortingOrder = 50;
        private const int ShardSortingOrder = 52;

        private static readonly float[] ShardDirX = { -0.625f, 0.625f, -0.50f, 0.50f };
        private static readonly float[] ShardDirY = { 0.4375f, 0.50f, -0.25f, -0.3125f };
        private static readonly float[] ShardSpinSpeed = { 210f, -240f, -180f, 225f };

        private static RpgLiveCombatShieldShatterOverhaul s_instance;
        private static Texture2D s_ringTexture;
        private static Sprite s_ringSprite;
        private static Texture2D s_shardTexture;
        private static Sprite s_shardSprite;

        private SpriteRenderer _fractureRingRenderer;
        private SpriteRenderer[] _shardRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveCombatShieldShatterOverhaul Instance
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
        public SpriteRenderer FractureRingRenderer => _fractureRingRenderer;
        public int ShardRendererCount => ShardCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetShardRenderer(int index)
        {
            if (_shardRenderers == null || index < 0 || index >= _shardRenderers.Length)
            {
                return null;
            }

            return _shardRenderers[index];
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

            var host = new GameObject("RpgLiveCombatShieldShatterOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatShieldShatterOverhaul>();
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

        public void TriggerShieldShatter(Vector3 worldOrigin, float duration = DefaultEffectDuration)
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

            if (_fractureRingRenderer != null)
            {
                _fractureRingRenderer.enabled = false;
            }

            if (_shardRenderers != null)
            {
                for (int i = 0; i < _shardRenderers.Length; i++)
                {
                    if (_shardRenderers[i] != null)
                    {
                        _shardRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_ringSprite);
            DestroyUnityObject(ref s_ringTexture);
            DestroyUnityObject(ref s_shardSprite);
            DestroyUnityObject(ref s_shardTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_fractureRingRenderer == null)
            {
                var obj = new GameObject("ShieldFractureRing");
                obj.transform.SetParent(transform, false);
                _fractureRingRenderer = obj.AddComponent<SpriteRenderer>();
                _fractureRingRenderer.sprite = s_ringSprite;
                _fractureRingRenderer.sortingOrder = RingSortingOrder;
                _fractureRingRenderer.enabled = false;
            }

            if (_shardRenderers == null || _shardRenderers.Length != ShardCount)
            {
                _shardRenderers = new SpriteRenderer[ShardCount];
                for (int i = 0; i < ShardCount; i++)
                {
                    var obj = new GameObject("ShieldCrystalShard_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_shardSprite;
                    sr.sortingOrder = ShardSortingOrder;
                    sr.enabled = false;
                    _shardRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            if (_fractureRingRenderer != null)
            {
                float ringT = Mathf.Clamp01(normalizedTime / 0.55f);
                if (normalizedTime >= 0.55f)
                {
                    _fractureRingRenderer.enabled = false;
                }
                else
                {
                    float scale = Mathf.Lerp(0.75f, 1.45f, 1f - (1f - ringT) * (1f - ringT));
                    float alpha = Mathf.Lerp(0.95f, 0.0f, ringT);
                    _fractureRingRenderer.transform.position = Quantize(_originWorld);
                    _fractureRingRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                    _fractureRingRenderer.color = new Color(0.72f, 0.94f, 1.0f, Mathf.Clamp01(alpha));
                    _fractureRingRenderer.enabled = alpha > 0.02f;
                }
            }

            if (_shardRenderers != null)
            {
                for (int i = 0; i < _shardRenderers.Length; i++)
                {
                    SpriteRenderer sr = _shardRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float ease = 1f - (1f - normalizedTime) * (1f - normalizedTime);
                    float gravityDrop = 0.375f * normalizedTime * normalizedTime;
                    float x = _originWorld.x + ShardDirX[i] * ease;
                    float y = _originWorld.y + ShardDirY[i] * ease - gravityDrop;
                    float alpha = normalizedTime < 0.62f
                        ? 1.0f
                        : Mathf.Lerp(1.0f, 0.0f, (normalizedTime - 0.62f) / 0.38f);

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.transform.localRotation = Quaternion.Euler(0f, 0f, ShardSpinSpeed[i] * normalizedTime);
                    sr.color = new Color(0.84f, 0.97f, 1.0f, Mathf.Clamp01(alpha));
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
            if (s_ringSprite == null || s_ringTexture == null)
            {
                s_ringTexture = BuildFractureRingTexture();
                s_ringSprite = Sprite.Create(
                    s_ringTexture,
                    new Rect(0, 0, s_ringTexture.width, s_ringTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_shardSprite == null || s_shardTexture == null)
            {
                s_shardTexture = BuildShardTexture();
                s_shardSprite = Sprite.Create(
                    s_shardTexture,
                    new Rect(0, 0, s_shardTexture.width, s_shardTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildFractureRingTexture()
        {
            const int size = 15;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatShieldFractureRingTex"
            };

            var pixels = new Color32[size * size];
            int center = size / 2;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    Color32 c = new Color32(0, 0, 0, 0);

                    if (manhattan == 6 || manhattan == 7)
                    {
                        // Leave crisp fracture notches along the 4 diagonal midpoints
                        bool notch = (Mathf.Abs(x - center) == 3 && Mathf.Abs(y - center) == 3);
                        if (!notch)
                        {
                            c = manhattan == 6
                                ? new Color32(255, 255, 255, 245)
                                : new Color32(118, 214, 252, 185);
                        }
                    }

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildShardTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatShieldShardTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 edge = new Color32(92, 198, 246, 235);
            Color32 facet = new Color32(182, 238, 255, 245);
            Color32 glint = new Color32(255, 255, 255, 255);

            Color32[] rowsTopToBottom =
            {
                clear, clear, edge,  clear, clear,
                clear, edge,  glint, edge,  clear,
                edge,  glint, facet, edge,  clear,
                clear, edge,  facet, edge,  clear,
                clear, clear, edge,  clear, clear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int srcRow = size - 1 - y;
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = rowsTopToBottom[srcRow * size + x];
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
