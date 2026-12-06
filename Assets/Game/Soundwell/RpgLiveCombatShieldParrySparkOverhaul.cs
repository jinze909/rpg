using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen combat shield-block and perfect-parry visual feedback:
    /// 13x15 pixel-art heater-shield ward crest, 16x16 hexagonal deflection ring,
    /// and 5 metallic ricochet spark glints rendered via pooled URP 2D SpriteRenderers
    /// with 1/16 world-unit pixel quantization.
    /// </summary>
    public sealed class RpgLiveCombatShieldParrySparkOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int RicochetCount = 5;
        private const float DefaultDurationSeconds = 0.48f;
        private const int SortingOrderHexRing = 157;
        private const int SortingOrderShield = 159;
        private const int SortingOrderRicochet = 161;

        private static RpgLiveCombatShieldParrySparkOverhaul s_instance;
        private static Texture2D s_shieldTexture;
        private static Sprite s_shieldSprite;
        private static Texture2D s_hexRingTexture;
        private static Sprite s_hexRingSprite;
        private static Texture2D s_ricochetTexture;
        private static Sprite s_ricochetSprite;

        private SpriteRenderer _shieldRenderer;
        private SpriteRenderer _hexRingRenderer;
        private SpriteRenderer[] _ricochetRenderers;
        private Vector2[] _ricochetDirections;
        private float[] _ricochetAnglesDeg;

        private bool _active;
        private bool _isPerfectParry;
        private float _elapsed;
        private float _duration = DefaultDurationSeconds;
        private Vector3 _origin;

        public static RpgLiveCombatShieldParrySparkOverhaul Instance => s_instance;
        public bool IsGuardActive => _active;
        public float GuardElapsed => _elapsed;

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

        public static RpgLiveCombatShieldParrySparkOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCombatShieldParrySparkOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveCombatShieldParrySparkOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatShieldParrySparkOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateShieldSprite()
        {
            if (s_shieldSprite != null)
            {
                return s_shieldSprite;
            }

            const int width = 13;
            const int height = 15;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgGuardShieldCrestTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(34, 46, 64, 255);
            var steelDark = new Color32(84, 126, 168, 245);
            var steelMid = new Color32(142, 194, 232, 250);
            var steelBright = new Color32(220, 244, 255, 255);
            var goldBoss = new Color32(246, 206, 102, 255);

            string[] rows =
            {
                "..ooooooooo..",
                ".oBBBBBBBBBo.",
                "oBMMMMMMMMMBo",
                "oBMMBBBBBMMBo",
                "oBMMBGGGBMMBo",
                "oBMMBGGGBMMBo",
                "oBMMBBBBBMMBo",
                "oBMMMMMMMMMBo",
                ".oDMMMMMMMDoo",
                ".oDDMMMMMDDo.",
                "..oDDMMMDDoo.",
                "...oDDMDDoo..",
                "....oDDDo....",
                ".....oDo.....",
                "......o......"
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                string line = rows[row];
                for (int x = 0; x < width; x++)
                {
                    char c = x < line.Length ? line[x] : '.';
                    Color32 col = clear;
                    switch (c)
                    {
                        case 'o': col = outline; break;
                        case 'D': col = steelDark; break;
                        case 'M': col = steelMid; break;
                        case 'B': col = steelBright; break;
                        case 'G': col = goldBoss; break;
                    }
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_shieldTexture = tex;
            s_shieldSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_shieldSprite.name = "RpgGuardShieldCrestSprite";
            return s_shieldSprite;
        }

        public static Sprite GetOrCreateHexRingSprite()
        {
            if (s_hexRingSprite != null)
            {
                return s_hexRingSprite;
            }

            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgGuardHexRingTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outer = new Color32(146, 214, 248, 210);
            var inner = new Color32(236, 250, 255, 245);

            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float maxR = size * 0.44f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - c);
                    float dy = Mathf.Abs(y - c);
                    float hexDist = Mathf.Max(dx, dx * 0.5f + dy * 0.866f);
                    if (hexDist >= maxR - 1.4f && hexDist <= maxR + 0.35f)
                    {
                        pixels[y * size + x] = hexDist >= maxR - 0.5f ? outer : inner;
                    }
                    else
                    {
                        pixels[y * size + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_hexRingTexture = tex;
            s_hexRingSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_hexRingSprite.name = "RpgGuardHexRingSprite";
            return s_hexRingSprite;
        }

        public static Sprite GetOrCreateRicochetSprite()
        {
            if (s_ricochetSprite != null)
            {
                return s_ricochetSprite;
            }

            const int width = 5;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgGuardRicochetSparkTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var warm = new Color32(252, 220, 126, 225);
            var core = new Color32(255, 255, 248, 255);

            string[] rows =
            {
                "..w..",
                "wwccc",
                "..w.."
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char c = rows[row][x];
                    pixels[y * width + x] = c == 'c' ? core : (c == 'w' ? warm : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_ricochetTexture = tex;
            s_ricochetSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_ricochetSprite.name = "RpgGuardRicochetSparkSprite";
            return s_ricochetSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_shieldSprite);
            DestroySafe(ref s_shieldTexture);
            DestroySafe(ref s_hexRingSprite);
            DestroySafe(ref s_hexRingTexture);
            DestroySafe(ref s_ricochetSprite);
            DestroySafe(ref s_ricochetTexture);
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
            StopGuard();
        }

        private void EnsurePoolInitialized()
        {
            if (_shieldRenderer != null && _hexRingRenderer != null && _ricochetRenderers != null)
            {
                return;
            }

            var ringGo = new GameObject("GuardHexDeflectionRing");
            ringGo.transform.SetParent(transform, false);
            _hexRingRenderer = ringGo.AddComponent<SpriteRenderer>();
            _hexRingRenderer.sprite = GetOrCreateHexRingSprite();
            _hexRingRenderer.sortingOrder = SortingOrderHexRing;

            var shieldGo = new GameObject("GuardShieldWardCrest");
            shieldGo.transform.SetParent(transform, false);
            _shieldRenderer = shieldGo.AddComponent<SpriteRenderer>();
            _shieldRenderer.sprite = GetOrCreateShieldSprite();
            _shieldRenderer.sortingOrder = SortingOrderShield;

            _ricochetRenderers = new SpriteRenderer[RicochetCount];
            _ricochetDirections = new Vector2[RicochetCount];
            _ricochetAnglesDeg = new float[RicochetCount];

            var sparkSprite = GetOrCreateRicochetSprite();
            for (int i = 0; i < RicochetCount; i++)
            {
                var spGo = new GameObject($"GuardRicochetSpark_{i}");
                spGo.transform.SetParent(transform, false);
                var sr = spGo.AddComponent<SpriteRenderer>();
                sr.sprite = sparkSprite;
                sr.sortingOrder = SortingOrderRicochet;
                _ricochetRenderers[i] = sr;

                float angleDeg = -55f + i * 28f;
                float angleRad = angleDeg * Mathf.Deg2Rad;
                _ricochetDirections[i] = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
                _ricochetAnglesDeg[i] = angleDeg;
            }
        }

        public void TriggerShieldBlock(Vector3 worldPosition, bool isPerfectParry = false, float durationSeconds = DefaultDurationSeconds)
        {
            EnsurePoolInitialized();
            _origin = worldPosition;
            _isPerfectParry = isPerfectParry;
            _duration = Mathf.Max(0.18f, durationSeconds);
            _elapsed = 0f;
            _active = true;
            ApplyFrame(0f);
        }

        public void StopGuard()
        {
            _active = false;
            _elapsed = 0f;
            HideAllVisuals();
        }

        private void Update()
        {
            if (_active)
            {
                AdvanceGuard(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceGuard(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            float t = _elapsed / _duration;
            if (t >= 1f)
            {
                StopGuard();
                return;
            }

            ApplyFrame(t);
        }

        private void ApplyFrame(float t)
        {
            if (_shieldRenderer == null || _hexRingRenderer == null || _ricochetRenderers == null)
            {
                return;
            }

            Color shieldTint = _isPerfectParry
                ? new Color(1.0f, 0.96f, 0.72f, 1f)
                : Color.white;

            // Heater-shield ward crest pop & settle
            _shieldRenderer.enabled = true;
            float shieldScale = t < 0.22f
                ? Mathf.Lerp(0.65f, 1.18f, t / 0.22f)
                : Mathf.Lerp(1.18f, 0.96f, (t - 0.22f) / 0.78f);
            float shieldAlpha = 1f - Mathf.Pow(t, 2.0f);
            _shieldRenderer.transform.position = Quantize(new Vector3(_origin.x, _origin.y + 0.15f, 0f));
            _shieldRenderer.transform.localScale = new Vector3(shieldScale, shieldScale, 1f);
            _shieldRenderer.color = new Color(shieldTint.r, shieldTint.g, shieldTint.b, shieldAlpha);

            // Expanding hexagonal deflection ring
            _hexRingRenderer.enabled = true;
            float ringScale = Mathf.Lerp(0.6f, _isPerfectParry ? 1.95f : 1.55f, Mathf.Sqrt(t));
            float ringAlpha = (1f - t) * (_isPerfectParry ? 0.92f : 0.76f);
            _hexRingRenderer.transform.position = Quantize(new Vector3(_origin.x, _origin.y + 0.15f, 0f));
            _hexRingRenderer.transform.localScale = new Vector3(ringScale, ringScale, 1f);
            _hexRingRenderer.color = new Color(shieldTint.r, shieldTint.g, shieldTint.b, ringAlpha);

            // 5 ricochet metallic spark glints
            for (int i = 0; i < RicochetCount; i++)
            {
                var sr = _ricochetRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                sr.enabled = true;
                float dist = Mathf.Lerp(0.16f, _isPerfectParry ? 1.32f : 0.95f, Mathf.Sqrt(t));
                Vector2 dir = _ricochetDirections[i];
                sr.transform.position = Quantize(new Vector3(_origin.x + dir.x * dist, _origin.y + 0.15f + dir.y * dist, 0f));
                sr.transform.rotation = Quaternion.Euler(0f, 0f, _ricochetAnglesDeg[i]);
                float scale = Mathf.Lerp(1.1f, 0.5f, t);
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.color = new Color(1f, _isPerfectParry ? 0.96f : 0.92f, 0.82f, (1f - t) * 0.95f);
            }
        }

        private void HideAllVisuals()
        {
            if (_shieldRenderer != null)
            {
                _shieldRenderer.enabled = false;
            }

            if (_hexRingRenderer != null)
            {
                _hexRingRenderer.enabled = false;
            }

            if (_ricochetRenderers != null)
            {
                for (int i = 0; i < _ricochetRenderers.Length; i++)
                {
                    if (_ricochetRenderers[i] != null)
                    {
                        _ricochetRenderers[i].enabled = false;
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
