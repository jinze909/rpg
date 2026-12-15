using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    public readonly struct RpgMapCampSupplyQuote
    {
        public RpgMapCampSupplyQuote(
            bool isValidItem,
            string itemId,
            int ownedCount,
            int maxStock,
            int remainingCapacity,
            int baseUnitCost,
            int discountedUnitCost,
            int unitSavings,
            int discountPercent,
            int requestedQuantity,
            int maxAffordableQuantity,
            int totalDiscountedCost,
            bool canFulfillRequested,
            string summaryZh)
        {
            IsValidItem = isValidItem;
            ItemId = itemId ?? string.Empty;
            OwnedCount = ownedCount;
            MaxStock = maxStock;
            RemainingCapacity = remainingCapacity;
            BaseUnitCost = baseUnitCost;
            DiscountedUnitCost = discountedUnitCost;
            UnitSavings = unitSavings;
            DiscountPercent = discountPercent;
            RequestedQuantity = requestedQuantity;
            MaxAffordableQuantity = maxAffordableQuantity;
            TotalDiscountedCost = totalDiscountedCost;
            CanFulfillRequested = canFulfillRequested;
            SummaryZh = summaryZh ?? string.Empty;
        }

        public bool IsValidItem { get; }
        public string ItemId { get; }
        public int OwnedCount { get; }
        public int MaxStock { get; }
        public int RemainingCapacity { get; }
        public int BaseUnitCost { get; }
        public int DiscountedUnitCost { get; }
        public int UnitSavings { get; }
        public int DiscountPercent { get; }
        public int RequestedQuantity { get; }
        public int MaxAffordableQuantity { get; }
        public int TotalDiscountedCost { get; }
        public bool CanFulfillRequested { get; }
        public string SummaryZh { get; }
    }

    public readonly struct RpgMapCampHavenSummary
    {
        public RpgMapCampHavenSummary(
            RpgWorldMapId mapId,
            RpgMapAtmosphereSnapshot atmosphere,
            RpgRegionalReputationSnapshot reputation,
            int saltSilverBalance,
            int newlyClaimedBountyCount,
            string saveSnapshotJson,
            string summaryZh)
        {
            MapId = mapId;
            Atmosphere = atmosphere;
            Reputation = reputation;
            SaltSilverBalance = saltSilverBalance;
            NewlyClaimedBountyCount = newlyClaimedBountyCount;
            SaveSnapshotJson = saveSnapshotJson ?? string.Empty;
            SummaryZh = summaryZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public RpgMapAtmosphereSnapshot Atmosphere { get; }
        public RpgRegionalReputationSnapshot Reputation { get; }
        public int SaltSilverBalance { get; }
        public int NewlyClaimedBountyCount { get; }
        public string SaveSnapshotJson { get; }
        public string SummaryZh { get; }
    }

    /// <summary>
    /// Campfire & safe-haven service hub connecting world-map camp rest, regional
    /// faction reputation sync, reputation-discounted camp supply purchases,
    /// fast-travel route planning, and automatic checksum-verified camp saves.
    /// </summary>
    public sealed class RpgMapCampHavenService
    {
        private readonly Func<string, int> _getInt;
        private readonly Action<string, int> _setInt;
        private readonly RpgMapRegionalReputationService _reputation;
        private readonly Dictionary<string, RpgMapCampSupplyItemDef> _itemsById =
            new Dictionary<string, RpgMapCampSupplyItemDef>(StringComparer.Ordinal);

        public RpgMapRegionalReputationService Reputation => _reputation;

        public RpgMapCampHavenService(
            Func<string, int> getInt = null,
            Action<string, int> setInt = null)
        {
            _getInt = getInt ?? (_ => 0);
            _setInt = setInt ?? ((_, __) => { });
            _reputation = new RpgMapRegionalReputationService(_getInt, _setInt);

            IReadOnlyList<RpgMapCampSupplyItemDef> supplies = RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            for (int i = 0; i < supplies.Count; i++)
            {
                _itemsById[supplies[i].Id] = supplies[i];
            }
        }

        private static bool IsCampRegion(RpgWorldMapId mapId)
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
                if (specs[i].MapId == mapId) return true;
            return false;
        }

        public int GetDiscountedUnitCost(RpgWorldMapId mapId, string itemId)
        {
            if (!IsCampRegion(mapId)) return 0;
            if (string.IsNullOrEmpty(itemId) || !_itemsById.TryGetValue(itemId, out RpgMapCampSupplyItemDef item))
            {
                return 0;
            }

            RpgRegionalReputationRank rank = _reputation.GetSnapshot(mapId).Rank;
            return RpgMapRegionalReputationService.ComputeDiscountedCost(item.SaltSilverCost, rank);
        }

        public int GetMaxAffordableDiscountedQuantity(RpgWorldMapId mapId, string itemId)
        {
            // Zero price is not a free supply offer for an unknown region.
            if (!IsCampRegion(mapId)) return 0;
            if (string.IsNullOrEmpty(itemId) || !_itemsById.TryGetValue(itemId, out RpgMapCampSupplyItemDef item))
            {
                return 0;
            }

            int owned = Math.Max(0, _getInt(item.OwnedCountKey));
            int remainingCapacity = Math.Max(0, item.MaxStock - owned);
            if (remainingCapacity == 0)
            {
                return 0;
            }

            int unitCost = GetDiscountedUnitCost(mapId, itemId);
            if (unitCost <= 0)
            {
                return remainingCapacity;
            }

            int balance = Math.Max(0, _getInt(RpgMapFieldBountyAndSupplyService.WalletSaltSilverKey));
            int affordableBySilver = balance / unitCost;
            return Math.Min(remainingCapacity, affordableBySilver);
        }

        public RpgMapCampSupplyQuote BuildSupplyRestockQuote(
            RpgWorldMapId mapId,
            string itemId,
            int requestedQuantity)
        {
            if (!IsCampRegion(mapId))
            {
                return new RpgMapCampSupplyQuote(
                    false, itemId, 0, 0, 0, 0, 0, 0, 0,
                    requestedQuantity, 0, 0, false, RpgUiLocalization.Get("map.camp.quote.unknown_region", RpgUiLocalization.Chinese));
            }

            RpgRegionalReputationSnapshot rep = _reputation.GetSnapshot(mapId);
            if (string.IsNullOrEmpty(itemId) || !_itemsById.TryGetValue(itemId, out RpgMapCampSupplyItemDef item))
            {
                return new RpgMapCampSupplyQuote(
                    isValidItem: false,
                    itemId: itemId ?? string.Empty,
                    ownedCount: 0,
                    maxStock: 0,
                    remainingCapacity: 0,
                    baseUnitCost: 0,
                    discountedUnitCost: 0,
                    unitSavings: 0,
                    discountPercent: rep.CampSupplyDiscountPercent,
                    requestedQuantity: requestedQuantity,
                    maxAffordableQuantity: 0,
                    totalDiscountedCost: 0,
                    canFulfillRequested: false,
                    summaryZh: RpgUiLocalization.Get("map.camp.quote.unknown_item", RpgUiLocalization.Chinese));
            }

            int owned = Math.Max(0, _getInt(item.OwnedCountKey));
            int remainingCapacity = Math.Max(0, item.MaxStock - owned);
            int baseUnitCost = Math.Max(0, item.SaltSilverCost);
            int discountedUnitCost = RpgMapRegionalReputationService.ComputeDiscountedCost(baseUnitCost, rep.Rank);
            int unitSavings = Math.Max(0, baseUnitCost - discountedUnitCost);
            // Derive affordability from the same stock and rank samples as
            // the displayed price. Do not re-read them through a second quote.
            int balance = Math.Max(0, _getInt(RpgMapFieldBountyAndSupplyService.WalletSaltSilverKey));
            int maxAffordable = discountedUnitCost > 0
                ? Math.Min(remainingCapacity, balance / discountedUnitCost)
                : remainingCapacity;

            int safeRequested = Math.Max(0, requestedQuantity);
            long totalCostLong = (long)discountedUnitCost * safeRequested;
            int totalDiscountedCost = totalCostLong > int.MaxValue ? int.MaxValue : (int)totalCostLong;
            bool canFulfill = requestedQuantity > 0 && requestedQuantity <= maxAffordable;

            string summaryZh = string.Format(RpgUiLocalization.Get("map.camp.quote.summary", RpgUiLocalization.Chinese),
                item.DisplayNameZh, rep.CampSupplyDiscountPercent, discountedUnitCost, baseUnitCost,
                maxAffordable, remainingCapacity);

            return new RpgMapCampSupplyQuote(
                isValidItem: true,
                itemId: item.Id,
                ownedCount: owned,
                maxStock: item.MaxStock,
                remainingCapacity: remainingCapacity,
                baseUnitCost: baseUnitCost,
                discountedUnitCost: discountedUnitCost,
                unitSavings: unitSavings,
                discountPercent: rep.CampSupplyDiscountPercent,
                requestedQuantity: requestedQuantity,
                maxAffordableQuantity: maxAffordable,
                totalDiscountedCost: totalDiscountedCost,
                canFulfillRequested: canFulfill,
                summaryZh: summaryZh);
        }

        public RpgCampSupplyPurchaseStatus TryPurchaseDiscountedSupply(
            RpgWorldMapId mapId,
            string itemId,
            int quantity,
            out int totalCostCharged)
        {
            totalCostCharged = 0;
            if (!RpgMapFieldBountyAndSupplyService.TryBeginSupplyPurchase())
                return RpgCampSupplyPurchaseStatus.PurchaseInProgress;
            try
            {
                return PurchaseDiscountedSupplyCore(mapId, itemId, quantity, out totalCostCharged);
            }
            finally
            {
                RpgMapFieldBountyAndSupplyService.EndSupplyPurchase();
            }
        }

        private RpgCampSupplyPurchaseStatus PurchaseDiscountedSupplyCore(
            RpgWorldMapId mapId, string itemId, int quantity, out int totalCostCharged)
        {
            totalCostCharged = 0;
            if (!IsCampRegion(mapId))
                return RpgCampSupplyPurchaseStatus.InvalidRegion;

            if (quantity <= 0)
            {
                return RpgCampSupplyPurchaseStatus.InvalidQuantity;
            }

            if (string.IsNullOrEmpty(itemId) || !_itemsById.TryGetValue(itemId, out RpgMapCampSupplyItemDef item))
            {
                return RpgCampSupplyPurchaseStatus.UnknownItem;
            }

            int owned = Math.Max(0, _getInt(item.OwnedCountKey));
            if (owned >= item.MaxStock || quantity > item.MaxStock - owned)
            {
                return RpgCampSupplyPurchaseStatus.OutOfStock;
            }

            int unitCost = GetDiscountedUnitCost(mapId, itemId);
            long totalCostLong = (long)unitCost * quantity;
            int balance = Math.Max(0, _getInt(RpgMapFieldBountyAndSupplyService.WalletSaltSilverKey));
            // A save/reputation update during quote reads can change the price.
            // Reject a stale discounted cost before entering wallet settlement;
            // changes within the same effective price remain valid.
            if (GetDiscountedUnitCost(mapId, itemId) != unitCost)
                return RpgCampSupplyPurchaseStatus.QuoteChanged;

            if (totalCostLong > balance)
            {
                return RpgCampSupplyPurchaseStatus.InsufficientSaltSilver;
            }

            int totalCost = (int)totalCostLong;
            RpgCampSupplyPurchaseStatus status =
                RpgMapFieldBountyAndSupplyService.CommitSupplyPurchase(
                    _getInt, _setInt, item.OwnedCountKey, balance, owned, quantity, totalCost);
            // A changed quote was rejected before any purchase write. An
            // intervening external balance change is not a charge for this item.
            if (status == RpgCampSupplyPurchaseStatus.QuoteChanged)
                return status;

            // Report the observed debit if compensation itself failed.
            totalCostCharged = Math.Max(0, balance -
                Math.Max(0, _getInt(RpgMapFieldBountyAndSupplyService.WalletSaltSilverKey)));
            return status;
        }

        public RpgMapCampHavenSummary RestAndSyncCampHaven(RpgMapSceneBootstrapper bootstrapper)
        {
            // A retired bootstrapper cannot provide a live camp or route context.
            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                throw new ArgumentNullException(nameof(bootstrapper));
            }

            RpgMapGrandRuntimeFacade facade = bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = facade.CurrentMapId;

            // The camp HUD already blocks this action during combat, but the
            // service is also a public entry point. Never advance the clock,
            // settle bounties or export a camp checkpoint in an active encounter.
            if (facade.Session.Host.Bridge.IsInDangerEncounter)
            {
                return new RpgMapCampHavenSummary(
                    mapId,
                    facade.Atmosphere.GetSnapshot(mapId),
                    bootstrapper.CreateCampHavenService().Reputation.GetSnapshot(mapId),
                    facade.BountyAndSupply.SaltSilverBalance,
                    0,
                    string.Empty,
                    RpgUiLocalization.Get("map.camp.rest.blocked_by_danger", RpgUiLocalization.Chinese));
            }

            RpgMapAtmosphereSnapshot dawn = facade.ActivityDirector.RestAtCampfire();
            RpgMapCompletionSummary completion = facade.GetCompletionSummary();

            List<RpgMapFieldBountyDef> newlyClaimed = facade.BountyAndSupply.ClaimCompletedBounties(completion);
            facade.DistrictTracker.ClaimEligibleMilestones(completion.OverallCompletionPercent);

            IReadOnlyList<RpgMapFieldBountyDef> allBounties = RpgMapBountyAndSupplyCatalog.GetBounties(mapId);
            int claimedBounties = 0;
            for (int i = 0; i < allBounties.Count; i++)
            {
                if (facade.BountyAndSupply.IsBountyClaimed(allBounties[i]))
                {
                    claimedBounties++;
                }
            }

            List<RpgMapDangerZoneDossier> dossiers = facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout);
            int studiedDossiers = 0;
            for (int i = 0; i < dossiers.Count; i++)
            {
                if (dossiers[i].IsStudied)
                {
                    studiedDossiers++;
                }
            }

            // Rest, bounty claims and the exported save all belong to this live
            // bootstrapper. A standalone or read-only haven must not sync a
            // separate reputation store while reporting the session's save.
            RpgRegionalReputationSnapshot rep = bootstrapper.CreateCampHavenService()
                .Reputation.SyncMinimumFromCompletion(
                completion,
                claimedBounties,
                studiedDossiers);

            bootstrapper.StatusHud.SyncFromDriver(bootstrapper.Driver);
            string saveJson = bootstrapper.ExportSaveJson();
            int balance = facade.BountyAndSupply.SaltSilverBalance;

            string summaryZh = string.Format(RpgUiLocalization.Get("map.camp.rest.summary", RpgUiLocalization.Chinese),
                dawn.DayCount, dawn.FormattedClock, dawn.WeatherDisplayName, rep.FactionNameZh,
                rep.RankNameZh, rep.CampSupplyDiscountPercent, balance);

            return new RpgMapCampHavenSummary(
                mapId,
                dawn,
                rep,
                balance,
                newlyClaimed.Count,
                saveJson,
                summaryZh);
        }

        public static RpgMapRoutePlan PlanRouteFromCurrentPosition(
            RpgMapSceneBootstrapper bootstrapper,
            Vector2Int destinationTile)
        {
            // A retired bootstrapper cannot provide a live camp or route context.
            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                throw new ArgumentNullException(nameof(bootstrapper));
            }

            RpgMapGrandRuntimeFacade facade = bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = facade.CurrentMapId;
            RpgMapAtmosphereSnapshot atmo = facade.Atmosphere.GetSnapshot(mapId);

            return RpgMapFastTravelRoutePlanner.PlanRoute(
                mapId,
                facade.Session.Host.PlayerPosition,
                destinationTile,
                facade.Session.Host.Tracker,
                atmo.MovementSpeedMultiplier,
                fastTravelLockedByEncounter: facade.Session.Host.Bridge.IsInDangerEncounter);
        }
    }
}
