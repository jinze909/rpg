using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art herb & coastal forage harvest feedback:
    /// renders 4 pooled 7x5 fluttering jade-emerald leaves and 3 pooled 3x3
    /// glistening morning dewdrops arcing gently outward on the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerForageBurst(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveForageLeafDewBurstOverhaul : MonoBehaviour
    {
        public const int LeafCount = 4;
        public const int DewdropCount = 3;
        public const float DefaultEffectDuration = 0.85f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int LeafSortingOrder = 46;
        private const int DewSortingOrder = 48;

        private static readonly float[] LeafVelocityX = { -0.52f, -0.22f, 0.24f, 0.54f };
        private static readonly float[] LeafPeakY = { 0.4375f, 0.5625f, 0.50f, 0.375f };
        private static readonly float[] LeafPhase = { 0.2f, 1.5f, 2.9f, 4.3f };

        private static readonly float[] DewVelocityX = { -0.34f, 0.04f, 0.36f };
        private static readonly float[] DewPeakY = { 0.625f, 0.75f, 0.5625f };

        private static RpgLiveForageLeafDewBurstOverhaul s_instance;
        private static Texture2D s_leafTexture;
        private static Sprite s_leafSprite;
        private static Texture2D s_dewTexture;
        private static Sprite s_dewSprite;

        private SpriteRenderer[] _leafRenderers;
        private SpriteRenderer[] _dewRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveForageLeafDewBurstOverhaul Instance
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
        public int LeafRendererCount => LeafCount;
        public int DewdropRendererCount => DewdropCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetLeafRenderer(int index)
        {
            if (_leafRenderers == null || index < 0 || index >= _leafRenderers.Length)
            {
                return null;
            }

            return _leafRenderers[index];
        }

        public SpriteRenderer GetDewdropRenderer(int index)
        {
            if (_dewRenderers == null || index < 0 || index >= _dewRenderers.Length)
            {
                return null;
            }

            return _dewRenderers[index];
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

            var host = new GameObject("RpgLiveForageLeafDewBurstOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveForageLeafDewBurstOverhaul>();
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

        public void TriggerForageBurst(Vector3 worldOrigin, float duration = DefaultEffectDuration)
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

            if (_leafRenderers != null)
            {
                for (int i = 0; i < _leafRenderers.Length; i++)
                {
                    if (_leafRenderers[i] != null)
                    {
                        _leafRenderers[i].enabled = false;
                    }
                }
            }

            if (_dewRenderers != null)
            {
                for (int i = 0; i < _dewRenderers.Length; i++)
                {
                    if (_dewRenderers[i] != null)
                    {
                        _dewRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_leafSprite);
            DestroyUnityObject(ref s_leafTexture);
            DestroyUnityObject(ref s_dewSprite);
            DestroyUnityObject(ref s_dewTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_leafRenderers == null || _leafRenderers.Length != LeafCount)
            {
                _leafRenderers = new SpriteRenderer[LeafCount];
                for (int i = 0; i < LeafCount; i++)
                {
                    var obj = new GameObject("ForageHerbLeaf_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_leafSprite;
                    sr.sortingOrder = LeafSortingOrder;
                    sr.enabled = false;
                    _leafRenderers[i] = sr;
                }
            }

            if (_dewRenderers == null || _dewRenderers.Length != DewdropCount)
            {
                _dewRenderers = new SpriteRenderer[DewdropCount];
                for (int i = 0; i < DewdropCount; i++)
                {
                    var obj = new GameObject("ForageMorningDew_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_dewSprite;
                    sr.sortingOrder = DewSortingOrder;
                    sr.enabled = false;
                    _dewRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            if (_leafRenderers != null)
            {
                for (int i = 0; i < _leafRenderers.Length; i++)
                {
                    SpriteRenderer sr = _leafRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    // Smooth parabolic lift and gentle flutter descent
                    float arc = 4f * normalizedTime * (1f - normalizedTime);
                    float flutterX = Mathf.Sin(normalizedTime * Mathf.PI * 3.0f + LeafPhase[i]) * 0.0625f;
                    float x = _originWorld.x + LeafVelocityX[i] * normalizedTime + flutterX;
                    float y = _originWorld.y + 0.0625f + LeafPeakY[i] * arc;
                    float alpha = normalizedTime < 0.7f
                        ? 1f
                        : Mathf.Lerp(1f, 0f, (normalizedTime - 0.7f) / 0.3f);
                    float tiltDeg = Mathf.Sin(normalizedTime * Mathf.PI * 2.5f + LeafPhase[i]) * 24f;

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.transform.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);
                    sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
                    sr.enabled = alpha > 0.02f;
                }
            }

            if (_dewRenderers != null)
            {
                for (int i = 0; i < _dewRenderers.Length; i++)
                {
                    SpriteRenderer sr = _dewRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float dewT = Mathf.Clamp01(normalizedTime / 0.82f);
                    if (normalizedTime >= 0.82f)
                    {
                        sr.enabled = false;
                        continue;
                    }

                    float arc = 4f * dewT * (1f - dewT);
                    float x = _originWorld.x + DewVelocityX[i] * dewT;
                    float y = _originWorld.y + 0.125f + DewPeakY[i] * arc;
                    float alpha = dewT < 0.65f
                        ? 1f
                        : Mathf.Lerp(1f, 0f, (dewT - 0.65f) / 0.35f);

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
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
            if (s_leafSprite == null || s_leafTexture == null)
            {
                s_leafTexture = BuildLeafTexture();
                s_leafSprite = Sprite.Create(
                    s_leafTexture,
                    new Rect(0, 0, s_leafTexture.width, s_leafTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_dewSprite == null || s_dewTexture == null)
            {
                s_dewTexture = BuildDewTexture();
                s_dewSprite = Sprite.Create(
                    s_dewTexture,
                    new Rect(0, 0, s_dewTexture.width, s_dewTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildLeafTexture()
        {
            const int width = 7;
            const int height = 5;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveForageLeafTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 dark = new Color32(28, 92, 54, 255);
            Color32 mid = new Color32(62, 168, 96, 255);
            Color32 light = new Color32(138, 224, 146, 255);

            Color32[] rowsTopToBottom =
            {
                clear, clear, clear, dark,  dark,  clear, clear,
                clear, clear, dark,  light, mid,   dark,  clear,
                clear, dark,  light, mid,   mid,   dark,  clear,
                dark,  mid,   mid,   dark,  clear, clear, clear,
                clear, dark,  clear, clear, clear, clear, clear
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

        private static Texture2D BuildDewTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveForageDewTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 aqua = new Color32(148, 232, 252, 225);
            Color32 glint = new Color32(255, 255, 255, 255);

            Color32[] pixels =
            {
                clear, aqua,  clear,
                aqua,  glint, aqua,
                clear, aqua,  clear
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
