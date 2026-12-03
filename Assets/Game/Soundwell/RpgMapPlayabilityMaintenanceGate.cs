using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rpg.Soundwell
{
    public readonly struct RpgMapPlayabilityGateReport
    {
        public RpgMapPlayabilityGateReport(
            bool passed,
            int totalChecks,
            int passedChecks,
            IReadOnlyList<string> issues,
            string formattedReportZh)
        {
            Passed = passed;
            TotalChecks = totalChecks;
            PassedChecks = passedChecks;
            Issues = issues ?? Array.Empty<string>();
            FormattedReportZh = formattedReportZh ?? string.Empty;
        }

        public bool Passed { get; }
        public int TotalChecks { get; }
        public int PassedChecks { get; }
        public IReadOnlyList<string> Issues { get; }
        public string FormattedReportZh { get; }
    }

    /// <summary>
    /// Automated studio maintenance &amp; playability gate auditing the full world-map
    /// four-region expansion stack (World Gazetteer totals, DangerZone tactical
    /// profiles &amp; Lock-Break reward keys, Camp Supply safety &amp; timed buff
    /// evaluation, Weather Travel Advisory risk matrix, Expedition Readiness
    /// scoring, Campfire Journal Digest synthesis, 4x4 multi-hop Fast Travel
    /// Itinerary reachability, 16-panel MenuRouter + PlayMode hotkey coverage,
    /// QuickMenuDockHud 16-button launch, active-highlight &amp; ancestor lock guards,
    /// and CampProvisioningService cross-region buff-aware auto-provisioning).
    /// </summary>
    public static class RpgMapPlayabilityMaintenanceGate
    {
        private static readonly KeyCode[] ExpectedModalHotkeys =
        {
            KeyCode.J, KeyCode.M, KeyCode.B, KeyCode.K,
            KeyCode.T, KeyCode.N, KeyCode.O, KeyCode.L,
            KeyCode.U, KeyCode.C, KeyCode.H, KeyCode.V,
            KeyCode.P, KeyCode.X, KeyCode.G, KeyCode.Y
        };

        public static RpgMapPlayabilityGateReport RunFullAudit(Sprite[] overrideTileSlices = null)
        {
            var issues = new List<string>();
            int totalChecks = 0;
            int passedChecks = 0;

            void Check(bool condition, string failureMessage)
            {
                totalChecks++;
                if (condition)
                {
                    passedChecks++;
                }
                else
                {
                    issues.Add(failureMessage);
                }
            }

            // 1. Cross-Map Gazetteer & World Catalog Integrity
            List<RpgMapRegionGazetteerCard> cards = RpgMapWorldGazetteerService.BuildWorldCards();
            Check(cards.Count == 4, "Expected 4 region gazetteer cards, found " + cards.Count);

            int totalCaches = 0;
            int totalShortcuts = 0;
            int totalBounties = 0;
            int totalAmbients = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                RpgMapRegionGazetteerCard c = cards[i];
                totalCaches += c.TotalCaches;
                totalShortcuts += c.TotalShortcuts;
                totalBounties += c.TotalBounties;
                totalAmbients += c.AmbientZoneCount;
                Check(!string.IsNullOrWhiteSpace(c.FactionNameZh), "Missing FactionNameZh for " + c.MapId);
                Check(c.ConnectedRouteCount > 0, "Region has zero connected atlas routes: " + c.MapId);
            }

            Check(totalCaches == 42, "Expected 42 total hidden caches, found " + totalCaches);
            Check(totalShortcuts == 16, "Expected 16 total unlockable shortcuts, found " + totalShortcuts);
            Check(totalBounties == 12, "Expected 12 total regional bounties, found " + totalBounties);
            Check(totalAmbients == 12, "Expected 12 total ambient zones, found " + totalAmbients);

            // 2. Camp Supply Catalog & Field Supply Use Safety
            IReadOnlyList<RpgMapCampSupplyItemDef> supplies = RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            Check(supplies.Count == 6, "Expected 6 camp supplies, found " + supplies.Count);
            var supplyStore = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < supplies.Count; i++)
            {
                RpgMapCampSupplyItemDef item = supplies[i];
                Check(RpgMapEnrichedContentAuditor.IsSafeWorldKey(item.OwnedCountKey),
                    "Unsafe supply OwnedCountKey: " + item.OwnedCountKey);
                Check(item.SaltSilverCost > 0 && item.MaxStock > 0,
                    "Invalid supply cost/stock for " + item.Id);
                supplyStore[item.OwnedCountKey] = 1;
            }

            var supplyUse = new RpgMapFieldSupplyUseService(
                k => supplyStore.TryGetValue(k, out int v) ? v : 0,
                (k, v) => supplyStore[k] = v);
            RpgMapFieldSupplyUseResult lampRes = supplyUse.TryConsumeSupply("lamp_oil", 5f);
            Check(lampRes.Succeeded && supplyUse.EvaluateActiveModifiers(10f).ActiveBuffCount == 1,
                "FieldSupplyUseService failed to activate lamp_oil timed buff.");

            // 3. Per-Map Live Bootstrapper Audit (DangerZone Brief, Readiness, Weather Advisory, Campfire Digest)
            Sprite[] slices = overrideTileSlices ?? new Sprite[] { null };
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            for (int s = 0; s < specs.Count; s++)
            {
                RpgWorldMapId mapId = specs[s].MapId;
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: mapId,
                    overrideTileSlices: slices))
                {
                    RpgMapRegionThreatBrief brief =
                        RpgMapDangerZoneTacticalBriefService.BuildRegionBrief(boot, elapsedSeconds: 5f);
                    Check(brief.TotalDangerZones > 0, "Map has zero DangerZones: " + mapId);
                    for (int e = 0; e < brief.Entries.Count; e++)
                    {
                        RpgMapDangerZoneTacticalEntry entry = brief.Entries[e];
                        string clearKey = RpgMapDangerVictoryRewardService.FirstClearKey(entry.MarkerId);
                        Check(RpgMapEnrichedContentAuditor.IsSafeWorldKey(clearKey),
                            "Unsafe DangerZone clear key: " + clearKey);
                        Check(entry.EstimatedLockBreakSilver > entry.EstimatedStandardSilver,
                            "Lock-Break reward did not exceed standard reward for " + entry.MarkerId);
                    }

                    boot.Driver.Facade.Atmosphere.SetWeather(mapId, RpgMapWeatherKind.Clear);
                    RpgMapExpeditionDigest digest =
                        RpgMapCampfireJournalDigestService.BuildDigest(boot, elapsedSeconds: 10f, supplyUseService: supplyUse);
                    Check(digest.MapId == mapId && !string.IsNullOrWhiteSpace(digest.FormattedDigestZh),
                        "Campfire digest failed on " + mapId);

                    boot.Driver.Facade.Atmosphere.SetWeather(mapId, RpgMapWeatherKind.GaleStorm);
                    RpgMapExpeditionReadinessReport stormReadiness =
                        RpgMapExpeditionReadinessService.EvaluateReadiness(boot, elapsedSeconds: 10f, supplyUseService: supplyUse);
                    Check(stormReadiness.TravelRiskLevel == RpgMapTravelRiskLevel.Hazardous &&
                          stormReadiness.Score >= 0 && stormReadiness.Score <= 100 &&
                          !string.IsNullOrWhiteSpace(stormReadiness.ChecklistSummaryZh),
                        "Expedition readiness failed under GaleStorm on " + mapId);
                }
            }

            // 4. All-Pairs 4x4 Multi-Hop Fast Travel Itinerary Reachability
            for (int a = 0; a < specs.Count; a++)
            {
                for (int b = 0; b < specs.Count; b++)
                {
                    RpgMapTravelItinerary itinerary =
                        RpgMapFastTravelItineraryService.PlanShortestItinerary(specs[a].MapId, specs[b].MapId);
                    bool expectedValid = itinerary.IsReachable &&
                        (a == b
                            ? itinerary.HopCount == 0 && itinerary.TotalTravelMinutesInGame == 0
                            : itinerary.HopCount > 0 && itinerary.TotalTravelMinutesInGame > 0);
                    Check(expectedValid, "Invalid itinerary from " + specs[a].MapId + " to " + specs[b].MapId);
                }
            }

            // 5. 16-Panel MenuRouter & PlayMode Hardware Hotkey Coverage
            var mappedModals = new HashSet<RpgMapModalKind>();
            for (int i = 0; i < ExpectedModalHotkeys.Length; i++)
            {
                bool resolved = RpgMapPlayModeController.TryResolveModalHotkey(
                    ExpectedModalHotkeys[i], out RpgMapModalKind kind);
                Check(resolved && kind != RpgMapModalKind.None && mappedModals.Add(kind),
                    "Invalid or duplicate modal hotkey mapping for " + ExpectedModalHotkeys[i]);
            }

            Check(mappedModals.Count == 16, "Expected 16 unique modal hotkeys, found " + mappedModals.Count);

            var uiRoot = new GameObject("MapPlayabilityGateUiRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: slices))
                using (var router = new RpgMapMenuRouter(uiRoot.transform, boot, boot.CreateCampHavenService()))
                {
                    foreach (RpgMapModalKind modal in mappedModals)
                    {
                        bool opened = router.OpenModal(modal) && router.ActiveModal == modal;
                        Check(opened, "MenuRouter failed to open modal " + modal);
                    }

                    router.CloseAll();
                    Check(router.ActiveModal == RpgMapModalKind.None, "MenuRouter failed to close all modals.");

                    // 6. QuickMenuDockHud 16-Button Launch, Active Highlight Sync, Toggle-Close & Ancestor Lock Guard
                    using (var dock = new RpgMapQuickMenuDockHud(uiRoot.transform, router))
                    {
                        Check(dock.DisplayedButtonCount == 16,
                            "QuickMenuDockHud expected 16 modal buttons, found " + dock.DisplayedButtonCount);

                        RpgMapModalKind lastModal = RpgMapModalKind.None;
                        foreach (RpgMapModalKind modal in mappedModals)
                        {
                            bool clicked = dock.TryClickModalButton(modal) &&
                                router.ActiveModal == modal &&
                                dock.ActiveHighlightedModal == modal;
                            Check(clicked, "QuickMenuDockHud failed to open/highlight modal " + modal);
                            lastModal = modal;
                        }

                        bool toggledClosed = lastModal != RpgMapModalKind.None &&
                            dock.TryClickModalButton(lastModal) &&
                            router.ActiveModal == RpgMapModalKind.None &&
                            dock.ActiveHighlightedModal == RpgMapModalKind.None;
                        Check(toggledClosed, "QuickMenuDockHud failed to toggle-close active modal " + lastModal);

                        CanvasGroup lockGroup = uiRoot.AddComponent<CanvasGroup>();
                        lockGroup.interactable = false;
                        bool blockedWhileLocked = !dock.TryClickModalButton(RpgMapModalKind.WorldAtlas) &&
                            router.ActiveModal == RpgMapModalKind.None &&
                            dock.ActiveHighlightedModal == RpgMapModalKind.None;
                        Check(blockedWhileLocked, "QuickMenuDockHud failed to block clicks under locked ancestor CanvasGroup.");
                        lockGroup.interactable = true;

                        bool restoredAfterUnlock = dock.TryClickModalButton(RpgMapModalKind.WorldAtlas) &&
                            router.ActiveModal == RpgMapModalKind.WorldAtlas &&
                            dock.TryClickModalButton(RpgMapModalKind.WorldAtlas) &&
                            router.ActiveModal == RpgMapModalKind.None;
                        Check(restoredAfterUnlock, "QuickMenuDockHud failed to restore interactivity after CanvasGroup unlock.");
                    }
                }

                Check(Application.isPlaying || uiRoot.transform.childCount == 0,
                    "MenuRouter/QuickMenuDockHud left leaked UI child objects: " + uiRoot.transform.childCount);
            }
            finally
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(uiRoot);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(uiRoot);
                }
            }

            // 7. Cross-Region CampProvisioningService Audit (Buff-Aware Discount, Strict Budget Guard, Full Stocking & Idempotency)
            using (var provBoot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: slices))
            {
                RpgMapGrandRuntimeFacade provFacade = provBoot.Driver.Facade;
                provFacade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                provFacade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                provFacade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);

                RpgMapProvisioningPlan plan = RpgMapCampProvisioningService.BuildProvisioningPlan(
                    provBoot, RpgWorldMapId.MineCamp, elapsedSeconds: 5f);
                Check(plan.Itinerary.HopCount == 2 && plan.TotalRequiredSaltSilver > 0 && !plan.CanAffordFullPlan,
                    "CampProvisioningService failed to plan 2-hop hazardous Soundwell->MineCamp route.");

                RpgMapProvisioningPlan buffAwarePlan = RpgMapCampProvisioningService.BuildProvisioningPlan(
                    provBoot, RpgWorldMapId.MineCamp, elapsedSeconds: 10f, supplyUseService: supplyUse);
                Check(buffAwarePlan.TotalRequiredSaltSilver == plan.TotalRequiredSaltSilver - 22,
                    "CampProvisioningService failed to discount active lamp_oil buff (-22 SaltSilver).");

                RpgMapProvisioningReceipt denied = RpgMapCampProvisioningService.ExecuteAutoProvisioning(
                    provBoot, RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false, elapsedSeconds: 5f);
                Check(!denied.FullyProvisioned && denied.TotalSpentSaltSilver == 0,
                    "CampProvisioningService spent currency when under budget in strict mode.");

                provFacade.BountyAndSupply.AddSaltSilver(300);
                RpgMapProvisioningReceipt full = RpgMapCampProvisioningService.ExecuteAutoProvisioning(
                    provBoot, RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false, elapsedSeconds: 5f);
                Check(full.FullyProvisioned && full.TotalSpentSaltSilver == plan.TotalRequiredSaltSilver &&
                      full.AfterScore > full.BeforeScore && full.AfterGrade == RpgMapReadinessGrade.WellPrepared &&
                      provFacade.BountyAndSupply.GetOwnedSupplyCount("rations") >= 2,
                    "CampProvisioningService failed full provisioning execution for Soundwell->MineCamp.");

                RpgMapProvisioningReceipt repeat = RpgMapCampProvisioningService.ExecuteAutoProvisioning(
                    provBoot, RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: true, elapsedSeconds: 5f);
                Check(repeat.AlreadyPrepared && repeat.TotalSpentSaltSilver == 0,
                    "CampProvisioningService was not idempotent on immediate repeat execution.");
            }

            bool passed = issues.Count == 0;
            var sb = new StringBuilder(192);
            sb.Append("【world-map 可玩性巡检门禁】")
              .Append(passed ? "通过" : "未通过")
              .Append("（").Append(passedChecks).Append('/').Append(totalChecks).Append(" 项通过）");
            if (!passed)
            {
                sb.Append("｜问题数：").Append(issues.Count);
            }

            return new RpgMapPlayabilityGateReport(
                passed,
                totalChecks,
                passedChecks,
                issues,
                sb.ToString());
        }
    }
}
