using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art coastal cliffside dandelion seed & warm pollen drift:
    /// renders 4 pooled 5x5 delicate ivory-cream pappus seeds drifting windward with
    /// buoyant vertical bobbing quantized to the 1/16 world-unit pixel grid.
    /// Dormant until explicitly activated via SetSeedDriftActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCliffsideSeedDriftOverhaul : MonoBehaviour
    {
        public const int SeedCount = 4;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int SeedSortingOrder = 43;
        private const float DriftCycleSeconds = 4.6f;

        private static readonly float[] SeedPhaseOffset = { 0.00f, 0.26f, 0.53f, 0.78f };
        private static readonly float[] SeedBaseY = { -0.25f, 0.125f, 0.4375f, -0.0625f };
        private static readonly float[] SeedBobAmp = { 0.125f, 0.1875f, 0.125f, 0.15625f };

        private static RpgLiveCliffsideSeedDriftOverhaul s_instance;
        private static Texture2D s_seedTexture;
        private static Sprite s_seedSprite;

        private SpriteRenderer[] _seedRenderers;
        private bool _isSeedDriftActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _windSpeedX = 0.3125f;

        public static RpgLiveCliffsideSeedDriftOverhaul Instance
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

        public bool IsSeedDriftActive => _isSeedDriftActive;
        public int SeedRendererCount => SeedCount;
        public float ElapsedTime => _elapsedTime;
        public float WindSpeedX
        {
            get => _windSpeedX;
            set => _windSpeedX = Mathf.Clamp(value, -1.0f, 1.0f);
        }

        public SpriteRenderer GetSeedRenderer(int index)
        {
            if (_seedRenderers == null || index < 0 || index >= _seedRenderers.Length)
            {
                return null;
            }

            return _seedRenderers[index];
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

            var host = new GameObject("RpgLiveCliffsideSeedDriftOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCliffsideSeedDriftOverhaul>();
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
            if (!_isSeedDriftActive)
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

        public void SetSeedDriftActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isSeedDriftActive = active;

            if (!active)
            {
                _elapsedTime = 0f;
                DisableAllRenderers();
                return;
            }

            EnsureRenderers();
            ApplyFrameState(_elapsedTime);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isSeedDriftActive)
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
            DestroyUnityObject(ref s_seedSprite);
            DestroyUnityObject(ref s_seedTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_seedRenderers == null || _seedRenderers.Length != SeedCount)
            {
                _seedRenderers = new SpriteRenderer[SeedCount];
                for (int i = 0; i < SeedCount; i++)
                {
                    var obj = new GameObject("CliffsideDandelionSeed_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_seedSprite;
                    sr.sortingOrder = SeedSortingOrder;
                    sr.enabled = false;
                    _seedRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_seedRenderers != null)
            {
                for (int i = 0; i < _seedRenderers.Length; i++)
                {
                    if (_seedRenderers[i] != null)
                    {
                        _seedRenderers[i].enabled = false;
                    }
                }
            }
        }

        private void ApplyFrameState(float elapsed)
        {
            if (_seedRenderers == null)
            {
                return;
            }

            float travelSpan = _windSpeedX * DriftCycleSeconds;
            for (int i = 0; i < _seedRenderers.Length; i++)
            {
                SpriteRenderer sr = _seedRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float t = Mathf.Repeat(elapsed / DriftCycleSeconds + SeedPhaseOffset[i], 1f);
                float x = _originWorld.x + (t - 0.5f) * travelSpan;
                float bob = Mathf.Sin((t * 3.0f + i * 0.9f) * Mathf.PI) * SeedBobAmp[i];
                float y = _originWorld.y + SeedBaseY[i] + bob;
                float alpha = t < 0.15f
                    ? Mathf.Lerp(0.10f, 0.86f, t / 0.15f)
                    : (t > 0.82f
                        ? Mathf.Lerp(0.86f, 0.0f, (t - 0.82f) / 0.18f)
                        : 0.86f);

                sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                sr.color = new Color(1.0f, 0.98f, 0.92f, Mathf.Clamp01(alpha));
                sr.enabled = alpha > 0.03f;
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
            if (s_seedSprite == null || s_seedTexture == null)
            {
                s_seedTexture = BuildSeedTexture();
                s_seedSprite = Sprite.Create(
                    s_seedTexture,
                    new Rect(0, 0, s_seedTexture.width, s_seedTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildSeedTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCliffsideSeedTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 fluff = new Color32(252, 250, 240, 225);
            Color32 stem = new Color32(214, 196, 148, 240);

            Color32[] rowsTopToBottom =
            {
                clear, fluff, fluff, fluff, clear,
                fluff, clear, fluff, clear, fluff,
                clear, clear, stem,  clear, clear,
                clear, clear, stem,  clear, clear,
                clear, clear, clear, clear, clear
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
