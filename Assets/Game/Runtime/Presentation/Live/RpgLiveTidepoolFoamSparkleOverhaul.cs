using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art coastal tidepool shimmer & sea-foam lapping atmosphere:
    /// renders 2 pooled 14x4 translucent sea-foam crest bars and 4 pooled 3x3
    /// bioluminescent aqua-pearl tidepool sparkles quantized to the 1/16 pixel grid.
    /// Dormant until explicitly activated via SetTidepoolActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveTidepoolFoamSparkleOverhaul : MonoBehaviour
    {
        public const int FoamCount = 2;
        public const int SparkleCount = 4;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int FoamSortingOrder = 36;
        private const int SparkleSortingOrder = 39;
        private const float TidePeriodSeconds = 2.8f;

        private static readonly float[] FoamOffsetY = { 0.125f, -0.1875f };
        private static readonly float[] FoamPhase = { 0.0f, 1.8f };
        private static readonly float[] SparkleOffsetX = { -0.4375f, -0.125f, 0.1875f, 0.4375f };
        private static readonly float[] SparkleOffsetY = { 0.0625f, -0.125f, 0.125f, -0.0625f };
        private static readonly float[] SparklePhase = { 0.2f, 1.7f, 3.3f, 4.9f };

        private static RpgLiveTidepoolFoamSparkleOverhaul s_instance;
        private static Texture2D s_foamTexture;
        private static Sprite s_foamSprite;
        private static Texture2D s_sparkleTexture;
        private static Sprite s_sparkleSprite;

        private SpriteRenderer[] _foamRenderers;
        private SpriteRenderer[] _sparkleRenderers;
        private bool _isTidepoolActive;
        private Vector3 _originWorld;
        private float _elapsedTime;

        public static RpgLiveTidepoolFoamSparkleOverhaul Instance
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

        public bool IsTidepoolActive => _isTidepoolActive;
        public int FoamRendererCount => FoamCount;
        public int SparkleRendererCount => SparkleCount;
        public float ElapsedTime => _elapsedTime;

        public SpriteRenderer GetFoamRenderer(int index)
        {
            if (_foamRenderers == null || index < 0 || index >= _foamRenderers.Length)
            {
                return null;
            }

            return _foamRenderers[index];
        }

        public SpriteRenderer GetSparkleRenderer(int index)
        {
            if (_sparkleRenderers == null || index < 0 || index >= _sparkleRenderers.Length)
            {
                return null;
            }

            return _sparkleRenderers[index];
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

            var host = new GameObject("RpgLiveTidepoolFoamSparkleOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveTidepoolFoamSparkleOverhaul>();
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
            if (!_isTidepoolActive)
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

        public void SetTidepoolActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isTidepoolActive = active;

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
            if (!_isTidepoolActive)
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
            DestroyUnityObject(ref s_foamSprite);
            DestroyUnityObject(ref s_foamTexture);
            DestroyUnityObject(ref s_sparkleSprite);
            DestroyUnityObject(ref s_sparkleTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_foamRenderers == null || _foamRenderers.Length != FoamCount)
            {
                _foamRenderers = new SpriteRenderer[FoamCount];
                for (int i = 0; i < FoamCount; i++)
                {
                    var obj = new GameObject("TidepoolFoamCrest_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_foamSprite;
                    sr.sortingOrder = FoamSortingOrder;
                    sr.enabled = false;
                    _foamRenderers[i] = sr;
                }
            }

            if (_sparkleRenderers == null || _sparkleRenderers.Length != SparkleCount)
            {
                _sparkleRenderers = new SpriteRenderer[SparkleCount];
                for (int i = 0; i < SparkleCount; i++)
                {
                    var obj = new GameObject("TidepoolSparkleMote_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_sparkleSprite;
                    sr.sortingOrder = SparkleSortingOrder;
                    sr.enabled = false;
                    _sparkleRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_foamRenderers != null)
            {
                for (int i = 0; i < _foamRenderers.Length; i++)
                {
                    if (_foamRenderers[i] != null)
                    {
                        _foamRenderers[i].enabled = false;
                    }
                }
            }

            if (_sparkleRenderers != null)
            {
                for (int i = 0; i < _sparkleRenderers.Length; i++)
                {
                    if (_sparkleRenderers[i] != null)
                    {
                        _sparkleRenderers[i].enabled = false;
                    }
                }
            }
        }

        private void ApplyFrameState(float elapsed)
        {
            if (_foamRenderers != null)
            {
                for (int i = 0; i < _foamRenderers.Length; i++)
                {
                    SpriteRenderer sr = _foamRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float wave = Mathf.Sin((elapsed / TidePeriodSeconds) * Mathf.PI * 2f + FoamPhase[i]);
                    float lapY = wave * 0.125f;
                    float swayX = Mathf.Cos((elapsed / TidePeriodSeconds) * Mathf.PI * 2f + FoamPhase[i]) * 0.0625f;
                    float alpha = 0.42f + 0.34f * (0.5f + 0.5f * wave);

                    sr.transform.position = Quantize(new Vector3(
                        _originWorld.x + swayX,
                        _originWorld.y + FoamOffsetY[i] + lapY,
                        _originWorld.z));
                    sr.color = new Color(0.84f, 0.97f, 1.0f, Mathf.Clamp01(alpha));
                    sr.enabled = true;
                }
            }

            if (_sparkleRenderers != null)
            {
                for (int i = 0; i < _sparkleRenderers.Length; i++)
                {
                    SpriteRenderer sr = _sparkleRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * 3.1f + SparklePhase[i]);
                    float alpha = 0.22f + 0.72f * pulse * pulse;
                    float bobY = Mathf.Sin(elapsed * 1.4f + SparklePhase[i]) * 0.0625f;

                    sr.transform.position = Quantize(new Vector3(
                        _originWorld.x + SparkleOffsetX[i],
                        _originWorld.y + SparkleOffsetY[i] + bobY,
                        _originWorld.z));
                    sr.color = new Color(0.68f, 0.98f, 0.96f, Mathf.Clamp01(alpha));
                    sr.enabled = alpha > 0.05f;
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
            if (s_foamSprite == null || s_foamTexture == null)
            {
                s_foamTexture = BuildFoamTexture();
                s_foamSprite = Sprite.Create(
                    s_foamTexture,
                    new Rect(0, 0, s_foamTexture.width, s_foamTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_sparkleSprite == null || s_sparkleTexture == null)
            {
                s_sparkleTexture = BuildSparkleTexture();
                s_sparkleSprite = Sprite.Create(
                    s_sparkleTexture,
                    new Rect(0, 0, s_sparkleTexture.width, s_sparkleTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildFoamTexture()
        {
            const int width = 14;
            const int height = 4;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveTidepoolFoamTex"
            };

            var pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float ratio = (float)x / (width - 1);
                float envelope = Mathf.Sin(ratio * Mathf.PI);

                for (int y = 0; y < height; y++)
                {
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (y == 1 || y == 2)
                    {
                        byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt((y == 2 ? 225f : 140f) * envelope), 0, 255);
                        c = new Color32(236, 252, 255, alpha);
                    }

                    pixels[y * width + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildSparkleTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveTidepoolSparkleTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 aqua = new Color32(138, 246, 238, 175);
            Color32 core = new Color32(255, 255, 255, 255);

            Color32[] pixels =
            {
                clear, aqua,  clear,
                aqua,  core,  aqua,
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
