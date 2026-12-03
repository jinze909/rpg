using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWorldAtlasPortalTests
    {
        [Test]
        public void RegionGraph_IsStronglyConnectedAndAtlasCoversAllFourMaps()
        {
            // BFS from Soundwell must reach all 4 maps via direct routes.
            var visited = new HashSet<RpgWorldMapId> { RpgWorldMapId.Soundwell };
            var queue = new Queue<RpgWorldMapId>();
            queue.Enqueue(RpgWorldMapId.Soundwell);

            while (queue.Count > 0)
            {
                RpgWorldMapId current = queue.Dequeue();
                List<RpgMapRegionRouteDef> routes = RpgMapWorldAtlasPortalService.GetConnectedRegions(current);
                Assert.Greater(routes.Count, 0);
                for (int i = 0; i < routes.Count; i++)
                {
                    Assert.Greater(routes[i].TravelMinutesInGame, 0);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(routes[i].RouteNameZh));
                    if (visited.Add(routes[i].ToMap))
                    {
                        queue.Enqueue(routes[i].ToMap);
                    }
                }
            }

            Assert.AreEqual(4, visited.Count);

            var store = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                [RpgMapRegionalReputationService.ReputationKey(RpgWorldMapId.RedSaltHarbor)] = 420
            };
            List<RpgMapRegionAtlasEntry> atlas = RpgMapWorldAtlasPortalService.BuildWorldAtlasOverview(store);
            Assert.AreEqual(4, atlas.Count);
        }

        [Test]
        public void ShortestRegionPathAndAtlasSummary_ComputeMultiHopRoutesRejectInvalidRegionsAndAggregateBounties()
        {
            // Invalid enum values are rejected safely.
            Assert.IsFalse(RpgMapWorldAtlasPortalService.TryFindShortestRegionPath(
                (RpgWorldMapId)255, RpgWorldMapId.Soundwell, out _));
            Assert.IsFalse(RpgMapWorldAtlasPortalService.TryFindShortestRegionPath(
                RpgWorldMapId.Soundwell, (RpgWorldMapId)255, out _));

            // Same-region path requires zero travel minutes and zero hops.
            Assert.IsTrue(RpgMapWorldAtlasPortalService.TryFindShortestRegionPath(
                RpgWorldMapId.Soundwell, RpgWorldMapId.Soundwell, out RpgMapRegionPathPlan samePlan));
            Assert.IsTrue(samePlan.IsSameRegion);
            Assert.IsFalse(samePlan.IsDirect);
            Assert.AreEqual(0, samePlan.TotalTravelMinutesInGame);
            Assert.AreEqual(0, samePlan.Hops.Count);
            StringAssert.Contains("【跨境路线】", samePlan.SummaryZh);

            // Direct hop Soundwell -> RedSaltHarbor is 1 hop / 120 minutes.
            Assert.IsTrue(RpgMapWorldAtlasPortalService.TryFindShortestRegionPath(
                RpgWorldMapId.Soundwell, RpgWorldMapId.RedSaltHarbor, out RpgMapRegionPathPlan directPlan));
            Assert.IsFalse(directPlan.IsSameRegion);
            Assert.IsTrue(directPlan.IsDirect);
            Assert.AreEqual(1, directPlan.Hops.Count);
            Assert.AreEqual(120, directPlan.TotalTravelMinutesInGame);
            Assert.AreEqual("route_sw_rsh", directPlan.Hops[0].RouteId);

            // Multi-hop Soundwell -> MineCamp picks Soundwell -> RedSaltHarbor -> MineCamp (270m < 390m).
            Assert.IsTrue(RpgMapWorldAtlasPortalService.TryFindShortestRegionPath(
                RpgWorldMapId.Soundwell, RpgWorldMapId.MineCamp, out RpgMapRegionPathPlan multiHop));
            Assert.IsFalse(multiHop.IsSameRegion);
            Assert.IsFalse(multiHop.IsDirect);
            Assert.AreEqual(2, multiHop.Hops.Count);
            Assert.AreEqual("route_sw_rsh", multiHop.Hops[0].RouteId);
            Assert.AreEqual("route_rsh_mc", multiHop.Hops[1].RouteId);
            Assert.AreEqual(270, multiHop.TotalTravelMinutesInGame);
            StringAssert.Contains("270 分钟", multiHop.SummaryZh);

            // World atlas summary aggregates all 4 regions without mutating the store.
            IReadOnlyList<RpgMapFieldBountyDef> harborBounties =
                RpgMapBountyAndSupplyCatalog.GetBounties(RpgWorldMapId.RedSaltHarbor);
            var store = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                [RpgMapRegionalReputationService.ReputationKey(RpgWorldMapId.RedSaltHarbor)] = 420,
                [RpgMapRegionalReputationService.ReputationKey(RpgWorldMapId.MineCamp)] = 150,
                [harborBounties[0].MakinomKey] = 1
            };
            int storeCountBefore = store.Count;

            RpgMapWorldAtlasSummary summary = RpgMapWorldAtlasPortalService.BuildWorldAtlasSummary(store);
            Assert.AreEqual(4, summary.TotalRegions);
            Assert.AreEqual(1, summary.TotalClaimedBounties);
            Assert.Greater(summary.TotalBounties, 1);
            Assert.AreEqual(summary.TotalBounties - 1, summary.RemainingBounties);
            Assert.AreEqual(570, summary.TotalReputationPoints);
            Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, summary.HighestReputationMap);
            StringAssert.Contains("【四境总览】", summary.SummaryZh);
            Assert.AreEqual(storeCountBefore, store.Count);
        }

        [Test]
        public void TryTravelToConnectedRegion_RejectsActiveDangerWithoutChangingMapOrClock()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                var facade = boot.Driver.Facade;
                var host = facade.Session.Host;
                RpgMapLandmarkMarker danger = default;
                bool found = false;
                foreach (RpgMapLandmarkMarker marker in host.Layout.Markers)
                {
                    if (marker.Category == RpgMapMarkerCategory.DangerZone)
                    {
                        danger = marker;
                        found = true;
                        break;
                    }
                }

                Assert.IsTrue(found);
                Assert.IsTrue(host.Bridge.TryTriggerDangerZoneEncounter(
                    danger.Id, new Vector2(danger.Tile.x + 0.5f, danger.Tile.y + 0.5f)));
                float minutes = facade.Atmosphere.TimeOfDayMinutes;
                int day = facade.Atmosphere.DayCount;
                Vector2 position = host.PlayerPosition;

                Assert.IsFalse(RpgMapWorldAtlasPortalService.TryTravelToConnectedRegion(
                    boot, RpgWorldMapId.RedSaltHarbor, out RpgMapRegionTravelResult blocked));
                Assert.IsFalse(blocked.Succeeded);
                Assert.AreEqual(RpgWorldMapId.Soundwell, facade.CurrentMapId);
                Assert.AreSame(host, facade.Session.Host);
                Assert.AreEqual(position, host.PlayerPosition);
                Assert.AreEqual(danger.Id, host.Bridge.ActiveEncounterMarkerId);
                Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                Assert.AreEqual(day, facade.Atmosphere.DayCount);
            }
        }

        [Test]
        public void TryTravelToConnectedRegion_AdvancesClockSwitchesMapAndRejectsNonAdjacentHop()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                // Soundwell -> MineCamp is not directly adjacent; must be rejected safely.
                Assert.IsFalse(RpgMapWorldAtlasPortalService.TryTravelToConnectedRegion(
                    boot, RpgWorldMapId.MineCamp, out _));
                Assert.AreEqual(RpgWorldMapId.Soundwell, boot.Driver.Facade.CurrentMapId);

                float minutesBefore = boot.Driver.Facade.Atmosphere.TimeOfDayMinutes;
                Assert.IsTrue(RpgMapWorldAtlasPortalService.TryTravelToConnectedRegion(
                    boot, RpgWorldMapId.RedSaltHarbor, out RpgMapRegionTravelResult travel));

                Assert.IsTrue(travel.Succeeded);
                Assert.AreEqual(RpgWorldMapId.Soundwell, travel.FromMap);
                Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, travel.ToMap);
                Assert.AreEqual(120, travel.TravelMinutesElapsed);
                Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual((minutesBefore + 120f) % 1440f, boot.Driver.Facade.Atmosphere.TimeOfDayMinutes, 0.1f);
                Assert.IsTrue(travel.ArrivalBannerZh.Contains("已沿"));
            }
        }
    }
}
