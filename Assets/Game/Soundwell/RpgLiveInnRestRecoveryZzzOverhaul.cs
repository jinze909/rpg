using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen inn / campfire rest recovery visual cue:
    /// 3 staggered rising 7x7 pixel "Z" sleep glyphs and 4 warm mint-gold 5x5
    /// recovery sparkles rendered via pooled URP 2D SpriteRenderers with
    /// FilterMode.Point and 1/16 world-unit pixel quantization.
    /// Dormant until triggered via TriggerRestRecovery.
    /// </summary>
    public sealed class RpgLiveInnRestRecoveryZzzOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int ZGlyphCount = 3;
        private const int MoteCount = 4;
        private const float DefaultDurationSeconds = 1.6f;
        private const int SortingOrderMotes = 156;
        private const int SortingOrderGlyphs = 159;

        private static RpgLiveInnRestRecoveryZzzOverhaul s_instance;
        private static int s_resourceOwners;
        private bool _worldOwned;
        private bool _registeredOwner;
        private static Texture2D s_zGlyphTexture;
        private static Sprite s_zGlyphSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer[] _glyphRenderers;
        private SpriteRenderer[] _moteRenderers;
        private float[] _moteOffsetsX;

        private bool _active;
        private float _elapsed;
        private float _duration = DefaultDurationSeconds;
        private Vector3 _origin;

        public static RpgLiveInnRestRecoveryZzzOverhaul Instance => s_instance;
        public bool IsRestEffectActive => _active;
        public float RestElapsed => _elapsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            s_resourceOwners = 0;
            ReleaseCachedSprites();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            EnsureRuntimeInstance();
        }

        public static RpgLiveInnRestRecoveryZzzOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveInnRestRecoveryZzzOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveInnRestRecoveryZzzOverhaul>();
            return s_instance;
        }

        internal static RpgLiveInnRestRecoveryZzzOverhaul CreateForWorld(Transform parent)
        {
            var root = new GameObject("Atlas Camp Rest Recovery");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            var effect = root.AddComponent<RpgLiveInnRestRecoveryZzzOverhaul>();
            effect._worldOwned = true;
            root.SetActive(true);
            // Dynamic objects in EditMode may not receive Awake; real world
            // owners still get balanced lifetime for their render assets.
            effect.RegisterResourceOwner();
            effect.EnsurePoolInitialized();
            effect.HideAllVisuals();
            return effect;
        }

        internal void DestroyWorldOwned()
        {
            if (!_worldOwned) return;
            StopRestRecovery();
            ReleaseResourceOwner();
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void RegisterResourceOwner()
        {
            if (_registeredOwner) return;
            _registeredOwner = true;
            s_resourceOwners++;
        }

        private void ReleaseResourceOwner()
        {
            if (!_registeredOwner) return;
            _registeredOwner = false;
            if (--s_resourceOwners <= 0)
            {
                s_resourceOwners = 0;
                ReleaseCachedSprites();
            }
        }

        public static Sprite GetOrCreateZGlyphSprite()
        {
            if (s_zGlyphSprite != null)
            {
                return s_zGlyphSprite;
            }

            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgInnRestZGlyphTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(46, 54, 92, 245);
            var fill = new Color32(236, 244, 255, 255);

            string[] rows =
            {
                "ooooooo",
                "oFFFFFo",
                "oooFFoo",
                "..oFFo.",
                ".oFFoo.",
                "oFFFFFo",
                "ooooooo"
            };

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                for (int x = 0; x < size; x++)
                {
                    char c = rows[row][x];
                    pixels[y * size + x] = c == 'F' ? fill : (c == 'o' ? outline : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_zGlyphTexture = tex;
            s_zGlyphSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_zGlyphSprite.name = "RpgInnRestZGlyphSprite";
            return s_zGlyphSprite;
        }

        public static Sprite GetOrCreateMoteSprite()
        {
            if (s_moteSprite != null)
            {
                return s_moteSprite;
            }

            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgInnRestRecoveryMoteTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var mint = new Color32(158, 240, 198, 215);
            var core = new Color32(252, 255, 232, 255);

            string[] rows =
            {
                "..m..",
                "..c..",
                "mcccm",
                "..c..",
                "..m.."
            };

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                for (int x = 0; x < size; x++)
                {
                    char c = rows[row][x];
                    pixels[y * size + x] = c == 'c' ? core : (c == 'm' ? mint : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_moteTexture = tex;
            s_moteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_moteSprite.name = "RpgInnRestRecoveryMoteSprite";
            return s_moteSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_zGlyphSprite);
            DestroySafe(ref s_zGlyphTexture);
            DestroySafe(ref s_moteSprite);
            DestroySafe(ref s_moteTexture);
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
            if (!_worldOwned)
            {
                if (s_instance != null && s_instance != this)
                {
                    Destroy(gameObject);
                    return;
                }
                s_instance = this;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            RegisterResourceOwner();
            EnsurePoolInitialized();
            HideAllVisuals();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (s_instance == this)
                s_instance = null;
            ReleaseResourceOwner();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopRestRecovery();
        }

        private void EnsurePoolInitialized()
        {
            if (_glyphRenderers != null && _moteRenderers != null)
            {
                return;
            }

            _glyphRenderers = new SpriteRenderer[ZGlyphCount];
            var zSprite = GetOrCreateZGlyphSprite();
            for (int i = 0; i < ZGlyphCount; i++)
            {
                var go = new GameObject($"InnRestZGlyph_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = zSprite;
                sr.sortingOrder = SortingOrderGlyphs;
                _glyphRenderers[i] = sr;
            }

            _moteRenderers = new SpriteRenderer[MoteCount];
            _moteOffsetsX = new float[MoteCount] { -0.42f, -0.14f, 0.16f, 0.44f };
            var moteSprite = GetOrCreateMoteSprite();
            for (int i = 0; i < MoteCount; i++)
            {
                var go = new GameObject($"InnRestRecoveryMote_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = moteSprite;
                sr.sortingOrder = SortingOrderMotes;
                _moteRenderers[i] = sr;
            }
        }

        private System.Func<bool> _stillInOrigin;

        public void TriggerRestRecovery(Vector3 worldPosition, float durationSeconds = DefaultDurationSeconds,
            System.Func<bool> stillInOrigin = null)
        {
            EnsurePoolInitialized();
            _origin = worldPosition;
            _stillInOrigin = stillInOrigin;
            _duration = Mathf.Max(0.4f, durationSeconds);
            _elapsed = 0f;
            _active = true;
            ApplyFrame(0f);
        }

        public void StopRestRecovery()
        {
            _active = false;
            _elapsed = 0f;
            _stillInOrigin = null;
            HideAllVisuals();
        }

        private void Update()
        {
            if (_active)
            {
                AdvanceRestRecovery(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceRestRecovery(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            if (_stillInOrigin != null && !_stillInOrigin())
            {
                StopRestRecovery();
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            float t = _elapsed / _duration;
            if (t >= 1f)
            {
                StopRestRecovery();
                return;
            }

            ApplyFrame(t);
        }

        private void ApplyFrame(float t)
        {
            if (_glyphRenderers == null || _moteRenderers == null)
            {
                return;
            }

            for (int i = 0; i < ZGlyphCount; i++)
            {
                var sr = _glyphRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float localT = Mathf.Clamp01((t - i * 0.16f) / 0.68f);
                if (localT <= 0f || localT >= 1f)
                {
                    sr.enabled = false;
                    continue;
                }

                sr.enabled = true;
                float swayX = Mathf.Sin(localT * Mathf.PI * 2f) * 0.14f + localT * 0.25f;
                float riseY = 0.72f + localT * 0.95f;
                sr.transform.position = Quantize(new Vector3(_origin.x + 0.18f + swayX, _origin.y + riseY, 0f));
                float scale = Mathf.Lerp(0.65f, 1.15f, localT);
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.color = new Color(1f, 1f, 1f, Mathf.Sin(localT * Mathf.PI) * 0.92f);
            }

            for (int i = 0; i < MoteCount; i++)
            {
                var sr = _moteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float localT = Mathf.Clamp01((t - i * 0.08f) / 0.78f);
                if (localT <= 0f || localT >= 1f)
                {
                    sr.enabled = false;
                    continue;
                }

                sr.enabled = true;
                float x = _origin.x + _moteOffsetsX[i] + Mathf.Sin(localT * 6f + i) * 0.08f;
                float y = _origin.y + 0.22f + localT * 1.05f;
                sr.transform.position = Quantize(new Vector3(x, y, 0f));
                sr.color = new Color(1f, 1f, 1f, Mathf.Sin(localT * Mathf.PI) * 0.88f);
            }
        }

        private void HideAllVisuals()
        {
            if (_glyphRenderers != null)
            {
                for (int i = 0; i < _glyphRenderers.Length; i++)
                {
                    if (_glyphRenderers[i] != null)
                    {
                        _glyphRenderers[i].enabled = false;
                    }
                }
            }

            if (_moteRenderers != null)
            {
                for (int i = 0; i < _moteRenderers.Length; i++)
                {
                    if (_moteRenderers[i] != null)
                    {
                        _moteRenderers[i].enabled = false;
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
