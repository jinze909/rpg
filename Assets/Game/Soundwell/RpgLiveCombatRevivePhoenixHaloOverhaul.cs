using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen combat revive / second-wind visual celebration:
    /// 15x9 golden halo ring, 9x13 spiraling phoenix ember feather, and 6 rising
    /// sanctuary ember motes rendered via pooled URP 2D SpriteRenderers with
    /// FilterMode.Point and 1/16 world-unit pixel quantization.
    /// </summary>
    public sealed class RpgLiveCombatRevivePhoenixHaloOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int EmberCount = 6;
        private const float DefaultDurationSeconds = 1.35f;
        private const int SortingOrderHalo = 157;
        private const int SortingOrderFeather = 160;
        private const int SortingOrderEmbers = 162;

        private static RpgLiveCombatRevivePhoenixHaloOverhaul s_instance;
        private static Texture2D s_haloTexture;
        private static Sprite s_haloSprite;
        private static Texture2D s_featherTexture;
        private static Sprite s_featherSprite;
        private static Texture2D s_emberTexture;
        private static Sprite s_emberSprite;

        private SpriteRenderer _haloRenderer;
        private SpriteRenderer _featherRenderer;
        private SpriteRenderer[] _emberRenderers;
        private float[] _emberAngles;
        private float[] _emberSpeeds;

        private bool _active;
        private float _elapsed;
        private float _duration = DefaultDurationSeconds;
        private Vector3 _origin;

        public static RpgLiveCombatRevivePhoenixHaloOverhaul Instance => s_instance;
        public bool IsReviveActive => _active;
        public float ReviveElapsed => _elapsed;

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

        public static RpgLiveCombatRevivePhoenixHaloOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCombatRevivePhoenixHaloOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveCombatRevivePhoenixHaloOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatRevivePhoenixHaloOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateHaloSprite()
        {
            if (s_haloSprite != null)
            {
                return s_haloSprite;
            }

            const int width = 15;
            const int height = 9;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgReviveGoldenHaloTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var goldEdge = new Color32(236, 178, 62, 225);
            var goldCore = new Color32(255, 246, 188, 255);

            var pixels = new Color32[width * height];
            float rx = (width - 2) * 0.5f;
            float ry = (height - 2) * 0.5f;
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.68f && r <= 1.04f)
                    {
                        pixels[y * width + x] = r >= 0.85f ? goldEdge : goldCore;
                    }
                    else
                    {
                        pixels[y * width + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_haloTexture = tex;
            s_haloSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_haloSprite.name = "RpgReviveGoldenHaloSprite";
            return s_haloSprite;
        }

        public static Sprite GetOrCreateFeatherSprite()
        {
            if (s_featherSprite != null)
            {
                return s_featherSprite;
            }

            const int width = 9;
            const int height = 13;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgRevivePhoenixFeatherTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var crimson = new Color32(214, 66, 42, 245);
            var amber = new Color32(248, 168, 52, 250);
            var ivory = new Color32(255, 248, 224, 255);

            string[] rows =
            {
                ".....CC..",
                "....CCAC.",
                "...CCAAIC",
                "..CCAAIC.",
                "..CAAIC..",
                ".CAAIC...",
                ".CAIC....",
                ".AAIC....",
                "..IC.....",
                "..I......",
                ".I.......",
                ".I.......",
                "I........"
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                string line = rows[row];
                for (int x = 0; x < width; x++)
                {
                    char c = x < line.Length ? line[x] : '.';
                    pixels[y * width + x] = c == 'I' ? ivory : (c == 'A' ? amber : (c == 'C' ? crimson : clear));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_featherTexture = tex;
            s_featherSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_featherSprite.name = "RpgRevivePhoenixFeatherSprite";
            return s_featherSprite;
        }

        public static Sprite GetOrCreateEmberSprite()
        {
            if (s_emberSprite != null)
            {
                return s_emberSprite;
            }

            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgReviveSanctuaryEmberTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var peach = new Color32(255, 198, 108, 200);
            var core = new Color32(255, 252, 228, 255);

            var pixels = new Color32[size * size]
            {
                clear, peach, clear,
                peach, core, peach,
                clear, peach, clear
            };

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_emberTexture = tex;
            s_emberSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_emberSprite.name = "RpgReviveSanctuaryEmberSprite";
            return s_emberSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_haloSprite);
            DestroySafe(ref s_haloTexture);
            DestroySafe(ref s_featherSprite);
            DestroySafe(ref s_featherTexture);
            DestroySafe(ref s_emberSprite);
            DestroySafe(ref s_emberTexture);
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
            HideAllVisuals();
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
            StopRevive();
        }

        private void EnsurePoolInitialized()
        {
            if (_haloRenderer != null && _featherRenderer != null && _emberRenderers != null)
            {
                return;
            }

            var haloGo = new GameObject("ReviveGoldenHalo");
            haloGo.transform.SetParent(transform, false);
            _haloRenderer = haloGo.AddComponent<SpriteRenderer>();
            _haloRenderer.sprite = GetOrCreateHaloSprite();
            _haloRenderer.sortingOrder = SortingOrderHalo;

            var featherGo = new GameObject("RevivePhoenixFeather");
            featherGo.transform.SetParent(transform, false);
            _featherRenderer = featherGo.AddComponent<SpriteRenderer>();
            _featherRenderer.sprite = GetOrCreateFeatherSprite();
            _featherRenderer.sortingOrder = SortingOrderFeather;

            _emberRenderers = new SpriteRenderer[EmberCount];
            _emberAngles = new float[EmberCount];
            _emberSpeeds = new float[EmberCount];
            var emberSprite = GetOrCreateEmberSprite();

            for (int i = 0; i < EmberCount; i++)
            {
                var emberGo = new GameObject($"ReviveSanctuaryEmber_{i}");
                emberGo.transform.SetParent(transform, false);
                var sr = emberGo.AddComponent<SpriteRenderer>();
                sr.sprite = emberSprite;
                sr.sortingOrder = SortingOrderEmbers;
                _emberRenderers[i] = sr;

                _emberAngles[i] = (i / (float)EmberCount) * Mathf.PI * 2f;
                _emberSpeeds[i] = 0.85f + (i % 3) * 0.2f;
            }
        }

        public void TriggerReviveHalo(Vector3 worldPosition, float durationSeconds = DefaultDurationSeconds)
        {
            EnsurePoolInitialized();
            _origin = worldPosition;
            _duration = Mathf.Max(0.35f, durationSeconds);
            _elapsed = 0f;
            _active = true;
            ApplyFrame(0f);
        }

        public void StopRevive()
        {
            _active = false;
            _elapsed = 0f;
            HideAllVisuals();
        }

        private void Update()
        {
            if (_active)
            {
                AdvanceRevive(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceRevive(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            float t = _elapsed / _duration;
            if (t >= 1f)
            {
                StopRevive();
                return;
            }

            ApplyFrame(t);
        }

        private void ApplyFrame(float t)
        {
            if (_haloRenderer == null || _featherRenderer == null || _emberRenderers == null)
            {
                return;
            }

            float fadeIn = Mathf.Clamp01(t / 0.16f);
            float fadeOut = Mathf.Clamp01((1f - t) / 0.30f);
            float alpha = fadeIn * fadeOut;

            // Golden halo descending gently above revived ally
            _haloRenderer.enabled = true;
            float haloY = Mathf.Lerp(1.55f, 1.05f, Mathf.SmoothStep(0f, 1f, t));
            float haloScale = Mathf.Lerp(0.8f, 1.18f, t);
            _haloRenderer.transform.position = Quantize(new Vector3(_origin.x, _origin.y + haloY, 0f));
            _haloRenderer.transform.localScale = new Vector3(haloScale, haloScale, 1f);
            _haloRenderer.color = new Color(1f, 0.96f, 0.80f, alpha * 0.92f);

            // Phoenix ember feather spiraling upward
            _featherRenderer.enabled = true;
            float spiralX = Mathf.Sin(t * Mathf.PI * 3f) * 0.32f;
            float featherY = Mathf.Lerp(0.15f, 1.45f, t);
            _featherRenderer.transform.position = Quantize(new Vector3(_origin.x + spiralX, _origin.y + featherY, 0f));
            _featherRenderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 3f) * 18f);
            _featherRenderer.color = new Color(1f, 1f, 1f, alpha);

            // 6 rising sanctuary embers
            for (int i = 0; i < EmberCount; i++)
            {
                var sr = _emberRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                sr.enabled = true;
                float angle = _emberAngles[i] + t * 3.8f;
                float radius = Mathf.Lerp(0.28f, 0.62f, t);
                float lift = t * 1.35f * _emberSpeeds[i];
                Vector3 pos = new Vector3(
                    _origin.x + Mathf.Cos(angle) * radius,
                    _origin.y + 0.12f + lift,
                    0f);
                sr.transform.position = Quantize(pos);
                sr.color = new Color(1f, 0.94f, 0.78f, alpha * 0.9f);
            }
        }

        private void HideAllVisuals()
        {
            if (_haloRenderer != null)
            {
                _haloRenderer.enabled = false;
            }

            if (_featherRenderer != null)
            {
                _featherRenderer.enabled = false;
            }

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
