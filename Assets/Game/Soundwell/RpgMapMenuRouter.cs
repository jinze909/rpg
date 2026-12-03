using System;
using UnityEngine;

namespace Rpg.Soundwell
{
    public enum RpgMapModalKind : byte
    {
        None = 0,
        QuestJournal = 1,
        WorldAtlas = 2,
        CampMerchant = 3,
        Bestiary = 4,
        FastTravelBeacons = 5,
        CartographyReputation = 6,
        SaveSlots = 7,
        FieldRumorAndLore = 8,
        ExpeditionMilestones = 9,
        CacheAndShortcut = 10,
        ExpeditionDigest = 11,
        BountyBoard = 12,
        ExpeditionReadiness = 13,
        DangerTacticalBrief = 14,
        WorldGazetteer = 15,
        TravelItinerary = 16
    }

    /// <summary>
    /// Mutually-exclusive 16-panel modal UI router uniting QuestJournal, WorldAtlas,
    /// CampMerchant, Bestiary, FastTravelBeacons, CartographyReputation, SaveSlots,
    /// FieldRumorAndLore, ExpeditionMilestones, CacheAndShortcut, ExpeditionDigest,
    /// BountyBoard, ExpeditionReadiness, DangerTacticalBrief, WorldGazetteer, and
    /// TravelItinerary panels on top of RpgMapSceneBootstrapper. Guarantees at
    /// most one modal is visible at a time and suppresses movement/world interaction
    /// while any modal is open.
    /// </summary>
    public sealed class RpgMapMenuRouter : IDisposable
    {
        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly RpgMapWorldAtlasHudPanel _atlasPanel;
        private readonly RpgMapCampMerchantHudPanel _merchantPanel;
        private readonly RpgMapBestiaryHudPanel _bestiaryPanel;
        private readonly RpgMapFastTravelBeaconHudPanel _beaconWarpPanel;
        private readonly RpgMapCartographyReputationHudPanel _cartographyPanel;
        private readonly RpgMapSaveSlotHudPanel _saveSlotPanel;
        private readonly RpgMapFieldRumorAndLoreHudPanel _rumorLorePanel;
        private readonly RpgMapExpeditionMilestonesHudPanel _milestonesPanel;
        private readonly RpgMapCacheAndShortcutHudPanel _cacheShortcutPanel;
        private readonly RpgMapExpeditionDigestHudPanel _expeditionDigestPanel;
        private readonly RpgMapBountyBoardHudPanel _bountyBoardPanel;
        private readonly RpgMapExpeditionReadinessHudPanel _readinessPanel;
        private readonly RpgMapDangerTacticalBriefHudPanel _dangerBriefPanel;
        private readonly RpgMapWorldGazetteerHudPanel _gazetteerPanel;
        private readonly RpgMapTravelItineraryHudPanel _itineraryPanel;
        private readonly bool _previousAutomaticFrameUpdates;
        private bool _disposed;

        public RpgMapSceneBootstrapper Bootstrapper => _bootstrapper;
        public RpgMapWorldAtlasHudPanel AtlasPanel => _atlasPanel;
        public RpgMapCampMerchantHudPanel MerchantPanel => _merchantPanel;
        public RpgMapBestiaryHudPanel BestiaryPanel => _bestiaryPanel;
        public RpgMapFastTravelBeaconHudPanel BeaconWarpPanel => _beaconWarpPanel;
        public RpgMapCartographyReputationHudPanel CartographyPanel => _cartographyPanel;
        public RpgMapSaveSlotHudPanel SaveSlotPanel => _saveSlotPanel;
        public RpgMapFieldRumorAndLoreHudPanel RumorLorePanel => _rumorLorePanel;
        public RpgMapExpeditionMilestonesHudPanel MilestonesPanel => _milestonesPanel;
        public RpgMapCacheAndShortcutHudPanel CacheShortcutPanel => _cacheShortcutPanel;
        public RpgMapExpeditionDigestHudPanel ExpeditionDigestPanel => _expeditionDigestPanel;
        public RpgMapBountyBoardHudPanel BountyBoardPanel => _bountyBoardPanel;
        public RpgMapExpeditionReadinessHudPanel ReadinessPanel => _readinessPanel;
        public RpgMapDangerTacticalBriefHudPanel DangerBriefPanel => _dangerBriefPanel;
        public RpgMapWorldGazetteerHudPanel GazetteerPanel => _gazetteerPanel;
        public RpgMapTravelItineraryHudPanel ItineraryPanel => _itineraryPanel;
        public bool IsDisposed => _disposed || _bootstrapper.IsDisposed;

        public RpgMapModalKind ActiveModal
        {
            get
            {
                if (IsDisposed)
                {
                    return RpgMapModalKind.None;
                }

                RpgMapQuestJournalPanel journal = _bootstrapper.Driver.Facade.Session.JournalPanel;
                if (journal != null && journal.IsVisible)
                {
                    return RpgMapModalKind.QuestJournal;
                }

                if (_atlasPanel != null && _atlasPanel.IsVisible)
                {
                    return RpgMapModalKind.WorldAtlas;
                }

                if (_merchantPanel != null && _merchantPanel.IsVisible)
                {
                    return RpgMapModalKind.CampMerchant;
                }

                if (_bestiaryPanel != null && _bestiaryPanel.IsVisible)
                {
                    return RpgMapModalKind.Bestiary;
                }

                if (_beaconWarpPanel != null && _beaconWarpPanel.IsVisible)
                {
                    return RpgMapModalKind.FastTravelBeacons;
                }

                if (_cartographyPanel != null && _cartographyPanel.IsVisible)
                {
                    return RpgMapModalKind.CartographyReputation;
                }

                if (_saveSlotPanel != null && _saveSlotPanel.IsVisible)
                {
                    return RpgMapModalKind.SaveSlots;
                }

                if (_rumorLorePanel != null && _rumorLorePanel.IsVisible)
                {
                    return RpgMapModalKind.FieldRumorAndLore;
                }

                if (_milestonesPanel != null && _milestonesPanel.IsVisible)
                {
                    return RpgMapModalKind.ExpeditionMilestones;
                }

                if (_cacheShortcutPanel != null && _cacheShortcutPanel.IsVisible)
                {
                    return RpgMapModalKind.CacheAndShortcut;
                }

                if (_expeditionDigestPanel != null && _expeditionDigestPanel.IsVisible)
                {
                    return RpgMapModalKind.ExpeditionDigest;
                }

                if (_bountyBoardPanel != null && _bountyBoardPanel.IsVisible)
                {
                    return RpgMapModalKind.BountyBoard;
                }

                if (_readinessPanel != null && _readinessPanel.IsVisible)
                {
                    return RpgMapModalKind.ExpeditionReadiness;
                }

                if (_dangerBriefPanel != null && _dangerBriefPanel.IsVisible)
                {
                    return RpgMapModalKind.DangerTacticalBrief;
                }

                if (_gazetteerPanel != null && _gazetteerPanel.IsVisible)
                {
                    return RpgMapModalKind.WorldGazetteer;
                }

                if (_itineraryPanel != null && _itineraryPanel.IsVisible)
                {
                    return RpgMapModalKind.TravelItinerary;
                }

                return RpgMapModalKind.None;
            }
        }

        public bool HasAnyModalOpen => ActiveModal != RpgMapModalKind.None;

        public RpgMapMenuRouter(
            Transform uiParent,
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapCampHavenService campHaven,
            RpgMapSaveSlotManager saveSlotManager = null)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            if (campHaven == null)
            {
                throw new ArgumentNullException(nameof(campHaven));
            }

            var resolvedSaveSlots = saveSlotManager ?? new RpgMapSaveSlotManager();
            _atlasPanel = new RpgMapWorldAtlasHudPanel(uiParent, _bootstrapper, campHaven, resolvedSaveSlots);
            _merchantPanel = new RpgMapCampMerchantHudPanel(uiParent, _bootstrapper, campHaven);
            _bestiaryPanel = new RpgMapBestiaryHudPanel(uiParent, _bootstrapper);
            _beaconWarpPanel = new RpgMapFastTravelBeaconHudPanel(uiParent, _bootstrapper);
            _cartographyPanel = new RpgMapCartographyReputationHudPanel(uiParent, _bootstrapper);
            _saveSlotPanel = new RpgMapSaveSlotHudPanel(uiParent, _bootstrapper, resolvedSaveSlots);
            _rumorLorePanel = new RpgMapFieldRumorAndLoreHudPanel(uiParent, _bootstrapper);
            _milestonesPanel = new RpgMapExpeditionMilestonesHudPanel(uiParent, _bootstrapper);
            _cacheShortcutPanel = new RpgMapCacheAndShortcutHudPanel(uiParent, _bootstrapper);
            _expeditionDigestPanel = new RpgMapExpeditionDigestHudPanel(uiParent, _bootstrapper);
            _bountyBoardPanel = new RpgMapBountyBoardHudPanel(uiParent, _bootstrapper);
            _readinessPanel = new RpgMapExpeditionReadinessHudPanel(uiParent, _bootstrapper);
            _dangerBriefPanel = new RpgMapDangerTacticalBriefHudPanel(uiParent, _bootstrapper);
            _gazetteerPanel = new RpgMapWorldGazetteerHudPanel(uiParent, _bootstrapper);
            _itineraryPanel = new RpgMapTravelItineraryHudPanel(uiParent, _bootstrapper);

            // The routed frame is the only frame allowed to advance the world while
            // menus exist; otherwise RuntimeDriver.Update bypasses the modal guard.
            _previousAutomaticFrameUpdates = _bootstrapper.Driver.AutomaticFrameUpdates;
            _bootstrapper.Driver.AutomaticFrameUpdates = false;
        }

        public bool OpenModal(RpgMapModalKind kind)
        {
            // Reject stale or corrupted serialized modal IDs before closing
            // the current panel; opening an unknown kind must be a no-op.
            if (IsDisposed || !Enum.IsDefined(typeof(RpgMapModalKind), kind))
            {
                return false;
            }

            if (!CanOpenModal(kind))
            {
                return false;
            }

            CloseAll();
            switch (kind)
            {
                case RpgMapModalKind.QuestJournal:
                    RpgMapQuestJournalPanel journal = _bootstrapper.Driver.Facade.Session.JournalPanel;
                    return journal != null && journal.Show();
                case RpgMapModalKind.WorldAtlas:
                    return _atlasPanel.Show();
                case RpgMapModalKind.CampMerchant:
                    return _merchantPanel.Show();
                case RpgMapModalKind.Bestiary:
                    return _bestiaryPanel.Show();
                case RpgMapModalKind.FastTravelBeacons:
                    return _beaconWarpPanel.Show();
                case RpgMapModalKind.CartographyReputation:
                    return _cartographyPanel.Show();
                case RpgMapModalKind.SaveSlots:
                    return _saveSlotPanel.Show();
                case RpgMapModalKind.FieldRumorAndLore:
                    return _rumorLorePanel.Show();
                case RpgMapModalKind.ExpeditionMilestones:
                    return _milestonesPanel.Show();
                case RpgMapModalKind.CacheAndShortcut:
                    return _cacheShortcutPanel.Show();
                case RpgMapModalKind.ExpeditionDigest:
                    return _expeditionDigestPanel.Show();
                case RpgMapModalKind.BountyBoard:
                    return _bountyBoardPanel.Show();
                case RpgMapModalKind.ExpeditionReadiness:
                    return _readinessPanel.Show();
                case RpgMapModalKind.DangerTacticalBrief:
                    return _dangerBriefPanel.Show();
                case RpgMapModalKind.WorldGazetteer:
                    return _gazetteerPanel.Show();
                case RpgMapModalKind.TravelItinerary:
                    return _itineraryPanel.Show();
                case RpgMapModalKind.None:
                default:
                    return true;
            }
        }

        // A retired target must not dismiss a still usable modal.
        private bool CanOpenModal(RpgMapModalKind kind)
        {
            switch (kind)
            {
                case RpgMapModalKind.None:
                    return true;
                case RpgMapModalKind.QuestJournal:
                    var journal = _bootstrapper.Driver.Facade.Session.JournalPanel;
                    return journal != null && !journal.IsDisposed;
                case RpgMapModalKind.WorldAtlas:
                    return _atlasPanel != null && !_atlasPanel.IsDisposed;
                case RpgMapModalKind.CampMerchant:
                    return _merchantPanel != null && !_merchantPanel.IsDisposed;
                case RpgMapModalKind.Bestiary:
                    return _bestiaryPanel != null && !_bestiaryPanel.IsDisposed;
                case RpgMapModalKind.FastTravelBeacons:
                    return _beaconWarpPanel != null && !_beaconWarpPanel.IsDisposed;
                case RpgMapModalKind.CartographyReputation:
                    return _cartographyPanel != null && !_cartographyPanel.IsDisposed;
                case RpgMapModalKind.SaveSlots:
                    return _saveSlotPanel != null && !_saveSlotPanel.IsDisposed;
                case RpgMapModalKind.FieldRumorAndLore:
                    return _rumorLorePanel != null && !_rumorLorePanel.IsDisposed;
                case RpgMapModalKind.ExpeditionMilestones:
                    return _milestonesPanel != null && !_milestonesPanel.IsDisposed;
                case RpgMapModalKind.CacheAndShortcut:
                    return _cacheShortcutPanel != null && !_cacheShortcutPanel.IsDisposed;
                case RpgMapModalKind.ExpeditionDigest:
                    return _expeditionDigestPanel != null && !_expeditionDigestPanel.IsDisposed;
                case RpgMapModalKind.BountyBoard:
                    return _bountyBoardPanel != null && !_bountyBoardPanel.IsDisposed;
                case RpgMapModalKind.ExpeditionReadiness:
                    return _readinessPanel != null && !_readinessPanel.IsDisposed;
                case RpgMapModalKind.DangerTacticalBrief:
                    return _dangerBriefPanel != null && !_dangerBriefPanel.IsDisposed;
                case RpgMapModalKind.WorldGazetteer:
                    return _gazetteerPanel != null && !_gazetteerPanel.IsDisposed;
                case RpgMapModalKind.TravelItinerary:
                    return _itineraryPanel != null && !_itineraryPanel.IsDisposed;
                default:
                    return false;
            }
        }

        public bool ToggleModal(RpgMapModalKind kind)
        {
            if (IsDisposed || kind == RpgMapModalKind.None)
            {
                return false;
            }

            if (ActiveModal == kind)
            {
                CloseAll();
                return true;
            }

            return OpenModal(kind);
        }

        public void CloseAll()
        {
            if (IsDisposed)
            {
                return;
            }

            RpgMapQuestJournalPanel journal = _bootstrapper.Driver.Facade.Session.JournalPanel;
            if (journal != null && journal.IsVisible)
            {
                journal.Hide();
            }

            if (_atlasPanel != null && _atlasPanel.IsVisible)
            {
                _atlasPanel.Hide();
            }

            if (_merchantPanel != null && _merchantPanel.IsVisible)
            {
                _merchantPanel.Hide();
            }

            if (_bestiaryPanel != null && _bestiaryPanel.IsVisible)
            {
                _bestiaryPanel.Hide();
            }

            if (_beaconWarpPanel != null && _beaconWarpPanel.IsVisible)
            {
                _beaconWarpPanel.Hide();
            }

            if (_cartographyPanel != null && _cartographyPanel.IsVisible)
            {
                _cartographyPanel.Hide();
            }

            if (_saveSlotPanel != null && _saveSlotPanel.IsVisible)
            {
                _saveSlotPanel.Hide();
            }

            if (_rumorLorePanel != null && _rumorLorePanel.IsVisible)
            {
                _rumorLorePanel.Hide();
            }

            if (_milestonesPanel != null && _milestonesPanel.IsVisible)
            {
                _milestonesPanel.Hide();
            }

            if (_cacheShortcutPanel != null && _cacheShortcutPanel.IsVisible)
            {
                _cacheShortcutPanel.Hide();
            }

            if (_expeditionDigestPanel != null && _expeditionDigestPanel.IsVisible)
            {
                _expeditionDigestPanel.Hide();
            }

            if (_bountyBoardPanel != null && _bountyBoardPanel.IsVisible)
            {
                _bountyBoardPanel.Hide();
            }

            if (_readinessPanel != null && _readinessPanel.IsVisible)
            {
                _readinessPanel.Hide();
            }

            if (_dangerBriefPanel != null && _dangerBriefPanel.IsVisible)
            {
                _dangerBriefPanel.Hide();
            }

            if (_gazetteerPanel != null && _gazetteerPanel.IsVisible)
            {
                _gazetteerPanel.Hide();
            }

            if (_itineraryPanel != null && _itineraryPanel.IsVisible)
            {
                _itineraryPanel.Hide();
            }
        }

        public RpgMapEffectiveExplorationModifiers StepFrameWithModalGuard(
            Vector2 moveInput,
            float deltaSeconds,
            bool sprinting = false,
            bool interactPressed = false)
        {
            if (IsDisposed)
            {
                return default;
            }

            if (HasAnyModalOpen)
            {
                return _bootstrapper.StepFrame(Vector2.zero, 0f, false, false, false, false);
            }

            return _bootstrapper.StepFrame(moveInput, deltaSeconds, sprinting, interactPressed, false, false);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            // The scene owns the quest journal; unlike the other panels it
            // survives router disposal. Hide it before restoring world input.
            CloseAll();
            _disposed = true;
            _atlasPanel?.Dispose();
            _merchantPanel?.Dispose();
            _bestiaryPanel?.Dispose();
            _beaconWarpPanel?.Dispose();
            _cartographyPanel?.Dispose();
            _saveSlotPanel?.Dispose();
            _rumorLorePanel?.Dispose();
            _milestonesPanel?.Dispose();
            _cacheShortcutPanel?.Dispose();
            _expeditionDigestPanel?.Dispose();
            _bountyBoardPanel?.Dispose();
            _readinessPanel?.Dispose();
            _dangerBriefPanel?.Dispose();
            _gazetteerPanel?.Dispose();
            _itineraryPanel?.Dispose();
            if (_bootstrapper.Driver != null)
            {
                _bootstrapper.Driver.AutomaticFrameUpdates = _previousAutomaticFrameUpdates;
            }
        }
    }
}
