using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgMapWaypointCategory : byte
    {
        UndiscoveredLandmark = 1,
        UnlootedCache = 2,
        LockedShortcut = 3,
        UninspectedStorySpot = 4,
        FieldNpc = 5
    }

    public readonly struct RpgMapWaypointGuidance
    {
        public RpgMapWaypointGuidance(
            RpgMapWaypointCategory category,
            string entityId,
            string targetLabelZh,
            string districtNameZh,
            Vector2Int targetTile,
            float distanceTiles,
            string compassDirectionZh,
            bool isArrived,
            string hudReadoutZh)
        {
            Category = category;
            EntityId = entityId ?? string.Empty;
            TargetLabelZh = targetLabelZh ?? string.Empty;
            DistrictNameZh = districtNameZh ?? string.Empty;
            TargetTile = targetTile;
            DistanceTiles = distanceTiles;
            CompassDirectionZh = compassDirectionZh ?? string.Empty;
            IsArrived = isArrived;
            HudReadoutZh = hudReadoutZh ?? string.Empty;
        }

        public RpgMapWaypointCategory Category { get; }
        public string EntityId { get; }
        public string TargetLabelZh { get; }
        public string DistrictNameZh { get; }
        public Vector2Int TargetTile { get; }
        public float DistanceTiles { get; }
        public string CompassDirectionZh { get; }
        public bool IsAvailable => !string.IsNullOrEmpty(CompassDirectionZh);
        public bool IsArrived { get; }
        public string HudReadoutZh { get; }
    }

    /// <summary>
    /// Waypoint & compass navigation assistant for the world-map RPG maps.
    /// Locates the nearest actionable undiscovered landmarks, unlooted supply caches,
    /// locked shortcuts, uninspected story spots, or field NPCs and formats crisp
    /// 8-direction Chinese compass HUD readouts with district context.
    /// </summary>
    public static class RpgMapWaypointNavigator
    {
        // The navigator's readouts are the Chinese (*Zh) channel; they read
        // the zh-Hans Rpg UI table whatever the current UI language.
        private static string Zh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        public static string ResolveCompassDirectionZh(Vector2 delta)
        {
            if (float.IsNaN(delta.x) || float.IsInfinity(delta.x) ||
                float.IsNaN(delta.y) || float.IsInfinity(delta.y) ||
                (Mathf.Abs(delta.x) < 0.001f && Mathf.Abs(delta.y) < 0.001f))
            {
                return Zh("map.waypoint.compass.here");
            }

            float angleDeg = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            if (angleDeg < 0f)
            {
                angleDeg += 360f;
            }

            if (angleDeg >= 337.5f || angleDeg < 22.5f) return Zh("map.waypoint.compass.east");
            if (angleDeg < 67.5f) return Zh("map.waypoint.compass.northeast");
            if (angleDeg < 112.5f) return Zh("map.waypoint.compass.north");
            if (angleDeg < 157.5f) return Zh("map.waypoint.compass.northwest");
            if (angleDeg < 202.5f) return Zh("map.waypoint.compass.west");
            if (angleDeg < 247.5f) return Zh("map.waypoint.compass.southwest");
            if (angleDeg < 292.5f) return Zh("map.waypoint.compass.south");
            return Zh("map.waypoint.compass.southeast");
        }

        public static RpgMapWaypointGuidance BuildGuidance(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            RpgMapWaypointCategory category,
            string entityId,
            string labelZh,
            Vector2Int targetTile,
            float arrivalThresholdTiles = 8f)
        {
            Vector2 targetCenter = new Vector2(targetTile.x + 0.5f, targetTile.y + 0.5f);
            Vector2 delta = targetCenter - playerTile;
            float distance = delta.magnitude;
            string safeLabel = string.IsNullOrEmpty(labelZh) ? entityId : labelZh;
            // Both endpoints must belong to the selected region. Even a
            // finite off-map coordinate must not become a compass or arrival hint.
            if (!Enum.IsDefined(typeof(RpgMapWaypointCategory), category))
            {
                return new RpgMapWaypointGuidance(category, entityId, safeLabel,
                    string.Empty, targetTile, 0f, string.Empty, false,
                    Zh("map.waypoint.unavailable.category"));
            }

            if (!IsInsideMap(mapId, playerTile) ||
                !IsInsideMap(mapId, new Vector2(targetTile.x, targetTile.y)) ||
                float.IsNaN(distance) || float.IsInfinity(distance) || distance >= int.MaxValue)
            {
                return new RpgMapWaypointGuidance(category, entityId, safeLabel,
                    string.Empty, targetTile, 0f, string.Empty, false,
                    Zh("map.waypoint.unavailable.position"));
            }

            string compass = ResolveCompassDirectionZh(delta);
            // Invalid thresholds must never turn a distant waypoint into an arrival.
            bool arrived = !float.IsNaN(arrivalThresholdTiles) &&
                !float.IsInfinity(arrivalThresholdTiles) &&
                distance <= Math.Max(0f, arrivalThresholdTiles);

            string districtName = RpgMapDistrictCatalog.TryResolveDistrictAtTile(mapId, targetTile, out RpgMapDistrictDef dist)
                ? dist.DisplayNameZh
                : string.Empty;

            string readout;
            if (arrived)
            {
                readout = string.IsNullOrEmpty(districtName)
                    ? string.Format(Zh("map.waypoint.readout.arrived"), safeLabel)
                    : string.Format(Zh("map.waypoint.readout.arrived_district"), safeLabel, districtName);
            }
            else
            {
                // Never understate the remaining grid distance in the compass HUD.
                int distInt = Mathf.Max(1, Mathf.CeilToInt(distance));
                readout = string.IsNullOrEmpty(districtName)
                    ? string.Format(Zh("map.waypoint.readout.heading"), compass, distInt, safeLabel)
                    : string.Format(Zh("map.waypoint.readout.heading_district"), compass, distInt, safeLabel, districtName);
            }

            return new RpgMapWaypointGuidance(
                category,
                entityId,
                safeLabel,
                districtName,
                targetTile,
                distance,
                compass,
                arrived,
                readout);
        }

        public static bool TryFindNearestTarget(
            RpgMapLayout layout,
            Vector2 playerTile,
            RpgMapWaypointCategory category,
            out RpgMapWaypointGuidance guidance,
            RpgMapExplorationTracker explorationTracker = null,
            RpgMapCachesAndShortcutsController cachesCtrl = null,
            Func<string, int> getInt = null,
            float arrivalThresholdTiles = 8f)
        {
            guidance = default;
            if (layout == null || !IsInsideMap(layout.MapId, playerTile) ||
                !Enum.IsDefined(typeof(RpgMapWaypointCategory), category))
            {
                return false;
            }

            var candidates = new List<RpgMapWaypointGuidance>();
            CollectCategoryCandidates(
                layout, playerTile, category, explorationTracker, cachesCtrl, getInt, arrivalThresholdTiles, candidates);
            candidates.RemoveAll(candidate => !candidate.IsAvailable);

            if (candidates.Count == 0)
            {
                return false;
            }

            int bestIndex = 0;
            for (int i = 1; i < candidates.Count; i++)
            {
                if (candidates[i].DistanceTiles < candidates[bestIndex].DistanceTiles)
                {
                    bestIndex = i;
                }
            }

            guidance = candidates[bestIndex];
            return true;
        }

        public static List<RpgMapWaypointGuidance> FindTopNearbyPointsOfInterest(
            RpgMapLayout layout,
            Vector2 playerTile,
            int maxResults,
            RpgMapExplorationTracker explorationTracker = null,
            RpgMapCachesAndShortcutsController cachesCtrl = null,
            Func<string, int> getInt = null,
            float arrivalThresholdTiles = 8f)
        {
            var results = new List<RpgMapWaypointGuidance>();
            if (layout == null || !IsInsideMap(layout.MapId, playerTile) || maxResults <= 0)
            {
                return results;
            }

            var all = new List<RpgMapWaypointGuidance>();
            CollectCategoryCandidates(layout, playerTile, RpgMapWaypointCategory.UndiscoveredLandmark,
                explorationTracker, cachesCtrl, getInt, arrivalThresholdTiles, all);
            CollectCategoryCandidates(layout, playerTile, RpgMapWaypointCategory.UnlootedCache,
                explorationTracker, cachesCtrl, getInt, arrivalThresholdTiles, all);
            CollectCategoryCandidates(layout, playerTile, RpgMapWaypointCategory.LockedShortcut,
                explorationTracker, cachesCtrl, getInt, arrivalThresholdTiles, all);
            CollectCategoryCandidates(layout, playerTile, RpgMapWaypointCategory.UninspectedStorySpot,
                explorationTracker, cachesCtrl, getInt, arrivalThresholdTiles, all);
            CollectCategoryCandidates(layout, playerTile, RpgMapWaypointCategory.FieldNpc,
                explorationTracker, cachesCtrl, getInt, arrivalThresholdTiles, all);

            all.RemoveAll(candidate => !candidate.IsAvailable);
            all.Sort((a, b) => a.DistanceTiles.CompareTo(b.DistanceTiles));
            int count = Math.Min(maxResults, all.Count);
            for (int i = 0; i < count; i++)
            {
                results.Add(all[i]);
            }

            return results;
        }

        private static void CollectCategoryCandidates(
            RpgMapLayout layout,
            Vector2 playerTile,
            RpgMapWaypointCategory category,
            RpgMapExplorationTracker explorationTracker,
            RpgMapCachesAndShortcutsController cachesCtrl,
            Func<string, int> getInt,
            float arrivalThresholdTiles,
            List<RpgMapWaypointGuidance> output)
        {
            RpgWorldMapId mapId = layout.MapId;
            Func<string, int> read = getInt ?? (_ => 0);

            switch (category)
            {
                case RpgMapWaypointCategory.UndiscoveredLandmark:
                    // A stale tracker from a previous region cannot establish
                    // local discovery. Suppress only this category until the
                    // matching tracker is mounted; other POIs remain usable.
                    if (explorationTracker != null && explorationTracker.MapId != mapId)
                        break;

                    for (int i = 0; i < layout.Markers.Count; i++)
                    {
                        RpgMapLandmarkMarker m = layout.Markers[i];
                        // The live tracker owns discovery when present; standalone callers
                        // can still supply the persisted discovery store.
                        bool discovered = explorationTracker != null
                            ? explorationTracker.IsMarkerDiscovered(m.Id)
                            : read(RpgMapExplorationTracker.MarkerDiscoveryKey(m.Id)) == 1;
                        if (discovered)
                        {
                            continue;
                        }

                        output.Add(BuildGuidance(mapId, playerTile, category, m.Id, m.TitleZh, m.Tile, arrivalThresholdTiles));
                    }
                    break;

                case RpgMapWaypointCategory.UnlootedCache:
                    // A foreign mounted controller cannot establish local cache state.
                    if (cachesCtrl != null && cachesCtrl.MapId != mapId)
                        break;

                    IReadOnlyList<RpgSupplyCacheDef> caches = RpgMapContentCatalog.GetCaches(mapId);
                    for (int i = 0; i < caches.Count; i++)
                    {
                        RpgSupplyCacheDef c = caches[i];
                        // A mounted controller owns live cache state; the persisted
                        // reader is only a fallback for standalone guidance.
                        bool looted = cachesCtrl != null
                            ? cachesCtrl.IsCacheLooted(c.Id)
                            : read(c.MakinomKey) == 1;
                        if (looted)
                        {
                            continue;
                        }

                        output.Add(BuildGuidance(mapId, playerTile, category, c.Id, c.TitleZh, c.Tile, arrivalThresholdTiles));
                    }
                    break;

                case RpgMapWaypointCategory.LockedShortcut:
                    if (cachesCtrl != null && cachesCtrl.MapId != mapId)
                        break;

                    IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgMapContentCatalog.GetShortcuts(mapId);
                    for (int i = 0; i < shortcuts.Count; i++)
                    {
                        RpgWorldShortcutDef sc = shortcuts[i];
                        bool unlocked = cachesCtrl != null
                            ? cachesCtrl.IsShortcutUnlocked(sc.Id)
                            : read(sc.MakinomKey) == 1;
                        if (unlocked)
                        {
                            continue;
                        }

                        output.Add(BuildGuidance(mapId, playerTile, category, sc.Id, sc.TitleZh, sc.TriggerTile, arrivalThresholdTiles));
                    }
                    break;

                case RpgMapWaypointCategory.UninspectedStorySpot:
                    IReadOnlyList<RpgStorySpotDef> spots = RpgMapLivingWorldCatalog.GetStorySpots(mapId);
                    for (int i = 0; i < spots.Count; i++)
                    {
                        RpgStorySpotDef spot = spots[i];
                        if (read(spot.MakinomKey) == 1)
                        {
                            continue;
                        }

                        output.Add(BuildGuidance(mapId, playerTile, category, spot.Id, spot.TitleZh, spot.Tile, arrivalThresholdTiles));
                    }
                    break;

                case RpgMapWaypointCategory.FieldNpc:
                    IReadOnlyList<RpgFieldNpcDef> npcs = RpgMapLivingWorldCatalog.GetFieldNpcs(mapId);
                    for (int i = 0; i < npcs.Count; i++)
                    {
                        RpgFieldNpcDef npc = npcs[i];
                        // Completed rumor conversations should not permanently
                        // occupy the nearest unfinished exploration objective.
                        if (read(npc.RumorMakinomKey) == 1)
                            continue;
                        output.Add(BuildGuidance(mapId, playerTile, category, npc.Id, npc.DisplayNameZh, npc.Tile, arrivalThresholdTiles));
                    }
                    break;
            }
        }

        private static bool IsInsideMap(RpgWorldMapId mapId, Vector2 tile)
        {
            if (!Enum.IsDefined(typeof(RpgWorldMapId), mapId) || !IsFinite(tile))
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
