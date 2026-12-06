using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen exploration lighting atmosphere: 3 soft diagonal pixel-stepped
    /// coastal sunlight shafts and 6 sunlit golden dust motes drifting across the
    /// exploration camera viewport via pooled URP 2D SpriteRenderers.
    /// Automatically hides on non-exploration scenes and during direct Soundwell combat.
    /// </summary>
    public sealed class RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int ShaftCount = 3;
        private const int MoteCount = 6;
        private const int SortingOrderShafts = 114;
        private const int SortingOrderMotes = 116;

        private static RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul s_instance;
        private static Texture2D s_shaftTexture;
        private static Sprite s_shaftSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer[] _shaftRenderers;
        private SpriteRenderer[] _moteRenderers;
        private Vector2[] _moteAnchors;
        private float[] _motePhases;

        private float _elapsed;
        private float _statePollTimer;
        private bool _explorationVisible;

        public static RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul Instance => s_instance;
        public bool IsExplorationVisible => _explorationVisible;
        public int PooledShaftCount => _shaftRenderers != null ? _shaftRenderers.Length : 0;
        public int PooledMoteCount => _moteRenderers != null ? _moteRenderers.Length : 0;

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

        public static RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateShaftSprite()
        {
            if (s_shaftSprite != null)
            {
                return s_shaftSprite;
            }

            const int width = 12;
            const int height = 28;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgCoastalSunShaftTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1);
                float verticalFade = Mathf.Sin(v * Mathf.PI * 0.85f) * (0.35f + 0.65f * v);

                for (int x = 0; x < width; x++)
                {
                    float u = (x - (width - 1) * 0.5f) / ((width - 1) * 0.5f);
                    float horizFade = Mathf.Clamp01(1f - Mathf.Abs(u));
                    float alpha = horizFade * horizFade * verticalFade;
                    if (alpha <= 0.03f)
                    {
                        pixels[y * width + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color col = new Color(1.0f, 0.94f, 0.74f, alpha * 0.85f);
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_shaftTexture = tex;
            s_shaftSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_shaftSprite.name = "RpgCoastalSunShaftSprite";
            return s_shaftSprite;
        }

        public static Sprite GetOrCreateMoteSprite()
        {
            if (s_moteSprite != null)
            {
                return s_moteSprite;
            }

            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgCoastalSunDustMoteTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var soft = new Color32(255, 232, 162, 165);
            var core = new Color32(255, 250, 224, 245);

            var pixels = new Color32[size * size]
            {
                clear, soft, clear,
                soft, core, soft,
                clear, soft, clear
            };

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_moteTexture = tex;
            s_moteSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_moteSprite.name = "RpgCoastalSunDustMoteSprite";
            return s_moteSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_shaftSprite);
            DestroySafe(ref s_shaftTexture);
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
            _statePollTimer = 0f;
            SetExplorationVisible(false);
        }

        public void EnsurePoolInitialized()
        {
            if (_shaftRenderers != null && _moteRenderers != null)
            {
                return;
            }

            _shaftRenderers = new SpriteRenderer[ShaftCount];
            var shaftSprite = GetOrCreateShaftSprite();
            for (int i = 0; i < ShaftCount; i++)
            {
                var go = new GameObject($"CoastalSunShaft_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = shaftSprite;
                sr.sortingOrder = SortingOrderShafts;
                sr.enabled = false;
                _shaftRenderers[i] = sr;
            }

            _moteRenderers = new SpriteRenderer[MoteCount];
            _moteAnchors = new Vector2[MoteCount];
            _motePhases = new float[MoteCount];
            var moteSprite = GetOrCreateMoteSprite();
            for (int i = 0; i < MoteCount; i++)
            {
                _moteAnchors[i] = new Vector2(-0.55f + i * 0.22f, -0.25f + (i % 3) * 0.28f);
                _motePhases[i] = i * 1.15f;

                var go = new GameObject($"CoastalSunMote_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = moteSprite;
                sr.sortingOrder = SortingOrderMotes;
                sr.enabled = false;
                _moteRenderers[i] = sr;
            }
        }

        public void SetExplorationVisible(bool visible)
        {
            _explorationVisible = visible;
            if (!_explorationVisible)
            {
                HideAll();
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (Application.isPlaying)
            {
                PollExplorationVisibility(dt);
            }

            if (!_explorationVisible)
            {
                return;
            }

            var cam = Camera.main;
            Vector3 center = cam != null ? cam.transform.position : Vector3.zero;
            float halfHeight = (cam != null && cam.orthographic) ? Mathf.Max(4f, cam.orthographicSize) : 6f;
            float halfWidth = halfHeight * (cam != null ? Mathf.Max(0.5f, cam.aspect) : 1.77f);

            AdvanceAtmosphere(dt, center, halfWidth, halfHeight);
        }

        private void PollExplorationVisibility(float dt)
        {
            _statePollTimer -= dt;
            if (_statePollTimer > 0f)
            {
                return;
            }

            _statePollTimer = 0.25f;
            var mover = FindFirstObjectByType<PartyMovement2D>();
            if (mover == null || !mover.gameObject.activeInHierarchy)
            {
                SetExplorationVisible(false);
                return;
            }

            var trial = FindFirstObjectByType<TrialFlowController>();
            bool directBattleActive = trial != null
                && trial.gameObject.scene == mover.gameObject.scene
                && trial.DirectCombatStarted
                && !trial.DirectCombatComplete;

            SetExplorationVisible(!directBattleActive);
        }

        public void AdvanceAtmosphere(float deltaTime, Vector3 viewportCenter, float halfWidth, float halfHeight)
        {
            EnsurePoolInitialized();
            _elapsed += Mathf.Max(0f, deltaTime);

            if (!_explorationVisible)
            {
                HideAll();
                return;
            }

            // 3 soft diagonal warm sunlight shafts
            for (int i = 0; i < ShaftCount; i++)
            {
                var sr = _shaftRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float sway = Mathf.Sin(_elapsed * 0.35f + i * 1.9f) * 0.45f;
                float xOffset = (-0.42f + i * 0.42f) * halfWidth + sway;
                float yOffset = halfHeight * 0.12f;

                sr.enabled = true;
                sr.transform.position = Quantize(new Vector3(viewportCenter.x + xOffset, viewportCenter.y + yOffset, 0f));
                sr.transform.rotation = Quaternion.Euler(0f, 0f, -24f);
                sr.transform.localScale = new Vector3(2.2f + i * 0.35f, Mathf.Max(2.8f, halfHeight * 0.82f), 1f);

                float breath = 0.07f + 0.045f * (0.5f + 0.5f * Mathf.Sin(_elapsed * 0.6f + i * 1.4f));
                sr.color = new Color(1.0f, 0.95f, 0.78f, breath);
            }

            // 6 lazily shimmering sunlit dust motes
            for (int i = 0; i < MoteCount; i++)
            {
                var sr = _moteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float phase = _motePhases[i];
                float dx = Mathf.Sin(_elapsed * 0.65f + phase) * 0.35f;
                float dy = Mathf.Cos(_elapsed * 0.52f + phase * 1.3f) * 0.28f;
                Vector3 pos = new Vector3(
                    viewportCenter.x + _moteAnchors[i].x * halfWidth + dx,
                    viewportCenter.y + _moteAnchors[i].y * halfHeight + dy,
                    0f);

                sr.enabled = true;
                sr.transform.position = Quantize(pos);
                float shimmer = 0.25f + 0.45f * (0.5f + 0.5f * Mathf.Sin(_elapsed * 2.1f + phase));
                sr.color = new Color(1.0f, 0.96f, 0.80f, shimmer);
            }
        }

        private void HideAll()
        {
            if (_shaftRenderers != null)
            {
                for (int i = 0; i < _shaftRenderers.Length; i++)
                {
                    if (_shaftRenderers[i] != null)
                    {
                        _shaftRenderers[i].enabled = false;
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
