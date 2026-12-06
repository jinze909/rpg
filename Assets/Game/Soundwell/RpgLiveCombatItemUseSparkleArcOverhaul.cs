using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen combat item-use visual feedback: 9x11 pixel-art glass flask
    /// with gentle pour wobble and 5 rising elixir sparkle droplets rendered via pooled
    /// URP 2D SpriteRenderers with FilterMode.Point and 1/16 world-unit quantization.
    /// </summary>
    public sealed class RpgLiveCombatItemUseSparkleArcOverhaul : MonoBehaviour
    {
        public enum ItemVisualKind
        {
            HealthTonic = 0,
            SpiritElixir = 1,
            WarmAntidote = 2
        }

        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int DropletCount = 5;
        private const float DefaultDurationSeconds = 0.85f;
        private const int SortingOrderFlask = 158;
        private const int SortingOrderDroplets = 160;

        private static RpgLiveCombatItemUseSparkleArcOverhaul s_instance;
        private static Texture2D s_flaskTexture;
        private static Sprite s_flaskSprite;
        private static Texture2D s_dropletTexture;
        private static Sprite s_dropletSprite;

        private SpriteRenderer _flaskRenderer;
        private SpriteRenderer[] _dropletRenderers;
        private float[] _dropletOffsetsX;
        private float[] _dropletDelays;

        private bool _active;
        private ItemVisualKind _kind;
        private float _elapsed;
        private float _duration = DefaultDurationSeconds;
        private Vector3 _origin;

        public static RpgLiveCombatItemUseSparkleArcOverhaul Instance => s_instance;
        public bool IsItemEffectActive => _active;
        public float ItemEffectElapsed => _elapsed;
        public ItemVisualKind ActiveKind => _kind;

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

        public static RpgLiveCombatItemUseSparkleArcOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCombatItemUseSparkleArcOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveCombatItemUseSparkleArcOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatItemUseSparkleArcOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateFlaskSprite()
        {
            if (s_flaskSprite != null)
            {
                return s_flaskSprite;
            }

            const int width = 9;
            const int height = 11;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgItemUseFlaskTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(42, 34, 28, 255);
            var cork = new Color32(186, 134, 78, 255);
            var glass = new Color32(218, 236, 244, 235);
            var liquid = new Color32(240, 248, 252, 255);
            var glint = new Color32(255, 255, 255, 255);

            string[] rows =
            {
                "...ooo...",
                "...oCo...",
                "..ooCoo..",
                "...oGo...",
                "..oGGGo..",
                ".oGLGLGo.",
                "oGLLLLLGo",
                "oLGBLLLLo",
                "oLLLLLLLo",
                ".oLLLLLo.",
                "..ooooo.."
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
                        case 'C': col = cork; break;
                        case 'G': col = glass; break;
                        case 'L': col = liquid; break;
                        case 'B': col = glint; break;
                    }
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_flaskTexture = tex;
            s_flaskSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_flaskSprite.name = "RpgItemUseFlaskSprite";
            return s_flaskSprite;
        }

        public static Sprite GetOrCreateDropletSprite()
        {
            if (s_dropletSprite != null)
            {
                return s_dropletSprite;
            }

            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgItemUseDropletTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var rim = new Color32(215, 245, 255, 200);
            var core = new Color32(255, 255, 255, 255);

            var pixels = new Color32[size * size]
            {
                clear, rim, clear,
                rim, core, rim,
                clear, rim, clear
            };

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_dropletTexture = tex;
            s_dropletSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_dropletSprite.name = "RpgItemUseDropletSprite";
            return s_dropletSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_flaskSprite);
            DestroySafe(ref s_flaskTexture);
            DestroySafe(ref s_dropletSprite);
            DestroySafe(ref s_dropletTexture);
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
            StopItemEffect();
        }

        private void EnsurePoolInitialized()
        {
            if (_flaskRenderer != null && _dropletRenderers != null)
            {
                return;
            }

            var flaskGo = new GameObject("ItemUseFlaskIcon");
            flaskGo.transform.SetParent(transform, false);
            _flaskRenderer = flaskGo.AddComponent<SpriteRenderer>();
            _flaskRenderer.sprite = GetOrCreateFlaskSprite();
            _flaskRenderer.sortingOrder = SortingOrderFlask;

            _dropletRenderers = new SpriteRenderer[DropletCount];
            _dropletOffsetsX = new float[DropletCount];
            _dropletDelays = new float[DropletCount];
            var dropletSprite = GetOrCreateDropletSprite();

            for (int i = 0; i < DropletCount; i++)
            {
                var dropGo = new GameObject($"ItemUseDroplet_{i}");
                dropGo.transform.SetParent(transform, false);
                var sr = dropGo.AddComponent<SpriteRenderer>();
                sr.sprite = dropletSprite;
                sr.sortingOrder = SortingOrderDroplets;
                _dropletRenderers[i] = sr;

                _dropletOffsetsX[i] = -0.36f + i * 0.18f;
                _dropletDelays[i] = i * 0.08f;
            }
        }

        public void TriggerItemUseEffect(Vector3 worldPosition, ItemVisualKind kind = ItemVisualKind.HealthTonic, float durationSeconds = DefaultDurationSeconds)
        {
            EnsurePoolInitialized();
            _origin = worldPosition;
            _kind = kind;
            _duration = Mathf.Max(0.25f, durationSeconds);
            _elapsed = 0f;
            _active = true;
            ApplyFrame(0f);
        }

        public void StopItemEffect()
        {
            _active = false;
            _elapsed = 0f;
            HideAllVisuals();
        }

        private void Update()
        {
            if (_active)
            {
                AdvanceItemEffect(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceItemEffect(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            float t = _elapsed / _duration;
            if (t >= 1f)
            {
                StopItemEffect();
                return;
            }

            ApplyFrame(t);
        }

        private void ApplyFrame(float t)
        {
            if (_flaskRenderer == null || _dropletRenderers == null)
            {
                return;
            }

            Color tint = GetTintForKind(_kind);
            float fadeIn = Mathf.Clamp01(t / 0.16f);
            float fadeOut = Mathf.Clamp01((1f - t) / 0.30f);
            float alpha = fadeIn * fadeOut;

            _flaskRenderer.enabled = true;
            float rise = Mathf.SmoothStep(0.75f, 1.25f, t);
            float tilt = Mathf.Sin(t * Mathf.PI * 2.5f) * 16f;
            _flaskRenderer.transform.position = Quantize(new Vector3(_origin.x, _origin.y + rise, 0f));
            _flaskRenderer.transform.rotation = Quaternion.Euler(0f, 0f, tilt);
            _flaskRenderer.color = new Color(tint.r, tint.g, tint.b, alpha);

            for (int i = 0; i < DropletCount; i++)
            {
                var sr = _dropletRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float localT = Mathf.Clamp01((t - _dropletDelays[i]) / 0.72f);
                if (localT <= 0f || localT >= 1f)
                {
                    sr.enabled = false;
                    continue;
                }

                sr.enabled = true;
                float x = _origin.x + _dropletOffsetsX[i] + Mathf.Sin(localT * Mathf.PI * 2f + i) * 0.08f;
                float y = _origin.y + 0.35f + localT * 0.95f;
                sr.transform.position = Quantize(new Vector3(x, y, 0f));
                sr.color = new Color(tint.r, tint.g, tint.b, Mathf.Sin(localT * Mathf.PI) * 0.95f);
            }
        }

        private static Color GetTintForKind(ItemVisualKind kind)
        {
            switch (kind)
            {
                case ItemVisualKind.SpiritElixir:
                    return new Color(0.62f, 0.88f, 1.0f, 1f);
                case ItemVisualKind.WarmAntidote:
                    return new Color(1.0f, 0.86f, 0.56f, 1f);
                default:
                    return new Color(0.64f, 0.98f, 0.74f, 1f);
            }
        }

        private void HideAllVisuals()
        {
            if (_flaskRenderer != null)
            {
                _flaskRenderer.enabled = false;
            }

            if (_dropletRenderers != null)
            {
                for (int i = 0; i < _dropletRenderers.Length; i++)
                {
                    if (_dropletRenderers[i] != null)
                    {
                        _dropletRenderers[i].enabled = false;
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
