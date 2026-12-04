using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum FootstepSurfaceKind
    {
        SunlitStone,
        MoonlitSlate,
        TimberBridge,
        ShoreMist
    }

    /// <summary>
    /// Renders crisp, point-filtered 7x5 pixel footstep dust puffs behind the player's feet
    /// during overworld exploration, with surface-aware tints (sunlit stone, timber bridge,
    /// shore mist, moonlit slate). Completely non-blocking (no GraphicRaycaster, raycastTarget = false),
    /// fixed-pool zero-GC stepping, and auto-hides in combat or when no stage world is visible.
    /// </summary>
    public sealed class RpgFootstepDustFxDirector : MonoBehaviour
    {
        private const int OverlaySortingOrder = 14;
        private const int PoolCapacity = 16;
        private const float ContextPollInterval = 0.45f;
        private const float StrideDistanceThreshold = 0.52f;
        private const float TeleportDistanceThreshold = 4.0f;
        private const float FootWorldOffsetY = -0.32f;
        private const float PuffLifetimeSeconds = 0.42f;
        private const float PuffRiseSpeedPx = 18f;
        private const float PuffKickSpeedPx = 14f;
        private const float BaseWidthPx = 14f;
        private const float BaseHeightPx = 10f;

        private sealed class DustPuff
        {
            public RectTransform Rect;
            public RawImage Image;
            public Vector2 ScreenPos;
            public Vector2 Velocity;
            public Color BaseColor;
            public float Age;
            public float Duration;
            public bool Active;
        }

        private static RpgFootstepDustFxDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private Texture2D _puffTexture;
        private readonly List<DustPuff> _pool = new List<DustPuff>(PoolCapacity);

        private RpgStageWorld _activeWorld;
        private Transform _trackedFocus;
        private Vector3 _lastFocusWorldPos;
        private bool _hasLastFocusPos;
        private float _accumulatedStride;
        private float _pollTimer;
        private int _nextPoolIndex;
        private int _strideParity;

        public static RpgFootstepDustFxDirector Instance => _instance;
        public Canvas OverlayCanvas => _canvas;
        public Texture2D PuffTexture => _puffTexture;
        public int PoolSize => _pool.Count;
        public bool IsOverlayVisible => _canvasRoot != null && _canvasRoot.activeSelf;

        public int ActivePuffCount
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

            _puffTexture = BuildPixelDustPuffTexture();

            _canvasRoot = new GameObject("FootstepDustFxCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = OverlaySortingOrder;
            _canvas.overrideSorting = true;

            _pool.Clear();
            for (int i = 0; i < PoolCapacity; i++)
            {
                var puffGo = new GameObject("FootstepDustPuff_" + i, typeof(RectTransform), typeof(RawImage));
                puffGo.transform.SetParent(_canvasRoot.transform, false);

                var rect = puffGo.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(BaseWidthPx, BaseHeightPx);
                rect.anchoredPosition = Vector2.zero;

                var img = puffGo.GetComponent<RawImage>();
                img.texture = _puffTexture;
                img.color = Color.clear;
                img.raycastTarget = false;
                puffGo.SetActive(false);

                _pool.Add(new DustPuff
                {
                    Rect = rect,
                    Image = img,
                    Active = false
                });
            }

            _canvasRoot.SetActive(false);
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

                if (visibleWorld == null || world.WorldCamera.depth >= visibleWorld.WorldCamera.depth)
                {
                    visibleWorld = world;
                }
            }

            if (visibleWorld == null || IsBattleActive())
            {
                _activeWorld = null;
                _trackedFocus = null;
                _hasLastFocusPos = false;
                _accumulatedStride = 0f;
                ClearActivePuffs();
                return;
            }

            if (_activeWorld != visibleWorld || _trackedFocus != visibleWorld.CameraFocus)
            {
                _activeWorld = visibleWorld;
                _trackedFocus = visibleWorld.CameraFocus;
                _hasLastFocusPos = false;
                _accumulatedStride = 0f;
            }
        }

        public void StepWorldTracking(float deltaTime)
        {
            if (_activeWorld == null || _activeWorld.IsDisposed || _trackedFocus == null ||
                _activeWorld.WorldCamera == null || !_activeWorld.WorldCamera.isActiveAndEnabled)
            {
                return;
            }

            Vector3 currentPos = _trackedFocus.position;
            if (!IsFinite(currentPos))
            {
                return;
            }

            if (!_hasLastFocusPos)
            {
                _lastFocusWorldPos = currentPos;
                _hasLastFocusPos = true;
                return;
            }

            Vector3 delta = currentPos - _lastFocusWorldPos;
            delta.z = 0f;
            float dist = delta.magnitude;
            _lastFocusWorldPos = currentPos;

            if (dist <= 0.0001f)
            {
                return;
            }

            if (dist >= TeleportDistanceThreshold)
            {
                _accumulatedStride = 0f;
                return;
            }

            _accumulatedStride += dist;
            if (_accumulatedStride < StrideDistanceThreshold)
            {
                return;
            }

            _accumulatedStride -= StrideDistanceThreshold;
            Vector2 moveDir = new Vector2(delta.x, delta.y).normalized;
            Vector3 footWorldPos = currentPos + new Vector3(-moveDir.x * 0.14f, FootWorldOffsetY, 0f);
            Vector3 screenPos = _activeWorld.WorldCamera.WorldToScreenPoint(footWorldPos);
            if (!IsFinite(screenPos) || screenPos.z < 0f)
            {
                return;
            }

            FootstepSurfaceKind surface = SampleWorldSurface(_activeWorld, footWorldPos);
            EmitPuffAtScreenPosition(new Vector2(screenPos.x, screenPos.y), moveDir, surface);
        }

        public void EmitPuffAtScreenPosition(Vector2 screenPos, Vector2 moveDir, FootstepSurfaceKind surface)
        {
            if (!IsFinite(screenPos))
            {
                return;
            }

            EnsureVisualsBuilt();
            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            Vector2 safeDir = IsFinite(moveDir) && moveDir.sqrMagnitude > 0.0001f
                ? moveDir.normalized
                : Vector2.right;

            DustPuff puff = _pool[_nextPoolIndex];
            _nextPoolIndex = (_nextPoolIndex + 1) % _pool.Count;

            float sideSign = (_strideParity++ & 1) == 0 ? 1f : -1f;
            Vector2 jitter = new Vector2(sideSign * 2f, -1f);

            puff.ScreenPos = new Vector2(Mathf.Round(screenPos.x + jitter.x), Mathf.Round(screenPos.y + jitter.y));
            puff.Velocity = new Vector2(
                -safeDir.x * PuffKickSpeedPx + sideSign * 4f,
                PuffRiseSpeedPx - safeDir.y * (PuffKickSpeedPx * 0.35f));
            puff.BaseColor = ResolveSurfaceTint(surface);
            puff.Age = 0f;
            puff.Duration = PuffLifetimeSeconds;
            puff.Active = true;

            puff.Rect.anchoredPosition = puff.ScreenPos;
            puff.Rect.sizeDelta = new Vector2(BaseWidthPx, BaseHeightPx);
            Color startColor = puff.BaseColor;
            startColor.a = 0.72f;
            puff.Image.color = startColor;
            puff.Image.gameObject.SetActive(true);
        }

        public void StepPuffs(float deltaTime)
        {
            if (_canvasRoot == null || _pool.Count == 0)
            {
                return;
            }

            float dt = Mathf.Max(0f, SanitizeFinite(deltaTime, 0f));
            bool anyActive = false;

            for (int i = 0; i < _pool.Count; i++)
            {
                DustPuff puff = _pool[i];
                if (!puff.Active)
                {
                    continue;
                }

                puff.Age += dt;
                if (puff.Age >= puff.Duration)
                {
                    puff.Active = false;
                    puff.Image.color = Color.clear;
                    puff.Image.gameObject.SetActive(false);
                    continue;
                }

                anyActive = true;
                float t = Mathf.Clamp01(puff.Age / puff.Duration);
                float drag = 1f - 0.55f * t;
                puff.ScreenPos += puff.Velocity * (dt * drag);

                float scale = 1f + 0.45f * t;
                float alpha = (1f - t) * (1f - t) * 0.72f;

                puff.Rect.anchoredPosition = new Vector2(Mathf.Round(puff.ScreenPos.x), Mathf.Round(puff.ScreenPos.y));
                puff.Rect.sizeDelta = new Vector2(Mathf.Round(BaseWidthPx * scale), Mathf.Round(BaseHeightPx * scale));

                Color c = puff.BaseColor;
                c.a = alpha;
                puff.Image.color = c;
            }

            if (!anyActive && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void ClearActivePuffs()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                DustPuff puff = _pool[i];
                puff.Active = false;
                if (puff.Image != null)
                {
                    puff.Image.color = Color.clear;
                    puff.Image.gameObject.SetActive(false);
                }
            }

            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void CleanupVisuals()
        {
            _activeWorld = null;
            _trackedFocus = null;
            _hasLastFocusPos = false;
            _accumulatedStride = 0f;
            _pool.Clear();

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
            }

            if (_puffTexture != null)
            {
                DestroySafe(_puffTexture);
                _puffTexture = null;
            }
        }

        public static FootstepSurfaceKind ResolveSurfaceKind(bool isBridge, bool nearWater, bool isNightOrCamp)
        {
            if (isBridge)
            {
                return FootstepSurfaceKind.TimberBridge;
            }

            if (nearWater)
            {
                return FootstepSurfaceKind.ShoreMist;
            }

            return isNightOrCamp ? FootstepSurfaceKind.MoonlitSlate : FootstepSurfaceKind.SunlitStone;
        }

        public static Color ResolveSurfaceTint(FootstepSurfaceKind surface)
        {
            switch (surface)
            {
                case FootstepSurfaceKind.TimberBridge:
                    return new Color(0.84f, 0.76f, 0.62f, 1f);

                case FootstepSurfaceKind.ShoreMist:
                    return new Color(0.84f, 0.93f, 0.98f, 1f);

                case FootstepSurfaceKind.MoonlitSlate:
                    return new Color(0.76f, 0.82f, 0.90f, 1f);

                default:
                    return new Color(0.95f, 0.90f, 0.78f, 1f);
            }
        }

        private static FootstepSurfaceKind SampleWorldSurface(RpgStageWorld world, Vector3 footWorldPos)
        {
            bool isNightOrCamp = world is OldGuardCampWorld ||
                                 (world is LinchaoSquareWorld town && town.TimeOfDay == LinchaoTimeOfDay.Night);

            if (world.WorldRoot == null || world.Map == null)
            {
                return ResolveSurfaceKind(false, false, isNightOrCamp);
            }

            Vector3 local = world.WorldRoot.InverseTransformPoint(footWorldPos);
            int x = Mathf.FloorToInt(local.x);
            int y = Mathf.FloorToInt(local.y);

            bool isBridge = world.Map.IsBridge(x, y);
            bool nearWater = !isBridge && (
                world.Map.IsWater(x, y) ||
                world.Map.IsWater(x + 1, y) ||
                world.Map.IsWater(x - 1, y) ||
                world.Map.IsWater(x, y + 1) ||
                world.Map.IsWater(x, y - 1));

            return ResolveSurfaceKind(isBridge, nearWater, isNightOrCamp);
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

        private static Texture2D BuildPixelDustPuffTexture()
        {
            const int width = 7;
            const int height = 5;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgFootstepDust_PixelPuff"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color soft = new Color(1f, 1f, 1f, 0.55f);
            Color core = new Color(1f, 1f, 1f, 1f);

            // 7x5 rounded pixel cloud silhouette (bottom-to-top rows).
            tex.SetPixels(new[]
            {
                clear, soft,  core,  core,  core,  soft,  clear,
                soft,  core,  core,  core,  core,  core,  soft,
                soft,  core,  core,  core,  core,  core,  soft,
                clear, soft,  core,  core,  core,  soft,  clear,
                clear, clear, soft,  soft,  soft,  clear, clear
            });
            tex.Apply(false, false);
            return tex;
        }

        private static bool IsFinite(Vector2 value)
        {
            return !(float.IsNaN(value.x) || float.IsInfinity(value.x) ||
                     float.IsNaN(value.y) || float.IsInfinity(value.y));
        }

        private static bool IsFinite(Vector3 value)
        {
            return !(float.IsNaN(value.x) || float.IsInfinity(value.x) ||
                     float.IsNaN(value.y) || float.IsInfinity(value.y) ||
                     float.IsNaN(value.z) || float.IsInfinity(value.z));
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
