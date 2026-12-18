using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art wharf streetlamp night-moth orbit & warm halo atmosphere:
    /// renders a breathing 13x13 amber-gold lantern halo and 3 pooled 5x3 fluttering
    /// ivory-ochre moths orbiting tightly on the 1/16 world-unit pixel grid.
    /// Dormant until explicitly activated via SetLanternMothsActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveLanternMothHaloOverhaul : MonoBehaviour
    {
        public const int MothCount = 3;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int HaloSortingOrder = 40;
        private const int MothSortingOrder = 44;

        private static readonly float[] MothFreqX = { 1.7f, 2.3f, 1.4f };
        private static readonly float[] MothFreqY = { 2.5f, 1.6f, 2.9f };
        private static readonly float[] MothRadiusX = { 0.3125f, 0.375f, 0.25f };
        private static readonly float[] MothRadiusY = { 0.25f, 0.1875f, 0.3125f };
        private static readonly float[] MothPhase = { 0.2f, 2.3f, 4.4f };

        private static RpgLiveLanternMothHaloOverhaul s_instance;
        private static Texture2D s_haloTexture;
        private static Sprite s_haloSprite;
        private static Texture2D s_mothTexture;
        private static Sprite s_mothSprite;

        private SpriteRenderer _lanternHaloRenderer;
        private SpriteRenderer[] _mothRenderers;
        private bool _isLanternMothsActive;
        private Vector3 _originWorld;
        private float _elapsedTime;

        public static RpgLiveLanternMothHaloOverhaul Instance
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

        public bool IsLanternMothsActive => _isLanternMothsActive;
        public SpriteRenderer LanternHaloRenderer => _lanternHaloRenderer;
        public int MothRendererCount => MothCount;
        public float ElapsedTime => _elapsedTime;

        public SpriteRenderer GetMothRenderer(int index)
        {
            if (_mothRenderers == null || index < 0 || index >= _mothRenderers.Length)
            {
                return null;
            }

            return _mothRenderers[index];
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

            var host = new GameObject("RpgLiveLanternMothHaloOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveLanternMothHaloOverhaul>();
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
            if (!_isLanternMothsActive)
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

        public void SetLanternMothsActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isLanternMothsActive = active;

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
            if (!_isLanternMothsActive)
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
            DestroyUnityObject(ref s_haloSprite);
            DestroyUnityObject(ref s_haloTexture);
            DestroyUnityObject(ref s_mothSprite);
            DestroyUnityObject(ref s_mothTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_lanternHaloRenderer == null)
            {
                var obj = new GameObject("WharfLanternHalo");
                obj.transform.SetParent(transform, false);
                _lanternHaloRenderer = obj.AddComponent<SpriteRenderer>();
                _lanternHaloRenderer.sprite = s_haloSprite;
                _lanternHaloRenderer.sortingOrder = HaloSortingOrder;
                _lanternHaloRenderer.enabled = false;
            }

            if (_mothRenderers == null || _mothRenderers.Length != MothCount)
            {
                _mothRenderers = new SpriteRenderer[MothCount];
                for (int i = 0; i < MothCount; i++)
                {
                    var obj = new GameObject("WharfLanternMoth_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_mothSprite;
                    sr.sortingOrder = MothSortingOrder;
                    sr.enabled = false;
                    _mothRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_lanternHaloRenderer != null)
            {
                _lanternHaloRenderer.enabled = false;
            }

            if (_mothRenderers != null)
            {
                for (int i = 0; i < _mothRenderers.Length; i++)
                {
                    if (_mothRenderers[i] != null)
                    {
                        _mothRenderers[i].enabled = false;
                    }
                }
            }
        }

        private void ApplyFrameState(float elapsed)
        {
            if (_lanternHaloRenderer != null)
            {
                float breath = 0.5f + 0.5f * Mathf.Sin(elapsed * 2.6f);
                float alpha = 0.28f + 0.14f * breath;
                float scale = 0.94f + 0.10f * breath;

                _lanternHaloRenderer.transform.position = Quantize(_originWorld);
                _lanternHaloRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                _lanternHaloRenderer.color = new Color(1.0f, 0.84f, 0.44f, alpha);
                _lanternHaloRenderer.enabled = true;
            }

            if (_mothRenderers != null)
            {
                for (int i = 0; i < _mothRenderers.Length; i++)
                {
                    SpriteRenderer sr = _mothRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float x = _originWorld.x + Mathf.Sin(elapsed * MothFreqX[i] + MothPhase[i]) * MothRadiusX[i];
                    float y = _originWorld.y + Mathf.Cos(elapsed * MothFreqY[i] + MothPhase[i]) * MothRadiusY[i];
                    float flutterScaleY = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(elapsed * 18.0f + MothPhase[i]));

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.transform.localScale = new Vector3(1f, flutterScaleY, 1f);
                    sr.color = new Color(0.98f, 0.92f, 0.78f, 0.88f);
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
            if (s_haloSprite == null || s_haloTexture == null)
            {
                s_haloTexture = BuildHaloTexture();
                s_haloSprite = Sprite.Create(
                    s_haloTexture,
                    new Rect(0, 0, s_haloTexture.width, s_haloTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_mothSprite == null || s_mothTexture == null)
            {
                s_mothTexture = BuildMothTexture();
                s_mothSprite = Sprite.Create(
                    s_mothTexture,
                    new Rect(0, 0, s_mothTexture.width, s_mothTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildHaloTexture()
        {
            const int size = 13;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveLanternHaloTex"
            };

            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / 6.0f;
                    Color32 col = new Color32(0, 0, 0, 0);
                    if (dist <= 1.0f)
                    {
                        float falloff = (1f - dist) * (1f - dist);
                        byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(220f * falloff), 0, 255);
                        col = new Color32(255, 224, 132, alpha);
                    }

                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildMothTexture()
        {
            const int width = 5;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveLanternMothTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 wing = new Color32(246, 228, 186, 230);
            Color32 body = new Color32(142, 110, 74, 255);

            Color32[] rowsTopToBottom =
            {
                wing,  wing,  clear, wing,  wing,
                clear, wing,  body,  wing,  clear,
                clear, clear, body,  clear, clear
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
