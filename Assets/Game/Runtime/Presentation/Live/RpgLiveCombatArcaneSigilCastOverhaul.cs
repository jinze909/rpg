using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art combat spell-cast arcane sigil circle & rising rune motes:
    /// renders an expanding 18x12 sapphire-gold arcane sigil beneath the caster and 4 pooled
    /// 3x5 rising azure-gold spell motes quantized to the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerArcaneCast(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatArcaneSigilCastOverhaul : MonoBehaviour
    {
        public const int ArcaneMoteCount = 4;
        public const float DefaultEffectDuration = 0.85f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int SigilSortingOrder = 45;
        private const int MoteSortingOrder = 49;

        private static readonly float[] MoteStartAngle = { 0.3f, 1.87f, 3.44f, 5.01f };
        private static readonly float[] MoteRiseY = { 0.8125f, 0.9375f, 0.75f, 0.875f };

        private static RpgLiveCombatArcaneSigilCastOverhaul s_instance;
        private static Texture2D s_sigilTexture;
        private static Sprite s_sigilSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer _sigilCircleRenderer;
        private SpriteRenderer[] _moteRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveCombatArcaneSigilCastOverhaul Instance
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
        public SpriteRenderer SigilCircleRenderer => _sigilCircleRenderer;
        public int ArcaneMoteRendererCount => ArcaneMoteCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetArcaneMoteRenderer(int index)
        {
            if (_moteRenderers == null || index < 0 || index >= _moteRenderers.Length)
            {
                return null;
            }

            return _moteRenderers[index];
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

            var host = new GameObject("RpgLiveCombatArcaneSigilCastOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatArcaneSigilCastOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying)
            {
                if (s_instance != null && s_instance != this)
                {
                    Destroy(gameObject);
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

        public void TriggerArcaneCast(Vector3 worldOrigin, float duration = DefaultEffectDuration)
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

            if (_sigilCircleRenderer != null)
            {
                _sigilCircleRenderer.enabled = false;
            }

            if (_moteRenderers != null)
            {
                for (int i = 0; i < _moteRenderers.Length; i++)
                {
                    if (_moteRenderers[i] != null)
                    {
                        _moteRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_sigilSprite);
            DestroyUnityObject(ref s_sigilTexture);
            DestroyUnityObject(ref s_moteSprite);
            DestroyUnityObject(ref s_moteTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_sigilCircleRenderer == null)
            {
                var obj = new GameObject("CombatArcaneSigilCircle");
                obj.transform.SetParent(transform, false);
                _sigilCircleRenderer = obj.AddComponent<SpriteRenderer>();
                _sigilCircleRenderer.sprite = s_sigilSprite;
                _sigilCircleRenderer.sortingOrder = SigilSortingOrder;
                _sigilCircleRenderer.enabled = false;
            }

            if (_moteRenderers == null || _moteRenderers.Length != ArcaneMoteCount)
            {
                _moteRenderers = new SpriteRenderer[ArcaneMoteCount];
                for (int i = 0; i < ArcaneMoteCount; i++)
                {
                    var obj = new GameObject("CombatArcaneMote_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_moteSprite;
                    sr.sortingOrder = MoteSortingOrder;
                    sr.enabled = false;
                    _moteRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            float ease = 1f - (1f - normalizedTime) * (1f - normalizedTime);

            if (_sigilCircleRenderer != null)
            {
                float scale = Mathf.Lerp(0.60f, 1.30f, ease);
                float alpha = normalizedTime < 0.18f
                    ? Mathf.Lerp(0.30f, 0.90f, normalizedTime / 0.18f)
                    : Mathf.Lerp(0.90f, 0.0f, (normalizedTime - 0.18f) / 0.82f);

                _sigilCircleRenderer.transform.position = Quantize(_originWorld);
                _sigilCircleRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                _sigilCircleRenderer.color = new Color(0.58f, 0.84f, 1.0f, Mathf.Clamp01(alpha));
                _sigilCircleRenderer.enabled = alpha > 0.02f;
            }

            if (_moteRenderers != null)
            {
                for (int i = 0; i < _moteRenderers.Length; i++)
                {
                    SpriteRenderer sr = _moteRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float angle = MoteStartAngle[i] + normalizedTime * Mathf.PI * 1.8f;
                    float radius = Mathf.Lerp(0.4375f, 0.25f, ease);
                    float x = _originWorld.x + Mathf.Cos(angle) * radius;
                    float y = _originWorld.y + 0.0625f + MoteRiseY[i] * ease;
                    float alpha = normalizedTime < 0.16f
                        ? Mathf.Lerp(0.35f, 1.0f, normalizedTime / 0.16f)
                        : Mathf.Lerp(1.0f, 0.0f, (normalizedTime - 0.16f) / 0.84f);

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.color = new Color(0.96f, 0.92f, 0.62f, Mathf.Clamp01(alpha));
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
            if (s_sigilSprite == null || s_sigilTexture == null)
            {
                s_sigilTexture = BuildSigilTexture();
                s_sigilSprite = Sprite.Create(
                    s_sigilTexture,
                    new Rect(0, 0, s_sigilTexture.width, s_sigilTexture.height),
                    new Vector2(0.5f, 0.5f),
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

        private static Texture2D BuildSigilTexture()
        {
            const int width = 18;
            const int height = 12;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatArcaneSigilTex"
            };

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;
            float rx = 7.8f;
            float ry = 4.8f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 c = new Color32(0, 0, 0, 0);

                    bool outerRing = dist >= 0.78f && dist <= 1.04f;
                    bool innerStar = Mathf.Abs(dx) + Mathf.Abs(dy) >= 0.58f && Mathf.Abs(dx) + Mathf.Abs(dy) <= 0.74f;

                    if (outerRing)
                    {
                        c = new Color32(150, 218, 255, 225);
                    }
                    else if (innerStar)
                    {
                        c = new Color32(255, 232, 138, 210);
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
            const int width = 3;
            const int height = 5;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatArcaneMoteTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(255, 226, 128, 190);
            Color32 core = new Color32(255, 255, 245, 255);

            Color32[] rowsTopToBottom =
            {
                clear, gold,  clear,
                gold,  core,  gold,
                clear, core,  clear,
                clear, gold,  clear,
                clear, gold,  clear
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
