using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Grand end-to-end runtime facade unifying the entire world-map RPG world stack:
    /// RpgMapPlayableSession (streaming host, minimap, journal, fast-travel),
    /// RpgMapWorldActivityDirector (caches, shortcuts, field NPCs, story spots,
    /// ambient micro-events, 24h weather), RpgMapPropVisualSpawner (chunk-culled
    /// 16-PPU sprites), RpgMapDistrictProgressTracker (15 districts & fog-of-war),
    /// RpgMapFieldBountyAndSupplyService, RpgMapThreatCodexService, and
    /// RpgMapWaypointNavigator.
    /// </summary>
    public sealed class RpgMapGrandRuntimeFacade : IDisposable
    {
        // Toast titles/bodies are the Chinese (*Zh) channel; they read the
        // zh-Hans Rpg UI table whatever the current UI language.
        private static string Zh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        private readonly Transform _parent;
        private readonly Func<string, int> _getInt;
        private readonly Action<string, int> _setInt;
        private readonly Action<string, string> _onToast;
        private readonly int _streamingRadiusChunks;

        private readonly RpgMapPlayableSession _session;
        private readonly RpgMapWeatherAndTimeOfDayService _atmosphere;
        private readonly RpgMapFieldBountyAndSupplyService _bountyAndSupply;
        private readonly RpgMapThreatCodexService _threatCodex;

        private RpgMapWorldActivityDirector _activityDirector;
        private RpgMapPropVisualSpawner _propSpawner;
        private RpgMapDistrictProgressTracker _districtTracker;
        private float _totalElapsedSeconds;
        private bool _disposed;

        public RpgWorldMapId CurrentMapId => _session.CurrentMapId;
        public RpgMapPlayableSession Session => _session;
        public RpgMapWorldActivityDirector ActivityDirector => _activityDirector;
        public RpgMapPropVisualSpawner PropSpawner => _propSpawner;
        public RpgMapDistrictProgressTracker DistrictTracker => _districtTracker;
        public RpgMapWeatherAndTimeOfDayService Atmosphere => _atmosphere;
        public RpgMapFieldBountyAndSupplyService BountyAndSupply => _bountyAndSupply;
        public RpgMapThreatCodexService ThreatCodex => _threatCodex;
        public bool IsDisposed => _disposed || _session.IsDisposed;

        public RpgMapGrandRuntimeFacade(
            Transform parent,
            RpgWorldMapId initialMapId,
            Func<string, int> getInt = null,
            Action<string, int> setInt = null,
            Action<string> onPartyRecover = null,
            Action<string, string> onRewardGranted = null,
            Action<string, string> onToast = null,
            int streamingRadiusChunks = RpgExpandedWorldScale.DefaultStreamingRadiusChunks,
            Sprite[] overrideTileSlices = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            _parent = parent;
            _getInt = getInt ?? (_ => 0);
            _setInt = setInt ?? ((_, __) => { });
            _onToast = onToast;
            _streamingRadiusChunks = Math.Max(1, streamingRadiusChunks);

            _atmosphere = new RpgMapWeatherAndTimeOfDayService();
            _bountyAndSupply = new RpgMapFieldBountyAndSupplyService(_getInt, _setInt);
            _threatCodex = new RpgMapThreatCodexService(
                _getInt,
                _setInt,
                dossier =>
                {
                    _bountyAndSupply.AddSaltSilver(dossier.Profile.CodexStudySilverBonus);
                    _onToast?.Invoke(string.Format(Zh("map.runtime.toast.codex_entry"), dossier.Profile.EnemyNameZh),
                        dossier.Profile.WeaknessHintZh);
                });

            _session = new RpgMapPlayableSession(
                parent,
                initialMapId,
                _getInt,
                _setInt,
                onPartyRecover,
                onRewardGranted,
                _streamingRadiusChunks,
                overrideTileSlices);

            MountPerMapSubsystems();
        }

        public RpgMapEffectiveExplorationModifiers StepFrame(
            Vector2 moveInput,
            float deltaSeconds,
            bool sprinting = false)
        {
            if (IsDisposed)
            {
                return default;
            }

            if (deltaSeconds > 0f && !float.IsNaN(deltaSeconds) && !float.IsInfinity(deltaSeconds))
            {
                _totalElapsedSeconds += deltaSeconds;
            }

            _session.StepMovement(moveInput, deltaSeconds, sprinting);
            Vector2 playerPos = _session.Host.PlayerPosition;

            _propSpawner.UpdateFocus(playerPos, _streamingRadiusChunks);
            if (_districtTracker.RecordPlayerTile(playerPos, _streamingRadiusChunks, out RpgMapDistrictDef entered))
            {
                _onToast?.Invoke(Zh("map.runtime.toast.district_entered"), entered.DisplayNameZh);
            }

            RpgMapEffectiveExplorationModifiers mods =
                _activityDirector.StepEnvironment(playerPos, deltaSeconds, _totalElapsedSeconds);

            ClaimProgressRewards();
            return mods;
        }

        public bool TryInteractUnified(
            float interactRadius,
            out RpgMapInteractionResult activityResult,
            out RpgWorldInteractOutcome sessionOutcome)
        {
            activityResult = RpgMapInteractionResult.None;
            sessionOutcome = RpgWorldInteractOutcome.None;

            // The quest journal is modal: neither nearby loot, shortcuts,
            // story discoveries nor NPC actions may fire behind its UI.
            // RpgMapPlayableSession already blocks movement and its own
            // interactions while the journal is visible; guard this higher-
            // priority activity path as well. Active combat must also block
            // looting, shortcut unlocks and NPC/story interactions.
            if (IsDisposed || _session.Host.Bridge.IsInDangerEncounter ||
                (_session.JournalPanel != null && _session.JournalPanel.IsVisible))
            {
                return false;
            }

            var interactionHost = _session.Host;
            Vector2 playerPos = interactionHost.PlayerPosition;
            if (_activityDirector.TryInteractPriority(playerPos, interactRadius, out activityResult))
            {
                if (activityResult.SaltSilverGranted > 0)
                {
                    int before = _bountyAndSupply.SaltSilverBalance;
                    _bountyAndSupply.AddSaltSilver(activityResult.SaltSilverGranted);
                    // A confirmed, newly credited cache is the only place to
                    // display this pickup. Never infer a reward from input or a toast.
                    if (activityResult.Kind == RpgMapInteractionKind.CacheLooted &&
                        activityResult.FirstTimeDiscovery && _bountyAndSupply.SaltSilverBalance > before &&
                        !IsDisposed && ReferenceEquals(_session.Host, interactionHost))
                    {
                        var mapRoot = interactionHost.ChunkRenderer.RootObject.transform;
                        var fx = RpgLiveLootPickupCoinSparkleOverhaul.Instance;
                        if (fx != null)
                            fx.TriggerMapSilverPickup(mapRoot, mapRoot.TransformPoint(playerPos));
                    }
                }

                _propSpawner.RefreshActiveSprites();
                _session.SyncHud();
                ClaimProgressRewards();
                return true;
            }

            sessionOutcome = _session.InteractNearby();
            if (sessionOutcome == RpgWorldInteractOutcome.RestedAtCamp)
            {
                _activityDirector.RestAtCampfire();
            }

            if (sessionOutcome != RpgWorldInteractOutcome.None)
            {
                ClaimProgressRewards();
                return true;
            }

            return false;
        }

        public bool SwitchMap(RpgWorldMapId targetMapId)
        {
            if (IsDisposed)
            {
                return false;
            }

            // The session validates map IDs and preserves the current map on
            // a rejected switch. Do not tear down our per-map services first:
            // an invalid ID would otherwise leave all of them null.
            if (targetMapId == CurrentMapId)
            {
                return true;
            }

            Transform departedRoot = _session.Host.ChunkRenderer.RootObject.transform;
            if (!_session.SwitchMap(targetMapId))
            {
                return false;
            }

            var effect = RpgLiveLootPickupCoinSparkleOverhaul.Instance;
            if (effect != null)
                effect.ClearMapPickup(departedRoot);
            TearDownPerMapSubsystems();
            MountPerMapSubsystems();
            return true;
        }

        internal string ReadEnvironmentCaption(bool chinese)
        {
            return IsDisposed ? string.Empty : _activityDirector.ReadEnvironmentCaption(
                _session.Host.PlayerPosition, _totalElapsedSeconds, chinese);
        }

        public RpgMapCompletionSummary GetCompletionSummary()
        {
            // A retired facade or session no longer owns a live map. Match the
            // other read paths' empty results without consulting torn-down state.
            if (IsDisposed)
                return default;

            return _districtTracker.ComputeCompletionSummary(
                _session.Host.Layout,
                _session.Host.Tracker,
                _activityDirector.CachesAndShortcuts);
        }

        public List<RpgMapWaypointGuidance> GetTopNearbyWaypoints(int maxResults = 5)
        {
            if (IsDisposed)
            {
                return new List<RpgMapWaypointGuidance>();
            }

            return RpgMapWaypointNavigator.FindTopNearbyPointsOfInterest(
                _session.Host.Layout,
                _session.Host.PlayerPosition,
                maxResults,
                _session.Host.Tracker,
                _activityDirector.CachesAndShortcuts,
                _getInt);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            var effect = RpgLiveLootPickupCoinSparkleOverhaul.Instance;
            if (effect != null && !_session.IsDisposed)
                effect.ClearMapPickup(_session.Host.ChunkRenderer.RootObject.transform);
            _disposed = true;
            TearDownPerMapSubsystems();
            _session.Dispose();
        }

        private void MountPerMapSubsystems()
        {
            RpgMapLayout layout = _session.Host.Layout;
            RpgMapExplorationTracker tracker = _session.Host.Tracker;

            _activityDirector = new RpgMapWorldActivityDirector(
                layout,
                tracker,
                _getInt,
                _setInt,
                _atmosphere,
                _onToast);

            _propSpawner = new RpgMapPropVisualSpawner(
                layout,
                _parent,
                _activityDirector.CachesAndShortcuts);

            _districtTracker = new RpgMapDistrictProgressTracker(
                layout.Spec,
                _getInt,
                _setInt,
                milestone =>
                {
                    _bountyAndSupply.AddSaltSilver(milestone.SaltSilverReward);
                    _onToast?.Invoke(milestone.TitleZh,
                        string.Format(Zh("map.runtime.toast.salt_silver_reward"), milestone.SaltSilverReward));
                });

            Vector2 playerPos = _session.Host.PlayerPosition;
            _propSpawner.UpdateFocus(playerPos, _streamingRadiusChunks);
            _districtTracker.RecordPlayerTile(playerPos, _streamingRadiusChunks, out _);
        }

        private void ClaimProgressRewards()
        {
            RpgMapCompletionSummary summary = GetCompletionSummary();
            _districtTracker.ClaimEligibleMilestones(summary.OverallCompletionPercent);
            _bountyAndSupply.ClaimCompletedBounties(summary);
        }

        private void TearDownPerMapSubsystems()
        {
            _propSpawner?.Dispose();
            _propSpawner = null;
            _activityDirector = null;
            _districtTracker = null;
        }
    }
}
