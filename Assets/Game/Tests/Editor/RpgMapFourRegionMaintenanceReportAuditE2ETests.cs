using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    [TestFixture]
    public sealed class RpgMapFourRegionMaintenanceReportAuditE2ETests
    {
        [Test]
        public void AllFourRegions_LivePortalGraphAndHealthSnapshot_PassStrictDirectedConnectivityAndInventoryParity()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions at world-map scale.");

            var allMaps = new List<RpgWorldMapId>(specs.Count);
            var allRoutes = new List<RpgMapRegionRouteDef>();
            long expectedTiles = 0;
            int expectedDistricts = 0;
            int expectedBounties = 0;
            int expectedThreats = 0;

            foreach (RpgExpandedMapSpec spec in specs)
            {
                allMaps.Add(spec.MapId);
                expectedTiles += (long)spec.ExpandedWidth * spec.ExpandedHeight;
                expectedDistricts += RpgMapDistrictCatalog.GetDistricts(spec.MapId).Count;
                expectedBounties += RpgMapBountyAndSupplyCatalog.GetBounties(spec.MapId).Count;
                expectedThreats += RpgMapBestiaryCatalog.GetProfiles(spec.MapId).Count;

                List<RpgMapRegionRouteDef> routes = RpgMapWorldAtlasPortalService.GetConnectedRegions(spec.MapId);
                Assert.Greater(routes.Count, 0, $"Region {spec.MapId} must expose at least one outgoing portal route.");
                allRoutes.AddRange(routes);
            }

            Assert.IsTrue(
                RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(allMaps, allRoutes),
                "Live 4-region portal graph must be strongly connected.");

            RpgMapStudioHealthSnapshot snapshot = RpgMapMaintenanceReport.Generate();
            Assert.IsTrue(snapshot.IsHealthy, snapshot.FormattedReport);
            Assert.AreEqual(0, snapshot.SpatialIssueCount);
            Assert.AreEqual(0, snapshot.ContentAuditErrorCount);
            Assert.AreEqual(0, snapshot.MetaSystemAuditErrorCount);
            Assert.AreEqual(expectedTiles, snapshot.TotalTiles);
            Assert.AreEqual(expectedDistricts, snapshot.TotalDistricts);
            Assert.AreEqual(expectedBounties, snapshot.TotalBounties);
            Assert.AreEqual(expectedThreats, snapshot.TotalThreatProfiles);
            Assert.AreEqual(allRoutes.Count, snapshot.TotalRegionRoutes);
            Assert.AreEqual(RpgMapSaveSlotManager.AllSlots.Count, snapshot.TotalSaveSlots);
            Assert.AreEqual(RpgMapExpeditionMilestoneService.AllMilestones.Count, snapshot.TotalExpeditionMilestones);
            Assert.AreEqual(RpgMapBountyAndSupplyCatalog.GetCampSupplies().Count, snapshot.TotalCampSupplies);
            StringAssert.Contains("Status: HEALTHY", snapshot.FormattedReport);
            StringAssert.Contains("spatial=0, content=0, meta=0", snapshot.FormattedReport);
        }

        [Test]
        public void AllFourRegions_DirectedConnectivityGuard_RejectsNullEmptyDuplicatesAndBrokenReturnCycle()
        {
            var fourMaps = new[]
            {
                RpgWorldMapId.Soundwell,
                RpgWorldMapId.RedSaltHarbor,
                RpgWorldMapId.WhitewaterCrossing,
                RpgWorldMapId.MineCamp
            };

            var emptyRoutes = new List<RpgMapRegionRouteDef>();
            Assert.IsFalse(RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(null, emptyRoutes));
            Assert.IsFalse(RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(fourMaps, null));
            Assert.IsFalse(RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(new RpgWorldMapId[0], emptyRoutes));
            Assert.IsFalse(RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(
                new[] { RpgWorldMapId.Soundwell, RpgWorldMapId.Soundwell }, emptyRoutes));

            var chainRoutes = new List<RpgMapRegionRouteDef>
            {
                new RpgMapRegionRouteDef("r1", RpgWorldMapId.Soundwell, RpgWorldMapId.RedSaltHarbor, "声井至赤盐港", 30, ""),
                new RpgMapRegionRouteDef("r2", RpgWorldMapId.RedSaltHarbor, RpgWorldMapId.WhitewaterCrossing, "赤盐港至白水渡", 30, ""),
                new RpgMapRegionRouteDef("r3", RpgWorldMapId.WhitewaterCrossing, RpgWorldMapId.MineCamp, "白水渡至矿营", 30, "")
            };

            Assert.IsFalse(
                RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(fourMaps, chainRoutes),
                "Open 4-region chain without return edge must fail strong connectivity.");

            chainRoutes.Add(new RpgMapRegionRouteDef("r4", RpgWorldMapId.MineCamp, RpgWorldMapId.Soundwell, "矿营回声井", 30, ""));
            Assert.IsTrue(
                RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(fourMaps, chainRoutes),
                "Closed 4-region directed cycle must pass strong connectivity.");
        }
    }
}
