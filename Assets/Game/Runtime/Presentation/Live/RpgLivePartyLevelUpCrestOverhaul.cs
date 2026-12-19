using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art party level-up & milestone celebration visual feedback:
    /// renders an expanding 17x17 golden-ivory 8-point radiant crest halo and 5 pooled
    /// 3x7 rising golden celebration light streaks quantized to the 1/16 pixel grid.
    /// Dormant until triggered via TriggerLevelUpCrest(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLivePartyLevelUpCrestOverhaul : MonoBehaviour
    {
        public const int StreakCount = 5;
        public const float DefaultEffectDuration = 1.05f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int HaloSortingOrder = 46;
        private const int StreakSortingOrder = 49;

        private static readonly float[] StreakBaseX = { -0.375f, -0.1875f, 0.0f, 0.1875f, 0.375f };
        private static readonly float[] StreakDelay = { 0.00f, 0.08f, 0.03f, 0.11f, 0.06f };
        private static readonly float[] StreakRiseY = { 0.875f, 1.0625f, 1.1875f, 1.00f, 0.8125f };

        private static RpgLivePartyLevelUpCrestOverhaul s_instance;
        private static Texture2D s_haloTexture;
        private static Sprite s_haloSprite;
        private static Texture2D s_streakTexture;
        private static Sprite s_streakSprite;

        private SpriteRenderer _crestHaloRenderer;
        private SpriteRenderer[] _streakRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLivePartyLevelUpCrestOverhaul Instance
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
        public SpriteRenderer CrestHaloRenderer => _crestHaloRenderer;
        public int StreakRendererCount => StreakCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetStreakRenderer(int index)
        {
            if (_streakRenderers == null || index < 0 || index >= _streakRenderers.Length)
            {
                return null;
            }

            return _streakRenderers[index];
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

            var host = new GameObject("RpgLivePartyLevelUpCrestOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLivePartyLevelUpCrestOverhaul>();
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

        public void TriggerLevelUpCrest(Vector3 worldOrigin, float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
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

            if (_crestHaloRenderer != null)
            {
                _crestHaloRenderer.enabled = false;
            }

            if (_streakRenderers != null)
            {
                for (int i = 0; i < _streakRenderers.Length; i++)
                {
                    if (_streakRenderers[i] != null)
                    {
                        _streakRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_haloSprite);
            DestroyUnityObject(ref s_haloTexture);
            DestroyUnityObject(ref s_streakSprite);
            DestroyUnityObject(ref s_streakTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_crestHaloRenderer == null)
            {
                var obj = new GameObject("PartyLevelUpCrestHalo");
                obj.transform.SetParent(transform, false);
                _crestHaloRenderer = obj.AddComponent<SpriteRenderer>();
                _crestHaloRenderer.sprite = s_haloSprite;
                _crestHaloRenderer.sortingOrder = HaloSortingOrder;
                _crestHaloRenderer.enabled = false;
            }

            if (_streakRenderers == null || _streakRenderers.Length != StreakCount)
            {
                _streakRenderers = new SpriteRenderer[StreakCount];
                for (int i = 0; i < StreakCount; i++)
                {
                    var obj = new GameObject("PartyLevelUpStreak_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_streakSprite;
                    sr.sortingOrder = StreakSortingOrder;
                    sr.enabled = false;
                    _streakRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            if (_crestHaloRenderer != null)
            {
                float ease = 1f - (1f - normalizedTime) * (1f - normalizedTime);
                float haloRise = 0.375f * ease;
                float scale = Mathf.Lerp(0.70f, 1.25f, ease);
                float alpha = normalizedTime < 0.2f
                    ? Mathf.Lerp(0.25f, 0.92f, normalizedTime / 0.2f)
                    : Mathf.Lerp(0.92f, 0.0f, (normalizedTime - 0.2f) / 0.8f);

                _crestHaloRenderer.transform.position = Quantize(new Vector3(
                    _originWorld.x,
                    _originWorld.y + 0.125f + haloRise,
                    _originWorld.z));
                _crestHaloRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                _crestHaloRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, normalizedTime * 36f);
                _crestHaloRenderer.color = new Color(1.0f, 0.93f, 0.56f, Mathf.Clamp01(alpha));
                _crestHaloRenderer.enabled = alpha > 0.02f;
            }

            if (_streakRenderers != null)
            {
                for (int i = 0; i < _streakRenderers.Length; i++)
                {
                    SpriteRenderer sr = _streakRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float delay = StreakDelay[i];
                    float localT = (normalizedTime - delay) / Mathf.Max(0.2f, 1f - delay);
                    if (localT < 0f || localT >= 1f)
                    {
                        sr.enabled = false;
                        continue;
                    }

                    float ease = 1f - (1f - localT) * (1f - localT);
                    float y = _originWorld.y + 0.0625f + StreakRiseY[i] * ease;
                    float alpha = localT < 0.16f
                        ? Mathf.Lerp(0.30f, 1.0f, localT / 0.16f)
                        : Mathf.Lerp(1.0f, 0.0f, (localT - 0.16f) / 0.84f);

                    sr.transform.position = Quantize(new Vector3(
                        _originWorld.x + StreakBaseX[i],
                        y,
                        _originWorld.z));
                    sr.color = new Color(1.0f, 0.96f, 0.70f, Mathf.Clamp01(alpha));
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
            if (s_haloSprite == null || s_haloTexture == null)
            {
                s_haloTexture = BuildHaloTexture();
                s_haloSprite = Sprite.Create(
                    s_haloTexture,
                    new Rect(0, 0, s_haloTexture.width, s_haloTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_streakSprite == null || s_streakTexture == null)
            {
                s_streakTexture = BuildStreakTexture();
                s_streakSprite = Sprite.Create(
                    s_streakTexture,
                    new Rect(0, 0, s_streakTexture.width, s_streakTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildHaloTexture()
        {
            const int size = 17;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLivePartyLevelUpHaloTex"
            };

            var pixels = new Color32[size * size];
            int c = size / 2;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Abs(x - c);
                    int dy = Mathf.Abs(y - c);
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 col = new Color32(0, 0, 0, 0);

                    bool onRing = radius >= 5.2f && radius <= 6.8f;
                    bool onCardinalRay = (dx == 0 && dy >= 4 && dy <= 8) || (dy == 0 && dx >= 4 && dx <= 8);
                    bool onDiagRay = dx == dy && dx >= 3 && dx <= 6;

                    if (onCardinalRay || onDiagRay)
                    {
                        col = new Color32(255, 252, 224, 245);
                    }
                    else if (onRing)
                    {
                        col = new Color32(255, 226, 122, 210);
                    }

                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildStreakTexture()
        {
            const int width = 3;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLivePartyLevelUpStreakTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 tail = new Color32(255, 214, 102, 115);
            Color32 mid = new Color32(255, 236, 156, 205);
            Color32 tip = new Color32(255, 255, 240, 255);

            Color32[] rowsTopToBottom =
            {
                clear, tip,   clear,
                mid,   tip,   mid,
                clear, tip,   clear,
                clear, mid,   clear,
                clear, mid,   clear,
                clear, tail,  clear,
                clear, tail,  clear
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
