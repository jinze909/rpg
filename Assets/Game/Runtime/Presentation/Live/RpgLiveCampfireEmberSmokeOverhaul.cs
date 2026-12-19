using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art campfire & hearth atmosphere:
    /// renders 4 pooled 3x3 glowing amber-orange rising ember sparks and 3 pooled 7x5
    /// soft translucent woodsmoke wisps quantized to the 1/16 world-unit pixel grid.
    /// Dormant until explicitly activated via SetCampfireActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCampfireEmberSmokeOverhaul : MonoBehaviour
    {
        public const int EmberCount = 4;
        public const int SmokeCount = 3;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int SmokeSortingOrder = 42;
        private const int EmberSortingOrder = 45;
        private const float EmberCycleSeconds = 1.4f;
        private const float SmokeCycleSeconds = 2.6f;

        private static readonly float[] EmberPhaseOffset = { 0.00f, 0.27f, 0.54f, 0.78f };
        private static readonly float[] EmberBaseX = { -0.1875f, -0.0625f, 0.0625f, 0.1875f };
        private static readonly float[] EmberRiseHeight = { 0.875f, 1.0625f, 0.9375f, 0.8125f };

        private static readonly float[] SmokePhaseOffset = { 0.00f, 0.34f, 0.68f };
        private static readonly float[] SmokeBaseX = { -0.125f, 0.0f, 0.125f };
        private static readonly float[] SmokeRiseHeight = { 1.25f, 1.4375f, 1.3125f };

        private static RpgLiveCampfireEmberSmokeOverhaul s_instance;
        private static Texture2D s_emberTexture;
        private static Sprite s_emberSprite;
        private static Texture2D s_smokeTexture;
        private static Sprite s_smokeSprite;

        private SpriteRenderer[] _emberRenderers;
        private SpriteRenderer[] _smokeRenderers;
        private bool _isCampfireActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _windDriftX = 0.1875f;

        public static RpgLiveCampfireEmberSmokeOverhaul Instance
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

        public bool IsCampfireActive => _isCampfireActive;
        public int EmberRendererCount => EmberCount;
        public int SmokeRendererCount => SmokeCount;
        public float ElapsedTime => _elapsedTime;
        public float WindDriftX
        {
            get => _windDriftX;
            set => _windDriftX = Mathf.Clamp(value, -0.75f, 0.75f);
        }

        public SpriteRenderer GetEmberRenderer(int index)
        {
            if (_emberRenderers == null || index < 0 || index >= _emberRenderers.Length)
            {
                return null;
            }

            return _emberRenderers[index];
        }

        public SpriteRenderer GetSmokeRenderer(int index)
        {
            if (_smokeRenderers == null || index < 0 || index >= _smokeRenderers.Length)
            {
                return null;
            }

            return _smokeRenderers[index];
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

            var host = new GameObject("RpgLiveCampfireEmberSmokeOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCampfireEmberSmokeOverhaul>();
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
            if (!_isCampfireActive)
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

        public void SetCampfireActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isCampfireActive = active;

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
            if (!_isCampfireActive)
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
            DestroyUnityObject(ref s_emberSprite);
            DestroyUnityObject(ref s_emberTexture);
            DestroyUnityObject(ref s_smokeSprite);
            DestroyUnityObject(ref s_smokeTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_smokeRenderers == null || _smokeRenderers.Length != SmokeCount)
            {
                _smokeRenderers = new SpriteRenderer[SmokeCount];
                for (int i = 0; i < SmokeCount; i++)
                {
                    var obj = new GameObject("CampfireSmokeWisp_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_smokeSprite;
                    sr.sortingOrder = SmokeSortingOrder;
                    sr.enabled = false;
                    _smokeRenderers[i] = sr;
                }
            }

            if (_emberRenderers == null || _emberRenderers.Length != EmberCount)
            {
                _emberRenderers = new SpriteRenderer[EmberCount];
                for (int i = 0; i < EmberCount; i++)
                {
                    var obj = new GameObject("CampfireEmberSpark_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_emberSprite;
                    sr.sortingOrder = EmberSortingOrder;
                    sr.enabled = false;
                    _emberRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_emberRenderers != null)
            {
                for (int i = 0; i < _emberRenderers.Length; i++)
                {
                    if (_emberRenderers[i] != null)
                    {
                        _emberRenderers[i].enabled = false;
                    }
                }
            }

            if (_smokeRenderers != null)
            {
                for (int i = 0; i < _smokeRenderers.Length; i++)
                {
                    if (_smokeRenderers[i] != null)
                    {
                        _smokeRenderers[i].enabled = false;
                    }
                }
            }
        }

        private void ApplyFrameState(float elapsed)
        {
            if (_emberRenderers != null)
            {
                for (int i = 0; i < _emberRenderers.Length; i++)
                {
                    SpriteRenderer sr = _emberRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float t = Mathf.Repeat(elapsed / EmberCycleSeconds + EmberPhaseOffset[i], 1f);
                    float sway = Mathf.Sin((t * 2.5f + i * 0.7f) * Mathf.PI) * 0.0625f;
                    float x = _originWorld.x + EmberBaseX[i] + sway + _windDriftX * t * 0.65f;
                    float y = _originWorld.y + 0.125f + EmberRiseHeight[i] * t;

                    // Cool from bright amber-gold near the logs to warm ember-orange as it rises
                    Color hot = new Color(1.0f, 0.86f, 0.34f, 1f);
                    Color cool = new Color(0.95f, 0.36f, 0.14f, 1f);
                    Color tint = Color.Lerp(hot, cool, t);
                    float alpha = t < 0.12f
                        ? Mathf.Lerp(0.35f, 1.0f, t / 0.12f)
                        : Mathf.Lerp(1.0f, 0.0f, (t - 0.12f) / 0.88f);

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(alpha));
                    sr.enabled = alpha > 0.03f;
                }
            }

            if (_smokeRenderers != null)
            {
                for (int i = 0; i < _smokeRenderers.Length; i++)
                {
                    SpriteRenderer sr = _smokeRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float t = Mathf.Repeat(elapsed / SmokeCycleSeconds + SmokePhaseOffset[i], 1f);
                    float sway = Mathf.Sin((t * 1.6f + i * 1.1f) * Mathf.PI) * 0.09375f;
                    float x = _originWorld.x + SmokeBaseX[i] + sway + _windDriftX * t;
                    float y = _originWorld.y + 0.25f + SmokeRiseHeight[i] * t;
                    float scale = Mathf.Lerp(0.85f, 1.35f, t);
                    float alpha = t < 0.2f
                        ? Mathf.Lerp(0.10f, 0.42f, t / 0.2f)
                        : Mathf.Lerp(0.42f, 0.0f, (t - 0.2f) / 0.8f);

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.transform.localScale = new Vector3(scale, scale, 1f);
                    sr.color = new Color(0.84f, 0.82f, 0.80f, Mathf.Clamp01(alpha));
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
            if (s_emberSprite == null || s_emberTexture == null)
            {
                s_emberTexture = BuildEmberTexture();
                s_emberSprite = Sprite.Create(
                    s_emberTexture,
                    new Rect(0, 0, s_emberTexture.width, s_emberTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_smokeSprite == null || s_smokeTexture == null)
            {
                s_smokeTexture = BuildSmokeTexture();
                s_smokeSprite = Sprite.Create(
                    s_smokeTexture,
                    new Rect(0, 0, s_smokeTexture.width, s_smokeTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildEmberTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCampfireEmberTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 glow = new Color32(255, 210, 140, 175);
            Color32 core = new Color32(255, 255, 235, 255);

            Color32[] pixels =
            {
                clear, glow,  clear,
                glow,  core,  glow,
                clear, glow,  clear
            };

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildSmokeTexture()
        {
            const int width = 7;
            const int height = 5;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCampfireSmokeTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 edge = new Color32(235, 230, 225, 115);
            Color32 body = new Color32(248, 245, 242, 200);

            Color32[] rowsTopToBottom =
            {
                clear, clear, edge,  edge,  edge,  clear, clear,
                clear, edge,  body,  body,  body,  edge,  clear,
                edge,  body,  body,  body,  body,  body,  edge,
                clear, edge,  body,  body,  body,  edge,  clear,
                clear, clear, edge,  edge,  edge,  clear, clear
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
