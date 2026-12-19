using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art harbor village bakery chimney warm hearth smoke:
    /// renders 3 pooled 7x7 soft cream-gray chimney smoke clouds rising lazily and
    /// drifting leeward on staggered cycles, quantized to the 1/16 world-unit pixel grid.
    /// Dormant until explicitly activated via SetBakerySmokeActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveBakeryChimneySmokeOverhaul : MonoBehaviour
    {
        public const int SmokeCloudCount = 3;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int SmokeSortingOrder = 41;
        private const float SmokeCycleSeconds = 3.2f;

        private static readonly float[] CloudPhaseOffset = { 0.00f, 0.34f, 0.67f };
        private static readonly float[] CloudDriftX = { 0.3125f, 0.375f, 0.25f };
        private static readonly float[] CloudRiseY = { 1.125f, 1.3125f, 1.1875f };

        private static RpgLiveBakeryChimneySmokeOverhaul s_instance;
        private static Texture2D s_cloudTexture;
        private static Sprite s_cloudSprite;

        private SpriteRenderer[] _cloudRenderers;
        private bool _isBakerySmokeActive;
        private Vector3 _originWorld;
        private float _elapsedTime;

        public static RpgLiveBakeryChimneySmokeOverhaul Instance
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

        public bool IsBakerySmokeActive => _isBakerySmokeActive;
        public int SmokeCloudRendererCount => SmokeCloudCount;
        public float ElapsedTime => _elapsedTime;

        public SpriteRenderer GetSmokeCloudRenderer(int index)
        {
            if (_cloudRenderers == null || index < 0 || index >= _cloudRenderers.Length)
            {
                return null;
            }

            return _cloudRenderers[index];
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

            var host = new GameObject("RpgLiveBakeryChimneySmokeOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveBakeryChimneySmokeOverhaul>();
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
            if (!_isBakerySmokeActive)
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

        public void SetBakerySmokeActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isBakerySmokeActive = active;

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
            if (!_isBakerySmokeActive)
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
            DestroyUnityObject(ref s_cloudSprite);
            DestroyUnityObject(ref s_cloudTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_cloudRenderers == null || _cloudRenderers.Length != SmokeCloudCount)
            {
                _cloudRenderers = new SpriteRenderer[SmokeCloudCount];
                for (int i = 0; i < SmokeCloudCount; i++)
                {
                    var obj = new GameObject("BakeryChimneySmoke_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_cloudSprite;
                    sr.sortingOrder = SmokeSortingOrder;
                    sr.enabled = false;
                    _cloudRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_cloudRenderers != null)
            {
                for (int i = 0; i < _cloudRenderers.Length; i++)
                {
                    if (_cloudRenderers[i] != null)
                    {
                        _cloudRenderers[i].enabled = false;
                    }
                }
            }
        }

        private void ApplyFrameState(float elapsed)
        {
            if (_cloudRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _cloudRenderers.Length; i++)
            {
                SpriteRenderer sr = _cloudRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float t = Mathf.Repeat(elapsed / SmokeCycleSeconds + CloudPhaseOffset[i], 1f);
                float sway = Mathf.Sin((t * 1.8f + i * 1.2f) * Mathf.PI) * 0.0625f;
                float x = _originWorld.x + CloudDriftX[i] * t + sway;
                float y = _originWorld.y + 0.125f + CloudRiseY[i] * t;
                float scale = Mathf.Lerp(0.75f, 1.38f, t);
                float alpha = t < 0.2f
                    ? Mathf.Lerp(0.12f, 0.50f, t / 0.2f)
                    : Mathf.Lerp(0.50f, 0.0f, (t - 0.2f) / 0.8f);

                sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.color = new Color(0.92f, 0.89f, 0.84f, Mathf.Clamp01(alpha));
                sr.enabled = alpha > 0.02f;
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
            if (s_cloudSprite == null || s_cloudTexture == null)
            {
                s_cloudTexture = BuildCloudTexture();
                s_cloudSprite = Sprite.Create(
                    s_cloudTexture,
                    new Rect(0, 0, s_cloudTexture.width, s_cloudTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildCloudTexture()
        {
            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveBakeryChimneySmokeTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 rim = new Color32(236, 232, 224, 130);
            Color32 body = new Color32(248, 244, 236, 215);

            Color32[] rowsTopToBottom =
            {
                clear, clear, rim,   rim,   rim,   clear, clear,
                clear, rim,   body,  body,  body,  rim,   clear,
                rim,   body,  body,  body,  body,  body,  rim,
                rim,   body,  body,  body,  body,  body,  rim,
                rim,   body,  body,  body,  body,  body,  rim,
                clear, rim,   body,  body,  body,  rim,   clear,
                clear, clear, rim,   rim,   rim,   clear, clear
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
