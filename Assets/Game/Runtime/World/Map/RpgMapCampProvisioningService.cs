using System;
using System.Collections.Generic;
using System.Text;

namespace Rpg.Runtime
{
    public readonly struct RpgMapProvisioningLine
    {
        public RpgMapProvisioningLine(
            string itemId,
            string displayNameZh,
            int quantity,
            int unitCostSaltSilver)
        {
            ItemId = itemId ?? string.Empty;
            DisplayNameZh = displayNameZh ?? string.Empty;
            Quantity = Math.Max(0, quantity);
            UnitCostSaltSilver = Math.Max(0, unitCostSaltSilver);
            long subtotal = (long)Quantity * UnitCostSaltSilver;
            SubtotalSaltSilver = (int)Math.Min(int.MaxValue, subtotal);
        }

        public string ItemId { get; }
        public string DisplayNameZh { get; }
        public int Quantity { get; }
        public int UnitCostSaltSilver { get; }
        public int SubtotalSaltSilver { get; }
    }

    public readonly struct RpgMapProvisioningPlan
    {
        public RpgMapProvisioningPlan(
            RpgWorldMapId originMapId,
            RpgWorldMapId destinationMapId,
            RpgMapTravelItinerary itinerary,
            RpgMapExpeditionReadinessReport readinessBefore,
            IReadOnlyList<RpgMapProvisioningLine> lines,
            int totalRequiredSaltSilver,
            int availableSaltSilver,
            bool canAffordFullPlan,
            string summaryZh)
        {
            OriginMapId = originMapId;
            DestinationMapId = destinationMapId;
            Itinerary = itinerary;
            ReadinessBefore = readinessBefore;
            Lines = lines ?? Array.Empty<RpgMapProvisioningLine>();
            TotalRequiredSaltSilver = totalRequiredSaltSilver;
            AvailableSaltSilver = availableSaltSilver;
            CanAffordFullPlan = canAffordFullPlan;
            SummaryZh = summaryZh ?? string.Empty;
        }

        public RpgWorldMapId OriginMapId { get; }
        public RpgWorldMapId DestinationMapId { get; }
        public RpgMapTravelItinerary Itinerary { get; }
        public RpgMapExpeditionReadinessReport ReadinessBefore { get; }
        public IReadOnlyList<RpgMapProvisioningLine> Lines { get; }
        public int TotalRequiredSaltSilver { get; }
        public int AvailableSaltSilver { get; }
        public bool CanAffordFullPlan { get; }
        public string SummaryZh { get; }
    }

    public readonly struct RpgMapProvisioningReceipt
    {
        public RpgMapProvisioningReceipt(
            bool alreadyPrepared,
            bool fullyProvisioned,
            int beforeScore,
            int afterScore,
            RpgMapReadinessGrade beforeGrade,
            RpgMapReadinessGrade afterGrade,
            int totalSpentSaltSilver,
            int remainingSaltSilver,
            IReadOnlyList<RpgMapProvisioningLine> purchasedLines,
            IReadOnlyList<string> skippedItemIds,
            string summaryZh)
        {
            AlreadyPrepared = alreadyPrepared;
            FullyProvisioned = fullyProvisioned;
            BeforeScore = beforeScore;
            AfterScore = afterScore;
            BeforeGrade = beforeGrade;
            AfterGrade = afterGrade;
            TotalSpentSaltSilver = totalSpentSaltSilver;
            RemainingSaltSilver = remainingSaltSilver;
            PurchasedLines = purchasedLines ?? Array.Empty<RpgMapProvisioningLine>();
            SkippedItemIds = skippedItemIds ?? Array.Empty<string>();
            SummaryZh = summaryZh ?? string.Empty;
        }

        public bool AlreadyPrepared { get; }
        public bool FullyProvisioned { get; }
        public int BeforeScore { get; }
        public int AfterScore { get; }
        public RpgMapReadinessGrade BeforeGrade { get; }
        public RpgMapReadinessGrade AfterGrade { get; }
        public int TotalSpentSaltSilver { get; }
        public int RemainingSaltSilver { get; }
        public IReadOnlyList<RpgMapProvisioningLine> PurchasedLines { get; }
        public IReadOnlyList<string> SkippedItemIds { get; }
        public string SummaryZh { get; }
    }

    /// <summary>
    /// Synthesizes live Expedition Readiness, multi-hop Fast Travel Itinerary risk,
    /// and Camp Merchant supply stock into a prioritized one-click camp provisioning
    /// plan and budget-safe auto-restock execution across all four world-map regions.
    /// </summary>
    public static class RpgMapCampProvisioningService
    {
        public static string FormatPlanBreakdownZh(RpgMapProvisioningPlan plan)
        {
            return FormatPlanBreakdown(plan, RpgUiLocalization.Chinese);
        }

        public static string FormatPlanBreakdownLocalized(RpgMapProvisioningPlan plan)
        {
            return FormatPlanBreakdown(plan, RpgUiLocalization.Language);
        }

        private static string FormatPlanBreakdown(RpgMapProvisioningPlan plan, string languageCode)
        {
            if (!plan.Itinerary.IsReachable)
            {
                return RpgUiLocalization.Get("map.camp.provision.breakdown.unreachable", languageCode);
            }

            if (plan.Lines == null || plan.Lines.Count == 0)
            {
                return FormatNoPurchasePreparation(plan.ReadinessBefore, languageCode);
            }

            var sb = new StringBuilder(160);
            string separator = RpgUiLocalization.Get("map.camp.provision.breakdown.separator", languageCode);
            string lineFormat = RpgUiLocalization.Get("map.camp.provision.breakdown.line", languageCode);
            for (int i = 0; i < plan.Lines.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(separator);
                }

                RpgMapProvisioningLine line = plan.Lines[i];
                sb.AppendFormat(lineFormat, line.DisplayNameZh, line.Quantity, line.SubtotalSaltSilver);
            }

            sb.AppendFormat(RpgUiLocalization.Get("map.camp.provision.breakdown.total", languageCode), plan.TotalRequiredSaltSilver);
            return sb.ToString();
        }

        private static bool HasAllPreparationCategories(RpgMapExpeditionReadinessReport readiness)
        {
            return readiness.HasHealingStock && readiness.HasVisibilityPrep &&
                readiness.HasStealthOrFlarePrep && readiness.HasShortcutTools;
        }

        private static string FormatNoPurchasePreparationZh(RpgMapExpeditionReadinessReport readiness)
        {
            return FormatNoPurchasePreparation(readiness, RpgUiLocalization.Chinese);
        }

        private static string FormatNoPurchasePreparation(
            RpgMapExpeditionReadinessReport readiness,
            string languageCode)
        {
            return HasAllPreparationCategories(readiness)
                ? RpgUiLocalization.Get("map.camp.provision.ready", languageCode)
                : RpgUiLocalization.Get("map.camp.provision.optional_only", languageCode);
        }

        public static RpgMapProvisioningPlan BuildProvisioningPlan(
            RpgMapSceneBootstrapper bootstrapper,
            RpgWorldMapId destinationMapId,
            float elapsedSeconds = 0f,
            RpgMapFieldSupplyUseService supplyUseService = null,
            bool preferSafestRoute = false)
        {
            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                throw new ArgumentNullException(nameof(bootstrapper));
            }

            RpgMapGrandRuntimeFacade facade = bootstrapper.Driver.Facade;
            RpgWorldMapId originMapId = facade.CurrentMapId;
            RpgMapFieldBountyAndSupplyService shop = facade.BountyAndSupply;

            RpgMapExpeditionReadinessReport readiness =
                RpgMapExpeditionReadinessService.EvaluateReadiness(
                    bootstrapper, elapsedSeconds, supplyUseService);
            RpgMapTravelItinerary itinerary = preferSafestRoute
                ? RpgMapFastTravelItineraryService.PlanSafestItinerary(
                    originMapId, destinationMapId, facade.Atmosphere)
                : RpgMapFastTravelItineraryService.PlanShortestItinerary(
                    originMapId, destinationMapId, facade.Atmosphere);

            // Do not quote or purchase supplies for an unreachable destination.
            if (!itinerary.IsReachable)
            {
                return new RpgMapProvisioningPlan(
                    originMapId, destinationMapId, itinerary, readiness,
                    Array.Empty<RpgMapProvisioningLine>(), 0, shop.SaltSilverBalance,
                    false, RpgUiLocalization.Get("map.camp.provision.plan.unreachable", RpgUiLocalization.Chinese));
            }

            IReadOnlyList<RpgMapCampSupplyItemDef> catalog =
                RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            var catalogById = new Dictionary<string, RpgMapCampSupplyItemDef>(StringComparer.Ordinal);
            for (int i = 0; i < catalog.Count; i++)
            {
                catalogById[catalog[i].Id] = catalog[i];
            }

            var priorityOrder = new List<string>(6);
            var targetOwnedById = new Dictionary<string, int>(StringComparer.Ordinal);

            void EnsureTarget(string itemId, int targetOwned)
            {
                if (!catalogById.ContainsKey(itemId) || targetOwned <= 0)
                {
                    return;
                }

                if (!targetOwnedById.TryGetValue(itemId, out int existing))
                {
                    priorityOrder.Add(itemId);
                    targetOwnedById[itemId] = targetOwned;
                }
                else if (targetOwned > existing)
                {
                    targetOwnedById[itemId] = targetOwned;
                }
            }

            for (int i = 0; i < readiness.RecommendedSupplyIds.Count; i++)
            {
                EnsureTarget(readiness.RecommendedSupplyIds[i], 1);
            }

            if (itinerary.HopCount >= 2 || itinerary.RecommendCampfireStop)
            {
                EnsureTarget("rations", 2);
            }

            if (itinerary.HighestRiskLevel == RpgMapTravelRiskLevel.Hazardous)
            {
                bool lampBuffActive = supplyUseService != null &&
                    supplyUseService.GetRemainingBuffSeconds("lamp_oil", elapsedSeconds) > 0f;
                bool flareBuffActive = supplyUseService != null &&
                    supplyUseService.GetRemainingBuffSeconds("flare", elapsedSeconds) > 0f;

                if (!lampBuffActive)
                {
                    EnsureTarget("lamp_oil", 1);
                }

                if (!flareBuffActive)
                {
                    EnsureTarget("flare", 1);
                }
            }

            // Preserve the departure checklist and existing route priorities, but
            // include each actual stop's supply recommendations. Fog or caution
            // at an upcoming region can require preparation even when the origin
            // is clear and the itinerary does not reach the hazardous tier.
            for (int i = 0; i < itinerary.Legs.Count; i++)
            {
                RpgMapExpeditionReadinessReport legReadiness =
                    RpgMapExpeditionReadinessService.EvaluateReadinessForMap(
                        bootstrapper, itinerary.Legs[i].Route.ToMap, elapsedSeconds, supplyUseService);
                for (int j = 0; j < legReadiness.RecommendedSupplyIds.Count; j++)
                {
                    EnsureTarget(legReadiness.RecommendedSupplyIds[j], 1);
                }
            }

            var lines = new List<RpgMapProvisioningLine>(priorityOrder.Count);
            long totalCost = 0;

            for (int i = 0; i < priorityOrder.Count; i++)
            {
                string itemId = priorityOrder[i];
                RpgMapCampSupplyItemDef def = catalogById[itemId];
                int owned = shop.GetOwnedSupplyCount(itemId);
                int remainingStock = shop.GetRemainingStock(itemId);
                int needed = Math.Min(remainingStock, Math.Max(0, targetOwnedById[itemId] - owned));
                if (needed <= 0)
                {
                    continue;
                }

                var line = new RpgMapProvisioningLine(
                    def.Id, def.DisplayNameZh, needed, def.SaltSilverCost);
                lines.Add(line);
                totalCost += line.SubtotalSaltSilver;
            }

            int clampedTotal = (int)Math.Min(int.MaxValue, totalCost);
            int available = shop.SaltSilverBalance;
            bool canAffordFull = available >= clampedTotal;

            var sb = new StringBuilder(192);
            if (lines.Count == 0)
            {
                sb.AppendFormat(RpgUiLocalization.Get("map.camp.provision.plan.no_purchase", RpgUiLocalization.Chinese),
                    FormatNoPurchasePreparationZh(readiness), available);
            }
            else
            {
                sb.AppendFormat(RpgUiLocalization.Get("map.camp.provision.plan.suggest", RpgUiLocalization.Chinese),
                    lines.Count, clampedTotal, available,
                    canAffordFull
                        ? RpgUiLocalization.Get("map.camp.provision.plan.affordable", RpgUiLocalization.Chinese)
                        : RpgUiLocalization.Get("map.camp.provision.plan.partial", RpgUiLocalization.Chinese));
            }

            return new RpgMapProvisioningPlan(
                originMapId,
                destinationMapId,
                itinerary,
                readiness,
                lines,
                clampedTotal,
                available,
                canAffordFull,
                sb.ToString());
        }

        public static RpgMapProvisioningReceipt ExecuteAutoProvisioning(
            RpgMapSceneBootstrapper bootstrapper,
            RpgWorldMapId destinationMapId,
            bool allowPartialIfUnderBudget = true,
            float elapsedSeconds = 0f,
            RpgMapFieldSupplyUseService supplyUseService = null,
            int? maxBudgetSaltSilver = null,
            bool preferSafestRoute = false)
        {
            RpgMapProvisioningPlan plan = BuildProvisioningPlan(
                bootstrapper, destinationMapId, elapsedSeconds, supplyUseService, preferSafestRoute);
            RpgMapFieldBountyAndSupplyService shop = bootstrapper.Driver.Facade.BountyAndSupply;

            if (!plan.Itinerary.IsReachable)
            {
                return new RpgMapProvisioningReceipt(
                    alreadyPrepared: false,
                    fullyProvisioned: false,
                    beforeScore: plan.ReadinessBefore.Score,
                    afterScore: plan.ReadinessBefore.Score,
                    beforeGrade: plan.ReadinessBefore.Grade,
                    afterGrade: plan.ReadinessBefore.Grade,
                    totalSpentSaltSilver: 0,
                    remainingSaltSilver: shop.SaltSilverBalance,
                    purchasedLines: Array.Empty<RpgMapProvisioningLine>(),
                    skippedItemIds: Array.Empty<string>(),
                    summaryZh: RpgUiLocalization.Get("map.camp.provision.receipt.unreachable", RpgUiLocalization.Chinese));
            }

            if (plan.Lines.Count == 0)
            {
                return new RpgMapProvisioningReceipt(
                    alreadyPrepared: true,
                    fullyProvisioned: true,
                    beforeScore: plan.ReadinessBefore.Score,
                    afterScore: plan.ReadinessBefore.Score,
                    beforeGrade: plan.ReadinessBefore.Grade,
                    afterGrade: plan.ReadinessBefore.Grade,
                    totalSpentSaltSilver: 0,
                    remainingSaltSilver: shop.SaltSilverBalance,
                    purchasedLines: Array.Empty<RpgMapProvisioningLine>(),
                    skippedItemIds: Array.Empty<string>(),
                    summaryZh: string.Format(RpgUiLocalization.Get("map.camp.provision.receipt.no_purchase", RpgUiLocalization.Chinese),
                        FormatNoPurchasePreparationZh(plan.ReadinessBefore)));
            }

            int clampedCap = maxBudgetSaltSilver.HasValue ? Math.Max(0, maxBudgetSaltSilver.Value) : shop.SaltSilverBalance;
            int effectiveBudget = Math.Min(shop.SaltSilverBalance, clampedCap);

            if (!allowPartialIfUnderBudget && effectiveBudget < plan.TotalRequiredSaltSilver)
            {
                var allSkipped = new List<string>(plan.Lines.Count);
                for (int i = 0; i < plan.Lines.Count; i++)
                {
                    allSkipped.Add(plan.Lines[i].ItemId);
                }

                string denySummary = maxBudgetSaltSilver.HasValue && shop.SaltSilverBalance >= plan.TotalRequiredSaltSilver
                    ? string.Format(RpgUiLocalization.Get("map.camp.provision.receipt.over_budget", RpgUiLocalization.Chinese),
                        plan.TotalRequiredSaltSilver, clampedCap)
                    : string.Format(RpgUiLocalization.Get("map.camp.provision.receipt.insufficient", RpgUiLocalization.Chinese),
                        plan.TotalRequiredSaltSilver, shop.SaltSilverBalance);

                return new RpgMapProvisioningReceipt(
                    alreadyPrepared: false,
                    fullyProvisioned: false,
                    beforeScore: plan.ReadinessBefore.Score,
                    afterScore: plan.ReadinessBefore.Score,
                    beforeGrade: plan.ReadinessBefore.Grade,
                    afterGrade: plan.ReadinessBefore.Grade,
                    totalSpentSaltSilver: 0,
                    remainingSaltSilver: shop.SaltSilverBalance,
                    purchasedLines: Array.Empty<RpgMapProvisioningLine>(),
                    skippedItemIds: allSkipped,
                    summaryZh: denySummary);
            }

            var purchased = new List<RpgMapProvisioningLine>(plan.Lines.Count);
            var skipped = new List<string>();
            long spent = 0;
            bool purchaseUnconfirmed = false;
            bool rollbackFailed = false;

            for (int i = 0; i < plan.Lines.Count; i++)
            {
                RpgMapProvisioningLine line = plan.Lines[i];
                int remainingBudget = Math.Min(shop.SaltSilverBalance, (int)Math.Max(0L, effectiveBudget - spent));
                int affordableQty = line.UnitCostSaltSilver > 0
                    ? Math.Min(line.Quantity, remainingBudget / line.UnitCostSaltSilver)
                    : 0;

                int confirmedQty = 0;
                if (affordableQty > 0)
                {
                    int balanceBefore = shop.SaltSilverBalance;
                    int ownedBefore = shop.GetOwnedSupplyCount(line.ItemId);
                    RpgCampSupplyPurchaseStatus status = shop.TryPurchaseSupply(line.ItemId, affordableQty);
                    int actualDebit = status == RpgCampSupplyPurchaseStatus.QuoteChanged ||
                        status == RpgCampSupplyPurchaseStatus.PurchaseInProgress
                        ? 0
                        : Math.Max(0, balanceBefore - shop.SaltSilverBalance);
                    spent += actualDebit;

                    // A requested quantity is not a receipt. Confirm both live values,
                    // including when a persistence callback silently rejects a write.
                    if (status == RpgCampSupplyPurchaseStatus.Succeeded &&
                        (long)shop.GetOwnedSupplyCount(line.ItemId) - ownedBefore == affordableQty &&
                        actualDebit == (long)line.UnitCostSaltSilver * affordableQty)
                    {
                        confirmedQty = affordableQty;
                        purchased.Add(new RpgMapProvisioningLine(
                            line.ItemId, line.DisplayNameZh, confirmedQty, line.UnitCostSaltSilver));
                    }
                    else
                    {
                        purchaseUnconfirmed = true;
                        rollbackFailed = status == RpgCampSupplyPurchaseStatus.RollbackFailed;
                    }
                }

                if (confirmedQty < line.Quantity)
                {
                    skipped.Add(line.ItemId);
                }

                // An uncompensated purchase leaves the wallet or inventory in an
                // uncertain state. Do not debit any further items in this batch.
                if (rollbackFailed)
                {
                    for (int j = i + 1; j < plan.Lines.Count; j++)
                    {
                        skipped.Add(plan.Lines[j].ItemId);
                    }
                    break;
                }
            }

            RpgMapExpeditionReadinessReport readinessAfter =
                RpgMapExpeditionReadinessService.EvaluateReadiness(
                    bootstrapper, elapsedSeconds, supplyUseService);

            bool fullyProvisioned = skipped.Count == 0;
            int clampedSpent = (int)Math.Min(int.MaxValue, spent);
            string outcome = fullyProvisioned ? RpgUiLocalization.Get("map.camp.provision.receipt.full", RpgUiLocalization.Chinese)
                : rollbackFailed ? RpgUiLocalization.Get("map.camp.provision.receipt.rollback_failed", RpgUiLocalization.Chinese)
                : purchaseUnconfirmed ? RpgUiLocalization.Get("map.camp.provision.receipt.unconfirmed", RpgUiLocalization.Chinese)
                : RpgUiLocalization.Get("map.camp.provision.receipt.partial", RpgUiLocalization.Chinese);
            string summary = string.Format(RpgUiLocalization.Get("map.camp.provision.receipt.summary", RpgUiLocalization.Chinese),
                outcome, clampedSpent, shop.SaltSilverBalance,
                plan.ReadinessBefore.Score, readinessAfter.Score, readinessAfter.GradeLabelZh);

            return new RpgMapProvisioningReceipt(
                alreadyPrepared: false,
                fullyProvisioned: fullyProvisioned,
                beforeScore: plan.ReadinessBefore.Score,
                afterScore: readinessAfter.Score,
                beforeGrade: plan.ReadinessBefore.Grade,
                afterGrade: readinessAfter.Grade,
                totalSpentSaltSilver: clampedSpent,
                remainingSaltSilver: shop.SaltSilverBalance,
                purchasedLines: purchased,
                skippedItemIds: skipped,
                summaryZh: summary);
        }
    }
}
