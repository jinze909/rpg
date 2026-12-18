using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Single-entry scene bootstrapper uniting RpgMapRuntimeDriver,
    /// RpgMapStatusOverlayHud, and RpgMapSaveSnapshotSerializer into one
    /// zero-leak Play Mode lifecycle with live HUD sync and checksum-verified save/load.
    /// </summary>
    public sealed class RpgMapSceneBootstrapper : IDisposable
    {
        private readonly GameObject _hostObject;
        private readonly bool _ownsHostObject;
        private readonly Dictionary<string, int> _intStore = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly RpgMapRuntimeDriver _driver;
        private readonly RpgMapStatusOverlayHud _statusHud;
        private bool _disposed;

        public RpgMapRuntimeDriver Driver => _driver;
        public RpgMapStatusOverlayHud StatusHud => _statusHud;
        public IReadOnlyDictionary<string, int> Store => _intStore;
        // Session-only revision for HUD snapshots, not a persisted save field.
        internal ulong SaveRestoreRevision { get; private set; }
        public bool IsDisposed => _disposed || _driver == null || !_driver.IsInitialized;

        // Victory rewards use the same authoritative store as inventory and saves.
        internal void WriteWorldRewardFact(string key, int value)
        {
            if (RpgMapEnrichedContentAuditor.IsSafeWorldKey(key))
            {
                _intStore[key] = value;
            }
        }

        // Camp purchases and reputation must share the world wallet and save snapshot.
        internal RpgMapCampHavenService CreateCampHavenService()
        {
            return new RpgMapCampHavenService(
                k => _intStore.TryGetValue(k, out int v) ? v : 0,
                (k, v) => _intStore[k] = v);
        }

        // Expedition claim flags and their wallet rewards belong to the same save state.
        internal RpgMapExpeditionMilestoneService CreateExpeditionMilestoneService(
            Action<RpgMapExpeditionMilestoneDef> onMilestoneUnlocked)
        {
            return new RpgMapExpeditionMilestoneService(
                k => _intStore.TryGetValue(k, out int v) ? v : 0,
                (k, v) => _intStore[k] = v,
                onMilestoneUnlocked);
        }

        // Field supply consumption must share persisted supply counts with camp purchases and saves.
        internal RpgMapFieldSupplyUseService CreateFieldSupplyUseService(
            Action<string, int> onPartyHealPercent = null)
        {
            return new RpgMapFieldSupplyUseService(
                k => _intStore.TryGetValue(k, out int v) ? v : 0,
                (k, v) => _intStore[k] = v,
                onPartyHealPercent);
        }

        public RpgMapSceneBootstrapper(
            GameObject hostObject = null,
            RpgWorldMapId initialMapId = RpgWorldMapId.EchoWell,
            Camera followCamera = null,
            Sprite[] overrideTileSlices = null)
        {
            _ownsHostObject = hostObject == null;
            _hostObject = hostObject != null ? hostObject : new GameObject("MapSceneBootstrapperRoot");

            _driver = _hostObject.GetComponent<RpgMapRuntimeDriver>();
            if (_driver == null)
            {
                _driver = _hostObject.AddComponent<RpgMapRuntimeDriver>();
            }

            _driver.FollowCamera = followCamera;
            _driver.Initialize(
                overrideMap: initialMapId,
                getInt: k => _intStore.TryGetValue(k, out int v) ? v : 0,
                setInt: (k, v) => _intStore[k] = v,
                overrideTileSlices: overrideTileSlices);

            _statusHud = new RpgMapStatusOverlayHud(_hostObject.transform);
            _statusHud.SyncFromDriver(_driver);
        }

        public RpgMapEffectiveExplorationModifiers StepFrame(
            Vector2 moveInput,
            float deltaSeconds,
            bool sprinting = false,
            bool interactPressed = false,
            bool toggleJournalPressed = false,
            bool toggleOverviewPressed = false)
        {
            if (IsDisposed)
            {
                return default;
            }

            RpgMapEffectiveExplorationModifiers mods = _driver.TickFrame(
                moveInput,
                deltaSeconds,
                sprinting,
                interactPressed,
                toggleJournalPressed,
                toggleOverviewPressed);
            _statusHud.SyncFromDriver(_driver);
            return mods;
        }

        public bool SwitchMap(RpgWorldMapId targetMapId)
        {
            if (IsDisposed)
            {
                return false;
            }

            bool ok = _driver.SwitchMap(targetMapId);
            if (ok)
            {
                _statusHud.SyncFromDriver(_driver);
            }

            return ok;
        }

        public string ExportSaveJson()
        {
            if (IsDisposed)
            {
                return string.Empty;
            }

            RpgMapGrandRuntimeFacade facade = _driver.Facade;
            RpgMapSaveSnapshot snapshot = RpgMapSaveSnapshotSerializer.Capture(
                facade.CurrentMapId,
                facade.Session.Host.PlayerPosition,
                _intStore,
                facade.Atmosphere);
            return RpgMapSaveSnapshotSerializer.Serialize(snapshot);
        }

        public bool TryImportSaveJson(string json, out string error)
        {
            error = string.Empty;
            if (IsDisposed)
            {
                error = "Bootstrapper is disposed.";
                return false;
            }

            if (!RpgMapSaveSnapshotSerializer.TryDeserialize(
                json, out RpgMapSaveSnapshot snapshot, out error))
            {
                return false;
            }

            // Validate the saved location before mutating the live wallet or map.
            RpgWorldMapId targetMap = (RpgWorldMapId)snapshot.activeMapId;
            Vector2 savedPosition = new Vector2(snapshot.playerTileX, snapshot.playerTileY);
            RpgMapExplorationHost currentHost = _driver.Facade.Session.Host;
            bool sameMap = _driver.Facade.CurrentMapId == targetMap;
            RpgMapLayout targetLayout = sameMap
                ? currentHost.Layout : RpgMapLayout.Build(targetMap);
            if (!RpgMapExplorationHost.CanPlaceAtPosition(
                    targetLayout, savedPosition, sameMap && currentHost.IronGateOpen))
            {
                error = "Saved player position is outside the walkable map.";
                return false;
            }

            _intStore.Clear();
            RpgMapSaveSnapshotSerializer.ApplyToStore(
                snapshot,
                (k, v) => _intStore[k] = v,
                _driver.Facade.Atmosphere);

            if (!sameMap && !_driver.SwitchMap(targetMap))
            {
                error = "Unable to switch to the saved map.";
                return false;
            }

            // A same-map load retains its existing bridge. Reload its cached
            // discoveries, quest progress and completed encounters from the restored store.
            if (sameMap)
            {
                currentHost.Bridge.LoadState();
                _driver.Facade.DistrictTracker.ReloadVisitedChunks();
            }

            if (!_driver.TryRestorePlayerPosition(savedPosition))
            {
                error = "Unable to restore the saved player position.";
                return false;
            }

            // Reveal the restored player's actual neighborhood immediately,
            // including legacy saves that predate persisted fog coverage.
            RpgMapExplorationHost restoredHost = _driver.Facade.Session.Host;
            _driver.Facade.DistrictTracker.RecordPlayerTile(savedPosition,
                restoredHost.ChunkRenderer.StreamingRadiusChunks, out _);
            _driver.Facade.PropSpawner.RefreshActiveSprites();
            _statusHud.SyncFromDriver(_driver);
            SaveRestoreRevision++;
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _statusHud?.Dispose();
            if (_driver != null)
            {
                _driver.Shutdown();
            }

            if (_ownsHostObject && _hostObject != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_hostObject);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_hostObject);
                }
            }
        }
    }
}
