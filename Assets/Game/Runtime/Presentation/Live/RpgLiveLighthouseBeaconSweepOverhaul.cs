using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art harbor lighthouse sweeping beacon & sea-mist motes:
    /// renders a rotating 24x12 translucent warm ivory-gold beacon cone and 3 pooled 3x3
    /// luminous mist motes quantized to the 1/16 world-unit pixel grid.
    /// Dormant until explicitly activated via SetBeaconActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveLighthouseBeaconSweepOverhaul : MonoBehaviour
    {
        public const int MistMoteCount = 3;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int ConeSortingOrder = 38;
        private const int MoteSortingOrder = 40;
        private const float SweepPeriodSeconds = 4.8f;
        private const float MaxSweepAngleDegrees = 22f;

        private static readonly float[] MoteBaseX = { 0.4375f, 0.875f, 1.25f };
        private static readonly float[] MoteBaseY = { -0.125f, 0.125f, -0.0625f };
        private static readonly float[] MotePhase = { 0.3f, 1.9f, 3.7f };

        private static RpgLiveLighthouseBeaconSweepOverhaul s_instance;
        private static Texture2D s_coneTexture;
        private static Sprite s_coneSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer _beaconConeRenderer;
        private SpriteRenderer[] _mistMoteRenderers;
        private bool _isBeaconActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _currentSweepAngleDegrees;

        public static RpgLiveLighthouseBeaconSweepOverhaul Instance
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

        public bool IsBeaconActive => _isBeaconActive;
        public SpriteRenderer BeaconConeRenderer => _beaconConeRenderer;
        public int MistMoteRendererCount => MistMoteCount;
        public float ElapsedTime => _elapsedTime;
        public float CurrentSweepAngleDegrees => _currentSweepAngleDegrees;

        public SpriteRenderer GetMistMoteRenderer(int index)
        {
            if (_mistMoteRenderers == null || index < 0 || index >= _mistMoteRenderers.Length)
            {
                return null;
            }

            return _mistMoteRenderers[index];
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

            var host = new GameObject("RpgLiveLighthouseBeaconSweepOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveLighthouseBeaconSweepOverhaul>();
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
            if (!_isBeaconActive)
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

        public void SetBeaconActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isBeaconActive = active;

            if (!active)
            {
                _elapsedTime = 0f;
                _currentSweepAngleDegrees = 0f;
                DisableAllRenderers();
                return;
            }

            EnsureRenderers();
            ApplyFrameState(_elapsedTime);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isBeaconActive)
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
            DestroyUnityObject(ref s_coneSprite);
            DestroyUnityObject(ref s_coneTexture);
            DestroyUnityObject(ref s_moteSprite);
            DestroyUnityObject(ref s_moteTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_beaconConeRenderer == null)
            {
                var obj = new GameObject("LighthouseBeaconCone");
                obj.transform.SetParent(transform, false);
                _beaconConeRenderer = obj.AddComponent<SpriteRenderer>();
                _beaconConeRenderer.sprite = s_coneSprite;
                _beaconConeRenderer.sortingOrder = ConeSortingOrder;
                _beaconConeRenderer.enabled = false;
            }

            if (_mistMoteRenderers == null || _mistMoteRenderers.Length != MistMoteCount)
            {
                _mistMoteRenderers = new SpriteRenderer[MistMoteCount];
                for (int i = 0; i < MistMoteCount; i++)
                {
                    var obj = new GameObject("LighthouseMistMote_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_moteSprite;
                    sr.sortingOrder = MoteSortingOrder;
                    sr.enabled = false;
                    _mistMoteRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_beaconConeRenderer != null)
            {
                _beaconConeRenderer.enabled = false;
            }

            if (_mistMoteRenderers != null)
            {
                for (int i = 0; i < _mistMoteRenderers.Length; i++)
                {
                    if (_mistMoteRenderers[i] != null)
                    {
                        _mistMoteRenderers[i].enabled = false;
                    }
                }
            }
        }

        private void ApplyFrameState(float elapsed)
        {
            float sweepPhase = (elapsed / SweepPeriodSeconds) * Mathf.PI * 2f;
            _currentSweepAngleDegrees = Mathf.Sin(sweepPhase) * MaxSweepAngleDegrees;

            if (_beaconConeRenderer != null)
            {
                float pulseAlpha = 0.42f + 0.14f * Mathf.Cos(sweepPhase);
                _beaconConeRenderer.transform.position = Quantize(_originWorld);
                _beaconConeRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, _currentSweepAngleDegrees);
                _beaconConeRenderer.color = new Color(1.0f, 0.94f, 0.72f, pulseAlpha);
                _beaconConeRenderer.enabled = true;
            }

            if (_mistMoteRenderers != null)
            {
                for (int i = 0; i < _mistMoteRenderers.Length; i++)
                {
                    SpriteRenderer sr = _mistMoteRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float driftX = Mathf.Sin(elapsed * 0.9f + MotePhase[i]) * 0.125f;
                    float driftY = Mathf.Cos(elapsed * 0.7f + MotePhase[i]) * 0.09375f;
                    float shimmer = 0.48f + 0.36f * (0.5f + 0.5f * Mathf.Sin(elapsed * 2.2f + MotePhase[i]));

                    sr.transform.position = Quantize(new Vector3(
                        _originWorld.x + MoteBaseX[i] + driftX,
                        _originWorld.y + MoteBaseY[i] + driftY,
                        _originWorld.z));
                    sr.color = new Color(1.0f, 0.97f, 0.84f, Mathf.Clamp01(shimmer));
                    sr.enabled = true;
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
            if (s_coneSprite == null || s_coneTexture == null)
            {
                s_coneTexture = BuildConeTexture();
                s_coneSprite = Sprite.Create(
                    s_coneTexture,
                    new Rect(0, 0, s_coneTexture.width, s_coneTexture.height),
                    new Vector2(0.0f, 0.5f),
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

        private static Texture2D BuildConeTexture()
        {
            const int width = 24;
            const int height = 12;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveLighthouseBeaconConeTex"
            };

            var pixels = new Color32[width * height];
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float distRatio = (float)x / (width - 1);
                    float halfSpread = Mathf.Lerp(1.2f, 5.6f, distRatio);
                    float dy = Mathf.Abs(y - cy) / halfSpread;
                    Color32 c = new Color32(0, 0, 0, 0);

                    if (dy <= 1.0f)
                    {
                        float lengthFade = 1f - distRatio * 0.85f;
                        float edgeFade = 1f - dy * dy;
                        byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(215f * lengthFade * edgeFade), 0, 255);
                        c = new Color32(255, 246, 200, alpha);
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
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveLighthouseMistMoteTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 halo = new Color32(255, 244, 198, 130);
            Color32 core = new Color32(255, 255, 240, 240);

            Color32[] pixels =
            {
                clear, halo,  clear,
                halo,  core,  halo,
                clear, halo,  clear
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
