using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgMapGazetteerEntryKind : byte
    {
        SupplyCache = 0,
        Shortcut = 1,
        Bounty = 2,
        AmbientZone = 3
    }

    public readonly struct RpgMapGazetteerSearchHit
    {
        public RpgMapGazetteerSearchHit(
            RpgWorldMapId mapId,
            string mapDisplayNameZh,
            RpgMapGazetteerEntryKind kind,
            string id,
            string titleZh,
            string detailZh,
            bool isCompleted)
        {
            MapId = mapId;
            MapDisplayNameZh = mapDisplayNameZh ?? string.Empty;
            Kind = kind;
            Id = id ?? string.Empty;
            TitleZh = titleZh ?? string.Empty;
            DetailZh = detailZh ?? string.Empty;
            IsCompleted = isCompleted;
        }

        public RpgWorldMapId MapId { get; }
        public string MapDisplayNameZh { get; }
        public RpgMapGazetteerEntryKind Kind { get; }
        public string Id { get; }
        public string TitleZh { get; }
        public string DetailZh { get; }
        public bool IsCompleted { get; }
    }

    public readonly struct RpgMapRegionGazetteerCard
    {
        public RpgMapRegionGazetteerCard(
            RpgWorldMapId mapId,
            string mapDisplayNameZh,
            string factionNameZh,
            string reputationRankZh,
            int campDiscountPercent,
            int lootedCaches,
            int totalCaches,
            int unlockedShortcuts,
            int totalShortcuts,
            int claimedBounties,
            int totalBounties,
            int ambientZoneCount,
            int connectedRouteCount,
            int completionPercent,
            string formattedCardZh,
            int routeHopCount = 0,
            bool isHazardousRoute = false,
            int provisioningCostSaltSilver = 0,
            bool canAffordProvisioning = true,
            bool hasLiveProvisioningData = false)
        {
            MapId = mapId;
            MapDisplayNameZh = mapDisplayNameZh ?? string.Empty;
            FactionNameZh = factionNameZh ?? string.Empty;
            ReputationRankZh = reputationRankZh ?? string.Empty;
            CampDiscountPercent = campDiscountPercent;
            LootedCaches = lootedCaches;
            TotalCaches = totalCaches;
            UnlockedShortcuts = unlockedShortcuts;
            TotalShortcuts = totalShortcuts;
            ClaimedBounties = claimedBounties;
            TotalBounties = totalBounties;
            AmbientZoneCount = ambientZoneCount;
            ConnectedRouteCount = connectedRouteCount;
            CompletionPercent = completionPercent;
            FormattedCardZh = formattedCardZh ?? string.Empty;
            RouteHopCount = Math.Max(0, routeHopCount);
            IsHazardousRoute = isHazardousRoute;
            ProvisioningCostSaltSilver = Math.Max(0, provisioningCostSaltSilver);
            CanAffordProvisioning = canAffordProvisioning;
            HasLiveProvisioningData = hasLiveProvisioningData;
        }

        public RpgWorldMapId MapId { get; }
        public string MapDisplayNameZh { get; }
        public string FactionNameZh { get; }
        public string ReputationRankZh { get; }
        public int CampDiscountPercent { get; }
        public int LootedCaches { get; }
        public int TotalCaches { get; }
        public int UnlockedShortcuts { get; }
        public int TotalShortcuts { get; }
        public int ClaimedBounties { get; }
        public int TotalBounties { get; }
        public int AmbientZoneCount { get; }
        public int ConnectedRouteCount { get; }
        public int CompletionPercent { get; }
        public string FormattedCardZh { get; }
        public int RouteHopCount { get; }
        public bool IsHazardousRoute { get; }
        public int ProvisioningCostSaltSilver { get; }
        public bool CanAffordProvisioning { get; }
        public bool HasLiveProvisioningData { get; }
    }

    /// <summary>
    /// Cross-map world-map World Gazetteer &amp; Search Directory across all four playable
    /// regions (EchoWell, RedSaltHarbor, WhitewaterCrossing, MineCamp). Summarizes
    /// live cache/shortcut/bounty/ambient coverage, faction standing, and optional live
    /// route-risk &amp; camp-provisioning readiness per region, plus deterministic Chinese
    /// keyword lookup across world catalogs.
    /// </summary>
    public static class RpgMapWorldGazetteerService
    {
        public static List<RpgMapRegionGazetteerCard> BuildWorldCards(
            Func<string, int> getInt = null)
        {
            Func<string, int> read = getInt ?? (_ => 0);
            var repService = new RpgMapRegionalReputationService(read);
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            var cards = new List<RpgMapRegionGazetteerCard>(specs.Count);

            for (int i = 0; i < specs.Count; i++)
            {
                RpgExpandedMapSpec spec = specs[i];
                RpgWorldMapId mapId = spec.MapId;

                IReadOnlyList<RpgSupplyCacheDef> caches = RpgMapContentCatalog.GetCaches(mapId);
                int looted = 0;
                for (int c = 0; c < caches.Count; c++)
                {
                    if (read(caches[c].MakinomKey) == 1)
                    {
                        looted++;
                    }
                }

                IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgMapContentCatalog.GetShortcuts(mapId);
                int unlocked = 0;
                for (int s = 0; s < shortcuts.Count; s++)
                {
                    if (read(shortcuts[s].MakinomKey) == 1)
                    {
                        unlocked++;
                    }
                }

                IReadOnlyList<RpgMapFieldBountyDef> bounties = RpgMapBountyAndSupplyCatalog.GetBounties(mapId);
                int claimed = 0;
                for (int b = 0; b < bounties.Count; b++)
                {
                    if (read(bounties[b].MakinomKey) == 1)
                    {
                        claimed++;
                    }
                }

                IReadOnlyList<RpgAmbientMicroEventZoneDef> ambients = RpgMapLivingWorldCatalog.GetAmbientZones(mapId);
                List<RpgMapRegionRouteDef> routes = RpgMapWorldAtlasPortalService.GetConnectedRegions(mapId);
                RpgRegionalReputationSnapshot rep = repService.GetSnapshot(mapId);

                int totalTrackable = caches.Count + shortcuts.Count + bounties.Count;
                int completedTrackable = looted + unlocked + claimed;
                int pct = totalTrackable > 0
                    ? Mathf.Clamp(Mathf.RoundToInt((completedTrackable * 100f) / totalTrackable), 0, 100)
                    : 0;

                var sb = new StringBuilder(160);
                sb.Append(FormatCardTitleZh(spec.DisplayNameZh))
                  .Append(string.Format(CopyZh("map.gazetteer.card.body"), rep.FactionNameZh, rep.RankNameZh,
                      looted, caches.Count, unlocked, shortcuts.Count, claimed, bounties.Count, pct));

                cards.Add(new RpgMapRegionGazetteerCard(
                    mapId,
                    spec.DisplayNameZh,
                    rep.FactionNameZh,
                    rep.RankNameZh,
                    rep.CampSupplyDiscountPercent,
                    looted,
                    caches.Count,
                    unlocked,
                    shortcuts.Count,
                    claimed,
                    bounties.Count,
                    ambients.Count,
                    routes.Count,
                    pct,
                    sb.ToString()));
            }

            return cards;
        }

        public static List<RpgMapRegionGazetteerCard> BuildLiveWorldCards(
            RpgMapSceneBootstrapper bootstrapper,
            Func<string, int> getInt = null,
            float elapsedSeconds = 0f,
            RpgMapFieldSupplyUseService supplyUseService = null,
            bool preferSafestRoute = false)
        {
            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                throw new ArgumentNullException(nameof(bootstrapper));
            }

            RpgWorldMapId originMapId = bootstrapper.Driver.Facade.CurrentMapId;
            // With no override, read the same persisted facts as the live route and camp services.
            Func<string, int> read = getInt ?? (key => bootstrapper.Store.TryGetValue(key, out int value) ? value : 0);
            List<RpgMapRegionGazetteerCard> baseCards = BuildWorldCards(read);
            var enriched = new List<RpgMapRegionGazetteerCard>(baseCards.Count);

            for (int i = 0; i < baseCards.Count; i++)
            {
                RpgMapRegionGazetteerCard card = baseCards[i];
                RpgMapProvisioningPlan plan = RpgMapCampProvisioningService.BuildProvisioningPlan(
                    bootstrapper, card.MapId, elapsedSeconds, supplyUseService, preferSafestRoute);

                int hopCount = plan.Itinerary.HopCount;
                bool hazardous = plan.Itinerary.HighestRiskLevel == RpgMapTravelRiskLevel.Hazardous;
                int restockCost = plan.TotalRequiredSaltSilver;
                bool canAfford = plan.CanAffordFullPlan;

                var sb = new StringBuilder(card.FormattedCardZh.Length + 64);
                sb.Append(card.FormattedCardZh);
                if (card.MapId == originMapId)
                {
                    sb.Append(CopyZh("map.gazetteer.card.origin"));
                }
                else
                {
                    sb.Append(string.Format(CopyZh(hazardous
                        ? "map.gazetteer.card.hops_hazardous"
                        : "map.gazetteer.card.hops_reachable"), hopCount));
                }

                if (plan.Lines.Count == 0)
                {
                    sb.Append(CopyZh("map.gazetteer.separator")).Append(RpgMapCampProvisioningService.FormatPlanBreakdownZh(plan));
                }
                else
                {
                    sb.Append(string.Format(CopyZh(canAfford
                        ? "map.gazetteer.card.restock_affordable"
                        : "map.gazetteer.card.restock_short"), restockCost));
                }

                enriched.Add(new RpgMapRegionGazetteerCard(
                    card.MapId,
                    card.MapDisplayNameZh,
                    card.FactionNameZh,
                    card.ReputationRankZh,
                    card.CampDiscountPercent,
                    card.LootedCaches,
                    card.TotalCaches,
                    card.UnlockedShortcuts,
                    card.TotalShortcuts,
                    card.ClaimedBounties,
                    card.TotalBounties,
                    card.AmbientZoneCount,
                    card.ConnectedRouteCount,
                    card.CompletionPercent,
                    sb.ToString(),
                    routeHopCount: hopCount,
                    isHazardousRoute: hazardous,
                    provisioningCostSaltSilver: restockCost,
                    canAffordProvisioning: canAfford,
                    hasLiveProvisioningData: true));
            }

            return enriched;
        }

        public static List<RpgMapGazetteerSearchHit> SearchGazetteer(
            string keywordZh,
            Func<string, int> getInt = null,
            RpgWorldMapId? filterMapId = null)
        {
            var hits = new List<RpgMapGazetteerSearchHit>();
            if (string.IsNullOrWhiteSpace(keywordZh))
            {
                return hits;
            }

            string needle = keywordZh.Trim();
            Func<string, int> read = getInt ?? (_ => 0);
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;

            for (int i = 0; i < specs.Count; i++)
            {
                RpgExpandedMapSpec spec = specs[i];
                if (filterMapId.HasValue && spec.MapId != filterMapId.Value)
                {
                    continue;
                }

                RpgWorldMapId mapId = spec.MapId;

                IReadOnlyList<RpgSupplyCacheDef> caches = RpgMapContentCatalog.GetCaches(mapId);
                for (int c = 0; c < caches.Count; c++)
                {
                    RpgSupplyCacheDef item = caches[c];
                    if (ContainsIgnoreCase(item.TitleZh, needle) || ContainsIgnoreCase(item.Id, needle))
                    {
                        hits.Add(new RpgMapGazetteerSearchHit(
                            mapId,
                            spec.DisplayNameZh,
                            RpgMapGazetteerEntryKind.SupplyCache,
                            item.Id,
                            item.TitleZh,
                            string.Format(CopyZh("map.gazetteer.hit.cache_detail"),
                                item.SaltSilverReward, item.Tile.x, item.Tile.y),
                            read(item.MakinomKey) == 1));
                    }
                }

                IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgMapContentCatalog.GetShortcuts(mapId);
                for (int s = 0; s < shortcuts.Count; s++)
                {
                    RpgWorldShortcutDef sc = shortcuts[s];
                    if (ContainsIgnoreCase(sc.TitleZh, needle) ||
                        ContainsIgnoreCase(sc.UnlockedToastZh, needle) ||
                        ContainsIgnoreCase(sc.Id, needle))
                    {
                        hits.Add(new RpgMapGazetteerSearchHit(
                            mapId,
                            spec.DisplayNameZh,
                            RpgMapGazetteerEntryKind.Shortcut,
                            sc.Id,
                            sc.TitleZh,
                            string.Format(CopyZh("map.gazetteer.hit.shortcut_detail"), sc.TriggerTile.x, sc.TriggerTile.y),
                            read(sc.MakinomKey) == 1));
                    }
                }

                IReadOnlyList<RpgMapFieldBountyDef> bounties = RpgMapBountyAndSupplyCatalog.GetBounties(mapId);
                for (int b = 0; b < bounties.Count; b++)
                {
                    RpgMapFieldBountyDef def = bounties[b];
                    if (ContainsIgnoreCase(def.TitleZh, needle) ||
                        ContainsIgnoreCase(def.DescriptionZh, needle) ||
                        ContainsIgnoreCase(def.Id, needle))
                    {
                        hits.Add(new RpgMapGazetteerSearchHit(
                            mapId,
                            spec.DisplayNameZh,
                            RpgMapGazetteerEntryKind.Bounty,
                            def.Id,
                            def.TitleZh,
                            string.Format(CopyZh("map.gazetteer.hit.bounty_detail"), def.DescriptionZh, def.SaltSilverReward),
                            read(def.MakinomKey) == 1));
                    }
                }

                IReadOnlyList<RpgAmbientMicroEventZoneDef> ambients = RpgMapLivingWorldCatalog.GetAmbientZones(mapId);
                for (int a = 0; a < ambients.Count; a++)
                {
                    RpgAmbientMicroEventZoneDef zone = ambients[a];
                    if (ContainsIgnoreCase(zone.CaptionZh, needle) || ContainsIgnoreCase(zone.Id, needle))
                    {
                        hits.Add(new RpgMapGazetteerSearchHit(
                            mapId,
                            spec.DisplayNameZh,
                            RpgMapGazetteerEntryKind.AmbientZone,
                            zone.Id,
                            zone.CaptionZh,
                            CopyZh("map.gazetteer.hit.ambient_detail"),
                            false));
                    }
                }
            }

            return hits;
        }

        // Gazetteer cards and hits are Chinese records; read zh-Hans whatever the language.
        private static string CopyZh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        /// <summary>The bracketed region head every FormattedCardZh starts with.</summary>
        internal static string FormatCardTitleZh(string mapDisplayNameZh) =>
            string.Format(CopyZh("map.gazetteer.card.title"), mapDisplayNameZh);

        private static bool ContainsIgnoreCase(string source, string needle)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
