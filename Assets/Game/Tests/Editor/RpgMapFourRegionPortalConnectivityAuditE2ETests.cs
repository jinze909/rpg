using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionPortalConnectivityAuditE2ETests
    {
        [Test]
        public void AllFourRegions_DirectedPortalAuditDetectsAnyMissingOutgoingOrIncomingRegionLinks()
        {
            var mapIds = new List<RpgWorldMapId>();
            var allRoutes = new List<RpgMapRegionRouteDef>();

            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                mapIds.Add(spec.MapId);
                allRoutes.AddRange(RpgMapWorldAtlasPortalService.GetConnectedRegions(spec.MapId));
            }

            Assert.AreEqual(4, mapIds.Count);
            Assert.IsTrue(RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(mapIds, allRoutes));

            // Null, empty, and duplicate map inputs fail closed.
            Assert.IsFalse(RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(null, allRoutes));
            Assert.IsFalse(RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(mapIds, null));
            Assert.IsFalse(RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(
                Array.Empty<RpgWorldMapId>(), allRoutes));
            Assert.IsFalse(RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(
                new[] { RpgWorldMapId.Soundwell, RpgWorldMapId.Soundwell }, allRoutes));

            // Removing all outgoing or all incoming routes for any of the 4 regions breaks strong connectivity.
            for (int i = 0; i < mapIds.Count; i++)
            {
                RpgWorldMapId isolated = mapIds[i];

                var withoutOutgoing = allRoutes.FindAll(r => r.FromMap != isolated);
                Assert.IsFalse(
                    RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(mapIds, withoutOutgoing),
                    "Removing outgoing routes from " + isolated + " must fail strong connectivity.");

                var withoutIncoming = allRoutes.FindAll(r => r.ToMap != isolated);
                Assert.IsFalse(
                    RpgMapMaintenanceReport.AreRegionRoutesStronglyConnected(mapIds, withoutIncoming),
                    "Removing incoming routes to " + isolated + " must fail strong connectivity.");
            }
        }
    }
}
