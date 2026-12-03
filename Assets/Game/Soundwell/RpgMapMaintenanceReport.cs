using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rpg.Soundwell
{
    public sealed class RpgMapStudioHealthSnapshot
    {
        public long TotalTiles { get; set; }
        public int TotalChunks { get; set; }
        public int TotalLandmarks { get; set; }
        public int TotalCaches { get; set; }
        public int TotalShortcuts { get; set; }
        public int TotalFieldNpcs { get; set; }
        public int TotalStorySpots { get; set; }
        public int TotalAmbientZones { get; set; }
        public int TotalDistricts { get; set; }
        public int TotalBounties { get; set; }
        public int TotalCampSupplies { get; set; }
        public int TotalThreatProfiles { get; set; }
        public int TotalRegionRoutes { get; set; }
        public int TotalSaveSlots { get; set; }
        public int TotalExpeditionMilestones { get; set; }
        public int SpatialIssueCount { get; set; }
        public int ContentAuditErrorCount { get; set; }
        public int MetaSystemAuditErrorCount { get; set; }
        public string FormattedReport { get; set; } = string.Empty;

        public bool IsHealthy =>
            SpatialIssueCount == 0 &&
            ContentAuditErrorCount == 0 &&
            MetaSystemAuditErrorCount == 0;
    }

    /// <summary>
    /// Studio-grade one-click maintenance and health report generator for the entire
    /// world-map RPG world. Unifies spatial/memory integrity checks, cross-system
    /// enriched content auditing, meta-system checks (4-region portal graph, regional
    /// reputation, multi-slot save keys, and cross-map expedition milestones), and a
    /// Unity Editor Tools menu entry.
    /// </summary>
    public static class RpgMapMaintenanceReport
    {
        public static RpgMapStudioHealthSnapshot Generate()
        {
            List<RpgMapValidationIssue> spatialIssues = RpgMapIntegrityValidator.ValidateAllFourMaps();
            RpgMapContentAuditReport contentAudit = RpgMapEnrichedContentAuditor.AuditAllMaps();
            var metaErrors = new List<string>();

            long totalTiles = 0;
            int totalChunks = 0;
            int totalDistricts = 0;
            int totalBounties = 0;
            int totalThreatProfiles = 0;
            int totalRegionRoutes = 0;
            var allRegionRoutes = new List<RpgMapRegionRouteDef>();
            var allRegionMaps = new List<RpgWorldMapId>();

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                RpgExpandedMapSpec spec = specs[i];
                allRegionMaps.Add(spec.MapId);
                totalTiles += (long)spec.ExpandedWidth * spec.ExpandedHeight;
                totalChunks += (spec.ExpandedWidth / RpgLargeMapChunkRenderer.ChunkSizeTiles) *
                               (spec.ExpandedHeight / RpgLargeMapChunkRenderer.ChunkSizeTiles);
                totalDistricts += RpgMapDistrictCatalog.GetDistricts(spec.MapId).Count;
                totalBounties += RpgMapBountyAndSupplyCatalog.GetBounties(spec.MapId).Count;
                totalThreatProfiles += RpgMapBestiaryCatalog.GetProfiles(spec.MapId).Count;

                List<RpgMapRegionRouteDef> routes = RpgMapWorldAtlasPortalService.GetConnectedRegions(spec.MapId);
                totalRegionRoutes += routes.Count;
                for (int r = 0; r < routes.Count; r++)
                {
                    allRegionRoutes.Add(routes[r]);
                    if (routes[r].TravelMinutesInGame <= 0 || string.IsNullOrWhiteSpace(routes[r].RouteNameZh))
                    {
                        metaErrors.Add("Invalid WorldAtlas route: " + routes[r].RouteId);
                    }
                }

                string repKey = RpgMapRegionalReputationService.ReputationKey(spec.MapId);
                if (!RpgMapEnrichedContentAuditor.IsSafeWorldKey(repKey))
                {
                    metaErrors.Add("Unsafe reputation key: " + repKey);
                }

                if (string.IsNullOrWhiteSpace(RpgMapRegionalReputationService.GetFactionNameZh(spec.MapId)) ||
                    string.IsNullOrWhiteSpace(RpgMapRegionalReputationService.GetSwornHonorTitleZh(spec.MapId)))
                {
                    metaErrors.Add("Missing faction name or honor title for map: " + spec.MapId);
                }
            }

            // This is a directed route graph. Every region must be able to
            // reach every other region; a BFS from Soundwell alone would miss
            // missing return routes and incorrectly report strong connectivity.
            if (!AreRegionRoutesStronglyConnected(allRegionMaps, allRegionRoutes))
            {
                metaErrors.Add("WorldAtlas directed portal graph is not strongly connected across " +
                               specs.Count + " regions.");
            }

            // Verify multi-slot save keys.
            IReadOnlyList<RpgMapSaveSlotId> saveSlots = RpgMapSaveSlotManager.AllSlots;
            var seenSaveKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < saveSlots.Count; i++)
            {
                string key = RpgMapSaveSlotManager.GetStorageKey(saveSlots[i]);
                if (!RpgMapEnrichedContentAuditor.IsSafeWorldKey(key) || !seenSaveKeys.Add(key))
                {
                    metaErrors.Add("Invalid or duplicate save slot key: " + key);
                }
            }

            // Verify cross-map expedition milestones.
            IReadOnlyList<RpgMapExpeditionMilestoneDef> milestones =
                RpgMapExpeditionMilestoneService.AllMilestones;
            var seenMilestoneIds = new HashSet<string>(StringComparer.Ordinal);
            var seenMilestoneKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < milestones.Count; i++)
            {
                RpgMapExpeditionMilestoneDef m = milestones[i];
                if (string.IsNullOrWhiteSpace(m.Id) || !seenMilestoneIds.Add(m.Id))
                {
                    metaErrors.Add("Invalid or duplicate milestone id: " + m.Id);
                }

                if (!RpgMapEnrichedContentAuditor.IsSafeWorldKey(m.MakinomKey) ||
                    !seenMilestoneKeys.Add(m.MakinomKey))
                {
                    metaErrors.Add("Invalid or duplicate milestone key: " + m.MakinomKey);
                }

                if (m.TargetCount <= 0 || m.SaltSilverReward <= 0 || string.IsNullOrWhiteSpace(m.TitleZh))
                {
                    metaErrors.Add("Invalid milestone target/reward/title: " + m.Id);
                }
            }

            int totalCampSupplies = RpgMapBountyAndSupplyCatalog.GetCampSupplies().Count;

            var snapshot = new RpgMapStudioHealthSnapshot
            {
                TotalTiles = totalTiles,
                TotalChunks = totalChunks,
                TotalLandmarks = contentAudit.TotalLandmarks,
                TotalCaches = contentAudit.TotalCaches,
                TotalShortcuts = contentAudit.TotalShortcuts,
                TotalFieldNpcs = contentAudit.TotalFieldNpcs,
                TotalStorySpots = contentAudit.TotalStorySpots,
                TotalAmbientZones = contentAudit.TotalAmbientZones,
                TotalDistricts = totalDistricts,
                TotalBounties = totalBounties,
                TotalCampSupplies = totalCampSupplies,
                TotalThreatProfiles = totalThreatProfiles,
                TotalRegionRoutes = totalRegionRoutes,
                TotalSaveSlots = saveSlots.Count,
                TotalExpeditionMilestones = milestones.Count,
                SpatialIssueCount = spatialIssues.Count,
                ContentAuditErrorCount = contentAudit.Errors.Count,
                MetaSystemAuditErrorCount = metaErrors.Count
            };

            var sb = new StringBuilder(640);
            sb.AppendLine("=== RPG world-map World Studio Maintenance Report ===");
            sb.AppendLine("Status: " + (snapshot.IsHealthy ? "HEALTHY" : "ISSUES_FOUND"));
            sb.AppendLine("Scale: " + snapshot.TotalTiles + " tiles / " + snapshot.TotalChunks + " chunks (4 maps)");
            sb.AppendLine("World POIs: " + snapshot.TotalLandmarks + " landmarks, " +
                          snapshot.TotalCaches + " caches, " +
                          snapshot.TotalShortcuts + " shortcuts, " +
                          snapshot.TotalFieldNpcs + " field NPCs, " +
                          snapshot.TotalStorySpots + " story spots, " +
                          snapshot.TotalAmbientZones + " ambient zones");
            sb.AppendLine("Systems: " + snapshot.TotalDistricts + " districts, " +
                          snapshot.TotalBounties + " bounties, " +
                          snapshot.TotalCampSupplies + " camp supplies, " +
                          snapshot.TotalThreatProfiles + " threat profiles");
            sb.AppendLine("Meta Systems: " + snapshot.TotalRegionRoutes + " region routes, " +
                          snapshot.TotalSaveSlots + " save slots, " +
                          snapshot.TotalExpeditionMilestones + " expedition milestones");
            sb.AppendLine("Audit Errors: spatial=" + snapshot.SpatialIssueCount +
                          ", content=" + snapshot.ContentAuditErrorCount +
                          ", meta=" + snapshot.MetaSystemAuditErrorCount);

            for (int i = 0; i < spatialIssues.Count; i++)
            {
                sb.AppendLine("  [SPATIAL] " + spatialIssues[i]);
            }

            for (int i = 0; i < contentAudit.Errors.Count; i++)
            {
                sb.AppendLine("  [CONTENT] " + contentAudit.Errors[i]);
            }

            for (int i = 0; i < metaErrors.Count; i++)
            {
                sb.AppendLine("  [META] " + metaErrors[i]);
            }

            snapshot.FormattedReport = sb.ToString();
            return snapshot;
        }

        /// <summary>
        /// Checks the directed portal graph from every region, not just the
        /// starting area. Missing reverse connections must fail the audit.
        /// </summary>
        public static bool AreRegionRoutesStronglyConnected(
            IReadOnlyList<RpgWorldMapId> mapIds,
            IReadOnlyList<RpgMapRegionRouteDef> routes)
        {
            if (mapIds == null || routes == null || mapIds.Count == 0)
            {
                return false;
            }

            var expected = new HashSet<RpgWorldMapId>(mapIds);
            if (expected.Count != mapIds.Count)
            {
                return false;
            }

            for (int start = 0; start < mapIds.Count; start++)
            {
                var reached = new HashSet<RpgWorldMapId> { mapIds[start] };
                var queue = new Queue<RpgWorldMapId>();
                queue.Enqueue(mapIds[start]);
                while (queue.Count > 0)
                {
                    RpgWorldMapId current = queue.Dequeue();
                    for (int r = 0; r < routes.Count; r++)
                    {
                        RpgMapRegionRouteDef route = routes[r];
                        if (route.FromMap == current &&
                            expected.Contains(route.ToMap) &&
                            reached.Add(route.ToMap))
                        {
                            queue.Enqueue(route.ToMap);
                        }
                    }
                }

                if (reached.Count != expected.Count)
                {
                    return false;
                }
            }

            return true;
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/RPG world-map World/Run Full Map Maintenance Audit")]
        public static void RunMenuAudit()
        {
            RpgMapStudioHealthSnapshot report = Generate();
            if (report.IsHealthy)
            {
                Debug.Log(report.FormattedReport);
            }
            else
            {
                Debug.LogError(report.FormattedReport);
            }
        }
#endif
    }
}
