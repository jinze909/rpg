using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art tavern & teahouse aroma steam curls:
    /// renders 3 pooled 5x9 translucent S-curved warm ivory steam wisps rising gently
    /// above mugs, bowls, or hearth kettles on the 1/16 world-unit pixel grid.
    /// Dormant until explicitly activated via SetSteamActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveTavernTeaSteamCurlOverhaul : MonoBehaviour
    {
        public const int SteamWispCount = 3;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int SteamSortingOrder = 44;
        private const float SteamCycleSeconds = 2.4f;

        private static readonly float[] WispPhaseOffset = { 0.00f, 0.33f, 0.67f };
        private static readonly float[] WispBaseX = { -0.125f, 0.0f, 0.125f };
        private static readonly float[] WispRiseHeight = { 0.75f, 0.875f, 0.6875f };

        private static RpgLiveTavernTeaSteamCurlOverhaul s_instance;
        private static Texture2D s_wispTexture;
        private static Sprite s_wispSprite;

        private SpriteRenderer[] _wispRenderers;
        private bool _isSteamActive;
        private Vector3 _originWorld;
        private float _elapsedTime;

        public static RpgLiveTavernTeaSteamCurlOverhaul Instance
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

        public bool IsSteamActive => _isSteamActive;
        public int SteamWispRendererCount => SteamWispCount;
        public float ElapsedTime => _elapsedTime;

        public SpriteRenderer GetSteamWispRenderer(int index)
        {
            if (_wispRenderers == null || index < 0 || index >= _wispRenderers.Length)
            {
                return null;
            }

            return _wispRenderers[index];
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

            var host = new GameObject("RpgLiveTavernTeaSteamCurlOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveTavernTeaSteamCurlOverhaul>();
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
            if (!_isSteamActive)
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

        public void SetSteamActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isSteamActive = active;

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
            if (!_isSteamActive)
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
            DestroyUnityObject(ref s_wispSprite);
            DestroyUnityObject(ref s_wispTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_wispRenderers == null || _wispRenderers.Length != SteamWispCount)
            {
                _wispRenderers = new SpriteRenderer[SteamWispCount];
                for (int i = 0; i < SteamWispCount; i++)
                {
                    var obj = new GameObject("TavernTeaSteamWisp_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_wispSprite;
                    sr.sortingOrder = SteamSortingOrder;
                    sr.flipX = (i % 2) == 1;
                    sr.enabled = false;
                    _wispRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_wispRenderers != null)
            {
                for (int i = 0; i < _wispRenderers.Length; i++)
                {
                    if (_wispRenderers[i] != null)
                    {
                        _wispRenderers[i].enabled = false;
                    }
                }
            }
        }

        private void ApplyFrameState(float elapsed)
        {
            if (_wispRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _wispRenderers.Length; i++)
            {
                SpriteRenderer sr = _wispRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float t = Mathf.Repeat(elapsed / SteamCycleSeconds + WispPhaseOffset[i], 1f);
                float curlSway = Mathf.Sin((t * 2.0f + i * 0.8f) * Mathf.PI) * 0.0625f;
                float x = _originWorld.x + WispBaseX[i] + curlSway;
                float y = _originWorld.y + 0.125f + WispRiseHeight[i] * t;
                float alpha = t < 0.22f
                    ? Mathf.Lerp(0.08f, 0.52f, t / 0.22f)
                    : Mathf.Lerp(0.52f, 0.0f, (t - 0.22f) / 0.78f);

                sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                sr.color = new Color(0.98f, 0.96f, 0.92f, Mathf.Clamp01(alpha));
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
            if (s_wispSprite == null || s_wispTexture == null)
            {
                s_wispTexture = BuildWispTexture();
                s_wispSprite = Sprite.Create(
                    s_wispTexture,
                    new Rect(0, 0, s_wispTexture.width, s_wispTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildWispTexture()
        {
            const int width = 5;
            const int height = 9;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveTavernTeaSteamWispTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 soft = new Color32(250, 246, 238, 125);
            Color32 core = new Color32(255, 252, 246, 215);

            // Gentle 5x9 S-curved rising steam curl
            Color32[] rowsTopToBottom =
            {
                clear, clear, soft,  clear, clear,
                clear, soft,  core,  clear, clear,
                clear, core,  soft,  clear, clear,
                clear, soft,  core,  soft,  clear,
                clear, clear, core,  core,  clear,
                clear, clear, soft,  core,  clear,
                clear, soft,  core,  soft,  clear,
                clear, core,  soft,  clear, clear,
                clear, soft,  clear, clear, clear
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
