using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Drop-in Unity MonoBehaviour scene driver for RpgMapGrandRuntimeFacade.
    /// Bridges Play Mode input, bounded orthographic camera follow, HUD toast/status
    /// readouts, 4-map switching, and deterministic OnDestroy() native-asset cleanup.
    /// </summary>
    public sealed class RpgMapRuntimeDriver : MonoBehaviour
    {
        public const int MaxRecentToasts = 8;

        [SerializeField] private RpgWorldMapId initialMapId = RpgWorldMapId.EchoWell;
        [SerializeField] private int streamingRadiusChunks = RpgExpandedWorldScale.DefaultStreamingRadiusChunks;
        [SerializeField] private float interactRadiusTiles = 6f;
        [SerializeField] private bool autoInitializeOnStart;
        [SerializeField] private Camera followCamera;

        private readonly Dictionary<string, int> _fallbackStore = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _recentToasts = new List<string>();
        private RpgMapGrandRuntimeFacade _facade;
        private bool _ownsWorldInputContext;
        private RpgLiveQuestWaypointBeaconOverhaul _trackedQuestBeacon;

        public RpgMapGrandRuntimeFacade Facade => _facade;
        public bool IsInitialized => _facade != null && !_facade.IsDisposed;
        // A menu router owns the frame loop when present; standalone drivers still poll input.
        public bool AutomaticFrameUpdates { get; set; } = true;
        public IReadOnlyList<string> RecentToasts => _recentToasts;
        public float LastToastTime { get; private set; } = float.NegativeInfinity;
        public string LastEnvironmentCaptionZh { get; private set; } = string.Empty;
        public string LastNearestWaypointReadoutZh { get; private set; } = string.Empty;

        public Camera FollowCamera
        {
            get => followCamera;
            set => followCamera = value;
        }

        private void Start()
        {
            if (autoInitializeOnStart && !IsInitialized)
            {
                Initialize();
            }
        }

        public void Initialize(
            RpgWorldMapId? overrideMap = null,
            Func<string, int> getInt = null,
            Action<string, int> setInt = null,
            Action<string> onPartyRecover = null,
            Action<string, string> onRewardGranted = null,
            Sprite[] overrideTileSlices = null)
        {
            RpgWorldMapId targetMap = overrideMap ?? initialMapId;
            // Validate before tearing down the live session, just as map
            // switching does. A stale serialized map cannot destroy play state.
            if (!Enum.IsDefined(typeof(RpgWorldMapId), targetMap))
            {
                throw new ArgumentOutOfRangeException(nameof(overrideMap), targetMap, "Unknown map id.");
            }

            Shutdown();
            Func<string, int> read = getInt ?? (k => _fallbackStore.TryGetValue(k, out int v) ? v : 0);
            Action<string, int> write = setInt ?? ((k, v) => _fallbackStore[k] = v);

            _facade = new RpgMapGrandRuntimeFacade(
                transform,
                targetMap,
                read,
                write,
                onPartyRecover,
                onRewardGranted,
                RecordToast,
                Math.Max(1, streamingRadiusChunks),
                overrideTileSlices);

            SyncCameraToPlayer();
            RefreshWaypointReadout();
        }

        private void Update()
        {
            if (!AutomaticFrameUpdates || !IsInitialized)
            {
                return;
            }

            // Only a standalone driver (no menu router) owns world input.
            // Acquire it on its first live frame, not in Initialize: a router
            // disables AutomaticFrameUpdates right after construction.
            if (!_ownsWorldInputContext)
            {
                RpgInputAdapter.SetWorldMapContext();
                _ownsWorldInputContext = true;
            }

            // Standalone driver input comes from the project action asset
            // (World context, same as RpgMapPlayModeController): J opens the
            // journal (World/ModalQuestJournal) and M the overview map
            // (World/ModalWorldAtlas), keeping the former default keys.
            RpgMapInputFrame frame = RpgInputAdapter.ReadWorldMap();
            TickFrame(frame.Move, Time.deltaTime, frame.Sprint, frame.InteractPressed,
                frame.RequestedModalToggle == RpgMapModalKind.QuestJournal,
                frame.RequestedModalToggle == RpgMapModalKind.WorldAtlas);
        }

        public RpgMapEffectiveExplorationModifiers TickFrame(
            Vector2 moveInput,
            float deltaSeconds,
            bool sprinting = false,
            bool interactPressed = false,
            bool toggleJournalPressed = false,
            bool toggleOverviewPressed = false)
        {
            if (!IsInitialized)
            {
                return default;
            }

            if (toggleJournalPressed)
            {
                _facade.Session.ToggleJournal();
            }

            if (toggleOverviewPressed)
            {
                _facade.Session.ToggleOverviewMap();
            }

            if (interactPressed)
            {
                _facade.TryInteractUnified(Mathf.Max(1f, interactRadiusTiles), out _, out _);
            }

            RpgMapEffectiveExplorationModifiers mods = _facade.StepFrame(moveInput, deltaSeconds, sprinting);
            LastEnvironmentCaptionZh = mods.CombinedStatusCaptionZh ?? string.Empty;

            SyncCameraToPlayer();
            RefreshWaypointReadout();
            return mods;
        }

        public bool SwitchMap(RpgWorldMapId targetMapId)
        {
            if (!IsInitialized)
            {
                return false;
            }

            bool ok = _facade.SwitchMap(targetMapId);
            if (ok)
            {
                SyncCameraToPlayer();
                RefreshWaypointReadout();
            }

            return ok;
        }

        internal bool TryRestorePlayerPosition(Vector2 position)
        {
            if (!IsInitialized || !_facade.Session.Host.TryPlaceAtWalkablePosition(position))
                return false;

            SyncAfterExternalPositionChange();
            return true;
        }

        // Position changes from menu actions must refresh immediately even
        // while the modal router suppresses normal world-frame progression.
        internal void SyncAfterExternalPositionChange()
        {
            if (!IsInitialized)
                return;

            _facade.Session.SyncHud();
            SyncCameraToPlayer();
            RefreshWaypointReadout();
        }

        public void Shutdown()
        {
            if (_ownsWorldInputContext)
            {
                _ownsWorldInputContext = false;
                RpgInputAdapter.ReleaseWorldMapContext();
            }

            if (_trackedQuestBeacon != null)
            {
                _trackedQuestBeacon.ClearWaypoint();
                if (Application.isPlaying) Destroy(_trackedQuestBeacon.gameObject);
                else DestroyImmediate(_trackedQuestBeacon.gameObject);
                _trackedQuestBeacon = null;
            }

            if (_facade != null)
            {
                _facade.Dispose();
                _facade = null;
            }

            _recentToasts.Clear();
            LastToastTime = float.NegativeInfinity;
            LastEnvironmentCaptionZh = string.Empty;
            LastNearestWaypointReadoutZh = string.Empty;
        }

        private void OnDestroy()
        {
            Shutdown();
        }

        private void RecordToast(string title, string body)
        {
            // Toasts are the Chinese channel; the join reads the zh-Hans table.
            string entry = string.IsNullOrEmpty(body) ? (title ?? string.Empty)
                : string.Format(RpgUiLocalization.Get("map.runtime.toast.entry", RpgUiLocalization.Chinese), title, body);
            _recentToasts.Add(entry);
            LastToastTime = Time.unscaledTime;
            while (_recentToasts.Count > MaxRecentToasts)
            {
                _recentToasts.RemoveAt(0);
            }
        }

        private void SyncCameraToPlayer()
        {
            if (followCamera == null || !IsInitialized)
            {
                return;
            }

            RpgMapLayout layout = _facade.Session.Host.Layout;
            Vector2 pos = _facade.Session.Host.PlayerPosition;
            if (float.IsNaN(pos.x) || float.IsInfinity(pos.x) ||
                float.IsNaN(pos.y) || float.IsInfinity(pos.y))
            {
                return;
            }

            float clampedX = Mathf.Clamp(pos.x, 0f, layout.Width);
            float clampedY = Mathf.Clamp(pos.y, 0f, layout.Height);
            Vector3 camPos = followCamera.transform.position;
            followCamera.transform.position = new Vector3(clampedX, clampedY, camPos.z);
        }

        private void RefreshWaypointReadout()
        {
            if (!IsInitialized)
            {
                LastNearestWaypointReadoutZh = string.Empty;
                return;
            }

            List<RpgMapWaypointGuidance> top = _facade.GetTopNearbyWaypoints(1);
            LastNearestWaypointReadoutZh = top.Count > 0 ? top[0].HudReadoutZh : string.Empty;
            SyncTrackedQuestBeacon();
        }

        private void SyncTrackedQuestBeacon()
        {
            var host = _facade.Session.Host;
            string tracked = host.Tracker.TrackedQuestId;
            // The HUD can still display nearby suggestions. In-world light
            // is reserved for an explicitly tracked live quest, never a
            // suggested nearest landmark, completed task or distant spoiler.
            if (string.IsNullOrEmpty(tracked) ||
                !host.Tracker.TryGetWayfindingReading(host.PlayerPosition, out var reading) ||
                reading.TargetId != tracked || reading.DistanceTiles > 12f)
            {
                if (_trackedQuestBeacon != null)
                    _trackedQuestBeacon.ClearWaypoint();
                return;
            }

            Vector3 origin = new Vector3(reading.TargetTile.x + 0.5f, reading.TargetTile.y + 0.5f, 0f);
            if (_trackedQuestBeacon == null)
                _trackedQuestBeacon = RpgLiveQuestWaypointBeaconOverhaul.CreateForWorld(transform);
            if (!_trackedQuestBeacon.HasActiveWaypoint || _trackedQuestBeacon.WaypointPosition != origin)
                _trackedQuestBeacon.SetWaypointTarget(origin);
        }
    }
}
