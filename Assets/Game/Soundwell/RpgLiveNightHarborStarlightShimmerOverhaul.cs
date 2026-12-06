using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen nighttime harbor atmosphere: 8 twinkling 5x5 pixel starlight glints
    /// in the upper sky band and 3 undulating 11x3 silver-blue moonbeam water shimmer bars
    /// rendered via pooled URP 2D SpriteRenderers with FilterMode.Point and 1/16 quantization.
    /// Dormant (intensity 0) on daytime scenes until enabled via SetNightIntensity.
    /// </summary>
    public sealed class RpgLiveNightHarborStarlightShimmerOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int StarCount = 8;
        private const int MoonbarCount = 3;
        private const int SortingOrderMoonbars = 109;
        private const int SortingOrderStars = 115;

        private static RpgLiveNightHarborStarlightShimmerOverhaul s_instance;
        private static Texture2D s_starTexture;
        private static Sprite s_starSprite;
        private static Texture2D s_moonbarTexture;
        private static Sprite s_moonbarSprite;

        private SpriteRenderer[] _starRenderers;
        private Vector2[] _starAnchors;
        private float[] _starPhases;
        private SpriteRenderer[] _moonbarRenderers;
        private float[] _moonbarPhases;

        private float _nightIntensity;
        private float _elapsed;

        public static RpgLiveNightHarborStarlightShimmerOverhaul Instance => s_instance;
        public float NightIntensity => _nightIntensity;
        public int PooledStarCount => _starRenderers != null ? _starRenderers.Length : 0;
        public int PooledMoonbarCount => _moonbarRenderers != null ? _moonbarRenderers.Length : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            EnsureRuntimeInstance();
        }

        public static RpgLiveNightHarborStarlightShimmerOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveNightHarborStarlightShimmerOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveNightHarborStarlightShimmerOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveNightHarborStarlightShimmerOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateStarSprite()
        {
            if (s_starSprite != null)
            {
                return s_starSprite;
            }

            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgNightHarborStarTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var paleBlue = new Color32(184, 214, 252, 185);
            var core = new Color32(246, 250, 255, 255);

            string[] rows =
            {
                "..b..",
                "..c..",
                "bcccb",
                "..c..",
                "..b.."
            };

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                for (int x = 0; x < size; x++)
                {
                    char c = rows[row][x];
                    pixels[y * size + x] = c == 'c' ? core : (c == 'b' ? paleBlue : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_starTexture = tex;
            s_starSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_starSprite.name = "RpgNightHarborStarSprite";
            return s_starSprite;
        }

        public static Sprite GetOrCreateMoonbarSprite()
        {
            if (s_moonbarSprite != null)
            {
                return s_moonbarSprite;
            }

            const int width = 11;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgNightHarborMoonbarTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var soft = new Color32(148, 192, 236, 130);
            var bright = new Color32(220, 238, 255, 225);

            string[] rows =
            {
                "..sssssss..",
                "ssbbbbbbbss",
                "..sssssss.."
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char c = rows[row][x];
                    pixels[y * width + x] = c == 'b' ? bright : (c == 's' ? soft : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_moonbarTexture = tex;
            s_moonbarSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_moonbarSprite.name = "RpgNightHarborMoonbarSprite";
            return s_moonbarSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_starSprite);
            DestroySafe(ref s_starTexture);
            DestroySafe(ref s_moonbarSprite);
            DestroySafe(ref s_moonbarTexture);
        }

        private static void DestroySafe<T>(ref T obj) where T : Object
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

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EnsurePoolInitialized();
            HideAll();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (s_instance == this)
            {
                s_instance = null;
                ReleaseCachedSprites();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SetNightIntensity(0f);
        }

        public void EnsurePoolInitialized()
        {
            if (_starRenderers != null && _moonbarRenderers != null)
            {
                return;
            }

            _starRenderers = new SpriteRenderer[StarCount];
            _starAnchors = new Vector2[StarCount];
            _starPhases = new float[StarCount];
            var starSprite = GetOrCreateStarSprite();

            for (int i = 0; i < StarCount; i++)
            {
                _starAnchors[i] = new Vector2(-0.75f + (i * 0.21f), 0.38f + (i % 3) * 0.19f);
                _starPhases[i] = i * 1.27f;

                var go = new GameObject($"NightHarborStar_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = starSprite;
                sr.sortingOrder = SortingOrderStars;
                sr.enabled = false;
                _starRenderers[i] = sr;
            }

            _moonbarRenderers = new SpriteRenderer[MoonbarCount];
            _moonbarPhases = new float[MoonbarCount];
            var moonbarSprite = GetOrCreateMoonbarSprite();

            for (int i = 0; i < MoonbarCount; i++)
            {
                _moonbarPhases[i] = i * 2.05f;
                var go = new GameObject($"NightHarborMoonbar_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = moonbarSprite;
                sr.sortingOrder = SortingOrderMoonbars;
                sr.enabled = false;
                _moonbarRenderers[i] = sr;
            }
        }

        public void SetNightIntensity(float intensity01)
        {
            _nightIntensity = Mathf.Clamp01(intensity01);
            if (_nightIntensity <= 0.01f)
            {
                HideAll();
            }
        }

        private void Update()
        {
            if (_nightIntensity <= 0.01f)
            {
                return;
            }

            var cam = Camera.main;
            Vector3 center = cam != null ? cam.transform.position : Vector3.zero;
            float halfHeight = (cam != null && cam.orthographic) ? Mathf.Max(4f, cam.orthographicSize) : 6f;
            float halfWidth = halfHeight * (cam != null ? Mathf.Max(0.5f, cam.aspect) : 1.77f);

            AdvanceNightAtmosphere(Time.deltaTime, center, halfWidth, halfHeight);
        }

        public void AdvanceNightAtmosphere(float deltaTime, Vector3 viewportCenter, float halfWidth, float halfHeight)
        {
            EnsurePoolInitialized();
            _elapsed += Mathf.Max(0f, deltaTime);

            if (_nightIntensity <= 0.01f)
            {
                HideAll();
                return;
            }

            for (int i = 0; i < StarCount; i++)
            {
                var sr = _starRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                sr.enabled = true;
                Vector3 pos = new Vector3(
                    viewportCenter.x + _starAnchors[i].x * halfWidth,
                    viewportCenter.y + _starAnchors[i].y * halfHeight,
                    0f);
                sr.transform.position = Quantize(pos);

                float twinkle = 0.28f + 0.65f * (0.5f + 0.5f * Mathf.Sin(_elapsed * 2.2f + _starPhases[i]));
                sr.color = new Color(0.92f, 0.96f, 1.0f, twinkle * _nightIntensity);
            }

            for (int i = 0; i < MoonbarCount; i++)
            {
                var sr = _moonbarRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                sr.enabled = true;
                float sway = Mathf.Sin(_elapsed * 1.15f + _moonbarPhases[i]) * 0.25f;
                float xPos = viewportCenter.x + (-0.32f + i * 0.32f) * halfWidth + sway;
                float yPos = viewportCenter.y - (0.38f + i * 0.14f) * halfHeight;
                sr.transform.position = Quantize(new Vector3(xPos, yPos, 0f));

                float widthScale = 1.1f + 0.25f * Mathf.Sin(_elapsed * 1.6f + _moonbarPhases[i]);
                sr.transform.localScale = new Vector3(widthScale, 1f, 1f);
                float alpha = (0.28f + 0.22f * Mathf.Sin(_elapsed * 1.4f + _moonbarPhases[i])) * _nightIntensity;
                sr.color = new Color(0.84f, 0.92f, 1.0f, alpha);
            }
        }

        private void HideAll()
        {
            if (_starRenderers != null)
            {
                for (int i = 0; i < _starRenderers.Length; i++)
                {
                    if (_starRenderers[i] != null)
                    {
                        _starRenderers[i].enabled = false;
                    }
                }
            }

            if (_moonbarRenderers != null)
            {
                for (int i = 0; i < _moonbarRenderers.Length; i++)
                {
                    if (_moonbarRenderers[i] != null)
                    {
                        _moonbarRenderers[i].enabled = false;
                    }
                }
            }
        }

        private static Vector3 Quantize(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x / QuantizeStep) * QuantizeStep,
                Mathf.Round(pos.y / QuantizeStep) * QuantizeStep,
                pos.z);
        }
    }
}
