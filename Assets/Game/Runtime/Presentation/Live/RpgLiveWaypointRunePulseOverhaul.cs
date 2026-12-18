using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art fast-travel waypoint rune pulse & starlight tether feedback:
    /// renders an expanding 16x10 luminous cyan-ivory carved rune ring and 4 pooled 3x5
    /// rising cerulean rune-spark motes quantized to the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerWaypointPulse(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveWaypointRunePulseOverhaul : MonoBehaviour
    {
        public const int RuneMoteCount = 4;
        public const float DefaultEffectDuration = 0.90f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int RingSortingOrder = 44;
        private const int MoteSortingOrder = 47;

        private static readonly float[] MoteStartAngle = { 0.0f, 1.570796f, 3.141593f, 4.712389f };
        private static readonly float[] MoteRiseHeight = { 0.75f, 0.9375f, 0.8125f, 0.875f };

        private static RpgLiveWaypointRunePulseOverhaul s_instance;
        private static Texture2D s_ringTexture;
        private static Sprite s_ringSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer _runeRingRenderer;
        private SpriteRenderer[] _moteRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveWaypointRunePulseOverhaul Instance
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
        public SpriteRenderer RuneRingRenderer => _runeRingRenderer;
        public int RuneMoteRendererCount => RuneMoteCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetRuneMoteRenderer(int index)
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

            var host = new GameObject("RpgLiveWaypointRunePulseOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveWaypointRunePulseOverhaul>();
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

        public void TriggerWaypointPulse(Vector3 worldOrigin, float duration = DefaultEffectDuration)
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

            if (_runeRingRenderer != null)
            {
                _runeRingRenderer.enabled = false;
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
            DestroyUnityObject(ref s_ringSprite);
            DestroyUnityObject(ref s_ringTexture);
            DestroyUnityObject(ref s_moteSprite);
            DestroyUnityObject(ref s_moteTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_runeRingRenderer == null)
            {
                var obj = new GameObject("WaypointRuneRing");
                obj.transform.SetParent(transform, false);
                _runeRingRenderer = obj.AddComponent<SpriteRenderer>();
                _runeRingRenderer.sprite = s_ringSprite;
                _runeRingRenderer.sortingOrder = RingSortingOrder;
                _runeRingRenderer.enabled = false;
            }

            if (_moteRenderers == null || _moteRenderers.Length != RuneMoteCount)
            {
                _moteRenderers = new SpriteRenderer[RuneMoteCount];
                for (int i = 0; i < RuneMoteCount; i++)
                {
                    var obj = new GameObject("WaypointRuneMote_" + i);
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

            if (_runeRingRenderer != null)
            {
                float scale = Mathf.Lerp(0.65f, 1.45f, ease);
                float alpha = normalizedTime < 0.18f
                    ? Mathf.Lerp(0.30f, 0.92f, normalizedTime / 0.18f)
                    : Mathf.Lerp(0.92f, 0.0f, (normalizedTime - 0.18f) / 0.82f);

                _runeRingRenderer.transform.position = Quantize(_originWorld);
                _runeRingRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                _runeRingRenderer.color = new Color(0.56f, 0.94f, 1.0f, Mathf.Clamp01(alpha));
                _runeRingRenderer.enabled = alpha > 0.02f;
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

                    float angle = MoteStartAngle[i] + normalizedTime * Mathf.PI * 1.4f;
                    float radius = Mathf.Lerp(0.375f, 0.1875f, ease);
                    float x = _originWorld.x + Mathf.Cos(angle) * radius;
                    float y = _originWorld.y + 0.0625f + MoteRiseHeight[i] * ease;
                    float alpha = normalizedTime < 0.15f
                        ? Mathf.Lerp(0.35f, 1.0f, normalizedTime / 0.15f)
                        : Mathf.Lerp(1.0f, 0.0f, (normalizedTime - 0.15f) / 0.85f);

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.color = new Color(0.76f, 0.97f, 1.0f, Mathf.Clamp01(alpha));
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
                s_ringTexture = BuildRuneRingTexture();
                s_ringSprite = Sprite.Create(
                    s_ringTexture,
                    new Rect(0, 0, s_ringTexture.width, s_ringTexture.height),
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

        private static Texture2D BuildRuneRingTexture()
        {
            const int width = 16;
            const int height = 10;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveWaypointRuneRingTex"
            };

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;
            float rx = 6.8f;
            float ry = 4.0f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 c = new Color32(0, 0, 0, 0);

                    if (dist >= 0.74f && dist <= 1.05f)
                    {
                        bool runeNode = (Mathf.Abs(x - cx) < 1.1f || Mathf.Abs(y - cy) < 1.1f);
                        c = runeNode
                            ? new Color32(255, 255, 255, 245)
                            : new Color32(138, 236, 255, 200);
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
                name = "RpgLiveWaypointRuneMoteTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 cyan = new Color32(126, 230, 255, 195);
            Color32 core = new Color32(255, 255, 255, 255);

            Color32[] rowsTopToBottom =
            {
                clear, cyan,  clear,
                cyan,  core,  cyan,
                clear, core,  clear,
                clear, cyan,  clear,
                clear, cyan,  clear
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
