using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapRemotePreviewAndSafestRouteE2ETests
    {
        [Test]
        public void PlayModeE2E_RemoteReadinessPreviewSafestGazetteerAndAutoProvisioningWithZeroLeak()
        {
            var hostGo = new GameObject("MapRemotePreviewSafestE2ETestHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.WhitewaterCrossing,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                ctrl.MenuRouter.OpenModal(RpgMapModalKind.ExpeditionReadiness);
                ctrl.Shutdown();

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                DateTime clock = new DateTime(2026, 11, 25, 23, 30, 0, DateTimeKind.Utc);
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.WhitewaterCrossing,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    utcNowProvider: () => clock,
                    overrideTileSlices: new Sprite[] { null });

                RpgMapGrandRuntimeFacade facade = ctrl.Bootstrapper.Driver.Facade;
                facade.Atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);

                // 1. Open ExpeditionReadiness (P) -> preview stormy RedSaltHarbor remotely without leaving WhitewaterCrossing.
                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.P, out RpgMapModalKind prepModal));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = prepModal }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.ExpeditionReadiness, ctrl.MenuRouter.ActiveModal);
                Assert.IsFalse(ctrl.MenuRouter.ReadinessPanel.IsPreviewingRemoteMap);

                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.TryPreviewTargetMap(RpgWorldMapId.RedSaltHarbor));
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.IsPreviewingRemoteMap);
                Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, ctrl.MenuRouter.ReadinessPanel.EvaluatedMapId);
                Assert.AreEqual(RpgMapReadinessGrade.Critical, ctrl.MenuRouter.ReadinessPanel.LastReport.Grade);
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.HeaderText.Contains(
                    RpgUiLocalization.Language == RpgUiLocalization.Chinese
                        ? "【远征预检】"
                        : "[Expedition preview]"));
                Assert.AreEqual(RpgWorldMapId.WhitewaterCrossing, facade.CurrentMapId);

                // Reset preview back to local WhitewaterCrossing.
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.TryPreviewTargetMap(null));
                Assert.IsFalse(ctrl.MenuRouter.ReadinessPanel.IsPreviewingRemoteMap);
                Assert.AreEqual(RpgWorldMapId.WhitewaterCrossing, ctrl.MenuRouter.ReadinessPanel.EvaluatedMapId);

                // 2. Live Gazetteer with preferSafestRoute=true confirms clear 1-hop MineCamp route and stormy RedSaltHarbor.
                List<RpgMapRegionGazetteerCard> safestBefore =
                    RpgMapWorldGazetteerService.BuildLiveWorldCards(
                        ctrl.Bootstrapper, elapsedSeconds: 5f, preferSafestRoute: true);
                RpgMapRegionGazetteerCard mineBefore = FindCard(safestBefore, RpgWorldMapId.MineCamp);
                RpgMapRegionGazetteerCard harborBefore = FindCard(safestBefore, RpgWorldMapId.RedSaltHarbor);
                Assert.AreEqual(1, mineBefore.RouteHopCount);
                Assert.IsFalse(mineBefore.IsHazardousRoute);
                Assert.IsTrue(mineBefore.FormattedCardZh.Contains("1跳可达"));
                Assert.IsTrue(harborBefore.IsHazardousRoute);
                Assert.IsTrue(harborBefore.FormattedCardZh.Contains("1跳险途"));

                // 3. Fund Salt-Silver and auto-provision for the safe MineCamp route -> live Gazetteer flips to fully stocked.
                facade.BountyAndSupply.AddSaltSilver(300);
                RpgMapProvisioningReceipt receipt = RpgMapCampProvisioningService.ExecuteAutoProvisioning(
                    ctrl.Bootstrapper,
                    RpgWorldMapId.MineCamp,
                    allowPartialIfUnderBudget: false,
                    elapsedSeconds: 5f,
                    preferSafestRoute: true);
                Assert.IsTrue(receipt.FullyProvisioned);

                List<RpgMapRegionGazetteerCard> safestAfter =
                    RpgMapWorldGazetteerService.BuildLiveWorldCards(
                        ctrl.Bootstrapper, elapsedSeconds: 5f, preferSafestRoute: true);
                RpgMapRegionGazetteerCard mineAfter = FindCard(safestAfter, RpgWorldMapId.MineCamp);
                Assert.AreEqual(0, mineAfter.ProvisioningCostSaltSilver);
                StringAssert.Contains("当前路线无需补购，仍可选备辅助物资", mineAfter.FormattedCardZh);
                StringAssert.DoesNotContain("行囊已齐备", mineAfter.FormattedCardZh);

                ctrl.Shutdown();
                Assert.AreEqual(0, hostGo.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        private static RpgMapRegionGazetteerCard FindCard(
            IReadOnlyList<RpgMapRegionGazetteerCard> cards,
            RpgWorldMapId mapId)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].MapId == mapId)
                {
                    return cards[i];
                }
            }

            Assert.Fail("Expected gazetteer card for map: " + mapId);
            return default;
        }
    }
}
