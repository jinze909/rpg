using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    public readonly struct RpgMapRoutePlan
    {
        public RpgMapRoutePlan(
            RpgWorldMapId mapId,
            Vector2Int destinationTile,
            float directWalkTiles,
            bool recommendFastTravel,
            string bestBeaconId,
            string bestBeaconTitleZh,
            Vector2Int bestBeaconTile,
            float walkAfterBeaconTiles,
            float tilesSavedByFastTravel,
            float estimatedWalkSeconds,
            float estimatedSprintSeconds,
            bool crossesDangerZone,
            string summaryZh)
        {
            MapId = mapId;
            DestinationTile = destinationTile;
            DirectWalkTiles = directWalkTiles;
            RecommendFastTravel = recommendFastTravel;
            BestBeaconId = bestBeaconId ?? string.Empty;
            BestBeaconTitleZh = bestBeaconTitleZh ?? string.Empty;
            BestBeaconTile = bestBeaconTile;
            WalkAfterBeaconTiles = walkAfterBeaconTiles;
            TilesSavedByFastTravel = tilesSavedByFastTravel;
            EstimatedWalkSeconds = estimatedWalkSeconds;
            EstimatedSprintSeconds = estimatedSprintSeconds;
            CrossesDangerZone = crossesDangerZone;
            SummaryZh = summaryZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public Vector2Int DestinationTile { get; }
        public float DirectWalkTiles { get; }
        public bool RecommendFastTravel { get; }
        public string BestBeaconId { get; }
        public string BestBeaconTitleZh { get; }
        public Vector2Int BestBeaconTile { get; }
        public float WalkAfterBeaconTiles { get; }
        public float TilesSavedByFastTravel { get; }
        public float EstimatedWalkSeconds { get; }
        public float EstimatedSprintSeconds { get; }
        public bool CrossesDangerZone { get; }
        public string SummaryZh { get; }
    }

    public readonly struct RpgMapBeaconNetworkSummary
    {
        public RpgMapBeaconNetworkSummary(
            RpgWorldMapId mapId,
            int discoveredBeaconCount,
            int totalBeaconCount,
            int undiscoveredBeaconCount,
            float coverageRatio,
            string summaryZh)
        {
            MapId = mapId;
            DiscoveredBeaconCount = discoveredBeaconCount;
            TotalBeaconCount = totalBeaconCount;
            UndiscoveredBeaconCount = undiscoveredBeaconCount;
            CoverageRatio = coverageRatio;
            SummaryZh = summaryZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public int DiscoveredBeaconCount { get; }
        public int TotalBeaconCount { get; }
        public int UndiscoveredBeaconCount { get; }
        public float CoverageRatio { get; }
        public string SummaryZh { get; }
    }

    /// <summary>
    /// Compares direct traversal vs. warping to the nearest discovered fast-travel
    /// beacon across world-map maps, estimating walk/sprint duration under active
    /// weather modifiers and flagging whether the recommended walking leg crosses
    /// near any DangerZone marker.
    /// </summary>
    public static class RpgMapFastTravelRoutePlanner
    {
        public const float BaseWalkTilesPerSecond = 6.5f;
        public const float BaseSprintTilesPerSecond = 11.5f;
        public const float DefaultFastTravelOverheadTiles = 16f;
        public const float DefaultDangerProximityTiles = 48f;

        // Route and beacon summaries are the Chinese (*Zh) channel; they read
        // the zh-Hans Rpg UI table whatever the current UI language.
        private static string Zh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        public static RpgMapBeaconNetworkSummary BuildBeaconNetworkSummary(
            RpgWorldMapId mapId,
            RpgMapExplorationTracker tracker)
        {
            if (!Enum.IsDefined(typeof(RpgWorldMapId), mapId))
            {
                return new RpgMapBeaconNetworkSummary(
                    mapId, 0, 0, 0, 0f, Zh("map.fast_travel.beacons.unknown_region"));
            }

            // A tracker from another region cannot establish this region's
            // discovery state. Do not advertise all beacons as undiscovered.
            if (tracker != null && tracker.MapId != mapId)
                return new RpgMapBeaconNetworkSummary(
                    mapId, 0, 0, 0, 0f, Zh("map.fast_travel.beacons.tracker_mismatch"));

            IReadOnlyList<RpgMapLandmarkMarker> markers = RpgWorldLandmarkCatalog.GetMarkers(mapId);
            int total = 0;
            int discovered = 0;
            for (int i = 0; i < markers.Count; i++)
            {
                RpgMapLandmarkMarker m = markers[i];
                if (!m.SupportsFastTravel)
                {
                    continue;
                }

                total++;
                if (tracker != null && tracker.IsMarkerDiscovered(m.Id))
                {
                    discovered++;
                }
            }

            int undiscovered = Math.Max(0, total - discovered);
            float ratio = total > 0 ? (float)discovered / total : 0f;
            string summaryZh = (total > 0 && discovered >= total)
                ? string.Format(Zh("map.fast_travel.beacons.all_lit"), total)
                : string.Format(Zh("map.fast_travel.beacons.lit"), discovered, total,
                  Mathf.RoundToInt(ratio * 100f));

            return new RpgMapBeaconNetworkSummary(
                mapId, discovered, total, undiscovered, ratio, summaryZh);
        }

        public static bool TryFindNearestDiscoveredBeacon(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            RpgMapExplorationTracker tracker,
            out RpgMapLandmarkMarker nearest,
            out float distanceTiles)
        {
            return TryFindNearestBeacon(mapId, playerTile, tracker, wantDiscovered: true, out nearest, out distanceTiles);
        }

        public static bool TryFindNearestUndiscoveredBeacon(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            RpgMapExplorationTracker tracker,
            out RpgMapLandmarkMarker nearest,
            out float distanceTiles)
        {
            return TryFindNearestBeacon(mapId, playerTile, tracker, wantDiscovered: false, out nearest, out distanceTiles);
        }

        public static RpgMapRoutePlan PlanRoute(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            Vector2Int destinationTile,
            RpgMapExplorationTracker tracker,
            float moveSpeedMultiplier = 1f,
            float fastTravelOverheadTiles = DefaultFastTravelOverheadTiles,
            float dangerProximityTiles = DefaultDangerProximityTiles,
            bool fastTravelLockedByEncounter = false)
        {
            // Both ends must belong to the selected expanded map. A finite
            // off-map sample can otherwise invent a route or overflow HUD distances.
            if (!Enum.IsDefined(typeof(RpgWorldMapId), mapId) ||
                !IsInsideMap(mapId, playerTile) ||
                !IsInsideMap(mapId, new Vector2(destinationTile.x, destinationTile.y)))
            {
                return new RpgMapRoutePlan(
                    mapId, destinationTile, 0f, false, string.Empty, string.Empty,
                    default, 0f, 0f, 0f, 0f, false, Zh("map.fast_travel.route.unavailable_position"));
            }

            if (tracker != null && tracker.MapId != mapId)
                return new RpgMapRoutePlan(
                    mapId, destinationTile, 0f, false, string.Empty, string.Empty,
                    default, 0f, 0f, 0f, 0f, false, Zh("map.fast_travel.route.unavailable_tracker"));

            Vector2 safePlayer = playerTile;
            Vector2 destCenter = new Vector2(destinationTile.x + 0.5f, destinationTile.y + 0.5f);
            float directDist = Vector2.Distance(safePlayer, destCenter);

            float safeSpeedMult = (!float.IsNaN(moveSpeedMultiplier) && !float.IsInfinity(moveSpeedMultiplier) && moveSpeedMultiplier > 0.1f)
                ? moveSpeedMultiplier
                : 1f;
            float overhead = (!float.IsNaN(fastTravelOverheadTiles) && !float.IsInfinity(fastTravelOverheadTiles) && fastTravelOverheadTiles >= 0f)
                ? fastTravelOverheadTiles
                : DefaultFastTravelOverheadTiles;
            float dangerRadius = (!float.IsNaN(dangerProximityTiles) && !float.IsInfinity(dangerProximityTiles) && dangerProximityTiles > 0f)
                ? dangerProximityTiles
                : DefaultDangerProximityTiles;

            IReadOnlyList<RpgMapLandmarkMarker> markers = RpgWorldLandmarkCatalog.GetMarkers(mapId);

            bool hasBeacon = false;
            string bestBeaconId = string.Empty;
            string bestBeaconTitle = string.Empty;
            Vector2Int bestBeaconTile = default;
            double bestBeaconDistSq = double.PositiveInfinity;

            if (tracker != null && !fastTravelLockedByEncounter)
            {
                for (int i = 0; i < markers.Count; i++)
                {
                    RpgMapLandmarkMarker m = markers[i];
                    if (!m.SupportsFastTravel || !tracker.IsMarkerDiscovered(m.Id))
                    {
                        continue;
                    }

                    double distSq = DistanceToBeaconSquared(destCenter, m);
                    if (!hasBeacon || distSq < bestBeaconDistSq ||
                        (distSq == bestBeaconDistSq &&
                         StringComparer.Ordinal.Compare(m.Id, bestBeaconId) < 0))
                    {
                        hasBeacon = true;
                        bestBeaconDistSq = distSq;
                        bestBeaconId = m.Id;
                        bestBeaconTitle = m.TitleZh;
                        bestBeaconTile = m.Tile;
                    }
                }
            }

            float bestBeaconWalkDist = hasBeacon ? (float)Math.Sqrt(bestBeaconDistSq) : directDist;
            bool recommendFastTravel = hasBeacon && (bestBeaconWalkDist + overhead < directDist);
            float effectiveWalkDist = recommendFastTravel ? bestBeaconWalkDist : directDist;
            float tilesSaved = recommendFastTravel ? Mathf.Max(0f, directDist - bestBeaconWalkDist) : 0f;

            Vector2 walkStart = recommendFastTravel
                ? new Vector2(bestBeaconTile.x + 0.5f, bestBeaconTile.y + 0.5f)
                : safePlayer;
            bool crossesDanger = SegmentNearAnyDangerZone(markers, walkStart, destCenter, dangerRadius);

            // Multiply in double precision so a large but finite speed
            // multiplier cannot overflow the denominator and turn a nonzero
            // walking leg into an instantaneous journey.
            float walkSeconds = (float)(effectiveWalkDist / ((double)BaseWalkTilesPerSecond * safeSpeedMult));
            float sprintSeconds = (float)(effectiveWalkDist / ((double)BaseSprintTilesPerSecond * safeSpeedMult));

            int walkTilesCeil = Mathf.CeilToInt(effectiveWalkDist);
            int savedTilesRound = Mathf.RoundToInt(tilesSaved);
            int walkSecCeil = Mathf.CeilToInt(walkSeconds);

            string summary;
            if (recommendFastTravel)
            {
                summary = string.Format(Zh("map.fast_travel.route.recommend_beacon"),
                    bestBeaconTitle, walkTilesCeil, savedTilesRound, walkSecCeil);
            }
            else if (fastTravelLockedByEncounter)
            {
                summary = string.Format(Zh("map.fast_travel.route.encounter_locked"), walkTilesCeil, walkSecCeil);
            }
            else
            {
                summary = string.Format(Zh("map.fast_travel.route.walk_closer"), walkTilesCeil, walkSecCeil);
            }

            if (crossesDanger)
            {
                summary = string.Format(Zh("map.fast_travel.route.crosses_danger"), summary);
            }

            return new RpgMapRoutePlan(
                mapId,
                destinationTile,
                directDist,
                recommendFastTravel,
                hasBeacon ? bestBeaconId : string.Empty,
                hasBeacon ? bestBeaconTitle : string.Empty,
                hasBeacon ? bestBeaconTile : default,
                hasBeacon ? bestBeaconWalkDist : directDist,
                tilesSaved,
                walkSeconds,
                sprintSeconds,
                crossesDanger,
                summary);
        }

        private static bool TryFindNearestBeacon(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            RpgMapExplorationTracker tracker,
            bool wantDiscovered,
            out RpgMapLandmarkMarker nearest,
            out float distanceTiles)
        {
            nearest = default;
            distanceTiles = 0f;
            if (!Enum.IsDefined(typeof(RpgWorldMapId), mapId) || !IsInsideMap(mapId, playerTile) ||
                tracker == null || tracker.MapId != mapId)
            {
                return false;
            }

            IReadOnlyList<RpgMapLandmarkMarker> markers = RpgWorldLandmarkCatalog.GetMarkers(mapId);
            bool found = false;
            double bestDistSq = double.PositiveInfinity;
            for (int i = 0; i < markers.Count; i++)
            {
                RpgMapLandmarkMarker m = markers[i];
                if (!m.SupportsFastTravel || tracker.IsMarkerDiscovered(m.Id) != wantDiscovered)
                {
                    continue;
                }

                double distSq = DistanceToBeaconSquared(playerTile, m);
                if (!found || distSq < bestDistSq ||
                    (distSq == bestDistSq && StringComparer.Ordinal.Compare(m.Id, nearest.Id) < 0))
                {
                    found = true;
                    bestDistSq = distSq;
                    nearest = m;
                }
            }

            if (found)
            {
                distanceTiles = (float)Math.Sqrt(bestDistSq);
            }

            return found;
        }

        // Compare actual squared distances, not approximately equal rounded
        // lengths. Stable marker IDs break only genuine geometric ties.
        private static double DistanceToBeaconSquared(Vector2 position, RpgMapLandmarkMarker marker)
        {
            double dx = (double)position.x - (marker.Tile.x + 0.5);
            double dy = (double)position.y - (marker.Tile.y + 0.5);
            return dx * dx + dy * dy;
        }

        private static bool SegmentNearAnyDangerZone(
            IReadOnlyList<RpgMapLandmarkMarker> markers,
            Vector2 start,
            Vector2 end,
            float radius)
        {
            float radiusSq = radius * radius;
            for (int i = 0; i < markers.Count; i++)
            {
                RpgMapLandmarkMarker m = markers[i];
                if (m.Category != RpgMapMarkerCategory.DangerZone)
                {
                    continue;
                }

                Vector2 point = new Vector2(m.Tile.x + 0.5f, m.Tile.y + 0.5f);
                if (PointToSegmentDistanceSq(point, start, end) <= radiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        private static float PointToSegmentDistanceSq(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f)
            {
                return (p - a).sqrMagnitude;
            }

            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 proj = a + (ab * t);
            return (p - proj).sqrMagnitude;
        }

        private static bool IsInsideMap(RpgWorldMapId mapId, Vector2 tile)
        {
            if (!IsFinite(tile))
                return false;

            RpgExpandedMapSpec spec = RpgExpandedWorldScale.GetSpec(mapId);
            return tile.x >= 0f && tile.y >= 0f &&
                   tile.x < spec.ExpandedWidth && tile.y < spec.ExpandedHeight;
        }

        private static bool IsFinite(Vector2 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x) &&
                   !float.IsNaN(v.y) && !float.IsInfinity(v.y);
        }
    }
}
