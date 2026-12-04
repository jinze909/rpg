using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Soundwell
{
    public enum FootstepRippleSurfaceKind
    {
        DryDust,
        WoodBoard,
        ShoreRipple
    }

    /// <summary>
    /// Renders crisp 16-PPU point-filtered pixel footstep dust puffs, timber bridge motes,
    /// and shoreline splash ripples behind moving exploration characters.
    /// Keeps all pooled world-space SpriteRenderers inside its own isolated root so actor
    /// and RpgStageWorld hierarchies are never mutated, and pauses cleanly during combat.
    /// </summary>
    public sealed class RpgFootstepDustAndRippleDirector : MonoBehaviour
    {
        public const int DefaultPoolCapacity = 24;
        private const float StrideDistance = 0.42f;
        private const float MaxStepJump = 3.0f;
        private const float ScanInterval = 0.5f;
        private const float FootOffsetY = -0.34f;
        private const float KickCooldownDuration = 0.24f;

        private sealed class WalkerEntry
        {
            public Transform Target;
            public Vector3 LastPosition;
            public Vector2 LastMoveDirection;
            public float AccumulatedDistance;
            public float KickCooldown;
            public int SortingOrder;
            public int StepParity;
            public bool Initialized;
        }

        private sealed class FootstepParticle
        {
            public GameObject Root;
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector3 Velocity;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public Color BaseColor;
            public float Age;
            public float Lifetime;
            public bool Active;
        }

        private static RpgFootstepDustAndRippleDirector _instance;

        private Transform _worldVisualsRoot;
        private Texture2D _dustPuffTexture;
        private Texture2D _rippleRingTexture;
        private Sprite _dustPuffSprite;
        private Sprite _rippleRingSprite;

        private readonly List<FootstepParticle> _pool = new List<FootstepParticle>(DefaultPoolCapacity);
        private readonly List<WalkerEntry> _walkers = new List<WalkerEntry>(8);
        private readonly HashSet<Transform> _registeredWalkers = new HashSet<Transform>();

        private RpgStageWorld _activeWorld;
        private int _nextPoolIndex;
        private float _scanTimer;

        public static RpgFootstepDustAndRippleDirector Instance => _instance;
        public Transform WorldVisualsRoot => _worldVisualsRoot;
        public Texture2D DustPuffTexture => _dustPuffTexture;
        public Texture2D RippleRingTexture => _rippleRingTexture;
        public int PoolCapacity => _pool.Count;
        public int TrackedWalkerCount => _walkers.Count;

        public int ActiveParticleCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _pool.Count; i++)
                {
                    if (_pool[i].Active)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgFootstepDustAndRippleDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgFootstepDustAndRippleDirector>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this && Application.isPlaying)
            {
                UnityEngine.Object.Destroy(gameObject);
                return;
            }

            if (Application.isPlaying)
            {
                _instance = this;
            }
        }

        private void OnDestroy()
        {
            CleanupAll();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _scanTimer -= dt;
            if (_scanTimer <= 0f)
            {
                _scanTimer = ScanInterval;
                ScanActiveWorldWalkers();
            }

            bool suppress = _activeWorld == null || IsBattleActive();
            if (suppress)
            {
                if (_worldVisualsRoot != null && _worldVisualsRoot.gameObject.activeSelf)
                {
                    _worldVisualsRoot.gameObject.SetActive(false);
                }

                return;
            }

            if (_worldVisualsRoot != null && !_worldVisualsRoot.gameObject.activeSelf)
            {
                _worldVisualsRoot.gameObject.SetActive(true);
            }

            StepWalkers(dt);
            StepParticles(dt);
        }

        public static FootstepRippleSurfaceKind ResolveSurfaceKind(RpgStageMap map, int cellX, int cellY)
        {
            if (map == null)
            {
                return FootstepRippleSurfaceKind.DryDust;
            }

            if (cellX < 0 || cellY < 0 || cellX >= map.Width || cellY >= map.Height)
            {
                return FootstepRippleSurfaceKind.DryDust;
            }

            if (map.IsBridge(cellX, cellY))
            {
                return FootstepRippleSurfaceKind.WoodBoard;
            }

            if (map.IsWater(cellX, cellY))
            {
                return FootstepRippleSurfaceKind.ShoreRipple;
            }

            if (IsOpenWaterCell(map, cellX - 1, cellY) ||
                IsOpenWaterCell(map, cellX + 1, cellY) ||
                IsOpenWaterCell(map, cellX, cellY - 1) ||
                IsOpenWaterCell(map, cellX, cellY + 1))
            {
                return FootstepRippleSurfaceKind.ShoreRipple;
            }

            return FootstepRippleSurfaceKind.DryDust;
        }

        private static bool IsOpenWaterCell(RpgStageMap map, int x, int y)
        {
            if (x < 0 || y < 0 || x >= map.Width || y >= map.Height)
            {
                return false;
            }

            return map.IsWater(x, y) && !map.IsBridge(x, y);
        }

        public void EnsureAssetsBuilt()
        {
            if (_worldVisualsRoot == null)
            {
                var container = new GameObject("FootstepDustAndRippleVisuals");
                container.transform.SetParent(transform, false);
                _worldVisualsRoot = container.transform;
            }

            if (_dustPuffTexture == null)
            {
                _dustPuffTexture = BuildDustPuffTexture();
                _dustPuffSprite = Sprite.Create(
                    _dustPuffTexture,
                    new Rect(0f, 0f, _dustPuffTexture.width, _dustPuffTexture.height),
                    new Vector2(0.5f, 0.5f),
                    16f);
            }

            if (_rippleRingTexture == null)
            {
                _rippleRingTexture = BuildRippleRingTexture();
                _rippleRingSprite = Sprite.Create(
                    _rippleRingTexture,
                    new Rect(0f, 0f, _rippleRingTexture.width, _rippleRingTexture.height),
                    new Vector2(0.5f, 0.5f),
                    16f);
            }

            if (_pool.Count == 0)
            {
                for (int i = 0; i < DefaultPoolCapacity; i++)
                {
                    var go = new GameObject("FootstepFx_" + i, typeof(SpriteRenderer));
                    go.transform.SetParent(_worldVisualsRoot, false);
                    go.SetActive(false);

                    var sr = go.GetComponent<SpriteRenderer>();
                    sr.sprite = _dustPuffSprite;
                    sr.sortingOrder = 1;

                    _pool.Add(new FootstepParticle
                    {
                        Root = go,
                        Transform = go.transform,
                        Renderer = sr,
                        Active = false
                    });
                }
            }
        }

        public bool RegisterWalker(Transform target, int sortingOrder = 2)
        {
            if (target == null || _registeredWalkers.Contains(target))
            {
                return false;
            }

            _registeredWalkers.Add(target);
            _walkers.Add(new WalkerEntry
            {
                Target = target,
                LastPosition = target.position,
                LastMoveDirection = Vector2.zero,
                AccumulatedDistance = 0f,
                KickCooldown = 0f,
                SortingOrder = sortingOrder,
                StepParity = 0,
                Initialized = true
            });
            return true;
        }

        public void EmitFootstep(
            Vector3 worldPosition,
            Vector2 moveDirection,
            FootstepRippleSurfaceKind surface,
            int sortingOrder = 2,
            bool isKickBurst = false)
        {
            EnsureAssetsBuilt();

            Vector3 safePos = new Vector3(
                SanitizeFinite(worldPosition.x, 0f),
                SanitizeFinite(worldPosition.y, 0f),
                SanitizeFinite(worldPosition.z, 0f));

            Vector2 safeDir = new Vector2(
                SanitizeFinite(moveDirection.x, 0f),
                SanitizeFinite(moveDirection.y, 0f));
            if (safeDir.sqrMagnitude > 0.0001f)
            {
                safeDir.Normalize();
            }

            FootstepParticle p = _pool[_nextPoolIndex];
            _nextPoolIndex = (_nextPoolIndex + 1) % _pool.Count;

            p.Age = 0f;
            p.Active = true;
            p.Transform.position = safePos;
            p.Renderer.sortingOrder = sortingOrder - 1;

            switch (surface)
            {
                case FootstepRippleSurfaceKind.ShoreRipple:
                    p.Renderer.sprite = _rippleRingSprite;
                    p.BaseColor = new Color(0.76f, 0.91f, 0.98f, 0.68f);
                    p.Velocity = Vector3.zero;
                    p.StartScale = new Vector3(0.45f, 0.45f, 1f);
                    p.EndScale = new Vector3(1.18f, 1.05f, 1f);
                    p.Lifetime = 0.48f;
                    break;

                case FootstepRippleSurfaceKind.WoodBoard:
                    p.Renderer.sprite = _dustPuffSprite;
                    p.BaseColor = new Color(0.84f, 0.74f, 0.56f, isKickBurst ? 0.62f : 0.46f);
                    p.Velocity = new Vector3(-safeDir.x * 0.35f, 0.24f - safeDir.y * 0.14f, 0f);
                    p.StartScale = isKickBurst ? new Vector3(0.68f, 0.62f, 1f) : new Vector3(0.52f, 0.48f, 1f);
                    p.EndScale = isKickBurst ? new Vector3(0.95f, 0.88f, 1f) : new Vector3(0.78f, 0.72f, 1f);
                    p.Lifetime = 0.32f;
                    break;

                default:
                    p.Renderer.sprite = _dustPuffSprite;
                    p.BaseColor = new Color(0.90f, 0.86f, 0.76f, isKickBurst ? 0.72f : 0.54f);
                    p.Velocity = new Vector3(
                        -safeDir.x * (isKickBurst ? 0.55f : 0.38f),
                        (isKickBurst ? 0.36f : 0.26f) - safeDir.y * 0.16f,
                        0f);
                    p.StartScale = isKickBurst ? new Vector3(0.82f, 0.72f, 1f) : new Vector3(0.62f, 0.56f, 1f);
                    p.EndScale = isKickBurst ? new Vector3(1.18f, 1.08f, 1f) : new Vector3(0.96f, 0.90f, 1f);
                    p.Lifetime = isKickBurst ? 0.42f : 0.36f;
                    break;
            }

            p.Transform.localScale = p.StartScale;
            p.Renderer.color = p.BaseColor;
            p.Root.SetActive(true);
        }

        public void StepWalkers(float deltaTime)
        {
            float dt = Mathf.Clamp(SanitizeFinite(deltaTime, 0f), 0f, 0.1f);

            for (int i = _walkers.Count - 1; i >= 0; i--)
            {
                WalkerEntry w = _walkers[i];
                if (w.Target == null)
                {
                    _walkers.RemoveAt(i);
                    continue;
                }

                if (!w.Target.gameObject.activeInHierarchy)
                {
                    w.LastPosition = w.Target.position;
                    w.AccumulatedDistance = 0f;
                    continue;
                }

                if (w.KickCooldown > 0f)
                {
                    w.KickCooldown = Mathf.Max(0f, w.KickCooldown - dt);
                }

                Vector3 currentPos = w.Target.position;
                if (!w.Initialized)
                {
                    w.LastPosition = currentPos;
                    w.Initialized = true;
                    continue;
                }

                Vector2 delta = new Vector2(currentPos.x - w.LastPosition.x, currentPos.y - w.LastPosition.y);
                float dist = delta.magnitude;
                w.LastPosition = currentPos;

                if (float.IsNaN(dist) || float.IsInfinity(dist) || dist > MaxStepJump)
                {
                    w.AccumulatedDistance = 0f;
                    w.LastMoveDirection = Vector2.zero;
                    continue;
                }

                if (dist < 0.001f)
                {
                    if (w.LastMoveDirection.sqrMagnitude > 0.01f)
                    {
                        w.LastMoveDirection = Vector2.zero;
                    }

                    continue;
                }

                Vector2 dir = delta / dist;
                bool isTurnOrStartKick = w.KickCooldown <= 0f &&
                    ((w.LastMoveDirection.sqrMagnitude < 0.01f && dist >= 0.05f) ||
                     (w.LastMoveDirection.sqrMagnitude > 0.01f && Vector2.Dot(w.LastMoveDirection, dir) < -0.35f));

                w.LastMoveDirection = dir;
                w.AccumulatedDistance += dist;

                if (isTurnOrStartKick)
                {
                    w.KickCooldown = KickCooldownDuration;
                    w.AccumulatedDistance = 0f;
                    EmitForWalker(w, currentPos, dir, true);
                    continue;
                }

                if (w.AccumulatedDistance >= StrideDistance)
                {
                    w.AccumulatedDistance -= StrideDistance;
                    EmitForWalker(w, currentPos, dir, false);
                }
            }
        }

        public void StepParticles(float deltaTime)
        {
            float dt = Mathf.Clamp(SanitizeFinite(deltaTime, 0f), 0f, 0.1f);
            for (int i = 0; i < _pool.Count; i++)
            {
                FootstepParticle p = _pool[i];
                if (!p.Active)
                {
                    continue;
                }

                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    p.Active = false;
                    if (p.Root != null)
                    {
                        p.Root.SetActive(false);
                    }

                    continue;
                }

                float t = Mathf.Clamp01(p.Age / p.Lifetime);
                float easeOut = 1f - (1f - t) * (1f - t);

                p.Transform.position += p.Velocity * (dt * (1f - t * 0.65f));
                p.Transform.localScale = Vector3.LerpUnclamped(p.StartScale, p.EndScale, easeOut);

                Color c = p.BaseColor;
                c.a = p.BaseColor.a * (1f - t * t);
                p.Renderer.color = c;
            }
        }

        public void CleanupAll()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i].Root != null)
                {
                    DestroySafe(_pool[i].Root);
                }
            }

            _pool.Clear();
            _walkers.Clear();
            _registeredWalkers.Clear();
            _activeWorld = null;
            _nextPoolIndex = 0;

            if (_worldVisualsRoot != null)
            {
                DestroySafe(_worldVisualsRoot.gameObject);
                _worldVisualsRoot = null;
            }

            DestroyAssetSafe(ref _dustPuffSprite);
            DestroyAssetSafe(ref _rippleRingSprite);
            DestroyAssetSafe(ref _dustPuffTexture);
            DestroyAssetSafe(ref _rippleRingTexture);
        }

        private void EmitForWalker(WalkerEntry walker, Vector3 worldPos, Vector2 dir, bool isKickBurst)
        {
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float side = (walker.StepParity % 2 == 0 ? 1f : -1f) * 0.06f;
            walker.StepParity++;

            Vector3 footPos = worldPos + new Vector3(perp.x * side, FootOffsetY + perp.y * side * 0.5f, 0f);
            FootstepRippleSurfaceKind surface = ResolveSurfaceAtWorldPosition(footPos);
            EmitFootstep(footPos, dir, surface, walker.SortingOrder, isKickBurst);
        }

        private FootstepRippleSurfaceKind ResolveSurfaceAtWorldPosition(Vector3 worldPos)
        {
            if (_activeWorld == null || _activeWorld.IsDisposed || _activeWorld.WorldRoot == null || _activeWorld.Map == null)
            {
                return FootstepRippleSurfaceKind.DryDust;
            }

            Vector3 local = _activeWorld.WorldRoot.InverseTransformPoint(worldPos);
            int cellX = Mathf.FloorToInt(local.x);
            int cellY = Mathf.FloorToInt(local.y);
            return ResolveSurfaceKind(_activeWorld.Map, cellX, cellY);
        }

        private void ScanActiveWorldWalkers()
        {
            _registeredWalkers.RemoveWhere(t => t == null);

            RpgStageWorld visibleWorld = null;
            foreach (var world in UnityEngine.Object.FindObjectsByType<RpgStageWorld>(FindObjectsSortMode.None))
            {
                if (!world.isActiveAndEnabled || world.IsDisposed || world.WorldRoot == null ||
                    !world.WorldRoot.gameObject.activeInHierarchy || world.WorldCamera == null ||
                    !world.WorldCamera.isActiveAndEnabled || world.WorldCamera.cullingMask == 0)
                {
                    continue;
                }

                if (visibleWorld == null || world.WorldCamera.depth > visibleWorld.WorldCamera.depth)
                {
                    visibleWorld = world;
                }
            }

            _activeWorld = visibleWorld;
            if (_activeWorld == null)
            {
                return;
            }

            if (_activeWorld.CameraFocus != null && _activeWorld.CameraFocus.gameObject.activeInHierarchy)
            {
                RegisterWalker(_activeWorld.CameraFocus, 2);
            }

            RegisterComponentsOfType<PartyMovement2D>();
            RegisterComponentsOfType<PartyFormationFollower>();
        }

        private void RegisterComponentsOfType<T>() where T : MonoBehaviour
        {
            foreach (var component in UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                if (!component.isActiveAndEnabled || !component.gameObject.activeInHierarchy)
                {
                    continue;
                }

                var sr = component.GetComponentInChildren<SpriteRenderer>();
                int sortingOrder = sr != null ? sr.sortingOrder : 2;
                RegisterWalker(component.transform, sortingOrder);
            }
        }

        private static bool IsBattleActive()
        {
            foreach (var encounter in UnityEngine.Object.FindObjectsByType<OrkRoleEncounter>(FindObjectsSortMode.None))
            {
                if (encounter.isActiveAndEnabled && encounter.IsActive)
                {
                    return true;
                }
            }

            foreach (var encounter in UnityEngine.Object.FindObjectsByType<WhitewaterDefenseEncounter>(FindObjectsSortMode.None))
            {
                if (!encounter.isActiveAndEnabled || !encounter.IsActive)
                {
                    continue;
                }

                var party = encounter.GetComponent<OrkPartyBridge>();
                if (party != null && party.BattleInProgress)
                {
                    return true;
                }
            }

            return false;
        }

        private static Texture2D BuildDustPuffTexture()
        {
            const int width = 9;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgFootstep_DustPuff"
            };

            string[] rows =
            {
                "..ooooo..",
                ".oOOOOOo.",
                "oOOCCCOOo",
                "oOCCCCCOo",
                "oOOCCCOOo",
                ".oOOOOOo.",
                "..ooooo.."
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color rim = new Color(0.84f, 0.80f, 0.72f, 0.55f);
            Color body = new Color(0.95f, 0.93f, 0.87f, 0.88f);
            Color core = new Color(1f, 0.99f, 0.95f, 1f);

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                string row = rows[height - 1 - y];
                for (int x = 0; x < width; x++)
                {
                    char c = row[x];
                    pixels[y * width + x] = c == 'C' ? core : (c == 'O' ? body : (c == 'o' ? rim : clear));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildRippleRingTexture()
        {
            const int width = 13;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgFootstep_ShoreRipple"
            };

            string[] rows =
            {
                "...ooooooo...",
                ".ooOOOOOOOoo.",
                "oOO.......OOo",
                "oO.........Oo",
                "oOO.......OOo",
                ".ooOOOOOOOoo.",
                "...ooooooo..."
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(0.82f, 0.94f, 1f, 0.55f);
            Color bright = new Color(1f, 1f, 1f, 1f);

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                string row = rows[height - 1 - y];
                for (int x = 0; x < width; x++)
                {
                    char c = row[x];
                    pixels[y * width + x] = c == 'O' ? bright : (c == 'o' ? soft : clear);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static float SanitizeFinite(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        }

        private static void DestroyAssetSafe<T>(ref T asset) where T : UnityEngine.Object
        {
            if (asset == null)
            {
                return;
            }

            DestroySafe(asset);
            asset = null;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
