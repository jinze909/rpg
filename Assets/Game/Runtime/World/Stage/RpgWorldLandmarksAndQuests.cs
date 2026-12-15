using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgWorldMapId
    {
        EchoWell = 1,
        RedSaltHarbor = 2,
        WhitewaterCrossing = 3,
        MineCamp = 4
    }

    public enum RpgMapMarkerCategory
    {
        MainStory = 1,
        LandmarkQuest = 2,
        FastTravelBeacon = 3,
        CampAndSupply = 4,
        LoreArchive = 5,
        DangerZone = 6
    }

    public enum RpgLandmarkQuestKind
    {
        InspectClue = 1,
        ActivateBeacon = 2,
        SalvageSupply = 3,
        ClearHazard = 4,
        SurveyRoute = 5,
        WitnessEcho = 6
    }

    public enum RpgLandmarkQuestState
    {
        Available = 0,
        InProgress = 1,
        Completed = 2
    }

    public readonly struct RpgExpandedMapSpec
    {
        public RpgExpandedMapSpec(
            RpgWorldMapId mapId,
            string displayNameEn,
            string displayNameZh,
            int legacyWidth,
            int legacyHeight,
            int expandedWidth,
            int expandedHeight,
            int streamingRadiusChunks)
        {
            MapId = mapId;
            DisplayNameEn = displayNameEn;
            DisplayNameZh = displayNameZh;
            LegacyWidth = legacyWidth;
            LegacyHeight = legacyHeight;
            ExpandedWidth = expandedWidth;
            ExpandedHeight = expandedHeight;
            StreamingRadiusChunks = streamingRadiusChunks;
        }

        public RpgWorldMapId MapId { get; }
        public string DisplayNameEn { get; }
        public string DisplayNameZh { get; }
        public int LegacyWidth { get; }
        public int LegacyHeight { get; }
        public int ExpandedWidth { get; }
        public int ExpandedHeight { get; }
        public int StreamingRadiusChunks { get; }

        public long LegacyTileArea => (long)LegacyWidth * LegacyHeight;
        public long ExpandedTileArea => (long)ExpandedWidth * ExpandedHeight;
        public float AreaMultiplier => LegacyTileArea > 0
            ? (float)ExpandedTileArea / LegacyTileArea
            : 0f;

        public Bounds BuildExpandedCameraBounds()
        {
            return RpgWorldMapScale.BuildCameraBounds(ExpandedWidth, ExpandedHeight);
        }
    }

    /// <summary>
    /// world-map world-scale targets (~22.4x width x ~22.4x height) for all four
    /// playable RPG maps so exploration spans genuine multi-minute districts
    /// backed by camera-windowed chunk streaming and landmark wayfinding.
    /// </summary>
    public static class RpgExpandedWorldScale
    {
        public const int EchoWellWidth = 2144;
        public const int EchoWellHeight = 1344;

        public const int RedSaltHarborWidth = 3136;
        public const int RedSaltHarborHeight = 1888;

        public const int WhitewaterCrossingWidth = 1792;
        public const int WhitewaterCrossingHeight = 992;

        public const int MineCampWidth = 2144;
        public const int MineCampHeight = 1440;

        public const int DefaultStreamingRadiusChunks = 3;

        private static readonly RpgExpandedMapSpec[] Specs =
        {
            new RpgExpandedMapSpec(
                RpgWorldMapId.EchoWell, "Echo Well Caverns", "声井地下群",
                RpgWorldMapScale.EchoWellMinWidth, RpgWorldMapScale.EchoWellMinHeight,
                EchoWellWidth, EchoWellHeight, DefaultStreamingRadiusChunks),
            new RpgExpandedMapSpec(
                RpgWorldMapId.RedSaltHarbor, "Red Salt Outer Harbor", "赤盐外港大港区",
                RpgWorldMapScale.RedSaltHarborMinWidth, RpgWorldMapScale.RedSaltHarborMinHeight,
                RedSaltHarborWidth, RedSaltHarborHeight, DefaultStreamingRadiusChunks),
            new RpgExpandedMapSpec(
                RpgWorldMapId.WhitewaterCrossing, "Whitewater Crossing", "白水渡跨江战区",
                RpgWorldMapScale.WhitewaterCrossingMinWidth, RpgWorldMapScale.WhitewaterCrossingMinHeight,
                WhitewaterCrossingWidth, WhitewaterCrossingHeight, DefaultStreamingRadiusChunks),
            new RpgExpandedMapSpec(
                RpgWorldMapId.MineCamp, "Red Salt Mine Camp", "赤盐矿营与地下泵房",
                96, 64,
                MineCampWidth, MineCampHeight, DefaultStreamingRadiusChunks)
        };

        public static IReadOnlyList<RpgExpandedMapSpec> AllSpecs => Specs;

        public static RpgExpandedMapSpec GetSpec(RpgWorldMapId mapId)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                if (Specs[i].MapId == mapId)
                    return Specs[i];
            }
            throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "Unknown map id.");
        }
    }

    public readonly struct RpgMapLandmarkMarker
    {
        public RpgMapLandmarkMarker(
            string id,
            RpgWorldMapId mapId,
            string districtId,
            string titleEn,
            string titleZh,
            RpgMapMarkerCategory category,
            Vector2Int tile,
            float discoveryRadiusTiles,
            bool supportsFastTravel,
            string linkedQuestId = null)
        {
            Id = id;
            MapId = mapId;
            DistrictId = districtId;
            TitleEn = titleEn;
            TitleZh = titleZh;
            Category = category;
            Tile = tile;
            DiscoveryRadiusTiles = discoveryRadiusTiles;
            SupportsFastTravel = supportsFastTravel;
            LinkedQuestId = linkedQuestId ?? string.Empty;
        }

        public string Id { get; }
        public RpgWorldMapId MapId { get; }
        public string DistrictId { get; }
        public string TitleEn { get; }
        public string TitleZh { get; }
        public RpgMapMarkerCategory Category { get; }
        public Vector2Int Tile { get; }
        public float DiscoveryRadiusTiles { get; }
        public bool SupportsFastTravel { get; }
        public string LinkedQuestId { get; }
    }

    public readonly struct RpgLandmarkQuestDefinition
    {
        public RpgLandmarkQuestDefinition(
            string questId,
            RpgWorldMapId mapId,
            string markerId,
            string titleEn,
            string titleZh,
            string objectiveSummaryZh,
            string objectiveSummaryEn,
            RpgLandmarkQuestKind kind,
            Vector2Int targetTile,
            int requiredSteps,
            string rewardSummaryZh)
        {
            QuestId = questId;
            MapId = mapId;
            MarkerId = markerId;
            TitleEn = titleEn;
            TitleZh = titleZh;
            ObjectiveSummaryZh = objectiveSummaryZh;
            ObjectiveSummaryEn = objectiveSummaryEn;
            Kind = kind;
            TargetTile = targetTile;
            RequiredSteps = requiredSteps;
            RewardSummaryZh = rewardSummaryZh;
        }

        public string QuestId { get; }
        public RpgWorldMapId MapId { get; }
        public string MarkerId { get; }
        public string TitleEn { get; }
        public string TitleZh { get; }
        public string ObjectiveSummaryZh { get; }
        public string ObjectiveSummaryEn { get; }
        public RpgLandmarkQuestKind Kind { get; }
        public Vector2Int TargetTile { get; }
        public int RequiredSteps { get; }
        public string RewardSummaryZh { get; }
    }

    public readonly struct RpgWayfindingReading
    {
        public RpgWayfindingReading(string targetId, string titleZh, Vector2Int targetTile,
            float distanceTiles, string compassDirectionZh)
        {
            TargetId = targetId;
            TitleZh = titleZh;
            TargetTile = targetTile;
            DistanceTiles = distanceTiles;
            CompassDirectionZh = compassDirectionZh;
        }

        public string TargetId { get; }
        public string TitleZh { get; }
        public Vector2Int TargetTile { get; }
        public float DistanceTiles { get; }
        public string CompassDirectionZh { get; }
    }

    /// <summary>
    /// Authoritative catalog of world-map marked locations and landmark quests
    /// across EchoWell, Red Salt Harbor, Whitewater Crossing, and Mine Camp.
    /// </summary>
    public static class RpgWorldLandmarkCatalog
    {
        private static readonly RpgMapLandmarkMarker[] EchoWellMarkers =
        {
            new RpgMapLandmarkMarker("sw.entry-shaft", RpgWorldMapId.EchoWell, "echo-well.entry",
                RpgUiLocalization.Get("world.landmark.sw.entry-shaft.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.entry-shaft.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(224, 672), 18f, true, "q.sw.check-rope-rig"),
            new RpgMapLandmarkMarker("sw.old-wellhead", RpgWorldMapId.EchoWell, "echo-well.entry",
                RpgUiLocalization.Get("world.landmark.sw.old-wellhead.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.old-wellhead.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(340, 740), 16f, false, "q.sw.grease-capstan"),
            new RpgMapLandmarkMarker("sw.echo-alcove", RpgWorldMapId.EchoWell, "echo-well.north-echo",
                RpgUiLocalization.Get("world.landmark.sw.echo-alcove.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.echo-alcove.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LoreArchive,
                new Vector2Int(410, 960), 16f, false, "q.sw.record-wall-echo"),
            new RpgMapLandmarkMarker("sw.north-echo", RpgWorldMapId.EchoWell, "echo-well.north-echo",
                RpgUiLocalization.Get("world.landmark.sw.north-echo.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.north-echo.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(880, 1080), 20f, true, "q.sw.map-north-resonance"),
            new RpgMapLandmarkMarker("sw.moss-cistern", RpgWorldMapId.EchoWell, "echo-well.north-echo",
                RpgUiLocalization.Get("world.landmark.sw.moss-cistern.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.moss-cistern.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.CampAndSupply,
                new Vector2Int(1180, 1120), 16f, false, "q.sw.collect-clean-water"),
            new RpgMapLandmarkMarker("sw.sunken-drain", RpgWorldMapId.EchoWell, "echo-well.central-hall",
                RpgUiLocalization.Get("world.landmark.sw.sunken-drain.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.sunken-drain.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.DangerZone,
                new Vector2Int(680, 640), 18f, false, "q.sw.clear-drain-grate"),
            new RpgMapLandmarkMarker("sw.central-chamber", RpgWorldMapId.EchoWell, "echo-well.central-hall",
                RpgUiLocalization.Get("world.landmark.sw.central-chamber.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.central-chamber.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(1040, 660), 22f, true, "q.sw.survey-central-hall"),
            new RpgMapLandmarkMarker("sw.resonance-pillar", RpgWorldMapId.EchoWell, "echo-well.central-hall",
                RpgUiLocalization.Get("world.landmark.sw.resonance-pillar.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.resonance-pillar.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LoreArchive,
                new Vector2Int(1220, 760), 16f, false, "q.sw.measure-pillar-pitch"),
            new RpgMapLandmarkMarker("sw.broken-lift", RpgWorldMapId.EchoWell, "echo-well.central-hall",
                RpgUiLocalization.Get("world.landmark.sw.broken-lift.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.broken-lift.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(1360, 560), 16f, false, "q.sw.salvage-lift-pulley"),
            new RpgMapLandmarkMarker("sw.east-vault", RpgWorldMapId.EchoWell, "echo-well.east-vault",
                RpgUiLocalization.Get("world.landmark.sw.east-vault.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.east-vault.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1790, 760), 20f, true, "q.sw.inspect-bronze-bell"),
            new RpgMapLandmarkMarker("sw.wet-cloth-ledge", RpgWorldMapId.EchoWell, "echo-well.east-vault",
                RpgUiLocalization.Get("world.landmark.sw.wet-cloth-ledge.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.wet-cloth-ledge.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1790, 580), 18f, false, "q.sw.prepare-damp-cloth"),
            new RpgMapLandmarkMarker("sw.miners-shelter", RpgWorldMapId.EchoWell, "echo-well.east-vault",
                RpgUiLocalization.Get("world.landmark.sw.miners-shelter.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.miners-shelter.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.CampAndSupply,
                new Vector2Int(1920, 880), 18f, false, "q.sw.check-shelter-lanterns"),
            new RpgMapLandmarkMarker("sw.west-gate-corridor", RpgWorldMapId.EchoWell, "echo-well.west-gate",
                RpgUiLocalization.Get("world.landmark.sw.west-gate-corridor.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.west-gate-corridor.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1030, 240), 18f, false, "q.sw.test-gate-counterweight"),
            new RpgMapLandmarkMarker("sw.rust-valve", RpgWorldMapId.EchoWell, "echo-well.west-gate",
                RpgUiLocalization.Get("world.landmark.sw.rust-valve.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.rust-valve.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(760, 260), 16f, false, "q.sw.release-valve-pressure"),
            new RpgMapLandmarkMarker("sw.flooded-sluice", RpgWorldMapId.EchoWell, "echo-well.west-gate",
                RpgUiLocalization.Get("world.landmark.sw.flooded-sluice.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.flooded-sluice.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.DangerZone,
                new Vector2Int(560, 220), 18f, false),
            new RpgMapLandmarkMarker("sw.deep-acoustic", RpgWorldMapId.EchoWell, "echo-well.extraction",
                RpgUiLocalization.Get("world.landmark.sw.deep-acoustic.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.deep-acoustic.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.DangerZone,
                new Vector2Int(1420, 320), 20f, false, "q.sw.mark-beast-den"),
            new RpgMapLandmarkMarker("sw.extraction-hall", RpgWorldMapId.EchoWell, "echo-well.extraction",
                RpgUiLocalization.Get("world.landmark.sw.extraction-hall.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.extraction-hall.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1740, 240), 20f, true),
            new RpgMapLandmarkMarker("sw.rope-hoist", RpgWorldMapId.EchoWell, "echo-well.extraction",
                RpgUiLocalization.Get("world.landmark.sw.rope-hoist.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.sw.rope-hoist.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.CampAndSupply,
                new Vector2Int(1920, 240), 16f, false)
        };

        private static readonly RpgLandmarkQuestDefinition[] EchoWellQuests =
        {
            new RpgLandmarkQuestDefinition("q.sw.check-rope-rig", RpgWorldMapId.EchoWell, "sw.entry-shaft",
                RpgUiLocalization.Get("world.quest.sw.check-rope-rig.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.check-rope-rig.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.check-rope-rig.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.check-rope-rig.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(224, 672), 2,
                RpgUiLocalization.Get("world.quest.sw.check-rope-rig.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.grease-capstan", RpgWorldMapId.EchoWell, "sw.old-wellhead",
                RpgUiLocalization.Get("world.quest.sw.grease-capstan.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.grease-capstan.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.grease-capstan.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.grease-capstan.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(340, 740), 2,
                RpgUiLocalization.Get("world.quest.sw.grease-capstan.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.record-wall-echo", RpgWorldMapId.EchoWell, "sw.echo-alcove",
                RpgUiLocalization.Get("world.quest.sw.record-wall-echo.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.record-wall-echo.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.record-wall-echo.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.record-wall-echo.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.WitnessEcho, new Vector2Int(410, 960), 2,
                RpgUiLocalization.Get("world.quest.sw.record-wall-echo.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.map-north-resonance", RpgWorldMapId.EchoWell, "sw.north-echo",
                RpgUiLocalization.Get("world.quest.sw.map-north-resonance.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.map-north-resonance.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.map-north-resonance.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.map-north-resonance.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(880, 1080), 3,
                RpgUiLocalization.Get("world.quest.sw.map-north-resonance.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.collect-clean-water", RpgWorldMapId.EchoWell, "sw.moss-cistern",
                RpgUiLocalization.Get("world.quest.sw.collect-clean-water.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.collect-clean-water.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.collect-clean-water.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.collect-clean-water.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(1180, 1120), 1,
                RpgUiLocalization.Get("world.quest.sw.collect-clean-water.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.clear-drain-grate", RpgWorldMapId.EchoWell, "sw.sunken-drain",
                RpgUiLocalization.Get("world.quest.sw.clear-drain-grate.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.clear-drain-grate.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.clear-drain-grate.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.clear-drain-grate.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ClearHazard, new Vector2Int(680, 640), 2,
                RpgUiLocalization.Get("world.quest.sw.clear-drain-grate.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.survey-central-hall", RpgWorldMapId.EchoWell, "sw.central-chamber",
                RpgUiLocalization.Get("world.quest.sw.survey-central-hall.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.survey-central-hall.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.survey-central-hall.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.survey-central-hall.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ActivateBeacon, new Vector2Int(1040, 660), 3,
                RpgUiLocalization.Get("world.quest.sw.survey-central-hall.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.measure-pillar-pitch", RpgWorldMapId.EchoWell, "sw.resonance-pillar",
                RpgUiLocalization.Get("world.quest.sw.measure-pillar-pitch.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.measure-pillar-pitch.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.measure-pillar-pitch.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.measure-pillar-pitch.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1220, 760), 2,
                RpgUiLocalization.Get("world.quest.sw.measure-pillar-pitch.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.salvage-lift-pulley", RpgWorldMapId.EchoWell, "sw.broken-lift",
                RpgUiLocalization.Get("world.quest.sw.salvage-lift-pulley.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.salvage-lift-pulley.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.salvage-lift-pulley.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.salvage-lift-pulley.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(1360, 560), 2,
                RpgUiLocalization.Get("world.quest.sw.salvage-lift-pulley.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.inspect-bronze-bell", RpgWorldMapId.EchoWell, "sw.east-vault",
                RpgUiLocalization.Get("world.quest.sw.inspect-bronze-bell.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.inspect-bronze-bell.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.inspect-bronze-bell.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.inspect-bronze-bell.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1790, 760), 1,
                RpgUiLocalization.Get("world.quest.sw.inspect-bronze-bell.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.prepare-damp-cloth", RpgWorldMapId.EchoWell, "sw.wet-cloth-ledge",
                RpgUiLocalization.Get("world.quest.sw.prepare-damp-cloth.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.prepare-damp-cloth.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.prepare-damp-cloth.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.prepare-damp-cloth.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(1790, 580), 1,
                RpgUiLocalization.Get("world.quest.sw.prepare-damp-cloth.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.check-shelter-lanterns", RpgWorldMapId.EchoWell, "sw.miners-shelter",
                RpgUiLocalization.Get("world.quest.sw.check-shelter-lanterns.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.check-shelter-lanterns.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.check-shelter-lanterns.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.check-shelter-lanterns.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ActivateBeacon, new Vector2Int(1920, 880), 2,
                RpgUiLocalization.Get("world.quest.sw.check-shelter-lanterns.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.test-gate-counterweight", RpgWorldMapId.EchoWell, "sw.west-gate-corridor",
                RpgUiLocalization.Get("world.quest.sw.test-gate-counterweight.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.test-gate-counterweight.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.test-gate-counterweight.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.test-gate-counterweight.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1030, 240), 2,
                RpgUiLocalization.Get("world.quest.sw.test-gate-counterweight.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.release-valve-pressure", RpgWorldMapId.EchoWell, "sw.rust-valve",
                RpgUiLocalization.Get("world.quest.sw.release-valve-pressure.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.release-valve-pressure.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.release-valve-pressure.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.release-valve-pressure.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ClearHazard, new Vector2Int(760, 260), 2,
                RpgUiLocalization.Get("world.quest.sw.release-valve-pressure.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.sw.mark-beast-den", RpgWorldMapId.EchoWell, "sw.deep-acoustic",
                RpgUiLocalization.Get("world.quest.sw.mark-beast-den.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.sw.mark-beast-den.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.mark-beast-den.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.sw.mark-beast-den.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(1420, 320), 2,
                RpgUiLocalization.Get("world.quest.sw.mark-beast-den.reward", RpgUiLocalization.Chinese))
        };

        private static readonly RpgMapLandmarkMarker[] RedSaltHarborMarkers =
        {
            new RpgMapLandmarkMarker("rsh.outer-berth", RpgWorldMapId.RedSaltHarbor, "harbor.outer-berth",
                RpgUiLocalization.Get("world.landmark.rsh.outer-berth.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.outer-berth.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(360, 540), 22f, true, "q.rsh.secure-tender-mooring"),
            new RpgMapLandmarkMarker("rsh.landing-check", RpgWorldMapId.RedSaltHarbor, "harbor.outer-berth",
                RpgUiLocalization.Get("world.landmark.rsh.landing-check.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.landing-check.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(490, 540), 20f, false, "q.rsh.verify-landing-pass"),
            new RpgMapLandmarkMarker("rsh.tide-gauge", RpgWorldMapId.RedSaltHarbor, "harbor.outer-berth",
                RpgUiLocalization.Get("world.landmark.rsh.tide-gauge.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.tide-gauge.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(240, 760), 18f, false, "q.rsh.log-tide-window"),
            new RpgMapLandmarkMarker("rsh.quay-promenade", RpgWorldMapId.RedSaltHarbor, "harbor.quay-promenade",
                RpgUiLocalization.Get("world.landmark.rsh.quay-promenade.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.quay-promenade.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(960, 560), 22f, true),
            new RpgMapLandmarkMarker("rsh.seran-letters", RpgWorldMapId.RedSaltHarbor, "harbor.quay-promenade",
                RpgUiLocalization.Get("world.landmark.rsh.seran-letters.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.seran-letters.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1120, 580), 20f, false, "q.rsh.sort-harbor-letters"),
            new RpgMapLandmarkMarker("rsh.customs-desk", RpgWorldMapId.RedSaltHarbor, "harbor.quay-promenade",
                RpgUiLocalization.Get("world.landmark.rsh.customs-desk.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.customs-desk.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LoreArchive,
                new Vector2Int(1260, 760), 18f, false, "q.rsh.inspect-cargo-manifest"),
            new RpgMapLandmarkMarker("rsh.rope-warehouse", RpgWorldMapId.RedSaltHarbor, "harbor.quay-promenade",
                RpgUiLocalization.Get("world.landmark.rsh.rope-warehouse.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.rope-warehouse.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.CampAndSupply,
                new Vector2Int(840, 920), 18f, false, "q.rsh.gather-tar-hemp"),
            new RpgMapLandmarkMarker("rsh.repair-stall", RpgWorldMapId.RedSaltHarbor, "harbor.repair-yard",
                RpgUiLocalization.Get("world.landmark.rsh.repair-stall.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.repair-stall.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1880, 670), 22f, true, "q.rsh.check-hull-planks"),
            new RpgMapLandmarkMarker("rsh.drydock-slipway", RpgWorldMapId.RedSaltHarbor, "harbor.repair-yard",
                RpgUiLocalization.Get("world.landmark.rsh.drydock-slipway.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.drydock-slipway.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(2080, 820), 18f, false, "q.rsh.inspect-slipway-winch"),
            new RpgMapLandmarkMarker("rsh.se-breakwater", RpgWorldMapId.RedSaltHarbor, "harbor.se-breakwater",
                RpgUiLocalization.Get("world.landmark.rsh.se-breakwater.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.se-breakwater.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(2640, 500), 22f, true, "q.rsh.hear-fisher-rumors"),
            new RpgMapLandmarkMarker("rsh.foghorn-post", RpgWorldMapId.RedSaltHarbor, "harbor.se-breakwater",
                RpgUiLocalization.Get("world.landmark.rsh.foghorn-post.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.foghorn-post.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(2920, 520), 18f, false, "q.rsh.tune-foghorn-reed"),
            new RpgMapLandmarkMarker("rsh.fisher-wharf", RpgWorldMapId.RedSaltHarbor, "harbor.se-breakwater",
                RpgUiLocalization.Get("world.landmark.rsh.fisher-wharf.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.fisher-wharf.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LoreArchive,
                new Vector2Int(2780, 780), 18f, false, "q.rsh.chart-reef-currents"),
            new RpgMapLandmarkMarker("rsh.salt-market", RpgWorldMapId.RedSaltHarbor, "harbor.salt-market",
                RpgUiLocalization.Get("world.landmark.rsh.salt-market.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.salt-market.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1700, 1260), 24f, true, "q.rsh.compare-salt-prices"),
            new RpgMapLandmarkMarker("rsh.salt-kiln", RpgWorldMapId.RedSaltHarbor, "harbor.salt-market",
                RpgUiLocalization.Get("world.landmark.rsh.salt-kiln.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.salt-kiln.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(1360, 1280), 18f, false, "q.rsh.check-kiln-brine"),
            new RpgMapLandmarkMarker("rsh.old-weighhouse", RpgWorldMapId.RedSaltHarbor, "harbor.salt-market",
                RpgUiLocalization.Get("world.landmark.rsh.old-weighhouse.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.old-weighhouse.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LoreArchive,
                new Vector2Int(2020, 1320), 18f, false, "q.rsh.audit-old-weights"),
            new RpgMapLandmarkMarker("rsh.harbor-clinic", RpgWorldMapId.RedSaltHarbor, "harbor.salt-market",
                RpgUiLocalization.Get("world.landmark.rsh.harbor-clinic.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.harbor-clinic.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.CampAndSupply,
                new Vector2Int(2340, 1180), 18f, false, "q.rsh.deliver-bandages"),
            new RpgMapLandmarkMarker("rsh.west-cargo-yard", RpgWorldMapId.RedSaltHarbor, "harbor.salt-market",
                RpgUiLocalization.Get("world.landmark.rsh.west-cargo-yard.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.west-cargo-yard.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.DangerZone,
                new Vector2Int(640, 1340), 20f, false, "q.rsh.watch-patrol-shift"),
            new RpgMapLandmarkMarker("rsh.north-stone-gate", RpgWorldMapId.RedSaltHarbor, "harbor.mine-approach",
                RpgUiLocalization.Get("world.landmark.rsh.north-stone-gate.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.north-stone-gate.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(1180, 1600), 18f, false),
            new RpgMapLandmarkMarker("rsh.mine-checkpoint", RpgWorldMapId.RedSaltHarbor, "harbor.mine-approach",
                RpgUiLocalization.Get("world.landmark.rsh.mine-checkpoint.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.mine-checkpoint.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.DangerZone,
                new Vector2Int(1920, 1600), 18f, false),
            new RpgMapLandmarkMarker("rsh.mine-camp-gate", RpgWorldMapId.RedSaltHarbor, "harbor.mine-approach",
                RpgUiLocalization.Get("world.landmark.rsh.mine-camp-gate.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.rsh.mine-camp-gate.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1568, 1660), 22f, true)
        };

        private static readonly RpgLandmarkQuestDefinition[] RedSaltHarborQuests =
        {
            new RpgLandmarkQuestDefinition("q.rsh.secure-tender-mooring", RpgWorldMapId.RedSaltHarbor, "rsh.outer-berth",
                RpgUiLocalization.Get("world.quest.rsh.secure-tender-mooring.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.secure-tender-mooring.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.secure-tender-mooring.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.secure-tender-mooring.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(360, 540), 2,
                RpgUiLocalization.Get("world.quest.rsh.secure-tender-mooring.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.verify-landing-pass", RpgWorldMapId.RedSaltHarbor, "rsh.landing-check",
                RpgUiLocalization.Get("world.quest.rsh.verify-landing-pass.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.verify-landing-pass.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.verify-landing-pass.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.verify-landing-pass.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(490, 540), 2,
                RpgUiLocalization.Get("world.quest.rsh.verify-landing-pass.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.log-tide-window", RpgWorldMapId.RedSaltHarbor, "rsh.tide-gauge",
                RpgUiLocalization.Get("world.quest.rsh.log-tide-window.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.log-tide-window.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.log-tide-window.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.log-tide-window.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(240, 760), 2,
                RpgUiLocalization.Get("world.quest.rsh.log-tide-window.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.sort-harbor-letters", RpgWorldMapId.RedSaltHarbor, "rsh.seran-letters",
                RpgUiLocalization.Get("world.quest.rsh.sort-harbor-letters.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.sort-harbor-letters.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.sort-harbor-letters.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.sort-harbor-letters.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1120, 580), 2,
                RpgUiLocalization.Get("world.quest.rsh.sort-harbor-letters.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.inspect-cargo-manifest", RpgWorldMapId.RedSaltHarbor, "rsh.customs-desk",
                RpgUiLocalization.Get("world.quest.rsh.inspect-cargo-manifest.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.inspect-cargo-manifest.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.inspect-cargo-manifest.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.inspect-cargo-manifest.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1260, 760), 2,
                RpgUiLocalization.Get("world.quest.rsh.inspect-cargo-manifest.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.gather-tar-hemp", RpgWorldMapId.RedSaltHarbor, "rsh.rope-warehouse",
                RpgUiLocalization.Get("world.quest.rsh.gather-tar-hemp.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.gather-tar-hemp.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.gather-tar-hemp.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.gather-tar-hemp.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(840, 920), 2,
                RpgUiLocalization.Get("world.quest.rsh.gather-tar-hemp.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.check-hull-planks", RpgWorldMapId.RedSaltHarbor, "rsh.repair-stall",
                RpgUiLocalization.Get("world.quest.rsh.check-hull-planks.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.check-hull-planks.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.check-hull-planks.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.check-hull-planks.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1880, 670), 2,
                RpgUiLocalization.Get("world.quest.rsh.check-hull-planks.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.inspect-slipway-winch", RpgWorldMapId.RedSaltHarbor, "rsh.drydock-slipway",
                RpgUiLocalization.Get("world.quest.rsh.inspect-slipway-winch.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.inspect-slipway-winch.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.inspect-slipway-winch.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.inspect-slipway-winch.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(2080, 820), 2,
                RpgUiLocalization.Get("world.quest.rsh.inspect-slipway-winch.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.hear-fisher-rumors", RpgWorldMapId.RedSaltHarbor, "rsh.se-breakwater",
                RpgUiLocalization.Get("world.quest.rsh.hear-fisher-rumors.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.hear-fisher-rumors.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.hear-fisher-rumors.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.hear-fisher-rumors.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.WitnessEcho, new Vector2Int(2640, 500), 2,
                RpgUiLocalization.Get("world.quest.rsh.hear-fisher-rumors.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.tune-foghorn-reed", RpgWorldMapId.RedSaltHarbor, "rsh.foghorn-post",
                RpgUiLocalization.Get("world.quest.rsh.tune-foghorn-reed.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.tune-foghorn-reed.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.tune-foghorn-reed.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.tune-foghorn-reed.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ActivateBeacon, new Vector2Int(2920, 520), 2,
                RpgUiLocalization.Get("world.quest.rsh.tune-foghorn-reed.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.chart-reef-currents", RpgWorldMapId.RedSaltHarbor, "rsh.fisher-wharf",
                RpgUiLocalization.Get("world.quest.rsh.chart-reef-currents.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.chart-reef-currents.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.chart-reef-currents.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.chart-reef-currents.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(2780, 780), 3,
                RpgUiLocalization.Get("world.quest.rsh.chart-reef-currents.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.compare-salt-prices", RpgWorldMapId.RedSaltHarbor, "rsh.salt-market",
                RpgUiLocalization.Get("world.quest.rsh.compare-salt-prices.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.compare-salt-prices.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.compare-salt-prices.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.compare-salt-prices.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1700, 1260), 3,
                RpgUiLocalization.Get("world.quest.rsh.compare-salt-prices.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.check-kiln-brine", RpgWorldMapId.RedSaltHarbor, "rsh.salt-kiln",
                RpgUiLocalization.Get("world.quest.rsh.check-kiln-brine.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.check-kiln-brine.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.check-kiln-brine.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.check-kiln-brine.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1360, 1280), 2,
                RpgUiLocalization.Get("world.quest.rsh.check-kiln-brine.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.audit-old-weights", RpgWorldMapId.RedSaltHarbor, "rsh.old-weighhouse",
                RpgUiLocalization.Get("world.quest.rsh.audit-old-weights.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.audit-old-weights.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.audit-old-weights.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.audit-old-weights.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(2020, 1320), 2,
                RpgUiLocalization.Get("world.quest.rsh.audit-old-weights.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.deliver-bandages", RpgWorldMapId.RedSaltHarbor, "rsh.harbor-clinic",
                RpgUiLocalization.Get("world.quest.rsh.deliver-bandages.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.deliver-bandages.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.deliver-bandages.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.deliver-bandages.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(2340, 1180), 2,
                RpgUiLocalization.Get("world.quest.rsh.deliver-bandages.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.rsh.watch-patrol-shift", RpgWorldMapId.RedSaltHarbor, "rsh.west-cargo-yard",
                RpgUiLocalization.Get("world.quest.rsh.watch-patrol-shift.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.rsh.watch-patrol-shift.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.watch-patrol-shift.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.rsh.watch-patrol-shift.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(640, 1340), 2,
                RpgUiLocalization.Get("world.quest.rsh.watch-patrol-shift.reward", RpgUiLocalization.Chinese))
        };

        private static readonly RpgMapLandmarkMarker[] WhitewaterMarkers =
        {
            new RpgMapLandmarkMarker("ww.west-camp", RpgWorldMapId.WhitewaterCrossing, "whitewater.west-bank",
                RpgUiLocalization.Get("world.landmark.ww.west-camp.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.west-camp.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(240, 496), 20f, true, "q.ww.rally-west-camp"),
            new RpgMapLandmarkMarker("ww.supply-wagons", RpgWorldMapId.WhitewaterCrossing, "whitewater.west-bank",
                RpgUiLocalization.Get("world.landmark.ww.supply-wagons.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.supply-wagons.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.CampAndSupply,
                new Vector2Int(160, 680), 18f, false, "q.ww.check-bridge-timber"),
            new RpgMapLandmarkMarker("ww.west-brazier-south", RpgWorldMapId.WhitewaterCrossing, "whitewater.west-bank",
                RpgUiLocalization.Get("world.landmark.ww.west-brazier-south.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.west-brazier-south.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(420, 380), 16f, false, "q.ww.stoke-west-braziers"),
            new RpgMapLandmarkMarker("ww.west-brazier-north", RpgWorldMapId.WhitewaterCrossing, "whitewater.west-bank",
                RpgUiLocalization.Get("world.landmark.ww.west-brazier-north.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.west-brazier-north.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(420, 610), 16f, false),
            new RpgMapLandmarkMarker("ww.cable-anchor", RpgWorldMapId.WhitewaterCrossing, "whitewater.west-bank",
                RpgUiLocalization.Get("world.landmark.ww.cable-anchor.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.cable-anchor.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(470, 496), 18f, true, "q.ww.brace-cable-anchor"),
            new RpgMapLandmarkMarker("ww.ferry-pier", RpgWorldMapId.WhitewaterCrossing, "whitewater.west-bank",
                RpgUiLocalization.Get("world.landmark.ww.ferry-pier.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.ferry-pier.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LoreArchive,
                new Vector2Int(340, 220), 18f, false, "q.ww.recover-ferry-log"),
            new RpgMapLandmarkMarker("ww.sandbar-outpost", RpgWorldMapId.WhitewaterCrossing, "whitewater.west-bank",
                RpgUiLocalization.Get("world.landmark.ww.sandbar-outpost.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.sandbar-outpost.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.DangerZone,
                new Vector2Int(360, 820), 18f, false, "q.ww.scout-north-shoal"),
            new RpgMapLandmarkMarker("ww.bridgehead-defense", RpgWorldMapId.WhitewaterCrossing, "whitewater.pontoon",
                RpgUiLocalization.Get("world.landmark.ww.bridgehead-defense.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.bridgehead-defense.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(580, 496), 20f, false, "q.ww.hold-bridgehead-line"),
            new RpgMapLandmarkMarker("ww.central-sluice-raft", RpgWorldMapId.WhitewaterCrossing, "whitewater.pontoon",
                RpgUiLocalization.Get("world.landmark.ww.central-sluice-raft.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.central-sluice-raft.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(896, 496), 20f, true, "q.ww.clear-driftwood-jam"),
            new RpgMapLandmarkMarker("ww.east-span-barricade", RpgWorldMapId.WhitewaterCrossing, "whitewater.pontoon",
                RpgUiLocalization.Get("world.landmark.ww.east-span-barricade.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.east-span-barricade.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.DangerZone,
                new Vector2Int(1180, 496), 20f, false, "q.ww.breach-east-barricade"),
            new RpgMapLandmarkMarker("ww.shattered-piles", RpgWorldMapId.WhitewaterCrossing, "whitewater.east-bank",
                RpgUiLocalization.Get("world.landmark.ww.shattered-piles.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.shattered-piles.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LoreArchive,
                new Vector2Int(1360, 320), 18f, false, "q.ww.mark-collapsed-span"),
            new RpgMapLandmarkMarker("ww.east-brazier-south", RpgWorldMapId.WhitewaterCrossing, "whitewater.east-bank",
                RpgUiLocalization.Get("world.landmark.ww.east-brazier-south.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.east-brazier-south.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(1380, 380), 16f, false, "q.ww.light-east-signal"),
            new RpgMapLandmarkMarker("ww.far-bank-front", RpgWorldMapId.WhitewaterCrossing, "whitewater.east-bank",
                RpgUiLocalization.Get("world.landmark.ww.far-bank-front.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.far-bank-front.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1440, 496), 20f, true),
            new RpgMapLandmarkMarker("ww.river-watchtower", RpgWorldMapId.WhitewaterCrossing, "whitewater.east-bank",
                RpgUiLocalization.Get("world.landmark.ww.river-watchtower.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.river-watchtower.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(1560, 740), 18f, false, "q.ww.survey-far-bank"),
            new RpgMapLandmarkMarker("ww.far-supply-depot", RpgWorldMapId.WhitewaterCrossing, "whitewater.east-bank",
                RpgUiLocalization.Get("world.landmark.ww.far-supply-depot.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.far-supply-depot.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.CampAndSupply,
                new Vector2Int(1620, 480), 18f, false, "q.ww.salvage-east-crates"),
            new RpgMapLandmarkMarker("ww.retreat-trailhead", RpgWorldMapId.WhitewaterCrossing, "whitewater.east-bank",
                RpgUiLocalization.Get("world.landmark.ww.retreat-trailhead.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.ww.retreat-trailhead.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(1660, 260), 20f, true)
        };

        private static readonly RpgLandmarkQuestDefinition[] WhitewaterQuests =
        {
            new RpgLandmarkQuestDefinition("q.ww.rally-west-camp", RpgWorldMapId.WhitewaterCrossing, "ww.west-camp",
                RpgUiLocalization.Get("world.quest.ww.rally-west-camp.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.rally-west-camp.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.rally-west-camp.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.rally-west-camp.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(240, 496), 2,
                RpgUiLocalization.Get("world.quest.ww.rally-west-camp.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.check-bridge-timber", RpgWorldMapId.WhitewaterCrossing, "ww.supply-wagons",
                RpgUiLocalization.Get("world.quest.ww.check-bridge-timber.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.check-bridge-timber.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.check-bridge-timber.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.check-bridge-timber.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(160, 680), 2,
                RpgUiLocalization.Get("world.quest.ww.check-bridge-timber.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.stoke-west-braziers", RpgWorldMapId.WhitewaterCrossing, "ww.west-brazier-south",
                RpgUiLocalization.Get("world.quest.ww.stoke-west-braziers.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.stoke-west-braziers.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.stoke-west-braziers.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.stoke-west-braziers.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ActivateBeacon, new Vector2Int(420, 380), 2,
                RpgUiLocalization.Get("world.quest.ww.stoke-west-braziers.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.brace-cable-anchor", RpgWorldMapId.WhitewaterCrossing, "ww.cable-anchor",
                RpgUiLocalization.Get("world.quest.ww.brace-cable-anchor.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.brace-cable-anchor.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.brace-cable-anchor.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.brace-cable-anchor.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(470, 496), 2,
                RpgUiLocalization.Get("world.quest.ww.brace-cable-anchor.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.recover-ferry-log", RpgWorldMapId.WhitewaterCrossing, "ww.ferry-pier",
                RpgUiLocalization.Get("world.quest.ww.recover-ferry-log.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.recover-ferry-log.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.recover-ferry-log.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.recover-ferry-log.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(340, 220), 1,
                RpgUiLocalization.Get("world.quest.ww.recover-ferry-log.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.scout-north-shoal", RpgWorldMapId.WhitewaterCrossing, "ww.sandbar-outpost",
                RpgUiLocalization.Get("world.quest.ww.scout-north-shoal.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.scout-north-shoal.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.scout-north-shoal.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.scout-north-shoal.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(360, 820), 2,
                RpgUiLocalization.Get("world.quest.ww.scout-north-shoal.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.hold-bridgehead-line", RpgWorldMapId.WhitewaterCrossing, "ww.bridgehead-defense",
                RpgUiLocalization.Get("world.quest.ww.hold-bridgehead-line.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.hold-bridgehead-line.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.hold-bridgehead-line.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.hold-bridgehead-line.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ClearHazard, new Vector2Int(580, 496), 2,
                RpgUiLocalization.Get("world.quest.ww.hold-bridgehead-line.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.clear-driftwood-jam", RpgWorldMapId.WhitewaterCrossing, "ww.central-sluice-raft",
                RpgUiLocalization.Get("world.quest.ww.clear-driftwood-jam.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.clear-driftwood-jam.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.clear-driftwood-jam.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.clear-driftwood-jam.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ClearHazard, new Vector2Int(896, 496), 2,
                RpgUiLocalization.Get("world.quest.ww.clear-driftwood-jam.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.breach-east-barricade", RpgWorldMapId.WhitewaterCrossing, "ww.east-span-barricade",
                RpgUiLocalization.Get("world.quest.ww.breach-east-barricade.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.breach-east-barricade.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.breach-east-barricade.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.breach-east-barricade.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ClearHazard, new Vector2Int(1180, 496), 2,
                RpgUiLocalization.Get("world.quest.ww.breach-east-barricade.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.mark-collapsed-span", RpgWorldMapId.WhitewaterCrossing, "ww.shattered-piles",
                RpgUiLocalization.Get("world.quest.ww.mark-collapsed-span.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.mark-collapsed-span.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.mark-collapsed-span.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.mark-collapsed-span.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(1360, 320), 2,
                RpgUiLocalization.Get("world.quest.ww.mark-collapsed-span.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.light-east-signal", RpgWorldMapId.WhitewaterCrossing, "ww.east-brazier-south",
                RpgUiLocalization.Get("world.quest.ww.light-east-signal.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.light-east-signal.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.light-east-signal.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.light-east-signal.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ActivateBeacon, new Vector2Int(1380, 380), 1,
                RpgUiLocalization.Get("world.quest.ww.light-east-signal.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.survey-far-bank", RpgWorldMapId.WhitewaterCrossing, "ww.river-watchtower",
                RpgUiLocalization.Get("world.quest.ww.survey-far-bank.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.survey-far-bank.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.survey-far-bank.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.survey-far-bank.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(1560, 740), 2,
                RpgUiLocalization.Get("world.quest.ww.survey-far-bank.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.ww.salvage-east-crates", RpgWorldMapId.WhitewaterCrossing, "ww.far-supply-depot",
                RpgUiLocalization.Get("world.quest.ww.salvage-east-crates.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.ww.salvage-east-crates.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.salvage-east-crates.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.ww.salvage-east-crates.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(1620, 480), 2,
                RpgUiLocalization.Get("world.quest.ww.salvage-east-crates.reward", RpgUiLocalization.Chinese))
        };

        private static readonly RpgMapLandmarkMarker[] MineCampMarkers =
        {
            new RpgMapLandmarkMarker("mc.south-gate", RpgWorldMapId.MineCamp, "minecamp.south-gate",
                RpgUiLocalization.Get("world.landmark.mc.south-gate.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.south-gate.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(420, 220), 20f, true, "q.mc.check-gate-pass"),
            new RpgMapLandmarkMarker("mc.quarantine-post", RpgWorldMapId.MineCamp, "minecamp.south-gate",
                RpgUiLocalization.Get("world.landmark.mc.quarantine-post.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.quarantine-post.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(260, 340), 18f, false, "q.mc.read-quarantine-board"),
            new RpgMapLandmarkMarker("mc.escort-barracks", RpgWorldMapId.MineCamp, "minecamp.patrol-checkpost",
                RpgUiLocalization.Get("world.landmark.mc.escort-barracks.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.escort-barracks.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.DangerZone,
                new Vector2Int(760, 360), 20f, false, "q.mc.observe-escort-roster"),
            new RpgMapLandmarkMarker("mc.patrol-tower", RpgWorldMapId.MineCamp, "minecamp.patrol-checkpost",
                RpgUiLocalization.Get("world.landmark.mc.patrol-tower.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.patrol-tower.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(1140, 260), 18f, false, "q.mc.map-tower-sightlines"),
            new RpgMapLandmarkMarker("mc.supply-ledger", RpgWorldMapId.MineCamp, "minecamp.supply-yard",
                RpgUiLocalization.Get("world.landmark.mc.supply-ledger.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.supply-ledger.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1560, 340), 20f, true, "q.mc.check-supply-ledger"),
            new RpgMapLandmarkMarker("mc.salt-coal-yard", RpgWorldMapId.MineCamp, "minecamp.supply-yard",
                RpgUiLocalization.Get("world.landmark.mc.salt-coal-yard.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.salt-coal-yard.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.CampAndSupply,
                new Vector2Int(1860, 300), 18f, false, "q.mc.salvage-lamp-oil"),
            new RpgMapLandmarkMarker("mc.tool-forge", RpgWorldMapId.MineCamp, "minecamp.supply-yard",
                RpgUiLocalization.Get("world.landmark.mc.tool-forge.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.tool-forge.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(1920, 560), 18f, false, "q.mc.borrow-wrench-set"),
            new RpgMapLandmarkMarker("mc.shift-corridor", RpgWorldMapId.MineCamp, "minecamp.shift-corridor",
                RpgUiLocalization.Get("world.landmark.mc.shift-corridor.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.shift-corridor.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(960, 680), 20f, true, "q.mc.time-shift-bell"),
            new RpgMapLandmarkMarker("mc.miner-dormitory", RpgWorldMapId.MineCamp, "minecamp.shift-corridor",
                RpgUiLocalization.Get("world.landmark.mc.miner-dormitory.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.miner-dormitory.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LoreArchive,
                new Vector2Int(480, 680), 18f, false, "q.mc.deliver-dorm-letters"),
            new RpgMapLandmarkMarker("mc.canteen-kitchen", RpgWorldMapId.MineCamp, "minecamp.shift-corridor",
                RpgUiLocalization.Get("world.landmark.mc.canteen-kitchen.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.canteen-kitchen.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.CampAndSupply,
                new Vector2Int(320, 880), 18f, false, "q.mc.check-water-ration"),
            new RpgMapLandmarkMarker("mc.ore-turntable", RpgWorldMapId.MineCamp, "minecamp.shift-corridor",
                RpgUiLocalization.Get("world.landmark.mc.ore-turntable.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.ore-turntable.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(1420, 740), 18f, false, "q.mc.unlock-rail-switch"),
            new RpgMapLandmarkMarker("mc.vent-shaft-north", RpgWorldMapId.MineCamp, "minecamp.upper-gallery",
                RpgUiLocalization.Get("world.landmark.mc.vent-shaft-north.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.vent-shaft-north.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LandmarkQuest,
                new Vector2Int(540, 1220), 18f, false, "q.mc.test-air-draft"),
            new RpgMapLandmarkMarker("mc.upper-evac-gallery", RpgWorldMapId.MineCamp, "minecamp.upper-gallery",
                RpgUiLocalization.Get("world.landmark.mc.upper-evac-gallery.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.upper-evac-gallery.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.FastTravelBeacon,
                new Vector2Int(980, 1240), 22f, true, "q.mc.clear-evac-barricade"),
            new RpgMapLandmarkMarker("mc.hoist-control", RpgWorldMapId.MineCamp, "minecamp.upper-gallery",
                RpgUiLocalization.Get("world.landmark.mc.hoist-control.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.hoist-control.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1360, 1220), 18f, false, "q.mc.verify-hoist-brake"),
            new RpgMapLandmarkMarker("mc.main-pump-hall", RpgWorldMapId.MineCamp, "minecamp.pump-hall",
                RpgUiLocalization.Get("world.landmark.mc.main-pump-hall.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.main-pump-hall.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.MainStory,
                new Vector2Int(1720, 1080), 22f, true, "q.mc.inspect-main-pump"),
            new RpgMapLandmarkMarker("mc.pressure-alcove", RpgWorldMapId.MineCamp, "minecamp.pump-hall",
                RpgUiLocalization.Get("world.landmark.mc.pressure-alcove.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.pressure-alcove.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.LoreArchive,
                new Vector2Int(1920, 960), 16f, false, "q.mc.read-three-hour-window"),
            new RpgMapLandmarkMarker("mc.drainage-sluice", RpgWorldMapId.MineCamp, "minecamp.pump-hall",
                RpgUiLocalization.Get("world.landmark.mc.drainage-sluice.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.drainage-sluice.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.DangerZone,
                new Vector2Int(1940, 1260), 18f, false),
            new RpgMapLandmarkMarker("mc.lower-seam-refuge", RpgWorldMapId.MineCamp, "minecamp.pump-hall",
                RpgUiLocalization.Get("world.landmark.mc.lower-seam-refuge.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.landmark.mc.lower-seam-refuge.title", RpgUiLocalization.Chinese),
                RpgMapMarkerCategory.CampAndSupply,
                new Vector2Int(1540, 1320), 18f, false)
        };

        private static readonly RpgLandmarkQuestDefinition[] MineCampQuests =
        {
            new RpgLandmarkQuestDefinition("q.mc.check-gate-pass", RpgWorldMapId.MineCamp, "mc.south-gate",
                RpgUiLocalization.Get("world.quest.mc.check-gate-pass.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.check-gate-pass.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.check-gate-pass.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.check-gate-pass.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(420, 220), 2,
                RpgUiLocalization.Get("world.quest.mc.check-gate-pass.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.read-quarantine-board", RpgWorldMapId.MineCamp, "mc.quarantine-post",
                RpgUiLocalization.Get("world.quest.mc.read-quarantine-board.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.read-quarantine-board.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.read-quarantine-board.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.read-quarantine-board.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(260, 340), 2,
                RpgUiLocalization.Get("world.quest.mc.read-quarantine-board.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.observe-escort-roster", RpgWorldMapId.MineCamp, "mc.escort-barracks",
                RpgUiLocalization.Get("world.quest.mc.observe-escort-roster.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.observe-escort-roster.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.observe-escort-roster.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.observe-escort-roster.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(760, 360), 2,
                RpgUiLocalization.Get("world.quest.mc.observe-escort-roster.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.map-tower-sightlines", RpgWorldMapId.MineCamp, "mc.patrol-tower",
                RpgUiLocalization.Get("world.quest.mc.map-tower-sightlines.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.map-tower-sightlines.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.map-tower-sightlines.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.map-tower-sightlines.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(1140, 260), 2,
                RpgUiLocalization.Get("world.quest.mc.map-tower-sightlines.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.check-supply-ledger", RpgWorldMapId.MineCamp, "mc.supply-ledger",
                RpgUiLocalization.Get("world.quest.mc.check-supply-ledger.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.check-supply-ledger.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.check-supply-ledger.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.check-supply-ledger.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1560, 340), 2,
                RpgUiLocalization.Get("world.quest.mc.check-supply-ledger.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.salvage-lamp-oil", RpgWorldMapId.MineCamp, "mc.salt-coal-yard",
                RpgUiLocalization.Get("world.quest.mc.salvage-lamp-oil.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.salvage-lamp-oil.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.salvage-lamp-oil.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.salvage-lamp-oil.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(1860, 300), 1,
                RpgUiLocalization.Get("world.quest.mc.salvage-lamp-oil.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.borrow-wrench-set", RpgWorldMapId.MineCamp, "mc.tool-forge",
                RpgUiLocalization.Get("world.quest.mc.borrow-wrench-set.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.borrow-wrench-set.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.borrow-wrench-set.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.borrow-wrench-set.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(1920, 560), 2,
                RpgUiLocalization.Get("world.quest.mc.borrow-wrench-set.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.time-shift-bell", RpgWorldMapId.MineCamp, "mc.shift-corridor",
                RpgUiLocalization.Get("world.quest.mc.time-shift-bell.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.time-shift-bell.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.time-shift-bell.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.time-shift-bell.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.WitnessEcho, new Vector2Int(960, 680), 2,
                RpgUiLocalization.Get("world.quest.mc.time-shift-bell.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.deliver-dorm-letters", RpgWorldMapId.MineCamp, "mc.miner-dormitory",
                RpgUiLocalization.Get("world.quest.mc.deliver-dorm-letters.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.deliver-dorm-letters.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.deliver-dorm-letters.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.deliver-dorm-letters.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(480, 680), 2,
                RpgUiLocalization.Get("world.quest.mc.deliver-dorm-letters.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.check-water-ration", RpgWorldMapId.MineCamp, "mc.canteen-kitchen",
                RpgUiLocalization.Get("world.quest.mc.check-water-ration.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.check-water-ration.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.check-water-ration.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.check-water-ration.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SalvageSupply, new Vector2Int(320, 880), 2,
                RpgUiLocalization.Get("world.quest.mc.check-water-ration.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.unlock-rail-switch", RpgWorldMapId.MineCamp, "mc.ore-turntable",
                RpgUiLocalization.Get("world.quest.mc.unlock-rail-switch.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.unlock-rail-switch.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.unlock-rail-switch.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.unlock-rail-switch.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ClearHazard, new Vector2Int(1420, 740), 2,
                RpgUiLocalization.Get("world.quest.mc.unlock-rail-switch.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.test-air-draft", RpgWorldMapId.MineCamp, "mc.vent-shaft-north",
                RpgUiLocalization.Get("world.quest.mc.test-air-draft.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.test-air-draft.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.test-air-draft.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.test-air-draft.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.SurveyRoute, new Vector2Int(540, 1220), 2,
                RpgUiLocalization.Get("world.quest.mc.test-air-draft.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.clear-evac-barricade", RpgWorldMapId.MineCamp, "mc.upper-evac-gallery",
                RpgUiLocalization.Get("world.quest.mc.clear-evac-barricade.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.clear-evac-barricade.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.clear-evac-barricade.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.clear-evac-barricade.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ClearHazard, new Vector2Int(980, 1240), 2,
                RpgUiLocalization.Get("world.quest.mc.clear-evac-barricade.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.verify-hoist-brake", RpgWorldMapId.MineCamp, "mc.hoist-control",
                RpgUiLocalization.Get("world.quest.mc.verify-hoist-brake.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.verify-hoist-brake.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.verify-hoist-brake.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.verify-hoist-brake.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.ActivateBeacon, new Vector2Int(1360, 1220), 2,
                RpgUiLocalization.Get("world.quest.mc.verify-hoist-brake.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.inspect-main-pump", RpgWorldMapId.MineCamp, "mc.main-pump-hall",
                RpgUiLocalization.Get("world.quest.mc.inspect-main-pump.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.inspect-main-pump.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.inspect-main-pump.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.inspect-main-pump.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1720, 1080), 2,
                RpgUiLocalization.Get("world.quest.mc.inspect-main-pump.reward", RpgUiLocalization.Chinese)),
            new RpgLandmarkQuestDefinition("q.mc.read-three-hour-window", RpgWorldMapId.MineCamp, "mc.pressure-alcove",
                RpgUiLocalization.Get("world.quest.mc.read-three-hour-window.title", RpgUiLocalization.English),
                RpgUiLocalization.Get("world.quest.mc.read-three-hour-window.title", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.read-three-hour-window.objective", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("world.quest.mc.read-three-hour-window.objective", RpgUiLocalization.English),
                RpgLandmarkQuestKind.InspectClue, new Vector2Int(1920, 960), 2,
                RpgUiLocalization.Get("world.quest.mc.read-three-hour-window.reward", RpgUiLocalization.Chinese))
        };

        public static IReadOnlyList<RpgMapLandmarkMarker> GetMarkers(RpgWorldMapId mapId)
        {
            switch (mapId)
            {
                case RpgWorldMapId.EchoWell: return EchoWellMarkers;
                case RpgWorldMapId.RedSaltHarbor: return RedSaltHarborMarkers;
                case RpgWorldMapId.WhitewaterCrossing: return WhitewaterMarkers;
                case RpgWorldMapId.MineCamp: return MineCampMarkers;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "Unknown map id.");
            }
        }

        public static IReadOnlyList<RpgLandmarkQuestDefinition> GetQuests(RpgWorldMapId mapId)
        {
            switch (mapId)
            {
                case RpgWorldMapId.EchoWell: return EchoWellQuests;
                case RpgWorldMapId.RedSaltHarbor: return RedSaltHarborQuests;
                case RpgWorldMapId.WhitewaterCrossing: return WhitewaterQuests;
                case RpgWorldMapId.MineCamp: return MineCampQuests;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "Unknown map id.");
            }
        }

        public static bool TryGetMarker(RpgWorldMapId mapId, string markerId,
            out RpgMapLandmarkMarker marker)
        {
            if (!string.IsNullOrEmpty(markerId))
            {
                IReadOnlyList<RpgMapLandmarkMarker> list = GetMarkers(mapId);
                for (int i = 0; i < list.Count; i++)
                {
                    if (string.Equals(list[i].Id, markerId, StringComparison.Ordinal))
                    {
                        marker = list[i];
                        return true;
                    }
                }
            }
            marker = default;
            return false;
        }

        public static bool TryGetQuest(RpgWorldMapId mapId, string questId,
            out RpgLandmarkQuestDefinition quest)
        {
            if (!string.IsNullOrEmpty(questId))
            {
                IReadOnlyList<RpgLandmarkQuestDefinition> list = GetQuests(mapId);
                for (int i = 0; i < list.Count; i++)
                {
                    if (string.Equals(list[i].QuestId, questId, StringComparison.Ordinal))
                    {
                        quest = list[i];
                        return true;
                    }
                }
            }
            quest = default;
            return false;
        }
    }

    /// <summary>
    /// Tracks discovered landmarks, unlocked fast-travel beacons, landmark quest
    /// progress, and live wayfinding compass readings on a world-map map.
    /// </summary>
    public sealed class RpgMapExplorationTracker
    {
        public RpgWorldMapId MapId { get; }
        private readonly IReadOnlyList<RpgMapLandmarkMarker> markers;
        private readonly IReadOnlyList<RpgLandmarkQuestDefinition> quests;
        private readonly HashSet<string> discoveredMarkers = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> questProgress = new Dictionary<string, int>(StringComparer.Ordinal);
        private string trackedQuestId = string.Empty;
        private string trackedMarkerId = string.Empty;

        public RpgMapExplorationTracker(RpgWorldMapId mapId)
        {
            MapId = mapId;
            markers = RpgWorldLandmarkCatalog.GetMarkers(mapId);
            quests = RpgWorldLandmarkCatalog.GetQuests(mapId);
        }

        public int TotalMarkerCount => markers.Count;
        public int DiscoveredMarkerCount => discoveredMarkers.Count;
        public int TotalQuestCount => quests.Count;
        public string TrackedQuestId => trackedQuestId;
        public string TrackedMarkerId => trackedMarkerId;

        public int CompletedQuestCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < quests.Count; i++)
                {
                    if (GetQuestState(quests[i].QuestId) == RpgLandmarkQuestState.Completed)
                        count++;
                }
                return count;
            }
        }

        public bool IsMarkerDiscovered(string markerId)
        {
            return !string.IsNullOrEmpty(markerId) && discoveredMarkers.Contains(markerId);
        }

        public bool TryDiscoverMarker(string markerId)
        {
            if (!RpgWorldLandmarkCatalog.TryGetMarker(MapId, markerId, out _))
                return false;
            return discoveredMarkers.Add(markerId);
        }

        public int DiscoverMarkersInRange(Vector2 playerTile)
        {
            if (float.IsNaN(playerTile.x) || float.IsInfinity(playerTile.x) ||
                float.IsNaN(playerTile.y) || float.IsInfinity(playerTile.y))
                return 0;

            int newlyDiscovered = 0;
            for (int i = 0; i < markers.Count; i++)
            {
                RpgMapLandmarkMarker marker = markers[i];
                if (discoveredMarkers.Contains(marker.Id))
                    continue;
                float dx = playerTile.x - marker.Tile.x;
                float dy = playerTile.y - marker.Tile.y;
                float radius = Mathf.Max(1f, marker.DiscoveryRadiusTiles);
                if (dx * dx + dy * dy <= radius * radius)
                {
                    discoveredMarkers.Add(marker.Id);
                    newlyDiscovered++;
                }
            }
            return newlyDiscovered;
        }

        public bool TryGetFastTravelDestination(string markerId, out Vector2Int destination)
        {
            destination = default;
            if (!IsMarkerDiscovered(markerId) ||
                !RpgWorldLandmarkCatalog.TryGetMarker(MapId, markerId, out RpgMapLandmarkMarker marker) ||
                !marker.SupportsFastTravel)
                return false;
            destination = marker.Tile;
            return true;
        }

        public int GetQuestProgress(string questId)
        {
            if (string.IsNullOrEmpty(questId))
                return 0;
            return questProgress.TryGetValue(questId, out int steps) ? steps : 0;
        }

        public RpgLandmarkQuestState GetQuestState(string questId)
        {
            if (!RpgWorldLandmarkCatalog.TryGetQuest(MapId, questId, out RpgLandmarkQuestDefinition quest))
                return RpgLandmarkQuestState.Available;
            int steps = GetQuestProgress(questId);
            if (steps <= 0) return RpgLandmarkQuestState.Available;
            return steps >= quest.RequiredSteps
                ? RpgLandmarkQuestState.Completed
                : RpgLandmarkQuestState.InProgress;
        }

        public bool TryAdvanceQuest(string questId, int deltaSteps = 1)
        {
            if (deltaSteps <= 0 ||
                !RpgWorldLandmarkCatalog.TryGetQuest(MapId, questId, out RpgLandmarkQuestDefinition quest))
                return false;
            int current = GetQuestProgress(questId);
            if (current >= quest.RequiredSteps)
                return false;
            // Bound the increment before adding so an oversized request cannot
            // wrap a partially completed quest into negative saved progress.
            int next = current + Math.Min(deltaSteps, quest.RequiredSteps - current);
            questProgress[questId] = next;
            discoveredMarkers.Add(quest.MarkerId);
            ReleaseCompletedQuestTracking();
            return true;
        }

        public bool TrySetTrackedQuest(string questId)
        {
            if (!RpgWorldLandmarkCatalog.TryGetQuest(MapId, questId, out RpgLandmarkQuestDefinition quest) ||
                GetQuestState(questId) == RpgLandmarkQuestState.Completed)
                return false;
            trackedQuestId = quest.QuestId;
            trackedMarkerId = quest.MarkerId;
            return true;
        }

        public bool TrySetTrackedMarker(string markerId)
        {
            if (!RpgWorldLandmarkCatalog.TryGetMarker(MapId, markerId, out RpgMapLandmarkMarker marker))
                return false;
            trackedMarkerId = marker.Id;
            // An explicit marker selection remains useful for revisiting a finished site.
            trackedQuestId = GetQuestState(marker.LinkedQuestId) == RpgLandmarkQuestState.Completed
                ? string.Empty : marker.LinkedQuestId;
            return true;
        }

        public bool TryGetWayfindingReading(Vector2 fromTile, out RpgWayfindingReading reading)
        {
            reading = default;
            if (float.IsNaN(fromTile.x) || float.IsInfinity(fromTile.x) ||
                float.IsNaN(fromTile.y) || float.IsInfinity(fromTile.y))
                return false;

            if (!string.IsNullOrEmpty(trackedQuestId) &&
                RpgWorldLandmarkCatalog.TryGetQuest(MapId, trackedQuestId, out RpgLandmarkQuestDefinition quest) &&
                GetQuestState(quest.QuestId) != RpgLandmarkQuestState.Completed)
            {
                reading = BuildReading(quest.QuestId, quest.TitleZh, fromTile, quest.TargetTile);
                return true;
            }

            if (!string.IsNullOrEmpty(trackedMarkerId) &&
                RpgWorldLandmarkCatalog.TryGetMarker(MapId, trackedMarkerId, out RpgMapLandmarkMarker marker))
            {
                reading = BuildReading(marker.Id, marker.TitleZh, fromTile, marker.Tile);
                return true;
            }

            if (TryFindNearestUndiscoveredMarker(fromTile, out RpgMapLandmarkMarker nearest, out _))
            {
                reading = BuildReading(nearest.Id, nearest.TitleZh, fromTile, nearest.Tile);
                return true;
            }

            return false;
        }

        public bool TryFindNearestUndiscoveredMarker(Vector2 fromTile,
            out RpgMapLandmarkMarker nearest, out float distanceTiles)
        {
            nearest = default;
            distanceTiles = 0f;
            if (float.IsNaN(fromTile.x) || float.IsInfinity(fromTile.x) ||
                float.IsNaN(fromTile.y) || float.IsInfinity(fromTile.y))
                return false;

            float bestSq = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < markers.Count; i++)
            {
                RpgMapLandmarkMarker marker = markers[i];
                if (discoveredMarkers.Contains(marker.Id))
                    continue;
                float dx = marker.Tile.x - fromTile.x;
                float dy = marker.Tile.y - fromTile.y;
                float distSq = dx * dx + dy * dy;
                if (distSq < bestSq)
                {
                    bestSq = distSq;
                    nearest = marker;
                    found = true;
                }
            }

            if (!found)
                return false;
            distanceTiles = Mathf.Sqrt(bestSq);
            return true;
        }

        public bool TrySave(Action<string, int> setInt)
        {
            if (setInt == null)
                return false;
            for (int i = 0; i < markers.Count; i++)
            {
                string id = markers[i].Id;
                setInt(MarkerDiscoveryKey(id), discoveredMarkers.Contains(id) ? 1 : 0);
            }
            for (int i = 0; i < quests.Count; i++)
            {
                string qid = quests[i].QuestId;
                setInt(QuestProgressKey(qid), GetQuestProgress(qid));
            }
            return true;
        }

        public bool TryLoad(Func<string, int> getInt)
        {
            if (getInt == null)
                return false;
            discoveredMarkers.Clear();
            questProgress.Clear();
            for (int i = 0; i < markers.Count; i++)
            {
                string id = markers[i].Id;
                if (getInt(MarkerDiscoveryKey(id)) == 1)
                    discoveredMarkers.Add(id);
            }
            for (int i = 0; i < quests.Count; i++)
            {
                RpgLandmarkQuestDefinition quest = quests[i];
                int raw = getInt(QuestProgressKey(quest.QuestId));
                if (raw > 0)
                {
                    int clamped = raw > quest.RequiredSteps ? quest.RequiredSteps : raw;
                    questProgress[quest.QuestId] = clamped;
                    discoveredMarkers.Add(quest.MarkerId);
                }
            }
            ReleaseCompletedQuestTracking();
            return true;
        }

        private void ReleaseCompletedQuestTracking()
        {
            if (string.IsNullOrEmpty(trackedQuestId) ||
                GetQuestState(trackedQuestId) != RpgLandmarkQuestState.Completed)
                return;

            // A completed quest must not fall back to its own already visited marker.
            trackedQuestId = string.Empty;
            trackedMarkerId = string.Empty;
        }

        public static string MarkerDiscoveryKey(string markerId)
        {
            return "rpg.world.marker." + markerId;
        }

        public static string QuestProgressKey(string questId)
        {
            return "rpg.world.quest." + questId;
        }

        private static RpgWayfindingReading BuildReading(string id, string titleZh,
            Vector2 fromTile, Vector2Int targetTile)
        {
            float dx = targetTile.x - fromTile.x;
            float dy = targetTile.y - fromTile.y;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            return new RpgWayfindingReading(id, titleZh, targetTile, dist,
                FormatCompassDirectionZh(dx, dy));
        }

        public static string FormatCompassDirectionZh(float dx, float dy)
        {
            if (float.IsNaN(dx) || float.IsInfinity(dx) ||
                float.IsNaN(dy) || float.IsInfinity(dy))
                return "当前位置";
            if (dx * dx + dy * dy < 0.25f)
                return "已抵达";
            float angleDeg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            if (angleDeg < 0f) angleDeg += 360f;
            if (angleDeg >= 337.5f || angleDeg < 22.5f) return "正东";
            if (angleDeg < 67.5f) return "东北";
            if (angleDeg < 112.5f) return "正北";
            if (angleDeg < 157.5f) return "西北";
            if (angleDeg < 202.5f) return "正西";
            if (angleDeg < 247.5f) return "西南";
            if (angleDeg < 292.5f) return "正南";
            return "东南";
        }
    }
}
