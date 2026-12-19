using System;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgWorldInteractOutcome
    {
        None = 0,
        RestedAtCamp = 1,
        TriggeredDangerEncounter = 2,
        AdvancedLandmarkQuest = 3
    }

    /// <summary>
    /// End-to-end playable world-map RPG world session wiring RpgMapExplorationHost,
    /// RpgMapMinimapHud, and RpgMapQuestJournalPanel together with
    /// one-click journal fast-travel, overview map toggle, unified interact
    /// dispatch, and zero-leak switching across all four world-map maps.
    /// </summary>
    public sealed class RpgMapPlayableSession : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private readonly Action<string> onPartyRecover;
        private readonly Action<string, string> onRewardGranted;
        private readonly int streamingRadiusChunks;
        private readonly Sprite[] overrideTileSlices;
        private readonly bool useEnglish;

        private RpgMapExplorationHost host;
        private RpgMapMinimapHud minimapHud;
        private RpgMapQuestJournalPanel journalPanel;
        private bool disposed;

        public RpgWorldMapId CurrentMapId => host != null ? host.Layout.MapId : RpgWorldMapId.EchoWell;
        public RpgMapExplorationHost Host => host;
        public RpgMapMinimapHud MinimapHud => minimapHud;
        public RpgMapQuestJournalPanel JournalPanel => journalPanel;
        public bool IsDisposed => disposed || host == null || host.IsDisposed;

        public RpgMapPlayableSession(
            Transform parent,
            RpgWorldMapId initialMapId,
            Func<string, int> getInt = null,
            Action<string, int> setInt = null,
            Action<string> onPartyRecover = null,
            Action<string, string> onRewardGranted = null,
            int streamingRadiusChunks = RpgExpandedWorldScale.DefaultStreamingRadiusChunks,
            Sprite[] overrideTileSlices = null,
            bool useEnglish = false)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.getInt = getInt;
            this.setInt = setInt;
            this.onPartyRecover = onPartyRecover;
            this.onRewardGranted = onRewardGranted;
            this.streamingRadiusChunks = streamingRadiusChunks;
            this.overrideTileSlices = overrideTileSlices;
            this.useEnglish = useEnglish;

            MountMap(initialMapId);
        }

        public bool SwitchMap(RpgWorldMapId targetMapId)
        {
            // Reject unsupported IDs before tearing down the active map.
            // Callers may pass serialized/stale IDs that are not valid enum members.
            if (IsDisposed || parent == null ||
                !Enum.IsDefined(typeof(RpgWorldMapId), targetMapId))
                return false;

            // Re-selecting the current map must preserve the player, streamed
            // chunks, journal state and active ORK bridge instead of resetting them.
            if (targetMapId == CurrentMapId)
                return true;

            TearDownActiveMap();
            MountMap(targetMapId);
            return true;
        }

        public bool StepMovement(Vector2 input, float deltaSeconds, bool sprinting = false)
        {
            if (IsDisposed || (journalPanel != null && journalPanel.IsVisible))
                return false;

            bool moved = host.StepMovement(input, deltaSeconds, sprinting);
            SyncHud();
            return moved;
        }

        public bool ToggleOverviewMap()
        {
            if (IsDisposed || minimapHud == null || minimapHud.IsDisposed)
                return false;
            return minimapHud.SetOverviewMode(!minimapHud.IsOverviewMode);
        }

        public bool ToggleJournal(RpgQuestJournalTab? tab = null)
        {
            if (IsDisposed || journalPanel == null || journalPanel.IsDisposed)
                return false;
            if (journalPanel.IsVisible && !tab.HasValue)
                return journalPanel.Hide();
            return journalPanel.Show(tab);
        }

        public RpgWorldInteractOutcome InteractNearby()
        {
            if (IsDisposed || (journalPanel != null && journalPanel.IsVisible))
                return RpgWorldInteractOutcome.None;

            if (host.TryRestAtNearbyCamp(out _))
            {
                SyncHud();
                return RpgWorldInteractOutcome.RestedAtCamp;
            }

            if (host.TryTriggerNearbyDangerEncounter(out _))
            {
                SyncHud();
                return RpgWorldInteractOutcome.TriggeredDangerEncounter;
            }

            if (host.TryInteractNearbyLandmarkQuest(1, out _))
            {
                SyncHud();
                return RpgWorldInteractOutcome.AdvancedLandmarkQuest;
            }

            return RpgWorldInteractOutcome.None;
        }

        public bool ResolveActiveDangerVictory(bool lockBreakAchieved,
            out RpgDangerZoneEncounterResult result)
        {
            result = default;
            if (IsDisposed)
                return false;
            bool ok = host.TryResolveActiveDangerVictory(lockBreakAchieved, out result);
            if (ok)
                SyncHud();
            return ok;
        }

        public void SyncHud()
        {
            if (IsDisposed)
                return;
            SyncMinimap();
            if (journalPanel != null && journalPanel.IsVisible)
                journalPanel.Refresh();
        }

        private void SyncMinimap()
        {
            string district = useEnglish
                ? host.CurrentDistrict?.DisplayNameEn ?? host.Layout.Spec.DisplayNameEn
                : host.CurrentDistrict?.DisplayNameZh ?? host.Layout.Spec.DisplayNameZh;
            minimapHud?.UpdatePlayerAndCompass(host.PlayerPosition, district);
        }

        private void MountMap(RpgWorldMapId mapId)
        {
            try
            {
                host = new RpgMapExplorationHost(
                    parent, mapId, getInt, setInt,
                    onPartyRecover, onRewardGranted,
                    streamingRadiusChunks, overrideTileSlices);

                minimapHud = new RpgMapMinimapHud(
                    parent,
                    host.Layout.Spec,
                    host.Layout.GetTileId,
                    host.Layout.UsesHarborPalette,
                    host.Tracker, useEnglish: useEnglish);

                journalPanel = new RpgMapQuestJournalPanel(
                    parent,
                    host.Tracker,
                    onFastTravelRequested: HandleJournalFastTravel,
                    // The journal refreshes its own rows after notifying us.
                    onTrackedQuestChanged: _ => SyncMinimap(), useEnglish: useEnglish);

                SyncHud();
            }
            catch
            {
                TearDownActiveMap();
                throw;
            }
        }

        private void HandleJournalFastTravel(string markerId, Vector2Int _)
        {
            if (IsDisposed)
                return;
            if (host.TryFastTravelToBeacon(markerId, out RpgFastTravelResult travelResult))
            {
                journalPanel?.Hide();
                SyncHud();
            }
        }

        private void TearDownActiveMap()
        {
            journalPanel?.Dispose();
            journalPanel = null;
            minimapHud?.Dispose();
            minimapHud = null;
            host?.Dispose();
            host = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            TearDownActiveMap();
        }
    }
}
