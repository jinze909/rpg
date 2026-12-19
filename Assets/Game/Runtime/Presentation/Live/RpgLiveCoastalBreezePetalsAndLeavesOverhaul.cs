using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen exploration atmosphere: pooled pixel-art coastal breeze leaves
    /// and pale sea-blossom petals drifting diagonally across the exploration camera
    /// with gentle sinusoidal flutter and 1/16 world-unit pixel quantization.
    /// Automatically hides on non-exploration scenes and during direct EchoWell combat.
    /// </summary>
    public sealed class RpgLiveCoastalBreezePetalsAndLeavesOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int ParticleCount = 10;
        private const int SortingOrderPetals = 118;

        private static RpgLiveCoastalBreezePetalsAndLeavesOverhaul s_instance;
        private static Texture2D s_leafTexture;
        private static Sprite s_leafSprite;
        private static Texture2D s_petalTexture;
        private static Sprite s_petalSprite;

        private SpriteRenderer[] _renderers;
        private Vector2[] _normalizedOffsets;
        private float[] _speedScales;
        private float[] _flutterPhases;
        private bool[] _isPetal;

        private float _elapsed;
        private float _statePollTimer;
        private bool _explorationVisible;

        public static RpgLiveCoastalBreezePetalsAndLeavesOverhaul Instance => s_instance;
        public bool IsExplorationVisible => _explorationVisible;
        public int PooledParticleCount => _renderers != null ? _renderers.Length : 0;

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

        public static RpgLiveCoastalBreezePetalsAndLeavesOverhaul EnsureRuntimeInstance()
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

            var existing = FindFirstObjectByType<RpgLiveCoastalBreezePetalsAndLeavesOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveCoastalBreezePetalsAndLeavesOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCoastalBreezePetalsAndLeavesOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateLeafSprite()
        {
            if (s_leafSprite != null)
            {
                return s_leafSprite;
            }

            const int width = 5;
            const int height = 4;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgCoastalLeafTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var dark = new Color32(138, 86, 42, 235);
            var warm = new Color32(204, 148, 68, 245);
            var tip = new Color32(236, 194, 108, 255);

            string[] rows =
            {
                "..tt.",
                ".twwd",
                "dwwd.",
                ".dd.."
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char c = rows[row][x];
                    pixels[y * width + x] = c == 't' ? tip : (c == 'w' ? warm : (c == 'd' ? dark : clear));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_leafTexture = tex;
            s_leafSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_leafSprite.name = "RpgCoastalLeafSprite";
            return s_leafSprite;
        }

        public static Sprite GetOrCreatePetalSprite()
        {
            if (s_petalSprite != null)
            {
                return s_petalSprite;
            }

            const int width = 4;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgCoastalPetalTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var blush = new Color32(246, 212, 206, 230);
            var ivory = new Color32(255, 248, 236, 248);

            string[] rows =
            {
                ".ii.",
                "iibb",
                ".bb."
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char c = rows[row][x];
                    pixels[y * width + x] = c == 'i' ? ivory : (c == 'b' ? blush : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_petalTexture = tex;
            s_petalSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_petalSprite.name = "RpgCoastalPetalSprite";
            return s_petalSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_leafSprite);
            DestroySafe(ref s_leafTexture);
            DestroySafe(ref s_petalSprite);
            DestroySafe(ref s_petalTexture);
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
            _statePollTimer = 0f;
            SetExplorationVisible(false);
        }

        public void EnsurePoolInitialized()
        {
            if (_renderers != null)
            {
                return;
            }

            _renderers = new SpriteRenderer[ParticleCount];
            _normalizedOffsets = new Vector2[ParticleCount];
            _speedScales = new float[ParticleCount];
            _flutterPhases = new float[ParticleCount];
            _isPetal = new bool[ParticleCount];

            var leaf = GetOrCreateLeafSprite();
            var petal = GetOrCreatePetalSprite();

            for (int i = 0; i < ParticleCount; i++)
            {
                bool petalType = (i % 3) != 0;
                _isPetal[i] = petalType;
                _normalizedOffsets[i] = new Vector2((i * 0.37f) % 1f, (i * 0.61f) % 1f);
                _speedScales[i] = 0.78f + (i % 4) * 0.14f;
                _flutterPhases[i] = i * 0.93f;

                var go = new GameObject(petalType ? $"CoastalPetal_{i}" : $"CoastalLeaf_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = petalType ? petal : leaf;
                sr.sortingOrder = SortingOrderPetals;
                sr.enabled = false;
                _renderers[i] = sr;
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

            AdvanceDrift(dt, center, halfWidth, halfHeight);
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
            // The Bootstrap title host also carries a PartyMovement2D; the
            // title menu is not exploration, so no petals or leaves over it.
            if (mover == null || !mover.gameObject.activeInHierarchy || RpgTitleEntrance.AnyTitleMenuVisible)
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

        public void AdvanceDrift(float deltaTime, Vector3 viewportCenter, float halfWidth, float halfHeight)
        {
            EnsurePoolInitialized();
            _elapsed += Mathf.Max(0f, deltaTime);

            if (!_explorationVisible)
            {
                HideAll();
                return;
            }

            float spanX = Mathf.Max(4f, halfWidth * 2.2f);
            float spanY = Mathf.Max(4f, halfHeight * 2.2f);
            float minX = viewportCenter.x - spanX * 0.5f;
            float minY = viewportCenter.y - spanY * 0.5f;

            for (int i = 0; i < ParticleCount; i++)
            {
                var sr = _renderers[i];
                if (sr == null)
                {
                    continue;
                }

                float speed = _speedScales[i];
                float u = Mathf.Repeat(_normalizedOffsets[i].x + _elapsed * 0.085f * speed, 1f);
                float v = Mathf.Repeat(_normalizedOffsets[i].y - _elapsed * 0.055f * speed, 1f);

                float flutterX = Mathf.Sin(_elapsed * 2.1f + _flutterPhases[i]) * 0.22f;
                float flutterY = Mathf.Cos(_elapsed * 1.7f + _flutterPhases[i]) * 0.12f;

                float worldX = minX + u * spanX + flutterX;
                float worldY = minY + v * spanY + flutterY;

                sr.enabled = true;
                sr.transform.position = Quantize(new Vector3(worldX, worldY, 0f));

                // Gentle edge fade so particles enter and exit viewport smoothly
                float edgeX = Mathf.Min(u, 1f - u);
                float edgeY = Mathf.Min(v, 1f - v);
                float edgeFade = Mathf.Clamp01(Mathf.Min(edgeX, edgeY) / 0.12f);
                float alpha = (_isPetal[i] ? 0.68f : 0.72f) * edgeFade;
                sr.color = new Color(1f, 1f, 1f, alpha);
                sr.flipX = Mathf.Sin(_elapsed * 2.4f + _flutterPhases[i]) < 0f;
            }
        }

        private void HideAll()
        {
            if (_renderers == null)
            {
                return;
            }

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].enabled = false;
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
