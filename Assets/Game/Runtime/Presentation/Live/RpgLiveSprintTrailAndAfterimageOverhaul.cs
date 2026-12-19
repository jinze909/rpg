using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen exploration movement polish: pooled pixel-art breeze trail wisps
    /// and heel-kick dust specks trailing behind the moving party leader via URP 2D
    /// SpriteRenderers with FilterMode.Point and 1/16 world-unit pixel quantization.
    /// Automatically hides on non-exploration scenes and during direct EchoWell combat.
    /// </summary>
    public sealed class RpgLiveSprintTrailAndAfterimageOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int PoolSize = 6;
        private const float WispLifetimeSeconds = 0.45f;
        private const float MinStepDistance = 0.55f;
        private const int SortingOrderTrail = 104;

        private static RpgLiveSprintTrailAndAfterimageOverhaul s_instance;
        private static Texture2D s_wispTexture;
        private static Sprite s_wispSprite;
        private static Texture2D s_speckTexture;
        private static Sprite s_speckSprite;

        private struct TrailParticle
        {
            public SpriteRenderer Renderer;
            public Vector3 Origin;
            public Vector2 Drift;
            public float Age;
            public bool Active;
        }

        private TrailParticle[] _pool;
        private int _nextSlot;
        private bool _hasLastLeaderPos;
        private Vector3 _lastLeaderPos;
        private float _accumulatedDistance;
        private float _pollTimer;
        private PartyMovement2D _cachedLeader;
        private Transform _sampledVisualActor;
        private bool _combatPaused;

        public static RpgLiveSprintTrailAndAfterimageOverhaul Instance => s_instance;
        public int ActiveParticleCount
        {
            get
            {
                if (_pool == null) return 0;
                int count = 0;
                for (int i = 0; i < _pool.Length; i++)
                {
                    if (_pool[i].Active) count++;
                }
                return count;
            }
        }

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

        public static RpgLiveSprintTrailAndAfterimageOverhaul EnsureRuntimeInstance()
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

            var existing = FindFirstObjectByType<RpgLiveSprintTrailAndAfterimageOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveSprintTrailAndAfterimageOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveSprintTrailAndAfterimageOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateWispSprite()
        {
            if (s_wispSprite != null)
            {
                return s_wispSprite;
            }

            const int width = 7;
            const int height = 3;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgSprintBreezeWispTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var tail = new Color32(236, 224, 194, 140);
            var core = new Color32(255, 250, 232, 235);

            string[] rows =
            {
                "..ttcc.",
                "ttccccc",
                "..ttcc."
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char c = rows[row][x];
                    pixels[y * width + x] = c == 'c' ? core : (c == 't' ? tail : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_wispTexture = tex;
            s_wispSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_wispSprite.name = "RpgSprintBreezeWispSprite";
            return s_wispSprite;
        }

        public static Sprite GetOrCreateSpeckSprite()
        {
            if (s_speckSprite != null)
            {
                return s_speckSprite;
            }

            const int width = 3;
            const int height = 2;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgSprintHeelSpeckTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var warm = new Color32(214, 198, 168, 210);
            var bright = new Color32(248, 238, 212, 240);
            var pixels = new Color32[width * height]
            {
                warm, bright, warm,
                bright, bright, warm
            };

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_speckTexture = tex;
            s_speckSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_speckSprite.name = "RpgSprintHeelSpeckSprite";
            return s_speckSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_wispSprite);
            DestroySafe(ref s_wispTexture);
            DestroySafe(ref s_speckSprite);
            DestroySafe(ref s_speckTexture);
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
            ClearAllParticles();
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
            _cachedLeader = null;
            _sampledVisualActor = null;
            _hasLastLeaderPos = false;
            _accumulatedDistance = 0f;
            _pollTimer = 0f;
            _combatPaused = false;
            ClearAllParticles();
        }

        public void EnsurePoolInitialized()
        {
            if (_pool != null)
            {
                return;
            }

            _pool = new TrailParticle[PoolSize];
            var wisp = GetOrCreateWispSprite();
            var speck = GetOrCreateSpeckSprite();

            for (int i = 0; i < PoolSize; i++)
            {
                bool useWisp = (i % 2) == 0;
                var go = new GameObject(useWisp ? $"SprintTrailWisp_{i}" : $"SprintTrailSpeck_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = useWisp ? wisp : speck;
                sr.sortingOrder = SortingOrderTrail;
                sr.enabled = false;

                _pool[i] = new TrailParticle
                {
                    Renderer = sr,
                    Active = false
                };
            }
        }

        public void SpawnTrailWisp(Vector3 footPosition, Vector2 moveDirection)
        {
            EnsurePoolInitialized();
            Vector2 dir = moveDirection.sqrMagnitude > 0.001f ? moveDirection.normalized : Vector2.right;

            ref var slot = ref _pool[_nextSlot];
            _nextSlot = (_nextSlot + 1) % PoolSize;

            slot.Origin = new Vector3(footPosition.x - dir.x * 0.22f, footPosition.y - 0.14f - dir.y * 0.12f, 0f);
            slot.Drift = new Vector2(-dir.x * 0.32f, 0.16f - dir.y * 0.14f);
            slot.Age = 0f;
            slot.Active = true;

            if (slot.Renderer != null)
            {
                slot.Renderer.enabled = true;
                slot.Renderer.transform.position = Quantize(slot.Origin);
                slot.Renderer.flipX = dir.x < 0f;
                slot.Renderer.color = new Color(1f, 1f, 1f, 0.72f);
            }
        }

        public void ClearAllParticles()
        {
            if (_pool == null)
            {
                return;
            }

            for (int i = 0; i < _pool.Length; i++)
            {
                _pool[i].Active = false;
                _pool[i].Age = 0f;
                if (_pool[i].Renderer != null)
                {
                    _pool[i].Renderer.enabled = false;
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (Application.isPlaying)
            {
                PollLeaderAndCombatState(dt);
                SampleLeaderStep(_cachedLeader);
            }

            AdvanceParticles(dt);
        }

        private void PollLeaderAndCombatState(float dt)
        {
            _pollTimer -= dt;
            if (_pollTimer > 0f)
            {
                return;
            }

            _pollTimer = 0.25f;
            if (_cachedLeader == null || !_cachedLeader.gameObject.activeInHierarchy)
            {
                _cachedLeader = FindFirstObjectByType<PartyMovement2D>();
                _hasLastLeaderPos = false;
                _accumulatedDistance = 0f;
            }

            if (_cachedLeader == null)
            {
                _combatPaused = false;
                return;
            }

            var trial = _cachedLeader.GetComponent<TrialFlowController>();
            bool directBattleActive = trial != null
                && trial.DirectCombatStarted
                && !trial.DirectCombatComplete;

            if (directBattleActive && !_combatPaused)
            {
                ClearAllParticles();
            }

            _combatPaused = directBattleActive;
        }

        private void SampleLeaderStep(PartyMovement2D mover)
        {
            // The movement component lives on the fixed trial root. Only its
            // configured body belongs to the on-screen hero.
            GameObject actor = mover != null && mover.isActiveAndEnabled ? mover.LeaderVisualActor : null;
            Transform visual = actor != null && actor.activeInHierarchy ? actor.transform : null;
            if (visual != _sampledVisualActor)
            {
                _sampledVisualActor = visual;
                _hasLastLeaderPos = false;
                _accumulatedDistance = 0f;
                ClearAllParticles();
            }
            if (_combatPaused || visual == null)
            {
                _hasLastLeaderPos = false;
                _accumulatedDistance = 0f;
                return;
            }

            Vector3 current = visual.position;
            if (!_hasLastLeaderPos)
            {
                _lastLeaderPos = current;
                _hasLastLeaderPos = true;
                return;
            }

            Vector3 delta = current - _lastLeaderPos;
            float dist = delta.magnitude;
            _lastLeaderPos = current;
            if (dist > 2.5f)
            {
                _accumulatedDistance = 0f;
                ClearAllParticles();
                return;
            }
            if (dist <= 0.001f || float.IsNaN(dist))
                return;

            _accumulatedDistance += dist;
            if (_accumulatedDistance >= MinStepDistance)
            {
                _accumulatedDistance = 0f;
                SpawnTrailWisp(current, new Vector2(delta.x, delta.y));
            }
        }

        public void AdvanceParticles(float deltaTime)
        {
            if (_pool == null)
            {
                return;
            }

            float dt = Mathf.Max(0f, deltaTime);
            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].Active)
                {
                    continue;
                }

                _pool[i].Age += dt;
                float t = _pool[i].Age / WispLifetimeSeconds;
                if (t >= 1f)
                {
                    _pool[i].Active = false;
                    if (_pool[i].Renderer != null)
                    {
                        _pool[i].Renderer.enabled = false;
                    }
                    continue;
                }

                var sr = _pool[i].Renderer;
                if (sr == null)
                {
                    continue;
                }

                Vector3 pos = new Vector3(
                    _pool[i].Origin.x + _pool[i].Drift.x * t,
                    _pool[i].Origin.y + _pool[i].Drift.y * t,
                    0f);
                sr.transform.position = Quantize(pos);
                float scale = Mathf.Lerp(0.85f, 1.2f, t);
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.color = new Color(1f, 1f, 1f, (1f - t) * 0.72f);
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
