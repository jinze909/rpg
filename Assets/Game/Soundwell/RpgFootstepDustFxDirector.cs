using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum FootstepSurfaceKind
    {
        WarmStone,
        WeatheredTimber,
        DampHarborMist
    }

    /// <summary>
    /// Spawns crisp 3-frame point-filtered pixel dust puffs behind the player's heels
    /// during exploration walking and sharp direction reversals (inspired by Celeste / Sea of Stars).
    /// Surface-aware tinting (cobblestone, weathered timber bridge, damp night harbor),
    /// completely non-blocking (no GraphicRaycaster, raycastTarget = false), and hides in combat.
    /// </summary>
    public sealed class RpgFootstepDustFxDirector : MonoBehaviour
    {
        private const int DustSortingOrder = 14;
        private const int PuffPoolSize = 14;
        private const float ContextPollInterval = 0.40f;
        private const float StrideStepWorldUnits = 0.55f;
        private const float MaxStepJumpWorldUnits = 2.50f;
        private const float MinMoveEpsilon = 0.0025f;
        private const float PuffLifetimeSeconds = 0.36f;
        private const float PuffDisplaySizePx = 18f;
        private const float HeelOffsetYWorld = -0.22f;
        private const float HeelTrailWorld = 0.14f;

        private sealed class DustPuff
        {
            public RectTransform Rect;
            public RawImage Image;
            public bool Active;
            public bool UseWorldSpace;
            public Vector3 WorldPos;
            public Vector2 ScreenPos;
            public Vector2 Velocity;
            public float Age;
            public float Lifetime;
            public float BaseScale;
            public float BaseAlpha;
            public Color Tint;
        }

        private static RpgFootstepDustFxDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private Texture2D[] _frameTextures;
        private readonly List<DustPuff> _pool = new List<DustPuff>(PuffPoolSize);

        private RpgStageWorld _activeWorld;
        private Transform _trackedFocus;
        private Vector2 _lastFocusPos;
        private Vector2 _lastMoveDir;
        private bool _hasLastFocusPos;
        private float _strideAccum;
        private float _pollTimer;
        private int _nextPoolIndex;
        private int _emittedCount;

        public static RpgFootstepDustFxDirector Instance => _instance;
        public Canvas DustCanvas => _canvas;
        public int PoolCount => _pool.Count;
        public int ActivePuffCount => CountActivePuffs();
        public int EmittedCount => _emittedCount;
        public Texture2D[] FrameTextures => _frameTextures;
        public bool IsWorldTrackingActive => _activeWorld != null && !_activeWorld.IsDisposed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgFootstepDustFxDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgFootstepDustFxDirector>();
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
            CleanupVisuals();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _pollTimer -= dt;
            if (_pollTimer <= 0f)
            {
                _pollTimer = ContextPollInterval;
                RefreshActiveWorld();
            }

            StepWorldTracking(dt);
            StepPuffs(dt);
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _frameTextures = new[]
            {
                BuildDustFrameTexture(0),
                BuildDustFrameTexture(1),
                BuildDustFrameTexture(2)
            };

            _canvasRoot = new GameObject("FootstepDustFxCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = DustSortingOrder;
            _canvas.overrideSorting = true;

            _pool.Clear();
            for (int i = 0; i < PuffPoolSize; i++)
            {
                var go = new GameObject("FootstepDustPuff_" + i, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(_canvasRoot.transform, false);

                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(PuffDisplaySizePx, PuffDisplaySizePx);

                var img = go.GetComponent<RawImage>();
                img.texture = _frameTextures[0];
                img.color = Color.white;
                img.raycastTarget = false;
                go.SetActive(false);

                _pool.Add(new DustPuff
                {
                    Rect = rect,
                    Image = img,
                    Active = false
                });
            }
        }

        public void RefreshActiveWorld()
        {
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

            if (visibleWorld == null || IsBattleActive())
            {
                _activeWorld = null;
                _trackedFocus = null;
                _hasLastFocusPos = false;
                _strideAccum = 0f;
                HideAllPuffs();
                return;
            }

            if (_activeWorld != visibleWorld)
            {
                _activeWorld = visibleWorld;
                _trackedFocus = visibleWorld.CameraFocus;
                _hasLastFocusPos = false;
                _strideAccum = 0f;
            }
            else if (_trackedFocus == null)
            {
                _trackedFocus = visibleWorld.CameraFocus;
            }
        }

        public void StepWorldTracking(float deltaTime)
        {
            if (_activeWorld == null || _activeWorld.IsDisposed || _trackedFocus == null)
            {
                return;
            }

            Vector3 worldPos = _trackedFocus.position;
            if (!IsFinite(worldPos))
            {
                return;
            }

            Vector2 current = new Vector2(worldPos.x, worldPos.y);
            if (!_hasLastFocusPos)
            {
                _lastFocusPos = current;
                _hasLastFocusPos = true;
                return;
            }

            Vector2 delta = current - _lastFocusPos;
            float dist = delta.magnitude;
            _lastFocusPos = current;

            if (dist <= MinMoveEpsilon)
            {
                return;
            }

            if (dist > MaxStepJumpWorldUnits)
            {
                _strideAccum = 0f;
                _lastMoveDir = Vector2.zero;
                return;
            }

            Vector2 moveDir = delta / dist;
            bool sharpTurn = _lastMoveDir.sqrMagnitude > 0.25f && Vector2.Dot(_lastMoveDir, moveDir) < -0.35f;
            _lastMoveDir = moveDir;
            _strideAccum += dist;

            if (_strideAccum >= StrideStepWorldUnits || (sharpTurn && _strideAccum >= StrideStepWorldUnits * 0.35f))
            {
                _strideAccum = 0f;
                FootstepSurfaceKind surface = ResolveSurfaceAtWorldPos(_activeWorld, worldPos);
                Vector3 spawnWorld = new Vector3(
                    worldPos.x - moveDir.x * HeelTrailWorld,
                    worldPos.y - moveDir.y * HeelTrailWorld + HeelOffsetYWorld,
                    worldPos.z);
                EmitWorldPuff(spawnWorld, moveDir, surface, sharpTurn ? 1.18f : 1.0f);
            }
        }

        public void EmitPuffAtScreenPosition(
            Vector2 screenPos,
            Vector2 moveDir,
            FootstepSurfaceKind surface,
            float scaleMultiplier = 1f)
        {
            if (!IsFinite(screenPos))
            {
                return;
            }

            EnsureVisualsBuilt();
            DustPuff puff = AcquirePuff();
            Vector2 dir = IsFinite(moveDir) && moveDir.sqrMagnitude > 0.0001f
                ? moveDir.normalized
                : Vector2.right;

            puff.Active = true;
            puff.UseWorldSpace = false;
            puff.ScreenPos = screenPos;
            puff.Velocity = new Vector2(-dir.x * 18f, 16f + (_emittedCount % 3) * 4f);
            puff.Age = 0f;
            puff.Lifetime = PuffLifetimeSeconds;
            puff.BaseScale = Mathf.Clamp(SanitizeFinite(scaleMultiplier, 1f), 0.7f, 1.5f);
            puff.BaseAlpha = 0.78f;
            puff.Tint = ResolveSurfaceTint(surface);

            ApplyPuffVisual(puff, Vector2.zero, false);
            if (!puff.Image.gameObject.activeSelf)
            {
                puff.Image.gameObject.SetActive(true);
            }

            _emittedCount++;
        }

        public void StepPuffs(float deltaTime)
        {
            if (_canvasRoot == null || _pool.Count == 0)
            {
                return;
            }

            float dt = Mathf.Max(0f, SanitizeFinite(deltaTime, 0f));
            Vector2 screenSize = new Vector2(Screen.width, Screen.height);

            for (int i = 0; i < _pool.Count; i++)
            {
                DustPuff puff = _pool[i];
                if (!puff.Active)
                {
                    continue;
                }

                puff.Age += dt;
                if (puff.Age >= puff.Lifetime)
                {
                    puff.Active = false;
                    if (puff.Image.gameObject.activeSelf)
                    {
                        puff.Image.gameObject.SetActive(false);
                    }

                    continue;
                }

                if (puff.UseWorldSpace)
                {
                    if (_activeWorld == null || _activeWorld.IsDisposed || _activeWorld.WorldCamera == null)
                    {
                        puff.Active = false;
                        puff.Image.gameObject.SetActive(false);
                        continue;
                    }

                    puff.WorldPos += new Vector3(puff.Velocity.x * dt, puff.Velocity.y * dt, 0f);
                    Vector3 projected = _activeWorld.WorldCamera.WorldToScreenPoint(puff.WorldPos);
                    if (projected.z < 0f || !IsFinite(projected))
                    {
                        puff.Image.gameObject.SetActive(false);
                        continue;
                    }

                    ApplyPuffVisual(puff, new Vector2(projected.x, projected.y), true, screenSize);
                }
                else
                {
                    puff.ScreenPos += puff.Velocity * dt;
                    ApplyPuffVisual(puff, puff.ScreenPos, screenSize.x > 0f && screenSize.y > 0f, screenSize);
                }
            }
        }

        public static FootstepSurfaceKind ResolveSurfaceKind(bool isBridge, bool isNightOrDusk, bool isWaterAdjacent)
        {
            if (isBridge)
            {
                return FootstepSurfaceKind.WeatheredTimber;
            }

            if (isNightOrDusk || isWaterAdjacent)
            {
                return FootstepSurfaceKind.DampHarborMist;
            }

            return FootstepSurfaceKind.WarmStone;
        }

        public static Color ResolveSurfaceTint(FootstepSurfaceKind surface)
        {
            switch (surface)
            {
                case FootstepSurfaceKind.WeatheredTimber:
                    return new Color(0.88f, 0.79f, 0.63f, 1f);
                case FootstepSurfaceKind.DampHarborMist:
                    return new Color(0.78f, 0.86f, 0.92f, 1f);
                default:
                    return new Color(0.93f, 0.88f, 0.77f, 1f);
            }
        }

        public static int ResolveFrameIndex(float normalizedAge)
        {
            float t = Mathf.Clamp01(SanitizeFinite(normalizedAge, 0f));
            if (t < 0.30f)
            {
                return 0;
            }

            if (t < 0.68f)
            {
                return 1;
            }

            return 2;
        }

        public void HideAllPuffs()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                _pool[i].Active = false;
                if (_pool[i].Image != null && _pool[i].Image.gameObject.activeSelf)
                {
                    _pool[i].Image.gameObject.SetActive(false);
                }
            }
        }

        public void CleanupVisuals()
        {
            _activeWorld = null;
            _trackedFocus = null;
            _hasLastFocusPos = false;
            _strideAccum = 0f;
            _pool.Clear();

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
            }

            if (_frameTextures != null)
            {
                for (int i = 0; i < _frameTextures.Length; i++)
                {
                    if (_frameTextures[i] != null)
                    {
                        DestroySafe(_frameTextures[i]);
                    }
                }

                _frameTextures = null;
            }
        }

        private void EmitWorldPuff(
            Vector3 worldPos,
            Vector2 moveDir,
            FootstepSurfaceKind surface,
            float scaleMultiplier)
        {
            if (_activeWorld == null || _activeWorld.WorldCamera == null)
            {
                return;
            }

            EnsureVisualsBuilt();
            DustPuff puff = AcquirePuff();

            puff.Active = true;
            puff.UseWorldSpace = true;
            puff.WorldPos = worldPos;
            puff.Velocity = new Vector2(-moveDir.x * 0.42f, 0.36f + (_emittedCount % 3) * 0.08f);
            puff.Age = 0f;
            puff.Lifetime = PuffLifetimeSeconds;
            puff.BaseScale = Mathf.Clamp(SanitizeFinite(scaleMultiplier, 1f), 0.7f, 1.5f);
            puff.BaseAlpha = 0.78f;
            puff.Tint = ResolveSurfaceTint(surface);

            Vector3 projected = _activeWorld.WorldCamera.WorldToScreenPoint(puff.WorldPos);
            Vector2 screenSize = new Vector2(Screen.width, Screen.height);
            ApplyPuffVisual(puff, new Vector2(projected.x, projected.y), screenSize.x > 0f && screenSize.y > 0f, screenSize);
            if (!puff.Image.gameObject.activeSelf)
            {
                puff.Image.gameObject.SetActive(true);
            }

            _emittedCount++;
        }

        private DustPuff AcquirePuff()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                int idx = (_nextPoolIndex + i) % _pool.Count;
                if (!_pool[idx].Active)
                {
                    _nextPoolIndex = (idx + 1) % _pool.Count;
                    return _pool[idx];
                }
            }

            DustPuff recycled = _pool[_nextPoolIndex];
            _nextPoolIndex = (_nextPoolIndex + 1) % _pool.Count;
            return recycled;
        }

        private void ApplyPuffVisual(
            DustPuff puff,
            Vector2 pos,
            bool clampToScreen,
            Vector2 screenSize = default)
        {
            float t = Mathf.Clamp01(puff.Lifetime > 0f ? puff.Age / puff.Lifetime : 1f);
            int frameIndex = ResolveFrameIndex(t);
            puff.Image.texture = _frameTextures[frameIndex];

            float size = Mathf.Round(PuffDisplaySizePx * puff.BaseScale * (0.85f + 0.35f * t));
            puff.Rect.sizeDelta = new Vector2(size, size);

            Vector2 finalPos = puff.UseWorldSpace ? pos : puff.ScreenPos;
            if (clampToScreen && screenSize.x > 0f && screenSize.y > 0f)
            {
                float half = size * 0.5f;
                finalPos.x = Mathf.Clamp(Mathf.Round(finalPos.x), half, Mathf.Max(half, screenSize.x - half));
                finalPos.y = Mathf.Clamp(Mathf.Round(finalPos.y), half, Mathf.Max(half, screenSize.y - half));
            }
            else
            {
                finalPos = new Vector2(Mathf.Round(finalPos.x), Mathf.Round(finalPos.y));
            }

            puff.Rect.anchoredPosition = finalPos;

            float fade = 1f - t * t;
            Color c = puff.Tint;
            c.a = puff.BaseAlpha * fade;
            puff.Image.color = c;
        }

        private static FootstepSurfaceKind ResolveSurfaceAtWorldPos(RpgStageWorld world, Vector3 worldPos)
        {
            bool isBridge = false;
            bool isWaterAdjacent = false;
            if (world != null && world.WorldRoot != null && world.Map != null)
            {
                Vector3 local = world.WorldRoot.InverseTransformPoint(worldPos);
                int x = Mathf.FloorToInt(local.x);
                int y = Mathf.FloorToInt(local.y);
                isBridge = world.Map.IsBridge(x, y);
                isWaterAdjacent = world.Map.IsWater(x, y) ||
                                  world.Map.IsWater(x + 1, y) ||
                                  world.Map.IsWater(x - 1, y) ||
                                  world.Map.IsWater(x, y - 1);
            }

            bool isNightOrDusk = world is LinchaoSquareWorld town && town.TimeOfDay != LinchaoTimeOfDay.Day;
            return ResolveSurfaceKind(isBridge, isNightOrDusk, isWaterAdjacent);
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

        private int CountActivePuffs()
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

        private static Texture2D BuildDustFrameTexture(int frameIndex)
        {
            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgFootstepDust_Frame_" + frameIndex
            };

            string[] mask;
            switch (frameIndex)
            {
                case 0:
                    mask = new[]
                    {
                        ".......",
                        ".......",
                        "..#.#..",
                        "..###..",
                        "..###..",
                        "...#...",
                        "......."
                    };
                    break;
                case 1:
                    mask = new[]
                    {
                        ".......",
                        "..###..",
                        ".##o##.",
                        ".#ooo#.",
                        ".##o##.",
                        "..###..",
                        "......."
                    };
                    break;
                default:
                    mask = new[]
                    {
                        "..#.#..",
                        ".#...#.",
                        "#.....#",
                        "..o.o..",
                        ".#...#.",
                        "..#.#..",
                        "......."
                    };
                    break;
            }

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.62f);
            Color core = new Color(1f, 1f, 1f, 1.00f);

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = mask[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char ch = row[x];
                    pixels[y * size + x] = ch == 'o' ? core : (ch == '#' ? soft : clear);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static bool IsFinite(Vector2 v)
        {
            return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsInfinity(v.x) || float.IsInfinity(v.y));
        }

        private static bool IsFinite(Vector3 v)
        {
            return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
                     float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
        }

        private static float SanitizeFinite(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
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
