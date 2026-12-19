using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen coastal rain weather overlay: 14 diagonal pixel raindrop streaks
    /// and 6 staggered ground puddle-splash rings rendered via pooled URP 2D SpriteRenderers
    /// with FilterMode.Point and 1/16 world-unit pixel quantization.
    /// Dormant (intensity 0) on dry scenes until enabled via SetRainIntensity.
    /// </summary>
    public sealed class RpgLiveCoastalRainAndPuddleSplashOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int StreakCount = 14;
        private const int SplashCount = 6;
        private const int SortingOrderSplashes = 108;
        private const int SortingOrderStreaks = 122;

        private static RpgLiveCoastalRainAndPuddleSplashOverhaul s_instance;
        private static Texture2D s_streakTexture;
        private static Sprite s_streakSprite;
        private static Texture2D s_splashTexture;
        private static Sprite s_splashSprite;

        private SpriteRenderer[] _streakRenderers;
        private Vector2[] _streakSeeds;
        private float[] _streakSpeeds;
        private SpriteRenderer[] _splashRenderers;
        private Vector2[] _splashSeeds;
        private float[] _splashPhases;

        private Component _worldRainOwner;
        private Camera _worldRainCamera;
        private bool _streaksOnly;
        private float _intensity;
        private float _elapsed;

        public static RpgLiveCoastalRainAndPuddleSplashOverhaul Instance => s_instance;
        public float RainIntensity => _intensity;
        public int PooledStreakCount => _streakRenderers != null ? _streakRenderers.Length : 0;
        public int PooledSplashCount => _splashRenderers != null ? _splashRenderers.Length : 0;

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

        public static RpgLiveCoastalRainAndPuddleSplashOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            if (!RpgLazyEffectHost.CanCreate)
            {
                return null;
            }

            var existing = FindFirstObjectByType<RpgLiveCoastalRainAndPuddleSplashOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveCoastalRainAndPuddleSplashOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCoastalRainAndPuddleSplashOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateStreakSprite()
        {
            if (s_streakSprite != null)
            {
                return s_streakSprite;
            }

            const int width = 3;
            const int height = 9;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgCoastalRainStreakTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var tail = new Color32(166, 198, 224, 120);
            var mid = new Color32(204, 228, 246, 195);
            var tip = new Color32(238, 248, 255, 240);

            string[] rows =
            {
                "..t",
                "..t",
                ".tm",
                ".m.",
                ".m.",
                ".m.",
                "mp.",
                "p..",
                "p.."
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char c = rows[row][x];
                    pixels[y * width + x] = c == 'p' ? tip : (c == 'm' ? mid : (c == 't' ? tail : clear));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_streakTexture = tex;
            s_streakSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_streakSprite.name = "RpgCoastalRainStreakSprite";
            return s_streakSprite;
        }

        public static Sprite GetOrCreateSplashSprite()
        {
            if (s_splashSprite != null)
            {
                return s_splashSprite;
            }

            const int width = 7;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgCoastalRainSplashTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var soft = new Color32(182, 218, 240, 170);
            var bright = new Color32(236, 248, 255, 235);

            string[] rows =
            {
                "..sss..",
                "sb...bs",
                "..bbb.."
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
            s_splashTexture = tex;
            s_splashSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_splashSprite.name = "RpgCoastalRainSplashSprite";
            return s_splashSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_streakSprite);
            DestroySafe(ref s_streakTexture);
            DestroySafe(ref s_splashSprite);
            DestroySafe(ref s_splashTexture);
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
                RpgPresentationMath.DestroySafe(gameObject);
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
            _worldRainOwner = null;
            _worldRainCamera = null;
            SetRainIntensity(0f);
        }

        public void EnsurePoolInitialized()
        {
            if (_streakRenderers != null && _splashRenderers != null)
            {
                return;
            }

            _streakRenderers = new SpriteRenderer[StreakCount];
            _streakSeeds = new Vector2[StreakCount];
            _streakSpeeds = new float[StreakCount];
            var streakSprite = GetOrCreateStreakSprite();

            for (int i = 0; i < StreakCount; i++)
            {
                _streakSeeds[i] = new Vector2((i * 0.29f) % 1f, (i * 0.47f) % 1f);
                _streakSpeeds[i] = 0.85f + (i % 4) * 0.14f;

                var go = new GameObject($"CoastalRainStreak_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = streakSprite;
                sr.sortingOrder = SortingOrderStreaks;
                sr.enabled = false;
                _streakRenderers[i] = sr;
            }

            _splashRenderers = new SpriteRenderer[SplashCount];
            _splashSeeds = new Vector2[SplashCount];
            _splashPhases = new float[SplashCount];
            var splashSprite = GetOrCreateSplashSprite();

            for (int i = 0; i < SplashCount; i++)
            {
                _splashSeeds[i] = new Vector2((i * 0.31f + 0.12f) % 1f, (i * 0.41f + 0.15f) % 1f);
                _splashPhases[i] = i / (float)SplashCount;

                var go = new GameObject($"CoastalRainSplash_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = splashSprite;
                sr.sortingOrder = SortingOrderSplashes;
                sr.enabled = false;
                _splashRenderers[i] = sr;
            }
        }

        public void SetRainIntensity(float intensity01)
        {
            _streaksOnly = false;
            UpdateIntensity(intensity01);
        }

        // Ground splash placement still requires actual collision/tile ownership.
        // World weather uses only the screen-space streaks until that is available.
        public void ApplyCoastalDrizzle(Component owner, Camera camera)
        {
            if (owner == null || camera == null || !camera.isActiveAndEnabled)
            {
                ReleaseCoastalDrizzle(owner);
                return;
            }
            if (_worldRainOwner == owner && _worldRainCamera == camera && _streaksOnly && _intensity > 0f)
                return;

            _worldRainOwner = owner;
            _worldRainCamera = camera;
            _streaksOnly = true;
            if (_splashRenderers != null)
            {
                foreach (var splash in _splashRenderers)
                    if (splash != null)
                        splash.enabled = false;
            }
            UpdateIntensity(0.72f);
        }

        public void ReleaseCoastalDrizzle(Component owner)
        {
            if (owner == null || _worldRainOwner != owner)
                return;
            _worldRainOwner = null;
            _worldRainCamera = null;
            SetRainIntensity(0f);
        }

        private void UpdateIntensity(float intensity01)
        {
            _intensity = Mathf.Clamp01(intensity01);
            if (_intensity <= 0.01f)
            {
                HideAll();
            }
        }

        private void Update()
        {
            if (_intensity <= 0.01f)
            {
                return;
            }

            if (_streaksOnly &&
                (_worldRainOwner == null || _worldRainCamera == null || !_worldRainCamera.isActiveAndEnabled))
            {
                _worldRainOwner = null;
                _worldRainCamera = null;
                SetRainIntensity(0f);
                return;
            }
            var cam = _streaksOnly ? _worldRainCamera : Camera.main;
            Vector3 center = cam != null ? cam.transform.position : Vector3.zero;
            float halfHeight = (cam != null && cam.orthographic) ? Mathf.Max(4f, cam.orthographicSize) : 6f;
            float halfWidth = halfHeight * (cam != null ? Mathf.Max(0.5f, cam.aspect) : 1.77f);

            AdvanceRain(Time.deltaTime, center, halfWidth, halfHeight);
        }

        public void AdvanceRain(float deltaTime, Vector3 viewportCenter, float halfWidth, float halfHeight)
        {
            EnsurePoolInitialized();
            _elapsed += Mathf.Max(0f, deltaTime);

            if (_intensity <= 0.01f)
            {
                HideAll();
                return;
            }

            float spanX = Mathf.Max(4f, halfWidth * 2.1f);
            float spanY = Mathf.Max(4f, halfHeight * 2.1f);
            float minX = viewportCenter.x - spanX * 0.5f;
            float minY = viewportCenter.y - spanY * 0.5f;

            for (int i = 0; i < StreakCount; i++)
            {
                var sr = _streakRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float speed = _streakSpeeds[i];
                float u = Mathf.Repeat(_streakSeeds[i].x - _elapsed * 0.24f * speed, 1f);
                float v = Mathf.Repeat(_streakSeeds[i].y - _elapsed * 0.92f * speed, 1f);

                sr.enabled = true;
                sr.transform.position = Quantize(new Vector3(minX + u * spanX, minY + v * spanY, 0f));
                float edgeFade = Mathf.Clamp01(Mathf.Min(v, 1f - v) / 0.12f);
                sr.color = new Color(1f, 1f, 1f, 0.58f * _intensity * edgeFade);
            }

            if (_streaksOnly)
                return;

            for (int i = 0; i < SplashCount; i++)
            {
                var sr = _splashRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsed * 1.65f + _splashPhases[i], 1f);
                int cycleIndex = Mathf.FloorToInt(_elapsed * 1.65f + _splashPhases[i]);
                float sx = Mathf.Repeat(_splashSeeds[i].x + cycleIndex * 0.23f, 0.84f) + 0.08f;
                float sy = Mathf.Repeat(_splashSeeds[i].y + cycleIndex * 0.37f, 0.72f) + 0.08f;

                sr.enabled = true;
                sr.transform.position = Quantize(new Vector3(minX + sx * spanX, minY + sy * spanY, 0f));
                float scale = Mathf.Lerp(0.65f, 1.35f, cycle);
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.color = new Color(1f, 1f, 1f, Mathf.Sin(cycle * Mathf.PI) * 0.55f * _intensity);
            }
        }

        private void HideAll()
        {
            if (_streakRenderers != null)
            {
                for (int i = 0; i < _streakRenderers.Length; i++)
                {
                    if (_streakRenderers[i] != null)
                    {
                        _streakRenderers[i].enabled = false;
                    }
                }
            }

            if (_splashRenderers != null)
            {
                for (int i = 0; i < _splashRenderers.Length; i++)
                {
                    if (_splashRenderers[i] != null)
                    {
                        _splashRenderers[i].enabled = false;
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
