using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    public readonly struct RpgMapRegionRouteDef
    {
        public RpgMapRegionRouteDef(
            string routeId,
            RpgWorldMapId fromMap,
            RpgWorldMapId toMap,
            string routeNameZh,
            int travelMinutesInGame,
            string flavorNoteZh)
        {
            RouteId = routeId;
            FromMap = fromMap;
            ToMap = toMap;
            RouteNameZh = routeNameZh;
            TravelMinutesInGame = travelMinutesInGame;
            FlavorNoteZh = flavorNoteZh;
        }

        public string RouteId { get; }
        public RpgWorldMapId FromMap { get; }
        public RpgWorldMapId ToMap { get; }
        public string RouteNameZh { get; }
        public int TravelMinutesInGame { get; }
        public string FlavorNoteZh { get; }
    }

    public readonly struct RpgMapRegionTravelResult
    {
        public RpgMapRegionTravelResult(
            bool succeeded,
            RpgWorldMapId fromMap,
            RpgWorldMapId toMap,
            string routeNameZh,
            int travelMinutesElapsed,
            RpgMapAtmosphereSnapshot arrivalAtmosphere,
            string arrivalBannerZh)
        {
            Succeeded = succeeded;
            FromMap = fromMap;
            ToMap = toMap;
            RouteNameZh = routeNameZh ?? string.Empty;
            TravelMinutesElapsed = travelMinutesElapsed;
            ArrivalAtmosphere = arrivalAtmosphere;
            ArrivalBannerZh = arrivalBannerZh ?? string.Empty;
        }

        public bool Succeeded { get; }
        public RpgWorldMapId FromMap { get; }
        public RpgWorldMapId ToMap { get; }
        public string RouteNameZh { get; }
        public int TravelMinutesElapsed { get; }
        public RpgMapAtmosphereSnapshot ArrivalAtmosphere { get; }
        public string ArrivalBannerZh { get; }
    }

    public readonly struct RpgMapRegionAtlasEntry
    {
        public RpgMapRegionAtlasEntry(
            RpgWorldMapId mapId,
            string displayNameZh,
            RpgRegionalReputationSnapshot reputation,
            int claimedBounties,
            int totalBounties,
            int connectedRouteCount)
        {
            MapId = mapId;
            DisplayNameZh = displayNameZh;
            Reputation = reputation;
            ClaimedBounties = claimedBounties;
            TotalBounties = totalBounties;
            ConnectedRouteCount = connectedRouteCount;
        }

        public RpgWorldMapId MapId { get; }
        public string DisplayNameZh { get; }
        public RpgRegionalReputationSnapshot Reputation { get; }
        public int ClaimedBounties { get; }
        public int TotalBounties { get; }
        public int ConnectedRouteCount { get; }
    }

    public readonly struct RpgMapRegionPathPlan
    {
        public RpgMapRegionPathPlan(
            RpgWorldMapId fromMap,
            RpgWorldMapId toMap,
            bool isSameRegion,
            bool isDirect,
            int totalTravelMinutesInGame,
            IReadOnlyList<RpgMapRegionRouteDef> hops,
            string summaryZh)
        {
            FromMap = fromMap;
            ToMap = toMap;
            IsSameRegion = isSameRegion;
            IsDirect = isDirect;
            TotalTravelMinutesInGame = totalTravelMinutesInGame;
            Hops = hops ?? Array.Empty<RpgMapRegionRouteDef>();
            SummaryZh = summaryZh ?? string.Empty;
        }

        public RpgWorldMapId FromMap { get; }
        public RpgWorldMapId ToMap { get; }
        public bool IsSameRegion { get; }
        public bool IsDirect { get; }
        public int TotalTravelMinutesInGame { get; }
        public IReadOnlyList<RpgMapRegionRouteDef> Hops { get; }
        public string SummaryZh { get; }
    }

    public readonly struct RpgMapWorldAtlasSummary
    {
        public RpgMapWorldAtlasSummary(
            IReadOnlyList<RpgMapRegionAtlasEntry> entries,
            int totalClaimedBounties,
            int totalBounties,
            int remainingBounties,
            int totalReputationPoints,
            RpgWorldMapId highestReputationMap,
            string summaryZh)
        {
            Entries = entries ?? Array.Empty<RpgMapRegionAtlasEntry>();
            TotalClaimedBounties = totalClaimedBounties;
            TotalBounties = totalBounties;
            RemainingBounties = remainingBounties;
            TotalReputationPoints = totalReputationPoints;
            HighestReputationMap = highestReputationMap;
            SummaryZh = summaryZh ?? string.Empty;
        }

        public IReadOnlyList<RpgMapRegionAtlasEntry> Entries { get; }
        public int TotalRegions => Entries.Count;
        public int TotalClaimedBounties { get; }
        public int TotalBounties { get; }
        public int RemainingBounties { get; }
        public int TotalReputationPoints { get; }
        public RpgWorldMapId HighestReputationMap { get; }
        public string SummaryZh { get; }
    }

    /// <summary>
    /// Connects all four world-map maps (EchoWell, Red Salt Harbor, Whitewater
    /// Crossing, Mine Camp) into a bidirectional regional travel graph with in-game
    /// travel-time clock advancement, clean map switching, and a 4-region world atlas.
    /// </summary>
    public static class RpgMapWorldAtlasPortalService
    {
        private static readonly RpgMapRegionRouteDef[] BidirectionalRoutes =
        {
            new RpgMapRegionRouteDef("route_sw_rsh", RpgWorldMapId.EchoWell, RpgWorldMapId.RedSaltHarbor,
                "山径古道 · 声井至赤盐港", 120, "沿钟岭南麓下行，穿过盐雾谷直抵赤盐外港。"),
            new RpgMapRegionRouteDef("route_rsh_sw", RpgWorldMapId.RedSaltHarbor, RpgWorldMapId.EchoWell,
                "山径古道 · 赤盐港至声井", 120, "离开码头北坡，沿测绘班旧路标重返声井。"),
            new RpgMapRegionRouteDef("route_rsh_ww", RpgWorldMapId.RedSaltHarbor, RpgWorldMapId.WhitewaterCrossing,
                "赤盐官渡水路 · 港至白水渡", 90, "乘浅水驳船溯流而上，抵达白水渡西岸。"),
            new RpgMapRegionRouteDef("route_ww_rsh", RpgWorldMapId.WhitewaterCrossing, RpgWorldMapId.RedSaltHarbor,
                "赤盐官渡水路 · 白水渡至港", 90, "顺急流南下返港，途中注意暗礁标杆。"),
            new RpgMapRegionRouteDef("route_rsh_mc", RpgWorldMapId.RedSaltHarbor, RpgWorldMapId.MineCamp,
                "北口矿运山道 · 港至赤盐矿营", 150, "过北口石门坊后沿运盐车辙直进矿营南门。"),
            new RpgMapRegionRouteDef("route_mc_rsh", RpgWorldMapId.MineCamp, RpgWorldMapId.RedSaltHarbor,
                "北口矿运山道 · 矿营至赤盐港", 150, "避开护矿队外围哨楼，沿旧盐道返回港区。"),
            new RpgMapRegionRouteDef("route_ww_mc", RpgWorldMapId.WhitewaterCrossing, RpgWorldMapId.MineCamp,
                "东岸山口密径 · 白水渡至矿营", 180, "自东岸撤离山口翻越山脊，切入矿营西侧。"),
            new RpgMapRegionRouteDef("route_mc_ww", RpgWorldMapId.MineCamp, RpgWorldMapId.WhitewaterCrossing,
                "东岸山口密径 · 矿营至白水渡", 180, "沿旧矿工撤离小道穿过山梁直抵白水渡东岸。")
        };

        // Plans, banners and summaries carry Chinese *Zh records; read zh-Hans whatever the language.
        private static string CopyZh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        public static List<RpgMapRegionRouteDef> GetConnectedRegions(RpgWorldMapId fromMap)
        {
            var result = new List<RpgMapRegionRouteDef>();
            for (int i = 0; i < BidirectionalRoutes.Length; i++)
            {
                if (BidirectionalRoutes[i].FromMap == fromMap)
                {
                    result.Add(BidirectionalRoutes[i]);
                }
            }

            return result;
        }

        public static bool TryFindDirectRoute(
            RpgWorldMapId fromMap,
            RpgWorldMapId toMap,
            out RpgMapRegionRouteDef route)
        {
            for (int i = 0; i < BidirectionalRoutes.Length; i++)
            {
                if (BidirectionalRoutes[i].FromMap == fromMap && BidirectionalRoutes[i].ToMap == toMap)
                {
                    route = BidirectionalRoutes[i];
                    return true;
                }
            }

            route = default;
            return false;
        }

        public static bool TryFindShortestRegionPath(
            RpgWorldMapId fromMap,
            RpgWorldMapId toMap,
            out RpgMapRegionPathPlan plan)
        {
            plan = default;
            if (!Enum.IsDefined(typeof(RpgWorldMapId), fromMap) ||
                !Enum.IsDefined(typeof(RpgWorldMapId), toMap))
            {
                return false;
            }

            if (fromMap == toMap)
            {
                plan = new RpgMapRegionPathPlan(
                    fromMap,
                    toMap,
                    isSameRegion: true,
                    isDirect: false,
                    totalTravelMinutesInGame: 0,
                    hops: Array.Empty<RpgMapRegionRouteDef>(),
                    summaryZh: CopyZh("map.atlas.route.same_region"));
                return true;
            }

            var bestMinutes = new Dictionary<RpgWorldMapId, int> { [fromMap] = 0 };
            var bestHopCount = new Dictionary<RpgWorldMapId, int> { [fromMap] = 0 };
            var prevEdge = new Dictionary<RpgWorldMapId, RpgMapRegionRouteDef>();
            var visited = new HashSet<RpgWorldMapId>();

            while (true)
            {
                bool foundNext = false;
                RpgWorldMapId current = default;
                int currentMin = int.MaxValue;
                int currentHops = int.MaxValue;

                foreach (KeyValuePair<RpgWorldMapId, int> kvp in bestMinutes)
                {
                    if (visited.Contains(kvp.Key))
                    {
                        continue;
                    }

                    int hops = bestHopCount[kvp.Key];
                    if (!foundNext ||
                        kvp.Value < currentMin ||
                        (kvp.Value == currentMin && hops < currentHops) ||
                        (kvp.Value == currentMin && hops == currentHops && (int)kvp.Key < (int)current))
                    {
                        foundNext = true;
                        current = kvp.Key;
                        currentMin = kvp.Value;
                        currentHops = hops;
                    }
                }

                if (!foundNext)
                {
                    break;
                }

                visited.Add(current);
                if (current == toMap)
                {
                    break;
                }

                for (int i = 0; i < BidirectionalRoutes.Length; i++)
                {
                    RpgMapRegionRouteDef edge = BidirectionalRoutes[i];
                    if (edge.FromMap != current || visited.Contains(edge.ToMap))
                    {
                        continue;
                    }

                    int candMin = currentMin + Math.Max(0, edge.TravelMinutesInGame);
                    int candHops = currentHops + 1;
                    bool hasExisting = bestMinutes.TryGetValue(edge.ToMap, out int existingMin);
                    int existingHops = hasExisting ? bestHopCount[edge.ToMap] : int.MaxValue;

                    if (!hasExisting ||
                        candMin < existingMin ||
                        (candMin == existingMin && candHops < existingHops) ||
                        (candMin == existingMin && candHops == existingHops &&
                         StringComparer.Ordinal.Compare(edge.RouteId, prevEdge[edge.ToMap].RouteId) < 0))
                    {
                        bestMinutes[edge.ToMap] = candMin;
                        bestHopCount[edge.ToMap] = candHops;
                        prevEdge[edge.ToMap] = edge;
                    }
                }
            }

            if (!prevEdge.ContainsKey(toMap))
            {
                return false;
            }

            var hopsList = new List<RpgMapRegionRouteDef>();
            RpgWorldMapId cursor = toMap;
            while (cursor != fromMap && prevEdge.TryGetValue(cursor, out RpgMapRegionRouteDef step))
            {
                hopsList.Add(step);
                cursor = step.FromMap;
            }

            hopsList.Reverse();
            int totalMinutes = bestMinutes[toMap];
            var chain = new string[hopsList.Count];
            for (int i = 0; i < hopsList.Count; i++)
            {
                chain[i] = hopsList[i].RouteNameZh;
            }

            string summaryZh = string.Format(CopyZh("map.atlas.route.summary"),
                hopsList.Count, totalMinutes, string.Join(" -> ", chain));

            plan = new RpgMapRegionPathPlan(
                fromMap,
                toMap,
                isSameRegion: false,
                isDirect: hopsList.Count == 1,
                totalTravelMinutesInGame: totalMinutes,
                hops: hopsList,
                summaryZh: summaryZh);
            return true;
        }

        public static bool TryTravelToConnectedRegion(
            RpgMapSceneBootstrapper bootstrapper,
            RpgWorldMapId targetMap,
            out RpgMapRegionTravelResult result)
        {
            result = default;
            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                return false;
            }

            RpgMapGrandRuntimeFacade facade = bootstrapper.Driver.Facade;
            RpgWorldMapId currentMap = facade.CurrentMapId;
            // Region travel must respect the same active encounter lock as local fast travel.
            if (facade.Session.Host.Bridge.IsInDangerEncounter ||
                !TryFindDirectRoute(currentMap, targetMap, out RpgMapRegionRouteDef route))
            {
                return false;
            }

            if (!bootstrapper.SwitchMap(targetMap))
            {
                return false;
            }

            // Charge travel time only after a successful map transition.
            float realSecondsEquivalent = route.TravelMinutesInGame /
                                          RpgMapWeatherAndTimeOfDayService.DefaultGameMinutesPerRealSecond;
            bootstrapper.Driver.Facade.Atmosphere.AdvanceRealSeconds(realSecondsEquivalent, targetMap);
            bootstrapper.StatusHud.SyncFromDriver(bootstrapper.Driver);

            RpgMapAtmosphereSnapshot arrivalAtmo = bootstrapper.Driver.Facade.Atmosphere.GetSnapshot(targetMap);
            string banner = string.Format(CopyZh("map.atlas.arrival_banner"), route.RouteNameZh,
                arrivalAtmo.DayCount, arrivalAtmo.FormattedClock, arrivalAtmo.WeatherDisplayName);

            result = new RpgMapRegionTravelResult(
                true,
                currentMap,
                targetMap,
                route.RouteNameZh,
                route.TravelMinutesInGame,
                arrivalAtmo,
                banner);
            return true;
        }

        public static List<RpgMapRegionAtlasEntry> BuildWorldAtlasOverview(
            IReadOnlyDictionary<string, int> intStore)
        {
            Func<string, int> read = k => (intStore != null && intStore.TryGetValue(k, out int v)) ? v : 0;
            var repService = new RpgMapRegionalReputationService(read);
            var entries = new List<RpgMapRegionAtlasEntry>();

            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                IReadOnlyList<RpgMapFieldBountyDef> bounties = RpgMapBountyAndSupplyCatalog.GetBounties(spec.MapId);
                int claimed = 0;
                for (int i = 0; i < bounties.Count; i++)
                {
                    if (read(bounties[i].MakinomKey) == 1)
                    {
                        claimed++;
                    }
                }

                int routes = GetConnectedRegions(spec.MapId).Count;
                entries.Add(new RpgMapRegionAtlasEntry(
                    spec.MapId,
                    spec.DisplayNameZh,
                    repService.GetSnapshot(spec.MapId),
                    claimed,
                    bounties.Count,
                    routes));
            }

            return entries;
        }

        public static RpgMapWorldAtlasSummary BuildWorldAtlasSummary(
            IReadOnlyDictionary<string, int> intStore)
        {
            List<RpgMapRegionAtlasEntry> entries = BuildWorldAtlasOverview(intStore);
            int totalClaimed = 0;
            int totalBounties = 0;
            int totalRep = 0;
            RpgWorldMapId highestMap = entries.Count > 0 ? entries[0].MapId : RpgWorldMapId.EchoWell;
            string highestNameZh = entries.Count > 0 ? entries[0].DisplayNameZh : string.Empty;
            int highestPoints = entries.Count > 0 ? entries[0].Reputation.Points : int.MinValue;

            for (int i = 0; i < entries.Count; i++)
            {
                RpgMapRegionAtlasEntry e = entries[i];
                totalClaimed += e.ClaimedBounties;
                totalBounties += e.TotalBounties;
                totalRep += e.Reputation.Points;
                if (e.Reputation.Points > highestPoints)
                {
                    highestPoints = e.Reputation.Points;
                    highestMap = e.MapId;
                    highestNameZh = e.DisplayNameZh;
                }
            }

            int remaining = Math.Max(0, totalBounties - totalClaimed);
            string summaryZh = string.Format(CopyZh("map.atlas.world_summary"),
                totalClaimed, totalBounties, totalRep, highestNameZh);

            return new RpgMapWorldAtlasSummary(
                entries,
                totalClaimed,
                totalBounties,
                remaining,
                totalRep,
                highestMap,
                summaryZh);
        }
    }
}
