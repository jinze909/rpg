using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen loot/silver pickup visual feedback:
    /// 9x9 spinning pixel-art silver/gold coin crest rising in a crisp JRPG arc
    /// accompanied by 4 twinkling 5x5 starlight glints via pooled URP 2D SpriteRenderers
    /// with FilterMode.Point and 1/16 world-unit pixel quantization.
    /// </summary>
    public sealed class RpgLiveLootPickupCoinSparkleOverhaul : MonoBehaviour
    {
        public enum LootVisualKind
        {
            SilverCoin = 0,
            GoldRelic = 1,
            SupplyCrate = 2
        }

        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int GlintCount = 4;
        private const float DefaultDurationSeconds = 0.85f;
        private const int SortingOrderCoin = 158;
        private const int SortingOrderGlints = 160;

        private static RpgLiveLootPickupCoinSparkleOverhaul s_instance;
        private static Texture2D s_coinTexture;
        private static Sprite s_coinSprite;
        private static Texture2D s_glintTexture;
        private static Sprite s_glintSprite;

        private SpriteRenderer _coinRenderer;
        private SpriteRenderer[] _glintRenderers;
        private Vector2[] _glintOffsets;

        private bool _active;
        private LootVisualKind _kind;
        private float _elapsed;
        private float _duration = DefaultDurationSeconds;
        private Vector3 _origin;
        private Transform _pickupScope;
        private bool _scopedPickup;

        public static RpgLiveLootPickupCoinSparkleOverhaul Instance => s_instance;
        public bool IsPickupActive => _active;
        public float PickupElapsed => _elapsed;
        public LootVisualKind ActiveKind => _kind;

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

        public static RpgLiveLootPickupCoinSparkleOverhaul EnsureRuntimeInstance()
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

            var existing = FindFirstObjectByType<RpgLiveLootPickupCoinSparkleOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveLootPickupCoinSparkleOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveLootPickupCoinSparkleOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateCoinSprite()
        {
            if (s_coinSprite != null)
            {
                return s_coinSprite;
            }

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgLootPickupCoinTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(48, 52, 62, 255);
            var dark = new Color32(158, 168, 182, 255);
            var mid = new Color32(214, 224, 234, 255);
            var bright = new Color32(252, 254, 255, 255);

            string[] rows =
            {
                "..ooooo..",
                ".oBBBBBo.",
                "oBMMMMMDo",
                "oBMBoBMDo",
                "oBMBBBMDo",
                "oBMBoBMDo",
                "oDMMMMDDo",
                ".oDDDDDo.",
                "..ooooo.."
            };

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                string line = rows[row];
                for (int x = 0; x < size; x++)
                {
                    char c = x < line.Length ? line[x] : '.';
                    Color32 col = clear;
                    switch (c)
                    {
                        case 'o': col = outline; break;
                        case 'D': col = dark; break;
                        case 'M': col = mid; break;
                        case 'B': col = bright; break;
                    }
                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_coinTexture = tex;
            s_coinSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_coinSprite.name = "RpgLootPickupCoinSprite";
            return s_coinSprite;
        }

        public static Sprite GetOrCreateGlintSprite()
        {
            if (s_glintSprite != null)
            {
                return s_glintSprite;
            }

            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgLootPickupGlintTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var soft = new Color32(252, 232, 162, 210);
            var core = new Color32(255, 255, 244, 255);

            string[] rows =
            {
                "..s..",
                "..c..",
                "scccs",
                "..c..",
                "..s.."
            };

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                for (int x = 0; x < size; x++)
                {
                    char c = rows[row][x];
                    pixels[y * size + x] = c == 'c' ? core : (c == 's' ? soft : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_glintTexture = tex;
            s_glintSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_glintSprite.name = "RpgLootPickupGlintSprite";
            return s_glintSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_coinSprite);
            DestroySafe(ref s_coinTexture);
            DestroySafe(ref s_glintSprite);
            DestroySafe(ref s_glintTexture);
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
            StopPickup();
        }

        private void EnsurePoolInitialized()
        {
            if (_coinRenderer != null && _glintRenderers != null)
            {
                return;
            }

            var coinGo = new GameObject("LootPickupCoinCrest");
            coinGo.transform.SetParent(transform, false);
            _coinRenderer = coinGo.AddComponent<SpriteRenderer>();
            _coinRenderer.sprite = GetOrCreateCoinSprite();
            _coinRenderer.sortingOrder = SortingOrderCoin;

            _glintRenderers = new SpriteRenderer[GlintCount];
            _glintOffsets = new Vector2[GlintCount]
            {
                new Vector2(-0.42f, 0.22f),
                new Vector2(0.42f, 0.28f),
                new Vector2(-0.30f, -0.18f),
                new Vector2(0.32f, -0.14f)
            };

            var glintSprite = GetOrCreateGlintSprite();
            for (int i = 0; i < GlintCount; i++)
            {
                var glintGo = new GameObject($"LootPickupGlint_{i}");
                glintGo.transform.SetParent(transform, false);
                var sr = glintGo.AddComponent<SpriteRenderer>();
                sr.sprite = glintSprite;
                sr.sortingOrder = SortingOrderGlints;
                _glintRenderers[i] = sr;
            }
        }

        public void TriggerLootPickup(Vector3 worldPosition, LootVisualKind kind = LootVisualKind.SilverCoin, float durationSeconds = DefaultDurationSeconds)
        {
            EnsurePoolInitialized();
            _pickupScope = null;
            _scopedPickup = false;
            _origin = worldPosition;
            _kind = kind;
            _duration = Mathf.Max(0.25f, durationSeconds);
            _elapsed = 0f;
            _active = true;
            ApplyFrame(0f);
        }

        public void TriggerMapSilverPickup(Transform scope, Vector3 worldPosition)
        {
            if (scope == null)
                return;
            TriggerLootPickup(worldPosition, LootVisualKind.SilverCoin);
            _pickupScope = scope;
            _scopedPickup = true;
        }

        public void ClearMapPickup(Transform scope)
        {
            // A torn-down Unity transform compares null, but it still
            // identifies the exact owner of the already visible effect.
            if (_scopedPickup && ReferenceEquals(_pickupScope, scope))
                StopPickup();
        }

        public void StopPickup()
        {
            _active = false;
            _pickupScope = null;
            _scopedPickup = false;
            _elapsed = 0f;
            HideAllVisuals();
        }

        private void Update()
        {
            if (_active)
            {
                AdvancePickup(Time.unscaledDeltaTime);
            }
        }

        public void AdvancePickup(float deltaTime)
        {
            if (!_active)
                return;
            if (_scopedPickup && _pickupScope == null)
            {
                StopPickup();
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            float t = _elapsed / _duration;
            if (t >= 1f)
            {
                StopPickup();
                return;
            }

            ApplyFrame(t);
        }

        private void ApplyFrame(float t)
        {
            if (_coinRenderer == null || _glintRenderers == null)
            {
                return;
            }

            Color tint = GetTint(_kind);
            float fadeIn = Mathf.Clamp01(t / 0.12f);
            float fadeOut = Mathf.Clamp01((1f - t) / 0.28f);
            float alpha = fadeIn * fadeOut;

            // Classic JRPG rising & spinning coin crest
            _coinRenderer.enabled = true;
            float rise = Mathf.Sin(Mathf.Min(1f, t * 1.15f) * Mathf.PI * 0.65f) * 1.15f;
            float spinWidth = Mathf.Max(0.22f, Mathf.Abs(Mathf.Cos(t * Mathf.PI * 4f)));
            _coinRenderer.transform.position = Quantize(new Vector3(_origin.x, _origin.y + 0.45f + rise, 0f));
            _coinRenderer.transform.localScale = new Vector3(spinWidth, 1f, 1f);
            _coinRenderer.color = new Color(tint.r, tint.g, tint.b, alpha);

            for (int i = 0; i < GlintCount; i++)
            {
                var sr = _glintRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                sr.enabled = true;
                Vector2 off = _glintOffsets[i] * Mathf.Lerp(0.6f, 1.35f, t);
                sr.transform.position = Quantize(new Vector3(_origin.x + off.x, _origin.y + 0.55f + rise * 0.8f + off.y, 0f));
                float twinkle = 0.5f + 0.5f * Mathf.Sin(t * 18f + i * 1.7f);
                sr.color = new Color(1f, 0.98f, 0.85f, alpha * twinkle);
            }
        }

        private static Color GetTint(LootVisualKind kind)
        {
            switch (kind)
            {
                case LootVisualKind.GoldRelic:
                    return new Color(1.0f, 0.88f, 0.44f, 1f);
                case LootVisualKind.SupplyCrate:
                    return new Color(0.84f, 0.96f, 0.78f, 1f);
                default:
                    return new Color(0.92f, 0.96f, 1.0f, 1f);
            }
        }

        private void HideAllVisuals()
        {
            if (_coinRenderer != null)
            {
                _coinRenderer.enabled = false;
            }

            if (_glintRenderers != null)
            {
                for (int i = 0; i < _glintRenderers.Length; i++)
                {
                    if (_glintRenderers[i] != null)
                    {
                        _glintRenderers[i].enabled = false;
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
